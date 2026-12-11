using OmegaSolver.Core;

namespace OmegaSolver.Services;

/// <summary>
/// Barrera anti-escrituras destructivas en SSD: macOS nunca desfragmenta y los
/// SSD de Apple (Apple Fabric) no toleran herramientas de disco heredadas.
/// Cualquier funcion de la beta que quiera escribir de forma agresiva debe
/// consultar IsSsdAsync ANTES (port de StorageProbe.TrimEnabled de la V5).
/// </summary>
public static class MacSsd
{
    private static bool _loggedOnce;

    /// <summary>diskutil info / -> "Solid State: Yes" (SSD/Apple Fabric). Protege contra escrituras destructivas.</summary>
    public static Task<bool> IsSsdAsync(CancellationToken ct = default)
    {
        return Task.Run(() =>
        {
            OmegaLog.Write("[MacSsd] IsSsdAsync inicio");
            try
            {
                string output = MacShell.RunSync("diskutil info /", 20_000).Output;
                bool isSsd =
                    output.Contains("Solid State: Yes", StringComparison.OrdinalIgnoreCase) ||
                    output.Contains("Apple Fabric", StringComparison.OrdinalIgnoreCase);

                if (isSsd && !_loggedOnce)
                {
                    _loggedOnce = true;
                    OmegaLog.Write(MacLoc.L("Beta_Ssd_Protected"));
                }

                OmegaLog.Write($"[MacSsd] IsSsdAsync fin: isSsd={isSsd}");
                return isSsd;
            }
            catch (Exception ex)
            {
                OmegaLog.Exception("MacSsd.IsSsdAsync", ex);
                return false;
            }
        }, ct);
    }
}
