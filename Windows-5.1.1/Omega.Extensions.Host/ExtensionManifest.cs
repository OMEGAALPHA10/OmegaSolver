using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Omega.Extensions.API;

namespace Omega.Extensions.Host;

/// <summary>
/// extension.json (PLAN-HQ §2.1). Validacion estricta: permiso desconocido o campo
/// esencial vacio = manifiesto rechazado. Nada de "cargar de todos modos".
/// </summary>
public sealed class ExtensionManifest
{
    public int ApiVersion { get; init; }
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Version { get; init; } = "";
    public string Author { get; init; } = "";
    public string MinHostVersion { get; init; } = "";
    public string Entrypoint { get; init; } = "";
    public string Type { get; init; } = "";
    public List<string> Permissions { get; init; } = new();
    public List<string> Platforms { get; init; } = new();
    public Dictionary<string, string> PermissionsExplain { get; init; } = new();
    /// <summary>Catalogo de datos declarado (archivo + sha256 esperado). Verificado al cargar.</summary>
    public string CatalogFile { get; init; } = "";
    public string CatalogSha256 { get; init; } = "";

    public static (ExtensionManifest? Manifest, string? Error) Load(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            if (!root.TryGetProperty("id", out var idEl) || idEl.GetString() is not { Length: > 0 } id)
                return (null, "manifiesto sin 'id'");
            if (!root.TryGetProperty("version", out var verEl) || verEl.GetString() is not { Length: > 0 } ver)
                return (null, "manifiesto sin 'version'");
            if (!root.TryGetProperty("entrypoint", out var epEl) || epEl.GetString() is not { Length: > 0 } ep)
                return (null, "manifiesto sin 'entrypoint'");
            if (!root.TryGetProperty("apiVersion", out var apiEl) || apiEl.GetInt32() != 1)
                return (null, "apiVersion distinta de 1 (este HQ solo entiende v1)");

            var perms = new List<string>();
            if (root.TryGetProperty("permissions", out var permsEl) && permsEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var p in permsEl.EnumerateArray())
                {
                    var perm = p.GetString();
                    if (string.IsNullOrWhiteSpace(perm))
                        return (null, "permiso vacio en el manifiesto");
                    if (!Omega.Extensions.API.Permissions.IsKnown(perm))
                        return (null, $"permiso desconocido '{perm}' (lista cerrada v1) = paquete rechazado");
                    if (!perms.Contains(perm))
                        perms.Add(perm);
                }
            }

            var explain = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (root.TryGetProperty("permissionsExplain", out var exEl) && exEl.ValueKind == JsonValueKind.Object)
                foreach (var kv in exEl.EnumerateObject())
                    explain[kv.Name] = kv.Value.GetString() ?? "";

            var platforms = new List<string>();
            if (root.TryGetProperty("platforms", out var plEl) && plEl.ValueKind == JsonValueKind.Array)
                foreach (var p in plEl.EnumerateArray())
                    platforms.Add(p.GetString() ?? "");

            string name = root.TryGetProperty("name", out var nEl) ? (nEl.GetString() ?? id) : id;
            string author = root.TryGetProperty("author", out var aEl) ? (aEl.GetString() ?? "") : "";
            string minHost = root.TryGetProperty("minHostVersion", out var mEl) ? (mEl.GetString() ?? "0.0.0") : "0.0.0";
            string type = root.TryGetProperty("type", out var tEl) ? (tEl.GetString() ?? "extension") : "extension";

            string catalogFile = "", catalogSha = "";
            if (root.TryGetProperty("catalogo", out var catEl) && catEl.ValueKind == JsonValueKind.Object)
            {
                catalogFile = catEl.TryGetProperty("archivo", out var cfEl) ? (cfEl.GetString() ?? "") : "";
                catalogSha = catEl.TryGetProperty("sha256", out var csEl) ? (csEl.GetString() ?? "") : "";
            }

            return (new ExtensionManifest
            {
                ApiVersion = 1,
                Id = id,
                Name = name,
                Version = ver,
                Author = author,
                MinHostVersion = minHost,
                Entrypoint = ep,
                Type = type,
                Permissions = perms,
                Platforms = platforms,
                PermissionsExplain = explain,
                CatalogFile = catalogFile,
                CatalogSha256 = catalogSha
            }, null);
        }
        catch (Exception ex)
        {
            return (null, "extension.json no es JSON valido: " + ex.Message);
        }
    }
}
