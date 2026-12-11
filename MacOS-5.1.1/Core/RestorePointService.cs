using System.Diagnostics.Eventing.Reader;
using System.Management;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace OmegaSolver.Core;

/// <param name="Approximate">True cuando el recuento viene del registro de eventos
/// porque la clase WMI de esta version de Windows no puede enumerar los puntos.</param>
public sealed record RestorePointInfo(int Sequence, string Description, DateTime Created, bool Approximate = false);

/// <summary>
/// Punto de restauracion real: crea, comprueba que Windows lo registro y devuelve
/// el resultado verdadero.
///
/// En Windows 11 recientes la clase WMI SystemRestore aparece pero sin metodos
/// (CreateRestorePoint responde "No encontrado") y su listado devuelve 0 aunque el
/// punto exista. Por eso la via principal es srclient.dll (SRSetRestorePointW), la
/// misma API que usa Windows internamente, y la comprobacion se hace con el evento
/// 8194/8212 que Windows escribe al crear el punto. WMI sigue siendo la via
/// preferente en Windows 10 y en equipos donde la clase si funcione.
/// </summary>
public static class RestorePointService
{
    private const string Scope = @"root\default";
    private const string Class = "SystemRestore";
    private const string FrequencyKey = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\SystemRestore";
    private const string FrequencyValue = "SystemRestorePointCreationFrequency";

    // srapp.h
    private const uint BeginSystemChange = 100;
    private const uint ModifySettings = 12;
    private const int MaxDescription = 256;

    private static readonly object Gate = new();
    private static IReadOnlyList<RestorePointInfo>? _cached;
    private static DateTime _cachedAtUtc = DateTime.MinValue;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct RestorePointSpec
    {
        public uint dwEventType;
        public uint dwRestorePtType;
        public long llSequenceNumber;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = MaxDescription)]
        public string szDescription;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct StateManagerStatus
    {
        public uint nStatus;
        public long llSequenceNumber;
    }

    [DllImport("srclient.dll", CharSet = CharSet.Unicode)]
    private static extern bool SRSetRestorePointW(ref RestorePointSpec spec, out StateManagerStatus status);

    public static IReadOnlyList<RestorePointInfo> List(bool refresh = false)
    {
        lock (Gate)
        {
            if (!refresh && _cached is not null && DateTime.UtcNow - _cachedAtUtc < TimeSpan.FromSeconds(60))
                return _cached;
        }

        var points = Load();
        lock (Gate)
        {
            _cached = points;
            _cachedAtUtc = DateTime.UtcNow;
        }
        return points;
    }

    public static void InvalidateCache()
    {
        lock (Gate) { _cached = null; _cachedAtUtc = DateTime.MinValue; }
    }

    private static IReadOnlyList<RestorePointInfo> Load()
    {
        IReadOnlyList<RestorePointInfo> wmi = Array.Empty<RestorePointInfo>();
        try
        {
            wmi = QueryWmi(TimeSpan.FromSeconds(30));
        }
        catch (Exception first)
        {
            Log.Write("Consulta WMI de puntos de restauracion fallo, reintentando: " + Short(first));
            try
            {
                wmi = QueryWmi(TimeSpan.FromSeconds(45));
            }
            catch (Exception second)
            {
                Log.Write("Consulta WMI de puntos de restauracion fallo: " + Short(second));
            }
        }

        // En Windows 11 24H2+ la clase existe pero devuelve siempre cero aunque los
        // puntos existan. Si WMI trae datos, son la fuente autoritativa; si no, se
        // reconstruye el listado con los eventos que Windows escribe al crearlos.
        if (wmi.Count > 0) return wmi;

        try
        {
            return QueryEvents(DateTime.MinValue);
        }
        catch (Exception ex)
        {
            Log.Write("No se pudo leer el registro de eventos de restauracion: " + Short(ex));
            return Array.Empty<RestorePointInfo>();
        }
    }

    private static IReadOnlyList<RestorePointInfo> QueryWmi(TimeSpan timeout)
    {
        var points = new List<RestorePointInfo>();
        var scope = new ManagementScope(Scope);
        using var searcher = new ManagementObjectSearcher(scope,
            new ObjectQuery("SELECT SequenceNumber, Description, CreationTime FROM SystemRestore"));
        searcher.Options.Timeout = timeout;
        searcher.Options.ReturnImmediately = true;

        foreach (ManagementObject item in searcher.Get())
        {
            try
            {
                string raw = Convert.ToString(item["CreationTime"]) ?? string.Empty;
                DateTime created = raw.Length > 0
                    ? ManagementDateTimeConverter.ToDateTime(raw)
                    : DateTime.MinValue;
                points.Add(new RestorePointInfo(
                    Convert.ToInt32(item["SequenceNumber"]),
                    Convert.ToString(item["Description"]) ?? string.Empty,
                    created));
            }
            catch
            {
                // Un punto con datos raros no debe romper el listado.
            }
        }

        return points.OrderByDescending(p => p.Sequence).ToList();
    }

    /// <summary>
    /// Lista los puntos a partir de los eventos 8194/8212 (creado) que Windows
    /// escribe en el registro de aplicaciones. Se descartan los anteriores al ultimo
    /// 8196 (proteccion activada), porque al desactivarla Windows borra sus puntos.
    /// El recuento es aproximado: el registro puede conservar eventos de puntos ya
    /// eliminados por falta de espacio; por eso cada entrada se marca como tal.
    /// </summary>
    private static IReadOnlyList<RestorePointInfo> QueryEvents(DateTime since)
    {
        var records = QueryEventRecords(since);
        var points = new List<RestorePointInfo>();

        var seen = new HashSet<long>();
        foreach (var record in records.Where(r => r.Id is 8194 or 8212))
        {
            // Windows registra a veces 8194 y 8212 para el mismo punto.
            if (!seen.Add(record.Created.Ticks / TimeSpan.TicksPerSecond)) continue;

            points.Add(new RestorePointInfo(
                points.Count + 1,
                record.Id == 8194 && record.Description.Length > 0
                    ? record.Description
                    : "Punto de restauracion",
                record.Created,
                Approximate: true));
        }

        return points.OrderByDescending(p => p.Created).ToList();
    }

    private readonly record struct RestoreEvent(int Id, DateTime Created, string Description);

    /// <summary>
    /// Lee los eventos de restauracion directamente del registro de aplicaciones
    /// (sin PowerShell, sin depender del idioma). Las cadenas insertadas del evento
    /// 8194 son [proceso, descripcion]; el 8212 no trae descripcion.
    /// </summary>
    private static IReadOnlyList<RestoreEvent> QueryEventRecords(DateTime since)
    {
        const string xpath =
            "*[System[Provider[@Name='System Restore'] and (EventID=8194 or EventID=8212 or EventID=8196 or EventID=8216)]]";

        var query = new EventLogQuery("Application", PathType.LogName, xpath)
        {
            ReverseDirection = true,
            TolerateQueryErrors = true
        };

        var records = new List<RestoreEvent>();
        using var reader = new EventLogReader(query);

        for (int i = 0; i < 80; i++)
        {
            System.Diagnostics.Eventing.Reader.EventRecord? item;
            try
            {
                item = reader.ReadEvent();
            }
            catch (EventLogException)
            {
                continue;
            }

            if (item is null) break;

            RestoreEvent entry;
            using (item) entry = ToRecord(item);

            if (entry.Created > since) records.Add(entry);
            if (records.Count >= 60) break;
        }

        // El corte de "proteccion activada" solo aplica al listado completo: al
        // verificar una creacion se filtra por hora de inicio, no por 8196.
        if (since == DateTime.MinValue)
        {
            DateTime cutoff = records
                .Where(r => r.Id == 8196)
                .Select(r => r.Created)
                .DefaultIfEmpty(DateTime.MinValue)
                .Max();
            records = records.Where(r => r.Id != 8196 && r.Created > cutoff).ToList();
        }

        return records.OrderByDescending(r => r.Created).ToList();
    }

    private static RestoreEvent ToRecord(System.Diagnostics.Eventing.Reader.EventRecord item)
    {
        string description = string.Empty;
        if (item.Id == 8194 && item.Properties.Count > 1)
            description = (Convert.ToString(item.Properties[1].Value) ?? string.Empty).Trim();

        return new RestoreEvent(item.Id, item.TimeCreated ?? DateTime.MinValue, description);
    }

    public static (bool Ok, string Message) Enable(Journal? journal = null)
    {
        var wmi = EnableViaWmi();
        if (wmi.Ok) return wmi;

        var cmdlet = EnableViaCmdlet();
        return cmdlet.Ok ? cmdlet : (false, wmi.Message + " " + cmdlet.Message);
    }

    private static (bool Ok, string Message) EnableViaWmi()
    {
        try
        {
            var scope = new ManagementScope(Scope);
            using var cls = new ManagementClass(scope, new ManagementPath(Class), null);
            using var input = cls.GetMethodParameters("Enable");
            input["Drive"] = @"C:\";
            using var output = cls.InvokeMethod("Enable", input, null);
            int code = output?["ReturnValue"] is null ? 0 : Convert.ToInt32(output["ReturnValue"]);
            return code == 0
                ? (true, "Proteccion del sistema activada para C: (WMI).")
                : (false, $"Windows devolvio el codigo {code} al activar la proteccion del sistema.");
        }
        catch (Exception ex)
        {
            return (false, "WMI no permite activar la proteccion en esta version de Windows: " + Short(ex));
        }
    }

    private static (bool Ok, string Message) EnableViaCmdlet()
    {
        var result = ProcessRunner.RunSync("powershell.exe",
            "-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command " +
            "\"Enable-ComputerRestore -Drive 'C:\\'\"", 90000);

        return result.ExitCode == 0
            ? (true, "Proteccion del sistema activada para C:.")
            : (false, "No se pudo activar la proteccion del sistema: " + ShortText(result.Output));
    }

    public static (bool Ok, string Message, DateTime? Created, int TotalPoints) Create(
        string description,
        Journal? journal = null)
    {
        long free = SpaceSnapshot.FreeBytes();
        if (free < 1_500_000_000)
        {
            return (false,
                $"Poco espacio libre ({Humanize.Bytes(free)}). Un punto de restauracion necesita espacio; " +
                "libera disco antes de crearlo.", null, SafeCount());
        }

        string spec = Truncate(description, MaxDescription - 1);
        DateTime started = DateTime.Now;

        try
        {
            var (created, code, detail) = AttemptCreate(spec);
            EventCheck check = created ? Verify(started, spec) : default;

            if (!created && code == 1058)
            {
                // Servicio de restauracion desactivado: se activa y se reintenta.
                var enable = Enable(journal);
                Log.Write("Activacion de proteccion: " + enable.Message);
                if (enable.Ok)
                {
                    (created, code, detail) = AttemptCreate(spec);
                    if (created) check = Verify(started, spec);
                }
            }

            // Windows permite un punto cada 24 h por defecto. Se baja el limite solo
            // durante este intento y se restaura al terminar. Solo se reintenta si
            // hay constancia de que Windows omitio el punto, para no duplicarlo.
            if (created && !check.Confirmed && check.Skipped)
            {
                var previous = ReadFrequency();
                try
                {
                    WriteFrequency(0);
                    DateTime retryStart = DateTime.Now;
                    var retry = AttemptCreate(spec);
                    if (retry.Created)
                    {
                        created = true;
                        code = retry.Code;
                        detail = retry.Detail;
                        check = Verify(retryStart, spec);
                    }
                    else
                    {
                        created = false;
                        code = retry.Code;
                        detail = retry.Detail;
                    }
                }
                finally
                {
                    RestoreFrequency(previous);
                }
            }

            if (check.Confirmed)
            {
                InvalidateCache();
                DateTime when = check.Created ?? DateTime.Now;
                journal?.RecordNote("restore-point",
                    $"Punto de restauracion creado: {spec} ({when:yyyy-MM-dd HH:mm}).");
                return (true, "Punto de restauracion creado y verificado.", when, List(refresh: true).Count);
            }

            if (created && check.Skipped)
            {
                return (false,
                    "Windows omitio el punto porque ya existe uno reciente y no se pudo " +
                    "desactivar el limite diario; no se informa como creado.", null, SafeCount());
            }

            if (created)
            {
                // SRSetRestorePointW es sincrona: TRUE y estado 0 significan que Windows
                // proceso la solicitud. Solo falta la confirmacion del registro de eventos.
                InvalidateCache();
                journal?.RecordNote("restore-point",
                    $"Punto de restauracion solicitado: {spec} (sin confirmacion en el registro de eventos).");
                return (true, "Punto de restauracion creado (el registro de eventos no lo confirmo).",
                    null, SafeCount());
            }

            string reason = code switch
            {
                0 => "Windows acepto la solicitud pero no registro ningun punto. " +
                     "Puede que la proteccion este desactivada por directiva o falte espacio.",
                1058 => "El servicio de restauracion del sistema esta desactivado.",
                5 => "Windows denego el permiso (ejecuta OmegaSolver como administrador).",
                _ => "Windows devolvio el codigo " + ErrorText(code) + "."
            };
            return (false, reason + (detail.Length > 0 ? " " + detail : string.Empty), null, SafeCount());
        }
        catch (Exception ex)
        {
            return (false, "Error al crear el punto de restauracion: " + Short(ex), null, SafeCount());
        }
    }

    private readonly record struct EventCheck(bool Confirmed, bool Skipped, DateTime? Created);

    private static (bool Created, int Code, string Detail) AttemptCreate(string description)
    {
        // 1) API nativa: funciona en Windows 10 y 11 aunque WMI ya no tenga metodos.
        try
        {
            var spec = new RestorePointSpec
            {
                dwEventType = BeginSystemChange,
                dwRestorePtType = ModifySettings,
                szDescription = Truncate(description, MaxDescription - 1)
            };
            bool ok = SRSetRestorePointW(ref spec, out StateManagerStatus status);
            Log.Write($"SRSetRestorePointW ok={ok} status={status.nStatus} seq={status.llSequenceNumber}");
            if (ok) return (true, 0, string.Empty);
            if (status.nStatus != 0) return (false, unchecked((int)status.nStatus), string.Empty);
        }
        catch (Exception ex)
        {
            Log.Write("SRSetRestorePointW no disponible: " + Short(ex));
        }

        // 2) Respaldo WMI para equipos donde la clase si funcione.
        try
        {
            var scope = new ManagementScope(Scope);
            using var cls = new ManagementClass(scope, new ManagementPath(Class), null);
            using var input = cls.GetMethodParameters("CreateRestorePoint");
            input["Description"] = Truncate(description, 200);
            input["RestorePointType"] = 0;   // MODIFY_SETTINGS
            input["EventType"] = 0;          // BEGIN_SYSTEM_CHANGE
            using var output = cls.InvokeMethod("CreateRestorePoint", input, null);
            int code = output?["ReturnValue"] is null ? 0 : Convert.ToInt32(output["ReturnValue"]);
            Log.Write($"WMI CreateRestorePoint devolvio {code}");
            return (code == 0, code, "Via WMI.");
        }
        catch (Exception ex)
        {
            Log.Write("WMI CreateRestorePoint no disponible: " + Short(ex));
            return (false, -1, "WMI: " + Short(ex));
        }
    }

    private static EventCheck Verify(DateTime started, string description)
    {
        // Una sola consulta: SRSetRestorePointW es sincrona y ya volvio con el punto
        // creado, asi que el listado WMI, si funciona, lo muestra al instante.
        try
        {
            var fresh = QueryWmi(TimeSpan.FromSeconds(15))
                .Where(p => p.Created >= started.AddSeconds(-15))
                .OrderByDescending(p => p.Sequence)
                .FirstOrDefault();
            if (fresh is not null) return new EventCheck(true, false, fresh.Created);
        }
        catch (Exception ex)
        {
            Log.Write("Verificacion WMI del punto fallo: " + Short(ex));
        }

        return WaitForCreationEvent(started, description);
    }

    /// <summary>
    /// Busca el evento de Windows que confirma la creacion (8194 con nuestra
    /// descripcion, o 8212 sin datos) posterior al inicio; 8216 indica que Windows
    /// omitio el punto por el limite diario.
    /// </summary>
    private static EventCheck WaitForCreationEvent(DateTime started, string description)
    {
        DateTime since = started;

        for (int attempt = 0; attempt < 3; attempt++)
        {
            if (attempt > 0) Thread.Sleep(2000);

            IReadOnlyList<RestoreEvent> records;
            try
            {
                records = QueryEventRecords(since);
            }
            catch (Exception ex)
            {
                Log.Write("No se pudo consultar el evento de restauracion: " + Short(ex));
                continue;
            }

            foreach (var record in records)
            {
                if (record.Id == 8212)
                    return new EventCheck(true, false, record.Created);
                if (record.Id == 8194 &&
                    (description.Length == 0 ||
                     record.Description.Contains(description, StringComparison.OrdinalIgnoreCase)))
                    return new EventCheck(true, false, record.Created);
            }

            if (records.Any(r => r.Id == 8216))
                return new EventCheck(false, true, null);
        }

        return new EventCheck(false, false, null);
    }

    public static void OpenSystemRestoreUi()
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("rstrui.exe")
            {
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            Log.Write("No se pudo abrir Restauracion del sistema: " + ex.Message);
        }
    }

    private static int SafeCount()
    {
        try { return List().Count; } catch { return 0; }
    }

    private readonly record struct FrequencyState(bool Existed, object? Value, RegistryValueKind Kind);

    private static FrequencyState ReadFrequency()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(FrequencyKey, writable: false);
            if (key is null) return new FrequencyState(false, null, RegistryValueKind.DWord);

            object? value = key.GetValue(FrequencyValue, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
            return value is null
                ? new FrequencyState(false, null, RegistryValueKind.DWord)
                : new FrequencyState(true, value, key.GetValueKind(FrequencyValue));
        }
        catch
        {
            return new FrequencyState(false, null, RegistryValueKind.DWord);
        }
    }

    private static void WriteFrequency(int minutes)
    {
        using var key = Registry.LocalMachine.CreateSubKey(FrequencyKey, writable: true);
        key?.SetValue(FrequencyValue, minutes, RegistryValueKind.DWord);
    }

    private static void RestoreFrequency(FrequencyState state)
    {
        try
        {
            if (state.Existed)
            {
                using var key = Registry.LocalMachine.CreateSubKey(FrequencyKey, writable: true);
                key?.SetValue(FrequencyValue, state.Value!, state.Kind);
            }
            else
            {
                using var key = Registry.LocalMachine.OpenSubKey(FrequencyKey, writable: true);
                key?.DeleteValue(FrequencyValue, throwOnMissingValue: false);
            }
        }
        catch (Exception ex)
        {
            Log.Write("No se pudo restaurar el limite diario de puntos de restauracion: " + ex.Message);
        }
    }

    private static string Truncate(string text, int max)
        => string.IsNullOrEmpty(text) ? "OmegaSolver" : (text.Length <= max ? text : text[..max]);

    private static string ErrorText(int code)
        => code == -1 ? "sin soporte de restauracion" : $"0x{code:X8}";

    private static string Short(Exception ex)
        => string.IsNullOrWhiteSpace(ex.Message) ? ex.GetType().Name : ex.Message.Trim();

    private static string ShortText(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "sin detalle";
        string flat = text.Replace("\r", " ").Replace("\n", " ").Trim();
        return flat.Length <= 240 ? flat : flat[..240] + "...";
    }
}
