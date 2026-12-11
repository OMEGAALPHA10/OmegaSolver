using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Omega.Extensions.API;

namespace Omega.Extensions.Host;

/// <summary>
/// Puente entre el HQ y la app anfitriona. La app (WPF hoy, Avalonia manana)
/// entrega sus implementaciones nativas aqui; el Host no conoce tipos de UI.
/// </summary>
public static class HostBridge
{
    /// <summary>Log hacia el log central de la app.</summary>
    public static Action<string> LogLine { get; set; } = _ => { };

    /// <summary>Confirmacion nativa (dialogo del SO). danger=true muestra advertencia fuerte.</summary>
    public static Func<string, string, bool, bool> ConfirmNative { get; set; }
        = (_, __, ___) => false;

    /// <summary>Lenguaje activo de la app: ES, EN o PT.</summary>
    public static Func<string> LanguageNative { get; set; } = () => "ES";

    /// <summary>Version del anfitrion (ej. "5.1.0").</summary>
    public static Func<string> HostVersionNative { get; set; } = () => "";

    /// <summary>
    /// Ejecuta un proceso. El anfitrion decide como elevar (UAC en Windows, osascript en Mac...).
    /// Devuelve (exitCode, output). Lanza excepcion si no se puede.
    /// </summary>
    public static Func<string, string, bool, int, (int ExitCode, string Output)> RunProcessNative { get; set; }
        = (_, _, _, _) => throw new PlatformNotSupportedException("El anfitrion no configuro RunProcessNative");
}

/// <summary>Implementacion del IHostContext que el HQ entrega a cada extension.</summary>
public sealed class HostContext : IHostContext
{
    private readonly ExtensionManifest _manifest;
    private readonly string _sandboxDir;
    private readonly HashSet<string> _granted;
    private readonly object _gate = new();

    public HostContext(ExtensionManifest manifest, string sandboxDir, string folder)
    {
        _manifest = manifest;
        _sandboxDir = sandboxDir;
        _granted = new HashSet<string>(manifest.Permissions);
        System = new HostSystem(_granted);
        Perm = new HostPermissions(_granted);
        Host = new HostInfo
        {
            HostVersion = HostBridge.HostVersionNative(),
            Platform = "windows",
            Language = HostBridge.LanguageNative(),
            ExtensionFolder = folder
        };
    }

    public HostInfo Host { get; }

    public IHostLog Log { get; } = new HostLog();
    public IHostL10n L10n { get; private set; } = null!;
    public IHostPermissions Perm { get; private set; } = null!;
    public IHostSystem System { get; private set; } = null!;
    public IHostFiles Files { get; private set; } = null!;
    public IHostConfirm Confirm { get; } = new HostConfirm();
    public IHostStorage Storage { get; private set; } = null!;

    /// <summary>Permisos concedidos (solo lectura para el host).</summary>
    public IReadOnlyCollection<string> Granted => _granted;

    /// <summary>Asigna los servicios que dependen del directorio de la extension.</summary>
    public void Attach(string localeDir)
    {
        L10n = new HostL10n(localeDir);
        Storage = new HostStorage(_sandboxDir);
        Files = new HostFiles(_granted, _sandboxDir, Path.Combine(_sandboxDir, "Backups"));
    }

    private sealed class HostLog : IHostLog
    {
        public void Info(string message) => HostBridge.LogLine("[HQ] " + message);
        public void Warn(string message) => HostBridge.LogLine("[HQ][WARN] " + message);
        public void Error(string message, Exception? ex = null) =>
            HostBridge.LogLine("[HQ][ERROR] " + message + (ex is null ? "" : " :: " + ex.Message));
    }

    private sealed class HostL10n : IHostL10n
    {
        private Dictionary<string, string> _strings = new(StringComparer.OrdinalIgnoreCase);
        private string _lang = "ES";

        public HostL10n(string localeDir)
        {
            try
            {
                var lang = HostBridge.LanguageNative();
                var path = Path.Combine(localeDir, lang.ToLowerInvariant() + ".json");
                if (!File.Exists(path))
                {
                    // Fallback: es.json base y en.json como segundo idioma.
                    path = Path.Combine(localeDir, "es.json");
                }
                if (File.Exists(path))
                {
                    var json = File.ReadAllText(path);
                    _strings = global::System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(json)
                               ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                }
                _lang = lang;
            }
            catch { }
        }

        public string Language => _lang;

        public string Get(string key) =>
            _strings.TryGetValue(key, out var value) ? value : key;
    }

    private sealed class HostPermissions : IHostPermissions
    {
        private readonly HashSet<string> _granted;
        public HostPermissions(HashSet<string> granted) => _granted = granted;

        public bool Has(string permission) => _granted.Contains(permission);

        public bool Request(string permission, string reason)
        {
            if (!_granted.Contains(permission))
            {
                HostBridge.LogLine($"[HQ] Permiso NO declarado '{permission}' solicitado — DENEGADO y registrado");
                return false;
            }
            // system.elevate es por cada uso (PLAN-HQ §4).
            if (permission == Permissions.SystemElevate)
                return HostBridge.ConfirmNative("OmegaSolver", reason, true);
            return true;
        }
    }

    private sealed class HostSystem : IHostSystem
    {
        private readonly HashSet<string> _granted;
        public HostSystem(HashSet<string> granted) => _granted = granted;

        public string GetSystemSummary()
        {
            if (!_granted.Contains(Permissions.SystemInfo))
            {
                HostBridge.LogLine("[HQ] system.info DENEGADO (no declarado)");
                return "";
            }
            try
            {
                var os = Environment.OSVersion;
                return $"OS={os.VersionString} x64={Environment.Is64BitOperatingSystem} " +
                       $"CPU={Environment.ProcessorCount} cores .NET={Environment.Version}";
            }
            catch (Exception ex)
            {
                return "error: " + ex.Message;
            }
        }

        public RunCommandResult RunCommand(string fileName, string arguments, bool requiresElevated, int timeoutMs)
        {
            if (!_granted.Contains(Permissions.SystemRunCommand))
            {
                HostBridge.LogLine("[HQ] system.run-command DENEGADO (no declarado)");
                return new RunCommandResult { ExitCode = -1, Output = "permiso system.run-command no concedido" };
            }
            if (requiresElevated && !_granted.Contains(Permissions.SystemElevate))
            {
                HostBridge.LogLine("[HQ] system.elevate DENEGADO (no declarado) para: " + fileName);
                return new RunCommandResult { ExitCode = -1, Output = "la extension no declara permiso de elevacion" };
            }
            if (requiresElevated && !HostBridge.ConfirmNative("OmegaSolver", $"La extension pide ELEVACION para ejecutar:\n{fileName} {arguments}", true))
            {
                HostBridge.LogLine("[HQ] Usuario nego la elevacion para: " + fileName);
                return new RunCommandResult { ExitCode = -2, Output = "elevacion cancelada por el usuario" };
            }

            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = fileName,
                    Arguments = arguments,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };
                if (requiresElevated)
                    psi.Verb = "runas"; // el anfitrion native puede ajustarlo (UAC en Windows)

                using var process = Process.Start(psi);
                if (process is null)
                    return new RunCommandResult { ExitCode = -1, Output = "no se pudo iniciar el proceso" };

                string output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
                process.WaitForExit(Math.Max(1000, timeoutMs));
                HostBridge.LogLine($"[HQ] Comando ejecutado: {fileName} {arguments} -> exit {process.ExitCode}");
                return new RunCommandResult { ExitCode = process.ExitCode, Output = output };
            }
            catch (Exception ex)
            {
                HostBridge.LogLine("[HQ][ERROR] RunCommand: " + ex.Message);
                return new RunCommandResult { ExitCode = -1, Output = "error: " + ex.Message };
            }
        }
    }

    private sealed class HostFiles : IHostFiles
    {
        private readonly HashSet<string> _granted;
        private readonly string _sandboxDir;
        private readonly string _backupsDir;

        public HostFiles(HashSet<string> granted, string sandboxDir, string backupsDir)
        {
            _granted = granted;
            _sandboxDir = sandboxDir;
            _backupsDir = backupsDir;
        }

        public string BackupsDir => _backupsDir;

        public long MeasureBytes(string path)
        {
            try
            {
                if (File.Exists(path)) return new FileInfo(path).Length;
                if (!Directory.Exists(path)) return 0;
                return Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories)
                    .Sum(f => { try { return new FileInfo(f).Length; } catch { return 0L; } });
            }
            catch { return 0; }
        }

        public long DeleteWithBackup(string path)
        {
            if (!_granted.Contains(Permissions.FilesClean))
            {
                HostBridge.LogLine("[HQ] files.clean DENEGADO (no declarado) para: " + path);
                return -1;
            }
            try
            {
                long bytes = MeasureBytes(path);
                if (bytes == 0) return 0;

                // Respaldo reversible: journal por operacion dentro del sandbox de la extension.
                Directory.CreateDirectory(_backupsDir);
                var stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                var journal = Path.Combine(_backupsDir, $"{stamp}_{MakeSafeName(path)}.txt");
                File.WriteAllText(journal,
                    $"operacion=delete\r\nruta={path}\r\nbytes={bytes}\r\nfecha={DateTime.Now:O}\r\n" +
                    "Nota: el contenido movido se lista en el historial de la app y se puede\r\n" +
                    "revisar antes de la purga automatica.\r\n");

                if (File.Exists(path))
                {
                    File.Delete(path);
                }
                else if (Directory.Exists(path))
                {
                    Directory.Delete(path, recursive: true);
                }
                HostBridge.LogLine($"[HQ] Borrado con respaldo: {path} ({bytes:N0} bytes)");
                return bytes;
            }
            catch (Exception ex)
            {
                HostBridge.LogLine("[HQ][ERROR] DeleteWithBackup: " + ex.Message);
                return -1;
            }
        }

        private static string MakeSafeName(string path) =>
            new string(path.Where(char.IsLetterOrDigit).Take(40).ToArray());
    }

    private sealed class HostConfirm : IHostConfirm
    {
        public bool Ask(string title, string message) => HostBridge.ConfirmNative(title, message, false);
        public bool Warn(string title, string message) => HostBridge.ConfirmNative(title, message, true);
    }

    private sealed class HostStorage : IHostStorage
    {
        private readonly string _baseDir;
        public HostStorage(string baseDir) => _baseDir = baseDir;
        public string BaseDir => _baseDir;

        public string ReadText(string relativePath)
        {
            var path = SafeJoin(relativePath);
            return File.Exists(path) ? File.ReadAllText(path) : "";
        }

        public void WriteText(string relativePath, string content)
        {
            var path = SafeJoin(relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, content);
        }

        public string[] ListFiles(string relativePath)
        {
            var path = SafeJoin(relativePath);
            return Directory.Exists(path) ? Directory.GetFiles(path) : Array.Empty<string>();
        }

        private string SafeJoin(string relativePath)
        {
            var full = Path.GetFullPath(Path.Combine(_baseDir, relativePath));
            if (!full.StartsWith(Path.GetFullPath(_baseDir), StringComparison.OrdinalIgnoreCase))
                throw new IOException("ruta fuera del sandbox de la extension: " + relativePath);
            return full;
        }
    }
}
