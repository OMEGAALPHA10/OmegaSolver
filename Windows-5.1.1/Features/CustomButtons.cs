using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using OmegaSolver.Core;
using OmegaSolver.UI;

namespace OmegaSolver.Features;

/// <summary>
/// Botones personalizados del pie (Feature.CustomButtons.ps1): nombre + script
/// .ps1/.cmd/.bat/.exe y argumentos opcionales, configurados en Ajustes.
/// </summary>
public static class CustomButtons
{
    public static void Render(MainWindow window)
    {
        try
        {
            var panel = window.wpCustomButtons;
            if (panel is null) return;
            panel.Children.Clear();

            var settings = Settings.Load();
            if (settings.CustomButtons.Count == 0)
            {
                panel.Visibility = Visibility.Collapsed;
                return;
            }

            panel.Visibility = Visibility.Visible;
            foreach (var definition in settings.CustomButtons)
            {
                string name = string.IsNullOrWhiteSpace(definition.Name) ? "Script" : definition.Name;
                var button = new Button
                {
                    Content = name,
                    Tag = definition,
                    Padding = new Thickness(10, 4, 10, 4),
                    Margin = new Thickness(0, 2, 8, 2),
                    ToolTip = definition.ScriptPath +
                              (string.IsNullOrWhiteSpace(definition.Arguments) ? "" : " " + definition.Arguments)
                };
                button.Click += (sender, _) =>
                {
                    if ((sender as Button)?.Tag is CustomButton definition2)
                        RunScript(definition2);
                };
                panel.Children.Add(button);
            }
        }
        catch
        {
            // Nunca debe impedir el arranque de la ventana.
        }
    }

    public static void RunScript(CustomButton definition)
    {
        string scriptPath = definition.ScriptPath;
        if (string.IsNullOrWhiteSpace(scriptPath)) return;
        if (!File.Exists(scriptPath))
        {
            string message = Loc.Get("Custom_Log_Missing", scriptPath);
            Log.Write(message);
            try
            {
                var owner = Ui.Main;
                if (owner is not null) MessageBox.Show(owner, message, "OmegaSolver", MessageBoxButton.OK, MessageBoxImage.Warning);
                else MessageBox.Show(message, "OmegaSolver", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            catch { }
            return;
        }

        if (definition.AskBeforeRun &&
            !Confirm.Action(Loc.Get("Custom_ConfirmTitle"),
                Loc.Get("Custom_ConfirmMsg", definition.Name, scriptPath)))
            return;

        string extension = Path.GetExtension(scriptPath).ToLowerInvariant();
        bool showTerminal = Settings.Load().ShowTerminal;
        string extra = definition.Arguments?.Trim() ?? string.Empty;
        Log.Write(Loc.Get("Custom_Log_Run", scriptPath));

        try
        {
            if (extension is not (".ps1" or ".cmd" or ".bat" or ".exe"))
            {
                Log.Write(Loc.Get("Custom_Log_BadExt", extension));
                return;
            }

            var startInfo = new ProcessStartInfo();
            switch (extension)
            {
                case ".ps1":
                    startInfo.FileName = "powershell.exe";
                    startInfo.Arguments = "-NoProfile -ExecutionPolicy Bypass -File \"" + scriptPath + "\"" +
                                          (extra.Length > 0 ? " " + extra : string.Empty);
                    break;
                case ".exe":
                    startInfo.FileName = scriptPath;
                    startInfo.Arguments = extra;
                    break;
                default:
                    startInfo.FileName = "cmd.exe";
                    startInfo.Arguments = "/c \"" + scriptPath + "\"" +
                                          (extra.Length > 0 ? " " + extra : string.Empty);
                    break;
            }

            if (showTerminal)
            {
                startInfo.UseShellExecute = true;
            }
            else
            {
                startInfo.UseShellExecute = false;
                startInfo.CreateNoWindow = true;
            }

            Process.Start(startInfo);
        }
        catch (Exception ex)
        {
            Log.Write(Loc.Get("Custom_Log_Error", ex.Message));
        }
    }
}
