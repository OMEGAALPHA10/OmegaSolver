using System.Text.RegularExpressions;
using OmegaSolver.Core;

namespace OmegaSolver.Services;

/// <summary>
/// Gestor de apps con Homebrew: port de la seccion winget/DownloadCenter de la
/// V5. Sin elevacion propia (brew no la necesita); si una cask pide sudo por
/// si misma, el MISMO comando se reintenta via osascript admin. Office se
/// detecta en /Applications/Microsoft Word.app antes de instalar nada.
/// </summary>
public static class MacStore
{
    /// <summary>Comando oficial de instalacion de Homebrew (para el asistente).</summary>
    public const string BrewInstallCommand = "/bin/bash -c \"$(curl -fsSL https://raw.githubusercontent.com/Homebrew/install/HEAD/install.sh)\"";

    private static readonly string[] BrewPaths =
    {
        "/opt/homebrew/bin/brew",   // Apple Silicon
        "/usr/local/bin/brew"       // Intel
    };

    public static Task<bool> IsBrewInstalledAsync(CancellationToken ct = default)
    {
        return Task.Run(() =>
        {
            OmegaLog.Write("[MacStore] IsBrewInstalledAsync inicio");
            try
            {
                string? brew = ResolveBrewPath();
                bool installed = brew is not null;
                OmegaLog.Write($"[MacStore] IsBrewInstalledAsync fin: {installed} ({brew ?? "no encontrado"})");
                return installed;
            }
            catch (Exception ex)
            {
                OmegaLog.Exception("MacStore.IsBrewInstalledAsync", ex);
                return false;
            }
        }, ct);
    }

    /// <summary>brew search --casks/--formulae.</summary>
    public static async Task<List<BrewPackage>> SearchAsync(string query, bool casks, CancellationToken ct = default)
    {
        OmegaLog.Write($"[MacStore] SearchAsync inicio (query={query}, casks={casks})");
        var results = new List<BrewPackage>();
        try
        {
            string? brew = ResolveBrewPath();
            if (brew is null) return results;

            string kind = casks ? "--cask" : "--formula";
            string clean = Regex.Replace(query?.Trim() ?? "", @"\s+", " ");
            if (clean.Length == 0) return results;

            var r = await MacShell.RunAsync($"{BrewCmd(brew)} search {kind} {MacShell.Quote(clean)}", null, ct, 120_000).ConfigureAwait(false);
            foreach (string rawLine in r.Output.Split('\n'))
            {
                string line = rawLine.Trim();
                if (line.Length == 0) continue;
                if (line.StartsWith("==>", StringComparison.Ordinal)) continue;      // cabeceras de seccion
                if (line.StartsWith("If you meant", StringComparison.OrdinalIgnoreCase)) continue;
                if (line.Contains("No formulae or casks found", StringComparison.OrdinalIgnoreCase)) continue;
                if (line.StartsWith("Error", StringComparison.OrdinalIgnoreCase)) continue;

                string name = line.Split(' ')[0].Trim();
                if (name.Length == 0 || name.Contains(':')) continue;
                if (results.Any(p => p.Name == name)) continue;
                results.Add(new BrewPackage(name, Version: "", IsCask: casks, InstalledVersion: null));
            }

            OmegaLog.Write($"[MacStore] SearchAsync fin: {results.Count} resultados");
            return results;
        }
        catch (Exception ex)
        {
            OmegaLog.Exception("MacStore.SearchAsync", ex);
            return results;
        }
    }

    /// <summary>brew list --cask/--formula -1 --versions de lo instalado.</summary>
    public static async Task<List<BrewPackage>> InstalledAsync(bool casks, CancellationToken ct = default)
    {
        OmegaLog.Write($"[MacStore] InstalledAsync inicio (casks={casks})");
        var results = new List<BrewPackage>();
        try
        {
            string? brew = ResolveBrewPath();
            if (brew is null) return results;

            string kind = casks ? "--cask" : "--formula";
            var r = await MacShell.RunAsync($"{BrewCmd(brew)} list {kind} -1 --versions", null, ct, 60_000).ConfigureAwait(false);
            foreach (string rawLine in r.Output.Split('\n'))
            {
                string line = rawLine.Trim();
                if (line.Length == 0) continue;
                int space = line.IndexOf(' ');
                string name = space < 0 ? line : line[..space];
                string version = space < 0 ? "" : line[(space + 1)..].Trim();
                results.Add(new BrewPackage(name, version, casks, version));
            }

            OmegaLog.Write($"[MacStore] InstalledAsync fin: {results.Count} paquetes");
            return results;
        }
        catch (Exception ex)
        {
            OmegaLog.Exception("MacStore.InstalledAsync", ex);
            return results;
        }
    }

    /// <summary>brew install --cask/--formula (elevacion NO: brew no la necesita).</summary>
    public static Task<OpResult> InstallAsync(string name, bool casks, IProgress<string>? progress = null, CancellationToken ct = default) =>
        RunBrewActionAsync("install", name, casks, progress, ct, timeoutMs: 1_800_000);

    /// <summary>brew upgrade --casks/--formulae (todo) o de un paquete.</summary>
    public static Task<OpResult> UpgradeAsync(string? name, bool casks, IProgress<string>? progress = null, CancellationToken ct = default) =>
        RunBrewActionAsync("upgrade", name, casks, progress, ct, timeoutMs: 1_800_000);

    /// <summary>brew uninstall.</summary>
    public static Task<OpResult> UninstallAsync(string name, bool casks, IProgress<string>? progress = null, CancellationToken ct = default) =>
        RunBrewActionAsync("uninstall", name, casks, progress, ct, timeoutMs: 600_000);

    /// <summary>Instalacion de Microsoft Office para Mac (cask microsoft-office) o deteccion de instalacion oficial.</summary>
    public static async Task<OpResult> InstallOfficeAsync(IProgress<string>? progress = null, CancellationToken ct = default)
    {
        OmegaLog.Write("[MacStore] InstallOfficeAsync inicio");
        try
        {
            // Instalacion oficial ya presente (Word es el indicador del paquete completo).
            string wordApp = "/Applications/Microsoft Word.app";
            if (Directory.Exists(wordApp))
            {
                string already = SvcUtil.L3(
                    "Microsoft Office ya esta instalado en /Applications.",
                    "Microsoft Office is already installed in /Applications.",
                    "O Microsoft Office já está instalado em /Applications.");
                OmegaLog.Write("[MacStore] InstallOfficeAsync fin: ya instalado");
                return new OpResult(true, already, wordApp);
            }

            if (!await IsBrewInstalledAsync(ct).ConfigureAwait(false))
            {
                OmegaLog.Write("[MacStore] InstallOfficeAsync fin: brew no encontrado");
                return new OpResult(false, MacLoc.L("Brew_NotFound"), MacLoc.L("Brew_Install_Guide"));
            }

            progress?.Report(SvcUtil.L3(
                "Instalando Microsoft Office (puede tardar hasta 30 minutos)...",
                "Installing Microsoft Office (this can take up to 30 minutes)...",
                "Instalando o Microsoft Office (pode levar até 30 minutos)..."));

            string? brew = ResolveBrewPath();
            string command = $"{BrewCmd(brew!)} install --cask {MacShell.Quote("microsoft-office")}";
            var r = await MacShell.RunAsync(command, progress, ct, 1_800_000).ConfigureAwait(false);
            if (!r.Success && NeedsSudo(r.Output))
            {
                OmegaLog.Write("[MacStore] La cask de Office pide sudo; reintento elevado");
                r = await MacShell.RunElevatedAsync(command, progress, ct, 1_800_000).ConfigureAwait(false);
            }

            if (r.Success)
            {
                string ok = SvcUtil.L3(
                    "Microsoft Office instalado. Buscalo en /Applications.",
                    "Microsoft Office installed. Find it in /Applications.",
                    "Microsoft Office instalado. Procure em /Applications.");
                OmegaLog.Write("[MacStore] InstallOfficeAsync fin: ok");
                return new OpResult(true, ok, Tail(r.Output, 10));
            }
            OmegaLog.Write($"[MacStore] InstallOfficeAsync fin: fallo ({r.ExitCode})");
            return new OpResult(false, string.Format(MacLoc.L("Run_Fail"), r.ExitCode), Tail(r.Output, 10));
        }
        catch (Exception ex)
        {
            OmegaLog.Exception("MacStore.InstallOfficeAsync", ex);
            return new OpResult(false, ex.Message);
        }
    }

    // ------------------------------------------------------------- acciones

    private static async Task<OpResult> RunBrewActionAsync(string action, string? name, bool casks,
        IProgress<string>? progress, CancellationToken ct, int timeoutMs)
    {
        OmegaLog.Write($"[MacStore] {action} inicio (name={name ?? "(todo)"}, casks={casks})");
        try
        {
            string? brew = ResolveBrewPath();
            if (brew is null)
            {
                OmegaLog.Write($"[MacStore] {action} fin: brew no encontrado");
                return new OpResult(false, MacLoc.L("Brew_NotFound"), MacLoc.L("Brew_Install_Guide"));
            }

            string kind;
            string target;
            if (string.IsNullOrWhiteSpace(name))
            {
                // Todo: brew upgrade --casks / --formulae.
                if (action != "upgrade")
                {
                    string noName = SvcUtil.L3("Falta el nombre del paquete.", "Package name is missing.", "Falta o nome do pacote.");
                    return new OpResult(false, noName);
                }
                kind = casks ? "--casks" : "--formulae";
                target = "";
            }
            else
            {
                if (!IsValidPackageName(name))
                {
                    string invalid = SvcUtil.L3("Nombre de paquete no valido.", "Invalid package name.", "Nome de pacote inválido.");
                    return new OpResult(false, invalid);
                }
                kind = casks ? "--cask" : "--formula";
                target = " " + MacShell.Quote(name);
            }

            string command = $"{BrewCmd(brew)} {action} {kind}{target}";
            var r = await MacShell.RunAsync(command, progress, ct, timeoutMs).ConfigureAwait(false);
            if (!r.Success && NeedsSudo(r.Output))
            {
                OmegaLog.Write("[MacStore] brew pide sudo por la cask; reintento elevado del mismo comando");
                r = await MacShell.RunElevatedAsync(command, progress, ct, timeoutMs).ConfigureAwait(false);
            }

            if (r.Success)
            {
                OmegaLog.Write($"[MacStore] {action} fin: ok");
                return new OpResult(true, MacLoc.L("Run_Ok"), Tail(r.Output, 10));
            }
            OmegaLog.Write($"[MacStore] {action} fin: fallo ({r.ExitCode})");
            return new OpResult(false, string.Format(MacLoc.L("Run_Fail"), r.ExitCode), Tail(r.Output, 10));
        }
        catch (Exception ex)
        {
            OmegaLog.Exception($"MacStore.{action}", ex);
            return new OpResult(false, ex.Message);
        }
    }

    // ------------------------------------------------------------- utilidades

    /// <summary>
    /// Resuelve brew: PATH heredado o rutas tipicas (una app GUI no hereda el
    /// PATH del terminal, donde suele vivir brew).
    /// </summary>
    private static string? ResolveBrewPath()
    {
        if (MacShell.CommandExists("brew"))
            return MacShell.RunSync("command -v brew", 4_000).Output.Trim() is { Length: > 0 } path ? path : "brew";
        foreach (string candidate in BrewPaths)
        {
            if (File.Exists(candidate)) return candidate;
        }
        return null;
    }

    private static string BrewCmd(string brewPath) => MacShell.Quote(brewPath);

    /// <summary>Nombres de brew: letras, digitos, @ / _ . + - (taps incluidos).</summary>
    private static bool IsValidPackageName(string name) =>
        Regex.IsMatch(name, @"^[A-Za-z0-9@/_.+-]+$");

    /// <summary>Algunas casks lanzan su propio sudo dentro del script.</summary>
    private static bool NeedsSudo(string output) =>
        output.Contains("requires sudo", StringComparison.OrdinalIgnoreCase) ||
        output.Contains("must be run as root", StringComparison.OrdinalIgnoreCase) ||
        output.Contains("sudo access", StringComparison.OrdinalIgnoreCase) ||
        output.Contains("Password:", StringComparison.Ordinal);

    private static string Tail(string text, int lines)
    {
        var parts = text.Split('\n').Select(p => p.TrimEnd('\r')).Where(p => p.Length > 0).ToList();
        return string.Join('\n', parts.TakeLast(lines));
    }
}
