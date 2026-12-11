using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using OmegaSolver.Core;
using OmegaSolver.UI;
using WpfPath = System.Windows.Shapes.Path;

namespace OmegaSolver.Modules.Extensions;

/// <summary>
/// GUI principal PROPIA de OmegaUtility (estilo COD: al lanzar la extension,
/// la ventana del HQ se cierra y esta toma el control; al cerrarla, vuelve).
/// Navegacion por sidebar al estilo WinUtil con identidad propia:
/// Tweaks · Perfiles (presets + sub-perfiles del usuario) · Configuracion · Acerca.
/// </summary>
public static class OmegaUtilityWindow
{
    private static Dictionary<string, string> L(string es, string en, string pt)
    {
        var lang = Loc.Language;
        return new Dictionary<string, string>
        {
            ["ES"] = es, ["EN"] = en, ["PT"] = pt
        }.ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.OrdinalIgnoreCase);
    }

    private static string Tr(Dictionary<string, string> d) =>
        d.TryGetValue(Loc.Language, out var v) ? v : d["ES"];

    // ---------- rutas del sandbox de la extension ----------
    private static string SandboxRoot => Path.Combine(OmegaHQ.ExtensionsDataDir, "omega_utility");
    private static string PerfilesDir => Path.Combine(SandboxRoot, "perfiles");
    private static string ConfigPath => Path.Combine(SandboxRoot, "config.json");
    private static string InstalledFolder => Path.Combine(OmegaHQ.ExtensionsDir, "OmegaUtility");

    // ---------- configuracion propia ----------
    private sealed class UtilSettings
    {
        public bool ConfirmarAplicar { get; set; } = true;
        public bool ExpertoPorDefecto { get; set; } = false;
    }

    private static UtilSettings LoadSettings()
    {
        try
        {
            if (File.Exists(ConfigPath))
                return JsonSerializer.Deserialize<UtilSettings>(File.ReadAllText(ConfigPath)) ?? new UtilSettings();
        }
        catch { }
        return new UtilSettings();
    }

    private static void SaveSettings(UtilSettings s)
    {
        try
        {
            Directory.CreateDirectory(SandboxRoot);
            File.WriteAllText(ConfigPath, JsonSerializer.Serialize(s, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex) { Log.Write("[OmegaUtility][WARN] config: " + ex.Message); }
    }

    private static ImageSource? LoadLogo()
    {
        try
        {
            var p = Path.Combine(InstalledFolder, "assets", "logo.png");
            if (!File.Exists(p)) return null;
            var bi = new BitmapImage();
            bi.BeginInit();
            bi.CacheOption = BitmapCacheOption.OnLoad;
            bi.UriSource = new Uri(p);
            bi.EndInit();
            bi.Freeze();
            return bi;
        }
        catch { return null; }
    }

    // =====================================================================
    public static void LaunchCod(MainWindow owner)
    {
        try
        {
            owner.Hide();
            var window = Build();
            window.Closed += (_, _) =>
            {
                try { owner.Show(); owner.Activate(); } catch { }
            };
            window.Show();
        }
        catch (Exception ex)
        {
            try { owner.Show(); } catch { }
            Log.Write("[OmegaUtility][WARN] no se pudo abrir la GUI: " + ex.Message);
        }
    }

    // ---------- estado compartido entre paginas ----------
    private static readonly Dictionary<string, CheckBox> _toggles = new();
    private static readonly Dictionary<string, Border> _estados = new();
    private static readonly List<(OmegaUtilityEngine.Tweak T, Border Card)> _cards = new();
    private static TextBox _report = new();
    private static string _currentCat = "todos";
    private static int _navIndex; // 0=Tweaks 1=Perfiles 2=Configuracion 3=Acerca

    private static Window Build()
    {
        _toggles.Clear(); _estados.Clear(); _cards.Clear(); _currentCat = "todos";

        var palette = Palettes.Current() ?? throw new InvalidOperationException("Sin paleta activa");
        Brush Accent() => Palettes.ToBrush(palette["Accent"]) ?? Brushes.DodgerBlue;
        Brush Main() => Palettes.ToBrush(palette["MainText"]) ?? Brushes.White;
        Brush Muted() => Palettes.ToBrush(palette["MutedText"]) ?? Brushes.Gray;
        Brush Edge() => Palettes.ToBrush(palette["Border"]) ?? Brushes.DimGray;
        Brush Card() => Palettes.ToBrush(palette["CardBg"]) ?? Brushes.Transparent;
        Brush Input() => Palettes.ToBrush(palette["InputBg"]) ?? Brushes.Black;

        var accent = Accent();
        var accentColor = ((SolidColorBrush)accent).Color;
        var settings = LoadSettings();
        var catalog = OmegaUtilityEngine.LoadCatalog()
            ?? throw new InvalidOperationException("Catalogo de OmegaUtility no disponible (instalacion firmada requerida)");
        var logo = LoadLogo();

        var window = new Window
        {
            Title = "OmegaUtility v0.2.0-beta",
            Width = 1080, Height = 720,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
            Background = Card(),
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.CanResize
        };
        try { if (Logos.Main is not null) window.Icon = Logos.Main; } catch { }

        // Chrome propio: elimina la linea blanca del marco nativo (como MainWindow).
        System.Windows.Shell.WindowChrome.SetWindowChrome(window,
            new System.Windows.Shell.WindowChrome
            {
                CaptionHeight = 0,
                ResizeBorderThickness = new Thickness(6),
                GlassFrameThickness = new Thickness(0),
                CornerRadius = new CornerRadius(0),
                UseAeroCaptionButtons = false
            });

        var root = new Grid();
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(252) });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        // ==================== SIDEBAR ====================
        var sidebar = new Border
        {
            Background = Input(),
            BorderBrush = Edge(),
            BorderThickness = new Thickness(0, 0, 1, 0)
        };
        var sideGrid = new Grid { Margin = new Thickness(14, 16, 14, 14) };
        sideGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // identidad
        sideGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // nav
        sideGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // pie

        // identidad: logo + nombre + cerrar
        var brand = new Grid { Margin = new Thickness(0, 0, 0, 18) };
        brand.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        brand.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        brand.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var logoHolder = new Border
        {
            Width = 54, Height = 54, CornerRadius = new CornerRadius(12),
            Background = new LinearGradientBrush(accentColor, Color.FromArgb(60, accentColor.R, accentColor.G, accentColor.B), 90),
            Margin = new Thickness(0, 0, 10, 0)
        };
        if (logo is not null)
            logoHolder.Child = new Image { Source = logo, Width = 46, Height = 46 };
        else
            logoHolder.Child = new TextBlock
            {
                Text = "\u03A9", FontSize = 30, FontWeight = FontWeights.Bold, Foreground = accent,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            };
        brand.Children.Add(logoHolder);

        var brandStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        brandStack.Children.Add(new TextBlock
        {
            Text = "OMEGAUTILITY", FontSize = 12.5, FontWeight = FontWeights.Bold,
            Foreground = Main(), TextTrimming = TextTrimming.CharacterEllipsis
        });
        brandStack.Children.Add(new TextBlock { Text = "v0.2.0-beta", FontSize = 10.5, Foreground = Muted(), Margin = new Thickness(0, 1, 0, 0) });
        Grid.SetColumn(brandStack, 1);
        brand.Children.Add(brandStack);

        var btnClose = new Border
        {
            Width = 28, Height = 28, CornerRadius = new CornerRadius(14),
            Background = Card(), BorderBrush = Edge(), BorderThickness = new Thickness(1),
            Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Top,
            Child = new TextBlock
            {
                Text = "\u2715", FontSize = 11, Foreground = Main(),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            }
        };
        btnClose.MouseLeftButtonUp += (_, _) => { try { window.Close(); } catch { } };
        Grid.SetColumn(btnClose, 2);
        brand.Children.Add(btnClose);
        Grid.SetRow(brand, 0);
        sideGrid.Children.Add(brand);

        // nav
        var nav = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };
        Grid.SetRow(nav, 1);
        sideGrid.Children.Add(nav);

        var navBorders = new List<Border>();
        string[] NavLabel()
        {
            var l = Tr(L("Tweaks", "Tweaks", "Tweaks"));
            return new[] { l,
                Tr(L("Perfiles", "Profiles", "Perfis")),
                Tr(L("Configuracion", "Settings", "Configuracao")),
                Tr(L("Recuperacion", "Recovery", "Recuperacao")),
                Tr(L("Acerca de", "About", "Sobre")) };
        }
        ;
        string[] navIcons =
        {
            "M4 6 H20 M4 12 H20 M4 18 H20 M9 4 V8 M15 10 V14 M7 16 V20",          // sliders
            "M6 3 H14 L18 7 V21 H6 Z M14 3 V7 H18 M9 11 H15 M9 14 H15 M9 17 H13", // perfiles/documento
            "M12 8 A4 4 0 1 0 12 16 A4 4 0 1 0 12 8 M12 2 V5 M12 19 V22 M2 12 H5 M19 12 H22", // engranaje simple
            "M7 3 H13 V14 H7 Z M10 14 V18 M5 18 H15 M4 21 H16 L15 18 H5 Z",       // USB/recuperacion
            "M12 2 A10 10 0 1 0 12 22 A10 10 0 1 0 12 2 M12 10 V16 M12 7 V8"      // info
        };
        // paginas (creadas antes de la nav para captura segura en ShowPage)
        var pages = new[] { new Grid(), new Grid(), new Grid(), new Grid(), new Grid() };
        var labels = NavLabel();
        for (int i = 0; i < 5; i++)
        {
            int idx = i;
            var item = new Border
            {
                Background = Brushes.Transparent,
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(12, 9, 12, 9),
                Margin = new Thickness(0, 2, 0, 2),
                Cursor = Cursors.Hand
            };
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            var icon = new WpfPath
            {
                Data = Geometry.Parse(navIcons[i]),
                Stroke = Muted(), StrokeThickness = 1.6,
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round, Fill = Brushes.Transparent,
                Width = 17, Height = 17, Stretch = Stretch.Uniform,
                VerticalAlignment = VerticalAlignment.Center
            };
            row.Children.Add(icon);
            row.Children.Add(new TextBlock
            {
                Text = labels[i], FontSize = 12.5, FontWeight = FontWeights.SemiBold,
                Foreground = Muted(), Margin = new Thickness(10, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            });
            item.Child = row;
            item.MouseLeftButtonUp += (_, _) => ShowPage(idx);
            nav.Children.Add(item);
            navBorders.Add(item);
        }

        // pie del sidebar
        var sideFoot = new StackPanel();
        Grid.SetRow(sideFoot, 2);
        sideFoot.Children.Add(new Separator { Background = Edge(), Margin = new Thickness(0, 0, 0, 10) });
        sideFoot.Children.Add(new TextBlock
        {
            Text = Tr(L("App del ecosistema", "Ecosystem app", "App do ecossistema")),
            FontSize = 9.5, Foreground = Muted()
        });
        sideFoot.Children.Add(new TextBlock
        {
            Text = "OmegaSolver v5.1.0", FontSize = 11, FontWeight = FontWeights.Bold,
            Foreground = accent, Margin = new Thickness(0, 1, 0, 0)
        });
        sideGrid.Children.Add(sideFoot);
        sidebar.Child = sideGrid;
        Grid.SetColumn(sidebar, 0);
        root.Children.Add(sidebar);

        // ==================== CONTENIDO (paginas) ====================
        var content = new Grid { Margin = new Thickness(18, 16, 18, 14) };
        Grid.SetColumn(content, 1);
        root.Children.Add(content);
        for (int i = 0; i < 5; i++)
        {
            Grid.SetColumn(pages[i], 0);
            content.Children.Add(pages[i]);
        }

        void ShowPage(int idx)
        {
            _navIndex = idx;
            for (int i = 0; i < 5; i++)
                pages[i].Visibility = i == idx ? Visibility.Visible : Visibility.Collapsed;
            for (int i = 0; i < navBorders.Count; i++)
            {
                bool sel = i == idx;
                navBorders[i].Background = sel ? accent : Brushes.Transparent;
                if (navBorders[i].Child is StackPanel sp)
                {
                    foreach (var child in sp.Children)
                    {
                        if (child is WpfPath p) p.Stroke = sel ? Brushes.White : Muted();
                        if (child is TextBlock tb) tb.Foreground = sel ? Brushes.White : Muted();
                    }
                }
            }
        }

        // ==================== PAGINA 1: TWEAKS ====================
        var tweaksPage = pages[0];
        tweaksPage.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });  // filtros
        tweaksPage.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // lista
        tweaksPage.RowDefinitions.Add(new RowDefinition { Height = new GridLength(150) }); // reporte
        tweaksPage.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });  // acciones

        var filterRow = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        filterRow.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // chips
        filterRow.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // presets + busqueda
        var chipsWrap = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
        Grid.SetRow(chipsWrap, 0);
        filterRow.Children.Add(chipsWrap);

        var bottomRow = new Grid();
        bottomRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bottomRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        bottomRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetRow(bottomRow, 1);
        filterRow.Children.Add(bottomRow);

        var presetPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
        Grid.SetColumn(presetPanel, 0);
        presetPanel.HorizontalAlignment = HorizontalAlignment.Left;
        bottomRow.Children.Add(presetPanel);

        var search = new TextBox
        {
            Width = 180, VerticalAlignment = VerticalAlignment.Center,
            Background = Input(), Foreground = Main(), BorderBrush = Edge(),
            BorderThickness = new Thickness(1), Padding = new Thickness(8, 5, 8, 5), FontSize = 11.5
        };
        Grid.SetColumn(search, 1);
        bottomRow.Children.Add(search);

        var btnRefresh = new Border
        {
            Width = 32, Height = 30, CornerRadius = new CornerRadius(6),
            Background = Input(), BorderBrush = Edge(), BorderThickness = new Thickness(1),
            Cursor = Cursors.Hand, Margin = new Thickness(6, 0, 0, 0),
            Child = new TextBlock
            {
                Text = "\u21BB", FontSize = 15, Foreground = Main(),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            }
        };
        btnRefresh.MouseLeftButtonUp += (_, _) =>
        {
            foreach (var (tweak, _) in _cards) UpdateEstado(_estados[tweak.Id], tweak);
            SetReport(_report, new List<string> { Tr(L("Estados actualizados.", "States refreshed.", "Estados atualizados.")) });
        };
        Grid.SetColumn(btnRefresh, 2);
        bottomRow.Children.Add(btnRefresh);
        Grid.SetRow(filterRow, 0);
        tweaksPage.Children.Add(filterRow);

        void LoadPreset(string presetId)
        {
            try
            {
                var extFolder = Path.Combine(InstalledFolder, "presets", presetId + ".json");
                if (!File.Exists(extFolder)) return;
                var json = File.ReadAllText(extFolder);
                var doc = JsonDocument.Parse(json);
                var ids = new HashSet<string>();
                foreach (var el in doc.RootElement.GetProperty("tweaks").EnumerateArray())
                    ids.Add(el.GetString() ?? "");
                foreach (var kv in _toggles)
                    kv.Value.IsChecked = ids.Contains(kv.Key);
                SetReport(_report, new List<string> { $"Preset '{presetId}' cargado: " + ids.Count + " tweak(s) marcados." });
            }
            catch (Exception ex)
            {
                SetReport(_report, new List<string> { "Error cargando preset: " + ex.Message });
            }
        }

        Button MakeSmall(string label)
        {
            return new Button
            {
                Content = label, Padding = new Thickness(9, 3, 9, 3), Margin = new Thickness(0, 0, 6, 0),
                Background = Input(), Foreground = Main(), BorderBrush = Edge(),
                BorderThickness = new Thickness(1), FontSize = 11, Cursor = Cursors.Hand
            };
        }
        presetPanel.Children.Add(new TextBlock
        {
            Text = Tr(L("Presets:", "Presets:", "Presets:")),
            Foreground = Muted(), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0), FontSize = 11
        });
        foreach (var preset in new[] { "minimal", "standard", "advanced" })
        {
            var id = preset;
            var btn = MakeSmall(char.ToUpperInvariant(preset[0]) + preset[1..]);
            btn.Click += (_, _) => LoadPreset(id);
            presetPanel.Children.Add(btn);
        }

        string CategoryLabel(string cat) => cat switch
        {
            "privacidad" => Tr(L("Privacidad", "Privacy", "Privacidade")),
            "rendimiento" => Tr(L("Rendimiento", "Performance", "Desempenho")),
            "interfaz" => Tr(L("Interfaz", "Interface", "Interface")),
            "red" => Tr(L("Red", "Network", "Rede")),
            "energia" => Tr(L("Energia", "Energy", "Energia")),
            "sistema" => Tr(L("Sistema", "System", "Sistema")),
            _ => cat
        };

        var chipBorders = new Dictionary<string, Border>();
        Border MakeChip(string key, string label)
        {
            var chip = new Border
            {
                Background = Input(), BorderBrush = Edge(), BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14), Padding = new Thickness(12, 4, 12, 4),
                Margin = new Thickness(0, 0, 6, 0), Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { Text = label, FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = Muted() }
            };
            chip.MouseLeftButtonUp += (_, _) =>
            {
                _currentCat = key;
                foreach (var kv in chipBorders)
                {
                    bool sel = kv.Key == key;
                    kv.Value.Background = sel ? accent : Input();
                    ((TextBlock)kv.Value.Child).Foreground = sel ? Brushes.White : Muted();
                }
                ApplyFilter();
            };
            chipBorders[key] = chip;
            return chip;
        }
        chipsWrap.Children.Add(MakeChip("todos", Tr(L("Todos", "All", "Todos"))));
        foreach (var cat in catalog.Tweaks.Select(t => t.Categoria).Where(c => c.Length > 0).Distinct())
            chipsWrap.Children.Add(MakeChip(cat, CategoryLabel(cat)));
        ((TextBlock)chipBorders["todos"].Child).Foreground = Brushes.White;
        chipBorders["todos"].Background = accent;

        void ApplyFilter()
        {
            var text = search.Text.Trim();
            foreach (var (tweak, card) in _cards)
            {
                bool okCat = _currentCat == "todos" || tweak.Categoria == _currentCat;
                bool okText = text.Length == 0
                    || OmegaUtilityEngine.Title(tweak).IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0
                    || OmegaUtilityEngine.Description(tweak).IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0;
                card.Visibility = okCat && okText ? Visibility.Visible : Visibility.Collapsed;
            }
        }
        search.TextChanged += (_, _) => ApplyFilter();

        var listScroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Margin = new Thickness(0, 0, 2, 10)
        };
        var listPanel = new StackPanel();
        listScroll.Content = listPanel;
        Grid.SetRow(listScroll, 1);
        tweaksPage.Children.Add(listScroll);

        Brush RiskColor(string riesgo) => riesgo switch
        {
            "seguro" => Brushes.SeaGreen,
            "moderado" => Brushes.Goldenrod,
            "avanzado" => Brushes.DarkOrange,
            "experimental" => Brushes.IndianRed,
            _ => Muted()
        };

        foreach (var tweak in catalog.Tweaks)
        {
            var row = new Border
            {
                Background = Input(), BorderBrush = Edge(), BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10), Padding = new Thickness(0),
                Margin = new Thickness(0, 0, 0, 8)
            };
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(4) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var riskBar = new Border { Background = RiskColor(tweak.Riesgo) };
            grid.Children.Add(riskBar);

            var inner = new Grid { Margin = new Thickness(12, 9, 12, 9) };
            inner.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            inner.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            inner.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var toggle = new CheckBox
            {
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 12, 0)
            };
            _toggles[tweak.Id] = toggle;
            Grid.SetColumn(toggle, 0);
            inner.Children.Add(toggle);

            var textStack = new StackPanel();
            var cardTitle = new StackPanel { Orientation = Orientation.Horizontal };
            cardTitle.Children.Add(new TextBlock
            {
                Text = OmegaUtilityEngine.Title(tweak),
                FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = Main()
            });
            cardTitle.Children.Add(new Border
            {
                Background = RiskColor(tweak.Riesgo), CornerRadius = new CornerRadius(5),
                Padding = new Thickness(6, 1, 6, 1), Margin = new Thickness(8, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = tweak.Riesgo, FontSize = 9.5, FontWeight = FontWeights.Bold, Foreground = Brushes.White
                }
            });
            if (tweak.RequiereReinicio)
                cardTitle.Children.Add(new TextBlock
                {
                    Text = Tr(L("(requiere reinicio)", "(restart required)", "(requer reinicio)")),
                    FontSize = 9.5, Foreground = Muted(), Margin = new Thickness(8, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center
                });
            textStack.Children.Add(cardTitle);
            textStack.Children.Add(new TextBlock
            {
                Text = OmegaUtilityEngine.Description(tweak),
                FontSize = 11, Foreground = Muted(), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0)
            });

            var expert = new TextBlock
            {
                FontFamily = new FontFamily("Consolas"), FontSize = 10.5,
                Foreground = Accent(), TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 4, 0, 0),
                Visibility = settings.ExpertoPorDefecto ? Visibility.Visible : Visibility.Collapsed,
                Text = string.Join("\n", OmegaUtilityEngine.PlanReport(tweak.Id).Where(l => l.StartsWith("   ")))
            };
            var btnExpert = new TextBlock
            {
                Text = Tr(L("ver payload", "show payload", "ver payload")),
                FontSize = 10, Foreground = Accent(), Cursor = Cursors.Hand,
                Margin = new Thickness(0, 3, 0, 0),
                TextDecorations = System.Windows.TextDecorations.Underline
            };
            btnExpert.MouseLeftButtonUp += (_, _) =>
            {
                expert.Visibility = expert.Visibility == Visibility.Collapsed ? Visibility.Visible : Visibility.Collapsed;
            };
            textStack.Children.Add(btnExpert);
            textStack.Children.Add(expert);
            Grid.SetColumn(textStack, 1);
            inner.Children.Add(textStack);

            var estadoPill = new Border
            {
                Background = Card(), BorderBrush = Edge(), BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9), Padding = new Thickness(9, 2, 9, 2),
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0),
                Child = new TextBlock { FontSize = 9.5, FontWeight = FontWeights.Bold }
            };
            UpdateEstado(estadoPill, tweak);
            _estados[tweak.Id] = estadoPill;
            Grid.SetColumn(estadoPill, 2);
            inner.Children.Add(estadoPill);

            Grid.SetColumn(inner, 1);
            grid.Children.Add(inner);

            row.Child = grid;
            listPanel.Children.Add(row);
            _cards.Add((tweak, row));
        }

        _report = new TextBox
        {
            IsReadOnly = true, FontFamily = new FontFamily("Consolas"), FontSize = 11.5,
            Background = Input(), Foreground = Main(), BorderBrush = Edge(),
            BorderThickness = new Thickness(1), VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            TextWrapping = TextWrapping.Wrap,
            Text = Tr(L("Vista previa y reportes aparecen aqui. Nada se aplica sin tu confirmacion.",
                        "Preview and reports appear here. Nothing applies without your confirmation.",
                        "Previa e relatorios aparecem aqui. Nada aplica sem sua confirmacao."))
        };
        Grid.SetRow(_report, 2);
        tweaksPage.Children.Add(_report);

        var actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
        Button MakeAction(string label)
        {
            return new Button
            {
                Content = label, Padding = new Thickness(16, 7, 16, 7), Margin = new Thickness(0, 0, 10, 0),
                Background = Input(), Foreground = Main(), BorderBrush = Edge(),
                BorderThickness = new Thickness(1), FontWeight = FontWeights.SemiBold, Cursor = Cursors.Hand
            };
        }
        var btnPreview = MakeAction(Tr(L("VISTA PREVIA (diff)", "PREVIEW (diff)", "PREVIA (diff)")));
        var btnApply = MakeAction(Tr(L("APLICAR seleccion", "APPLY selection", "APLICAR selecao")));
        btnApply.Background = Accent();
        btnApply.Foreground = Brushes.White;
        btnApply.BorderBrush = Accent();
        var btnRevert = MakeAction(Tr(L("REVERTIR ultimo", "REVERT last", "REVERTER ultimo")));
        btnRevert.Foreground = Muted();
        actions.Children.Add(btnPreview);
        actions.Children.Add(btnApply);
        actions.Children.Add(btnRevert);
        var counter = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Foreground = Muted(), FontSize = 11.5 };
        void UpdateCounter()
        {
            var n = _toggles.Values.Count(t => t.IsChecked == true);
            counter.Text = Tr(L($"Seleccionados: {n}", $"Selected: {n}", $"Selecionados: {n}"));
        }
        foreach (var t in _toggles.Values)
        {
            t.Checked += (_, _) => UpdateCounter();
            t.Unchecked += (_, _) => UpdateCounter();
        }
        UpdateCounter();
        actions.Children.Add(counter);
        Grid.SetRow(actions, 3);
        tweaksPage.Children.Add(actions);

        btnPreview.Click += (_, _) =>
        {
            var ids = SelectedIds();
            if (ids.Count == 0) { SetReport(_report, new List<string> { Tr(L("No hay tweaks seleccionados.", "No tweaks selected.", "Nenhum tweak selecionado.")) }); return; }
            var lines = new List<string>
            {
                Tr(L($"DIFF — {ids.Count} tweak(s) seleccionados. Valor actual -> valor nuevo:",
                     $"DIFF — {ids.Count} selected tweak(s). Current value -> new value:",
                     $"DIFF — {ids.Count} tweak(s) selecionados. Valor atual -> novo valor:"))
            };
            lines.AddRange(OmegaUtilityEngine.PlanReport(""));
            SetReport(_report, lines);
        };
        btnApply.Click += (_, _) =>
        {
            var ids = SelectedIds();
            if (ids.Count == 0) { SetReport(_report, new List<string> { Tr(L("No hay tweaks seleccionados.", "No tweaks selected.", "Nenhum tweak selecionado.")) }); return; }
            if (settings.ConfirmarAplicar)
            {
                var risks = string.Join(", ", ids.Distinct().Select(id =>
                    catalog.Tweaks.FirstOrDefault(t => t.Id == id)?.Riesgo).Where(r => r is not null).Distinct());
                var confirm = MessageBox.Show(
                    Tr(L($"Se aplicaran {ids.Count} tweak(s) con snapshot previo y verificacion posterior.\nRiesgos involucrados: {risks}\n\nContinuar?",
                         $"{ids.Count} tweak(s) will be applied with prior snapshot and post-check.\nRisk levels: {risks}\n\nContinue?",
                         $"{ids.Count} tweak(s) serao aplicados com snapshot e verificacao.\nRiscos: {risks}\n\nContinuar?")),
                    "OmegaUtility", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                if (confirm != MessageBoxResult.Yes) return;
            }
            SetReport(_report, OmegaUtilityEngine.Apply(ids));
            foreach (var t in catalog.Tweaks)
                if (_estados.TryGetValue(t.Id, out var pill))
                    UpdateEstado(pill, t);
        };
        btnRevert.Click += (_, _) =>
        {
            if (settings.ConfirmarAplicar)
            {
                var confirm = MessageBox.Show(
                    Tr(L("Se restaurara el snapshot mas reciente. Continuar?", "The most recent snapshot will be restored. Continue?", "O snapshot mais recente sera restaurado. Continuar?")),
                    "OmegaUtility", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (confirm != MessageBoxResult.Yes) return;
            }
            SetReport(_report, OmegaUtilityEngine.RevertLast());
        };

        // ==================== PAGINA 2: PERFILES ====================
        var perfPage = pages[1];
        perfPage.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // titulo
        perfPage.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // contenido scroll

        perfPage.Children.Add(new TextBlock
        {
            Text = Tr(L("Perfiles", "Profiles", "Perfis")),
            FontSize = 18, FontWeight = FontWeights.Bold, Foreground = Main(), Margin = new Thickness(0, 0, 0, 12)
        });

        var perfScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var perfPanel = new StackPanel();
        perfScroll.Content = perfPanel;
        Grid.SetRow(perfScroll, 1);
        perfPage.Children.Add(perfScroll);

        perfPanel.Children.Add(new TextBlock
        {
            Text = Tr(L("PRESETS DE FABRICA", "FACTORY PRESETS", "PRESETS DE FABRICA")),
            FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = Muted(), Margin = new Thickness(0, 0, 0, 8)
        });
        var presetRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 16) };
        perfPanel.Children.Add(presetRow);
        var presetDesc = new Dictionary<string, string>
        {
            ["minimal"] = Tr(L("Cambios suaves y visuales. Ideal para empezar.", "Soft visual changes. Great to start.", "Mudancas suaves e visuais.")),
            ["standard"] = Tr(L("Privacidad basica + rendimiento. El equilibrio recomendado.", "Basic privacy + performance. The recommended balance.", "Privacidade basica + desempenho.")),
            ["advanced"] = Tr(L("Todo el arsenal de privacidad y rendimiento (incluye avanzados).", "The full privacy and performance arsenal (includes advanced).", "Todo o arsenal de privacidade e desempenho."))
        };
        foreach (var preset in new[] { "minimal", "standard", "advanced" })
        {
            var id = preset;
            int count = 0;
            try
            {
                var p = Path.Combine(InstalledFolder, "presets", preset + ".json");
                if (File.Exists(p))
                {
                    var doc = JsonDocument.Parse(File.ReadAllText(p));
                    count = doc.RootElement.GetProperty("tweaks").GetArrayLength();
                }
            }
            catch { }
            var card = new Border
            {
                Background = Input(), BorderBrush = Edge(), BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12), Padding = new Thickness(14),
                Width = 230, Margin = new Thickness(0, 0, 12, 0)
            };
            var cardStack = new StackPanel();
            cardStack.Children.Add(new TextBlock
            {
                Text = char.ToUpperInvariant(preset[0]) + preset[1..],
                FontSize = 14, FontWeight = FontWeights.Bold, Foreground = Main()
            });
            cardStack.Children.Add(new TextBlock
            {
                Text = count + " tweaks", FontSize = 10.5, Foreground = Accent(), Margin = new Thickness(0, 2, 0, 4)
            });
            cardStack.Children.Add(new TextBlock
            {
                Text = presetDesc[preset], FontSize = 10.5, Foreground = Muted(),
                TextWrapping = TextWrapping.Wrap, MinHeight = 42
            });
            var loadBtn = new Button
            {
                Content = Tr(L("Cargar", "Load", "Carregar")), Padding = new Thickness(10, 4, 10, 4),
                Background = accent, Foreground = Brushes.White, BorderThickness = new Thickness(0),
                FontWeight = FontWeights.SemiBold, Cursor = Cursors.Hand, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 4, 0, 0)
            };
            loadBtn.Click += (_, _) => { LoadPreset(id); ShowPage(0); };
            cardStack.Children.Add(loadBtn);
            card.Child = cardStack;
            presetRow.Children.Add(card);
        }

        // sub-perfiles personalizados
        perfPanel.Children.Add(new TextBlock
        {
            Text = Tr(L("MIS SUB-PERFILES", "MY SUB-PROFILES", "MEUS SUB-PERFIS")),
            FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = Muted(), Margin = new Thickness(0, 0, 0, 8)
        });
        perfPanel.Children.Add(new TextBlock
        {
            Text = Tr(L("Marca tweaks en la pagina Tweaks y guarda la seleccion como tu propio perfil.",
                        "Mark tweaks on the Tweaks page and save the selection as your own profile.",
                        "Marque tweaks na pagina Tweaks e salve a selecao como seu proprio perfil.")),
            FontSize = 11, Foreground = Muted(), Margin = new Thickness(0, 0, 0, 10), TextWrapping = TextWrapping.Wrap
        });

        var newProfRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
        var profName = new TextBox
        {
            Width = 240, Background = Input(), Foreground = Main(), BorderBrush = Edge(),
            BorderThickness = new Thickness(1), Padding = new Thickness(8, 5, 8, 5), FontSize = 11.5,
            VerticalAlignment = VerticalAlignment.Center
        };
        newProfRow.Children.Add(profName);
        var btnSaveProf = new Button
        {
            Content = Tr(L("Guardar seleccion como perfil", "Save selection as profile", "Salvar selecao como perfil")),
            Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(8, 0, 0, 0),
            Background = accent, Foreground = Brushes.White, BorderThickness = new Thickness(0),
            FontWeight = FontWeights.SemiBold, Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center
        };
        newProfRow.Children.Add(btnSaveProf);
        perfPanel.Children.Add(newProfRow);

        var profList = new StackPanel();
        perfPanel.Children.Add(profList);

        void RefreshProfiles()
        {
            profList.Children.Clear();
            try
            {
                if (!Directory.Exists(PerfilesDir)) return;
                foreach (var file in Directory.GetFiles(PerfilesDir, "*.json").OrderBy(f => f))
                {
                    string nombre = Path.GetFileNameWithoutExtension(file);
                    int n = 0; string creado = "";
                    try
                    {
                        var doc = JsonDocument.Parse(File.ReadAllText(file));
                        n = doc.RootElement.GetProperty("tweaks").GetArrayLength();
                        creado = doc.RootElement.TryGetProperty("creado", out var c) ? c.GetString() ?? "" : "";
                    }
                    catch { }
                    var profRow = new Border
                    {
                        Background = Input(), BorderBrush = Edge(), BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(9), Padding = new Thickness(12, 8, 12, 8),
                        Margin = new Thickness(0, 0, 0, 6)
                    };
                    var prow = new Grid();
                    prow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    prow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    prow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    prow.Children.Add(new TextBlock
                    {
                        Text = nombre + "  —  " + n + " tweaks" + (creado.Length > 0 ? "  ·  " + creado : ""),
                        FontSize = 12, Foreground = Main(), VerticalAlignment = VerticalAlignment.Center
                    });
                    var loadB = MakeSmall(Tr(L("Cargar", "Load", "Carregar")));
                    var captured = nombre;
                    loadB.Click += (_, _) =>
                    {
                        try
                        {
                            var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(PerfilesDir, captured + ".json")));
                            var ids = new HashSet<string>();
                            foreach (var el in doc.RootElement.GetProperty("tweaks").EnumerateArray())
                                ids.Add(el.GetString() ?? "");
                            foreach (var kv in _toggles)
                                kv.Value.IsChecked = ids.Contains(kv.Key);
                            SetReport(_report, $"Perfil '{captured}' cargado: {ids.Count} tweak(s).");
                            ShowPage(0);
                        }
                        catch (Exception ex) { SetReport(_report, "Error: " + ex.Message); }
                    };
                    Grid.SetColumn(loadB, 1);
                    prow.Children.Add(loadB);
                    var delB = MakeSmall(Tr(L("Eliminar", "Delete", "Excluir")));
                    delB.Foreground = Brushes.IndianRed;
                    delB.Click += (_, _) =>
                    {
                        try { File.Delete(Path.Combine(PerfilesDir, captured + ".json")); } catch { }
                        RefreshProfiles();
                    };
                    Grid.SetColumn(delB, 2);
                    prow.Children.Add(delB);
                    profRow.Child = prow;
                    profList.Children.Add(profRow);
                }
            }
            catch (Exception ex) { Log.Write("[OmegaUtility][WARN] perfiles: " + ex.Message); }
        }
        btnSaveProf.Click += (_, _) =>
        {
            var nombre = string.Join("", profName.Text.Trim().Where(ch => char.IsLetterOrDigit(ch) || ch == ' ' || ch == '-' || ch == '_'));
            if (nombre.Length == 0)
            {
                SetReport(_report, Tr(L("Escribe un nombre para el perfil.", "Type a name for the profile.", "Escreva um nome para o perfil.")));
                return;
            }
            var ids = SelectedIds();
            if (ids.Count == 0)
            {
                SetReport(_report, Tr(L("No hay tweaks seleccionados que guardar.", "No selected tweaks to save.", "Nenhum tweak selecionado para salvar.")));
                return;
            }
            try
            {
                Directory.CreateDirectory(PerfilesDir);
                var data = new Dictionary<string, object>
                {
                    ["nombre"] = nombre,
                    ["creado"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
                    ["tweaks"] = ids.OrderBy(i => i).ToList()
                };
                File.WriteAllText(Path.Combine(PerfilesDir, nombre + ".json"),
                    JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true }));
                profName.Text = "";
                RefreshProfiles();
                SetReport(_report, $"Perfil '{nombre}' guardado ({ids.Count} tweaks).");
            }
            catch (Exception ex) { SetReport(_report, "Error: " + ex.Message); }
        };
        RefreshProfiles();

        // ==================== PAGINA 3: CONFIGURACION ====================
        var cfgPage = pages[2];
        cfgPage.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        cfgPage.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        cfgPage.Children.Add(new TextBlock
        {
            Text = Tr(L("Configuracion", "Settings", "Configuracao")),
            FontSize = 18, FontWeight = FontWeights.Bold, Foreground = Main(), Margin = new Thickness(0, 0, 0, 12)
        });
        var cfgScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var cfgPanel = new StackPanel { MaxWidth = 620, HorizontalAlignment = HorizontalAlignment.Left };
        cfgScroll.Content = cfgPanel;
        Grid.SetRow(cfgScroll, 1);
        cfgPage.Children.Add(cfgScroll);

        cfgPanel.Children.Add(new TextBlock
        {
            Text = Tr(L("COMPORTAMIENTO", "BEHAVIOR", "COMPORTAMENTO")),
            FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = Muted(), Margin = new Thickness(0, 0, 0, 8)
        });
        var chkConfirm = new CheckBox
        {
            Content = Tr(L("Confirmar antes de aplicar o revertir", "Confirm before applying or reverting", "Confirmar antes de aplicar ou reverter")),
            Foreground = Main(), FontSize = 12.5, IsChecked = settings.ConfirmarAplicar, Margin = new Thickness(0, 0, 0, 10)
        };
        chkConfirm.Checked += (_, _) => { settings.ConfirmarAplicar = true; SaveSettings(settings); };
        chkConfirm.Unchecked += (_, _) => { settings.ConfirmarAplicar = false; SaveSettings(settings); };
        cfgPanel.Children.Add(chkConfirm);

        var chkExpert = new CheckBox
        {
            Content = Tr(L("Mostrar la vista experta (payload) desplegada por defecto", "Show expert view (payload) expanded by default", "Mostrar vista especializada (payload) aberta por padrao")),
            Foreground = Main(), FontSize = 12.5, IsChecked = settings.ExpertoPorDefecto, Margin = new Thickness(0, 0, 0, 16)
        };
        chkExpert.Checked += (_, _) => { settings.ExpertoPorDefecto = true; SaveSettings(settings); };
        chkExpert.Unchecked += (_, _) => { settings.ExpertoPorDefecto = false; SaveSettings(settings); };
        cfgPanel.Children.Add(chkExpert);

        cfgPanel.Children.Add(new TextBlock
        {
            Text = Tr(L("IDIOMA", "LANGUAGE", "IDIOMA")),
            FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = Muted(), Margin = new Thickness(0, 4, 0, 8)
        });
        cfgPanel.Children.Add(new TextBlock
        {
            Text = Tr(L("El idioma es global: afecta a OmegaSolver y a todas sus extensiones.",
                        "Language is global: it affects OmegaSolver and all its extensions.",
                        "O idioma e global: afeta o OmegaSolver e todas as suas extensoes.")),
            FontSize = 10.5, Foreground = Muted(), Margin = new Thickness(0, 0, 0, 8), TextWrapping = TextWrapping.Wrap
        });
        var langRow = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var lang in new[] { "ES", "EN", "PT" })
        {
            var l = lang;
            var b = MakeSmall(l switch { "ES" => "Español", "EN" => "English", _ => "Português" });
            if (Loc.Language.Equals(l, StringComparison.OrdinalIgnoreCase)) { b.Background = accent; b.Foreground = Brushes.White; }
            b.Click += (_, _) =>
            {
                Loc.SetLanguage(l);
                SetReport(_report, Tr(L($"Idioma cambiado a {l}. Se aplica al reabrir ventanas.",
                                        $"Language changed to {l}. Applies when reopening windows.",
                                        $"Idioma alterado para {l}. Aplica ao reabrir janelas.")));
            };
            langRow.Children.Add(b);
        }
        cfgPanel.Children.Add(langRow);

        cfgPanel.Children.Add(new TextBlock
        {
            Text = Tr(L("DATOS", "DATA", "DADOS")),
            FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = Muted(), Margin = new Thickness(0, 18, 0, 8)
        });
        var btnOpenData = MakeSmall(Tr(L("Abrir carpeta de datos (sandbox)", "Open data folder (sandbox)", "Abrir pasta de dados (sandbox)")));
        btnOpenData.Click += (_, _) =>
        {
            try { System.Diagnostics.Process.Start("explorer.exe", SandboxRoot); } catch { }
        };
        cfgPanel.Children.Add(btnOpenData);

        // ==================== PAGINA 4: RECUPERACION ====================
        var recPage = pages[3];
        recPage.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        recPage.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        recPage.Children.Add(new TextBlock
        {
            Text = Tr(L("Recuperacion", "Recovery", "Recuperacao")),
            FontSize = 18, FontWeight = FontWeights.Bold, Foreground = Main(), Margin = new Thickness(0, 0, 0, 12)
        });
        var recScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var recPanel = new StackPanel { MaxWidth = 680, HorizontalAlignment = HorizontalAlignment.Left };
        recScroll.Content = recPanel;
        Grid.SetRow(recScroll, 1);
        recPage.Children.Add(recScroll);

        // ---- terminal ----
        recPanel.Children.Add(new TextBlock
        {
            Text = Tr(L("TERMINAL", "TERMINAL", "TERMINAL")),
            FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = Muted(), Margin = new Thickness(0, 0, 0, 8)
        });
        recPanel.Children.Add(new TextBlock
        {
            Text = Tr(L("Abre una consola de comandos con permisos de administrador, sin buscar 'cmd' ni usar Fn+Shift+F10.",
                        "Opens an elevated command console, no need to search 'cmd' or use Fn+Shift+F10.",
                        "Abre um console de comandos com permissoes de administrador, sem buscar 'cmd' ou usar Fn+Shift+F10.")),
            FontSize = 11.5, Foreground = Muted(), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8)
        });
        var btnTerminal = MakeSmall(Tr(L("Abrir terminal (admin)", "Open terminal (admin)", "Abrir terminal (admin)")));
        btnTerminal.Click += (_, _) =>
        {
            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo("cmd.exe")
                {
                    WorkingDirectory = SandboxRoot,
                    UseShellExecute = true,
                    Verb = "runas"
                };
                System.Diagnostics.Process.Start(psi);
                SetReport(_report, Tr(L("Terminal abierta con permisos de administrador.", "Terminal opened with administrator rights.", "Terminal aberta com permissoes de administrador.")));
            }
            catch (Exception ex) { SetReport(_report, "Error: " + ex.Message); }
        };
        recPanel.Children.Add(btnTerminal);

        // ---- logs ----
        recPanel.Children.Add(new TextBlock
        {
            Text = Tr(L("REGISTROS DE OMEGASOLVER", "OMEGASOLVER LOGS", "REGISTROS DE OMEGASOLVER")),
            FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = Muted(), Margin = new Thickness(0, 18, 0, 8)
        });
        recPanel.Children.Add(new TextBlock
        {
            Text = Tr(L("Consulta el log de auditoria y diagnostico del HQ sin abrir carpetas a mano.",
                        "Check the HQ audit and diagnostic log without opening folders by hand.",
                        "Consulte o log de auditoria e diagnostico do HQ sem abrir pastas a mao.")),
            FontSize = 11.5, Foreground = Muted(), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8)
        });
        var logsRow = new StackPanel { Orientation = Orientation.Horizontal };
        var logCombo = new ComboBox
        {
            Width = 240, Background = Input(), Foreground = Main(), FontSize = 11,
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0)
        };
        logsRow.Children.Add(logCombo);
        var btnLogView = MakeSmall(Tr(L("Ver", "View", "Ver")));
        var btnLogFolder = MakeSmall(Tr(L("Abrir carpeta", "Open folder", "Abrir pasta")));
        logsRow.Children.Add(btnLogView);
        logsRow.Children.Add(btnLogFolder);
        recPanel.Children.Add(logsRow);

        try
        {
            var logsDir = AppPaths.LogsDir;
            if (Directory.Exists(logsDir))
                foreach (var f in Directory.GetFiles(logsDir).OrderByDescending(f => File.GetLastWriteTime(f)).Take(15))
                    logCombo.Items.Add(Path.GetFileName(f));
            if (logCombo.Items.Count == 0) logCombo.Items.Add("(sin logs)");
            logCombo.SelectedIndex = 0;
        }
        catch { }
        btnLogView.Click += (_, _) =>
        {
            try
            {
                var name = logCombo.SelectedItem as string ?? "";
                var p = Path.Combine(AppPaths.LogsDir, name);
                if (!File.Exists(p)) { SetReport(_report, "Log no encontrado: " + name); return; }
                var lines = File.ReadAllLines(p);
                var tail = lines.Length > 120 ? lines[^120..] : lines;
                SetReport(_report, tail.ToList());
            }
            catch (Exception ex) { SetReport(_report, "Error: " + ex.Message); }
        };
        btnLogFolder.Click += (_, _) =>
        {
            try { System.Diagnostics.Process.Start("explorer.exe", AppPaths.LogsDir); } catch { }
        };

        // ---- explorador de archivos ----
        recPanel.Children.Add(new TextBlock
        {
            Text = Tr(L("EXPLORADOR DE ARCHIVOS", "FILE EXPLORER", "EXPLORADOR DE ARQUIVOS")),
            FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = Muted(), Margin = new Thickness(0, 18, 0, 8)
        });
        var explRow = new Grid { Margin = new Thickness(0, 0, 0, 6) };
        explRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        explRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        explRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var explPath = new TextBox
        {
            Background = Input(), Foreground = Main(), BorderBrush = Edge(),
            BorderThickness = new Thickness(1), Padding = new Thickness(6, 4, 6, 4), FontSize = 11,
            Text = @"C:\", VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(explPath, 0);
        explRow.Children.Add(explPath);
        var btnExplGo = MakeSmall(Tr(L("Ir", "Go", "Ir")));
        Grid.SetColumn(btnExplGo, 1);
        explRow.Children.Add(btnExplGo);
        var btnExplOpen = MakeSmall(Tr(L("Abrir", "Open", "Abrir")));
        Grid.SetColumn(btnExplOpen, 2);
        explRow.Children.Add(btnExplOpen);
        recPanel.Children.Add(explRow);

        var explList = new ListBox
        {
            Height = 150, Background = Input(), Foreground = Main(), FontSize = 11,
            BorderBrush = Edge(), BorderThickness = new Thickness(1)
        };
        recPanel.Children.Add(explList);

        void RefreshExpl()
        {
            try
            {
                explList.Items.Clear();
                var dir = explPath.Text.Trim();
                if (dir.Length == 0) dir = @"C:\";
                var full = Path.GetFullPath(dir);
                if (Path.GetDirectoryName(full) is string parent && parent != full)
                    explList.Items.Add("[..]");
                foreach (var d in Directory.GetDirectories(full).OrderBy(d => d, StringComparer.OrdinalIgnoreCase))
                {
                    try { explList.Items.Add("[DIR]  " + Path.GetFileName(d)); } catch { }
                }
                foreach (var f in Directory.GetFiles(full).OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
                {
                    try { explList.Items.Add("       " + Path.GetFileName(f)); } catch { }
                }
                explPath.Text = full;
            }
            catch (Exception ex)
            {
                SetReport(_report, "Explorador: " + ex.Message);
            }
        }
        btnExplGo.Click += (_, _) => RefreshExpl();
        explPath.KeyDown += (_, e) => { if (e.Key == Key.Enter) RefreshExpl(); };
        btnExplOpen.Click += (_, _) =>
        {
            try
            {
                var sel = explList.SelectedItem as string ?? "";
                if (sel.Length == 0) return;
                var dir = Path.GetFullPath(explPath.Text.Trim());
                string target;
                if (sel.StartsWith("[..]")) target = Path.GetDirectoryName(dir) ?? dir;
                else if (sel.StartsWith("[DIR]")) target = Path.Combine(dir, sel[5..].TrimStart());
                else target = Path.Combine(dir, sel.TrimStart());
                if (sel.StartsWith("[..]") || sel.StartsWith("[DIR]"))
                {
                    explPath.Text = target;
                    RefreshExpl();
                }
                else
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(target) { UseShellExecute = true });
                }
            }
            catch (Exception ex) { SetReport(_report, "Explorador: " + ex.Message); }
        };
        explList.MouseDoubleClick += (_, _) => btnExplOpen.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        RefreshExpl();

        // ---- USB de recuperacion (PE) ----
        recPanel.Children.Add(new TextBlock
        {
            Text = Tr(L("USB DE RECUPERACION (OMEGAUTILITY PE)", "RECOVERY USB (OMEGAUTILITY PE)", "USB DE RECUPERACAO (OMEGAUTILITY PE)")),
            FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = Muted(), Margin = new Thickness(0, 22, 0, 8)
        });
        recPanel.Children.Add(new TextBlock
        {
            Text = Tr(L("Genera en tu PC un ISO booteable de OmegaUtility (WinPE, tipo Hiren's): arranca sin sistema operativo, funciona con BIOS/MBR y UEFI/GPT (Rufus o Ventoy) y aplica/revierte los tweaks sobre el registro de un Windows que no arranca. El constructor descarga el ADK oficial de Microsoft y crea todo localmente: la ISO nunca se distribuye, se genera en cada PC (compatible con open source).",
                        "Generates a bootable OmegaUtility ISO on your PC (WinPE, Hiren's-style): boots without an OS, works with BIOS/MBR and UEFI/GPT (Rufus or Ventoy) and applies/reverts tweaks on the registry of a Windows that won't boot. The builder downloads Microsoft's official ADK and builds everything locally: the ISO is never distributed, each PC generates its own (open-source friendly).",
                        "Gera no seu PC um ISO bootavel do OmegaUtility (WinPE, estilo Hiren's): inicia sem sistema operacional, funciona com BIOS/MBR e UEFI/GPT (Rufus ou Ventoy) e aplica/reverte os tweaks no registro de um Windows que nao inicia. O construtor baixa o ADK oficial da Microsoft e cria tudo localmente: o ISO nunca e distribuido, cada PC gera o seu (compativel com open source).")),
            FontSize = 11.5, Foreground = Muted(), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10), LineHeight = 18
        });
        var peRow = new StackPanel { Orientation = Orientation.Horizontal };
        var btnPeBuild = new Button
        {
            Content = Tr(L("\u26A1 Crear USB de recuperacion (PE)", "\u26A1 Create recovery USB (PE)", "\u26A1 Criar USB de recuperacao (PE)")),
            Padding = new Thickness(14, 7, 14, 7), Margin = new Thickness(0, 0, 8, 0),
            Background = accent, Foreground = Brushes.White, BorderThickness = new Thickness(0),
            FontSize = 12, FontWeight = FontWeights.SemiBold, Cursor = Cursors.Hand
        };
        peRow.Children.Add(btnPeBuild);
        var btnPeScript = MakeSmall(Tr(L("Abrir carpeta del builder", "Open builder folder", "Abrir pasta do builder")));
        peRow.Children.Add(btnPeScript);
        recPanel.Children.Add(peRow);

        btnPeBuild.Click += (_, _) =>
        {
            try
            {
                var script = FindPeBuilder();
                if (script is null)
                {
                    SetReport(_report, Tr(L("No encontre 'pe-builder\\Build-OmegaPE.ps1' junto a OmegaSolver. Abre la carpeta del builder y revisa la instalacion.",
                                            "Could not find 'pe-builder\\Build-OmegaPE.ps1' next to OmegaSolver. Open the builder folder and check the installation.",
                                            "Nao encontrei 'pe-builder\\Build-OmegaPE.ps1' ao lado do OmegaSolver. Abra a pasta do builder e verifique a instalacao.")));
                    return;
                }
                var psi = new System.Diagnostics.ProcessStartInfo("powershell.exe")
                {
                    Arguments = "-NoProfile -ExecutionPolicy Bypass -File \"" + script + "\"",
                    UseShellExecute = true,
                    Verb = "runas"
                };
                System.Diagnostics.Process.Start(psi);
                SetReport(_report, Tr(L("Builder lanzado en una ventana aparte: sigue su salida alli. La ISO aparecera en el disco de trabajo al terminar.",
                                        "Builder launched in its own window: follow its output there. The ISO will appear on the work drive when done.",
                                        "Builder lancado em uma janela separada: acompanhe a saida ali. O ISO aparecera no disco de trabalho ao final.")));
            }
            catch (Exception ex) { SetReport(_report, "Error: " + ex.Message); }
        };
        btnPeScript.Click += (_, _) =>
        {
            try
            {
                var dir = Path.GetDirectoryName(FindPeBuilder() ?? "");
                if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                    System.Diagnostics.Process.Start("explorer.exe", dir);
                else
                    SetReport(_report, Tr(L("Carpeta del builder no encontrada.", "Builder folder not found.", "Pasta do builder nao encontrada.")));
            }
            catch { }
        };

        // ==================== PAGINA 5: ACERCA ====================
        var aboutPage = pages[4];
        aboutPage.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        aboutPage.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        aboutPage.Children.Add(new TextBlock
        {
            Text = Tr(L("Acerca de", "About", "Sobre")),
            FontSize = 18, FontWeight = FontWeights.Bold, Foreground = Main(), Margin = new Thickness(0, 0, 0, 12)
        });
        var aboutPanel = new StackPanel { MaxWidth = 620, HorizontalAlignment = HorizontalAlignment.Left };
        Grid.SetRow(aboutPanel, 1);
        aboutPage.Children.Add(aboutPanel);

        var aboutHead = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 14) };
        if (logo is not null)
            aboutHead.Children.Add(new Image { Source = logo, Width = 84, Height = 84, Margin = new Thickness(0, 0, 18, 0) });
        var aboutTitles = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        aboutTitles.Children.Add(new TextBlock { Text = "OmegaUtility", FontSize = 24, FontWeight = FontWeights.Bold, Foreground = Main() });
        aboutTitles.Children.Add(new TextBlock
        {
            Text = "v0.2.0-beta  ·  " + Tr(L("catalogo", "catalog", "catalogo")) + " v" + catalog.CatalogVersion + "  ·  " + catalog.Tweaks.Count + " tweaks",
            FontSize = 11.5, Foreground = Accent(), Margin = new Thickness(0, 3, 0, 0)
        });
        aboutHead.Children.Add(aboutTitles);
        aboutPanel.Children.Add(aboutHead);

        aboutPanel.Children.Add(new TextBlock
        {
            Text = Tr(L("OmegaUtility es la primera app del ecosistema OmegaSolver. Aplica y revierte optimizaciones de Windows como DATOS firmados: cada tweak lleva snapshot automatico, verificacion posterior y reversion a un clic. Se distribuye como paquete .omegaext firmado (descargable desde GitHub) y se lanza al estilo COD: reemplaza la ventana del HQ y al cerrarla, OmegaSolver vuelve.",
                        "OmegaUtility is the first OmegaSolver ecosystem app. It applies and reverts Windows optimizations as SIGNED DATA: every tweak carries an automatic snapshot, post-check and one-click revert. It ships as a signed .omegaext package (downloadable from GitHub) and launches COD-style: it replaces the HQ window and when closed, OmegaSolver returns.",
                        "OmegaUtility e o primeiro app do ecossistema OmegaSolver. Aplica e reverte otimizacoes do Windows como DADOS assinados: cada tweak tem snapshot automatico, verificacao e reversao de um clique. Distribuida como pacote .omegaext assinado (download pelo GitHub) e lancada ao estilo COD.")),
            FontSize = 12, Foreground = Muted(), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 14), LineHeight = 19
        });

        aboutPanel.Children.Add(new TextBlock
        {
            Text = Tr(L("NIVELES DE RIESGO", "RISK LEVELS", "NIVEIS DE RISCO")),
            FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = Muted(), Margin = new Thickness(0, 0, 0, 8)
        });
        string[] riskLegend =
        {
            "seguro", "moderado", "avanzado", "experimental"
        };
        foreach (var r in riskLegend)
        {
            var legendRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 5) };
            legendRow.Children.Add(new Border
            {
                Width = 12, Height = 12, CornerRadius = new CornerRadius(3),
                Background = RiskColor(r), Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center
            });
            legendRow.Children.Add(new TextBlock
            {
                Text = r switch
                {
                    "seguro" => Tr(L("Seguro — reversible, sin efectos secundarios conocidos.", "Safe — reversible, no known side effects.", "Seguro — reversivel, sem efeitos colaterais conhecidos.")),
                    "moderado" => Tr(L("Moderado — cambia comportamiento del sistema; siempre reversible.", "Moderate — changes system behavior; always reversible.", "Moderado — muda o comportamento do sistema; sempre reversivel.")),
                    "avanzado" => Tr(L("Avanzado — para usuarios experimentados (bloqueado en perfil Empresa).", "Advanced — for experienced users (blocked on Enterprise profiles).", "Avancado — para usuarios experientes (bloqueado em perfil Empresa).")),
                    _ => Tr(L("Experimental — funcion en prueba; puede no tener efecto en tu version.", "Experimental — feature in testing; may have no effect on your version.", "Experimental — recurso em teste; pode nao ter efeito na sua versao."))
                },
                FontSize = 11.5, Foreground = Muted(), TextWrapping = TextWrapping.Wrap
            });
            aboutPanel.Children.Add(legendRow);
        }

        var permsText = Tr(L("Permisos solicitados: ", "Requested permissions: ", "Permissoes solicitadas: "));
        try
        {
            var manifestPath = Path.Combine(InstalledFolder, "extension.json");
            if (File.Exists(manifestPath))
            {
                var m = JsonDocument.Parse(File.ReadAllText(manifestPath));
                if (m.RootElement.TryGetProperty("permissions", out var perms))
                    permsText += string.Join(", ", perms.EnumerateArray().Select(p => p.GetString()));
            }
        }
        catch { }
        aboutPanel.Children.Add(new TextBlock
        {
            Text = permsText, FontSize = 10.5, Foreground = Muted(),
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 14, 0, 0)
        });

        // ==================== arranque ====================
        ShowPage(0);

        window.Content = root;
        window.MouseLeftButtonDown += (_, e) =>
        {
            try
            {
                if (e.OriginalSource is Button or CheckBox or TextBox) return;
                if (e.OriginalSource is TextBlock tb && tb.Cursor == Cursors.Hand) return;
                if (e.OriginalSource is Border b && b.Cursor == Cursors.Hand) return;
                if (e.ButtonState == MouseButtonState.Pressed && e.LeftButton == MouseButtonState.Pressed)
                    window.DragMove();
            }
            catch { }
        };
        ViewLoader.SubBounds(window, 1080, 720, 1140, 780);
        return window;
    }

    private static HashSet<string> SelectedIds() =>
        _toggles.Where(kv => kv.Value.IsChecked == true).Select(kv => kv.Key).ToHashSet();

    /// <summary>Localiza pe-builder\Build-OmegaPE.ps1: junto al exe hacia arriba, o en la raiz conocida del proyecto.</summary>
    private static string? FindPeBuilder()
    {
        var dir = AppContext.BaseDirectory;
        for (int i = 0; i < 6; i++)
        {
            var cand = Path.Combine(dir, "pe-builder", "Build-OmegaPE.ps1");
            if (File.Exists(cand)) return cand;
            var parent = Directory.GetParent(dir);
            if (parent is null) break;
            dir = parent.FullName;
        }
        try
        {
            var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            var cand2 = Path.Combine(desktop, "proyecto", "OmegaSolverV5-HQ", "pe-builder", "Build-OmegaPE.ps1");
            if (File.Exists(cand2)) return cand2;
        }
        catch { }
        return null;
    }

    private static void UpdateEstado(Border estadoPill, OmegaUtilityEngine.Tweak tweak)
    {
        bool applied = OmegaUtilityEngine.IsApplied(tweak);
        if (estadoPill.Child is not TextBlock label) return;
        label.Text = applied ? "APLICADO" : "DEFAULT";
        estadoPill.BorderBrush = applied ? Brushes.SeaGreen : Brushes.DimGray;
        estadoPill.Background = applied
            ? new SolidColorBrush(Color.FromArgb(36, 0x2E, 0x8B, 0x57))
            : Brushes.Transparent;
        label.Foreground = applied ? Brushes.SeaGreen : Brushes.Gray;
    }

    private static void SetReport(TextBox report, string text) => report.Text = text;
    private static void SetReport(TextBox report, List<string> lines) =>
        report.Text = string.Join(Environment.NewLine, lines);
}
