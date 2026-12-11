using System.Windows;
using System.Windows.Controls;
using OmegaSolver.Core;

namespace OmegaSolver.Features;

public sealed record DismChoices(bool Check, bool Scan, bool Restore, bool Cleanup, bool ResetBase);

public sealed record ChkdskChoices(bool Scan, bool Fix, bool BadSectors);

/// <summary>Sub-dialogos de opciones DISM/CHKDSK del modo avanzado (Feature.RepairOptions.ps1).</summary>
public static class RepairOptions
{
    public static DismChoices? ShowDism(RepairDrive? info)
    {
        try
        {
            var drive = info?.Drive ?? "C:";
            var values = new Dictionary<string, string>
            {
                ["doTitle"] = Loc.Get("DismOpt_Title"),
                ["doHeader"] = Loc.Get("DismOpt_Header"),
                ["doSub"] = Loc.Get("DismOpt_Sub", drive),
                ["doOffline"] = info is not null && !info.IsSystemDrive ? Loc.Get("DismOpt_OfflineNote", drive) : string.Empty,
                ["doCheck"] = Loc.Get("DismOpt_Check"),
                ["doScan"] = Loc.Get("DismOpt_Scan"),
                ["doRestore"] = Loc.Get("DismOpt_Restore"),
                ["doClean"] = Loc.Get("DismOpt_Cleanup"),
                ["doReset"] = Loc.Get("DismOpt_ResetBase"),
                ["doRun"] = Loc.Get("DismOpt_Run"),
                ["doCancel"] = Loc.Get("Opt_Cancel")
            };
            var window = ViewLoader.Load("DismOpt", values);
            ViewLoader.Prepare(window, Palettes.Current()!, "SF", Ui.Main);

            var chkCheck = ViewLoader.Find<CheckBox>(window, "chkDOCheck");
            var chkScan = ViewLoader.Find<CheckBox>(window, "chkDOScan");
            var chkRestore = ViewLoader.Find<CheckBox>(window, "chkDORestore");
            var chkCleanup = ViewLoader.Find<CheckBox>(window, "chkDOCleanup");
            var chkReset = ViewLoader.Find<CheckBox>(window, "chkDOResetBase");
            var btnRun = ViewLoader.Find<Button>(window, "btnDORun");
            var btnCancel = ViewLoader.Find<Button>(window, "btnDOCancel");
            var lblOffline = ViewLoader.Find<TextBlock>(window, "lblDOOffline");
            if (lblOffline is not null && string.IsNullOrWhiteSpace(values["doOffline"]))
                lblOffline.Visibility = Visibility.Collapsed;

            if (ProfileService.IsRestricted && chkReset is not null)
            {
                chkReset.IsChecked = false;
                chkReset.IsEnabled = false;
                chkReset.ToolTip = Loc.Get("Policy_GPO_Short");
            }

            DismChoices? result = null;
            if (btnRun is not null)
            {
                btnRun.Click += (_, _) =>
                {
                    if (!(chkCheck?.IsChecked == true || chkScan?.IsChecked == true || chkRestore?.IsChecked == true ||
                          chkCleanup?.IsChecked == true || chkReset?.IsChecked == true))
                    {
                        MessageBox.Show(Loc.Get("Opt_NoneSelected"), Loc.Get("Opt_NoneSelected_Title"),
                            MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }
                    result = new DismChoices(chkCheck?.IsChecked == true, chkScan?.IsChecked == true,
                        chkRestore?.IsChecked == true, chkCleanup?.IsChecked == true, chkReset?.IsChecked == true);
                    window.Close();
                };
            }
            if (btnCancel is not null) btnCancel.Click += (_, _) => window.Close();

            ViewLoader.SubBounds(window, 560, 470);
            window.ShowDialog();
            return result;
        }
        catch (Exception ex)
        {
            Log.Write(Loc.Get("Log_TaskError", ex.Message));
            return null;
        }
    }

    public static ChkdskChoices? ShowChkdsk(RepairDrive? info)
    {
        try
        {
            var drive = info?.Drive ?? "C:";
            var values = new Dictionary<string, string>
            {
                ["ckTitle"] = Loc.Get("ChkOpt_Title"),
                ["ckHeader"] = Loc.Get("ChkOpt_Header", drive),
                ["ckSub"] = Loc.Get("ChkOpt_Sub"),
                ["ckScan"] = Loc.Get("ChkOpt_Scan"),
                ["ckFix"] = Loc.Get("ChkOpt_Fix"),
                ["ckBad"] = Loc.Get("ChkOpt_Bad"),
                ["ckRun"] = Loc.Get("ChkOpt_Run"),
                ["ckCancel"] = Loc.Get("Opt_Cancel")
            };
            var window = ViewLoader.Load("ChkOpt", values);
            ViewLoader.Prepare(window, Palettes.Current()!, "SF", Ui.Main);

            var chkScan = ViewLoader.Find<CheckBox>(window, "chkCKScan");
            var chkFix = ViewLoader.Find<CheckBox>(window, "chkCKFix");
            var chkBad = ViewLoader.Find<CheckBox>(window, "chkCKBad");
            var btnRun = ViewLoader.Find<Button>(window, "btnCKRun");
            var btnCancel = ViewLoader.Find<Button>(window, "btnCKCancel");

            if (ProfileService.IsRestricted)
            {
                foreach (var gated in new[] { chkFix, chkBad })
                {
                    if (gated is null) continue;
                    gated.IsChecked = false;
                    gated.IsEnabled = false;
                    gated.ToolTip = Loc.Get("Policy_GPO_Short");
                }
            }

            ChkdskChoices? result = null;
            if (btnRun is not null)
            {
                btnRun.Click += (_, _) =>
                {
                    if (!(chkScan?.IsChecked == true || chkFix?.IsChecked == true || chkBad?.IsChecked == true))
                    {
                        MessageBox.Show(Loc.Get("Opt_NoneSelected"), Loc.Get("Opt_NoneSelected_Title"),
                            MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }
                    result = new ChkdskChoices(chkScan?.IsChecked == true, chkFix?.IsChecked == true,
                        chkBad?.IsChecked == true);
                    window.Close();
                };
            }
            if (btnCancel is not null) btnCancel.Click += (_, _) => window.Close();

            ViewLoader.SubBounds(window, 540, 400);
            window.ShowDialog();
            return result;
        }
        catch (Exception ex)
        {
            Log.Write(Loc.Get("Log_TaskError", ex.Message));
            return null;
        }
    }
}
