using System.Globalization;
using System.Management;
using System.Windows;
using System.Windows.Controls;

namespace OmegaSolver.Core;

/// <summary>Fila cruda del worker OmegaDrivesScanWork.</summary>
public sealed record DriveRecord(
    string Drive, string Root, bool HasWindows, bool IsSystemDrive,
    string VolumeName, double SizeGB, double FreeGB);

/// <summary>Fila ya presentada en los ComboBox (Display + Tag de la V4.4.4).</summary>
public sealed record RepairDrive(
    string Drive, string Root, bool HasWindows, bool IsSystemDrive,
    string Display, string VolumeName, double SizeGB, double FreeGB);

/// <summary>Unidades de reparacion (Drives-3317-3937): enumeracion, combo y estado de botones.</summary>
public static class DriveService
{
    private static readonly Dictionary<string, string> MediaCache = new(StringComparer.OrdinalIgnoreCase);

    // ---------- Enumeracion ----------

    public static List<DriveRecord> Scan()
    {
        var results = new List<DriveRecord>();
        try
        {
            var disks = new List<DriveRecord>();
            using var searcher = new ManagementObjectSearcher(
                "SELECT DeviceID, DriveType, VolumeName, Size, FreeSpace FROM Win32_LogicalDisk");
            using var items = searcher.Get();
            foreach (ManagementBaseObject disk in items)
            {
                try
                {
                    var type = Convert.ToInt32(disk["DriveType"]);
                    if (type != 2 && type != 3) continue;
                    var drive = Convert.ToString(disk["DeviceID"]) ?? string.Empty;
                    if (drive.Length == 0) continue;
                    var root = drive + "\\";
                    bool hasWindows = File.Exists(Path.Combine(root, @"Windows\System32\config\SYSTEM"));
                    bool isSystem = string.Equals(drive, Environment.GetEnvironmentVariable("SystemDrive"),
                        StringComparison.OrdinalIgnoreCase);
                    var volume = Convert.ToString(disk["VolumeName"]) ?? string.Empty;
                    long size = disk["Size"] is null ? 0 : Convert.ToInt64(disk["Size"]);
                    long free = disk["FreeSpace"] is null ? 0 : Convert.ToInt64(disk["FreeSpace"]);
                    disks.Add(new DriveRecord(drive, root, hasWindows, isSystem, volume,
                        size > 0 ? Math.Round(size / 1073741824d, 1) : 0,
                        free > 0 ? Math.Round(free / 1073741824d, 1) : 0));
                }
                catch { }
            }
            disks.Sort((a, b) => string.CompareOrdinal(a.Drive, b.Drive));
            results.AddRange(disks);
        }
        catch (Exception ex) { Log.Write(Loc.Get("Log_NoDisks", ex.Message)); }
        return results;
    }

    // ---------- Tipo de disco ----------

    public static string MediaType(string drive)
    {
        var key = drive.TrimEnd(':').ToUpperInvariant();
        if (MediaCache.TryGetValue(key, out var cached)) return cached;

        string result = "Unknown";
        try
        {
            var letter = key.Length > 0 ? (int)key[0] : 0;
            string? diskNumber = null;
            using (var partitions = new ManagementObjectSearcher(@"root\Microsoft\Windows\Storage",
                       "SELECT DiskNumber FROM MSFT_Partition WHERE DriveLetter = " + letter))
            using (var found = partitions.Get())
            {
                foreach (ManagementBaseObject partition in found)
                {
                    diskNumber = Convert.ToString(partition["DiskNumber"]);
                    break;
                }
            }
            if (diskNumber is not null)
            {
                using var physical = new ManagementObjectSearcher(@"root\Microsoft\Windows\Storage",
                    "SELECT MediaType FROM MSFT_PhysicalDisk WHERE DeviceId = '" + diskNumber + "'");
                using var found = physical.Get();
                foreach (ManagementBaseObject disk in found)
                {
                    result = Convert.ToInt32(disk["MediaType"]) switch
                    {
                        4 => "SSD",
                        3 => "HDD",
                        _ => "Unknown"
                    };
                    break;
                }
            }
        }
        catch
        {
            try
            {
                using var partQuery = new ManagementObjectSearcher(
                    "ASSOCIATORS OF {Win32_LogicalDisk.DeviceID='" + key + ":'} WHERE AssocClass=Win32_LogicalDiskToPartition");
                using var partitions = partQuery.Get();
                foreach (ManagementBaseObject part in partitions)
                {
                    var deviceId = Convert.ToString(part["DeviceID"]);
                    if (string.IsNullOrEmpty(deviceId)) continue;
                    using var diskQuery = new ManagementObjectSearcher(
                        "ASSOCIATORS OF {Win32_DiskPartition.DeviceID='" + deviceId + "'} WHERE AssocClass=Win32_DiskDriveToDiskPartition");
                    using var disks = diskQuery.Get();
                    foreach (ManagementBaseObject disk in disks)
                    {
                        var media = Convert.ToString(disk["MediaType"]) ?? string.Empty;
                        if (media.Contains("SSD", StringComparison.OrdinalIgnoreCase)) { result = "SSD"; break; }
                        if (media.Contains("Fixed hard disk", StringComparison.OrdinalIgnoreCase)) { result = "HDD"; break; }
                    }
                    if (result != "Unknown") break;
                }
            }
            catch { }
        }

        MediaCache[key] = result;
        return result;
    }

    public static void InvalidateMediaCache() => MediaCache.Clear();

    // ---------- UI ----------

    private static ComboBox? ActiveCombo => Ui.Main is null ? null
        : Ui.Main.gridAdvanced.Visibility == Visibility.Visible ? Ui.Main.cmbRepairDriveAdv : Ui.Main.cmbRepairDriveBasic;

    private static TextBlock? ActiveInfoLabel => Ui.Main is null ? null
        : Ui.Main.gridAdvanced.Visibility == Visibility.Visible ? Ui.Main.lblDiskInfoAdv : Ui.Main.lblDiskInfoBasic;

    /// <summary>Get-SelectedOmegaDriveInfo.</summary>
    public static RepairDrive? Selected()
    {
        var combo = ActiveCombo;
        return (combo?.SelectedItem as ComboBoxItem)?.Tag as RepairDrive;
    }

    private static void FillCombos(List<RepairDrive> drives)
    {
        var main = Ui.Main;
        if (main is null) return;
        foreach (var combo in new[] { main.cmbRepairDriveBasic, main.cmbRepairDriveAdv })
        {
            if (combo is null) continue;
            combo.Items.Clear();
            foreach (var info in drives)
                combo.Items.Add(new ComboBoxItem { Content = info.Display, Tag = info });
            if (drives.Count > 0)
            {
                int systemIndex = 0;
                for (int i = 0; i < drives.Count; i++)
                    if (drives[i].IsSystemDrive) { systemIndex = i; break; }
                combo.SelectedIndex = systemIndex;
            }
        }
    }

    /// <summary>Update-OmegaRepairDriveState.</summary>
    public static void UpdateState()
    {
        var main = Ui.Main;
        if (main is null) return;
        try
        {
            var info = Selected();
            var label = ActiveInfoLabel;
            bool adv = main.gridAdvanced.Visibility == Visibility.Visible;
            var btnDefrag = adv ? main.btnDefragAdv : main.btnDefragBasic;
            var btnSfc = adv ? main.btnSfcAdv : main.btnSfcBasic;
            var btnDism = adv ? main.btnDismAdv : main.btnDismBasic;
            var btnChkDsk = adv ? main.btnChkDskAdv : main.btnChkDskBasic;
            if (label is null) return;

            if (info is null)
            {
                label.Text = Loc.Get("Drive_NoSelected");
                btnSfc.IsEnabled = false;
                btnDism.IsEnabled = false;
                btnChkDsk.IsEnabled = false;
                btnDefrag.IsEnabled = false;
                btnDefrag.Content = Loc.Get("Btn_Defrag_NoDrive");
                return;
            }

            var components = SystemProfileService.Current.Components;
            bool Has(string name) => components.TryGetValue(name, out var ok) && ok;

            if (info.IsSystemDrive)
            {
                label.Text = Loc.Get("Drive_SFC_Online", info.Drive);
                btnSfc.IsEnabled = Has("SFC");
                btnDism.IsEnabled = Has("DISM");
            }
            else if (info.HasWindows)
            {
                label.Text = Loc.Get("Drive_SFC_Offline", info.Drive);
                btnSfc.IsEnabled = Has("SFC");
                btnDism.IsEnabled = Has("DISM");
            }
            else
            {
                label.Text = Loc.Get("Drive_DataOnly", info.Drive);
                btnSfc.IsEnabled = false;
                btnDism.IsEnabled = false;
            }

            btnChkDsk.IsEnabled = Has("CHKDSK");

            switch (MediaType(info.Drive))
            {
                case "HDD":
                    btnDefrag.IsEnabled = true;
                    btnDefrag.Content = adv ? Loc.Get("Btn_DefragAdv_HDD") : Loc.Get("Btn_Defrag_HDD");
                    btnDefrag.ToolTip = Loc.Get("Drive_Tooltip_HDD", info.Drive);
                    Log.Write(Loc.Get("Drive_HDDDetected", info.Drive));
                    break;
                case "SSD":
                    btnDefrag.IsEnabled = false;
                    btnDefrag.Content = adv ? Loc.Get("Btn_DefragAdv_SSD_Blocked") : Loc.Get("Btn_Defrag_SSD_Blocked");
                    btnDefrag.ToolTip = Loc.Get("Drive_Tooltip_SSD", info.Drive);
                    Log.Write(Loc.Get("Drive_SSDDetected", info.Drive));
                    break;
                default:
                    btnDefrag.IsEnabled = false;
                    btnDefrag.Content = adv ? Loc.Get("Btn_DefragAdv_Unknown") : Loc.Get("Btn_Defrag_Unknown");
                    btnDefrag.ToolTip = Loc.Get("Drive_Tooltip_Unknown");
                    break;
            }
        }
        catch { }
    }

    /// <summary>Update-OmegaRepairDrivesUi (datos crudos del worker).</summary>
    public static void UpdateUi(IEnumerable<DriveRecord>? records)
    {
        var main = Ui.Main;
        if (main is null) return;
        try
        {
            InvalidateMediaCache();
            var drives = new List<RepairDrive>();
            foreach (var d in records ?? Enumerable.Empty<DriveRecord>())
            {
                if (d is null) continue;
                var label = string.IsNullOrWhiteSpace(d.VolumeName) ? Loc.Get("Drive_NoLabel") : d.VolumeName;
                var role = d.IsSystemDrive ? Loc.Get("Drive_ActiveWindows")
                    : d.HasWindows ? Loc.Get("Drive_OfflineWindows")
                    : Loc.Get("Drive_Data");
                drives.Add(new RepairDrive(d.Drive, d.Root, d.HasWindows, d.IsSystemDrive,
                    d.Drive + " - " + role + " - " + label + " (" +
                    d.FreeGB.ToString(CultureInfo.CurrentCulture) + "/" +
                    d.SizeGB.ToString(CultureInfo.CurrentCulture) + " GB)",
                    label, d.SizeGB, d.FreeGB));
            }

            FillCombos(drives);

            if (drives.Count == 0)
            {
                try { main.lblDiskInfoBasic.Text = Loc.Get("Drive_NoDrivesDetected"); } catch { }
                try { main.lblDiskInfoAdv.Text = Loc.Get("Drive_NoDrivesDetected"); } catch { }
                return;
            }

            UpdateState();
            Log.Write(Loc.Get("Drive_DetectedCount", drives.Count));
        }
        catch (Exception ex) { Log.Write(Loc.Get("Drive_DetectError", ex.Message)); }
    }

    /// <summary>Refresh-OmegaRepairDrivesAsync.</summary>
    public static async Task RefreshAsync()
    {
        await TaskRunner.RunSilentAsync(async ct =>
        {
            var drives = await Task.Run(() => Scan(), ct);
            Application.Current.Dispatcher.Invoke(() => UpdateUi(drives));
        }, 60);
    }
}
