using System.Collections.Generic;
using Omega.Extensions.API;

namespace Omega.Extensions.Host;

/// <summary>
/// Extension de solo datos (manifiesto + catalogo firmado, sin DLL).
/// Su logica vive en el anfitrion: "la seguridad vive en el host, nunca en el invitado".
/// </summary>
public sealed class DataOnlyExtension : IOmegaExtension
{
    public string Id => "";
    public void OnInitialize(IHostContext ctx) { }
    public void OnShutdown() { }
    public IReadOnlyList<PanelDescriptor> GetPanels() => new List<PanelDescriptor>().AsReadOnly();
    public IReadOnlyList<PanelCommand> GetCommands(string panelId) => new List<PanelCommand>().AsReadOnly();
    public PanelResult Invoke(string panelId, string commandId, string argsJson) => new PanelResult();
}
