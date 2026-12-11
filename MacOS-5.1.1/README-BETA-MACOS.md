# OmegaSolver v5.1.0-BETA — Port macOS (BETA PRIVADA)

> **BETA PRIVADA EN TU PC — NO SUBIDA A GITHUB.**
> Copia de trabajo aislada: el proyecto original de Windows
> (`Desktop/proyecto/OmegaSolverV5`) NO fue tocado.

## Qué es esto

Port funcional de OmegaSolver a macOS sobre **Avalonia UI 11 + .NET 10**,
compilable **cruzado desde Windows** (`build_mac_beta.ps1`) sin Xcode ni Mac.

## Arquitectura

```
OmegaSolverV5-MacBeta/
├── OmegaSolverMac/                 ← APP AVALONIA (macOS, multiplataforma pura)
│   ├── OmegaSolverMac.csproj       net10.0 + Avalonia 11.3 (sin WPF)
│   ├── Program.cs / App.axaml(.cs) Arranque + ThemeManager (32 claves idénticas a la V5)
│   ├── Core/
│   │   ├── MacPaths.cs             Estado en ~/Library/Application Support/OmegaSolver
│   │   ├── MacShell.cs             /bin/zsh + UTF-8 + ELEVACIÓN osascript admin
│   │   ├── MacLoc.cs               Motor trilingüe ES/EN/PT (mismos strings.json de la V5)
│   │   │                           + textos propios de la beta (ES/EN/PT)
│   │   ├── MacPalettes.cs          18 temas + 6 sub-paletas OMEGA del themes.json original
│   │   └── OmegaLog.cs             Log doble (logs/ + beta_logs/) + Exportar Reporte Beta
│   ├── Beta/BetaGate.cs            5 claves SHA-256 + expiración 30 días (2027-01-01)
│   ├── Services/                   PORT FUNCIONAL Windows → Darwin (ver abajo)
│   └── UI/                         BetaGateWindow + MainWindow (Básico 2 col / Avanzado 3 col)
├── build_mac_beta.ps1              Compilación cruzada osx-arm64 + osx-x64 → .app
└── LEEME_TESTERS_MAC.txt           Instrucciones xattr -cr / chmod +x para testers
```

## Desacoplamiento Windows / macOS (regla de la casa)

- El proyecto WPF original sigue compilando igual: **no se modificó ni una línea**.
- Toda llamada exclusiva de Windows vive en la carpeta del proyecto WPF.
- La app Mac **no referencia WPF**: usa `OperatingSystem` gates en la capa Core si
  algún día se unifican, y servicios con `MacShell` (zsh) en vez de cmdlets/registry.
- La UI Avalonia consume SOLO servicios estáticos (`MacCleanup`, `MacDiagnostics`, ...),
  nunca APIs de Windows.

## Port funcional por módulo (Windows → macOS)

| Windows (V5) | macOS (beta) |
|---|---|
| SFC / DISM / CHKDSK | `diskutil verifyVolume` / `repairVolume` (root APFS sellado → aviso seguro) |
| Desfragmentar (protegido SSD) | Barrera `MacSsd` (`diskutil info / → Solid State`) |
| Limpieza Temp/… | `~/Library/Caches`, `/Library/Caches`, logs, `~/.Trash`, navegadores, Xcode |
| ipconfig /flushdns + winsock | `dscacheutil -flushcache` + `killall -HUP mDNSResponder` (elevado) |
| Memoria standby | `purge` (elevado) |
| Administrador de tareas | `ps -axo pid,ppid,pcpu,pmem,rss,state,comm` + `vm_stat` |
| Restaurar sistema / puntos | Backups reales en `.../OmegaSolver/Backups/` + revertir 1 clic |
| Perfil Empresa (restricciones) | `profiles status -type enrollment` (MDM) |
| Winget / ODT | Homebrew (`brew`): buscar / instalar / actualizar / Office cask |
| Compartir por red | `rsync` + SMB (`/Volumes`) + FTP embebido en C# puro |

## Beta privada

- **Gate offline**: clave contra 5 hashes SHA-256 (`Beta/BetaGate.cs`), sin red.
- **Expiración**: 30 días desde la compilación (2026-12-02 → 2027-01-01).
- **Telemetría local**: `beta_logs/` por día + botón **Exportar Reporte Beta**.

## Compilar desde este PC (Windows 11, 4 GB RAM)

```powershell
cd C:\Users\ARMON\Desktop\proyecto\OmegaSolverV5-MacBeta
powershell -ExecutionPolicy Bypass -File build_mac_beta.ps1
```

Flags anti-RAM ya incluidos: `-p:UseSharedCompilation=false -m:1 -nodeReuse:false`.
Salida: `dist_mac/OmegaSolver_Beta_<fecha>_<rid>.app` (arm64 e Intel) + LEEME.
