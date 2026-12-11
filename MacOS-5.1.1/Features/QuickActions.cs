using System.Windows;
using System.Windows.Controls;
using OmegaSolver.Core;
using OmegaSolver.UI;

namespace OmegaSolver.Features;

/// <summary>Feature.QuickActions.ps1: botones rapidos del panel de diagnostico.</summary>
public static class QuickActions
{
    public static void Wire(MainWindow window)
    {
        if (window.FindName("btnQuickClean") is Button clean)
        {
            clean.Click += (_, _) =>
            {
                try { Raise(window, "btnFullCleanBasic"); }
                catch (Exception ex) { Log.Write(Loc.Get("Log_TaskError", ex.Message)); }
            };
        }
        if (window.FindName("btnQuickRepair") is Button repair)
        {
            repair.Click += (_, _) =>
            {
                try { Raise(window, "btnFullRepairBasic"); }
                catch (Exception ex) { Log.Write(Loc.Get("Log_TaskError", ex.Message)); }
            };
        }
        if (window.FindName("btnQuickAll") is Button all)
        {
            all.Click += (_, _) =>
            {
                try { _ = AllInOne.Run(); }
                catch (Exception ex) { Log.Write(Loc.Get("Log_TaskError", ex.Message)); }
            };
        }
    }

    private static void Raise(MainWindow window, string name)
    {
        if (window.FindName(name) is Button target)
            target.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }

    public static void RefreshLabels(MainWindow window)
    {
        try
        {
            if (window.FindName("lblQuickHeading") is TextBlock heading)
                heading.Text = Loc.Get("Quick_Heading");
            if (window.FindName("btnQuickClean") is Button clean)
                clean.Content = Loc.Get("Quick_Clean");
            if (window.FindName("btnQuickRepair") is Button repair)
                repair.Content = Loc.Get("Quick_Repair");
            if (window.FindName("btnQuickAll") is Button all)
                all.Content = Loc.Get("Quick_All");
        }
        catch { }
    }
}
