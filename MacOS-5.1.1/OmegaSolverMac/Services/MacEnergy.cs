using System.Text.RegularExpressions;
using OmegaSolver.Core;

namespace OmegaSolver.Services;

/// <summary>
/// Energia del Mac: port del panel powercfg de la V5. Lectura con
/// `pmset -g custom` (recortado a 40 lineas) y cambios con `pmset -a`
/// SIEMPRE precedidos de un respaldo via MacBackups.SaveAsync(kind:"pmset"),
/// de modo que RevertAllAsync restaura el valor original con 1 clic.
/// </summary>
public static class MacEnergy
{
    /// <summary>pmset -g custom (reporte legible del plan actual).</summary>
    public static Task<string> ReportAsync(CancellationToken ct = default)
    {
        return Task.Run(() =>
        {
            OmegaLog.Write("[MacEnergy] ReportAsync inicio");
            try
            {
                var r = MacShell.RunSync("pmset -g custom", 15_000);
                var lines = r.Output.Split('\n')
                    .Select(l => l.TrimEnd('\r'))
                    .Where(l => l.Length > 0)
                    .Take(40)
                    .ToList();

                string report = "=== " + MacLoc.L("Act_Energy") + " ===\n" + string.Join('\n', lines);
                OmegaLog.Write($"[MacEnergy] ReportAsync fin: {lines.Count} lineas");
                return report;
            }
            catch (Exception ex)
            {
                OmegaLog.Exception("MacEnergy.ReportAsync", ex);
                return MacLoc.L("Act_Energy") + ": " + ex.Message;
            }
        }, ct);
    }

    /// <summary>Cambiar ajuste de energia con respaldo previo (reversible via MacBackups).</summary>
    public static async Task<OpResult> ApplySettingAsync(string setting, string value, bool elevated,
        IProgress<string>? progress = null, CancellationToken ct = default)
    {
        OmegaLog.Write($"[MacEnergy] ApplySettingAsync inicio (setting={setting}, value={value}, elevated={elevated})");
        try
        {
            // Tokens estrictos: pmset recibe un setting y un valor planos.
            string settingToken = setting?.Trim() ?? "";
            string valueToken = value?.Trim() ?? "";
            if (!Regex.IsMatch(settingToken, @"^[A-Za-z][A-Za-z0-9_-]*$"))
            {
                string badSetting = SvcUtil.L3("Ajuste de energia no valido.", "Invalid power setting.", "Ajuste de energia inválido.");
                return new OpResult(false, badSetting);
            }
            if (!Regex.IsMatch(valueToken, @"^[A-Za-z0-9_.:+-]+$"))
            {
                string badValue = SvcUtil.L3("Valor de energia no valido.", "Invalid power value.", "Valor de energia inválido.");
                return new OpResult(false, badValue);
            }

            // 1) Respaldo ANTES de aplicar: valor actual leido de pmset -g custom.
            string? current = ReadCurrentValue(settingToken);
            if (current is not null)
            {
                await MacBackups.SaveAsync(
                    kind: "pmset",
                    description: $"pmset {settingToken} (antes: {current})",
                    plainFiles: new Dictionary<string, string> { [$"{settingToken}|pmset -g custom"] = current },
                    copyPaths: Array.Empty<string>(),
                    ct).ConfigureAwait(false);
                OmegaLog.Write($"[MacEnergy] Respaldo previo: {settingToken}={current}");
            }
            else
            {
                OmegaLog.Write($"[MacEnergy] Sin valor previo legible para '{settingToken}'; se aplica sin respaldo");
            }

            // 2) Aplicacion: elevada si se pide; si no, directa con reintento elevado.
            string command = $"pmset -a {MacShell.Quote(settingToken)} {MacShell.Quote(valueToken)}";
            var r = elevated
                ? await MacShell.RunElevatedAsync(command, progress, ct, 120_000).ConfigureAwait(false)
                : await MacShell.RunAsync(command, progress, ct, 60_000).ConfigureAwait(false);

            if (!r.Success && !elevated)
            {
                OmegaLog.Write($"[MacEnergy] pmset fallo ({r.ExitCode}); reintento elevado");
                r = await MacShell.RunElevatedAsync(command, progress, ct, 120_000).ConfigureAwait(false);
            }

            if (r.Success)
            {
                OmegaLog.Write($"[MacEnergy] ApplySettingAsync fin: {settingToken}={valueToken} ok");
                return new OpResult(true, MacLoc.L("Run_Ok"), $"{settingToken} = {valueToken}");
            }
            OmegaLog.Write($"[MacEnergy] ApplySettingAsync fin: fallo ({r.ExitCode}) {r.Output.Trim()}");
            return new OpResult(false, string.Format(MacLoc.L("Run_Fail"), r.ExitCode), r.Output.Trim());
        }
        catch (Exception ex)
        {
            OmegaLog.Exception("MacEnergy.ApplySettingAsync", ex);
            return new OpResult(false, ex.Message);
        }
    }

    /// <summary>Valor actual del setting en `pmset -g custom` (primer token tras el nombre).</summary>
    private static string? ReadCurrentValue(string setting)
    {
        try
        {
            string output = MacShell.RunSync("pmset -g custom", 15_000).Output;
            var m = Regex.Match(output, @"^\s*" + Regex.Escape(setting) + @"\s+(\S+)", RegexOptions.Multiline);
            return m.Success ? m.Groups[1].Value : null;
        }
        catch (Exception ex)
        {
            OmegaLog.Exception("MacEnergy.ReadCurrentValue", ex);
            return null;
        }
    }
}
