namespace OmegaSolver.Core;

/// <summary>
/// Rutas de estado. En la instalacion normal viven en %ProgramData%\OmegaSolver
/// (compatible con la V4.4.4 scripted); con portable.flag junto al .exe todo el
/// estado se guarda dentro de la carpeta de la app.
/// </summary>
public static class AppPaths
{
    public static bool IsPortable { get; }

    public static string StateDir { get; }

    static AppPaths()
    {
        string exeDir = string.Empty;
        try { exeDir = Path.GetDirectoryName(AppInfo.ExePath) ?? string.Empty; } catch { }

        bool portable = false;
        try
        {
            portable = exeDir.Length > 0 && File.Exists(Path.Combine(exeDir, "portable.flag"));
        }
        catch { }

        if (portable)
        {
            IsPortable = true;
            StateDir = Path.Combine(exeDir, "OmegaSolver-data");
        }
        else
        {
            StateDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "OmegaSolver");
        }
    }

    public static string LogsDir => Path.Combine(StateDir, "logs");
    public static string JournalDir => Path.Combine(StateDir, "journal");
    public static string ReportsDir => Path.Combine(StateDir, "reports");
    public static string SettingsPath => Path.Combine(StateDir, "settings.json");
    public static string ProfilePath => Path.Combine(StateDir, "profile.txt");
    public static string ReversibleStatePath => Path.Combine(StateDir, "reversible-state.json");
    public static string EcmAckPath => Path.Combine(StateDir, "ecm-prompt.ack");
    public static string MutexName => @"Local\OmegaSolverV5_SingleInstance";
}
