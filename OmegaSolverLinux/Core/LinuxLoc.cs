using System.Reflection;
using System.Text;
using System.Text.Json;

namespace OmegaSolver.Core;

/// <summary>
/// Motor trilingue en tiempo real (ES/EN/PT) de la V5, reutilizado tal cual:
/// mismos strings.json + strings_v5.json embebidos y mismas claves. La unica
/// diferencia es donde se persiste el idioma (ruta XDG Linux).
/// </summary>
public static class Loc
{
    private static readonly Dictionary<string, Dictionary<string, string>> Strings = Load();
    private static string _language = "ES";

    public static readonly string[] Languages = { "ES", "EN", "PT" };
    public static string LanguagePath => LinuxPaths.LanguagePath;
    public static string Language => _language;

    private static Dictionary<string, Dictionary<string, string>> Load()
    {
        var data = ReadResource("OmegaSolver.Resources.strings.json");
        if (data is null)
            return new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase)
            {
                ["ES"] = new(), ["EN"] = new(), ["PT"] = new()
            };

        var extra = ReadResource("OmegaSolver.Resources.strings_v5.json");
        if (extra is not null)
        {
            foreach (var (language, entries) in extra)
            {
                if (!data.TryGetValue(language, out var target))
                    data[language] = target = new Dictionary<string, string>();
                foreach (var (key, value) in entries) target[key] = value;
            }
        }
        return data;
    }

    private static Dictionary<string, Dictionary<string, string>>? ReadResource(string name)
    {
        try
        {
            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
            if (stream is null) return null;
            var data = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(stream);
            return data is { Count: > 0 } ? data : null;
        }
        catch { return null; }
    }

    public static string GetLanguage()
    {
        try
        {
            if (File.Exists(LanguagePath))
            {
                var saved = File.ReadAllText(LanguagePath).Trim().ToUpperInvariant();
                if (Strings.ContainsKey(saved)) return saved;
            }
        }
        catch { }
        return "ES";
    }

    public static void LoadSavedLanguage() => _language = GetLanguage();

    public static void SetLanguage(string language)
    {
        if (string.IsNullOrWhiteSpace(language)) return;
        language = language.Trim().ToUpperInvariant();
        if (!Strings.ContainsKey(language)) return;
        _language = language;
        try
        {
            Directory.CreateDirectory(LinuxPaths.StateDir);
            File.WriteAllText(LanguagePath, language, new UTF8Encoding(true));
        }
        catch { }
    }

    public static string Get(string key, params object?[]? args)
    {
        var text = key;
        if (Strings.TryGetValue(_language, out var lang) && key is not null && lang.TryGetValue(key, out var value))
            text = value;
        else if (Strings.TryGetValue("ES", out var es) && key is not null && es.TryGetValue(key, out var esValue))
            text = esValue;

        text = StripEmoji(text);

        if (args is { Length: > 0 })
        {
            try { return string.Format(text, args); }
            catch { return text; }
        }
        return text;
    }

    public static string StripEmoji(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;
        var builder = new System.Text.StringBuilder(text.Length);
        bool changed = false;
        foreach (var rune in text.EnumerateRunes())
        {
            int value = rune.Value;
            bool strip = value is >= 0x1F000 and <= 0x1FAFF
                         or >= 0x2600 and <= 0x27BF
                         or >= 0x2B00 and <= 0x2BFF
                         or >= 0xFE00 and <= 0xFE0F
                         or 0x200D or 0x20E3;
            if (strip) { changed = true; continue; }
            builder.Append(rune.ToString());
        }
        return changed ? builder.ToString().Trim() : text;
    }

    public static bool HasKey(string key) =>
        Strings.TryGetValue(_language, out var lang) && lang.ContainsKey(key);
}

/// <summary>Textos propios de la beta Linux que no existen en el diccionario de Windows.</summary>
public static class LinuxLoc
{
    public static string Get(string language, string key) => language switch
    {
        "EN" => English.GetValueOrDefault(key) ?? Spanish.GetValueOrDefault(key) ?? key,
        "PT" => Portuguese.GetValueOrDefault(key) ?? Spanish.GetValueOrDefault(key) ?? key,
        _ => Spanish.GetValueOrDefault(key) ?? key
    };

    public static string L(string key) => LinuxLoc.Get(Loc.Language, key);

    private static readonly Dictionary<string, string> Spanish = new()
    {
        ["Beta_Title"] = "OMEGASOLVER BETA PRIVADA",
        ["Beta_Sub"] = "Acceso restringido a testers autorizados",
        ["Beta_KeyLabel"] = "Clave de acceso",
        ["Beta_Enter"] = "Entrar",
        ["Beta_WrongKey"] = "Clave incorrecta. Comprueba el acceso con el desarrollador.",
        ["Beta_Expired"] = "Esta beta expiro. Pide una nueva compilación al desarrollador.",
        ["Beta_Welcome"] = "Acceso concedido. Bienvenido/a a la beta de Linux.",
        ["Beta_DaysLeft"] = "Quedan {0} días de beta",
        ["Beta_Export"] = "Exportar Reporte Beta",
        ["Beta_Exported"] = "Reporte guardado en: {0}",
        ["Badge"] = "OMEGASOLVER v5.1.0-BETA [PRIVATE LINUX BUILD]",
        ["Mode_Basic"] = "Modo Básico",
        ["Mode_Advanced"] = "Modo Avanzado",
        ["Mode_BasicHint"] = "Acciones seguras y claras para cualquier usuario",
        ["Mode_AdvancedHint"] = "Diagnóstico profundo, red, energía y gestor de apps",
        ["Sec_Clean"] = "Limpieza",
        ["Sec_Diag"] = "Diagnóstico y reparación",
        ["Sec_Net"] = "Red y compartición",
        ["Sec_Apps"] = "Apps y paquetes",
        ["Sec_Sys"] = "Sistema",
        ["Act_AllInOne"] = "Limpieza Todo en 1-Clic",
        ["Act_AllInOne_D"] = "Cachés, logs, papelera, DNS y purga de memoria en un solo paso, con reporte de MB liberados.",
        ["Act_Caches"] = "Limpiar cachés",
        ["Act_Caches_D"] = "~/.cache, /var/cache y cachés de navegadores",
        ["Act_Trash"] = "Vaciar Papelera",
        ["Act_Trash_D"] = "~/.local/share/Trash completo, con conteo real de archivos",
        ["Act_Logs"] = "Limpiar logs",
        ["Act_Logs_D"] = "Logs antiguos de ~/.local y /var/log, y journal (7 días)",
        ["Act_Purge"] = "Purgar memoria (drop_caches)",
        ["Act_Purge_D"] = "sync + drop_caches: libera la memoria de caché de disco (reversible, se relee del disco)",
        ["Act_Dns"] = "Reiniciar red y DNS",
        ["Act_Dns_D"] = "Flush de caché DNS (systemd-resolved/nscd) y reinicio del stack de red",
        ["Act_Verify"] = "Verificar disco (SFC/DISK)",
        ["Act_Verify_D"] = "Integridad de paquetes (rpm -Va / debsums) y fsck de solo lectura en volúmenes seguros",
        ["Act_Repair"] = "Reparar volumen (CHKDSK)",
        ["Act_Repair_D"] = "fsck en volúmenes desmontados seguros (la raíz solo se explica: requiere reinicio)",
        ["Act_SysInfo"] = "Salud del sistema",
        ["Act_SysInfo_D"] = "Distro, kernel, hardware, S.M.A.R.T. y snapshots (timeshift/snapper/btrfs)",
        ["Act_Processes"] = "Monitor de procesos",
        ["Act_Processes_D"] = "Todos los procesos con CPU/RAM reales, como el Administrador de tareas",
        ["Act_Mem"] = "Estado de memoria",
        ["Act_Mem_D"] = "En uso, cachés, swap y libre vía /proc/meminfo",
        ["Act_Brew"] = "Gestor de apps (apt/dnf/pacman)",
        ["Act_Brew_D"] = "Busca, instala y actualiza con el gestor de tu distro (+ flatpak)",
        ["Act_Share"] = "Compartir archivos por red",
        ["Act_Share_D"] = "Transferencia rsync / SMB/NFS a otro equipo o móvil (FTP embebido)",
        ["Act_Energy"] = "Energía (power-profiles/TLP)",
        ["Act_Energy_D"] = "Consulta y ajustes reversibles de energía (perfil, gobernador CPU)",
        ["Act_Mdm"] = "Perfil del equipo (empresa)",
        ["Act_Mdm_D"] = "Detecta dominio/MDM corporativo y protege las acciones agresivas",
        ["Act_Backups"] = "Cambios reversibles",
        ["Act_Backups_D"] = "Todo lo que la beta modifica queda respaldado y se revierte con 1 clic",
        ["St_LowMode"] = "Low Mode (menos brillo y bordes, ahorra CPU/RAM)",
        ["St_Theme"] = "Tema",
        ["St_Lang"] = "Idioma",
        ["Confirm_Risky"] = "Confirmar antes de operaciones peligrosas",
        ["Run_Ok"] = "Completado",
        ["Run_Fail"] = "Falló (código {0})",
        ["Run_Cancel"] = "Cancelar",
        ["Run_Close"] = "Cerrar",
        ["Free"] = "Libre",
        ["Beta_Cleanup_Report"] = "Reporte de limpieza: {0} archivos, {1} liberados",
        ["Beta_Revert_Ok"] = "Cambios revertidos correctamente",
        ["Beta_Revert_Empty"] = "No hay cambios que revertir",
        ["Beta_Enterprise_Warn"] = "Este equipo está gestionado por dominio/MDM de empresa: acciones agresivas bloqueadas.",
        ["Beta_Ssd_Protected"] = "SSD detectado: desfragmentación bloqueada (no es necesaria en Linux); usa TRIM en su lugar.",
        ["Pkg_NotFound"] = "No se encontró un gestor de paquetes compatible (apt/dnf/pacman/zypper/flatpak).",
        ["Pkg_Install_Guide"] = "Instala tu gestor de paquetes o flatpak desde los repos oficiales de tu distro y reintenta."
    };

    private static readonly Dictionary<string, string> English = new()
    {
        ["Beta_Title"] = "OMEGASOLVER PRIVATE BETA",
        ["Beta_Sub"] = "Restricted access for authorized testers",
        ["Beta_KeyLabel"] = "Access key",
        ["Beta_Enter"] = "Enter",
        ["Beta_WrongKey"] = "Wrong key. Ask the developer for access.",
        ["Beta_Expired"] = "This beta has expired. Ask the developer for a new build.",
        ["Beta_Welcome"] = "Access granted. Welcome to the Linux beta.",
        ["Beta_DaysLeft"] = "{0} days of beta left",
        ["Beta_Export"] = "Export Beta Report",
        ["Beta_Exported"] = "Report saved at: {0}",
        ["Badge"] = "OMEGASOLVER v5.1.0-BETA [PRIVATE LINUX BUILD]",
        ["Mode_Basic"] = "Basic Mode",
        ["Mode_Advanced"] = "Advanced Mode",
        ["Mode_BasicHint"] = "Safe, clear actions for every user",
        ["Mode_AdvancedHint"] = "Deep diagnostics, network, power and app manager",
        ["Sec_Clean"] = "Cleanup",
        ["Sec_Diag"] = "Diagnostics & repair",
        ["Sec_Net"] = "Network & sharing",
        ["Sec_Apps"] = "Apps & packages",
        ["Sec_Sys"] = "System",
        ["Act_AllInOne"] = "All-in-1-Click Cleanup",
        ["Act_AllInOne_D"] = "Caches, logs, trash, DNS and memory purge in one step, with freed-MB report.",
        ["Act_Caches"] = "Clean caches",
        ["Act_Caches_D"] = "~/.cache, /var/cache and browser caches",
        ["Act_Trash"] = "Empty Trash",
        ["Act_Trash_D"] = "Full ~/.local/share/Trash with real file count",
        ["Act_Logs"] = "Clean logs",
        ["Act_Logs_D"] = "Old ~/.local and /var/log files, plus the 7-day journal",
        ["Act_Purge"] = "Purge memory (drop_caches)",
        ["Act_Purge_D"] = "sync + drop_caches: frees disk-cache memory (reversible, re-read from disk)",
        ["Act_Dns"] = "Reset network & DNS",
        ["Act_Dns_D"] = "DNS cache flush (systemd-resolved/nscd) and network stack restart",
        ["Act_Verify"] = "Verify disk",
        ["Act_Verify_D"] = "Package integrity (rpm -Va / debsums) and read-only fsck on safe volumes",
        ["Act_Repair"] = "Repair volume",
        ["Act_Repair_D"] = "fsck on safe unmounted volumes (root only explained: needs reboot)",
        ["Act_SysInfo"] = "System health",
        ["Act_SysInfo_D"] = "Distro, kernel, hardware, S.M.A.R.T. and snapshots (timeshift/snapper/btrfs)",
        ["Act_Processes"] = "Process monitor",
        ["Act_Processes_D"] = "Every process with real CPU/RAM usage",
        ["Act_Mem"] = "Memory status",
        ["Act_Mem_D"] = "Used, cached, swap and free via /proc/meminfo",
        ["Act_Brew"] = "App manager (apt/dnf/pacman)",
        ["Act_Brew_D"] = "Search, install and update with your distro's manager (+ flatpak)",
        ["Act_Share"] = "Share files over network",
        ["Act_Share_D"] = "rsync / SMB/NFS transfer to another computer or phone (embedded FTP)",
        ["Act_Energy"] = "Power (power-profiles/TLP)",
        ["Act_Energy_D"] = "Reversible power settings (profile, CPU governor)",
        ["Act_Mdm"] = "Computer profile (enterprise)",
        ["Act_Mdm_D"] = "Detects corporate domain/MDM and guards aggressive actions",
        ["Act_Backups"] = "Reversible changes",
        ["Act_Backups_D"] = "Everything the beta modifies is backed up and reverted in 1 click",
        ["St_LowMode"] = "Low Mode (less glow and thick borders, saves CPU/RAM)",
        ["St_Theme"] = "Theme",
        ["St_Lang"] = "Language",
        ["Confirm_Risky"] = "Confirm before risky operations",
        ["Run_Ok"] = "Completed",
        ["Run_Fail"] = "Failed (code {0})",
        ["Run_Cancel"] = "Cancel",
        ["Run_Close"] = "Close",
        ["Free"] = "Free",
        ["Beta_Cleanup_Report"] = "Cleanup report: {0} files, {1} freed",
        ["Beta_Revert_Ok"] = "Changes reverted successfully",
        ["Beta_Revert_Empty"] = "Nothing to revert",
        ["Beta_Enterprise_Warn"] = "This computer is managed by corporate domain/MDM: aggressive actions are blocked.",
        ["Beta_Ssd_Protected"] = "SSD detected: defragmentation blocked (not needed on Linux); use TRIM instead.",
        ["Pkg_NotFound"] = "No compatible package manager found (apt/dnf/pacman/zypper/flatpak).",
        ["Pkg_Install_Guide"] = "Install your package manager or flatpak from your distro's official repos and retry."
    };

    private static readonly Dictionary<string, string> Portuguese = new()
    {
        ["Beta_Title"] = "OMEGASOLVER BETA PRIVADA",
        ["Beta_Sub"] = "Acesso restrito a testadores autorizados",
        ["Beta_KeyLabel"] = "Chave de acesso",
        ["Beta_Enter"] = "Entrar",
        ["Beta_WrongKey"] = "Chave incorreta. Solicite acesso ao desenvolvedor.",
        ["Beta_Expired"] = "Esta beta expirou. Solicite uma nova compilação ao desenvolvedor.",
        ["Beta_Welcome"] = "Acesso concedido. Bem-vindo à beta de Linux.",
        ["Beta_DaysLeft"] = "Restam {0} dias de beta",
        ["Beta_Export"] = "Exportar Relatório Beta",
        ["Beta_Exported"] = "Relatório salvo em: {0}",
        ["Badge"] = "OMEGASOLVER v5.1.0-BETA [PRIVATE LINUX BUILD]",
        ["Mode_Basic"] = "Modo Básico",
        ["Mode_Advanced"] = "Modo Avançado",
        ["Mode_BasicHint"] = "Ações seguras e claras para qualquer usuário",
        ["Mode_AdvancedHint"] = "Diagnóstico profundo, rede, energia e gerenciador de apps",
        ["Sec_Clean"] = "Limpeza",
        ["Sec_Diag"] = "Diagnóstico e reparo",
        ["Sec_Net"] = "Rede e compartilhamento",
        ["Sec_Apps"] = "Apps e pacotes",
        ["Sec_Sys"] = "Sistema",
        ["Act_AllInOne"] = "Limpeza Tudo em 1-Clique",
        ["Act_AllInOne_D"] = "Caches, logs, lixeira, DNS e purga de memória em um só passo, com relatório de MB liberados.",
        ["Act_Caches"] = "Limpar caches",
        ["Act_Caches_D"] = "~/.cache, /var/cache e caches de navegadores",
        ["Act_Trash"] = "Esvaziar Lixeira",
        ["Act_Trash_D"] = "~/.local/share/Trash completo, com contagem real de arquivos",
        ["Act_Logs"] = "Limpar logs",
        ["Act_Logs_D"] = "Logs antigos de ~/.local e /var/log, e journal (7 dias)",
        ["Act_Purge"] = "Purgar memória (drop_caches)",
        ["Act_Purge_D"] = "sync + drop_caches: libera a memória de cache de disco (reversível, relê do disco)",
        ["Act_Dns"] = "Reiniciar rede e DNS",
        ["Act_Dns_D"] = "Flush de cache DNS (systemd-resolved/nscd) e reinício do stack de rede",
        ["Act_Verify"] = "Verificar disco",
        ["Act_Verify_D"] = "Integridade de pacotes (rpm -Va / debsums) e fsck somente leitura em volumes seguros",
        ["Act_Repair"] = "Reparar volume",
        ["Act_Repair_D"] = "fsck em volumes desmontados seguros (a raiz só é explicada: requer reinício)",
        ["Act_SysInfo"] = "Saúde do sistema",
        ["Act_SysInfo_D"] = "Distro, kernel, hardware, S.M.A.R.T. e snapshots (timeshift/snapper/btrfs)",
        ["Act_Processes"] = "Monitor de processos",
        ["Act_Processes_D"] = "Todos os processos com CPU/RAM reais",
        ["Act_Mem"] = "Estado da memória",
        ["Act_Mem_D"] = "Em uso, em cache, swap e livre via /proc/meminfo",
        ["Act_Brew"] = "Gerenciador de apps (apt/dnf/pacman)",
        ["Act_Brew_D"] = "Busca, instala e atualiza com o gerenciador da sua distro (+ flatpak)",
        ["Act_Share"] = "Compartilhar arquivos pela rede",
        ["Act_Share_D"] = "Transferência rsync / SMB/NFS para outro computador ou celular (FTP embutido)",
        ["Act_Energy"] = "Energia (power-profiles/TLP)",
        ["Act_Energy_D"] = "Ajustes reversíveis de energia (perfil, governador da CPU)",
        ["Act_Mdm"] = "Perfil do computador (empresa)",
        ["Act_Mdm_D"] = "Detecta domínio/MDM corporativo e protege ações agressivas",
        ["Act_Backups"] = "Mudanças reversíveis",
        ["Act_Backups_D"] = "Tudo que a beta modifica fica com backup e reverte com 1 clique",
        ["St_LowMode"] = "Low Mode (menos brilho e bordas, economiza CPU/RAM)",
        ["St_Theme"] = "Tema",
        ["St_Lang"] = "Idioma",
        ["Confirm_Risky"] = "Confirmar antes de operações perigosas",
        ["Run_Ok"] = "Concluído",
        ["Run_Fail"] = "Falhou (código {0})",
        ["Run_Cancel"] = "Cancelar",
        ["Run_Close"] = "Fechar",
        ["Free"] = "Livre",
        ["Beta_Cleanup_Report"] = "Relatório de limpeza: {0} arquivos, {1} liberados",
        ["Beta_Revert_Ok"] = "Mudanças revertidas com sucesso",
        ["Beta_Revert_Empty"] = "Nada para reverter",
        ["Beta_Enterprise_Warn"] = "Este computador é gerenciado por domínio/MDM corporativo: ações agressivas bloqueadas.",
        ["Beta_Ssd_Protected"] = "SSD detectado: desfragmentação bloqueada (não é necessária no Linux); use TRIM em vez disso.",
        ["Pkg_NotFound"] = "Nenhum gerenciador de pacotes compatível encontrado (apt/dnf/pacman/zypper/flatpak).",
        ["Pkg_Install_Guide"] = "Instale o gerenciador de pacotes ou flatpak pelos repositórios oficiais da sua distro e tente de novo."
    };
}
