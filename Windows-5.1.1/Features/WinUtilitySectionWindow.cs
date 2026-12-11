using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using OmegaSolver.Core;
using OmegaSolver.UI;

namespace OmegaSolver.Features;

/// <summary>
/// Ventana de una seccion WinUtil: cada ajuste es un boton ON/OFF que refleja el
/// estado real del sistema, o una accion con su boton Ejecutar.
/// </summary>
public static class WinUtilitySectionWindow
{
    public static void Show(Window owner, TweakSection section, MainWindow main)
    {
        try
        {
            var palette = main.CurrentPalette ?? Palettes.Current();
            if (palette is null) return;

            var values = new Dictionary<string, string>
            {
                ["wuSecTitle"] = Loc.Get(section.TitleKey),
                ["wuSecSub"] = Loc.Get(section.DescKey),
                ["wuManual"] = Loc.Get("Wu_Manual"),
                ["wuClose"] = Loc.Get("Wu_Close"),
                ["wuRestoreAll"] = Loc.Get("Wu_RestoreAll")
            };

            var window = ViewLoader.Load("WinUtilSection", values);
            ViewLoader.Prepare(window, palette, "SF", owner);
            try { if (Logos.Main is not null) window.Icon = Logos.Main; } catch { }

            var cardBg = Palettes.ToBrush(palette["CardBg"]);
            var text = Palettes.ToBrush(palette["MainText"]);
            var muted = Palettes.ToBrush(palette["MutedText"]);
            var accent = Palettes.ToBrush(palette["Accent"]);
            var border = Palettes.ToBrush(palette["Border"]);
            var inputBg = Palettes.ToBrush(palette["InputBg"]);

            var toggles = new List<(Tweak Tweak, Button Button)>();
            var panel = ViewLoader.Find<StackPanel>(window, "stackWuTweaks");

            if (panel is not null)
            {
                foreach (var tweak in section.Tweaks)
                {
                    if (tweak.Kind == TweakKind.Toggle)
                    {
                        var button = new Button
                        {
                            Width = 92,
                            Height = 32,
                            FontSize = 11.5,
                            FontWeight = FontWeights.Bold,
                            Cursor = Cursors.Hand,
                            BorderThickness = new Thickness(0),
                            VerticalAlignment = VerticalAlignment.Center
                        };
                        RefreshToggle(button, tweak, accent, inputBg, text);
                        button.Click += async (_, _) => await ApplyToggleAsync(window, tweak, button, main,
                            accent, inputBg, text, muted, border);
                        panel.Children.Add(BuildRow(tweak, button, cardBg, text, muted, border, inputBg,
                            () => Loc.Get(tweak.NameKey), () => Loc.Get(tweak.DescKey),
                            tweak.NeedsRestart ? "  ·  " + Loc.Get("Wu_NeedsRestart") : string.Empty));
                        toggles.Add((tweak, button));
                    }
                    else
                    {
                        var button = new Button
                        {
                            Content = Loc.Get("Wu_Run"),
                            MinWidth = 92,
                            Height = 32,
                            FontSize = 11.5,
                            FontWeight = FontWeights.SemiBold,
                            Cursor = Cursors.Hand,
                            BorderThickness = new Thickness(0),
                            Background = inputBg,
                            Foreground = text,
                            VerticalAlignment = VerticalAlignment.Center
                        };
                        button.Click += async (_, _) => await RunActionAsync(window, tweak, button);
                        panel.Children.Add(BuildRow(tweak, button, cardBg, text, muted, border, inputBg,
                            () => Loc.Get(tweak.ActionKey), () => Loc.Get(tweak.ActionDescKey), string.Empty));
                    }
                }
            }

            var closeX = ViewLoader.Find<Button>(window, "btnWuSecX");
            if (closeX is not null) closeX.Click += (_, _) => { try { window.Close(); } catch { } };
            var close = ViewLoader.Find<Button>(window, "btnWuSecClose");
            if (close is not null) close.Click += (_, _) => { try { window.Close(); } catch { } };
            var manual = ViewLoader.Find<Button>(window, "btnWuSecManual");
            if (manual is not null) manual.Click += (_, _) => WinUtilityManualWindow.Show(window);

            var restore = ViewLoader.Find<Button>(window, "btnWuRestoreAll");
            if (restore is not null)
            {
                restore.Click += async (_, _) => await RestoreAllAsync(window, toggles, accent, inputBg, text);
            }

            window.MouseLeftButtonDown += (_, e) =>
            {
                try
                {
                    if (e.OriginalSource is Button or TextBox) return;
                    if (e.ButtonState == MouseButtonState.Pressed) window.DragMove();
                }
                catch { }
            };

            ViewLoader.SubBounds(window, 860, 680, 940, 780);
            window.ShowDialog();
        }
        catch (Exception ex)
        {
            Log.Write(Loc.Get("Log_TaskError", ex.Message));
        }
    }

    private static Border BuildRow(Tweak tweak, Button action, Brush? cardBg, Brush? text, Brush? muted,
        Brush? border, Brush? inputBg, Func<string> title, Func<string> description, string suffix)
    {
        var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        stack.Children.Add(new TextBlock
        {
            Text = title(),
            FontSize = 12.5,
            FontWeight = FontWeights.Bold,
            Foreground = text,
            TextWrapping = TextWrapping.Wrap
        });
        stack.Children.Add(new TextBlock
        {
            Text = description() + suffix,
            FontSize = 10.5,
            Foreground = muted,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 3, 12, 0)
        });

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.Children.Add(stack);
        Grid.SetColumn(action, 1);
        grid.Children.Add(action);

        return new Border
        {
            Background = cardBg,
            BorderBrush = border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12, 9, 12, 9),
            Margin = new Thickness(0, 0, 0, 7),
            Child = grid
        };
    }

    private static void RefreshToggle(Button button, Tweak tweak, Brush? accent, Brush? inputBg, Brush? text)
    {
        bool on;
        try { on = tweak.IsOn(); } catch { on = false; }
        button.Content = on ? "ON" : "OFF";
        button.Background = on ? accent : inputBg;
        button.Foreground = on ? Brushes.White : text;
    }

    private static async Task ApplyToggleAsync(Window window, Tweak tweak, Button button, MainWindow main,
        Brush? accent, Brush? inputBg, Brush? text, Brush? muted, Brush? border)
    {
        button.IsEnabled = false;
        string previous = button.Content as string ?? string.Empty;
        button.Content = "…";
        try
        {
            await Task.Run(() =>
            {
                if (tweak.IsOn()) tweak.Off();
                else tweak.On();
            });
            Log.Write("[WINUTIL] " + Loc.Get(tweak.NameKey) + ": " +
                      (tweak.IsOn() ? "ON" : "OFF"));
            if (tweak.NeedsRestart) Ui.SetStatus(Loc.Get("Wu_NeedsRestartStatus"));
        }
        catch (Exception ex)
        {
            try { button.Content = previous; } catch { }
            Ui.ShowTaskError(Loc.Get(tweak.NameKey), ex);
        }
        finally
        {
            button.IsEnabled = true;
            RefreshToggle(button, tweak, accent, inputBg, text);
        }
    }

    private static async Task RunActionAsync(Window window, Tweak tweak, Button button)
    {
        string name = Loc.Get(tweak.ActionKey);
        button.IsEnabled = false;
        try
        {
            if (tweak.Id is "CleanTemp" or "Sfc" or "Dism")
            {
                tweak.Run();
                return;
            }

            await TaskRunner.RunAsync(window, name,
                new[] { Loc.Get("Wu_Action_Running") },
                (progress, _) => Task.Run(() =>
                {
                    progress.Report(Loc.Get("Wu_Action_Working", name));
                    tweak.Run();
                }),
                timeoutSec: 900, errorContext: name);
        }
        catch (Exception ex)
        {
            Ui.ShowTaskError(name, ex);
        }
        finally
        {
            button.IsEnabled = true;
        }
    }

    private static async Task RestoreAllAsync(Window window, List<(Tweak Tweak, Button Button)> toggles,
        Brush? accent, Brush? inputBg, Brush? text)
    {
        if (toggles.Count == 0) return;
        if (!Confirm.Action(Loc.Get("Wu_RestoreTitle"), Loc.Get("Wu_RestoreMsg"))) return;

        try
        {
            await TaskRunner.RunAsync(window, Loc.Get("Wu_RestoreTitle"),
                new[] { Loc.Get("Wu_RestoreWorking") },
                (progress, _) => Task.Run(() =>
                {
                    progress.Report(Loc.Get("Wu_RestoreWorking"));
                    foreach (var (tweak, _) in toggles)
                    {
                        try
                        {
                            if (tweak.IsOn()) tweak.Off();
                        }
                        catch (Exception ex) { Log.Write("[WINUTIL] " + tweak.Id + ": " + ex.Message); }
                    }
                }),
                timeoutSec: 600, errorContext: Loc.Get("Wu_RestoreTitle"));
        }
        catch (Exception ex)
        {
            Ui.ShowTaskError(Loc.Get("Wu_RestoreTitle"), ex);
        }
        finally
        {
            foreach (var (tweak, button) in toggles)
                RefreshToggle(button, tweak, accent, inputBg, text);
        }
    }
}
