using System.Windows;
using OmegaSolver.UI;

namespace OmegaSolver.Core;

/// <summary>Acceso al shell de la ventana principal (equivalente a $global:* del script).</summary>
public static class Ui
{
    public static MainWindow? Main { get; set; }

    public static void SetStatus(string? text)
    {
        try
        {
            if (Main is null) return;
            string body = string.IsNullOrWhiteSpace(text) ? Loc.Get("Status_Ready") : text!;
            Main.SetStatusText(Loc.Get("Status_Prefix") + body);
        }
        catch { }
    }

    public static void SetStatusText(string text)
    {
        try { if (Main is not null) Main.SetStatusText(text); } catch { }
    }

    public static void SetRecommendations(string text)
    {
        try { if (Main is not null) Main.SetRecommendations(text); } catch { }
    }

    public static void ShowTaskError(string context, Exception? ex)
    {
        string type = Loc.Get("Err_Unknown");
        string msg = Loc.Get("Err_Unknown");
        string code = Loc.Get("Err_Unknown");
        if (ex is not null)
        {
            try { type = ex.GetType().Name; } catch { }
            try { msg = ex.Message; } catch { }
            try { code = "0x" + unchecked((uint)ex.HResult).ToString("X8"); } catch { }
        }

        string body =
            Loc.Get("Err_OpFailed", context) + "\n\n" +
            Loc.Get("Err_Type") + ": " + type + "\n" +
            Loc.Get("Err_Code") + ": " + code + "\n" +
            Loc.Get("Err_Detail") + ": " + msg + "\n\n" +
            Loc.Get("Err_SeeLog");

        Log.Write($"[X] {context} | {type} ({code}): {msg}");
        try
        {
            MessageBox.Show(Main!, body, AppInfo.Product, MessageBoxButton.OK, MessageBoxImage.Error);
        }
        catch
        {
            try { MessageBox.Show(body, AppInfo.Product, MessageBoxButton.OK, MessageBoxImage.Error); } catch { }
        }
    }
}
