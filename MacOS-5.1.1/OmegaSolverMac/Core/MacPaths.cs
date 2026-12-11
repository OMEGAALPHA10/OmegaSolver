namespace OmegaSolver.Core;

/// <summary>
/// Rutas de estado para macOS. Espejo de AppPaths de la V5 Windows, pero en
/// ~/Library/Application Support/OmegaSolver (convencion Apple). Todo vive bajo
/// el perfil del usuario: la beta nunca escribe fuera de $HOME salvo via
/// elevacion explícita de un comando concreto.
/// </summary>
public static class MacPaths
{
    public static string Home => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    public static string AppSupport => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "OmegaSolver");

    public static string StateDir => AppSupport;
    public static string LogsDir => Path.Combine(StateDir, "logs");
    public static string BetaLogsDir => Path.Combine(StateDir, "beta_logs");
    public static string BackupsDir => Path.Combine(StateDir, "Backups");
    public static string ReportsDir => Path.Combine(StateDir, "reports");
    public static string SettingsPath => Path.Combine(StateDir, "settings.json");
    public static string LanguagePath => Path.Combine(StateDir, "language.txt");
    public static string ThemePath => Path.Combine(StateDir, "theme.txt");
    public static string SubColorPath => Path.Combine(StateDir, "omega-subcolor.txt");
    public static string LowModePath => Path.Combine(StateDir, "low-mode.txt");
    public static string BetaSessionPath => Path.Combine(StateDir, "beta_session.json");

    public static void EnsureDirs()
    {
        foreach (var dir in new[] { StateDir, LogsDir, BetaLogsDir, BackupsDir, ReportsDir })
        {
            try { Directory.CreateDirectory(dir); } catch { }
        }
    }
}
