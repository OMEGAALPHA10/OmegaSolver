using System.IO;
using OmegaSolver.Core;

namespace OmegaSolver.Modules.Cleanup;

public sealed record CleanupTarget(string Path, string Label, bool DeepOnly);

public static class CleanupTargets
{
    public static List<CleanupTarget> Build(Settings settings, bool deep)
    {
        var targets = new List<CleanupTarget>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void Add(string path, string label, bool deepOnly)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path)) return;
                string full = Path.GetFullPath(path);
                if (!seen.Add(full.TrimEnd('\\'))) return;
                targets.Add(new CleanupTarget(full, label, deepOnly));
            }
            catch
            {
                // Una ruta inaccesible simplemente no se agrega.
            }
        }

        Add(Path.GetTempPath(), "Temporales del usuario", false);
        Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp"),
            "Temporales del sistema", false);

        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        AddBrowserCaches(local, @"Microsoft\Edge\User Data", "Edge", Add);
        AddBrowserCaches(local, @"Google\Chrome\User Data", "Chrome", Add);
        AddFirefoxCaches(local, Add);

        if (deep)
        {
            string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            Add(Path.Combine(windows, "Prefetch"), "Prefetch", true);
            Add(Path.Combine(windows, @"SoftwareDistribution\Download"), "Descargas de Windows Update", true);
            Add(Path.Combine(windows, @"Logs\CBS"), "Registros de CBS antiguos", true);
        }

        foreach (string custom in settings.CustomCleanPaths)
        {
            if (IsSafeCustomPath(custom))
                targets.Add(new CleanupTarget(Path.GetFullPath(custom), "Ruta personalizada: " + custom, deep));
        }

        return targets;
    }

    /// <summary>
    /// Solo carpetas de cache de cada perfil de Chromium. NUNCA se toca el perfil
    /// completo: ahi viven marcadores, historial y contrasenas.
    /// </summary>
    private static void AddBrowserCaches(string local, string userDataRelative, string browser,
        Action<string, string, bool> add)
    {
        string userData = Path.Combine(local, userDataRelative);
        string[] caches = { "Cache", "Code Cache", "GPUCache" };
        string[] skipProfiles = { "System Profile", "Guest Profile", "Snapshots", "Crashpad", "ShaderCache" };

        try
        {
            if (!Directory.Exists(userData)) return;

            bool found = false;
            foreach (string profilePath in Directory.EnumerateDirectories(userData))
            {
                string profile = Path.GetFileName(profilePath);
                if (skipProfiles.Contains(profile, StringComparer.OrdinalIgnoreCase)) continue;

                foreach (string cache in caches)
                {
                    string path = Path.Combine(profilePath, cache);
                    if (!Directory.Exists(path)) continue;
                    add(path, $"Cache de {browser} ({profile}/{cache})", false);
                    found = true;
                }
            }

            if (!found)
            {
                // Estructura antigua o perfil unico.
                foreach (string cache in caches)
                    add(Path.Combine(userData, "Default", cache), $"Cache de {browser} (Default/{cache})", false);
            }
        }
        catch
        {
            // Si el navegador no esta o la ruta es rara, no se agrega nada.
        }
    }

    /// <summary>
    /// Solo las carpetas de cache de cada perfil de Firefox; el perfil completo
    /// contiene bookmarks, logins y sesiones.
    /// </summary>
    private static void AddFirefoxCaches(string local, Action<string, string, bool> add)
    {
        string profiles = Path.Combine(local, @"Mozilla\Firefox\Profiles");
        string[] caches = { "cache2", "startupCache", "thumbnails", "shader-cache", "OfflineCache" };

        try
        {
            if (!Directory.Exists(profiles)) return;
            foreach (string profilePath in Directory.EnumerateDirectories(profiles))
            {
                string profile = Path.GetFileName(profilePath);
                foreach (string cache in caches)
                {
                    string path = Path.Combine(profilePath, cache);
                    if (Directory.Exists(path))
                        add(path, $"Cache de Firefox ({profile}/{cache})", false);
                }
            }
        }
        catch
        {
            // Firefox no instalado o perfiles ilegibles.
        }
    }

    public static bool IsSafeCustomPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;

        string full;
        try { full = Path.GetFullPath(path.Trim().Trim('"')); }
        catch { return false; }

        if (!Directory.Exists(full)) return false;

        string root = Path.GetPathRoot(full) ?? string.Empty;
        if (string.Equals(full.TrimEnd('\\'), root.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
            return false;

        string[] blocked =
        {
            Environment.GetFolderPath(Environment.SpecialFolder.Windows),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
            Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),
            Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"),
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData)
        };

        string normalized = full.TrimEnd('\\');
        foreach (string candidate in blocked)
        {
            if (string.IsNullOrWhiteSpace(candidate)) continue;
            string blockedFull = candidate.TrimEnd('\\');
            if (string.Equals(normalized, blockedFull, StringComparison.OrdinalIgnoreCase)) return false;
        }

        string windowsPath = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        if (normalized.StartsWith(windowsPath + "\\", StringComparison.OrdinalIgnoreCase)) return false;

        return true;
    }
}
