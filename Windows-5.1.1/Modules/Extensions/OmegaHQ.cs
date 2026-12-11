using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using Omega.Extensions.API;
using Omega.Extensions.Host;
using OmegaSolver.Core;
using OmegaSolver.UI;

namespace OmegaSolver.Modules.Extensions;

/// <summary>
/// Punto de enganche del Omega HQ con la app WPF (V5.1-HQ).
/// El HQ se inicializa una vez por sesion: carga las extensiones firmadas de
/// extensions/ y expone la galeria. Si algo falla, la app sigue funcionando
/// sin extensiones (fail-safe).
/// </summary>
public static class OmegaHQ
{
    private static ExtensionHost? _host;
    private static bool _initialized;
    private static readonly object Gate = new();

    /// <summary>Carpeta de extensiones instaladas (junto al estado de la app).</summary>
    public static string ExtensionsDir => Path.Combine(AppPaths.StateDir, "extensions");

    /// <summary>Datos aislados por extension (sandbox).</summary>
    public static string ExtensionsDataDir => Path.Combine(AppPaths.StateDir, "extensions-data");

    /// <summary>Inicializa el HQ. Idempotente. Nunca lanza hacia la app.</summary>
    public static void Initialize()
    {
        lock (Gate)
        {
            if (_initialized) return;
            _initialized = true;
        }

        try
        {
            HostBridge.LogLine = message => Log.Write(message);
            HostBridge.LanguageNative = () => Loc.Language;
            HostBridge.HostVersionNative = () => "5.1.0";
            HostBridge.ConfirmNative = (title, message, danger) =>
            {
                var button = danger ? MessageBoxButton.YesNo : MessageBoxButton.OKCancel;
                var icon = danger ? MessageBoxImage.Warning : MessageBoxImage.Question;
                var choice = MessageBox.Show(message, title, button, icon);
                return danger ? choice == MessageBoxResult.Yes : choice == MessageBoxResult.OK;
            };
            HostBridge.RunProcessNative = (fileName, arguments, requiresElevated, timeoutMs) =>
            {
                // El runner de la extension usa ctx.System.RunCommand (que ya pasa por aqui
                // via ProcessStartInfo). Este puente queda para futuras rutas del HQ.
                var psi = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = fileName,
                    Arguments = arguments,
                    UseShellExecute = requiresElevated,
                    RedirectStandardOutput = !requiresElevated,
                    RedirectStandardError = !requiresElevated,
                    CreateNoWindow = true
                };
                using var p = System.Diagnostics.Process.Start(psi)
                    ?? throw new IOException("no se pudo iniciar: " + fileName);
                string output = "";
                if (!requiresElevated)
                {
                    output = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
                }
                p.WaitForExit(timeoutMs);
                return (p.ExitCode, output);
            };

            _host = new ExtensionHost(ExtensionsDir, ExtensionsDataDir);
            var (loaded, errors) = _host.LoadAll();
            foreach (var error in errors)
                Log.Write("[HQ] " + error);
            Log.Write($"[HQ] Omega HQ listo: {loaded.Count} extension(es) cargada(s) desde {ExtensionsDir}");
        }
        catch (Exception ex)
        {
            Log.Write("[HQ][WARN] El Omega HQ no se pudo inicializar (la app sigue sin extensiones): " + ex.Message);
            _host = null;
        }
    }

    /// <summary>Extensiones cargadas (para la galeria). Nunca lanza.</summary>
    public static IReadOnlyList<LoadedExtension> LoadedExtensions
    {
        get
        {
            try { return _host?.Loaded ?? (IReadOnlyList<LoadedExtension>)Array.Empty<LoadedExtension>(); }
            catch { return Array.Empty<LoadedExtension>(); }
        }
    }

    /// <summary>
    /// Flujo COD: lanza una extension con GUI propia. Cierra el dialogo del HQ,
    /// oculta la ventana principal y abre la ventana de la extension. Al cerrarla,
    /// la ventana principal vuelve exactamente como estaba.
    /// </summary>
    public static void LaunchCodStyle(MainWindow owner, string extensionId, Window dialogToClose)
    {
        try { dialogToClose.Close(); } catch { }

        if (extensionId == OmegaUtilityEngine.ExtensionId)
        {
            OmegaUtilityWindow.LaunchCod(owner); // oculta el HQ; al cerrar la ventana, el HQ vuelve
            return;
        }

        // Extension sin GUI propia registrada: volver todo como estaba.
        try { owner.Show(); owner.Activate(); } catch { }
    }

    /// <summary>Invoca un comando de un panel de una extension. Nunca lanza hacia la UI.</summary>
    public static PanelResult Invoke(string extensionId, string panelId, string commandId, string argsJson)
    {
        var result = new PanelResult();
        try
        {
            foreach (var ext in LoadedExtensions)
            {
                if (ext.Manifest.Id != extensionId) continue;
                if (ext.Suspended)
                {
                    result.Lines.Add("La extension esta suspendida.");
                    return result;
                }
                try
                {
                    return ext.Instance.Invoke(panelId, commandId, argsJson);
                }
                catch (Exception ex)
                {
                    _host?.ReportCrash(ext);
                    result.Ok = false;
                    result.Lines.Add("La extension fallo y el HQ lo registro: " + ex.Message);
                    return result;
                }
            }
            result.Lines.Add("Extension no encontrada: " + extensionId);
        }
        catch (Exception ex)
        {
            result.Ok = false;
            result.Lines.Add("Error del HQ: " + ex.Message);
        }
        return result;
    }

    /// <summary>Paneles declarados por una extension.</summary>
    public static IReadOnlyList<PanelDescriptor> Panels(string extensionId)
    {
        try
        {
            foreach (var ext in LoadedExtensions)
                if (ext.Manifest.Id == extensionId)
                    return ext.Instance.GetPanels();
        }
        catch { }
        return Array.Empty<PanelDescriptor>();
    }

    /// <summary>Comandos declarados por un panel de una extension.</summary>
    public static IReadOnlyList<PanelCommand> Commands(string extensionId, string panelId)
    {
        try
        {
            foreach (var ext in LoadedExtensions)
                if (ext.Manifest.Id == extensionId)
                    return ext.Instance.GetCommands(panelId);
        }
        catch { }
        return Array.Empty<PanelCommand>();
    }
}
