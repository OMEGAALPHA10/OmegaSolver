# OmegaSolver v5.1.0-BETA — Compilación LINUX UNIVERSAL

**Fecha:** 2026-12-07 · **Autor:** Fabian (OMEGA_ALPHA) · **Build:** privado, no distribuir públicamente

## Entregable

```
dist_linux/
├── OmegaSolver_Beta_LINUX_UNIVERSAL_20261207.run   (189 MB — UNICO archivo a enviar)
├── LEEME_TESTERS_LINUX.txt                          (instrucciones para el tester)
└── SHA256SUMS.txt                                   (hash del .run)
SHA-256 del .run:
14492b9bcfe364b895f26733872e4d75122b6be946a0a0ec01b4dcc63657f460
```

## Qué es

Un **instalador autoextraible POSIX** (un solo archivo, se ejecuta con `sh archivo.run`)
que contiene **4 binarios self-contained de .NET 10** (Avalonia 11.3.2):

| Binario embebido | Cubre |
|---|---|
| `linux-x64` (48.3 MB) | Debian/Ubuntu/Mint/Fedora/Arch/Manjaro/openSUSE/RHEL (glibc, x86_64) |
| `linux-musl-x64` (49.3 MB) | Alpine, Void-musl (x86_64) |
| `linux-arm64` (45.7 MB) | Raspberry Pi OS 64, laptops ARM (glibc, aarch64) |
| `linux-musl-arm64` (45.7 MB) | Alpine ARM, postmarketOS (aarch64) |

El instalador detecta `uname -m` + libc (`ldd --version` / presencia de
`/lib/ld-musl-*`) y extrae solo el binario correcto a `~/.local/share/OmegaSolver/bin/`.

### Por qué "todas las distribuciones"

- **Self-contained**: .NET embebido, no requiere instalar runtime.
- **InvariantGlobalization=true**: no necesita `libicu` (el fallo clásico en distros mínimas).
- **Avalonia**: X11 y Wayland.
- **Degradación suave**: cada módulo comprueba qué existe (systemd, nmcli, tlp,
  powerprofilesctl, apt/dnf/pacman/zypper/apk, flatpak/snap) y muestra un mensaje
  claro si la herramienta no está.
- No incluido: ARM 32 bits (el instalador avisa y sale con mensaje).

## Cómo se compiló

```powershell
powershell -ExecutionPolicy Bypass -File build_linux_beta.ps1
# publica 4 RIDs (limpiando obj/bin/runtime-pack entre cada uno por el disco bajo)
# y ensambla el .run con cabecera POSIX + offsets de 11 dígitos
```

Requisitos: .NET 10 SDK (10.0.404). El script es re-ejecutable; `-SkipPublish`
reusa los binarios ya en `dist_linux/.staging`.

## Verificación realizada

- `dotnet build -c Release`: **0 errores** (1 warning benigno AVLN3001 de Avalonia).
- Vulnerabilidad de `Tmds.DBus.Protocol 0.21.2` (GHSA-xrw6-gwf8-vvr9) parcheada
  fijando `0.21.3` directamente en el csproj (compatible con Avalonia 11.3.2).
- Cabecera del .run: `sh -n` sin errores de sintaxis; offsets encadenan
  exactamente (5721 → 48319321 → 97632037 → 143306598) y el tamaño total
  cuadra byte a byte con los 4 binarios.
- Los 4 payloads extraídos con `tail -c +N | head -c M` producen ELF válidos
  (`7f 45 4c 46`) con `e_machine` correcto (62 = x86-64, 183 = aarch64).
- NO probado en Linux real (no hay WSL): el arranque de la GUI y los módulos
  elevados deben validarlos los testers con el LEEME.

## Claves beta (CONFIDENCIAL — entregar en privado)

5 claves válidas hasta **2027-01-06** (30 días desde el build 2026-12-07).
Hashes SHA-256 de `"OmegaSolver|BetaLinux|v5.1.0|CLAVE"` embebidos en el binario:

| Clave (plaintext, solo en el chat con Fabian) | Uso |
|---|---|
| (ver conversación privada) | 1 tester |
| | 1 tester |
| | 1 tester |
| | 1 tester |
| | reserva |

> Las claves en plaintext NO se guardan en el repositorio. El generador
> (`_genkeys.ps1`) se borró tras producir el listado.

## Puertos clave respecto a la beta macOS

- `LinuxShell` = `MacShell` (bash, pkexec→`sudo -n` solo con credenciales cacheadas).
- `LinuxPaths` = XDG (`$XDG_DATA_HOME/OmegaSolver/`, `beta_logs/`, `Backups/`).
- Protección root: la app se niega a correr como root (`geteuid()==0`).
- Módulos: Cleanup (caches nativas apt/dnf/pacman/zypper/apk + journal 7d +
  Trash XDG), Diagnostics (rpm -Va / debsums, fsck), Processes (ps+/proc/meminfo),
  Ssd (lsblk ROTA), Policy (realm/sssd), Energy (powerprofilesctl/tlp),
  Store (5 pkg managers + flatpak/snap), Share (rsync/SMB/NFS/FTP embebido),
  Backups (manifest + RestoreAction), PurgeMemory (drop_caches), FlushDns,
  ResetNetwork (nmcli).
