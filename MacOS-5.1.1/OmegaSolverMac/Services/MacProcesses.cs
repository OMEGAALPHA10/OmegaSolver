using System.Globalization;
using System.Text.RegularExpressions;
using OmegaSolver.Core;

namespace OmegaSolver.Services;

/// <summary>
/// Monitor de procesos y memoria: port del Administrador de tareas de la V5.
/// ps -axo para todos los procesos (rss en KB -> bytes), vm_stat + sysctl
/// hw.memsize para la memoria y kill -15/-9 para terminar procesos.
/// </summary>
public static class MacProcesses
{
    /// <summary>ps -axo pid,ppid,pcpu,pmem,rss,state,comm para TODOS los procesos.</summary>
    public static Task<List<ProcessInfo>> ListAsync(CancellationToken ct = default)
    {
        return Task.Run(() =>
        {
            OmegaLog.Write("[MacProcesses] ListAsync inicio");
            var list = new List<ProcessInfo>();
            try
            {
                var r = MacShell.RunSync("ps -axo pid=,ppid=,pcpu=,pmem=,rss=,state=,comm=", 30_000);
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

                OmegaLog.Write($"[MacProcesses] ListAsync fin: {list.Count} procesos");
                return list;
            }
            catch (Exception ex)
            {
                OmegaLog.Exception("MacProcesses.ListAsync", ex);
                return list;
            }
        }, ct);
    }

    /// <summary>vm_stat + sysctl hw.memsize: activa/inactiva/wired/comprimida/libre.</summary>
    public static Task<MemoryStatus?> MemoryAsync()
    {
        return Task.Run<MemoryStatus?>(() =>
        {
            OmegaLog.Write("[MacProcesses] MemoryAsync inicio");
            try
            {
                var stat = MacShell.RunSync("vm_stat", 15_000).Output;

                // El propio vm_stat publica el tamaño de pagina; si no, `pagesize`.
                long pageSize = 0;
                var header = Regex.Match(stat, @"page size of (\d+)");
                if (header.Success)
                    pageSize = long.Parse(header.Groups[1].Value, CultureInfo.InvariantCulture);
                if (pageSize <= 0)
                    _ = long.TryParse(MacShell.RunSync("pagesize", 5_000).Output.Trim(), out pageSize);
                if (pageSize <= 0) pageSize = 4096;

                long active = Pages(stat, "Pages active");
                long inactive = Pages(stat, "Pages inactive");
                long wired = Pages(stat, "Pages wired down");
                long compressed = Pages(stat, "Pages occupied by compressor");
                long free = Pages(stat, "Pages free");

                _ = long.TryParse(MacShell.RunSync("sysctl -n hw.memsize", 5_000).Output.Trim(), out long total);
                if (total <= 0) total = 0;

                var status = new MemoryStatus(
                    TotalBytes: total,
                    ActiveBytes: active * pageSize,
                    InactiveBytes: inactive * pageSize,
                    WiredBytes: wired * pageSize,
                    CompressedBytes: compressed * pageSize,
                    FreeBytes: free * pageSize);

                OmegaLog.Write($"[MacProcesses] MemoryAsync fin: total={SvcUtil.Bytes(total)}, activa={SvcUtil.Bytes(status.ActiveBytes)}, libre={SvcUtil.Bytes(status.FreeBytes)}");
                return status;
            }
            catch (Exception ex)
            {
                OmegaLog.Exception("MacProcesses.MemoryAsync", ex);
                return null;
            }
        });
    }

    /// <summary>Kill por PID (con confirmacion en la capa UI, no aqui).</summary>
    public static async Task<OpResult> KillAsync(int pid, bool force, CancellationToken ct = default)
    {
        OmegaLog.Write($"[MacProcesses] KillAsync inicio (pid={pid}, force={force})");
        try
        {
            if (pid <= 1)
            {
                string invalid = SvcUtil.L3("PID no valido.", "Invalid PID.", "PID inválido.");
                return new OpResult(false, invalid);
            }

            string command = force ? $"kill -9 {pid}" : $"kill -15 {pid}";
            var r = await MacShell.RunAsync(command, null, ct, 15_000).ConfigureAwait(false);
            if (r.Success)
            {
                OmegaLog.Write($"[MacProcesses] KillAsync fin: pid {pid} terminado");
                return new OpResult(true, MacLoc.L("Run_Ok"), $"pid {pid}");
            }
            OmegaLog.Write($"[MacProcesses] KillAsync fin: fallo ({r.ExitCode}) {r.Output.Trim()}");
            return new OpResult(false, string.Format(MacLoc.L("Run_Fail"), r.ExitCode), r.Output.Trim());
        }
        catch (Exception ex)
        {
            OmegaLog.Exception("MacProcesses.KillAsync", ex);
            return new OpResult(false, ex.Message);
        }
    }

    // ------------------------------------------------------------- parsing

    private static double ParseDouble(string value) =>
        double.TryParse(value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double d) ? d : 0;

    private static long Pages(string vmStat, string label)
    {
        var m = Regex.Match(vmStat, Regex.Escape(label) + @":\s*(\d+)");
        return m.Success && long.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out long v)
            ? v
            : 0;
    }
}
