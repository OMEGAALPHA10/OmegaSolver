<div align="center">

<img src="docs/screenshots/logo.png" alt="OmegaSolver" width="120">

# ⚡ OmegaSolver V5.1.1

**Suite gráfica nativa de diagnóstico, mantenimiento y optimización para Windows, Linux y macOS (Beta)**

[![Versión](https://img.shields.io/badge/version-5.1.1-FFD400?style=for-the-badge&logo=windowsterminal&logoColor=black)](https://github.com/OMEGAALPHA10/OmegaSolver/releases)
[![Licencia](https://img.shields.io/badge/license-GPLv3-22C55E?style=for-the-badge&logo=gnu&logoColor=white)](https://www.gnu.org/licenses/gpl-3.0)
[![Plataforma](https://img.shields.io/badge/platform-Windows%2010%20%7C%2011%20%7C%20Linux%20%7C%20macOS%20%28Beta%29-0078D4?style=for-the-badge&logo=windows&logoColor=white)](https://github.com/OMEGAALPHA10/OmegaSolver)
[![.NET](https://img.shields.io/badge/.NET-10%20%7C%20C%23-512BD4?style=for-the-badge&logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![Discord](https://img.shields.io/badge/Discord-Comunidad%20%26%20Soporte-5865F2?style=for-the-badge&logo=discord&logoColor=white)](https://discord.gg/pHA2rC2Q9w)

[![Stars](https://img.shields.io/github/stars/OMEGAALPHA10/OmegaSolver?style=flat-square&color=FFD400)](https://github.com/OMEGAALPHA10/OmegaSolver/stargazers)
[![Forks](https://img.shields.io/github/forks/OMEGAALPHA10/OmegaSolver?style=flat-square&color=FFD400)](https://github.com/OMEGAALPHA10/OmegaSolver/forks)
[![Issues](https://img.shields.io/github/issues/OMEGAALPHA10/OmegaSolver?style=flat-square&color=FB923C)](https://github.com/OMEGAALPHA10/OmegaSolver/issues)
[![Último commit](https://img.shields.io/github/last-commit/OMEGAALPHA10/OmegaSolver?style=flat-square&color=38BDF8)](https://github.com/OMEGAALPHA10/OmegaSolver/commits/main)

**🇻🇪 Proyecto personal de código abierto desarrollado desde Venezuela**

[📥 Instalar](#-instalación) · [⚡ Rendimiento](#-rendimiento-verificado) · [🔁 Arquitectura](#-de-powershell-a-c-qué-cambió-en-la-v5) · [✨ Características](#-última-versión-v511) · [🔐 Firma](#-verificación-de-firma) · [🛠️ Compilar](#-código-abierto-y-compilación) · [💬 Discord](#-comunidad-y-soporte-discord) · [🤝 Contribuir](#-contribuciones)

</div>

---

**OmegaSolver** es una suite gráfica (GUI) de diagnóstico, mantenimiento y optimización para Windows, con soporte beta para Linux y macOS. La **V5 es una reescritura nativa en C# (.NET 10 + WPF en Windows)**: un único `OmegaSolver.exe` autocontenido, **sin PowerShell ni .NET que instalar**. La **V5.1.1** unifica **Windows, Linux y macOS en un solo repositorio**, incorpora paquetes nativos para Linux (`AppImage`, `.deb`, `.rpm`, `tar.gz`), builds beta para macOS (`arm64` e `Intel`), fórmula Homebrew sin tap externo, web oficial optimizada con SEO + IndexNow y la nueva extensión **OmegaUtility (beta)**, manteniendo el centro de descargas global, la tienda con detección real de apps instaladas y un arranque **2,5× más rápido** con aproximadamente **1,7× menos CPU** que la V4.4.4 en el mismo equipo.

> [!IMPORTANT]
> **La V5 ya no necesita el ZIP modular.**
> La V4.4.4 era un árbol de 170 scripts `.ps1` que tenían que viajar junto al lanzador. La V5 es **un solo archivo**: descarga el **instalador** (recomendado en Windows), el **`.exe` portátil** o el paquete correspondiente para tu sistema y listo. No hay `App.ps1`, ni `Core\`, ni `Features\`, ni lanzador intermedio.
>
> La **V4.4.4 sigue disponible** en [Releases](https://github.com/OMEGAALPHA10/OmegaSolver/releases) como referencia histórica. No se elimina ni se altera.

---

## 🌐 Página Web Oficial + Discord

Toda la información del proyecto está disponible en el sitio web oficial: capturas interactivas, historia, changelog, roadmap público, FAQ, guías de instalación, SEO/IndexNow y disponibilidad en 3 idiomas (ES / EN / PT).

### 👉 **[https://omegaalpha10.github.io/OmegaSolver/](https://omegaalpha10.github.io/OmegaSolver/)**

se a creeado yb byevo SERVER DE DISCROD para ayudar al soporte, comunicacion y crear una comunidad, UNETE con este enlace ya!:

### 👉 **[Unirse al servidor de Discord](https://discord.gg/pHA2rC2Q9w)**

---

## 📥 Instalación por terminal

Elige tu gestor de paquetes favorito (todos verificados por SHA-256):

### Windows

#### winget *(en revisión por Microsoft)*

El paquete nativo está en revisión oficial del catálogo de winget:

```powershell
winget install OmegaAlpha10.OmegaSolver
```

### Scoop ✅

```powershell
scoop bucket add omega https://github.com/OMEGAALPHA10/Scoop-Bucket
scoop install omega/omegasolver
```

### PowerShell de una línea (el "curl" de Windows) ✅

Descarga el último release estable, **verifica su SHA-256** contra el `SHA256SUMS.txt` oficial, instala en `%LOCALAPPDATA%\Programs\OmegaSolver`, crea el acceso directo y agrega al PATH. Sin administrador:

```powershell
irm https://raw.githubusercontent.com/OMEGAALPHA10/OmegaSolver/main/install.ps1 | iex
```

### Descarga directa con curl ✅

```powershell
curl -L -o OmegaSolver-Setup.exe https://github.com/OMEGAALPHA10/OmegaSolver/releases/latest/download/OmegaSolver-Setup-5.1.1.exe
```

*(el enlace `latest/download` siempre apunta al último release estable)*

### Chocolatey *(en revisión por moderación de Chocolatey.org)*

El paquete `omegasolver 5.1.1` está preparado para el catálogo comunitario. Cuando se apruebe, la instalación será:

```powershell
choco install omegasolver -y
```

### Linux (`x86_64` · Beta)

```bash
# AppImage universal
chmod +x OmegaSolver-5.1.1-x86_64.AppImage && ./OmegaSolver-5.1.1-x86_64.AppImage

# Debian / Ubuntu / Linux Mint
sudo apt install ./omega-solver_5.1.1_amd64.deb

# Fedora / RHEL / openSUSE
sudo dnf install ./omega-solver-5.1.1-2.x86_64.rpm
```

### macOS (`arm64` / `x64` · Beta)

```bash
# Homebrew (fórmula directa en el repositorio, sin tap externo)
brew install https://raw.githubusercontent.com/OMEGAALPHA10/OmegaSolver/main/Formula/omega-solver.rb

# O desde el paquete .tar.gz de Releases (ejemplo Apple Silicon):
tar -xzf OmegaSolver-v5.1.1-osx-arm64.tar.gz
xattr -cr OmegaSolver.app
open OmegaSolver.app
```

> ⚠️ Verifica siempre los SHA-256 publicados en cada release (`SHA256SUMS.txt`, `SHA256SUMS-linux.txt` y `SHA256SUMS-macos.txt`).

---

## ⚡ Rendimiento Verificado

> **Misma PC, misma carga y la misma tarea: la V4.4.4 (PowerShell) tardó ~27,4 s en abrir y la V5.1.0 ~11,0 s (−60 %, 2,5× más rápida). El tiempo de CPU hasta tener la ventana bajó de ~9,8 s a ~5,7 s (≈1,7× menos).**
>
> No es una estimación: se ejecutó el **`.exe` real de cada versión**, con permisos de administrador, cronometrando hasta que la ventana principal respondió. La V4.4.4 se copió a `%TEMP%` para no escribir nada dentro de su carpeta original.

### 🖥️ Equipo de prueba

| Componente | Especificación |
|---|---|
| **Procesador** | Intel(R) Celeron(R) CPU N3350 @ 1.10 GHz |
| **Núcleos lógicos** | 2 |
| **RAM instalada** | 4,00 GB · 2133 MHz |
| **Almacenamiento** | Disco mecánico de 58 GB (≈50 GB usados) |
| **Sistema operativo** | Windows 11 Pro · build 26200 |
| **Antivirus** | Microsoft Defender activo |
| **Carga del equipo** | Aplicaciones abiertas durante la prueba (editor, navegador, etc.) |

### 🔬 Metodología

1. Se ejecuta el **`.exe` oficial de cada versión**, no un script de prueba.
2. Sesión **elevada** (administrador).
3. Antes de cada corrida se cierran las instancias previas: el **mutex de instancia única** impediría abrir una segunda ventana.
4. El cronómetro va desde `Start-Process` hasta que existe una ventana `OmegaSolver V5.1` **que responde**.
5. RAM: *working set* tras 3 s de inactividad.
6. Se usa la **mediana de 3 arranques por versión** para reducir el ruido del disco y del antivirus (medición de diciembre de 2026).

### 📊 Resultados

| Métrica | V4.4.4 (PowerShell) | **V5.1.0 (C#)** | Cambio |
|---|---:|---:|---:|
| **Arranque hasta la ventana** | ~27,4 s | **~11,0 s** | 🟢 **−60 % · 2,5× más rápido** |
| **CPU hasta la ventana** | ~9,8 s | **~5,7 s** | 🟢 **≈1,7× menos** |
| **RAM en reposo (3 s)** | ~216 MB | ~245 MB | 🟡 +13 % (+29 MB) |
| **Distribución** | 170 archivos (~1,5 MB) | **1 `.exe` (59,9 MB)** | ✅ Un solo archivo |
| **Dependencias** | PowerShell 5.1 + .NET Framework | **Ninguna** (runtime incluido) | ✅ Autocontenido |

```text
ARRANQUE HASTA LA VENTANA — misma PC (menor = mejor)
══════════════════════════════════════════════════════════════

  V4.4.4  ███████████████████████████████████████  27,4 s
  V5.1.0  ███████████████                            11,0 s
          ╰───────────────────┬──────────────────╯
                              │
                      −60 % · 2,5× más rápida  ✅
```

### 🆕 Comparativa reciente: V5.1.0 vs V5.1.1 *(diciembre 2026)*

> **En el mismo equipo ya liberado (8,5 GB libres en `C:`, misma metodología de 3 corridas), la V5.1.1 arranca un 15,2 % más rápido (`4,17 s` vs `4,92 s`), reduce ligeramente la CPU (`−3,5 %` mediana / `−6,0 %` promedio) y ofrece una estabilidad 12× superior (rango de apenas `0,15 s` frente a `1,98 s` en la V5.1.0).**

<div align="center">
  <img src="docs/screenshots/benchmark-v510-v511.png" alt="Comparativa de rendimiento OmegaSolver V5.1.0 vs V5.1.1" width="100%">
</div>

| Métrica (mediana de 3 corridas) | V5.1.0 | **V5.1.1** | Cambio |
|---|---:|---:|---:|
| **Arranque hasta la ventana** | 4,92 s | **4,17 s** | 🟢 **−15,2 % (−0,75 s)** |
| **Estabilidad (rango mín–máx)** | 3,81–5,79 s (1,98 s) | **4,14–4,29 s (0,15 s)** | 🟢 **12× menos dispersión** |
| **CPU hasta la ventana** | 3,97 s | **3,83 s** | 🟢 **−3,5 % (−0,14 s)** |
| **RAM Working Set (3 s reposo)** | **312,6 MB** | 323,7 MB | 🟡 +3,6 % (+11,0 MB) |
| **RAM Privada (3 s reposo)** | **200,1 MB** | 209,8 MB | 🟡 +4,8 % (+9,7 MB) |
| **Tamaño del `.exe`** | 59,86 MB | 59,91 MB | ⚪ +0,1 % (+0,05 MB) |

<details>
<summary>Ver las 3 corridas individuales (datos sin procesar)</summary>

| Versión | Corrida | Arranque (s) | CPU (s) | RAM WS (MB) | RAM Privada (MB) |
|---|---:|---:|---:|---:|---:|
| V5.1.0 | 1 | 5,787 | 4,594 | 303,89 | 189,75 |
| V5.1.0 | 2 | 3,811 | 3,516 | 312,63 | 200,12 |
| V5.1.0 | 3 | 4,916 | 3,969 | 313,57 | 200,13 |
| **V5.1.1** | 1 | 4,292 | 3,672 | 311,86 | 199,52 |
| **V5.1.1** | 2 | 4,143 | 3,828 | 323,66 | 209,77 |
| **V5.1.1** | 3 | 4,169 | 3,859 | 324,40 | 209,89 |

</details>

> [!NOTE]
> Estas cifras no se mezclan directamente con la tabla anterior (`V4.4.4 ~27,4 s vs V5.1.0 ~11,0 s`) porque se midieron con menos carga de disco y **8,5 GB libres en `C:`**. El incremento de **~10–11 MB** de RAM en la V5.1.1 responde a la integración del ecosistema de extensiones `.omegaext`.

### 🧠 ¿Por qué arranca más rápido?

- **La V4 interpretaba y cargaba**: *dot-sourcing* de 170 archivos `.ps1` en cada inicio y compilación del C# incrustado con `csc.exe` antes de dibujar la ventana.
- **La V5 ya está compilada**: el código nativo y el runtime de .NET viajan dentro del `.exe`; al abrirlo solo se carga y se muestra la ventana.
- **Menos fricción con el antivirus**: Defender ya no escanea 170 scripts en cada arranque; escanea un único binario firmado.

> [!NOTE]
> La RAM sube ~29 MB porque el proceso incluye el runtime nativo de WPF. Es un coste fijo y estable, no acumulativo; el arranque y la CPU son las métricas que más se notan en el uso diario. En un equipo con SSD la diferencia de tiempo se reduce, pero la ventaja de CPU y de distribución se mantiene.

---

## 🔁 De PowerShell a C#: qué cambió en la V5

La V5 **sí reescribe y renueva**: la lógica pasó de 170 scripts de PowerShell a C# nativo y la interfaz se **rediseñó en WPF** (barra lateral nueva, tienda renovada, centro de descargas, extensiones y temas), conservando el flujo que los usuarios de la V4 ya conocían. Los XAML viajan como recursos incrustados dentro del `.exe`. Desde la **V5.1.1**, además, Windows, Linux y macOS conviven en el mismo repositorio compartiendo versión y motor base.

| | **V4.4.4** | **V5.1.1** |
|---|---|---|
| **Lenguaje** | PowerShell 5.1 + C# incrustado | **C# nativo (.NET 10)** |
| **Plataformas** | Solo Windows | **Windows + Linux (`x64`) + macOS (`arm64`/`x64`, beta)** |
| **Interfaz** | XAML en archivos del árbol | **XAML incrustado** en el `.exe` |
| **Entrega** | ZIP: lanzador + 170 archivos | **1 binario autocontenido + paquetes nativos** |
| **Descargas** | Sin centro de descargas | **Centro global: HTTP + winget con cola en segundo plano** |
| **Tienda** | Catálogo simple | **Detección real de apps instaladas · Abrir / Desinstalar** |
| **Extensiones** | No disponible | **Sistema `.omegaext` + OmegaUtility (beta)** |
| **Runtime** | PowerShell del sistema + .NET Framework | **.NET 10 incluido** |
| **Traducciones** | `strings.json` + parches | **738 claves × ES/EN/PT** |
| **Temas** | `themes.json` | **18 temas + 6 subpaletas** |
| **Instalación** | Extraer ZIP y ejecutar | **Instalador dual, portátil, `.deb`, `.rpm`, `AppImage`, Homebrew** |
| **Firma** | Solo el lanzador `.exe` | **`.exe` + instalador firmados + `SHA256SUMS`** |

### 🗂️ Estructura del proyecto

```text
OmegaSolver/
├── Windows-5.1.1/                  proyecto WPF (.NET 10 · net10.0-windows · single-file)
│   ├── App.xaml / App.xaml.cs      arranque, mutex de instancia única, tema inicial
│   ├── Cli.cs                      modos de consola (--version, --selftest, ...)
│   ├── OmegaSolver.csproj          net10.0-windows · WPF · single-file
│   ├── app.manifest                requireAdministrator + DPI
│   ├── icon.ico
│   ├── Core/                       rutas, logs, i18n, temas, ajustes, perfil,
│   │                               diario de cambios, restauración, scheduler,
│   │                               hardware, diagnóstico, procesos, actualizaciones
│   ├── UI/                         MainWindow + ventana de carga
│   ├── Modules/
│   │   ├── Cleanup/                motor y destinos de limpieza
│   │   ├── Extensions/             gestor de extensiones (.omegaext) y OmegaUtility
│   │   ├── Store/                  tienda de apps (winget)
│   │   ├── Share/                  compartir archivos (Robocopy / FTP)
│   │   ├── Manual/                 manual detallado
│   │   └── Toolbox/                operaciones de reparación, reporte de limpieza
│   ├── Features/                   Ajustes, Office ODT, herramientas de uso rápido,
│   │                               acciones rápidas, autolimpieza, botones propios,
│   │                               tweaks, perfiles, políticas
│   ├── Resources/
│   │   ├── Views/                  XAML incrustado (Settings, Office, Store, ...)
│   │   ├── strings.json / strings_v5.json
│   │   ├── themes.json             temas y subpaletas
│   │   ├── store_*.json            catálogo de la tienda
│   │   ├── manual_*.txt            manual básico/avanzado (3 idiomas)
│   │   ├── winutil_manual_*.txt    manual de herramientas de uso rápido
│   │   └── omega-*.b64             logos
│   ├── scripts/                    publish, instalador, firma, winget, benchmark
│   └── installer/                  Inno Setup, licencia, notas, manifiestos winget
├── Linux-5.1.1/                    proyecto Linux (.NET 10 · linux-x64)
├── MacOS-5.1.1/                    proyecto macOS (.NET 10 · osx-arm64 / osx-x64)
├── packaging/                      recetas AppImage, .deb, .rpm, AUR, Flatpak, Homebrew
├── Formula/omega-solver.rb         fórmula Homebrew directa sin tap externo
├── guias/                          guías de publicación (PUBLICACION-CUENTAS.md)
└── docs/                           web oficial (GitHub Pages, SEO, IndexNow)
```

La lógica de Windows (SFC, DISM, CHKDSK, winget, Office ODT, puntos de restauración, red, registro) se ejecuta con APIs y procesos del sistema; PowerShell del sistema solo se usa para dos tareas puntuales (puntos de restauración y botones personalizados), nunca como dependencia de la app.

---

## ✅ Lo que se mantiene y lo que mejora frente a la V4.4.4

| Se mantiene igual | Mejora en la V5.1.1 |
|---|---|
| Flujo general de trabajo | Arranque 2,5× más rápido y ~1,7× menos CPU |
| Modo básico y modo avanzado | Un único `.exe`; sin ZIP ni árbol de scripts |
| Limpieza, reparación, red, tienda, Office, manual | Repositorio unificado para Windows, Linux y macOS |
| Temas (18) y subpaletas (6) | Instalador con elección **completa / portátil** |
| Idiomas ES / EN / PT | Sistema de extensiones `.omegaext` con **OmegaUtility (beta)** |
| Perfil Empresa / Hogar | Firma digital en `.exe` **y** en el instalador + `SHA256SUMS` |
| Reversión de cambios reversibles | Reporte emergente tras cada limpieza |
| Botones personalizados y rutas propias | Herramientas de uso rápido también en modo básico |
| Sin telemetría ni cuentas | Integración con winget, Homebrew, `.deb`, `.rpm` y `AppImage` |

---

## ✨ Última versión: V5.1.1

### 🆕 Novedades de la V5.1.1
- **Repositorio unificado multiplataforma:** Windows (`Windows-5.1.1/`), Linux (`Linux-5.1.1/`) y macOS (`MacOS-5.1.1/`) viven ahora en el mismo repositorio y comparten número de versión.
- **Paquetes Linux y builds macOS (beta):** lanzamientos en `AppImage`, `.deb`, `.rpm` y `tar.gz` (`linux-x64`), más `.tar.gz` para macOS (`osx-arm64` y `osx-x64`), con recetas en `packaging/` y guía de publicación (`guias/PUBLICACION-CUENTAS.md`).
- **Homebrew sin tap externo:** la fórmula vive en el mismo repositorio (`Formula/omega-solver.rb`) e instala por URL directa.
- **Web oficial optimizada (GitHub Pages):** carga diferida de imágenes (`loading="lazy"` + `decoding="async"`), metadatos SEO completos (`canonical`, OpenGraph, `theme-color`, `preconnect`), `robots.txt`, `sitemap.xml`, clave **IndexNow** y verificación de Google Search Console.
- **OmegaUtility (beta):** primera extensión `.omegaext` con manifiesto, permisos, catálogo de tweaks declarativo firmado y verificación SHA-256 (snapshot previo, verificación posterior y reversibilidad).

### 📥 Base V5.1.0 incluida
- **Centro de descargas global:** cola en segundo plano para archivos HTTP e instalaciones de winget, con progreso, velocidad y cancelación; la ventana principal nunca se bloquea.
- **Tienda inteligente:** detección real de apps instaladas (registro de Windows + shims de winget + caché); el botón «Obtener» pasa a «Abrir / Desinstalar» y las instalaciones ya no se quedan colgadas.
- **Catálogo ampliado:** Windows Server 2025, Tails 7, Rocky Linux 10.1, AlmaLinux 10.1, Win32 Disk Imager y UNetbootin, con guías de uso paso a paso para Rufus, Ventoy y Etcher.
- **Pulido visual:** fuera la línea blanca superior de la ventana; los diálogos respetan el tema oscuro.

### ⚡ Reescritura nativa en C# (base V5.0.0)
- **Un único `OmegaSolver.exe` autocontenido:** no requiere instalar PowerShell ni .NET.
- Interfaz WPF renovada: barra lateral nueva, tienda, centro de descargas y 18 temas.
- Arranque ~2,5× más rápido y ~1,7× menos CPU que la V4.4.4 en el mismo equipo.

### 📦 Instalador con dos modos
- **Instalación completa:** accesos directos, desinstalador, tareas de Windows y datos en `%ProgramData%\OmegaSolver`.
- **Versión portátil:** sin iconos ni tareas; los datos quedan en `OmegaSolver-data` junto al `.exe`, ideal para USB o pruebas.
- Se elige desde el propio asistente o con `/PORTABLE=1`.

### 🧰 Herramientas de uso rápido
- Menú por secciones con ajustes ON/OFF, disponible **tanto en modo básico como avanzado**.
- **Manual propio** integrado, pensado para quienes vienen de WinUtil.
- **Punto de restauración** antes de aplicar cambios.

### 🗑️ Limpieza transparente
- **Reporte emergente** tras cada limpieza: qué se eliminó, cuánto espacio y dónde.
- **Autolimpieza mejorada:** por intervalo, diaria a una hora fija o al iniciar Windows; cierre opcional de navegadores.
- Rutas personalizadas y botones propios (con argumentos, confirmación, orden y prueba).

### ⚙️ Ajustes rediseñados
- Menos ruido: idioma y tema siguen en la barra principal.
- Comportamiento, perfil, autolimpieza, rutas, botones personalizados y panel avanzado en un solo lugar.

### 🔧 Reparación y diagnóstico
- SFC, DISM, CHKDSK, desfragmentación y modo de alto rendimiento.
- Diagnóstico del equipo con recomendaciones personalizadas.
- Puntos de restauración, gestor de programas de inicio y gestor de archivos bloqueados.

### 🛒 Tienda y extras
- Tienda de apps sobre **winget** con catálogo, categorías y **detección real de apps instaladas** (Abrir / Desinstalar).
- Instalador de **Office** con descarga oficial (365, LTSC 2024, 2021, 2019, 2016 y apps individuales).
- Compartir archivos entre PC y móvil por red local (Robocopy / FTP).
- Limpieza de controladores obsoletos y herramientas de red (DNS, Winsock, QoS).

### 🌐 Idiomas y temas
- **Español, English y Português** (738 claves por idioma).
- **18 temas** y **6 subpaletas** de OMEGASOLVER style.

---

## 📥 Instalación

### Opción 1 — Instalador Windows (recomendada)

1. Descarga **`OmegaSolver-Setup-5.1.1.exe`** desde [Releases](https://github.com/OMEGAALPHA10/OmegaSolver/releases/tag/v5.1.1).
2. Ejecútalo y acepta el UAC (la app requiere administrador).
3. Elige **Instalación completa** o **Versión portátil** y sigue el asistente.

Instalación silenciosa (para despliegues):

```bat
OmegaSolver-Setup-5.1.1.exe /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP-
```

Modo portátil directo desde el instalador:

```bat
OmegaSolver-Setup-5.1.1.exe /PORTABLE=1
```

### Opción 2 — Portátil Windows (un solo archivo)

1. Descarga **`OmegaSolver.exe`** (o **`OmegaSolver-5.1.1-portable.zip`**).
2. Colócalo en una carpeta escribible (USB, Documentos, etc.).
3. Ejecútalo; creará `OmegaSolver-data` a su lado.

No necesita instalación, ni permisos de escritura en `Program Files`, ni el ZIP de la V4.

### Opción 3 — Linux (`x86_64` · Beta)

Descarga el paquete para tu distribución desde [Releases](https://github.com/OMEGAALPHA10/OmegaSolver/releases/tag/v5.1.1):

- **AppImage:** `OmegaSolver-5.1.1-x86_64.AppImage`
- **Debian / Ubuntu / Mint:** `omega-solver_5.1.1_amd64.deb`
- **Fedora / RHEL / openSUSE:** `omega-solver-5.1.1-2.x86_64.rpm`
- **Tarball universal:** `OmegaSolver-v5.1.1-linux-x64.tar.gz`

### Opción 4 — macOS (Beta)

1. Descarga `OmegaSolver-v5.1.1-osx-arm64.tar.gz` (Apple Silicon) o `OmegaSolver-v5.1.1-osx-x64.tar.gz` (Intel) desde [Releases](https://github.com/OMEGAALPHA10/OmegaSolver/releases/tag/v5.1.1).
2. Descomprime, ejecuta `xattr -cr OmegaSolver.app` y abre `OmegaSolver.app` (o instala con `brew install https://raw.githubusercontent.com/OMEGAALPHA10/OmegaSolver/main/Formula/omega-solver.rb`).

### Opción 5 — winget (pendiente de aprobación)

El manifiesto ya está preparado (`OmegaAlpha10.OmegaSolver`, versión 5.1.1). Cuando sea aprobado en `microsoft/winget-pkgs`:

```powershell
winget install OmegaAlpha10.OmegaSolver
```

> [!NOTE]
> Hasta que el PR sea aprobado, `winget` no encontrará el paquete. Usa el instalador o el `.exe` portátil.

### Verificar integridad

Descarga **`SHA256SUMS.txt`** (Windows y source), **`SHA256SUMS-linux.txt`** o **`SHA256SUMS-macos.txt`** desde la release y compara:

```powershell
Get-FileHash .\OmegaSolver-Setup-5.1.1.exe -Algorithm SHA256
Get-FileHash .\OmegaSolver.exe -Algorithm SHA256
Get-FileHash .\OmegaSolver-5.1.1-portable.zip -Algorithm SHA256
Get-FileHash .\OmegaSolver-5.1.1-source.zip -Algorithm SHA256
```

```bash
sha256sum -c SHA256SUMS-linux.txt --ignore-missing
```

| Archivo | Plataforma | Verificación oficial |
|---|---|---|
| `OmegaSolver-Setup-5.1.1.exe` | Windows | Ver `SHA256SUMS.txt` en la release |
| `OmegaSolver.exe` | Windows | Ver `SHA256SUMS.txt` en la release |
| `OmegaSolver-5.1.1-portable.zip` | Windows | Ver `SHA256SUMS.txt` en la release |
| `OmegaSolver.cer` | Windows | Ver `SHA256SUMS.txt` en la release |
| `OmegaSolver-5.1.1-source.zip` | Todas | Ver `SHA256SUMS.txt` en la release |
| `OmegaSolver-5.1.1-x86_64.AppImage` | Linux | Ver `SHA256SUMS-linux.txt` en la release |
| `omega-solver_5.1.1_amd64.deb` | Linux | Ver `SHA256SUMS-linux.txt` en la release |
| `omega-solver-5.1.1-2.x86_64.rpm` | Linux | Ver `SHA256SUMS-linux.txt` en la release |
| `OmegaSolver-v5.1.1-linux-x64.tar.gz` | Linux | Ver `SHA256SUMS-linux.txt` en la release |
| `OmegaSolver-v5.1.1-osx-arm64.tar.gz` | macOS (Beta) | Ver `SHA256SUMS-macos.txt` en la release |
| `OmegaSolver-v5.1.1-osx-x64.tar.gz` | macOS (Beta) | Ver `SHA256SUMS-macos.txt` en la release |

> Los hashes corresponden a los binarios finales publicados (**ya firmados** en el caso de Windows): si firmas o recompilas por tu cuenta, cambian.

---

## 🔐 Verificación de firma

Ambos ejecutables de Windows están firmados con Authenticode (SHA-256) y sellados con timestamp:

| Dato | Valor |
|---|---|
| **Firmante** | `CN=OMEGA_ALPHA` |
| **Huella (SHA-1)** | `8FBA8DB7360958B573834E576E0F7439EB9C9FD7` |
| **Válido hasta** | 2029-09-22 |
| **Estado** | `Valid` en `.exe` y en el instalador |

Comprobación rápida:

```powershell
Get-AuthenticodeSignature .\OmegaSolver.exe | Format-List Status, SignerCertificate
Get-AuthenticodeSignature .\OmegaSolver-Setup-5.1.1.exe | Format-List Status, SignerCertificate
```

También puedes verlo desde el Explorador: clic derecho → **Propiedades** → **Firmas digitales**.

> [!WARNING]
> El certificado es **autofirmado**. La firma es criptográficamente válida, pero Windows puede mostrar **SmartScreen / "editor desconocido"** porque no hay reputación ni cadena hacia una CA pública. Eso no significa que el archivo esté alterado: comprueba el SHA-256 y, si quieres, importa `OmegaSolver.cer` en **Entidades de certificación raíz de confianza**.
>
> La firma cubre el `.exe` y el instalador de Windows. Linux, macOS y el código fuente se verifican mediante sus archivos `SHA256SUMS`.

---

## 🖥️ Requisitos

| Requisito | Detalle |
|---|---|
| **Sistema operativo** | Windows 10 (build 17763 / 1809 o superior) o Windows 11 · Linux x64 (beta) · macOS arm64/x64 (beta) |
| **Arquitectura** | x64 (y arm64 en macOS) |
| **Permisos (Windows)** | Administrador (la app lo solicita al arrancar) |
| **Runtime** | **Ninguno**: .NET 10 va incluido en el binario |
| **PowerShell** | No hay que instalarlo (Windows ya trae 5.1 para tareas puntuales) |
| **RAM** | 4 GB recomendados |
| **Disco** | ~60 MB para el `.exe` portátil; ~60 MB instalado + datos |
| **Conexión** | Solo para tienda winget, descarga de Office y comprobación de actualizaciones |

---

## 📂 Datos generados (y cómo revertir)

OmegaSolver guarda todo **localmente**; no hay cuentas ni telemetría.

| Modo | Carpeta de estado |
|---|---|
| **Instalada** | `%ProgramData%\OmegaSolver` |
| **Portátil** | `<carpeta del .exe>\OmegaSolver-data` |

Contenido habitual:

```text
OmegaSolver-data/  (o %ProgramData%\OmegaSolver)
├── settings.json           ajustes (comportamiento, autolimpieza, rutas, botones)
├── profile.txt             perfil Empresa / Hogar
├── theme.txt               tema seleccionado
├── language.txt            idioma (ES / EN / PT)
├── omega-subcolor.txt      subpaleta
├── low-mode.txt            modo de gráficos reducido
├── reversible-state.json   cambios reversibles aplicados
├── omega-warning.ack       aviso de riesgos aceptado
├── ecm-prompt.ack          aviso de energía/ECM aceptado
├── extensions\             extensiones .omegaext instaladas (ej. OmegaUtility)
├── journal\                diario JSON de operaciones
├── reports\                reportes de limpieza
├── logs\                   registros y crash.txt
├── odt\                    archivos temporales del instalador de Office
└── winget-index.json       caché del catálogo de la tienda
```

- **Revertir cambios:** botón **"Revertir cambios"** en la ventana principal; usa `reversible-state.json` y el diario.
- **Desinstalar:** desde **Configuración → Aplicaciones** o el desinstalador de OmegaSolver. Los datos de `%ProgramData%\OmegaSolver` puedes conservarlos o borrarlos a mano.
- **Desde la V4:** los ajustes **no se migran automáticamente**; puedes desinstalar o borrar la carpeta antigua de la V4.4.4.

---

## 🛠️ Código abierto y compilación

OmegaSolver es **software libre bajo GPL-3.0**. El código fuente completo de esta versión se publica en el repositorio y, para esta release, como **`OmegaSolver-5.1.1-source.zip`** en los assets de [v5.1.1](https://github.com/OMEGAALPHA10/OmegaSolver/releases/tag/v5.1.1).

### Compilar el `.exe` (Windows)

Requisitos: **.NET 10 SDK** y, para el instalador, **Inno Setup 6**.

```powershell
git clone https://github.com/OMEGAALPHA10/OmegaSolver.git
cd OmegaSolver\Windows-5.1.1
dotnet build -c Release
```

O con el script del proyecto, que además ejecuta el autotest y publica un único `.exe`:

```powershell
powershell -ExecutionPolicy Bypass -File scripts\publish.ps1
```

Resultado: `dist\win-x64\OmegaSolver.exe`.

### Compilar Linux y macOS (Beta)

```powershell
# Linux (desde Linux-5.1.1/)
powershell -ExecutionPolicy Bypass -File Linux-5.1.1\build_linux_beta.ps1

# macOS (desde MacOS-5.1.1/)
powershell -ExecutionPolicy Bypass -File MacOS-5.1.1\build_mac_beta.ps1
```

### Instalador

```powershell
powershell -ExecutionPolicy Bypass -File scripts\make-installer.ps1
```

Resultado: `dist\OmegaSolver-Setup-5.1.1.exe` (Inno Setup 6, modo completo/portátil, 3 idiomas).

### Firma y winget

```powershell
# Firma el .exe, reconstruye el setup con el binario firmado, firma el setup
# y actualiza el SHA-256 del manifiesto de winget.
powershell -ExecutionPolicy Bypass -File scripts\sign-release.ps1 -Pfx "D:\cert.pfx"
```

```powershell
# Recalcular el hash del instalador en el manifiesto
powershell -ExecutionPolicy Bypass -File scripts\update-winget-manifest.ps1

# Validar los manifiestos
winget validate --manifest installer\winget
```

### Modos de consola (usuarios avanzados)

```text
OmegaSolver.exe --version             muestra la versión
OmegaSolver.exe --selftest [ruta]     autotest interno y escribe un reporte
OmegaSolver.exe --uicheck             valida que el XAML incrustado carga
OmegaSolver.exe --datacheck           valida temas, idiomas y catálogos
OmegaSolver.exe --clean-safe          limpieza segura sin interfaz
OmegaSolver.exe --restore-point       crea un punto de restauración
OmegaSolver.exe --cleanup-targets     lista los destinos de limpieza
```

### Benchmarks

```powershell
powershell -ExecutionPolicy Bypass -File scripts\benchmark.ps1
```

Compara la V5 publicada contra la V4.4.4 (copiada a `%TEMP%`, sin tocar el original) y mide arranque, CPU y RAM.

---

## 🧪 Solución de problemas

| Síntoma | Causa | Solución |
|---|---|---|
| SmartScreen bloquea el `.exe` | Certificado autofirmado sin reputación | Verifica el SHA-256 y la firma; elige "Más información → Ejecutar de todas formas" |
| Gatekeeper bloquea la app en macOS | Build beta sin notarización de Apple | Ejecuta `xattr -cr OmegaSolver.app` antes de abrirla |
| "OmegaSolver ya se encuentra en ejecución" | Quedó una instancia abierta o colgada | Ciérrala desde el Administrador de tareas y reintenta |
| El instalador pide administrador | Es obligatorio para SFC, DISM, servicios y tareas | Acepta el UAC |
| La versión portátil no guarda ajustes | Carpeta sin permisos de escritura | Muévela a una carpeta escribible (USB, Documentos) |
| `winget install` no encuentra el paquete | El manifiesto aún no fue aprobado | Usa el instalador o el `.exe` portátil |
| El antivirus marca el `.exe` | Binario nuevo, poca reputación | Comprueba la firma y añade una exclusión **solo si confías en el origen** |
| Office no descarga | Sin conexión o bloqueo de red | Revisa la conexión; la descarga es oficial de Microsoft |

Los registros están en `logs\` dentro de la carpeta de estado; `crash.txt` recoge errores de arranque.

---

## 📜 Historial de versiones

| Versión | Arquitectura | Destacado |
|---|---|---|
| **V5.1.1** | **C# · .NET 10 · Multiplataforma** | Repositorio unificado (Windows/Linux/macOS), paquetes Linux, builds macOS beta, Homebrew sin tap, SEO/IndexNow, OmegaUtility (beta) |
| V5.1.0 | C# · .NET 10 · WPF · 1 `.exe` | Centro de descargas global, tienda con detección real de apps, más SO y herramientas, guías USB |
| V5.0.0 | C# · .NET 10 · WPF · 1 `.exe` | Reescritura nativa, instalador dual, reporte de limpieza, herramientas de uso rápido, winget |
| V4.4.4 | PowerShell + PS12EXE | Modular (170 archivos), Office ODT, Ajustes, perfil, acciones rápidas |
| V4.4.1 | PowerShell + PS12EXE | Lanzador `.exe` + árbol modular |
| V4.4 | PowerShell + PS12EXE | Primera modular estable |
| V4.3 | PowerShell (monolítico) | Base de funciones actuales |

Las versiones anteriores se conservan en [Releases](https://github.com/OMEGAALPHA10/OmegaSolver/releases).

---

## 💬 Comunidad y soporte (Discord)

Únete al servidor oficial de **OmegaSolver** para recibir ayuda directa, seguir los lanzamientos automáticos y compartir tus extensiones `.omegaext`:

### 👉 **[Unirse al servidor de Discord](https://discord.gg/pHA2rC2Q9w)**

- **🛠️ Soporte en foros:** `#soporte-windows`, `#soporte-linux-macos` y `#reporte-de-bugs` con plantillas y etiquetas organizadas.
- **🚀 Lanzamientos en tiempo real:** `#releases` conectado directamente a GitHub Releases y `#enlaces-oficiales` con comandos verificados.
- **🧩 Ecosistema `.omegaext`:** `#catalogo-omegaext` y `#desarrollo-extensiones` para `OmegaUtility` y nuevas creaciones.
- **💡 Sugerencias y comunidad:** `#sugerencias` con votación, `#general-es` y `#general-en-pt`.
- **🛡️ Seguridad privada:** `#reporte-seguridad` enlazado al canal privado de [GitHub Security Advisories](https://github.com/OMEGAALPHA10/OmegaSolver/security/advisories/new).

> [!TIP]
> ¿Tienes dudas con un error? Pásate por el foro correspondiente con tu **versión**, **sistema operativo** y el archivo `logs\crash.txt` si existe. Nunca compartas contraseñas, API keys ni certificados `.pfx`.

---

## 🤝 Contribuciones

- 🐞 **Errores:** abre un [Issue](https://github.com/OMEGAALPHA10/OmegaSolver/issues) con la versión, el idioma, los pasos y, si puedes, `logs\crash.txt`.
- 💡 **Ideas:** issues con etiqueta de mejora; describe el caso de uso, no solo el botón.
- 🔧 **Pull requests:** mantén el estilo del proyecto, prueba en modo básico y avanzado, y no rompas la paridad de idiomas.
- ⭐ **Difusión:** una estrella ayuda a que más gente lo encuentre.

---

## 📄 Licencia

Este proyecto se distribuye bajo **GNU General Public License v3.0**. Consulta [LICENSE](https://github.com/OMEGAALPHA10/OmegaSolver/blob/main/LICENSE) para el texto completo.

```text
OmegaSolver - Suite de diagnóstico, mantenimiento y optimización para Windows, Linux y macOS
Copyright (C) 2025-2026 OmegaAlpha10

Este programa es software libre: puedes redistribuirlo y/o modificarlo
bajo los términos de la GNU GPL v3 publicada por la Free Software Foundation.
Se distribuye SIN GARANTÍA, sin siquiera la garantía implícita de
COMERCIABILIDAD o IDONEIDAD PARA UN PROPÓSITO PARTICULAR.
```

Si distribuyes una versión modificada, **debes publicar también el código fuente** bajo la misma licencia.

---

## 🙏 Créditos

- **Desarrollado por:** OMEGA_ALPHA (OmegaAlpha10).
- **Interfaz y filosofía:** inspirada en la simplicidad de WinUtil y en el estilo visual de OMEGASOLVER.
- **Tecnologías:** .NET 10, WPF, System.Management, Inno Setup, winget.
- **Asistencia de IA:** port a C#, revisión de código y documentación.

<div align="center">

**Si OmegaSolver te resulta útil, deja una ⭐ en el repositorio.**

[⬆ Volver arriba](#-omegasolver-v511) · [📥 Releases](https://github.com/OMEGAALPHA10/OmegaSolver/releases) · [🌐 Sitio web](https://omegaalpha10.github.io/OmegaSolver/) · [💬 Discord](https://discord.gg/pHA2rC2Q9w)

Hecho con 🇻🇪 por OmegaAlpha10

</div>


