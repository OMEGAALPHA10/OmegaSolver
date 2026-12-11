using System.Text.RegularExpressions;
using OmegaSolver.Core;

namespace OmegaSolver.Services;

/// <summary>
/// Comparticion de archivos: port de la seccion de red de la V5 y de MacShare de
/// la beta macOS. Recursos de red montados (mount | grep cifs/smbfs/nfs + /media),
/// transferencia con `rsync -avz --progress` (NUNCA --delete) y servidor FTP
/// ligero embebido (FtpLiteServer, C# puro) para moviles, anunciando la IP local
/// (hostname -I).
/// </summary>
public static class LinuxShare
{
    /// <summary>
    /// Carpeta que sirve el FTP (la UI puede asignarla antes de arrancar).
    /// Por defecto: ~/Public (convencion de comparticion) o $HOME.
    /// </summary>
    public static string? FtpRoot { get; set; }

    /// <summary>rsync -avz --progress de una carpeta local a destino (otro equipo/SMB/NFS montado).</summary>
    public static async Task<OpResult> RsyncAsync(string source, string destination,
        IProgress<string>? progress = null, CancellationToken ct = default)
    {
        OmegaLog.Write($"[LinuxShare] RsyncAsync inicio ({source} -> {destination})");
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
            if (!LinuxShell.CommandExists("rsync"))
            {
                string noRsync = SvcUtil.L3(
                    "rsync no esta instalado (sudo apt install rsync / sudo dnf install rsync / sudo pacman -S rsync).",
                    "rsync is not installed (sudo apt install rsync / sudo dnf install rsync / sudo pacman -S rsync).",
                    "O rsync não está instalado (sudo apt install rsync / sudo dnf install rsync / sudo pacman -S rsync).");
                return new OpResult(false, noRsync);
            }

            // Sin --delete: la beta nunca borra en el destino.
            string command = $"rsync -avz --progress {LinuxShell.Quote(source)} {LinuxShell.Quote(destination)}";
            var r = await LinuxShell.RunAsync(command, progress, ct, 3_600_000).ConfigureAwait(false);

            var tail = r.Output.Split('\n').Select(p => p.TrimEnd('\r')).Where(p => p.Length > 0).TakeLast(15).ToList();
            if (r.Success)
            {
                OmegaLog.Write($"[LinuxShare] RsyncAsync fin: ok ({SvcUtil.Word("completado", "completed", "concluído")})");
                return new OpResult(true, LinuxLoc.L("Run_Ok"), string.Join('\n', tail));
            }
            OmegaLog.Write($"[LinuxShare] RsyncAsync fin: fallo ({r.ExitCode})");
            return new OpResult(false, string.Format(LinuxLoc.L("Run_Fail"), r.ExitCode), string.Join('\n', tail));
        }
        catch (Exception ex)
        {
            OmegaLog.Exception("LinuxShare.RsyncAsync", ex);
            return new OpResult(false, ex.Message);
        }
    }

    /// <summary>Recursos SMB/CIFS/NFS montados + discos externos en /media y /run/media.</summary>
    public static Task<List<string>> MountedSharesAsync()
    {
        return Task.Run(() =>
        {
            OmegaLog.Write("[LinuxShare] MountedSharesAsync inicio");
            var mounts = new List<string>();
            try
            {
                // Puntos de montaje de red: "<src> on <mp> type cifs/smbfs/nfs4 ..."
                var mount = LinuxShell.RunSync("mount 2>/dev/null | grep -E 'type (cifs|smbfs|nfs|nfs4|fuse.sshfs)'", 10_000);
                foreach (Match m in Regex.Matches(mount.Output, @" on (?<mp>/[^ ]+) type "))
                {
                    string point = m.Groups["mp"].Value;
                    if (mounts.Contains(point, StringComparer.Ordinal)) continue;
                    mounts.Add(point);
                }

                // Complemento: medios extraibles montados por el escritorio.
                string user = Environment.UserName;
                foreach (string baseDir in new[]
                {
                    Path.Combine("/run", "media", user),
                    Path.Combine("/media", user),
                    "/media"
                })
                {
                    try
                    {
                        if (!Directory.Exists(baseDir)) continue;
                        foreach (string dir in Directory.EnumerateDirectories(baseDir))
                        {
                            if (mounts.Contains(dir, StringComparer.Ordinal)) continue;
                            mounts.Add(dir);
                        }
                    }
                    catch { }
                }

                OmegaLog.Write($"[LinuxShare] MountedSharesAsync fin: {mounts.Count} recursos");
                return mounts;
            }
            catch (Exception ex)
            {
                OmegaLog.Exception("LinuxShare.MountedSharesAsync", ex);
                return mounts;
            }
        });
    }

    /// <summary>Estado del servidor FTP ligero embebido (para moviles).</summary>
    public static async Task<OpResult> StartFtpServerAsync(int port, IProgress<string>? progress = null, CancellationToken ct = default)
    {
        OmegaLog.Write($"[LinuxShare] StartFtpServerAsync inicio (port={port})");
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
                OmegaLog.Write("[LinuxShare] StartFtpServerAsync fallo: " + fail);
                return new OpResult(false, fail);
            }

            // IP local para que el telefono la use (hostname -I: la primera es la activa).
            string ip = (await LinuxShell.RunAsync("hostname -I 2>/dev/null | awk '{print $1}'", null, ct, 5_000).ConfigureAwait(false)).Output.Trim();
            if (ip.Length == 0) ip = "?";

            string message = string.Format(
                SvcUtil.L3("Servidor FTP activo (solo lectura): ftp://{0}:{1} — carpeta: {2}",
                           "FTP server running (read-only): ftp://{0}:{1} — folder: {2}",
                           "Servidor FTP ativo (somente leitura): ftp://{0}:{1} — pasta: {2}"),
                ip, FtpLiteServer.Port, FtpLiteServer.RootFolder);

            OmegaLog.Write("[LinuxShare] StartFtpServerAsync fin: " + message);
            progress?.Report(message);
            return new OpResult(true, message, FtpLiteServer.RootFolder ?? "");
        }
        catch (Exception ex)
        {
            OmegaLog.Exception("LinuxShare.StartFtpServerAsync", ex);
            return new OpResult(false, ex.Message);
        }
    }

    public static Task<OpResult> StopFtpServerAsync()
    {
        OmegaLog.Write("[LinuxShare] StopFtpServerAsync inicio");
        try
        {
            if (!FtpLiteServer.IsRunning)
            {
                string notRunning = SvcUtil.L3("El servidor FTP no estaba activo.", "The FTP server was not running.", "O servidor FTP não estava ativo.");
                return Task.FromResult(new OpResult(true, notRunning));
            }
            FtpLiteServer.Stop();
            string msg = SvcUtil.L3("Servidor FTP detenido.", "FTP server stopped.", "Servidor FTP parado.");
            OmegaLog.Write("[LinuxShare] StopFtpServerAsync fin");
            return Task.FromResult(new OpResult(true, msg));
        }
        catch (Exception ex)
        {
            OmegaLog.Exception("LinuxShare.StopFtpServerAsync", ex);
            return Task.FromResult(new OpResult(false, ex.Message));
        }
    }

    public static bool IsFtpRunning => FtpLiteServer.IsRunning;

    private static string DefaultFtpRoot()
    {
        try
        {
            string pub = Path.Combine(LinuxPaths.Home, "Public");
            if (Directory.Exists(pub)) return pub;
            return LinuxPaths.Home;
        }
        catch { return "/tmp"; }
    }
}
