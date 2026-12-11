using System.Diagnostics;
using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using OmegaSolver.Core;
using OmegaSolver.UI;

namespace OmegaSolver.Modules.Toolbox;

/// <summary>
/// Reporte emergente de cada limpieza: cuantos archivos, cuanto espacio, donde y
/// cuando. Se guarda en JSON dentro de la carpeta de datos para consulta posterior.
/// </summary>
public static class CleanupReportWindow
{
    private sealed class ReportRow
    {
        public string Path { get; set; } = string.Empty;
        public int Files { get; set; }
        public double MB { get; set; }
    }

    private sealed class ReportFile
    {
        public string Version { get; set; } = AppInfo.Version;
        public string Kind { get; set; } = string.Empty;
        public DateTime Started { get; set; }
        public double DurationSeconds { get; set; }
        public int TotalFiles { get; set; }
        public double TotalMB { get; set; }
        public List<ReportRow> Items { get; set; } = new();
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static string Save(IEnumerable<CleanItem> items, string kind, DateTime started, TimeSpan duration)
    {
        try
        {
            Directory.CreateDirectory(AppPaths.ReportsDir);
            var file = new ReportFile
            {
                Kind = kind,
                Started = started,
                DurationSeconds = Math.Round(duration.TotalSeconds, 1)
            };

            foreach (var item in items)
            {
                if (item is null) continue;
                var row = Describe(item);
                if (row is null) continue;
                file.Items.Add(row);
                file.TotalFiles += row.Files;
                file.TotalMB += row.MB;
            }
            file.TotalMB = Math.Round(file.TotalMB, 2);

            string path = Path.Combine(AppPaths.ReportsDir,
                $"limpieza-{DateTime.Now:yyyyMMdd-HHmmss}.json");
            File.WriteAllText(path, JsonSerializer.Serialize(file, JsonOptions));
            return path;
        }
        catch (Exception ex)
        {
            Log.Write("[REPORT] No se pudo guardar el reporte: " + ex.Message);
            return string.Empty;
        }
    }

    public static void Show(Window? owner, IEnumerable<CleanItem> items, string kind,
        DateTime started, TimeSpan duration)
    {
        try
        {
            var palette = Palettes.Current();
            if (palette is null) return;

            var list = items?.Where(i => i is not null).ToList() ?? new List<CleanItem>();
            string saved = Save(list, kind, started, duration);
            if (!Settings.Load().ShowCleanupReport) return;

            var values = new Dictionary<string, string>
            {
                ["repTitle"] = Loc.Get("Rep_Title"),
                ["repSub"] = Loc.Get("Rep_Sub", kind),
                ["repWhenLbl"] = Loc.Get("Rep_When"),
                ["repDurLbl"] = Loc.Get("Rep_Duration"),
                ["repFilesLbl"] = Loc.Get("Rep_Files"),
                ["repSizeLbl"] = Loc.Get("Rep_Size"),
                ["repWhereLbl"] = Loc.Get("Rep_Where"),
                ["repColFiles"] = Loc.Get("Rep_ColFiles"),
                ["repColSize"] = Loc.Get("Rep_ColSize"),
                ["repOpen"] = Loc.Get("Rep_Open"),
                ["repClose"] = Loc.Get("Rep_Close")
            };

            var window = ViewLoader.Load("CleanupReport", values);
            ViewLoader.Prepare(window, palette, "SF", owner);
            try { if (Logos.Main is not null) window.Icon = Logos.Main; } catch { }

            int files = 0;
            double mb = 0;
            foreach (var item in list)
            {
                var row = Describe(item);
                if (row is null) continue;
                files += row.Files;
                mb += row.MB;
            }

            if (ViewLoader.Find<TextBlock>(window, "lblRepWhen") is TextBlock when)
                when.Text = started.ToString("yyyy-MM-dd HH:mm:ss");
            if (ViewLoader.Find<TextBlock>(window, "lblRepDur") is TextBlock dur)
                dur.Text = duration.TotalSeconds < 60
                    ? duration.TotalSeconds.ToString("0.0") + " s"
                    : duration.ToString(@"hh\:mm\:ss");
            if (ViewLoader.Find<TextBlock>(window, "lblRepFiles") is TextBlock filesLbl)
                filesLbl.Text = files.ToString("N0");
            if (ViewLoader.Find<TextBlock>(window, "lblRepSize") is TextBlock sizeLbl)
                sizeLbl.Text = mb >= 1024
                    ? (mb / 1024d).ToString("N2") + " GB"
                    : mb.ToString("N2") + " MB";

            var panel = ViewLoader.Find<StackPanel>(window, "stackRepItems");
            var accent = Palettes.ToBrush(palette["Accent"]);
            var text = Palettes.ToBrush(palette["MainText"]);
            var muted = Palettes.ToBrush(palette["MutedText"]);
            var border = Palettes.ToBrush(palette["Border"]);

            if (panel is not null)
            {
                foreach (var item in list)
                {
                    var row = Describe(item);
                    if (row is null) continue;
                    panel.Children.Add(BuildRow(row, text, muted, accent, border));
                }
                if (panel.Children.Count == 0)
                {
                    panel.Children.Add(new TextBlock
                    {
                        Text = Loc.Get("Rep_Empty"),
                        FontSize = 11.5,
                        Foreground = muted,
                        Margin = new Thickness(2, 6, 2, 6)
                    });
                }
            }

            if (ViewLoader.Find<TextBlock>(window, "lblRepSaved") is TextBlock savedLbl)
                savedLbl.Text = string.IsNullOrEmpty(saved) ? string.Empty : Loc.Get("Rep_Saved", AppPaths.ReportsDir);

            var closeX = ViewLoader.Find<Button>(window, "btnRepX");
            if (closeX is not null) closeX.Click += (_, _) => { try { window.Close(); } catch { } };
            var close = ViewLoader.Find<Button>(window, "btnRepClose");
            if (close is not null) close.Click += (_, _) => { try { window.Close(); } catch { } };
            var folder = ViewLoader.Find<Button>(window, "btnRepFolder");
            if (folder is not null)
            {
                folder.Click += (_, _) =>
                {
                    try
                    {
                        Directory.CreateDirectory(AppPaths.ReportsDir);
                        Process.Start(new ProcessStartInfo(AppPaths.ReportsDir) { UseShellExecute = true });
                    }
                    catch { }
                };
            }

            window.MouseLeftButtonDown += (_, e) =>
            {
                try
                {
                    if (e.OriginalSource is Button or TextBox) return;
                    if (e.ButtonState == System.Windows.Input.MouseButtonState.Pressed) window.DragMove();
                }
                catch { }
            };

            ViewLoader.SubBounds(window, 820, 640, 980, 820);
            if (owner is not null) window.Owner = owner;
            window.Show();
        }
        catch (Exception ex)
        {
            Log.Write("[REPORT] Error mostrando reporte: " + ex.Message);
        }
    }

    private static ReportRow? Describe(CleanItem item)
    {
        if (item is null) return null;
        if (item.EventLogs is not null)
            return new ReportRow { Path = Loc.Get("Rep_EventLogs", item.EventLogs.Value), Files = 0, MB = 0 };
        if (item.RecycleBin)
            return new ReportRow { Path = Loc.Get("Rep_RecycleBin"), Files = 0, MB = 0 };
        if (string.IsNullOrWhiteSpace(item.Path)) return null;
        return new ReportRow { Path = item.Path!, Files = item.Files, MB = item.MB };
    }

    private static UIElement BuildRow(ReportRow row, Brush? text, Brush? muted, Brush? accent, Brush? border)
    {
        var grid = new Grid { Margin = new Thickness(0, 0, 0, 2) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(90) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(90) });

        var path = new TextBlock
        {
            Text = row.Path,
            FontSize = 11,
            Foreground = text,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(2, 5, 8, 5),
            ToolTip = row.Path
        };
        Grid.SetColumn(path, 0);
        grid.Children.Add(path);

        var files = new TextBlock
        {
            Text = row.Files > 0 ? row.Files.ToString("N0") : "-",
            FontSize = 11,
            Foreground = muted,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 5, 8, 5)
        };
        Grid.SetColumn(files, 1);
        grid.Children.Add(files);

        var size = new TextBlock
        {
            Text = row.MB > 0 ? row.MB.ToString("N2") + " MB" : "-",
            FontSize = 11,
            Foreground = accent,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 5, 2, 5)
        };
        Grid.SetColumn(size, 2);
        grid.Children.Add(size);

        var host = new Border
        {
            BorderBrush = border,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Child = grid
        };
        return host;
    }
}
