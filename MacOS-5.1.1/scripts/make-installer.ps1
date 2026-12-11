#Requires -Version 5.1
<#
    Compila el instalador de OmegaSolver V5 con Inno Setup 6.
    Requiere haber publicado antes: scripts\publish.ps1
    Uso:
        powershell -ExecutionPolicy Bypass -File scripts\make-installer.ps1
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$iss = Join-Path $root 'installer\OmegaSolver.iss'
$exe = Join-Path $root 'dist\win-x64\OmegaSolver.exe'

if (-not (Test-Path $exe)) {
    throw "No existe $exe. Ejecuta primero scripts\publish.ps1"
}

$candidates = @(
    (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'),
    (Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe'),
    (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe'),
    'C:\Program Files (x86)\Inno Setup 6\ISCC.exe',
    'C:\Program Files\Inno Setup 6\ISCC.exe'
) | Where-Object { $_ -and (Test-Path $_) }

$iscc = $candidates | Select-Object -First 1
if (-not $iscc) {
    $cmd = Get-Command ISCC.exe -ErrorAction SilentlyContinue
    if ($cmd) { $iscc = $cmd.Source }
}
if (-not $iscc) {
    throw 'No se encontro ISCC.exe (Inno Setup 6). Instala Inno Setup 6 y vuelve a ejecutar este script.'
}

Write-Host "ISCC: $iscc" -ForegroundColor Cyan
& $iscc $iss
if ($LASTEXITCODE -ne 0) { throw "ISCC fallo con codigo $LASTEXITCODE" }

$setup = Get-ChildItem (Join-Path $root 'dist\OmegaSolver-Setup-*.exe') |
    Sort-Object LastWriteTime -Descending | Select-Object -First 1
if (-not $setup) { throw 'No se genero el instalador en dist\.' }

$hash = Get-FileHash $setup.FullName -Algorithm SHA256
Write-Host ''
Write-Host ("Instalador: {0}" -f $setup.FullName)
Write-Host ("Tamano    : {0:N1} MB" -f ($setup.Length / 1MB))
Write-Host ("SHA-256   : {0}" -f $hash.Hash)
Write-Host ''
Write-Host 'Instalacion silenciosa:' -ForegroundColor Yellow
Write-Host ("  `"{0}`" /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP-" -f $setup.Name)
exit 0
