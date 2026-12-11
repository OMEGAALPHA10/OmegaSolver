using OmegaSolver.Core;

namespace OmegaSolver.Services;

/// <summary>Tipos compartidos de los servicios Linux. Espejo de los modelos de la V5.</summary>
public sealed record OpResult(bool Ok, string Message, string Detail = "");

public sealed record CleanItem(string Label, int Files, long Bytes);

public sealed record CleanupPreviewItem(string Label, string Path, int Files, long Bytes);

public sealed record ProcessInfo(int Pid, int Ppid, double Cpu, double MemPct, long RssBytes, string State, string Command);

/// <summary>
/// Estado de memoria Linux (mapeo sobre /proc/meminfo):
///   TotalBytes=MemTotal, ActiveBytes=EnUso (total-disponible),
///   InactiveBytes=Cacheada (Cached+SReclaimable), WiredBytes=Buffers,
///   CompressedBytes=SwapUsada, FreeBytes=MemAvailable.
/// </summary>
public sealed record MemoryStatus(long TotalBytes, long ActiveBytes, long InactiveBytes, long WiredBytes,
    long CompressedBytes, long FreeBytes);

/// <summary>Paquete del gestor de la distro (apt/dnf/pacman/zypper) o flatpak/snap.</summary>
public sealed record PkgPackage(string Name, string Version, bool IsFlatpak, string? InstalledVersion);

public sealed record SystemHealthInfo(string OsVersion, string Kernel, string HostModel, string CpuModel,
    long TotalRamBytes, bool SmartVerified, string SmartSummary, int LocalSnapshots, string VolumeName, string FsType);

public sealed record BackupEntry(string Id, DateTime CreatedAt, string Kind, string Description, string Folder);

/// <summary>
/// CONTRATO DE SERVICIOS Linux (v5.1.0-beta-linux).
/// Este archivo contiene SOLO los tipos compartidos y las reglas del puerto
/// Windows/macOS -> Linux. La implementacion real de cada clase vive en su propio
/// archivo dentro de esta misma carpeta (Services/):
///   LinuxCleanup.cs, LinuxDiagnostics.cs, LinuxProcesses.cs, LinuxBackups.cs,
///   LinuxPolicy.cs, LinuxSsd.cs, LinuxEnergy.cs, LinuxShare.cs, LinuxStore.cs
///   y FtpLiteServer.cs (servidor FTP usado por LinuxShare).
/// Reglas del puerto:
///  - Nunca referenciar Avalonia/WPF: solo Core (LinuxShell, LinuxPaths, OmegaLog, Loc, LinuxLoc).
///  - Toda elevacion va SOLO donde hace falta, con LinuxShell.RunElevatedAsync (pkexec/sudo).
///  - Nunca se ejecuta la app entera como root: elevacion comando por comando.
///  - Todo cambio reversible debe pasar por LinuxBackups.SaveAsync ANTES de aplicarse.
///  - Reportes y mensajes al usuario SIEMPRE via Loc.Get / LinuxLoc.L (trilingue).
///  - Todo comando con rutas usa LinuxShell.Quote; nada de Console.WriteLine.
///  - Compatibilidad "todas las distros": cada comando se comprueba con
///    LinuxShell.CommandExists antes de usarse y cada servicio degrada con un
///    mensaje claro si la herramienta no existe (systemd/OpenRC/musl incluidos).
///  - Cada metodo registra inicio/fin en OmegaLog y devuelve OpResult con mensaje
///    trilingue (o ex.Message) ante errores, via OmegaLog.Exception(contexto, ex).
/// </summary>
