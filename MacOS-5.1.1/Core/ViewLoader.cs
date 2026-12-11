using System.Reflection;
using System.Security;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;

namespace OmegaSolver.Core;

/// <summary>
/// Carga las vistas XAML extraidas de la V4.4.4 (Resources/Views) y resuelve
/// los marcadores @@clave@@, @@U+0xNNNN@@ y @@T:clave@@ que dejaba el script.
/// Mantiene el patron de la version PowerShell: recursos por ventana con prefijo.
/// </summary>
public static class ViewLoader
{
    private static readonly Regex EmojiToken = new(@"@@U\+(0x[0-9A-Fa-f]+)@@", RegexOptions.Compiled);
    private static readonly Regex TextToken = new(@"@@T:([A-Za-z_][\w]*)@@", RegexOptions.Compiled);
    private static readonly Regex ValueToken = new(@"@@([A-Za-z_][\w]*)@@", RegexOptions.Compiled);

    public static string Read(string view)
    {
        var assembly = Assembly.GetExecutingAssembly();
        using var stream = assembly.GetManifestResourceStream("OmegaSolver.Resources.Views." + view + ".xaml")
            ?? throw new InvalidOperationException("Vista no encontrada: " + view);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    public static Window Load(
        string view,
        IDictionary<string, string>? values = null,
        IDictionary<string, string>? storeTexts = null)
    {
        string xaml = Read(view);
        xaml = EmojiToken.Replace(xaml, m => char.ConvertFromUtf32(Convert.ToInt32(m.Groups[1].Value, 16)));
        if (storeTexts is not null)
        {
            xaml = TextToken.Replace(xaml, m =>
                storeTexts.TryGetValue(m.Groups[1].Value, out var text) ? SecurityElement.Escape(text) : string.Empty);
        }
        if (values is not null)
        {
            xaml = ValueToken.Replace(xaml, m =>
                values.TryGetValue(m.Groups[1].Value, out var text) ? SecurityElement.Escape(text) : string.Empty);
        }

        var window = (Window)XamlReader.Parse(xaml);
        return window;
    }

    public static void SetResource(Window window, string key, string? color)
    {
        var brush = Palettes.ToBrush(color);
        if (brush is not null) window.Resources[key] = brush;
    }

    /// <summary>Aplica la paleta con el prefijo de recursos de cada dialogo (SF/PF/AS/Manual).</summary>
    public static void Style(Window window, Palette palette, string prefix)
    {
        switch (prefix)
        {
            case "PF":
                SetResource(window, "PFPanelBg", palette["PanelBg"]);
                SetResource(window, "PFAccent", palette["Accent"]);
                SetResource(window, "PFMainText", palette["MainText"]);
                SetResource(window, "PFMuted", palette["MutedText"]);
                SetResource(window, "PFCardBg", palette["CardBg"]);
                SetResource(window, "PFBorder", palette["Border"]);
                SetResource(window, "PFInputBg", palette["InputBg"]);
                SetResource(window, "PFBorderHover", palette["BorderHover"]);
                SetResource(window, "PFButtonHover", palette["ButtonHover"]);
                SetResource(window, "PFWindowBg", palette["WindowBg"]);
                break;
            case "AS":
                SetResource(window, "ASPanelBg", palette["PanelBg"]);
                SetResource(window, "ASCardBg", palette["CardBg"]);
                SetResource(window, "ASHeaderBg", palette["CardBg"]);
                SetResource(window, "ASSidebarBg", palette["PanelBg"]);
                SetResource(window, "ASInputBg", palette["InputBg"]);
                SetResource(window, "ASAccent", palette["Accent"]);
                SetResource(window, "ASMainText", palette["MainText"]);
                SetResource(window, "ASMuted", palette["MutedText"]);
                SetResource(window, "ASBorder", palette["Border"]);
                SetResource(window, "ASBorderHover", palette["BorderHover"]);
                SetResource(window, "ASButtonHover", palette["ButtonHover"]);
                SetResource(window, "ASWindowBg", palette["WindowBg"]);
                break;
            case "Manual":
                SetResource(window, "ManualPanelBg", palette["PanelBg"]);
                SetResource(window, "ManualCardBg", palette["CardBg"]);
                SetResource(window, "ManualAccent", palette["Accent"]);
                SetResource(window, "ManualMuted", palette["MutedText"]);
                SetResource(window, "ManualMainText", palette["MainText"]);
                SetResource(window, "ManualSecondary", palette["SecondaryText"]);
                SetResource(window, "ManualBorder", palette["Border"]);
                SetResource(window, "ManualInputBg", palette["InputBg"]);
                SetResource(window, "ManualBorderHover", palette["BorderHover"]);
                SetResource(window, "ManualButtonHover", palette["ButtonHover"]);
                SetResource(window, "ManualWindowBg", palette["WindowBg"]);
                break;
            case "OS":
                SetResource(window, "OsPanelBg", palette["PanelBg"]);
                SetResource(window, "OsCardBg", palette["CardBg"]);
                SetResource(window, "OsHeaderBg", palette["CardBg"]);
                SetResource(window, "OsSidebarBg", palette["PanelBg"]);
                SetResource(window, "OsInputBg", palette["InputBg"]);
                SetResource(window, "OsAccent", palette["Accent"]);
                SetResource(window, "OsMainText", palette["MainText"]);
                SetResource(window, "OsSecondary", palette["SecondaryText"]);
                SetResource(window, "OsMuted", palette["MutedText"]);
                SetResource(window, "OsBorder", palette["Border"]);
                SetResource(window, "OsBorderHover", palette["BorderHover"]);
                SetResource(window, "OsButtonHover", palette["ButtonHover"]);
                SetResource(window, "OsWindowBg", palette["WindowBg"]);
                break;
            case "EX":
                SetResource(window, "ExPanelBg", palette["PanelBg"]);
                SetResource(window, "ExCardBg", palette["CardBg"]);
                SetResource(window, "ExHeaderBg", palette["CardBg"]);
                SetResource(window, "ExInputBg", palette["InputBg"]);
                SetResource(window, "ExAccent", palette["Accent"]);
                SetResource(window, "ExMainText", palette["MainText"]);
                SetResource(window, "ExSecondary", palette["SecondaryText"]);
                SetResource(window, "ExMuted", palette["MutedText"]);
                SetResource(window, "ExBorder", palette["Border"]);
                SetResource(window, "ExBorderHover", palette["BorderHover"]);
                SetResource(window, "ExButtonHover", palette["ButtonHover"]);
                SetResource(window, "ExWindowBg", palette["WindowBg"]);
                break;
            case "DL":
                SetResource(window, "DlPanelBg", palette["PanelBg"]);
                SetResource(window, "DlCardBg", palette["CardBg"]);
                SetResource(window, "DlHeaderBg", palette["CardBg"]);
                SetResource(window, "DlInputBg", palette["InputBg"]);
                SetResource(window, "DlAccent", palette["Accent"]);
                SetResource(window, "DlMainText", palette["MainText"]);
                SetResource(window, "DlSecondary", palette["SecondaryText"]);
                SetResource(window, "DlMuted", palette["MutedText"]);
                SetResource(window, "DlBorder", palette["Border"]);
                SetResource(window, "DlBorderHover", palette["BorderHover"]);
                SetResource(window, "DlButtonHover", palette["ButtonHover"]);
                SetResource(window, "DlWindowBg", palette["WindowBg"]);
                break;
            default:
                SetResource(window, "SFPanelBg", palette["PanelBg"]);
                SetResource(window, "SFCardBg", palette["CardBg"]);
                SetResource(window, "SFInputBg", palette["InputBg"]);
                SetResource(window, "SFAccent", palette["Accent"]);
                SetResource(window, "SFMainText", palette["MainText"]);
                SetResource(window, "SFMuted", palette["MutedText"]);
                SetResource(window, "SFBorder", palette["Border"]);
                SetResource(window, "SFBorderHover", palette["BorderHover"]);
                SetResource(window, "SFButtonHover", palette["ButtonHover"]);
                SetResource(window, "SFWindowBg", palette["WindowBg"]);
                break;
        }
    }

    /// <summary>Controles planos (CheckBox, ComboBox, ScrollBar) para los dialogos cargados desde XAML.</summary>
    public static void ApplyDialogStyles(Window window, string prefix)
    {
        try
        {
            string p = prefix switch
            {
                "AS" => "AS",
                "PF" => "PF",
                "Manual" => "Manual",
                "OS" => "Os",
                "EX" => "Ex",
                "DL" => "Dl",
                _ => "SF"
            };
            string xaml = Read("DialogStyles").Replace("@@P@@", p);
            if (XamlReader.Parse(xaml) is ResourceDictionary styles)
                window.Resources.MergedDictionaries.Add(styles);
        }
        catch (Exception ex)
        {
            Log.Write("No se pudieron aplicar los estilos de dialogo: " + ex.Message);
        }
    }

    public static void Prepare(Window window, Palette palette, string prefix, Window? owner)
    {
        Style(window, palette, prefix);
        ApplyDialogStyles(window, prefix);
        try
        {
            var background = Palettes.ToBrush(palette[prefix == "Manual" ? "PanelBg" : "PanelBg"]);
            if (background is not null) window.Background = background;
        }
        catch { }
        try { NativeMethods.ApplyChrome(window); } catch { }
        if (owner is not null)
        {
            try { window.Owner = owner; } catch { }
        }
    }

    /// <summary>Set-OmegaSubWindowBounds: 85% x 88% de la pantalla, centrada.</summary>
    public static void SubBounds(Window window, double baseW, double baseH, double maxW = 1400, double maxH = 1050)
    {
        try
        {
            double sw = 0, sh = 0, left = 0, top = 0;
            try
            {
                var area = SystemParameters.WorkArea;
                sw = area.Width; sh = area.Height; left = area.Left; top = area.Top;
            }
            catch { }
            if (sw < 800 || sh < 600)
            {
                sw = SystemParameters.PrimaryScreenWidth;
                sh = SystemParameters.PrimaryScreenHeight;
                left = 0; top = 0;
            }
            if (sw < 800) { sw = 1024; sh = 768; }

            double targetW = Math.Floor(sw * 0.85);
            double targetH = Math.Floor(sh * 0.88);
            if (targetW < baseW) targetW = Math.Min(baseW, sw - 40);
            if (targetH < baseH) targetH = Math.Min(baseH, sh - 40);
            if (targetW > maxW) targetW = maxW;
            if (targetH > maxH) targetH = maxH;

            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.Width = targetW;
            window.Height = targetH;
            window.Left = left + Math.Floor((sw - targetW) / 2);
            window.Top = top + Math.Floor((sh - targetH) / 2);
            if (window.Top < 0) window.Top = 0;
            if (window.Left < 0) window.Left = 0;
        }
        catch { }
    }

    /// <summary>Set-OmegaWindowBounds de la ventana principal (94% x 92%).</summary>
    public static void MainBounds(Window window)
    {
        try
        {
            double sw = 0, sh = 0, left = 0, top = 0;
            try
            {
                var area = SystemParameters.WorkArea;
                sw = area.Width; sh = area.Height; left = area.Left; top = area.Top;
            }
            catch { }
            if (sw < 1000 || sh < 650)
            {
                try
                {
                    sw = SystemParameters.PrimaryScreenWidth;
                    sh = SystemParameters.PrimaryScreenHeight;
                    left = 0; top = 0;
                }
                catch { }
            }
            if (sw < 1000) { sw = 1280; sh = 800; }

            double targetW = Math.Floor(sw * 0.94);
            double targetH = Math.Floor(sh * 0.92);
            if (targetW < 900) targetW = 900;
            if (targetW > 1400) targetW = 1400;
            if (targetH < 600) targetH = 600;
            if (targetH > 1050) targetH = 1050;
            if (targetW < window.MinWidth) targetW = window.MinWidth;
            if (targetH < window.MinHeight) targetH = window.MinHeight;

            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.Width = targetW;
            window.Height = targetH;
            window.Left = left + Math.Floor((sw - targetW) / 2);
            window.Top = top + Math.Floor((sh - targetH) / 2);
            if (window.Top < 0) window.Top = 0;
            if (window.Left < 0) window.Left = 0;
        }
        catch { }
    }

    public static T? Find<T>(Window window, string name) where T : class
        => window.FindName(name) as T;
}
