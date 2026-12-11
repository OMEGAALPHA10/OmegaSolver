using System.Diagnostics;
using System.Net.NetworkInformation;
using Microsoft.Win32;
using OmegaSolver.Core;

namespace OmegaSolver.Features;

public enum TweakKind { Toggle, Action }

public sealed class Tweak
{
    public string Id { get; init; } = string.Empty;
    public TweakKind Kind { get; init; } = TweakKind.Toggle;
    public Func<bool> IsOn { get; init; } = () => false;
    public Action On { get; init; } = () => { };
    public Action Off { get; init; } = () => { };
    public Action Run { get; init; } = () => { };
    public bool NeedsRestart { get; init; }
    public string NameKey => "Wu_T_" + Id;
    public string DescKey => "Wu_T_" + Id + "_D";
    public string ActionKey => "Wu_A_" + Id;
    public string ActionDescKey => "Wu_A_" + Id + "_D";
}

public sealed class TweakSection
{
    public string Id { get; init; } = string.Empty;
    public string IconPath { get; init; } = string.Empty;
    public string TitleKey => "Wu_Sec_" + Id;
    public string DescKey => "Wu_Sec_" + Id + "_Desc";
    public List<Tweak> Tweaks { get; init; } = new();
}

/// <summary>
/// Catalogo de ajustes al estilo WinUtil. Todos los toggles leen el estado real
/// del sistema y se pueden revertir; las acciones ejecutan tareas concretas.
/// </summary>
public static class Tweaks
{
    public static IReadOnlyList<TweakSection> Sections { get; } = Build();

    // ------------------------------------------------------------ helpers

    private static int? ReadDword(RegistryKey root, string path, string name)
    {
        try
        {
            using var key = root.OpenSubKey(path);
            object? value = key?.GetValue(name);
            return value is null ? null : Convert.ToInt32(value);
        }
        catch { return null; }
    }

    private static string? ReadString(RegistryKey root, string path, string name)
    {
        try
        {
            using var key = root.OpenSubKey(path);
            return key?.GetValue(name) as string;
        }
        catch { return null; }
    }

    private static void SetDword(RegistryKey root, string path, string name, int value)
    {
        try
        {
            using var key = root.CreateSubKey(path, writable: true);
            key?.SetValue(name, value, RegistryValueKind.DWord);
        }
        catch (Exception ex) { Log.Write("[TWEAK] " + path + "\\" + name + ": " + ex.Message); }
    }

    private static void SetString(RegistryKey root, string path, string name, string value)
    {
        try
        {
            using var key = root.CreateSubKey(path, writable: true);
            key?.SetValue(name, value, RegistryValueKind.String);
        }
        catch (Exception ex) { Log.Write("[TWEAK] " + path + "\\" + name + ": " + ex.Message); }
    }

    private static void DeleteValue(RegistryKey root, string path, string name)
    {
        try
        {
            using var key = root.OpenSubKey(path, writable: true);
            key?.DeleteValue(name, throwOnMissingValue: false);
        }
        catch { }
    }

    private static bool ValueIs(RegistryKey root, string path, string name, int wanted) =>
        ReadDword(root, path, name) == wanted;

    private static void SetServiceStart(string name, string start)
    {
        SystemTools.Hidden("sc.exe", "config", name, "start=", start);
    }

    private static void ServiceStop(string name) => SystemTools.Hidden("sc.exe", "stop", name);
    private static void ServiceStart(string name) => SystemTools.Hidden("sc.exe", "start", name);

    private static readonly string DesktopDir =
        Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);

    private static string GodModePath =>
        Path.Combine(DesktopDir, "GodMode.{ED7BA470-8E54-465E-825C-99712043E01C}");

    private static void RunHidden(string exe, params string[] args) => SystemTools.Hidden(exe, args);

    // ------------------------------------------------------------ catalogo

    private static List<TweakSection> Build()
    {
        const string Adv = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
        const string Personalize = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        const string Privacy = @"Software\Microsoft\Windows\CurrentVersion\Privacy";
        const string Search = @"Software\Microsoft\Windows\CurrentVersion\Search";
        const string Delivery = @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager";
        const string GameDvr = @"Software\Microsoft\Windows\CurrentVersion\GameDVR";
        const string GameConfig = @"System\GameConfigStore";
        const string DataCollection = @"SOFTWARE\Policies\Microsoft\Windows\DataCollection";
        const string UpdateAu = @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU";

        var privacy = new TweakSection
        {
            Id = "privacy",
            IconPath = "M12 3 L19 6 V11 C19 15.5 16 19 12 21 C8 19 5 15.5 5 11 V6 Z",
            Tweaks =
            {
                new Tweak
                {
                    Id = "Telemetry",
                    IsOn = () => ValueIs(Registry.LocalMachine, DataCollection, "AllowTelemetry", 0),
                    On = () =>
                    {
                        SetDword(Registry.LocalMachine, DataCollection, "AllowTelemetry", 0);
                        SetServiceStart("DiagTrack", "disabled");
                        ServiceStop("DiagTrack");
                    },
                    Off = () =>
                    {
                        DeleteValue(Registry.LocalMachine, DataCollection, "AllowTelemetry");
                        SetServiceStart("DiagTrack", "auto");
                        ServiceStart("DiagTrack");
                    },
                    NeedsRestart = true
                },
                new Tweak
                {
                    Id = "AdId",
                    IsOn = () => ValueIs(Registry.CurrentUser,
                        @"Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo", "Enabled", 0),
                    On = () => SetDword(Registry.CurrentUser,
                        @"Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo", "Enabled", 0),
                    Off = () => DeleteValue(Registry.CurrentUser,
                        @"Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo", "Enabled")
                },
                new Tweak
                {
                    Id = "BingSearch",
                    IsOn = () => ValueIs(Registry.CurrentUser, Search, "BingSearchEnabled", 0),
                    On = () =>
                    {
                        SetDword(Registry.CurrentUser, Search, "BingSearchEnabled", 0);
                        SetDword(Registry.CurrentUser, Search, "CortanaConsent", 0);
                    },
                    Off = () =>
                    {
                        DeleteValue(Registry.CurrentUser, Search, "BingSearchEnabled");
                        DeleteValue(Registry.CurrentUser, Search, "CortanaConsent");
                    }
                },
                new Tweak
                {
                    Id = "Widgets",
                    IsOn = () => ValueIs(Registry.CurrentUser, Adv, "TaskbarDa", 0),
                    On = () => SetDword(Registry.CurrentUser, Adv, "TaskbarDa", 0),
                    Off = () => SetDword(Registry.CurrentUser, Adv, "TaskbarDa", 1)
                },
                new Tweak
                {
                    Id = "ActivityHistory",
                    IsOn = () => ValueIs(Registry.CurrentUser, Privacy, "PublishUserActivities", 0),
                    On = () => SetDword(Registry.CurrentUser, Privacy, "PublishUserActivities", 0),
                    Off = () => DeleteValue(Registry.CurrentUser, Privacy, "PublishUserActivities")
                },
                new Tweak
                {
                    Id = "Suggestions",
                    IsOn = () => ValueIs(Registry.CurrentUser, Delivery, "SystemPaneSuggestionsEnabled", 0),
                    On = () =>
                    {
                        SetDword(Registry.CurrentUser, Delivery, "SystemPaneSuggestionsEnabled", 0);
                        SetDword(Registry.CurrentUser, Delivery, "SubscribedContent-338389Enabled", 0);
                        SetDword(Registry.CurrentUser, Delivery, "SilentInstalledAppsEnabled", 0);
                    },
                    Off = () =>
                    {
                        SetDword(Registry.CurrentUser, Delivery, "SystemPaneSuggestionsEnabled", 1);
                        DeleteValue(Registry.CurrentUser, Delivery, "SubscribedContent-338389Enabled");
                        DeleteValue(Registry.CurrentUser, Delivery, "SilentInstalledAppsEnabled");
                    }
                }
            }
        };

        var performance = new TweakSection
        {
            Id = "performance",
            IconPath = "M13 2 L5 13 H11 L10 22 L19 10 H13 Z",
            Tweaks =
            {
                new Tweak
                {
                    Id = "GameDvr",
                    IsOn = () => ValueIs(Registry.CurrentUser, GameConfig, "GameDVR_Enabled", 0),
                    On = () =>
                    {
                        SetDword(Registry.CurrentUser, GameConfig, "GameDVR_Enabled", 0);
                        SetDword(Registry.CurrentUser, GameDvr, "AppCaptureEnabled", 0);
                    },
                    Off = () =>
                    {
                        SetDword(Registry.CurrentUser, GameConfig, "GameDVR_Enabled", 1);
                        SetDword(Registry.CurrentUser, GameDvr, "AppCaptureEnabled", 1);
                    }
                },
                new Tweak
                {
                    Id = "Hibernate",
                    IsOn = () => SystemTools.HibernationEnabled() == false,
                    On = () => RunHidden("powercfg.exe", "-h", "off"),
                    Off = () => RunHidden("powercfg.exe", "-h", "on")
                },
                new Tweak
                {
                    Id = "MenuDelay",
                    IsOn = () => ReadString(Registry.CurrentUser, @"Control Panel\Desktop", "MenuShowDelay") == "0",
                    On = () => SetString(Registry.CurrentUser, @"Control Panel\Desktop", "MenuShowDelay", "0"),
                    Off = () => DeleteValue(Registry.CurrentUser, @"Control Panel\Desktop", "MenuShowDelay")
                },
                new Tweak
                {
                    Id = "HighPerf",
                    IsOn = () => string.Equals(SystemTools.ActivePowerScheme(),
                        "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c", StringComparison.OrdinalIgnoreCase),
                    On = () => RunHidden("powercfg.exe", "/setactive", "SCHEME_MIN"),
                    Off = () => RunHidden("powercfg.exe", "/setactive", "SCHEME_BALANCED")
                },
                new Tweak
                {
                    Id = "Transparency",
                    IsOn = () => ValueIs(Registry.CurrentUser, Personalize, "EnableTransparency", 0),
                    On = () => SetDword(Registry.CurrentUser, Personalize, "EnableTransparency", 0),
                    Off = () => SetDword(Registry.CurrentUser, Personalize, "EnableTransparency", 1)
                },
                new Tweak
                {
                    Id = "SearchIndex",
                    IsOn = () => string.Equals(SystemTools.ServiceStatus("WSearch"), "Stopped",
                        StringComparison.OrdinalIgnoreCase),
                    On = () =>
                    {
                        SetServiceStart("WSearch", "disabled");
                        ServiceStop("WSearch");
                    },
                    Off = () =>
                    {
                        SetServiceStart("WSearch", "auto");
                        ServiceStart("WSearch");
                    }
                },
                new Tweak
                {
                    Id = "FastStartup",
                    IsOn = () => ValueIs(Registry.LocalMachine,
                        @"SYSTEM\CurrentControlSet\Control\Session Manager\Power", "HiberbootEnabled", 0),
                    On = () => SetDword(Registry.LocalMachine,
                        @"SYSTEM\CurrentControlSet\Control\Session Manager\Power", "HiberbootEnabled", 0),
                    Off = () => SetDword(Registry.LocalMachine,
                        @"SYSTEM\CurrentControlSet\Control\Session Manager\Power", "HiberbootEnabled", 1),
                    NeedsRestart = true
                }
            }
        };

        var ui = new TweakSection
        {
            Id = "interface",
            IconPath = "M3 4 H21 V18 H3 Z M8 18 V21 H16 M7 8 H17",
            Tweaks =
            {
                new Tweak
                {
                    Id = "ShowExt",
                    IsOn = () => ValueIs(Registry.CurrentUser, Adv, "HideFileExt", 0),
                    On = () => SetDword(Registry.CurrentUser, Adv, "HideFileExt", 0),
                    Off = () => SetDword(Registry.CurrentUser, Adv, "HideFileExt", 1)
                },
                new Tweak
                {
                    Id = "HiddenFiles",
                    IsOn = () => ValueIs(Registry.CurrentUser, Adv, "Hidden", 1),
                    On = () => SetDword(Registry.CurrentUser, Adv, "Hidden", 1),
                    Off = () => SetDword(Registry.CurrentUser, Adv, "Hidden", 2)
                },
                new Tweak
                {
                    Id = "ClassicMenu",
                    IsOn = () => ReadString(Registry.CurrentUser,
                        @"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\InprocServer32", "") is not null,
                    On = () =>
                    {
                        SetString(Registry.CurrentUser,
                            @"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\InprocServer32", "", "");
                        RestartExplorer();
                    },
                    Off = () =>
                    {
                        try
                        {
                            Registry.CurrentUser.DeleteSubKeyTree(
                                @"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}",
                                throwOnMissingSubKey: false);
                        }
                        catch { }
                        RestartExplorer();
                    }
                },
                new Tweak
                {
                    Id = "DarkMode",
                    IsOn = () => ValueIs(Registry.CurrentUser, Personalize, "AppsUseLightTheme", 0),
                    On = () =>
                    {
                        SetDword(Registry.CurrentUser, Personalize, "AppsUseLightTheme", 0);
                        SetDword(Registry.CurrentUser, Personalize, "SystemUsesLightTheme", 0);
                    },
                    Off = () =>
                    {
                        SetDword(Registry.CurrentUser, Personalize, "AppsUseLightTheme", 1);
                        SetDword(Registry.CurrentUser, Personalize, "SystemUsesLightTheme", 1);
                    }
                },
                new Tweak
                {
                    Id = "GodMode",
                    IsOn = () => Directory.Exists(GodModePath),
                    On = () =>
                    {
                        try { Directory.CreateDirectory(GodModePath); } catch { }
                    },
                    Off = () =>
                    {
                        try { if (Directory.Exists(GodModePath)) Directory.Delete(GodModePath); } catch { }
                    }
                },
                new Tweak
                {
                    Id = "Seconds",
                    IsOn = () => ValueIs(Registry.CurrentUser, Adv, "ShowSecondsInSystemClock", 1),
                    On = () => SetDword(Registry.CurrentUser, Adv, "ShowSecondsInSystemClock", 1),
                    Off = () => DeleteValue(Registry.CurrentUser, Adv, "ShowSecondsInSystemClock")
                },
                new Tweak
                {
                    Id = "TaskbarLeft",
                    IsOn = () => ValueIs(Registry.CurrentUser, Adv, "TaskbarAl", 0),
                    On = () =>
                    {
                        SetDword(Registry.CurrentUser, Adv, "TaskbarAl", 0);
                        RestartExplorer();
                    },
                    Off = () =>
                    {
                        SetDword(Registry.CurrentUser, Adv, "TaskbarAl", 1);
                        RestartExplorer();
                    }
                }
            }
        };

        var network = new TweakSection
        {
            Id = "network",
            IconPath = "M12 3 A9 9 0 1 1 12 21 A9 9 0 0 1 12 3 Z M3 12 H21 M12 3 C8.8 6.2 8.8 17.8 12 21 M12 3 C15.2 6.2 15.2 17.8 12 21",
            Tweaks =
            {
                new Tweak
                {
                    Id = "DnsCloudflare",
                    IsOn = () => DnsInUse("1.1.1.1"),
                    On = () => SetDns("static", "1.1.1.1", "1.0.0.1"),
                    Off = () => SetDns("dhcp", null, null)
                },
                new Tweak
                {
                    Id = "FlushDns",
                    Kind = TweakKind.Action,
                    Run = () =>
                    {
                        NativeMethods.FlushDns();
                        Log.Write("[TWEAK] Cache DNS vaciada.");
                    }
                },
                new Tweak
                {
                    Id = "ResetTcp",
                    Kind = TweakKind.Action,
                    Run = () => RunHidden("netsh.exe", "int", "ip", "reset")
                },
                new Tweak
                {
                    Id = "ResetWinsock",
                    Kind = TweakKind.Action,
                    Run = () => RunHidden("netsh.exe", "winsock", "reset")
                }
            }
        };

        var updates = new TweakSection
        {
            Id = "updates",
            IconPath = "M20 12 A8 8 0 1 1 17.66 6.34 M20 4 V9 H15",
            Tweaks =
            {
                new Tweak
                {
                    Id = "PauseUpdates",
                    IsOn = () => ValueIs(Registry.LocalMachine, UpdateAu, "NoAutoUpdate", 1),
                    On = () =>
                    {
                        SetDword(Registry.LocalMachine, UpdateAu, "NoAutoUpdate", 1);
                        SetServiceStart("wuauserv", "disabled");
                        ServiceStop("wuauserv");
                    },
                    Off = () =>
                    {
                        DeleteValue(Registry.LocalMachine, UpdateAu, "NoAutoUpdate");
                        SetServiceStart("wuauserv", "auto");
                        ServiceStart("wuauserv");
                    },
                    NeedsRestart = true
                },
                new Tweak
                {
                    Id = "ResetUpdate",
                    Kind = TweakKind.Action,
                    Run = () =>
                    {
                        string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
                        foreach (var name in new[] { "wuauserv", "bits", "cryptsvc", "appidsvc" })
                            ServiceStop(name);
                        SystemTools.Wait(TimeSpan.FromMilliseconds(800));
                        foreach (var folder in new[]
                        {
                            Path.Combine(windows, "SoftwareDistribution"),
                            Path.Combine(windows, "System32", "catroot2")
                        })
                        {
                            try
                            {
                                if (Directory.Exists(folder))
                                    Directory.Move(folder, folder + ".old-" + DateTime.Now.ToString("yyyyMMddHHmmss"));
                            }
                            catch (Exception ex) { Log.Write("[TWEAK] " + ex.Message); }
                        }
                        foreach (var name in new[] { "wuauserv", "bits", "cryptsvc", "appidsvc" })
                        {
                            SetServiceStart(name, "auto");
                            ServiceStart(name);
                        }
                    }
                }
            }
        };

        var maintenance = new TweakSection
        {
            Id = "maintenance",
            IconPath = "M14.7 6.3 A1 1 0 0 0 14.7 7.7 L16.3 9.3 A1 1 0 0 0 17.7 9.3 L21.5 5.5 A6 6 0 0 1 13.5 13.5 L6.6 20.4 A2.1 2.1 0 0 1 3.6 17.4 L10.5 10.5 A6 6 0 0 1 18.5 2.5 Z",
            Tweaks =
            {
                new Tweak
                {
                    Id = "RestorePoint",
                    Kind = TweakKind.Action,
                    Run = () =>
                    {
                        RestorePointService.Enable();
                        var point = RestorePointService.Create("OmegaSolver V" + AppInfo.Version + " - Herramientas rapidas");
                        Log.Write(point.Ok ? "[OK] Punto de restauracion creado." : "[WARN] " + point.Message);
                    }
                },
                new Tweak
                {
                    Id = "CleanTemp",
                    Kind = TweakKind.Action,
                    Run = () => _ = Modules.Toolbox.CleanupOps.TempAsync()
                },
                new Tweak
                {
                    Id = "EmptyBin",
                    Kind = TweakKind.Action,
                    Run = () => NativeMethods.EmptyRecycleBin()
                },
                new Tweak
                {
                    Id = "Sfc",
                    Kind = TweakKind.Action,
                    Run = () => _ = Modules.Toolbox.RepairOps.SfcAsync()
                },
                new Tweak
                {
                    Id = "Dism",
                    Kind = TweakKind.Action,
                    Run = () => _ = Modules.Toolbox.RepairOps.DismAsync()
                }
            }
        };

        return new List<TweakSection> { privacy, performance, ui, network, updates, maintenance };
    }

    // ------------------------------------------------------------ red

    private static IEnumerable<NetworkInterface> ActiveAdapters()
    {
        var list = new List<NetworkInterface>();
        try
        {
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up) continue;
                if (nic.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
                list.Add(nic);
            }
        }
        catch { }
        return list;
    }

    private static bool DnsInUse(string address)
    {
        try
        {
            foreach (var nic in ActiveAdapters())
            {
                var dns = nic.GetIPProperties().DnsAddresses;
                if (dns.Any(a => a.ToString() == address)) return true;
            }
        }
        catch { }
        return false;
    }

    private static void SetDns(string mode, string? primary, string? secondary)
    {
        foreach (var nic in ActiveAdapters())
        {
            try
            {
                string name = nic.Name;
                if (mode == "dhcp")
                {
                    SystemTools.Hidden("netsh.exe", "interface", "ip", "set", "dns",
                        "name=" + name, "dhcp");
                }
                else if (primary is not null)
                {
                    SystemTools.Hidden("netsh.exe", "interface", "ip", "set", "dns",
                        "name=" + name, "static", primary);
                    if (secondary is not null)
                        SystemTools.Hidden("netsh.exe", "interface", "ip", "add", "dns",
                            "name=" + name, secondary, "index=2");
                }
            }
            catch (Exception ex) { Log.Write("[TWEAK] DNS " + nic.Name + ": " + ex.Message); }
        }
    }

    private static void RestartExplorer()
    {
        try
        {
            foreach (var process in Process.GetProcessesByName("explorer"))
            {
                try { process.Kill(); } catch { }
            }
        }
        catch { }
    }
}
