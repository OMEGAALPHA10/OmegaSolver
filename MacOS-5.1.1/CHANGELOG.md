# Historial de Cambios - OmegaSolver

## [5.1.0] - 2026-12-02

### Corregido
- **Detección de apps instaladas en la tienda**: ya no depende solo del caché de `winget list` (que caducaba a los 120 s en equipos lentos y dejaba el botón "Obtener" sin cambiar a "Abrir/Desinstalar"). Ahora se comprueban, en orden: las claves de desinstalación del registro (HKLM 64/32 y HKCU, con caché de 60 s), los shims de paquetes portables en `%LOCALAPPDATA%\Microsoft\WinGet\Links` (Rufus y similares) y por último el caché de `winget list`. El caché del registro se invalida tras cada instalación/desinstalación.
- **Botón "Abrir" con paquetes portables**: si el comando de apertura no existe, se busca el shim creado por winget en `WinGet\Links` antes de rendirse.
- **Instalaciones que se quedaban a medias**: `winget install` ahora se lanza con `--disable-interactivity` (ningún instalador puede bloquear la cola esperando entrada) y se resuelve la ruta completa de `winget.exe` (el alias de WindowsApps puede no estar en PATH en sesiones elevadas).
- **Línea blanca superior** (marco nativo visible a escalados > 100 %): la ventana principal y la tienda usan ahora `WindowChrome` (CaptionHeight 0, GlassFrameThickness 0, borde de resize de 6 px); el arrastre sigue por DragMove y el borde oscuro DWM se mantiene.

### Añadido
- **Centro de descargas global** (`DownloadCenter`): cola en segundo plano para archivos HTTP y procesos de winget, con máximo de 2 archivos y 1 instalación simultáneos. La ventana principal nunca se bloquea.
- **Sección "Descargas" en el menú lateral**, con contador de tareas activas en el propio botón. Ventana con tarjetas por tarea: barra de progreso, bytes recibidos/total, velocidad, tiempo restante y fase actual.
- **Controles por descarga**: cancelar (con limpieza del `.part`), reintentar, quitar, vaciar finalizadas, abrir archivo y abrir carpeta. Los archivos se guardan en `%USERPROFILE%\Downloads\OmegaSolver`.
- **Progreso de winget en la tienda**: instalar y desinstalar pasan por la cola con fases (resolver/descargar/instalar) y porcentaje cuando `winget` lo emite; se puede cancelar en cualquier momento y la tienda sigue navegable.
- **Catálogo de sistemas operativos ampliado**: Windows 11/10 y ediciones Enterprise de evaluación, Windows Server 2025 (evaluación 180 días); 15 distribuciones Linux (Ubuntu 24.04 LTS, Linux Mint 22.3, Debian 13.8, Arch, Fedora 45, Pop!_OS 24.04, Zorin OS 18, Manjaro, Kali 2026.3, openSUSE Leap 16.1, EndeavourOS, MX Linux 23, Tails 7, Rocky Linux 10.1 y AlmaLinux 10.1); Show OS 3.2 PRO y TomexOS 11.
- **Descarga directa desde la app** de las ISOs de Ubuntu, Mint, Debian, Arch y Kali, y de Rufus 4.16, Ventoy 1.1.18, balenaEtcher 2.1.9, Win32 Disk Imager 1.0 y UNetbootin 702, con botón "Descargar ahora" y confirmación visual de la cola.
- **Guías de uso** en la sección de descargas de SO: botón "Guía de uso" con manual paso a paso en ES/EN/PT para Rufus, Ventoy y las herramientas de grabación (balenaEtcher, Win32 Disk Imager, UNetbootin).
- **Aviso al cerrar** la ventana principal si hay descargas activas, con opción de cancelarlas todas.

### Cambiado
- **Instalador 5.1.0** regenerado (completa y portátil): versión, textos, metadatos y nombres de archivo actualizados. Si se instala el modo completo sobre una instalación portátil, se elimina `portable.flag` para evitar que la app siga guardando datos junto al `.exe`.
- **Versión**: `5.1.0` en el ejecutable, manifiesto, títulos de ventana, pies de Manual y Extensiones, y scripts de publicación/winget.
- **Nuevas claves de idioma** (ES/EN/PT): sección Descargas, aviso de cierre, catálogo de sistemas, `Os_GuideBtn` y `Os_WarnUsb`.

### Notas
- La tienda mantiene su indicador "En cola…" mientras la tarea está activa; al terminar refresca la lista de `winget` y el estado instalado.
- El enlace de comunidad (Show OS / TomexOS) sigue abriendo la fuente del autor; la descarga directa solo se ofrece cuando existe un enlace oficial estable.

## [5.0.0] - 2026-11-21

### Añadido
- **Aplicación nativa en C#**: OmegaSolver deja de ser un script de PowerShell y pasa a una aplicación WPF sobre **.NET 10**, publicada como **un único `OmegaSolver.exe` autocontenido**. No requiere instalar PowerShell ni .NET: el runtime viaja dentro del ejecutable.
- **Instalador con dos modos** (Inno Setup 6): **instalación completa** (accesos directos, desinstalador, tareas de Windows y datos en `%ProgramData%\OmegaSolver`) o **versión portátil** (sin iconos ni tareas; datos en `OmegaSolver-data` junto al `.exe`). También se puede forzar con `/PORTABLE=1`.
- **Herramientas de uso rápido**: menú por secciones con ajustes ON/OFF y **manual propio integrado**, disponible tanto en **modo básico** como en **modo avanzado**, con **punto de restauración** antes de aplicar cambios.
- **Reporte de limpieza emergente**: tras cada limpieza se muestra qué se eliminó, cuánto espacio se liberó y en qué rutas.
- **Modos de consola para usuarios avanzados**: `--version`, `--selftest`, `--uicheck`, `--datacheck`, `--clean-safe`, `--restore-point` y `--cleanup-targets`.
- **Manifiestos de winget** (esquema 1.10.0) para `OmegaAlpha10.OmegaSolver`, con instalador Inno y hash del setup; validados localmente con `winget validate`.
- **ZIP de código fuente** adjunto a la release (`OmegaSolver-5.0.0-source.zip`) para cumplir con la GPLv3.
- **Firma digital del `.exe` y del instalador** (`CN=OMEGA_ALPHA`, SHA-256 con timestamp de DigiCert), junto con `SHA256SUMS.txt` y el certificado público `.cer`.

### Cambiado
- **Arquitectura**: de un árbol de 170 archivos PowerShell con lanzador PS12EXE a **un único `.exe` nativo de 59,8 MB**. El XAML y las traducciones se conservan como **recursos incrustados**, con los mismos marcadores `@@clave@@` de la versión scripted.
- **Interfaz**: idéntica a la V4.4.4 —mismos paneles, botones, textos, temas y animaciones—, con los ajustes mínimos que exige la nueva arquitectura.
- **Distribución**: ya no se descarga un ZIP modular ni hace falta mantener `App.ps1` junto al ejecutable. La **V4.4.4 se conserva** como release histórica.
- **Autolimpieza ampliada**: por intervalo, **diaria a una hora fija** o **al iniciar Windows**, con cierre opcional de navegadores.
- **Panel de Ajustes reorganizado**: comportamiento, perfil, autolimpieza, rutas, botones personalizados y opciones avanzadas en un solo lugar; idioma y tema permanecen en la barra principal.
- **Idiomas y temas**: **738 claves por idioma** (ES / EN / PT) y **18 temas + 6 subpaletas**, verificados con `--datacheck`.
- **Datos**: instalada usa `%ProgramData%\OmegaSolver`; portátil usa `OmegaSolver-data` junto al `.exe`. Los ajustes de la V4 **no se migran automáticamente**.

### Rendimiento
Medido en la misma PC (Celeron N3350, 4 GB de RAM, disco mecánico, Defender activo), ejecutando el `.exe` oficial de cada versión con permisos de administrador y usando la mediana de las ejecuciones válidas:

- **Arranque hasta la ventana**: ~27,4 s (V4.4.4) → **~12,9 s** (V5.0.0). **2,1× más rápido** (−53 %).
- **CPU hasta la ventana**: ~9,8 s → **~3,6 s**. **≈2,6× menos**.
- **RAM en reposo**: ~216 MB → **~271 MB** (+25 %, +55 MB) por el runtime nativo de WPF. Coste fijo y estable.
- **Distribución**: 170 archivos (~1,5 MB) → **1 `.exe` (59,8 MB)**. Menos fricción con antivirus/SmartScreen: un solo binario firmado en lugar de 170 scripts.

### Corregido
- **Script de firma** (`scripts\sign-release.ps1`): detección de la raíz del proyecto sin depender del directorio actual, carga del PFX con fallback de flags (`EphemeralKeySet` → `Exportable` → `DefaultKeySet`), servidores de timestamp alternativos y aceptación de certificados autofirmados (`UnknownError` / `NotTrusted`) verificando el cambio de hash y la huella del firmante.
- **Etiqueta duplicada en modo básico**: el encabezado y el botón de "Herramientas de uso rápido" mostraban el mismo texto; el botón ahora dice **"Abrir herramientas"** en ES / EN / PT.
- **Proporción del botón Guardar** en Ajustes: corregido el tamaño del pie (Guardar / Cancelar / Logs).
- **Sección "Apariencia" duplicada** en Ajustes: eliminada; los controles de terminal y fondo quedaron dentro de **Comportamiento**.

### Documentación
- **README reescrito para la V5**: arquitectura nativa, instalación (instalador / portátil / winget), rendimiento medido, firma, requisitos, datos generados, compilación y solución de problemas.
- **Notas de la release V5.0.0** con destacados, tabla de rendimiento y contenido de la release.
- **Código fuente publicado** en el repositorio y como ZIP en la release, con instrucciones de compilación, firma y validación de winget.

### Licencia
- Distribuido bajo la licencia GNU General Public License v3.0 (GPL-3.0).

---

## [4.4.4] - 2026-10-25

### Añadido
- **Instalador de Office (modo avanzado)**: descarga e instala Microsoft Office con la **Office Deployment Tool oficial**, directo desde los servidores de Microsoft.
  - Suites disponibles: **Microsoft 365, Office LTSC 2024, Office 2021, Office 2019 y Office 2016**.
  - En **Windows 7 / 8.x** solo se ofrece Office 2016 (la última compatible con ese sistema).
  - **Aplicaciones individuales**: elige una a una entre Word, Excel, PowerPoint, Outlook, OneNote, Publisher, Access, OneDrive y Teams — las no elegidas se excluyen de la instalación.
  - Arquitectura **x64 / x86**, canal de actualización (365) e idioma (es-es / en-us / pt-br).
  - La activación de Office requiere la **licencia propia** del usuario (cuenta o clave de Microsoft).
- **Panel de Ajustes** (botón ⚙ junto a "Analizar PC"):
  - **Botones personalizados**: crea botones con el nombre que quieras que ejecutan tus scripts `.ps1`, `.cmd` o `.bat`.
  - **Rutas de limpieza personalizadas**: carpetas del usuario que se limpian con cualquier botón de limpieza existente.
  - **Autolimpieza programada**: cada X minutos (a elección del usuario), con opción de ejecución en **segundo plano** sin ventanas.
  - **Log a disco** con botón para abrir la carpeta de logs.
- **Perfil del equipo al primer inicio**: elige entre equipo **EMPRESARIAL** o **DE HOGAR**. Con perfil empresarial se desactivan las acciones que pueden chocar con las políticas de dominio (GPO): restablecer red, QoS, plan de energía, limpiezas profundas, CHKDSK /f y DISM /ResetBase. La elección se recuerda.
  - **Cambiar el perfil desde Ajustes**: nuevo botón **"Cambiar perfil..."** que vuelve a mostrar el diálogo EMPRESARIAL / HOGAR en caliente y re-aplica el gating GPO al instante, sin reiniciar la app.
  - **Volver a preguntar al iniciar**: botón **"Preguntar al iniciar"** en la misma tarjeta. Borra la elección guardada para que el diálogo inicial EMPRESARIAL / HOGAR vuelva a aparecer en el próximo arranque.
- **Barra de basura real**: el panel principal muestra la cantidad real de basura detectada (medida, no estimada) y se refresca tras cada limpieza.
- **Acciones rápidas** junto a la barra de basura: *Limpieza en 1-Clic*, *Reparar todo* y **Todo-en-1-Clic** (limpieza + DNS + papelera + SFC + DISM + Winsock + re-análisis en una sola acción).
- **Sub-diálogos de opciones para DISM y CHKDSK** (modo avanzado): elige exactamente qué hará cada herramienta antes de ejecutarla.
- **`OmegaSolver.exe`**: nuevo ejecutable compilado con PS12EXE que actúa como lanzador de la versión modular. Solicita UAC al abrir y requiere los archivos del `.zip` extraídos junto a él.

### Cambiado
- **Código fuente 100% modular**: el script monolítico se reorganizó en un árbol de **170 archivos** (`App.ps1` + `Core/`, `UI/`, `Modules/`, `Workers/`, `Features/`) cargados por dot-sourcing en el orden exacto del original. La app se distribuye como `.zip` con el árbol completo y su ejecutable.
- Versión actualizada a **4.4.4** en toda la interfaz, títulos de ventana y punto de restauración.

### Corregido
- **Icono de PowerShell en la barra de tareas**: al ejecutarse dentro de `powershell.exe`, Windows mostraba el icono genérico de PowerShell. La ventana ahora declara un **AppUserModelID propio** (`OMEGA_ALPHA.OmegaSolver`) y asigna `Window.Icon` al **logo embebido de OmegaSolver**, por lo que la barra de tareas muestra el logo de la app.
- **`OmegaSolver.exe` no abría / mostraba error de script**: el lanzador usaba `[System.Windows.MessageBox]` sin cargar WPF, tipo que no existe en el runspace interno de PS12EXE — el aviso de error fallaba y el `.exe` se cerraba con una excepción en lugar de mostrar la app. Ahora el lanzador carga `PresentationFramework` antes de cualquier diálogo y arranca `powershell.exe` con ruta absoluta, `-STA` y **sin consola negra** (`CreateNoWindow`).
- **Exe suelto fuera del zip**: `_release\OmegaSolver.exe` es sólo una copia para revisar propiedades; **no funciona solo** porque necesita `App.ps1` y las carpetas `Core/ UI/ Modules/ Workers/ Features/` a su lado. Ahora, si falta `App.ps1`, el exe muestra un aviso claro en vez de fallar.
- **Advertencia de locale en la compilación** (`Failed to load locale data C`): se compila con `-Locale en`, eliminando el aviso y el riesgo de errores de parseo en sistemas con locale no-inglés.

### Documentación
- **README con la arquitectura modular explicada**: nueva sección especial que detalla por qué se pasó del `.ps1` único al árbol de 170 archivos, por qué ahora es **obligatorio descargar el `.zip` completo** y por qué el `.exe` debe estar **junto a `App.ps1`**.
- **Benchmark real V4.4.1 vs V4.4.4**: se ejecutaron los **`.exe` oficiales** de ambas versiones en frío, en el mismo equipo y sesión elevada. Bajo la misma carga, la V4.4.4 abrió en **346,9 s** frente a **1120,0 s** del `.exe` final de V4.4.1 (−69,0 %; el otro build de V4.4.1 midió **754,5 s**). Con el equipo descargado, la V4.4.4 arrancó en **27,75 s y 57,2 s**. Metodología, intentos fallidos y limitaciones quedan documentados en el README.

### Licencia
- Distribuido bajo la licencia GNU General Public License v3.0 (GPL-3.0).

---

## [4.4.1] - 2026-10-12

### Añadido
- **Motor asíncrono (`Invoke-OmegaAsync`)**: todas las operaciones pesadas (diagnóstico, unidades, update check, detección de ECM, limpieza, restore point, startup manager, informe de hotfixes, tienda winget) corren en **runspaces de fondo**. La UI nunca se congela.
- **Overlay de carga no bloqueante (`Invoke-OmegaTaskAsync`)**: los pasos del overlay rotan de verdad mientras el trabajo pesado se ejecuta en segundo plano, con reloj en vivo y mensaje real leído desde archivo de progreso.
- **Errores visibles (`Show-OmegaTaskError`)**: cuando una tarea de botón falla (sync o async), ahora se muestra un diálogo con tipo de excepción, código HResult y detalle — además del registro en el log.
- **Limpieza detallada con reporte por ubicación**: cada limpieza indica exactamente qué eliminó — por cada path: número de archivos y MB liberados + total general.
- **`Invoke-OmegaHiddenCmd`**: helper para lanzar comandos nativos (`ipconfig`, `netsh`, `powercfg`, `takeown`, `icacls`) sin ventanas de consola. Compatible con `ps12exe -noConsole`.
- **Modo Watchdog**: si una tarea asíncrona excede su límite de tiempo, el overlay se cierra forzosamente y se libera la UI.

### Cambiado
- **CPU idle**: reducido de 66-75 % a **menos del 10 %** en gráficos modestos. Las 5 ventanas WPF (principal, carga, tienda, compartir, manual) ahora usan `AllowsTransparency="False"` — sin layered window = sin coste de composición.
- **Cold start**: reducido **casi a la mitad** en hardware modesto. Medido en Celeron N3350: **61.35 s → 33.61 s (-45.2 %)**.
- **Consistencia de arranque**: la varianza bajó **-74 %** (σ ±22.03 s → ±5.74 s). El arranque ahora es predecible.
- **`Get-HotFix` → registro CBS** para el informe de actualizaciones. De 8-11 s (medido en N3350) a **<0.5 s**.
- **`SystemProfile`** por `Test-Path` a System32 en vez de `Get-Command` — **10× más rápido** (~0.6 s ahorrado).
- **`Win32_OperatingSystem` eliminado** del perfil inicial — el registro ya provee `ProductName`, `DisplayVersion`, `Build` y `UBR`.
- **Favicons de la tienda** a 44/96 px (`DecodePixelWidth`) en vez de 128/256 px — menos RAM y menos CPU de decodificación.
- **Logo de carga** decodificado una sola vez y cacheado con `Freeze()`.
- **Brushes con `Freeze()`** y `GC.Collect()` tras diagnóstico/limpieza para liberar memoria.

### Corregido
- **🛒 Winget Live — panel de detalle**: el bug crítico de V4.4 está **resuelto**. Al hacer clic en una tarjeta de resultado de la búsqueda en vivo, el panel de detalle ahora se abre correctamente. El fallo estaba en el fallback del icono, que escribía `.Text` sobre un control `<Image>`.
  - Fallback de icono ahora distingue entre `TextBlock` e `Image`.
  - `Show-OmegaAppDetailFn` blindada con try/catch + error visible.
  - Soporte completo para `PSCustomObject` **y** `hashtable` en el panel de detalle.
  - Los resultados live heredan la descripción del catálogo curado.
  - `winget list` ya no bloquea la apertura de la tienda: la caché se calienta en segundo plano y se re-renderiza al terminar.
- **Bug de Limpieza 1-Clic**: en V4.4 reportaba como "eliminados" los GB de basura **restante** (medidos después de borrar). Ahora mide **antes** de borrar y reporta los GB realmente liberados.
- **Runspaces de fondo cancelados al cerrar la ventana** — sin hangs al salir de la app.
- **Hilos y handles residuales** liberados tras cada tarea asíncrona.

### Licencia
- Distribuido bajo la licencia GNU General Public License v3.0 (GPL-3.0).

---

## [4.4] - 2026-10-03

### Añadido
- **Logo embebido** en pantalla de carga (Base64 PNG transparente, sin dependencias externas).
- **Emblema OmegaSolver** en el encabezado del manual de usuario.
- **Emojis contextuales** en los ítems del manual según su función: 🔧 reparación, 🔍 escaneo/diagnóstico, 🗑️ limpieza, 🌐 red, 🛡️ seguridad, 💾 disco, ⚡ rendimiento, 🧹 mantenimiento, 📁 compartir, 🔄 actualizar, 🔒 bloqueados, ⚙️ controladores.
- **Botones de actualización** con icono refresh (🔄) en lugar de la flecha ASCII `<-`.
- **Flecha Unicode ↔** en las descripciones de métodos de transferencia (Robocopy / FTP) para evitar corrupción de caracteres.
- **Tema Gradiente (Uzi Post-Cyn)** reparado con símbolo Unicode limpio (`⚪`) consistente con el resto de sub-paletas.

### Cambiado
- **Compilador migrado de PS2EXE a PS12EXE** (v0.6.9+). Ahora el proyecto requiere **PowerShell 7.x** como entorno de compilación.
- **Firma digital con SHA256 + Timestamp DigiCert** aplicada después de la compilación, evitando bugs del sub-intérprete de ps12exe con `SecureString`.
- **Codificación estricta UTF-8 con BOM** en todos los archivos `.ps1` para preservar acentos, eñes y caracteres especiales al compilar.
- **Función `Get-OmegaString`** reescrita con acceso seguro por índice en lugar de `.ContainsKey()`, evitando crashes por conversión de hashtables a `PSCustomObject` durante el empaquetado.
- **Funciones de idioma** (`Get-OmegaLanguage`, `Save-OmegaLanguage`, `Apply-OmegaLanguage`) restauradas tras haber sido eliminadas por scripts de procesamiento agresivos.

### Corregido
- **Crashes al abrir** causados por funciones de idioma faltantes en el script principal.
- **Mojibake** en el manual de usuario (tildes corruptas → caracteres Unicode válidos).
- **XML malformado** en la ventana de Compartir Archivos por Red (caracteres `<` y `>` sin escapar).
- **Placeholders residuales** (`Search`, `Web`, `Cart`, `Dev`) eliminados de las cadenas i18n ES/EN/PT.
- **Asteriscos flotantes** en títulos de manual, badges y prefijos de ítems reemplazados por símbolos ASCII/Unicode limpios.

### Conocido (resuelto en 4.4.1)
- ~~**Winget Live**: al hacer clic en una tarjeta de resultado de la búsqueda en vivo, no se abre el panel de detalle.~~ **Corregido en 4.4.1.**

### Licencia
- Distribuido bajo la licencia GNU General Public License v3.0 (GPL-3.0).

---

## [4.3] - 2026

### Añadido
- Firma digital integrada con certificado público `.cer` disponible en el repositorio.
- Compilado optimizado mediante PS2EXE.
- Reparación automatizada para fallos de Windows Update en Windows 10 y 11.
- Limpieza profunda del almacén de componentes `WinSxS`.

### Mejoras
- Optimización del procesamiento de archivos temporales del sistema y de usuario.
- Mejoras de rendimiento en la ejecución de scripts PowerShell base.

### Licencia
- Distribuido bajo la licencia GNU General Public License v3.0 (GPL-3.0).

---

## [4.2] - 2026

### Añadido
- Tema visual "OMEGASOLVER style" con 6 sub-paletas neón.
- Custom Chrome (barra de título personalizada sin decoración nativa).
- Layout balanceado en Modo Básico (2 columnas).
- Instancia única (Mutex).

### Mejoras
- Enumeración rápida de archivos (10-50x más rápido).
- Detección DPI con triple fallback.

---

## [4.0] - 2026

### Añadido
- Interfaz WPF completa con 17 temas visuales.
- Manual de usuario bilingüe adaptativo.
- Protección SSD (bloqueo de desfragmentación en discos sólidos).
- Sistema de reversión de cambios.

---

## [3.9] y anteriores
Ver releases previas en el repositorio.
