using System.Management;

namespace OmegaSolver.Core;

public sealed record StartupEntry(string Name, string Command, string Location, string User);

public sealed record HotfixEntry(string HotFixId, string Description, DateTime? InstalledOn);

/// <summary>Consultas WMI compartidas: bateria, programas de inicio, actualizaciones e IP local.</summary>
public static class Hardware
{
    /// <summary>Get-OmegaSmartDiagnostics: 'Battery', 'AC' o 'Desktop/AC' si no hay bateria.</summary>
    public static string BatteryState()
    {
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT BatteryStatus FROM Win32_Battery");
            using var results = searcher.Get();
            var any = false;
            var discharging = false;
            foreach (ManagementBaseObject item in results)
            {
                any = true;
                try
                {
                    if (Convert.ToInt32(item["BatteryStatus"]) == 1) discharging = true;
                }
                catch { }
            }
            if (!any) return "Desktop/AC";
            return discharging ? "Battery" : "AC";
        }
        catch { return "Desktop/AC"; }
    }

    /// <summary>Win32_StartupCommand ordenado por Name.</summary>
    public static List<StartupEntry> StartupPrograms()
    {
        var list = new List<StartupEntry>();
        using var searcher = new ManagementObjectSearcher("SELECT Name, Command, Location, User FROM Win32_StartupCommand");
        using var results = searcher.Get();
        foreach (ManagementBaseObject item in results)
        {
            list.Add(new StartupEntry(
                Convert.ToString(item["Name"]) ?? string.Empty,
                Convert.ToString(item["Command"]) ?? string.Empty,
                Convert.ToString(item["Location"]) ?? string.Empty,
                Convert.ToString(item["User"]) ?? string.Empty));
        }
        list.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase));
        return list;
    }

    /// <summary>
    /// Get-OmegaUpdatesReport: primero registro CBS (CurrentState=112), luego
    /// Win32_QuickFixEngineering como respaldo.
    /// </summary>
    public static List<HotfixEntry> InstalledUpdates()
    {
        var list = new List<HotfixEntry>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using var cbs = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\Packages");
            if (cbs is not null)
            {
                foreach (var subName in cbs.GetSubKeyNames())
                {
                    if (!subName.StartsWith("Package_for_KB", StringComparison.OrdinalIgnoreCase)) continue;
                    try
                    {
                        using var package = cbs.OpenSubKey(subName);
                        if (package is null) continue;
                        if (Convert.ToInt32(package.GetValue("CurrentState")) != 112) continue;
                        var match = System.Text.RegularExpressions.Regex.Match(subName, @"KB(\d{6,8})");
                        if (!match.Success) continue;
                        var kb = "KB" + match.Groups[1].Value;
                        if (seen.Add(kb)) list.Add(new HotfixEntry(kb, "Update", null));
                    }
                    catch { }
                }
            }
        }
        catch { }

        if (list.Count == 0)
        {
            try
            {
                using var searcher = new ManagementObjectSearcher(
                    "SELECT HotFixID, Description, InstalledOn FROM Win32_QuickFixEngineering");
                using var results = searcher.Get();
                foreach (ManagementBaseObject item in results)
                {
                    var id = Convert.ToString(item["HotFixID"]) ?? string.Empty;
                    if (id.Length == 0 || !seen.Add(id)) continue;
                    DateTime? installed = null;
                    try
                    {
                        var text = Convert.ToString(item["InstalledOn"]);
                        if (DateTime.TryParse(text, out var parsed)) installed = parsed;
                    }
                    catch { }
                    list.Add(new HotfixEntry(id, Convert.ToString(item["Description"]) ?? string.Empty, installed));
                }
            }
            catch { }
            list.Sort((a, b) => Nullable.Compare(b.InstalledOn, a.InstalledOn));
        }
        else
        {
            list.Sort((a, b) => string.CompareOrdinal(b.HotFixId, a.HotFixId));
        }
        return list;
    }

    /// <summary>IPs IPv4 locales no loopback (para el modulo Compartir).</summary>
    public static List<string> LocalIPv4()
    {
        var result = new List<string>();
        try
        {
            foreach (var address in System.Net.Dns.GetHostAddresses(System.Net.Dns.GetHostName()))
            {
                if (address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork) continue;
                if (System.Net.IPAddress.IsLoopback(address)) continue;
                var text = address.ToString();
                if (!result.Contains(text)) result.Add(text);
            }
        }
        catch { }
        return result;
    }
}
