using System.Globalization;

namespace OmegaSolver.Core;

public static class Humanize
{
    public static string Bytes(long bytes)
    {
        if (bytes < 0) bytes = 0;
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        double value = bytes;
        int unit = 0;
        while (value >= 1024 && unit < units.Length - 1)
        {
            value /= 1024;
            unit++;
        }
        return string.Format(CultureInfo.CurrentCulture, unit == 0 ? "{0:0} {1}" : "{0:0.##} {1}", value, units[unit]);
    }

    public static string Duration(TimeSpan time) =>
        time.TotalHours >= 1
            ? $"{(int)time.TotalHours} h {time.Minutes} min"
            : time.TotalMinutes >= 1
                ? $"{(int)time.TotalMinutes} min {time.Seconds} s"
                : $"{Math.Max(1, (int)time.TotalSeconds)} s";
}
