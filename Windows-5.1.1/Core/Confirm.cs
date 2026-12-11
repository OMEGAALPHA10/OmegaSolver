using System.Windows;

namespace OmegaSolver.Core;

/// <summary>Confirm-OmegaAction y Confirm-OmegaHeavyAction de la V4.4.4.</summary>
public static class Confirm
{
    public static bool Action(string title, string message, MessageBoxImage image = MessageBoxImage.Warning)
    {
        try
        {
            if (!Settings.Load().ConfirmRisky) return true;
            var owner = Ui.Main;
            var result = owner is null
                ? MessageBox.Show(message, title, MessageBoxButton.YesNo, image)
                : MessageBox.Show(owner, message, title, MessageBoxButton.YesNo, image);
            return result == MessageBoxResult.Yes;
        }
        catch { return false; }
    }

    public static bool HeavyAction(string title, string message)
    {
        try
        {
            if (!Settings.Load().ConfirmRisky) return true;
            if (!Settings.Load().RestorePointBeforeClean)
            {
                var plain = Ui.Main is null
                    ? MessageBox.Show(message, title, MessageBoxButton.YesNo, MessageBoxImage.Warning)
                    : MessageBox.Show(Ui.Main, message, title, MessageBoxButton.YesNo, MessageBoxImage.Warning);
                return plain == MessageBoxResult.Yes;
            }
        }
        catch { }

        string extra = Loc.Language switch
        {
            "EN" => "\n\n--- SAFETY RECOMMENDATION ---\nThis operation aggressively deletes data.\n\nA restore point is recommended BEFORE continuing.\n\n[Yes] = Create restore point and continue\n[No] = Continue without restore point\n[Cancel] = Abort",
            "PT" => "\n\n--- RECOMENDACAO DE SEGURANCA ---\nEsta operacao exclui dados de forma agressiva.\n\nRecomenda-se criar um ponto de restauracao ANTES de continuar.\n\n[Sim] = Criar ponto de restauracao e continuar\n[Nao] = Continuar sem ponto de restauracao\n[Cancelar] = Abortar",
            _ => "\n\n--- RECOMENDACION DE SEGURIDAD ---\nEsta operacion elimina datos de forma agresiva.\n\nSe recomienda crear un punto de restauracion ANTES de continuar.\n\n[Sí] = Crear punto de restauracion y continuar\n[No] = Continuar sin punto de restauracion\n[Cancelar] = Abortar operacion"
        };

        var owner = Ui.Main;
        var result = owner is null
            ? MessageBox.Show(message + extra, title, MessageBoxButton.YesNoCancel, MessageBoxImage.Warning)
            : MessageBox.Show(owner, message + extra, title, MessageBoxButton.YesNoCancel, MessageBoxImage.Warning);

        if (result == MessageBoxResult.No) return true;
        if (result != MessageBoxResult.Yes) return false;

        try
        {
            Log.Write("[*] Creando punto de restauracion (solicitado por el usuario)...");
            RestorePointService.Enable();
            var point = RestorePointService.Create("OmegaSolver V" + AppInfo.Version + " - Pre-operacion pesada");
            if (point.Ok)
            {
                Log.Write("[OK] Punto de restauracion creado correctamente.");
                return true;
            }

            Log.Write("[WARN] No se pudo crear punto de restauracion: " + point.Message);
            var again = owner is null
                ? MessageBox.Show($"No se pudo crear el punto de restauracion:\n\n{point.Message}\n\n¿Continuar de todas formas?", "OmegaSolver", MessageBoxButton.YesNo, MessageBoxImage.Warning)
                : MessageBox.Show(owner, $"No se pudo crear el punto de restauracion:\n\n{point.Message}\n\n¿Continuar de todas formas?", "OmegaSolver", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            return again == MessageBoxResult.Yes;
        }
        catch (Exception ex)
        {
            Log.Write("[WARN] No se pudo crear punto de restauracion: " + ex.Message);
            var again = MessageBox.Show($"No se pudo crear el punto de restauracion:\n\n{ex.Message}\n\n¿Continuar de todas formas?", "OmegaSolver", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            return again == MessageBoxResult.Yes;
        }
    }
}
