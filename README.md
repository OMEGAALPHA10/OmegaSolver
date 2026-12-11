# OmegaSolver V5.1.1

[![CI Linux](https://github.com/OMEGAALPHA10/OmegaSolver/actions/workflows/linux-packages.yml/badge.svg)](https://github.com/OMEGAALPHA10/OmegaSolver/actions/workflows/linux-packages.yml)
[![Release](https://img.shields.io/github/v/release/OMEGAALPHA10/OmegaSolver)](https://github.com/OMEGAALPHA10/OmegaSolver/releases/latest)
[![License](https://img.shields.io/badge/License-GPL--3.0-blue)](LICENSE)

**Suite de diagnóstico, optimización y mantenimiento para Windows, Linux y macOS — todo en un solo repositorio.**

Web oficial: <https://omegaalpha10.github.io/OmegaSolver/>

## Descargas (Release v5.1.1)

| Plataforma | Paquete | Instalación |
|---|---|---|
| Linux (universal) | `OmegaSolver-5.1.1-x86_64.AppImage` | `chmod +x *.AppImage && ./OmegaSolver-5.1.1-x86_64.AppImage` |
| Debian / Ubuntu / Mint | `omegasolver_5.1.1_amd64.deb` | `sudo apt install ./omegasolver_5.1.1_amd64.deb` |
| Fedora / RHEL / openSUSE | `omegasolver-5.1.1-1.x86_64.rpm` | `sudo dnf install ./omegasolver-5.1.1-1.x86_64.rpm` |
| Cualquier distro | `OmegaSolverLinux-5.1.1.tar.gz` | Extraer y ejecutar `./OmegaSolverLinux` |
| Windows | `OmegaSolver-5.1.1-win-x64` (ver [Windows-5.1.1](Windows-5.1.1/)) | Ejecutar `OmegaSolver.exe` (o compilar con .NET 10) |
| macOS (Apple Silicon) | ver [MacOS-5.1.1](MacOS-5.1.1/) | `dotnet publish` con el script incluido |
| Homebrew (macOS/Linux) | `Formula/omega-solver.rb` | Ver abajo |

## Instalación vía Homebrew (sin tap externo)

La fórmula vive **en este mismo repositorio**:

```bash
brew install --build-from-source \
  https://raw.githubusercontent.com/OMEGAALPHA10/OmegaSolver/main/Formula/omega-solver.rb
```

## Estructura del repositorio

```text
OmegaSolver/
├── Windows-5.1.1/        # Consola + GUI WPF (.NET 10)
├── Linux-5.1.1/          # Consola + GUI Avalonia (.NET 10)
├── MacOS-5.1.1/          # Build beta Apple Silicon (scripts)
├── packaging/            # deb, rpm, AppImage, AUR (PKGBUILD), Flatpak, Homebrew
├── Formula/              # Fórmula Homebrew instalable por URL
├── .github/workflows/    # CI: compila y publica los 4 paquetes Linux
├── guias/                # Guías de publicación (AUR, Flathub, Copr, PPA, MacPorts)
└── web/                  # Web oficial (GitHub Pages)
```

## Windows PE: OmegaUtility

Incluye además **OmegaUtility PE** — la versión portátil para Windows PE (entornos de rescate):

- ISO lista para montar en Rufus/Ventoy: genera `OmegaUtility_PE.iso` con `build_pe.ps1`
- 15 herramientas de diagnóstico ejecutables desde WinPE offline (registro, servicios, drivers, DISM, SFC, contraseñas de red, etc.)
- Guía completa en [Windows-5.1.1/PE/LEEME-PE.md](Windows-5.1.1/PE/LEEME-PE.md)

## Compilar

Requisitos: [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)

```bash
# Windows (GUI WPF)
dotnet publish Windows-5.1.1/OmegaSolverGUI -c Release -r win-x64 --self-contained

# Linux (GUI Avalonia)
dotnet publish Linux-5.1.1/OmegaSolverLinux -c Release -r linux-x64 --self-contained
```

## Licencia

GPL-3.0 — ver [LICENSE](LICENSE).
