using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using OmegaSolver.Core;
using OmegaSolver.UI;

namespace OmegaSolver.Features;

/// <summary>
/// Ventana de AJUSTES V5: comportamiento de seguridad, perfil, autolimpieza
/// programable, rutas, botones personalizados editables y un panel avanzado
/// visible solo en modo avanzado.
/// </summary>
public static class SettingsWindow
{
    public static void Show(MainWindow owner)
    {
        try
        {
            var palette = owner.CurrentPalette ?? Palettes.Current();
            if (palette is null) return;

            var values = new Dictionary<string, string>
            {
                ["stTitle"] = Loc.Get("St_Title"),
                ["stHeader"] = Loc.Get("St_Header"),
                ["stSub"] = Loc.Get("St_Sub"),
                ["stAppearanceH"] = Loc.Get("St_Appearance_H"),
                ["stLang"] = Loc.Get("St_Lang"),
                ["stTheme"] = Loc.Get("St_Theme"),
                ["stSubColor"] = Loc.Get("St_SubColor"),
                ["stTerminal"] = Loc.Get("St_ShowTerminal"),
                ["stBack"] = Loc.Get("St_Background"),
                ["stBehaviorH"] = Loc.Get("St_Behavior_H"),
                ["stConfirm"] = Loc.Get("St_Confirm"),
                ["stRestore"] = Loc.Get("St_Restore"),
                ["stReport"] = Loc.Get("St_Report"),
                ["stProfH"] = Loc.Get("St_Profile_H"),
                ["stProfAsk"] = Loc.Get("St_Profile_Ask"),
                ["stProfChange"] = Loc.Get("St_Profile_Change"),
                ["stAutoCleanH"] = Loc.Get("St_AutoClean_H"),
                ["stAuto"] = Loc.Get("St_AutoClean"),
                ["stAutoMode"] = Loc.Get("St_AutoMode"),
                ["stAutoModeHint"] = Loc.Get("St_AutoMode_Hint"),
                ["stMinutes"] = Loc.Get("St_Minutes"),
                ["stAutoTime"] = Loc.Get("St_AutoTime"),
                ["stAutoTimeHint"] = Loc.Get("St_AutoTime_Hint"),
                ["stAutoStartupHint"] = Loc.Get("St_AutoStartup_Hint"),
                ["stBrowsers"] = Loc.Get("St_Browsers"),
                ["stRunAuto"] = Loc.Get("St_RunAuto"),
                ["stPathsH"] = Loc.Get("St_Paths_H"),
                ["stPathsHint"] = Loc.Get("St_Paths_Hint"),
                ["stButtonsH"] = Loc.Get("St_Buttons_H"),
                ["stBtnName"] = Loc.Get("St_BtnName"),
                ["stBtnPath"] = Loc.Get("St_BtnPath"),
                ["stBtnArgs"] = Loc.Get("St_BtnArgs"),
                ["stBtnAsk"] = Loc.Get("St_BtnAsk"),
                ["stBrowse"] = Loc.Get("St_Browse"),
                ["stAdd"] = Loc.Get("St_Add"),
                ["stUpdate"] = Loc.Get("St_Update"),
                ["stRemove"] = Loc.Get("St_Remove"),
                ["stUp"] = Loc.Get("St_Up"),
                ["stDown"] = Loc.Get("St_Down"),
                ["stTest"] = Loc.Get("St_Test"),
                ["stButtonsHint"] = Loc.Get("St_Buttons_Hint"),
                ["stAdvancedH"] = Loc.Get("St_Advanced_H"),
                ["stAdvancedDesc"] = Loc.Get("St_Advanced_Desc"),
                ["stOpenData"] = Loc.Get("St_OpenData"),
                ["stOpenReports"] = Loc.Get("St_OpenReports"),
                ["stReset"] = Loc.Get("St_Reset"),
                ["stOpenLogs"] = Loc.Get("St_OpenLogs"),
                ["stSave"] = Loc.Get("St_Save"),
                ["stCancel"] = Loc.Get("Opt_Cancel")
            };

            var window = ViewLoader.Load("Settings", values);
            ViewLoader.Prepare(window, palette, "SF", owner);
            try { if (Logos.Main is not null) window.Icon = Logos.Main; } catch { }

            var chkTerminal = ViewLoader.Find<CheckBox>(window, "chkStTerminal");
            var chkBackground = ViewLoader.Find<CheckBox>(window, "chkStBackground");
            var chkConfirm = ViewLoader.Find<CheckBox>(window, "chkStConfirm");
            var chkRestore = ViewLoader.Find<CheckBox>(window, "chkStRestore");
            var chkReport = ViewLoader.Find<CheckBox>(window, "chkStReport");
            var cmbAutoMode = ViewLoader.Find<ComboBox>(window, "cmbStAutoMode");
            var lblProfile = ViewLoader.Find<TextBlock>(window, "lblStProfile");
            var btnProfile = ViewLoader.Find<Button>(window, "btnStProfile");
            var btnProfileAsk = ViewLoader.Find<Button>(window, "btnStProfileAsk");
            var chkAuto = ViewLoader.Find<CheckBox>(window, "chkStAuto");
            var txtAutoMin = ViewLoader.Find<TextBox>(window, "txtStAutoMin");
            var txtAutoTime = ViewLoader.Find<TextBox>(window, "txtStAutoTime");
            var pnlInterval = ViewLoader.Find<StackPanel>(window, "pnlStInterval");
            var pnlDaily = ViewLoader.Find<StackPanel>(window, "pnlStDaily");
            var lblStartup = ViewLoader.Find<TextBlock>(window, "lblStStartupNote");
            var chkBrowsers = ViewLoader.Find<CheckBox>(window, "chkStBrowsers");
            var btnRunAuto = ViewLoader.Find<Button>(window, "btnStRunAuto");
            var txtPaths = ViewLoader.Find<TextBox>(window, "txtStPaths");
            var txtBtnName = ViewLoader.Find<TextBox>(window, "txtStBtnName");
            var txtBtnPath = ViewLoader.Find<TextBox>(window, "txtStBtnPath");
            var txtBtnArgs = ViewLoader.Find<TextBox>(window, "txtStBtnArgs");
            var chkBtnAsk = ViewLoader.Find<CheckBox>(window, "chkStBtnAsk");
            var btnBrowse = ViewLoader.Find<Button>(window, "btnStBrowse");
            var btnAdd = ViewLoader.Find<Button>(window, "btnStAdd");
            var btnUpdate = ViewLoader.Find<Button>(window, "btnStUpdate");
            var btnRemove = ViewLoader.Find<Button>(window, "btnStRemove");
            var btnUp = ViewLoader.Find<Button>(window, "btnStUp");
            var btnDown = ViewLoader.Find<Button>(window, "btnStDown");
            var btnTest = ViewLoader.Find<Button>(window, "btnStTest");
            var listButtons = ViewLoader.Find<ListBox>(window, "lstStButtons");
            var pnlAdvanced = ViewLoader.Find<StackPanel>(window, "pnlStAdvanced");
            var btnOpenData = ViewLoader.Find<Button>(window, "btnStOpenData");
            var btnOpenReports = ViewLoader.Find<Button>(window, "btnStOpenReports");
            var btnReset = ViewLoader.Find<Button>(window, "btnStReset");
            var btnLogs = ViewLoader.Find<Button>(window, "btnStLogs");
            var btnSave = ViewLoader.Find<Button>(window, "btnStSave");
            var btnCancel = ViewLoader.Find<Button>(window, "btnStCancel");
            var cmbStLang = ViewLoader.Find<ComboBox>(window, "cmbStLang");
            var cmbStTheme = ViewLoader.Find<ComboBox>(window, "cmbStTheme");
            var cmbStSubColor = ViewLoader.Find<ComboBox>(window, "cmbStSubColor");
            var pnlStSubColor = ViewLoader.Find<StackPanel>(window, "pnlStSubColor");

            var settings = Settings.Load();
            var buttons = new List<CustomButton>(settings.CustomButtons);
            int selectedIndex = -1;

            if (cmbAutoMode is not null)
            {
                cmbAutoMode.Items.Add(Loc.Get("St_AutoMode_Interval"));
                cmbAutoMode.Items.Add(Loc.Get("St_AutoMode_Daily"));
                cmbAutoMode.Items.Add(Loc.Get("St_AutoMode_Startup"));
                cmbAutoMode.SelectedIndex = settings.AutoCleanOnStartup ? 2 : settings.AutoCleanDaily ? 1 : 0;
            }

            if (chkTerminal is not null) chkTerminal.IsChecked = settings.ShowTerminal;
            if (chkBackground is not null) chkBackground.IsChecked = settings.BackgroundEnabled;
            if (chkConfirm is not null) chkConfirm.IsChecked = settings.ConfirmRisky;
            if (chkRestore is not null) chkRestore.IsChecked = settings.RestorePointBeforeClean;
            if (chkReport is not null) chkReport.IsChecked = settings.ShowCleanupReport;
            if (chkAuto is not null) chkAuto.IsChecked = settings.AutoCleanEnabled;
            if (txtAutoMin is not null) txtAutoMin.Text = settings.AutoCleanIntervalMinutes.ToString();
            if (txtAutoTime is not null) txtAutoTime.Text = settings.AutoCleanTime;
            if (chkBrowsers is not null) chkBrowsers.IsChecked = settings.AutoCleanBrowsers;
            if (txtPaths is not null) txtPaths.Text = string.Join("\r\n", settings.CustomCleanPaths);
            if (pnlAdvanced is not null) pnlAdvanced.Visibility = owner.IsAdvancedMode ? Visibility.Visible : Visibility.Collapsed;

            bool appearanceBusy = false;

            void SyncSubColorPanel()
            {
                bool omega = Palettes.IsOmegaStyle(owner.ThemeName);
                if (pnlStSubColor is not null)
                    pnlStSubColor.Visibility = omega ? Visibility.Visible : Visibility.Collapsed;
                if (cmbStSubColor is null) return;
                appearanceBusy = true;
                try
                {
                    cmbStSubColor.Items.Clear();
                    if (!omega) return;
                    foreach (var color in Palettes.SubColorNames)
                        cmbStSubColor.Items.Add(new ComboBoxItem { Content = Loc.StripEmoji(color), Tag = color });
                    var current = owner.SubColorName;
                    ComboBoxItem? match = null;
                    foreach (var item in cmbStSubColor.Items)
                    {
                        if (item is ComboBoxItem option && option.Tag is string tag &&
                            string.Equals(tag, current, StringComparison.Ordinal))
                        {
                            match = option;
                            break;
                        }
                    }
                    if (match is not null) cmbStSubColor.SelectedItem = match;
                    else if (cmbStSubColor.Items.Count > 0) cmbStSubColor.SelectedIndex = 0;
                }
                finally { appearanceBusy = false; }
            }

            void RestyleSettings()
            {
                try
                {
                    var current = Palettes.Current();
                    if (current is null) return;
                    ViewLoader.Style(window, current, "SF");
                    var background = Palettes.ToBrush(current["PanelBg"]);
                    if (background is not null) window.Background = background;
                }
                catch { }
            }

            if (cmbStLang is not null)
            {
                foreach (var lang in Loc.Languages) cmbStLang.Items.Add(lang);
                cmbStLang.SelectedItem = owner.LanguageCode;
            }

            if (cmbStTheme is not null)
            {
                foreach (var theme in Palettes.ThemeNames) cmbStTheme.Items.Add(theme);
                if (!cmbStTheme.Items.Contains(Palettes.OmegaStyle)) cmbStTheme.Items.Add(Palettes.OmegaStyle);
                cmbStTheme.SelectedItem = owner.ThemeName;
            }

            SyncSubColorPanel();

            if (cmbStLang is not null)
                cmbStLang.SelectionChanged += (_, _) =>
                {
                    if (cmbStLang.SelectedItem is string code) owner.SetLanguageCode(code);
                };

            if (cmbStTheme is not null)
                cmbStTheme.SelectionChanged += (_, _) =>
                {
                    if (appearanceBusy || cmbStTheme.SelectedItem is not string theme) return;
                    owner.SetThemeName(theme);
                    appearanceBusy = true;
                    try
                    {
                        if (!string.Equals(cmbStTheme.SelectedItem as string, owner.ThemeName, StringComparison.Ordinal))
                            cmbStTheme.SelectedItem = owner.ThemeName;
                    }
                    finally { appearanceBusy = false; }
                    SyncSubColorPanel();
                    RestyleSettings();
                };

            if (cmbStSubColor is not null)
                cmbStSubColor.SelectionChanged += (_, _) =>
                {
                    if (appearanceBusy || cmbStSubColor.SelectedItem is not ComboBoxItem { Tag: string sub }) return;
                    owner.SetSubColorName(sub);
                    RestyleSettings();
                };

            void RefreshModePanels()
            {
                int mode = cmbAutoMode?.SelectedIndex ?? 0;
                if (pnlInterval is not null) pnlInterval.Visibility = mode == 0 ? Visibility.Visible : Visibility.Collapsed;
                if (pnlDaily is not null) pnlDaily.Visibility = mode == 1 ? Visibility.Visible : Visibility.Collapsed;
                if (lblStartup is not null) lblStartup.Visibility = mode == 2 ? Visibility.Visible : Visibility.Collapsed;
            }

            void RefreshList()
            {
                try
                {
                    if (listButtons is null) return;
                    listButtons.Items.Clear();
                    foreach (var item in buttons)
                    {
                        string extra = string.IsNullOrWhiteSpace(item.Arguments) ? "" : "  " + item.Arguments;
                        string ask = item.AskBeforeRun ? "  [?]" : "";
                        listButtons.Items.Add(item.Name + "  -  " + item.ScriptPath + extra + ask);
                    }
                    if (selectedIndex >= 0 && selectedIndex < listButtons.Items.Count)
                        listButtons.SelectedIndex = selectedIndex;
                }
                catch { }
            }

            void RefreshProfile()
            {
                if (lblProfile is null) return;
                string profile = ProfileService.Get();
                lblProfile.Text = string.IsNullOrWhiteSpace(profile)
                    ? Loc.Get("St_Profile_None")
                    : Loc.Get("St_Profile_Current", profile);
            }

            void ClearForm()
            {
                if (txtBtnName is not null) txtBtnName.Text = string.Empty;
                if (txtBtnPath is not null) txtBtnPath.Text = string.Empty;
                if (txtBtnArgs is not null) txtBtnArgs.Text = string.Empty;
                if (chkBtnAsk is not null) chkBtnAsk.IsChecked = false;
            }

            void LoadForm(CustomButton button)
            {
                if (txtBtnName is not null) txtBtnName.Text = button.Name;
                if (txtBtnPath is not null) txtBtnPath.Text = button.ScriptPath;
                if (txtBtnArgs is not null) txtBtnArgs.Text = button.Arguments;
                if (chkBtnAsk is not null) chkBtnAsk.IsChecked = button.AskBeforeRun;
            }

            CustomButton? ReadForm()
            {
                string name = txtBtnName?.Text.Trim() ?? string.Empty;
                string path = txtBtnPath?.Text.Trim() ?? string.Empty;
                if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(path))
                {
                    MessageBox.Show(window, Loc.Get("St_BtnNeedBoth"), "OmegaSolver",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return null;
                }
                return new CustomButton
                {
                    Name = name,
                    ScriptPath = path,
                    Arguments = txtBtnArgs?.Text.Trim() ?? string.Empty,
                    AskBeforeRun = chkBtnAsk?.IsChecked == true
                };
            }

            RefreshModePanels();
            RefreshList();
            RefreshProfile();

            if (cmbAutoMode is not null) cmbAutoMode.SelectionChanged += (_, _) => RefreshModePanels();

            if (listButtons is not null)
            {
                listButtons.SelectionChanged += (_, _) =>
                {
                    selectedIndex = listButtons.SelectedIndex;
                    if (selectedIndex >= 0 && selectedIndex < buttons.Count) LoadForm(buttons[selectedIndex]);
                };
            }

            if (btnBrowse is not null)
            {
                btnBrowse.Click += (_, _) =>
                {
                    try
                    {
                        var dialog = new OpenFileDialog
                        {
                            Filter = "Scripts (*.ps1;*.cmd;*.bat;*.exe)|*.ps1;*.cmd;*.bat;*.exe|Todos (*.*)|*.*",
                            Title = Loc.Get("St_Browse_Title")
                        };
                        if (dialog.ShowDialog(window) == true && txtBtnPath is not null)
                            txtBtnPath.Text = dialog.FileName;
                    }
                    catch { }
                };
            }

            if (btnAdd is not null)
            {
                btnAdd.Click += (_, _) =>
                {
                    var created = ReadForm();
                    if (created is null) return;
                    buttons.Add(created);
                    selectedIndex = buttons.Count - 1;
                    ClearForm();
                    RefreshList();
                };
            }

            if (btnUpdate is not null)
            {
                btnUpdate.Click += (_, _) =>
                {
                    if (selectedIndex < 0 || selectedIndex >= buttons.Count)
                    {
                        MessageBox.Show(window, Loc.Get("St_SelectFirst"), "OmegaSolver",
                            MessageBoxButton.OK, MessageBoxImage.Information);
                        return;
                    }
                    var edited = ReadForm();
                    if (edited is null) return;
                    buttons[selectedIndex] = edited;
                    RefreshList();
                };
            }

            if (btnRemove is not null)
            {
                btnRemove.Click += (_, _) =>
                {
                    if (selectedIndex < 0 || selectedIndex >= buttons.Count) return;
                    buttons.RemoveAt(selectedIndex);
                    selectedIndex = -1;
                    ClearForm();
                    RefreshList();
                };
            }

            void Move(int delta)
            {
                if (selectedIndex < 0 || selectedIndex >= buttons.Count) return;
                int target = selectedIndex + delta;
                if (target < 0 || target >= buttons.Count) return;
                (buttons[selectedIndex], buttons[target]) = (buttons[target], buttons[selectedIndex]);
                selectedIndex = target;
                RefreshList();
            }

            if (btnUp is not null) btnUp.Click += (_, _) => Move(-1);
            if (btnDown is not null) btnDown.Click += (_, _) => Move(1);

            if (btnTest is not null)
            {
                btnTest.Click += (_, _) =>
                {
                    var candidate = ReadForm();
                    if (candidate is not null) CustomButtons.RunScript(candidate);
                };
            }

            if (btnLogs is not null)
            {
                btnLogs.Click += (_, _) =>
                {
                    try
                    {
                        Directory.CreateDirectory(Log.Directory);
                        Process.Start(new ProcessStartInfo(Log.Directory) { UseShellExecute = true });
                    }
                    catch { }
                };
            }

            if (btnProfile is not null)
            {
                btnProfile.Click += (_, _) =>
                {
                    try
                    {
                        ProfileService.Prompt(window, force: true);
                        PolicyGate.Apply(owner);
                        RefreshProfile();
                    }
                    catch { }
                };
            }

            if (btnProfileAsk is not null)
            {
                btnProfileAsk.Click += (_, _) =>
                {
                    try
                    {
                        ProfileService.Clear();
                        PolicyGate.Apply(owner);
                        RefreshProfile();
                        if (string.IsNullOrWhiteSpace(ProfileService.Get()))
                            Log.Write(Loc.Get("St_Profile_Ask_Log"));
                    }
                    catch { }
                };
            }

            if (btnOpenData is not null)
            {
                btnOpenData.Click += (_, _) =>
                {
                    try
                    {
                        Directory.CreateDirectory(AppPaths.StateDir);
                        Process.Start(new ProcessStartInfo(AppPaths.StateDir) { UseShellExecute = true });
                    }
                    catch { }
                };
            }

            if (btnOpenReports is not null)
            {
                btnOpenReports.Click += (_, _) =>
                {
                    try
                    {
                        Directory.CreateDirectory(AppPaths.ReportsDir);
                        Process.Start(new ProcessStartInfo(AppPaths.ReportsDir) { UseShellExecute = true });
                    }
                    catch { }
                };
            }

            void PersistFromUi()
            {
                settings.ShowTerminal = chkTerminal?.IsChecked == true;
                settings.BackgroundEnabled = chkBackground?.IsChecked == true;
                settings.ConfirmRisky = chkConfirm?.IsChecked == true;
                settings.RestorePointBeforeClean = chkRestore?.IsChecked == true;
                settings.ShowCleanupReport = chkReport?.IsChecked == true;
                settings.AutoCleanEnabled = chkAuto?.IsChecked == true;
                settings.AutoCleanBrowsers = chkBrowsers?.IsChecked == true;

                int mode = cmbAutoMode?.SelectedIndex ?? 0;
                settings.AutoCleanDaily = mode == 1;
                settings.AutoCleanOnStartup = mode == 2;

                int minutes = 60;
                if (int.TryParse(txtAutoMin?.Text.Trim(), out minutes)) { }
                settings.AutoCleanIntervalMinutes = Math.Clamp(minutes, 5, 10080);

                string time = txtAutoTime?.Text.Trim() ?? string.Empty;
                settings.AutoCleanTime = IsValidTime(time) ? time : "03:00";

                var paths = new List<string>();
                string raw = (txtPaths?.Text ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n');
                foreach (var line in raw.Split('\n'))
                {
                    string trimmed = line.Trim().Trim('"');
                    if (!string.IsNullOrWhiteSpace(trimmed)) paths.Add(trimmed);
                }
                settings.CustomCleanPaths = paths;
                settings.CustomButtons = buttons;
            }

            if (btnRunAuto is not null)
            {
                btnRunAuto.Click += async (_, _) =>
                {
                    try
                    {
                        PersistFromUi();
                        if (settings.Save()) AutoloadServices(owner);
                        await AutoClean.RunNowAsync();
                    }
                    catch (Exception ex)
                    {
                        Ui.ShowTaskError(Loc.Get("Auto_Title"), ex);
                    }
                };
            }

            if (btnReset is not null)
            {
                btnReset.Click += (_, _) =>
                {
                    if (!Confirm.Action(Loc.Get("St_Reset"), Loc.Get("St_ResetConfirm"))) return;
                    try
                    {
                        var fresh = new Settings();
                        if (!fresh.Save()) return;
                        try { CustomButtons.Render(owner); } catch { }
                        try { AutoClean.Start(); } catch { }
                        MessageBox.Show(window, Loc.Get("St_ResetDone"), "OmegaSolver",
                            MessageBoxButton.OK, MessageBoxImage.Information);
                        try { window.Close(); } catch { }
                    }
                    catch { }
                };
            }

            if (btnCancel is not null)
                btnCancel.Click += (_, _) => { try { window.Close(); } catch { } };

            if (btnSave is not null)
            {
                btnSave.Click += (_, _) =>
                {
                    try
                    {
                        PersistFromUi();
                        if (!settings.Save()) return;
                        Log.Write(Loc.Get("Settings_Log_Saved"));
                        try { CustomButtons.Render(owner); } catch { }
                        try { AutoClean.Start(); } catch { }
                        try { window.Close(); } catch { }
                    }
                    catch (Exception ex)
                    {
                        Ui.ShowTaskError(Loc.Get("St_Title"), ex);
                    }
                };
            }

            ViewLoader.SubBounds(window, 880, 780, 980, 860);
            window.ShowDialog();
        }
        catch (Exception ex)
        {
            Log.Write(Loc.Get("Log_TaskError", ex.Message));
        }
    }

    private static void AutoloadServices(MainWindow owner)
    {
        try { CustomButtons.Render(owner); } catch { }
        try { AutoClean.Start(); } catch { }
    }

    private static bool IsValidTime(string value)
    {
        var parts = value.Split(':');
        if (parts.Length != 2) return false;
        if (!int.TryParse(parts[0], out int hour) || !int.TryParse(parts[1], out int minute)) return false;
        return hour is >= 0 and <= 23 && minute is >= 0 and <= 59;
    }
}
