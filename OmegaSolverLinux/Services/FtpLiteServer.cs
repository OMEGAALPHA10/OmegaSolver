using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using OmegaSolver.Core;

namespace OmegaSolver.Services;

/// <summary>
/// Servidor FTP ligero en C# puro (TcpListener, sin dependencias) para pasar
/// archivos a moviles u otros equipos de la red local durante la beta:
/// usuario anonimo, SOLO LECTURA sobre una carpeta elegida, modo pasivo y
/// activo, UTF-8. Lo controla LinuxShare (Start/Stop/IsFtpRunning); nada de
/// Console.WriteLine: todo va a OmegaLog.
/// </summary>
public static class FtpLiteServer
{
    private static readonly object Gate = new();
    private static readonly ConcurrentDictionary<TcpClient, byte> Clients = new();

    private static TcpListener? _listener;
    private static CancellationTokenSource? _cts;
    private static volatile bool _running;

    public static bool IsRunning => _running;
    public static string? RootFolder { get; private set; }
    public static int Port { get; private set; }

    /// <summary>
    /// Arranca el servidor (no bloquea: el bucle de aceptacion va en segundo
    /// plano). Devuelve null si todo va bien o el mensaje de error.
    /// </summary>
    public static string? Start(string rootFolder, int port)
    {
        lock (Gate)
        {
            if (_running) return "already-running";
            try
            {
                if (!Directory.Exists(rootFolder))
                    return "no-folder: " + rootFolder;

                RootFolder = Path.GetFullPath(rootFolder);
                Port = port;
                _listener = new TcpListener(IPAddress.Any, port);
                _listener.Start();
                _running = true;
                _cts = new CancellationTokenSource();

                var listener = _listener;
                var cts = _cts;
                _ = Task.Run(() => AcceptLoopAsync(listener!, cts!));

                OmegaLog.Write($"[FtpLite] Servidor FTP activo (solo lectura) en puerto {Port}, raiz {RootFolder}");
                return null;
            }
            catch (Exception ex)
            {
                OmegaLog.Exception("FtpLiteServer.Start", ex);
                try { _listener?.Stop(); } catch { }
                _listener = null;
                _running = false;
                return ex.Message;
            }
        }
    }

    public static void Stop()
    {
        lock (Gate)
        {
            if (!_running && _listener is null) return;
            _running = false;
            try { _cts?.Cancel(); } catch { }
            try { _listener?.Stop(); } catch { }
            foreach (var client in Clients.Keys)
            {
                try { client.Close(); } catch { }
            }
            Clients.Clear();
            _listener = null;
            OmegaLog.Write("[FtpLite] Servidor FTP detenido");
        }
    }

    private static async Task AcceptLoopAsync(TcpListener listener, CancellationTokenSource cts)
    {
        while (!cts.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await listener.AcceptTcpClientAsync(cts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) { break; }
            catch (ObjectDisposedException) { break; }
            catch (SocketException) { if (cts.IsCancellationRequested) break; await Task.Delay(50).ConfigureAwait(false); continue; }
            catch (Exception ex)
            {
                OmegaLog.Exception("FtpLiteServer.AcceptLoop", ex);
                continue;
            }

            _ = Task.Run(() => HandleClientAsync(client, cts.Token), CancellationToken.None);
        }
    }

    // ---------------------------------------------------------------- sesion

    private static async Task HandleClientAsync(TcpClient client, CancellationToken ct)
    {
        Clients[client] = 0;
        string peer = "?";
        try { peer = (client.Client.RemoteEndPoint as IPEndPoint)?.ToString() ?? "?"; } catch { }
        OmegaLog.Write($"[FtpLite] Conexion de {peer}");

        TcpListener? passiveListener = null;
        try
        {
            client.ReceiveTimeout = 600_000;
            client.SendTimeout = 120_000;
            await using var stream = client.GetStream();
            using var reader = new StreamReader(stream, new UTF8Encoding(false), detectEncodingFromByteOrderMarks: false, bufferSize: 4096, leaveOpen: true);
            await using var writer = new StreamWriter(stream, new UTF8Encoding(false), bufferSize: 4096, leaveOpen: true)
            {
                AutoFlush = true,
                NewLine = "\r\n"
            };

            string cwd = "/";
            IPEndPoint? activeEndpoint = null; // modo activo (PORT), por conexion
            await ReplyAsync(writer, "220 OmegaSolver FTP beta (solo lectura / read-only)").ConfigureAwait(false);

            while (!ct.IsCancellationRequested)
            {
                string? raw = await reader.ReadLineAsync(ct).ConfigureAwait(false);
                if (raw is null) break; // cliente cerro
                string line = raw.TrimEnd('\r');
                if (line.Length == 0) continue;

                int space = line.IndexOf(' ');
                string cmd = (space < 0 ? line : line[..space]).ToUpperInvariant();
                string arg = (space < 0 ? "" : line[(space + 1)..]).Trim();

                switch (cmd)
                {
                    case "USER":
                        await ReplyAsync(writer, "331 Usuario aceptado (anonimo)").ConfigureAwait(false);
                        break;

                    case "PASS":
                        await ReplyAsync(writer, "230 Login ok (anonimo, solo lectura)").ConfigureAwait(false);
                        break;

                    case "QUIT":
                        await ReplyAsync(writer, "221 Hasta pronto").ConfigureAwait(false);
                        return;

                    case "SYST":
                        await ReplyAsync(writer, "215 UNIX Type: L8").ConfigureAwait(false);
                        break;

                    case "FEAT":
                        await ReplyAsync(writer, "211-Features:").ConfigureAwait(false);
                        await ReplyAsync(writer, " UTF8").ConfigureAwait(false);
                        await ReplyAsync(writer, " EPSV").ConfigureAwait(false);
                        await ReplyAsync(writer, " PASV").ConfigureAwait(false);
                        await ReplyAsync(writer, " SIZE").ConfigureAwait(false);
                        await ReplyAsync(writer, " MDTM").ConfigureAwait(false);
                        await ReplyAsync(writer, "211 End").ConfigureAwait(false);
                        break;

                    case "OPTS":
                        await ReplyAsync(writer, "200 OK").ConfigureAwait(false);
                        break;

                    case "NOOP":
                        await ReplyAsync(writer, "200 OK").ConfigureAwait(false);
                        break;

                    case "HELP":
                        await ReplyAsync(writer, "214 Comandos: USER PASS LIST NLST CWD PWD CDUP RETR SIZE MDTM PASV EPSV PORT TYPE QUIT").ConfigureAwait(false);
                        break;

                    case "STAT":
                        await ReplyAsync(writer, "211 OmegaSolver FTP beta, solo lectura").ConfigureAwait(false);
                        break;

                    case "TYPE":
                        await ReplyAsync(writer, "200 Type aceptado (siempre binario)").ConfigureAwait(false);
                        break;

                    case "MODE":
                    case "STRU":
                        await ReplyAsync(writer, "200 OK").ConfigureAwait(false);
                        break;

                    case "PWD":
                    case "XPWD":
                        await ReplyAsync(writer, "257 \"" + cwd.Replace("\"", "\"\"") + "\" es el directorio actual").ConfigureAwait(false);
                        break;

                    case "CWD":
                    {
                        var target = Resolve(cwd, arg);
                        if (target.HasValue && target.Value.IsDir)
                        {
                            cwd = target.Value.Virtual;
                            await ReplyAsync(writer, "250 Directorio cambiado").ConfigureAwait(false);
                        }
                        else
                        {
                            await ReplyAsync(writer, "550 Directorio no encontrado").ConfigureAwait(false);
                        }
                        break;
                    }

                    case "CDUP":
                    {
                        var target = Resolve(cwd, "..");
                        if (target.HasValue && target.Value.IsDir)
                        {
                            cwd = target.Value.Virtual;
                            await ReplyAsync(writer, "250 Directorio cambiado").ConfigureAwait(false);
                        }
                        else
                        {
                            await ReplyAsync(writer, "550 Fuera de la carpeta compartida").ConfigureAwait(false);
                        }
                        break;
                    }

                    case "PASV":
                    {
                        try
                        {
                            passiveListener?.Stop();
                            passiveListener = NewPassiveListener(client);
                            int port = ((IPEndPoint)passiveListener.LocalEndpoint).Port;
                            byte[] ip = PassiveAddress(client).GetAddressBytes();
                            await ReplyAsync(writer, $"227 Entering Passive Mode ({ip[0]},{ip[1]},{ip[2]},{ip[3]},{port / 256},{port % 256})").ConfigureAwait(false);
                        }
                        catch (Exception ex)
                        {
                            passiveListener?.Stop();
                            passiveListener = null;
                            OmegaLog.Exception("FtpLiteServer.PASV", ex);
                            await ReplyAsync(writer, "425 No se pudo abrir el puerto de datos").ConfigureAwait(false);
                        }
                        break;
                    }

                    case "EPSV":
                    {
                        try
                        {
                            passiveListener?.Stop();
                            passiveListener = NewPassiveListener(client);
                            int port = ((IPEndPoint)passiveListener.LocalEndpoint).Port;
                            await ReplyAsync(writer, $"229 Entering Extended Passive Mode (|||{port}|)").ConfigureAwait(false);
                        }
                        catch (Exception ex)
                        {
                            passiveListener?.Stop();
                            passiveListener = null;
                            OmegaLog.Exception("FtpLiteServer.EPSV", ex);
                            await ReplyAsync(writer, "425 No se pudo abrir el puerto de datos").ConfigureAwait(false);
                        }
                        break;
                    }

                    case "PORT":
                    {
                        var endpoint = ParsePort(arg);
                        if (endpoint is null)
                        {
                            await ReplyAsync(writer, "501 Argumento PORT invalido").ConfigureAwait(false);
                        }
                        else
                        {
                            activeEndpoint = endpoint;
                            passiveListener?.Stop();
                            passiveListener = null;
                            await ReplyAsync(writer, "200 PORT ok").ConfigureAwait(false);
                        }
                        break;
                    }

                    case "LIST":
                    case "NLST":
                    {
                        var target = Resolve(cwd, StripListFlags(arg));
                        if (!target.HasValue)
                        {
                            await ReplyAsync(writer, "550 Ruta no encontrada").ConfigureAwait(false);
                            break;
                        }
                        try
                        {
                            await using var data = await OpenDataAsync(passiveListener, activeEndpoint, ct).ConfigureAwait(false);
                            passiveListener = null;
                            if (data is null)
                            {
                                await ReplyAsync(writer, "425 Sin conexion de datos (usa PASV/EPSV/PORT)").ConfigureAwait(false);
                                break;
                            }
                            await ReplyAsync(writer, "150 Abriendo conexion de datos").ConfigureAwait(false);
                            await using var dataWriter = new StreamWriter(data, new UTF8Encoding(false), 8192, leaveOpen: false)
                            {
                                AutoFlush = false,
                                NewLine = "\r\n"
                            };
                            if (cmd == "NLST")
                                await WriteNlstAsync(dataWriter, target.Value).ConfigureAwait(false);
                            else
                                await WriteListAsync(dataWriter, target.Value).ConfigureAwait(false);
                            await dataWriter.FlushAsync().ConfigureAwait(false);
                            await ReplyAsync(writer, "226 Listado completado").ConfigureAwait(false);
                        }
                        catch (Exception ex)
                        {
                            passiveListener?.Stop();
                            passiveListener = null;
                            OmegaLog.Exception($"FtpLiteServer.{cmd}", ex);
                            await ReplyAsync(writer, "426 Transferencia interrumpida").ConfigureAwait(false);
                        }
                        break;
                    }

                    case "SIZE":
                    {
                        var target = Resolve(cwd, arg);
                        if (target.HasValue && target.Value.IsFile)
                        {
                            long len = new FileInfo(target.Value.Full).Length;
                            await ReplyAsync(writer, "213 " + len.ToString(CultureInfo.InvariantCulture)).ConfigureAwait(false);
                        }
                        else
                        {
                            await ReplyAsync(writer, "550 No es un archivo").ConfigureAwait(false);
                        }
                        break;
                    }

                    case "MDTM":
                    {
                        var target = Resolve(cwd, arg);
                        if (target.HasValue && target.Value.IsFile)
                        {
                            string stamp = File.GetLastWriteTimeUtc(target.Value.Full).ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
                            await ReplyAsync(writer, "213 " + stamp).ConfigureAwait(false);
                        }
                        else
                        {
                            await ReplyAsync(writer, "550 No es un archivo").ConfigureAwait(false);
                        }
                        break;
                    }

                    case "RETR":
                    {
                        var target = Resolve(cwd, arg);
                        if (!target.HasValue || !target.Value.IsFile)
                        {
                            await ReplyAsync(writer, "550 Archivo no encontrado").ConfigureAwait(false);
                            break;
                        }
                        try
                        {
                            await using var data = await OpenDataAsync(passiveListener, activeEndpoint, ct).ConfigureAwait(false);
                            passiveListener = null;
                            if (data is null)
                            {
                                await ReplyAsync(writer, "425 Sin conexion de datos (usa PASV/EPSV/PORT)").ConfigureAwait(false);
                                break;
                            }
                            await ReplyAsync(writer, "150 Enviando " + Path.GetFileName(target.Value.Full)).ConfigureAwait(false);
                            long sent = 0;
                            await using (var source = new FileStream(target.Value.Full, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024, FileOptions.SequentialScan))
                            {
                                var buffer = new byte[64 * 1024];
                                int read;
                                while ((read = await source.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
                                {
                                    await data.WriteAsync(buffer.AsMemory(0, read), ct).ConfigureAwait(false);
                                    sent += read;
                                }
                                await data.FlushAsync(ct).ConfigureAwait(false);
                            }
                            OmegaLog.Write($"[FtpLite] RETR {target.Value.Virtual} ({sent} bytes) -> {peer}");
                            await ReplyAsync(writer, "226 Transferencia completada").ConfigureAwait(false);
                        }
                        catch (Exception ex)
                        {
                            passiveListener?.Stop();
                            passiveListener = null;
                            OmegaLog.Exception("FtpLiteServer.RETR", ex);
                            await ReplyAsync(writer, "426 Transferencia interrumpida").ConfigureAwait(false);
                        }
                        break;
                    }

                    // Solo lectura: se rechaza todo lo que escribe o borra.
                    case "STOR":
                    case "STOU":
                    case "APPE":
                    case "DELE":
                    case "MKD":
                    case "XMKD":
                    case "RMD":
                    case "XRMD":
                    case "RNFR":
                    case "RNTO":
                    case "SITE":
                        OmegaLog.Write($"[FtpLite] Escritura rechazada ({cmd} {arg}) de {peer}");
                        await ReplyAsync(writer, "550 Servidor de solo lectura (beta)").ConfigureAwait(false);
                        break;

                    case "AUTH":
                        await ReplyAsync(writer, "502 TLS no disponible en la beta").ConfigureAwait(false);
                        break;

                    case "ABOR":
                        await ReplyAsync(writer, "226 Abortado").ConfigureAwait(false);
                        break;

                    case "REST":
                        await ReplyAsync(writer, "350 Restauracion ignorada (se envia desde 0)").ConfigureAwait(false);
                        break;

                    default:
                        await ReplyAsync(writer, "502 Comando no implementado").ConfigureAwait(false);
                        break;
                }
            }
        }
        catch (OperationCanceledException) { }
        catch (IOException) { } // el cliente cerro la conexion
        catch (SocketException) { }
        catch (ObjectDisposedException) { }
        catch (Exception ex)
        {
            OmegaLog.Exception($"FtpLiteServer.Cliente {peer}", ex);
        }
        finally
        {
            try { passiveListener?.Stop(); } catch { }
            Clients.TryRemove(client, out _);
            try { client.Close(); } catch { }
            OmegaLog.Write($"[FtpLite] Conexion cerrada: {peer}");
        }
    }

    // El endpoint activo (PORT) es por sesion; se lleva fuera del switch.

    // -------------------------------------------------------------- datos

    private static TcpListener NewPassiveListener(TcpClient control)
    {
        // Se escucha en la misma interfaz por la que entro el control.
        IPAddress address = PassiveAddress(control);
        var listener = new TcpListener(address, 0);
        listener.Start();
        return listener;
    }

    private static IPAddress PassiveAddress(TcpClient control)
    {
        try
        {
            if (control.Client.LocalEndPoint is IPEndPoint local &&
                local.Address.AddressFamily == AddressFamily.InterNetwork &&
                !IPAddress.IsLoopback(local.Address))
                return local.Address;
        }
        catch { }
        return FirstPrivateIPv4() ?? IPAddress.Any;
    }

    private static IPAddress? FirstPrivateIPv4()
    {
        try
        {
            string host = Dns.GetHostName();
            foreach (var address in Dns.GetHostAddresses(host))
            {
                if (address.AddressFamily == AddressFamily.InterNetwork &&
                    !IPAddress.IsLoopback(address))
                    return address;
            }
        }
        catch { }
        return null;
    }

    private static IPEndPoint? ParsePort(string arg)
    {
        // h1,h2,h3,h4,p1,p2 (con comas o espacios)
        var parts = arg.Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 6) return null;
        if (!parts.All(p => byte.TryParse(p, out _))) return null;
        var bytes = parts.Select(byte.Parse).ToArray();
        var ip = new IPAddress(new[] { bytes[0], bytes[1], bytes[2], bytes[3] });
        int port = bytes[4] * 256 + bytes[5];
        if (port == 0) return null;
        return new IPEndPoint(ip, port);
    }

    private static async Task<NetworkStream?> OpenDataAsync(TcpListener? passive, IPEndPoint? active, CancellationToken ct)
    {
        if (passive is not null)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(15));
            var client = await passive.AcceptTcpClientAsync(timeout.Token).ConfigureAwait(false);
            passive.Stop();
            return client.GetStream();
        }
        if (active is not null)
        {
            var client = new TcpClient();
            await client.ConnectAsync(active.Address, active.Port, ct).ConfigureAwait(false);
            return client.GetStream();
        }
        return null;
    }

    // ------------------------------------------------------------ listados

    private static async Task WriteListAsync(StreamWriter writer, FtpPath target)
    {
        if (target.IsFile)
        {
            await writer.WriteLineAsync(ListLine(new FileInfo(target.Full))).ConfigureAwait(false);
            return;
        }
        var entries = Directory.GetFileSystemEntries(target.Full).OrderBy(p => p, StringComparer.OrdinalIgnoreCase);
        foreach (string entry in entries)
        {
            var info = new FileInfo(entry);
            await writer.WriteLineAsync(ListLine(info)).ConfigureAwait(false);
        }
    }

    private static async Task WriteNlstAsync(StreamWriter writer, FtpPath target)
    {
        if (target.IsFile)
        {
            await writer.WriteLineAsync(Path.GetFileName(target.Full)).ConfigureAwait(false);
            return;
        }
        var entries = Directory.GetFileSystemEntries(target.Full).OrderBy(p => p, StringComparer.OrdinalIgnoreCase);
        foreach (string entry in entries)
            await writer.WriteLineAsync(Path.GetFileName(entry)).ConfigureAwait(false);
    }

    /// <summary>Linea de listado estilo `ls -l` (clientes y navegadores la entienden).</summary>
    private static string ListLine(FileSystemInfo info)
    {
        bool isDir = info is DirectoryInfo || (info.Attributes & System.IO.FileAttributes.Directory) != 0;
        long size = 0;
        try { if (!isDir) size = ((FileInfo)info).Length; } catch { }

        DateTime modified;
        try { modified = info.LastWriteTime; } catch { modified = DateTime.Now; }
        string date = (DateTime.Now - modified).TotalDays < 180
            ? modified.ToString("MMM dd HH:mm", CultureInfo.InvariantCulture)
            : modified.ToString("MMM dd  yyyy", CultureInfo.InvariantCulture);

        string name = Path.GetFileName(info.FullName);
        string perms = isDir ? "drwxr-xr-x" : "-rw-r--r--";
        return $"{perms}   1 omegasolver omega  {size,12} {date} {name}";
    }

    // -------------------------------------------------------------- rutas

    private readonly record struct FtpPath(string Full, string Virtual, bool IsDir, bool IsFile);

    /// <summary>
    /// Resuelve la ruta FTP (siempre dentro de la carpeta raiz; nunca escapa)
    /// y devuelve la ruta fisica junto a la virtual.
    /// </summary>
    private static FtpPath? Resolve(string cwd, string arg)
    {
        try
        {
            string? root = RootFolder;
            if (root is null) return null;
            string virtualPath = arg;
            if (string.IsNullOrEmpty(virtualPath))
                virtualPath = cwd;
            if (!virtualPath.StartsWith('/'))
                virtualPath = cwd == "/" ? "/" + virtualPath : cwd + "/" + virtualPath;

            string full = Path.GetFullPath(virtualPath);
            string normalizedRoot = root.TrimEnd('/');
            if (full != normalizedRoot &&
                !full.StartsWith(normalizedRoot + '/', StringComparison.Ordinal))
                return null; // intento de escape: bloqueado

            bool isDir = Directory.Exists(full);
            bool isFile = File.Exists(full);
            if (!isDir && !isFile) return null;

            string virtualResult = full == normalizedRoot
                ? "/"
                : full[normalizedRoot.Length..].Replace('\\', '/');
            return new FtpPath(full, virtualResult, isDir, isFile);
        }
        catch
        {
            return null;
        }
    }

    private static string StripListFlags(string arg)
    {
        // "ls -l" de algunos clientes manda "-la" como primer argumento.
        if (arg.StartsWith('-'))
        {
            int space = arg.IndexOf(' ');
            return space < 0 ? "" : arg[(space + 1)..].Trim();
        }
        return arg;
    }

    private static async Task ReplyAsync(StreamWriter writer, string text)
    {
        await writer.WriteLineAsync(text).ConfigureAwait(false);
    }
}
