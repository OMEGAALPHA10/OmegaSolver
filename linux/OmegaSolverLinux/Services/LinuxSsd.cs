using OmegaSolver.Core;

namespace OmegaSolver.Services;

/// <summary>
/// Barrera anti-escrituras destructivas en SSD: port de StorageProbe de la V5 y
/// de MacSsd de la beta macOS. En Linux se lee `lsblk -d -o NAME,ROTA` y
/// /sys/block/*/queue/rotational: ROTA=1 es disco magnetico, ROTA=0 es SSD/NVMe.
/// Cualquier funcion de la beta que quiera escribir de forma agresiva debe
/// consultar IsSsdAsync ANTES. Linux tampoco necesita desfragmentacion (ext4/xfs/btrfs).
/// </summary>
public static class LinuxSsd
{
    private static bool _loggedOnce;

    /// <summary>lsblk ROTA del disco que contiene / (o de cualquiera: si hay un SSD, protege).</summary>
    public static Task<bool> IsSsdAsync(CancellationToken ct = default)
    {
        return Task.Run(() =>
        {
            OmegaLog.Write("[LinuxSsd] IsSsdAsync inicio");
            try
            {
                // 1) Via lsblk (universal en util-linux).
                bool isSsd = false;
                var r = LinuxShell.RunSync("lsblk -d -n -o NAME,ROTA 2>/dev/null", 15_000);
                foreach (string line in r.Output.Split('\n'))
                {
                    var parts = line.Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length >= 2 && parts[1] == "0") { isSsd = true; break; }
                }

                // 2) Complemento: /sys/block/*/queue/rotational (funciona sin lsblk).
                if (!isSsd)
                {
                    var sys = LinuxShell.RunSync("grep -l '^0$' /sys/block/*/queue/rotational 2>/dev/null | head -n 1", 10_000);
                    isSsd = sys.Success && !string.IsNullOrWhiteSpace(sys.Output);
                }

                if (isSsd && !_loggedOnce)
                {
                    _loggedOnce = true;
                    OmegaLog.Write(LinuxLoc.L("Beta_Ssd_Protected"));
                }

                OmegaLog.Write($"[LinuxSsd] IsSsdAsync fin: isSsd={isSsd}");
                return isSsd;
            }
            catch (Exception ex)
            {
                OmegaLog.Exception("LinuxSsd.IsSsdAsync", ex);
                return false;
            }
        }, ct);
    }

    /// <summary>Resumen de discos (nombre, tamano, ROTA, tipo) para reportes.</summary>
    public static Task<string> DisksReportAsync(CancellationToken ct = default)
    {
        return Task.Run(() =>
        {
            try
            {
                var r = LinuxShell.RunSync("lsblk -d -n -o NAME,SIZE,ROTA,TYPE 2>/dev/null", 15_000);
                return r.Success ? r.Output.Trim() : "?";
            }
            catch (Exception ex)
            {
                OmegaLog.Exception("LinuxSsd.DisksReportAsync", ex);
                return "?";
            }
        }, ct);
    }
}
