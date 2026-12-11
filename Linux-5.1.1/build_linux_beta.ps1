# ============================================================
#  OmegaSolver v5.1.0-BETA [PRIVATE LINUX BUILD]
#  Compilacion CRUZADA desde Windows -> binarios Linux universales
#  Sin WSL, sin Linux, sin emulador: solo dotnet publish.
#
#  Genera en dist_linux/:
#    OmegaSolver_Beta_LINUX_UNIVERSAL_<fecha>.run   <- UN archivo para el tester
#    LEEME_TESTERS_LINUX.txt
#    SHA256SUMS.txt
#
#  El .run detecta arquitectura (x64/arm64) y libc (glibc/musl) y extrae
#  el binario correcto. Cubre todas las distros modernas sin instalar nada:
#    - linux-x64        : Debian/Ubuntu/Mint/Fedora/Arch/openSUSE/RHEL... (glibc)
#    - linux-musl-x64   : Alpine/Void-musl (musl)
#    - linux-arm64      : Raspberry Pi OS 64, laptops ARM, Chromebooks ARM (glibc)
#    - linux-musl-arm64 : Alpine ARM / postmarketOS (musl)
#
#  DISCO: preparado para discos casi llenos:
#    - limpia la cache http de NuGet antes de cada RID
#    - borra la carpeta publish de cada RID tras copiar el binario al staging
#    - borra el runtime pack descargado de cada RID tras usarlo
#    - el staging se borra tras ensamblar el .run
#  Uso:  powershell -ExecutionPolicy Bypass -File build_linux_beta.ps1 [-SkipPublish]
# ============================================================
param([switch]$SkipPublish)
$ErrorActionPreference = 'Stop'
$thisDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$proj = Join-Path $thisDir 'OmegaSolverLinux\OmegaSolverLinux.csproj'
$dist = Join-Path $thisDir 'dist_linux'
$staging = Join-Path $dist '.staging'
$stamp = Get-Date -Format 'yyyyMMdd'
$runFile = Join-Path $dist ("OmegaSolver_Beta_LINUX_UNIVERSAL_{0}.run" -f $stamp)

Write-Host '== OmegaSolver v5.1.0-BETA [PRIVATE LINUX BUILD] ==' -ForegroundColor Yellow

# RAM baja: compilador classic (sin Roslyn server) y MSBuild en un solo nodo.
$lowRamFlags = @('-p:UseSharedCompilation=false', '-m:1', '-nodeReuse:false')

$rids = @(
    @{ rid = 'linux-x64';        note = 'glibc x86_64: Debian/Ubuntu/Mint/Fedora/Arch/openSUSE/RHEL' },
    @{ rid = 'linux-musl-x64';   note = 'musl x86_64: Alpine / Void-musl' },
    @{ rid = 'linux-arm64';      note = 'glibc aarch64: Raspberry Pi OS 64 / laptops ARM' },
    @{ rid = 'linux-musl-arm64'; note = 'musl aarch64: Alpine ARM / postmarketOS' }
)

New-Item -ItemType Directory -Force -Path $dist, $staging | Out-Null

function Clear-NuGetHttpCache {
    try { dotnet nuget locals http-cache --force 2>$null | Out-Null } catch { }
}

if (-not $SkipPublish) {
    foreach ($target in $rids) {
        $rid = $target.rid
        Write-Host ("==> publish {0}  ({1})" -f $rid, $target.note) -ForegroundColor Cyan
        Clear-NuGetHttpCache

        dotnet publish $proj -c Release -r $rid --self-contained true `
            -p:PublishSingleFile=true `
            -p:IncludeNativeLibrariesForSelfExtract=true `
            -p:EnableCompressionInSingleFile=true `
            -p:InvariantGlobalization=true `
            @lowRamFlags
        if ($LASTEXITCODE -ne 0) { throw "dotnet publish fallo para $rid (revisa espacio en disco)" }

        $publishDir = Join-Path $thisDir ("OmegaSolverLinux\bin\Release\net10.0\{0}\publish" -f $rid)
        $exe = Join-Path $publishDir 'OmegaSolver'
        if (-not (Test-Path $exe)) { throw "No se encontro el binario: $exe" }

        $staged = Join-Path $staging ("OmegaSolver_{0}" -f $rid)
        Move-Item $exe $staged -Force
        Write-Host ("    binario en staging: {0} MB" -f [math]::Round((Get-Item $staged).Length / 1MB, 1)) -ForegroundColor DarkCyan

        # Liberar espacio: el publish ya no hace falta (el binario vive en staging).
        Remove-Item -Recurse -Force $publishDir -ErrorAction SilentlyContinue
        Remove-Item -Recurse -Force (Join-Path $thisDir 'OmegaSolverLinux\obj') -ErrorAction SilentlyContinue
        Remove-Item -Recurse -Force (Join-Path $thisDir 'OmegaSolverLinux\bin') -ErrorAction SilentlyContinue

        # El runtime pack de este RID ya se uso: se borra de la cache global.
        $pack = Join-Path $env:USERPROFILE (".nuget\packages\microsoft.netcore.app.runtime.{0}" -f $rid)
        if (Test-Path $pack) { Remove-Item -Recurse -Force $pack -ErrorAction SilentlyContinue }
    }
}

# ---------- empaquetado del instalador universal .run ----------
# Formato: cabecera POSIX sh (LF, UTF-8 sin BOM) + payload crudo con offsets
# exactos. El tester hace:  sh OmegaSolver_Beta_LINUX_UNIVERSAL_*.run
Write-Host '==> empaquetando instalador universal .run' -ForegroundColor Cyan

$sizes = @{}
foreach ($target in $rids) {
    $f = Join-Path $staging ("OmegaSolver_{0}" -f $target.rid)
    if (-not (Test-Path $f)) { throw "Falta el binario en staging: $f (usa -SkipPublish solo si ya existen)" }
    $sizes[$target.rid] = (Get-Item $f).Length
}

# Numeros con ancho FIJO (11 digitos): la longitud de la cabecera no depende
# del valor de los offsets, asi que 2 pasadas bastan para converger.
$pad = { param($n) ([string][long]$n).PadLeft(11, '0') }

function Build-Header($starts, $sizes) {
    $L = New-Object System.Collections.Generic.List[string]
    $L.Add('# ============================================================')
    $L.Add('#  OMEGASOLVER v5.1.0-BETA [PRIVATE LINUX BUILD]')
    $L.Add('#  Instalador universal autoextraible (POSIX sh).')
    $L.Add('#  Uso:            sh OmegaSolver_Beta_LINUX_UNIVERSAL_*.run')
    $L.Add('#  Opciones:       --dir DIR | --desktop | --extract-only [DIR]')
    $L.Add('#                  | --all DIR | --uninstall | --help')
    $L.Add('#  No requiere instalar .NET ni libicu: binarios self-contained.')
    $L.Add('#  Cubre glibc (Debian/Ubuntu/Fedora/Arch/openSUSE/RHEL) y musl')
    $L.Add('#  (Alpine/Void), x64 y arm64. ARM de 32 bits: no incluido en beta.')
    $L.Add('# ============================================================')
    $L.Add('set -u')
    $L.Add('SELF="$0"')
    $L.Add('VERSION="v5.1.0-beta-linux"')
    $L.Add('DEFAULT_DIR="$HOME/.local/share/OmegaSolver"')
    $L.Add('DEST="$DEFAULT_DIR"')
    $L.Add('ACTION="install"')
    $L.Add('DESKTOP=0')
    $L.Add('')
    $L.Add('print_help() {')
    $L.Add('  cat <<EOF')
    $L.Add('OmegaSolver v5.1.0-beta-linux - instalador universal Linux')
    $L.Add('')
    $L.Add('Uso: sh OmegaSolver_Beta_LINUX_UNIVERSAL_*.run [opcion]')
    $L.Add('')
    $L.Add('Opciones:')
    $L.Add('  (sin opcion)   instala en ~/.local/share/OmegaSolver/bin')
    $L.Add('  --dir DIR      instala en la carpeta DIR que indiques')
    $L.Add('  --desktop      crea el lanzador en ~/.local/share/applications')
    $L.Add('  --extract-only [DIR]  solo extrae el binario de tu sistema (sin instalar)')
    $L.Add('  --all DIR      extrae los 4 binarios (x64/arm64, glibc+musl) a DIR')
    $L.Add('  --uninstall    elimina binario y lanzador (los datos se conservan)')
    $L.Add('  --help         esta ayuda')
    $L.Add('EOF')
    $L.Add('}')
    $L.Add('')
    $L.Add('while [ $# -gt 0 ]; do')
    $L.Add('  case "$1" in')
    $L.Add('    --help|-h) print_help; exit 0 ;;')
    $L.Add('    --dir) shift; DEST="$1" ;;')
    $L.Add('    --desktop) DESKTOP=1 ;;')
    $L.Add('    --extract-only) ACTION="extract"; shift; if [ $# -gt 0 ] && [ "${1#--}" = "$1" ]; then DEST="$1"; fi ;;')
    $L.Add('    --all) ACTION="all"; shift; DEST="$1" ;;')
    $L.Add('    --uninstall) ACTION="uninstall" ;;')
    $L.Add('    *) echo "Opcion desconocida: $1 (usa --help)"; exit 2 ;;')
    $L.Add('  esac')
    $L.Add('  shift')
    $L.Add('done')
    $L.Add('')
    $L.Add('ARCH=$(uname -m 2>/dev/null || echo unknown)')
    $L.Add('LIBC=glibc')
    $L.Add('if command -v ldd >/dev/null 2>&1 && ldd --version 2>&1 | head -n 1 | grep -qi musl; then')
    $L.Add('  LIBC=musl')
    $L.Add('elif [ -e /lib/ld-musl-x86_64.so.1 ] || [ -e /lib/ld-musl-aarch64.so.1 ]; then')
    $L.Add('  LIBC=musl')
    $L.Add('fi')
    $L.Add('')
    $L.Add('case "$ARCH" in')
    $L.Add('  x86_64|amd64)  BASE="x64" ;;')
    $L.Add('  aarch64|arm64) BASE="arm64" ;;')
    $L.Add('  armv7l|armv8l|armv6l)')
    $L.Add('    echo "AVISO: tu sistema es ARM de 32 bits ($ARCH). Esta beta incluye"')
    $L.Add('    echo "binarios x64 y arm64 (64 bits). Pide una compilacion linux-arm."')
    $L.Add('    exit 1 ;;')
    $L.Add('  *)')
    $L.Add('    echo "AVISO: arquitectura no reconocida ($ARCH). Esta beta cubre x64 y arm64."')
    $L.Add('    exit 1 ;;')
    $L.Add('esac')
    $L.Add('SEL_RID="linux-$BASE"')
    $L.Add('[ "$LIBC" = "musl" ] && SEL_RID="linux-musl-$BASE"')
    $L.Add('')
    $L.Add('uninstall_app() {')
    $L.Add('  rm -f "$DEFAULT_DIR/bin/OmegaSolver" "$HOME/.local/share/applications/omegasolver.desktop" 2>/dev/null')
    $L.Add('  rmdir "$DEFAULT_DIR/bin" 2>/dev/null')
    $L.Add('  echo "Desinstalado (los datos de ~/.local/share/OmegaSolver se conservan)."')
    $L.Add('}')
    $L.Add('')
    $L.Add('if [ "$ACTION" = "uninstall" ]; then uninstall_app; exit 0; fi')
    $L.Add('')
    $L.Add('extract_one() { # <archivo> <offset-1-based> <tamano-bytes>')
    $L.Add('  tail -c +"$2" "$SELF" | head -c "$3" > "$1" || return 1')
    $L.Add('  [ "$(wc -c < "$1")" = "$3" ] || return 1')
    $L.Add('  return 0')
    $L.Add('}')
    $L.Add('')
    $L.Add('if [ "$ACTION" = "all" ]; then')
    $L.Add('  mkdir -p "$DEST"')
    $L.Add('  echo "Extrayendo los 4 binarios a $DEST ..."')
    foreach ($t in $rids) {
        $L.Add(('  extract_one "$DEST/OmegaSolver_{0}" {1} {2} || {{ echo "Fallo al extraer {0}"; exit 1; }}' -f $t.rid, (& $pad $starts[$t.rid]), (& $pad $sizes[$t.rid])))
        $L.Add(('  chmod +x "$DEST/OmegaSolver_{0}"' -f $t.rid))
    }
    $L.Add('  echo "Listo."')
    $L.Add('  exit 0')
    $L.Add('fi')
    $L.Add('')
    $L.Add('if [ "$ACTION" = "extract" ]; then')
    $L.Add('  mkdir -p "$DEST"')
    $L.Add('  OUT="$DEST/OmegaSolver"')
    $L.Add('  echo "Extrayendo binario para $ARCH ($LIBC) en $OUT ..."')
    $L.Add('  case "$SEL_RID" in')
    foreach ($t in $rids) {
        $L.Add(('    {0}) extract_one "$OUT" {1} {2} || {{ echo "Fallo al extraer"; exit 1; }} ;;' -f ($t.rid -replace '^linux-', ''), (& $pad $starts[$t.rid]), (& $pad $sizes[$t.rid])))
    }
    $L.Add('    *) echo "Combinacion no disponible: $SEL_RID"; exit 1 ;;')
    $L.Add('  esac')
    $L.Add('  chmod +x "$OUT"')
    $L.Add('  echo "Listo: $OUT"')
    $L.Add('  exit 0')
    $L.Add('fi')
    $L.Add('')
    $L.Add('BIN_DIR="$DEST/bin"')
    $L.Add('mkdir -p "$BIN_DIR"')
    $L.Add('OUT="$BIN_DIR/OmegaSolver"')
    $L.Add('echo "OmegaSolver v5.1.0-beta-linux - instalando en $OUT (arquitectura $ARCH, libc $LIBC) ..."')
    $L.Add('case "$SEL_RID" in')
    foreach ($t in $rids) {
        $L.Add(('    {0}) extract_one "$OUT" {1} {2} || {{ echo "Fallo al extraer"; exit 1; }} ;;' -f ($t.rid -replace '^linux-', ''), (& $pad $starts[$t.rid]), (& $pad $sizes[$t.rid])))
    }
    $L.Add('    *) echo "Combinacion no disponible: $SEL_RID"; exit 1 ;;')
    $L.Add('esac')
    $L.Add('chmod +x "$OUT"')
    $L.Add('')
    $L.Add('if [ "$DESKTOP" = 1 ]; then')
    $L.Add('  APPS="$HOME/.local/share/applications"')
    $L.Add('  mkdir -p "$APPS"')
    $L.Add('  {')
    $L.Add('    echo "[Desktop Entry]"')
    $L.Add('    echo "Type=Application"')
    $L.Add('    echo "Name=OmegaSolver"')
    $L.Add('    echo "Comment=Diagnostico, limpieza y mantenimiento (beta)"')
    $L.Add('    echo "Exec=$OUT"')
    $L.Add('    echo "Terminal=false"')
    $L.Add('    echo "Categories=System;Utility;"')
    $L.Add('  } > "$APPS/omegasolver.desktop"')
    $L.Add('  echo "Lanzador creado: $APPS/omegasolver.desktop"')
    $L.Add('fi')
    $L.Add('')
    $L.Add('echo ""')
    $L.Add('echo "== INSTALACION COMPLETADA =="')
    $L.Add('echo "Ejecuta la app con:"')
    $L.Add('echo "  $OUT"')
    $L.Add('echo ""')
    $L.Add('echo "La primera vez la beta pedira la CLAVE que te dio el desarrollador."')
    $L.Add('echo "Si tu escritorio la marca como no confiable, mira LEEME_TESTERS_LINUX.txt."')
    $L.Add('exit 0')
    return (($L -join "`n") + "`n")
}

# 2 pasadas: calcular offsets con la longitud de cabecera estable.
$starts = @{}
$offset = 0
for ($pass = 0; $pass -lt 3; $pass++) {
    $headerText = Build-Header $starts $sizes   # primera vez: starts vacios -> pad 0
    $newOffset = [long]$headerText.Length + 1   # tail -c +N es 1-based
    $changed = $false
    foreach ($t in $rids) {
        if ($starts[$t.rid] -ne $newOffset) { $changed = $true }
        $starts[$t.rid] = $newOffset
        $newOffset += $sizes[$t.rid]
    }
    if (-not $changed -and $pass -gt 0) { break }
}
$headerText = Build-Header $starts $sizes

$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
[IO.File]::WriteAllText($runFile, $headerText, $utf8NoBom)

# append de los 4 binarios (stream, bloques de 8 MB)
$fs = [IO.File]::Open($runFile, 'Append', 'Write')
try {
    $buf = New-Object byte[] (8MB)
    foreach ($t in $rids) {
        $src = [IO.File]::OpenRead((Join-Path $staging ("OmegaSolver_{0}" -f $t.rid)))
        try {
            while (($read = $src.Read($buf, 0, $buf.Length)) -gt 0) { $fs.Write($buf, 0, $read) }
        } finally { $src.Dispose() }
        Write-Host ("    + OmegaSolver_{0}" -f $t.rid) -ForegroundColor DarkCyan
    }
} finally { $fs.Dispose() }

# verificacion de tamano: cabecera + suma de binarios
$expected = [long]$headerText.Length
foreach ($t in $rids) { $expected += $sizes[$t.rid] }
$actual = (Get-Item $runFile).Length
if ($actual -ne $expected) { throw ("Tamano del .run incorrecto: {0} != {1}" -f $actual, $expected) }
Write-Host ("    .run verificado: {0} MB" -f [math]::Round($actual / 1MB, 1)) -ForegroundColor Green

# el staging ya no hace falta (los binarios viven dentro del .run)
Remove-Item -Recurse -Force $staging -ErrorAction SilentlyContinue

# ---------- LEEME + SHA256 ----------
Copy-Item (Join-Path $thisDir 'LEEME_TESTERS_LINUX.txt') (Join-Path $dist 'LEEME_TESTERS_LINUX.txt') -Force

$hash = (Get-FileHash $runFile -Algorithm SHA256).Hash
[IO.File]::WriteAllText((Join-Path $dist 'SHA256SUMS.txt'),
    ("{0}  {1}{2}" -f $hash.ToLowerInvariant(), (Split-Path -Leaf $runFile), "`n"), $utf8NoBom)

Write-Host ''
Write-Host '== LISTO ==' -ForegroundColor Green
Write-Host ("Salida: " + $dist)
Get-ChildItem $dist | Format-Table Name, @{L='MB';E={ if ($_.PSIsContainer) { '' } else { [math]::Round($_.Length/1MB,1) } }}
Write-Host 'Envia a tu amigo UN SOLO archivo: el .run (mas el LEEME si quieres).'
Write-Host 'Funciona en cualquier distro moderna: sh OmegaSolver_Beta_LINUX_UNIVERSAL_*.run'
