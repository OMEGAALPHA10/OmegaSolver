using System.IO;
using System.Text;

namespace OmegaSolver.Core;

/// <summary>
/// Equivalente exacto de Log.cs de la V5: panel en vivo + archivo diario,
/// pero en ~/.local/share/OmegaSolver/logs y con entrada
/// adicional en beta_logs para la telemetria de testers.
/// </summary>
public static class OmegaLog
{
    private static readonly object Gate = new();

    public static string Directory => LinuxPaths.LogsDir;
    public static string BetaDirectory => LinuxPaths.BetaLogsDir;

    public static event Action<string>? Line;

    public static string FilePath => Path.Combine(Directory, $"omega_{DateTime.Now:yyyyMMdd}.log");
    public static string BetaFilePath => Path.Combine(BetaDirectory, $"beta_{DateTime.Now:yyyyMMdd}.log");

    public static void Write(string message)
    {
        string uiText = $"[{DateTime.Now:HH:mm:ss}] {message}";
        try
        {
            lock (Gate)
            {
                System.IO.Directory.CreateDirectory(Directory);
                System.IO.Directory.CreateDirectory(BetaDirectory);
                string fileText = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}";
                File.AppendAllText(FilePath, fileText + "\r\n", new UTF8Encoding(false));
                File.AppendAllText(BetaFilePath, fileText + "\r\n", new UTF8Encoding(false));
            }
        }
        catch
        {
            // El log nunca debe tumbar una operacion.
        }

        try { Line?.Invoke(uiText); } catch { }
    }

    public static void Exception(string context, Exception ex) =>
        Write($"[EXCEPCION] {context}: {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}");

    /// <summary>Genera el archivo del "Exportar Reporte Beta" (diagnostico del tester).</summary>
    public static string ExportBetaReport()
    {
        string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        string path = Path.Combine(BetaDirectory, $"OmegaSolver_BetaReport_{stamp}.log");
        var sb = new StringBuilder();
        sb.AppendLine("=== OMEGASOLVER v5.1.0-BETA [PRIVATE LINUX BUILD] - REPORTE BETA ===");
        sb.AppendLine("Fecha: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        try
        {
            sb.AppendLine("OS: " + LinuxShell.RunSync("cat /etc/os-release 2>/dev/null | grep PRETTY_NAME | cut -d'\"' -f2").Output.Trim());
            sb.AppendLine("Kernel: " + LinuxShell.RunSync("uname -r").Output.Trim());
            sb.AppendLine("Arquitectura: " + System.Runtime.InteropServices.RuntimeInformation.OSArchitecture);
            sb.AppendLine(".NET: " + Environment.Version);
        }
        catch { }
        sb.AppendLine();
        try
        {
            foreach (var file in System.IO.Directory.GetFiles(BetaDirectory, "beta_*.log")
                .OrderBy(f => f).Take(14))
            {
                sb.AppendLine($"----- {Path.GetFileName(file)} -----");
                sb.AppendLine(File.ReadAllText(file));
            }
        }
        catch (Exception ex) { sb.AppendLine("No se pudieron leer los logs: " + ex.Message); }
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
        return path;
    }
}
