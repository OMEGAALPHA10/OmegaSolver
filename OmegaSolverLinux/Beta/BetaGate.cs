using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace OmegaSolver.Beta;

/// <summary>
/// Beta Gate OFFLINE de la beta privada Linux:
///  - Clave contra 5 hashes SHA-256 hardcodeados (las claves nunca viajan en el binario).
///  - Expiracion automatica a 30 dias desde la compilacion (2026-12-07 -> 2027-01-06).
///  - La sesion valida queda registrada en beta_session.json.
/// Cadena de hash: "OmegaSolver|BetaLinux|v5.1.0|CLAVE" (distinta de la beta Mac:
/// las claves de macOS NO validan aqui).
/// </summary>
public static class BetaGate
{
    public const string Version = "v5.1.0-beta-linux";
    public const string Badge = "OMEGASOLVER v5.1.0-BETA [PRIVATE LINUX BUILD]";

    /// <summary>Fecha de compilacion de la beta. La expiracion es build + 30 dias.</summary>
    public static readonly DateTime BuildDate = new(2026, 12, 7, 0, 0, 0, DateTimeKind.Utc);
    public static DateTime ExpiryUtc => BuildDate.AddDays(30);

    private static readonly string[] ValidHashes =
    {
        "179FEFA819DA6EED999D8ECD1A162C816E17AF515CF1C82CA741BFCD0AEFFB53",
        "5CD36AF0B602737D900F5F4F8929BC0F278A0433CF1CF79FC8104CD8F300E423",
        "5DB9EE34B9A1798F1BFE2BF9E2DCAA6C4E24411C2E8620C09B2B2B12AE69FC84",
        "745B1CDF5109FEEFE3E1A774A92EE7BED4D2FAA4AFD8C09264233063ED959536",
        "0F4768D3D8D9248B918FC6FB2D18C6288D4A8176FF0C9EB67E6FF0D9700AF328"
    };

    public sealed record Session(string KeyHash, string FirstRunUtc, string ExpiresUtc);

    public static string HashKey(string key)
    {
        var bytes = Encoding.UTF8.GetBytes("OmegaSolver|BetaLinux|v5.1.0|" + key.Trim().ToUpperInvariant());
        return Convert.ToHexString(SHA256.HashData(bytes));
    }

    public static bool IsExpired() => DateTime.UtcNow >= ExpiryUtc;

    public static int DaysLeft() => Math.Max(0, (int)Math.Ceiling((ExpiryUtc - DateTime.UtcNow).TotalDays));

    /// <summary>Valida la clave (independiente de mayusculas/espacios). Devuelve el hash si es valida.</summary>
    public static string? Validate(string key)
    {
        if (string.IsNullOrWhiteSpace(key)) return null;
        string hash = HashKey(key);
        foreach (var valid in ValidHashes)
        {
            if (string.Equals(valid, hash, StringComparison.OrdinalIgnoreCase)) return hash;
        }
        return null;
    }

    public static void SaveSession(string keyHash)
    {
        try
        {
            Core.LinuxPaths.EnsureDirs();
            var session = new Session(
                keyHash,
                DateTime.UtcNow.ToString("o"),
                ExpiryUtc.ToString("o"));
            File.WriteAllText(Core.LinuxPaths.BetaSessionPath,
                JsonSerializer.Serialize(session, new JsonSerializerOptions { WriteIndented = true }),
                new UTF8Encoding(false));
        }
        catch { }
    }

    /// <summary>True si ya hay sesion valida previa (no vuelve a pedir la clave).</summary>
    public static bool HasValidSession()
    {
        try
        {
            if (!File.Exists(Core.LinuxPaths.BetaSessionPath)) return false;
            var session = JsonSerializer.Deserialize<Session>(File.ReadAllText(Core.LinuxPaths.BetaSessionPath));
            return session is not null
                && ValidHashes.Any(h => string.Equals(h, session.KeyHash, StringComparison.OrdinalIgnoreCase));
        }
        catch { return false; }
    }

    /// <summary>Cierra la sesion (borra beta_session.json): util si una clave circula.</summary>
    public static void RevokeSession()
    {
        try { if (File.Exists(Core.LinuxPaths.BetaSessionPath)) File.Delete(Core.LinuxPaths.BetaSessionPath); }
        catch { }
    }
}
