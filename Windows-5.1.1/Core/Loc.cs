using System.IO;
using System.Reflection;
using System.Text;
using System.Text.Json;

namespace OmegaSolver.Core;

/// <summary>Textos de la V4.4.4 (ES/EN/PT) exportados desde la app PowerShell.</summary>
public static class Loc
{
    private static readonly Dictionary<string, Dictionary<string, string>> Strings = Load();
    private static string _language = "ES";

    public static readonly string[] Languages = { "ES", "EN", "PT" };

    public static string StateDir => AppPaths.StateDir;

    public static string LanguagePath => Path.Combine(StateDir, "language.txt");

    public static string Language => _language;

    private static Dictionary<string, Dictionary<string, string>> Load()
    {
        var data = ReadResource("OmegaSolver.Resources.strings.json");
        if (data is null)
            return new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase)
            {
                ["ES"] = new(), ["EN"] = new(), ["PT"] = new()
            };

        var extra = ReadResource("OmegaSolver.Resources.strings_v5.json");
        if (extra is not null)
        {
            foreach (var (language, entries) in extra)
            {
                if (!data.TryGetValue(language, out var target))
                    data[language] = target = new Dictionary<string, string>();
                foreach (var (key, value) in entries) target[key] = value;
            }
        }
        return data;
    }

    private static Dictionary<string, Dictionary<string, string>>? ReadResource(string name)
    {
        try
        {
            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
            if (stream is null) return null;
            var data = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(stream);
            return data is { Count: > 0 } ? data : null;
        }
        catch
        {
            return null;
        }
    }

    public static string GetLanguage()
    {
        try
        {
            if (File.Exists(LanguagePath))
            {
                var saved = File.ReadAllText(LanguagePath).Trim().ToUpperInvariant();
                if (Strings.ContainsKey(saved)) return saved;
            }
        }
        catch { }
        return "ES";
    }

    public static void LoadSavedLanguage() => _language = GetLanguage();

    public static void SetLanguage(string language)
    {
        if (string.IsNullOrWhiteSpace(language)) return;
        language = language.Trim().ToUpperInvariant();
        if (!Strings.ContainsKey(language)) return;
        _language = language;
        try
        {
            Directory.CreateDirectory(StateDir);
            File.WriteAllText(LanguagePath, language, new UTF8Encoding(true));
        }
        catch { }
    }

    public static string Get(string key, params object?[]? args)
    {
        var text = key;
        if (Strings.TryGetValue(_language, out var lang) && key is not null && lang.TryGetValue(key, out var value))
            text = value;
        else if (Strings.TryGetValue("ES", out var es) && key is not null && es.TryGetValue(key, out var esValue))
            text = esValue;

        text = StripEmoji(text);

        if (args is { Length: > 0 })
        {
            try { return string.Format(text, args); }
            catch { return text; }
        }
        return text;
    }

    /// <summary>La interfaz V5 usa iconografia vectorial propia: sin pictogramas emoji en los textos.</summary>
    public static string StripEmoji(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;
        var builder = new System.Text.StringBuilder(text.Length);
        bool changed = false;
        foreach (var rune in text.EnumerateRunes())
        {
            int value = rune.Value;
            bool strip = value is >= 0x1F000 and <= 0x1FAFF
                         or >= 0x2600 and <= 0x27BF
                         or >= 0x2B00 and <= 0x2BFF
                         or >= 0xFE00 and <= 0xFE0F
                         or 0x200D or 0x20E3;
            if (strip) { changed = true; continue; }
            builder.Append(rune.ToString());
        }
        return changed ? builder.ToString().Trim() : text;
    }

    public static bool HasKey(string key) =>
        Strings.TryGetValue(_language, out var lang) && lang.ContainsKey(key);

    public static int Count(string language) =>
        Strings.TryGetValue(language, out var lang) ? lang.Count : 0;
}
