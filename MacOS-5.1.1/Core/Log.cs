using System.IO;

namespace OmegaSolver.Core;

/// <summary>Equivalente a Write-OmegaLog + Feature.FileLog: panel de la app y archivo diario.</summary>
public static class Log
{
    private static readonly object Gate = new();

    public static string Directory { get; } = AppPaths.LogsDir;

    public static event Action<string>? Line;

    public static string FilePath => Path.Combine(Directory, $"omega_{DateTime.Now:yyyyMMdd}.log");

    public static void Write(string message)
    {
        string uiText = $"[{DateTime.Now:HH:mm:ss}] {message}";
        try
        {
            lock (Gate)
            {
                System.IO.Directory.CreateDirectory(Directory);
                string fileText = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}";
                File.AppendAllText(FilePath, fileText + "\r\n", new System.Text.UTF8Encoding(false));
            }
        }
        catch
        {
            // El log nunca debe tumbar una operacion.
        }

        try { Line?.Invoke(uiText); } catch { }
    }

    public static void ClearSink()
    {
        Line = null;
    }
}
