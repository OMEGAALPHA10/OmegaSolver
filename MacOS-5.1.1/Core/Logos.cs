using System.IO;
using System.Reflection;
using System.Windows.Media.Imaging;

namespace OmegaSolver.Core;

/// <summary>Logos base64 embebidos de la V4.4.4 (mismo PNG, decodificado una sola vez y congelado).</summary>
public static class Logos
{
    private static BitmapSource? _main;
    private static BitmapSource? _loading;

    public static BitmapSource? Main => _main ??= Decode("OmegaSolver.Resources.omega-logo.b64");
    public static BitmapSource? Loading => _loading ??= Decode("OmegaSolver.Resources.omega-loading-logo.b64");

    private static BitmapSource? Decode(string resourceName)
    {
        try
        {
            using var raw = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName);
            if (raw is null) return null;
            using var reader = new StreamReader(raw);
            var base64 = reader.ReadToEnd().Trim();
            if (base64.Length == 0) return null;

            var bytes = Convert.FromBase64String(base64);
            using var memory = new MemoryStream(bytes);
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.StreamSource = memory;
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
        }
        catch { return null; }
    }
}
