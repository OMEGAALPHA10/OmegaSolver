# Changelog — OmegaSolver

Todas las versiones de todas las plataformas se registran aquí. El formato sigue
[Keep a Changelog](https://keepachangelog.com/es-ES/1.0.0/) y el versionado es
[SemVer](https://semver.org/lang/es/).

> Nota de versionado: desde 5.1.1, todas las plataformas (Windows / Linux / macOS)
> comparten **la misma versión**, porque comparten el mismo motor. Un cambio de SO
> no es una mejora de producto: no se crean versiones separadas por plataforma.

## [5.1.1] — 2026-12-11

### Cambiado
- **Repositorio unificado**: Windows, Linux y macOS viven ahora en `OmegaSolver`
  (este repo) en carpetas `Windows-5.1.1/`, `Linux-5.1.1/` y `MacOS-5.1.1/`.
  Ya no existen repos separados ni taps externos de Homebrew.
- Renumeración de las carpetas 5.1.0 → **5.1.1** (mismo motor, mismo número en
  todas las plataformas).

### Añadido
- **Release v5.1.1 multiplataforma** con paquetes Linux generados por CI:
  AppImage, `.deb` (Debian/Ubuntu), `.rpm` (Fedora/RHEL), `tar.gz` universal.
- `Formula/omega-solver.rb` — fórmula Homebrew instalable directamente por URL
  desde este repositorio (sustituye al tap `homebrew-omegasolver`, eliminado).
- `packaging/` — recetas listas para AUR (PKGBUILD), Flatpak, Debian y RPM.
- `guias/PUBLICACION-CUENTAS.md` — guía paso a paso para publicar en AUR,
  Flathub, Copr, PPA/Launchpad, MacPorts y Homebrew-core.
- **Web oficial optimizada** (`web/`, servida en GitHub Pages): carga diferida
  de imágenes (`loading="lazy"` + `decoding="async"`), metadatos SEO completos
  (canonical, OpenGraph, theme-color, preconnect), `robots.txt`, `sitemap.xml`
  y clave **IndexNow** para indexación inmediata en buscadores.
- Estructura documentada de PE (OmegaUtility) en el README raíz.

## [5.1.0] — 2026-12-10

### Añadido
- Primera versión modular con GUI: WPF (Windows) y Avalonia (Linux).
- Motor de diagnóstico compartido: CPU, RAM, discos (SMART), red, batería.
- Optimizador: limpieza de temporales, tweaks de privacidad y rendimiento con
  revert por lotes ( backups JSON/registro).
- Módulo de red: diagnóstico DNS/puertos/ping/traceroute.
- Windows PE: OmegaUtility — 15 herramientas para WinPE offline + builder ISO.
- Primer release Linux beta (AppImage + deb + rpm, CI en GitHub Actions).

## [5.0.0] — 2026-12-09

### Añadido
- Rediseño completo del motor (v5): arquitectura modular por dominios.
- Consola interactiva multiplataforma.

## [2.x – 4.x] — versiones monolíticas (archivadas)

Versiones históricas monolíticas, conservadas en el archivo local
`OmegaSolver-monoliticas-V2-V5.rar` y en los tags antiguos de este repositorio.
