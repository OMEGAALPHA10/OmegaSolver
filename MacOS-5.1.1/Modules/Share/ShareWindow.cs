using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using OmegaSolver.Core;
using OmegaSolver.UI;

namespace OmegaSolver.Modules.Share;

/// <summary>Show-OmegaShareFilesWindow: transferencia por Robocopy (SMB) o subida FTP.</summary>
public static class ShareWindow
{
    public static void Show(MainWindow owner)
    {
        try
        {
            var palette = Palettes.Current();
            if (palette is null) return;

            var localIps = GetLocalIps();
            string ips = localIps.Count > 0
                ? string.Join("\n", localIps.Select(ip => "  • " + ip.Address + "  (" + ip.Interface + ")"))
                : Loc.Get("Share_NoIPs");

            var values = new Dictionary<string, string>
            {
                ["env"] = "$env",
                ["ipListStr"] = ips,
                ["shareWindowTitle"] = Loc.Get("Share_WindowTitle"),
                ["shareHeader"] = Loc.Get("Share_Header"),
                ["shareSubHeader"] = Loc.Get("Share_SubHeader"),
                ["shareYourIPs"] = Loc.Get("Share_YourIPs"),
                ["shareCopyIP"] = Loc.Get("Share_CopyIP"),
                ["shareMethod"] = Loc.Get("Share_Method"),
                ["shareMethod_Robocopy"] = Loc.Get("Share_Method_Robocopy"),
                ["shareMethod_FTP"] = Loc.Get("Share_Method_FTP"),
                ["shareHintRobocopy"] = Loc.Get("Share_Hint_Robocopy"),
                ["shareRemoteDetails"] = Loc.Get("Share_RemoteDetails"),
                ["shareRemoteIP"] = Loc.Get("Share_RemoteIP"),
                ["shareShareName"] = Loc.Get("Share_ShareName"),
                ["shareSmbUser"] = Loc.Get("Share_SmbUser"),
                ["shareSmbPass"] = Loc.Get("Share_SmbPass"),
                ["shareRoboOptions"] = Loc.Get("Share_RoboOptions"),
                ["shareRoboXD"] = Loc.Get("Share_RoboXD"),
                ["shareRoboXF"] = Loc.Get("Share_RoboXF"),
                ["shareRoboMinAge"] = Loc.Get("Share_RoboMinAge"),
                ["shareFtpPort"] = Loc.Get("Share_FtpPort"),
                ["shareFtpPath"] = Loc.Get("Share_FtpPath"),
                ["shareFtpUser"] = Loc.Get("Share_FtpUser"),
                ["shareFtpPass"] = Loc.Get("Share_FtpPass"),
                ["shareLocalFolder"] = Loc.Get("Share_LocalFolder"),
                ["shareBrowse"] = Loc.Get("Share_Browse"),
                ["shareDirection"] = Loc.Get("Share_Direction"),
                ["shareSend"] = Loc.Get("Share_Send"),
                ["shareReceive"] = Loc.Get("Share_Receive"),
                ["shareStatus"] = Loc.Get("Share_Status"),
                ["shareStartTransfer"] = Loc.Get("Share_StartTransfer"),
                ["shareCancel"] = Loc.Get("Share_Cancel"),
                ["shareClose"] = Loc.Get("Share_Close")
            };

            var window = ViewLoader.Load("Share", values);
            ViewLoader.Prepare(window, palette, "SF", owner);

            new Controller(window, localIps).Run();
        }
        catch (Exception ex)
        {
            Log.Write(Loc.Get("Share_LoadError", ex.Message));
            try
            {
                MessageBox.Show(Loc.Get("Share_LoadErrorDlg", ex.Message), Loc.Get("Error_Title"),
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
            catch { }
        }
    }

    private sealed record LocalIp(string Address, string Interface, int PrefixLength);

    private sealed class Controller
    {
        private readonly Window _window;
        private readonly List<LocalIp> _localIps;
        private readonly ComboBox _method;
        private readonly TextBlock _hint;
        private readonly StackPanel _panelSmb;
        private readonly StackPanel _panelFtp;
        private readonly TextBox _remoteIp;
        private readonly TextBox _shareName;
        private readonly TextBox _smbUser;
        private readonly PasswordBox _smbPass;
        private readonly TextBox _ftpPort;
        private readonly TextBox _ftpPath;
        private readonly TextBox _ftpUser;
        private readonly PasswordBox _ftpPass;
        private readonly TextBox _localFolder;
        private readonly RadioButton _send;
        private readonly RadioButton _receive;
        private readonly TextBox _logBox;
        private readonly Button _start;

        public Controller(Window window, List<LocalIp> localIps)
        {
            _window = window;
            _localIps = localIps;
            _method = ViewLoader.Find<ComboBox>(window, "cmbShareMethod")!;
            _hint = ViewLoader.Find<TextBlock>(window, "lblMethodHint")!;
            _panelSmb = ViewLoader.Find<StackPanel>(window, "panelSMB")!;
            _panelFtp = ViewLoader.Find<StackPanel>(window, "panelFTP")!;
            _remoteIp = ViewLoader.Find<TextBox>(window, "txtRemoteIP")!;
            _shareName = ViewLoader.Find<TextBox>(window, "txtShareName")!;
            _smbUser = ViewLoader.Find<TextBox>(window, "txtSmbUser")!;
            _smbPass = ViewLoader.Find<PasswordBox>(window, "txtSmbPass")!;
            _ftpPort = ViewLoader.Find<TextBox>(window, "txtFtpPort")!;
            _ftpPath = ViewLoader.Find<TextBox>(window, "txtFtpPath")!;
            _ftpUser = ViewLoader.Find<TextBox>(window, "txtFtpUser")!;
            _ftpPass = ViewLoader.Find<PasswordBox>(window, "txtFtpPass")!;
            _localFolder = ViewLoader.Find<TextBox>(window, "txtLocalFolder")!;
            _send = ViewLoader.Find<RadioButton>(window, "radSend")!;
            _receive = ViewLoader.Find<RadioButton>(window, "radReceive")!;
            _logBox = ViewLoader.Find<TextBox>(window, "txtShareLog")!;
            _start = ViewLoader.Find<Button>(window, "btnShareStart")!;
        }

        public void Run()
        {
            try
            {
                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
                if (!string.IsNullOrWhiteSpace(desktop)) _localFolder.Text = desktop;
            }
            catch { }

            var copyIp = ViewLoader.Find<Button>(_window, "btnCopyIP");
            if (copyIp is not null)
                copyIp.Click += (_, _) =>
                {
                    try
                    {
                        if (_localIps.Count == 0) return;
                        Clipboard.SetText(_localIps[0].Address);
                        LogLine("* IP: " + _localIps[0].Address);
                    }
                    catch { }
                };

            var browse = ViewLoader.Find<Button>(_window, "btnBrowseFolder");
            if (browse is not null)
                browse.Click += (_, _) =>
                {
                    try
                    {
                        var dialog = new Microsoft.Win32.OpenFolderDialog
                        {
                            Title = Loc.Get("Share_SelectFolder")
                        };
                        if (Directory.Exists(_localFolder.Text)) dialog.InitialDirectory = _localFolder.Text;
                        if (dialog.ShowDialog(_window) == true) _localFolder.Text = dialog.FolderName;
                    }
                    catch { }
                };

            _method.SelectionChanged += (_, _) =>
            {
                try
                {
                    if (_method.SelectedIndex == 0)
                    {
                        _panelSmb.Visibility = Visibility.Visible;
                        _panelFtp.Visibility = Visibility.Collapsed;
                        _receive.IsEnabled = true;
                        _hint.Text = Loc.Get("Share_Hint_Robocopy");
                    }
                    else
                    {
                        _panelSmb.Visibility = Visibility.Collapsed;
                        _panelFtp.Visibility = Visibility.Visible;
                        if (_receive.IsChecked == true) _send.IsChecked = true;
                        _receive.IsEnabled = false;
                        _hint.Text = Loc.Get("Share_Hint_FTP");
                    }
                }
                catch { }
            };

            var close = ViewLoader.Find<Button>(_window, "btnShareClose");
            if (close is not null) close.Click += (_, _) => { try { _window.Close(); } catch { } };
            var cancel = ViewLoader.Find<Button>(_window, "btnShareCancel");
            if (cancel is not null) cancel.Click += (_, _) => { try { _window.Close(); } catch { } };

            _window.MouseLeftButtonDown += (_, e) =>
            {
                try
                {
                    if (e.OriginalSource is Button or TextBox or ComboBox or PasswordBox) return;
                    if (e.ButtonState == MouseButtonState.Pressed && e.LeftButton == MouseButtonState.Pressed)
                        _window.DragMove();
                }
                catch { }
            };

            _start.Click += async (_, _) => await TransferAsync();

            ViewLoader.SubBounds(_window, 780, 720);
            _window.ShowDialog();
        }

        // ------------------------------------------------------------- transfer

        private async Task TransferAsync()
        {
            bool smbAuthenticated = false;
            string? unc = null;
            WebClient? client = null;
            bool started = false;
            try
            {
                int method = _method.SelectedIndex;
                string remoteIp = (_remoteIp.Text ?? "").Trim();
                string localDir = (_localFolder.Text ?? "").Trim();
                bool send = _send.IsChecked == true;

                if (string.IsNullOrWhiteSpace(remoteIp))
                {
                    LogLine(Loc.Get("Share_MissingRemoteIP"));
                    return;
                }
                if (Regex.IsMatch(remoteIp, @"[\\/\s:]") ||
                    !Regex.IsMatch(remoteIp, @"^[A-Za-z0-9][A-Za-z0-9.-]{0,252}[A-Za-z0-9]$|^[A-Za-z0-9]$"))
                {
                    LogLine("IP/nombre de equipo no valido. Usa una IPv4 (ej. 192.168.1.100) o nombre de host.");
                    return;
                }
                if (string.IsNullOrWhiteSpace(localDir) || !Directory.Exists(localDir))
                {
                    LogLine(Loc.Get("Share_LocalFolderMissing", localDir));
                    return;
                }

                _start.IsEnabled = false;
                started = true;

                if (method == 0)
                {
                    await RunSmbAsync(remoteIp, localDir, send,
                        value => smbAuthenticated = value,
                        value => unc = value);
                }
                else
                {
                    client = await RunFtpAsync(remoteIp, localDir, send);
                }
            }
            catch (Exception ex)
            {
                LogLine(Loc.Get("Share_Error", ex.Message));
                try { Log.Write("[WARN] Error en transferencia de archivos: " + ex.Message); } catch { }
            }
            finally
            {
                if (smbAuthenticated && !string.IsNullOrWhiteSpace(unc))
                {
                    try
                    {
                        string netExe = Path.Combine(Environment.SystemDirectory, "net.exe");
                        ProcessRunner.RunSync(netExe,
                            "use " + QuoteArg(unc) + " /delete /y", 30000);
                    }
                    catch { }
                }
                try { client?.Dispose(); } catch { }
                if (started) _start.IsEnabled = true;
            }
        }

        private async Task RunSmbAsync(string remoteIp, string localDir, bool send,
            Action<bool> authenticated, Action<string> setUnc)
        {
            string shareName = (_shareName.Text ?? "").Trim().TrimEnd('\\');
            if (string.IsNullOrWhiteSpace(shareName)) shareName = "Users";
            if (Regex.IsMatch(shareName, @"[\\/:*?""<>|\x00-\x1F]"))
            {
                LogLine("Nombre de recurso SMB no valido. Introduce solo el nombre de la carpeta compartida, sin barras ni caracteres especiales.");
                return;
            }

            string unc = "\\\\" + remoteIp + "\\" + shareName;
            setUnc(unc);
            LogLine(Loc.Get("Share_RobocopyMode"));
            LogLine(Loc.Get("Share_UncPath", unc));
            LogLine(Loc.Get("Share_LocalPath", localDir));

            var args = new List<string>();
            AddCheck(args, "chkRoboE", "/E");
            AddCheck(args, "chkRoboMir", "/MIR");
            AddCheck(args, "chkRoboMove", "/MOVE");
            AddCheck(args, "chkRoboPurge", "/PURGE");
            AddCheck(args, "chkRoboMT", "/MT:16");
            AddCheck(args, "chkRoboZ", "/Z");
            AddCheck(args, "chkRoboB", "/B");
            AddCheck(args, "chkRoboTee", "/TEE");
            AddCheck(args, "chkRoboNP", "/NP");
            AddCheck(args, "chkRoboETA", "/ETA");
            AddCheck(args, "chkRoboXO", "/XO");
            AddCheck(args, "chkRoboXN", "/XN");
            AddCheck(args, "chkRoboXC", "/XC");
            AddCheck(args, "chkRoboXJ", "/XJ");
            AddCheck(args, "chkRoboSL", "/SL");
            AddCheck(args, "chkRoboCopyAll", "/COPYALL");
            AddCheck(args, "chkRoboDcopyT", "/DCOPY:T");
            AddCheck(args, "chkRoboV", "/V");
            if (Check("chkRoboLog"))
                args.Add("/LOG+:" + Path.Combine(Path.GetTempPath(), "OmegaRobo.log"));

            var retries = ViewLoader.Find<TextBox>(_window, "txtRoboR");
            string rVal = retries?.Text.Trim() ?? "";
            args.Add(Regex.IsMatch(rVal, @"^\d{1,3}$") ? "/R:" + rVal : "/R:2");

            var xdBox = ViewLoader.Find<TextBox>(_window, "txtRoboXD");
            if (xdBox is not null && !string.IsNullOrWhiteSpace(xdBox.Text))
            {
                var list = xdBox.Text.Split(',').Select(v => v.Trim())
                    .Where(v => v.Length > 0).ToList();
                if (list.Any(v => Regex.IsMatch(v, @"[\x00-\x1F]")))
                {
                    LogLine("La lista /XD contiene caracteres no validos.");
                    return;
                }
                if (list.Count > 0) { args.Add("/XD"); args.AddRange(list); }
            }

            var xfBox = ViewLoader.Find<TextBox>(_window, "txtRoboXF");
            if (xfBox is not null && !string.IsNullOrWhiteSpace(xfBox.Text))
            {
                var list = xfBox.Text.Split(',').Select(v => v.Trim())
                    .Where(v => v.Length > 0).ToList();
                if (list.Any(v => Regex.IsMatch(v, @"[\x00-\x1F]")))
                {
                    LogLine("La lista /XF contiene caracteres no validos.");
                    return;
                }
                if (list.Count > 0) { args.Add("/XF"); args.AddRange(list); }
            }

            var minAgeBox = ViewLoader.Find<TextBox>(_window, "txtRoboMinAge");
            if (minAgeBox is not null && !string.IsNullOrWhiteSpace(minAgeBox.Text))
            {
                if (!int.TryParse(minAgeBox.Text.Trim(), out int minAge) || minAge < 0 || minAge > 32768)
                {
                    LogLine("MINAGE debe ser un numero entero entre 0 y 32768.");
                    return;
                }
                args.Add("/MINAGE:" + minAge);
            }

            var processArgs = new List<string>();
            if (send) { processArgs.Add(localDir); processArgs.Add(unc); }
            else { processArgs.Add(unc); processArgs.Add(localDir); }
            processArgs.AddRange(args);

            LogLine("   Opciones: " + string.Join(" ", args.Where(a => a.StartsWith('/'))));
            LogLine(send ? Loc.Get("Share_Sending") : Loc.Get("Share_Receiving"));

            string smbUser = (_smbUser.Text ?? "").Trim();
            if (!string.IsNullOrWhiteSpace(smbUser))
            {
                if (string.IsNullOrEmpty(_smbPass.Password))
                {
                    LogLine("Se indico usuario SMB pero no contrasena; se comprobara la sesion de Windows existente sin abrir un prompt oculto.");
                }
                else
                {
                    try
                    {
                        string netExe = Path.Combine(Environment.SystemDirectory, "net.exe");
                        string netArgs = "use " + QuoteArg(unc) + " " + QuoteArg(_smbPass.Password) +
                                         " /user:" + QuoteArg(smbUser) + " /persistent:no";
                        var net = ProcessRunner.RunSync(netExe, netArgs, 30000);
                        if (net.ExitCode == 0)
                        {
                            authenticated(true);
                            LogLine("   Sesion SMB autenticada como " + smbUser);
                        }
                        else
                        {
                            LogLine("   No se pudo autenticar SMB (codigo " + net.ExitCode + "). Se comprobara el acceso existente.");
                            if (!string.IsNullOrWhiteSpace(net.Output)) LogLine(net.Output.Trim());
                        }
                    }
                    catch (Exception ex)
                    {
                        LogLine("   Error autenticando SMB: " + ex.Message);
                    }
                }
            }

            if (!Directory.Exists(unc))
            {
                LogLine(Loc.Get("Share_CannotAccess", unc));
                LogLine(Loc.Get("Share_CheckShare"));
                LogLine(Loc.Get("Share_CheckFirewall"));
                return;
            }

            string command = string.Join(" ", processArgs.Select(QuoteArg));
            ProcessResult result;
            using (var cts = new CancellationTokenSource(TimeSpan.FromMinutes(10)))
            {
                try
                {
                    result = await ProcessRunner.RunAsync("robocopy.exe", command, null, cts.Token);
                }
                catch (OperationCanceledException)
                {
                    LogLine("Transferencia cancelada: se alcanzo el limite de 10 minutos.");
                    return;
                }
            }

            foreach (var line in result.Output.Split('\n'))
            {
                string trimmed = line.TrimEnd('\r');
                if (trimmed.Length > 0) LogLine(trimmed);
            }

            if (result.ExitCode < 8)
            {
                LogLine("");
                LogLine(Loc.Get("Share_TransferComplete", result.ExitCode));
                Log.Write(Loc.Get("Share_RobocopyDone"));
            }
            else
            {
                LogLine("");
                LogLine(Loc.Get("Share_TransferErrors", result.ExitCode));
            }
        }

        private async Task<WebClient?> RunFtpAsync(string remoteIp, string localDir, bool send)
        {
            if (!send)
            {
                LogLine(Loc.Get("Share_FtpDownload_NotSupported"));
                return null;
            }

            string port = (_ftpPort.Text ?? "").Trim();
            if (string.IsNullOrWhiteSpace(port)) port = "2121";
            if (!int.TryParse(port, out int portNumber) || portNumber < 1 || portNumber > 65535)
            {
                LogLine("Puerto FTP no valido. Introduce un numero entre 1 y 65535.");
                return null;
            }

            string path = (_ftpPath.Text ?? "").Trim();
            if (string.IsNullOrWhiteSpace(path)) path = "/";
            if (!path.StartsWith('/')) path = "/" + path;
            if (Regex.IsMatch(path, @"[\r\n?#]") ||
                path.Split('/').Any(segment => segment == ".."))
            {
                LogLine("Ruta FTP no valida. No uses saltos de linea, consultas ni segmentos ..");
                return null;
            }

            string user = (_ftpUser.Text ?? "").Trim();
            string pass = _ftpPass.Password;
            if (string.IsNullOrWhiteSpace(user)) user = "anonymous";

            string root = "ftp://" + remoteIp + ":" + portNumber;
            var baseSegments = path.Trim('/').Split('/')
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Select(Uri.EscapeDataString).ToList();
            string baseUrl = root;
            if (baseSegments.Count > 0) baseUrl += "/" + string.Join("/", baseSegments);
            LogLine(Loc.Get("Share_FtpMode", baseUrl));

#pragma warning disable SYSLIB0014
            var client = new WebClient { Encoding = Encoding.UTF8 };
            client.Credentials = new NetworkCredential(user, pass);
#pragma warning restore SYSLIB0014

            var files = Directory.GetFiles(localDir, "*", SearchOption.AllDirectories);
            LogLine(Loc.Get("Share_Uploading", files.Length));
            if (files.Length == 0)
            {
                LogLine("No se encontraron archivos en la carpeta local para subir.");
                return client;
            }

            var knownDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string currentDir = root;
            foreach (var segment in baseSegments)
            {
                currentDir += "/" + segment;
                EnsureFtpDirectory(currentDir, client.Credentials, knownDirs);
            }

            int ok = 0, fail = 0;
            await Task.Run(() =>
            {
                string localRoot = Path.GetFullPath(localDir).TrimEnd('\\', '/');
                foreach (var file in files)
                {
                    try
                    {
                        string relative = Path.GetRelativePath(localRoot, file).Replace('\\', '/');
                        var segments = relative.Split('/')
                            .Where(s => !string.IsNullOrEmpty(s)).ToArray();
                        if (segments.Length == 0) throw new InvalidOperationException(
                            "No se pudo calcular la ruta relativa del archivo.");

                        if (segments.Length > 1)
                        {
                            string dirUrl = baseUrl;
                            for (int i = 0; i < segments.Length - 1; i++)
                            {
                                dirUrl += "/" + Uri.EscapeDataString(segments[i]);
                                EnsureFtpDirectory(dirUrl, client.Credentials, knownDirs);
                            }
                        }

                        string encodedRelative = string.Join("/", segments.Select(Uri.EscapeDataString));
                        string targetUrl = baseUrl.TrimEnd('/') + "/" + encodedRelative;
                        client.UploadFile(targetUrl, file);
                        Interlocked.Increment(ref ok);
                        LogLine("   OK: " + relative);
                    }
                    catch (Exception ex)
                    {
                        Interlocked.Increment(ref fail);
                        LogLine("   Error subiendo " + Path.GetFileName(file) + ": " + ex.Message);
                    }
                }
            });

            LogLine("");
            LogLine(Loc.Get("Share_UploadDone", ok, fail));
            return client;
        }

        private static void EnsureFtpDirectory(string directoryUrl, ICredentials credentials, HashSet<string> known)
        {
            lock (known)
            {
                if (!known.Add(directoryUrl)) return;
            }
#pragma warning disable SYSLIB0014
            try
            {
                var request = (FtpWebRequest)WebRequest.Create(directoryUrl);
                request.Method = WebRequestMethods.Ftp.MakeDirectory;
                request.Credentials = credentials;
                request.UseBinary = true;
                request.KeepAlive = false;
                using var response = request.GetResponse();
            }
            catch (WebException)
            {
                // El directorio remoto ya existe (550): la subida determinara si es escribible.
            }
            catch { }
#pragma warning restore SYSLIB0014
        }

        // ------------------------------------------------------------- helpers

        private bool Check(string name)
        {
            var box = ViewLoader.Find<CheckBox>(_window, name);
            return box?.IsChecked == true;
        }

        private void AddCheck(List<string> args, string name, string option)
        {
            if (Check(name)) args.Add(option);
        }

        private void LogLine(string message)
        {
            try
            {
                void Append()
                {
                    _logBox.AppendText("[" + DateTime.Now.ToString("HH:mm:ss") + "] " + message + "\n");
                    _logBox.ScrollToEnd();
                }
                if (_logBox.Dispatcher.CheckAccess()) Append();
                else _logBox.Dispatcher.BeginInvoke((Action)Append, DispatcherPriority.Background);
            }
            catch { }
        }

        private static string QuoteArg(string value)
        {
            if (value.Length == 0) return "\"\"";
            if (Regex.IsMatch(value, "[\\s\"]"))
            {
                string inner = Regex.Replace(value, "(\\\\*)\"", "$1$1\\\"");
                inner = Regex.Replace(inner, "(\\\\+)$", "$1$1");
                return "\"" + inner + "\"";
            }
            return value;
        }
    }

    private static List<LocalIp> GetLocalIps()
    {
        var result = new List<LocalIp>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (adapter.OperationalStatus != OperationalStatus.Up) continue;
                if (adapter.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                if (adapter.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                try
                {
                    foreach (var unicast in adapter.GetIPProperties().UnicastAddresses)
                    {
                        if (unicast.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        string ip = unicast.Address.ToString();
                        if (ip.StartsWith("127.") || ip.StartsWith("169.254.")) continue;
                        if (!seen.Add(ip)) continue;
                        result.Add(new LocalIp(ip, adapter.Name, unicast.PrefixLength));
                    }
                }
                catch { }
            }
        }
        catch { }

        if (result.Count == 0)
        {
            try
            {
                foreach (var address in Dns.GetHostAddresses(Dns.GetHostName()))
                {
                    if (address.AddressFamily != AddressFamily.InterNetwork) continue;
                    string ip = address.ToString();
                    if (ip.StartsWith("127.") || ip.StartsWith("169.254.")) continue;
                    if (!seen.Add(ip)) continue;
                    result.Add(new LocalIp(ip, "Network", 24));
                }
            }
            catch { }
        }
        return result;
    }
}
