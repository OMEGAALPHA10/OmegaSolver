using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;

namespace OmegaSolver.Core;

public sealed class Palette
{
    private readonly Dictionary<string, string> _values;

    internal Palette(Dictionary<string, string> values) => _values = values;

    public string this[string key] =>
        _values.TryGetValue(key, out var value) ? value : string.Empty;

    public IReadOnlyDictionary<string, string> Values => _values;
}

/// <summary>Temas y sub-paletas de la V4.4.4, con persistencia en %ProgramData%\OmegaSolver.</summary>
public static class Palettes
{
    public const string OmegaStyle = "OMEGASOLVER style";
    public const string DefaultTheme = "Spotify Neon";

    private static readonly Dictionary<string, Palette> ThemeMap = new();
    private static readonly Dictionary<string, Palette> SubMap = new();

    public static readonly string StateDir = Loc.StateDir;
    public static string ThemePath => Path.Combine(StateDir, "theme.txt");
    public static string SubColorPath => Path.Combine(StateDir, "omega-subcolor.txt");
    public static string LowModePath => Path.Combine(StateDir, "low-mode.txt");
    public static string WarningAckPath => Path.Combine(StateDir, "omega-warning.ack");

    public static readonly (string ResKey, string PalKey)[] ResourceMap =
    {
        ("ThemeWindowBackground", "WindowBg"), ("ThemePanelBackground", "PanelBg"),
        ("ThemeCardBackground", "CardBg"), ("ThemeInputBackground", "InputBg"),
        ("ThemeMainText", "MainText"), ("ThemeSecondaryText", "SecondaryText"),
        ("ThemeMutedText", "MutedText"), ("ThemeLabelText", "LabelText"),
        ("ThemeAccent", "Accent"), ("ThemeAccentAlt", "AccentAlt"),
        ("ThemeBorder", "Border"), ("ThemeBorderStrong", "BorderStrong"),
        ("ThemeButtonBackground", "ButtonBg"), ("ThemeButtonHover", "ButtonHover"),
        ("ThemeButtonPressed", "ButtonPressed"), ("ThemeBorderHover", "BorderHover"),
        ("ThemeBorderPressed", "BorderPressed"), ("ThemePrimaryBackground", "PrimaryBg"),
        ("ThemePrimaryHover", "PrimaryHover"), ("ThemePrimaryPressed", "PrimaryPressed"),
        ("ThemeRevertBackground", "RevertBg"), ("ThemeRevertBorder", "RevertBorder"),
        ("ThemeRevertHover", "RevertHover"), ("ThemeRevertPressed", "RevertPressed"),
        ("ThemeManualBackground", "ManualBg"), ("ThemeManualHover", "ManualHover"),
        ("ThemeManualPressed", "ManualPressed"), ("ThemeLogForeground", "Log"),
        ("ThemeCleanBackground", "CleanBg"), ("ThemeCleanBorder", "CleanBorder"),
        ("ThemeCleanHover", "CleanHover"), ("ThemeCleanPressed", "CleanPressed")
    };

    static Palettes()
    {
        try
        {
            using var stream = Assembly.GetExecutingAssembly()
                .GetManifestResourceStream("OmegaSolver.Resources.themes.json");
            if (stream is not null)
            {
                using var document = JsonDocument.Parse(stream);
                if (document.RootElement.TryGetProperty("themes", out var themes))
                {
                    foreach (var item in themes.EnumerateObject())
                        ThemeMap[item.Name] = new Palette(ReadPalette(item.Value));
                }
                if (document.RootElement.TryGetProperty("subPalettes", out var subs))
                {
                    foreach (var item in subs.EnumerateObject())
                        SubMap[item.Name] = new Palette(ReadPalette(item.Value));
                }
            }
        }
        catch { }
    }

    private static Dictionary<string, string> ReadPalette(JsonElement element)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in element.EnumerateObject())
            result[item.Name] = item.Value.GetString() ?? string.Empty;
        return result;
    }

    public static IReadOnlyDictionary<string, Palette> Themes => ThemeMap;
    public static IReadOnlyDictionary<string, Palette> SubPalettes => SubMap;

    /// <summary>Equivalente a "$script:OmegaThemes.Keys | Sort-Object" (case-insensitive, cultura actual).</summary>
    public static IReadOnlyList<string> ThemeNames =>
        _themeNames ??= ThemeMap.Keys.OrderBy(k => k, StringComparer.CurrentCultureIgnoreCase).ToList();

    public static IReadOnlyList<string> SubColorNames =>
        _subColorNames ??= SubMap.Keys.OrderBy(k => k, StringComparer.CurrentCultureIgnoreCase).ToList();

    private static IReadOnlyList<string>? _themeNames;
    private static IReadOnlyList<string>? _subColorNames;

    public static bool IsOmegaStyle(string? name) => string.Equals(name, OmegaStyle, StringComparison.Ordinal);

    public static Palette? GetTheme(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        if (IsOmegaStyle(name)) return null;
        return ThemeMap.TryGetValue(name, out var palette) ? palette : null;
    }

    public static Palette? GetSubColor(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        return SubMap.TryGetValue(name, out var palette) ? palette : null;
    }

    /// <summary>Get-OmegaRepairPalette: paleta activa (tema guardado o sub-color OMEGASOLVER).</summary>
    public static Palette? Current()
    {
        var theme = GetSavedTheme();
        if (IsOmegaStyle(theme))
            return GetSubColor(GetSavedSubColor()) ?? GetTheme(DefaultTheme);
        return GetTheme(theme) ?? GetTheme(DefaultTheme);
    }

    // ---------- Persistencia ----------

    public static string GetSavedTheme()
    {
        try
        {
            if (File.Exists(ThemePath))
            {
                var saved = File.ReadAllText(ThemePath).Trim();
                if (ThemeMap.ContainsKey(saved) || IsOmegaStyle(saved)) return saved;
            }
        }
        catch { }
        return DefaultTheme;
    }

    public static void SaveTheme(string? name)
    {
        try
        {
            Directory.CreateDirectory(StateDir);
            File.WriteAllText(ThemePath, name ?? string.Empty, new System.Text.UTF8Encoding(true));
        }
        catch { }
    }

    public static string? GetSavedSubColor()
    {
        try
        {
            if (File.Exists(SubColorPath))
            {
                var saved = File.ReadAllText(SubColorPath).Trim();
                if (!string.IsNullOrEmpty(saved) && SubMap.ContainsKey(saved)) return saved;
            }
        }
        catch { }
        return null;
    }

    public static void SaveSubColor(string? name)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                if (File.Exists(SubColorPath)) File.Delete(SubColorPath);
            }
            else
            {
                Directory.CreateDirectory(StateDir);
                File.WriteAllText(SubColorPath, name, new System.Text.UTF8Encoding(true));
            }
        }
        catch { }
    }

    public static bool GetLowMode()
    {
        try
        {
            if (File.Exists(LowModePath))
                return File.ReadAllText(LowModePath).Trim() == "1";
        }
        catch { }
        return false;
    }

    public static void SaveLowMode(bool enabled)
    {
        try
        {
            Directory.CreateDirectory(StateDir);
            File.WriteAllText(LowModePath, enabled ? "1" : "0", new System.Text.UTF8Encoding(true));
        }
        catch { }
    }

    public static bool HasWarningAck()
    {
        try { return File.Exists(WarningAckPath); } catch { return false; }
    }

    public static void SetWarningAck()
    {
        try
        {
            Directory.CreateDirectory(StateDir);
            File.WriteAllText(WarningAckPath, "ack", new System.Text.UTF8Encoding(true));
        }
        catch { }
    }

    // ---------- Conversion a pinceles ----------

    public static Brush? ToBrush(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var text = value.Trim();
        if (text.Contains('|'))
        {
            var parts = text.Split('|');
            var gradient = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(0, 1)
            };
            var count = parts.Length;
            for (var i = 0; i < count; i++)
            {
                var colorText = parts[i].Trim();
                if (colorText.Length == 0) continue;
                if (!colorText.StartsWith('#')) colorText = "#" + colorText;
                try
                {
                    var color = (Color)ColorConverter.ConvertFromString(colorText);
                    gradient.GradientStops.Add(new GradientStop(color, count > 1 ? (double)i / (count - 1) : 0));
                }
                catch { }
            }
            if (gradient.GradientStops.Count == 0) return null;
            try { gradient.Freeze(); } catch { }
            return gradient;
        }

        if (!text.StartsWith('#')) text = "#" + text;
        try
        {
            var brush = (Brush)new BrushConverter().ConvertFromString(text)!;
            try { if (brush.CanFreeze) brush.Freeze(); } catch { }
            return brush;
        }
        catch { return null; }
    }

    public static Color GlowColor(Palette? palette)
    {
        var brush = ToBrush(palette?["Accent"]);
        return brush switch
        {
            SolidColorBrush solid => solid.Color,
            LinearGradientBrush gradient when gradient.GradientStops.Count > 0 => gradient.GradientStops[0].Color,
            _ => Colors.Yellow
        };
    }

    /// <summary>Equivalente a Set-OmegaThemeResources: aplica la paleta a los recursos Theme* de la ventana.</summary>
    public static void Apply(ResourceDictionary? resources, Palette? palette)
    {
        if (resources is null || palette is null) return;
        foreach (var (resKey, palKey) in ResourceMap)
        {
            var brush = ToBrush(palette[palKey]);
            if (brush is not null) resources[resKey] = brush;
        }
    }
}
