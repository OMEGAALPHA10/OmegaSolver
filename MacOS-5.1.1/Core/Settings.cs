using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace OmegaSolver.Core;

public sealed class CustomButton
{
    public string Name { get; set; } = string.Empty;
    public string ScriptPath { get; set; } = string.Empty;
    public string Arguments { get; set; } = string.Empty;
    public bool AskBeforeRun { get; set; }
}

/// <summary>Modelo de %ProgramData%\OmegaSolver\settings.json (esquema V4.4.3+ ampliado en V5).</summary>
public sealed class Settings
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNameCaseInsensitive = true
    };

    public bool ShowTerminal { get; set; }
    public bool BackgroundEnabled { get; set; } = true;
    public bool ConfirmRisky { get; set; } = true;
    public bool RestorePointBeforeClean { get; set; } = true;
    public bool ShowCleanupReport { get; set; } = true;

    public bool AutoCleanEnabled { get; set; }
    public int AutoCleanIntervalMinutes { get; set; } = 60;
    public bool AutoCleanDaily { get; set; }
    public string AutoCleanTime { get; set; } = "03:00";
    public bool AutoCleanOnStartup { get; set; }
    public bool AutoCleanBrowsers { get; set; }

    public List<string> CustomCleanPaths { get; set; } = new();
    public List<CustomButton> CustomButtons { get; set; } = new();

    public static string FilePath => AppPaths.SettingsPath;

    public static Settings Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return new Settings();
            string json = File.ReadAllText(FilePath);
            var loaded = JsonSerializer.Deserialize<Settings>(json, Options);
            if (loaded is null) return new Settings();
            loaded.CustomCleanPaths ??= new List<string>();
            loaded.CustomButtons ??= new List<CustomButton>();
            if (loaded.AutoCleanIntervalMinutes < 5) loaded.AutoCleanIntervalMinutes = 5;
            if (string.IsNullOrWhiteSpace(loaded.AutoCleanTime)) loaded.AutoCleanTime = "03:00";
            return loaded;
        }
        catch (Exception ex)
        {
            Log.Write("No se pudo leer settings.json: " + ex.Message);
            return new Settings();
        }
    }

    public bool Save()
    {
        try
        {
            Directory.CreateDirectory(AppPaths.StateDir);
            string temp = FilePath + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(this, Options), new UTF8Encoding(true));
            File.Move(temp, FilePath, overwrite: true);
            return true;
        }
        catch (Exception ex)
        {
            Log.Write("No se pudo guardar settings.json: " + ex.Message);
            return false;
        }
    }
}
