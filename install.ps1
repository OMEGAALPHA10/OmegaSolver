# =====================================================================
#  OmegaSolver - Instalador de una linea (estilo curl, sin admin)
#  Uso:  irm https://raw.githubusercontent.com/OmegaAlpha10/OmegaSolver/main/install.ps1 | iex
#  Descarga la ultima version portable del release oficial, verifica su
#  SHA-256 contra SHA256SUMS.txt y la instala en %LOCALAPPDATA%\Programs.
# =====================================================================
$ErrorActionPreference = 'Stop'
$Repo = 'OmegaAlpha10/OmegaSolver'

Write-Host ''
Write-Host '  =====================' -ForegroundColor Yellow
Write-Host '   OMEGASOLVER INSTALLER' -ForegroundColor Yellow
Write-Host '  =====================' -ForegroundColor Yellow
Write-Host ''

# 1. Ultimo release estable (ignora pre-releases y betas)
$releases = Invoke-RestMethod "https://api.github.com/repos/$Repo/releases?per_page=10"
$release = $releases | Where-Object { -not $_.prerelease -and -not $_.draft } | Select-Object -First 1
if (-not $release) { throw 'No se encontro un release estable.' }
$version = $release.tag_name.TrimStart('v')
Write-Host "  Version encontrada: v$version"

# 2. Localizar el zip portable del release
$asset = $release.assets | Where-Object { $_.name -eq "OmegaSolver-$version-portable.zip" } | Select-Object -First 1
if (-not $asset) {
    # fallback: releases antiguos sin zip portable
    $asset = $release.assets | Where-Object { $_.name -eq 'OmegaSolver.exe' } | Select-Object -First 1
}
if (-not $asset) { throw 'El release no contiene el paquete portable.' }

# 3. Descarga con progreso
$dir   = Join-Path $env:LOCALAPPDATA 'Programs\OmegaSolver'
$tmp   = Join-Path $env:TEMP "OmegaSolver-$([guid]::NewGuid().ToString('N').Substring(0,8)).zip"
Write-Host "  Descargando $($asset.name) ($([math]::Round($asset.size/1MB,1)) MB)..."
$oldPref = $ProgressPreference; $ProgressPreference = 'SilentlyContinue'
Invoke-WebRequest -Uri $asset.browser_download_url -OutFile $tmp -UseBasicParsing
$ProgressPreference = $oldPref

# 4. Verificar SHA-256 contra el SHA256SUMS.txt del release (el curl seguro)
$sumsUrl = $release.assets | Where-Object { $_.name -eq 'SHA256SUMS.txt' } | Select-Object -First 1
if ($sumsUrl) {
    $sumsRaw = (Invoke-WebRequest -Uri $sumsUrl.browser_download_url -UseBasicParsing).Content
    if ($sumsRaw -is [byte[]]) { $sumsRaw = [Text.Encoding]::UTF8.GetString($sumsRaw) }
    $sums = $sumsRaw -split "`r?`n"
    $expected = ($sums | Where-Object { $_ -match [regex]::Escape($asset.name) } |
                 ForEach-Object { ($_ -split '\s+')[0] }) | Select-Object -First 1
    if ($expected) {
        $actual = (Get-FileHash $tmp -Algorithm SHA256).Hash
        if ($actual -ne $expected.Trim().ToUpper()) {
            Remove-Item $tmp -Force
            throw "SHA-256 NO coincide: el archivo fue manipulado. Esperado $expected, obtenido $actual"
        }
        Write-Host '  SHA-256 verificado: OK' -ForegroundColor Green
    }
}

# 5. Instalar (portable, sin admin, sin registro)
New-Item -ItemType Directory -Force -Path $dir | Out-Null
$oldPref = $ProgressPreference; $ProgressPreference = 'SilentlyContinue'
Expand-Archive -Path $tmp -DestinationPath $dir -Force
$ProgressPreference = $oldPref
Remove-Item $tmp -Force -ErrorAction SilentlyContinue
Write-Host "  Instalado en: $dir"

# 6. Acceso directo en el menu de inicio
try {
    $wsh = New-Object -ComObject WScript.Shell
    $menuDir = Join-Path ([Environment]::GetFolderPath('StartMenu')) 'Programs'
    $lnk = $wsh.CreateShortcut((Join-Path $menuDir 'OmegaSolver.lnk'))
    $lnk.TargetPath = (Join-Path $dir 'OmegaSolver.exe')
    $lnk.WorkingDirectory = $dir
    $lnk.Description = 'OmegaSolver - Mantenimiento y diagnostico de Windows'
    $lnk.Save()
    Write-Host '  Acceso directo creado en el menu de inicio.'
} catch { Write-Host '  (No se pudo crear el acceso directo; la app funciona igual.)' }

# 7. Comprobar si la carpeta ya estaba en PATH; si no, avisar como agregarla
$userPath = [Environment]::GetEnvironmentVariable('Path', 'User')
if (($userPath -split ';') -notcontains $dir) {
    try {
        [Environment]::SetEnvironmentVariable('Path', "$userPath;$dir", 'User')
        Write-Host "  Agregado al PATH del usuario: ahora puedes ejecutar 'omegasolver' en cualquier terminal."
    } catch { Write-Host "  Para usarlo desde terminal, agrega al PATH: $dir" }
}

Write-Host ''
Write-Host '  LISTO. Abre OmegaSolver desde el menu de inicio o ejecuta: omegasolver' -ForegroundColor Green
Write-Host '  Consejo: para SFC/DISM ejecuta la app como administrador.' -ForegroundColor DarkGray
Write-Host ''
