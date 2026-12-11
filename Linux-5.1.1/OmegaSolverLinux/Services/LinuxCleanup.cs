using System.Globalization;
using System.Text;
using OmegaSolver.Core;

namespace OmegaSolver.Services;

/// <summary>
/// Limpieza real de Linux: port de CleanupEngine/CleanupTargets de la V5 Windows
/// y de MacCleanup de la beta macOS. Recorrido manual a mano (nunca
/// RecurseSubdirectories: puede entrar en enlaces y borrar fuera del destino),
/// try/catch por archivo, bytes contados ANTES de borrar y las carpetas de
/// navegador NUNCA enteras (solo Cache/*). Los destinos de sistema (/var/cache,
/// /var/log, journal) se limpian con un script bash minimo ejecutado UNA sola vez
/// via pkexec/sudo. Comandos nativos del gestor de paquetes (apt-get clean,
/// dnf clean, pacman -Sc, zypper clean) solo si existen.
/// </summary>
public static class LinuxCleanup
{
    private enum CleanMode { UserCache, Trash, PkgCache, SystemLog, Journal }

    private sealed record CleanTarget(string Label, string Path, CleanMode Mode, bool DeepOnly);

    // ------------------------------------------------------------------ API

    /// <summary>Purga de memoria: sync + drop_caches (elevado). Reversible: la cache se relee del disco.</summary>
    public static async Task<OpResult> PurgeMemoryAsync(IProgress<string>? progress = null, CancellationToken ct = default)
    {
        OmegaLog.Write("[LinuxCleanup] PurgeMemoryAsync inicio");
        try
        {
            progress?.Report("sync...");
            await LinuxShell.RunAsync("sync", progress, ct, 120_000).ConfigureAwait(false);

            var r = await LinuxShell.RunElevatedAsync("sync && echo 3 > /proc/sys/vm/drop_caches", progress, ct, 120_000)
                .ConfigureAwait(false);
            if (r.Success)
            {
                OmegaLog.Write("[LinuxCleanup] PurgeMemoryAsync fin: ok");
                return new OpResult(true, LinuxLoc.L("Run_Ok"),
                    SvcUtil.L3("sync + drop_caches aplicado (la memoria de cache se relee del disco cuando hace falta).",
                               "sync + drop_caches applied (disk-cache memory is re-read from disk when needed).",
                               "sync + drop_caches aplicado (a memória de cache é relida do disco quando necessário)."));
            }
            OmegaLog.Write($"[LinuxCleanup] PurgeMemoryAsync fin: fallo ({r.ExitCode}) {r.Output.Trim()}");
            return new OpResult(false, string.Format(LinuxLoc.L("Run_Fail"), r.ExitCode), r.Output.Trim());
        }
        catch (Exception ex)
        {
            OmegaLog.Exception("LinuxCleanup.PurgeMemoryAsync", ex);
            return new OpResult(false, ex.Message);
        }
    }

    /// <summary>Flush de DNS: resolvectl (systemd-resolved) / systemd-resolve / nscd / dnsmasq.</summary>
    public static async Task<OpResult> FlushDnsAsync(IProgress<string>? progress = null, CancellationToken ct = default)
    {
        OmegaLog.Write("[LinuxCleanup] FlushDnsAsync inicio");
        try
        {
            // 1) systemd-resolved (Ubuntu/Fedora y cualquier distro systemd moderna).
            if (LinuxShell.CommandExists("resolvectl"))
            {
                var r = await LinuxShell.RunAsync("resolvectl flush-caches", progress, ct, 30_000).ConfigureAwait(false);
                if (r.Success)
                {
                    OmegaLog.Write("[LinuxCleanup] FlushDnsAsync fin: ok (resolvectl)");
                    return new OpResult(true, LinuxLoc.L("Run_Ok"), "systemd-resolved (resolvectl flush-caches)");
                }
            }
            if (LinuxShell.CommandExists("systemd-resolve"))
            {
                var r = await LinuxShell.RunAsync("systemd-resolve --flush-caches", progress, ct, 30_000).ConfigureAwait(false);
                if (r.Success)
                {
                    OmegaLog.Write("[LinuxCleanup] FlushDnsAsync fin: ok (systemd-resolve)");
                    return new OpResult(true, LinuxLoc.L("Run_Ok"), "systemd-resolved (systemd-resolve --flush-caches)");
                }
            }

            // 2) nscd (Debian antiguo, openSUSE).
            if (LinuxShell.CommandExists("nscd"))
            {
                var r = await LinuxShell.RunElevatedAsync("nscd -i hosts", progress, ct, 60_000).ConfigureAwait(false);
                if (r.Success)
                {
                    OmegaLog.Write("[LinuxCleanup] FlushDnsAsync fin: ok (nscd)");
                    return new OpResult(true, LinuxLoc.L("Run_Ok"), "nscd -i hosts");
                }
            }

            // 3) dnsmasq local.
            if (LinuxShell.CommandExists("killall") && LinuxShell.RunSync("pgrep -x dnsmasq", 5_000).Success)
            {
                var r = await LinuxShell.RunElevatedAsync("killall -HUP dnsmasq", progress, ct, 60_000).ConfigureAwait(false);
                if (r.Success)
                {
                    OmegaLog.Write("[LinuxCleanup] FlushDnsAsync fin: ok (dnsmasq)");
                    return new OpResult(true, LinuxLoc.L("Run_Ok"), "dnsmasq (killall -HUP)");
                }
            }

            string none = SvcUtil.L3(
                "No hay una cache DNS reconocible (systemd-resolved/nscd/dnsmasq no encontrados): nada que vaciar.",
                "No recognizable DNS cache (systemd-resolved/nscd/dnsmasq not found): nothing to flush.",
                "Nenhuma cache DNS reconhecível (systemd-resolved/nscd/dnsmasq não encontrados): nada para limpar.");
            OmegaLog.Write("[LinuxCleanup] FlushDnsAsync fin: sin cache reconocible");
            return new OpResult(true, none);
        }
        catch (Exception ex)
        {
            OmegaLog.Exception("LinuxCleanup.FlushDnsAsync", ex);
            return new OpResult(false, ex.Message);
        }
    }

    /// <summary>Reinicio del stack de red con nmcli (NetworkManager); si no existe, flush DNS informativo.</summary>
    public static async Task<OpResult> ResetNetworkAsync(IProgress<string>? progress = null, CancellationToken ct = default)
    {
        OmegaLog.Write("[LinuxCleanup] ResetNetworkAsync inicio");
        try
        {
            if (!LinuxShell.CommandExists("nmcli"))
            {
                string noNm = SvcUtil.L3(
                    "NetworkManager (nmcli) no esta activo: la beta no reinicia la red en otros gestores (wpa_supplicant/systemd-networkd) por seguridad. Flush DNS disponible aparte.",
                    "NetworkManager (nmcli) is not active: the beta does not restart the network on other managers (wpa_supplicant/systemd-networkd) for safety. DNS flush available separately.",
                    "O NetworkManager (nmcli) não está ativo: a beta não reinicia a rede em outros gerenciadores (wpa_supplicant/systemd-networkd) por segurança. Flush de DNS disponível à parte.");
                OmegaLog.Write("[LinuxCleanup] ResetNetworkAsync fin: sin NetworkManager");
                return new OpResult(false, noNm);
            }

            var off = await LinuxShell.RunElevatedAsync("nmcli networking off", progress, ct, 60_000).ConfigureAwait(false);
            if (!off.Success)
            {
                OmegaLog.Write($"[LinuxCleanup] ResetNetworkAsync fin: fallo off ({off.ExitCode})");
                return new OpResult(false, string.Format(LinuxLoc.L("Run_Fail"), off.ExitCode), off.Output.Trim());
            }
            await Task.Delay(1500, ct).ConfigureAwait(false);
            var on = await LinuxShell.RunElevatedAsync("nmcli networking on", progress, ct, 60_000).ConfigureAwait(false);

            var dns = await FlushDnsAsync(progress, ct).ConfigureAwait(false);
            bool ok = on.Success;
            OmegaLog.Write($"[LinuxCleanup] ResetNetworkAsync fin: ok={ok}");
            return ok
                ? new OpResult(true, LinuxLoc.L("Run_Ok"), "nmcli networking off/on + " + dns.Message)
                : new OpResult(false, string.Format(LinuxLoc.L("Run_Fail"), on.ExitCode), on.Output.Trim());
        }
        catch (Exception ex)
        {
            OmegaLog.Exception("LinuxCleanup.ResetNetworkAsync", ex);
            return new OpResult(false, ex.Message);
        }
    }

    /// <summary>~/.local/share/Trash: medicion y vaciado con conteo real.</summary>
    public static Task<(int Files, long Bytes)> MeasureTrashAsync()
    {
        return Task.Run(() =>
        {
            try
            {
                string trash = Path.Combine(LinuxPaths.Home, ".local", "share", "Trash");
                var (files, bytes, _) = MeasureTree(trash, pruneRoots: null, CancellationToken.None);
                OmegaLog.Write($"[LinuxCleanup] MeasureTrashAsync: {files} archivos, {SvcUtil.Bytes(bytes)}");
                return (files, bytes);
            }
            catch (Exception ex)
            {
                OmegaLog.Exception("LinuxCleanup.MeasureTrashAsync", ex);
                return (0, 0L);
            }
        });
    }

    public static async Task<OpResult> EmptyTrashAsync(IProgress<string>? progress = null, CancellationToken ct = default)
    {
        OmegaLog.Write("[LinuxCleanup] EmptyTrashAsync inicio");
        try
        {
            string trash = Path.Combine(LinuxPaths.Home, ".local", "share", "Trash");
            if (!Directory.Exists(trash))
                return new OpResult(true, LinuxLoc.L("Beta_Revert_Empty"));

            var (files, bytes, skipped) = DeleteTreeContents(trash, pruneRoots: null, progress, ct,
                SvcUtil.L3("Papelera", "Trash", "Lixeira"));
            OmegaLog.Write($"[LinuxCleanup] EmptyTrashAsync fin: {files} archivos, {SvcUtil.Bytes(bytes)} (saltados {skipped})");
            return new OpResult(true, string.Format(LinuxLoc.L("Beta_Cleanup_Report"), files, SvcUtil.Bytes(bytes)));
        }
        catch (Exception ex)
        {
            OmegaLog.Exception("LinuxCleanup.EmptyTrashAsync", ex);
            return new OpResult(false, ex.Message);
        }
    }

    /// <summary>Limpieza real con reporte: caches de usuario/sistema, logs, papelera, navegadores, dev.</summary>
    public static async Task<(List<CleanItem> Items, long TotalBytes)> CleanAsync(bool deep, bool includeTrash,
        IProgress<string>? progress = null, CancellationToken ct = default)
    {
        OmegaLog.Write($"[LinuxCleanup] CleanAsync inicio (deep={deep}, trash={includeTrash})");
        var items = new List<CleanItem>();
        long totalBytes = 0;
        try
        {
            var prunedRoots = new HashSet<string>(StringComparer.Ordinal);
            var targets = BuildTargets(deep, includeTrash, prunedRoots);

            foreach (var target in targets)
            {
                ct.ThrowIfCancellationRequested();
                if (target.Mode != CleanMode.PkgCache && target.Mode != CleanMode.Journal &&
                    !Directory.Exists(target.Path)) continue;
                progress?.Report(target.Label + "...");
                OmegaLog.Write($"[LinuxCleanup] Destino: {target.Label} -> {target.Path}");

                int files, skipped;
                long bytes;

                try
                {
                    switch (target.Mode)
                    {
                        case CleanMode.PkgCache:
                            (files, bytes, skipped) = await CleanPackageCacheAsync(target.Label, progress, ct).ConfigureAwait(false);
                            break;

                        case CleanMode.SystemLog:
                            (files, bytes, skipped) = await CleanSystemLogAsync(target.Path, target.Label, progress, ct).ConfigureAwait(false);
                            break;

                        case CleanMode.Journal:
                            (files, bytes, skipped) = await CleanJournalAsync(progress, ct).ConfigureAwait(false);
                            break;

                        default: // UserCache y Trash: borrado en proceso (sin elevacion)
                            (files, bytes, skipped) = DeleteTreeContents(target.Path, PruneSetFor(target.Path, prunedRoots), progress, ct, target.Label);
                            break;
                    }
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex)
                {
                    OmegaLog.Exception($"[LinuxCleanup.CleanAsync({target.Label})", ex);
                    files = 0; bytes = 0; skipped = 0;
                }

                items.Add(new CleanItem(target.Label, files, bytes));
                totalBytes += bytes;
                progress?.Report($"{target.Label}: {files} {SvcUtil.Word("archivos", "files", "arquivos")}, {SvcUtil.Bytes(bytes)}.");
            }

            if (deep)
            {
                // La limpieza deep tambien vacia la cache DNS y el journal.
                var dns = await FlushDnsAsync(progress, ct).ConfigureAwait(false);
                OmegaLog.Write($"[LinuxCleanup] Deep DNS flush: ok={dns.Ok}");
            }

            OmegaLog.Write($"[LinuxCleanup] CleanAsync fin: {items.Count} destinos, {SvcUtil.Bytes(totalBytes)} liberados");
            return (items, totalBytes);
        }
        catch (OperationCanceledException)
        {
            OmegaLog.Write("[LinuxCleanup] CleanAsync cancelado");
            return (items, totalBytes);
        }
        catch (Exception ex)
        {
            OmegaLog.Exception("LinuxCleanup.CleanAsync", ex);
            return (items, totalBytes);
        }
    }

    /// <summary>Vista previa de lo que se limpiaria (etiqueta, ruta, archivos, bytes).</summary>
    public static Task<List<CleanupPreviewItem>> PreviewAsync(bool deep, IProgress<string>? progress = null, CancellationToken ct = default)
    {
        return Task.Run(() =>
        {
            OmegaLog.Write($"[LinuxCleanup] PreviewAsync inicio (deep={deep})");
            var preview = new List<CleanupPreviewItem>();
            try
            {
                var prunedRoots = new HashSet<string>(StringComparer.Ordinal);
                foreach (var target in BuildTargets(deep, includeTrash: true, prunedRoots))
                {
                    ct.ThrowIfCancellationRequested();
                    if (target.Mode == CleanMode.PkgCache || target.Mode == CleanMode.Journal)
                    {
                        preview.Add(new CleanupPreviewItem(target.Label, target.Path, 0, 0));
                        continue;
                    }
                    if (!Directory.Exists(target.Path)) continue;
                    progress?.Report(target.Label + "...");
                    int files = 0;
                    long bytes = 0;
                    try
                    {
                        if (target.Mode == CleanMode.SystemLog)
                        {
                            (files, bytes) = MeasureSystemLog(target.Path);
                        }
                        else
                        {
                            (files, bytes, _) = MeasureTree(target.Path, PruneSetFor(target.Path, prunedRoots), ct);
                        }
                    }
                    catch (Exception ex)
                    {
                        OmegaLog.Exception($"LinuxCleanup.PreviewAsync({target.Label})", ex);
                    }
                    preview.Add(new CleanupPreviewItem(target.Label, target.Path, files, bytes));
                }
                OmegaLog.Write($"[LinuxCleanup] PreviewAsync fin: {preview.Count} destinos");
                return preview;
            }
            catch (Exception ex)
            {
                OmegaLog.Exception("LinuxCleanup.PreviewAsync", ex);
                return preview;
            }
        }, ct);
    }

    // ------------------------------------------------------------- destinos

    private static List<CleanTarget> BuildTargets(bool deep, bool includeTrash, HashSet<string> prunedRoots)
    {
        var targets = new List<CleanTarget>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        string home = LinuxPaths.Home;
        string cache = Path.Combine(home, ".cache");

        void Add(string path, string label, CleanMode mode, bool deepOnly)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(path)) return;
                if (mode != CleanMode.PkgCache && mode != CleanMode.Journal && !Directory.Exists(path)) return;
                string full = Path.GetFullPath(path).TrimEnd('/');
                if (full.Length < 4 || !seen.Add(full)) return; // nunca raices del sistema
                targets.Add(new CleanTarget(label, full, mode, deepOnly));
            }
            catch { }
        }

        // Navegadores primero: sus arboles completos quedan EXCLUIDOS del
        // barrido general de ~/.cache para no tocar nunca perfiles.
        PruneRoot(prunedRoots, Path.Combine(cache, "google-chrome"));
        PruneRoot(prunedRoots, Path.Combine(cache, "chromium"));
        PruneRoot(prunedRoots, Path.Combine(cache, "google-chrome-beta"));
        PruneRoot(prunedRoots, Path.Combine(cache, "microsoft-edge"));
        PruneRoot(prunedRoots, Path.Combine(cache, "BraveSoftware"));
        PruneRoot(prunedRoots, Path.Combine(cache, "vivaldi"));
        PruneRoot(prunedRoots, Path.Combine(cache, "opera"));
        PruneRoot(prunedRoots, Path.Combine(cache, "mozilla"));
        AddBrowserCaches(Add, home, prunedRoots);

        Add(cache, SvcUtil.L3("Cachés de usuario (~/.cache)", "User caches (~/.cache)", "Caches do usuário (~/.cache)"),
            CleanMode.UserCache, deepOnly: false);

        Add(Path.Combine(cache, "thumbnails"),
            SvcUtil.L3("Miniaturas", "Thumbnails", "Miniaturas"),
            CleanMode.UserCache, deepOnly: false);

        // Restos de desarrollo si existen (solo en deep: pueden tardar en regenerarse).
        Add(Path.Combine(cache, "go-build"), "Go build cache", CleanMode.UserCache, deepOnly: true);
        Add(Path.Combine(cache, "pip"), "pip cache", CleanMode.UserCache, deepOnly: true);
        Add(Path.Combine(home, ".npm", "_cacache"), "npm cache", CleanMode.UserCache, deepOnly: true);
        Add(Path.Combine(cache, "yarn"), "yarn cache", CleanMode.UserCache, deepOnly: true);
        Add(Path.Combine(home, ".cargo", "registry", "cache"), "cargo registry cache", CleanMode.UserCache, deepOnly: true);
        Add(Path.Combine(home, ".gradle", "caches"), "gradle caches", CleanMode.UserCache, deepOnly: true);
        Add(Path.Combine(cache, "ms-playwright"), "playwright browsers", CleanMode.UserCache, deepOnly: true);

        // Papelera XDG.
        if (includeTrash)
            Add(Path.Combine(home, ".local", "share", "Trash"),
                SvcUtil.L3("Papelera", "Trash", "Lixeira"),
                CleanMode.Trash, deepOnly: false);

        // Cache del gestor de paquetes: comando NATIVO de la distro (elevado).
        Add("/var/cache", PkgCacheLabel(), CleanMode.PkgCache, deepOnly: false);

        // Logs antiguos de /var/log (*.log *.gz > 7 dias) + journal (elevados).
        Add("/var/log",
            SvcUtil.L3("Logs del sistema (antiguos, requiere permiso)", "System logs (old, needs permission)", "Logs do sistema (antigos, requer permissão)"),
            CleanMode.SystemLog, deepOnly: false);

        Add("", SvcUtil.L3("Journal de systemd (mas de 7 días, requiere permiso)",
                "systemd journal (older than 7 days, needs permission)",
                "Journal do systemd (mais de 7 dias, requer permissão)"),
            CleanMode.Journal, deepOnly: false);

        return deep ? targets : targets.Where(t => !t.DeepOnly).ToList();
    }

    private static string PkgCacheLabel()
    {
        if (LinuxShell.CommandExists("apt-get"))
            return SvcUtil.L3("Caché de paquetes apt (requiere permiso)", "apt package cache (needs permission)", "Cache de pacotes apt (requer permissão)");
        if (LinuxShell.CommandExists("dnf") || LinuxShell.CommandExists("dnf5"))
            return SvcUtil.L3("Caché de paquetes dnf (requiere permiso)", "dnf package cache (needs permission)", "Cache de pacotes dnf (requer permissão)");
        if (LinuxShell.CommandExists("pacman"))
            return SvcUtil.L3("Caché de paquetes pacman (requiere permiso)", "pacman package cache (needs permission)", "Cache de pacotes pacman (requer permissão)");
        if (LinuxShell.CommandExists("zypper"))
            return SvcUtil.L3("Caché de paquetes zypper (requiere permiso)", "zypper package cache (needs permission)", "Cache de pacotes zypper (requer permissão)");
        return SvcUtil.L3("Caché de paquetes (requiere permiso)", "Package cache (needs permission)", "Cache de pacotes (requer permissão)");
    }

    private static void PruneRoot(HashSet<string> roots, string path)
    {
        try
        {
            if (Directory.Exists(path))
                roots.Add(Path.GetFullPath(path).TrimEnd('/'));
        }
        catch { }
    }

    /// <summary>
    /// Solo carpetas de cache de cada perfil. NUNCA se toca el perfil completo:
    /// ahi viven marcadores, historial, sesiones y contrasenas.
    /// </summary>
    private static void AddBrowserCaches(Action<string, string, CleanMode, bool> add, string home, HashSet<string> prunedRoots)
    {
        void AddChromium(string userData, string name)
        {
            try
            {
                if (!Directory.Exists(userData)) return;
                string[] skipProfiles = { "System Profile", "Guest Profile", "Snapshots", "Crashpad", "ShaderCache", "GraphiteDawnCache", "GraphiteDriverCache" };
                string[] caches = { "Cache", "Code Cache", "GPUCache", "DawnCache", "ShaderCache" };
                foreach (string profilePath in Directory.EnumerateDirectories(userData))
                {
                    string profile = Path.GetFileName(profilePath);
                    if (skipProfiles.Contains(profile)) continue;
                    // Los navegadores Chromium guardan perfiles aqui y caches planas tambien.
                    foreach (string cacheName in caches)
                    {
                        string path = Path.Combine(profilePath, cacheName);
                        if (!Directory.Exists(path)) continue;
                        string label = SvcUtil.L3(
                            $"Cache de {name} ({profile}/{cacheName})",
                            $"{name} cache ({profile}/{cacheName})",
                            $"Cache do {name} ({profile}/{cacheName})");
                        add(path, label, CleanMode.UserCache, false);
                        PruneRoot(prunedRoots, path);
                    }
                }
            }
            catch { }
        }

        string cache = Path.Combine(home, ".cache");
        AddChromium(Path.Combine(cache, "google-chrome"), "Chrome");
        AddChromium(Path.Combine(cache, "chromium"), "Chromium");
        AddChromium(Path.Combine(cache, "microsoft-edge"), "Edge");
        AddChromium(Path.Combine(cache, "BraveSoftware", "Brave-Browser"), "Brave");
        AddChromium(Path.Combine(cache, "vivaldi"), "Vivaldi");
        AddChromium(Path.Combine(cache, "opera"), "Opera");

        // Firefox: solo carpetas de cache por perfil.
        try
        {
            string profiles = Path.Combine(cache, "mozilla", "firefox");
            string[] caches = { "cache2", "startupCache", "shader-cache", "thumbnails" };
            if (Directory.Exists(profiles))
            {
                foreach (string profilePath in Directory.EnumerateDirectories(profiles))
                {
                    string profile = Path.GetFileName(profilePath);
                    foreach (string cacheName in caches)
                    {
                        string path = Path.Combine(profilePath, cacheName);
                        if (!Directory.Exists(path)) continue;
                        string label = SvcUtil.L3(
                            $"Cache de Firefox ({profile}/{cacheName})",
                            $"Firefox cache ({profile}/{cacheName})",
                            $"Cache do Firefox ({profile}/{cacheName})");
                        add(path, label, CleanMode.UserCache, false);
                        PruneRoot(prunedRoots, path);
                    }
                }
            }
        }
        catch { }
    }

    private static bool IsUnderAnyRoot(string path, HashSet<string> roots)
    {
        foreach (string root in roots)
        {
            if (path.StartsWith(root + '/', StringComparison.Ordinal))
                return true;
        }
        return false;
    }

    /// <summary>
    /// El prune existe para que el barrido general de ~/.cache no toque los
    /// arboles de navegadores. Si el destino ES una de esas carpetas (o vive
    /// dentro), su propio arbol se limpia completo: prune null.
    /// </summary>
    private static HashSet<string>? PruneSetFor(string targetPath, HashSet<string> prunedRoots) =>
        prunedRoots.Contains(targetPath) || IsUnderAnyRoot(targetPath, prunedRoots) ? null : prunedRoots;

    // ------------------------------------------- borrado en proceso (port V5)

    /// <summary>
    /// Port exacto de CleanupEngine: recorrido manual con pila, sin seguir
    /// enlaces simbolicos, try/catch por archivo y bytes contados ANTES de borrar.
    /// Devuelve (archivos, bytes, saltados). La carpeta raiz y sus hijas directas
    /// se conservan (las apps esperan recrearlas).
    /// </summary>
    private static (int Files, long Bytes, int Skipped) DeleteTreeContents(
        string root, HashSet<string>? pruneRoots, IProgress<string>? progress, CancellationToken ct, string label)
    {
        int files = 0, skipped = 0;
        long bytes = 0;
        var dirs = new List<string>();
        var stack = new Stack<string>();
        stack.Push(root);
        int processed = 0;

        while (stack.Count > 0)
        {
            ct.ThrowIfCancellationRequested();
            string current = stack.Pop();
            if (pruneRoots is not null &&
                !string.Equals(current, root, StringComparison.Ordinal) &&
                IsUnderAnyRoot(current, pruneRoots))
                continue;

            IEnumerable<FileSystemInfo> entries;
            try { entries = new DirectoryInfo(current).EnumerateFileSystemInfos(); }
            catch { continue; } // sin permiso para listar: se omite

            foreach (var entry in entries)
            {
                ct.ThrowIfCancellationRequested();
                string full;
                try { full = entry.FullName; } catch { continue; }
                if (Protected(full)) { skipped++; continue; }
                if (pruneRoots is not null && IsUnderAnyRoot(full, pruneRoots)) { skipped++; continue; }
                if (!full.StartsWith(root + '/', StringComparison.Ordinal) && full != root)
                    continue; // nunca fuera del destino

                if (entry is DirectoryInfo dir)
                {
                    // Enlaces simbolicos: no seguirlos nunca.
                    if (!string.IsNullOrEmpty(dir.LinkTarget)) { skipped++; continue; }
                    dirs.Add(full);
                    stack.Push(full);
                }
                else
                {
                    if (!string.IsNullOrEmpty(entry.LinkTarget)) { skipped++; continue; }
                    long size = 0;
                    try { size = ((FileInfo)entry).Length; } catch { }
                    try { entry.Delete(); files++; bytes += size; }
                    catch { skipped++; }

                    processed++;
                    if (processed % 250 == 0)
                        progress?.Report($"{label}: {files} {SvcUtil.Word("archivos", "files", "arquivos")}, {SvcUtil.Bytes(bytes)}...");
                }
            }
        }

        // De lo mas profundo hacia arriba; solo carpetas quedadas vacias.
        foreach (string dir in dirs.OrderByDescending(d => d.Count(c => c == '/')))
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                if (Directory.Exists(dir) && !Directory.EnumerateFileSystemEntries(dir).Any())
                    Directory.Delete(dir, recursive: false);
            }
            catch { } // en uso: se deja para la proxima
        }

        return (files, bytes, skipped);
    }

    private static (int Files, long Bytes, int Skipped) MeasureTree(string root, HashSet<string>? pruneRoots, CancellationToken ct)
    {
        int files = 0;
        long bytes = 0;
        var stack = new Stack<string>();
        stack.Push(root);

        while (stack.Count > 0)
        {
            ct.ThrowIfCancellationRequested();
            string current = stack.Pop();
            if (pruneRoots is not null &&
                !string.Equals(current, root, StringComparison.Ordinal) &&
                IsUnderAnyRoot(current, pruneRoots))
                continue;

            IEnumerable<FileSystemInfo> entries;
            try { entries = new DirectoryInfo(current).EnumerateFileSystemInfos(); }
            catch { continue; }

            foreach (var entry in entries)
            {
                ct.ThrowIfCancellationRequested();
                string full;
                try { full = entry.FullName; } catch { continue; }
                if (Protected(full)) continue;
                if (pruneRoots is not null && IsUnderAnyRoot(full, pruneRoots)) continue;

                if (entry is DirectoryInfo dir)
                {
                    if (string.IsNullOrEmpty(dir.LinkTarget)) stack.Push(full);
                }
                else
                {
                    try { files++; bytes += ((FileInfo)entry).Length; } catch { }
                }
            }
        }
        return (files, bytes, 0);
    }

    /// <summary>Rutas que la beta NUNCA borra aunque esten dentro de un destino.</summary>
    private static bool Protected(string path)
    {
        try
        {
            string normalized = path.Replace('\\', '/').ToLowerInvariant();
            if (normalized.Contains("/omegasolver", StringComparison.Ordinal)) return true;
            if (normalized.Contains("/omega-", StringComparison.Ordinal)) return true;
            if (normalized.Contains("/.net/", StringComparison.Ordinal)) return true;
            return false;
        }
        catch { return true; }
    }

    // --------------------------------------- elevacion: paquetes, logs, journal

    /// <summary>Comando NATIVO de limpieza del gestor detectado (uno solo, el primero que exista).</summary>
    private static async Task<(int Files, long Bytes, int Skipped)> CleanPackageCacheAsync(
        string label, IProgress<string>? progress, CancellationToken ct)
    {
        string? cleanCommand = null;
        if (LinuxShell.CommandExists("apt-get")) cleanCommand = "apt-get clean";
        else if (LinuxShell.CommandExists("dnf")) cleanCommand = "dnf clean packages";
        else if (LinuxShell.CommandExists("dnf5")) cleanCommand = "dnf5 clean packages";
        else if (LinuxShell.CommandExists("pacman")) cleanCommand = "pacman -Sc --noconfirm";
        else if (LinuxShell.CommandExists("zypper")) cleanCommand = "zypper clean";
        else if (LinuxShell.CommandExists("apk")) cleanCommand = "apk cache clean";

        if (cleanCommand is null)
        {
            OmegaLog.Write("[LinuxCleanup] CleanPackageCache: sin gestor reconocido");
            return (0, 0, 0);
        }

        progress?.Report(label + ": " + cleanCommand);
        var before = DfFreeBytes("/var/cache");
        var r = await LinuxShell.RunElevatedAsync(cleanCommand, progress, ct, 300_000).ConfigureAwait(false);
        var after = DfFreeBytes("/var/cache");
        long freed = Math.Max(0, after - before);

        if (!r.Success)
        {
            OmegaLog.Write($"[LinuxCleanup] CleanPackageCache fallo ({r.ExitCode}): {r.Output.Trim()}");
            return (0, 0, 0);
        }
        OmegaLog.Write($"[LinuxCleanup] {label}: {cleanCommand} ok, liberados ~{SvcUtil.Bytes(freed)}");
        return (1, freed, 0);
    }

    /// <summary>Espacio libre de un punto de montaje via df -B1 (para medir el efecto del clean).</summary>
    private static long DfFreeBytes(string mount)
    {
        try
        {
            var r = LinuxShell.RunSync($"df -B1 --output=avail {LinuxShell.Quote(mount)} 2>/dev/null | tail -n 1", 10_000);
            string t = r.Output.Trim();
            return long.TryParse(t, NumberStyles.Integer, CultureInfo.InvariantCulture, out long v) ? v : 0;
        }
        catch { return 0; }
    }

    private static (int Files, long Bytes) MeasureSystemLog(string root)
    {
        int files = 0;
        long bytes = 0;
        var limit = DateTime.UtcNow.AddDays(-7);
        var stack = new Stack<string>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            string current = stack.Pop();
            IEnumerable<FileSystemInfo> entries;
            try { entries = new DirectoryInfo(current).EnumerateFileSystemInfos(); }
            catch { continue; }

            foreach (var entry in entries)
            {
                if (entry is DirectoryInfo dir)
                {
                    if (string.IsNullOrEmpty(dir.LinkTarget)) stack.Push(entry.FullName);
                }
                else if (IsOldLogFile(entry.FullName, entry.LastWriteTimeUtc, limit))
                {
                    try { files++; bytes += ((FileInfo)entry).Length; } catch { }
                }
            }
        }
        return (files, bytes);
    }

    private static bool IsOldLogFile(string path, DateTime lastWriteUtc, DateTime limit) =>
        (path.EndsWith(".log", StringComparison.OrdinalIgnoreCase) ||
         path.EndsWith(".gz", StringComparison.OrdinalIgnoreCase) ||
         path.EndsWith(".old", StringComparison.OrdinalIgnoreCase)) && lastWriteUtc < limit;

    private static async Task<(int Files, long Bytes, int Skipped)> CleanSystemLogAsync(
        string root, string label, IProgress<string>? progress, CancellationToken ct)
    {
        var limit = DateTime.UtcNow.AddDays(-7);
        var candidates = new List<(string Path, long Size)>();
        var stack = new Stack<string>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            string current = stack.Pop();
            IEnumerable<FileSystemInfo> entries;
            try { entries = new DirectoryInfo(current).EnumerateFileSystemInfos(); }
            catch { continue; }

            foreach (var entry in entries)
            {
                if (entry is DirectoryInfo dir)
                {
                    if (string.IsNullOrEmpty(dir.LinkTarget)) stack.Push(entry.FullName);
                }
                else if (IsOldLogFile(entry.FullName, entry.LastWriteTimeUtc, limit))
                {
                    long size = 0;
                    try { size = ((FileInfo)entry).Length; } catch { }
                    candidates.Add((entry.FullName, size));
                }
            }
        }

        // Complemento en una sola pasada elevada: coredumps y /var/crash.
        var extraDirs = new[] { "/var/lib/systemd/coredump", "/var/crash" };

        return await ElevatedDeleteAsync(candidates, extraDirs, label, progress, ct).ConfigureAwait(false);
    }

    private static async Task<(int Files, long Bytes, int Skipped)> CleanJournalAsync(
        IProgress<string>? progress, CancellationToken ct)
    {
        if (!LinuxShell.CommandExists("journalctl"))
        {
            OmegaLog.Write("[LinuxCleanup] CleanJournal: sin journalctl (OpenRC/runit)");
            return (0, 0, 0);
        }

        progress?.Report("journalctl --vacuum-time=7d...");
        var r = await LinuxShell.RunElevatedAsync("journalctl --vacuum-time=7d 2>&1 | tail -n 5", progress, ct, 300_000)
            .ConfigureAwait(false);
        if (!r.Success)
        {
            OmegaLog.Write($"[LinuxCleanup] CleanJournal fallo ({r.ExitCode}): {r.Output.Trim()}");
            return (0, 0, 0);
        }
        OmegaLog.Write("[LinuxCleanup] CleanJournal ok (vacuum 7d)");
        return (1, 0, 0);
    }

    /// <summary>
    /// Borrado real con elevacion: UN solo pkexec/sudo ejecuta un script bash que
    /// borra archivo por archivo (rm -f) y reporta los bytes liberados por stdout
    /// (lineas OMEGAF &lt;size&gt;). Los bytes devueltos son los que de verdad se
    /// liberaron, no los estimados.
    /// </summary>
    private static async Task<(int Files, long Bytes, int Skipped)> ElevatedDeleteAsync(
        List<(string Path, long Size)> candidates, string[] extraDirsToEmpty, string label,
        IProgress<string>? progress, CancellationToken ct)
    {
        if (candidates.Count == 0 && extraDirsToEmpty.Length == 0) return (0, 0, 0);

        string work = LinuxPaths.StateDir;
        string tag = Guid.NewGuid().ToString("N")[..12];
        string listFile = Path.Combine(work, $"omega_clean_{tag}.list");
        string scriptFile = Path.Combine(work, $"omega_clean_{tag}.sh");

        const string script = """
            #!/bin/bash
            while IFS= read -r p; do
              [ -n "$p" ] || continue
              sz=$(stat -c %s -- "$p" 2>/dev/null || echo 0)
              if rm -f -- "$p" 2>/dev/null; then
                echo "OMEGAF ${sz:-0}"
              else
                echo "OMEGAX $p"
              fi
            done
            for d in "$@"; do
              if [ -d "$d" ]; then
                find -- "$d" -xdev -depth -mindepth 1 -maxdepth 1 -mtime +0 -exec rm -rf -- {} + 2>/dev/null
              fi
            done
            echo "OMEGADONE"
            """;

        try
        {
            await File.WriteAllTextAsync(listFile, string.Join('\n', candidates.Select(c => c.Path)) + "\n", new UTF8Encoding(false), ct).ConfigureAwait(false);
            await File.WriteAllTextAsync(scriptFile, script, new UTF8Encoding(false), ct).ConfigureAwait(false);

            string dirsArgs = extraDirsToEmpty.Length == 0 ? "" : " " + string.Join(' ', extraDirsToEmpty.Select(LinuxShell.Quote));
            string command = $"{LinuxShell.Bash} {LinuxShell.Quote(scriptFile)}{dirsArgs} < {LinuxShell.Quote(listFile)}";
            progress?.Report(label + ": " + SvcUtil.L3("solicitando permisos de administrador...", "requesting administrator permission...", "solicitando permissão de administrador..."));

            var r = await LinuxShell.RunElevatedAsync(command, null, ct, 600_000).ConfigureAwait(false);

            int files = 0, skipped = 0;
            long bytes = 0;
            foreach (string line in r.Output.Split('\n'))
            {
                string t = line.Trim();
                if (t.StartsWith("OMEGAF ", StringComparison.Ordinal) &&
                    long.TryParse(t["OMEGAF ".Length..].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out long sz))
                {
                    files++;
                    bytes += Math.Max(0, sz);
                }
                else if (t.StartsWith("OMEGAX", StringComparison.Ordinal))
                {
                    skipped++;
                }
            }

            if (!r.Success && files == 0)
            {
                OmegaLog.Write($"[LinuxCleanup] Elevacion sin resultado ({r.ExitCode}): {r.Output.Trim()}");
                return (0, 0, candidates.Count);
            }

            OmegaLog.Write($"[LinuxCleanup] {label}: {files} archivos borrados con elevacion, {SvcUtil.Bytes(bytes)} (saltados {skipped})");
            return (files, bytes, skipped);
        }
        finally
        {
            try { if (File.Exists(listFile)) File.Delete(listFile); } catch { }
            try { if (File.Exists(scriptFile)) File.Delete(scriptFile); } catch { }
        }
    }
}
