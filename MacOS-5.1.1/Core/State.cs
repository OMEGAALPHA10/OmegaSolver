using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using Microsoft.Win32;

namespace OmegaSolver.Core;

// Espejo de Get-DefaultOmegaState / reversible-state.json de la V4.4.4.
public sealed class PowerPlanState
{
    public string? OriginalSchemeGuid { get; set; }
    public string? TargetSchemeGuid { get; set; } = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";
}

public sealed class FastStartupState
{
    public bool? OriginalHibernationEnabled { get; set; }
    public int? OriginalHiberbootEnabled { get; set; }
}

public sealed class QosState
{
    public string RegistryPath { get; set; } = @"HKLM:\SOFTWARE\Policies\Microsoft\Windows\Psched";
    public bool OriginalValueExists { get; set; }
    public int? OriginalValue { get; set; }
}

public sealed class OmegaState
{
    public int Version { get; set; } = 1;
    public string? SavedAt { get; set; }
    public PowerPlanState PowerPlan { get; set; } = new();
    public FastStartupState FastStartup { get; set; } = new();
    public QosState QoS { get; set; } = new();

    public Dictionary<string, string?> Services { get; set; } = new(StringComparer.OrdinalIgnoreCase)
    {
        ["wuauserv"] = null,
        ["FontCache"] = null,
        ["UsoSvc"] = null,
        ["bits"] = null,
        ["appidsvc"] = null,
        ["cryptsvc"] = null
    };

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNameCaseInsensitive = true
    };

    public static string PathFile => AppPaths.ReversibleStatePath;

    public static OmegaState Load()
    {
        try
        {
            if (File.Exists(PathFile))
            {
                var loaded = JsonSerializer.Deserialize<OmegaState>(File.ReadAllText(PathFile), Options);
                if (loaded is not null && loaded.Version == 1)
                {
                    loaded.Services ??= new(StringComparer.OrdinalIgnoreCase);
                    foreach (string name in ServiceNames)
                    {
                        if (!loaded.Services.ContainsKey(name)) loaded.Services[name] = null;
                    }
                    return loaded;
                }
            }
        }
        catch (Exception ex)
        {
            Log.Write("No se pudo leer reversible-state.json: " + ex.Message);
        }
        return new OmegaState();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(AppPaths.StateDir);
            SavedAt = DateTime.Now.ToString("o", CultureInfo.InvariantCulture);
            File.WriteAllText(PathFile, JsonSerializer.Serialize(this, Options), new UTF8Encoding(true));
        }
        catch (Exception ex)
        {
            Log.Write("[WARN] Error guardando estado reversible: " + ex.Message);
        }
    }

    private static readonly string[] ServiceNames =
        { "wuauserv", "FontCache", "UsoSvc", "bits", "appidsvc", "cryptsvc" };

    private static readonly string[] DefaultRunning =
        { "wuauserv", "bits", "cryptsvc", "appidsvc" };

    public static OmegaState Current { get; set; } = Load();

    public void SaveBeforeDeepClean()
    {
        try
        {
            FastStartup.OriginalHibernationEnabled ??= SystemTools.HibernationEnabled();
            FastStartup.OriginalHiberbootEnabled ??= SystemTools.HiberbootEnabled();

            foreach (string name in ServiceNames)
            {
                if (Services.TryGetValue(name, out var existing) && existing is not null) continue;
                Services[name] = SystemTools.ServiceStatus(name);
            }

            Save();
            Log.Write(Loc.Get("Log_ReversibleSaved"));
        }
        catch (Exception ex)
        {
            Log.Write("[WARN] Error guardando estado reversible: " + ex.Message);
            Ui.ShowTaskError("Guardar Estado Reversible", ex);
        }
    }

    public void SaveBeforePowerPlanChange()
    {
        if (string.IsNullOrWhiteSpace(PowerPlan.OriginalSchemeGuid))
        {
            string? current = SystemTools.ActivePowerScheme();
            if (current is not null)
            {
                PowerPlan.OriginalSchemeGuid = current;
                Log.Write(Loc.Get("Log_OriginalPlan"));
            }
        }
        PowerPlan.TargetSchemeGuid = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";
        Save();
    }

    public void SaveBeforeQoSChange()
    {
        if (!QoS.OriginalValueExists)
        {
            try
            {
                using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Policies\Microsoft\Windows\Psched");
                object? value = key?.GetValue("NonBestEffortLimit");
                if (value is null)
                {
                    QoS.OriginalValueExists = false;
                    QoS.OriginalValue = null;
                }
                else
                {
                    QoS.OriginalValueExists = true;
                    QoS.OriginalValue = Convert.ToInt32(value, CultureInfo.InvariantCulture);
                }
            }
            catch
            {
                QoS.OriginalValueExists = false;
                QoS.OriginalValue = null;
            }
        }
        Save();
    }

    public static void RestoreServices()
    {
        foreach (string name in ServiceNames)
        {
            string? original = null;
            try { Current.Services.TryGetValue(name, out original); } catch { original = null; }

            if (string.IsNullOrWhiteSpace(original))
            {
                if (DefaultRunning.Contains(name)) original = "Running";
                else continue;
            }

            string? status = SystemTools.ServiceStatus(name);
            if (status is null) continue;

            if (original == "Running" && status != "Running") SystemTools.StartService(name);
            else if (original == "Stopped" && status != "Stopped") SystemTools.StopService(name);
        }

        foreach (string name in DefaultRunning)
        {
            string? status = SystemTools.ServiceStatus(name);
            if (status is not null && status != "Running") SystemTools.StartService(name);
        }
    }
}
