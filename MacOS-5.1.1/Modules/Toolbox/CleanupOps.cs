using System.Diagnostics;
using System.Globalization;
using System.Windows;
using Microsoft.Win32;
using OmegaSolver.Core;
using OmegaSolver.Modules.Cleanup;

namespace OmegaSolver.Modules.Toolbox;

public sealed record CleanItem(string? Path, int Files, double MB, int? EventLogs = null, bool RecycleBin = false);

/// <summary>Limpieza: temporales, profunda, logs, 1-clic, controladores y archivos bloqueados.</summary>
public static class CleanupOps
{
    private static Window? Owner => Ui.Main;

    private static string[] Steps(string prefix, int count)
    {
        var steps = new string[count];
        for (int i = 0; i < count; i++) steps[i] = Loc.Get(prefix + (i + 1));
        return steps;
    }

    private static string WinDir => Environment.GetFolderPath(Environment.SpecialFolder.Windows);
    private static string LocalAppData => Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    private static string SystemDrive => Environment.GetEnvironmentVariable("SystemDrive") ?? "C:";

    private static CleanItem Measure(string path, int files = 0)
    {
        var (bytes, count) = SystemTools.FolderStats(path);
        return new CleanItem(path, count, Math.Round(bytes / 1048576d, 2));
    }

    private static async Task DeleteContentsAsync(string path, CancellationToken ct)
    {
        if (!Directory.Exists(path)) return;
        SystemTools.TakeOwnership(path);
        await CleanupEngine.RunAsync(new[] { new CleanupTarget(path, path, false) }, null, ct);
    }

    /// <summary>Write-OmegaCleanReport.</summary>
    public static double WriteReport(IEnumerable<CleanItem> items)
    {
        int totalFiles = 0;
        double totalMb = 0;
        int count = 0;
        foreach (var item in items)
        {
            if (item is null) continue;
            if (item.EventLogs is not null)
            {
                Log.Write(Loc.Get("Clean_Report_EventLogs", item.EventLogs.Value.ToString(CultureInfo.CurrentCulture)));
                continue;
            }
            if (item.RecycleBin)
            {
                Log.Write(Loc.Get("Clean_Report_RecycleBin"));
                continue;
            }
            if (string.IsNullOrWhiteSpace(item.Path)) continue;
            Log.Write(Loc.Get("Clean_Report_Item", item.Path!,
                item.Files.ToString(CultureInfo.CurrentCulture),
                item.MB.ToString(CultureInfo.CurrentCulture)));
            totalFiles += item.Files;
            totalMb += item.MB;
            count++;
        }
        if (count > 0)
            Log.Write(Loc.Get("Clean_Report_Total", totalFiles.ToString(CultureInfo.CurrentCulture),
                Math.Round(totalMb, 2).ToString(CultureInfo.CurrentCulture),
                count.ToString(CultureInfo.CurrentCulture)));
        return Math.Round(totalMb, 2);
    }

    // ---------- Temporales ----------

    private static List<CleanItem> CollectBasicTemp()
    {
        var items = new List<CleanItem>();
        foreach (var path in new[] { Path.GetTempPath(), Path.Combine(WinDir, "Temp") })
        {
            if (string.IsNullOrWhiteSpace(path)) continue;
            if (Directory.Exists(path))
            {
                var item = Measure(path);
                SystemTools.DeleteFolderContents(path);
                items.Add(item);
            }
            else
            {
                items.Add(new CleanItem(path, 0, 0));
            }
        }

        items.AddRange(CleanCustomPaths(null));
        return items;
    }

    /// <summary>Start-BasicTempCleanup (incluye reporte en el log).</summary>
    public static void BasicTempCleanup()
    {
        Log.Write(Loc.Get("Clean_Basic_Start"));
        try
        {
            WriteReport(CollectBasicTemp());
            Log.Write(Loc.Get("Clean_Basic_Done"));
        }
        catch (Exception ex) { Log.Write(Loc.Get("Clean_Error", ex.Message)); }
    }

    public static async Task TempAsync()
    {
        try
        {
            if (Owner is null) return;
            Log.Write(Loc.Get("Clean_Basic_Start"));
            DateTime started = DateTime.Now;
            List<CleanItem>? items = null;
            await TaskRunner.RunAsync(Owner, Loc.Get("Task_Temp_Title"), Steps("Task_Temp_Step", 3),
                async (_, ct) => items = await Task.Run(CollectBasicTemp, ct),
                600, Loc.Get("Task_Temp_Title"));
            if (items is not null)
            {
                WriteReport(items);
                CleanupReportWindow.Show(Owner, items, Loc.Get("Task_Temp_Title"), started, DateTime.Now - started);
                Log.Write(Loc.Get("Clean_Basic_Done"));
                _ = DiagnosticsService.RunAsync(false);
            }
        }
        catch (Exception ex)
        {
            Log.Write(Loc.Get("Log_TaskError", ex.Message));
            Ui.ShowTaskError("Limpiar Temporales", ex);
        }
    }

    // ---------- Limpieza profunda ----------

    public static async Task DeepCleanAsync()
    {
        try
        {
            if (Owner is null) return;
            if (!Confirm.HeavyAction(Loc.Get("Confirm_DeepClean_Title"), Loc.Get("Confirm_DeepClean_Message"))) return;

            OmegaState.Current.SaveBeforeDeepClean();
            Log.Write(Loc.Get("Clean_Deep_Disabling"));
            SystemTools.Hidden("powercfg.exe", "-h", "off");
            Log.Write(Loc.Get("Clean_Deep_StoppingServices"));
            SystemTools.StopService("wuauserv");
            SystemTools.StopService("FontCache");
            SystemTools.StopService("UsoSvc");
            Log.Write(Loc.Get("Clean_Deep_CleaningCaches"));

            DateTime started = DateTime.Now;
            List<CleanItem>? items = null;
            await TaskRunner.RunAsync(Owner, Loc.Get("Task_DeepClean_Title"), Steps("Task_DeepClean_Step", 5),
                async (progress, ct) =>
                {
                    try
                    {
                        items = await Task.Run(() => DeepCleanWork(progress, ct), ct);
                    }
                    catch
                    {
                        OmegaState.RestoreServices();
                        throw;
                    }
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        try
                        {
                            OmegaState.RestoreServices();
                            if (SystemProfileService.Current.Components.TryGetValue("CleanMgr", out var cleanMgr) && cleanMgr)
                                SystemTools.StartHidden("cleanmgr.exe", "/sagerun:1");
                        }
                        catch (Exception ex) { Log.Write("[WARN] Error restaurando estados de servicios: " + ex.Message); }
                        try
                        {
                            if (items is not null)
                            {
                                WriteReport(items);
                                CleanupReportWindow.Show(Owner, items, Loc.Get("Task_DeepClean_Title"),
                                    started, DateTime.Now - started);
                            }
                        }
                        catch (Exception ex) { Log.Write("[WARN] Error generando reporte de limpieza profunda: " + ex.Message); }
                        _ = DiagnosticsService.RunAsync(false);
                    });
                }, 1800, Loc.Get("Task_DeepClean_Title"));
        }
        catch (Exception ex)
        {
            try { OmegaState.RestoreServices(); } catch { }
            Log.Write(Loc.Get("Log_TaskError", ex.Message));
            Ui.ShowTaskError("Limpieza Profunda", ex);
        }
    }

    private static List<CleanItem> DeepCleanWork(IProgress<string> progress, CancellationToken ct)
    {
        var items = new List<CleanItem>();
        var saved = new Dictionary<string, string?>();
        foreach (var name in new[] { "wuauserv", "bits", "appidsvc", "cryptsvc" })
            saved[name] = SystemTools.ServiceStatus(name) ?? "Running";

        progress.Report("Deteniendo servicios de Windows Update...");
        foreach (var name in new[] { "wuauserv", "bits", "appidsvc", "cryptsvc" })
            SystemTools.StopService(name);
        SystemTools.Wait(TimeSpan.FromMilliseconds(800));

        var targets = new[]
        {
            Path.Combine(WinDir, @"SoftwareDistribution\Download"),
            Path.Combine(WinDir, @"ServiceProfiles\NetworkService\AppData\Local\Microsoft\Windows\DeliveryOptimization\Cache"),
            Path.Combine(WinDir, @"ServiceProfiles\LocalService\AppData\Local\FontCache"),
            Path.Combine(LocalAppData, @"Microsoft\Edge\User Data\Default\Cache"),
            Path.Combine(LocalAppData, @"Google\Chrome\User Data\Default\Cache"),
            Path.GetTempPath(),
            Path.Combine(WinDir, "Temp"),
            Path.Combine(SystemDrive + "\\", "Config.Msi"),
            Path.Combine(SystemDrive + "\\", "AMD")
        };

        foreach (var path in targets)
        {
            ct.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path)) continue;
            progress.Report("Limpiando: " + path);
            var item = Measure(path);
            DeleteContentsAsync(path, ct).GetAwaiter().GetResult();
            items.Add(item);
        }

        progress.Report("Vaciando papelera de reciclaje...");
        CleanupEngine.EmptyRecycleBin();
        items.Add(new CleanItem(null, 0, 0, RecycleBin: true));

        progress.Report("Restaurando servicios de Windows Update...");
        foreach (var (name, wanted) in saved)
        {
            if (string.Equals(wanted ?? "Running", "Running", StringComparison.OrdinalIgnoreCase) &&
                SystemTools.ServiceStatus(name) != "Running")
                SystemTools.StartService(name);
        }

        items.AddRange(CleanCustomPaths(progress));
        return items;
    }

    // ---------- Logs y WinSxS ----------

    public static async Task LogsCleanAsync()
    {
        try
        {
            if (Owner is null) return;
            if (!Confirm.HeavyAction(Loc.Get("Confirm_LogsClean_Title"), Loc.Get("Confirm_LogsClean_Message"))) return;
            Log.Write(Loc.Get("Clean_Logs_Start"));

            DateTime started = DateTime.Now;
            List<CleanItem>? items = null;
            await TaskRunner.RunAsync(Owner, Loc.Get("Task_LogsClean_Title"), Steps("Task_LogsClean_Step", 4),
                async (_, ct) => items = await Task.Run(() => LogsCleanWork(ct), ct),
                900, Loc.Get("Task_LogsClean_Title"));

            if (items is not null)
            {
                WriteReport(items);
                CleanupReportWindow.Show(Owner, items, Loc.Get("Task_LogsClean_Title"), started, DateTime.Now - started);
            }
            try
            {
                SystemTools.StartHidden("DISM.exe", "/Online", "/Cleanup-Image", "/StartComponentCleanup", "/ResetBase");
            }
            catch { }
        }
        catch (Exception ex)
        {
            Log.Write(Loc.Get("Log_TaskError", ex.Message));
            Ui.ShowTaskError("Limpieza de Logs", ex);
        }
    }

    private static List<CleanItem> LogsCleanWork(CancellationToken ct)
    {
        var items = new List<CleanItem>();
        var targets = new (string Path, string Filter)[]
        {
            (Path.Combine(WinDir, "Logs"), "*.log"),
            (Path.Combine(WinDir, @"Logs\CBS"), "*"),
            (Path.Combine(WinDir, "Panther"), "*"),
            (Path.Combine(WinDir, @"SoftwareDistribution\DataStore\Logs"), "*")
        };

        foreach (var (path, filter) in targets)
        {
            ct.ThrowIfCancellationRequested();
            long bytes = 0;
            int files = 0;
            if (Directory.Exists(path))
            {
                var info = new DirectoryInfo(path);
                try
                {
                    foreach (var file in info.EnumerateFiles(filter, SearchOption.AllDirectories))
                    {
                        try { bytes += file.Length; files++; } catch { }
                    }
                }
                catch { }
                try
                {
                    foreach (var file in info.EnumerateFiles(filter, SearchOption.AllDirectories))
                    {
                        try { file.Delete(); } catch { }
                    }
                }
                catch { }
            }
            items.Add(new CleanItem(path, files, Math.Round(bytes / 1048576d, 2)));
        }

        int cleared = ClearEventLogs();
        items.Add(new CleanItem(null, 0, 0, EventLogs: cleared));
        return items;
    }

    private static int ClearEventLogs()
    {
        int cleared = 0;
        try
        {
            var session = System.Diagnostics.Eventing.Reader.EventLogSession.GlobalSession;
            foreach (var name in session.GetLogNames())
            {
                try
                {
                    var info = session.GetLogInformation(name, System.Diagnostics.Eventing.Reader.PathType.LogName);
                    if (info.RecordCount <= 0) continue;
                    session.ClearLog(name);
                    cleared++;
                }
                catch { }
            }
        }
        catch { }
        return cleared;
    }

    // ---------- Limpieza en 1 clic ----------

    public static async Task OneClickAsync()
    {
        try
        {
            if (Owner is null) return;
            if (!Confirm.HeavyAction(Loc.Get("Confirm_FullClean_Title"), Loc.Get("Confirm_FullClean_Message"))) return;
            Log.Write(Loc.Get("Clean_1Click_Start"));

            DateTime started = DateTime.Now;
            List<CleanItem>? items = null;
            await TaskRunner.RunAsync(Owner, Loc.Get("Task_FullClean_Title"), Steps("Task_FullClean_Step", 7),
                async (progress, ct) =>
                {
                    try
                    {
                        items = await Task.Run(() => OneClickWork(progress, ct), ct);
                    }
                    catch
                    {
                        OmegaState.RestoreServices();
                        throw;
                    }
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        try
                        {
                            double totalMb = items is not null ? WriteReport(items) : 0;
                            Log.Write(Loc.Get("Clean_Report_RecycleBin"));
                            Log.Write(Loc.Get("Clean_1Click_Done",
                                Math.Round(totalMb / 1024d, 2).ToString(CultureInfo.CurrentCulture)));
                            if (items is not null)
                                CleanupReportWindow.Show(Owner, items, Loc.Get("Task_FullClean_Title"),
                                    started, DateTime.Now - started);
                        }
                        catch (Exception ex) { Log.Write(Loc.Get("Clean_Error", ex.Message)); }
                        _ = DiagnosticsService.RunAsync(false);
                    });
                }, 1800, Loc.Get("Task_FullClean_Title"));
        }
        catch (Exception ex)
        {
            Log.Write(Loc.Get("Log_TaskError", ex.Message));
            Ui.ShowTaskError("Limpieza 1-Click", ex);
        }
    }

    private static List<CleanItem> OneClickWork(IProgress<string> progress, CancellationToken ct)
    {
        var items = new List<CleanItem>();
        var saved = new Dictionary<string, string?>();
        foreach (var name in new[] { "wuauserv", "bits", "cryptsvc", "appidsvc" })
            saved[name] = SystemTools.ServiceStatus(name) ?? "Running";

        progress.Report("Deteniendo servicios de Windows Update...");
        foreach (var name in new[] { "wuauserv", "bits", "cryptsvc", "appidsvc" })
            SystemTools.StopService(name);
        SystemTools.Wait(TimeSpan.FromMilliseconds(800));

        var targets = new[]
        {
            Path.GetTempPath(),
            Path.Combine(WinDir, "Temp"),
            Path.Combine(WinDir, "Prefetch"),
            Path.Combine(LocalAppData, @"Microsoft\Edge\User Data\Default\Cache"),
            Path.Combine(LocalAppData, @"Google\Chrome\User Data\Default\Cache")
        };

        foreach (var path in targets)
        {
            ct.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path)) continue;
            progress.Report("Limpiando: " + path);
            var item = Measure(path);
            DeleteContentsAsync(path, ct).GetAwaiter().GetResult();
            items.Add(item);
        }

        progress.Report("Vaciando cache DNS...");
        CleanupEngine.FlushDns();

        progress.Report("Vaciando papelera de reciclaje...");
        CleanupEngine.EmptyRecycleBin();

        progress.Report("Restaurando servicios...");
        foreach (var (name, wanted) in saved)
        {
            if (string.Equals(wanted ?? "Running", "Running", StringComparison.OrdinalIgnoreCase) &&
                SystemTools.ServiceStatus(name) != "Running")
                SystemTools.StartService(name);
        }

        items.AddRange(CleanCustomPaths(progress));
        return items;
    }

    // ---------- Rutas personalizadas ----------

    private static IEnumerable<CleanItem> CleanCustomPaths(IProgress<string>? progress)
    {
        var items = new List<CleanItem>();
        List<string> configured;
        try { configured = Settings.Load().CustomCleanPaths ?? new List<string>(); }
        catch { return items; }

        foreach (var raw in configured)
        {
            if (string.IsNullOrWhiteSpace(raw)) continue;
            string full;
            try { full = Path.GetFullPath(raw.Trim().Trim('"')); }
            catch { continue; }
            if (string.IsNullOrWhiteSpace(full)) continue;
            if (!Directory.Exists(full)) continue;
            if (SystemTools.IsDriveRoot(full)) continue;

            progress?.Report("Limpiando: " + full);
            var item = Measure(full);
            SystemTools.TakeOwnership(full);
            try
            {
                foreach (var entry in Directory.EnumerateFileSystemEntries(full))
                {
                    try { SystemTools.DeletePath(entry); } catch { }
                }
            }
            catch { }
            items.Add(item);
        }
        return items;
    }

    // ---------- Controladores ----------

    public static async Task DriversCleanupAsync()
    {
        try
        {
            if (Owner is null) return;
            if (!Confirm.HeavyAction(Loc.Get("Confirm_CleanDrivers_Title"), Loc.Get("Confirm_CleanDrivers_Message"))) return;

            await TaskRunner.RunProcessAsync(Owner, Loc.Get("Task_Drivers_Title"), Steps("Task_Drivers_Step", 4),
                (_, _) =>
                {
                    Process? dism = null;
                    try
                    {
                        OmegaState.Current.SaveBeforeDeepClean();
                        Log.Write(Loc.Get("Drivers_Start"));
                        try { RestorePointService.Create("Before driver cleanup"); } catch { }

                        var output = Path.Combine(Path.GetTempPath(), "OmegaDrivers.txt");
                        var result = ProcessRunner.RunSync(SystemTools.System32("pnputil.exe"), "/enum-drivers", 20000);
                        File.WriteAllText(output, result.Output);
                        Log.Write(Loc.Get("Drivers_Saved", output));
                        Log.Write(Loc.Get("Drivers_Hint"));
                        dism = SystemTools.StartHidden("dism.exe", "/Online", "/Cleanup-Image", "/StartComponentCleanup", "/ResetBase");
                    }
                    catch (Exception ex) { Log.Write(Loc.Get("Drivers_Error", ex.Message)); }
                    return Task.FromResult(new[] { dism });
                }, 900, Loc.Get("Task_Drivers_Title"));
        }
        catch { }
    }

    // ---------- Archivo bloqueado ----------

    public static Task DeleteLockedFileAsync()
    {
        try
        {
            var dialog = new OpenFileDialog
            {
                Title = Loc.Get("LockedFile_Title"),
                Filter = Loc.Get("LockedFile_Filter")
            };
            if (dialog.ShowDialog() != true) return Task.CompletedTask;

            var path = dialog.FileName;
            if (!Confirm.Action(Loc.Get("LockedFile_ConfirmTitle"), Loc.Get("LockedFile_Confirm", path))) return Task.CompletedTask;

            Log.Write(Loc.Get("LockedFile_Attempting", path));
            try
            {
                SystemTools.Hidden("takeown.exe", "/f", path, "/a");
                SystemTools.Hidden("icacls.exe", path, "/grant", "Administrators:F", "/T", "/C");
                File.Delete(path);
                Log.Write(Loc.Get("LockedFile_Deleted", path));
                MessageBox.Show(Loc.Get("LockedFile_Success"), Loc.Get("LockedFile_SuccessTitle"),
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                Log.Write(Loc.Get("LockedFile_CouldNotDelete", ex.Message));
                MessageBox.Show(Loc.Get("LockedFile_ErrorDlg", ex.Message), Loc.Get("LockedFile_ErrorTitle"),
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        catch (Exception ex) { Log.Write(Loc.Get("LockedFile_HandlerError", ex.Message)); }
        return Task.CompletedTask;
    }
}
