using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using OmegaSolver.Core;
using OmegaSolver.UI;

namespace OmegaSolver.Modules.Manual;

/// <summary>Manual de una sola columna: contenido en el idioma activo, con secciones numeradas y consejos.</summary>
public static class ManualWindow
{
    public static void Show(MainWindow owner)
    {
        var window = Build(owner);
        if (window is null) return;
        window.ShowDialog();
    }

    internal static Window? Build(MainWindow owner)
    {
        try
        {
            var palette = Palettes.Current();
            if (palette is null) return null;
            bool isAdvanced = owner.chkAdvanced?.IsChecked == true;

            var values = new Dictionary<string, string>
            {
                ["manualTitle"] = Loc.Get("Manual_Title"),
                ["manualSub"] = Loc.Get("Manual_Sub"),
                ["manualFooter"] = Loc.Get("Manual_Footer"),
                ["manualCloseBtn"] = Loc.Get("Manual_CloseBtn")
            };

            var window = ViewLoader.Load("Manual", values);
            ViewLoader.Prepare(window, palette, "Manual", owner);
            try { if (Logos.Main is not null) window.Icon = Logos.Main; } catch { }

            var logo = ViewLoader.Find<Image>(window, "imgManualLogo");
            if (logo is not null && Logos.Loading is not null) logo.Source = Logos.Loading;
            var heroLogo = ViewLoader.Find<Image>(window, "imgManualHero");
            if (heroLogo is not null && Logos.Loading is not null) heroLogo.Source = Logos.Loading;

            var accent = Palettes.ToBrush(palette["Accent"]);
            var main = Palettes.ToBrush(palette["MainText"]);
            var secondary = Palettes.ToBrush(palette["SecondaryText"]);
            var muted = Palettes.ToBrush(palette["MutedText"]);
            var border = Palettes.ToBrush(palette["Border"]);
            var input = Palettes.ToBrush(palette["InputBg"]);
            var windowBg = Palettes.ToBrush(palette["WindowBg"]);

            string suffix = isAdvanced ? "adv" : "bas";
            string lang = Loc.Language.ToLowerInvariant();
            string content = Read("manual_" + suffix + "_" + lang + ".txt");

            int sections = 0, tools = 0;
            foreach (var raw in content.Split('\n'))
            {
                if (raw.StartsWith("H|", StringComparison.Ordinal)) sections++;
                else if (raw.StartsWith("I|", StringComparison.Ordinal)) tools++;
            }

            string modeText = Loc.Get(isAdvanced ? "Manual_Mode_Advanced" : "Manual_Mode_Basic");
            string langText = lang switch
            {
                "en" => "English",
                "pt" => "Português",
                _ => "Español"
            };

            if (ViewLoader.Find<TextBlock>(window, "lblManualIntro") is TextBlock intro)
                intro.Text = Loc.Get("Manual_Intro");
            if (ViewLoader.Find<TextBlock>(window, "lblChipMode") is TextBlock chipMode)
                chipMode.Text = Loc.Get("Manual_ModeChip", modeText);
            if (ViewLoader.Find<TextBlock>(window, "lblChipLang") is TextBlock chipLang)
                chipLang.Text = Loc.Get("Manual_Lang", langText);
            if (ViewLoader.Find<TextBlock>(window, "lblChipStats") is TextBlock chipStats)
                chipStats.Text = Loc.Get("Manual_Stats", sections.ToString(), tools.ToString());

            var panel = ViewLoader.Find<StackPanel>(window, "stackManualContent");
            if (panel is not null)
                Render(panel, content, accent, main, secondary, muted, border, input, windowBg);

            window.MouseLeftButtonDown += (_, e) =>
            {
                try
                {
                    if (e.OriginalSource is Button or TextBox) return;
                    if (e.ButtonState == MouseButtonState.Pressed && e.LeftButton == MouseButtonState.Pressed)
                        window.DragMove();
                }
                catch { }
            };

            var closeX = ViewLoader.Find<Button>(window, "btnManualX");
            if (closeX is not null) closeX.Click += (_, _) => { try { window.Close(); } catch { } };
            var closeBtn = ViewLoader.Find<Button>(window, "btnManualClose");
            if (closeBtn is not null) closeBtn.Click += (_, _) => { try { window.Close(); } catch { } };

            ViewLoader.SubBounds(window, 1060, 760, 1200, 860);
            return window;
        }
        catch (Exception ex)
        {
            Log.Write(Loc.Get("Log_TaskError", ex.Message));
            return null;
        }
    }

    private static string Read(string resource)
    {
        try
        {
            using var stream = Assembly.GetExecutingAssembly()
                .GetManifestResourceStream("OmegaSolver.Resources." + resource);
            if (stream is null) return string.Empty;
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }
        catch { return string.Empty; }
    }

    private static void Render(
        StackPanel panel,
        string content,
        Brush? accent,
        Brush? main,
        Brush? secondary,
        Brush? muted,
        Brush? border,
        Brush? input,
        Brush? windowBg)
    {
        int chapter = 0;
        foreach (var raw in content.Split('\n'))
        {
            string line = raw.TrimEnd('\r');
            if (string.IsNullOrWhiteSpace(line)) continue;

            var parts = line.Split('|', 3);
            string kind = parts[0];
            string first = Decode(parts.Length > 1 ? parts[1] : string.Empty);
            string second = Decode(parts.Length > 2 ? parts[2] : string.Empty);

            switch (kind)
            {
                case "H":
                    chapter++;
                    panel.Children.Add(Heading(chapter, first, accent, main, windowBg));
                    panel.Children.Add(new Border
                    {
                        Height = 1, Background = border, Opacity = 0.55,
                        Margin = new Thickness(0, 0, 0, 10)
                    });
                    break;

                case "P":
                    panel.Children.Add(new TextBlock
                    {
                        Text = first,
                        FontSize = 12.5,
                        LineHeight = 20,
                        Foreground = secondary,
                        TextWrapping = TextWrapping.Wrap,
                        Margin = new Thickness(0, 0, 0, 10)
                    });
                    break;

                case "I":
                    panel.Children.Add(Item(first, second, accent, main, muted));
                    break;

                case "Q":
                    panel.Children.Add(Callout(first, accent, secondary, input));
                    break;
            }
        }
    }

    private static FrameworkElement Heading(int number, string text, Brush? accent, Brush? main, Brush? windowBg)
    {
        var grid = new Grid { Margin = new Thickness(0, number == 1 ? 12 : 24, 0, 9) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var badge = new Border
        {
            Width = 26, Height = 26, CornerRadius = new CornerRadius(7),
            Background = accent, VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 11, 0),
            Child = new TextBlock
            {
                Text = number.ToString(),
                FontSize = 11.5,
                FontWeight = FontWeights.Bold,
                Foreground = windowBg,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            }
        };
        grid.Children.Add(badge);

        var label = new TextBlock
        {
            Text = text,
            FontSize = 15.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = main,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(label, 1);
        grid.Children.Add(label);
        return grid;
    }

    private static FrameworkElement Item(string label, string description, Brush? accent, Brush? main, Brush? muted)
    {
        var grid = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var bar = new Border
        {
            Width = 3, CornerRadius = new CornerRadius(2), Background = accent, Opacity = 0.7,
            Margin = new Thickness(2, 2, 11, 2), VerticalAlignment = VerticalAlignment.Stretch
        };
        grid.Children.Add(bar);

        var stack = new StackPanel();
        stack.Children.Add(new TextBlock
        {
            Text = label, FontSize = 12.5, FontWeight = FontWeights.SemiBold,
            Foreground = main, TextWrapping = TextWrapping.Wrap
        });
        if (description.Length > 0)
        {
            stack.Children.Add(new TextBlock
            {
                Text = description, FontSize = 11.5, LineHeight = 18,
                Foreground = muted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0)
            });
        }
        Grid.SetColumn(stack, 1);
        grid.Children.Add(stack);
        return grid;
    }

    private static FrameworkElement Callout(string text, Brush? accent, Brush? secondary, Brush? input)
    {
        var stack = new StackPanel();
        stack.Children.Add(new TextBlock
        {
            Text = Loc.Get("Manual_Tip").ToUpperInvariant(),
            FontSize = 9, FontWeight = FontWeights.Bold, Foreground = accent,
            Margin = new Thickness(0, 0, 0, 4)
        });
        stack.Children.Add(new TextBlock
        {
            Text = text, FontSize = 11.5, LineHeight = 18,
            Foreground = secondary, TextWrapping = TextWrapping.Wrap
        });

        return new Border
        {
            Background = input,
            BorderBrush = accent,
            BorderThickness = new Thickness(3, 0, 0, 0),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(14, 10, 14, 10),
            Margin = new Thickness(0, 2, 0, 14),
            Child = stack
        };
    }

    private static string Decode(string value) => value.Replace("&amp;", "&");
}