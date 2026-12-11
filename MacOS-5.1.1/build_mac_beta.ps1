# ============================================================
#  OmegaSolver v5.1.0-BETA [PRIVATE MACOS BUILD]
#  Compilacion CRUZADA desde Windows -> .app de macOS
#  Sin Xcode, sin Mac, sin emulador: solo dotnet publish.
#  Uso:  powershell -ExecutionPolicy Bypass -File build_mac_beta.ps1
# ============================================================
param()
$ErrorActionPreference = 'Stop'
$thisDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$proj = Join-Path $thisDir 'OmegaSolverMac\OmegaSolverMac.csproj'
$dist = Join-Path $thisDir 'dist_mac'
$stamp = Get-Date -Format 'yyyyMMdd'
$skipPublish = $args -contains '-SkipPublish'
Write-Host '== OmegaSolver v5.1.0-BETA [PRIVATE MACOS BUILD] ==' -ForegroundColor Yellow

# RAM baja: compilador classic (sin Roslyn server) y MSBuild en un solo nodo.
$lowRamFlags = @('-p:UseSharedCompilation=false', '-m:1', '-nodeReuse:false')

$rids = @(
    @{ rid = 'osx-arm64'; note = 'Apple Silicon (M1/M2/M3/M4)' },
    @{ rid = 'osx-x64';   note = 'Intel' }
)

foreach ($target in $rids) {
    $rid = $target.rid
    if ($skipPublish) { continue }
    Write-Host ("==> publish {0}  ({1})" -f $rid, $target.note) -ForegroundColor Cyan
    dotnet publish $proj -c Release -r $rid --self-contained true `
        -p:PublishSingleFile=true `
        -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:EnableCompressionInSingleFile=true `
        @lowRamFlags
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish fallo para $rid" }
}

# ---------- empaquetado .app ----------
foreach ($target in $rids) {
    $rid = $target.rid
    $exe = Join-Path $thisDir ("OmegaSolverMac\bin\Release\net10.0\{0}\publish\OmegaSolver" -f $rid)
    if (-not (Test-Path $exe)) { throw "No se encontro el binario: $exe" }

    $appDir = Join-Path $dist ("OmegaSolver_Beta_{0}_{1}.app" -f $stamp, $rid)
    $macOs = Join-Path $appDir 'Contents\MacOS'
    $resources = Join-Path $appDir 'Contents\Resources'
    New-Item -ItemType Directory -Force -Path $macOs, $resources | Out-Null

    Copy-Item $exe (Join-Path $macOs 'OmegaSolver') -Force

    # Info.plist con identificador, version y descripcion
    $plist = @'
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
    <key>CFBundleName</key>              <string>OmegaSolver</string>
    <key>CFBundleDisplayName</key>       <string>OmegaSolver</string>
    <key>CFBundleIdentifier</key>        <string>com.omegaalpha10.omegasolver</string>
    <key>CFBundleVersion</key>           <string>5.1.0</string>
    <key>CFBundleShortVersionString</key><string>5.1.0-beta-macos</string>
    <key>CFBundleExecutable</key>        <string>OmegaSolver</string>
    <key>CFBundlePackageType</key>       <string>APPL</string>
    <key>CFBundleInfoDictionaryVersion</key> <string>6.0</string>
    <key>LSMinimumSystemVersion</key>    <string>11.0</string>
    <key>NSHighResolutionCapable</key>   <true/>
    <key>LSApplicationCategoryType</key> <string>public.app-category.utilities</string>
    <key>NSHumanReadableCopyright</key>  <string>Copyright (C) 2026 OmegaAlpha10 - GPLv3</string>
</dict>
</plist>
'@
    Set-Content -Path (Join-Path $appDir 'Contents\Info.plist') -Value $plist -Encoding UTF8

    # Icono (icns opcional: se copia el png si existe; sin icns sigue funcionando)
    $iconPng = Join-Path $thisDir 'Resources\Views\..'
    # (sin icono firmado: los testers veran el icono generico, es normal en betas sin certificado Apple)

    Write-Host ("    empaquetado: " + $appDir) -ForegroundColor DarkCyan
}

# ---------- LEEME para testers ----------
$leeme = Join-Path $dist 'LEEME_TESTERS_MAC.txt'
Copy-Item (Join-Path $thisDir 'LEEME_TESTERS_MAC.txt') $leeme -Force

Write-Host ''
Write-Host '== LISTO ==' -ForegroundColor Green
Write-Host ("Salida: " + $dist)
Get-ChildItem $dist | Format-Table Name, @{L='MB';E={ if ($_.PSIsContainer) { '' } else { [math]::Round($_.Length/1MB,1) } }}
Write-Host 'Envia a cada tester el .app de su arquitectura + LEEME_TESTERS_MAC.txt.'
Write-Host 'NOTA: comprime el .app en .zip ANTES de enviarlo (Discord/Drive rompen los .app sueltos).'
