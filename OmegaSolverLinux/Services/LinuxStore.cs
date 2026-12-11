using System.Globalization;
using System.Text.RegularExpressions;
using OmegaSolver.Core;

namespace OmegaSolver.Services;

/// <summary>
/// Gestor de apps multi-distro: port de la seccion winget/DownloadCenter de la V5
/// y de MacStore (Homebrew) de la beta macOS. Detecta el gestor NATIVO de la
/// distro (apt / dnf / pacman / zypper / apk) y los universales (flatpak, snap),
/// y expone buscar/instalar/actualizar/listar. La instalacion con el gestor del
/// sistema se ejecuta ELEVADA (pkexec/sudo); flatpak no la necesita. Office se
/// resuelve a LibreOffice con el nombre de paquete correcto de cada distro.
/// </summary>
public static class LinuxStore
{
    private sealed record Manager(string Name, string Binary, bool Flatpak, bool Snap);

    private static Manager? _cached;

    /// <summary>Pista de instalacion cuando no hay ningun gestor (mensaje para el tester).</summary>
    public static string InstallHint =>
        "Instala 'flatpak' con el gestor de tu distro (p. ej.: sudo apt install flatpak | sudo dnf install flatpak | sudo pacman -S flatpak).";

    // ------------------------------------------------------------------ API

    /// <summary>true si hay ALGUN gestor usable (nativo o flatpak/snap).</summary>
    public static Task<bool> IsStoreInstalledAsync(CancellationToken ct = default)
    {
        return Task.Run(() => Detect() is not null, ct);
    }

    /// <summary>Nombre del gestor detectado (para el log y el LEEME).</summary>
    public static string DetectedManager() => Detect()?.Name ?? "-";

    /// <summary>Buscar paquetes (nativo o flatpak).</summary>
    public static async Task<List<PkgPackage>> SearchAsync(string query, CancellationToken ct = default)
    {
        OmegaLog.Write($"[LinuxStore] SearchAsync inicio (q={query}, manager={DetectedManager()})");
        var list = new List<PkgPackage>();
        try
        {
            if (string.IsNullOrWhiteSpace(query)) return list;
            if (!Regex.IsMatch(query, @"^[A-Za-z0-9@/_.+-]+$"))
            {
                OmegaLog.Write("[LinuxStore] SearchAsync: query invalida");
                return list;
            }

            var mgr = Detect();
            if (mgr is null) return list;

            string command = mgr switch
            {
                { Name: "apt" } => $"apt-cache search --names-only '^{LinuxShell.Quote(query)}' | head -n 40",
                { Name: "dnf" } => $"dnf search {LinuxShell.Quote(query)} 2>/dev/null | head -n 40",
                { Name: "pacman" } => $"pacman -Ss {LinuxShell.Quote(query)} 2>/dev/null | head -n 40",
                { Name: "zypper" } => $"zypper search {LinuxShell.Quote(query)} 2>/dev/null | head -n 40",
                { Flatpak: true } => $"flatpak search {LinuxShell.Quote(query)} 2>/dev/null | head -n 40",
                _ => ""
            };
            if (command.Length == 0) return list;

            var r = await LinuxShell.RunAsync(command, null, ct, 120_000).ConfigureAwait(false);
            list = ParseSearchOutput(mgr, r.Output);
            OmegaLog.Write($"[LinuxStore] SearchAsync fin: {list.Count} resultados");
            return list;
        }
        catch (Exception ex)
        {
            OmegaLog.Exception("LinuxStore.SearchAsync", ex);
            return list;
        }
    }

    /// <summary>Paquetes instalados (nativo; top 200 para no saturar el log).</summary>
    public static Task<List<PkgPackage>> InstalledAsync(CancellationToken ct = default)
    {
        return Task.Run(() =>
        {
            OmegaLog.Write($"[LinuxStore] InstalledAsync inicio (manager={DetectedManager()})");
            var list = new List<PkgPackage>();
            try
            {
                var mgr = Detect();
                if (mgr is null) return list;

                string command = mgr switch
                {
                    { Name: "apt" } => "dpkg-query -W -f='${binary:Package}\\t${Version}\\n' 2>/dev/null | head -n 200",
                    { Name: "dnf" } => "rpm -qa --qf '%{NAME}\\t%{VERSION}\\n' 2>/dev/null | sort | head -n 200",
                    { Name: "pacman" } => "pacman -Q 2>/dev/null | head -n 200",
                    { Name: "zypper" } => "rpm -qa --qf '%{NAME}\\t%{VERSION}\\n' 2>/dev/null | sort | head -n 200",
                    { Flatpak: true } => "flatpak list --app --columns=application,version 2>/dev/null | head -n 200",
                    _ => ""
                };
                if (command.Length == 0) return list;

                var r = LinuxShell.RunSync(command, 60_000);
                foreach (string line in r.Output.Split('\n'))
                {
                    var parts = line.Trim().Split('\t');
                    if (parts.Length < 2) continue;
                    string name = parts[0].Trim();
                    string version = parts[1].Trim();
                    if (name.Length == 0) continue;
                    list.Add(new PkgPackage(name, version, mgr.Flatpak, version));
                }

                OmegaLog.Write($"[LinuxStore] InstalledAsync fin: {list.Count} paquetes");
                return list;
            }
            catch (Exception ex)
            {
                OmegaLog.Exception("LinuxStore.InstalledAsync", ex);
                return list;
            }
        }, ct);
    }

    public static Task<OpResult> InstallAsync(string name, IProgress<string>? progress = null, CancellationToken ct = default) =>
        RunActionAsync("install", name, progress, ct);

    public static Task<OpResult> UpgradeAsync(string? name, IProgress<string>? progress = null, CancellationToken ct = default) =>
        RunActionAsync("upgrade", name, progress, ct);

    public static Task<OpResult> UninstallAsync(string name, IProgress<string>? progress = null, CancellationToken ct = default) =>
        RunActionAsync("uninstall", name, progress, ct);

    /// <summary>LibreOffice con el nombre de paquete correcto de cada distro (o flatpak).</summary>
    public static async Task<OpResult> InstallOfficeAsync(IProgress<string>? progress = null, CancellationToken ct = default)
    {
        OmegaLog.Write("[LinuxStore] InstallOfficeAsync inicio");
        try
        {
            var mgr = Detect();
            if (mgr is null) return new OpResult(false, LinuxLoc.L("Pkg_NotFound"), LinuxLoc.L("Pkg_Install_Guide"));

            // Flatpak primero si existe: version siempre actualizada en cualquier distro.
            if (mgr.Flatpak)
                return await RunActionAsync("install", "org.libreoffice.LibreOffice", progress, ct).ConfigureAwait(false);

            string pkg = mgr.Name switch
            {
                "apt" => "libreoffice",
                "dnf" => "libreoffice",
                "pacman" => "libreoffice-fresh",
                "zypper" => "libreoffice",
                _ => "libreoffice"
            };
            return await RunActionAsync("install", pkg, progress, ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            OmegaLog.Exception("LinuxStore.InstallOfficeAsync", ex);
            return new OpResult(false, ex.Message);
        }
    }

    // ------------------------------------------------------------- motor

    private static async Task<OpResult> RunActionAsync(string action, string? name,
        IProgress<string>? progress, CancellationToken ct)
    {
        OmegaLog.Write($"[LinuxStore] {action} inicio (name={name ?? "-"})");
        try
        {
            var mgr = Detect();
            if (mgr is null)
            {
                return new OpResult(false, LinuxLoc.L("Pkg_NotFound"), LinuxLoc.L("Pkg_Install_Guide"));
            }

            string? target = null;
            if (!string.IsNullOrWhiteSpace(name))
            {
                target = name.Trim();
                if (!Regex.IsMatch(target, @"^[A-Za-z0-9@/_.+-]+$"))
                {
                    string invalid = SvcUtil.L3("Nombre de paquete no valido.", "Invalid package name.", "Nome de pacote inválido.");
                    return new OpResult(false, invalid);
                }
            }

            string command = BuildCommand(mgr, action, target);
            if (command.Length == 0)
            {
                string unsupported = string.Format(SvcUtil.L3(
                    "Accion '{0}' no soportada por {1}.",
                    "Action '{0}' not supported by {1}.",
                    "Ação '{0}' não suportada por {1}."), action, mgr.Name);
                return new OpResult(false, unsupported);
            }

            int timeoutMs = action switch { "upgrade" => 3_600_000, "install" => 1_800_000, _ => 600_000 };
            progress?.Report("$ " + command);
            var r = mgr.Flatpak || mgr.Snap
                ? await LinuxShell.RunAsync(command, progress, ct, timeoutMs).ConfigureAwait(false)
                : await LinuxShell.RunElevatedAsync(command, progress, ct, timeoutMs).ConfigureAwait(false);

            if (r.Success)
            {
                OmegaLog.Write($"[LinuxStore] {action} fin: ok");
                return new OpResult(true, LinuxLoc.L("Run_Ok"), Tail(r.Output, 10));
            }
            OmegaLog.Write($"[LinuxStore] {action} fin: fallo ({r.ExitCode})");
            return new OpResult(false, string.Format(LinuxLoc.L("Run_Fail"), r.ExitCode), Tail(r.Output, 10));
        }
        catch (Exception ex)
        {
            OmegaLog.Exception($"LinuxStore.{action}", ex);
            return new OpResult(false, ex.Message);
        }
    }

    private static string BuildCommand(Manager mgr, string action, string? target)
    {
        string t = target is null ? "" : " " + LinuxShell.Quote(target);
        if (mgr.Flatpak)
        {
            return action switch
            {
                "search" => $"flatpak search{t}",
                "install" => target is null ? "" : $"flatpak install -y --noninteractive flathub{t}",
                "upgrade" => "flatpak update -y --noninteractive",
                "uninstall" => target is null ? "" : $"flatpak uninstall -y --noninteractive{t}",
                _ => ""
            };
        }
        if (mgr.Snap)
        {
            return action switch
            {
                "search" => $"snap find{t}",
                "install" => target is null ? "" : $"snap install{t}",
                "upgrade" => "snap refresh",
                "uninstall" => target is null ? "" : $"snap remove{t}",
                _ => ""
            };
        }
        return mgr.Name switch
        {
            // apt: refresh + upgrade juntos para que "upgrade" realmente actualice.
            "apt" => action switch
            {
                "install" => target is null ? "" : $"apt-get install -y{t}",
                "upgrade" => "apt-get update && apt-get upgrade -y",
                "uninstall" => target is null ? "" : $"apt-get remove -y{t}",
                _ => ""
            },
            "dnf" => action switch
            {
                "install" => target is null ? "" : $"dnf install -y{t}",
                "upgrade" => target is null ? "dnf upgrade -y" : $"dnf upgrade -y{t}",
                "uninstall" => target is null ? "" : $"dnf remove -y{t}",
                _ => ""
            },
            "pacman" => action switch
            {
                "install" => target is null ? "" : $"pacman -S --noconfirm{t}",
                "upgrade" => "pacman -Syu --noconfirm",
                "uninstall" => target is null ? "" : $"pacman -R --noconfirm{t}",
                _ => ""
            },
            "zypper" => action switch
            {
                "install" => target is null ? "" : $"zypper -n install{t}",
                "upgrade" => "zypper -n update",
                "uninstall" => target is null ? "" : $"zypper -n remove{t}",
                _ => ""
            },
            "apk" => action switch
            {
                "install" => target is null ? "" : $"apk add{t}",
                "upgrade" => "apk upgrade",
                "uninstall" => target is null ? "" : $"apk del{t}",
                _ => ""
            },
            _ => ""
        };
    }

    /// <summary>Deteccion del gestor: nativo primero; si no, flatpak/snap.</summary>
    private static Manager? Detect()
    {
        if (_cached is not null) return _cached;
        Manager? found = null;
        if (LinuxShell.CommandExists("apt-get")) found = new Manager("apt", "apt-get", Flatpak: false, Snap: false);
        else if (LinuxShell.CommandExists("dnf")) found = new Manager("dnf", "dnf", Flatpak: false, Snap: false);
        else if (LinuxShell.CommandExists("dnf5")) found = new Manager("dnf", "dnf5", Flatpak: false, Snap: false);
        else if (LinuxShell.CommandExists("pacman")) found = new Manager("pacman", "pacman", Flatpak: false, Snap: false);
        else if (LinuxShell.CommandExists("zypper")) found = new Manager("zypper", "zypper", Flatpak: false, Snap: false);
        else if (LinuxShell.CommandExists("apk")) found = new Manager("apk", "apk", Flatpak: false, Snap: false);
        else if (LinuxShell.CommandExists("flatpak")) found = new Manager("flatpak", "flatpak", Flatpak: true, Snap: false);
        else if (LinuxShell.CommandExists("snap")) found = new Manager("snap", "snap", Flatpak: false, Snap: true);

        if (found is { Flatpak: false, Snap: false } && LinuxShell.CommandExists("flatpak"))
        {
            // El nativo manda, pero flatpak existe: se usa el nativo y se anota.
            OmegaLog.Write("[LinuxStore] flatpak disponible ademas del gestor nativo");
        }
        _cached = found;
        OmegaLog.Write($"[LinuxStore] gestor detectado: {found?.Name ?? "-"}");
        return found;
    }

    // ------------------------------------------------------------- parsing

    private static List<PkgPackage> ParseSearchOutput(Manager mgr, string output)
    {
        var list = new List<PkgPackage>();
        foreach (string raw in output.Split('\n'))
        {
            string line = raw.TrimEnd('\r');
            if (line.Trim().Length == 0) continue;
            string name, version = "", description = "";
            if (mgr.Name == "pacman")
            {
                // "extra/libreoffice 25.2.x-1 [installed]" y la descripcion en la linea siguiente.
                var m = Regex.Match(line, @"^\S+/(\S+)\s+(\S+)");
                if (!m.Success) continue;
                name = m.Groups[1].Value;
                version = m.Groups[2].Value;
                if (line.Contains("[installed]", StringComparison.Ordinal)) version += " (instalado)";
            }
            else if (mgr.Name == "apt")
            {
                int slash = line.IndexOf('/');
                if (slash <= 0) continue;
                name = line[..slash].Trim();
                var rest = line[(slash + 1)..].Trim();
                var m = Regex.Match(rest, @"^\S+\s+(\S+)");
                version = m.Success ? m.Groups[1].Value : "";
            }
            else if (mgr.Flatpak)
            {
                var parts = Regex.Split(line.Trim(), @"\s{2,}");
                if (parts.Length < 2) continue;
                name = parts[0].Trim();
                version = parts.Length > 2 ? parts[2].Trim() : "";
                description = parts[1].Trim();
            }
            else
            {
                var parts = line.Split(new[] { ':' }, 2);
                name = parts[0].Trim();
                description = parts.Length > 1 ? parts[1].Trim() : "";
                var m = Regex.Match(line, @"\s([0-9][A-Za-z0-9._:+~-]*)");
                version = m.Success ? m.Groups[1].Value : "";
            }

            if (name.Length == 0) continue;
            list.Add(new PkgPackage(name, version, mgr.Flatpak, null));
            if (description.Length > 0 && list.Count > 0) { /* la descripcion vive en el log */ }
        }
        return list;
    }

    private static string Tail(string text, int lines)
    {
        var parts = text.Split('\n').Select(p => p.TrimEnd('\r')).Where(p => p.Length > 0).ToList();
        return string.Join('\n', parts.TakeLast(lines));
    }
}
