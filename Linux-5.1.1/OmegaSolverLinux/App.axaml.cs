using System.Runtime.InteropServices;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using OmegaSolver.Beta;
using OmegaSolver.Core;
using OmegaSolver.UI;

namespace OmegaSolver;

public class App : Application
{
    [DllImport("libc", SetLastError = false)]
    private static extern uint geteuid();
    public static Window? Main => (Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            LinuxPaths.EnsureDirs();
            Loc.LoadSavedLanguage();
            ThemeManager.ApplyTheme(disableTransparency: LinuxPalettes.IsLowMode());

            // La beta nunca debe correr como root: la elevacion es por comando.
            if (Environment.UserName == "root" || geteuid() == 0)
                OmegaLog.Write("[!] OmegaSolver esta corriendo como root: ejecutalo como usuario normal (la app eleva solo los comandos que lo necesitan).");

            // Beta Gate offline: sesion previa valida -> directo al main; si no, ventana de clave.
            if (BetaGate.IsExpired())
            {
                desktop.MainWindow = new BetaGateWindow(expired: true);
            }
            else if (BetaGate.HasValidSession())
            {
                desktop.MainWindow = new MainWindow();
            }
            else
            {
                desktop.MainWindow = new BetaGateWindow();
            }
        }
        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>Punto unico de aplicacion de paleta (llamado por ThemeManager).</summary>
}

/// <summary>
/// Traduce la paleta activa (mismas 32 claves que la V5 Windows) a recursos
/// dinamicos de Avalonia y conmuta el Low Mode (sin sombras/animaciones).
/// </summary>
public static class ThemeManager
{
    public static event Action? ThemeChanged;

    public static void ApplyTheme(bool disableTransparency)
    {
        var app = Avalonia.Application.Current;
        if (app is null) return;
        var palette = LinuxPalettes.Current();
        var resources = app.Resources;

        foreach (var (resKey, palKey) in LinuxPalettes.ResourceMap)
        {
            var brush = ParseBrush(palette[palKey], resKey);
            resources[resKey] = brush;
        }
        resources["ThemeCardOpacity"] = disableTransparency ? 1.0 : 0.96;
        ThemeChanged?.Invoke();
    }

    private static IBrush ParseBrush(string hex, string resKey)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(hex))
            {
                var fixedHex = hex.StartsWith('#')
                    ? (hex.Length == 7 ? "#FF" + hex[1..] : hex)
                    : "#" + hex;
                if (Color.TryParse(fixedHex, out var color))
                    return new SolidColorBrush(color);
            }
        }
        catch { }
        return new SolidColorBrush(Colors.Gray);
    }

    public static string HumanizeBytes(long bytes)
    {
        if (bytes < 0) bytes = 0;
        string[] units = { "B", "KB", "MB", "GB", "TB" };
        double value = bytes;
        int unit = 0;
        while (value >= 1024 && unit < units.Length - 1) { value /= 1024; unit++; }
        return unit == 0 ? $"{value:0} {units[unit]}" : $"{value:0.##} {units[unit]}";
    }
}
