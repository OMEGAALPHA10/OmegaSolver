using System.Diagnostics;
using System.Globalization;
using System.IO;
using OmegaSolver.Core;
using OmegaSolver.Modules.Cleanup;
using OmegaSolver.Modules.Toolbox;
using OmegaSolver.UI;

namespace OmegaSolver.Features;

/// <summary>
/// "Todo en 1-Clic" (Feature.AllInOne.ps1 + OmegaAllInOneWork.ps1): limpieza
/// 1-Clic + SFC + DISM y reinicio de Winsock solo si el perfil es HOGAR.
/// Corre en el overlay async con el mismo orden de pasos del worker original.
/// </summary>
public static class AllInOne
{
    private sealed record AioResult(List<CleanItem> Cleaned, string Sfc, string Dism, string Winsock);

    public static async Task Run()
    {
        try
        {
            bool restricted = ProfileService.IsRestricted;
            string message = Loc.Get(restricted ? "Quick_All_Message_Business" : "Quick_All_Message_Home");
            if (!Confirm.HeavyAction(Loc.Get("Quick_All_Title"), message)) return;

            var owner = Ui.Main;
            if (owner is null) return;

            Log.Write(Loc.Get("Quick_All_Title"));
            AioResult? result = null;

            // SFC y DISM pueden tardar mucho: margen amplio (el watchdog cierra a +30 s).
            await TaskRunner.RunAsync(
                owner,
                Loc.Get("Quick_All_Title"),
                new[]
                {
                    Loc.Get("Quick_All_Step1"), Loc.Get("Quick_All_Step2"), Loc.Get("Quick_All_Step3"),
                    Loc.Get("Quick_All_Step4"), Loc.Get("Quick_All_Step5"), Loc.Get("Quick_All_Step6")
                },
                (progress, token) => Task.Run(() => result = Worker(restricted, progress, token), token),
                5400,
                Loc.Get("Quick_All_Title"));

            if (result is not null)
            {
                double totalMb = CleanupOps.WriteReport(result.Cleaned);
                Log.Write(Loc.Get("Quick_All_Done",
                    Math.Round(totalMb, 0).ToString(CultureInfo.CurrentCulture),
                    result.Sfc, result.Dism, result.Winsock));
            }

            await DiagnosticsService.RunAsync(false);
        }
        catch (Exception ex)
        {
            Log.Write(Loc.Get("Quick_All_Failed", ex.Message));
            Ui.ShowTaskError(Loc.Get("Quick_All_Title"), ex);
        }
    }

    private static AioResult Worker(bool business, IProgress<string> progress, CancellationToken token)
    {
        var cleaned = new List<CleanItem>();
        string sfcStatus = "omitido";
        string dismStatus = "omitido";
        string winsockStatus = "omitido";

        var saved = new Dictionary<string, string>();
        foreach (var name in new[] { "wuauserv", "bits", "cryptsvc", "appidsvc" })
            saved[name] = SystemTools.ServiceStatus(name) ?? "Running";

        progress.Report("Preparando Todo-en-1-Clic...");
        progress.Report("Deteniendo servicios de Windows Update...");
        foreach (var name in saved.Keys.ToArray())
            SystemTools.StopService(name);
        SystemTools.Wait(TimeSpan.FromMilliseconds(800));

        // ---- 1) limpieza de basura (mismos objetivos que la 1-Clic del monolito) ----
        string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var targets = new[]
        {
            Path.GetTempPath(),
            Path.Combine(windows, "Temp"),
            Path.Combine(windows, "Prefetch"),
            Path.Combine(local, @"Microsoft\Edge\User Data\Default\Cache"),
            Path.Combine(local, @"Google\Chrome\User Data\Default\Cache")
        };

        foreach (var path in targets)
        {
            if (token.IsCancellationRequested) break;
            if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path)) continue;

            progress.Report("Limpiando: " + path);
            var (bytes, files) = SystemTools.FolderStats(path);
            try { SystemTools.TakeOwnership(path); } catch { }
            SystemTools.DeletePath(path);
            cleaned.Add(new CleanItem(path, files, Math.Round(bytes / 1048576d, 2)));
        }

        // ---- 2) cache DNS ----
        progress.Report("Vaciando cache DNS...");
        try { ProcessRunner.RunSync(Path.Combine(windows, "System32", "ipconfig.exe"), "/flushdns", 60000); } catch { }

        // ---- 3) papelera ----
        progress.Report("Vaciando papelera de reciclaje...");
        try { CleanupEngine.EmptyRecycleBin(); } catch { }

        // ---- 4) SFC /scannow ----
        progress.Report("SFC /scannow: verificando Windows (esto puede tardar)...");
        try
        {
            string sfcExe = Path.Combine(windows, "System32", "sfc.exe");
            if (File.Exists(sfcExe)) sfcStatus = RunTool(sfcExe, "/scannow", 2400000);
        }
        catch (Exception ex) { sfcStatus = "FALLO: " + ex.Message; }

        // ---- 5) DISM /RestoreHealth (imagen ONLINE) ----
        progress.Report("DISM /RestoreHealth: reparando la imagen de Windows (puede tardar)...");
        try
        {
            string dismExe = Path.Combine(windows, "System32", "Dism.exe");
            if (File.Exists(dismExe)) dismStatus = RunTool(dismExe, "/Online /Cleanup-Image /RestoreHealth", 3000000);
        }
        catch (Exception ex) { dismStatus = "FALLO: " + ex.Message; }

        // ---- 6) Winsock SOLO en perfil HOGAR (EMPRESARIAL: GPO) ----
        if (business)
        {
            winsockStatus = "omitido (EMPRESARIAL)";
        }
        else
        {
            try
            {
                progress.Report("Restableciendo Winsock...");
                string netshExe = Path.Combine(windows, "System32", "netsh.exe");
                winsockStatus = RunTool(netshExe, "winsock reset", 120000);
            }
            catch (Exception ex) { winsockStatus = "FALLO: " + ex.Message; }
        }

        // ---- 7) restaurar servicios ----
        progress.Report("Restaurando servicios...");
        foreach (var (name, want) in saved)
        {
            string target = string.IsNullOrWhiteSpace(want) ? "Running" : want;
            if (target != "Running") continue;
            string? current = SystemTools.ServiceStatus(name);
            if (current != "Running") SystemTools.StartService(name);
        }

        progress.Report("Todo-en-1-Clic terminado.");
        return new AioResult(cleaned, sfcStatus, dismStatus, winsockStatus);
    }

    private static string RunTool(string exe, string arguments, int timeoutMs)
    {
        try
        {
            var startInfo = new ProcessStartInfo(exe, arguments)
            {
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using var process = new Process { StartInfo = startInfo };
            if (!process.Start()) return "FALLO";
            if (!process.WaitForExit(timeoutMs))
            {
                try { process.Kill(entireProcessTree: true); } catch { }
                return "agotado";
            }
            return process.ExitCode == 0 ? "OK" : $"FALLO (code {process.ExitCode})";
        }
        catch (Exception ex)
        {
            return "FALLO: " + ex.Message;
        }
    }
}
