using System.Diagnostics;
using System.Windows;

namespace OmegaSolver.Core;

public sealed class EcmInfo
{
    public bool Installed { get; set; }
    public string? ExePath { get; set; }
    public string? ConfigPath { get; set; }
    public string? Version { get; set; }
}

/// <summary>Integracion con Easy Context Menu (Ecm-4479-4602).</summary>
public static class EcmService
{
    public static EcmInfo Detect()
    {
        var ecm = new EcmInfo();
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        var candidates = new[]
        {
            Path.Combine(programFiles, "Easy Context Menu"),
            string.IsNullOrEmpty(programFilesX86) ? null : Path.Combine(programFilesX86, "Easy Context Menu"),
            Path.Combine(programFiles, "Sordum", "Easy Context Menu"),
            string.IsNullOrEmpty(programFilesX86) ? null : Path.Combine(programFilesX86, "Sordum", "Easy Context Menu"),
            @"C:\Program Files\Easy Context Menu",
            @"C:\Program Files (x86)\Easy Context Menu"
        };

        foreach (var path in candidates)
        {
            if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path)) continue;
            try
            {
                var exe = Directory.EnumerateFiles(path, "EcMenu*.exe").FirstOrDefault();
                if (exe is null) continue;
                ecm.Installed = true;
                ecm.ExePath = exe;
                try { ecm.Version = FileVersionInfo.GetVersionInfo(exe).FileVersion?.Trim(); } catch { }
                break;
            }
            catch { }
        }

        if (!ecm.Installed)
        {
            var keys = new (Microsoft.Win32.RegistryKey Root, string Path)[]
            {
                (Microsoft.Win32.Registry.LocalMachine, @"SOFTWARE\Sordum\EasyContextMenu"),
                (Microsoft.Win32.Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Sordum\EasyContextMenu"),
                (Microsoft.Win32.Registry.CurrentUser, @"Software\Sordum\EasyContextMenu")
            };
            foreach (var (root, path) in keys)
            {
                try
                {
                    using var key = root.OpenSubKey(path);
                    if (key is null) continue;
                    ecm.Installed = true;
                    ecm.ConfigPath = path;
                    break;
                }
                catch { }
            }
        }

        return ecm;
    }

    /// <summary>Invoke-OmegaEcmCheckAsync: una sola vez por instalacion (ack propio).</summary>
    public static async Task CheckAsync()
    {
        try
        {
            if (File.Exists(AppPaths.EcmAckPath)) return;
            EcmInfo? detected = null;
            await TaskRunner.RunSilentAsync(async ct => detected = await Task.Run(Detect, ct), 60);
            if (detected is not null)
                Application.Current.Dispatcher.Invoke(() => Integrate(detected));
        }
        catch (Exception ex) { Log.Write(Loc.Get("Log_EcmFailed", ex.Message)); }
    }

    /// <summary>Invoke-OmegaEcmIntegration: mismos textos y flujo que la V4.4.4.</summary>
    public static void Integrate(EcmInfo ecm)
    {
        try
        {
            if (ecm.Installed)
            {
                Log.Write(Loc.Get("Ecm_Detected_Log", ecm.ExePath));
                var version = string.IsNullOrWhiteSpace(ecm.Version) ? "unknown" : ecm.Version;
                var message =
                    "Easy Context Menu (ECM) detected on your system.\n\n" +
                    "Detected:\n" +
                    "  * Version: " + version + "\n" +
                    "  * Path:    " + ecm.ExePath + "\n\n" +
                    "To add OmegaSolver to your right-click menu:\n\n" +
                    "  1. Click \"Yes\" below to open Easy Context Menu.\n" +
                    "  2. Click the \"List Editor\" button in the toolbar.\n" +
                    "  3. Click \"Add\" fill:\n" +
                    "       * Menu Text: Open OmegaSolver\n" +
                    "       * Command:   [path to your OmegaSolver.exe]\n" +
                    "       * Icon:      (optional) browse to icon.ico\n" +
                    "  4. Click \"Save\", close the editor.\n" +
                    "  5. Check the box next to your new entry.\n" +
                    "  6. Click \"Apply Changes\" in the main window.\n\n" +
                    "Do you want to open Easy Context Menu now?";

                var choice = MessageBox.Show(message, Loc.Get("Ecm_Detected_Title"),
                    MessageBoxButton.YesNo, MessageBoxImage.Information);
                if (choice == MessageBoxResult.Yes && !string.IsNullOrEmpty(ecm.ExePath))
                {
                    try
                    {
                        Process.Start(new ProcessStartInfo(ecm.ExePath!) { UseShellExecute = true, Verb = "runas" });
                        Log.Write(Loc.Get("Ecm_OpenLog"));
                    }
                    catch (Exception ex) { Log.Write(Loc.Get("Ecm_CouldNotOpen", ex.Message)); }
                }
            }
            else
            {
                Log.Write(Loc.Get("Ecm_NotDetected_Log"));
                var message =
                    "Easy Context Menu (ECM) was NOT found on your system.\n\n" +
                    "ECM is a free tool that lets you add OmegaSolver to the Windows right-click menu.\n\n" +
                    "Would you like to open the official download page in your browser?\n\n" +
                    "https://www.sordum.org/7615/easy-context-menu-v1-6/";

                var choice = MessageBox.Show(message, Loc.Get("Ecm_NotInstalled_Title"),
                    MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (choice == MessageBoxResult.Yes)
                {
                    try
                    {
                        SystemTools.StartShell("https://www.sordum.org/7615/easy-context-menu-v1-6/");
                        Log.Write(Loc.Get("Ecm_DownloadLog"));
                    }
                    catch (Exception ex) { Log.Write(Loc.Get("Ecm_BrowserError", ex.Message)); }
                }
            }

            try
            {
                Directory.CreateDirectory(AppPaths.StateDir);
                File.WriteAllText(AppPaths.EcmAckPath, "ack");
            }
            catch { }
        }
        catch (Exception ex) { Log.Write(Loc.Get("Ecm_IntegrationError", ex.Message)); }
    }
}
