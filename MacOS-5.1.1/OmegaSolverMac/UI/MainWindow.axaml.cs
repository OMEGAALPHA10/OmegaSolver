using System.Reflection;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using OmegaSolver.Beta;
using OmegaSolver.Core;
using OmegaSolver.Services;

namespace OmegaSolver.UI;

/// <summary>
/// Ventana principal de la beta macOS. Mantiene la estructura de la V5:
/// Modo Básico (2 columnas), Modo Avanzado (3 columnas), 18 temas con sub-paletas
/// OMEGA, Low Mode, trilingüe en tiempo real y badge de compilación privada.
/// </summary>
public partial class MainWindow : Window
{
    private bool _advanced;

    public MainWindow()
    {
        InitializeComponent();
        try { LoadLogo(); } catch { }
        OmegaLog.Line += OnLogLine;
        RestoreLogHistory();

        ThemeManager.ThemeChanged += OnThemeChanged;
        BuildChrome();
        SetMode(false);
        ApplyLanguage();

        Closed += (_, _) => OmegaLog.Line -= OnLogLine;

        // Chequeo de SSD + MDM en segundo plano, como el ProfileService de la V5.
        _ = Task.Run(async () =>
        {
            try
            {
                if (await MacSsd.IsSsdAsync())
                    OmegaLog.Write("[*] " + MacLoc.L("Beta_Ssd_Protected"));
                if (await MacPolicy.IsManagedAsync())
                    OmegaLog.Write("[!] " + MacLoc.L("Beta_Enterprise_Warn"));
            }
            catch { }
        });
    }

    private void RestoreLogHistory()
    {
        try
        {
            if (File.Exists(OmegaLog.FilePath))
            {
                foreach (var line in File.ReadLines(OmegaLog.FilePath).TakeLast(200))
                    AppendLog(line);
            }
        }
        catch { }
    }

    private void BuildChrome()
    {
        txtBadge.Text = BetaGate.Badge;

        cbLang.ItemsSource = Loc.Languages;
        int langIndex = Array.IndexOf(Loc.Languages, Loc.Language);
        cbLang.SelectedIndex = langIndex >= 0 ? langIndex : 0;
        cbLang.SelectionChanged += (_, _) =>
        {
            if (cbLang.SelectedItem is string lang && lang != Loc.Language)
            {
                Loc.SetLanguage(lang);
                ApplyLanguage();
            }
        };

        cbTheme.ItemsSource = MacPalettes.ThemeNames;
        cbTheme.SelectedItem = MacPalettes.CurrentThemeName();
        cbTheme.SelectionChanged += (_, _) =>
        {
            if (cbTheme.SelectedItem is not string name) return;
            MacPalettes.SetTheme(name);
            RefreshSubCombo();
            ThemeManager.ApplyTheme(MacPalettes.IsLowMode());
        };

        chkLow.IsChecked = MacPalettes.IsLowMode();
        chkLow.Click += (_, _) =>
        {
            MacPalettes.SetLowMode(chkLow.IsChecked == true);
            ThemeManager.ApplyTheme(MacPalettes.IsLowMode());
        };

        btnExport.Click += (_, _) => ExportBetaReport();

        RefreshSubCombo();
    }

    private void RefreshSubCombo()
    {
        if (!MacPalettes.IsOmega(cbTheme.SelectedItem as string ?? string.Empty))
        {
            cbSub.IsVisible = false;
            return;
        }
        cbSub.IsVisible = true;
        cbSub.ItemsSource = MacPalettes.SubPalettes.Keys.ToArray();
        cbSub.SelectedItem = MacPalettes.CurrentSubColorName();
        if (cbSub.SelectedItem is null && cbSub.ItemCount > 0) cbSub.SelectedIndex = 0;
        cbSub.SelectionChanged += (_, _) =>
        {
            if (cbSub.SelectedItem is string name)
            {
                MacPalettes.SetSubColor(name);
                ThemeManager.ApplyTheme(MacPalettes.IsLowMode());
            }
        };
    }

    private void ExportBetaReport()
    {
        try
        {
            string path = OmegaLog.ExportBetaReport();
            OmegaLog.Write("[OK] " + string.Format(MacLoc.L("Beta_Exported"), path));
            SetStatus(string.Format(MacLoc.L("Beta_Exported"), path));
        }
        catch (Exception ex)
        {
            OmegaLog.Exception("ExportBetaReport", ex);
        }
    }

    // ----------------------------------------------------------------- modo

    private void BuildModeUI()
    {
        btnModeBasic.Click += (_, _) => SetMode(false);
        btnModeAdvanced.Click += (_, _) => SetMode(true);
    }

    private void SetMode(bool advanced)
    {
        _advanced = advanced;
        panelContent.Children.Clear();
        var outer = new StackPanel { Spacing = 12 };
        var grid = new UniformGrid { Columns = advanced ? 3 : 2 };
        foreach (var card in advanced ? AdvancedCards() : BasicCards())
            grid.Children.Add(card);
        outer.Children.Add(grid);
        panelContent.Children.Add(outer);
        ApplyLanguage();
    }

    // ------------------------------------------------------------ tarjetas

    private sealed record ActionCard(string TitleKey, string DescKey, Func<IProgress<string>, CancellationToken, Task> Run);

    private List<Border> BasicCards() => new()
    {
        MakeCard(new ActionCard("Act_AllInOne", "Act_AllInOne_D", AllInOneAsync)),
        MakeCard(new ActionCard("Act_Caches", "Act_Caches_D", CachesAsync)),
        MakeCard(new ActionCard("Act_Trash", "Act_Trash_D", TrashAsync)),
        MakeCard(new ActionCard("Act_Logs", "Act_Logs_D", LogsAsync)),
        MakeCard(new ActionCard("Act_Purge", "Act_Purge_D", PurgeAsync)),
        MakeCard(new ActionCard("Act_Dns", "Act_Dns_D", DnsAsync))
    };

    private List<Border> AdvancedCards() => new()
    {
        MakeCard(new ActionCard("Act_Verify", "Act_Verify_D", VerifyAsync)),
        MakeCard(new ActionCard("Act_Repair", "Act_Repair_D", RepairAsync)),
        MakeCard(new ActionCard("Act_SysInfo", "Act_SysInfo_D", SysInfoAsync)),
        MakeCard(new ActionCard("Act_Processes", "Act_Processes_D", ProcessesAsync)),
        MakeCard(new ActionCard("Act_Mem", "Act_Mem_D", MemoryAsync)),
        MakeCard(new ActionCard("Act_Brew", "Act_Brew_D", BrewAsync)),
        MakeCard(new ActionCard("Act_Share", "Act_Share_D", ShareAsync)),
        MakeCard(new ActionCard("Act_Energy", "Act_Energy_D", EnergyAsync)),
        MakeCard(new ActionCard("Act_Mdm", "Act_Mdm_D", MdmAsync)),
        MakeCard(new ActionCard("Act_Backups", "Act_Backups_D", BackupsAsync))
    };

    private Border MakeCard(ActionCard card)
    {
        var title = new TextBlock { FontSize = 14, FontWeight = FontWeight.Bold };
        var desc = new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap, Opacity = 0.85 };
        var button = new Button
        {
            HorizontalAlignment = HorizontalAlignment.Left,
            Padding = new Avalonia.Thickness(14, 6),
            Background = Res("ThemeCleanBackground")
        };
        button.Click += (_, _) => _ = RunWithOverlay(card, button);
        var stack = new StackPanel { Spacing = 8 };
        stack.Children.Add(title);
        stack.Children.Add(desc);
        stack.Children.Add(button);
        return new Border
        {
            Child = stack,
            Padding = new Avalonia.Thickness(14),
            CornerRadius = new Avalonia.CornerRadius(10),
            Background = Res("ThemeCardBackground"),
            BorderBrush = Res("ThemeBorder"),
            BorderThickness = new Avalonia.Thickness(1),
            Tag = (card.TitleKey, card.DescKey, title, desc, button)
        };
    }

    private static IBrush Res(string key) =>
        Avalonia.Application.Current!.TryGetResource(key, out var value) && value is IBrush brush ? brush : Brushes.Transparent;

    // ---------------------------------------------- textos dinámicos (i18n)

    private void ApplyLanguage()
    {
        Title = "OmegaSolver - " + BetaGate.Version;
        txtBadge.Text = BetaGate.Badge;
        lblLang.Text = MacLoc.L("St_Lang");
        lblTheme.Text = MacLoc.L("St_Theme");
        chkLow.Content = MacLoc.L("St_LowMode");
        btnExport.Content = "⤓ " + MacLoc.L("Beta_Export");
        btnModeBasic.Content = MacLoc.L("Mode_Basic");
        btnModeAdvanced.Content = MacLoc.L("Mode_Advanced");
        txtModeHint.Text = MacLoc.L(_advanced ? "Mode_AdvancedHint" : "Mode_BasicHint");
        txtLogTitle.Text = "LOG";

        foreach (var border in CollectCards(panelContent))
        {
            if (border.Tag is (string titleKey, string descKey, TextBlock title, TextBlock desc, Button button))
            {
                title.Text = MacLoc.L(titleKey);
                desc.Text = MacLoc.L(descKey);
                button.Content = "▶ " + MacLoc.L("Run_Ok");
            }
        }
    }

    private static IEnumerable<Border> CollectCards(StackPanel root)
    {
        foreach (var child in root.Children)
        {
            if (child is UniformGrid grid)
            {
                foreach (var c in grid.Children.OfType<Border>()) yield return c;
            }
            else if (child is StackPanel inner)
            {
                foreach (var c in CollectCards(inner)) yield return c;
            }
            else if (child is Border b) yield return b;
        }
    }

    private void OnThemeChanged()
    {
        foreach (var border in CollectCards(panelContent))
        {
            border.Background = Res("ThemeCardBackground");
            border.BorderBrush = Res("ThemeBorder");
        }
    }

    // ----------------------------------------------------------------- log

    private void AppendLog(string line)
    {
        var dispatcher = Dispatcher.UIThread;
        if (dispatcher.CheckAccess())
        {
            string current = txtLog.Text ?? "";
            txtLog.Text = (current.Length > 0 ? current + "\n" : "") + line;
        }
        else dispatcher.Post(() => AppendLog(line));
    }

    private void OnLogLine(string line) => AppendLog(line);

    private void SetStatus(string text)
    {
        var dispatcher = Dispatcher.UIThread;
        if (dispatcher.CheckAccess()) txtStatus.Text = text;
        else dispatcher.Post(() => txtStatus.Text = text);
    }

    private void LoadLogo()
    {
        using var stream = Assembly.GetExecutingAssembly()
            .GetManifestResourceStream("OmegaSolver.Resources.omega-logo.b64");
        if (stream is null) return;
        using var reader = new StreamReader(stream);
        var b64 = reader.ReadToEnd().Trim();
        var bytes = Convert.FromBase64String(b64);
        imgLogo.Source = Bitmap.DecodeToWidth(new MemoryStream(bytes), 64);
    }

    // ------------------------------------------------- acciones (port V5)

    private async Task RunWithOverlay(ActionCard card, Button button)
    {
        string title = MacLoc.L(card.TitleKey);
        SetStatus("▶ " + title);
        button.IsEnabled = false;
        var progress = new Progress<string>(line =>
        {
            if (!string.IsNullOrWhiteSpace(line)) AppendLog("  " + line);
        });
        try
        {
            await card.Run(progress, CancellationToken.None);
            SetStatus("✔ " + title + " - " + MacLoc.L("Run_Ok"));
            OmegaLog.Write("[OK] " + title);
        }
        catch (Exception ex)
        {
            OmegaLog.Exception(title, ex);
            SetStatus("✖ " + title + ": " + ex.Message);
        }
        finally
        {
            button.IsEnabled = true;
        }
    }

    private void Report(IProgress<string> p, OpResult result)
    {
        p.Report((result.Ok ? "[OK] " : "[X] ") + result.Message +
                 (string.IsNullOrEmpty(result.Detail) ? "" : "\n  " + result.Detail.Replace("\n", "\n  ")));
    }

    // Acciones del Modo Básico

    private async Task AllInOneAsync(IProgress<string> p, CancellationToken ct)
    {
        OmegaLog.Write("[*] " + MacLoc.L("Act_AllInOne"));
        var cleaned = await MacCleanup.CleanAsync(deep: false, includeTrash: true, p, ct);
        await MacCleanup.FlushDnsAsync(p, ct);
        await MacCleanup.PurgeMemoryAsync(p, ct);
        p.Report(string.Format(MacLoc.L("Beta_Cleanup_Report"),
            cleaned.Items.Sum(i => i.Files).ToString("N0"), ThemeManager.HumanizeBytes(cleaned.TotalBytes)));
    }

    private async Task CachesAsync(IProgress<string> p, CancellationToken ct)
    {
        var cleaned = await MacCleanup.CleanAsync(deep: false, includeTrash: false, p, ct);
        p.Report(string.Format(MacLoc.L("Beta_Cleanup_Report"),
            cleaned.Items.Sum(i => i.Files).ToString("N0"), ThemeManager.HumanizeBytes(cleaned.TotalBytes)));
    }

    private async Task TrashAsync(IProgress<string> p, CancellationToken ct)
    {
        var (files, bytes) = await MacCleanup.MeasureTrashAsync();
        p.Report($"~/.Trash: {files} archivos, {ThemeManager.HumanizeBytes(bytes)}");
        Report(p, await MacCleanup.EmptyTrashAsync(p, ct));
    }

    private async Task LogsAsync(IProgress<string> p, CancellationToken ct)
    {
        var cleaned = await MacCleanup.CleanAsync(deep: true, includeTrash: false, p, ct);
        p.Report(string.Format(MacLoc.L("Beta_Cleanup_Report"),
            cleaned.Items.Sum(i => i.Files).ToString("N0"), ThemeManager.HumanizeBytes(cleaned.TotalBytes)));
    }

    private async Task PurgeAsync(IProgress<string> p, CancellationToken ct) =>
        Report(p, await MacCleanup.PurgeMemoryAsync(p, ct));

    private async Task DnsAsync(IProgress<string> p, CancellationToken ct) =>
        Report(p, await MacCleanup.FlushDnsAsync(p, ct));

    // Acciones del Modo Avanzado

    private async Task VerifyAsync(IProgress<string> p, CancellationToken ct) =>
        Report(p, await MacDiagnostics.VerifyVolumeAsync(p, ct));

    private async Task RepairAsync(IProgress<string> p, CancellationToken ct) =>
        Report(p, await MacDiagnostics.RepairVolumeAsync(p, ct));

    private async Task SysInfoAsync(IProgress<string> p, CancellationToken ct) =>
        p.Report(await MacDiagnostics.SystemHealthReportAsync(p, ct));

    private async Task ProcessesAsync(IProgress<string> p, CancellationToken ct)
    {
        var list = await MacProcesses.ListAsync(ct);
        p.Report($"{"PID",-7}{"CPU%",6}{"RAM%",6}{"RSS",10}  {"STATE",-8}COMMAND");
        foreach (var pr in list.Take(60))
            p.Report($"{pr.Pid,-7}{pr.Cpu,5:0.#}%{pr.MemPct,5:0.#}%{ThemeManager.HumanizeBytes(pr.RssBytes),10}  {pr.State,-8}{pr.Command}");
        p.Report($"({list.Count} procesos totales)");
    }

    private async Task MemoryAsync(IProgress<string> p, CancellationToken ct)
    {
        var mem = await MacProcesses.MemoryAsync();
        if (mem is null) { Report(p, new OpResult(false, "vm_stat sin datos")); return; }
        p.Report($"Total:      {ThemeManager.HumanizeBytes(mem.TotalBytes)}");
        p.Report($"Activa:     {ThemeManager.HumanizeBytes(mem.ActiveBytes)}");
        p.Report($"Inactiva:   {ThemeManager.HumanizeBytes(mem.InactiveBytes)}");
        p.Report($"Wired:      {ThemeManager.HumanizeBytes(mem.WiredBytes)}");
        p.Report($"Comprimida: {ThemeManager.HumanizeBytes(mem.CompressedBytes)}");
        p.Report($"Libre:      {ThemeManager.HumanizeBytes(mem.FreeBytes)}");
    }

    private async Task BrewAsync(IProgress<string> p, CancellationToken ct)
    {
        if (!await MacStore.IsBrewInstalledAsync(ct))
        {
            p.Report("[!] " + MacLoc.L("Brew_NotFound"));
            p.Report("$ " + MacStore.BrewInstallCommand);
            p.Report("    " + MacLoc.L("Brew_Install_Guide"));
            return;
        }
        var installed = await MacStore.InstalledAsync(casks: true, ct);
        p.Report($"Casks instalados: {installed.Count}");
        foreach (var pkg in installed.Take(25)) p.Report($"  {pkg.Name}  {pkg.Version}");
        Report(p, await MacStore.UpgradeAsync(name: null, casks: true, p, ct));
    }

    private async Task ShareAsync(IProgress<string> p, CancellationToken ct)
    {
        var shares = await MacShare.MountedSharesAsync();
        p.Report(shares.Count > 0
            ? "Volúmenes SMB: " + string.Join(", ", shares)
            : "Sin volúmenes SMB montados. Monta uno desde Finder o usa rsync directo.");
        p.Report("Ejemplo: rsync -avz ~/Documentos /Volumes/BackupMac/");
        if (MacShare.IsFtpRunning) p.Report("FTP: servidor activo (móviles).");
    }

    private async Task EnergyAsync(IProgress<string> p, CancellationToken ct) =>
        p.Report(await MacEnergy.ReportAsync(ct));

    private async Task MdmAsync(IProgress<string> p, CancellationToken ct) =>
        p.Report(await MacPolicy.StatusReportAsync(ct));

    private async Task BackupsAsync(IProgress<string> p, CancellationToken ct)
    {
        var backups = await MacBackups.ListAsync();
        if (backups.Count == 0)
        {
            Report(p, new OpResult(true, MacLoc.L("Beta_Revert_Empty")));
            return;
        }
        p.Report($"{backups.Count} respaldos encontrados:");
        foreach (var b in backups.Take(20))
            p.Report($"  [{b.CreatedAt:yyyy-MM-dd HH:mm}] {b.Kind}: {b.Description}");
        Report(p, await MacBackups.RevertAllAsync(p, ct));
    }
}
