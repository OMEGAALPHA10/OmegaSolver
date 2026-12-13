using OmegaSolver.Core;

namespace OmegaSolver.Services;

/// <summary>
/// Deteccion de gestion corporativa en Linux: port de PolicyGate de la V5 Windows
/// y de MacPolicy de la beta macOS. Heuristicas seguras (un falso negativo solo
/// deja pasar una accion agresiva en un PC personal, nunca al reves):
///   - Dominio/identidad: `realm list` con membresia activa, sssd configurado,
///     krb5.conf con realm, winbind.
///   - Agentes de gestion: fleetd/osquery, puppet, chef, salt-minion, ansible-pull,
///     walnut/wazuh, conectra/jamf no existen en Linux pero si sus equivalentes.
/// La beta bloquea acciones agresivas cuando el equipo esta gestionado.
/// </summary>
public static class LinuxPolicy
{
    /// <summary>true si hay dominio corporativo o agente MDM/gestion activo.</summary>
    public static Task<bool> IsManagedAsync(CancellationToken ct = default)
    {
        return Task.Run(() =>
        {
            OmegaLog.Write("[LinuxPolicy] IsManagedAsync inicio");
            try
            {
                bool managed = DetectManaged();
                OmegaLog.Write($"[LinuxPolicy] IsManagedAsync fin: managed={managed}");
                return managed;
            }
            catch (Exception ex)
            {
                OmegaLog.Exception("LinuxPolicy.IsManagedAsync", ex);
                return false;
            }
        }, ct);
    }

    /// <summary>Texto del estado (para el panel Sistema).</summary>
    public static Task<string> StatusReportAsync(CancellationToken ct = default)
    {
        return Task.Run(() =>
        {
            OmegaLog.Write("[LinuxPolicy] StatusReportAsync inicio");
            try
            {
                var findings = CollectFindings();
                bool managed = findings.Count > 0;

                string raw = findings.Count > 0
                    ? string.Join("\n", findings)
                    : SvcUtil.L3(
                        "Sin indicios de gestion corporativa.",
                        "No signs of corporate management.",
                        "Sem indícios de gerenciamento corporativo.");

                string interpretation = managed
                    ? LinuxLoc.L("Beta_Enterprise_Warn")
                    : SvcUtil.L3(
                        "No se detecto dominio/MDM corporativo: equipo personal.",
                        "No corporate domain/MDM detected: personal computer.",
                        "Sem detecção de domínio/MDM corporativo: computador pessoal.");

                string report = raw + "\n\n" + interpretation;
                OmegaLog.Write($"[LinuxPolicy] StatusReportAsync fin: managed={managed}");
                return report;
            }
            catch (Exception ex)
            {
                OmegaLog.Exception("LinuxPolicy.StatusReportAsync", ex);
                return LinuxLoc.L("Run_Fail").Replace("{0}", "?") + "\n" + ex.Message;
            }
        }, ct);
    }

    // ------------------------------------------------------------- deteccion

    private static bool DetectManaged() => CollectFindings().Count > 0;

    private static List<string> CollectFindings()
    {
        var findings = new List<string>();

        try
        {
            // 1) realm: membresia Active Directory / IPA (freeipa).
            var realm = LinuxShell.RunSync("realm list 2>/dev/null", 10_000);
            if (realm.Success && realm.Output.Contains("domain-name", StringComparison.OrdinalIgnoreCase))
            {
                string? domain = ExtractFirst(realm.Output, "domain-name", ":");
                findings.Add("realm: " + (string.IsNullOrWhiteSpace(domain) ? "dominio configurado" : domain));
            }

            // 2) sssd configurado (identidad corporativa).
            if (Directory.Exists("/etc/sssd"))
            {
                var conf = LinuxShell.RunSync("grep -l 'domains' /etc/sssd/sssd.conf /etc/sssd/conf.d/*.conf 2>/dev/null | head -n 1", 5_000);
                if (conf.Success && !string.IsNullOrWhiteSpace(conf.Output))
                    findings.Add("sssd: configuracion de dominio presente");
            }

            // 3) krb5 con realm por defecto.
            var krb = LinuxShell.RunSync("grep -h 'default_realm' /etc/krb5.conf /etc/krb5.conf.d/*.conf 2>/dev/null | head -n 1", 5_000);
            if (krb.Success && !string.IsNullOrWhiteSpace(krb.Output))
                findings.Add("krb5: " + krb.Output.Trim());

            // 4) Agentes de gestion/telemetria corporativa tipicos.
            var agents = LinuxShell.RunSync(
                "for b in fleetctl osqueryd puppet chef-client salt-minion wazuh-control; do command -v $b 2>/dev/null; done", 8_000);
            if (agents.Success)
            {
                foreach (string line in agents.Output.Split('\n'))
                {
                    string p = line.Trim();
                    if (p.Length > 0)
                        findings.Add("agente de gestion: " + Path.GetFileName(p));
                }
            }

            // 5) Servicios systemd de gestion activos (si hay systemd).
            var svc = LinuxShell.RunSync(
                "systemctl list-units --type=service --state=running --no-legend --no-pager 2>/dev/null | grep -Ei 'fleet|osquery|puppet|chef|salt|wazuh|jamf|datadog|inspec' | head -n 5", 10_000);
            if (svc.Success && !string.IsNullOrWhiteSpace(svc.Output))
            {
                foreach (string line in svc.Output.Split('\n'))
                {
                    string t = line.Trim();
                    if (t.Length > 0) findings.Add("servicio: " + t.Split(' ')[0]);
                }
            }
        }
        catch (Exception ex)
        {
            OmegaLog.Exception("LinuxPolicy.CollectFindings", ex);
        }

        return findings;
    }

    private static string? ExtractFirst(string text, string key, string separator)
    {
        foreach (string line in text.Split('\n'))
        {
            string t = line.Trim();
            if (t.StartsWith(key, StringComparison.OrdinalIgnoreCase))
            {
                int idx = t.IndexOf(separator, StringComparison.Ordinal);
                return idx >= 0 && idx + 1 < t.Length ? t[(idx + 1)..].Trim() : t;
            }
        }
        return null;
    }
}
