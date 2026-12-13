# Historial de Cambios — OmegaSolver Beta Linux

## [5.1.0-beta-linux] - 2026-12-07

Primera beta privada de OmegaSolver para **LINUX**, basada en la beta Mac
(`OmegaSolverV5-MacBeta`, v5.1.0-beta-mac, Avalonia 11.3.2 / .NET 10).

### Añadido
- **Instalador universal autoextraible** (`OmegaSolver_Beta_LINUX_UNIVERSAL_*.run`):
  un único archivo POSIX sh que detecta arquitectura (`uname -m`) y libc
  (`ldd --version` / `/lib/ld-musl-*`) y extrae el binario correcto de los 4
  embebidos (linux-x64, linux-musl-x64, linux-arm64, linux-musl-arm64).
  Opciones: `--dir`, `--desktop`, `--extract-only`, `--all`, `--uninstall`, `--help`.
- **Puerto completo de la app a Linux** (Avalonia 11.3.2, UI idéntica a la beta Mac):
  UI Basic 2 columnas / Advanced 3 columnas, 18 temas + subpaletas OMEGA,
  Low Mode, trilingüe ES/EN/PT, badge `v5.1.0-BETA [PRIVATE LINUX BUILD]`.
- **BetaGate offline Linux**: cadena `OmegaSolver|BetaLinux|v5.1.0|CLAVE`,
  5 claves nuevas (SHA-256), expiración 2027-01-06 (30 días).
- **Elevación granular**: `pkexec` (gráfico) con fallback a `sudo -n`
  (solo credenciales cacheadas). La app se niega a correr como root
  (`geteuid()==0` vía P/Invoke) y eleva comando por comando.
- **Rutas XDG**: `~/.local/share/OmegaSolver/` (respeta `$XDG_DATA_HOME`)
  + `beta_logs/` + `Backups/`.
- **Módulos portados** (equivalencias Linux verificadas por diseño):
  - Cleanup: `~/.cache`, cachés nativas de apt/dnf/dnf5/pacman/zypper/apk,
    logs viejos de /var/log (7 días, elevado, protocolo de reporte por bytes),
    `journalctl --vacuum-time=7d`, Papelera XDG con conteo real, cachés de
    navegadores por perfil (Chrome/Firefox/Edge/Brave/Vivaldi/Opera).
  - Diagnostics: `rpm -Va` / `debsums`, fsck de solo lectura (montado) y
    reparación elevada en volúmenes desmontados; raíz montada → explicación segura.
  - Processes: `ps -axo` + `/proc/meminfo` (Cached+SReclaimable, Buffers,
    SwapUsed, MemAvailable).
  - Ssd: `lsblk ROTA` + `/sys/block/*/queue/rotational`; bloquea "defrag" en SSD.
  - Policy: realm/sssd/krb5 + servicios systemd; bloquea acciones agresivas
    en PCs corporativos.
  - Energy: powerprofilesctl / tlp-stat / cpupower / scaling_governor.
  - Store: apt/dnf/dnf5/pacman/zypper/apk + flatpak/snap como fallback.
  - Share: rsync, montajes cifs/nfs/sshfs, servidor FTP embebido (solo lectura).
  - Backups: `manifest.json` + `RestoreAction` reversibles + `applied.marker`.
  - PurgeMemory (`sync` + `drop_caches`), FlushDns (resolvectl/nscd/dnsmasq),
    ResetNetwork (nmcli off/on).

### Corregido
- Vulnerabilidad conocida de `Tmds.DBus.Protocol 0.21.2` (GHSA-xrw6-gwf8-vvr9):
  fijada `0.21.3` (parche compatible con Avalonia 11.3.2).

### Notas
- `InvariantGlobalization=true`: no requiere libicu (distros mínimas OK).
- Soportado: glibc 2.23+ y musl, x64 y arm64, X11 y Wayland, con y sin systemd
  (degradación con mensaje). No incluido ARM 32 bits (avisa y sale).
- Verificación sin Linux real: sintaxis del .run (`sh -n`), encadenado de
  offsets y ELF de los 4 payloads validados desde Windows (Git Bash).
  La prueba en vivo corresponde a los testers (LEEME_TESTERS_LINUX.txt).
