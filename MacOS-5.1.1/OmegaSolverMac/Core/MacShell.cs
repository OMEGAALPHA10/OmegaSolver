using System.Diagnostics;
using System.Text;

namespace OmegaSolver.Core;

/// <summary>
/// Espejo multiplataforma de ProcessRunner de la V5 Windows. En macOS todos los
/// comandos pasan por /bin/zsh para soportar pipes y compuestos, y la salida es
/// UTF-8 (sin codepages OEM). Cada invocacion queda registrada en el log beta.
/// </summary>
public sealed record ShellResult(int ExitCode, string Output, TimeSpan Elapsed)
{
    public bool Success => ExitCode == 0;
}

public static class MacShell
{
    public static string Zsh => "/bin/zsh";

    public static bool CommandExists(string command)
    {
        var r = RunSync($"command -v {Quote(command)}", timeoutMs: 4000);
        return r.Success && !string.IsNullOrWhiteSpace(r.Output);
    }

    public static string Quote(string arg) =>
        "'" + arg.Replace("'", "'\\''") + "'";

    public static async Task<ShellResult> RunAsync(
        string command,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default,
        int timeoutMs = 600_000)
    {
        var buffer = new StringBuilder();
        var stopwatch = Stopwatch.StartNew();

        var startInfo = new ProcessStartInfo(Zsh, $"-c {Quote(command)}")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };

        using var process = new Process { StartInfo = startInfo };
        void Capture(string? line)
        {
            if (line is null) return;
            lock (buffer) buffer.AppendLine(line);
            progress?.Report(line);
        }

        process.OutputDataReceived += (_, e) => Capture(e.Data);
        process.ErrorDataReceived += (_, e) => { if (e.Data is not null) { Capture(e.Data); OmegaLog.Write("[cmd] " + e.Data); } };

        if (!process.Start())
            return new ShellResult(-1, "No se pudo iniciar /bin/zsh", stopwatch.Elapsed);

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        var finished = await Task.Run(() => process.WaitForExit(timeoutMs), cancellationToken)
            .ConfigureAwait(false);
        if (!finished)
        {
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); } catch { }
            stopwatch.Stop();
            string partial; lock (buffer) partial = buffer.ToString();
            return new ShellResult(-1, "Tiempo de espera agotado. " + partial, stopwatch.Elapsed);
        }

        stopwatch.Stop();
        string output; lock (buffer) output = buffer.ToString();
        return new ShellResult(process.ExitCode, output, stopwatch.Elapsed);
    }

    public static ShellResult RunSync(string command, int timeoutMs = 15_000)
    {
        try
        {
            var startInfo = new ProcessStartInfo(Zsh, $"-c {Quote(command)}")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
            using var process = new Process { StartInfo = startInfo };
            var outTask = process.StandardOutput.ReadToEndAsync();
            var errTask = process.StandardError.ReadToEndAsync();
            process.Start();
            if (!process.WaitForExit(timeoutMs))
            {
                try { process.Kill(entireProcessTree: true); } catch { }
                return new ShellResult(-1, "Tiempo de espera agotado.", stopwatchReset());
            }
            TimeSpan elapsed() => TimeSpan.FromMilliseconds(0);
            string output = outTask.Result + errTask.Result;
            return new ShellResult(process.ExitCode, output, elapsed());
        }
        catch (Exception ex)
        {
            return new ShellResult(-1, ex.Message, TimeSpan.Zero);
        }

        static TimeSpan stopwatchReset() => TimeSpan.Zero;
    }

    /// <summary>
    /// Elevacion real con dialogo nativo de macOS. Solo se usa cuando la accion
    /// lo exige (diskutil repair, purga de /Library, pmset, killall -HUP global).
    /// </summary>
    public static async Task<ShellResult> RunElevatedAsync(
        string command,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default,
        int timeoutMs = 600_000)
    {
        var script = $"do shell script {AppleScriptQuote(command)} with administrator privileges";
        var args = $"-e {AppleScriptQuote(script)}";
        var startInfo = new ProcessStartInfo("/usr/bin/osascript", args)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        var buffer = new StringBuilder();
        var stopwatch = Stopwatch.StartNew();
        using var process = new Process { StartInfo = startInfo };
        process.OutputDataReceived += (_, e) => { if (e.Data is not null) lock (buffer) buffer.AppendLine(e.Data); };
        process.ErrorDataReceived += (_, e) => { if (e.Data is not null) { lock (buffer) buffer.AppendLine(e.Data); OmegaLog.Write("[sudo] " + e.Data); } };
        progress?.Report("osascript: solicitando permisos de administrador...");

        if (!process.Start())
            return new ShellResult(-1, "No se pudo iniciar osascript", stopwatch.Elapsed);

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        var finished = await Task.Run(() => process.WaitForExit(timeoutMs), cancellationToken).ConfigureAwait(false);
        if (!finished)
        {
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); } catch { }
        }
        stopwatch.Stop();
        string output; lock (buffer) output = buffer.ToString();
        int code = finished ? process.ExitCode : -1;
        if (code != 0 && output.Contains("User canceled", StringComparison.OrdinalIgnoreCase))
            output = "El usuario cancelo la elevacion.";
        return new ShellResult(code, output, stopwatch.Elapsed);
    }

    private static string AppleScriptQuote(string text) =>
        "\"" + text.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
}
