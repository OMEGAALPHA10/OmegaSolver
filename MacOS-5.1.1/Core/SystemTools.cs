using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace OmegaSolver.Core;

/// <summary>Utilidades nativas equivalentes a Invoke-OmegaHiddenCmd y el manejo de servicios.</summary>
public static class SystemTools
{
    public static string System32(string exe) =>
        Path.IsPathRooted(exe) ? exe : Path.Combine(Environment.SystemDirectory, exe);

    public static ProcessResult? Hidden(string exe, params string[] args)
    {
        try
        {
            string file = System32(exe);
            string arguments = string.Join(" ", args.Select(Quote));
            return ProcessRunner.RunSync(file, arguments, 60000);
        }
        catch
        {
            return null;
        }
    }

    public static Process? StartHidden(string exe, params string[] args)
    {
        try
        {
            string file = System32(exe);
            string arguments = string.Join(" ", args.Select(Quote));
            var info = new ProcessStartInfo(file, arguments)
            {
                UseShellExecute = false,
                CreateNoWindow = true
            };
            return Process.Start(info);
        }
        catch
        {
            return null;
        }
    }

    public static Process? StartShell(string file, string arguments = "")
    {
        try
        {
            return Process.Start(new ProcessStartInfo(file, arguments) { UseShellExecute = true });
        }
        catch
        {
            return null;
        }
    }

    public static string Quote(string value) =>
        value.Length > 0 && !value.Any(char.IsWhiteSpace) ? value : "\"" + value.Replace("\"", "\\\"") + "\"";

    // ---------- Servicios ----------

    private static readonly Regex ServiceStateRegex =
        new(@"STATE\s*:\s*\d+\s+([A-Z]+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static string? ServiceStatus(string name)
    {
        var result = Hidden("sc.exe", "query", name);
        if (result is null) return null;
        var match = ServiceStateRegex.Match(result.Output);
        if (!match.Success) return null;
        string state = match.Groups[1].Value.ToUpperInvariant();
        return state switch
        {
            "RUNNING" => "Running",
            "STOPPED" => "Stopped",
            "PAUSED" => "Paused",
            "START_PENDING" => "StartPending",
            "STOP_PENDING" => "StopPending",
            _ => null
        };
    }

    public static void StartService(string name) => Hidden("sc.exe", "start", name);
    public static void StopService(string name) => Hidden("sc.exe", "stop", name);

    public static void Wait(TimeSpan span)
    {
        try { Thread.Sleep(span); } catch { }
    }

    // ---------- Registro ----------

    public static int? ReadDword(RegistryKey root, string path, string value)
    {
        try
        {
            using var key = root.OpenSubKey(path);
            object? data = key?.GetValue(value);
            return data is null ? null : Convert.ToInt32(data, CultureInfo.InvariantCulture);
        }
        catch { return null; }
    }

    public static bool HibernationEnabled() =>
        ReadDword(Registry.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Power", "HibernateEnabled") == 1;

    public static int? HiberbootEnabled() =>
        ReadDword(Registry.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Session Manager\Power", "HiberbootEnabled");

    public static string? ActivePowerScheme()
    {
        var result = Hidden("powercfg.exe", "/getactivescheme");
        if (result is null) return null;
        var match = Regex.Match(result.Output,
            @"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}");
        return match.Success ? match.Value.ToLowerInvariant() : null;
    }

    // ---------- Carpetas ----------

    public static (long Bytes, int Files) FolderStats(string path)
    {
        long bytes = 0;
        int files = 0;
        try
        {
            if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path)) return (0, 0);
            var info = new DirectoryInfo(path);
            foreach (var file in info.EnumerateFiles("*", SearchOption.AllDirectories))
            {
                try { bytes += file.Length; files++; } catch { }
            }
        }
        catch { }
        return (bytes, files);
    }

    public static long FolderSize(string path) => FolderStats(path).Bytes;

    public static void DeleteFolderContents(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path)) return;
        try
        {
            foreach (var dir in Directory.EnumerateDirectories(path))
            {
                try { Directory.Delete(dir, recursive: true); } catch { }
            }
        }
        catch { }

        try
        {
            foreach (var file in Directory.EnumerateFiles(path))
            {
                try { File.SetAttributes(file, FileAttributes.Normal); } catch { }
                try { File.Delete(file); } catch { }
            }
        }
        catch { }
    }

    public static void DeletePath(string path)
    {
        try
        {
            if (Directory.Exists(path)) Directory.Delete(path, recursive: true);
            else if (File.Exists(path)) File.Delete(path);
        }
        catch { }
    }

    public static void TakeOwnership(string path)
    {
        try
        {
            Hidden("takeown.exe", "/F", path, "/R", "/D", "Y");
            Hidden("icacls.exe", path, "/grant", "Administrators:F", "/T", "/C");
        }
        catch { }
    }

    public static bool IsDriveRoot(string path)
    {
        try
        {
            string root = Path.GetPathRoot(Path.GetFullPath(path)) ?? string.Empty;
            return string.Equals(path.TrimEnd('\\'), root.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
        }
        catch { return true; }
    }

    public static string FormatMb(double mb) => Math.Round(mb, 2).ToString(CultureInfo.CurrentCulture);

    public static string FormatGb(double gb, int decimals = 2) =>
        gb.ToString("N" + decimals, CultureInfo.CurrentCulture);
}
