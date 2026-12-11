using System.IO;

namespace OmegaSolver.Core;

public static class SpaceSnapshot
{
    public static string SystemRoot =>
        Path.GetPathRoot(Environment.SystemDirectory) ?? @"C:\";

    public static long FreeBytes(string root = "")
    {
        try
        {
            var drive = new DriveInfo(string.IsNullOrWhiteSpace(root) ? SystemRoot : root);
            return drive.AvailableFreeSpace;
        }
        catch
        {
            return 0;
        }
    }

    public static long TotalBytes(string root = "")
    {
        try
        {
            var drive = new DriveInfo(string.IsNullOrWhiteSpace(root) ? SystemRoot : root);
            return drive.TotalSize;
        }
        catch
        {
            return 0;
        }
    }

    public static string Describe(string root = "") =>
        $"{Humanize.Bytes(FreeBytes(root))} libres de {Humanize.Bytes(TotalBytes(root))}";
}
