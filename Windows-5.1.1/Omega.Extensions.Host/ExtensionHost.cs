using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.Loader;
using Omega.Extensions.API;

namespace Omega.Extensions.Host;

/// <summary>
/// Estado de una extension cargada por el HQ.
/// </summary>
public sealed class LoadedExtension
{
    public required ExtensionManifest Manifest { get; init; }
    public required IOmegaExtension Instance { get; init; }
    public required string Folder { get; init; }
    public required string SandboxDir { get; init; }
    public AssemblyLoadContext? Alc { get; init; }
    public bool Suspended { get; set; }
    public int CrashCount { get; set; }
}

/// <summary>
/// El motor del HQ: descubre, verifica (firma RSA + permisos de lista cerrada),
/// carga en ALC coleccionable y supervisa. Fallo = extension fuera, nunca el HQ.
/// Criterio de aceptacion de la Fase 1: con firma alterada o hash distinto NO carga,
/// y el log lo registra; suspender restaura el estado del core sin residuos.
/// </summary>
public sealed class ExtensionHost : IDisposable
{
    private readonly List<LoadedExtension> _loaded = new();
    private readonly object _gate = new();

    /// <summary>Carpeta raiz de extensiones instaladas (cada una en su subcarpeta).</summary>
    public string ExtensionsDir { get; }

    /// <summary>Raiz de datos por extension (sandbox).</summary>
    public string DataDir { get; }

    public ExtensionHost(string extensionsDir, string dataDir)
    {
        ExtensionsDir = extensionsDir;
        DataDir = dataDir;
        Directory.CreateDirectory(extensionsDir);
        Directory.CreateDirectory(dataDir);
    }

    /// <summary>Descubre y carga todas las extensiones instaladas. Devuelve (cargadas, errores).</summary>
    public (IReadOnlyList<LoadedExtension> Loaded, IReadOnlyList<string> Errors) LoadAll()
    {
        var errors = new List<string>();
        lock (_gate)
        {
            foreach (var dir in Directory.EnumerateDirectories(ExtensionsDir))
            {
                var name = Path.GetFileName(dir);
                if (name.StartsWith(".")) continue;
                try
                {
                    Load(dir); // Load ya registra en _loaded; no duplicar
                }
                catch (Exception ex)
                {
                    errors.Add($"{name}: {ex.Message}");
                }
            }
            return (_loaded.ToArray(), errors);
        }
    }

    /// <summary>
    /// Carga una extension desde su carpeta (o desde un .omegaext, que se extrae primero).
    /// Lanza con un mensaje claro si la firma, el manifiesto o la inicializacion fallan.
    /// </summary>
    public LoadedExtension? Load(string folderOrPkg)
    {
        var folder = folderOrPkg;
        if (File.Exists(folderOrPkg) && folderOrPkg.EndsWith(".omegaext", StringComparison.OrdinalIgnoreCase))
            folder = ExtractPackage(folderOrPkg);

        var manifestPath = Path.Combine(folder, "extension.json");
        var sigPath = Path.Combine(folder, "signature.sig");

        // 1. Firma obligatoria.
        var (sigOk, sigError) = ManifestSignature.Verify(manifestPath, sigPath);
        if (!sigOk)
            throw new InvalidOperationException($"[{Path.GetFileName(folder)}] RECHAZADA: {sigError}");

        // 2. Manifiesto valido (permisos de lista cerrada, campos esenciales).
        var (manifest, manifestError) = ExtensionManifest.Load(File.ReadAllText(manifestPath));
        if (manifest is null)
            throw new InvalidOperationException($"[{Path.GetFileName(folder)}] RECHAZADA: {manifestError}");

        // 3. Plataforma soportada.
        if (manifest.Platforms.Count > 0 && !manifest.Platforms.Contains("windows-x64"))
            throw new InvalidOperationException($"[{manifest.Id}] RECHAZADA: plataforma no soportada por este HQ");

        // 3b. Hash del catalogo declarado (frontera anti-inyeccion: OMEGAUTILITY §7.4).
        if (manifest.CatalogFile.Length > 0)
        {
            var catPath = Path.Combine(folder, manifest.CatalogFile.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(catPath))
                throw new InvalidOperationException($"[{manifest.Id}] RECHAZADA: no existe el catalogo {manifest.CatalogFile}");
            using var sha = System.Security.Cryptography.SHA256.Create();
            var hash = Convert.ToHexString(sha.ComputeHash(File.ReadAllBytes(catPath)));
            if (!string.Equals(hash, manifest.CatalogSha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException(
                    $"[{manifest.Id}] RECHAZADA: el catalogo no coincide con el SHA-256 firmado (fue alterado o es otra version)");
        }

        // 4. Sandbox de datos aislado.
        var sandboxDir = Path.Combine(DataDir, manifest.Id.Replace('.', '_'));
        Directory.CreateDirectory(sandboxDir);

        // 5. Carga: si el entrypoint es un DLL -> ALC coleccionable con instancia;
        //    si es solo-datos (ej. README), la extension existe por su manifiesto + catalogo.
        LoadedExtension loaded;
        if (manifest.Entrypoint.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
        {
            loaded = LoadWithAlc(manifest, folder, sandboxDir);
        }
        else
        {
            loaded = new LoadedExtension
            {
                Manifest = manifest,
                Instance = new DataOnlyExtension(),
                Folder = folder,
                SandboxDir = sandboxDir,
                Alc = null
            };
            HostBridge.LogLine($"[HQ] Extension (solo datos) cargada: {manifest.Id} v{manifest.Version}");
        }
        lock (_gate) _loaded.Add(loaded);
        return loaded;
    }

    private LoadedExtension LoadWithAlc(ExtensionManifest manifest, string folder, string sandboxDir)
    {
        var alc = new AssemblyLoadContext("omega.ext." + manifest.Id, isCollectible: true);
        try
        {
            var dllPath = Path.Combine(folder, manifest.Entrypoint.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(dllPath))
                throw new InvalidOperationException($"[{manifest.Id}] RECHAZADA: no existe {manifest.Entrypoint}");

            using var fs = File.OpenRead(dllPath);
            var assembly = alc.LoadFromStream(fs);

            var type = assembly.GetType("Omega.Extensions.OmegaScript.OmegaScriptExtension")
                       ?? FindExtensionType(assembly)
                       ?? throw new InvalidOperationException($"[{manifest.Id}] RECHAZADA: el DLL no implementa IOmegaExtension");

            if (Activator.CreateInstance(type) is not IOmegaExtension instance)
                throw new InvalidOperationException($"[{manifest.Id}] RECHAZADA: {type.Name} no es IOmegaExtension");

            var context = new HostContext(manifest, sandboxDir, folder);
            context.Attach(Path.Combine(folder, "locale"));
            instance.OnInitialize(context);

            HostBridge.LogLine($"[HQ] Extension cargada: {manifest.Id} v{manifest.Version} " +
                               $"(permisos: {string.Join(", ", manifest.Permissions)})");

            return new LoadedExtension
            {
                Manifest = manifest,
                Instance = instance,
                Folder = folder,
                SandboxDir = sandboxDir,
                Alc = alc
            };
        }
        catch
        {
            // Fail-safe: descargar el ALC para no dejar residuos.
            try { alc.Unload(); } catch { }
            throw;
        }
    }

    /// <summary>Suspende una extension (kill switch manual). Desactiva su instancia y descarga el ALC.</summary>
    public void Suspend(LoadedExtension extension)
    {
        try { extension.Instance.OnShutdown(); }
        catch (Exception ex) { HostBridge.LogLine("[HQ][WARN] OnShutdown fallo al suspender: " + ex.Message); }
        try { extension.Alc?.Unload(); } catch { }
        extension.Suspended = true;
        lock (_gate) _loaded.Remove(extension);
        HostBridge.LogLine($"[HQ] Extension suspendida: {extension.Manifest.Id}");
    }

    /// <summary>Kill switch automatico: 3 crashes en una sesion = suspendida (PLAN-HQ §6.2.4).</summary>
    public void ReportCrash(LoadedExtension extension)
    {
        extension.CrashCount++;
        if (extension.CrashCount >= 3)
        {
            Suspend(extension);
            HostBridge.LogLine($"[HQ] KILL SWITCH: {extension.Manifest.Id} crasheo 3 veces y fue suspendida");
        }
    }

    public IReadOnlyList<LoadedExtension> Loaded
    {
        get { lock (_gate) return _loaded.ToArray(); }
    }

    /// <summary>Extrae un .omegaext (zip) a una carpeta temporal y devuelve su ruta.</summary>
    private string ExtractPackage(string pkgPath)
    {
        var dest = Path.Combine(Path.GetTempPath(), "omega_ext_" + Guid.NewGuid().ToString("N")[..12]);
        ZipFile.ExtractToDirectory(pkgPath, dest, overwriteFiles: true);
        return dest;
    }

    private static Type? FindExtensionType(Assembly assembly)
    {
        foreach (var t in assembly.GetExportedTypes())
        {
            if (typeof(IOmegaExtension).IsAssignableFrom(t) && !t.IsAbstract)
                return t;
        }
        return null;
    }

    public void Dispose()
    {
        lock (_gate)
        {
            foreach (var ext in _loaded)
            {
                try { ext.Instance.OnShutdown(); } catch { }
                try { ext.Alc?.Unload(); } catch { }
            }
            _loaded.Clear();
        }
    }
}
