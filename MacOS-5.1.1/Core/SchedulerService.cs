namespace OmegaSolver.Core;

public static class SchedulerService
{
    public const string TaskPath = @"\OmegaSolver\Limpieza mensual segura";

    public static bool Exists()
    {
        var result = ProcessRunner.RunSync("schtasks.exe", $"/Query /TN \"{TaskPath}\"", 15000);
        return result.ExitCode == 0;
    }

    public static (bool Ok, string Message) Create(string exePath)
    {
        if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath))
            return (false, "No se encontro el ejecutable de OmegaSolver; no se puede programar la tarea.");

        string arguments = $"/Create /TN \"{TaskPath}\" " +
                           $"/TR \"\\\"{exePath}\\\" --clean-safe\" " +
                           "/SC MONTHLY /D 1 /ST 03:00 /RU SYSTEM /RL HIGHEST /F";
        var result = ProcessRunner.RunSync("schtasks.exe", arguments, 30000);
        return result.ExitCode == 0
            ? (true, "Tarea mensual creada: dia 1 de cada mes a las 03:00 (cuenta SYSTEM).")
            : (false, "No se pudo crear la tarea: " + Short(result.Output, result.ExitCode));
    }

    public static (bool Ok, string Message) Delete()
    {
        var result = ProcessRunner.RunSync("schtasks.exe", $"/Delete /TN \"{TaskPath}\" /F", 20000);
        return result.ExitCode == 0
            ? (true, "Tarea mensual eliminada.")
            : (false, "No se pudo eliminar la tarea: " + Short(result.Output, result.ExitCode));
    }

    public static string Describe()
    {
        try
        {
            var result = ProcessRunner.RunSync("schtasks.exe",
                $"/Query /TN \"{TaskPath}\" /FO LIST", 15000);
            if (result.ExitCode != 0) return "No programada";
            foreach (string line in result.Output.Split('\n'))
            {
                string trimmed = line.Trim();
                if (trimmed.StartsWith("Next Run Time", StringComparison.OrdinalIgnoreCase))
                    return "Programada: " + trimmed[(trimmed.IndexOf(':') + 1)..].Trim();
                if (trimmed.StartsWith("Proxima ejecucion", StringComparison.OrdinalIgnoreCase) ||
                    trimmed.StartsWith("Próxima ejecución", StringComparison.OrdinalIgnoreCase))
                    return "Programada: " + trimmed[(trimmed.IndexOf(':') + 1)..].Trim();
            }
            return "Programada";
        }
        catch
        {
            return "No programada";
        }
    }

    private static string Short(string text, int code)
    {
        if (string.IsNullOrWhiteSpace(text)) return $"codigo {code}";
        string flat = text.Replace("\r", " ").Replace("\n", " ").Trim();
        return flat.Length <= 240 ? flat : flat[..240] + "...";
    }
}
