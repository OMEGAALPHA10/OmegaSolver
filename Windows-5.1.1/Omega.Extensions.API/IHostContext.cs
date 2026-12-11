using System;
using System.Collections.Generic;

namespace Omega.Extensions.API;

/// <summary>
/// Servicios que el HQ presta a la extension. TODA operacion sensible pasa por aqui:
/// la extension nunca llama Process.Start, nunca borra archivos ni toca la red por su cuenta.
/// </summary>
public interface IHostContext
{
    HostInfo Host { get; }
    IHostLog Log { get; }
    IHostL10n L10n { get; }
    IHostPermissions Perm { get; }
    IHostSystem System { get; }
    IHostFiles Files { get; }
    IHostConfirm Confirm { get; }
    IHostStorage Storage { get; }
}

/// <summary>Log central del HQ (aparece en el log de la app y en el de auditoria).</summary>
public interface IHostLog
{
    void Info(string message);
    void Warn(string message);
    void Error(string message, Exception? ex = null);
}

/// <summary>Textos trilingues en vivo. Las claves vienen del locale/*.json de la extension.</summary>
public interface IHostL10n
{
    /// <summary>Idioma activo: ES, EN o PT.</summary>
    string Language { get; }
    /// <summary>Devuelve el texto para la clave; si no existe, devuelve la clave misma (nunca lanza).</summary>
    string Get(string key);
}

/// <summary>Permisos de lista cerrada (PLAN-HQ §4). Pedir uno no declarado = denegado y registrado.</summary>
public interface IHostPermissions
{
    bool Has(string permission);
    /// <summary>Confirmacion de permiso en caliente (ej. system.elevate es por cada uso).</summary>
    bool Request(string permission, string reason);
}

/// <summary>Ejecucion de procesos mediada por el HQ, con elevacion cuando toque.</summary>
public interface IHostSystem
{
    /// <summary>Info basica del equipo (requiere permiso system.info).</summary>
    string GetSystemSummary();

    /// <summary>
    /// Ejecuta un comando. requiresElevated=true hace que el HQ pida elevacion
    /// con el dialogo nativo de cada SO (requiere permiso system.elevate).
    /// Devuelve (exitCode, stdout+stderr).
    /// </summary>
    RunCommandResult RunCommand(string fileName, string arguments, bool requiresElevated, int timeoutMs);
}

public sealed class RunCommandResult
{
    public int ExitCode { get; set; }
    public string Output { get; set; } = "";
}

/// <summary>Archivos mediados: TODO borrado pesado respalda primero (filosofia OmegaSolver).</summary>
public interface IHostFiles
{
    /// <summary>Tamano real en bytes de una ruta (archivo o carpeta, recursivo).</summary>
    long MeasureBytes(string path);

    /// <summary>Borra con respaldo reversible en el sandbox de la extension. Devuelve bytes liberados (-1 si fallo).</summary>
    long DeleteWithBackup(string path);

    /// <summary>Carpeta de respaldos de esta extension (solo lectura para la extension).</summary>
    string BackupsDir { get; }
}

/// <summary>Confirmaciones: el HQ muestra el dialogo nativo de cada SO.</summary>
public interface IHostConfirm
{
    bool Ask(string title, string message);
    bool Warn(string title, string message);
}

/// <summary>Almacenamiento aislado de la extension (su sandbox de datos).</summary>
public interface IHostStorage
{
    string BaseDir { get; }
    string ReadText(string relativePath);
    void WriteText(string relativePath, string content);
    string[] ListFiles(string relativePath);
}
