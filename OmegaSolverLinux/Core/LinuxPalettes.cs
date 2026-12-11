using System.Reflection;
using System.Text;
using System.Text.Json;

namespace OmegaSolver.Core;

/// <summary>
/// Los mismos 18 temas de la V5 Windows (Spotify Neon, ChatGPT, Copilot, Discord,
/// Dracula Studio, Gemini, GitHub, Hermes Agent, OMEGASOLVER style, Oscuro, Claro,
/// Retro, ...) y las 6 sub-paletas del estilo OMEGA, leidos del mismo themes.json.
/// El mapeo ResourceMap es identico al de Palettes.cs: mismas 32 claves de recurso.
/// </summary>
public sealed class LinuxPalette
{
    private readonly Dictionary<string, string> _values;
    internal LinuxPalette(Dictionary<string, string> values) => _values = values;

    public string this[string key] => _values.TryGetValue(key, out var value) ? value : string.Empty;
    public IReadOnlyDictionary<string, string> Values => _values;
}

public static class LinuxPalettes
{
    public const string OmegaStyle = "OMEGASOLVER style";
    public const string DefaultTheme = "Spotify Neon";

    private static readonly Dictionary<string, LinuxPalette> ThemeMap = new();
    private static readonly Dictionary<string, LinuxPalette> SubMap = new();

    public static string ThemePath => LinuxPaths.ThemePath;
    public static string SubColorPath => LinuxPaths.SubColorPath;
    public static string LowModePath => LinuxPaths.LowModePath;

    /// <summary>Mapeo identico a la V5 Windows: recurso de UI -> clave de paleta.</summary>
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

    static LinuxPalettes()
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
                        ThemeMap[item.Name] = new LinuxPalette(ReadPalette(item.Value));
                }
                if (document.RootElement.TryGetProperty("subPalettes", out var subs))
                {
                    foreach (var item in subs.EnumerateObject())
                        SubMap[item.Name] = new LinuxPalette(ReadPalette(item.Value));
                }
            }
        }
        catch { }
    }

    private static Dictionary<string, string> ReadPalette(JsonElement element)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        if (element.ValueKind != JsonValueKind.Object) return result;
        foreach (var property in element.EnumerateObject())
        {
            if (property.Value.ValueKind == JsonValueKind.String)
                result[property.Name] = property.Value.GetString() ?? string.Empty;
        }
        return result;
    }

    public static IReadOnlyDictionary<string, LinuxPalette> Themes => ThemeMap;
    public static IReadOnlyDictionary<string, LinuxPalette> SubPalettes => SubMap;

    public static string[] ThemeNames => ThemeMap.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray();

    public static bool IsOmega(string themeName) =>
        string.Equals(themeName, OmegaStyle, StringComparison.OrdinalIgnoreCase);

    public static LinuxPalette Current()
    {
        var name = GetSavedTheme();
        if (IsOmega(name))
        {
            var sub = GetSavedSubColor();
            if (SubMap.TryGetValue(sub, out var palette)) return palette;
            var first = SubMap.Values.FirstOrDefault();
            if (first is not null) return first;
        }
        return ThemeMap.TryGetValue(name, out var theme) ? theme
            : ThemeMap.TryGetValue(DefaultTheme, out var fallback) ? fallback
            : new LinuxPalette(new Dictionary<string, string>());
    }

    public static string CurrentThemeName()
    {
        var name = GetSavedTheme();
        if (IsOmega(name)) return OmegaStyle;
        return ThemeMap.ContainsKey(name) ? name : DefaultTheme;
    }

    public static string CurrentSubColorName() => IsOmega(GetSavedTheme()) ? GetSavedSubColor() : string.Empty;

    public static void SetTheme(string name)
    {
        if (!ThemeMap.ContainsKey(name)) return;
        try
        {
            Directory.CreateDirectory(LinuxPaths.StateDir);
            File.WriteAllText(ThemePath, name, new UTF8Encoding(false));
        }
        catch { }
    }

    public static void SetSubColor(string name)
    {
        if (!SubMap.ContainsKey(name)) return;
        try
        {
            Directory.CreateDirectory(LinuxPaths.StateDir);
            File.WriteAllText(SubColorPath, name, new UTF8Encoding(false));
        }
        catch { }
    }

    public static bool IsLowMode()
    {
        try { return File.Exists(LowModePath); } catch { return false; }
    }

    public static void SetLowMode(bool enabled)
    {
        try
        {
            Directory.CreateDirectory(LinuxPaths.StateDir);
            if (enabled) File.WriteAllText(LowModePath, "1", new UTF8Encoding(false));
            else if (File.Exists(LowModePath)) File.Delete(LowModePath);
        }
        catch { }
    }

    private static string GetSavedTheme()
    {
        try
        {
            if (File.Exists(ThemePath))
            {
                var saved = File.ReadAllText(ThemePath).Trim();
                if (ThemeMap.ContainsKey(saved)) return saved;
            }
        }
        catch { }
        return DefaultTheme;
    }

    private static string GetSavedSubColor()
    {
        try
        {
            if (File.Exists(SubColorPath))
            {
                var saved = File.ReadAllText(SubColorPath).Trim();
                if (SubMap.ContainsKey(saved)) return saved;
            }
        }
        catch { }
        return SubMap.Keys.FirstOrDefault() ?? string.Empty;
    }
}
