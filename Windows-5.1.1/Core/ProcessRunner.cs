using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace OmegaSolver.Core;

public sealed record ProcessResult(int ExitCode, string Output, TimeSpan Elapsed)
{
    public bool Success => ExitCode == 0;
}

public static class ProcessRunner
{
    public static async Task<ProcessResult> RunAsync(
        string fileName,
        string arguments,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default,
        Encoding? encoding = null,
        string? workingDirectory = null)
    {
        Encoding consoleEncoding;
        try { consoleEncoding = encoding ?? Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.OEMCodePage); }
        catch { consoleEncoding = Encoding.UTF8; }

        var startInfo = new ProcessStartInfo(fileName, arguments)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = workingDirectory ?? Environment.SystemDirectory
        };

        try
        {
            startInfo.StandardOutputEncoding = consoleEncoding;
            startInfo.StandardErrorEncoding = consoleEncoding;
        }
        catch
        {
            // Algunos codepages no se pueden asignar en este host; se usa el predeterminado.
        }

        var buffer = new StringBuilder();
        var stopwatch = Stopwatch.StartNew();
        using var process = new Process { StartInfo = startInfo };

        void Capture(string? line, bool error)
        {
            if (line is null) return;
            lock (buffer) buffer.AppendLine(line);
            if (error) Log.Write($"[{Path.GetFileNameWithoutExtension(fileName)}] {line}");
            progress?.Report(line);
        }

        process.OutputDataReceived += (_, e) => Capture(e.Data, false);
        process.ErrorDataReceived += (_, e) => Capture(e.Data, true);

        if (!process.Start())
            throw new InvalidOperationException($"No se pudo iniciar {Path.GetFileName(fileName)}.");

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        using var registration = cancellationToken.Register(() =>
        {
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); }
            catch { }
        });

        await process.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
        process.WaitForExit();
        stopwatch.Stop();

        if (cancellationToken.IsCancellationRequested)
            throw new OperationCanceledException(cancellationToken);

        string output;
        lock (buffer) output = buffer.ToString();
        return new ProcessResult(process.ExitCode, output, stopwatch.Elapsed);
    }

    public static ProcessResult RunSync(
        string fileName,
        string arguments,
        int timeoutMilliseconds = 10000,
        Encoding? encoding = null)
    {
        Encoding consoleEncoding;
        try { consoleEncoding = encoding ?? Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.OEMCodePage); }
        catch { consoleEncoding = Encoding.UTF8; }

        var startInfo = new ProcessStartInfo(fileName, arguments)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = Environment.SystemDirectory
        };

        try
        {
            startInfo.StandardOutputEncoding = consoleEncoding;
            startInfo.StandardErrorEncoding = consoleEncoding;
        }
        catch { }

        var buffer = new StringBuilder();
        var stopwatch = Stopwatch.StartNew();

        try
        {
            using var process = new Process { StartInfo = startInfo };
            process.OutputDataReceived += (_, e) => { if (e.Data is not null) lock (buffer) buffer.AppendLine(e.Data); };
            process.ErrorDataReceived += (_, e) => { if (e.Data is not null) lock (buffer) buffer.AppendLine(e.Data); };

            if (!process.Start())
                return new ProcessResult(-1, $"No se pudo iniciar {Path.GetFileName(fileName)}.", stopwatch.Elapsed);

            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            if (!process.WaitForExit(timeoutMilliseconds))
            {
                // Sin esto el proceso queda vivo consumiendo CPU en segundo plano.
                try { process.Kill(entireProcessTree: true); } catch { }
                try { process.WaitForExit(5000); } catch { }
                stopwatch.Stop();
                string partial;
                lock (buffer) partial = buffer.ToString();
                return new ProcessResult(-1,
                    "Tiempo de espera agotado." + (partial.Length > 0 ? " " + partial : string.Empty),
                    stopwatch.Elapsed);
            }

            process.WaitForExit();
            stopwatch.Stop();
            string output;
            lock (buffer) output = buffer.ToString();
            return new ProcessResult(process.ExitCode, output, stopwatch.Elapsed);
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            return new ProcessResult(-1, ex.Message, stopwatch.Elapsed);
        }
    }
}
