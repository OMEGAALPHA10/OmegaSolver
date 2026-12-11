using System.IO;
using System.Windows.Threading;
using OmegaSolver.Core;
using OmegaSolver.Modules.Cleanup;
using OmegaSolver.Modules.Toolbox;

namespace OmegaSolver.Features;

/// <summary>
/// Autolimpieza programable (V5): por intervalo, a una hora fija o al iniciar.
/// Limpia TEMP, Windows\Temp, rutas personalizadas y, opcionalmente, caches de
/// navegadores. Genera el mismo reporte que las limpiezas manuales.
/// </summary>
public static class AutoClean
{
    private static DispatcherTimer? _timer;
    private static bool _busy;
    private static DateTime _nextRun = DateTime.MaxValue;

    public static void Start()
    {
        try
        {
            if (_timer is not null)
            {
                try { _timer.Stop(); } catch { }
                _timer = null;
            }

            var settings = Settings.Load();
            if (!settings.AutoCleanEnabled)
            {
                Log.Write(Loc.Get("Auto_Log_Off"));
                return;
            }

            _nextRun = ComputeNext(settings, firstRun: true);
            _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
            _timer.Tick += (_, _) => { try { Tick(); } catch { } };
            _timer.Start();

            string when = settings.AutoCleanDaily
                ? Loc.Get("Auto_Log_Scheduled", settings.AutoCleanTime)
                : Loc.Get("Auto_Log_Started", settings.AutoCleanIntervalMinutes);
            if (settings.AutoCleanOnStartup) when = Loc.Get("Auto_Log_Startup");
            Log.Write(when);
        }
        catch (Exception ex)
        {
            Log.Write(Loc.Get("Auto_Log_Error", ex.Message));
        }
    }

    public static async Task RunNowAsync()
    {
        var settings = Settings.Load();
        await RunAsync(settings);
        _nextRun = ComputeNext(settings, firstRun: false);
    }

    private static DateTime ComputeNext(Settings settings, bool firstRun)
    {
        if (firstRun && settings.AutoCleanOnStartup)
            return DateTime.Now.AddMinutes(2);

        if (settings.AutoCleanDaily)
        {
            var parts = (settings.AutoCleanTime ?? "03:00").Split(':');
            int hour = 3, minute = 0;
            try { hour = int.Parse(parts[0]); } catch { }
            try { if (parts.Length > 1) minute = int.Parse(parts[1]); } catch { }
            if (hour < 0 || hour > 23) hour = 3;
            if (minute < 0 || minute > 59) minute = 0;

            var today = DateTime.Today.AddHours(hour).AddMinutes(minute);
            return today > DateTime.Now ? today : today.AddDays(1);
        }

        int interval = Math.Clamp(settings.AutoCleanIntervalMinutes, 5, 10080);
        return DateTime.Now.AddMinutes(interval);
    }

    private static void Tick()
    {
        if (DateTime.Now < _nextRun) return;
        var settings = Settings.Load();
        if (!settings.AutoCleanEnabled) return;
        _nextRun = ComputeNext(settings, firstRun: false);
        _ = RunAsync(settings);
    }

    private static async Task RunAsync(Settings settings)
    {
        if (_busy) return;
        if (TaskRunner.IsBusy) return;

        _busy = true;
        try
        {
            Log.Write(Loc.Get("Auto_Log_Detached"));
            Ui.SetStatusText(Loc.Get("Auto_Title"));

            var targets = new List<CleanupTarget>();
            try { targets.Add(new CleanupTarget(Path.GetTempPath(), Path.GetTempPath(), false)); } catch { }
            try
            {
                string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
                if (!string.IsNullOrWhiteSpace(windows))
                {
                    string winTemp = Path.Combine(windows, "Temp");
                    targets.Add(new CleanupTarget(winTemp, winTemp, false));
                }
            }
            catch { }
            foreach (var path in settings.CustomCleanPaths)
                if (!string.IsNullOrWhiteSpace(path)) targets.Add(new CleanupTarget(path, path, false));

            if (settings.AutoCleanBrowsers)
            {
                string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                foreach (var cache in new[]
                {
                    Path.Combine(local, @"Microsoft\Edge\User Data\Default\Cache"),
                    Path.Combine(local, @"Google\Chrome\User Data\Default\Cache")
                })
                {
                    if (Directory.Exists(cache)) targets.Add(new CleanupTarget(cache, cache, false));
                }
            }

            DateTime started = DateTime.Now;
            var items = new List<CleanItem>();

            foreach (var target in targets)
            {
                string full;
                try { full = Path.GetFullPath(target.Path); } catch { continue; }
                if (string.IsNullOrWhiteSpace(full) || !Directory.Exists(full)) continue;
                if (SystemTools.IsDriveRoot(full)) continue;

                long before = 0;
                int filesBefore = 0;
                try { (before, filesBefore) = SystemTools.FolderStats(full); } catch { }

                CleanupReport report = await CleanupEngine.RunAsync(
                    new[] { new CleanupTarget(full, full, false) }, null, CancellationToken.None);

                long freedBytes = Math.Max(0, before - SystemTools.FolderSize(full));
                double mb = Math.Round(freedBytes / 1048576d, 2);
                items.Add(new CleanItem(full, report.FilesDeleted > 0 ? report.FilesDeleted : 0, mb));
                if (report.Errors.Count > 0)
                    foreach (var error in report.Errors) Log.Write("[AUTOCLEAN] " + error);
            }

            double totalMb = Math.Round(items.Sum(i => i.MB), 2);
            Log.Write($"[AUTOCLEAN] Autolimpieza completada: {items.Count} ruta(s), {totalMb} MB liberados");

            try
            {
                CleanupReportWindow.Show(Ui.Main, items, Loc.Get("Auto_Title"), started, DateTime.Now - started);
            }
            catch { }

            try { await DiagnosticsService.RunAsync(false); } catch { }
            Ui.SetStatus(Loc.Get("Status_Ready"));
        }
        catch (Exception ex)
        {
            Log.Write(Loc.Get("Auto_Log_Error", ex.Message));
        }
        finally
        {
            _busy = false;
        }
    }
}
