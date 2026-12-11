using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.Win32;

namespace OmegaSolver.Core;

public sealed class JournalEntry
{
    public DateTime Time { get; set; } = DateTime.Now;
    public string Action { get; set; } = string.Empty;
    public string? RegistryKey { get; set; }
    public string? RegistryValue { get; set; }
    public bool BeforeExisted { get; set; }
    public string? BeforeKind { get; set; }
    public string? BeforeData { get; set; }
    public string? NewData { get; set; }
    public bool Reversible { get; set; }
    public string? Note { get; set; }
}

/// <summary>
/// Diario JSON de cada operacion. Registra el valor anterior de los cambios
/// reversibles (registro/servicios) y deja constancia de lo que no se puede deshacer.
/// </summary>
public sealed class Journal
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public string RunId { get; set; } = Guid.NewGuid().ToString("N")[..12];
    public string Name { get; set; } = "operacion";
    public string Version { get; set; } = AppInfo.Version;
    public DateTime Started { get; set; } = DateTime.Now;
    public List<JournalEntry> Entries { get; set; } = new();

    public static string Directory { get; } = AppPaths.JournalDir;

    public static Journal Start(string name) => new() { Name = name };

    public void RecordNote(string action, string note, bool reversible = false)
    {
        Entries.Add(new JournalEntry
        {
            Action = action,
            Note = note,
            Reversible = reversible
        });
    }

    public void RecordRegistry(string keyPath, string valueName, object? newData, RegistryValueKind newKind, string action)
    {
        var entry = new JournalEntry
        {
            Action = action,
            RegistryKey = keyPath,
            RegistryValue = valueName,
            NewData = newData?.ToString(),
            Reversible = true
        };

        try
        {
            var (root, subKey) = SplitKey(keyPath);
            using var key = root.OpenSubKey(subKey, writable: false);
            if (key is not null)
            {
                var names = key.GetValueNames();
                bool exists = names.Any(n => string.Equals(n, valueName, StringComparison.OrdinalIgnoreCase));
                if (exists)
                {
                    object? previous = key.GetValue(valueName, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                    entry.BeforeExisted = true;
                    entry.BeforeKind = key.GetValueKind(valueName).ToString();
                    entry.BeforeData = previous?.ToString();
                }
            }
        }
        catch (Exception ex)
        {
            entry.Note = "No se pudo leer el valor anterior: " + ex.Message;
        }

        Entries.Add(entry);
    }

    public void RecordCleanup(long bytes, int files, string targets)
    {
        Entries.Add(new JournalEntry
        {
            Action = "cleanup",
            Note = $"{files} archivos eliminados ({Humanize.Bytes(bytes)}). Ubicaciones: {targets}",
            Reversible = false
        });
    }

    public string Save()
    {
        System.IO.Directory.CreateDirectory(Directory);
        string safeName = new string(Name.Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray());
        string file = Path.Combine(Directory,
            $"{DateTime.Now:yyyyMMdd-HHmmss}-{safeName}-{RunId}.json");
        string temp = file + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(this, Options), new UTF8Encoding(false));
        File.Move(temp, file, overwrite: true);
        return file;
    }

    public static bool Undo(string file, out string message)
    {
        try
        {
            var journal = JsonSerializer.Deserialize<Journal>(File.ReadAllText(file), Options);
            if (journal is null) { message = "El archivo del diario esta vacio o es invalido."; return false; }

            int restored = 0;
            var errors = new List<string>();

            foreach (var entry in journal.Entries.AsEnumerable().Reverse())
            {
                if (!entry.Reversible || string.IsNullOrWhiteSpace(entry.RegistryKey) ||
                    string.IsNullOrWhiteSpace(entry.RegistryValue))
                    continue;

                try
                {
                    var (root, subKey) = SplitKey(entry.RegistryKey);
                    using var key = root.OpenSubKey(subKey, writable: true);
                    if (key is null) continue;

                    if (entry.BeforeExisted && entry.BeforeData is not null)
                    {
                        RegistryValueKind kind = Enum.TryParse(entry.BeforeKind, out RegistryValueKind parsed)
                            ? parsed
                            : RegistryValueKind.String;
                        object value = kind switch
                        {
                            RegistryValueKind.DWord => int.TryParse(entry.BeforeData, out int d) ? d : 0,
                            RegistryValueKind.QWord => long.TryParse(entry.BeforeData, out long q) ? q : 0L,
                            RegistryValueKind.MultiString => entry.BeforeData.Split('\n'),
                            _ => entry.BeforeData
                        };
                        key.SetValue(entry.RegistryValue, value, kind);
                        restored++;
                    }
                    else
                    {
                        key.DeleteValue(entry.RegistryValue, throwOnMissingValue: false);
                        restored++;
                    }
                }
                catch (Exception ex)
                {
                    errors.Add(ex.Message);
                }
            }

            message = restored == 0 && errors.Count == 0
                ? "Este diario no contiene cambios reversibles."
                : $"Revertidos {restored} cambios." + (errors.Count > 0 ? $" Errores: {string.Join("; ", errors)}" : string.Empty);
            return restored > 0;
        }
        catch (Exception ex)
        {
            message = "No se pudo revertir: " + ex.Message;
            return false;
        }
    }

    private static (RegistryKey Root, string SubKey) SplitKey(string fullPath)
    {
        if (fullPath.StartsWith("HKEY_LOCAL_MACHINE", StringComparison.OrdinalIgnoreCase) ||
            fullPath.StartsWith("HKLM", StringComparison.OrdinalIgnoreCase))
        {
            int index = fullPath.IndexOf('\\');
            return (Registry.LocalMachine, index < 0 ? string.Empty : fullPath[(index + 1)..]);
        }

        if (fullPath.StartsWith("HKEY_CURRENT_USER", StringComparison.OrdinalIgnoreCase) ||
            fullPath.StartsWith("HKCU", StringComparison.OrdinalIgnoreCase))
        {
            int index = fullPath.IndexOf('\\');
            return (Registry.CurrentUser, index < 0 ? string.Empty : fullPath[(index + 1)..]);
        }

        return (Registry.LocalMachine, fullPath);
    }
}
