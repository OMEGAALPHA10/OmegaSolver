namespace Omega.Extensions.API;

/// <summary>
/// Lista CERRADA de permisos v1 (PLAN-HQ-EXTENSIONES §4). Cualquier permiso fuera de
/// esta lista = manifiesto rechazado. Cambiar permisos = nueva version = re-confirmar.
/// </summary>
public static class Permissions
{
    public const string LogWrite = "log.write";
    public const string SystemInfo = "system.info";
    public const string SystemRunCommand = "system.run-command";
    public const string FilesClean = "files.clean";
    public const string FilesBackup = "files.backup";
    public const string NetDownload = "net.download";
    public const string SystemElevate = "system.elevate";
    public const string UiNotify = "ui.notify";

    public static readonly string[] All =
    {
        LogWrite, SystemInfo, SystemRunCommand, FilesClean,
        FilesBackup, NetDownload, SystemElevate, UiNotify
    };

    public static bool IsKnown(string permission)
    {
        foreach (var p in All)
            if (p == permission)
                return true;
        return false;
    }
}
