using System.Collections.Concurrent;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using OmegaSolver.Core;
using OmegaSolver.Features;
using OmegaSolver.Modules.Cleanup;
using OmegaSolver.Modules.Downloads;
using OmegaSolver.Modules.Extensions;
using OmegaSolver.Modules.Manual;
using OmegaSolver.Modules.Share;
using OmegaSolver.Modules.Store;
using OmegaSolver.Modules.Toolbox;

namespace OmegaSolver.UI;

public partial class MainWindow : Window
{
    private readonly ConcurrentQueue<string> _pendingLog = new();
    private readonly List<string> _logHistory = new();
    private readonly List<DispatcherTimer> _timers = new();
    private bool _flushScheduled;
    private bool _initializing = true;
    private string _themeName = Palettes.DefaultTheme;
    private string _subColorName = string.Empty;

    public Palette? CurrentPalette => Palettes.Current();

    public MainWindow()
    {
        InitializeComponent();
        Ui.Main = this;
        NativeMethods.SetTaskbarIdentity();
        try { if (Logos.Main is not null) Icon = Logos.Main; } catch { }
        try { if (Logos.Main is not null) imgAppLogo.Source = Logos.Main; } catch { }

        Log.Line += OnLogLine;

        SystemProfileService.Initialize(SystemProfileService.Get());

        RestoreStartupState();
        _initializing = false;

        SetModeUI(false);
        ApplyLanguage();
        Log.Write(Loc.Get("Log_AppStart"));

        WireEvents();

        Loaded += OnLoaded;
        Closed += OnClosed;

        DownloadCenter.Changed += RefreshDownloadBadge;
        Closing += OnClosingDownloads;
        RefreshDownloadBadge();
    }

    private void RefreshDownloadBadge()
    {
        try
        {
            int active = DownloadCenter.ActiveCount();
            lblSideDlBadge.Text = active.ToString();
            bdSideDlBadge.Visibility = active > 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        catch { }
    }

    private void OnClosingDownloads(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        int active = DownloadCenter.ActiveCount();
        if (active == 0) return;
        var answer = MessageBox.Show(this,
            Loc.Get("Dl_ClosePrompt", active),
            "OmegaSolver", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (answer != MessageBoxResult.Yes)
        {
            e.Cancel = true;
            return;
        }
        DownloadCenter.CancelAllActive();
    }

    // ---------------------------------------------------------------- startup

    private void RestoreStartupState()
    {
        Loc.LoadSavedLanguage();

        bool savedLow = Palettes.GetLowMode();
        chkLowMode.IsChecked = savedLow;

        _subColorName = Palettes.GetSavedSubColor()
            ?? (Palettes.SubColorNames.Count > 0 ? Palettes.SubColorNames[0] : string.Empty);

        _themeName = Palettes.GetSavedTheme();
        if (!Palettes.ThemeNames.Contains(_themeName) && !Palettes.IsOmegaStyle(_themeName))
            _themeName = Palettes.DefaultTheme;

        try
        {
            if (Palettes.IsOmegaStyle(_themeName))
            {
                var palette = Palettes.GetSubColor(_subColorName);
                if (palette is not null) Palettes.Apply(Resources, palette);
                ApplyOmegaSolverEffects();
                Log.Write(Loc.Get("Log_OmegaRestored", _subColorName));
            }
            else
            {
                var palette = Palettes.GetTheme(_themeName);
                if (palette is not null)
                {
                    Palettes.Apply(Resources, palette);
                    Log.Write(Loc.Get("Log_ThemeRestored", _themeName));
                }
            }
        }
        catch (Exception ex) { Log.Write(Loc.Get("Log_ThemeError", ex.Message)); }

        if (savedLow)
        {
            ApplyLowMode(true);
            Log.Write(Loc.Get("Log_LowModeRestored"));
        }
    }

    // ---------------------------------------------------------------- logging

    private void OnLogLine(string text)
    {
        _pendingLog.Enqueue(text);
        if (_flushScheduled) return;
        _flushScheduled = true;
        try { Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(FlushLog)); }
        catch { _flushScheduled = false; }
    }

    private void FlushLog()
    {
        _flushScheduled = false;
        bool changed = false;
        while (_pendingLog.TryDequeue(out var line))
        {
            _logHistory.Add(line);
            changed = true;
        }
        if (!changed) return;
        if (_logHistory.Count > 4000) _logHistory.RemoveRange(0, _logHistory.Count - 4000);
        txtLog.Text = string.Join(Environment.NewLine, _logHistory);
        txtLog.ScrollToEnd();
    }

    // ---------------------------------------------------------------- public shell API

    public void SetStatusText(string text) => lblStatus.Text = text;

    public void SetRecommendations(string text) => txtRecommendations.Text = text;

    public bool IsAdvancedMode => chkAdvanced.IsChecked == true;

    public bool IsLowMode => chkLowMode.IsChecked == true;

    public string LanguageCode => Loc.Language;

    public string ThemeName => _themeName;

    public string SubColorName => _subColorName;

    public void SetLanguageCode(string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return;
        code = code.Trim().ToUpperInvariant();
        if (!Loc.Languages.Contains(code)) return;
        if (!string.Equals(Loc.Language, code, StringComparison.Ordinal))
        {
            Loc.SetLanguage(code);
            Log.Write(Loc.Get("Log_LangChanged", code));
        }
        ApplyLanguage();
    }

    public void SetThemeName(string? theme)
    {
        if (string.IsNullOrWhiteSpace(theme)) return;
        if (string.Equals(_themeName, theme, StringComparison.Ordinal)) return;
        _themeName = theme;
        ApplyThemeSelection();
    }

    public void SetSubColorName(string? name)
    {
        name = string.IsNullOrWhiteSpace(name) ? string.Empty : name.Trim();
        if (string.Equals(_subColorName, name, StringComparison.Ordinal)) return;
        _subColorName = name;
        ApplySubColorSelection();
    }

    public void SetLowModeEnabled(bool enable)
    {
        if (chkLowMode.IsChecked == enable) return;
        chkLowMode.IsChecked = enable;
    }

    public void ApplyLanguageNow() => ApplyLanguage();

    // ---------------------------------------------------------------- lifecycle

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        ViewLoader.MainBounds(this);
        try { NativeMethods.ApplyChrome(this); } catch { }

        AddTimer(500, () =>
        {
            try { _ = DiagnosticsService.RunAsync(true); Log.Write(Loc.Get("Log_InitialDiag")); }
            catch (Exception ex) { Log.Write(Loc.Get("Log_DiagError", ex.Message)); }
        });
        AddTimer(700, () =>
        {
            try { _ = DriveService.RefreshAsync(); }
            catch (Exception ex) { Log.Write(Loc.Get("Drive_DetectError", ex.Message)); }
        });
        AddTimer(3000, () =>
        {
            try { Log.Write(Loc.Get("Log_CheckUpdates")); _ = UpdateService.CheckAsync(false); }
            catch (Exception ex) { Log.Write(Loc.Get("Update_FailedLog", ex.Message)); }
        });
        AddTimer(6000, () => { try { _ = EcmService.CheckAsync(); } catch { } });

        Ui.SetStatus(Loc.Get("Status_Ready"));
    }

    private void AddTimer(int milliseconds, Action tick)
    {
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(milliseconds) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            try { tick(); } catch { }
        };
        _timers.Add(timer);
        timer.Start();
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        foreach (var timer in _timers)
        {
            try { timer.Stop(); } catch { }
        }
        _timers.Clear();
        Log.Line -= OnLogLine;
    }

    // ---------------------------------------------------------------- events

    private void WireEvents()
    {
        DragArea.MouseLeftButtonDown += (_, e) =>
        {
            try { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); } catch { }
        };
        TitleBar.MouseLeftButtonDown += (_, e) =>
        {
            try
            {
                if (e.OriginalSource is Button or ComboBox or ComboBoxItem or CheckBox or TextBlock) return;
                if (e.ButtonState == MouseButtonState.Pressed) DragMove();
            }
            catch { }
        };

        btnMin.Click += (_, _) => WindowState = WindowState.Minimized;
        btnMax.Click += (_, _) =>
        {
            if (WindowState == WindowState.Maximized)
            {
                WindowState = WindowState.Normal;
                MainBorder.CornerRadius = new CornerRadius(6);
                SetChromeIcon("IcoMax");
            }
            else
            {
                WindowState = WindowState.Maximized;
                MainBorder.CornerRadius = new CornerRadius(0);
                SetChromeIcon("IcoRestore");
            }
        };
        btnClose.Click += (_, _) => Close();

        btnCheckUpdate.Click += async (_, _) => await UpdateService.CheckAsync(true);
        btnUpdateBadge.Click += async (_, _) => await UpdateService.BadgeClickedAsync();

        chkLowMode.Checked += (_, _) => ApplyLowMode(true);
        chkLowMode.Unchecked += (_, _) => ApplyLowMode(false);

        chkAdvanced.Checked += (_, _) =>
        {
            SetModeUI(true);
            Log.Write(Loc.Get("Log_AdvancedOn"));
        };
        chkAdvanced.Unchecked += (_, _) =>
        {
            SetModeUI(false);
            Log.Write(Loc.Get("Log_BasicOn"));
        };

        btnSideStore.Click += (_, _) => StoreWindow.Show(this);
        btnSideTools.Click += (_, _) => WinUtilityWindow.Show(this);
        btnSideShare.Click += (_, _) => ShareWindow.Show(this);
        btnSideOs.Click += (_, _) => OsDownloadWindow.Show(this);
        btnSideDl.Click += (_, _) => DownloadsWindow.Show(this);
        btnSideManual.Click += (_, _) => ManualWindow.Show(this);
        btnSideExt.Click += (_, _) => ExtensionsWindow.Show(this);

        btnSideAnalyze.Click += (_, _) =>
        {
            Ui.SetStatus(Loc.Get("Status_Analyzing"));
            _ = DiagnosticsService.RunAsync(true).ContinueWith(_ => Ui.SetStatus(Loc.Get("Status_Ready")));
        };

        btnSideRevert.Click += async (_, _) => await RepairOps.RevertAsync();
        btnSideSettings.Click += (_, _) => SettingsWindow.Show(this);
        btnOfficeAdv.Click += (_, _) => OfficeWindow.Show(this);

        cmbRepairDriveBasic.SelectionChanged += (_, _) => DriveService.UpdateState();
        cmbRepairDriveAdv.SelectionChanged += (_, _) => DriveService.UpdateState();
        btnRefreshDrivesBasic.Click += async (_, _) => await DriveService.RefreshAsync();
        btnRefreshDrivesAdv.Click += async (_, _) => await DriveService.RefreshAsync();

        btnSfcBasic.Click += async (_, _) => await RepairOps.SfcAsync();
        btnSfcAdv.Click += async (_, _) => await RepairOps.SfcAsync();
        btnDismBasic.Click += async (_, _) => await RepairOps.DismAsync();
        btnDismAdv.Click += async (_, _) => await RepairOps.DismAsync();
        btnChkDskBasic.Click += async (_, _) => await RepairOps.ChkdskAsync();
        btnChkDskAdv.Click += async (_, _) => await RepairOps.ChkdskAsync();
        btnDefragBasic.Click += async (_, _) => await RepairOps.DefragAsync();
        btnDefragAdv.Click += async (_, _) => await RepairOps.DefragAsync();
        btnMaxPowerBasic.Click += async (_, _) => await RepairOps.MaxPowerAsync();
        btnMaxPowerAdv.Click += async (_, _) => await RepairOps.MaxPowerAsync();

        btnFlushDnsBasic.Click += async (_, _) => await RepairOps.FlushDnsAsync();
        btnFlushDnsAdv.Click += async (_, _) => await RepairOps.FlushDnsAsync();
        btnResetNetBasic.Click += async (_, _) => await RepairOps.ResetNetAsync();
        btnResetNetAdv.Click += async (_, _) => await RepairOps.ResetNetAsync();
        btnQoSBasic.Click += async (_, _) => await RepairOps.QosAsync();
        btnQoSAdv.Click += async (_, _) => await RepairOps.QosAsync();

        btnTempBasic.Click += async (_, _) => await CleanupOps.TempAsync();
        btnTempAdv.Click += async (_, _) => await CleanupOps.TempAsync();
        btnDeepCleanBasic.Click += async (_, _) => await CleanupOps.DeepCleanAsync();
        btnDeepCleanAdv.Click += async (_, _) => await CleanupOps.DeepCleanAsync();
        btnLogCleanBasic.Click += async (_, _) => await CleanupOps.LogsCleanAsync();
        btnLogCleanAdv.Click += async (_, _) => await CleanupOps.LogsCleanAsync();
        btnFullRepairBasic.Click += async (_, _) => await RepairOps.FullRepairAsync();
        btnFullRepairAdv.Click += async (_, _) => await RepairOps.FullRepairAsync();
        btnFullCleanBasic.Click += async (_, _) => await CleanupOps.OneClickAsync();
        btnFullCleanAdv.Click += async (_, _) => await CleanupOps.OneClickAsync();

        btnCreateRestorePointBasic.Click += async (_, _) => await RepairOps.RestorePointAsync();
        btnCreateRestorePointAdv.Click += async (_, _) => await RepairOps.RestorePointAsync();
        btnStartupManagerBasic.Click += async (_, _) => await RepairOps.StartupManagerAsync();
        btnStartupManagerAdv.Click += async (_, _) => await RepairOps.StartupManagerAsync();
        btnAnalyzeUpdatesAdv.Click += async (_, _) => await RepairOps.AnalyzeUpdatesAsync();
        btnDeleteLockedFileAdv.Click += async (_, _) => await CleanupOps.DeleteLockedFileAsync();
        btnCleanupDriversAdv.Click += async (_, _) => await CleanupOps.DriversCleanupAsync();
    }

    // ---------------------------------------------------------------- theme / subcolor

    private void ApplyThemeSelection()
    {
        if (_initializing) return;
        var selected = _themeName;
        if (string.IsNullOrWhiteSpace(selected)) return;

        Palettes.SaveTheme(selected);
        if (Palettes.IsOmegaStyle(selected))
        {
            if (!Palettes.HasWarningAck())
            {
                var choice = MessageBox.Show(Loc.Get("Omega_Warning_Message"), Loc.Get("Omega_Warning_Title"),
                    MessageBoxButton.YesNo, MessageBoxImage.Warning);
                if (choice != MessageBoxResult.Yes)
                {
                    _themeName = Palettes.DefaultTheme;
                    Palettes.SaveTheme(_themeName);
                    ResetOmegaSolverEffects();
                    var fallback = Palettes.GetTheme(_themeName);
                    if (fallback is not null) Palettes.Apply(Resources, fallback);
                    return;
                }
                Palettes.SetWarningAck();
            }

            if (string.IsNullOrWhiteSpace(_subColorName) && Palettes.SubColorNames.Count > 0)
                _subColorName = Palettes.SubColorNames[0];
            if (!string.IsNullOrWhiteSpace(_subColorName)) Palettes.SaveSubColor(_subColorName);

            var palette = Palettes.GetSubColor(_subColorName);
            if (palette is not null) Palettes.Apply(Resources, palette);
            ApplyOmegaSolverEffects();
            Log.Write(Loc.Get("Log_OmegaOn", _subColorName));
        }
        else
        {
            Palettes.SaveSubColor(null);
            ResetOmegaSolverEffects();
            var palette = Palettes.GetTheme(selected);
            if (palette is not null) Palettes.Apply(Resources, palette);
            Log.Write(Loc.Get("Log_ThemeApplied", selected));
        }
    }

    private void ApplySubColorSelection()
    {
        if (_initializing) return;
        if (!Palettes.IsOmegaStyle(_themeName)) return;
        if (string.IsNullOrWhiteSpace(_subColorName)) return;
        var palette = Palettes.GetSubColor(_subColorName);
        if (palette is null) return;
        Palettes.SaveSubColor(_subColorName);
        Palettes.Apply(Resources, palette);
        ApplyOmegaSolverEffects();
        Log.Write(Loc.Get("Log_OmegaOn", _subColorName));
    }

    // ---------------------------------------------------------------- theme effects

    private bool LowModeActive => chkLowMode.IsChecked == true;

    private void ApplyOmegaSolverEffects()
    {
        try
        {
            FontFamily = new FontFamily("Rajdhani, Orbitron, Michroma, Consolas, Lucida Console, Segoe UI");
            lblAppTitle.Text = Loc.Get("Omega_Title");
            lblAppTitle.FontSize = 15;
            lblAppTitle.FontWeight = FontWeights.Black;
            lblAppVersion.Text = Loc.Get("Omega_Version");

            if (LowModeActive)
            {
                lblAppTitle.Effect = null;
                MainBorder.Effect = null;
                MainBorder.BorderThickness = new Thickness(1);
                return;
            }

            var glowColor = Palettes.GlowColor(Palettes.Current());
            lblAppTitle.Effect = new DropShadowEffect
            {
                Color = glowColor, BlurRadius = 18, ShadowDepth = 0, Opacity = 0.95
            };
            MainBorder.Effect = new DropShadowEffect
            {
                Color = glowColor, BlurRadius = 22, ShadowDepth = 0, Opacity = 0.55
            };
            MainBorder.BorderThickness = new Thickness(1);
        }
        catch (Exception ex) { Log.Write(Loc.Get("Log_OmegaEffectError", ex.Message)); }
    }

    private void ResetOmegaSolverEffects()
    {
        try
        {
            FontFamily = new FontFamily("Segoe UI");
            lblAppTitle.Text = Loc.Get("App_Title");
            lblAppTitle.FontSize = 15;
            lblAppTitle.FontWeight = FontWeights.SemiBold;
            lblAppTitle.Effect = null;
            lblAppVersion.Text = Loc.Get("App_Version");
            MainBorder.Effect = null;
            MainBorder.BorderThickness = new Thickness(1);
        }
        catch { }
    }

    private void ApplyLowMode(bool enable)
    {
        try
        {
            if (enable)
            {
                MainBorder.Effect = null;
                lblAppTitle.Effect = null;
                MainBorder.BorderThickness = new Thickness(1);
                Log.Write(Loc.Get("LowMode_Enabled"));
            }
            else
            {
                if (Palettes.IsOmegaStyle(_themeName)) ApplyOmegaSolverEffects();
                MainBorder.BorderThickness = new Thickness(1);
                Log.Write(Loc.Get("LowMode_Disabled"));
            }
            Palettes.SaveLowMode(enable);
        }
        catch (Exception ex) { Log.Write(Loc.Get("LowMode_Error", ex.Message)); }
    }

    private void SetChromeIcon(string geometryKey)
    {
        try
        {
            if (TryFindResource(geometryKey) is not Geometry geometry) return;
            var stroke = TryFindResource("ThemeSecondaryText") as Brush ?? Brushes.White;
            btnMax.Content = new System.Windows.Shapes.Path
            {
                Data = geometry,
                Stroke = stroke,
                StrokeThickness = 1.3,
                Width = 11,
                Height = 11,
                Stretch = Stretch.Uniform
            };
        }
        catch { }
    }

    // ---------------------------------------------------------------- mode / language

    public void SetModeUI(bool advanced)
    {
        if (advanced)
        {
            gridBasic.Visibility = Visibility.Collapsed;
            gridAdvanced.Visibility = Visibility.Visible;
            statsPanel.Visibility = Visibility.Visible;
            logPanel.Visibility = Visibility.Visible;
            colPowerShell.Visibility = Visibility.Visible;
            colComponents.Visibility = Visibility.Visible;
            quickActionsPanel.Visibility = Visibility.Collapsed;
        }
        else
        {
            gridBasic.Visibility = Visibility.Visible;
            gridAdvanced.Visibility = Visibility.Collapsed;
            statsPanel.Visibility = Visibility.Visible;
            logPanel.Visibility = Visibility.Collapsed;
            colPowerShell.Visibility = Visibility.Collapsed;
            colComponents.Visibility = Visibility.Collapsed;
            quickActionsPanel.Visibility = Visibility.Visible;
        }
        DriveService.UpdateState();
    }

    private void ApplyLanguage()
    {
        try
        {
            chkAdvanced.Content = Loc.Get("Check_Advanced");
            chkLowMode.Content = Loc.Get("Check_LowMode");

            lblSideHeader.Text = Loc.Get("Side_Header");
            lblSideStore.Text = Loc.Get("Side_Store");
            lblSideTools.Text = Loc.Get("Side_Tools");
            lblSideShare.Text = Loc.Get("Side_Share");
            lblSideOs.Text = Loc.Get("Side_Os");
            lblSideDl.Text = Loc.Get("Side_Downloads");
            lblSideAnalyze.Text = Loc.Get("Side_Analyze");
            lblSideManual.Text = Loc.Get("Side_Manual");
            lblSideExt.Text = Loc.Get("Side_Ext");
            lblSideExtBadge.Text = Loc.Get("Side_ExtBadge");
            lblSideRevert.Text = Loc.Get("Side_Revert");
            lblSideUpdate.Text = Loc.Get("Side_Update");
            lblSideSettings.Text = Loc.Get("Side_Settings");
            lblSideMode.Text = Loc.Get("Side_Mode");

            btnSideStore.ToolTip = Loc.Get("Toolbar_OpenStore_Tip");
            btnSideTools.ToolTip = Loc.Get("Btn_WinUtil_Tip");
            btnSideOs.ToolTip = Loc.Get("Os_Tooltip");
            btnSideDl.ToolTip = Loc.Get("Dl_SideTip");
            btnSideExt.ToolTip = Loc.Get("Ext_Tooltip");
            btnUpdateBadge.ToolTip = Loc.Get("Toolbar_UpdateBadge_Tip");
            btnCheckUpdate.ToolTip = Loc.Get("UpdateCheck_Tooltip");
            chkLowMode.ToolTip = Loc.Get("Toolbar_LowMode_Tip");
            btnMin.ToolTip = Loc.Get("Toolbar_Minimize");
            btnMax.ToolTip = Loc.Get("Toolbar_Maximize");
            btnClose.ToolTip = Loc.Get("Toolbar_Close");

            lblLblPC.Text = Loc.Get("Lbl_PC");
            lblLblWindows.Text = Loc.Get("Lbl_Windows");
            lblLblPowerShell.Text = Loc.Get("Lbl_PowerShell");
            lblLblComponents.Text = Loc.Get("Lbl_Components");
            lblStatsHeading.Text = Loc.Get("Stats_Heading");
            lblStatsSubtitle.Text = Loc.Get("Stats_Subtitle");
            lblStatsSummary.Text = Loc.Get("Stats_Summary");

            lblBasicRepairHeading.Text = Loc.Get("Basic_RepairHeading");
            lblTargetDiskBasic.Text = Loc.Get("Label_TargetDisk");
            btnRefreshDrivesBasic.Content = Loc.Get("Btn_Refresh");
            lblSubRepair.Text = Loc.Get("Sub_Repair");
            btnSfcBasic.Content = Loc.Get("Btn_RepairWindows");
            btnDismBasic.Content = Loc.Get("Btn_RecoverSystem");
            btnChkDskBasic.Content = Loc.Get("Btn_CheckDisk");
            btnDefragBasic.Content = Loc.Get("Btn_DefragDisk");
            btnMaxPowerBasic.Content = Loc.Get("Btn_MaxPerformance");
            lblSubSecurity.Text = Loc.Get("Sub_Security");
            btnCreateRestorePointBasic.Content = Loc.Get("Btn_RestorePoint");
            btnStartupManagerBasic.Content = Loc.Get("Btn_StartupManager");
            btnFullRepairBasic.Content = Loc.Get("Btn_RepairAll");

            lblBasicCleanHeading.Text = Loc.Get("Basic_CleanHeading");
            btnTempBasic.Content = Loc.Get("Btn_TempCleanup");
            btnDeepCleanBasic.Content = Loc.Get("Btn_DeepClean");
            btnLogCleanBasic.Content = Loc.Get("Btn_ClearHistory");
            lblSubInternet.Text = Loc.Get("Sub_Internet");
            btnFlushDnsBasic.Content = Loc.Get("Btn_FixInternet");
            btnResetNetBasic.Content = Loc.Get("Btn_RestartNetwork");
            btnQoSBasic.Content = Loc.Get("Btn_SpeedNetwork");
            btnFullCleanBasic.Content = Loc.Get("Btn_CleanAll");
            lblTipHeading.Text = Loc.Get("Tip_Heading");
            lblTipText.Text = Loc.Get("Tip_Text");

            lblAdvSystemHeading.Text = Loc.Get("Adv_SystemHeading");
            lblTargetDiskAdv.Text = Loc.Get("Label_TargetDiskAdv");
            btnRefreshDrivesAdv.Content = Loc.Get("Btn_RefreshDrives");
            btnSfcAdv.Content = Loc.Get("Btn_RunSFC");
            btnDismAdv.Content = Loc.Get("Btn_RepairDISM");
            btnChkDskAdv.Content = Loc.Get("Btn_RepairCHKDSK");
            btnDefragAdv.Content = Loc.Get("Btn_DefragUnit");
            btnMaxPowerAdv.Content = Loc.Get("Btn_HighPerf");
            lblAdvNetworkHeading.Text = Loc.Get("Adv_NetworkHeading");
            btnFlushDnsAdv.Content = Loc.Get("Btn_ClearDNSCache");
            btnResetNetAdv.Content = Loc.Get("Btn_ResetWinsock");
            btnQoSAdv.Content = Loc.Get("Btn_ConfigQoS");
            lblSubSystemTools.Text = Loc.Get("Sub_SystemTools");
            btnCreateRestorePointAdv.Content = Loc.Get("Btn_RestorePoint");
            btnStartupManagerAdv.Content = Loc.Get("Btn_StartupManager");
            btnAnalyzeUpdatesAdv.Content = Loc.Get("Btn_AnalyzeUpdates");
            lblAdvMaintHeading.Text = Loc.Get("Adv_MaintHeading");
            btnTempAdv.Content = Loc.Get("Btn_TempCleanAdv");
            btnDeepCleanAdv.Content = Loc.Get("Btn_DeepCleanWinUpd");
            btnLogCleanAdv.Content = Loc.Get("Btn_CleanLogsWinSxS");
            lblSubAdvancedTools.Text = Loc.Get("Sub_AdvancedTools");
            btnDeleteLockedFileAdv.Content = Loc.Get("Btn_LockedFiles");
            btnCleanupDriversAdv.Content = Loc.Get("Btn_DriverCleanup");
            btnFullRepairAdv.Content = Loc.Get("Btn_OneClickRepair");
            btnFullCleanAdv.Content = Loc.Get("Btn_OneClickClean");

            lblRecHeading.Text = Loc.Get("Rec_Heading");
            lblLogHeading.Text = Loc.Get("Log_Heading");
            lblFooterNotice.Text = Loc.Get("Footer_Notice");

            QuickActions.RefreshLabels(this);
            OfficeWindow.RefreshLabels(this);

            Ui.SetStatus(Loc.Get("Status_Ready"));
        }
        catch (Exception ex)
        {
            Log.Write("! Error aplicando idioma: " + ex.Message);
        }
    }
}