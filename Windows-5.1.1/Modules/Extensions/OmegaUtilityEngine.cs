using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Win32;
using Omega.Extensions.Host;
using OmegaSolver.Core;

namespace OmegaSolver.Modules.Extensions;

/// <summary>
/// Motor de tweaks de OmegaUtility (CAPA 2 de la spec: la seguridad vive en el host).
/// Flujo obligatorio: Plan → Preview(diff) → Snapshot → Apply → Verify → (Rollback) → Report.
/// Los tweaks son datos: se leen del catalogo FIRMADO de la extension.
/// </summary>
public static class OmegaUtilityEngine
{
    public const string ExtensionId = "omega.utility";

    // ---------- modelo del catalogo ----------

    public sealed class Catalog
    {
        [JsonPropertyName("catalogVersion")] public int CatalogVersion { get; set; }
        [JsonPropertyName("tweaks")] public List<Tweak> Tweaks { get; set; } = new();
    }

    public sealed class Tweak
    {
        [JsonPropertyName("id")] public string Id { get; set; } = "";
        [JsonPropertyName("categoria")] public string Categoria { get; set; } = "";
        [JsonPropertyName("riesgo")] public string Riesgo { get; set; } = "seguro";
        [JsonPropertyName("requiereElevacion")] public bool RequiereElevacion { get; set; }
        [JsonPropertyName("requiereReinicio")] public bool RequiereReinicio { get; set; }
        [JsonPropertyName("titulo")] public Dictionary<string, string> Titulo { get; set; } = new();
        [JsonPropertyName("descripcion")] public Dictionary<string, string> Descripcion { get; set; } = new();
        [JsonPropertyName("aplicar")] public List<Op> Aplicar { get; set; } = new();
        [JsonPropertyName("revertir")] public List<Op> Revertir { get; set; } = new();
        [JsonPropertyName("verificar")] public List<Op> Verificar { get; set; } = new();
        [JsonPropertyName("referencia")] public string Referencia { get; set; } = "";
    }

    public sealed class Op
    {
        [JsonPropertyName("hive")] public string Hive { get; set; } = "";
        [JsonPropertyName("ruta")] public string Ruta { get; set; } = "";
        [JsonPropertyName("valor")] public string Valor { get; set; } = "";
        [JsonPropertyName("tipoDato")] public string TipoDato { get; set; } = "DWORD";
        [JsonPropertyName("dato")] public JsonElement Dato { get; set; }
        [JsonPropertyName("restaurarOriginal")] public bool RestaurarOriginal { get; set; }
        [JsonPropertyName("porDefecto")] public JsonElement PorDefecto { get; set; }
        [JsonPropertyName("tipo")] public string Tipo { get; set; } = "registro";
        [JsonPropertyName("comando")] public string Comando { get; set; } = "";
        [JsonPropertyName("argumentos")] public string Argumentos { get; set; } = "";
        [JsonPropertyName("esperadoExit")] public int? EsperadoExit { get; set; }
        [JsonPropertyName("esperado")] public JsonElement Esperado { get; set; }
        [JsonPropertyName("rutaArchivo")] public string RutaArchivo { get; set; } = "";
        [JsonPropertyName("debeExistir")] public bool DebeExistir { get; set; }
    }

    private static Catalog? _catalog;
    private static string _catalogFolder = "";

    /// <summary>Catalogo del manifiesto cargado por el HQ (verificado con firma + hash). Nunca lanza.</summary>
    public static Catalog? LoadCatalog()
    {
        if (_catalog is not null) return _catalog;
        try
        {
            var ext = OmegaHQ.LoadedExtensions.FirstOrDefault(e => e.Manifest.Id == ExtensionId);
            if (ext is null) return null;
            var catalogPath = Path.Combine(ext.Folder, ext.Manifest.CatalogFile.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(catalogPath)) return null;
            _catalog = JsonSerializer.Deserialize<Catalog>(File.ReadAllText(catalogPath));
            _catalogFolder = ext.Folder;
            return _catalog;
        }
        catch (Exception ex)
        {
            Log.Write("[OmegaUtility][ERROR] catalogo: " + ex.Message);
            return null;
        }
    }

    public static string Title(Tweak t)
    {
        var lang = Loc.Language.ToLowerInvariant();
        return t.Titulo.TryGetValue(lang, out var v) && v.Length > 0 ? v
            : t.Titulo.TryGetValue("es", out var es) ? es : t.Id;
    }

    public static string Description(Tweak t)
    {
        var lang = Loc.Language.ToLowerInvariant();
        return t.Descripcion.TryGetValue(lang, out var v) && v.Length > 0 ? v
            : t.Descripcion.TryGetValue("es", out var es) ? es : "";
    }

    // ---------- registro: helpers ----------

    private static RegistryKey Base(string hive) =>
        hive.Equals("HKLM", StringComparison.OrdinalIgnoreCase)
            ? RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64)
            : RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64);

    private static (bool Existe, object? Valor) ReadValue(Op op)
    {
        try
        {
            using var root = Base(op.Hive);
            using var key = root.OpenSubKey(op.Ruta);
            if (key is null) return (false, null);
            var value = key.GetValue(op.Valor);
            return (value is not null, value);
        }
        catch { return (false, null); }
    }

    private static void WriteValue(Op op)
    {
        using var root = Base(op.Hive);
        using var key = root.CreateSubKey(op.Ruta, writable: true);
        if (op.TipoDato.Equals("SZ", StringComparison.OrdinalIgnoreCase))
            key.SetValue(op.Valor, JsonString(op.Dato, op), RegistryValueKind.String);
        else
            key.SetValue(op.Valor, JsonInt(op.Dato, op), RegistryValueKind.DWord);
    }

    private static void DeleteValueSafe(Op op)
    {
        using var root = Base(op.Hive);
        using var key = root.OpenSubKey(op.Ruta, writable: true);
        if (key is not null && key.GetValue(op.Valor) is not null)
            key.DeleteValue(op.Valor, throwOnMissingValue: false);
    }

    private static object JsonInt(JsonElement el, Op op) =>
        el.ValueKind switch
        {
            JsonValueKind.Number => el.TryGetInt32(out var i) ? i
                : el.TryGetUInt32(out var u) ? u : 0,
            JsonValueKind.String => int.Parse(el.GetString() ?? "0", CultureInfo.InvariantCulture),
            _ => op.PorDefecto.ValueKind == JsonValueKind.Number ? op.PorDefecto.GetInt32() : 0
        };

    private static string JsonString(JsonElement el, Op op) =>
        el.ValueKind == JsonValueKind.String ? (el.GetString() ?? "") : el.GetRawText();

    /// <summary>Valor esperado como texto, soportando DWORD con signo y sin signo (uint).</summary>
    private static string ExpectedString(JsonElement el) =>
        el.ValueKind == JsonValueKind.Number
            ? el.TryGetInt32(out var i) ? i.ToString(CultureInfo.InvariantCulture)
              : el.TryGetUInt32(out var u) ? u.ToString(CultureInfo.InvariantCulture) : ""
            : el.GetString() ?? "";

    // ---------- flujo principal ----------

    /// <summary>Diff valor actual → nuevo para uno o todos los tweaks (Vista previa / CLI).</summary>
    public static List<string> PlanReport(string onlyId)
    {
        var lines = new List<string>();
        var catalog = LoadCatalog();
        if (catalog is null)
        {
            lines.Add("OmegaUtility no esta instalada (o su catalogo no se pudo cargar).");
            return lines;
        }
        foreach (var t in catalog.Tweaks)
        {
            if (onlyId.Length > 0 && t.Id != onlyId) continue;
            lines.Add($"[{t.Riesgo.ToUpperInvariant()}] {t.Id} — {Title(t)}");
            foreach (var op in t.Aplicar)
            {
                if (op.Tipo == "registro")
                {
                    var (existe, valor) = ReadValue(op);
                    var nuevo = op.TipoDato.Equals("SZ", StringComparison.OrdinalIgnoreCase)
                        ? JsonString(op.Dato, op) : JsonInt(op.Dato, op).ToString();
                    lines.Add($"   {(existe ? valor?.ToString() : "(no existe)")}  ->  {op.Hive}\\{op.Ruta}\\{op.Valor} = {nuevo}");
                }
                else if (op.Tipo == "comando")
                    lines.Add($"   comando: {op.Comando} {op.Argumentos}");
                else if (op.Tipo == "archivo")
                    lines.Add($"   archivo: {op.RutaArchivo} (debeExistir={op.DebeExistir})");
            }
        }
        if (lines.Count == 0) lines.Add("Sin tweaks que mostrar (id desconocido?): " + onlyId);
        return lines;
    }

    /// <summary>Aplica una lista de tweaks con el flujo completo. Devuelve el reporte.</summary>
    public static List<string> Apply(IEnumerable<string> ids)
    {
        var report = new List<string>();
        var catalog = LoadCatalog();
        if (catalog is null) { report.Add("Catalogo no disponible."); return report; }

        var selected = catalog.Tweaks.Where(t => ids.Contains(t.Id)).ToList();
        if (selected.Count == 0) { report.Add("Ningun tweak seleccionado."); return report; }

        // PERFIL EMPRESA: dominio detectado -> bloquear riesgo avanzado (spec §8).
        bool domainLike = !string.Equals(Environment.UserDomainName, Environment.MachineName, StringComparison.OrdinalIgnoreCase);
        if (domainLike)
        {
            var risky = selected.Where(t => t.Riesgo == "avanzado").ToList();
            foreach (var t in risky) selected.Remove(t);
            if (risky.Count > 0)
                report.Add("PERFIL EMPRESA detectado: se bloquearon " + risky.Count + " tweak(s) avanzado(s).");
        }

        // 1. SNAPSHOT: estado original de cada destino.
        var stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        var backupDir = SandboxDir("Backups");
        Directory.CreateDirectory(backupDir);
        var snapshotPath = Path.Combine(backupDir, "apply_" + stamp + ".json");
        var snapshot = new Dictionary<string, List<SnapshotEntry>>();
        foreach (var t in selected)
        {
            var entries = new List<SnapshotEntry>();
            foreach (var op in t.Aplicar.Where(o => o.Tipo == "registro"))
            {
                var (existe, valor) = ReadValue(op);
                entries.Add(new SnapshotEntry
                {
                    Hive = op.Hive, Ruta = op.Ruta, Valor = op.Valor,
                    Existe = existe, ValorOriginal = valor?.ToString() ?? ""
                });
            }
            snapshot[t.Id] = entries;
        }
        File.WriteAllText(snapshotPath, JsonSerializer.Serialize(snapshot, new JsonSerializerOptions { WriteIndented = true }));
        report.Add($"Snapshot guardado: {Path.GetFileName(snapshotPath)} ({selected.Count} tweaks)");

        // 2. APPLY.
        var applied = new List<Tweak>();
        var failed = new List<(Tweak T, string Error)>();
        foreach (var t in selected)
        {
            try
            {
                foreach (var op in t.Aplicar)
                {
                    if (op.Tipo == "registro") WriteValue(op);
                    else if (op.Tipo == "comando")
                    {
                        RunCmd(op.Comando, op.Argumentos);
                    }
                }
                applied.Add(t);
            }
            catch (Exception ex)
            {
                failed.Add((t, ex.Message));
            }
        }

        // 3. VERIFY (post-check de salud).
        var verifyFailed = new List<Tweak>();
        foreach (var t in applied)
        {
            foreach (var op in t.Verificar)
            {
                if (op.Tipo == "registro")
                {
                    var (existe, valor) = ReadValue(op);
                    var expected = ExpectedString(op.Esperado);
                    var actual = valor?.ToString() ?? "";
                    bool ok;
                    if (op.TipoDato.Equals("SZ", StringComparison.OrdinalIgnoreCase))
                        ok = actual == expected;
                    else
                        ok = long.TryParse(actual, out var a) && long.TryParse(expected, out var e) && a == e;
                    if (!ok) { verifyFailed.Add(t); break; }
                }
                else if (op.Tipo == "archivo")
                {
                    bool exists = File.Exists(op.RutaArchivo);
                    if (exists != op.DebeExistir) { verifyFailed.Add(t); break; }
                }
                else if (op.Tipo == "comando")
                {
                    var (exit, _) = RunCmd(op.Comando, op.Argumentos);
                    if (op.EsperadoExit is int want && exit != want) { verifyFailed.Add(t); break; }
                }
            }
        }

        // 4. ROLLBACK automatico si algo fallo (espec: nada de "aplique 30 y 2 a medias").
        if (failed.Count > 0 || verifyFailed.Count > 0)
        {
            report.Add("FALLOS DETECTADOS: " + failed.Count + " al aplicar, " + verifyFailed.Count + " en verificacion. ROLLBACK automatico...");
            var badTweaks = failed.Select(f => f.T).Union(verifyFailed);
            foreach (var t in badTweaks)
            {
                // Revertir ops de comando del tweak (ej. hibernacion) antes del snapshot de registro.
                foreach (var op in t.Revertir.Where(o => o.Tipo == "comando"))
                    RunCmd(op.Comando, op.Argumentos);
            }
            var badIds = failed.Select(f => f.T.Id).Union(verifyFailed.Select(v => v.Id)).ToHashSet();
            RollbackSnapshot(snapshotPath, report, badIds);
            foreach (var f in failed) report.Add($"  fallo al aplicar {f.T.Id}: {f.Error}");
            foreach (var v in verifyFailed) report.Add($"  post-check fallo: {v.Id} (estado revertido)");
        }
        else
        {
            report.Add($"APLICADOS y VERIFICADOS: {applied.Count} tweak(s).");
            foreach (var t in applied)
            {
                string extra = t.RequiereReinicio ? " (requiere reinicio)" : "";
                report.Add($"  [OK] {t.Id} — {Title(t)}{extra}");
            }
            report.Add("Para deshacer: GUI 'Revertir ultimo' o CLI --utility-revert.");
        }

        Audit("apply", snapshotPath, applied.Select(a => a.Id), report);
        return report;
    }

    /// <summary>Revierte el snapshot mas reciente (o uno dado). badIds vacio = revertir todo.</summary>
    /// <summary>Alias usado por la CLI (--utility-apply).</summary>
    public static List<string> ApplyFromCli(IEnumerable<string> ids) => Apply(ids);

    public static List<string> RevertLast()
    {
        var report = new List<string>();
        var backupDir = SandboxDir("Backups");
        var latest = Directory.Exists(backupDir)
            ? Directory.GetFiles(backupDir, "apply_*.json").OrderBy(f => f).LastOrDefault()
            : null;
        if (latest is null) { report.Add("No hay snapshots para revertir."); return report; }
        report.Add("Revirtiendo: " + Path.GetFileName(latest));
        RollbackSnapshot(latest, report, new HashSet<string>());
        Audit("revert", latest, Array.Empty<string>(), report);
        return report;
    }

    private static void RollbackSnapshot(string snapshotPath, List<string> report, HashSet<string> onlyIds)
    {
        try
        {
            var snapshot = JsonSerializer.Deserialize<Dictionary<string, List<SnapshotEntry>>>(File.ReadAllText(snapshotPath));
            if (snapshot is null) return;
            int restored = 0;
            foreach (var kv in snapshot)
            {
                if (onlyIds.Count > 0 && !onlyIds.Contains(kv.Key)) continue;
                foreach (var e in kv.Value)
                {
                    var op = new Op { Hive = e.Hive, Ruta = e.Ruta, Valor = e.Valor };
                    if (e.Existe && int.TryParse(e.ValorOriginal, out var num))
                    {
                        using var root = Base(e.Hive);
                        using var key = root.CreateSubKey(e.Ruta, writable: true);
                        key.SetValue(e.Valor, num, RegistryValueKind.DWord);
                    }
                    else if (e.Existe)
                    {
                        using var root = Base(e.Hive);
                        using var key = root.CreateSubKey(e.Ruta, writable: true);
                        key.SetValue(e.Valor, e.ValorOriginal, RegistryValueKind.String);
                    }
                    else
                    {
                        DeleteValueSafe(op);
                    }
                    restored++;
                }
            }
            report.Add($"Rollback completo: {restored} valor(es) restaurados a su estado original.");
        }
        catch (Exception ex)
        {
            report.Add("ERROR EN ROLLBACK: " + ex.Message);
        }
    }

    /// <summary>Estado actual de un tweak para el GUI (aplicado si las verificaciones pasan).</summary>
    public static bool IsApplied(Tweak t)
    {
        foreach (var op in t.Verificar)
        {
            if (op.Tipo == "registro")
            {
                var (existe, valor) = ReadValue(op);
                if (!existe) return false;
                if ((valor?.ToString() ?? "") != ExpectedString(op.Esperado)) return false;
            }
            else if (op.Tipo == "archivo" && File.Exists(op.RutaArchivo) == op.DebeExistir)
                return true;
        }
        return true;
    }

    // ---------- infra ----------

    private static string SandboxDir(string sub)
    {
        var dir = Path.Combine(
            AppPaths.StateDir, "extensions-data", ExtensionId.Replace('.', '_'), sub);
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static (int Exit, string Output) RunCmd(string fileName, string arguments)
    {
        try
        {
            using var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            }) ?? throw new IOException("no se pudo iniciar " + fileName);
            var output = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
            p.WaitForExit(120_000);
            return (p.ExitCode, output);
        }
        catch (Exception ex)
        {
            return (-1, ex.Message);
        }
    }

    private static void Audit(string action, string snapshot, IEnumerable<string> ids, List<string> report)
    {
        try
        {
            var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} | {action} | snapshot={Path.GetFileName(snapshot)} | " +
                       $"tweaks={string.Join(",", ids)}";
            File.AppendAllText(Path.Combine(SandboxDir(""), "audit.log"), line + Environment.NewLine);
            Log.Write("[OmegaUtility] " + line);
        }
        catch { }
    }

    private sealed class SnapshotEntry
    {
        [JsonPropertyName("hive")] public string Hive { get; set; } = "";
        [JsonPropertyName("ruta")] public string Ruta { get; set; } = "";
        [JsonPropertyName("valor")] public string Valor { get; set; } = "";
        [JsonPropertyName("existe")] public bool Existe { get; set; }
        [JsonPropertyName("valorOriginal")] public string ValorOriginal { get; set; } = "";
    }
}
