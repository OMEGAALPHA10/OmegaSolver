using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using OmegaSolver.Core;
using OmegaSolver.UI;

namespace OmegaSolver.Features;

/// <summary>
/// Instalador de Office multiversion (Feature.Office.ps1 + OfficeODTWork.ps1):
/// usa la Office Deployment Tool OFICIAL de Microsoft con un configuration.xml
/// generado al vuelo (suite, apps individuales, arquitectura, canal e idioma).
/// </summary>
public static class OfficeWindow
{
    private sealed record Suite(string Name, string Product);
    private sealed record OfOptions(string Product, string AppsCsv, string Arch, string Channel, string Lang, string SuiteName);
    private sealed record OfResult(bool Ok, string Stage, int ExitCode, string Message);

    private static readonly string[] AllApps =
        { "Word", "Excel", "PowerPoint", "Outlook", "OneNote", "Publisher", "Access", "OneDrive", "Teams" };

    public static void Show(MainWindow owner)
    {
        try
        {
            var palette = Palettes.Current();
            if (palette is null) return;

            var values = new Dictionary<string, string>
            {
                ["ofTitle"] = Loc.Get("Office_Title"),
                ["ofHeader"] = Loc.Get("Office_Header"),
                ["ofSub"] = Loc.Get("Office_Sub"),
                ["ofSuiteLbl"] = Loc.Get("Office_Suite"),
                ["ofAppsLbl"] = Loc.Get("Office_Apps"),
                ["ofArchLbl"] = Loc.Get("Office_Arch"),
                ["ofChanLbl"] = Loc.Get("Office_Channel"),
                ["ofLangLbl"] = Loc.Get("Office_Lang"),
                ["ofWin7"] = Loc.Get("Office_Win7Note"),
                ["ofInstall"] = Loc.Get("Office_Install"),
                ["ofCancel"] = Loc.Get("Opt_Cancel"),
                ["ofNote"] = Loc.Get("Office_LicenseNote")
            };

            var window = ViewLoader.Load("Office", values);
            ViewLoader.Prepare(window, palette, "SF", owner);

            var cmbSuite = ViewLoader.Find<ComboBox>(window, "cmbOFSuite");
            var lblWin7 = ViewLoader.Find<TextBlock>(window, "lblOFWin7");
            var cmbArch = ViewLoader.Find<ComboBox>(window, "cmbOFArch");
            var cmbChannel = ViewLoader.Find<ComboBox>(window, "cmbOFChannel");
            var cmbLang = ViewLoader.Find<ComboBox>(window, "cmbOFLang");
            var btnInstall = ViewLoader.Find<Button>(window, "btnOFInstall");
            var btnCancel = ViewLoader.Find<Button>(window, "btnOFCancel");

            var checks = new (string Name, CheckBox? Box)[]
            {
                ("Word", ViewLoader.Find<CheckBox>(window, "chkOFWord")),
                ("Excel", ViewLoader.Find<CheckBox>(window, "chkOFExcel")),
                ("PowerPoint", ViewLoader.Find<CheckBox>(window, "chkOFPowerPoint")),
                ("Outlook", ViewLoader.Find<CheckBox>(window, "chkOFOutlook")),
                ("OneNote", ViewLoader.Find<CheckBox>(window, "chkOFOneNote")),
                ("Publisher", ViewLoader.Find<CheckBox>(window, "chkOFPublisher")),
                ("Access", ViewLoader.Find<CheckBox>(window, "chkOFAccess")),
                ("OneDrive", ViewLoader.Find<CheckBox>(window, "chkOFOneDrive")),
                ("Teams", ViewLoader.Find<CheckBox>(window, "chkOFTeams"))
            };

            var suites = GetSuites();
            if (cmbSuite is not null)
            {
                foreach (var suite in suites) cmbSuite.Items.Add(suite.Name);
                if (cmbSuite.Items.Count > 0) cmbSuite.SelectedIndex = 0;
            }
            if (suites.Count == 1 && lblWin7 is not null) lblWin7.Visibility = Visibility.Visible;

            if (cmbArch is not null)
            {
                cmbArch.Items.Add(Loc.Get("Office_Arch64"));
                cmbArch.Items.Add(Loc.Get("Office_Arch32"));
                cmbArch.SelectedIndex = 0;
            }
            if (cmbChannel is not null)
            {
                foreach (var channel in new[] { "MonthlyEnterprise", "SemiAnnual", "Current" })
                    cmbChannel.Items.Add(channel);
                cmbChannel.SelectedIndex = 0;
            }
            if (cmbLang is not null)
            {
                foreach (var lang in new[] { "es-es", "en-us", "pt-br" })
                    cmbLang.Items.Add(lang);
                cmbLang.SelectedIndex = 0;
            }

            if (btnCancel is not null)
                btnCancel.Click += (_, _) => { try { window.Close(); } catch { } };

            if (btnInstall is not null)
            {
                btnInstall.Click += async (_, _) =>
                {
                    try
                    {
                        int index = cmbSuite?.SelectedIndex ?? -1;
                        if (index < 0 || index >= suites.Count)
                        {
                            MessageBox.Show(window, Loc.Get("Opt_NoneSelected"), Loc.Get("Opt_NoneSelected_Title"),
                                MessageBoxButton.OK, MessageBoxImage.Warning);
                            return;
                        }

                        var chosen = new List<string>();
                        foreach (var (name, box) in checks)
                            if (box?.IsChecked == true) chosen.Add(name);

                        if (chosen.Count == 0)
                        {
                            MessageBox.Show(window, Loc.Get("Opt_NoneSelected"), Loc.Get("Opt_NoneSelected_Title"),
                                MessageBoxButton.OK, MessageBoxImage.Warning);
                            return;
                        }

                        if (!Confirm.HeavyAction(Loc.Get("Office_Title"), Loc.Get("Office_Confirm"))) return;

                        string arch = cmbArch?.SelectedIndex == 1 ? "32" : "64";
                        string? channel = cmbChannel?.SelectedItem as string;
                        if (string.IsNullOrWhiteSpace(channel)) channel = "MonthlyEnterprise";
                        string? lang = cmbLang?.SelectedItem as string;
                        if (string.IsNullOrWhiteSpace(lang)) lang = "es-es";

                        var suite = suites[index];
                        var options = new OfOptions(suite.Product, string.Join(",", chosen), arch, channel, lang, suite.Name);

                        Log.Write(Loc.Get("Office_Log_Run", suite.Name, string.Join(",", chosen), arch, channel, lang));
                        try { window.Close(); } catch { }

                        OfResult? result = null;
                        await TaskRunner.RunAsync(
                            owner,
                            Loc.Get("Office_Title"),
                            new[] { Loc.Get("Office_Step1"), Loc.Get("Office_Step2"), Loc.Get("Office_Step3") },
                            (progress, token) => Task.Run(async () => result = await WorkerAsync(options, progress, token), token),
                            10800,
                            Loc.Get("Office_Title"));

                        if (result is not null && result.Ok)
                        {
                            Log.Write(Loc.Get("Office_Log_Ok", result.ExitCode.ToString()));
                            MessageBox.Show(owner, Loc.Get("Office_Done"), Loc.Get("Office_Title"),
                                MessageBoxButton.OK, MessageBoxImage.Information);
                        }
                        else
                        {
                            string message = result is null
                                ? "?"
                                : $"[{result.Stage} {result.ExitCode}] {result.Message}";
                            Log.Write(Loc.Get("Office_Log_Fail", result?.Stage ?? "?", message));
                            MessageBox.Show(owner, Loc.Get("Office_Failed", message), Loc.Get("Office_Title"),
                                MessageBoxButton.OK, MessageBoxImage.Error);
                        }
                    }
                    catch (Exception ex)
                    {
                        Log.Write(Loc.Get("Office_Log_Fail", "dialogo", ex.Message));
                    }
                };
            }

            ViewLoader.SubBounds(window, 620, 640);
            window.ShowDialog();
        }
        catch (Exception ex)
        {
            Log.Write(Loc.Get("Log_TaskError", ex.Message));
        }
    }

    public static void RefreshLabels(MainWindow window)
    {
        try
        {
            if (window.btnOfficeAdv is not null) window.btnOfficeAdv.Content = Loc.Get("Office_Btn");
            if (window.lblSubOffice is not null) window.lblSubOffice.Text = Loc.Get("Office_Heading");
        }
        catch { }
    }

    private static List<Suite> GetSuites()
    {
        var all = new List<Suite>
        {
            new("Microsoft 365 Apps (empresas)", "O365ProPlusRetail"),
            new("Office LTSC 2024 (licencia de volumen)", "ProPlus2024Volume"),
            new("Office 2021", "ProPlus2021Retail"),
            new("Office 2019", "ProPlus2019Retail"),
            new("Office 2016 (compatible con Windows 7)", "ProfessionalRetail")
        };

        int major = Environment.OSVersion.Version.Major;
        if (major > 0 && major < 10)
            return all.Where(s => s.Product == "ProfessionalRetail").ToList();
        return all;
    }

    private static async Task<OfResult> WorkerAsync(OfOptions options, IProgress<string> progress, CancellationToken token)
    {
        OfResult Fail(string stage, int code, string message) => new(false, stage, code, message);

        progress.Report("Comprobando Windows y opciones...");
        int major = Environment.OSVersion.Version.Major;
        string osVersion = Environment.OSVersion.Version.ToString();
        if (string.IsNullOrWhiteSpace(options.Product) || string.IsNullOrWhiteSpace(options.AppsCsv))
            return Fail("validacion", 1, "Faltan la suite o las aplicaciones a instalar.");
        if (major > 0 && major < 10 && options.Product != "ProfessionalRetail")
            return Fail("validacion", 2,
                $"Esta version de Windows ({osVersion}) solo admite Office 2016. Elige Office 2016.");
        if (major == 0)
            return Fail("validacion", 3, "No se pudo detectar la version de Windows.");

        // ---- 1) asegurar la Office Deployment Tool ----
        string odtDir = Path.Combine(AppPaths.StateDir, "odt");
        string sourceDir = Path.Combine(odtDir, "OfficeFiles");
        string setup = Path.Combine(odtDir, "setup.exe");
        try
        {
            Directory.CreateDirectory(odtDir);
            Directory.CreateDirectory(sourceDir);
        }
        catch { }

        if (!File.Exists(setup))
        {
            progress.Report("Descargando Office Deployment Tool (Microsoft)...");
            var urls = new[]
            {
                "https://download.microsoft.com/download/2/7/A/27AF1BE6-DD20-4CB4-B154-EBAB8A7D4A7E/officedeploymenttool_18129-20158.exe",
                "https://download.microsoft.com/download/2/7/A/27AF1BE6-DD20-4CB4-B154-EBAB8A7D4A7E/officedeploymenttool_16731-20626.exe",
                "https://download.microsoft.com/download/2/7/A/27AF1BE6-DD20-4CB4-B154-EBAB8A7D4A7E/officedeploymenttool_15629-20208.exe"
            };

            bool got = false;
            foreach (var url in urls)
            {
                token.ThrowIfCancellationRequested();
                string download = Path.Combine(Path.GetTempPath(), "ofdt_" + Guid.NewGuid().ToString("N") + ".exe");
                try
                {
                    using (var client = new HttpClient { Timeout = TimeSpan.FromMinutes(10) })
                    {
                        byte[] bytes = await client.GetByteArrayAsync(url, token);
                        await File.WriteAllBytesAsync(download, bytes, token);
                    }

                    if (File.Exists(download) && new FileInfo(download).Length > 1000000)
                    {
                        var startInfo = new ProcessStartInfo(download, "/quiet /extract:\"" + odtDir + "\"")
                        {
                            UseShellExecute = false,
                            CreateNoWindow = true
                        };
                        using var extract = Process.Start(startInfo);
                        if (extract is not null) extract.WaitForExit(300000);
                        got = File.Exists(setup);
                        if (got) break;
                    }
                }
                catch (OperationCanceledException) { throw; }
                catch { }
                finally
                {
                    try { if (File.Exists(download)) File.Delete(download); } catch { }
                }
            }

            if (!got)
                return Fail("odt", 4, "No se pudo obtener la Office Deployment Tool. Revisa la conexion a internet.");
        }

        // ---- 2) configuration.xml ----
        var selected = options.AppsCsv.Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(a => a.Trim()).Where(a => a.Length > 0).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var excluded = AllApps.Where(a => !selected.Contains(a)).ToList();

        var xml = new StringBuilder();
        xml.Append("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\r\n");
        xml.Append("<Configuration>\r\n");
        xml.Append("  <Add SourcePath=\"" + sourceDir + "\" OfficeClientEdition=\"" + options.Arch +
                   "\" Channel=\"" + options.Channel + "\">\r\n");
        xml.Append("    <Product ID=\"" + options.Product + "\">\r\n");
        xml.Append("      <Language ID=\"" + options.Lang + "\" />\r\n");
        foreach (var app in excluded)
            xml.Append("      <ExcludeApp ID=\"" + app + "\" />\r\n");
        xml.Append("    </Product>\r\n");
        xml.Append("  </Add>\r\n");
        xml.Append("  <Property Name=\"AUTOACTIVATE\" Value=\"1\" />\r\n");
        xml.Append("  <Display Level=\"None\" AcceptEULA=\"TRUE\" />\r\n");
        xml.Append("</Configuration>");

        string configPath = Path.Combine(odtDir, "omega-office-config.xml");
        try
        {
            await File.WriteAllTextAsync(configPath, xml.ToString(), new UTF8Encoding(false), token);
        }
        catch { }

        // ---- 3) descarga de Office (setup.exe /download) ----
        progress.Report("Descargando Office desde los servidores de Microsoft (puede tardar mucho segun la conexion)...");
        var downloadInfo = new ProcessStartInfo(setup, "/download \"" + configPath + "\"")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = odtDir
        };

        using (var process = new Process { StartInfo = downloadInfo })
        {
            if (!process.Start())
                return Fail("download", -1, "No se pudo iniciar la Office Deployment Tool.");
            var started = DateTime.UtcNow;
            while (!process.HasExited)
            {
                try { await Task.Delay(30000, token); }
                catch (OperationCanceledException)
                {
                    try { process.Kill(entireProcessTree: true); } catch { }
                    throw;
                }
                int minutes = (int)(DateTime.UtcNow - started).TotalMinutes;
                progress.Report($"Descargando Office... {minutes} min transcurridos (sigue en curso)");
            }

            int downloadCode = process.ExitCode;
            if (downloadCode != 0)
                return Fail("download", downloadCode,
                    "La descarga de Office fallo. Codigo " + downloadCode + ". Revisa el espacio en disco y la conexion.");
        }

        // ---- 4) instalacion (setup.exe /configure) ----
        progress.Report("Instalando Office en silencio...");
        var installInfo = new ProcessStartInfo(setup, "/configure \"" + configPath + "\"")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = odtDir
        };

        int installCode;
        using (var process = Process.Start(installInfo))
        {
            if (process is null)
                return Fail("install", -1, "No se pudo iniciar la instalacion de Office.");
            try
            {
                await process.WaitForExitAsync(token);
            }
            catch (OperationCanceledException)
            {
                try { process.Kill(entireProcessTree: true); } catch { }
                throw;
            }
            installCode = process.ExitCode;
        }

        if (installCode != 0 && installCode != 3010)
            return Fail("install", installCode, "La instalacion de Office fallo. Codigo " + installCode + ".");

        return new OfResult(true, "install", installCode, "Office instalado. Codigo " + installCode + ".");
    }
}
