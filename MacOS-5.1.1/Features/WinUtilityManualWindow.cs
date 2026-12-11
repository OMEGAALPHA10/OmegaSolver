using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using OmegaSolver.Core;

namespace OmegaSolver.Features;

/// <summary>Manual propio del menu WinUtil (independiente del manual general).</summary>
public static class WinUtilityManualWindow
{
    public static void Show(Window? owner)
    {
        try
        {
            var palette = Palettes.Current();
            if (palette is null) return;

            var values = new Dictionary<string, string>
            {
                ["wuManualTitle"] = Loc.Get("Wu_ManualTitle"),
                ["wuManualSub"] = Loc.Get("Wu_ManualSub"),
                ["wuManualClose"] = Loc.Get("Wu_Close")
            };

            var window = ViewLoader.Load("WinUtilManual", values);
            ViewLoader.Prepare(window, palette, "SF", owner);
            try { if (Logos.Main is not null) window.Icon = Logos.Main; } catch { }

            var text = ViewLoader.Find<TextBlock>(window, "txtWuManual");
            var accent = Palettes.ToBrush(palette["Accent"]);
            var main = Palettes.ToBrush(palette["MainText"]);
            var muted = Palettes.ToBrush(palette["MutedText"]);
            if (text is not null) Fill(text, ReadManual(), accent, main, muted);

            var closeX = ViewLoader.Find<Button>(window, "btnWuManX");
            if (closeX is not null) closeX.Click += (_, _) => { try { window.Close(); } catch { } };
            var close = ViewLoader.Find<Button>(window, "btnWuManClose");
            if (close is not null) close.Click += (_, _) => { try { window.Close(); } catch { } };

            window.MouseLeftButtonDown += (_, e) =>
            {
                try
                {
                    if (e.OriginalSource is Button or TextBox) return;
                    if (e.ButtonState == MouseButtonState.Pressed) window.DragMove();
                }
                catch { }
            };

            ViewLoader.SubBounds(window, 880, 700, 980, 820);
            window.ShowDialog();
        }
        catch (Exception ex)
        {
            Log.Write(Loc.Get("Log_TaskError", ex.Message));
        }
    }

    private static string ReadManual()
    {
        string lang = Loc.Language.ToLowerInvariant();
        foreach (var name in new[] { lang, "es" })
        {
            try
            {
                using var stream = Assembly.GetExecutingAssembly()
                    .GetManifestResourceStream("OmegaSolver.Resources.winutil_manual_" + name + ".txt");
                if (stream is null) continue;
                using var reader = new StreamReader(stream);
                return reader.ReadToEnd();
            }
            catch { }
        }
        return string.Empty;
    }

    private static void Fill(TextBlock host, string content, Brush? accent, Brush? main, Brush? muted)
    {
        host.Inlines.Clear();
        foreach (var raw in content.Replace("\r\n", "\n").Split('\n'))
        {
            string line = raw.TrimEnd();
            if (line.Length == 0)
            {
                host.Inlines.Add(new LineBreak());
                continue;
            }

            if (line.StartsWith("## "))
            {
                host.Inlines.Add(new Run("\n" + line[3..] + "\n")
                {
                    Foreground = accent, FontWeight = FontWeights.Bold, FontSize = 13.5
                });
            }
            else if (line.StartsWith("# "))
            {
                host.Inlines.Add(new Run(line[2..] + "\n")
                {
                    Foreground = accent, FontWeight = FontWeights.Black, FontSize = 15
                });
            }
            else if (line.StartsWith("- "))
            {
                host.Inlines.Add(new Run("•  ") { Foreground = accent, FontWeight = FontWeights.Bold });
                host.Inlines.Add(new Run(line[2..] + "\n") { Foreground = main });
            }
            else
            {
                host.Inlines.Add(new Run(line + "\n") { Foreground = muted });
            }
        }
    }
}
