using System.Collections.Generic;

namespace Omega.Extensions.API;

/// <summary>Descriptor de panel: datos puros. El HQ de cada plataforma lo pinta a su manera.</summary>
public sealed class PanelDescriptor
{
    public string Id { get; set; } = "";
    public string Icon { get; set; } = "";
    public string TitleKey { get; set; } = "";
    public int Order { get; set; }
}

/// <summary>Comando declarativo dentro de un panel (una tarjeta, un boton).</summary>
public sealed class PanelCommand
{
    public string Id { get; set; } = "";
    public string TitleKey { get; set; } = "";
    public string DescriptionKey { get; set; } = "";
    /// <summary>"info" = seguro; "action" = pide confirmacion; "danger" = confirmacion fuerte.</summary>
    public string Kind { get; set; } = "info";
}

/// <summary>Resultado de Invoke: lineas de texto (para el log/consola) + datos extra opcionales.</summary>
public sealed class PanelResult
{
    public bool Ok { get; set; }
    public List<string> Lines { get; set; } = new List<string>();
    /// <summary>JSON opcional para UIs ricas (ej. preview de comandos generados).</summary>
    public string PayloadJson { get; set; } = "";
}

/// <summary>Info del anfitrion, inmutable para la extension.</summary>
public sealed class HostInfo
{
    public string HostVersion { get; set; } = "";
    public string Platform { get; set; } = "windows"; // windows | macos | linux
    public string Language { get; set; } = "ES";     // ES | EN | PT
    /// <summary>Carpeta instalada de ESTA extension (manifiesto, locale, scripts).</summary>
    public string ExtensionFolder { get; set; } = "";
}
