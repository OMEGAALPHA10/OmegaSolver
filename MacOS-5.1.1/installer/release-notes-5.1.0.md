# ✨ OmegaSolver V5.1.0 ✨ — "Descargas, Tienda y Pulido"

**Fecha de publicación:** 2 de diciembre de 2026
**Requisitos:** Windows 10 (build 1809+) o Windows 11 · 64-bit · Permisos de administrador
**Licencia:** GNU General Public License v3.0 (GPL-3.0)

OmegaSolver V5.1.0 estrena un **centro de descargas global**, una **tienda que ahora sí reconoce lo que ya tienes instalado**, catálogo ampliado de sistemas operativos con **guías de uso**, y varios arreglos de interfaz pedidos por la comunidad.

---

## Destacados

### 🌐 Centro de descargas global
- Cola en segundo plano para archivos HTTP y para instalaciones de `winget`: la ventana principal **nunca se bloquea**.
- Nueva sección **"Descargas"** en el menú lateral, con contador de tareas activas y tarjetas por tarea: barra de progreso, bytes, velocidad, tiempo restante y fase actual.
- Controles por descarga: cancelar, reintentar, quitar, vaciar finalizadas, abrir archivo y abrir carpeta. Los archivos se guardan en `%USERPROFILE%\Downloads\OmegaSolver`.
- Aviso al cerrar si hay descargas activas.

### 🏪 Tienda: detección real de apps instaladas
- El botón **"Obtener" ahora cambia a "Abrir" / "Desinstalar"** cuando la app ya está instalada.
- Detección en tres capas: claves de desinstalación del **registro** (HKLM 64/32 y HKCU), **shims de paquetes portables** de winget (`%LOCALAPPDATA%\Microsoft\WinGet\Links`) y caché de `winget list` como respaldo. Antes, en equipos con `winget list` lento, la detección fallaba siempre.
- Las instalaciones de winget ya no se quedan colgadas: se lanzan con `--disable-interactivity` y la ruta completa de `winget.exe`, y "Abrir" encuentra los paquetes portables (Rufus y similares, que no crean acceso directo en el menú Inicio).

### 💿 Más sistemas operativos y guías
- Catálogo ampliado: **Windows Server 2025** (evaluación 180 días) y **15 distribuciones Linux** (Ubuntu 24.04 LTS, Linux Mint 22.3, Debian 13.8, Arch, Fedora 45, Pop!_OS 24.04, Zorin OS 18, Manjaro, Kali 2026.3, openSUSE Leap 16.1, EndeavourOS, MX Linux 23, **Tails 7**, **Rocky Linux 10.1** y **AlmaLinux 10.1**), además de las builds de comunidad Show OS 3.2 PRO y TomexOS 11.
- Más complementos de USB con descarga directa: Rufus 4.16, Ventoy 1.1.18, balenaEtcher 2.1.9, **Win32 Disk Imager 1.0** y **UNetbootin 702**.
- **Botón "Guía de uso"** con manual paso a paso en español, inglés y portugués para Rufus, Ventoy y las herramientas de grabación.

### 🖥️ Arreglos de interfaz
- **Eliminada la línea blanca superior** de la ventana (marco nativo visible con escalado de pantalla > 100 %).
- Controles de diálogos (casillas, listas, barras de scroll) con el mismo tema oscuro del resto de la app.

---

## Contenido de la release

| Archivo | Descripción |
| --- | --- |
| **`OmegaSolver-Setup-5.1.0.exe`** | **Recomendado.** Instalador con modo completo o portátil. |
| **`OmegaSolver.exe`** | Versión portátil: un solo archivo, sin instalación. |
| **`SHA256SUMS.txt`** | Hashes SHA-256 de ambos ejecutables. |
| `OmegaSolver.cer` | Certificado público, solo para usuarios avanzados (opcional). |
| `OmegaSolver-5.1.0-source.zip` | Código fuente completo (GPL-3.0). |

> `OmegaSolver-Setup-5.1.0.exe` es también el archivo que usa **winget**, por eso conserva ese nombre exacto.

---

## Instalación

### Instalación completa (recomendada)
1. Descarga `OmegaSolver-Setup-5.1.0.exe`.
2. Ejecútalo y acepta el UAC (requiere administrador).
3. Elige **Instalación completa** y sigue el asistente.

### Versión portátil
1. Descarga `OmegaSolver.exe` (o elige el modo portátil en el instalador).
2. Colócalo en una carpeta escribible.
3. Ejecútalo; creará `OmegaSolver-data` a su lado.

---

## Integridad

```
SHA-256:
OmegaSolver-Setup-5.1.0.exe  F7D378C73691E72E3201E4AF6B8876ED9BF5B4321C9DD5C8BF4090E327AE4A5A
OmegaSolver.exe              DE34B8E6D1BAA2C83F5BFB45420AF7CFC0FBAC273C1E3C933F65B12E6BA64264
```

Verificación en PowerShell:

```powershell
Get-FileHash .\OmegaSolver-Setup-5.1.0.exe -Algorithm SHA256
```

---

## Notas

- ⚠️ **SmartScreen:** el certificado es autofirmado, así que Windows puede mostrar "editor desconocido". La firma es válida (CN=OMEGA_ALPHA); el aviso desaparece con un certificado de una CA.
- 🗂️ Datos: instalada → `%ProgramData%\OmegaSolver`; portátil → `OmegaSolver-data` junto al `.exe`.
- 🔁 Desde la V5.0.0: el instalador actualiza en el mismo lugar; si usabas el modo portátil y pasas al completo, se elimina `portable.flag` automáticamente.
- 📦 **winget:** manifiestos actualizados para `microsoft/winget-pkgs` (`OmegaAlpha10.OmegaSolver`). Tras la aprobación: `winget install OmegaAlpha10.OmegaSolver`.
- 🐞 Reporta fallos en [Issues](https://github.com/OmegaAlpha10/OmegaSolver/issues).
- 📜 Licencia GPL-3.0. Código fuente en el [repositorio](https://github.com/OmegaAlpha10/OmegaSolver).

---

**Hecho con 🇻🇪 por OmegaAlpha10.**
