using OmegaSolver.Core;

namespace OmegaSolver.Services;

/// <summary>Tipos compartidos de los servicios macOS. Espejo de los modelos de la V5.</summary>
public sealed record OpResult(bool Ok, string Message, string Detail = "");

public sealed record CleanItem(string Label, int Files, long Bytes);

public sealed record CleanupPreviewItem(string Label, string Path, int Files, long Bytes);

public sealed record ProcessInfo(int Pid, int Ppid, double Cpu, double MemPct, long RssBytes, string State, string Command);

public sealed record MemoryStatus(long TotalBytes, long ActiveBytes, long InactiveBytes, long WiredBytes,
    long CompressedBytes, long FreeBytes);

public sealed record BrewPackage(string Name, string Version, bool IsCask, string? InstalledVersion);

public sealed record SystemHealthInfo(string MacOsVersion, string Model, string Chip, long TotalRamBytes,
    bool SmartVerified, string SmartSummary, int LocalSnapshots, string VolumeName, string FsType);

public sealed record BackupEntry(string Id, DateTime CreatedAt, string Kind, string Description, string Folder);

/// <summary>
/// CONTRATO DE SERVICIOS macOS (v5.1.0-beta-macos).
/// Este archivo contiene SOLO los tipos compartidos y las reglas del puerto
/// Windows -> macOS. La implementacion real de cada clase vive en su propio
/// archivo dentro de esta misma carpeta (Services/):
///   MacCleanup.cs, MacDiagnostics.cs, MacProcesses.cs, MacBackups.cs,
///   MacPolicy.cs, MacSsd.cs, MacEnergy.cs, MacShare.cs, MacStore.cs
///   y FtpLiteServer.cs (servidor FTP usado por MacShare).
/// Reglas del puerto:
///  - Nunca referenciar Avalonia/WPF: solo Core (MacShell, MacPaths, OmegaLog, Loc, MacLoc).
///  - Toda elevacion va SOLO donde hace falta, con MacShell.RunElevatedAsync (osascript admin).
///  - Todo cambio reversible debe pasar por MacBackups.SaveAsync ANTES de aplicarse.
///  - Reportes y mensajes al usuario SIEMPRE via Loc.Get / MacLoc.L (trilingue).
///  - Todo comando con rutas usa MacShell.Quote; nada de Console.WriteLine.
///  - Cada metodo registra inicio/fin en OmegaLog y devuelve OpResult con mensaje
///    trilingue (o ex.Message) ante errores, via OmegaLog.Exception(contexto, ex).
/// </summary>
