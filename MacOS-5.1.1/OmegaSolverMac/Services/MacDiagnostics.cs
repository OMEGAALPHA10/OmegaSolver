using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using OmegaSolver.Core;

namespace OmegaSolver.Services;

/// <summary>
/// Diagnostico de disco y hardware: port de DiagnosticsService de la V5 Windows.
/// verifyVolume = equivalente no destructivo de SFC/CHKDSK /scan; repairVolume
/// NUNCA se aplica al volumen raiz sellado de macOS (se explica al usuario como
/// hacerlo desde Recuperacion) y en el resto se reintenta con elevacion.
/// </summary>
public static class MacDiagnostics
{
    /// <summary>diskutil verifyVolume / (equivalente no destructivo de SFC+CHKDSK).</summary>
    public static async Task<OpResult> VerifyVolumeAsync(IProgress<string>? progress = null, CancellationToken ct = default)
    {
        OmegaLog.Write("[MacDiagnostics] VerifyVolumeAsync inicio (diskutil verifyVolume /)");
        try
        {
            var r = await MacShell.RunAsync("diskutil verifyVolume /", progress, ct, 900_000).ConfigureAwait(false);
            string tail = Tail(r.Output, 12);
            if (r.Success)
            {
                bool okText = r.Output.Contains("appears to be OK", StringComparison.OrdinalIgnoreCase);
                OmegaLog.Write($"[MacDiagnostics] VerifyVolumeAsync fin: ok (appearsToBeOk={okText})");
                return new OpResult(true, MacLoc.L("Run_Ok"), tail);
            }
            OmegaLog.Write($"[MacDiagnostics] VerifyVolumeAsync fin: fallo ({r.ExitCode})");
            return new OpResult(false, string.Format(MacLoc.L("Run_Fail"), r.ExitCode), tail);
        }
        catch (Exception ex)
        {
            OmegaLog.Exception("MacDiagnostics.VerifyVolumeAsync", ex);
            return new OpResult(false, ex.Message);
        }
    }

    /// <summary>diskutil repairVolume: root APFS solo verifica (alerta segura); volumenes montables se reparan.</summary>
    public static async Task<OpResult> RepairVolumeAsync(IProgress<string>? progress = null, CancellationToken ct = default)
    {
        OmegaLog.Write("[MacDiagnostics] RepairVolumeAsync inicio");
        try
        {
            // El volumen raiz sellado de macOS NO se puede (ni se debe) reparar
            // en caliente: proteccion de integridad del sistema (SSV).
            var rootInfo = MacShell.RunSync("diskutil info /", 20_000);
            if (rootInfo.Output.Contains("Mount Point: /", StringComparison.Ordinal) &&
                !rootInfo.Output.Contains("Mount Point: /Volumes/", StringComparison.Ordinal))
            {
                string msg = SvcUtil.L3(
                    "macOS protege el volumen raiz sellado (SSV): no se puede reparar en caliente. Usa Utilidad de Discos o reinicia en Recuperacion (manten pulsado el boton de encendido) y repara desde ahi.",
                    "macOS protects the sealed system volume (SSV): it cannot be repaired while running. Use Disk Utility or boot into Recovery (hold the power button) and repair from there.",
                    "O macOS protege o volume de sistema selado (SSV): nao pode ser reparado em execucao. Use o Utilitário de Disco ou reinicie em Recuperação (segure o botão de energia) e repare por lá.");
                OmegaLog.Write("[MacDiagnostics] RepairVolumeAsync: volumen raiz sellado -> no se repara (proteccion SSV)");
                return new OpResult(false, msg, rootInfo.Output.Trim());
            }

            // Primer volumen montable NO raiz (montado bajo /Volumes/...).
            string? target = FindFirstMountableNonRootVolume();
            if (target is null)
            {
                string none = SvcUtil.L3(
                    "No hay volumenes montados seguros para reparar ademas del raiz.",
                    "There are no safe mounted volumes to repair besides the root volume.",
                    "Não há volumes montados seguros para reparar além do volume raiz.");
                OmegaLog.Write("[MacDiagnostics] RepairVolumeAsync: sin volumen candidato");
                return new OpResult(false, none);
            }

            OmegaLog.Write($"[MacDiagnostics] RepairVolumeAsync: candidato {target}");
            progress?.Report($"diskutil repairVolume {target}...");
            var r = await MacShell.RunAsync($"diskutil repairVolume {MacShell.Quote(target)}", progress, ct, 900_000).ConfigureAwait(false);
            if (!r.Success)
            {
                OmegaLog.Write($"[MacDiagnostics] repairVolume fallo ({r.ExitCode}); reintento elevado");
                r = await MacShell.RunElevatedAsync($"diskutil repairVolume {MacShell.Quote(target)}", progress, ct, 900_000).ConfigureAwait(false);
            }

            string tail = Tail(r.Output, 12);
            if (r.Success)
            {
                string ok = string.Format(SvcUtil.L3(
                    "Volumen {0}: reparacion completada.",
                    "Volume {0}: repair completed.",
                    "Volume {0}: reparo concluído."), target);
                OmegaLog.Write($"[MacDiagnostics] RepairVolumeAsync fin: ok ({target})");
                return new OpResult(true, ok, tail);
            }
            OmegaLog.Write($"[MacDiagnostics] RepairVolumeAsync fin: fallo ({r.ExitCode})");
            return new OpResult(false, string.Format(MacLoc.L("Run_Fail"), r.ExitCode), tail);
        }
        catch (Exception ex)
        {
            OmegaLog.Exception("MacDiagnostics.RepairVolumeAsync", ex);
            return new OpResult(false, ex.Message);
        }
    }

    /// <summary>
    /// Volumenes candidatos: identificadores diskN-sM de `diskutil list` cuyo
    /// `diskutil info` dice "Mounted: Yes" con punto de montaje bajo /Volumes/.
    /// El raiz ("/") se excluye siempre.
    /// </summary>
    private static string? FindFirstMountableNonRootVolume()
    {
        try
        {
            var list = MacShell.RunSync("diskutil list", 20_000);
            var ids = Regex.Matches(list.Output, @"(?<![A-Za-z0-9])(disk\d+s\d+)(?![A-Za-z0-9])")
                .Select(m => m.Groups[1].Value)
                .Distinct()
                .Take(16);

            foreach (string id in ids)
            {
                var info = MacShell.RunSync($"diskutil info {MacShell.Quote(id)}", 10_000);
                if (!info.Success) continue;
                if (!info.Output.Contains("Mounted: Yes", StringComparison.OrdinalIgnoreCase)) continue;

                var mount = Regex.Match(info.Output, @"Mount Point:\s*(\S+)");
                if (!mount.Success) continue;
                string point = mount.Groups[1].Value;
                if (point == "/" || !point.StartsWith("/Volumes/", StringComparison.Ordinal)) continue;
                return id;
            }
        }
        catch (Exception ex)
        {
            OmegaLog.Exception("MacDiagnostics.FindFirstMountableNonRootVolume", ex);
        }
        return null;
    }

    /// <summary>sw_vers + system_profiler + SMART (diskutil info /) + tmutil listlocalsnapshots.</summary>
    public static Task<SystemHealthInfo?> SystemHealthAsync(IProgress<string>? progress = null, CancellationToken ct = default)
    {
        return Task.Run(() =>
        {
            OmegaLog.Write("[MacDiagnostics] SystemHealthAsync inicio");
            try
            {
                progress?.Report(SvcUtil.L3("Recopilando informacion del sistema...", "Gathering system information...", "Coletando informações do sistema..."));

                string osVersion = MacShell.RunSync("sw_vers -productVersion", 10_000).Output.Trim();

                var hw = MacShell.RunSync("system_profiler SPHardwareDataType", 30_000).Output;
                string model = FirstValue(hw, "Model Name");
                if (model.Length == 0) model = FirstValue(hw, "Model Identifier");
                string chip = FirstValue(hw, "Chip");
                if (chip.Length == 0) chip = FirstValue(hw, "Processor Name");

                long ramBytes = ParseMemoryBytes(FirstValue(hw, "Memory"));
                if (ramBytes <= 0)
                    _ = long.TryParse(MacShell.RunSync("sysctl -n hw.memsize", 5_000).Output.Trim(), out ramBytes);

                var disk = MacShell.RunSync("diskutil info /", 20_000).Output;
                string volumeName = FirstValue(disk, "Volume Name");
                string fsType = FirstValue(disk, "File System Personality");
                if (fsType.Length == 0) fsType = FirstValue(disk, "Type (Bundle)");

                bool smartVerified = disk.Contains("SMART Status: Verified", StringComparison.OrdinalIgnoreCase);
                string smartSummary = Regex.Match(disk, @"SMART Status:\s*(.+?)\s*$", RegexOptions.Multiline) is { Success: true } m
                    ? m.Groups[1].Value.Trim()
                    : SvcUtil.L3("no disponible", "not available", "não disponível");

                int snapshots = 0;
                var tm = MacShell.RunSync("tmutil listlocalsnapshots /", 20_000);
                foreach (string line in tm.Output.Split('\n'))
                    if (line.Contains("com.apple.TimeMachine", StringComparison.Ordinal))
                        snapshots++;

                var health = new SystemHealthInfo(osVersion, model, chip, ramBytes, smartVerified, smartSummary,
                    snapshots, volumeName, fsType);
                OmegaLog.Write($"[MacDiagnostics] SystemHealthAsync fin: macOS {osVersion}, {model}, snapshots={snapshots}, SMART={smartSummary}");
                return health;
            }
            catch (Exception ex)
            {
                OmegaLog.Exception("MacDiagnostics.SystemHealthAsync", ex);
                return null;
            }
        }, ct);
    }

    /// <summary>Texto formateado del reporte de salud para el panel/log.</summary>
    public static async Task<string> SystemHealthReportAsync(IProgress<string>? progress = null, CancellationToken ct = default)
    {
        OmegaLog.Write("[MacDiagnostics] SystemHealthReportAsync inicio");
        try
        {
            var h = await SystemHealthAsync(progress, ct).ConfigureAwait(false);
            if (h is null)
            {
                string err = SvcUtil.L3(
                    "No se pudo recopilar la salud del sistema. Revisa el log beta.",
                    "Could not gather system health. Check the beta log.",
                    "Não foi possível coletar a saúde do sistema. Veja o log beta.");
                return err;
            }

            var sb = new StringBuilder();
            sb.AppendLine("=== " + MacLoc.L("Act_SysInfo") + " ===");
            sb.AppendLine(SvcUtil.L3("macOS:", "macOS:", "macOS:") + " " + h.MacOsVersion);
            sb.AppendLine(SvcUtil.L3("Modelo:", "Model:", "Modelo:") + " " + (string.IsNullOrWhiteSpace(h.Model) ? "?" : h.Model));
            sb.AppendLine(SvcUtil.L3("Chip:", "Chip:", "Chip:") + " " + (string.IsNullOrWhiteSpace(h.Chip) ? "?" : h.Chip));
            sb.AppendLine(SvcUtil.L3("RAM total:", "Total RAM:", "RAM total:") + " " + SvcUtil.Bytes(h.TotalRamBytes));
            sb.AppendLine(SvcUtil.L3("Volumen:", "Volume:", "Volume:") + " " +
                (string.IsNullOrWhiteSpace(h.VolumeName) ? "/" : h.VolumeName) + " (" +
                (string.IsNullOrWhiteSpace(h.FsType) ? "?" : h.FsType) + ")");

            bool isSsd = await MacSsd.IsSsdAsync(ct).ConfigureAwait(false);
            sb.AppendLine("SSD: " + (isSsd
                ? SvcUtil.L3("Sí", "Yes", "Sim")
                : SvcUtil.L3("No", "No", "Não")));
            if (isSsd)
                sb.AppendLine("-> " + MacLoc.L("Beta_Ssd_Protected"));

            sb.AppendLine("S.M.A.R.T.: " + h.SmartSummary);
            if (!h.SmartVerified)
                sb.AppendLine("-> " + SvcUtil.L3(
                    "ATENCION: el estado S.M.A.R.T. no es Verified. Copia tus datos cuanto antes.",
                    "WARNING: S.M.A.R.T. status is not Verified. Back up your data as soon as possible.",
                    "ATENÇÃO: o status S.M.A.R.T. não é Verified. Faça backup dos seus dados o quanto antes."));

            sb.AppendLine(SvcUtil.L3("Snapshots locales de Time Machine:", "Local Time Machine snapshots:", "Snapshots locais do Time Machine:") + " " + h.LocalSnapshots);

            string report = sb.ToString().TrimEnd();
            OmegaLog.Write("[MacDiagnostics] SystemHealthReportAsync fin");
            return report;
        }
        catch (Exception ex)
        {
            OmegaLog.Exception("MacDiagnostics.SystemHealthReportAsync", ex);
            return SvcUtil.L3("Error generando el reporte: ", "Error generating the report: ", "Erro ao gerar o relatório: ") + ex.Message;
        }
    }

    // ------------------------------------------------------------- parsing

    private static string FirstValue(string text, string key)
    {
        var m = Regex.Match(text, Regex.Escape(key) + @":\s*(.+?)\s*$", RegexOptions.Multiline);
        return m.Success ? m.Groups[1].Value.Trim() : string.Empty;
    }

    /// <summary>"16 GB" -> bytes (system_profiler); tolera GB/TB/MB.</summary>
    private static long ParseMemoryBytes(string value)
    {
        var m = Regex.Match(value, @"([0-9]+(?:[.,][0-9]+)?)\s*(TB|GB|MB)", RegexOptions.IgnoreCase);
        if (!m.Success) return 0;
        if (!double.TryParse(m.Groups[1].Value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double amount))
            return 0;
        return m.Groups[2].Value.ToUpperInvariant() switch
        {
            "TB" => (long)(amount * 1024L * 1024 * 1024 * 1024),
            "GB" => (long)(amount * 1024L * 1024 * 1024),
            "MB" => (long)(amount * 1024L * 1024),
            _ => 0
        };
    }

    private static string Tail(string text, int lines)
    {
        var parts = text.Split('\n').Select(p => p.TrimEnd('\r')).Where(p => p.Length > 0).ToList();
        return string.Join('\n', parts.TakeLast(lines));
    }
}
