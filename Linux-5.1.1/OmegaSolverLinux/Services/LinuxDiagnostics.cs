using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using OmegaSolver.Core;

namespace OmegaSolver.Services;

/// <summary>
/// Diagnostico de disco y hardware: port de DiagnosticsService de la V5 y de
/// MacDiagnostics de la beta macOS. Equivalencias reales:
///   - SFC/DISM (integridad) -> rpm -Va (Fedora/SUSE) o debsums (Debian/Ubuntu).
///   - CHKDSK -> fsck.<fstype> en volumenes DESMONTADOS; la raiz montada solo se
///     verifica (fsck -n) o se explica el procedimiento seguro de reinicio, igual
///     que la proteccion SSV de macOS.
///   - Salud -> os-release + uname + lscpu + /proc/meminfo + findmnt + smartctl
///     + snapshots (timeshift/snapper/btrfs) + unidades systemd fallidas.
/// </summary>
public static class LinuxDiagnostics
{
    /// <summary>Verificacion no destructiva: integridad de paquetes + fsck -n en volumen seguro.</summary>
    public static async Task<OpResult> VerifyVolumeAsync(IProgress<string>? progress = null, CancellationToken ct = default)
    {
        OmegaLog.Write("[LinuxDiagnostics] VerifyVolumeAsync inicio");
        try
        {
            var sections = new StringBuilder();
            bool anyRan = false;
            bool anyFail = false;

            // 1) Integridad de paquetes del sistema (equivalente SFC/DISM).
            if (LinuxShell.CommandExists("rpm"))
            {
                progress?.Report("rpm -Va (verificando paquetes del sistema)...");
                var r = await LinuxShell.RunAsync("rpm -Va 2>&1 | head -n 40", progress, ct, 600_000).ConfigureAwait(false);
                anyRan = true;
                // rpm -Va devuelve 0 sin cambios; >0 solo si fallo grave de la herramienta.
                sections.AppendLine(SvcUtil.L3("Integridad de paquetes (rpm -Va):",
                                               "Package integrity (rpm -Va):",
                                               "Integridade de pacotes (rpm -Va):"));
                string output = r.Output.Trim();
                sections.AppendLine(output.Length > 0 ? output : SvcUtil.L3("sin diferencias", "no differences", "sem diferenças"));
                if (!r.Success) anyFail = true;
            }
            else if (LinuxShell.CommandExists("debsums"))
            {
                progress?.Report("debsums -s (verificando paquetes del sistema)...");
                var r = await LinuxShell.RunAsync("debsums -s 2>&1 | head -n 40", progress, ct, 600_000).ConfigureAwait(false);
                anyRan = true;
                sections.AppendLine(SvcUtil.L3("Integridad de paquetes (debsums):",
                                               "Package integrity (debsums):",
                                               "Integridade de pacotes (debsums):"));
                string output = r.Output.Trim();
                sections.AppendLine(output.Length > 0 ? output : SvcUtil.L3("sin diferencias", "no differences", "sem diferenças"));
                if (!r.Success) anyFail = true;
            }
            else
            {
                sections.AppendLine(SvcUtil.L3(
                    "Integridad de paquetes: instala 'debsums' (Debian/Ubuntu) o usa rpm -Va (Fedora/SUSE) para verificacion completa.",
                    "Package integrity: install 'debsums' (Debian/Ubuntu) or use rpm -Va (Fedora/SUSE) for a full check.",
                    "Integridade de pacotes: instale 'debsums' (Debian/Ubuntu) ou use rpm -Va (Fedora/SUSE) para verificacao completa."));
            }

            // 2) fsck de solo lectura en el primer volumen desmontado seguro.
            var candidate = FindUnmountedVolume();
            if (candidate is { } vol)
            {
                progress?.Report($"fsck -n {vol.Device} (solo lectura)...");
                var r = await LinuxShell.RunAsync($"fsck -n {LinuxShell.Quote(vol.Device)} 2>&1 | tail -n 25", progress, ct, 300_000).ConfigureAwait(false);
                anyRan = true;
                sections.AppendLine();
                sections.AppendLine(SvcUtil.L3($"fsck (solo lectura) en {vol.Device} ({vol.FsType}):",
                                               $"fsck (read-only) on {vol.Device} ({vol.FsType}):",
                                               $"fsck (somente leitura) em {vol.Device} ({vol.FsType}):"));
                sections.AppendLine(r.Output.Trim());
                if (!r.Success) anyFail = true;
            }
            else
            {
                sections.AppendLine();
                sections.AppendLine(SvcUtil.L3(
                    "No hay volumenes desmontados para fsck de solo lectura (la raiz montada no se verifica en caliente).",
                    "No unmounted volumes for a read-only fsck (the mounted root cannot be checked live).",
                    "Não há volumes desmontados para fsck somente leitura (a raiz montada não é verificada em execução)."));
            }

            string tail = sections.ToString().TrimEnd();
            if (!anyRan)
                return new OpResult(false, SvcUtil.L3(
                    "No hay herramientas de verificacion disponibles (rpm/debsums/fsck).",
                    "No verification tools available (rpm/debsums/fsck).",
                    "Não há ferramentas de verificação disponíveis (rpm/debsums/fsck)."), tail);

            OmegaLog.Write($"[LinuxDiagnostics] VerifyVolumeAsync fin: ok={!anyFail}");
            return anyFail
                ? new OpResult(false, string.Format(LinuxLoc.L("Run_Fail"), 1), tail)
                : new OpResult(true, LinuxLoc.L("Run_Ok"), tail);
        }
        catch (Exception ex)
        {
            OmegaLog.Exception("LinuxDiagnostics.VerifyVolumeAsync", ex);
            return new OpResult(false, ex.Message);
        }
    }

    /// <summary>fsck de reparacion en volumen desmontado seguro (elevado); la raiz solo se explica.</summary>
    public static async Task<OpResult> RepairVolumeAsync(IProgress<string>? progress = null, CancellationToken ct = default)
    {
        OmegaLog.Write("[LinuxDiagnostics] RepairVolumeAsync inicio");
        try
        {
            var candidate = FindUnmountedVolume();
            if (candidate is null)
            {
                // La raiz esta montada por definicion: mensaje seguro (como SSV en macOS).
                string msg = SvcUtil.L3(
                    "El volumen raiz esta montado: Linux no permite fsck de reparacion en caliente. Para reparar la raiz: reinicia y deja que systemd-fsck revise, o crea el archivo /forcefsck (sudo touch /forcefsck) y reinicia. Los USB/discos externos se reparan aqui cuando estan desmontados.",
                    "The root volume is mounted: Linux does not allow a live repair fsck. To repair the root: reboot and let systemd-fsck check it, or create /forcefsck (sudo touch /forcefsck) and reboot. External USB drives are repaired here when unmounted.",
                    "O volume raiz está montado: o Linux não permite fsck de reparo em execução. Para reparar a raiz: reinicie e deixe o systemd-fsck verificar, ou crie /forcefsck (sudo touch /forcefsck) e reinicie. USBs/discos externos são reparados aqui quando desmontados.");
                OmegaLog.Write("[LinuxDiagnostics] RepairVolumeAsync: raiz montada -> solo explicacion (proteccion)");
                return new OpResult(false, msg);
            }

            (string Device, string FsType) vol = candidate.Value;
            string fsckBin = LinuxShell.CommandExists($"fsck.{vol.FsType}") ? $"fsck.{vol.FsType}" : "fsck";
            string command = $"{fsckBin} -y {LinuxShell.Quote(vol.Device)}";
            progress?.Report($"{command} ...");
            var r = await LinuxShell.RunElevatedAsync(command, progress, ct, 900_000).ConfigureAwait(false);
            string tail = Tail(r.Output, 12);

            if (r.Success)
            {
                string ok = string.Format(SvcUtil.L3(
                    "Volumen {0}: reparacion completada.",
                    "Volume {0}: repair completed.",
                    "Volume {0}: reparo concluído."), vol.Device);
                OmegaLog.Write($"[LinuxDiagnostics] RepairVolumeAsync fin: ok ({vol.Device})");
                return new OpResult(true, ok, tail);
            }
            OmegaLog.Write($"[LinuxDiagnostics] RepairVolumeAsync fin: fallo ({r.ExitCode})");
            return new OpResult(false, string.Format(LinuxLoc.L("Run_Fail"), r.ExitCode), tail);
        }
        catch (Exception ex)
        {
            OmegaLog.Exception("LinuxDiagnostics.RepairVolumeAsync", ex);
            return new OpResult(false, ex.Message);
        }
    }

    /// <summary>
    /// Primer volumen con filesystem NO montado (lsblk -o NAME,FSTYPE,MOUNTPOINT).
    /// Solo dispositivos de bloque reales (sd*/nvme*/vd*/mmcblk*), nunca loop/zram.
    /// </summary>
    private static (string Device, string FsType)? FindUnmountedVolume()
    {
        try
        {
            var r = LinuxShell.RunSync("lsblk -rno NAME,FSTYPE,MOUNTPOINT 2>/dev/null", 15_000);
            foreach (string line in r.Output.Split('\n'))
            {
                var parts = line.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 2) continue;
                string name = parts[0];
                if (!Regex.IsMatch(name, @"^(sd[a-z]+|nvme\d+n\d+p\d+|vd[a-z]+|mmcblk\d+p\d+)$")) continue;
                string fsType = parts[1];
                if (fsType is "swap" or "crypto_LUKS" || fsType.Length == 0) continue;
                string? mount = parts.Length >= 3 ? parts[2] : null;
                if (string.IsNullOrEmpty(mount) || mount == "~")
                    return ("/dev/" + name, fsType);
            }
        }
        catch (Exception ex)
        {
            OmegaLog.Exception("LinuxDiagnostics.FindUnmountedVolume", ex);
        }
        return null;
    }

    /// <summary>Datos de salud del sistema (distro, kernel, CPU, RAM, SMART, snapshots).</summary>
    public static Task<SystemHealthInfo?> SystemHealthAsync(IProgress<string>? progress = null, CancellationToken ct = default)
    {
        return Task.Run(() =>
        {
            OmegaLog.Write("[LinuxDiagnostics] SystemHealthAsync inicio");
            try
            {
                progress?.Report(SvcUtil.L3("Recopilando informacion del sistema...", "Gathering system information...", "Coletando informações do sistema..."));

                string osVersion = LinuxShell.RunSync("cat /etc/os-release 2>/dev/null | grep PRETTY_NAME | cut -d'\"' -f2", 10_000).Output.Trim();
                if (osVersion.Length == 0) osVersion = "Linux";

                string kernel = LinuxShell.RunSync("uname -r", 5_000).Output.Trim();

                string model = LinuxShell.RunSync("cat /sys/devices/virtual/dmi/id/product_name 2>/dev/null || cat /proc/device-tree/model 2>/dev/null || hostname", 10_000).Output.Trim();
                string cpu = LinuxShell.RunSync("lscpu 2>/dev/null | grep 'Model name' | cut -d':' -f2", 10_000).Output.Trim();
                if (cpu.Length == 0) cpu = LinuxShell.RunSync("uname -m", 5_000).Output.Trim();

                long ramBytes = MemInfo("MemTotal");

                // Volumen raiz: findmnt (util-linux, universal).
                var root = LinuxShell.RunSync("findmnt -rno SOURCE,FSTYPE / 2>/dev/null", 10_000).Output.Trim();
                string volumeName = root.Split(' ').FirstOrDefault() ?? "?";
                string fsType = root.Split(' ').Skip(1).FirstOrDefault() ?? "?";

                // SMART si smartctl existe: primer disco fisico.
                bool smartVerified = false;
                string smartSummary = SvcUtil.L3("no disponible (instala smartmontools)", "not available (install smartmontools)", "não disponível (instale o smartmontools)");
                if (LinuxShell.CommandExists("smartctl"))
                {
                    string disk = LinuxShell.RunSync("lsblk -rno NAME,TYPE 2>/dev/null | awk '$2==\"disk\"{print \"/dev/\"$1; exit}'", 10_000).Output.Trim();
                    if (disk.Length > 0)
                    {
                        var smart = LinuxShell.RunSync($"smartctl -H {LinuxShell.Quote(disk)} 2>&1", 30_000);
                        var m = Regex.Match(smart.Output, @"result:\s*(.+?)\s*$", RegexOptions.Multiline);
                        if (m.Success)
                        {
                            smartSummary = m.Groups[1].Value.Trim() + $" ({disk})";
                            smartVerified = smartSummary.StartsWith("PASSED", StringComparison.OrdinalIgnoreCase);
                        }
                        else
                        {
                            smartSummary = SvcUtil.L3("sin respuesta (NVMe/RAID/USB)", "no response (NVMe/RAID/USB)", "sem resposta (NVMe/RAID/USB)");
                        }
                    }
                }

                // Snapshots: timeshift / snapper / btrfs.
                int snapshots = CountSnapshots();

                var health = new SystemHealthInfo(osVersion, kernel, model, cpu, ramBytes, smartVerified, smartSummary,
                    snapshots, volumeName, fsType);
                OmegaLog.Write($"[LinuxDiagnostics] SystemHealthAsync fin: {osVersion}, kernel {kernel}, snapshots={snapshots}");
                return health;
            }
            catch (Exception ex)
            {
                OmegaLog.Exception("LinuxDiagnostics.SystemHealthAsync", ex);
                return null;
            }
        }, ct);
    }

    /// <summary>Texto formateado del reporte de salud para el panel/log.</summary>
    public static async Task<string> SystemHealthReportAsync(IProgress<string>? progress = null, CancellationToken ct = default)
    {
        OmegaLog.Write("[LinuxDiagnostics] SystemHealthReportAsync inicio");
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
            sb.AppendLine("=== " + LinuxLoc.L("Act_SysInfo") + " ===");
            sb.AppendLine(SvcUtil.L3("Distro:", "Distro:", "Distro:") + " " + h.OsVersion);
            sb.AppendLine(SvcUtil.L3("Kernel:", "Kernel:", "Kernel:") + " " + (string.IsNullOrWhiteSpace(h.Kernel) ? "?" : h.Kernel));
            sb.AppendLine(SvcUtil.L3("Modelo:", "Model:", "Modelo:") + " " + (string.IsNullOrWhiteSpace(h.HostModel) ? "?" : h.HostModel));
            sb.AppendLine(SvcUtil.L3("CPU:", "CPU:", "CPU:") + " " + (string.IsNullOrWhiteSpace(h.CpuModel) ? "?" : h.CpuModel));
            sb.AppendLine(SvcUtil.L3("RAM total:", "Total RAM:", "RAM total:") + " " + SvcUtil.Bytes(h.TotalRamBytes));
            sb.AppendLine(SvcUtil.L3("Volumen raiz:", "Root volume:", "Volume raiz:") + " " +
                (string.IsNullOrWhiteSpace(h.VolumeName) ? "/" : h.VolumeName) + " (" +
                (string.IsNullOrWhiteSpace(h.FsType) ? "?" : h.FsType) + ")");

            bool isSsd = await LinuxSsd.IsSsdAsync(ct).ConfigureAwait(false);
            sb.AppendLine("SSD: " + (isSsd
                ? SvcUtil.L3("Sí", "Yes", "Sim")
                : SvcUtil.L3("No", "No", "Não")));
            if (isSsd)
                sb.AppendLine("-> " + LinuxLoc.L("Beta_Ssd_Protected"));

            sb.AppendLine("S.M.A.R.T.: " + h.SmartSummary);
            if (!h.SmartVerified && !h.SmartSummary.Contains("no disponible", StringComparison.OrdinalIgnoreCase))
                sb.AppendLine("-> " + SvcUtil.L3(
                    "ATENCION: el estado S.M.A.R.T. no es PASSED. Copia tus datos cuanto antes.",
                    "WARNING: S.M.A.R.T. status is not PASSED. Back up your data as soon as possible.",
                    "ATENÇÃO: o status S.M.A.R.T. não é PASSED. Faça backup dos seus dados o quanto antes."));

            sb.AppendLine(SvcUtil.L3("Snapshots del sistema:", "System snapshots:", "Snapshots do sistema:") + " " + h.LocalSnapshots);

            // Unidades fallidas (systemd) o init alternativo.
            var failed = LinuxShell.RunSync("systemctl --failed --no-legend --no-pager 2>/dev/null | grep -c 'failed'", 10_000);
            if (failed.Success)
            {
                sb.AppendLine(SvcUtil.L3("Unidades systemd fallidas:", "Failed systemd units:", "Unidades systemd com falha:") + " " + failed.Output.Trim());
            }
            else
            {
                sb.AppendLine(SvcUtil.L3("Init: sin systemd (OpenRC/runit): verificacion de unidades omitida.",
                    "Init: no systemd (OpenRC/runit): unit check skipped.",
                    "Init: sem systemd (OpenRC/runit): verificação de unidades omitida."));
            }

            var df = LinuxShell.RunSync("df -h / 2>/dev/null | tail -n 1", 10_000);
            if (df.Success) sb.AppendLine("df /: " + df.Output.Trim());

            string report = sb.ToString().TrimEnd();
            OmegaLog.Write("[LinuxDiagnostics] SystemHealthReportAsync fin");
            return report;
        }
        catch (Exception ex)
        {
            OmegaLog.Exception("LinuxDiagnostics.SystemHealthReportAsync", ex);
            return SvcUtil.L3("Error generando el reporte: ", "Error generating the report: ", "Erro ao gerar o relatório: ") + ex.Message;
        }
    }

    // ------------------------------------------------------------- parsing

    /// <summary>Cuenta snapshots: timeshift, snapper o subvolumenes btrfs (el primero que exista).</summary>
    private static int CountSnapshots()
    {
        try
        {
            if (LinuxShell.CommandExists("timeshift"))
            {
                var t = LinuxShell.RunSync("timeshift --list 2>/dev/null | grep -c '^>'", 30_000);
                if (t.Success && int.TryParse(t.Output.Trim(), out int n1)) return n1;
            }
            if (LinuxShell.CommandExists("snapper"))
            {
                var s = LinuxShell.RunSync("snapper list 2>/dev/null | tail -n +4 | grep -c .", 30_000);
                if (s.Success && int.TryParse(s.Output.Trim(), out int n2)) return n2;
            }
            if (LinuxShell.CommandExists("btrfs"))
            {
                var b = LinuxShell.RunSync("btrfs subvolume list / 2>/dev/null | grep -c snapshots", 30_000);
                if (b.Success && int.TryParse(b.Output.Trim(), out int n3)) return n3;
            }
        }
        catch (Exception ex)
        {
            OmegaLog.Exception("LinuxDiagnostics.CountSnapshots", ex);
        }
        return 0;
    }

    /// <summary>Lee un campo de /proc/meminfo (kB) y lo devuelve en bytes.</summary>
    private static long MemInfo(string field)
    {
        try
        {
            foreach (string line in File.ReadLines("/proc/meminfo"))
            {
                if (!line.StartsWith(field + ':', StringComparison.Ordinal)) continue;
                string valuePart = line[(field.Length + 1)..].Trim();
                string number = valuePart.Split(' ')[0];
                return long.TryParse(number, NumberStyles.Integer, CultureInfo.InvariantCulture, out long kb)
                    ? kb * 1024L
                    : 0;
            }
        }
        catch { }
        return 0;
    }

    private static string Tail(string text, int lines)
    {
        var parts = text.Split('\n').Select(p => p.TrimEnd('\r')).Where(p => p.Length > 0).ToList();
        return string.Join('\n', parts.TakeLast(lines));
    }
}
