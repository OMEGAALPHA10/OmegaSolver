using Microsoft.Win32;

namespace OmegaSolver.Core;

/// <summary>Perfil del equipo (SystemInfo-3501-3552): registro + sondas en System32.</summary>
public sealed class SystemProfile
{
    public string ComputerName { get; set; } = "Equipo local";
    public string PowerShellVersion { get; set; } = "Desconocida";
    public string PowerShellEdition { get; set; } = "Desktop";
    public string Architecture { get; set; } = "64 bits";
    public string WindowsName { get; set; } = "Windows";
    public string WindowsVersion { get; set; } = "";
    public string WindowsBuild { get; set; } = "";
    public string WindowsDisplayVersion { get; set; } = "";
    public Dictionary<string, bool> Components { get; } = new();
}

public static class SystemProfileService
{
    private static readonly (string Key, string Exe)[] ComponentList =
    {
        ("SFC", "sfc.exe"), ("DISM", "dism.exe"), ("CHKDSK", "chkdsk.exe"),
        ("PowerCfg", "powercfg.exe"), ("Netsh", "netsh.exe"), ("IPConfig", "ipconfig.exe"),
        ("CleanMgr", "cleanmgr.exe"), ("Defrag", "dfrgui.exe"), ("PnPUtil", "pnputil.exe"),
        ("Robocopy", "robocopy.exe")
    };

    public static SystemProfile Current { get; private set; } = new();

    public static SystemProfile Get()
    {
        var profile = new SystemProfile
        {
            ComputerName = string.IsNullOrWhiteSpace(Environment.MachineName) ? "Equipo local" : Environment.MachineName,
            Architecture = Environment.Is64BitOperatingSystem ? "64 bits" : "32 bits"
        };

        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\PowerShell\3\PowerShellEngine");
            var version = key?.GetValue("PowerShellVersion") as string;
            if (!string.IsNullOrWhiteSpace(version))
            {
                profile.PowerShellVersion = version!;
                profile.PowerShellEdition = "Desktop";
            }
        }
        catch { }

        try
        {
            using var cv = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
            if (cv is not null)
            {
                var product = cv.GetValue("ProductName") as string;
                if (!string.IsNullOrWhiteSpace(product)) profile.WindowsName = product!;
                var display = cv.GetValue("DisplayVersion") as string;
                if (!string.IsNullOrWhiteSpace(display)) profile.WindowsDisplayVersion = display!;
                else
                {
                    var release = cv.GetValue("ReleaseId") as string;
                    if (!string.IsNullOrWhiteSpace(release)) profile.WindowsDisplayVersion = release!;
                }
                var build = cv.GetValue("CurrentBuildNumber") as string;
                if (!string.IsNullOrWhiteSpace(build)) profile.WindowsBuild = build!;
                var ubr = cv.GetValue("UBR");
                if (ubr is not null) profile.WindowsVersion = profile.WindowsBuild + "." + Convert.ToString(ubr);
            }
        }
        catch { }

        if (profile.WindowsBuild.Length > 0 && profile.WindowsBuild.All(char.IsDigit))
        {
            if (int.Parse(profile.WindowsBuild) >= 22000) profile.WindowsName = "Windows 11";
            else if (profile.WindowsName.Contains("Windows 10") || profile.WindowsName.Contains("Windows 11"))
                profile.WindowsName = "Windows 10";
        }

        var system32 = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "System32");
        foreach (var (name, exe) in ComponentList)
            profile.Components[name] = File.Exists(Path.Combine(system32, exe));
        profile.Components["WPF"] = true;

        Current = profile;
        return profile;
    }

    /// <summary>Initialize-OmegaSystemProfile: pinta las filas del encabezado.</summary>
    public static void Initialize(SystemProfile profile)
    {
        Current = profile;
        var main = Ui.Main;
        if (main is null) return;

        try { main.lblPCName.Text = "* " + profile.ComputerName; } catch { }
        try { main.lblPowerShellInfo.Text = profile.PowerShellVersion + " (" + profile.PowerShellEdition + ")"; } catch { }

        string version = !string.IsNullOrWhiteSpace(profile.WindowsDisplayVersion) ? profile.WindowsDisplayVersion
            : !string.IsNullOrWhiteSpace(profile.WindowsVersion) ? profile.WindowsVersion : "desconocida";
        string build = !string.IsNullOrWhiteSpace(profile.WindowsBuild) ? "Build " + profile.WindowsBuild : "";
        try { main.lblWindowsInfo.Text = (profile.WindowsName + " " + version + " " + build).Trim(); } catch { }

        var available = profile.Components.Where(c => c.Value).Select(c => c.Key).ToList();
        var missing = profile.Components.Where(c => !c.Value).Select(c => c.Key).ToList();
        try
        {
            if (missing.Count == 0)
            {
                main.lblComponentsInfo.Text = Loc.Get("Components_OK", string.Join(", ", available));
                main.lblComponentsInfo.Foreground = System.Windows.Media.Brushes.LightGreen;
            }
            else
            {
                main.lblComponentsInfo.Text = Loc.Get("Components_Missing", string.Join(", ", missing));
                main.lblComponentsInfo.Foreground = System.Windows.Media.Brushes.Khaki;
            }
        }
        catch { }

        Log.Write(Loc.Get("Log_System", profile.ComputerName, profile.WindowsName, profile.PowerShellVersion));
    }
}
