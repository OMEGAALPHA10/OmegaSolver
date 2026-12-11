using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Windows;
using OmegaSolver.Core;
using OmegaSolver.Features;

namespace OmegaSolver.Modules.Toolbox;

/// <summary>Acciones de reparacion de la ventana principal (SFC/DISM/CHKDSK/energia/red/revert).</summary>
public static class RepairOps
{
    private static Window? Owner => Ui.Main;

    private static string[] Steps(string prefix, int count)
    {
        var steps = new string[count];
        for (int i = 0; i < count; i++) steps[i] = Loc.Get(prefix + (i + 1));
        return steps;
    }

    private static bool Advanced => Ui.Main?.chkAdvanced.IsChecked == true;

    // ---------- Procesos base ----------

    private static Process? StartSfc(RepairDrive info)
    {
        if (!info.HasWindows)
        {
            Log.Write(Loc.Get("Repair_NotApplicable_SFC"));
            return null;
        }
        if (info.IsSystemDrive)
        {
            Log.Write(Loc.Get("Repair_SFC_Online"));
            return SystemTools.StartHidden("cmd.exe", "/c", "sfc /scannow");
        }
        Log.Write(Loc.Get("Repair_SFC_Offline"));
        return SystemTools.StartHidden("cmd.exe", "/c",
            "sfc /scannow /offbootdir=" + info.Root + " /offwindir=" + info.Root + "Windows");
    }

    private static Process? StartDism(RepairDrive info)
    {
        if (!info.HasWindows)
        {
            Log.Write(Loc.Get("Repair_NotApplicable_DISM"));
            return null;
        }
        if (Advanced)
        {
            var choices = RepairOptions.ShowDism(info);
            if (choices is null) return null;
            var flags = new List<string>();
            if (choices.Check) flags.Add("/CheckHealth");
            if (choices.Scan) flags.Add("/ScanHealth");
            if (choices.Restore) flags.Add("/RestoreHealth");
            if (choices.Cleanup) flags.Add("/StartComponentCleanup");
            if (choices.ResetBase) flags.Add("/ResetBase");
            var baseArg = info.IsSystemDrive ? "/Online" : "/Image:" + info.Root;
            Log.Write(Loc.Get("Repair_Log_DISM", baseArg + " " + string.Join(" ", flags)));
            return SystemTools.StartHidden("cmd.exe", "/c",
                "DISM " + baseArg + " /Cleanup-Image " + string.Join(" ", flags));
        }
        if (info.IsSystemDrive)
        {
            Log.Write(Loc.Get("Repair_DISM_Online"));
            return SystemTools.StartHidden("cmd.exe", "/c", "DISM /Online /Cleanup-Image /RestoreHealth");
        }
        Log.Write(Loc.Get("Repair_DISM_Offline"));
        return SystemTools.StartHidden("cmd.exe", "/c",
            "DISM /Image:" + info.Root + " /Cleanup-Image /RestoreHealth");
    }

    private static Process? StartChkdsk(RepairDrive info)
    {
        if (Advanced)
        {
            var choices = RepairOptions.ShowChkdsk(info);
            if (choices is null) return null;
            var flags = new List<string>();
            if (choices.Fix || choices.BadSectors) flags.Add("/f");
            if (choices.BadSectors) flags.Add("/r");
            if (flags.Count == 0 && choices.Scan) flags.Add("/scan");
            Log.Write(Loc.Get("Repair_Log_CHKDSK", info.Drive + " " + string.Join(" ", flags)));
            return SystemTools.StartHidden("cmd.exe", "/c",
                "chkdsk " + info.Drive + " " + string.Join(" ", flags));
        }
        Log.Write(Loc.Get("Repair_CHKDSK_Checking", info.Drive));
        return SystemTools.StartHidden("cmd.exe", "/c", "chkdsk " + info.Drive + " /f");
    }

    // ---------- Botones ----------

    public static async Task SfcAsync()
    {
        try
        {
            var info = DriveService.Selected();
            if (info is null || Owner is null) return;
            if (!Confirm.Action(Loc.Get("Confirm_SFC_Title"), Loc.Get("Confirm_SFC_Message", info.Drive),
                    MessageBoxImage.Information)) return;

            await TaskRunner.RunProcessAsync(Owner, Loc.Get("Task_SFC_Title"), Steps("Task_SFC_Step", 4),
                (_, _) => Task.FromResult(new[] { StartSfc(info) }), 900, Loc.Get("Task_SFC_Title"));
        }
        catch (Exception ex) { Log.Write(Loc.Get("Clean_Error", ex.Message)); }
    }

    public static async Task DismAsync()
    {
        try
        {
            var info = DriveService.Selected();
            if (info is null || Owner is null) return;
            if (!Confirm.Action(Loc.Get("Confirm_DISM_Title"), Loc.Get("Confirm_DISM_Message", info.Drive),
                    MessageBoxImage.Information)) return;

            await TaskRunner.RunProcessAsync(Owner, Loc.Get("Task_DISM_Title"), Steps("Task_DISM_Step", 4),
                (_, _) => Task.FromResult(new[] { StartDism(info) }), 900, Loc.Get("Task_DISM_Title"));
        }
        catch (Exception ex) { Log.Write(Loc.Get("Clean_Error", ex.Message)); }
    }

    public static async Task ChkdskAsync()
    {
        try
        {
            var info = DriveService.Selected();
            if (info is null || Owner is null) return;
            if (!Confirm.Action(Loc.Get("Confirm_CHKDSK_Title"), Loc.Get("Confirm_CHKDSK_Message", info.Drive))) return;

            await TaskRunner.RunProcessAsync(Owner, Loc.Get("Task_CHKDSK_Title"), Steps("Task_CHKDSK_Step", 4),
                (_, _) => Task.FromResult(new[] { StartChkdsk(info) }), 900, Loc.Get("Task_CHKDSK_Title"));
        }
        catch (Exception ex) { Log.Write(Loc.Get("Clean_Error", ex.Message)); }
    }

    public static Task DefragAsync()
    {
        try
        {
            var info = DriveService.Selected();
            if (info is null) return Task.CompletedTask;

            switch (DriveService.MediaType(info.Drive))
            {
                case "SSD":
                    MessageBox.Show(Loc.Get("SSD_Blocked_Message", info.Drive), Loc.Get("SSD_Blocked_Title"),
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    Log.Write(Loc.Get("SSD_Blocked_Log", info.Drive));
                    return Task.CompletedTask;
                case "Unknown":
                    MessageBox.Show(Loc.Get("Unknown_Blocked_Message", info.Drive), Loc.Get("Unknown_Blocked_Title"),
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return Task.CompletedTask;
            }

            if (!Confirm.Action(Loc.Get("Confirm_Optimize_Title"), Loc.Get("Confirm_Optimize_Message", info.Drive),
                    MessageBoxImage.Information)) return Task.CompletedTask;
            Log.Write("* dfrgui.exe...");
            SystemTools.StartShell("dfrgui.exe");
        }
        catch { }
        return Task.CompletedTask;
    }

    public static async Task MaxPowerAsync()
    {
        try
        {
            if (Owner is null) return;
            await TaskRunner.RunAsync(Owner, Loc.Get("Task_MaxPower_Title"), Steps("Task_MaxPower_Step", 3),
                async (_, _) =>
                {
                    await Task.Run(() =>
                    {
                        OmegaState.Current.SaveBeforePowerPlanChange();
                        SystemTools.Hidden("powercfg.exe", "-setactive", OmegaState.Current.PowerPlan.TargetSchemeGuid!);
                    });
                }, 900, Loc.Get("Task_MaxPower_Title"));
        }
        catch { }
    }

    public static async Task FlushDnsAsync()
    {
        try
        {
            if (Owner is null) return;
            await TaskRunner.RunAsync(Owner, Loc.Get("Task_FlushDNS_Title"), Steps("Task_FlushDNS_Step", 2),
                async (_, _) => await Task.Run(() => SystemTools.Hidden("ipconfig.exe", "/flushdns")),
                900, Loc.Get("Task_FlushDNS_Title"));
        }
        catch { }
    }

    public static async Task ResetNetAsync()
    {
        try
        {
            if (Owner is null) return;
            if (!Confirm.Action(Loc.Get("Confirm_ResetNet_Title"), Loc.Get("Confirm_ResetNet_Message"))) return;
            await TaskRunner.RunAsync(Owner, Loc.Get("Task_ResetNet_Title"), Steps("Task_ResetNet_Step", 3),
                async (_, _) => await Task.Run(() => SystemTools.Hidden("netsh.exe", "winsock", "reset")),
                900, Loc.Get("Task_ResetNet_Title"));
        }
        catch { }
    }

    public static async Task QosAsync()
    {
        try
        {
            if (Owner is null) return;
            await TaskRunner.RunAsync(Owner, Loc.Get("Task_QoS_Title"), Steps("Task_QoS_Step", 3),
                async (_, _) =>
                {
                    await Task.Run(() =>
                    {
                        OmegaState.Current.SaveBeforeQoSChange();
                        using var key = Microsoft.Win32.Registry.LocalMachine.CreateSubKey(
                            @"SOFTWARE\Policies\Microsoft\Windows\Psched");
                        key?.SetValue("NonBestEffortLimit", 0, Microsoft.Win32.RegistryValueKind.DWord);
                    });
                }, 900, Loc.Get("Task_QoS_Title"));
        }
        catch { }
    }

    public static async Task FullRepairAsync()
    {
        try
        {
            if (Owner is null) return;
            if (!Confirm.Action(Loc.Get("Confirm_FullRepair_Title"), Loc.Get("Confirm_FullRepair_Message"))) return;
            var info = DriveService.Selected();

            await TaskRunner.RunProcessAsync(Owner, Loc.Get("Task_FullRepair_Title"), Steps("Task_FullRepair_Step", 6),
                (_, _) =>
                {
                    CleanupOps.BasicTempCleanup();
                    SystemTools.Hidden("ipconfig.exe", "/flushdns");
                    var processes = new List<Process?>();
                    if (info is not null)
                    {
                        processes.Add(StartSfc(info));
                        processes.Add(StartDism(info));
                    }
                    return Task.FromResult(processes.ToArray());
                }, 900, Loc.Get("Task_FullRepair_Title"));
        }
        catch (Exception ex)
        {
            Log.Write(Loc.Get("Log_TaskError", ex.Message));
            Ui.ShowTaskError("Reparacion Completa", ex);
        }
    }

    public static async Task RevertAsync()
    {
        try
        {
            if (Owner is null) return;
            if (!Confirm.Action(Loc.Get("Revert_Confirm_Title"), Loc.Get("Revert_Confirm_Message"))) return;

            await TaskRunner.RunAsync(Owner, Loc.Get("Task_Revert_Title"), Steps("Task_Revert_Step", 4),
                async (_, _) => await Task.Run(RevertChanges),
                900, Loc.Get("Task_Revert_Title"));
        }
        catch { }
    }

    private static void RevertChanges()
    {
        Log.Write(Loc.Get("Revert_Start"));
        try
        {
            var state = OmegaState.Current;
            if (!string.IsNullOrWhiteSpace(state.PowerPlan.OriginalSchemeGuid))
            {
                SystemTools.Hidden("powercfg.exe", "-setactive", state.PowerPlan.OriginalSchemeGuid!);
                Log.Write(Loc.Get("Revert_PowerRestored"));
            }

            const string qosSub = @"SOFTWARE\Policies\Microsoft\Windows\Psched";
            try
            {
                using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(qosSub);
                if (key is not null)
                {
                    if (state.QoS.OriginalValueExists && state.QoS.OriginalValue is not null)
                    {
                        SystemTools.Hidden("reg.exe", "add", @"HKLM\" + qosSub, "/v", "NonBestEffortLimit",
                            "/t", "REG_DWORD", "/d", state.QoS.OriginalValue.Value.ToString(CultureInfo.InvariantCulture),
                            "/f");
                        Log.Write(Loc.Get("Revert_QoSRestored"));
                    }
                    else
                    {
                        SystemTools.Hidden("reg.exe", "delete", @"HKLM\" + qosSub, "/v", "NonBestEffortLimit", "/f");
                        Log.Write(Loc.Get("Revert_QoSRemoved"));
                    }
                }
            }
            catch { }

            if (state.FastStartup.OriginalHibernationEnabled == true)
            {
                SystemTools.Hidden("powercfg.exe", "-h", "on");
                Log.Write(Loc.Get("Revert_Hibernation"));
            }

            OmegaState.RestoreServices();
            Log.Write(Loc.Get("Revert_Done"));
        }
        catch (Exception ex) { Log.Write(Loc.Get("Clean_Error", ex.Message)); }
    }

    public static async Task RestorePointAsync()
    {
        try
        {
            if (Owner is null) return;
            if (!Confirm.Action(Loc.Get("Confirm_RestorePoint_Title"), Loc.Get("Confirm_RestorePoint_Message"))) return;

            (bool Ok, string Message) enable = (false, string.Empty);
            (bool Ok, string Message, DateTime? Created, int TotalPoints) point = default;

            await TaskRunner.RunAsync(Owner, Loc.Get("Task_RestorePoint_Title"), Steps("Task_RestorePoint_Step", 4),
                async (_, ct) =>
                {
                    (enable, point) = await Task.Run(() =>
                    {
                        var enabled = RestorePointService.Enable();
                        var created = RestorePointService.Create("OmegaSolver V4.4.1 - Manual Restore Point");
                        return (enabled, created);
                    }, ct);

                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        try
                        {
                            if (point.Ok)
                            {
                                Log.Write(enable.Ok ? Loc.Get("Restore_Enabled") : Loc.Get("Restore_CouldNotEnable"));
                                Log.Write(Loc.Get("Restore_Created", Environment.GetEnvironmentVariable("SystemDrive")));
                                MessageBox.Show(Loc.Get("Restore_Success"), Loc.Get("Restore_SuccessTitle"),
                                    MessageBoxButton.OK, MessageBoxImage.Information);
                            }
                            else
                            {
                                var message = string.IsNullOrWhiteSpace(point.Message) ? "unknown" : point.Message;
                                Log.Write(Loc.Get("Restore_Error", message));
                                MessageBox.Show(Loc.Get("Restore_ErrorDlg", message), Loc.Get("Restore_ErrorTitle"),
                                    MessageBoxButton.OK, MessageBoxImage.Error);
                            }
                        }
                        catch { }
                    });
                }, 900, Loc.Get("Task_RestorePoint_Title"));
        }
        catch (Exception ex)
        {
            Log.Write(Loc.Get("Log_TaskError", ex.Message));
            Ui.ShowTaskError("Punto de Restauracion", ex);
        }
    }

    public static async Task StartupManagerAsync()
    {
        try
        {
            if (Owner is null) return;
            Log.Write(Loc.Get("Startup_Analyzing"));

            await TaskRunner.RunAsync(Owner, Loc.Get("Task_Startup_Title"), Steps("Task_Startup_Step", 3),
                async (_, ct) =>
                {
                    List<StartupEntry>? items = null;
                    try { items = await Task.Run(Hardware.StartupPrograms, ct); } catch { }
                    Application.Current.Dispatcher.Invoke(() => ShowStartup(items));
                }, 120, Loc.Get("Task_Startup_Title"), reportErrors: false);
        }
        catch { }
    }

    private static void ShowStartup(List<StartupEntry>? items)
    {
        try
        {
            if (items is null)
            {
                Log.Write(Loc.Get("Startup_Error", "Win32_StartupCommand"));
                return;
            }
            if (items.Count == 0)
            {
                MessageBox.Show(Loc.Get("Startup_NoPrograms"), Loc.Get("Startup_Title"),
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var header = Loc.Get("Startup_Header", items.Count);
            var locLabel = Loc.Get("Startup_Location");
            var cmdLabel = Loc.Get("Startup_Command");
            var report = new StringBuilder(header + "\n\n");
            foreach (var item in items)
            {
                report.Append("* ").Append(item.Name).Append('\n');
                report.Append("  ").Append(locLabel).Append(": ").Append(item.Location).Append('\n');
                report.Append("  ").Append(cmdLabel).Append(":  ").Append(item.Command).Append("\n\n");
                Log.Write("* " + item.Name + " [" + item.Location + "]");
            }
            Ui.SetRecommendations(report.ToString());
            MessageBox.Show(Loc.Get("Startup_Found", items.Count), Loc.Get("Startup_Title"),
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { Log.Write(Loc.Get("Startup_Error", ex.Message)); }
    }

    public static async Task AnalyzeUpdatesAsync()
    {
        try
        {
            if (Owner is null) return;
            Log.Write(Loc.Get("Updates_Analyzing"));

            await TaskRunner.RunAsync(Owner, Loc.Get("Task_Updates_Title"), Steps("Task_Updates_Step", 3),
                async (_, ct) =>
                {
                    List<HotfixEntry>? updates = null;
                    try { updates = await Task.Run(Hardware.InstalledUpdates, ct); } catch { }
                    Application.Current.Dispatcher.Invoke(() => ShowUpdates(updates));
                }, 120, Loc.Get("Task_Updates_Title"), reportErrors: false);
        }
        catch { }
    }

    private static void ShowUpdates(List<HotfixEntry>? updates)
    {
        try
        {
            if (updates is null)
            {
                Log.Write(Loc.Get("Updates_Error", "Get-HotFix"));
                return;
            }
            var report = new StringBuilder(Loc.Get("Updates_Header") + "\n\n");
            report.Append(FormatTable(updates.Take(15).ToList()));
            Ui.SetRecommendations(report.ToString());
            Log.Write(Loc.Get("Updates_Found", updates.Count));
        }
        catch (Exception ex) { Log.Write(Loc.Get("Updates_Error", ex.Message)); }
    }

    /// <summary>Aproximacion a Format-Table -AutoSize de PowerShell.</summary>
    private static string FormatTable(List<HotfixEntry> rows)
    {
        var headers = new[] { "HotFixID", "Description", "InstalledOn" };
        var cells = rows.Select(r => new[]
        {
            r.HotFixId,
            r.Description,
            r.InstalledOn?.ToString("g", CultureInfo.CurrentCulture) ?? ""
        }).ToList();

        var widths = new int[3];
        for (int i = 0; i < 3; i++)
        {
            widths[i] = headers[i].Length;
            foreach (var row in cells) widths[i] = Math.Max(widths[i], row[i].Length);
        }

        string Line(string[] values) =>
            string.Join(" ", values.Select((v, i) => i == values.Length - 1 ? v : v.PadRight(widths[i]))).TrimEnd();

        var builder = new StringBuilder();
        builder.AppendLine(Line(headers));
        builder.AppendLine(Line(widths.Select(w => new string('-', w)).ToArray()));
        foreach (var row in cells) builder.AppendLine(Line(row));
        return builder.ToString();
    }
}
