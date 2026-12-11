using System.Text.RegularExpressions;
using OmegaSolver.Core;

namespace OmegaSolver.Services;

/// <summary>
/// Comparticion de archivos: port de la seccion de red de la V5. Comparticiones
/// SMB montadas (mount | grep smbfs + df -H), transferencia con
/// `rsync -avz --progress` (NUNCA --delete) y servidor FTP ligero embebido
/// (FtpLiteServer) para moviles, anunciando la IP local de en0/en1.
/// </summary>
public static class MacShare
{
    /// <summary>
    /// Carpeta que sirve el FTP (la UI puede asignarla antes de arrancar).
    /// Por defecto: ~/Public (convencion de comparticion de macOS) o $HOME.
    /// </summary>
    public static string? FtpRoot { get; set; }

    /// <summary>rsync -avz --progress de una carpeta local a destino (otro Mac/SMB montado).</summary>
    public static async Task<OpResult> RsyncAsync(string source, string destination,
        IProgress<string>? progress = null, CancellationToken ct = default)
    {
        OmegaLog.Write($"[MacShare] RsyncAsync inicio ({source} -> {destination})");
        try
        {
            if (string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(destination))
            {
                string missing = SvcUtil.L3("Origen y destino son obligatorios.", "Source and destination are required.", "Origem e destino são obrigatórios.");
                return new OpResult(false, missing);
            }
            if (!File.Exists(source) && !Directory.Exists(source))
            {
                string noSource = string.Format(
                    SvcUtil.L3("El origen no existe: {0}", "Source does not exist: {0}", "A origem não existe: {0}"),
                    source);
                return new OpResult(false, noSource);
            }

            // Sin --delete: la beta nunca borra en el destino.
            string command = $"rsync -avz --progress {MacShell.Quote(source)} {MacShell.Quote(destination)}";
            var r = await MacShell.RunAsync(command, progress, ct, 3_600_000).ConfigureAwait(false);

            var tail = r.Output.Split('\n').Select(p => p.TrimEnd('\r')).Where(p => p.Length > 0).TakeLast(15).ToList();
            if (r.Success)
            {
                OmegaLog.Write($"[MacShare] RsyncAsync fin: ok ({SvcUtil.Word("completado", "completed", "concluído")})");
                return new OpResult(true, MacLoc.L("Run_Ok"), string.Join('\n', tail));
            }
            OmegaLog.Write($"[MacShare] RsyncAsync fin: fallo ({r.ExitCode})");
            return new OpResult(false, string.Format(MacLoc.L("Run_Fail"), r.ExitCode), string.Join('\n', tail));
        }
        catch (Exception ex)
        {
            OmegaLog.Exception("MacShare.RsyncAsync", ex);
            return new OpResult(false, ex.Message);
        }
    }

    /// <summary>Volumenes SMB montados (smbutil/df -H | grep smbfs) para elegir destino.</summary>
    public static Task<List<string>> MountedSharesAsync()
    {
        return Task.Run(() =>
        {
            OmegaLog.Write("[MacShare] MountedSharesAsync inicio");
            var mounts = new List<string>();
            try
            {
                // Puntos de montaje smbfs: "//usuario@servidor/recurso on /Volumes/x (smbfs, ...)"
                var mount = MacShell.RunSync("mount | grep smbfs", 10_000);
                foreach (Match m in Regex.Matches(mount.Output, @" on (?<mp>/[^ ]+) \("))
                {
                    string point = m.Groups["mp"].Value;
                    if (mounts.Contains(point, StringComparer.Ordinal)) continue;
                    mounts.Add(point);
                }

                // Complemento: todo lo montado bajo /Volumes/ (incluye NFS y discos externos).
                var df = MacShell.RunSync("df -H | grep '/Volumes/'", 10_000);
                foreach (string line in df.Output.Split('\n'))
                {
                    string trimmed = line.Trim();
                    if (trimmed.Length == 0) continue;
                    var parts = trimmed.Split(' ');
                    string point = parts[^1];
                    if (!point.StartsWith("/Volumes/", StringComparison.Ordinal)) continue;
                    if (mounts.Contains(point, StringComparer.Ordinal)) continue;
                    mounts.Add(point);
                }

                OmegaLog.Write($"[MacShare] MountedSharesAsync fin: {mounts.Count} volumenes");
                return mounts;
            }
            catch (Exception ex)
            {
                OmegaLog.Exception("MacShare.MountedSharesAsync", ex);
                return mounts;
            }
        });
    }

    /// <summary>Estado del servidor FTP ligero embebido (para moviles).</summary>
    public static async Task<OpResult> StartFtpServerAsync(int port, IProgress<string>? progress = null, CancellationToken ct = default)
    {
        OmegaLog.Write($"[MacShare] StartFtpServerAsync inicio (port={port})");
        try
        {
            if (FtpLiteServer.IsRunning)
            {
                string already = string.Format(
                    SvcUtil.L3("El servidor FTP ya esta activo en el puerto {0}.", "The FTP server is already running on port {0}.", "O servidor FTP já está ativo na porta {0}."),
                    FtpLiteServer.Port);
                return new OpResult(true, already, FtpLiteServer.RootFolder ?? "");
            }

            string root = FtpRoot ?? DefaultFtpRoot();
            string? error = FtpLiteServer.Start(root, port <= 0 ? 2121 : port);
            if (error is not null)
            {
                string fail = string.Format(
                    SvcUtil.L3("No se pudo iniciar el servidor FTP: {0}", "Could not start the FTP server: {0}", "Não foi possível iniciar o servidor FTP: {0}"),
                    error);
                OmegaLog.Write("[MacShare] StartFtpServerAsync fallo: " + fail);
                return new OpResult(false, fail);
            }

            // IP local para que el telefono la use (en0 y, si falla, en1).
            string ip = (await MacShell.RunAsync("ipconfig getifaddr en0", null, ct, 5_000).ConfigureAwait(false)).Output.Trim();
            if (ip.Length == 0)
                ip = (await MacShell.RunAsync("ipconfig getifaddr en1", null, ct, 5_000).ConfigureAwait(false)).Output.Trim();
            if (ip.Length == 0) ip = "?";

            string message = string.Format(
                SvcUtil.L3("Servidor FTP activo (solo lectura): ftp://{0}:{1} — carpeta: {2}",
                           "FTP server running (read-only): ftp://{0}:{1} — folder: {2}",
                           "Servidor FTP ativo (somente leitura): ftp://{0}:{1} — pasta: {2}"),
                ip, FtpLiteServer.Port, FtpLiteServer.RootFolder);

            OmegaLog.Write("[MacShare] StartFtpServerAsync fin: " + message);
            progress?.Report(message);
            return new OpResult(true, message, FtpLiteServer.RootFolder ?? "");
        }
        catch (Exception ex)
        {
            OmegaLog.Exception("MacShare.StartFtpServerAsync", ex);
            return new OpResult(false, ex.Message);
        }
    }

    public static Task<OpResult> StopFtpServerAsync()
    {
        return Task.Run(() =>
        {
            OmegaLog.Write("[MacShare] StopFtpServerAsync inicio");
            try
            {
                if (!FtpLiteServer.IsRunning)
                {
                    string notRunning = SvcUtil.L3(
                        "El servidor FTP no estaba activo.",
                        "The FTP server was not running.",
                        "O servidor FTP não estava ativo.");
                    return new OpResult(false, notRunning);
                }
                FtpLiteServer.Stop();
                string stopped = SvcUtil.L3(
                    "Servidor FTP detenido.",
                    "FTP server stopped.",
                    "Servidor FTP parado.");
                return new OpResult(true, stopped);
            }
            catch (Exception ex)
            {
                OmegaLog.Exception("MacShare.StopFtpServerAsync", ex);
                return new OpResult(false, ex.Message);
            }
        });
    }

    public static bool IsFtpRunning => FtpLiteServer.IsRunning;

    private static string DefaultFtpRoot()
    {
        try
        {
            string publicFolder = Path.Combine(MacPaths.Home, "Public");
            if (Directory.Exists(publicFolder)) return publicFolder;
        }
        catch { }
        return MacPaths.Home;
    }
}
