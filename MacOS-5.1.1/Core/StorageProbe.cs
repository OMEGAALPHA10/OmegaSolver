using System.Management;

namespace OmegaSolver.Core;

public sealed record DiskInfo(
    string Model,
    int MediaType,
    int BusType,
    int SpindleSpeed,
    bool SolidState,
    bool TrimEnabled,
    long SizeBytes,
    string MediaLabel,
    string BusLabel,
    string Detail,
    bool Known)
{
    public string SizeText => Humanize.Bytes(SizeBytes);
}

public static class StorageProbe
{
    private static readonly object Gate = new();
    private static DiskInfo? _cached;
    private static DateTime _cachedAtUtc;
    private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(2);

    // En equipos lentos (eMMC, Celeron) la primera consulta a MSFT_PhysicalDisk
    // puede tardar mas de 15 s. 30 s evita falsos "Desconocido".
    private static readonly TimeSpan WmiTimeout = TimeSpan.FromSeconds(30);

    public static DiskInfo Probe(char driveLetter = 'C')
    {
        lock (Gate)
        {
            if (_cached is not null && DateTime.UtcNow - _cachedAtUtc < CacheTtl)
            {
                // El hardware se cachea (WMI es lento); TRIM se consulta al momento.
                return _cached with { TrimEnabled = TrimEnabled() };
            }
        }

        DiskInfo info = ProbeCore(driveLetter);
        lock (Gate)
        {
            _cached = info;
            _cachedAtUtc = DateTime.UtcNow;
        }
        return info;
    }

    public static void InvalidateCache()
    {
        lock (Gate) { _cached = null; }
    }

    private static DiskInfo ProbeCore(char driveLetter)
    {
        string model = "Desconocido";
        int media = 0, bus = 0, spindle = -1;
        long size = 0;
        bool physicalRead = false;
        int diskNumber = -1;

        try
        {
            var physical = new List<(int Id, string Model, int Media, int Bus, int Spindle, long Size)>();
            using var searcher = new ManagementObjectSearcher(
                @"root\Microsoft\Windows\Storage",
                "SELECT FriendlyName, MediaType, BusType, SpindleSpeed, Size, DeviceId FROM MSFT_PhysicalDisk");
            searcher.Options.Timeout = WmiTimeout;
            searcher.Options.ReturnImmediately = true;

            foreach (ManagementObject disk in searcher.Get())
            {
                physical.Add((
                    ToInt(disk["DeviceId"], -1),
                    Convert.ToString(disk["FriendlyName"])?.Trim() ?? "Desconocido",
                    ToInt(disk["MediaType"]),
                    ToInt(disk["BusType"]),
                    ToInt(disk["SpindleSpeed"], -1),
                    ToLong(disk["Size"])));
            }

            if (physical.Count > 0)
            {
                // Con un solo disco fisico no hace falta consultar la particion
                // (esa consulta suma ~10 s en equipos con eMMC).
                if (physical.Count > 1)
                {
                    try { diskNumber = FindDiskNumber(driveLetter); }
                    catch (Exception ex) { Log.Write("No se pudo ubicar la particion de " + driveLetter + ": " + ex.Message); }
                }

                var chosen = physical.FirstOrDefault(p => p.Id == diskNumber);
                if (chosen.Model is null) chosen = physical[0];

                model = chosen.Model;
                media = chosen.Media;
                bus = chosen.Bus;
                spindle = chosen.Spindle;
                size = chosen.Size;
                physicalRead = true;
            }
        }
        catch (Exception ex)
        {
            Log.Write("No se pudo consultar MSFT_PhysicalDisk: " + ex.Message);
        }

        // Respaldo para Windows 10 antiguos o cuando el proveedor de Storage falla.
        if (!physicalRead || model == "Desconocido" || size == 0)
        {
            try
            {
                if (ReadWin32DiskDrive(diskNumber, driveLetter, ref model, ref size, ref bus))
                    physicalRead = true;
            }
            catch (Exception ex)
            {
                Log.Write("No se pudo consultar Win32_DiskDrive: " + ex.Message);
            }
        }

        bool solid = media is 4 or 5
                     || bus is 17 or 12 or 13
                     || (media == 0 && bus != 11 && spindle == 0 && physicalRead);

        if (media == 3 && bus == 11) solid = false;
        if (bus == 11 && spindle > 0) solid = false;

        // Solo se declara conocido si hay una senal real de tipo de medio.
        bool known = media is 3 or 4 or 5
                     || bus is 17 or 12 or 13
                     || spindle > 0;

        bool trim = TrimEnabled();
        string mediaLabel = media switch { 3 => "HDD", 4 => "SSD", 5 => "SCM", _ => "Desconocido" };
        string busLabel = bus switch
        {
            17 => "NVMe",
            11 => "SATA",
            10 => "SAS",
            8 => "RAID",
            7 => "USB",
            12 => "SD",
            13 => "eMMC/MMC",
            14 => "Virtual",
            6 => "ATA",
            _ => "Bus " + bus
        };

        string detail = $"{model} · {mediaLabel} · {busLabel} · {Humanize.Bytes(size)}";
        return new DiskInfo(model, media, bus, spindle, solid, trim, size, mediaLabel, busLabel, detail, known);
    }

    private static int FindDiskNumber(char driveLetter)
    {
        using var searcher = new ManagementObjectSearcher(
            @"root\Microsoft\Windows\Storage",
            $"SELECT DiskNumber FROM MSFT_Partition WHERE DriveLetter={(int)char.ToUpperInvariant(driveLetter)}");
        searcher.Options.Timeout = WmiTimeout;
        searcher.Options.ReturnImmediately = true;

        foreach (ManagementObject partition in searcher.Get())
            return ToInt(partition["DiskNumber"], -1);
        return -1;
    }

    private static bool ReadWin32DiskDrive(int diskNumber, char driveLetter,
        ref string model, ref long size, ref int bus)
    {
        string query = diskNumber >= 0
            ? $"SELECT Model, Size, InterfaceType FROM Win32_DiskDrive WHERE Index={diskNumber}"
            : "SELECT Model, Size, InterfaceType FROM Win32_DiskDrive";

        var candidates = new List<(string Model, long Size, string Interface)>();
        using (var searcher = new ManagementObjectSearcher(query))
        {
            searcher.Options.Timeout = WmiTimeout;
            searcher.Options.ReturnImmediately = true;
            foreach (ManagementObject disk in searcher.Get())
            {
                candidates.Add((
                    Convert.ToString(disk["Model"])?.Trim() ?? string.Empty,
                    ToLong(disk["Size"]),
                    Convert.ToString(disk["InterfaceType"]) ?? string.Empty));
            }
        }

        if (candidates.Count == 0) return false;

        var chosen = candidates[0];
        if (diskNumber < 0 && candidates.Count > 1)
        {
            // Sin numero de disco: se elige el que corresponde a la letra via asociaciones.
            try
            {
                string? index = FindPhysicalDiskIndex(driveLetter);
                if (index is not null)
                {
                    using var searcher = new ManagementObjectSearcher(
                        $"SELECT Model, Size, InterfaceType FROM Win32_DiskDrive WHERE DeviceID='{index.Replace("'", "''")}'");
                    searcher.Options.Timeout = WmiTimeout;
                    searcher.Options.ReturnImmediately = true;
                    foreach (ManagementObject disk in searcher.Get())
                    {
                        chosen = (
                            Convert.ToString(disk["Model"])?.Trim() ?? chosen.Model,
                            ToLong(disk["Size"]),
                            Convert.ToString(disk["InterfaceType"]) ?? chosen.Interface);
                        break;
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Write("No se pudo resolver el disco fisico por asociacion: " + ex.Message);
            }
        }

        if (chosen.Model.Length > 0) model = chosen.Model;
        if (chosen.Size > 0) size = chosen.Size;
        if (bus == 0)
        {
            bus = chosen.Interface.ToUpperInvariant() switch
            {
                "USB" => 7,
                "IDE" => 6,
                "1394" => 0,
                _ => 0
            };
        }

        return true;
    }

    private static string? FindPhysicalDiskIndex(char driveLetter)
    {
        string letter = char.ToUpperInvariant(driveLetter).ToString();
        string? partitionId = null;

        using (var searcher = new ManagementObjectSearcher(
                   $"ASSOCIATORS OF {{Win32_LogicalDisk.DeviceID='{letter}:'}} WHERE AssocClass=Win32_LogicalDiskToPartition"))
        {
            searcher.Options.Timeout = WmiTimeout;
            searcher.Options.ReturnImmediately = true;
            foreach (ManagementObject partition in searcher.Get())
            {
                partitionId = Convert.ToString(partition["DeviceID"]);
                break;
            }
        }

        if (string.IsNullOrEmpty(partitionId)) return null;

        using var diskSearcher = new ManagementObjectSearcher(
            $"ASSOCIATORS OF {{Win32_DiskPartition.DeviceID='{partitionId.Replace("'", "''")}'}} WHERE AssocClass=Win32_DiskDriveToDiskPartition");
        diskSearcher.Options.Timeout = WmiTimeout;
        diskSearcher.Options.ReturnImmediately = true;
        foreach (ManagementObject disk in diskSearcher.Get())
            return Convert.ToString(disk["DeviceID"]);
        return null;
    }

    public static bool TrimEnabled()
    {
        try
        {
            string fsutil = Path.Combine(Environment.SystemDirectory, "fsutil.exe");
            var result = ProcessRunner.RunSync(fsutil, "behavior query DisableDeleteNotify", 10000);
            if (result.ExitCode != 0) return false;

            bool sawNtfs = false;
            foreach (string raw in result.Output.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0) continue;
                if (!line.Contains("NTFS", StringComparison.OrdinalIgnoreCase)) continue;

                sawNtfs = true;
                // Formato real: "NTFS DisableDeleteNotify = 0  (Permite que...)"
                int equals = line.IndexOf('=');
                if (equals < 0) continue;
                string value = line[(equals + 1)..].TrimStart();
                if (value.StartsWith("0", StringComparison.Ordinal)) return true;
                if (value.StartsWith("1", StringComparison.Ordinal)) return false;
            }

            return !sawNtfs && result.Output.Contains("= 0", StringComparison.Ordinal);
        }
        catch
        {
            return false;
        }
    }

    private static int ToInt(object? value, int fallback = 0)
    {
        try { return value is null ? fallback : Convert.ToInt32(value); }
        catch { return fallback; }
    }

    private static long ToLong(object? value)
    {
        try { return value is null ? 0 : Convert.ToInt64(value); }
        catch { return 0; }
    }
}
