#Requires -Version 5.1
<#
    Recalcula el SHA-256 del instalador (por ejemplo despues de firmarlo con tu PFX)
    y lo escribe en el manifiesto de winget. Uso:
        powershell -ExecutionPolicy Bypass -File scripts\update-winget-manifest.ps1
        powershell -ExecutionPolicy Bypass -File scripts\update-winget-manifest.ps1 -Setup dist\OmegaSolver-Setup-5.1.0.exe
#>
[CmdletBinding()]
param(
    [string]$Setup = '',
    [string]$Manifest = ''
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

if (-not $Setup) {
    $candidate = Get-ChildItem (Join-Path $root 'dist\OmegaSolver-Setup-*.exe') -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if (-not $candidate) { throw 'No hay instalador en dist\. Ejecuta scripts\make-installer.ps1 primero.' }
    $Setup = $candidate.FullName
}

if (-not (Test-Path $Setup)) { throw "No existe el instalador: $Setup" }
if (-not $Manifest) { $Manifest = Join-Path $root 'installer\winget\OmegaAlpha10.OmegaSolver.installer.yaml' }
if (-not (Test-Path $Manifest)) { throw "No existe el manifiesto: $Manifest" }

$hash = (Get-FileHash $Setup -Algorithm SHA256).Hash
$version = (Get-Item $Setup).VersionInfo.ProductVersion
if (-not $version) { $version = '5.1.0' }

$text = Get-Content $Manifest -Raw
$text = [regex]::Replace($text, '(?m)^(\s*InstallerSha256:\s*).*$', "`${1}$hash")
Set-Content -Path $Manifest -Value $text -Encoding UTF8

Write-Host ("Instalador : {0}" -f $Setup)
Write-Host ("Version    : {0}" -f $version)
Write-Host ("SHA-256    : {0}" -f $hash)
Write-Host ("Manifiesto : {0}" -f $Manifest)
Write-Host ''
Write-Host 'Siguiente paso: winget validate --manifest installer\winget' -ForegroundColor Yellow
exit 0
