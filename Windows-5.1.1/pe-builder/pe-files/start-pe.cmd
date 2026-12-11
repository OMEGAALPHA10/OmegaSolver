@echo off
title OmegaUtility PE - OmegaSolver ecosistema
rem UTF-8 en consola: sin esto, los acentos del menu se pintan mal (codepage OEM).
chcp 65001 >nul
echo.
echo  [OmegaUtility] Paso 1/2: wpeinit — instalando drivers PnP...
echo  [OmegaUtility] (sin red virtual: puede tardar unos minutos en VM)
echo.
wpeinit
echo.
echo  [OmegaUtility] wpeinit terminado (rc=%errorlevel%).
echo  [OmegaUtility] Paso 2/2: lanzando el shell de OmegaUtility...
echo.
if exist "%~dp0omega-pe.ps1" (
    powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0omega-pe.ps1"
) else (
    echo.
    echo  [OmegaUtility PE] ERROR: no se encontro omega-pe.ps1
    echo  Abriendo consola de emergencia...
    echo.
    cmd
)
