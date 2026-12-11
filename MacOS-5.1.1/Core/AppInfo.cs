using System.Diagnostics;
using System.Security.Cryptography;

namespace OmegaSolver.Core;

public static class AppInfo
{
    public const string Version = "5.1.0";
    public const string Product = "OmegaSolver";

    public static string ExePath =>
        Environment.ProcessPath ??
        Process.GetCurrentProcess().MainModule?.FileName ??
        string.Empty;

    public static string Sha256Of(string path)
    {
        using var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        return Convert.ToHexString(SHA256.HashData(stream));
    }
}
