using System.Windows;
using System.Windows.Controls;
using OmegaSolver.Core;
using OmegaSolver.UI;

namespace OmegaSolver.Features;

/// <summary>Set-OmegaPolicyGate: acciones que chocan con GPO se bloquean en perfil EMPRESARIAL.</summary>
public static class PolicyGate
{
    private static readonly string[] ButtonNames =
    {
        "btnResetNetBasic", "btnResetNetAdv",
        "btnQoSBasic", "btnQoSAdv",
        "btnMaxPowerBasic", "btnMaxPowerAdv",
        "btnDeepCleanBasic", "btnDeepCleanAdv",
        "btnLogCleanBasic", "btnLogCleanAdv"
    };

    public static void Apply(MainWindow window)
    {
        bool restricted = ProfileService.IsRestricted;
        foreach (var name in ButtonNames)
        {
            try
            {
                if (window.FindName(name) is not Button button) continue;
                button.IsEnabled = !restricted;
                if (restricted)
                {
                    button.ToolTip = Loc.Get("Policy_GPO_Tooltip");
                    button.Opacity = 0.55;
                }
                else
                {
                    button.Opacity = 1.0;
                }
            }
            catch { }
        }

        try
        {
            Log.Write(restricted ? Loc.Get("Policy_Business_Log") : Loc.Get("Policy_Home_Log"));
        }
        catch { }
    }
}
