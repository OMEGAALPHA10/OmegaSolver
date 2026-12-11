#Requires -Version 5.1
<#
    Firma el release completo de OmegaSolver V5 y lo deja listo para winget.
    Orden correcto:
        1. Firma dist\win-x64\OmegaSolver.exe
        2. Reconstruye el setup para que lleve dentro el .exe ya firmado
        3. Firma el setup
        4. Recalcula el SHA-256 del setup en el manifiesto de winget
    Uso:
        powershell -ExecutionPolicy Bypass -File scripts\sign-release.ps1
        powershell -ExecutionPolicy Bypass -File scripts\sign-release.ps1 -Pfx "D:\cert.pfx"
        powershell -ExecutionPolicy Bypass -File scripts\sign-release.ps1 -Pfx "D:\cert.pfx" -PfxPassword "clave"
    La contrasena tambien se puede pasar por la variable de entorno OMEGASOLVER_PFX_PASSWORD.
#>
[CmdletBinding()]
param(
    [string]$Pfx = '',
    [string]$PfxPassword = '',
    [string]$TimestampServer = 'http://timestamp.digicert.com',
    [string]$Root = ''
)

$ErrorActionPreference = 'Stop'
$script:cert = $null

# La raiz se detecta subiendo desde la carpeta del script hasta encontrar el csproj,
# asi funciona aunque se ejecute desde otra carpeta o desde un explorador de archivos.
if (-not $Root) {
    $dir = $PSScriptRoot
    while ($dir -and -not (Test-Path (Join-Path $dir 'OmegaSolver.csproj'))) {
        $parent = Split-Path -Parent $dir
        if (-not $parent -or $parent -eq $dir) { $dir = $null; break }
        $dir = $parent
    }
    if (-not $dir) { throw "No se encontro OmegaSolver.csproj subiendo desde $PSScriptRoot. Usa -Root para indicar la carpeta del proyecto." }
    $Root = $dir
}
$Root = (Resolve-Path $Root).Path
$exe = Join-Path $Root 'dist\win-x64\OmegaSolver.exe'

if (-not (Test-Path $exe)) { throw "No existe $exe. Ejecuta primero scripts\publish.ps1" }

if (-not $Pfx) { $Pfx = Read-Host 'Ruta del certificado .pfx' }
$Pfx = $Pfx.Trim().Trim('"')
if (-not (Test-Path $Pfx)) { throw "No existe el PFX: $Pfx" }
$Pfx = (Resolve-Path $Pfx).Path

if (-not $PfxPassword) { $PfxPassword = $env:OMEGASOLVER_PFX_PASSWORD }
if ($PfxPassword) {
    $secure = ConvertTo-SecureString -String $PfxPassword -AsPlainText -Force
} else {
    $secure = Read-Host 'Contrasena del PFX' -AsSecureString
}

# Carga la clave privada con varias estrategias: algunos PFX antiguos no admiten
# EphemeralKeySet y otros necesitan el almacen persistente del usuario.
function Load-Pfx([string]$Path, [securestring]$Password) {
    $flagSets = @(
        [System.Security.Cryptography.X509Certificates.X509KeyStorageFlags]::EphemeralKeySet,
        [System.Security.Cryptography.X509Certificates.X509KeyStorageFlags]::Exportable,
        [System.Security.Cryptography.X509Certificates.X509KeyStorageFlags]::DefaultKeySet
    )
    $errors = New-Object System.Collections.Generic.List[string]
    foreach ($flags in $flagSets) {
        try {
            $c = New-Object System.Security.Cryptography.X509Certificates.X509Certificate2
            $c.Import($Path, $Password, $flags)
            if ($c.HasPrivateKey) { return $c }
            $errors.Add("flags=${flags}: sin clave privada")
        } catch {
            $errors.Add("flags=${flags}: $($_.Exception.Message)")
        }
    }
    throw ("No se pudo leer la clave privada del PFX.`n" + ($errors -join "`n"))
}

$script:cert = Load-Pfx -Path $Pfx -Password $secure

$now = Get-Date
Write-Host ("Certificado : {0}" -f $script:cert.Subject)
Write-Host ("Huella      : {0}" -f $script:cert.Thumbprint)
Write-Host ("Vence       : {0}" -f $script:cert.NotAfter.ToString('yyyy-MM-dd'))
if ($script:cert.NotAfter -lt $now) {
    throw "El certificado vencio el $($script:cert.NotAfter.ToString('yyyy-MM-dd')). No se puede usar para firmar."
}

$eku = $script:cert.Extensions | Where-Object { $_.Oid.Value -eq '2.5.29.37' }
if (-not $eku) {
    Write-Host 'Aviso: el certificado no declara el uso "Firma de codigo" (Code Signing). Windows puede rechazar la firma.' -ForegroundColor Yellow
}

# Firma con el primer servidor de sellado de tiempo disponible. Si ninguno responde,
# firma sin sello temporal (la firma sigue siendo valida, pero caduca con el certificado).
function Invoke-Sign([string]$Path) {
    $servers = @($TimestampServer, 'http://timestamp.sectigo.com', 'http://timestamp.globalsign.com/tsa/r6advanced1') |
        Where-Object { $_ } | Select-Object -Unique
    $lastError = $null
    foreach ($server in $servers) {
        try {
            return Set-AuthenticodeSignature -FilePath $Path -Certificate $script:cert `
                -HashAlgorithm SHA256 -TimestampServer $server -ErrorAction Stop
        } catch {
            $lastError = $_.Exception.Message
        }
    }
    Write-Host "Aviso: ningun servidor de sellado respondio ($lastError). Se firma sin sello temporal." -ForegroundColor Yellow
    return Set-AuthenticodeSignature -FilePath $Path -Certificate $script:cert `
        -HashAlgorithm SHA256 -ErrorAction Stop
}

function Sign-File([string]$Path) {
    Write-Host "Firmando $Path ..." -ForegroundColor Cyan
    $before = (Get-FileHash $Path -Algorithm SHA256).Hash
    $result = Invoke-Sign -Path $Path
    $after = (Get-FileHash $Path -Algorithm SHA256).Hash
    if ($before -eq $after) { throw "La firma no modifico $Path. Revisa que el archivo no este bloqueado." }

    $check = Get-AuthenticodeSignature -FilePath $Path
    if (-not $check.SignerCertificate) { throw "No se encontro firma en $Path tras firmarlo." }
    if ($check.SignerCertificate.Thumbprint -ne $script:cert.Thumbprint) {
        throw "La firma de $Path no corresponde al certificado indicado."
    }

    if ($check.Status -eq 'Valid') {
        Write-Host "  OK: firma valida y certificado en la cadena de confianza." -ForegroundColor Green
    } elseif ($check.Status -eq 'UnknownError' -or $check.Status -eq 'NotTrusted') {
        Write-Host "  OK: firma aplicada. Aviso: el certificado es autofirmado o no esta en la cadena de confianza de Windows," -ForegroundColor Yellow
        Write-Host "  asi que SmartScreen mostrara 'editor desconocido'. Es normal con un certificado propio." -ForegroundColor Yellow
    } else {
        throw "Firma fallida en $Path : $($check.Status) - $($check.StatusMessage)"
    }
    Write-Host ("  Firmante: {0}" -f $check.SignerCertificate.Subject) -ForegroundColor Green
}

Sign-File $exe

Write-Host ''
Write-Host 'Reconstruyendo el setup con el .exe firmado ...' -ForegroundColor Cyan
$ps = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
& $ps -NoProfile -ExecutionPolicy Bypass -File (Join-Path $Root 'scripts\make-installer.ps1')
if ($LASTEXITCODE -ne 0) { throw "make-installer.ps1 fallo con codigo $LASTEXITCODE" }

$setup = Get-ChildItem (Join-Path $Root 'dist\OmegaSolver-Setup-*.exe') |
    Sort-Object LastWriteTime -Descending | Select-Object -First 1
if (-not $setup) { throw 'No se genero el setup en dist\.' }

Sign-File $setup.FullName

Write-Host ''
Write-Host 'Actualizando el SHA-256 del manifiesto de winget ...' -ForegroundColor Cyan
& $ps -NoProfile -ExecutionPolicy Bypass -File (Join-Path $Root 'scripts\update-winget-manifest.ps1') -Setup $setup.FullName
if ($LASTEXITCODE -ne 0) { throw "update-winget-manifest.ps1 fallo con codigo $LASTEXITCODE" }

$exeHash = (Get-FileHash $exe -Algorithm SHA256).Hash
$setupHash = (Get-FileHash $setup.FullName -Algorithm SHA256).Hash

$sumsPath = Join-Path $Root 'dist\SHA256SUMS.txt'
$sums = @(
    ("{0}  {1}" -f $setupHash, $setup.Name),
    ("{0}  {1}" -f $exeHash, 'OmegaSolver.exe')
)
Set-Content -Path $sumsPath -Value $sums -Encoding ASCII

Write-Host ''
Write-Host '=== Release firmado ===' -ForegroundColor Green
Write-Host ("EXE     : {0}" -f $exe)
Write-Host ("SHA-256 : {0}" -f $exeHash)
Write-Host ("SETUP   : {0}" -f $setup.FullName)
Write-Host ("SHA-256 : {0}" -f $setupHash)
Write-Host ("SUMS    : {0}" -f $sumsPath)
Write-Host ''
Write-Host 'Siguiente paso: winget validate --manifest installer\winget' -ForegroundColor Yellow
exit 0
