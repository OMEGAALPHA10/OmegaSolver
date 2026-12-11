using System.Collections.Generic;

namespace Omega.Extensions.API;

/// <summary>
/// Contrato de toda extension del Omega HQ (PLAN-HQ-EXTENSIONES §3).
/// Reglas de oro: cero tipos de UI (paneles = datos), cero hilos propios,
/// todo lo peligroso pasa por IHostContext (el HQ media y aplica permisos).
/// </summary>
public interface IOmegaExtension
{
    /// <summary>Identidad inmutable de la extension (ej. "omega.omegascript").</summary>
    string Id { get; }

    /// <summary>Registrar paneles, comandos y estado. El HQ lo llama una vez tras verificar firma y permisos.</summary>
    void OnInitialize(IHostContext ctx);

    /// <summary>Liberacion limpia. El HQ lo llama al descargar la extension o al cerrar.</summary>
    void OnShutdown();

    /// <summary>Paneles que la extension aporta (el HQ los dibuja; la extension no trae XAML).</summary>
    IReadOnlyList<PanelDescriptor> GetPanels();

    /// <summary>Comandos disponibles en un panel (botones/acciones declarativos).</summary>
    IReadOnlyList<PanelCommand> GetCommands(string panelId);

    /// <summary>
    /// Ejecuta un comando de un panel. argsJson y el resultado son datos (JSON), nunca objetos de UI.
    /// El HQ muestra siempre el resultado y lo escribe en el log de auditoria.
    /// </summary>
    PanelResult Invoke(string panelId, string commandId, string argsJson);
}
