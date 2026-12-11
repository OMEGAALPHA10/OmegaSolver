using System.Globalization;
using System.Text.RegularExpressions;
using OmegaSolver.Core;

namespace OmegaSolver.Services;

/// <summary>
/// Monitor de procesos y memoria: port del Administrador de tareas de la V5 y
/// de MacProcesses de la beta macOS. `ps -axo` para los procesos (rss en KB ->
/// bytes), /proc/meminfo para la memoria (sin shell: funciona hasta sin ps) y
/// kill -15/-9 para terminar procesos.
/// </summary>
public static class LinuxProcesses
{
    /// <summary>ps -axo pid,ppid,pcpu,pmem,rss,state,comm para TODOS los procesos.</summary>
    public static Task<List<ProcessInfo>> ListAsync(CancellationToken ct = default)
    {
        return Task.Run(() =>
        {
            OmegaLog.Write("[LinuxProcesses] ListAsync inicio");
            var list = new List<ProcessInfo>();
            try
            {
                var r = LinuxShell.RunSync("ps -axo pid=,ppid=,pcpu=,pmem=,rss=,state=,comm=", 30_000);
                // Columnas fijas pid ppid pcpu pmem rss state; el resto es el
                // comando (puede contener espacios).
                var rx = new Regex(
                    @"^\s*(\d+)\s+(\d+)\s+([0-9.,]+)\s+([0-9.,]+)\s+(\d+)\s+(\S+)\s*(.*)$",
                    RegexOptions.Compiled);

                foreach (string line in r.Output.Split('\n'))
                {
                    var m = rx.Match(line);
                    if (!m.Success) continue;
                    try
                    {
                        int pid = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                        int ppid = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
                        double cpu = ParseDouble(m.Groups[3].Value);
                        double mem = ParseDouble(m.Groups[4].Value);
                        long rssBytes = long.Parse(m.Groups[5].Value, CultureInfo.InvariantCulture) * 1024L;
                        string state = m.Groups[6].Value;
                        string command = m.Groups[7].Value.Trim();
                        list.Add(new ProcessInfo(pid, ppid, cpu, mem, rssBytes, state, command));
                    }
                    catch { /* linea cambiada entre lecturas: se ignora */ }
                }

                OmegaLog.Write($"[LinuxProcesses] ListAsync fin: {list.Count} procesos");
                return list;
            }
            catch (Exception ex)
            {
                OmegaLog.Exception("LinuxProcesses.ListAsync", ex);
                return list;
            }
        }, ct);
    }

    /// <summary>
    /// /proc/meminfo: total, en uso (total-disponible), cacheada, buffers,
    /// swap usada y disponible. Mapeo sobre MemoryStatus:
    ///   TotalBytes=MemTotal, ActiveBytes=EnUso, InactiveBytes=Cached+SReclaimable,
    ///   WiredBytes=Buffers, CompressedBytes=SwapUsed, FreeBytes=MemAvailable.
    /// </summary>
    public static Task<MemoryStatus?> MemoryAsync()
    {
        return Task.Run<MemoryStatus?>(() =>
        {
            OmegaLog.Write("[LinuxProcesses] MemoryAsync inicio");
            try
            {
                long total = MemInfo("MemTotal");
                long free = MemInfo("MemFree");
                long available = MemInfo("MemAvailable");
                long buffers = MemInfo("Buffers");
                long cached = MemInfo("Cached");
                long sreclaimable = MemInfo("SReclaimable");
                long swapTotal = MemInfo("SwapTotal");
                long swapFree = MemInfo("SwapFree");

                if (total <= 0) return null;

                long used = total - Math.Max(available, 0);
                if (used < 0) used = 0;
                long cacheBytes = Math.Max(0, cached + sreclaimable);

                var status = new MemoryStatus(
                    TotalBytes: total,
                    ActiveBytes: used,
                    InactiveBytes: cacheBytes,
                    WiredBytes: Math.Max(0, buffers),
                    CompressedBytes: Math.Max(0, swapTotal - swapFree),
                    FreeBytes: available > 0 ? available : free);

                OmegaLog.Write($"[LinuxProcesses] MemoryAsync fin: total={SvcUtil.Bytes(total)}, enUso={SvcUtil.Bytes(status.ActiveBytes)}, disponible={SvcUtil.Bytes(status.FreeBytes)}");
                return status;
            }
            catch (Exception ex)
            {
                OmegaLog.Exception("LinuxProcesses.MemoryAsync", ex);
                return null;
            }
        });
    }

    /// <summary>Kill por PID (con confirmacion en la capa UI, no aqui).</summary>
    public static async Task<OpResult> KillAsync(int pid, bool force, CancellationToken ct = default)
    {
        OmegaLog.Write($"[LinuxProcesses] KillAsync inicio (pid={pid}, force={force})");
        try
        {
            if (pid <= 1)
            {
                string invalid = SvcUtil.L3("PID no valido.", "Invalid PID.", "PID inválido.");
                return new OpResult(false, invalid);
            }

            string command = force ? $"kill -9 {pid}" : $"kill -15 {pid}";
            var r = await LinuxShell.RunAsync(command, null, ct, 15_000).ConfigureAwait(false);
            if (r.Success)
            {
                OmegaLog.Write($"[LinuxProcesses] KillAsync fin: pid {pid} terminado");
                return new OpResult(true, LinuxLoc.L("Run_Ok"), $"pid {pid}");
            }
            OmegaLog.Write($"[LinuxProcesses] KillAsync fin: fallo ({r.ExitCode}) {r.Output.Trim()}");
            return new OpResult(false, string.Format(LinuxLoc.L("Run_Fail"), r.ExitCode), r.Output.Trim());
        }
        catch (Exception ex)
        {
            OmegaLog.Exception("LinuxProcesses.KillAsync", ex);
            return new OpResult(false, ex.Message);
        }
    }

    // ------------------------------------------------------------- parsing

    /// <summary>Lee un campo de /proc/meminfo (valores en kB) y lo devuelve en bytes.</summary>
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

    private static double ParseDouble(string value) =>
        double.TryParse(value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double d) ? d : 0;
}
