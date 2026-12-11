using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Omega.Extensions.Host;

/// <summary>
/// Verificacion RSA-SHA256 de extension.json contra la clave publica embebida
/// (OmegaSolver.cer, la misma que firma .exe e instalador). Sin firma valida
/// la extension NO carga — sin excepciones (PLAN-HQ §5).
/// </summary>
public static class ManifestSignature
{
    private const string CertResource = "Omega.Extensions.Host.Resources.OmegaSolver.cer";

    /// <summary>Carga la clave publica embebida (cer DER).</summary>
    public static RSA GetEmbeddedPublicKey()
    {
        var assembly = typeof(ManifestSignature).Assembly;
        using var stream = assembly.GetManifestResourceStream(CertResource)
            ?? throw new InvalidOperationException("No se encontro la clave publica embebida " + CertResource);
        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        var cert = new X509Certificate2(ms.ToArray());
        var rsa = cert.GetRSAPublicKey() ?? throw new InvalidOperationException("El certificado embebido no contiene clave RSA");
        return rsa;
    }

    /// <summary>
    /// Verifica signature.sig (base64 de la firma PKCS#1 SHA-256) contra extension.json.
    /// </summary>
    public static (bool Valid, string? Error) Verify(string extensionJsonPath, string signaturePath)
    {
        try
        {
            if (!File.Exists(extensionJsonPath)) return (false, "falta extension.json");
            if (!File.Exists(signaturePath)) return (false, "falta signature.sig");

            var data = File.ReadAllBytes(extensionJsonPath);
            var sig = Convert.FromBase64String(File.ReadAllText(signaturePath).Trim());

            using var rsa = GetEmbeddedPublicKey();
            bool ok = rsa.VerifyData(data, sig, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            return ok ? (true, null) : (false, "firma RSA invalida: extension.json fue alterado o firmado por otra clave");
        }
        catch (Exception ex)
        {
            return (false, "error verificando firma: " + ex.Message);
        }
    }

    /// <summary>Firma bytes con un PFX (para scripts/pack: validacion local del pipeline).</summary>
    public static byte[] SignData(byte[] data, string pfxPath, string password)
    {
        var cert = new X509Certificate2(pfxPath, password, X509KeyStorageFlags.EphemeralKeySet);
        using var rsa = cert.GetRSAPrivateKey() ?? throw new InvalidOperationException("El PFX no tiene clave privada RSA");
        return rsa.SignData(data, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
    }
}
