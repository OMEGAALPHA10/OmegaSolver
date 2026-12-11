using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace OmegaSolver.Beta;

/// <summary>
/// Beta Gate OFFLINE de la beta privada macOS:
///  - Clave contra 5 hashes SHA-256 hardcodeados (las claves nunca viajan en el binario).
///  - Expiracion automatica a 30 dias desde la compilacion (2026-12-02 -> 2027-01-01).
///  - La sesion valida queda registrada en beta_session.json.
/// </summary>
public static class BetaGate
{
    public const string Version = "v5.1.0-beta-macos";
    public const string Badge = "OMEGASOLVER v5.1.0-BETA [PRIVATE MACOS BUILD]";

    /// <summary>Fecha de compilacion de la beta. La expiracion es build + 30 dias.</summary>
    public static readonly DateTime BuildDate = new(2026, 12, 2, 0, 0, 0, DateTimeKind.Utc);
    public static DateTime ExpiryUtc => BuildDate.AddDays(30);

    private static readonly string[] ValidHashes =
    {
        "4769AFFDE9E1F6AF74D672A340ADC2CA48F186A89032F43659638A557AC68741",
        "F519EB93083D5D9890E6398C580BC9300A1268930A77B32FCC1A383B21D3E49A",
        "848FD99E2704E4D4B4B5D9207EA49C42F30A928C2E70A9061C3198ACE1E6EEA3",
        "B098796CAE82418A28A436E3E0E1B6E580C95F093838F7555DB9063D5D86465B",
        "5441AAB7A9E3CA582DB36A1250A7296EBFACA7702DC3104E442BEE6693B0E4DC"
    };

    public sealed record Session(string KeyHash, string FirstRunUtc, string ExpiresUtc);

    public static string HashKey(string key)
    {
        var bytes = Encoding.UTF8.GetBytes("OmegaSolver|BetaMac|v5.1.0|" + key.Trim().ToUpperInvariant());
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
            Core.MacPaths.EnsureDirs();
            var session = new Session(
                keyHash,
                DateTime.UtcNow.ToString("o"),
                ExpiryUtc.ToString("o"));
            File.WriteAllText(Core.MacPaths.BetaSessionPath,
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
            if (!File.Exists(Core.MacPaths.BetaSessionPath)) return false;
            var session = JsonSerializer.Deserialize<Session>(File.ReadAllText(Core.MacPaths.BetaSessionPath));
            return session is not null
                && ValidHashes.Any(h => string.Equals(h, session.KeyHash, StringComparison.OrdinalIgnoreCase));
        }
        catch { return false; }
    }

    /// <summary>Cierra la sesion (borra beta_session.json): util si una clave circula.</summary>
    public static void RevokeSession()
    {
        try { if (File.Exists(Core.MacPaths.BetaSessionPath)) File.Delete(Core.MacPaths.BetaSessionPath); }
        catch { }
    }
}
