using System.Diagnostics;
using System.Text;

namespace OmegaSolver.Core;

/// <summary>
/// Espejo multiplataforma de ProcessRunner de la V5 Windows y de MacShell de la
/// beta macOS. En Linux todos los comandos pasan por /bin/bash para soportar
/// pipes y compuestos, y la salida es UTF-8 (sin codepages OEM). Cada invocacion
/// queda registrada en el log beta.
/// </summary>
public sealed record ShellResult(int ExitCode, string Output, TimeSpan Elapsed)
{
    public bool Success => ExitCode == 0;
}

public static class LinuxShell
{
    public static string Bash => "/bin/bash";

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

        var startInfo = new ProcessStartInfo(Bash, $"-c {Quote(command)}")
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
            return new ShellResult(-1, "No se pudo iniciar /bin/bash", stopwatch.Elapsed);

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
            var startInfo = new ProcessStartInfo(Bash, $"-c {Quote(command)}")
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
                return new ShellResult(-1, "Tiempo de espera agotado.", TimeSpan.Zero);
            }
            string output = outTask.Result + errTask.Result;
            return new ShellResult(process.ExitCode, output, TimeSpan.Zero);
        }
        catch (Exception ex)
        {
            return new ShellResult(-1, ex.Message, TimeSpan.Zero);
        }
    }

    /// <summary>
    /// Elevacion comando por comando, NUNCA de la app entera. Orden:
    ///   1) pkexec (dialogo grafico polkit: GNOME/KDE/XFCE lo traen).
    ///   2) sudo -n (solo si hay credenciales cacheadas o NOPASSWD, p. ej. la app
    ///      se lanzo desde una terminal donde ya se dio la contrasena).
    /// Si ambos fallan se devuelve un mensaje trilingue con la solucion exacta.
    /// </summary>
    public static async Task<ShellResult> RunElevatedAsync(
        string command,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default,
        int timeoutMs = 600_000)
    {
        OmegaLog.Write("[elevate] " + command);

        if (CommandExists("pkexec"))
        {
            progress?.Report(SvcUtil.L3(
                "solicitando permisos de administrador (pkexec)...",
                "requesting administrator permission (pkexec)...",
                "solicitando permissão de administrador (pkexec)..."));
            var r = await RunAsync($"pkexec {Bash} -c {Quote(command)}", progress, cancellationToken, timeoutMs)
                .ConfigureAwait(false);
            if (r.Success) return r;
            if (IsUserCancel(r))
            {
                OmegaLog.Write("[elevate] pkexec cancelado por el usuario");
                return new ShellResult(-1, SvcUtil.L3(
                    "El usuario cancelo la elevacion.",
                    "The user cancelled the elevation.",
                    "El usuario canceló la elevación."), r.Elapsed);
            }
            OmegaLog.Write($"[elevate] pkexec fallo ({r.ExitCode}); probando sudo -n");
        }

        // sudo -n: sin prompt de contrasena; solo funciona si ya hay credenciales.
        if (CommandExists("sudo"))
        {
            var pre = RunSync("sudo -n true", 5_000);
            if (pre.Success)
            {
                progress?.Report(SvcUtil.L3(
                    "elevando con sudo (credenciales activas)...",
                    "elevating with sudo (active credentials)...",
                    "elevando com sudo (credenciais ativas)..."));
                var r2 = await RunAsync($"sudo -n {Bash} -c {Quote(command)}", progress, cancellationToken, timeoutMs)
                    .ConfigureAwait(false);
                if (r2.Success) return r2;
                OmegaLog.Write($"[elevate] sudo -n fallo ({r2.ExitCode})");
                return r2;
            }
        }

        string msg = SvcUtil.L3(
            "No se pudo elevar: falta un agente polkit (policykit-1 / polkit-kde-agent) o sudo con credenciales activas. Ejecuta la app desde una terminal o instala policykit-1.",
            "Could not elevate: missing a polkit agent (policykit-1 / polkit-kde-agent) or sudo with active credentials. Run the app from a terminal or install policykit-1.",
            "Não foi possível elevar: falta um agente polkit (policykit-1 / polkit-kde-agent) ou sudo com credenciais ativas. Execute o app pelo terminal ou instale o policykit-1.");
        OmegaLog.Write("[elevate] sin metodo de elevacion disponible");
        return new ShellResult(-1, msg, TimeSpan.Zero);
    }

    private static bool IsUserCancel(ShellResult r) =>
        r.Output.Contains("dismissed", StringComparison.OrdinalIgnoreCase) ||
        r.Output.Contains("canceled", StringComparison.OrdinalIgnoreCase) ||
        r.Output.Contains("cancelled", StringComparison.OrdinalIgnoreCase) ||
        r.Output.Contains("not authorized", StringComparison.OrdinalIgnoreCase) ||
        r.Output.Contains("no está autorizado", StringComparison.OrdinalIgnoreCase);
}
