# ✨ OmegaSolver V5.0.0 ✨ — Native C# Rewrite

**Fecha de publicación:** 21 de noviembre de 2026
**Requisitos:** Windows 10 (build 1809+) o Windows 11 · 64-bit · Permisos de administrador
**Licencia:** GNU General Public License v3.0 (GPL-3.0)

OmegaSolver deja de ser un script de PowerShell: **V5 es una aplicación nativa en C# (.NET 10 + WPF)**. Un único `.exe` autocontenido, la misma interfaz de la V4.4.4, todas sus funciones y un arranque **2,1× más rápido**.

---

## Destacados

### ⚡ Reescritura nativa en C#
- Un único `OmegaSolver.exe` autocontenido: no requiere PowerShell ni .NET instalado.
- Arranque ~2,1× más rápido y ~2,6× menos CPU que la V4.4.4.
- Interfaz WPF idéntica a la versión anterior: mismos módulos, mismos botones, mismo flujo.

### 📦 Instalador con dos modos
- **Instalación completa:** accesos directos, desinstalador, tareas de Windows y datos en `%ProgramData%\OmegaSolver`.
- **Versión portátil:** sin iconos ni tareas; los datos quedan en `OmegaSolver-data` junto al `.exe`, ideal para USB.
- Se elige desde el propio instalador o con `/PORTABLE=1`.

### 🧰 Herramientas de uso rápido
- Menú por secciones con ajustes ON/OFF, disponible **tanto en modo básico como avanzado**.
- **Manual propio** integrado, pensado para quienes vienen de WinUtil.
- Punto de restauración antes de aplicar cambios.

### 🗑️ Limpieza más transparente
- **Reporte emergente** tras cada limpieza: qué se eliminó, cuánto espacio y dónde.
- **Autolimpieza mejorada:** por intervalo, diaria a una hora fija o al iniciar Windows; cierre opcional de navegadores.
- Rutas personalizadas y botones propios (con argumentos, confirmación, orden y prueba).

### ⚙️ Ajustes rediseñados
- Menos ruido: idioma y tema siguen en la barra principal.
- Comportamiento, perfil, autolimpieza, rutas, botones personalizados y panel avanzado en un solo lugar.

### 🌐 Idiomas y temas
- **Español, English y Português** (738 claves por idioma).
- **18 temas** y **6 subpaletas** de OMEGASOLVER style.

---

## Rendimiento (misma PC, disco mecánico)

| Métrica | V4.4.4 | V5.0.0 | Mejora |
| --- | --- | --- | --- |
| Arranque hasta la ventana | ~27,4 s | ~12,9 s | **2,1× más rápido** |
| CPU hasta la ventana | ~9,8 s | ~3,6 s | **~2,6× menos** |
| RAM tras 4 s | ~216 MB | ~271 MB | +25 % |
| Distribución | 170 archivos (PowerShell) | 1 `.exe` (59,8 MB) | — |

> La RAM sube ~25 % por el runtime nativo de WPF; no afecta el uso diario. Cifras medianas de dos ejecuciones.

---

## Contenido de la release

| Archivo | Descripción |
| --- | --- |
| **`OmegaSolver-Setup-5.0.0.exe`** | **Recomendado.** Instalador con modo completo o portátil. |
| **`OmegaSolver.exe`** | Versión portátil: un solo archivo, sin instalación. |
| **`SHA256SUMS.txt`** | Hashes SHA-256 de ambos ejecutables. |
| `OmegaSolver.cer` | Certificado público, solo para usuarios avanzados (opcional). |

> `OmegaSolver-Setup-5.0.0.exe` es también el archivo que usa **winget**, por eso conserva ese nombre exacto.

---

## Instalación

### Instalación completa (recomendada)
1. Descarga `OmegaSolver-Setup-5.0.0.exe`.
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
OmegaSolver-Setup-5.0.0.exe  037C6E087D25148B42EA61E71FC5C237D6A5950CF0B4374A78EC4FCE76A07528
OmegaSolver.exe              321A46DEDEC68AA9820002953EFEB54AA2AE96EF1E136178BE0A6E455819F1A8
```

Verificación en PowerShell:

```powershell
Get-FileHash .\OmegaSolver-Setup-5.0.0.exe -Algorithm SHA256
```

---

## Notas

- ⚠️ **SmartScreen:** si el certificado es autofirmado, Windows puede mostrar "editor desconocido". La firma es válida; el aviso desaparece con un certificado de una CA (idealmente EV).
- 🗂️ Datos: instalada → `%ProgramData%\OmegaSolver`; portátil → `OmegaSolver-data` junto al `.exe`.
- 🔁 Desde la V4: puedes desinstalar/borrar la carpeta antigua; los ajustes no se migran automáticamente.
- 📦 **winget:** manifiestos preparados para `microsoft/winget-pkgs` (`OmegaAlpha10.OmegaSolver`). Tras la aprobación: `winget install OmegaAlpha10.OmegaSolver`.
- 🐞 Reporta fallos en [Issues](https://github.com/OmegaAlpha10/OmegaSolver/issues).
- 📜 Licencia GPL-3.0. Código fuente en el [repositorio](https://github.com/OmegaAlpha10/OmegaSolver).

---

**Hecho con 🇻🇪 por OmegaAlpha10.**
