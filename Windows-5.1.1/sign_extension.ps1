# =============================================================
#  sign_extension.ps1 — empaqueta y firma una extension del Omega HQ
#  Uso:
#    powershell -ExecutionPolicy Bypass -File sign_extension.ps1 `
#        -PfxPath "C:\Users\ARMON\Desktop\OmegaSolver_OMEGA_ALPHA.pfx" `
#        -Password "..." -Install
#  Produce:
#    extensions-pkg\<Pkg>.omegaext   (zip firmado, distribucion)
#    instala en %ProgramData%\OmegaSolver\extensions\<Pkg> (con -Install)
# =============================================================
param(
    [Parameter(Mandatory = $true)][string]$PfxPath,
    [Parameter(Mandatory = $true)][string]$Password,
    [string]$PkgDir = "",
    [string]$InstallDirName = "",
    [string]$DllApi = "",
    [string]$DllExt = "",
    [switch]$Install,
    [switch]$SkipZip
)

$ErrorActionPreference = "Stop"
if (-not $PkgDir) { $PkgDir = Join-Path $PSScriptRoot "extensions-pkg\OmegaUtility" }
if (-not $InstallDirName) { $InstallDirName = (Split-Path $PkgDir -Leaf) }

# --- hash del catalogo: se recalcula SIEMPRE antes de firmar (frontera anti-inyeccion) ---
$manifestPath = Join-Path $PkgDir "extension.json"
$manifest = Get-Content $manifestPath -Raw | ConvertFrom-Json
if ($manifest.catalogo -and $manifest.catalogo.archivo) {
    $catalogPath = Join-Path $PkgDir $manifest.catalogo.archivo
    if (-not (Test-Path $catalogPath)) { throw "No existe el catalogo declarado: $catalogPath" }
    $hash = (Get-FileHash $catalogPath -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($manifest.catalogo.sha256 -ne $hash) {
        $manifest.catalogo.sha256 = $hash
        $manifest | ConvertTo-Json -Depth 10 | Set-Content $manifestPath -Encoding UTF8
        Write-Host ("catalogo.sha256 actualizado: " + $hash) -ForegroundColor Yellow
    }
}
if (-not (Test-Path $PfxPath)) { throw "No existe el PFX: $PfxPath" }
if (-not (Test-Path (Join-Path $PkgDir "extension.json"))) { throw "No existe extension.json en $PkgDir" }

# --- localizar los DLL compilados (bin del proyecto de la extension) ---
$root = $PSScriptRoot
if (-not $DllExt) {
    $projName = "Omega.Extensions." + $InstallDirName
    $candidate = Join-Path $root ($projName + "\bin\Release\netstandard2.0\" + $projName + ".dll")
    if (-not (Test-Path $candidate)) { $candidate = Join-Path $root ($projName + "\bin\Debug\netstandard2.0\" + $projName + ".dll") }
    $DllExt = $candidate
}
if (-not $DllApi) {
    $candidate = Join-Path $root "Omega.Extensions.API\bin\Release\netstandard2.0\Omega.Extensions.API.dll"
    if (-not (Test-Path $candidate)) { $candidate = Join-Path $root "Omega.Extensions.API\bin\Debug\netstandard2.0\Omega.Extensions.API.dll" }
    $DllApi = $candidate
}
$isDataOnly = $false
if (-not $DllExt -or -not (Test-Path $DllExt)) {
    $entrypoint = "$($manifest.entrypoint)"
    if ($entrypoint.ToLower().EndsWith(".dll")) {
        throw "No se encontro el DLL de la extension. Compila antes: dotnet build -c Release"
    }
    $isDataOnly = $true
}

# --- staging: copia del paquete + DLLs ---
$staging = Join-Path $env:TEMP ("omega_pkg_" + [guid]::NewGuid().ToString("N").Substring(0, 8))
New-Item -ItemType Directory -Force -Path $staging | Out-Null
Copy-Item -Path (Join-Path $PkgDir "*") -Destination $staging -Recurse -Force
New-Item -ItemType Directory -Force -Path (Join-Path $staging "lib") | Out-Null
if (-not $isDataOnly) {
    Copy-Item $DllExt (Join-Path $staging "lib") -Force
    Copy-Item $DllApi (Join-Path $staging "lib") -Force
}

# --- firma RSA-SHA256 de extension.json con el PFX ---
$manifestPath = Join-Path $staging "extension.json"
$cert = New-Object System.Security.Cryptography.X509Certificates.X509Certificate2(
    $PfxPath, $Password,
    [System.Security.Cryptography.X509Certificates.X509KeyStorageFlags]::EphemeralKeySet)
$rsa = [System.Security.Cryptography.X509Certificates.RSACertificateExtensions]::GetRSAPrivateKey($cert)
if (-not $rsa) { throw "El PFX no contiene clave privada RSA" }

$data = [System.IO.File]::ReadAllBytes($manifestPath)
$sig = $rsa.SignData($data, [System.Security.Cryptography.HashAlgorithmName]::SHA256,
    [System.Security.Cryptography.RSASignaturePadding]::Pkcs1)
[System.IO.File]::WriteAllText((Join-Path $staging "signature.sig"), [Convert]::ToBase64String($sig))

Write-Host ("Firmado con: " + $cert.Subject + " (huella " + $cert.Thumbprint + ")") -ForegroundColor Green

# --- verificacion con la clave publica embebida (OmegaSolver.cer del repo) ---
$cerPath = Join-Path $root "Omega.Extensions.Host\Resources\OmegaSolver.cer"
$pub = New-Object System.Security.Cryptography.X509Certificates.X509Certificate2($cerPath)
$pubRsa = [System.Security.Cryptography.X509Certificates.RSACertificateExtensions]::GetRSAPublicKey($pub)
$ok = $pubRsa.VerifyData($data, $sig, [System.Security.Cryptography.HashAlgorithmName]::SHA256,
    [System.Security.Cryptography.RSASignaturePadding]::Pkcs1)
if (-not $ok) { throw "LA VERIFICACION CON OmegaSolver.cer FALLO: el PFX no corresponde al .cer publicado" }
Write-Host "Verificado contra OmegaSolver.cer: FIRMA VALIDA" -ForegroundColor Green

# --- zip .omegaext (Compress-Archive exige .zip: se crea y renombra) ---
if (-not $SkipZip) {
    $zipPath = Join-Path $PSScriptRoot ("extensions-pkg" + [System.IO.Path]::DirectorySeparatorChar + $InstallDirName + ".omegaext")
    $tmpZip = "$zipPath.zip"
    if (Test-Path $zipPath) { Remove-Item $zipPath -Force }
    if (Test-Path $tmpZip) { Remove-Item $tmpZip -Force }
    Compress-Archive -Path (Join-Path $staging "*") -DestinationPath $tmpZip -Force
    Move-Item $tmpZip $zipPath
    Write-Host ("Paquete distribuido: " + $zipPath) -ForegroundColor Cyan
}

# --- instalacion local (para que la app/CLI lo cargue) ---
if ($Install) {
    $dest = Join-Path $env:ProgramData ("OmegaSolver" + [System.IO.Path]::DirectorySeparatorChar + "extensions" + [System.IO.Path]::DirectorySeparatorChar + $InstallDirName)
    if (Test-Path $dest) { Remove-Item $dest -Recurse -Force }
    New-Item -ItemType Directory -Force -Path (Split-Path $dest) | Out-Null
    Copy-Item $staging $dest -Recurse -Force
    Write-Host ("Instalada en: " + $dest) -ForegroundColor Cyan
}

Remove-Item $staging -Recurse -Force -ErrorAction SilentlyContinue
Write-Host "== LISTO ==" -ForegroundColor Green
