using System.IO;
using OmegaSolver.Core;

namespace OmegaSolver.Modules.Cleanup;

public sealed class CleanupReport
{
    public long BytesFreed { get; set; }
    public int FilesDeleted { get; set; }
    public int FilesSkipped { get; set; }
    public int DirectoriesDeleted { get; set; }
    public bool Cancelled { get; set; }
    public List<string> Targets { get; } = new();
    public List<string> Errors { get; } = new();
}

public static class CleanupEngine
{
    // Se recorre a mano: con RecurseSubdirectories .NET puede entrar en
    // junctions y borrar fuera de la carpeta objetivo.
    private static readonly EnumerationOptions FlatEnumeration = new()
    {
        RecurseSubdirectories = false,
        IgnoreInaccessible = true,
        AttributesToSkip = 0,          // incluye ocultos y de sistema (UTF-16 logs, etc.)
        ReturnSpecialDirectories = false,
        MatchType = MatchType.Simple
    };

    public static async Task<CleanupReport> RunAsync(
        IEnumerable<CleanupTarget> targets,
        IProgress<string>? progress,
        CancellationToken cancellationToken)
    {
        var report = new CleanupReport();

        foreach (CleanupTarget target in targets)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                await Task.Run(() => CleanTarget(target, report, progress, cancellationToken), cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                report.Cancelled = true;
                break;
            }
            catch (Exception ex)
            {
                report.Errors.Add($"{target.Label}: {ex.Message}");
                Log.Write($"Error limpiando {target.Path}: {ex.Message}");
            }
        }

        return report;
    }

    public static Task<(long Bytes, int Files)> MeasureAsync(
        IEnumerable<CleanupTarget> targets,
        CancellationToken cancellationToken)
    {
        return Task.Run(() =>
        {
            long bytes = 0;
            int files = 0;

            foreach (CleanupTarget target in targets)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var directory = new DirectoryInfo(target.Path);
                if (!directory.Exists) continue;

                var allDirs = new List<DirectoryInfo>();
                foreach (FileInfo file in EnumerateFiles(directory, allDirs, cancellationToken))
                {
                    try
                    {
                        bytes += file.Length;
                        files++;
                    }
                    catch
                    {
                        // Archivo inaccesible: se ignora en la medicion.
                    }
                }
            }

            return (bytes, files);
        }, cancellationToken);
    }

    public static bool FlushDns() => NativeMethods.FlushDns();

    public static bool EmptyRecycleBin() => NativeMethods.EmptyRecycleBin();

    private static void CleanTarget(
        CleanupTarget target,
        CleanupReport report,
        IProgress<string>? progress,
        CancellationToken cancellationToken)
    {
        var directory = new DirectoryInfo(target.Path);
        if (!directory.Exists) return;

        report.Targets.Add(target.Label);
        var allDirs = new List<DirectoryInfo>();
        int processed = 0;

        foreach (FileInfo file in EnumerateFiles(directory, allDirs, cancellationToken))
        {
            if (TryDeleteFile(file, out long length))
            {
                report.FilesDeleted++;
                report.BytesFreed += length;
            }
            else
            {
                report.FilesSkipped++;
            }

            processed++;
            if (processed % 250 == 0)
                progress?.Report($"{target.Label}: {report.FilesDeleted} archivos, {Humanize.Bytes(report.BytesFreed)}...");
        }

        // De lo mas profundo hacia arriba; solo se borran si quedaron vacios.
        foreach (DirectoryInfo subdirectory in allDirs
                     .OrderByDescending(d => d.FullName.Count(c => c == '\\')))
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                if (!subdirectory.Exists) continue;
                if (subdirectory.EnumerateFileSystemInfos().Any()) continue;
                subdirectory.Delete(recursive: false);
                report.DirectoriesDeleted++;
            }
            catch
            {
                // Directorio con archivos en uso: se deja para la proxima.
            }
        }

        progress?.Report($"{target.Label}: {report.FilesDeleted} archivos, {Humanize.Bytes(report.BytesFreed)}.");
    }

    private static IEnumerable<FileInfo> EnumerateFiles(
        DirectoryInfo root,
        List<DirectoryInfo> allDirectories,
        CancellationToken cancellationToken)
    {
        var stack = new Stack<DirectoryInfo>();
        stack.Push(root);

        while (stack.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            DirectoryInfo current = stack.Pop();

            FileSystemInfo[] entries;
            try { entries = current.GetFileSystemInfos("*", FlatEnumeration); }
            catch
            {
                // Sin permiso para listar: se omite la carpeta.
                continue;
            }

            foreach (FileSystemInfo entry in entries)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (Protected(entry.FullName)) continue;

                FileInfo? file = null;
                DirectoryInfo? subdirectory = null;
                try
                {
                    if ((entry.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                    file = entry as FileInfo;
                    if (file is null) subdirectory = entry as DirectoryInfo;
                }
                catch
                {
                    // Entrada que desaparecio durante el recorrido.
                    continue;
                }

                if (subdirectory is not null)
                {
                    allDirectories.Add(subdirectory);
                    stack.Push(subdirectory);
                }
                else if (file is not null)
                {
                    yield return file;
                }
            }
        }
    }

    private static bool TryDeleteFile(FileInfo file, out long length)
    {
        length = 0;
        for (int attempt = 0; attempt < 2; attempt++)
        {
            try
            {
                length = file.Length;
                if ((file.Attributes & FileAttributes.ReadOnly) != 0)
                    file.Attributes &= ~FileAttributes.ReadOnly;
                file.Delete();
                return true;
            }
            catch (IOException)
            {
                if (attempt == 1) return false;
                Thread.Sleep(40);
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
            catch
            {
                return false;
            }
        }

        return false;
    }

    private static bool Protected(string path)
    {
        try
        {
            string normalized = path.ToLowerInvariant();
            string temp = Path.GetTempPath().TrimEnd('\\').ToLowerInvariant();

            // La publicacion de archivo unico extrae el runtime aqui; borrarlo
            // mientras la app corre la dejaria sin ficheros.
            if (normalized.StartsWith(temp + "\\.net", StringComparison.Ordinal)) return true;
            if (normalized.Contains("\\.net\\", StringComparison.Ordinal)) return true;
            if (normalized.Contains("\\omegasolver", StringComparison.Ordinal)) return true;
            if (normalized.Contains("\\omega-", StringComparison.Ordinal)) return true;
            return false;
        }
        catch
        {
            return true;
        }
    }
}
