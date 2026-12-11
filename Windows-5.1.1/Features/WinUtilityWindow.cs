using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using OmegaSolver.Core;
using OmegaSolver.UI;

namespace OmegaSolver.Features;

/// <summary>
/// Menu tipo WinUtil (V5): secciones en tarjetas; cada una abre una ventana con
/// sus ajustes ON/OFF y acciones. Incluye manual propio independiente del manual general.
/// </summary>
public static class WinUtilityWindow
{
    public static void Show(MainWindow owner)
    {
        try
        {
            var palette = owner.CurrentPalette ?? Palettes.Current();
            if (palette is null) return;

            var values = new Dictionary<string, string>
            {
                ["wuTitle"] = Loc.Get("Wu_Title"),
                ["wuSub"] = Loc.Get("Wu_Sub"),
                ["wuManual"] = Loc.Get("Wu_Manual"),
                ["wuClose"] = Loc.Get("Wu_Close")
            };

            var window = ViewLoader.Load("WinUtil", values);
            ViewLoader.Prepare(window, palette, "SF", owner);
            try { if (Logos.Main is not null) window.Icon = Logos.Main; } catch { }

            var panel = ViewLoader.Find<WrapPanel>(window, "wpWuSections");
            if (panel is not null)
            {
                var cardBg = Palettes.ToBrush(palette["CardBg"]);
                var text = Palettes.ToBrush(palette["MainText"]);
                var muted = Palettes.ToBrush(palette["MutedText"]);
                var border = Palettes.ToBrush(palette["Border"]);

                foreach (var section in Tweaks.Sections)
                {
                    var card = BuildCard(section, cardBg, text, muted, border);
                    card.Click += (_, _) => WinUtilitySectionWindow.Show(window, section, owner);
                    panel.Children.Add(card);
                }
            }

            var closeX = ViewLoader.Find<Button>(window, "btnWuX");
            if (closeX is not null) closeX.Click += (_, _) => { try { window.Close(); } catch { } };
            var close = ViewLoader.Find<Button>(window, "btnWuClose");
            if (close is not null) close.Click += (_, _) => { try { window.Close(); } catch { } };
            var manual = ViewLoader.Find<Button>(window, "btnWuManual");
            if (manual is not null) manual.Click += (_, _) => WinUtilityManualWindow.Show(window);

            window.MouseLeftButtonDown += (_, e) =>
            {
                try
                {
                    if (e.OriginalSource is Button or TextBox) return;
                    if (e.ButtonState == MouseButtonState.Pressed) window.DragMove();
                }
                catch { }
            };

            ViewLoader.SubBounds(window, 1000, 720, 1100, 820);
            window.ShowDialog();
        }
        catch (Exception ex)
        {
            Log.Write(Loc.Get("Log_TaskError", ex.Message));
        }
    }

    private static Button BuildCard(TweakSection section, Brush? cardBg, Brush? text, Brush? muted, Brush? border)
    {
        var stack = new StackPanel();

        if (!string.IsNullOrWhiteSpace(section.IconPath))
        {
            try
            {
                stack.Children.Add(new System.Windows.Shapes.Path
                {
                    Data = Geometry.Parse(section.IconPath),
                    Stroke = text,
                    StrokeThickness = 1.5,
                    StrokeLineJoin = PenLineJoin.Round,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round,
                    Stretch = Stretch.Uniform,
                    Width = 20,
                    Height = 20,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Margin = new Thickness(0, 2, 0, 8)
                });
            }
            catch { }
        }

        stack.Children.Add(new TextBlock
        {
            Text = Loc.Get(section.TitleKey),
            FontSize = 13,
            FontWeight = FontWeights.Bold,
            Foreground = text,
            TextWrapping = TextWrapping.Wrap
        });

        stack.Children.Add(new TextBlock
        {
            Text = Loc.Get(section.DescKey),
            FontSize = 10.5,
            Foreground = muted,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 4, 0, 0)
        });

        stack.Children.Add(new TextBlock
        {
            Text = Loc.Get("Wu_Count", section.Tweaks.Count),
            FontSize = 9.5,
            Foreground = muted,
            Margin = new Thickness(0, 8, 0, 0)
        });

        return new Button
        {
            Content = stack,
            Width = 300,
            Height = 118,
            Background = cardBg,
            BorderBrush = border,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(14, 10, 14, 10),
            Margin = new Thickness(6),
            Cursor = Cursors.Hand,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch
        };
    }
}
