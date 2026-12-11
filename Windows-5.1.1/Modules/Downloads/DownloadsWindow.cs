using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using OmegaSolver.Core;
using OmegaSolver.UI;
using Path = System.Windows.Shapes.Path;

namespace OmegaSolver.Modules.Downloads;

/// <summary>Centro de descargas: progreso, velocidad y cancelación sin bloquear el resto de la app.</summary>
public static class DownloadsWindow
{
    private static Window? _window;

    public static void Show(MainWindow owner)
    {
        try
        {
            if (_window is not null)
            {
                try
                {
                    if (_window.IsVisible) { _window.Activate(); return; }
                }
                catch { _window = null; }
            }

            var window = Build(owner);
            _window = window;
            window.Closed += (_, _) => { if (ReferenceEquals(_window, window)) _window = null; };
            window.Show();
        }
        catch (Exception ex)
        {
            Log.Write("[WARN] No se pudo abrir Descargas: " + ex.Message);
        }
    }

    internal static Window Build(MainWindow owner)
    {
        var palette = Palettes.Current() ?? throw new InvalidOperationException("Sin paleta activa");
        string lang = Loc.Language;

        var values = new Dictionary<string, string>
        {
            ["dlTitle"] = Pick(lang, "Descargas", "Downloads", "Downloads"),
            ["dlSub"] = Pick(lang,
                "Lo que descarga o instala la app, sin bloquear OmegaSolver",
                "Everything the app downloads or installs, without blocking OmegaSolver",
                "Tudo o que o app baixa ou instala, sem bloquear o OmegaSolver"),
            ["dlEmpty"] = Pick(lang,
                "No hay descargas todavía. Pide una ISO en Descargar SO o instala una app desde la tienda y aparecerá aquí con su progreso.",
                "No downloads yet. Request an ISO in Download OS or install an app from the store and it will show up here with its progress.",
                "Ainda não há downloads. Peça uma ISO em Baixar SO ou instale um app na loja e ele aparecerá aqui com o progresso."),
            ["dlFolder"] = Pick(lang, "Abrir carpeta", "Open folder", "Abrir pasta"),
            ["dlClear"] = Pick(lang, "Quitar terminadas", "Clear finished", "Remover concluídas"),
            ["dlClose"] = Pick(lang, "Cerrar", "Close", "Fechar")
        };

        var window = ViewLoader.Load("Downloads", values);
        ViewLoader.Prepare(window, palette, "DL", owner);
        try { if (Logos.Main is not null) window.Icon = Logos.Main; } catch { }
        ViewLoader.SubBounds(window, 1000, 680, 1120, 820);

        new Controller(window, palette, lang).Wire();
        return window;
    }

    private static string Pick(string lang, string es, string en, string pt) =>
        lang == "EN" ? en : lang == "PT" ? pt : es;

    private sealed class Row
    {
        public required TextBlock State { get; init; }
        public required TextBlock Detail { get; init; }
        public required ProgressBar Bar { get; init; }
        public required StackPanel Actions { get; init; }
    }

    private sealed class Controller
    {
        private readonly Window _window;
        private readonly string _lang;
        private readonly Brush _accent;
        private readonly Brush _main;
        private readonly Brush _muted;
        private readonly Brush _secondary;
        private readonly Brush _border;
        private readonly Brush _card;
        private readonly Brush _input;
        private readonly StackPanel _items;
        private readonly TextBlock _empty;
        private readonly TextBlock _summary;
        private readonly Dictionary<Guid, Row> _rows = new();
        private readonly DispatcherTimer _timer;
        private string _signature = "";

        public Controller(Window window, Palette palette, string lang)
        {
            _window = window;
            _lang = lang;
            _accent = Palettes.ToBrush(palette["Accent"]) ?? Brushes.DodgerBlue;
            _main = Palettes.ToBrush(palette["MainText"]) ?? Brushes.White;
            _muted = Palettes.ToBrush(palette["MutedText"]) ?? Brushes.Gray;
            _secondary = Palettes.ToBrush(palette["SecondaryText"]) ?? Brushes.LightGray;
            _border = Palettes.ToBrush(palette["Border"]) ?? Brushes.DimGray;
            _card = Palettes.ToBrush(palette["CardBg"]) ?? Brushes.Transparent;
            _input = Palettes.ToBrush(palette["InputBg"]) ?? Brushes.Black;
            _items = ViewLoader.Find<StackPanel>(window, "stackDlItems")!;
            _empty = ViewLoader.Find<TextBlock>(window, "lblDlEmpty")!;
            _summary = ViewLoader.Find<TextBlock>(window, "lblDlSummary")!;
            _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
        }

        public void Wire()
        {
            WireClose("btnDlClose");
            WireClose("btnDlBack");

            _window.MouseLeftButtonDown += (_, e) =>
            {
                try
                {
                    if (e.OriginalSource is Button or TextBox or ProgressBar) return;
                    if (e.ButtonState == MouseButtonState.Pressed && e.LeftButton == MouseButtonState.Pressed)
                        _window.DragMove();
                }
                catch { }
            };

            if (ViewLoader.Find<Button>(_window, "btnDlFolder") is Button folder)
                folder.Click += (_, _) => OpenFolder(DownloadCenter.Folder);
            if (ViewLoader.Find<Button>(_window, "btnDlClear") is Button clear)
                clear.Click += (_, _) => { DownloadCenter.ClearFinished(); Refresh(); };

            _timer.Tick += (_, _) => Refresh();
            _timer.Start();
            _window.Closed += (_, _) => { try { _timer.Stop(); } catch { } };
            Refresh();
        }

        private void WireClose(string name)
        {
            if (ViewLoader.Find<Button>(_window, name) is Button button)
                button.Click += (_, _) => { try { _window.Close(); } catch { } };
        }

        private void Refresh()
        {
            var tasks = DownloadCenter.Snapshot();
            string signature = string.Join("|", tasks.Select(t => t.Id.ToString("N") + ":" + t.State));
            if (!string.Equals(signature, _signature, StringComparison.Ordinal) || _rows.Count != tasks.Count)
            {
                _signature = signature;
                Rebuild(tasks);
            }

            foreach (var task in tasks)
            {
                if (!_rows.TryGetValue(task.Id, out var row)) continue;
                row.Bar.Value = task.State == DownloadState.Running ? task.Percent
                    : task.State == DownloadState.Done ? 100 : 0;
                row.State.Text = StateText(task);
                row.State.Foreground = StateBrush(task);
                row.Detail.Text = DetailText(task);
            }

            _empty.Visibility = tasks.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            int active = tasks.Count(t => t.IsActive);
            int done = tasks.Count(t => t.State == DownloadState.Done);
            _summary.Text = active == 0
                ? Pick(_lang, "Sin descargas activas · " + done + " completada(s)",
                    "No active downloads · " + done + " finished",
                    "Sem downloads ativas · " + done + " concluída(s)")
                : Pick(_lang, active + " descarga(s) en curso · puedes seguir usando OmegaSolver",
                    active + " download(s) in progress · you can keep using OmegaSolver",
                    active + " download(s) em andamento · você pode continuar usando o OmegaSolver");
        }

        private void Rebuild(IReadOnlyList<DownloadTask> tasks)
        {
            _items.Children.Clear();
            _rows.Clear();
            foreach (var task in tasks)
            {
                var row = BuildRow(task);
                _rows[task.Id] = row;
            }
        }

        private Row BuildRow(DownloadTask task)
        {
            var card = new Border
            {
                Background = _card,
                BorderBrush = _border,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(16, 12, 16, 12),
                Margin = new Thickness(0, 0, 0, 10)
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var tile = new Border
            {
                Width = 42, Height = 42, CornerRadius = new CornerRadius(9),
                Background = _input, BorderBrush = _border, BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Top,
                Child = new Path
                {
                    Data = Geometry.Parse(IconFor(task)),
                    Stroke = _accent, StrokeThickness = 1.5,
                    StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                    StrokeLineJoin = PenLineJoin.Round, Fill = Brushes.Transparent,
                    Width = 22, Height = 22, Stretch = Stretch.Uniform
                }
            };
            Grid.SetRowSpan(tile, 2);
            grid.Children.Add(tile);

            var title = new TextBlock
            {
                Text = task.Title, FontSize = 13.5, FontWeight = FontWeights.SemiBold,
                Foreground = _main, TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(title, 1);
            grid.Children.Add(title);

            var state = new TextBlock
            {
                FontSize = 9.5, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(10, 0, 0, 0)
            };
            Grid.SetColumn(state, 2);
            grid.Children.Add(state);

            var subtitle = new TextBlock
            {
                Text = task.Subtitle, FontSize = 10.5, Foreground = _muted,
                Margin = new Thickness(0, 2, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis
            };
            Grid.SetColumn(subtitle, 1);
            Grid.SetColumnSpan(subtitle, 2);
            Grid.SetRow(subtitle, 1);
            grid.Children.Add(subtitle);

            var bar = new ProgressBar
            {
                Style = _window.TryFindResource("DlBar") as Style,
                Height = 6, Maximum = 100, Value = task.Progress,
                Margin = new Thickness(0, 10, 0, 0)
            };
            Grid.SetColumn(bar, 1);
            Grid.SetColumnSpan(bar, 2);
            Grid.SetRow(bar, 2);
            grid.Children.Add(bar);

            var detail = new TextBlock
            {
                FontSize = 10.5, LineHeight = 17, Foreground = _secondary,
                TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 8, 12, 0)
            };
            Grid.SetColumn(detail, 1);
            Grid.SetRow(detail, 3);
            grid.Children.Add(detail);

            var actions = new StackPanel
            {
                Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 8, 0, 0)
            };
            Grid.SetColumn(actions, 2);
            Grid.SetRow(actions, 3);
            grid.Children.Add(actions);

            card.Child = grid;
            _items.Children.Add(card);

            FillActions(actions, task);
            state.Text = StateText(task);
            state.Foreground = StateBrush(task);
            detail.Text = DetailText(task);

            return new Row { State = state, Detail = detail, Bar = bar, Actions = actions };
        }

        private void FillActions(StackPanel actions, DownloadTask task)
        {
            actions.Children.Clear();

            if (task.IsActive)
            {
                actions.Children.Add(ActionButton(L("Cancelar", "Cancel", "Cancelar"),
                    () => DownloadCenter.Cancel(task), ghost: true));
                return;
            }

            if (task.State is DownloadState.Failed or DownloadState.Cancelled)
            {
                actions.Children.Add(ActionButton(L("Reintentar", "Retry", "Tentar novamente"),
                    () => { DownloadCenter.Retry(task); Refresh(); }, ghost: true));
            }

            if (task.State == DownloadState.Done && task.HasFiles)
            {
                actions.Children.Add(ActionButton(L("Abrir", "Open", "Abrir"),
                    () => OpenFile(task.Destination), ghost: false));
                actions.Children.Add(ActionButton(L("Carpeta", "Show in folder", "Pasta"),
                    () => OpenFolder(System.IO.Path.GetDirectoryName(task.Destination) ?? DownloadCenter.Folder),
                    ghost: true));
            }

            actions.Children.Add(ActionButton(L("Quitar", "Remove", "Remover"),
                () => { DownloadCenter.Remove(task); Refresh(); }, ghost: true));
        }

        private Button ActionButton(string text, Action click, bool ghost)
        {
            var button = new Button
            {
                Content = text,
                Height = 28,
                Padding = new Thickness(12, 0, 12, 0),
                FontSize = 11,
                Margin = new Thickness(8, 0, 0, 0),
                Style = _window.TryFindResource("DlFlatButton") as Style,
                Background = ghost ? _input : _accent,
                Foreground = ghost ? _main : Brushes.White,
                BorderBrush = ghost ? _border : _accent,
                BorderThickness = new Thickness(1)
            };
            button.Click += (_, _) => { try { click(); } catch { } };
            return button;
        }

        private string StateText(DownloadTask task) => task.State switch
        {
            DownloadState.Queued => L("EN COLA", "QUEUED", "NA FILA"),
            DownloadState.Running => PhaseText(task.Phase),
            DownloadState.Done => L("COMPLETADA", "DONE", "CONCLUÍDA"),
            DownloadState.Failed => L("ERROR", "FAILED", "ERRO"),
            _ => L("CANCELADA", "CANCELLED", "CANCELADA")
        };

        private string PhaseText(string phase) => phase switch
        {
            "connect" => L("CONECTANDO", "CONNECTING", "CONECTANDO"),
            "resolve" => L("BUSCANDO", "RESOLVING", "BUSCANDO"),
            "download" => L("DESCARGANDO", "DOWNLOADING", "BAIXANDO"),
            "install" => L("INSTALANDO", "INSTALLING", "INSTALANDO"),
            "uninstall" => L("DESINSTALANDO", "UNINSTALLING", "DESINSTALANDO"),
            "done" => L("FINALIZANDO", "FINISHING", "FINALIZANDO"),
            _ => L("TRABAJANDO", "WORKING", "TRABALHANDO")
        };

        private Brush StateBrush(DownloadTask task) => task.State switch
        {
            DownloadState.Done => _accent,
            DownloadState.Failed => Brushes.Orange,
            DownloadState.Cancelled => _muted,
            DownloadState.Queued => _muted,
            _ => _accent
        };

        private string DetailText(DownloadTask task)
        {
            if (task.State == DownloadState.Failed)
                return (task.Error ?? L("Error desconocido", "Unknown error", "Erro desconhecido"));
            if (task.State == DownloadState.Cancelled)
                return L("Cancelada", "Cancelled", "Cancelada");
            if (task.State == DownloadState.Queued)
                return L("Esperando turno…", "Waiting for a free slot…", "Aguardando vez…");
            if (task.State == DownloadState.Done)
            {
                if (task.IsFile)
                    return L("Guardado en ", "Saved to ", "Salvo em ") + task.Destination;
                return L("Listo", "Ready", "Pronto") + (string.IsNullOrWhiteSpace(task.Detail) ? "" : " · " + task.Detail);
            }
            if (task.IsFile)
                return string.IsNullOrWhiteSpace(task.Detail) ? "0 B" : task.Detail;
            return string.IsNullOrWhiteSpace(task.Detail) ? "winget…" : task.Detail;
        }

        private static string IconFor(DownloadTask task)
        {
            if (task.Kind == "uninstall")
                return "M4 7 H20 M9 7 V5 H15 V7 M6 7 L7 20 H17 L18 7 M10 11 V16 M14 11 V16";
            if (task.Kind == "winget")
                return "M12 3 L20 7 V17 L12 21 L4 17 V7 Z M4 7 L12 11 L20 7 M12 11 V21";
            return "M12 3 V13 M8 9 L12 13 L16 9 M4 16 V19 H20 V16";
        }

        private void OpenFile(string path)
        {
            try
            {
                if (!File.Exists(path)) return;
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            }
            catch (Exception ex) { Log.Write("[WARN] No se pudo abrir la descarga: " + ex.Message); }
        }

        private static void OpenFolder(string folder)
        {
            try
            {
                Directory.CreateDirectory(folder);
                Process.Start(new ProcessStartInfo("explorer.exe", "\"" + folder + "\"") { UseShellExecute = true });
            }
            catch (Exception ex) { Log.Write("[WARN] No se pudo abrir la carpeta: " + ex.Message); }
        }

        private string L(string es, string en, string pt) =>
            _lang == "EN" ? en : _lang == "PT" ? pt : es;
    }
}
