using System.Globalization;

namespace OmegaSolver.Core;

/// <summary>Utilidades internas compartidas por los servicios (beta Linux).</summary>
internal static class SvcUtil
{
    /// <summary>Texto trilingue directo cuando la clave no existe en LinuxLoc/Loc.</summary>
    public static string L3(string es, string en, string pt) => Loc.Language switch
    {
        "EN" => en,
        "PT" => pt,
        _ => es
    };

    /// <summary>Espejo de Humanize.Bytes de la V5 (Humanize no vive en Core Linux).</summary>
    public static string Bytes(long bytes)
    {
        if (bytes < 0) bytes = 0;
        string[] units = { "B", "KB", "MB", "GB", "TB" };
        double value = bytes;
        int unit = 0;
        while (value >= 1024 && unit < units.Length - 1)
        {
            value /= 1024;
            unit++;
        }
        return string.Format(CultureInfo.InvariantCulture, unit == 0 ? "{0:0} {1}" : "{0:0.##} {1}", value, units[unit]);
    }

    public static string Word(string es, string en, string pt) => L3(es, en, pt);
}
