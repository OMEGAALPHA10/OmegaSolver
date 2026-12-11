#Requires -Version 5.1
<#
    Compila OmegaSolver V5 como un unico .exe autocontenido (win-x64).
    No firma: el .exe debe firmarse MANUALMENTE con el PFX despues de publicar.
    Uso:
        powershell -ExecutionPolicy Bypass -File scripts\publish.ps1
        powershell -ExecutionPolicy Bypass -File scripts\publish.ps1 -SkipTests
#>
[CmdletBinding()]
param(
    [switch]$SkipTests,
    [string]$Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$proj = Join-Path $root 'OmegaSolver.csproj'
$outDir = Join-Path $root "dist\win-x64"
$dotnet = (Get-Command dotnet.exe -ErrorAction SilentlyContinue).Source
if (-not $dotnet) { $dotnet = 'C:\Program Files\dotnet\dotnet.exe' }
if (-not (Test-Path $dotnet)) { throw "No se encontro dotnet.exe. Instala el SDK .NET 10." }

function Write-Step([string]$Text) { Write-Host "`n=== $Text ===" -ForegroundColor Cyan }
function Format-Size([long]$Bytes) {
    if ($Bytes -ge 1GB) { return ('{0:N2} GB' -f ($Bytes / 1GB)) }
    if ($Bytes -ge 1MB) { return ('{0:N1} MB' -f ($Bytes / 1MB)) }
    return ('{0:N0} KB' -f ($Bytes / 1KB))
}

Write-Step 'SDK'
& $dotnet --version
if ($LASTEXITCODE -ne 0) { throw 'dotnet --version fallo.' }

# El SDK extrae y compila en %TEMP%; se avisa si hay muy poco espacio.
$free = (Get-PSDrive C).Free
Write-Host ("Espacio libre en C: {0}" -f (Format-Size $free))
if ($free -lt 3GB) { throw 'Se necesitan al menos 3 GB libres en C: para compilar y publicar.' }

if (Test-Path $outDir) { Remove-Item $outDir -Recurse -Force }

Write-Step 'Restaurar y compilar'
& $dotnet build $proj -c $Configuration -v m
if ($LASTEXITCODE -ne 0) { throw 'La compilacion fallo.' }

if (-not $SkipTests) {
    Write-Step 'Autotest (--selftest)'
    $built = Join-Path $root "bin\$Configuration\net10.0-windows\OmegaSolver.exe"
    if (-not (Test-Path $built)) { throw "No se encontro el binario compilado: $built" }
    $report = Join-Path $env:TEMP 'omega-selftest.txt'
    if (Test-Path $report) { Remove-Item $report -Force }
    & $built --selftest $report | Out-Null
    $code = $LASTEXITCODE
    if (Test-Path $report) { Get-Content $report | ForEach-Object { Write-Host "  $_" } }
    if ($code -ne 0) { throw "El autotest fallo (codigo $code). Revisa $report" }
    Write-Host '  Autotest OK.' -ForegroundColor Green
}

Write-Step 'Publicar unico .exe autocontenido'
& $dotnet publish $proj -c $Configuration -r win-x64 --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true `
    -p:DebugType=None -p:DebugSymbols=false `
    -o $outDir
if ($LASTEXITCODE -ne 0) { throw 'La publicacion fallo.' }

$exe = Join-Path $outDir 'OmegaSolver.exe'
if (-not (Test-Path $exe)) { throw "No se genero $exe" }

# Limpieza de artefactos sueltos: el exe ya lleva todo dentro.
Get-ChildItem $outDir -File | Where-Object { $_.Name -ne 'OmegaSolver.exe' } | Remove-Item -Force
Get-ChildItem $outDir -Directory | Remove-Item -Recurse -Force

$hash = Get-FileHash $exe -Algorithm SHA256
$size = (Get-Item $exe).Length
Write-Step 'Resultado'
Write-Host ("Archivo : {0}" -f $exe)
Write-Host ("Tamano  : {0} ({1:N0} bytes)" -f (Format-Size $size), $size)
Write-Host ("SHA-256 : {0}" -f $hash.Hash)
Write-Host ''
Write-Host 'IMPORTANTE: firma el .exe con tu PFX ahora. El SHA-256 CAMBIA al firmar.' -ForegroundColor Yellow
Write-Host 'Firma (ejemplo, ajusta la ruta del PFX y usa la contrasena que solo tu conoces):' -ForegroundColor Yellow
Write-Host '  signtool sign /fd SHA256 /f ruta\al\certificado.pfx /p <contrasena> /tr http://timestamp.digicert.com /td SHA256 dist\win-x64\OmegaSolver.exe'
Write-Host 'Despues de firmar, genera el SHA-256 definitivo:' -ForegroundColor Yellow
Write-Host '  Get-FileHash dist\win-x64\OmegaSolver.exe -Algorithm SHA256'

# El exe se lanza desde dist para comprobar que arranca fuera de bin/.
Write-Step 'Prueba de arranque'
& $exe --version
if ($LASTEXITCODE -ne 0) { throw 'El .exe publicado no responde a --version.' }
Write-Host '  Arranque OK.' -ForegroundColor Green

exit 0
