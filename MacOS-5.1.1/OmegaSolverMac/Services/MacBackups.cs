using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using OmegaSolver.Core;

namespace OmegaSolver.Services;

/// <summary>
/// Respaldo y reversión de TODO lo que la beta modifica (port de
/// RestorePointService/Journal de la V5): cada SaveAsync crea
/// Backups/&lt;yyyyMMdd_HHmmss&gt;_&lt;kind&gt;/ con archivos de texto legibles
/// (clave, comando original y valor a restaurar) + manifest.json con la lista
/// de acciones de reversión. RevertAllAsync aplica los manifests en orden
/// cronológico: defaults write, pmset -a (elevado) y restauración de archivos.
/// </summary>
public static class MacBackups
{
    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

    // Formas de acción registradas en el manifest.
    private const string ActionDefaults = "defaults-read";
    private const string ActionPmset = "pmset";
    private const string ActionFileCopy = "file-copy";

    private sealed record ManifestAction(
        string Action,
        string Domain = "",
        string Key = "",
        string Value = "",
        string Command = "",
        string Setting = "",
        string RelPath = "",
        string OriginalPath = "");

    private sealed record Manifest(
        string Id,
        DateTime CreatedAt,
        string Kind,
        string Description,
        List<ManifestAction> Actions);

    // ------------------------------------------------------------------ API

    /// <summary>
    /// Respaldo en ~/Library/Application Support/OmegaSolver/Backups/&lt;id&gt;/.
    /// Convención de claves de plainFiles: para "defaults-read" la clave es
    /// "&lt;domain&gt;|&lt;key&gt;|&lt;comando original&gt;"; para "pmset" es
    /// "&lt;setting&gt;|&lt;comando original&gt;". El VALOR del diccionario es
    /// siempre el valor a restaurar ("" significa eliminar la clave).
    /// </summary>
    public static Task<BackupEntry> SaveAsync(string kind, string description,
        IReadOnlyDictionary<string, string> plainFiles,
        IReadOnlyList<string> copyPaths,
        CancellationToken ct = default)
    {
        return Task.Run(() =>
        {
            OmegaLog.Write($"[MacBackups] SaveAsync inicio (kind={kind}, plain={plainFiles.Count}, copies={copyPaths.Count})");
            try
            {
                MacPaths.EnsureDirs();
                var createdAt = DateTime.Now;
                string id = createdAt.ToString("yyyyMMdd_HHmmss");
                string folder = Path.Combine(MacPaths.BackupsDir, id + "_" + Sanitize(kind));
                Directory.CreateDirectory(folder);

                var actions = new List<ManifestAction>();

                foreach (var (key, value) in plainFiles)
                {
                    string domain = "", subKey = key, command = "", setting = "";
                    if (kind == ActionDefaults)
                    {
                        var parts = key.Split('|', 3);
                        domain = parts[0];
                        subKey = parts.Length > 1 ? parts[1] : parts[0];
                        command = parts.Length > 2 ? parts[2] : $"defaults read {domain} {subKey}";
                    }
                    else if (kind == ActionPmset)
                    {
                        var parts = key.Split('|', 2);
                        setting = parts[0];
                        subKey = parts[0];
                        command = parts.Length > 1 ? parts[1] : "pmset -g custom";
                    }

                    actions.Add(new ManifestAction(
                        Action: kind switch
                        {
                            ActionDefaults => ActionDefaults,
                            ActionPmset => ActionPmset,
                            _ => kind
                        },
                        Domain: domain,
                        Key: subKey,
                        Value: value,
                        Command: command,
                        Setting: setting));

                    // Archivo de texto legible: cabecera de metadatos + valor a restaurar.
                    string fileName = UniqueFileName(folder, Sanitize(key) + ".txt");
                    var sb = new StringBuilder();
                    sb.AppendLine("# OmegaSolver backup (beta macOS)");
                    sb.AppendLine("# kind: " + kind);
                    sb.AppendLine("# clave: " + key);
                    sb.AppendLine("# comando original: " + command);
                    sb.AppendLine("# fecha: " + createdAt.ToString("yyyy-MM-dd HH:mm:ss"));
                    sb.AppendLine("# descripcion: " + description);
                    sb.AppendLine("# ---- VALOR A RESTAURAR ----");
                    sb.AppendLine(value);
                    File.WriteAllText(fileName, sb.ToString(), new UTF8Encoding(false));
                }

                string filesRoot = Path.Combine(folder, "files");
                foreach (string original in copyPaths)
                {
                    try
                    {
                        string rel = RelativeUnderHome(original);
                        string dest = Path.Combine(filesRoot, rel);
                        if (File.Exists(original))
                        {
                            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                            File.Copy(original, dest, overwrite: true);
                            actions.Add(new ManifestAction(ActionFileCopy, RelPath: rel, OriginalPath: original));
                        }
                        else if (Directory.Exists(original))
                        {
                            CopyDirectory(original, dest);
                            actions.Add(new ManifestAction(ActionFileCopy, RelPath: rel, OriginalPath: original));
                        }
                        else
                        {
                            OmegaLog.Write($"[MacBackups] copyPath inexistente, se omite: {original}");
                        }
                    }
                    catch (Exception ex)
                    {
                        OmegaLog.Exception($"MacBackups.SaveAsync(copy {original})", ex);
                    }
                }

                var manifest = new Manifest(id, createdAt, kind, description, actions);
                File.WriteAllText(Path.Combine(folder, "manifest.json"),
                    JsonSerializer.Serialize(manifest, JsonOpts), new UTF8Encoding(false));

                var entry = new BackupEntry(id, createdAt, kind, description, folder);
                OmegaLog.Write($"[MacBackups] SaveAsync fin: {folder} ({actions.Count} acciones)");
                return entry;
            }
            catch (Exception ex)
            {
                OmegaLog.Exception("MacBackups.SaveAsync", ex);
                return new BackupEntry("error", DateTime.UtcNow, kind, description, "");
            }
        }, ct);
    }

    public static Task<List<BackupEntry>> ListAsync()
    {
        return Task.Run(() =>
        {
            OmegaLog.Write("[MacBackups] ListAsync inicio");
            var entries = new List<BackupEntry>();
            try
            {
                if (Directory.Exists(MacPaths.BackupsDir))
                {
                    foreach (string folder in Directory.GetDirectories(MacPaths.BackupsDir).OrderBy(p => p, StringComparer.Ordinal))
                    {
                        try
                        {
                            string manifestPath = Path.Combine(folder, "manifest.json");
                            if (File.Exists(manifestPath))
                            {
                                var manifest = JsonSerializer.Deserialize<Manifest>(File.ReadAllText(manifestPath));
                                if (manifest is not null)
                                {
                                    entries.Add(new BackupEntry(manifest.Id, manifest.CreatedAt, manifest.Kind,
                                        manifest.Description, folder));
                                    continue;
                                }
                            }

                            // Sin manifest: se deduce del nombre de carpeta.
                            string name = Path.GetFileName(folder);
                            string id = name.Split('_').Length >= 2 ? name[..15] : name;
                            DateTime created = DateTime.TryParseExact(id, "yyyyMMdd_HHmmss",
                                CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt) ? dt : Directory.GetCreationTime(folder);
                            entries.Add(new BackupEntry(id, created, "", name, folder));
                        }
                        catch (Exception ex)
                        {
                            OmegaLog.Exception($"MacBackups.ListAsync({folder})", ex);
                        }
                    }
                }
                OmegaLog.Write($"[MacBackups] ListAsync fin: {entries.Count} respaldos");
                return entries;
            }
            catch (Exception ex)
            {
                OmegaLog.Exception("MacBackups.ListAsync", ex);
                return entries;
            }
        });
    }

    /// <summary>Revertir TODO con 1 clic (restaura defaults/pmset/archivos respaldados).</summary>
    public static async Task<OpResult> RevertAllAsync(IProgress<string>? progress = null, CancellationToken ct = default)
    {
        OmegaLog.Write("[MacBackups] RevertAllAsync inicio");
        try
        {
            var folders = Directory.Exists(MacPaths.BackupsDir)
                ? Directory.GetDirectories(MacPaths.BackupsDir).OrderBy(p => p, StringComparer.Ordinal).ToList()
                : new List<string>();

            if (folders.Count == 0)
            {
                OmegaLog.Write("[MacBackups] RevertAllAsync fin: sin respaldos");
                return new OpResult(false, MacLoc.L("Beta_Revert_Empty"));
            }

            int ok = 0, fail = 0, total = 0;

            foreach (string folder in folders)
            {
                ct.ThrowIfCancellationRequested();
                Manifest? manifest = null;
                try
                {
                    string manifestPath = Path.Combine(folder, "manifest.json");
                    if (File.Exists(manifestPath))
                        manifest = JsonSerializer.Deserialize<Manifest>(File.ReadAllText(manifestPath));
                }
                catch (Exception ex)
                {
                    OmegaLog.Exception($"MacBackups.RevertAllAsync(manifest {folder})", ex);
                }
                if (manifest is null) continue;

                var pmsetCommands = new List<string>();

                for (int i = 0; i < manifest.Actions.Count; i++)
                {
                    ct.ThrowIfCancellationRequested();
                    var action = manifest.Actions[i];
                    total++;
                    progress?.Report($"[{total}] {Path.GetFileName(folder)}: {action.Action}");
                    bool success;

                    try
                    {
                        switch (action.Action)
                        {
                            case ActionDefaults:
                                success = await RevertDefaultsAsync(action, ct).ConfigureAwait(false);
                                break;

                            case ActionPmset:
                                // Se agrupan en UNA llamada elevada por manifest.
                                pmsetCommands.Add($"pmset -a {MacShell.Quote(action.Setting)} {Tokenize(action.Value)}");
                                success = true;
                                break;

                            case ActionFileCopy:
                                success = RevertFileCopy(folder, action);
                                break;

                            default:
                                OmegaLog.Write($"[MacBackups] Accion desconocida '{action.Action}', se omite");
                                success = true; // no cuenta como fallo
                                break;
                        }
                    }
                    catch (Exception ex)
                    {
                        OmegaLog.Exception($"MacBackups.RevertAllAsync({action.Action})", ex);
                        success = false;
                    }

                    if (action.Action == ActionPmset)
                        continue; // se contabilizan tras el lote elevado

                    if (success) ok++; else fail++;
                }

                if (pmsetCommands.Count > 0)
                {
                    string batch = string.Join(" ; ", pmsetCommands);
                    OmegaLog.Write("[MacBackups] Revertiendo pmset (elevado): " + batch);
                    var r = await MacShell.RunElevatedAsync(batch, progress, ct, 120_000).ConfigureAwait(false);
                    if (r.Success) ok += pmsetCommands.Count;
                    else { fail += pmsetCommands.Count; OmegaLog.Write($"[MacBackups] pmset fallo ({r.ExitCode}): {r.Output.Trim()}"); }
                }
            }

            OmegaLog.Write($"[MacBackups] RevertAllAsync fin: ok={ok}, fallos={fail}");
            if (total == 0)
                return new OpResult(false, MacLoc.L("Beta_Revert_Empty"));
            if (fail == 0)
                return new OpResult(true, MacLoc.L("Beta_Revert_Ok") + $" ({ok})");
            return new OpResult(false,
                SvcUtil.L3($"Revertidos {ok}, fallidos {fail}. Revisa el log beta.",
                           $"Reverted {ok}, failed {fail}. Check the beta log.",
                           $"Revertidos {ok}, com falha {fail}. Veja o log beta."));
        }
        catch (OperationCanceledException)
        {
            OmegaLog.Write("[MacBackups] RevertAllAsync cancelado");
            return new OpResult(false, MacLoc.L("Run_Cancel"));
        }
        catch (Exception ex)
        {
            OmegaLog.Exception("MacBackups.RevertAllAsync", ex);
            return new OpResult(false, ex.Message);
        }
    }

    // ------------------------------------------------------------- reversion

    private static async Task<bool> RevertDefaultsAsync(ManifestAction action, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(action.Domain) || string.IsNullOrWhiteSpace(action.Key))
            return false;

        ShellResult r;
        if (string.IsNullOrEmpty(action.Value))
        {
            // Venía vacío: la clave se eliminó; se restaura eliminándola.
            r = await MacShell.RunAsync($"defaults delete {MacShell.Quote(action.Domain)} {MacShell.Quote(action.Key)}", null, ct, 15_000).ConfigureAwait(false);
            bool ok = r.Success || r.Output.Contains("does not exist", StringComparison.OrdinalIgnoreCase);
            OmegaLog.Write($"[MacBackups] defaults delete {action.Domain} {action.Key}: ok={ok}");
            return ok;
        }

        string token = Tokenize(action.Value);
        r = await MacShell.RunAsync($"defaults write {MacShell.Quote(action.Domain)} {MacShell.Quote(action.Key)} {token}", null, ct, 15_000).ConfigureAwait(false);
        OmegaLog.Write($"[MacBackups] defaults write {action.Domain} {action.Key}: ok={r.Success}");
        return r.Success;
    }

    private static bool RevertFileCopy(string folder, ManifestAction action)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(action.OriginalPath) || string.IsNullOrWhiteSpace(action.RelPath))
                return false;
            string source = Path.Combine(folder, "files", action.RelPath);
            if (!File.Exists(source))
            {
                OmegaLog.Write($"[MacBackups] Copia de respaldo ausente: {source}");
                return false;
            }
            string? destDir = Path.GetDirectoryName(action.OriginalPath);
            if (!string.IsNullOrEmpty(destDir)) Directory.CreateDirectory(destDir);
            File.Copy(source, action.OriginalPath, overwrite: true);
            OmegaLog.Write($"[MacBackups] Archivo restaurado: {action.OriginalPath}");
            return true;
        }
        catch (Exception ex)
        {
            OmegaLog.Exception($"MacBackups.RevertFileCopy({action.OriginalPath})", ex);
            return false;
        }
    }

    // ------------------------------------------------------------- utilidades

    /// <summary>Números y booleanos en crudo; texto entre comillas seguras.</summary>
    private static string Tokenize(string value)
    {
        string v = value?.Trim() ?? "";
        if (v.Length == 0) return "''";
        if (Regex.IsMatch(v, @"^-?\d+$") ||
            Regex.IsMatch(v, @"^(true|false|yes|no)$", RegexOptions.IgnoreCase))
            return v;
        return MacShell.Quote(v);
    }

    private static string Sanitize(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var sb = new StringBuilder(name.Length);
        foreach (char c in name)
            sb.Append(Array.IndexOf(invalid, c) >= 0 || c == '|' || c == '/' || c == '\\' ? '_' : c);
        string result = sb.ToString().Trim();
        return result.Length == 0 ? "valor" : result;
    }

    private static string UniqueFileName(string folder, string fileName)
    {
        string path = Path.Combine(folder, fileName);
        if (!File.Exists(path)) return path;
        string stem = Path.GetFileNameWithoutExtension(fileName);
        string ext = Path.GetExtension(fileName);
        for (int i = 2; i < 1000; i++)
        {
            path = Path.Combine(folder, $"{stem}_{i}{ext}");
            if (!File.Exists(path)) return path;
        }
        return Path.Combine(folder, $"{stem}_{Guid.NewGuid():N}{ext}");
    }

    /// <summary>Ruta relativa bajo $HOME (o bajo la raíz si vive fuera).</summary>
    private static string RelativeUnderHome(string path)
    {
        try
        {
            string full = Path.GetFullPath(path).TrimEnd('/', '\\');
            string home = MacPaths.Home.TrimEnd('/', '\\');
            if (full.StartsWith(home + '/', StringComparison.Ordinal))
                return full[(home.Length + 1)..];
            return full.TrimStart('/', '\\');
        }
        catch
        {
            return Path.GetFileName(path);
        }
    }

    private static void CopyDirectory(string source, string dest)
    {
        Directory.CreateDirectory(dest);
        foreach (string file in Directory.GetFiles(source))
            File.Copy(file, Path.Combine(dest, Path.GetFileName(file)), overwrite: true);
        foreach (string dir in Directory.GetDirectories(source))
            CopyDirectory(dir, Path.Combine(dest, Path.GetFileName(dir)));
    }
}
