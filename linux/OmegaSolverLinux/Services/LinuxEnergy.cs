using System.Text.RegularExpressions;
using OmegaSolver.Core;

namespace OmegaSolver.Services;

/// <summary>
/// Energia del equipo Linux: port del panel powercfg de la V5 y de MacEnergy de
/// la beta macOS. Lectura con power-profiles-daemon (powerprofilesctl), TLP,
/// gobernador de CPU (cpupower o /sys/.../scaling_governor) y bateria
/// (/sys/class/power_supply). Los cambios SIEMPRE van precedidos de un respaldo
/// via LinuxBackups.SaveAsync para que RevertAllAsync restaure el valor original.
/// En distros sin systemd los modulos simplemente se reportan como ausentes.
/// </summary>
public static class LinuxEnergy
{
    /// <summary>Reporte legible del estado de energia (perfil, gobernador, bateria).</summary>
    public static Task<string> ReportAsync(CancellationToken ct = default)
    {
        return Task.Run(() =>
        {
            OmegaLog.Write("[LinuxEnergy] ReportAsync inicio");
            try
            {
                var lines = new List<string> { "=== " + LinuxLoc.L("Act_Energy") + " ===" };

                // 1) Perfil de energia: power-profiles-daemon o TLP.
                if (LinuxShell.CommandExists("powerprofilesctl"))
                {
                    var r = LinuxShell.RunSync("powerprofilesctl get 2>/dev/null", 10_000);
                    lines.Add(SvcUtil.L3("Perfil (power-profiles-daemon): ", "Profile (power-profiles-daemon): ", "Perfil (power-profiles-daemon): ") + r.Output.Trim());
                }
                else if (LinuxShell.CommandExists("tlp-stat"))
                {
                    var r = LinuxShell.RunSync("tlp-stat -s 2>/dev/null | head -n 12", 15_000);
                    lines.Add(SvcUtil.L3("TLP:", "TLP:", "TLP:") + " " + (r.Output.Trim().Length > 0 ? r.Output.Trim() : "activo"));
                }
                else
                {
                    lines.Add(SvcUtil.L3(
                        "Perfil: sin power-profiles-daemon ni TLP (la distro usa valores por defecto).",
                        "Profile: no power-profiles-daemon nor TLP (distro defaults in use).",
                        "Perfil: sem power-profiles-daemon nem TLP (padrões da distro)."));
                }

                // 2) Gobernador de CPU.
                var gov = LinuxShell.RunSync("cat /sys/devices/system/cpu/cpu0/cpufreq/scaling_governor 2>/dev/null", 8_000);
                if (gov.Success && gov.Output.Trim().Length > 0)
                    lines.Add(SvcUtil.L3("Gobernador de CPU: ", "CPU governor: ", "Governador da CPU: ") + gov.Output.Trim());

                // 3) Bateria.
                string battery = BatteryReport();
                if (battery.Length > 0) lines.Add(battery);

                string report = string.Join('\n', lines);
                OmegaLog.Write($"[LinuxEnergy] ReportAsync fin: {lines.Count} lineas");
                return report;
            }
            catch (Exception ex)
            {
                OmegaLog.Exception("LinuxEnergy.ReportAsync", ex);
                return LinuxLoc.L("Act_Energy") + ": " + ex.Message;
            }
        }, ct);
    }

    /// <summary>
    /// Cambiar ajuste de energia con respaldo previo (reversible via LinuxBackups).
    /// setting: "profile" (performance|balanced|power-saver, power-profiles-daemon)
    ///      o   "governor" (performance|powersave|schedutil|ondemand|..., elevado).
    /// </summary>
    public static async Task<OpResult> ApplySettingAsync(string setting, string value, bool elevated,
        IProgress<string>? progress = null, CancellationToken ct = default)
    {
        OmegaLog.Write($"[LinuxEnergy] ApplySettingAsync inicio (setting={setting}, value={value}, elevated={elevated})");
        try
        {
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

            string? applyCommand = settingToken switch
            {
                "profile" when LinuxShell.CommandExists("powerprofilesctl") =>
                    $"powerprofilesctl set {LinuxShell.Quote(valueToken)}",
                "governor" when LinuxShell.CommandExists("cpupower") =>
                    $"cpupower -c all frequency-set -g {LinuxShell.Quote(valueToken)}",
                "governor" =>
                    "for g in /sys/devices/system/cpu/cpu*/cpufreq/scaling_governor; do echo " + LinuxShell.Quote(valueToken) + " > \"$g\" 2>/dev/null; done; true",
                _ => null
            };

            if (applyCommand is null)
            {
                string noBackend = SvcUtil.L3(
                    settingToken == "profile"
                        ? "power-profiles-daemon no esta disponible (instala power-profiles-daemon o usa TLP)."
                        : "No hay interfaz para el gobernador de CPU (cpupower ausente).",
                    settingToken == "profile"
                        ? "power-profiles-daemon is not available (install power-profiles-daemon or use TLP)."
                        : "No CPU governor interface available (cpupower missing).",
                    settingToken == "profile"
                        ? "power-profiles-daemon não está disponível (instale o power-profiles-daemon ou use TLP)."
                        : "Sem interface para o governador da CPU (cpupower ausente).");
                return new OpResult(false, noBackend);
            }

            // 1) Respaldo ANTES de aplicar: valor actual (comando de deshacer).
            string? previous = ReadCurrentValue(settingToken);
            if (previous is not null && previous.Length > 0)
            {
                bool prevElevated = settingToken == "governor";
                await LinuxBackups.SaveAsync(
                    kind: "energy",
                    description: $"energia {settingToken} (antes: {previous})",
                    commands: new[] { new LinuxBackups.RestoreAction(
                        $"restaurar {settingToken}={previous}",
                        BuildApplyCommand(settingToken, previous),
                        prevElevated) },
                    copyPaths: Array.Empty<string>(),
                    ct).ConfigureAwait(false);
                OmegaLog.Write($"[LinuxEnergy] Respaldo previo: {settingToken}={previous}");
            }
            else
            {
                OmegaLog.Write($"[LinuxEnergy] Sin valor previo legible para '{settingToken}'; se aplica sin respaldo");
            }

            // 2) Aplicacion: elevada si se pide; si no, directa con reintento elevado.
            bool needsElevation = settingToken == "governor";
            var r = (elevated || needsElevation)
                ? await LinuxShell.RunElevatedAsync(applyCommand, progress, ct, 120_000).ConfigureAwait(false)
                : await LinuxShell.RunAsync(applyCommand, progress, ct, 60_000).ConfigureAwait(false);

            if (!r.Success && !elevated && !needsElevation)
            {
                OmegaLog.Write($"[LinuxEnergy] apply fallo ({r.ExitCode}); reintento elevado");
                r = await LinuxShell.RunElevatedAsync(applyCommand, progress, ct, 120_000).ConfigureAwait(false);
            }

            if (r.Success)
            {
                OmegaLog.Write($"[LinuxEnergy] ApplySettingAsync fin: {settingToken}={valueToken} ok");
                return new OpResult(true, LinuxLoc.L("Run_Ok"), $"{settingToken} = {valueToken}");
            }
            OmegaLog.Write($"[LinuxEnergy] ApplySettingAsync fin: fallo ({r.ExitCode}) {r.Output.Trim()}");
            return new OpResult(false, string.Format(LinuxLoc.L("Run_Fail"), r.ExitCode), r.Output.Trim());
        }
        catch (Exception ex)
        {
            OmegaLog.Exception("LinuxEnergy.ApplySettingAsync", ex);
            return new OpResult(false, ex.Message);
        }
    }

    private static string BuildApplyCommand(string setting, string value)
    {
        string quoted = LinuxShell.Quote(value);
        return setting switch
        {
            "profile" when LinuxShell.CommandExists("powerprofilesctl") => $"powerprofilesctl set {quoted}",
            "governor" when LinuxShell.CommandExists("cpupower") => $"cpupower -c all frequency-set -g {quoted}",
            "governor" => "for g in /sys/devices/system/cpu/cpu*/cpufreq/scaling_governor; do echo " + quoted + " > \"$g\" 2>/dev/null; done; true",
            _ => ""
        };
    }

    /// <summary>Valor actual del ajuste (perfil o gobernador) para el respaldo.</summary>
    private static string? ReadCurrentValue(string setting)
    {
        try
        {
            return setting switch
            {
                "profile" when LinuxShell.CommandExists("powerprofilesctl") =>
                    LinuxShell.RunSync("powerprofilesctl get 2>/dev/null", 10_000).Output.Trim() is { Length: > 0 } p ? p : null,
                "governor" =>
                    LinuxShell.RunSync("cat /sys/devices/system/cpu/cpu0/cpufreq/scaling_governor 2>/dev/null", 8_000).Output.Trim() is { Length: > 0 } g ? g : null,
                _ => null
            };
        }
        catch (Exception ex)
        {
            OmegaLog.Exception("LinuxEnergy.ReadCurrentValue", ex);
            return null;
        }
    }

    /// <summary>Estado de bateria desde /sys/class/power_supply (universal, sin upower).</summary>
    private static string BatteryReport()
    {
        try
        {
            foreach (string bat in Directory.GetFiles("/sys/class/power_supply", "*"))
            {
                string name = Path.GetFileName(bat);
                if (!name.StartsWith("BAT", StringComparison.OrdinalIgnoreCase)) continue;
                string status = TryRead(Path.Combine(bat, "status")) ?? "?";
                string capacity = TryRead(Path.Combine(bat, "capacity")) ?? "?";
                return SvcUtil.L3("Bateria: ", "Battery: ", "Bateria: ") + $"{capacity}% ({status})";
            }
        }
        catch { }
        return "";
    }

    private static string? TryRead(string path)
    {
        try { return File.ReadAllText(path).Trim(); }
        catch { return null; }
    }
}
