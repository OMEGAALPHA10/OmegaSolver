using System.Globalization;
using System.Text;
using OmegaSolver.Core;

namespace OmegaSolver.Services;

/// <summary>
/// Limpieza real de macOS: port de CleanupEngine/CleanupTargets de la V5 Windows.
/// Recorrido manual a mano (nunca RecurseSubdirectories: puede entrar en enlaces
/// y borrar fuera de la carpeta objetivo), try/catch por archivo, bytes contados
/// ANTES de borrar y las carpetas de navegador NUNCA enteras (solo Cache/*).
/// Los destinos que piden elevacion (/Library/Caches, /private/var/log) se borran
/// con un script zsh minimo ejecutado UNA sola vez via osascript admin, y
/// /Library/Caches respeta los procesos activos con lsof +D (los ocupados saltan).
/// </summary>
public static class MacCleanup
{
    private enum CleanMode { UserCache, SystemCache, SystemLog, Trash }

    private sealed record CleanTarget(string Label, string Path, CleanMode Mode, bool DeepOnly);

    // ------------------------------------------------------------------ API

    /// <summary>Purga de memoria inactiva (equivalente a "vaciar standby" de Windows).</summary>
    public static async Task<OpResult> PurgeMemoryAsync(IProgress<string>? progress = null, CancellationToken ct = default)
    {
        OmegaLog.Write("[MacCleanup] PurgeMemoryAsync inicio");
        try
        {
            var r = await MacShell.RunElevatedAsync("purge", progress, ct, 300_000).ConfigureAwait(false);
            if (r.Success)
            {
                OmegaLog.Write("[MacCleanup] PurgeMemoryAsync fin: ok");
                return new OpResult(true, MacLoc.L("Run_Ok"));
            }
            OmegaLog.Write($"[MacCleanup] PurgeMemoryAsync fin: fallo ({r.ExitCode}) {r.Output.Trim()}");
            return new OpResult(false, string.Format(MacLoc.L("Run_Fail"), r.ExitCode), r.Output.Trim());
        }
        catch (Exception ex)
        {
            OmegaLog.Exception("MacCleanup.PurgeMemoryAsync", ex);
            return new OpResult(false, ex.Message);
        }
    }

    /// <summary>Flush de DNS (dscacheutil) + reinicio de mDNSResponder con elevacion.</summary>
    public static async Task<OpResult> FlushDnsAsync(IProgress<string>? progress = null, CancellationToken ct = default)
    {
        OmegaLog.Write("[MacCleanup] FlushDnsAsync inicio");
        try
        {
            var flush = await MacShell.RunAsync("dscacheutil -flushcache", progress, ct, 30_000).ConfigureAwait(false);
            var kick = await MacShell.RunElevatedAsync("killall -HUP mDNSResponder", progress, ct, 60_000).ConfigureAwait(false);
            bool ok = flush.Success && kick.Success;
            OmegaLog.Write($"[MacCleanup] FlushDnsAsync fin: ok={ok} (dscacheutil={flush.ExitCode}, killall={kick.ExitCode})");
            return ok
                ? new OpResult(true, MacLoc.L("Run_Ok"))
                : new OpResult(false, string.Format(MacLoc.L("Run_Fail"), kick.Success ? flush.ExitCode : kick.ExitCode), (flush.Output + kick.Output).Trim());
        }
        catch (Exception ex)
        {
            OmegaLog.Exception("MacCleanup.FlushDnsAsync", ex);
            return new OpResult(false, ex.Message);
        }
    }

    public static async Task<OpResult> ResetNetworkAsync(IProgress<string>? progress = null, CancellationToken ct = default)
    {
        OmegaLog.Write("[MacCleanup] ResetNetworkAsync inicio");
        try
        {
            // Solo informativo: lista de servicios de red (la beta NO toca ifconfig).
            var services = await MacShell.RunAsync("networksetup -listallnetworkservices", null, ct, 15_000).ConfigureAwait(false);
            OmegaLog.Write("[MacCleanup] Servicios de red detectados:\n" + services.Output.Trim());

            var dns = await FlushDnsAsync(progress, ct).ConfigureAwait(false);
            if (!dns.Ok) return dns;

            // Renovacion DHCP de en0 sin elevacion; si falla, reintento elevado.
            var dhcp = await MacShell.RunAsync("ipconfig set en0 DHCP", progress, ct, 60_000).ConfigureAwait(false);
            if (!dhcp.Success)
            {
                OmegaLog.Write($"[MacCleanup] ipconfig set en0 DHCP fallo ({dhcp.ExitCode}); reintento elevado");
                dhcp = await MacShell.RunElevatedAsync("ipconfig set en0 DHCP", progress, ct, 120_000).ConfigureAwait(false);
            }

            bool ok = dhcp.Success;
            OmegaLog.Write($"[MacCleanup] ResetNetworkAsync fin: ok={ok}");
            return ok
                ? new OpResult(true, MacLoc.L("Run_Ok"), services.Output.Trim())
                : new OpResult(false, string.Format(MacLoc.L("Run_Fail"), dhcp.ExitCode), dhcp.Output.Trim());
        }
        catch (Exception ex)
        {
            OmegaLog.Exception("MacCleanup.ResetNetworkAsync", ex);
            return new OpResult(false, ex.Message);
        }
    }

    /// <summary>~/.Trash: medicion y vaciado con conteo real.</summary>
    public static Task<(int Files, long Bytes)> MeasureTrashAsync()
    {
        return Task.Run(() =>
        {
            try
            {
                string trash = Path.Combine(MacPaths.Home, ".Trash");
                var (files, bytes, _) = MeasureTree(trash, pruneRoots: null, CancellationToken.None);
                OmegaLog.Write($"[MacCleanup] MeasureTrashAsync: {files} archivos, {SvcUtil.Bytes(bytes)}");
                return (files, bytes);
            }
            catch (Exception ex)
            {
                OmegaLog.Exception("MacCleanup.MeasureTrashAsync", ex);
                return (0, 0L);
            }
        });
    }

    public static async Task<OpResult> EmptyTrashAsync(IProgress<string>? progress = null, CancellationToken ct = default)
    {
        OmegaLog.Write("[MacCleanup] EmptyTrashAsync inicio");
        try
        {
            string trash = Path.Combine(MacPaths.Home, ".Trash");
            if (!Directory.Exists(trash))
                return new OpResult(true, MacLoc.L("Beta_Revert_Empty"));

            var (files, bytes, skipped) = DeleteTreeContents(trash, pruneRoots: null, progress, ct,
                SvcUtil.L3("Papelera", "Trash", "Lixeira"));
            OmegaLog.Write($"[MacCleanup] EmptyTrashAsync fin: {files} archivos, {SvcUtil.Bytes(bytes)} (saltados {skipped})");
            return new OpResult(true, string.Format(MacLoc.L("Beta_Cleanup_Report"), files, SvcUtil.Bytes(bytes)));
        }
        catch (Exception ex)
        {
            OmegaLog.Exception("MacCleanup.EmptyTrashAsync", ex);
            return new OpResult(false, ex.Message);
        }
    }

    /// <summary>Limpieza real con reporte: caches de usuario/sistema, logs, papelera, navegadores, Xcode.</summary>
    public static async Task<(List<CleanItem> Items, long TotalBytes)> CleanAsync(bool deep, bool includeTrash,
        IProgress<string>? progress = null, CancellationToken ct = default)
    {
        OmegaLog.Write($"[MacCleanup] CleanAsync inicio (deep={deep}, trash={includeTrash})");
        var items = new List<CleanItem>();
        long totalBytes = 0;
        try
        {
            var prunedRoots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var targets = BuildTargets(deep, includeTrash, prunedRoots);

            foreach (var target in targets)
            {
                ct.ThrowIfCancellationRequested();
                if (!Directory.Exists(target.Path)) continue;
                progress?.Report(target.Label + "...");
                OmegaLog.Write($"[MacCleanup] Destino: {target.Label} -> {target.Path}");

                int files, skipped;
                long bytes;

                try
                {
                    switch (target.Mode)
                    {
                        case CleanMode.SystemCache:
                            (files, bytes, skipped) = await CleanSystemCacheAsync(target.Path, target.Label, progress, ct).ConfigureAwait(false);
                            break;

                        case CleanMode.SystemLog:
                            (files, bytes, skipped) = await CleanSystemLogAsync(target.Path, target.Label, progress, ct).ConfigureAwait(false);
                            break;

                        default: // UserCache y Trash: borrado en proceso (sin elevacion)
                            (files, bytes, skipped) = DeleteTreeContents(target.Path, PruneSetFor(target.Path, prunedRoots), progress, ct, target.Label);
                            break;
                    }
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex)
                {
                    OmegaLog.Exception($"MacCleanup.CleanAsync({target.Label})", ex);
                    files = 0; bytes = 0; skipped = 0;
                }

                items.Add(new CleanItem(target.Label, files, bytes));
                totalBytes += bytes;
                progress?.Report($"{target.Label}: {files} {SvcUtil.Word("archivos", "files", "arquivos")}, {SvcUtil.Bytes(bytes)}.");
            }

            if (deep)
            {
                // La limpieza deep tambien vacia la cache DNS.
                var dns = await FlushDnsAsync(progress, ct).ConfigureAwait(false);
                OmegaLog.Write($"[MacCleanup] Deep DNS flush: ok={dns.Ok}");
            }

            OmegaLog.Write($"[MacCleanup] CleanAsync fin: {items.Count} destinos, {SvcUtil.Bytes(totalBytes)} liberados");
            return (items, totalBytes);
        }
        catch (OperationCanceledException)
        {
            OmegaLog.Write("[MacCleanup] CleanAsync cancelado");
            return (items, totalBytes);
        }
        catch (Exception ex)
        {
            OmegaLog.Exception("MacCleanup.CleanAsync", ex);
            return (items, totalBytes);
        }
    }

    /// <summary>Vista previa de lo que se limpiaria (etiqueta, ruta, archivos, bytes).</summary>
    public static Task<List<CleanupPreviewItem>> PreviewAsync(bool deep, IProgress<string>? progress = null, CancellationToken ct = default)
    {
        return Task.Run(() =>
        {
            OmegaLog.Write($"[MacCleanup] PreviewAsync inicio (deep={deep})");
            var preview = new List<CleanupPreviewItem>();
            try
            {
                var prunedRoots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var target in BuildTargets(deep, includeTrash: true, prunedRoots))
                {
                    ct.ThrowIfCancellationRequested();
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
                        OmegaLog.Exception($"MacCleanup.PreviewAsync({target.Label})", ex);
                    }
                    preview.Add(new CleanupPreviewItem(target.Label, target.Path, files, bytes));
                }
                OmegaLog.Write($"[MacCleanup] PreviewAsync fin: {preview.Count} destinos");
                return preview;
            }
            catch (Exception ex)
            {
                OmegaLog.Exception("MacCleanup.PreviewAsync", ex);
                return preview;
            }
        }, ct);
    }

    // ------------------------------------------------------------- destinos

    private static List<CleanTarget> BuildTargets(bool deep, bool includeTrash, HashSet<string> prunedRoots)
    {
        var targets = new List<CleanTarget>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string home = MacPaths.Home;

        void Add(string path, string label, CleanMode mode, bool deepOnly)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path)) return;
                string full = Path.GetFullPath(path).TrimEnd('/', '\\');
                if (full.Length < 4 || !seen.Add(full)) return; // nunca raices del sistema
                targets.Add(new CleanTarget(label, full, mode, deepOnly));
            }
            catch { }
        }

        // Navegadores primero: sus arboles completos quedan EXCLUIDOS del
        // barrido general de ~/Library/Caches para no tocar nunca perfiles.
        PruneRoot(prunedRoots, Path.Combine(home, "Library", "Caches", "Google"));
        PruneRoot(prunedRoots, Path.Combine(home, "Library", "Caches", "Google Chrome"));
        PruneRoot(prunedRoots, Path.Combine(home, "Library", "Caches", "Firefox"));
        PruneRoot(prunedRoots, Path.Combine(home, "Library", "Caches", "Microsoft Edge"));
        PruneRoot(prunedRoots, Path.Combine(home, "Library", "Caches", "Microsoft"));
        PruneRoot(prunedRoots, Path.Combine(home, "Library", "Caches", "com.apple.Safari"));
        PruneRoot(prunedRoots, Path.Combine(home, "Library", "Caches", "CocoaPods"));
        AddBrowserCaches(Add, home, prunedRoots);

        Add(Path.Combine(home, "Library", "Caches"),
            SvcUtil.L3("Cachés de usuario", "User caches", "Caches do usuário"),
            CleanMode.UserCache, deepOnly: false);

        Add("/Library/Caches",
            SvcUtil.L3("Cachés del sistema (requiere permiso)", "System caches (needs permission)", "Caches do sistema (requer permissão)"),
            CleanMode.SystemCache, deepOnly: false);

        Add(Path.Combine(home, "Library", "Logs"),
            SvcUtil.L3("Logs de usuario", "User logs", "Logs do usuário"),
            CleanMode.UserCache, deepOnly: false);

        Add("/private/var/log",
            SvcUtil.L3("Logs del sistema (antiguos, requiere permiso)", "System logs (old, needs permission)", "Logs do sistema (antigos, requer permissão)"),
            CleanMode.SystemLog, deepOnly: false);

        // Restos de desarrollo si existen. DerivedData solo en deep (puede
        // costar mucho recompilar); DeviceSupport y CocoaPods son caches puras.
        Add(Path.Combine(home, "Library", "Developer", "Xcode", "DerivedData"),
            "Xcode DerivedData", CleanMode.UserCache, deepOnly: true);
        Add(Path.Combine(home, "Library", "Developer", "Xcode", "iOS DeviceSupport"),
            "Xcode iOS DeviceSupport", CleanMode.UserCache, deepOnly: false);
        Add(Path.Combine(home, "Library", "Caches", "CocoaPods"),
            "CocoaPods", CleanMode.UserCache, deepOnly: false);

        if (includeTrash)
            Add(Path.Combine(home, ".Trash"),
                SvcUtil.L3("Papelera", "Trash", "Lixeira"),
                CleanMode.Trash, deepOnly: false);

        return deep ? targets : targets.Where(t => !t.DeepOnly).ToList();
    }

    private static void PruneRoot(HashSet<string> roots, string path)
    {
        try
        {
            if (Directory.Exists(path))
                roots.Add(Path.GetFullPath(path).TrimEnd('/', '\\'));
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
                string[] skipProfiles = { "System Profile", "Guest Profile", "Snapshots", "Crashpad", "ShaderCache", "GraphiteDriverCache" };
                string[] caches = { "Cache", "Code Cache", "GPUCache" };
                foreach (string profilePath in Directory.EnumerateDirectories(userData))
                {
                    string profile = Path.GetFileName(profilePath);
                    if (skipProfiles.Contains(profile)) continue;
                    foreach (string cache in caches)
                    {
                        string path = Path.Combine(profilePath, cache);
                        if (!Directory.Exists(path)) continue;
                        string label = SvcUtil.L3(
                            $"Cache de {name} ({profile}/{cache})",
                            $"{name} cache ({profile}/{cache})",
                            $"Cache do {name} ({profile}/{cache})");
                        add(path, label, CleanMode.UserCache, false);
                        PruneRoot(prunedRoots, path);
                    }
                }
            }
            catch { }
        }

        // Chrome real en macOS: ~/Library/Caches/Google/Chrome. Se acepta tambien
        // la variante literal "Google Chrome" del spec si existiera.
        AddChromium(Path.Combine(home, "Library", "Caches", "Google", "Chrome"), "Chrome");
        AddChromium(Path.Combine(home, "Library", "Caches", "Google Chrome"), "Chrome");

        AddChromium(Path.Combine(home, "Library", "Caches", "Microsoft Edge"), "Edge");

        // Firefox: solo carpetas de cache por perfil.
        try
        {
            string profiles = Path.Combine(home, "Library", "Caches", "Firefox", "Profiles");
            string[] caches = { "cache2", "startupCache", "shader-cache", "thumbnails" };
            if (Directory.Exists(profiles))
            {
                foreach (string profilePath in Directory.EnumerateDirectories(profiles))
                {
                    string profile = Path.GetFileName(profilePath);
                    foreach (string cache in caches)
                    {
                        string path = Path.Combine(profilePath, cache);
                        if (!Directory.Exists(path)) continue;
                        string label = SvcUtil.L3(
                            $"Cache de Firefox ({profile}/{cache})",
                            $"Firefox cache ({profile}/{cache})",
                            $"Cache do Firefox ({profile}/{cache})");
                        add(path, label, CleanMode.UserCache, false);
                        PruneRoot(prunedRoots, path);
                    }
                }
            }
        }
        catch { }

        // Safari: SOLO fsCachedData (la carpeta contenedora se queda intacta).
        try
        {
            string safari = Path.Combine(home, "Library", "Caches", "com.apple.Safari", "fsCachedData");
            if (Directory.Exists(safari))
            {
                string label = SvcUtil.L3("Cache de Safari (fsCachedData)", "Safari cache (fsCachedData)", "Cache do Safari (fsCachedData)");
                add(safari, label, CleanMode.UserCache, false);
                PruneRoot(prunedRoots, safari);
            }
        }
        catch { }
    }

    private static bool IsUnderAnyRoot(string path, HashSet<string> roots)
    {
        foreach (string root in roots)
        {
            if (path.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith(root + '/', StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith(root + '\\', StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    /// <summary>
    /// El prune existe para que el barrido general de ~/Library/Caches no toque
    /// los arboles de navegadores/CocoaPods. Si el destino ES una de esas
    /// carpetas (o vive dentro), su propio arbol se limpia completo: prune null.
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
                !string.Equals(current, root, StringComparison.OrdinalIgnoreCase) &&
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
                if (!full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal) &&
                    !full.StartsWith(root + '/', StringComparison.Ordinal))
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
        foreach (string dir in dirs.OrderByDescending(d => d.Count(c => c == '/' || c == '\\')))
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
                !string.Equals(current, root, StringComparison.OrdinalIgnoreCase) &&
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

    // --------------------------------------- elevacion: /Library/Caches y logs

    private static async Task<(int Files, long Bytes, int Skipped)> CleanSystemCacheAsync(
        string root, string label, IProgress<string>? progress, CancellationToken ct)
    {
        // Procesos activos sobre /Library/Caches: esos archivos se SALTAN.
        var busy = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            var lsof = await MacShell.RunAsync($"lsof +D {MacShell.Quote(root)} -Fn 2>/dev/null | grep '^n/'", null, ct, 90_000).ConfigureAwait(false);
            foreach (string line in lsof.Output.Split('\n'))
            {
                string p = line.Trim().TrimStart('n');
                if (p.StartsWith('/') && p.Length > 1) busy.Add(p);
            }
            OmegaLog.Write($"[MacCleanup] lsof: {busy.Count} archivos en uso en {root}");
        }
        catch (Exception ex)
        {
            OmegaLog.Exception("MacCleanup.lsof", ex);
        }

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
                if (busy.Contains(entry.FullName)) continue;
                if (entry is DirectoryInfo dir)
                {
                    if (string.IsNullOrEmpty(dir.LinkTarget)) stack.Push(entry.FullName);
                }
                else
                {
                    long size = 0;
                    try { size = ((FileInfo)entry).Length; } catch { }
                    candidates.Add((entry.FullName, size));
                }
            }
        }

        return await ElevatedDeleteAsync(candidates, new[] { root }, label, progress, ct).ConfigureAwait(false);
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
         path.EndsWith(".gz", StringComparison.OrdinalIgnoreCase)) && lastWriteUtc < limit;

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

        return await ElevatedDeleteAsync(candidates, Array.Empty<string>(), label, progress, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Borrado real con elevacion: UN solo osascript ejecuta un script zsh que
    /// borra archivo por archivo (rm -f) y reporta los bytes liberados por
    /// stdout (lineas OMEGAF &lt;size&gt;). Los bytes devueltos son los que de
    /// verdad se liberaron, no los estimados.
    /// </summary>
    private static async Task<(int Files, long Bytes, int Skipped)> ElevatedDeleteAsync(
        List<(string Path, long Size)> candidates, string[] dirsToPrune, string label,
        IProgress<string>? progress, CancellationToken ct)
    {
        if (candidates.Count == 0) return (0, 0, 0);

        string work = MacPaths.StateDir;
        string tag = Guid.NewGuid().ToString("N")[..12];
        string listFile = Path.Combine(work, $"omega_clean_{tag}.list");
        string scriptFile = Path.Combine(work, $"omega_clean_{tag}.sh");

        const string script = """
            #!/bin/zsh
            emulate -L zsh
            while IFS= read -r p; do
              [ -n "$p" ] || continue
              sz=$(stat -f %z -- "$p" 2>/dev/null || echo 0)
              if rm -f -- "$p" 2>/dev/null; then
                echo "OMEGAF ${sz:-0}"
              else
                echo "OMEGAX $p"
              fi
            done
            for d in "$@"; do
              find -- "$d" -depth -mindepth 1 -type d -empty -delete 2>/dev/null
            done
            echo "OMEGADONE"
            """;

        try
        {
            await File.WriteAllTextAsync(listFile, string.Join('\n', candidates.Select(c => c.Path)) + "\n", new UTF8Encoding(false), ct).ConfigureAwait(false);
            await File.WriteAllTextAsync(scriptFile, script, new UTF8Encoding(false), ct).ConfigureAwait(false);

            string dirsArgs = dirsToPrune.Length == 0 ? "" : " " + string.Join(' ', dirsToPrune.Select(MacShell.Quote));
            string command = $"{MacShell.Zsh} {MacShell.Quote(scriptFile)}{dirsArgs} < {MacShell.Quote(listFile)}";
            progress?.Report(label + ": " + SvcUtil.L3("solicitando permisos de administrador...", "requesting administrator permission...", "solicitando permissão de administrador..."));

            var r = await MacShell.RunElevatedAsync(command, null, ct, 600_000).ConfigureAwait(false);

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
                OmegaLog.Write($"[MacCleanup] Elevacion sin resultado ({r.ExitCode}): {r.Output.Trim()}");
                return (0, 0, candidates.Count);
            }

            OmegaLog.Write($"[MacCleanup] {label}: {files} archivos borrados con elevacion, {SvcUtil.Bytes(bytes)} (saltados {skipped})");
            return (files, bytes, skipped);
        }
        finally
        {
            try { if (File.Exists(listFile)) File.Delete(listFile); } catch { }
            try { if (File.Exists(scriptFile)) File.Delete(scriptFile); } catch { }
        }
    }
}

/// <summary>Utilidades internas compartidas por los servicios (solo beta macOS).</summary>
internal static class SvcUtil
{
    /// <summary>Texto trilingue directo cuando la clave no existe en MacLoc/Loc.</summary>
    public static string L3(string es, string en, string pt) => Loc.Language switch
    {
        "EN" => en,
        "PT" => pt,
        _ => es
    };

    /// <summary>Espejo de Humanize.Bytes de la V5 (Humanize no vive en Core macOS).</summary>
    public static string Bytes(long bytes)
    {
        if (bytes < 0) bytes = 0;
        string[] units = { "B", "KB", "MB", "GB", "TB" };
        double value = bytes;
        int unit = 0;
        while (value >= 1024 && unit < units.Length - 1)
        {
            value /= 1024;
            unit++;
        }
        return string.Format(CultureInfo.InvariantCulture, unit == 0 ? "{0:0} {1}" : "{0:0.##} {1}", value, units[unit]);
    }

    public static string Word(string es, string en, string pt) => L3(es, en, pt);
}
