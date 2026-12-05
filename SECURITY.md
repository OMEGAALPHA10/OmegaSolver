# Política de Seguridad — OmegaSolver

Gracias por ayudarnos a mantener OmegaSolver seguro. Este documento explica qué versiones reciben soporte y cómo reportar una vulnerabilidad de forma responsable.

## Versiones con soporte

| Versión | Soporte de seguridad | Notas |
| ------- | -------------------- | ----- |
| 5.1.x   | :white_check_mark: Sí | Versión estable actual (C# .NET 10 + WPF) |
| 5.0.x   | :x: No | Sustituida por 5.1.0: actualiza desde [Releases](https://github.com/OmegaAlpha10/OmegaSolver/releases) |
| 4.x.x (PowerShell) | :warning: Solo críticos | Rama antigua; se revisan fallos graves pero no recibe arreglos planificados |
| < 4.0   | :x: No | No uses estas versiones: son históricas y no reciben parches |

## Cómo reportar una vulnerabilidad

**NO abras un issue público ni una discusión** para reportar vulnerabilidades: eso expone a los usuarios antes de que exista el parche.

Usa el canal privado de GitHub:

1. Ve a **[Reportar una vulnerabilidad (advisory privado)](https://github.com/OmegaAlpha10/OmegaSolver/security/advisories/new)**
2. Describe:
   - Versión afectada (`OmegaSolver.exe --version`) y modo de instalación (instalador o portable).
   - Windows y arquitectura donde ocurre.
   - Pasos mínimos para reproducir el problema.
   - Impacto que percibes (datos borrados de más, escalamiento de privilegios, ejecución de comandos, etc.).
   - Si aplica: prueba de concepto, capturas o logs (`logs\*.log`).

## Qué esperar

- **Acuse de recibo:** dentro de las primeras **72 horas**.
- **Primera evaluación** (si es vulnerabilidad real, su severidad y plan): alrededor de **7 días**.
- Si se confirma, se trabajará en un parche y se publicará un **release con nota de seguridad**; el reportante queda acreditado en los créditos (salvo que prefiera el anonimato).
- Si se descarta, se explicará el motivo (fuera de alcance, no reproducible, comportamiento esperado, etc.).

## Alcance

**Dentro del alcance:**
- El instalador firmado y el ejecutable portable publicados en Releases oficiales.
- La web de GitHub Pages (`omegaalpha10.github.io/OmegaSolver`) en lo referente a suplantación/inyección.
- El repositorio de manifiestos de winget asociado al proyecto.

**Fuera del alcance:**
- Ejecutar acciones destructivas contra ti mismo con la app (OmegaSolver es una herramienta de mantenimiento que borra/ajusta cosas a propósito: usarla contra tu propio sistema no es una vulnerabilidad).
- Reportes de versiones sin soporte salvo escalación crítica trivial.
- Ingeniería social contra el desarrollador o testers.

## Beta privada (macOS)

La beta `v5.2.0-beta-macos` es de circulación restringida. Si encuentras algo en ella, repórtalo por el mismo canal de advisories indicando `v5.2.0-beta-macos` y el `.log` del Reporte Beta.

## Divulgación coordinada

Seguimos el modelo de **divulgación coordinada**: pedimos que no publiques detalles hasta que el parche esté disponible (normalmente 90 días como máximo desde el reporte).

— Fabian (OMEGA_ALPHA), 2026
