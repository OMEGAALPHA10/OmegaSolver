using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using OmegaSolver.Core;
using OmegaSolver.Features;
using OmegaSolver.Modules.Cleanup;
using OmegaSolver.Modules.Downloads;
using OmegaSolver.Modules.Extensions;
using OmegaSolver.Modules.Manual;
using OmegaSolver.Modules.Toolbox;
using OmegaSolver.UI;

namespace OmegaSolver;

public static class Cli
{
    public static int Run(string[] args)
    {
        try
        {
            switch (args[0].ToLowerInvariant())
            {
                case "--selftest":
                    return SelfTest(args.Length > 1 ? args[1] : Path.Combine(Path.GetTempPath(), "omega-selftest.txt"));
                case "--clean-safe":
                    return CleanSafe();
                case "--restore-point":
                    return CreateRestorePoint(args.Length > 1
                        ? args[1]
                        : $"OmegaSolver {AppInfo.Version} - consola");
                case "--restore-points":
                    foreach (var point in RestorePointService.List(refresh: true))
                        Console.WriteLine($"{(point.Approximate ? "aprox" : "wmi")}|{point.Created:O}|{point.Description}");
                    return 0;
                case "--version":
                    Console.WriteLine(AppInfo.Version);
                    return 0;
                case "--datacheck":
                    Console.WriteLine($"strings ES={Loc.Count("ES")} EN={Loc.Count("EN")} PT={Loc.Count("PT")}");
                    Console.WriteLine($"themes={Palettes.ThemeNames.Count} subpalettes={Palettes.SubColorNames.Count}");
                    Console.WriteLine("themes: " + string.Join(" | ", Palettes.ThemeNames));
                    Console.WriteLine("subs: " + string.Join(" | ", Palettes.SubColorNames));
                    Console.WriteLine("get: " + Loc.Get("Stats_Text_Line1", "1,2") + " / " +
                                      Loc.Get("Clean_Report_Total", "10", "20", "2"));
                    Console.WriteLine("brush: " + (Palettes.ToBrush(Palettes.Themes["Spotify Neon"]["Accent"])?.GetType().Name ?? "null") +
                                      " / " + (Palettes.ToBrush(Palettes.SubPalettes["🟢 Verde (Lizzy)"]["Accent"])?.GetType().Name ?? "null"));
                    return 0;
                case "--cleanup-targets":
                    foreach (var target in CleanupTargets.Build(Settings.Load(), deep: false))
                        Console.WriteLine($"{(target.DeepOnly ? "profunda" : "simple")}|{target.Label}|{target.Path}");
                    return 0;
                case "--uicheck":
                    return UiCheck();
                case "--uishots":
                    return UiShots(args.Length > 1 ? args[1] : Path.Combine(Path.GetTempPath(), "omegashots"));
                case "--utility":
                    return Utility(args.Length > 1 ? args[1] : "");
                case "--utility-apply":
                    return UtilityApply(args.Length > 1 ? args[1] : "");
                case "--utility-revert":
                    ConfigureHeadlessBridge();
                    foreach (var line in OmegaUtilityEngine.RevertLast())
                        Console.WriteLine(line);
                    return 0;
                default:
                    return 2;
            }
        }
        catch (Exception ex)
        {
            Log.Write("Error fatal en modo consola: " + ex);
            return 1;
        }
    }

    /// <summary>
    /// OmegaUtility headless: muestra el plan completo (diff valor actual → nuevo)
    /// de un tweak o de todo el catalogo, SIN aplicar nada.
    /// </summary>
    private static int Utility(string tweakId)
    {
        ConfigureHeadlessBridge();
        var report = OmegaUtilityEngine.PlanReport(tweakId);
        foreach (var line in report)
            Console.WriteLine(line);
        return 0;
    }

    /// <summary>ATENCION: aplica tweaks reales (con snapshot y verificacion). Uso: --utility-apply id1,id2</summary>
    private static int UtilityApply(string ids)
    {
        if (ids.Length == 0)
        {
            Console.WriteLine("uso: OmegaSolver --utility-apply id1,id2  (aplica CON snapshot y verificacion)");
            return 2;
        }
        ConfigureHeadlessBridge();
        var report = OmegaUtilityEngine.ApplyFromCli(ids.Split(','));
        foreach (var line in report)
            Console.WriteLine(line);
        return 0;
    }

    /// <summary>Puentes del HQ para modo consola: log a stdout, confirmacion Y/N, sin UI.</summary>
    private static void ConfigureHeadlessBridge()
    {
        OmegaHQ.Initialize(); // en modo consola la app retorna antes del arranque GUI
        Omega.Extensions.Host.HostBridge.LogLine = message => Console.WriteLine(message);
        Omega.Extensions.Host.HostBridge.LanguageNative = () => Loc.Language;
        Omega.Extensions.Host.HostBridge.HostVersionNative = () => AppInfo.Version;
        Omega.Extensions.Host.HostBridge.ConfirmNative = (_, message, _) =>
        {
            Console.Write(message + " [s/N]: ");
            var answer = Console.ReadLine();
            return answer is not null && answer.Trim().Equals("s", StringComparison.OrdinalIgnoreCase);
        };
        Omega.Extensions.Host.HostBridge.RunProcessNative = (fileName, arguments, requiresElevated, timeoutMs) =>
        {
            using var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            }) ?? throw new IOException("no se pudo iniciar: " + fileName);
            var output = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
            p.WaitForExit(timeoutMs);
            return (p.ExitCode, output);
        };
    }

    private static int SelfTest(string outputFile)
    {        var lines = new List<string>();
        var total = System.Diagnostics.Stopwatch.StartNew();
        int failures = 0;
        int warnings = 0;

        void Check(string name, Func<string> probe, bool warnOnly = false)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            try { lines.Add($"{name}={probe()} ms={sw.ElapsedMilliseconds}"); }
            catch (Exception ex)
            {
                string entry = $"{name}=ERR:{ex.Message} ms={sw.ElapsedMilliseconds}";
                if (warnOnly) { warnings++; lines.Add(entry.Replace("=ERR:", "=WARN:")); }
                else { failures++; lines.Add(entry); }
            }
        }

        lines.Add($"version={AppInfo.Version}");
        lines.Add($"exe={AppInfo.ExePath}");
        lines.Add($"elevated={IsElevated()}");
        lines.Add($"os={Environment.OSVersion.Version}");

        Check("storage", () =>
        {
            var disk = StorageProbe.Probe('C');
            return $"{disk.Model}|media={disk.MediaLabel}|bus={disk.BusLabel}|solid={disk.SolidState}" +
                   $"|known={disk.Known}|trim={disk.TrimEnabled}|size={disk.SizeBytes}";
        });

        Check("space", () => $"{SpaceSnapshot.FreeBytes()}/{SpaceSnapshot.TotalBytes()}");

        // La proteccion del sistema puede estar desactivada: no es un fallo de la app.
        Check("restore_points", () =>
        {
            var points = RestorePointService.List();
            return points.Count == 0 ? "0" : $"{points.Count}|last={points[0].Created:O}";
        }, warnOnly: true);

        Check("scheduler", () => SchedulerService.Exists() ? "exists" : "absent");

        Check("process", () =>
        {
            var result = ProcessRunner.RunAsync("cmd.exe", "/c echo ok", null, CancellationToken.None)
                .GetAwaiter().GetResult();
            if (result.ExitCode != 0) throw new InvalidOperationException("codigo " + result.ExitCode);
            return result.Output.Contains("ok", StringComparison.OrdinalIgnoreCase) ? "ok" : "sin-salida";
        });

        Check("journal", () =>
        {
            const string subKey = @"Software\OmegaSolver\SelfTest";
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(subKey, writable: true))
                {
                    key.SetValue("Prueba", "valor0", RegistryValueKind.String);
                }

                var journal = Journal.Start("selftest");
                journal.RecordRegistry(@"HKEY_CURRENT_USER\" + subKey, "Prueba", "valor1",
                    RegistryValueKind.String, "Prueba de reversion");
                using (var key = Registry.CurrentUser.OpenSubKey(subKey, writable: true))
                {
                    key?.SetValue("Prueba", "valor1", RegistryValueKind.String);
                }

                string file = journal.Save();
                bool undone = Journal.Undo(file, out string message);
                object? value = Registry.GetValue(@"HKEY_CURRENT_USER\" + subKey, "Prueba", null);
                File.Delete(file);

                if (!undone) throw new InvalidOperationException(message);
                if (!Equals(value, "valor0")) throw new InvalidOperationException("el valor no se restauro");
                return "ok";
            }
            finally
            {
                try { Registry.CurrentUser.DeleteSubKeyTree(subKey, throwOnMissingSubKey: false); } catch { }
            }
        });

        Check("cleanup_measure", () =>
        {
            var targets = CleanupTargets.Build(new Settings(), deep: false);
            var (bytes, files) = CleanupEngine.MeasureAsync(targets, CancellationToken.None)
                .GetAwaiter().GetResult();
            return $"files={files}|bytes={bytes}";
        });

        Check("sha256", () => AppInfo.Sha256Of(AppInfo.ExePath));

        lines.Add($"elapsed_ms={total.ElapsedMilliseconds}");
        string result = failures > 0
            ? (warnings > 0 ? $"RESULT=FAIL({failures},warn={warnings})" : $"RESULT=FAIL({failures})")
            : (warnings > 0 ? $"RESULT=PASS(warn={warnings})" : "RESULT=PASS");
        lines.Add(result);
        try
        {
            System.IO.Directory.CreateDirectory(Path.GetDirectoryName(outputFile)!);
            File.WriteAllLines(outputFile, lines, new UTF8Encoding(false));
        }
        catch (Exception ex)
        {
            Log.Write("No se pudo escribir el resultado del autotest: " + ex.Message);
        }

        foreach (string line in lines) Log.Write("[selftest] " + line);
        return failures == 0 ? 0 : 1;
    }

    private static int UiCheck()
    {
        var lines = new List<string>();
        int failures = 0;

        var main = new MainWindow();
        main.Show();
        main.Hide();

        void CloseExtras()
        {
            foreach (Window window in Application.Current.Windows)
            {
                if (ReferenceEquals(window, main)) continue;
                try { window.Close(); } catch { }
            }
        }

        void TryWindow(string name, Action open)
        {
            CloseExtras();
            bool seen = false;
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
            timer.Tick += (_, _) =>
            {
                try
                {
                    foreach (Window window in Application.Current.Windows)
                    {
                        if (ReferenceEquals(window, main)) continue;
                        seen = true;
                        try { window.Close(); } catch { }
                    }
                }
                catch { }
                timer.Stop();
            };

            try
            {
                timer.Start();
                open();
            }
            catch (Exception ex)
            {
                timer.Stop();
                failures++;
                lines.Add(name + "=ERR:" + ex.GetType().Name + ": " + ex.Message);
                return;
            }
            // Las ventanas no modales regresan al instante: hay que darles un ciclo real
            // para que el temporizador vea la ventana y la cierre.
            if (!seen) Pump(1100);
            timer.Stop();

            if (seen) lines.Add(name + "=ok");
            else { failures++; lines.Add(name + "=ERR:no se abrio la ventana"); }
        }

        TryWindow("settings", () => SettingsWindow.Show(main));
        TryWindow("winutil", () => WinUtilityWindow.Show(main));
        TryWindow("winutil-section", () => WinUtilitySectionWindow.Show(main, Tweaks.Sections[0], main));
        TryWindow("winutil-manual", () => WinUtilityManualWindow.Show(main));
        TryWindow("manual", () => ManualWindow.Show(main));
        TryWindow("osdownload", () => OsDownloadWindow.Show(main));
        TryWindow("downloads", () => DownloadsWindow.Show(main));
        TryWindow("extensions", () => ExtensionsWindow.Show(main));

        var reportsBefore = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try { foreach (var file in Directory.GetFiles(AppPaths.ReportsDir)) reportsBefore.Add(file); } catch { }

        try
        {
            var item = new CleanItem(Path.Combine(Path.GetTempPath(), "omega-uicheck"), 3, 1.25);
            CleanupReportWindow.Show(main, new[] { item }, "uicheck", DateTime.Now, TimeSpan.FromMilliseconds(40));
            var extra = Application.Current.Windows.Cast<Window>()
                .FirstOrDefault(w => !ReferenceEquals(w, main));
            if (extra is not null)
            {
                lines.Add("cleanup-report=ok");
                try { extra.Close(); } catch { }
            }
            else if (!Settings.Load().ShowCleanupReport)
            {
                lines.Add("cleanup-report=skip(desactivado)");
            }
            else
            {
                failures++;
                lines.Add("cleanup-report=ERR:no se abrio la ventana");
            }
        }
        catch (Exception ex)
        {
            failures++;
            lines.Add("cleanup-report=ERR:" + ex.Message);
        }

        try
        {
            foreach (var file in Directory.GetFiles(AppPaths.ReportsDir))
                if (!reportsBefore.Contains(file)) { try { File.Delete(file); } catch { } }
        }
        catch { }

        try { main.Close(); } catch { }

        lines.Add(failures == 0 ? "RESULT=PASS" : "RESULT=FAIL(" + failures + ")");
        foreach (var line in lines)
        {
            Console.WriteLine(line);
            Log.Write("[uicheck] " + line);
        }
        return failures == 0 ? 0 : 1;
    }

    private static int UiShots(string dir)
    {
        Directory.CreateDirectory(dir);
        var main = new MainWindow();
        main.Show();
        Pump(500);
        SaveShot(main, Path.Combine(dir, "main-basic.png"));

        main.chkAdvanced.IsChecked = true;
        Pump(300);
        SaveShot(main, Path.Combine(dir, "main-advanced.png"));
        main.chkAdvanced.IsChecked = false;
        Pump(200);

        string settingsTitle = Loc.Get("St_Title");
        int tries = 0;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1000) };
        timer.Tick += (_, _) =>
        {
            tries++;
            var settings = Application.Current.Windows.Cast<Window>()
                .FirstOrDefault(w => !ReferenceEquals(w, main) &&
                    string.Equals(w.Title, settingsTitle, StringComparison.Ordinal));
            if (settings is null)
            {
                if (tries < 15) return;
                timer.Stop();
                Console.WriteLine("settings=ERR:no window");
                return;
            }
            timer.Stop();
            try { SaveShot(settings, Path.Combine(dir, "settings.png")); Console.WriteLine("settings=ok"); }
            catch (Exception ex) { Console.WriteLine("settings=ERR:" + ex.Message); }
            try { settings.Close(); } catch { }
        };
        timer.Start();
        try { SettingsWindow.Show(main); } catch (Exception ex) { Console.WriteLine("settings=ERR:" + ex.Message); }

        try
        {
            var os = OsDownloadWindow.Build(main);
            os.Show();
            Pump(500);
            SaveShot(os, Path.Combine(dir, "osdownload.png"));
            Console.WriteLine("osdownload=ok");
            try { os.Close(); } catch { }
        }
        catch (Exception ex) { Console.WriteLine("osdownload=ERR:" + ex.Message); }

        try
        {
            OmegaHQ.Initialize(); // en la app real esto corre al arrancar
            var ext = ExtensionsWindow.Build(main);
            ext.Show();
            Pump(400);
            SaveShot(ext, Path.Combine(dir, "extensions.png"));
            Console.WriteLine("extensions=ok");

            // Flujo COD real: lanzar OmegaUtility desde la lista (como el clic del usuario).
            OmegaHQ.LaunchCodStyle(main, "omega.utility", ext);
            Pump(800);
            var util = Application.Current.Windows.Cast<Window>()
                .FirstOrDefault(w => w.Title.StartsWith("OmegaUtility", StringComparison.Ordinal));
            if (util is null)
                Console.WriteLine("omegautility=ERR:no window");
            else
            {
                SaveShot(util, Path.Combine(dir, "omegautility.png"));
                Console.WriteLine("omegautility=ok");
                try { util.Close(); } catch { }
            }
            try { ext.Close(); } catch { }
        }
        catch (Exception ex) { Console.WriteLine("extensions=ERR:" + ex.Message); }

        try
        {
            var dl = DownloadsWindow.Build(main);
            dl.Show();
            Pump(400);
            SaveShot(dl, Path.Combine(dir, "downloads.png"));
            Console.WriteLine("downloads=ok");
            try { dl.Close(); } catch { }
        }
        catch (Exception ex) { Console.WriteLine("downloads=ERR:" + ex.Message); }

        // El Manual se construye sin ShowDialog para capturarlo y cerrarlo de forma fiable.
        try
        {
            var manual = ManualWindow.Build(main);
            if (manual is null) Console.WriteLine("manual=ERR:no window");
            else
            {
                manual.Show();
                Pump(600);
                SaveShot(manual, Path.Combine(dir, "manual.png"));
                Console.WriteLine("manual=ok");
                try { manual.Close(); } catch { }
            }
        }
        catch (Exception ex) { Console.WriteLine("manual=ERR:" + ex.Message); }

        try { main.Close(); } catch { }
        Console.WriteLine("shots=" + dir);
        return 0;
    }

    private static void Pump(int ms)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
        timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
        timer.Start();
        Dispatcher.PushFrame(frame);
    }

    private static void SaveShot(Window window, string path)
    {
        window.UpdateLayout();
        int width = (int)Math.Ceiling(window.ActualWidth);
        int height = (int)Math.Ceiling(window.ActualHeight);
        if (width <= 0) width = 1280;
        if (height <= 0) height = 800;
        var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap(width, height, 96, 96,
            System.Windows.Media.PixelFormats.Pbgra32);
        bitmap.Render(window);
        var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
        encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
        using var stream = File.Create(path);
        encoder.Save(stream);
    }

    private static int CreateRestorePoint(string description)
    {
        var journal = Journal.Start("punto-restauracion");
        var result = RestorePointService.Create(description, journal);
        Console.WriteLine(result.Ok
            ? $"OK|{result.Message}|fecha={result.Created:O}|total={result.TotalPoints}"
            : $"ERROR|{result.Message}");
        try { Console.WriteLine("diario=" + journal.Save()); } catch { }
        Log.Write($"[restore-point] ok={result.Ok} {result.Message}");
        return result.Ok ? 0 : 1;
    }

    private static int CleanSafe()
    {
        var settings = Settings.Load();
        var targets = CleanupTargets.Build(settings, deep: false);
        var journal = Journal.Start("limpieza-programada");

        var report = CleanupEngine.RunAsync(targets, null, CancellationToken.None)
            .GetAwaiter().GetResult();

        bool dns = CleanupEngine.FlushDns();
        journal.RecordCleanup(report.BytesFreed, report.FilesDeleted, string.Join(", ", report.Targets));
        journal.RecordNote("dns", dns ? "Cache DNS vaciada." : "No se pudo vaciar la cache DNS.");

        string path = journal.Save();
        Console.WriteLine($"OK|files={report.FilesDeleted}|skipped={report.FilesSkipped}" +
                          $"|bytes={report.BytesFreed}|dirs={report.DirectoriesDeleted}" +
                          $"|cancelled={report.Cancelled}|dns={dns}|journal={path}");
        foreach (string error in report.Errors) Console.WriteLine("aviso=" + error);
        Log.Write($"Limpieza programada: {report.FilesDeleted} archivos, {Humanize.Bytes(report.BytesFreed)}. Diario: {path}");
        return 0;
    }

    private static bool IsElevated()
    {
        try
        {
            using var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
            var principal = new System.Security.Principal.WindowsPrincipal(identity);
            return principal.IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }
}
