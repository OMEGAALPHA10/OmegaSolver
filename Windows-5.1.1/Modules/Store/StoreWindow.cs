using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using OmegaSolver.Core;
using OmegaSolver.UI;

namespace OmegaSolver.Modules.Store;

/// <summary>Show-OmegaAppStoreWindow: catalogo curado + Winget Live sobre la vista Store.xaml.</summary>
public static class StoreWindow
{
    private sealed class StoreApp
    {
        public string Name { get; set; } = "";
        public string Id { get; set; } = "";
        public string Version { get; set; } = "";
        public string Source { get; set; } = "";
        public string Icon { get; set; } = "";
        public string Publisher { get; set; } = "";
        public string Category { get; set; } = "";
        public string Rating { get; set; } = "";
        public string Size { get; set; } = "";
        public string Domain { get; set; } = "";
        public string OpenCmd { get; set; } = "";
        public string Desc_ES { get; set; } = "";
        public string Desc_EN { get; set; } = "";
        public string Desc_PT { get; set; } = "";
    }

    private sealed class Category
    {
        public string Id { get; set; } = "";
        public string Icon { get; set; } = "";
        public string ES { get; set; } = "";
        public string EN { get; set; } = "";
        public string PT { get; set; } = "";
    }

    private sealed class IndexItem
    {
        public string Name { get; set; } = "";
        public string PackageId { get; set; } = "";
        public string Version { get; set; } = "";
    }

    private static readonly Dictionary<string, string> DomainMap = new()
    {
        ["Microsoft"] = "microsoft.com", ["Google"] = "google.com", ["Mozilla"] = "mozilla.org",
        ["Brave"] = "brave.com", ["Valve"] = "steampowered.com", ["Discord"] = "discord.com",
        ["Zoom"] = "zoom.us", ["Slack"] = "slack.com", ["Spotify"] = "spotify.com",
        ["VideoLAN"] = "videolan.org", ["GIMP"] = "gimp.org", ["Inkscape"] = "inkscape.org",
        ["OBSProject"] = "obsproject.com", ["Audacity"] = "audacityteam.org",
        ["HandBrake"] = "handbrake.fr", ["RARLab"] = "rarlab.com", ["7zip"] = "7-zip.org",
        ["Notepad"] = "notepad-plus-plus.org", ["Python"] = "python.org",
        ["Git"] = "git-scm.com", ["OpenJS"] = "nodejs.org", ["Docker"] = "docker.com",
        ["JetBrains"] = "jetbrains.com", ["Adobe"] = "adobe.com", ["Postman"] = "postman.com",
        ["Bitwarden"] = "bitwarden.com", ["EpicGames"] = "epicgames.com",
        ["CPUID"] = "cpuid.com", ["voidtools"] = "voidtools.com", ["ShareX"] = "getsharex.com",
        ["CrystalDewWorld"] = "crystalmark.info", ["KDE"] = "kde.org",
        ["LibreOffice"] = "libreoffice.org", ["TheDocumentFoundation"] = "libreoffice.org",
        ["Transmission"] = "transmissionbt.com", ["qBittorrent"] = "qbittorrent.org",
        ["Krita"] = "krita.org", ["Blender"] = "blender.org", ["TeamViewer"] = "teamviewer.com",
        ["AnyDesk"] = "anydesk.com", ["Nvidia"] = "nvidia.com", ["Intel"] = "intel.com",
        ["AMD"] = "amd.com", ["Realtek"] = "realtek.com", ["HWiNFO"] = "hwinfo.com",
        ["Wireguard"] = "wireguard.com", ["OpenVPN"] = "openvpn.net", ["Proton"] = "proton.me",
        ["TorProject"] = "torproject.org", ["Thunderbird"] = "thunderbird.net",
        ["WinSCP"] = "winscp.net", ["PuTTY"] = "putty.org", ["FileZilla"] = "filezilla-project.org",
        ["Rustlang"] = "rust-lang.org", ["GoLang"] = "go.dev", ["Oracle"] = "oracle.com",
        ["Apache"] = "apache.org", ["Nginx"] = "nginx.org", ["MySQL"] = "mysql.com",
        ["PostgreSQL"] = "postgresql.org", ["MongoDB"] = "mongodb.com", ["Redis"] = "redis.io",
        ["Elastic"] = "elastic.co", ["Grafana"] = "grafana.com", ["Arduino"] = "arduino.cc",
        ["Espressif"] = "espressif.com", ["Calibre"] = "calibre-ebook.com",
        ["Signal"] = "signal.org", ["Telegram"] = "telegram.org", ["WhatsApp"] = "whatsapp.com",
        ["Foxit"] = "foxit.com", ["Nitro"] = "gonitro.com", ["PeaZip"] = "peazip.github.io",
        ["SumatraPDF"] = "sumatrapdfreader.org", ["IrfanSkiljan"] = "irfanview.com",
        ["Joplin"] = "joplinapp.org", ["Obsidian"] = "obsidian.md", ["Syncthing"] = "syncthing.net",
        ["Rclone"] = "rclone.org", ["VeraCrypt"] = "veracrypt.fr", ["BleachBit"] = "bleachbit.org",
        ["Ccleaner"] = "ccleaner.com", ["Piriform"] = "ccleaner.com",
        ["RevoUninstaller"] = "revouninstaller.com", ["IObit"] = "iobit.com",
        ["WiseCleaner"] = "wisecleaner.com", ["Auslogics"] = "auslogics.com",
        ["Klocman"] = "bulkcrapuninstaller.org", ["GeekUninstaller"] = "geekuninstaller.com",
        ["Winaero"] = "winaero.com", ["StartAllBack"] = "startallback.com",
        ["Everything"] = "voidtools.com", ["WizTree"] = "diskanalyzer.com",
        ["TreeSize"] = "jam-software.com", ["WinDirStat"] = "windirstat.net",
        ["SpaceSniffer"] = "uderzo.it", ["CrystalDiskInfo"] = "crystalmark.info",
        ["CrystalDiskMark"] = "crystalmark.info", ["GPU-Z"] = "techpowerup.com",
        ["TechPowerUp"] = "techpowerup.com", ["MSIAfterburner"] = "msi.com",
        ["AutoHotkey"] = "autohotkey.com", ["AutoIt"] = "autoitscript.com",
        ["Wireshark"] = "wireshark.org", ["Fiddler"] = "telerik.com", ["Nmap"] = "nmap.org",
        ["Nirsoft"] = "nirsoft.net", ["Sysinternals"] = "learn.microsoft.com",
        ["FlowLauncher"] = "flowlauncher.com", ["PowerToys"] = "microsoft.com",
        ["DevToys"] = "devtoys.app", ["UniGetUI"] = "marticliment.com",
        ["Chocolatey"] = "chocolatey.org", ["Rufus"] = "rufus.ie", ["Ventoy"] = "ventoy.net",
        ["BalenaEtcher"] = "balena.io", ["Win32DiskImager"] = "sourceforge.net",
        ["ImageUSB"] = "passmark.com", ["Imgburn"] = "imgburn.com",
        ["EasyUEFI"] = "easyuefi.com", ["Notepad++"] = "notepad-plus-plus.org",
        ["VLC"] = "videolan.org"
    };

    private static List<StoreApp>? _catalog;
    private static List<Category>? _categories;
    private static readonly Dictionary<string, BitmapImage?> FaviconCache = new();
    private static string? _wingetListCache;
    private static bool? _wingetAvailable;

    public static void Show(MainWindow owner)
    {
        try
        {
            var palette = Palettes.Current();
            if (palette is null) return;

            string lang = Loc.Language;
            if (lang is not ("ES" or "EN" or "PT")) lang = "ES";

            var texts = new Dictionary<string, string>
            {
                ["Title"] = "Omega App Store",
                ["Subtitle"] = Pick(lang,
                    "Instala apps vía Winget • Sin Microsoft Store • 100% privado",
                    "Install apps via Winget • No Microsoft Store • 100% private",
                    "Instale apps via Winget • Sem Microsoft Store • 100% privado"),
                ["Search"] = Pick(lang, "Buscar apps...", "Search apps...", "Buscar apps..."),
                ["Installed"] = Pick(lang, "Instalado", "Installed", "Instalado"),
                ["Available"] = Pick(lang, "Disponible", "Available", "Disponível"),
                ["Install"] = Pick(lang, "Obtener", "Get", "Obter"),
                ["Open"] = Pick(lang, "Abrir", "Open", "Abrir"),
                ["Uninstall"] = Pick(lang, "Desinstalar", "Uninstall", "Desinstalar"),
                ["Back"] = Pick(lang, "← Volver", "← Back", "← Voltar"),
                ["Category"] = Pick(lang, "Categoría", "Category", "Categoria"),
                ["Size"] = Pick(lang, "Tamaño", "Size", "Tamanho"),
                ["About"] = Pick(lang, "Acerca de esta app", "About this app", "Sobre este app"),
                ["WingetNA"] = Pick(lang,
                    "Winget no está instalado. Instálalo desde la Microsoft Store o desde https://aka.ms/getwinget",
                    "Winget is not installed. Get it from Microsoft Store or https://aka.ms/getwinget",
                    "Winget não está instalado. Obtenha em Microsoft Store ou https://aka.ms/getwinget"),
                ["Confirm"] = Pick(lang, "¿Instalar", "Install", "Instalar"),
                ["ConfirmUn"] = Pick(lang, "¿Desinstalar", "Uninstall", "Desinstalar"),
                ["Queued"] = Pick(lang, "En cola…", "Queued…", "Na fila…")
            };

            var window = ViewLoader.Load("Store", null, texts);
            ViewLoader.Prepare(window, palette, "AS", owner);

            new Controller(window, palette, lang, texts).Run();
        }
        catch (Exception ex)
        {
            Log.Write("[WARN] Error cargando Omega App Store: " + ex.Message);
            try
            {
                MessageBox.Show("No se pudo abrir la tienda de apps.\n\n" + ex.Message, "OmegaSolver",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
            catch { }
        }
    }

    private static string Pick(string lang, string es, string en, string pt) =>
        lang == "EN" ? en : lang == "PT" ? pt : es;

    private sealed class Controller
    {
        private readonly Window _window;
        private readonly Palette _palette;
        private readonly string _lang;
        private readonly Dictionary<string, string> _t;
        private readonly WrapPanel _panelApps;
        private readonly ScrollViewer _scrollApps;
        private readonly Border _panelDetail;
        private readonly TextBlock _lblResults;
        private readonly TextBox _txtSearch;
        private readonly Button _btnLive;
        private readonly Brush? _accentBrush;
        private readonly Brush? _cardBrush;
        private readonly Brush? _borderBrush;
        private readonly Brush? _textBrush;
        private readonly Brush? _mutedBrush;
        private readonly Brush? _inputBrush;

        private string _activeCategory = "all";
        private string _searchText = "";
        private StoreApp? _currentApp;
        private bool _liveSearchMode;
        private bool _liveSearching;
        private List<StoreApp> _liveResults = new();
        private string _lastLiveQuery = "";
        private DispatcherTimer? _liveTimer;

        public Controller(Window window, Palette palette, string lang, Dictionary<string, string> texts)
        {
            _window = window;
            _palette = palette;
            _lang = lang;
            _t = texts;
            _panelApps = ViewLoader.Find<WrapPanel>(window, "panelApps")!;
            _scrollApps = ViewLoader.Find<ScrollViewer>(window, "scrollApps")!;
            _panelDetail = ViewLoader.Find<Border>(window, "panelDetail")!;
            _lblResults = ViewLoader.Find<TextBlock>(window, "lblResults")!;
            _txtSearch = ViewLoader.Find<TextBox>(window, "txtSearch")!;
            _btnLive = ViewLoader.Find<Button>(window, "btnLiveSearch")!;
            _accentBrush = Palettes.ToBrush(palette["Accent"]);
            _cardBrush = Palettes.ToBrush(palette["CardBg"]);
            _borderBrush = Palettes.ToBrush(palette["Border"]);
            _textBrush = Palettes.ToBrush(palette["MainText"]);
            _mutedBrush = Palettes.ToBrush(palette["MutedText"]);
            _inputBrush = Palettes.ToBrush(palette["InputBg"]);
        }

        public void Run()
        {
            var close = ViewLoader.Find<Button>(_window, "btnStoreClose");
            if (close is not null) close.Click += (_, _) => { try { _window.Close(); } catch { } };

            _window.MouseLeftButtonDown += (_, e) =>
            {
                try
                {
                    if (e.OriginalSource is Button or TextBox or ComboBox) return;
                    if (e.ButtonState == MouseButtonState.Pressed && e.LeftButton == MouseButtonState.Pressed)
                        _window.DragMove();
                }
                catch { }
            };

            BuildCategories();
            WireDetailButtons();
            WireSearch();

            _window.Loaded += async (_, _) =>
            {
                try
                {
                    if (!WingetAvailable())
                    {
                        _lblResults.Text = _t["WingetNA"];
                        _lblResults.Foreground = Brushes.Orange;
                        return;
                    }
                    await WarmCacheAsync();
                    Render();
                }
                catch (Exception ex) { Log.Write("[WARN] Store loaded: " + ex.Message); }
            };

            _window.ShowDialog();
        }

        // ------------------------------------------------------------- categories

        private void BuildCategories()
        {
            var stack = ViewLoader.Find<StackPanel>(_window, "stackCategories");
            if (stack is null) return;

            foreach (var cat in Categories())
            {
                var button = new Button
                {
                    Height = 40,
                    Margin = new Thickness(0, 0, 0, 6),
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Padding = new Thickness(12, 0, 12, 0),
                    FontSize = 13,
                    Cursor = Cursors.Hand,
                    Tag = cat.Id,
                    Background = Brushes.Transparent,
                    BorderThickness = new Thickness(0),
                    Foreground = _textBrush
                };

                var content = new StackPanel { Orientation = Orientation.Horizontal };
                content.Children.Add(new TextBlock
                {
                    Text = _lang == "EN" ? cat.EN : _lang == "PT" ? cat.PT : cat.ES,
                    VerticalAlignment = VerticalAlignment.Center,
                    Foreground = _textBrush
                });
                button.Content = content;

                button.Click += (_, _) =>
                {
                    _activeCategory = (string)button.Tag;
                    _panelDetail.Visibility = Visibility.Collapsed;
                    _scrollApps.Visibility = Visibility.Visible;
                    Render();
                };

                stack.Children.Add(button);
            }
        }

        // ------------------------------------------------------------- detail panel

        private void WireDetailButtons()
        {
            var back = ViewLoader.Find<Button>(_window, "btnBack");
            if (back is not null)
                back.Click += (_, _) =>
                {
                    _panelDetail.Visibility = Visibility.Collapsed;
                    _scrollApps.Visibility = Visibility.Visible;
                };

            var install = ViewLoader.Find<Button>(_window, "btnDetailInstall");
            if (install is not null)
                install.Click += (_, _) =>
                {
                    if (_currentApp is null) return;
                    var app = _currentApp;
                    var answer = MessageBox.Show(_window, _t["Confirm"] + " " + app.Name + "?", "Omega App Store",
                        MessageBoxButton.YesNo, MessageBoxImage.Question);
                    if (answer != MessageBoxResult.Yes) return;

                    EnqueueWinget(app, uninstall: false, install);
                };

            var open = ViewLoader.Find<Button>(_window, "btnDetailOpen");
            if (open is not null)
                open.Click += (_, _) =>
                {
                    if (_currentApp is null) return;
                    OpenApp(_currentApp.OpenCmd, _currentApp.Name);
                };

            var uninstall = ViewLoader.Find<Button>(_window, "btnDetailUninstall");
            if (uninstall is not null)
                uninstall.Click += (_, _) =>
                {
                    if (_currentApp is null) return;
                    var app = _currentApp;
                    var answer = MessageBox.Show(_window, _t["ConfirmUn"] + " " + app.Name + "?", "Omega App Store",
                        MessageBoxButton.YesNo, MessageBoxImage.Warning);
                    if (answer != MessageBoxResult.Yes) return;

                    EnqueueWinget(app, uninstall: true, uninstall);
                };
        }

        private void ShowDetail(StoreApp app)
        {
            if (app is null) return;
            try
            {
                _currentApp = app;

                var icon = ViewLoader.Find<Image>(_window, "lblDetailIcon");
                if (icon is not null)
                {
                    bool ok = false;
                    if (!string.IsNullOrWhiteSpace(app.Domain))
                    {
                        var bitmap = LoadRemote(
                            "https://www.google.com/s2/favicons?domain=" + app.Domain + "&sz=256", 96);
                        if (bitmap is not null) { icon.Source = bitmap; icon.Stretch = Stretch.Uniform; ok = true; }
                    }
                    if (!ok) icon.Source = null;
                }

                SetText("lblDetailName", app.Name);
                SetText("lblDetailPublisher", app.Publisher);
                SetText("lblDetailRating", " " + app.Rating);
                SetText("lblDetailSize", _t["Size"] + ": " + app.Size);

                string catName = app.Category;
                foreach (var cat in Categories())
                {
                    if (cat.Id == app.Category)
                    {
                        catName = _lang == "EN" ? cat.EN : _lang == "PT" ? cat.PT : cat.ES;
                        break;
                    }
                }
                SetText("lblDetailCategory", _t["Category"] + ": " + catName);

                string desc = _lang == "EN" ? app.Desc_EN : _lang == "PT" ? app.Desc_PT : app.Desc_ES;
                if (string.IsNullOrWhiteSpace(desc)) desc = app.Desc_ES;
                SetText("lblDetailDesc", desc);

                if (ViewLoader.Find<Image>(_window, "imgAppPreview") is Image preview &&
                    !string.IsNullOrWhiteSpace(app.Domain))
                {
                    var shot = LoadRemote(
                        "https://s0.wp.com/mshots/v1/https%3A%2F%2F" + app.Domain + "?w=800", 0);
                    if (shot is not null) preview.Source = shot;
                }

                if (ViewLoader.Find<TextBlock>(_window, "txtAppHowTo") is TextBlock howTo)
                {
                    howTo.Text = "1. Haz clic en Obtener para instalar " + app.Name + ".\n" +
                                 "2. La app se descargará desde winget (Microsoft).\n" +
                                 "3. Al terminar, presiona Abrir para lanzarla.\n" +
                                 "4. Si no aparece, búscala en el menú Inicio.\n" +
                                 "\nEdita esta app manualmente desde Winget o desinstálala con el botón Desinstalar.";
                }

                bool installed = TestInstalled(app);
                var btnInstall = ViewLoader.Find<Button>(_window, "btnDetailInstall");
                var btnOpen = ViewLoader.Find<Button>(_window, "btnDetailOpen");
                var btnUninstall = ViewLoader.Find<Button>(_window, "btnDetailUninstall");
                if (btnInstall is not null) btnInstall.Visibility = installed ? Visibility.Collapsed : Visibility.Visible;
                if (btnOpen is not null) btnOpen.Visibility = installed ? Visibility.Visible : Visibility.Collapsed;
                if (btnUninstall is not null) btnUninstall.Visibility = installed ? Visibility.Visible : Visibility.Collapsed;

                _panelDetail.Visibility = Visibility.Visible;
                _scrollApps.Visibility = Visibility.Collapsed;
            }
            catch (Exception ex)
            {
                Log.Write(Loc.Get("Log_TaskError", ex.Message));
                Ui.ShowTaskError(Loc.Get("Store_DetailPanel"), ex);
            }
        }

        private void SetText(string name, string value)
        {
            if (ViewLoader.Find<TextBlock>(_window, name) is TextBlock block) block.Text = value;
        }

        // ------------------------------------------------------------- rendering

        private void Render()
        {
            _panelApps.Children.Clear();
            bool lowMode = Ui.Main?.chkLowMode?.IsChecked == true;
            int limit = lowMode ? 15 : 60;
            List<StoreApp> apps;

            string q = _searchText;
            if (_liveSearchMode && !string.IsNullOrWhiteSpace(q) && q.Length >= 3)
            {
                if (_liveSearching)
                {
                    _lblResults.Text = "Buscando en Winget... (max " + limit + (lowMode ? ", Low Mode" : "") + ")";
                    return;
                }
                if (_liveResults.Count > 0 && _lastLiveQuery == q)
                {
                    apps = _liveResults;
                    _lblResults.Text = apps.Count + " resultado(s) - Winget Live" + (lowMode ? " - Low Mode" : "");
                }
                else
                {
                    _liveResults = new List<StoreApp>();
                    _lastLiveQuery = q;
                    _liveSearching = true;
                    _lblResults.Text = "Buscando en Winget... (max " + limit + (lowMode ? ", Low Mode" : "") + ")";
                    _ = RunLiveSearchAsync(q, limit);
                    return;
                }
            }
            else
            {
                apps = Catalog().ToList();
                if (_activeCategory != "all")
                    apps = apps.Where(a => a.Category == _activeCategory).ToList();
                if (!string.IsNullOrWhiteSpace(_searchText))
                {
                    string needle = _searchText.ToLowerInvariant();
                    apps = apps.Where(a =>
                        a.Name.ToLowerInvariant().Contains(needle) ||
                        a.Publisher.ToLowerInvariant().Contains(needle) ||
                        a.Id.ToLowerInvariant().Contains(needle)).ToList();
                }
                _lblResults.Text = apps.Count + " app(s)";
            }

            foreach (var app in apps) _panelApps.Children.Add(BuildCard(app, lowMode));
        }

        private static string InitialLetter(string? name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "?";
            foreach (var ch in name.Trim())
                if (char.IsLetterOrDigit(ch)) return char.ToUpperInvariant(ch).ToString();
            return "?";
        }

        private FrameworkElement BuildCard(StoreApp app, bool lowMode)
        {
            var card = new Border
            {
                Width = 240,
                Height = 200,
                Margin = new Thickness(0, 0, 14, 14),
                CornerRadius = new CornerRadius(8),
                Background = _cardBrush,
                BorderBrush = _borderBrush,
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                Tag = app
            };

            var iconWrap = new Border
            {
                Width = 64,
                Height = 64,
                CornerRadius = new CornerRadius(10),
                Background = new SolidColorBrush(Color.FromArgb(255, 248, 248, 250)),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 10, 0, 0)
            };

            bool iconOk = false;
            if (!string.IsNullOrWhiteSpace(app.Domain) && !lowMode)
            {
                BitmapImage? bitmap;
                if (!FaviconCache.TryGetValue(app.Domain, out bitmap))
                {
                    bitmap = LoadRemote(
                        "https://www.google.com/s2/favicons?domain=" + app.Domain + "&sz=128", 44);
                    FaviconCache[app.Domain] = bitmap;
                }
                if (bitmap is not null)
                {
                    iconWrap.Child = new Image
                    {
                        Width = 44,
                        Height = 44,
                        Stretch = Stretch.Uniform,
                        Source = bitmap
                    };
                    iconOk = true;
                }
            }
            if (!iconOk)
            {
                iconWrap.Child = new TextBlock
                {
                    Text = InitialLetter(app.Name),
                    FontSize = 26,
                    FontWeight = FontWeights.Bold,
                    Foreground = new SolidColorBrush(Color.FromRgb(27, 36, 48)),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
            }

            var name = new TextBlock
            {
                Text = app.Name,
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                Foreground = _textBrush,
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 6, 0, 2)
            };
            var publisher = new TextBlock
            {
                Text = app.Publisher ?? "",
                FontSize = 10,
                Foreground = _mutedBrush,
                TextAlignment = TextAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };

            bool installed = TestInstalled(app);
            var badgeText = new TextBlock { FontSize = 10, FontWeight = FontWeights.Bold };
            var badge = new Border
            {
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(10, 4, 10, 4),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 8, 0, 0),
                Child = badgeText
            };
            if (installed)
            {
                badgeText.Text = "OK " + _t["Installed"];
                badgeText.Foreground = Brushes.LightGreen;
                badge.Background = new SolidColorBrush(Color.FromArgb(40, 80, 200, 80));
            }
            else
            {
                badgeText.Text = _t["Available"];
                badgeText.Foreground = _mutedBrush;
                badge.Background = new SolidColorBrush(Color.FromArgb(40, 128, 128, 128));
            }

            var stack = new StackPanel();
            stack.Children.Add(iconWrap);
            stack.Children.Add(name);
            stack.Children.Add(publisher);
            stack.Children.Add(badge);
            card.Child = stack;

            card.MouseLeftButtonUp += (_, _) =>
            {
                try { ShowDetail((StoreApp)card.Tag); }
                catch (Exception ex)
                {
                    Log.Write(Loc.Get("Log_TaskError", ex.Message));
                    Ui.ShowTaskError(Loc.Get("Store_DetailPanel"), ex);
                }
            };
            return card;
        }

        // ------------------------------------------------------------- search

        private void WireSearch()
        {
            _btnLive.Click += (_, _) =>
            {
                try
                {
                    _liveSearchMode = !_liveSearchMode;
                    if (_liveSearchMode)
                    {
                        _btnLive.Background = _accentBrush;
                        _btnLive.Foreground = Brushes.Black;
                        _txtSearch.Text = "";
                        _lblResults.Text = "Modo Winget Live ACTIVADO - escribe al menos 3 letras";
                    }
                    else
                    {
                        _btnLive.Background = _inputBrush;
                        _btnLive.Foreground = _textBrush;
                        _liveResults = new List<StoreApp>();
                        Render();
                    }
                }
                catch (Exception ex) { Log.Write("[WARN] Error toggle live: " + ex.Message); }
            };

            _txtSearch.GotFocus += (_, _) =>
            {
                if (_txtSearch.Text == _t["Search"]) _txtSearch.Text = "";
            };
            _txtSearch.LostFocus += (_, _) =>
            {
                if (string.IsNullOrWhiteSpace(_txtSearch.Text)) _txtSearch.Text = _t["Search"];
            };
            _txtSearch.TextChanged += (_, _) =>
            {
                _searchText = _txtSearch.Text == _t["Search"] ? "" : _txtSearch.Text;
                if (_liveSearchMode)
                {
                    _liveTimer?.Stop();
                    _liveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
                    _liveTimer.Tick += (_, _) =>
                    {
                        _liveTimer?.Stop();
                        Render();
                    };
                    _liveTimer.Start();
                }
                else
                {
                    Render();
                }
            };
        }

        private async Task RunLiveSearchAsync(string query, int limit)
        {
            try
            {
                var results = await Task.Run(() => SearchLive(query, limit));
                _liveSearching = false;
                if (results.Count == 0)
                {
                    _lastLiveQuery = "";
                    _liveResults = new List<StoreApp>();
                    _lblResults.Text = "Sin resultados para '" + query + "'";
                    return;
                }
                _liveResults = results;
                _lastLiveQuery = query;
                _lblResults.Text = results.Count + " resultado(s) - Winget Live";
                Render();
            }
            catch (Exception ex)
            {
                _liveSearching = false;
                Log.Write("[WARN] Live search: " + ex.Message);
                Ui.ShowTaskError("Winget Live", ex);
            }
        }

        private static List<StoreApp> SearchLive(string query, int limit)
        {
            if (string.IsNullOrWhiteSpace(query) || query.Length < 3) return new List<StoreApp>();

            var result = new List<StoreApp>();
            var catalog = GetFullWingetCatalog();
            if (catalog.Count > 0)
            {
                string needle = query.ToLowerInvariant();
                foreach (var item in catalog)
                {
                    if (string.IsNullOrWhiteSpace(item.Name) && string.IsNullOrWhiteSpace(item.PackageId)) continue;
                    if (!(item.Name.ToLowerInvariant().Contains(needle) ||
                          item.PackageId.ToLowerInvariant().Contains(needle))) continue;
                    result.Add(new StoreApp
                    {
                        Name = item.Name,
                        Id = item.PackageId,
                        Version = item.Version ?? "",
                        Source = "winget",
                        Icon = "Pkg",
                        Publisher = item.PackageId.Split('.')[0],
                        Category = "live",
                        Rating = "-",
                        Size = "-",
                        Domain = DomainFromPackageId(item.PackageId) ?? ""
                    });
                    if (result.Count >= limit) break;
                }
                if (result.Count > 0) return result;
            }

            if (!WingetAvailable()) return result;

            string safe = query.Replace("\"", "");
            var run = ProcessRunner.RunSync("winget.exe",
                "search --query \"" + safe + "\" --accept-source-agreements", 15000);
            string text = run.Output ?? "";
            if (string.IsNullOrWhiteSpace(text)) return result;

            bool started = false;
            foreach (var raw in text.Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                if (Regex.IsMatch(line, "^-{5,}")) { started = true; continue; }
                if (!started || string.IsNullOrWhiteSpace(line)) continue;
                var parts = Regex.Split(line, @"\s{2,}")
                    .Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p.Trim()).ToArray();
                if (parts.Length < 2) continue;
                string pkgId = parts[1];
                if (!pkgId.Contains('.')) continue;

                var item = new StoreApp
                {
                    Name = parts[0],
                    Id = pkgId,
                    Version = parts.Length >= 3 ? parts[2] : "",
                    Source = parts.Length >= 4 ? parts[3] : "winget",
                    Icon = "Pkg",
                    Publisher = pkgId.Split('.')[0],
                    Category = "live",
                    Rating = "-",
                    Size = "-",
                    Domain = DomainFromPackageId(pkgId) ?? ""
                };
                try
                {
                    var official = Catalog().FirstOrDefault(c => c.Id == pkgId);
                    if (official is not null)
                    {
                        item.Desc_ES = official.Desc_ES;
                        item.Desc_EN = official.Desc_EN;
                        item.Desc_PT = official.Desc_PT;
                    }
                }
                catch { }
                result.Add(item);
                if (result.Count >= limit) break;
            }
            return result;
        }

        // ------------------------------------------------------------- winget ops

        private void EnqueueWinget(StoreApp app, bool uninstall, Button button)
        {
            if (!WingetAvailable())
            {
                Log.Write("[WARN] winget no está disponible en este sistema.");
                MessageBox.Show(_window, _t["WingetNA"], "Omega App Store",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            Log.Write((uninstall ? "[BROOM] Encolando desinstalación de " : " Encolando instalación de ") +
                      app.Name + " (" + app.Id + ")");
            DownloadCenter.EnqueueWinget(app.Name, app.Id, uninstall, task =>
            {
                _wingetListCache = null;
                _registryNames = null;
                Log.Write(task.State == DownloadState.Done
                    ? "[OK] " + app.Name + (uninstall ? " desinstalado." : " instalado correctamente.")
                    : "[WARN] " + app.Name + ": " + (task.Error ?? task.State.ToString()));
                _ = RefreshAfterWingetAsync(app);
            });

            string restore = button.Content is string text ? text : "";
            button.Content = _t["Queued"];
            button.IsEnabled = false;
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
            timer.Tick += (_, _) =>
            {
                try
                {
                    timer.Stop();
                    button.Content = restore;
                    button.IsEnabled = true;
                }
                catch { }
            };
            timer.Start();
        }

        private async Task RefreshAfterWingetAsync(StoreApp app)
        {
            try
            {
                await WarmCacheAsync();
                if (ReferenceEquals(_currentApp, app) && _panelDetail.Visibility == Visibility.Visible)
                    ShowDetail(app);
                Render();
            }
            catch { }
        }

        private static void OpenApp(string openCmd, string displayName)
        {
            // Shim de winget: los paquetes portable (Rufus, etc.) se abren desde
            // %LOCALAPPDATA%\Microsoft\WinGet\Links porque no crean acceso directo.
            try
            {
                string links = WinGetLinksFolder;
                var candidates = new List<string>();
                string cmd = (openCmd ?? "").Trim();
                if (cmd.Length > 0)
                    candidates.Add(cmd.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? cmd : cmd + ".exe");
                string norm = Norm(displayName);
                if (norm.Length > 0) candidates.Add(norm + ".exe");
                foreach (var candidate in candidates)
                {
                    string full = Path.Combine(links, candidate);
                    if (!File.Exists(full)) continue;
                    Process.Start(new ProcessStartInfo(full) { UseShellExecute = true });
                    Log.Write("[BOOST] Abriendo " + displayName + " (winget portable)...");
                    return;
                }
            }
            catch { }

            if (string.IsNullOrWhiteSpace(openCmd))
            {
                Log.Write("[INFO] No hay comando de apertura para " + displayName + ".");
                return;
            }
            try
            {
                Process.Start(new ProcessStartInfo(openCmd) { UseShellExecute = true });
                Log.Write("[BOOST] Abriendo " + displayName + "...");
            }
            catch
            {
                try
                {
                    Process.Start(new ProcessStartInfo("shell:AppsFolder\\" + openCmd) { UseShellExecute = true });
                    Log.Write("[BOOST] Abriendo " + displayName + "...");
                }
                catch (Exception ex)
                {
                    Log.Write("[WARN] No se pudo abrir " + displayName + ": " + ex.Message);
                }
            }
        }

        // ------------------------------------------------------------- cache / catalog

        private async Task WarmCacheAsync()
        {
            if (!string.IsNullOrEmpty(_wingetListCache)) return;
            _wingetListCache = null;
            try
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(120));
                var result = await ProcessRunner.RunAsync("winget.exe", "list --accept-source-agreements",
                    null, cts.Token);
                if (!string.IsNullOrWhiteSpace(result.Output)) _wingetListCache = result.Output;
            }
            catch { _wingetListCache = null; }
        }

        private static bool TestInstalled(StoreApp app)
        {
            // 1) Registro: desinstaladores clásicos (HKLM 64/32 y HKCU). Rápido y sin red;
            //    cubre Rufus, VLC, 7-Zip y la mayoría de instaladores .exe/.msi.
            try
            {
                string normName = Norm(app.Name);
                string normTail = Norm(app.Id.Contains('.') ? app.Id[(app.Id.LastIndexOf('.') + 1)..] : app.Id);
                foreach (var n in RegistryNames())
                {
                    if (n.Length < 3) continue;
                    if (normName.Length >= 3 && n.Contains(normName, StringComparison.Ordinal)) return true;
                    if (normName.Length >= 5 && normName.Contains(n, StringComparison.Ordinal)) return true;
                    if (normTail.Length >= 3 && n.Contains(normTail, StringComparison.Ordinal)) return true;
                }
            }
            catch { }

            // 2) Shim de winget: los paquetes portable (Rufus, etc.) quedan en
            //    %LOCALAPPDATA%\Microsoft\WinGet\Links y no crean entrada en el registro.
            try
            {
                string links = WinGetLinksFolder;
                if (Directory.Exists(links))
                {
                    foreach (var candidate in new[] { app.OpenCmd ?? "", Norm(app.Name) + ".exe" })
                    {
                        if (string.IsNullOrWhiteSpace(candidate)) continue;
                        string file = candidate.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                            ? candidate : candidate + ".exe";
                        if (File.Exists(Path.Combine(links, file))) return true;
                    }
                }
            }
            catch { }

            // 3) Caché de `winget list` (cubre apps de la Tienda/Appx y paquetes con otro nombre).
            if (!WingetAvailable()) return false;
            if (string.IsNullOrWhiteSpace(_wingetListCache)) return false;
            try
            {
                return Regex.IsMatch(_wingetListCache,
                    @"(?im)^\s*\S.*?\s+" + Regex.Escape(app.Id) + @"\s+");
            }
            catch { return false; }
        }

        private static string Norm(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return "";
            var sb = new StringBuilder(s.Length);
            foreach (var ch in s.ToLowerInvariant())
                if (char.IsLetterOrDigit(ch)) sb.Append(ch);
            return sb.ToString();
        }

        private static string WinGetLinksFolder => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            @"Microsoft\WinGet\Links");

        private static HashSet<string>? _registryNames;
        private static DateTime _registryScanTime;

        /// <summary>Nombres normalizados de los programas instalados según las claves de desinstalación.</summary>
        private static HashSet<string> RegistryNames()
        {
            if (_registryNames is not null && DateTime.UtcNow - _registryScanTime < TimeSpan.FromSeconds(60))
                return _registryNames;

            var names = new HashSet<string>(StringComparer.Ordinal);
            var roots = new[] { Registry.LocalMachine, Registry.CurrentUser };
            var paths = new[]
            {
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall",
                @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"
            };
            foreach (var root in roots)
            {
                foreach (var path in paths)
                {
                    try
                    {
                        using var key = root.OpenSubKey(path);
                        if (key is null) continue;
                        foreach (var sub in key.GetSubKeyNames())
                        {
                            try
                            {
                                using var item = key.OpenSubKey(sub);
                                if (item is null) continue;
                                if (item.GetValue("SystemComponent") is int sc && sc == 1) continue;
                                var name = item.GetValue("DisplayName") as string;
                                if (string.IsNullOrWhiteSpace(name)) continue;
                                names.Add(Norm(name));
                            }
                            catch { }
                        }
                    }
                    catch { }
                }
            }

            _registryNames = names;
            _registryScanTime = DateTime.UtcNow;
            return names;
        }

        private static bool WingetAvailable()
        {
            if (_wingetAvailable is bool cached) return cached;
            bool ok = false;
            try
            {
                string path = Environment.GetEnvironmentVariable("PATH") ?? "";
                foreach (var dir in path.Split(';'))
                {
                    if (string.IsNullOrWhiteSpace(dir)) continue;
                    try { if (File.Exists(Path.Combine(dir.Trim(), "winget.exe"))) { ok = true; break; } }
                    catch { }
                }
                if (!ok)
                {
                    string alias = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        @"Microsoft\WindowsApps\winget.exe");
                    ok = File.Exists(alias);
                }
            }
            catch { }
            return (_wingetAvailable = ok).Value;
        }

        private static List<StoreApp> Catalog() => _catalog ??= LoadCatalog();

        private static List<StoreApp> LoadCatalog()
        {
            try
            {
                using var stream = Assembly.GetExecutingAssembly()
                    .GetManifestResourceStream("OmegaSolver.Resources.store_catalog.json");
                if (stream is null) return new List<StoreApp>();
                var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                return JsonSerializer.Deserialize<List<StoreApp>>(stream, options) ?? new List<StoreApp>();
            }
            catch (Exception ex)
            {
                Log.Write("[WARN] Catalogo de apps: " + ex.Message);
                return new List<StoreApp>();
            }
        }

        private static List<Category> Categories() => _categories ??= LoadCategories();

        private static List<Category> LoadCategories()
        {
            try
            {
                using var stream = Assembly.GetExecutingAssembly()
                    .GetManifestResourceStream("OmegaSolver.Resources.store_categories.json");
                if (stream is null) return new List<Category>();
                var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                return JsonSerializer.Deserialize<List<Category>>(stream, options) ?? new List<Category>();
            }
            catch { return new List<Category>(); }
        }

        private static List<IndexItem> GetFullWingetCatalog()
        {
            var result = new List<IndexItem>();
            try
            {
                Directory.CreateDirectory(AppPaths.StateDir);
                string cacheFile = Path.Combine(AppPaths.StateDir, "winget-index.json");
                bool needDownload = true;
                if (File.Exists(cacheFile))
                {
                    var age = DateTime.Now - File.GetLastWriteTime(cacheFile);
                    if (age.TotalHours < 24) needDownload = false;
                }
                if (needDownload)
                {
                    try
                    {
                        Log.Write("[*] Descargando catálogo completo de Winget...");
                        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(90) };
                        client.DefaultRequestHeaders.Add("User-Agent", "OmegaSolver");
                        string url = "https://github.com/svrooij/winget-pkgs-index/raw/main/index.v2.json";
                        byte[] data = client.GetByteArrayAsync(url).GetAwaiter().GetResult();
                        File.WriteAllBytes(cacheFile, data);
                        Log.Write("[OK] Catálogo descargado (" +
                                  Math.Round(data.Length / 1048576.0, 1) + " MB)");
                    }
                    catch (Exception ex)
                    {
                        Log.Write("[WARN] Error descargando catálogo: " + ex.Message);
                        return result;
                    }
                }
                var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                result = JsonSerializer.Deserialize<List<IndexItem>>(
                             File.ReadAllText(cacheFile, Encoding.UTF8), options)
                         ?? new List<IndexItem>();
            }
            catch (Exception ex)
            {
                Log.Write("[WARN] Error leyendo catálogo: " + ex.Message);
            }
            return result;
        }

        private static string? DomainFromPackageId(string packageId)
        {
            if (string.IsNullOrWhiteSpace(packageId)) return null;
            var parts = packageId.Split('.');
            if (parts.Length < 2) return null;
            string prefix = parts[0];
            if (DomainMap.TryGetValue(prefix, out var mapped)) return mapped;
            string candidate = Regex.Replace(prefix.ToLowerInvariant(), "[^a-z0-9]", "");
            return candidate.Length >= 3 ? candidate + ".com" : null;
        }

        private static BitmapImage? LoadRemote(string url, int decodeWidth)
        {
            try
            {
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                if (decodeWidth > 0) bitmap.DecodePixelWidth = decodeWidth;
                bitmap.UriSource = new Uri(url);
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.EndInit();
                return bitmap;
            }
            catch { return null; }
        }
    }
}
