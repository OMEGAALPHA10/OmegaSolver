using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace OmegaSolver.Core;

public sealed record DiagResult(long JunkBytes, long TotalBytes, long FreeBytes, string BatteryState);

/// <summary>Barra de basura real (SystemInfo-3567-3740 + OmegaDiagScanWork).</summary>
public static class DiagnosticsService
{
    private static readonly (string Label, Func<string?> Path)[] Targets =
    {
        ("Temporales", () => Path.GetTempPath()),
        ("Windows Temp", () => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp")),
        ("WinUpdate", () => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),
            @"SoftwareDistribution\Download")),
        ("DeliveryOpt", () => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),
            @"ServiceProfiles\NetworkService\AppData\Local\Microsoft\Windows\DeliveryOptimization\Cache")),
        ("Edge Cache", () => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            @"Microsoft\Edge\User Data\Default\Cache")),
        ("Chrome Cache", () => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            @"Google\Chrome\User Data\Default\Cache"))
    };

    public static DiagResult Scan(CancellationToken ct = default)
    {
        long junkBytes = 0;
        foreach (var (_, path) in Targets)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                var folder = path();
                if (string.IsNullOrWhiteSpace(folder)) continue;
                var info = new DirectoryInfo(folder);
                foreach (var file in info.EnumerateFiles("*", SearchOption.AllDirectories))
                {
                    if (ct.IsCancellationRequested) break;
                    try { junkBytes += file.Length; } catch { }
                }
            }
            catch { }
        }

        long totalBytes = 0, freeBytes = 0;
        try
        {
            var systemDrive = Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.Windows));
            if (!string.IsNullOrEmpty(systemDrive))
            {
                var drive = new DriveInfo(systemDrive);
                totalBytes = drive.TotalSize;
                freeBytes = drive.AvailableFreeSpace;
            }
        }
        catch { }

        return new DiagResult(junkBytes, totalBytes, freeBytes, Hardware.BatteryState());
    }

    private static void SetProgressAppearance(double value)
    {
        var main = Ui.Main;
        if (main is null) return;
        try
        {
            if (value >= 70)
            {
                main.pbJunkLevel.Foreground = Brushes.IndianRed;
                main.lblJunkPercent.Foreground = Brushes.LightCoral;
            }
            else if (value >= 35)
            {
                main.pbJunkLevel.Foreground = Brushes.Khaki;
                main.lblJunkPercent.Foreground = Brushes.Khaki;
            }
            else
            {
                main.pbJunkLevel.Foreground = Brushes.LightGreen;
                main.lblJunkPercent.Foreground = Brushes.LightGreen;
            }
        }
        catch { }
    }

    /// <summary>Update-OmegaDiagUi.</summary>
    public static void UpdateUi(DiagResult? diag)
    {
        var main = Ui.Main;
        if (main is null) return;
        try
        {
            if (diag is null)
            {
                main.pbJunkLevel.Value = 0;
                main.lblJunkPercent.Text = Loc.Get("Stats_Unavailable");
                main.lblJunkDetails.Text = Loc.Get("Stats_CouldNotComplete");
                main.txtRecommendations.Text = Loc.Get("Stats_CouldNotComplete");
                return;
            }

            long junkBytes = diag.JunkBytes;
            long totalBytes = diag.TotalBytes;
            long freeBytes = diag.FreeBytes;
            double junkLevel = Math.Min(100, Math.Round(junkBytes / 5368709120d * 100, 0));
            double junkGB = Math.Round(junkBytes / 1073741824d, 2);
            double? freePct = totalBytes > 0 ? Math.Round(freeBytes / (double)totalBytes * 100, 1) : null;

            var recommendations = new List<string>();
            if (freePct is not null && freePct < 15) recommendations.Add(Loc.Get("Rec_LowDisk"));
            else if (freePct is not null && freePct < 25) recommendations.Add(Loc.Get("Rec_LowDiskMid"));
            if (junkGB >= 1) recommendations.Add(Loc.Get("Rec_JunkDetected", junkGB));
            else recommendations.Add(Loc.Get("Rec_LittleJunk"));
            if (junkGB >= 3) recommendations.Add(Loc.Get("Rec_DeepCleanHint"));
            if (diag.BatteryState == "Battery") recommendations.Add(Loc.Get("Rec_Battery"));
            else recommendations.Add(Loc.Get("Rec_AC"));

            main.pbJunkLevel.Value = junkLevel;
            SetProgressAppearance(junkLevel);

            object freeGb = freeBytes > 0 ? Math.Round(freeBytes / 1073741824d, 1) : null!;
            object totalGb = totalBytes > 0 ? Math.Round(totalBytes / 1073741824d, 1) : null!;
            string freeText = freePct is not null
                ? Loc.Get("Stats_Free_Format", freePct, freeGb, totalGb)
                : Loc.Get("Stats_NA");

            main.lblJunkPercent.Text = junkLevel.ToString(CultureInfo.CurrentCulture) + "% · " + Loc.Get("Stats_Reference");
            main.lblJunkReal.Text = junkBytes >= 1073741824L
                ? string.Format(CultureInfo.CurrentCulture, "{0:N2} GB", junkBytes / 1073741824d)
                : junkBytes >= 1048576L
                    ? string.Format(CultureInfo.CurrentCulture, "{0:N0} MB", junkBytes / 1048576d)
                    : junkBytes + " B";

            string line1 = Loc.Get("Stats_Text_Line1", junkGB);
            string line2 = Loc.Get("Stats_Text_Line2", freeText);
            string line3 = Loc.Get("Stats_Text_Line3", diag.BatteryState);
            main.lblJunkDetails.Text = line1 + "\n" + line2 + "\n" + line3;
            main.txtRecommendations.Text = string.Join("\n", recommendations);

            Log.Write(Loc.Get("Log_Diagnostics", junkGB, junkLevel, freeText));
        }
        catch (Exception ex)
        {
            try
            {
                main.pbJunkLevel.Value = 0;
                main.lblJunkPercent.Text = Loc.Get("Stats_Unavailable");
                main.lblJunkDetails.Text = ex.Message;
                main.txtRecommendations.Text = Loc.Get("Stats_CouldNotComplete");
            }
            catch { }
            Log.Write(Loc.Get("Log_DiagFailed", ex.Message));
        }
        finally
        {
            try { GC.Collect(); } catch { }
        }
    }

    private static void SetAnalyzing()
    {
        var main = Ui.Main;
        if (main is null) return;
        try
        {
            main.txtRecommendations.Text = Loc.Get("Stats_Analyzing");
            main.pbJunkLevel.Value = 0;
            main.lblJunkPercent.Text = Loc.Get("Stats_Analyzing");
            main.lblJunkDetails.Text = Loc.Get("Stats_Calculating");
        }
        catch { }
    }

    /// <summary>Start-OmegaDiagnosticsAsync: overlay en la UI, silencioso desde el timer.</summary>
    public static async Task RunAsync(bool showUi)
    {
        SetAnalyzing();
        if (showUi && Ui.Main is not null)
        {
            var steps = new[]
            {
                Loc.Get("Task_AnalyzePC_Step1"), Loc.Get("Task_AnalyzePC_Step2"),
                Loc.Get("Task_AnalyzePC_Step3"), Loc.Get("Task_AnalyzePC_Step4")
            };
            await TaskRunner.RunAsync(Ui.Main, Loc.Get("Task_AnalyzePC_Title"), steps,
                async (_, ct) =>
                {
                    var result = await Task.Run(() => Scan(ct), ct);
                    Application.Current.Dispatcher.Invoke(() => UpdateUi(result));
                }, 300, Loc.Get("Task_AnalyzePC_Title"));
        }
        else
        {
            await TaskRunner.RunSilentAsync(async ct =>
            {
                DiagResult? result;
                try { result = await Task.Run(() => Scan(ct), ct); }
                catch { result = null; }
                Application.Current.Dispatcher.Invoke(() => UpdateUi(result));
            }, 300);
        }
    }
}
