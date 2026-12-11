using System.Text;
using System.Windows;
using System.Windows.Controls;

namespace OmegaSolver.Core;

/// <summary>Perfil EMPRESARIAL / HOGAR (Feature.Profile.ps1): se pregunta antes de tocar nada.</summary>
public static class ProfileService
{
    public const string Business = "Empresarial";
    public const string Home = "Hogar";

    public static string FilePath => AppPaths.ProfilePath;

    public static string Get()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var value = File.ReadAllText(FilePath).Trim();
                if (value == Business || value == Home) return value;
            }
        }
        catch { }
        return string.Empty;
    }

    public static void Set(string value)
    {
        try
        {
            Directory.CreateDirectory(AppPaths.StateDir);
            File.WriteAllText(FilePath, value, new UTF8Encoding(true));
        }
        catch { }
    }

    public static bool Clear()
    {
        try
        {
            if (File.Exists(FilePath)) File.Delete(FilePath);
            return true;
        }
        catch { return false; }
    }

    public static bool IsRestricted => Get() == Business;

    /// <summary>Show-OmegaProfilePrompt: sin force solo pregunta si no hay perfil guardado.</summary>
    public static void Prompt(Window? owner = null, bool force = false)
    {
        if (!force && Get().Length > 0) return;
        try
        {
            if (Environment.GetEnvironmentVariable("OMEGA_SKIP_PROFILE_PROMPT") == "1")
            {
                Log.Write(Loc.Get("Log_Profile", "Hogar (prueba automatica)"));
                return;
            }
        }
        catch { }

        try
        {
            var values = new Dictionary<string, string>
            {
                ["pfTitle"] = Loc.Get("Profile_WindowTitle"),
                ["pfHeader"] = Loc.Get("Profile_Header"),
                ["pfSub"] = Loc.Get("Profile_SubHeader"),
                ["pfBizTitle"] = Loc.Get("Profile_Business_Title"),
                ["pfBizDesc"] = Loc.Get("Profile_Business_Desc"),
                ["pfHomTitle"] = Loc.Get("Profile_Home_Title"),
                ["pfHomDesc"] = Loc.Get("Profile_Home_Desc"),
                ["pfRemember"] = Loc.Get("Profile_Remember")
            };
            var window = ViewLoader.Load("Profile", values);
            ViewLoader.Prepare(window, Palettes.Current()!, "PF", owner);

            var btnBusiness = ViewLoader.Find<Border>(window, "btnPFBusiness");
            var btnHome = ViewLoader.Find<Border>(window, "btnPFHome");
            var btnClose = ViewLoader.Find<Border>(window, "btnPFClose");
            var chkRemember = ViewLoader.Find<CheckBox>(window, "chkPFRemember");
            if (force && chkRemember is not null) chkRemember.Visibility = Visibility.Collapsed;

            string chosen = string.Empty;
            if (btnBusiness is not null)
                btnBusiness.PreviewMouseLeftButtonUp += (_, _) => { chosen = Business; window.Close(); };
            if (btnHome is not null)
                btnHome.PreviewMouseLeftButtonUp += (_, _) => { chosen = Home; window.Close(); };
            if (btnClose is not null)
                btnClose.PreviewMouseLeftButtonUp += (_, _) => window.Close();

            window.ShowDialog();

            if (string.IsNullOrWhiteSpace(chosen))
            {
                if (force) return;
                chosen = Home;
                Log.Write(Loc.Get("Profile_Closed_Log"));
            }
            if (force || chkRemember?.IsChecked == true) Set(chosen);
            Log.Write(Loc.Get("Log_Profile", chosen));
        }
        catch (Exception ex)
        {
            Log.Write(Loc.Get("Profile_LoadError", ex.Message));
        }
    }
}
