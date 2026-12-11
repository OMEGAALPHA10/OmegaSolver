using System.Globalization;
using System.Text;
using System.Text.Json;
using OmegaSolver.Core;

namespace OmegaSolver.Services;

/// <summary>
/// Respaldo y reversion de TODO lo que la beta modifica (port de
/// RestorePointService/Journal de la V5 y de MacBackups de la beta macOS):
/// cada SaveAsync crea Backups/&lt;yyyyMMdd_HHmmss&gt;_&lt;kind&gt;/ con
/// manifest.json (acciones de reversion), copies of copied files under files/
/// y un TXT legible. RevertAllAsync aplica los manifests en orden cronologico:
/// comandos de restauracion (elevados si lo fueron al aplicar) y archivos.
/// </summary>
public static class LinuxBackups
{
    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

    private const string ActionCommand = "cmd";
    private const string ActionFileCopy = "file-copy";

    /// <summary>Comando que deshace un cambio (con flag de si se aplico elevado).</summary>
    public sealed record RestoreAction(string Description, string RestoreCommand, bool Elevated);

    private sealed record ManifestAction(
        string Action,
        string Description = "",
        string Command = "",
        bool Elevated = false,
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
    /// Respaldo en ~/.local/share/OmegaSolver/Backups/&lt;id&gt;/. Los comandos se
    /// ejecutan para DESHACER (no para repetir) el cambio. copyPaths se copia a files/.
    /// </summary>
    public static Task<BackupEntry> SaveAsync(string kind, string description,
        IReadOnlyList<RestoreAction> commands,
        IReadOnlyList<string> copyPaths,
        CancellationToken ct = default)
    {
        return Task.Run(() =>
        {
            OmegaLog.Write($"[LinuxBackups] SaveAsync inicio (kind={kind}, cmds={commands.Count}, copies={copyPaths.Count})");
            try
            {
                LinuxPaths.EnsureDirs();
                var createdAt = DateTime.Now;
                string id = createdAt.ToString("yyyyMMdd_HHmmss");
                string folder = Path.Combine(LinuxPaths.BackupsDir, id + "_" + Sanitize(kind));
                Directory.CreateDirectory(folder);

                var actions = new List<ManifestAction>();

                foreach (var cmd in commands)
                {
                    actions.Add(new ManifestAction(
                        Action: ActionCommand,
                        Description: cmd.Description,
                        Command: cmd.RestoreCommand,
                        Elevated: cmd.Elevated));
                }

                foreach (string originalPath in copyPaths)
                {
                    try
                    {
                        if (string.IsNullOrWhiteSpace(originalPath) || !File.Exists(originalPath)) continue;
                        string rel = RelativeUnderHome(originalPath);
                        string safeName = UniqueFileName(Path.Combine(folder, "files"), Sanitize(rel.Replace('/', '_')));
                        Directory.CreateDirectory(Path.GetDirectoryName(safeName)!);
                        File.Copy(originalPath, safeName, overwrite: true);
                        actions.Add(new ManifestAction(
                            Action: ActionFileCopy,
                            Description: "archivo respaldado: " + rel,
                            RelPath: Path.GetRelativePath(Path.Combine(folder, "files"), safeName),
                            OriginalPath: originalPath));
                    }
                    catch (Exception ex)
                    {
                        OmegaLog.Exception($"LinuxBackups.SaveAsync(copy {originalPath})", ex);
                    }
                }

                var manifest = new Manifest(id, createdAt, kind, description, actions);
                File.WriteAllText(Path.Combine(folder, "manifest.json"),
                    JsonSerializer.Serialize(manifest, JsonOpts), new UTF8Encoding(false));

                // TXT legible para el tester.
                var sb = new StringBuilder();
                sb.AppendLine("OMEGASOLVER BETA LINUX - RESPALDO REVERSIBLE");
                sb.AppendLine("ID: " + id);
                sb.AppendLine("Tipo: " + kind);
                sb.AppendLine("Descripcion: " + description);
                sb.AppendLine("Fecha: " + createdAt.ToString("yyyy-MM-dd HH:mm:ss"));
                sb.AppendLine();
                foreach (var a in actions)
                {
                    sb.AppendLine("- [" + a.Action + "] " + a.Description);
                    if (a.Action == ActionCommand)
                        sb.AppendLine("  deshacer con: " + a.Command + (a.Elevated ? "  (elevado)" : ""));
                    if (a.Action == ActionFileCopy)
                        sb.AppendLine("  restaurar desde: files/" + a.RelPath + " -> " + a.OriginalPath);
                }
                File.WriteAllText(Path.Combine(folder, "info.txt"), sb.ToString(), new UTF8Encoding(false));

                var entry = new BackupEntry(manifest.Id, manifest.CreatedAt, manifest.Kind, manifest.Description, folder);
                OmegaLog.Write($"[LinuxBackups] SaveAsync fin: {folder} ({actions.Count} acciones)");
                return entry;
            }
            catch (Exception ex)
            {
                OmegaLog.Exception("LinuxBackups.SaveAsync", ex);
                throw;
            }
        }, ct);
    }

    /// <summary>Lista de respaldos (chronologica) para la tarjeta "Cambios reversibles".</summary>
    public static Task<List<BackupEntry>> ListAsync()
    {
        return Task.Run(() =>
        {
            OmegaLog.Write("[LinuxBackups] ListAsync inicio");
            var entries = new List<BackupEntry>();
            try
            {
                if (Directory.Exists(LinuxPaths.BackupsDir))
                {
                    foreach (string folder in Directory.GetDirectories(LinuxPaths.BackupsDir).OrderBy(p => p, StringComparer.Ordinal))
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
                            OmegaLog.Exception($"LinuxBackups.ListAsync({folder})", ex);
                        }
                    }
                }
                OmegaLog.Write($"[LinuxBackups] ListAsync fin: {entries.Count} respaldos");
                return entries;
            }
            catch (Exception ex)
            {
                OmegaLog.Exception("LinuxBackups.ListAsync", ex);
                return entries;
            }
        });
    }

    /// <summary>Revertir TODO con 1 clic (ejecuta comandos de deshacer y restaura archivos).</summary>
    public static async Task<OpResult> RevertAllAsync(IProgress<string>? progress = null, CancellationToken ct = default)
    {
        OmegaLog.Write("[LinuxBackups] RevertAllAsync inicio");
        try
        {
            var folders = Directory.Exists(LinuxPaths.BackupsDir)
                ? Directory.GetDirectories(LinuxPaths.BackupsDir).OrderBy(p => p, StringComparer.Ordinal).ToList()
                : new List<string>();

            if (folders.Count == 0)
            {
                OmegaLog.Write("[LinuxBackups] RevertAllAsync fin: sin respaldos");
                return new OpResult(false, LinuxLoc.L("Beta_Revert_Empty"));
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
                    OmegaLog.Exception($"LinuxBackups.RevertAllAsync(manifest {folder})", ex);
                }
                if (manifest is null) continue;

                foreach (var action in manifest.Actions)
                {
                    ct.ThrowIfCancellationRequested();
                    total++;
                    progress?.Report($"[{total}] {Path.GetFileName(folder)}: {action.Description}");

                    bool success = action.Action switch
                    {
                        ActionCommand => await RevertCommandAsync(action, ct).ConfigureAwait(false),
                        ActionFileCopy => RevertFileCopy(folder, action),
                        _ => false
                    };

                    if (success) ok++; else fail++;
                }

                // Manifest aplicado: se renombra para no re-aplicarlo.
                try
                {
                    string marker = Path.Combine(folder, "applied.marker");
                    if (!File.Exists(marker)) File.WriteAllText(marker, DateTime.UtcNow.ToString("o"));
                }
                catch { }
            }

            string msg = SvcUtil.L3(
                $"Revertidos {ok}, fallidos {fail}. Revisa el log beta.",
                $"Reverted {ok}, failed {fail}. Check the beta log.",
                $"Revertidos {ok}, falhas {fail}. Veja o log beta.");
            OmegaLog.Write($"[LinuxBackups] RevertAllAsync fin: ok={ok}, fail={fail}");
            return new OpResult(fail == 0, msg);
        }
        catch (OperationCanceledException)
        {
            OmegaLog.Write("[LinuxBackups] RevertAllAsync cancelado");
            return new OpResult(false, LinuxLoc.L("Run_Cancel"));
        }
        catch (Exception ex)
        {
            OmegaLog.Exception("LinuxBackups.RevertAllAsync", ex);
            return new OpResult(false, ex.Message);
        }
    }

    // ------------------------------------------------------------- acciones

    private static async Task<bool> RevertCommandAsync(ManifestAction action, CancellationToken ct)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(action.Command)) return false;
            var r = action.Elevated
                ? await LinuxShell.RunElevatedAsync(action.Command, null, ct, 120_000).ConfigureAwait(false)
                : await LinuxShell.RunAsync(action.Command, null, ct, 60_000).ConfigureAwait(false);
            OmegaLog.Write($"[LinuxBackups] cmd revert ok={r.Success}: {action.Command}");
            return r.Success;
        }
        catch (Exception ex)
        {
            OmegaLog.Exception($"LinuxBackups.RevertCommand({action.Command})", ex);
            return false;
        }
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
                OmegaLog.Write($"[LinuxBackups] Copia de respaldo ausente: {source}");
                return false;
            }
            string? destDir = Path.GetDirectoryName(action.OriginalPath);
            if (!string.IsNullOrEmpty(destDir)) Directory.CreateDirectory(destDir);
            File.Copy(source, action.OriginalPath, overwrite: true);
            OmegaLog.Write($"[LinuxBackups] Archivo restaurado: {action.OriginalPath}");
            return true;
        }
        catch (Exception ex)
        {
            OmegaLog.Exception($"LinuxBackups.RevertFileCopy({action.OriginalPath})", ex);
            return false;
        }
    }

    // ------------------------------------------------------------- utilidades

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
        Directory.CreateDirectory(folder);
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

    /// <summary>Ruta relativa bajo $HOME (o bajo la raiz si vive fuera).</summary>
    private static string RelativeUnderHome(string path)
    {
        try
        {
            string full = Path.GetFullPath(path).TrimEnd('/', '\\');
            string home = LinuxPaths.Home.TrimEnd('/', '\\');
            if (full.StartsWith(home + '/', StringComparison.Ordinal))
                return full[(home.Length + 1)..];
            return full.TrimStart('/', '\\');
        }
        catch
        {
            return Path.GetFileName(path);
        }
    }
}
