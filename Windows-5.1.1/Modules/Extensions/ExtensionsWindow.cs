using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using OmegaSolver.Core;
using OmegaSolver.UI;
using Omega.Extensions.Host;
using Path = System.Windows.Shapes.Path;

namespace OmegaSolver.Modules.Extensions;

/// <summary>Seccion Extensiones: espacio reservado para complementos futuros (proximamente).</summary>
public static class ExtensionsWindow
{
    private sealed class Planned
    {
        public string Icon { get; init; } = "";
        public string TitleKey { get; init; } = "";
        public string DescKey { get; init; } = "";
    }

    private static readonly Planned[] Cards =
    {
        new()
        {
            Icon = "M4 8 L12 4 L20 8 V16 L12 20 L4 16 Z M4 8 L12 12 L20 8 M12 12 V20",
            TitleKey = "Ex_Card1_T", DescKey = "Ex_Card1_D"
        },
        new()
        {
            Icon = "M6 3 H14 L18 7 V21 H6 Z M14 3 V7 H18 M9 11 H15 M9 14 H15 M9 17 H13",
            TitleKey = "Ex_Card2_T", DescKey = "Ex_Card2_D"
        },
        new()
        {
            Icon = "M12 3 C7 3 3 7 3 12 C3 16 6.5 19 9.5 19 C11 19 11.8 18 11.8 17 C11.8 15.6 13 15 14.4 15 H16 C19 15 21 13 21 10 C21 6 17 3 12 3 Z",
            TitleKey = "Ex_Card3_T", DescKey = "Ex_Card3_D"
        },
        new()
        {
            Icon = "M5 7.6 A2.4 2.4 0 1 0 5 12.4 A2.4 2.4 0 1 0 5 7.6 M19 7.6 A2.4 2.4 0 1 0 19 12.4 A2.4 2.4 0 1 0 19 7.6 M12 16.6 A2.4 2.4 0 1 0 12 21.4 M6.9 11 L10.8 15.8 M17.1 11 L13.2 15.8",
            TitleKey = "Ex_Card4_T", DescKey = "Ex_Card4_D"
        }
    };

    public static void Show(MainWindow owner)
    {
        try
        {
            Build(owner).ShowDialog();
        }
        catch (Exception ex)
        {
            Log.Write("[WARN] No se pudo abrir Extensiones: " + ex.Message);
        }
    }

    internal static Window Build(MainWindow owner)
    {
        var palette = Palettes.Current() ?? throw new InvalidOperationException("Sin paleta activa");

        var values = new Dictionary<string, string>
        {
            ["exTitle"] = Loc.Get("Ex_Title"),
            ["exSub"] = Loc.Get("Ex_Sub"),
            ["exSoon"] = Loc.Get("Ex_Soon"),
            ["exWhat"] = Loc.Get("Ex_What"),
            ["exClose"] = Loc.Get("Ex_Close")
        };

        var window = ViewLoader.Load("Extensions", values);
        ViewLoader.Prepare(window, palette, "EX", owner);
        try { if (Logos.Main is not null) window.Icon = Logos.Main; } catch { }

        new Controller(window, palette, owner).Wire();
        return window;
    }

    private sealed class Controller
    {
        private readonly Window _window;
        private readonly MainWindow _owner;
        private readonly Brush _accent;
        private readonly Brush _main;
        private readonly Brush _muted;
        private readonly Brush _border;
        private readonly Brush _card;
        private readonly Brush _input;

        public Controller(Window window, Palette palette, MainWindow owner)
        {
            _window = window;
            _owner = owner;
            _accent = Palettes.ToBrush(palette["Accent"]) ?? Brushes.DodgerBlue;
            _main = Palettes.ToBrush(palette["MainText"]) ?? Brushes.White;
            _muted = Palettes.ToBrush(palette["MutedText"]) ?? Brushes.Gray;
            _border = Palettes.ToBrush(palette["Border"]) ?? Brushes.DimGray;
            _card = Palettes.ToBrush(palette["CardBg"]) ?? Brushes.Transparent;
            _input = Palettes.ToBrush(palette["InputBg"]) ?? Brushes.Black;
        }

        public void Wire()
        {
            var closeX = ViewLoader.Find<Button>(_window, "btnExClose");
            if (closeX is not null) closeX.Click += (_, _) => Close();
            var close = ViewLoader.Find<Button>(_window, "btnExBack");
            if (close is not null) close.Click += (_, _) => Close();

            _window.MouseLeftButtonDown += (_, e) =>
            {
                try
                {
                    if (e.OriginalSource is Button or TextBox) return;
                    if (e.ButtonState == MouseButtonState.Pressed && e.LeftButton == MouseButtonState.Pressed)
                        _window.DragMove();
                }
                catch { }
            };

            if (ViewLoader.Find<TextBlock>(_window, "lblExIntro") is TextBlock intro)
                intro.Text = Loc.Get("Ex_Intro");
            if (ViewLoader.Find<TextBlock>(_window, "lblExNote") is TextBlock note)
                note.Text = Loc.Get("Ex_Note");

            BuildCards();
            ViewLoader.SubBounds(_window, 980, 690, 1020, 760);
        }

        private void Close()
        {
            try { _window.Close(); } catch { }
        }

        private void BuildCards()
        {
            var grid = ViewLoader.Find<Grid>(_window, "gridExCards");
            if (grid is null) return;

            // Lista detallada estilo explorador: cabeceras + filas de altura fija,
            // alternando fondo, hover y click para lanzar (flujo COD).
            grid.Children.Clear();
            grid.ColumnDefinitions.Clear();
            grid.RowDefinitions.Clear();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });                      // icono
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // nombre
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });                      // version
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) }); // permisos/desc
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });                      // estado

            TextBlock ColHeader(string key, int col)
            {
                var tb = new TextBlock
                {
                    Text = Loc.Get(key), FontSize = 10, FontWeight = FontWeights.Bold,
                    Foreground = _muted, VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 18, 0)
                };
                Grid.SetColumn(tb, col);
                Grid.SetRow(tb, 0);
                grid.Children.Add(tb);
                return tb;
            }

            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(30) });
            ColHeader("Ex_Col_Name", 1);
            ColHeader("Ex_Col_Version", 2);
            ColHeader("Ex_Col_Perms", 3);
            ColHeader("Ex_Col_State2", 4);
            var sep = new Separator { Background = _border, Margin = new Thickness(0, 0, 0, 2) };
            Grid.SetColumnSpan(sep, 5);
            Grid.SetRow(sep, 0);
            grid.Children.Add(sep);

            int rowIndex = 1;
            var installed = OmegaHQ.LoadedExtensions;
            foreach (var ext in installed)
            {
                grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(58) });
                var extRow = BuildExtRow(ext, rowIndex);
                Grid.SetRow(extRow, rowIndex);
                Grid.SetColumnSpan(extRow, 5);
                grid.Children.Add(extRow);
                rowIndex++;
            }

            // Extensiones futuras (en diseño) como filas apagadas al final.
            int placeholderIndex = 0;
            for (int i = installed.Count; i < Cards.Length; i++)
            {
                grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(58) });
                var planned = BuildPlannedRow(Cards[placeholderIndex++], rowIndex);
                Grid.SetRow(planned, rowIndex);
                Grid.SetColumnSpan(planned, 5);
                grid.Children.Add(planned);
                rowIndex++;
            }

            // Accion: instalar un .omegaext descargado manualmente desde GitHub.
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var installBtn = new Button
            {
                Content = Loc.Get("Ex_Install_Btn"),
                Padding = new Thickness(14, 7, 14, 7), Margin = new Thickness(0, 10, 0, 0),
                Background = _accent, Foreground = Brushes.White, BorderThickness = new Thickness(0),
                FontWeight = FontWeights.SemiBold, Cursor = Cursors.Hand,
                HorizontalAlignment = HorizontalAlignment.Left
            };
            installBtn.Click += (_, _) => InstallFromFile();
            Grid.SetRow(installBtn, rowIndex);
            grid.Children.Add(installBtn);
        }

        /// <summary>Instala un paquete .omegaext descargado manualmente (verifica firma antes de copiarlo).</summary>
        private void InstallFromFile()
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = Loc.Get("Ex_Install_Title"),
                Filter = "Omega Package (*.omegaext)|*.omegaext|ZIP (*.zip)|*.zip"
            };
            if (dlg.ShowDialog() != true) return;
            try
            {
                var host = new Omega.Extensions.Host.ExtensionHost(OmegaHQ.ExtensionsDir, OmegaHQ.ExtensionsDataDir);
                var loaded = host.Load(dlg.FileName);
                MessageBox.Show(
                    loaded.Manifest.Name + " " + Loc.Get("Ex_Install_Ok"),
                    Loc.Get("Ex_Install_Title"), MessageBoxButton.OK, MessageBoxImage.Information);
                BuildCards();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    Loc.Get("Ex_Install_Fail") + ":\n" + ex.Message,
                    Loc.Get("Ex_Install_Title"), MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>Fila de una extension INSTALADA (estilo explorador: clicable, con acento).</summary>
        private FrameworkElement BuildExtRow(LoadedExtension ext, int row)
        {
            var border = new Border
            {
                Background = row % 2 == 1 ? _card : Brushes.Transparent,
                BorderBrush = _accent, BorderThickness = new Thickness(3, 0, 0, 0),
                CornerRadius = new CornerRadius(6), Cursor = Cursors.Hand,
                Margin = new Thickness(0, 1, 0, 1)
            };
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var tile = new Border
            {
                Width = 38, Height = 38, CornerRadius = new CornerRadius(9),
                Background = _accent, Margin = new Thickness(4, 0, 14, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new Path
                {
                    Data = Geometry.Parse("M3 5 H21 V19 H3 Z M7 9 L10 12 L7 15 M12 15 H17"),
                    Stroke = Brushes.White, StrokeThickness = 1.5,
                    StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                    StrokeLineJoin = PenLineJoin.Round, Fill = Brushes.Transparent,
                    Width = 22, Height = 22, Stretch = Stretch.Uniform
                }
            };
            Grid.SetColumn(tile, 0);
            grid.Children.Add(tile);

            var name = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            name.Children.Add(new TextBlock
            {
                Text = ext.Manifest.Name, FontSize = 12.5, FontWeight = FontWeights.SemiBold,
                Foreground = _main, TextTrimming = TextTrimming.CharacterEllipsis
            });
            name.Children.Add(new TextBlock
            {
                Text = ext.Manifest.Id, FontSize = 10, Foreground = _muted,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            Grid.SetColumn(name, 1);
            grid.Children.Add(name);

            var version = new TextBlock
            {
                Text = "v" + ext.Manifest.Version, FontSize = 11, Foreground = _muted,
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 18, 0)
            };
            Grid.SetColumn(version, 2);
            grid.Children.Add(version);

            var perms = new TextBlock
            {
                Text = string.Join(", ", ext.Manifest.Permissions), FontSize = 10.5,
                Foreground = _muted, VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 18, 0), TextTrimming = TextTrimming.CharacterEllipsis
            };
            Grid.SetColumn(perms, 3);
            grid.Children.Add(perms);

            var pill = new Border
            {
                Background = _accent, CornerRadius = new CornerRadius(8),
                Padding = new Thickness(9, 2, 9, 2),
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0),
                Child = new TextBlock
                {
                    Text = Loc.Get("Ex_Installed_Badge"),
                    FontSize = 8.5, FontWeight = FontWeights.Bold, Foreground = Brushes.White
                }
            };
            Grid.SetColumn(pill, 4);
            grid.Children.Add(pill);

            border.Child = grid;
            var captured = ext;
            // MouseLeftButtonDown + Handled=true: el DragMove de la ventana se traga
            // el MouseUp, asi que el lanzamiento COD debe engancharse aqui.
            border.MouseLeftButtonDown += (_, e) =>
            {
                e.Handled = true;
                try { OmegaHQ.LaunchCodStyle(_owner, captured.Manifest.Id, _window); }
                catch (Exception ex) { Log.Write("[HQ][WARN] " + ex.Message); }
            };
            border.MouseEnter += (_, _) => border.Opacity = 0.85;
            border.MouseLeave += (_, _) => border.Opacity = 1;
            return border;
        }

        /// <summary>Fila apagada de una extension futura (en diseño).</summary>
        private FrameworkElement BuildPlannedRow(Planned item, int row)
        {
            var border = new Border
            {
                Background = row % 2 == 1 ? _card : Brushes.Transparent,
                BorderBrush = _border, BorderThickness = new Thickness(3, 0, 0, 0),
                CornerRadius = new CornerRadius(6), Opacity = 0.55,
                Margin = new Thickness(0, 1, 0, 1)
            };
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var tile = new Border
            {
                Width = 38, Height = 38, CornerRadius = new CornerRadius(9),
                Background = _input, BorderBrush = _border, BorderThickness = new Thickness(1),
                Margin = new Thickness(4, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center,
                Child = new Path
                {
                    Data = Geometry.Parse(item.Icon),
                    Stroke = _accent, StrokeThickness = 1.5,
                    StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                    StrokeLineJoin = PenLineJoin.Round, Fill = Brushes.Transparent,
                    Width = 22, Height = 22, Stretch = Stretch.Uniform
                }
            };
            Grid.SetColumn(tile, 0);
            grid.Children.Add(tile);

            var name = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            name.Children.Add(new TextBlock
            {
                Text = Loc.Get(item.TitleKey), FontSize = 12.5, FontWeight = FontWeights.SemiBold,
                Foreground = _main, TextTrimming = TextTrimming.CharacterEllipsis
            });
            Grid.SetColumn(name, 1);
            grid.Children.Add(name);

            var version = new TextBlock
            {
                Text = "—", FontSize = 11, Foreground = _muted,
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 18, 0)
            };
            Grid.SetColumn(version, 2);
            grid.Children.Add(version);

            var desc = new TextBlock
            {
                Text = Loc.Get(item.DescKey), FontSize = 10.5, Foreground = _muted,
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 18, 0),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            Grid.SetColumn(desc, 3);
            grid.Children.Add(desc);

            var pill = new Border
            {
                Background = _input, BorderBrush = _border, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8), Padding = new Thickness(9, 2, 9, 2),
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0),
                Child = new TextBlock
                {
                    Text = Loc.Get("Ex_Card_State"), FontSize = 8.5, FontWeight = FontWeights.Bold,
                    Foreground = _muted
                }
            };
            Grid.SetColumn(pill, 4);
            grid.Children.Add(pill);

            border.Child = grid;
            return border;
        }
    }
}
