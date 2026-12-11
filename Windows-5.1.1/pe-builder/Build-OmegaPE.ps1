# =====================================================================
# Build-OmegaPE.ps1 — Constructor de OmegaUtility_PE.iso (WinPE)
# Parte del ecosistema OmegaSolver (open source).
#
# Que hace:
#   1. Localiza (o descarga e instala) el ADK oficial de Microsoft + WinPE add-on.
#      La ISO NUNCA se distribuye: cada usuario la genera en su PC (EULA-safe).
#   2. copype amd64 -> monta boot.wim -> anade componentes (WMI, NetFx, PowerShell)
#   3. Inyecta el shell de recuperacion omega-pe.ps1 + el catalogo firmado de tweaks
#   4. Genera OmegaUtility_PE.iso con arranque dual BIOS/MBR + UEFI/GPT (oscdimg)
#
# Uso (desde OmegaUtility GUI o manual, como admin):
#   powershell -ExecutionPolicy Bypass -File Build-OmegaPE.ps1
# =====================================================================
#Requires -RunAsAdministrator
param(
    [string]$WorkRoot = 'F:\OmegaPE',   # salida de la ISO (puede ser USB)
    [string]$BuildRoot = 'C:\OmegaPE-build', # montaje/copype: DEBE ser disco fijo (DISM lo exige)
    [string]$AdkRoot  = 'F:\ADK',       # donde se instala el ADK
    [string]$AdkSetupUrl = 'https://go.microsoft.com/fwlink/?linkid=2337875',       # ADK 10.1.28000.3481 (Oct 2026)
    [string]$WinPeSetupUrl = 'https://go.microsoft.com/fwlink/?linkid=2337681',     # WinPE add-on (Oct 2026)
    [switch]$NoIso,                      # solo preparar la imagen montada (debug)
    [switch]$KeepWorkspace,              # no borrar C:\OmegaPE-build al terminar
    [switch]$Auto                        # sin pausas de Enter (para ejecucion automatica)
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'

function Banner { param([string]$msg, [string]$color = 'Cyan')
    Write-Host ('  [*] ' + $msg) -ForegroundColor $color
}
function Ok { param([string]$msg) Write-Host ('  [OK] ' + $msg) -ForegroundColor Green }
function Fail { param([string]$msg) Write-Host ('  [X]  ' + $msg) -ForegroundColor Red }
function Pause-End {
    if (-not $Auto) { Read-Host '  Enter para cerrar' | Out-Null }
}
function Die { param([string]$msg)
    Fail $msg
    Write-Host ''
    if (-not $Auto) {
        Write-Host '  Builder detenido. Pulsa Enter para cerrar...' -ForegroundColor DarkGray
        Read-Host | Out-Null
    }
    exit 1
}

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$peFiles   = Join-Path $scriptDir 'pe-files'
$pkgRoot   = Join-Path (Split-Path -Parent $scriptDir) 'extensions-pkg\OmegaUtility'

Write-Host ''
Write-Host ' ======================================================' -ForegroundColor DarkYellow
Write-Host '  OMEGAUTILITY PE BUILDER  -  OmegaSolver ecosistema' -ForegroundColor Yellow
Write-Host '  Genera la ISO en TU PC. Nada de Microsoft se sube a GitHub.' -ForegroundColor DarkGray
Write-Host ' ======================================================' -ForegroundColor DarkYellow
Write-Host ''

# ---------- 0. comprobaciones ----------
function Check-Drive { param([string]$Path, [double]$NeedGB, [string]$Label)
    $drive = $Path.Substring(0,1)
    try {
        $info = Get-PSDrive -Name $drive -ErrorAction Stop
        $freeGB = [math]::Round($info.Free / 1GB, 1)
        Banner ("Espacio en ${drive}:  ->  ${freeGB} GB libres ($Label)")
        if ($freeGB -lt $NeedGB) { Die "Se necesitan al menos $NeedGB GB libres en ${drive}: para $Label." }
    } catch { Die "No existe la unidad ${drive}: ($Label). Ajusta los parametros." }
}
Check-Drive $BuildRoot 4 'montaje y copype (disco fijo obligatorio: DISM rechaza USB)'
Check-Drive $WorkRoot 1.5 'la ISO final'
if (-not (Test-Path $peFiles)) { Die "No encuentro pe-files\ junto al script: $peFiles" }
if (-not (Test-Path (Join-Path $pkgRoot 'catalog\windows.json'))) { Die "No encuentro el paquete de la extension: $pkgRoot" }

# ---------- 1. localizar o instalar el ADK ----------
function Find-Adk {
    foreach ($root in @($AdkRoot, "$env:ProgramFiles(x86)\Windows Kits\10", "${env:ProgramFiles(x86)}\Windows Kits\10")) {
        if (-not $root) { continue }
        $dt = Join-Path $root 'Assessment and Deployment Kit\Deployment Tools'
        if ((Test-Path (Join-Path $dt 'amd64\Oscdimg\oscdimg.exe')) -and
            (Test-Path (Join-Path $root 'Assessment and Deployment Kit\Windows Preinstallation Environment\amd64\WinPE_OCs\WinPE-WMI.cab'))) {
            return $root
        }
    }
    return $null
}

$adk = Find-Adk
if ($adk) {
    Ok ("ADK ya instalado: " + $adk)
} else {
    Banner 'ADK no encontrado: descargando instaladores oficiales de Microsoft (~3.5 GB)...'
    $setupDir = Join-Path $WorkRoot 'adk-setup'
    New-Item -ItemType Directory -Path $setupDir -Force | Out-Null
    $adkSetup = Join-Path $setupDir 'adksetup.exe'
    $peSetup  = Join-Path $setupDir 'adkwinpesetup.exe'

    if (-not (Test-Path $adkSetup)) {
        try { Invoke-WebRequest -Uri $AdkSetupUrl -OutFile $adkSetup -UseBasicParsing }
        catch { Die "No pude descargar adksetup.exe: $($_.Exception.Message)" }
    }
    if ((Get-Item $adkSetup).Length -lt 1MB) { Die "adksetup.exe descargado no parece valido." }
    if (-not (Test-Path $peSetup)) {
        try { Invoke-WebRequest -Uri $WinPeSetupUrl -OutFile $peSetup -UseBasicParsing }
        catch { Die "No pude descargar adkwinpesetup.exe: $($_.Exception.Message)" }
    }
    if ((Get-Item $peSetup).Length -lt 1MB) { Die "adkwinpesetup.exe descargado no parece valido." }
    Ok 'Instaladores descargados.'

    Banner "Instalando ADK (Deployment Tools) en $AdkRoot ...  (10-20 min, sin ventanas)"
    $p1 = Start-Process -FilePath $adkSetup -ArgumentList @(
        '/q', '/norestart', '/ceip', 'off',
        '/features', 'OptionId.DeploymentTools',
        "/installpath", "`"$AdkRoot`""
    ) -Wait -PassThru
    Banner ("adksetup termino con codigo " + $p1.ExitCode)

    Banner "Instalando Windows PE add-on en $AdkRoot ...  (5-15 min)"
    $p2 = Start-Process -FilePath $peSetup -ArgumentList @(
        '/q', '/norestart', '/ceip', 'off',
        '/features', 'OptionId.WindowsPreinstallationEnvironment',
        "/installpath", "`"$AdkRoot`""
    ) -Wait -PassThru
    Banner ("adkwinpesetup termino con codigo " + $p2.ExitCode)

    $adk = Find-Adk
    if (-not $adk) {
        Banner ("La instalacion en " + $AdkRoot + " no dejo los archivos esperados; intentando ruta por defecto...") 'Yellow'
        $AdkRoot = "${env:ProgramFiles(x86)}\Windows Kits\10"
        $adk = Find-Adk
    }
    if (-not $adk) { Die 'El ADK no quedo instalado. Revisa la salida anterior.' }
    Ok ("ADK instalado: " + $adk)
}

$dt      = Join-Path $adk 'Assessment and Deployment Kit\Deployment Tools'
$ocsRoot = Join-Path $adk 'Assessment and Deployment Kit\Windows Preinstallation Environment\amd64\WinPE_OCs'
$oscdimg = Join-Path $dt 'amd64\Oscdimg\oscdimg.exe'
# copype.cmd: en ADKs recientes vive junto al WinPE add-on; en antiguos, en Deployment Tools.
$copype = Join-Path $adk 'Assessment and Deployment Kit\Windows Preinstallation Environment\copype.cmd'
if (-not (Test-Path $copype)) { $copype = Join-Path $dt 'copype.cmd' }
foreach ($f in @($copype, $oscdimg, (Join-Path $ocsRoot 'WinPE-WMI.cab'))) {
    if (-not (Test-Path $f)) { Die "Falta un componente del ADK: $f" }
}

# ---------- 2. copype ----------
$buildDir  = Join-Path $BuildRoot 'build'
$mountDir  = Join-Path $BuildRoot 'mount'
if (Test-Path $buildDir) { Banner 'Limpiando workspace anterior...'; Remove-Item $buildDir -Recurse -Force }
if (Test-Path $mountDir) {
    dism /English /Unmount-Image /MountDir:"$mountDir" /Discard 2>$null | Out-Null
    Remove-Item $mountDir -Recurse -Force -ErrorAction SilentlyContinue
}
New-Item -ItemType Directory -Path $BuildRoot -Force | Out-Null

Banner 'copype amd64 (creando base WinPE)...'
# copype.cmd depende de estas variables (el acceso directo de Microsoft las define; en silencio las ponemos aqui).
$dandi           = Join-Path $adk 'Assessment and Deployment Kit\Deployment Tools'
$env:WinPERoot   = Join-Path $adk 'Assessment and Deployment Kit\Windows Preinstallation Environment'
$env:OSCDImgRoot = Join-Path $dandi 'amd64\Oscdimg'
$env:DISMRoot    = Join-Path $dandi 'amd64\DISM'
$env:DandIRoot   = $dandi
$env:KitRoot     = $adk
$env:KitRoot64   = $adk
& $copype amd64 $buildDir 2>&1 | Tee-Object -Variable copypeOut | Select-Object -Last 6
if ($LASTEXITCODE -ne 0 -or -not (Test-Path (Join-Path $buildDir 'media\sources\boot.wim'))) {
    Write-Host ($copypeOut | Select-Object -Last 10)
    Die 'copype fallo. Revisa la salida.'
}
Ok 'Base WinPE creada.'

# ---------- 3. montar ----------
Banner 'Montando boot.wim...'
New-Item -ItemType Directory -Path $mountDir -Force | Out-Null
dism /English /Mount-Image /ImageFile:"$buildDir\media\sources\boot.wim" /Index:1 /MountDir:"$mountDir" | Out-Null
if ($LASTEXITCODE -ne 0) { Die 'Dism /Mount-Image fallo.' }
Ok 'Imagen montada.'

function Add-OC { param([string]$Name)
    $cab = Join-Path $ocsRoot ($Name + '.cab')
    if (Test-Path $cab) {
        dism /English /Image:"$mountDir" /Add-Package /PackagePath:"$cab" | Out-Null
        if ($LASTEXITCODE -ne 0 -and $LASTEXITCODE -ne 3010) { Banner ("  aviso: $Name neutral -> codigo $LASTEXITCODE (continuo)") 'Yellow' }
    }
    $lp = Join-Path $ocsRoot ("en-us\" + $Name + "_en-us.cab")
    if (Test-Path $lp) {
        dism /English /Image:"$mountDir" /Add-Package /PackagePath:"$lp" | Out-Null
        if ($LASTEXITCODE -ne 0 -and $LASTEXITCODE -ne 3010) { Banner ("  aviso: $Name en-us -> codigo $LASTEXITCODE (continuo)") 'Yellow' }
    }
}

Banner 'Anadiendo componentes: WMI -> StorageWMI -> NetFx -> PowerShell...'
Add-OC 'WinPE-WMI'
Add-OC 'WinPE-StorageWMI'
Add-OC 'WinPE-NetFx'
Add-OC 'WinPE-PowerShell'
Ok 'Componentes instalados dentro del PE.'

# ---------- 4. inyectar payload OmegaUtility ----------
Banner 'Inyectando OmegaUtility (shell + catalogo firmado + presets)...'
$dest = Join-Path $mountDir 'OmegaUtility'
New-Item -ItemType Directory -Path (Join-Path $dest 'catalog') -Force | Out-Null
New-Item -ItemType Directory -Path (Join-Path $dest 'presets') -Force | Out-Null

Copy-Item (Join-Path $peFiles 'omega-pe.ps1')  $dest -Force
Copy-Item (Join-Path $peFiles 'start-pe.cmd')  $dest -Force
Copy-Item (Join-Path $pkgRoot 'catalog\windows.json') (Join-Path $dest 'catalog') -Force
Copy-Item (Join-Path $pkgRoot 'presets\*.json') (Join-Path $dest 'presets') -Force

# winpeshl.ini: lanzar nuestro shell en vez de startnet.cmd (wpeinit va dentro de start-pe.cmd)
Copy-Item (Join-Path $peFiles 'winpeshl.ini') (Join-Path $mountDir 'Windows\System32\winpeshl.ini') -Force
Ok 'Payload inyectado en X:\OmegaUtility.'

# ---------- 5. desmontar ----------
Banner 'Guardando imagen (dism /Unmount /Commit)...'
dism /English /Unmount-Image /MountDir:"$mountDir" /Commit | Out-Null
if ($LASTEXITCODE -ne 0) { Die 'Fallo el desmontaje con commit. La imagen sigue montada: revisa dism /Get-MountedWimInfo.' }
Ok 'Imagen guardada.'

if ($NoIso) {
    Ok ("Modo debug: imagen lista (sin ISO) en " + $buildDir)
    Pause-End
    exit 0
}

# ---------- 6. ISO dual BIOS+UEFI ----------
$isoOut = Join-Path $WorkRoot 'OmegaUtility_PE.iso'
if (Test-Path $isoOut) { Remove-Item $isoOut -Force }
$etfs = Join-Path $dt 'amd64\Oscdimg\etfsboot.com'
$efi  = Join-Path $dt 'amd64\Oscdimg\efisys.bin'
Banner 'Generando OmegaUtility_PE.iso (arranque dual BIOS/MBR + UEFI/GPT)...'
$bootdata = "2#p0,e,b`"$etfs`"#pEF,e,b`"$efi`""
& $oscdimg -bootdata:$bootdata -u2 -udfver102 -o -m -h "$buildDir\media" "$isoOut" | Out-Null
if ($LASTEXITCODE -ne 0 -or -not (Test-Path $isoOut)) { Die 'oscdimg fallo.' }

# liberar C: tras el exito (el workspace es regenerable)
if (-not $KeepWorkspace) {
    Banner ("Liberando workspace temporal en " + $BuildRoot + " ...")
    Remove-Item $buildDir -Recurse -Force -ErrorAction SilentlyContinue
    Remove-Item $mountDir -Recurse -Force -ErrorAction SilentlyContinue
}

$isoMB = [math]::Round((Get-Item $isoOut).Length / 1MB, 0)
Write-Host ''
Write-Host ' ======================================================' -ForegroundColor DarkYellow
Write-Host ('  LISTO: ' + $isoOut) -ForegroundColor Green
Write-Host ('  Tamano: ' + $isoMB + ' MB  ·  BIOS/MBR + UEFI/GPT  ·  Rufus o Ventoy') -ForegroundColor Green
Write-Host ' ======================================================' -ForegroundColor DarkYellow
Write-Host ''
Write-Host '  Siguiente paso (Ventoy): copia la ISO a la particion de ISOs' -ForegroundColor White
Write-Host '  (libera espacio si hace falta) y aparecera en el menu de arranque.' -ForegroundColor White
Write-Host '  Con Rufus: selecciona la ISO y graba (GPT/UEFI o MBR/BIOS, ambas valen).' -ForegroundColor Gray
Write-Host ''
Pause-End
