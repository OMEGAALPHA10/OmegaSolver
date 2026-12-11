using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using OmegaSolver.Core;
using OmegaSolver.UI;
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

        new Controller(window, palette).Wire();
        return window;
    }

    private sealed class Controller
    {
        private readonly Window _window;
        private readonly Brush _accent;
        private readonly Brush _main;
        private readonly Brush _muted;
        private readonly Brush _border;
        private readonly Brush _card;
        private readonly Brush _input;

        public Controller(Window window, Palette palette)
        {
            _window = window;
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

            for (int i = 0; i < Cards.Length; i++)
            {
                var card = BuildCard(Cards[i]);
                Grid.SetColumn(card, i % 2 == 0 ? 0 : 2);
                Grid.SetRow(card, i < 2 ? 0 : 2);
                grid.Children.Add(card);
            }
        }

        private FrameworkElement BuildCard(Planned item)
        {
            var border = new Border
            {
                Background = _card, BorderBrush = _border, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10), Padding = new Thickness(14, 12, 14, 12)
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var tile = new Border
            {
                Width = 44, Height = 44, CornerRadius = new CornerRadius(9),
                Background = _input, BorderBrush = _border, BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Top,
                Child = new Path
                {
                    Data = Geometry.Parse(item.Icon),
                    Stroke = _accent, StrokeThickness = 1.5,
                    StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                    StrokeLineJoin = PenLineJoin.Round, Fill = Brushes.Transparent,
                    Width = 26, Height = 26, Stretch = Stretch.Uniform
                }
            };
            Grid.SetRowSpan(tile, 2);
            grid.Children.Add(tile);

            var title = new TextBlock
            {
                Text = Loc.Get(item.TitleKey), FontSize = 13, FontWeight = FontWeights.SemiBold,
                Foreground = _main, VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap
            };
            Grid.SetColumn(title, 1);
            grid.Children.Add(title);

            var pill = new Border
            {
                Background = _input, BorderBrush = _border, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8), Padding = new Thickness(8, 2, 8, 2),
                VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(8, 0, 0, 0),
                Child = new TextBlock
                {
                    Text = Loc.Get("Ex_Card_State"), FontSize = 8.5, FontWeight = FontWeights.Bold,
                    Foreground = _muted
                }
            };
            Grid.SetColumn(pill, 2);
            grid.Children.Add(pill);

            var desc = new TextBlock
            {
                Text = Loc.Get(item.DescKey), FontSize = 11.5, LineHeight = 18,
                Foreground = _muted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 5, 0, 0)
            };
            Grid.SetColumn(desc, 1);
            Grid.SetColumnSpan(desc, 2);
            Grid.SetRow(desc, 1);
            grid.Children.Add(desc);

            border.Child = grid;
            return border;
        }
    }
}