using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;

namespace OmegaSolver.Core;

public enum DownloadState
{
    Queued,
    Running,
    Done,
    Failed,
    Cancelled
}

/// <summary>Tarea de descarga (archivo HTTP) o de proceso (winget install/uninstall).</summary>
public sealed class DownloadTask
{
    public Guid Id { get; } = Guid.NewGuid();
    public string Kind { get; init; } = "file";
    public string Title { get; init; } = "";
    public string Subtitle { get; init; } = "";
    public string Url { get; init; } = "";
    public string FileName { get; init; } = "";
    public string Arguments { get; init; } = "";
    public string Destination { get; init; } = "";

    public long TotalBytes { get; set; } = -1;
    public long ReceivedBytes { get; set; }
    public double Progress { get; set; }
    public string Phase { get; set; } = "";
    public string Detail { get; set; } = "";
    public DownloadState State { get; set; } = DownloadState.Queued;
    public string? Error { get; set; }
    public DateTime Created { get; } = DateTime.Now;

    internal CancellationTokenSource? Cts;
    internal Process? Process;
    internal bool CancelRequested;

    /// <summary>Se invoca en el hilo de interfaz al terminar la tarea.</summary>
    public Action<DownloadTask>? Finished { get; set; }

    public bool IsActive => State is DownloadState.Queued or DownloadState.Running;
    public bool IsFile => Kind == "file";
    public double Percent => Math.Clamp(Progress, 0, 100);
    public bool HasFiles => IsFile && State == DownloadState.Done && File.Exists(Destination);
}

/// <summary>Cola global de descargas: la app sigue usable mientras se descarga o instala.</summary>
public static class DownloadCenter
{
    private static readonly List<DownloadTask> Tasks = new();
    private static readonly object Gate = new();
    private static readonly Regex Ansi = new(@"\x1B\[[0-9;?]*[A-Za-z]", RegexOptions.Compiled);
    private static readonly Regex Percent = new(@"(\d{1,3})\s*%", RegexOptions.Compiled);

    private static readonly HttpClient Client = CreateClient();
    private static int _runningFiles;
    private static bool _runningProcess;
    private static int _notifyPending;

    public static event Action? Changed;

    public static string Folder { get; } = ResolveFolder();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
        try
        {
            client.DefaultRequestHeaders.UserAgent.ParseAdd("OmegaSolver/5.1");
        }
        catch { }
        return client;
    }

    private static string ResolveFolder()
    {
        try
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrWhiteSpace(home)) return Path.Combine(home, "Downloads", "OmegaSolver");
        }
        catch { }
        try { return Path.Combine(AppPaths.StateDir, "descargas"); }
        catch { return Path.Combine(Path.GetTempPath(), "OmegaSolver-descargas"); }
    }

    public static IReadOnlyList<DownloadTask> Snapshot()
    {
        lock (Gate) return Tasks.ToArray();
    }

    public static int ActiveCount()
    {
        lock (Gate) return Tasks.Count(t => t.IsActive);
    }

    public static DownloadTask EnqueueFile(string title, string subtitle, string url, string fileName)
    {
        string name = SafeFileName(string.IsNullOrWhiteSpace(fileName) ? LastSegment(url) : fileName);
        var task = new DownloadTask
        {
            Kind = "file",
            Title = title,
            Subtitle = subtitle,
            Url = url,
            FileName = name,
            Destination = Path.Combine(Folder, name)
        };
        Add(task);
        return task;
    }

    public static DownloadTask EnqueueWinget(string title, string packageId, bool uninstall,
        Action<DownloadTask>? finished = null)
    {
        string safe = packageId.Replace("\"", "");
        var task = new DownloadTask
        {
            Kind = uninstall ? "uninstall" : "winget",
            Title = title,
            Subtitle = packageId,
            Arguments = uninstall
                ? "uninstall --id \"" + safe + "\" --exact --silent --disable-interactivity"
                : "install --id \"" + safe + "\" --exact --silent --disable-interactivity --accept-package-agreements --accept-source-agreements",
            Finished = finished
        };
        Add(task);
        return task;
    }

    private static void Add(DownloadTask task)
    {
        lock (Gate) Tasks.Insert(0, task);
        Notify();
        Pump();
    }

    public static void Cancel(DownloadTask task)
    {
        bool queued = false;
        bool running = false;
        lock (Gate)
        {
            if (task.State == DownloadState.Queued) { task.State = DownloadState.Cancelled; queued = true; }
            else if (task.State == DownloadState.Running) { task.CancelRequested = true; running = true; }
        }

        if (queued)
        {
            Notify();
            Pump();
            return;
        }
        if (!running) return;

        try { task.Cts?.Cancel(); } catch { }
        try { if (task.Process is { HasExited: false }) task.Process.Kill(entireProcessTree: true); } catch { }
        Notify();
    }

    public static void CancelAllActive()
    {
        foreach (var task in Snapshot())
            if (task.IsActive) Cancel(task);
    }

    public static void Remove(DownloadTask task)
    {
        lock (Gate)
        {
            if (task.IsActive) return;
            Tasks.Remove(task);
        }
        Notify();
    }

    public static void ClearFinished()
    {
        lock (Gate) Tasks.RemoveAll(t => !t.IsActive);
        Notify();
    }

    public static void Retry(DownloadTask task)
    {
        lock (Gate)
        {
            if (task.IsActive) return;
            task.State = DownloadState.Queued;
            task.Progress = 0;
            task.ReceivedBytes = 0;
            task.TotalBytes = -1;
            task.Detail = "";
            task.Phase = "";
            task.Error = null;
            task.CancelRequested = false;
            task.Cts = null;
            task.Process = null;
        }
        Notify();
        Pump();
    }

    private static void Pump()
    {
        var start = new List<DownloadTask>();
        lock (Gate)
        {
            foreach (var task in Tasks)
            {
                if (task.State != DownloadState.Queued) continue;
                if (task.IsFile)
                {
                    if (_runningFiles >= 2) continue;
                    _runningFiles++;
                }
                else
                {
                    if (_runningProcess) continue;
                    _runningProcess = true;
                }
                task.State = DownloadState.Running;
                start.Add(task);
            }
        }

        foreach (var task in start)
        {
            Notify();
            if (task.IsFile) _ = RunFileAsync(task);
            else _ = RunProcessAsync(task);
        }
    }

    private static async Task RunFileAsync(DownloadTask task)
    {
        var cts = new CancellationTokenSource();
        task.Cts = cts;
        string part = task.Destination + ".part";
        try
        {
            Directory.CreateDirectory(Folder);
            using var request = new HttpRequestMessage(HttpMethod.Get, task.Url);
            using var response = await Client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cts.Token);
            response.EnsureSuccessStatusCode();

            task.TotalBytes = response.Content.Headers.ContentLength ?? -1;
            task.Phase = "connect";
            task.Progress = 0;
            Notify();

            await using var input = await response.Content.ReadAsStreamAsync(cts.Token);
            await using var output = new FileStream(part, FileMode.Create, FileAccess.Write, FileShare.None,
                131072, useAsync: true);

            var buffer = new byte[131072];
            var clock = Stopwatch.StartNew();
            long lastBytes = 0;
            double lastSeconds = 0;
            int read;
            while ((read = await input.ReadAsync(buffer, cts.Token)) > 0)
            {
                await output.WriteAsync(buffer.AsMemory(0, read), cts.Token);
                task.ReceivedBytes += read;
                if (task.TotalBytes > 0) task.Progress = task.ReceivedBytes * 100.0 / task.TotalBytes;

                double seconds = clock.Elapsed.TotalSeconds;
                if (seconds - lastSeconds >= 0.35)
                {
                    double speed = (task.ReceivedBytes - lastBytes) / Math.Max(0.001, seconds - lastSeconds);
                    lastBytes = task.ReceivedBytes;
                    lastSeconds = seconds;
                    task.Detail = Describe(task, speed);
                    Notify();
                }
            }

            await output.FlushAsync(cts.Token);
            output.Close();
            File.Move(part, task.Destination, overwrite: true);
            Finish(task, DownloadState.Done);
        }
        catch (OperationCanceledException)
        {
            TryDelete(part);
            Finish(task, DownloadState.Cancelled);
        }
        catch (Exception ex)
        {
            TryDelete(part);
            Finish(task, DownloadState.Failed, ex.Message);
        }
    }

    private static async Task RunProcessAsync(DownloadTask task)
    {
        var cts = new CancellationTokenSource();
        task.Cts = cts;
        task.Phase = "start";
        task.Progress = 3;
        task.Detail = "";
        Notify();

        var startInfo = new ProcessStartInfo(WingetPath(), task.Arguments)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };

        try
        {
            using var process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
            task.Process = process;
            process.OutputDataReceived += (_, e) => { if (!string.IsNullOrWhiteSpace(e.Data)) HandleLine(task, e.Data); };
            process.ErrorDataReceived += (_, e) => { if (!string.IsNullOrWhiteSpace(e.Data)) HandleLine(task, e.Data); };

            if (!process.Start())
            {
                Finish(task, DownloadState.Failed, "winget no se pudo iniciar");
                return;
            }

            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            await using var registration = cts.Token.Register(() =>
            {
                try { if (!process.HasExited) process.Kill(entireProcessTree: true); } catch { }
            });

            await process.WaitForExitAsync();
            try { process.WaitForExit(2000); } catch { }

            if (task.CancelRequested || cts.IsCancellationRequested)
                Finish(task, DownloadState.Cancelled);
            else if (process.ExitCode == 0)
                Finish(task, DownloadState.Done);
            else
                Finish(task, DownloadState.Failed, "winget terminó con código " + process.ExitCode);
        }
        catch (OperationCanceledException)
        {
            Finish(task, DownloadState.Cancelled);
        }
        catch (Exception ex)
        {
            Finish(task, DownloadState.Failed, ex.Message);
        }
        finally
        {
            task.Process = null;
        }
    }

    /// <summary>Ruta completa de winget.exe: bajo elevación el alias de WindowsApps puede no estar en PATH.</summary>
    private static string WingetPath()
    {
        try
        {
            string alias = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                @"Microsoft\WindowsApps\winget.exe");
            if (File.Exists(alias)) return alias;

            string path = Environment.GetEnvironmentVariable("PATH") ?? "";
            foreach (var dir in path.Split(';'))
            {
                if (string.IsNullOrWhiteSpace(dir)) continue;
                string candidate = Path.Combine(dir.Trim(), "winget.exe");
                if (File.Exists(candidate)) return candidate;
            }
        }
        catch { }
        return "winget.exe";
    }

    private static void HandleLine(DownloadTask task, string raw)
    {
        string line;
        try { line = Ansi.Replace(raw, "").Trim(); }
        catch { line = raw.Trim(); }
        if (line.Length == 0) return;
        if (line.Length > 160) line = line[..160];

        task.Detail = line;

        var percent = Percent.Match(line);
        if (percent.Success && int.TryParse(percent.Groups[1].Value, out int value))
        {
            task.Phase = "download";
            task.Progress = Math.Clamp(value, 1, 99);
            return;
        }

        if (line.Contains("Downloading", StringComparison.OrdinalIgnoreCase))
        {
            task.Phase = "download";
            if (task.Progress < 20) task.Progress = 20;
        }
        else if (line.Contains("Installing", StringComparison.OrdinalIgnoreCase) ||
                 line.Contains("Starting package install", StringComparison.OrdinalIgnoreCase))
        {
            task.Phase = "install";
            if (task.Progress < 75) task.Progress = 75;
        }
        else if (line.Contains("Found ", StringComparison.OrdinalIgnoreCase))
        {
            task.Phase = "resolve";
            if (task.Progress < 8) task.Progress = 8;
        }
        else if (line.Contains("Successfully", StringComparison.OrdinalIgnoreCase))
        {
            task.Phase = "done";
            if (task.Progress < 98) task.Progress = 98;
        }
        else if (line.Contains("Uninstalling", StringComparison.OrdinalIgnoreCase))
        {
            task.Phase = "uninstall";
            if (task.Progress < 60) task.Progress = 60;
        }
        else
        {
            return;
        }
        Notify();
    }

    private static void Finish(DownloadTask task, DownloadState state, string? error = null)
    {
        lock (Gate)
        {
            task.State = state;
            task.Error = error;
            if (state == DownloadState.Done) task.Progress = 100;
            if (task.IsFile) _runningFiles = Math.Max(0, _runningFiles - 1);
            else _runningProcess = false;
        }

        if (state == DownloadState.Done)
            Log.Write("[OK] Descarga completada: " + task.Title);
        else if (state == DownloadState.Failed)
            Log.Write("[WARN] Descarga fallida: " + task.Title + " - " + error);
        else if (state == DownloadState.Cancelled)
            Log.Write("[INFO] Descarga cancelada: " + task.Title);

        Notify();
        var callback = task.Finished;
        if (callback is not null)
        {
            try
            {
                var app = Application.Current;
                if (app is not null)
                    app.Dispatcher.BeginInvoke(new Action(() => { try { callback(task); } catch { } }));
                else callback(task);
            }
            catch { }
        }
        Pump();
    }

    private static string Describe(DownloadTask task, double bytesPerSecond)
    {
        string done = FormatBytes(task.ReceivedBytes);
        string total = task.TotalBytes > 0 ? FormatBytes(task.TotalBytes) : "?";
        string speed = bytesPerSecond > 0 ? FormatBytes((long)bytesPerSecond) + "/s" : "…";
        if (task.TotalBytes > 0 && bytesPerSecond > 1)
        {
            double left = (task.TotalBytes - task.ReceivedBytes) / bytesPerSecond;
            if (left > 0 && left < 86400)
                return done + " / " + total + "  ·  " + speed + "  ·  quedan " + FormatSpan(left);
        }
        return done + " / " + total + "  ·  " + speed;
    }

    public static string FormatBytes(long bytes)
    {
        string[] units = { "B", "KB", "MB", "GB", "TB" };
        double value = Math.Max(0, bytes);
        int unit = 0;
        while (value >= 1024 && unit < units.Length - 1) { value /= 1024; unit++; }
        return unit == 0 ? value.ToString("0") + " B" : value.ToString("0.0") + " " + units[unit];
    }

    private static string FormatSpan(double seconds)
    {
        var span = TimeSpan.FromSeconds(seconds);
        if (span.TotalHours >= 1) return span.ToString(@"h\:mm\:ss");
        return span.ToString(@"m\:ss");
    }

    private static string LastSegment(string url)
    {
        try
        {
            var uri = new Uri(url);
            string name = Path.GetFileName(uri.AbsolutePath);
            return string.IsNullOrWhiteSpace(name) ? "descarga.bin" : Uri.UnescapeDataString(name);
        }
        catch { return "descarga.bin"; }
    }

    private static string SafeFileName(string name)
    {
        foreach (char bad in Path.GetInvalidFileNameChars())
            name = name.Replace(bad, '_');
        return string.IsNullOrWhiteSpace(name) ? "descarga.bin" : name;
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { }
    }

    private static void Notify()
    {
        if (Interlocked.Exchange(ref _notifyPending, 1) == 1) return;
        var app = Application.Current;
        if (app is null)
        {
            Interlocked.Exchange(ref _notifyPending, 0);
            SafeChanged();
            return;
        }
        try
        {
            app.Dispatcher.BeginInvoke(new Action(() =>
            {
                Interlocked.Exchange(ref _notifyPending, 0);
                SafeChanged();
            }));
        }
        catch
        {
            Interlocked.Exchange(ref _notifyPending, 0);
        }
    }

    private static void SafeChanged()
    {
        try { Changed?.Invoke(); } catch { }
    }
}
