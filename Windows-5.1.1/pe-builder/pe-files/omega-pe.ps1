# =====================================================================
# OmegaUtility PE — shell de recuperacion para WinPE (PowerShell 5.1)
# Detecta Windows muertos en los discos, monta sus colmenas de registro
# offline y aplica/revierte el mismo catalogo firmado de OmegaUtility.
# Sin dependencias externas: reg.exe + ConvertFrom-Json + wpeutil.
# =====================================================================
$ErrorActionPreference = 'Continue'
$Root = Split-Path -Parent $MyInvocation.MyCommand.Path
$CatalogPath = Join-Path $Root 'catalog\windows.json'
$PresetsPath = Join-Path $Root 'presets'

# ---------- idioma ----------
$script:Lang = if ($env:OMEGAPE_LANG) { $env:OMEGAPE_LANG } else { 'ES' }
function T {
    param([string]$es, [string]$en)
    if ($script:Lang -eq 'EN') { return $en } else { return $es }
}

# ---------- estado ----------
$script:Catalog = $null
$script:WinRoot = $null          # raiz del Windows offline elegido (ej. C:\Windows)
$script:HiveSoftware = 'HKLM\OMG_OFF'
$script:HiveSystem = 'HKLM\OMG_SYS'
$script:HiveUser = $null         # NTUSER.DAT cargado (opcional)
$script:Loaded = $false
$script:LastSnapshot = $null

function Show-Header {
    Clear-Host
    Write-Host ''
    Write-Host '  ======================================================' -ForegroundColor DarkYellow
    Write-Host '   O M E G A U T I L I T Y   P E  -  recuperacion' -ForegroundColor Yellow
    Write-Host '   OmegaSolver ecosistema  ·  sin sistema operativo' -ForegroundColor DarkGray
    Write-Host '  ======================================================' -ForegroundColor DarkYellow
    if ($script:Loaded) {
        Write-Host ('  Windows objetivo: ' + $script:WinRoot) -ForegroundColor Green
        if ($script:HiveUser) { Write-Host ('  Usuario cargado:  ' + $script:HiveUser) -ForegroundColor Green }
    } else {
        Write-Host ('  ' + (T 'Sin Windows conectado — usa la opcion 1' 'No Windows attached — use option 1')) -ForegroundColor Red
    }
    Write-Host ''
}

function Get-OfflineWindows {
    $found = @()
    $log = @()
    # la unidad de la propia PE (donde vive este script, ej. X:) nunca es objetivo
    $peDrive = ''
    try { $peDrive = ($script:Root.Substring(0, 1)).ToUpper() } catch { }
    $log += ('SCAN peDrive=[' + $peDrive + ']')
    # Doble enumeracion: en WinPE Get-PSDrive a veces no ve volumenes montados
    # tarde; [System.IO.DriveInfo] es el respaldo independiente del proveedor PS.
    $roots = @()
    try {
        $drives = @(Get-PSDrive -PSProvider FileSystem -ErrorAction SilentlyContinue)
        foreach ($d in $drives) { $roots += (($d.Root).TrimEnd('\') + '\') }
        $log += ('PSDRIVE n=' + @($drives).Count + ' roots=[' + ($roots -join ' ') + ']')
    } catch {
        $log += ('PSDRIVE EXC=' + $_.Exception.Message)
    }
    if (@($roots).Count -eq 0) {
        try {
            foreach ($di in [System.IO.DriveInfo]::GetDrives()) {
                if ($di.IsReady) { $roots += $di.Name }
            }
            $log += ('DRIVEINFO roots=[' + ($roots -join ' ') + ']')
        } catch {
            $log += ('DRIVEINFO EXC=' + $_.Exception.Message)
        }
    }
    foreach ($root in @($roots)) {
        if ($root.Length -lt 2) { continue }
        $letter = $root.Substring(0, 1).ToUpper()
        if ($peDrive -and $letter -eq $peDrive) { $log += ('SKIP ' + $root); continue }
        $win = Join-Path $root 'Windows\System32\config\SOFTWARE'
        $ok = Test-Path $win
        $log += ('TEST ' + $root + ' -> ' + $ok)
        if ($ok) {
            $found += New-Object PSObject -Property @{
                Drive = $root
                WinRoot = (Join-Path $root 'Windows')
            }
        }
    }
    $log += ('FOUND=' + @($found).Count)
    foreach ($l in $log) {
        try { $l | Out-File -FilePath 'C:\omg-debug.log' -Append -Encoding ascii } catch { }
    }
    #  La coma evita que PowerShell aplane un array vacio a $null al salir:
    #  sin ella, el llamador recibe $null y .Count -eq 0 no se cumple.
    return ,@($found)
}

function Unmount-Offline {
    if (-not $script:Loaded) { return }
    foreach ($h in @($script:HiveSoftware, $script:HiveSystem, $script:HiveUser)) {
        if ($h) { reg unload $h 2>$null | Out-Null }
    }
    $script:Loaded = $false
    $script:HiveUser = $null
}

function Mount-Offline {
    param([string]$WinRoot)
    Unmount-Offline
    Write-Host ''
    Write-Host (T 'Cargando colmenas de registro (solo lectura inicial)...' 'Loading registry hives (read-only at first)...') -ForegroundColor Cyan
    $soft = Join-Path $WinRoot 'System32\config\SOFTWARE'
    $sys = Join-Path $WinRoot 'System32\config\SYSTEM'
    # DEBUG-OMG: traza persistente en el disco objetivo (leer con: type c:\omg-debug.log)
    try {
        ('ENTRY WinRoot=[' + $WinRoot + '] soft=[' + $soft + '] PS64=' + [Environment]::Is64BitProcess + ' LEC=' + $LASTEXITCODE + ' CWD=' + (Get-Location).Path) | Out-File -FilePath 'C:\omg-debug.log' -Append -Encoding ascii
    } catch { }
    $r1 = reg load $script:HiveSoftware $soft 2>&1
    if ($LASTEXITCODE -ne 0) {
        Write-Host ('  ERROR cargando SOFTWARE: ' + $r1) -ForegroundColor Red
        try {
            ('FAIL1 hive=[' + $script:HiveSoftware + '] RC=' + $LASTEXITCODE + ' ERR=' + (($r1 | Out-String).Trim())) | Out-File -FilePath 'C:\omg-debug.log' -Append -Encoding ascii
        } catch { }
        Read-Host (T '  (debug) Pulsa Enter para volver' '(debug) Press Enter to go back')
        return $false
    }
    $r2 = reg load $script:HiveSystem $sys 2>&1
    try {
        ('OK1 RC2=' + $LASTEXITCODE + ' ERR2=' + (($r2 | Out-String).Trim())) | Out-File -FilePath 'C:\omg-debug.log' -Append -Encoding ascii
    } catch { }
    $script:WinRoot = $WinRoot
    $script:Loaded = $true
    Write-Host (T '  OK. Registro offline listo.' '  OK. Offline registry ready.') -ForegroundColor Green
    return $true
}

function Load-Catalog {
    if ($script:Catalog) { return $script:Catalog }
    if (-not (Test-Path $CatalogPath)) {
        Write-Host ('  ERROR: catalogo no encontrado: ' + $CatalogPath) -ForegroundColor Red
        return $null
    }
    $json = Get-Content $CatalogPath -Raw -Encoding UTF8
    $script:Catalog = ConvertFrom-Json $json
    return $script:Catalog
}

# ---------- mapeo de hives offline ----------
function Map-Hive {
    param([string]$Hive)
    if ($Hive -ieq 'HKLM') { return $script:HiveSoftware }
    if ($Hive -ieq 'HKCU') {
        if ($script:HiveUser) { return $script:HiveUser }
        return $null   # tweak HKCU sin usuario cargado: se omite con aviso
    }
    return $null
}

# Devuelve 'registro', 'comando' o '' (desconocida). Las ops de registro del
# catalogo NO llevan campo 'tipo': se infieren por tener hive+ruta+valor.
# Las de comando (powercfg, bcdedit...) si lo llevan y exigen el SO en marcha.
function Get-OpKind {
    param($op)
    $t = $null
    if ($op.PSObject.Properties['tipo']) { $t = $op.tipo }
    if ($t) { return ([string]$t).ToLowerInvariant() }
    if ($op.hive -and $op.ruta -and $op.valor) { return 'registro' }
    return ''
}

function Get-OpTarget {
    param($op)
    $mapped = Map-Hive $op.hive
    if (-not $mapped) { return $null }
    return ($mapped + '\' + $op.ruta)
}

# ---------- snapshot ----------
function New-Snapshot {
    param([array]$Tweaks, [string]$Tag)
    $stamp = Get-Date -Format 'yyyyMMdd_HHmmss'
    $dir = Join-Path $Root ('snapshots\snap_' + $stamp + '_' + $Tag)
    New-Item -ItemType Directory -Path $dir -Force | Out-Null
    $manifest = @()
    $n = 0
    foreach ($t in $Tweaks) {
        foreach ($op in $t.aplicar) {
            if ((Get-OpKind $op) -ne 'registro') { continue }
            $target = Get-OpTarget $op
            if (-not $target) { continue }
            $file = Join-Path $dir ($t.id.Replace('.','_') + '_' + $n + '.reg')
            reg export $target $file /y 2>$null | Out-Null
            $existed = ($LASTEXITCODE -eq 0)
            if (-not $existed) { Remove-Item $file -ErrorAction SilentlyContinue }
            $manifest += New-Object PSObject -Property @{
                tweak = $t.id; hive = $op.hive; ruta = $op.ruta; valor = $op.valor
                tipoDato = $op.tipoDato; existia = $existed; backup = (Split-Path -Leaf $file)
            }
            $n++
        }
    }
    # @() | ConvertTo-Json produce salida vacia -> manifiesto ilegible en el restore
    if ($manifest.Count -gt 0) {
        $manifest | ConvertTo-Json -Depth 4 | Out-File (Join-Path $dir 'manifest.json') -Encoding UTF8
    } else {
        '[]' | Out-File (Join-Path $dir 'manifest.json') -Encoding UTF8
    }
    $script:LastSnapshot = $dir
    Write-Host ('  Snapshot: ' + (Split-Path -Leaf $dir) + '  (' + $manifest.Count + ' valores)') -ForegroundColor DarkCyan
    return $dir
}

function Restore-Snapshot {
    param([string]$Dir)
    if (-not (Test-Path $Dir)) { Write-Host '  (no hay snapshot)' -ForegroundColor DarkGray; return }
    $mf = Join-Path $Dir 'manifest.json'
    if (-not (Test-Path $mf)) { Write-Host '  (snapshot sin manifest)' -ForegroundColor DarkGray; return }
    $entries = ConvertFrom-Json (Get-Content $mf -Raw -Encoding UTF8)
    $restored = 0
    foreach ($e in $entries) {
        $target = (Map-Hive $e.hive) + '\' + $e.ruta
        if (-not $target) { continue }
        if ($e.existia) {
            $bk = Join-Path $Dir $e.backup
            if (Test-Path $bk) { reg import $bk 2>$null | Out-Null; $restored++ }
        } else {
            reg delete $target /v $e.valor /f 2>$null | Out-Null
            $restored++
        }
    }
    Write-Host ('  ' + (T 'Valores restaurados' 'Values restored') + ': ' + $restored) -ForegroundColor Green
}

# ---------- apply / verify ----------
function Get-RegData {
    param([string]$Target, [string]$ValueName)
    $out = reg query $Target /v $ValueName 2>$null
    if ($LASTEXITCODE -ne 0) { return $null }
    foreach ($line in $out) {
        if ($line -match 'REG_(SZ|DWORD|BINARY|QWORD)\s+(.*)$') { return $Matches[2].Trim() }
    }
    return $null
}

function Invoke-Tweaks {
    param([array]$Tweaks, [string]$Tag)
    if (-not $script:Loaded) {
        Write-Host (T '  Primero conecta un Windows (opcion 1).' '  Attach a Windows first (option 1).') -ForegroundColor Red
        return
    }
    if ($Tweaks.Count -eq 0) { Write-Host '  (nada seleccionado)' -ForegroundColor DarkGray; return }

    Write-Host ''
    Write-Host (T '  1/4 Snapshot del estado original...' '  1/4 Snapshot of original state...') -ForegroundColor Cyan
    $snap = New-Snapshot $Tweaks $Tag

    Write-Host (T '  2/4 Aplicando...' '  2/4 Applying...') -ForegroundColor Cyan
    $applied = @(); $skipped = @(); $failed = @()
    foreach ($t in $Tweaks) {
        $ok = $true; $wroteAny = $false
        foreach ($op in $t.aplicar) {
            $kind = Get-OpKind $op
            if ($kind -eq 'comando') {
                # Comandos (powercfg, bcdedit...) requieren el SO en marcha: se omiten en PE.
                continue
            }
            if ($kind -ne 'registro') { continue }
            $target = Get-OpTarget $op
            if (-not $target) { continue }   # HKCU sin usuario cargado: omitido
            if ($op.tipoDato -ieq 'SZ') {
                $kind = 'REG_SZ'; $data = [string]$op.dato
                if ($op.dato -isnot [string]) { $data = $op.dato.ToString() }
            } else {
                $kind = 'REG_DWORD'
                $num = [int64]$op.dato
                if ($num -lt 0) { $num += 4294967296 }   # int32 negativo -> rango DWORD 0..4294967295 (reg.exe lo acepta decimal)
                $data = $num.ToString()
            }
            reg add $target /v $op.valor /t $kind /d $data /f 2>$null | Out-Null
            if ($LASTEXITCODE -ne 0) { $ok = $false } else { $wroteAny = $true }
        }
        if (-not $ok) { $failed += $t }
        elseif ($wroteAny) { $applied += $t }
        else { $skipped += $t }   # nada se escribio de verdad: omitido, no "aplicado"
    }

    Write-Host (T '  3/4 Verificando...' '  3/4 Verifying...') -ForegroundColor Cyan
    $verified = 0
    foreach ($t in $applied) {
        $good = $true; $checked = 0
        foreach ($op in $t.verificar) {
            if ((Get-OpKind $op) -ne 'registro') { continue }
            $target = Get-OpTarget $op
            if (-not $target) { continue }   # no verificable en PE (HKCU sin usuario)
            $checked++
            $actual = Get-RegData $target $op.valor
            if ($actual -eq $null) { $good = $false; break }
            if ($op.tipoDato -ieq 'DWORD') {
                $a = 0; $e = 0
                if (-not [int64]::TryParse(($actual -replace '0x',''), [System.Globalization.NumberStyles]::HexNumber -bor [System.Globalization.NumberStyles]::AllowLeadingSign, $null, [ref]$a) -and
                    -not [int64]::TryParse($actual, [ref]$a)) { $good = $false; break }
                $e = [int64]$op.esperado
                if ($a -ne $e -and $a -ne ($e -band 0xFFFFFFFF)) { $good = $false; break }
            } else {
                $exp = [string]$op.esperado
                # reg query devuelve los DWORD como hex ("0x0") y las ops verificar
                # del catalogo no siempre declaran tipoDato -> comparar numericamente
                # cuando cualquiera de los dos lo parezca, en vez de comparar strings.
                if ($actual -match '^0x[0-9A-Fa-f]+$' -or $exp -match '^-?[0-9]+$') {
                    $a = 0; $e = 0
                    $okA = [int64]::TryParse(($actual -replace '^0x', ''), [System.Globalization.NumberStyles]::HexNumber, [System.Globalization.CultureInfo]::InvariantCulture, [ref]$a)
                    if (-not $okA) { $okA = [int64]::TryParse($actual, [ref]$a) }
                    $okE = [int64]::TryParse($exp, [ref]$e)
                    if ($okA -and $okE) {
                        if ($a -ne $e -and $a -ne ($e -band 0xFFFFFFFF)) { $good = $false; break }
                    } elseif ($actual -ne $exp) { $good = $false; break }
                } elseif ($actual -ne $exp) { $good = $false; break }
            }
        }
        # verificado de verdad solo si se comprobo al menos una op
        if ($good -and $checked -gt 0) { $verified++ }
    }

    Write-Host (T '  4/4 Resultado:' '  4/4 Result:') -ForegroundColor Cyan
    $resultColor = 'Green'
    if ($failed.Count -gt 0) { $resultColor = 'Red' }
    elseif ($applied.Count -eq 0) { $resultColor = 'Yellow' }   # nada se escribio de verdad
    Write-Host ('  ' + (T 'APLICADOS' 'APPLIED') + ': ' + $applied.Count + '   ' + (T 'VERIFICADOS' 'VERIFIED') + ': ' + $verified + '   ' + (T 'OMITIDOS' 'SKIPPED') + ': ' + $skipped.Count + '   ' + (T 'FALLIDOS' 'FAILED') + ': ' + $failed.Count) -ForegroundColor $resultColor
    if ($skipped.Count -gt 0) {
        Write-Host ('  ' + (T 'Omitidos: tweaks HKCU sin usuario cargado o con ops que exigen el SO en marcha. Conecta un usuario (opcion 1) para aplicarlos.' 'Skipped: HKCU tweaks with no user loaded, or ops needing a running OS. Attach a user (option 1) to apply them.') + ' ' + $skipped.Count) -ForegroundColor DarkYellow
    }
    foreach ($t in $failed) {
        Write-Host ('    [FALLO] ' + $t.id) -ForegroundColor Red
    }
    if ($failed.Count -gt 0) {
        Write-Host (T '  Revirtiendo tweaks fallidos...' '  Reverting failed tweaks...') -ForegroundColor Yellow
        $badIds = @($failed | ForEach-Object { $_.id })
        Restore-SnapshotFiltered $snap $badIds
    }
    Write-Host ''
    Write-Host (T '  Pulsa una tecla para volver al menu...' '  Press a key to return to menu...') -ForegroundColor DarkGray
    $null = $Host.UI.RawUI.ReadKey('NoEcho,IncludeKeyDown')
}

function Restore-SnapshotFiltered {
    param([string]$Dir, [array]$OnlyIds)
    if (-not (Test-Path $Dir)) { return }
    $entries = ConvertFrom-Json (Get-Content (Join-Path $Dir 'manifest.json') -Raw -Encoding UTF8)
    foreach ($e in $entries) {
        if ($OnlyIds -notcontains $e.tweak) { continue }
        $target = (Map-Hive $e.hive) + '\' + $e.ruta
        if (-not $target) { continue }
        if ($e.existia) {
            $bk = Join-Path $Dir $e.backup
            if (Test-Path $bk) { reg import $bk 2>$null | Out-Null }
        } else {
            reg delete $target /v $e.valor /f 2>$null | Out-Null
        }
    }
}

# ---------- menus ----------
function Show-TweakMenu {
    param([string]$PresetId)
    $cat = Load-Catalog
    if (-not $cat) { return }
    $ids = @()
    $presetFile = Join-Path $PresetsPath ($PresetId + '.json')
    if (Test-Path $presetFile) {
        $p = ConvertFrom-Json (Get-Content $presetFile -Raw -Encoding UTF8)
        $ids = @($p.tweaks)
    }
    $selected = @($cat.tweaks | Where-Object { $ids -contains $_.id })
    if ($selected.Count -eq 0) {
        Write-Host '  (preset vacio)' -ForegroundColor DarkGray
        Start-Sleep 2
        return
    }
    Show-Header
    Write-Host ('  PRESET: ' + $PresetId.ToUpperInvariant() + '  (' + $selected.Count + ' ' + (T 'tweaks' 'tweaks') + ')') -ForegroundColor Yellow
    Write-Host ''
    foreach ($t in $selected) {
        $riskColor = @{ seguro = 'Green'; moderado = 'Yellow'; avanzado = 'Red'; experimental = 'Magenta' }[$t.riesgo]
        $title = $t.titulo.ES
        if ($script:Lang -eq 'EN' -and $t.titulo.EN) { $title = $t.titulo.EN }
        Write-Host ('   [' + $t.riesgo.ToUpper().PadRight(12) + '] ' + $t.id) -ForegroundColor $riskColor -NoNewline
        Write-Host ('  ' + $title) -ForegroundColor Gray
    }
    Write-Host ''
    $resp = Read-Host (T '  Aplicar estos tweaks? (s/n) ' 'Apply these tweaks? (y/n) ')
    if ($resp -match '^[sSyY]') {
        $tag = 'preset_' + $PresetId
        Invoke-Tweaks $selected $tag
    }
}

function Show-CategoryMenu {
    $cat = Load-Catalog
    if (-not $cat) { Start-Sleep 2; return }
    $cats = @($cat.tweaks | ForEach-Object { $_.categoria } | Sort-Object -Unique)
    while ($true) {
        Show-Header
        Write-Host ('  ' + (T 'APLICAR POR CATEGORIA' 'APPLY BY CATEGORY')) -ForegroundColor Yellow
        Write-Host ''
        for ($i = 0; $i -lt $cats.Count; $i++) {
            $count = @($cat.tweaks | Where-Object { $_.categoria -eq $cats[$i] }).Count
            Write-Host ('   [' + ($i + 1) + '] ' + $cats[$i] + '  (' + $count + ')') -ForegroundColor White
        }
        Write-Host ('   [0] ' + (T 'Volver' 'Back')) -ForegroundColor DarkGray
        Write-Host ''
        $sel = Read-Host (T '  Opcion' 'Option')
        if ($sel -eq '0' -or $sel -eq '') { return }
        $idx = 0
        if (-not [int]::TryParse($sel, [ref]$idx) -or $idx -lt 1 -or $idx -gt $cats.Count) { continue }
        $chosen = $cats[$idx - 1]
        $list = @($cat.tweaks | Where-Object { $_.categoria -eq $chosen })
        Show-Header
        Write-Host ('  CATEGORIA: ' + $chosen + '  (' + $list.Count + ')') -ForegroundColor Yellow
        Write-Host ''
        foreach ($t in $list) {
            $title = $t.titulo.ES
            if ($script:Lang -eq 'EN' -and $t.titulo.EN) { $title = $t.titulo.EN }
            Write-Host ('   [' + $t.riesgo.ToUpper().PadRight(12) + '] ' + $t.id + '  ' + $title) -ForegroundColor Gray
        }
        Write-Host ''
        $resp = Read-Host (T '  Aplicar estos tweaks? (s/n) ' 'Apply these tweaks? (y/n) ')
        if ($resp -match '^[sSyY]') { Invoke-Tweaks $list ('cat_' + $chosen) }
    }
}

function Show-AttachMenu {
    $wins = @(Get-OfflineWindows)
    Show-Header
    if (-not $wins -or @($wins).Count -eq 0) {
        Write-Host (T '  No se encontro ningun Windows en los discos conectados.' 'No Windows installation found on attached disks.') -ForegroundColor Red
        Write-Host ''
        Read-Host (T '  Pulsa Enter para volver' 'Press Enter to go back')
        return
    }
    Write-Host ('  ' + (T 'WINDOWS DETECTADOS' 'WINDOWS DETECTED')) -ForegroundColor Yellow
    Write-Host ''
    for ($i = 0; $i -lt $wins.Count; $i++) {
        Write-Host ('   [' + ($i + 1) + '] ' + $wins[$i].WinRoot) -ForegroundColor White
    }
    Write-Host ''
    $sel = Read-Host (T '  Elige el Windows a reparar' 'Choose the Windows to repair')
    try {
        ('SEL=[' + $sel + '] COUNT=' + $wins.Count) | Out-File -FilePath 'C:\omg-debug.log' -Append -Encoding ascii
    } catch { }
    $idx = 0
    if (-not [int]::TryParse($sel, [ref]$idx) -or $idx -lt 1 -or $idx -gt $wins.Count) { return }
    if (Mount-Offline $wins[$idx - 1].WinRoot) {
        # ofrecer cargar un usuario (NTUSER.DAT) para tweaks HKCU
        # BUGFIX: los perfiles viven en <unidad>\Users (C:\Users), NO en <WinRoot>\Users (C:\Windows\Users)
        $driveRoot = if ($script:WinRoot.Length -ge 3) { $script:WinRoot.Substring(0, 3) } else { 'C:\' }
        $usersRoot = Join-Path $driveRoot 'Users'
        # -Force: NTUSER.DAT esta oculto+de sistema; sin -Force el scan devuelve 0
        $ntusers = @(Get-ChildItem $usersRoot -Filter 'NTUSER.DAT' -Recurse -Force -ErrorAction SilentlyContinue | Select-Object -First 12)
        # DEBUG-OMG: por que el scan de usuarios no encuentra nada
        try {
            ('USERS n=' + @($ntusers).Count + ' root=[' + $usersRoot + '] exists=' + (Test-Path $usersRoot)) | Out-File -FilePath 'C:\omg-debug.log' -Append -Encoding ascii
            if (@($ntusers).Count -eq 0) {
                $dirs = @(Get-ChildItem $usersRoot -Directory -Force -ErrorAction SilentlyContinue | ForEach-Object { $_.Name })
                ('USERDIRS=[' + ($dirs -join ',') + ']') | Out-File -FilePath 'C:\omg-debug.log' -Append -Encoding ascii
            }
        } catch { }
        if ($ntusers.Count -gt 0) {
            Write-Host ''
            Write-Host ('  ' + (T 'Usuarios encontrados (para tweaks de HKCU):' 'Users found (for HKCU tweaks):')) -ForegroundColor Cyan
            for ($i = 0; $i -lt $ntusers.Count; $i++) {
                Write-Host ('   [' + ($i + 1) + '] ' + $ntusers[$i].FullName) -ForegroundColor White
            }
            Write-Host ('   [0] ' + (T 'Sin usuario (solo HKLM)' 'No user (HKLM only)')) -ForegroundColor DarkGray
            $usel = Read-Host (T '  Elige usuario (0 para omitir)' 'Choose user (0 to skip)')
            $uidx = 0
            if ([int]::TryParse($usel, [ref]$uidx) -and $uidx -ge 1 -and $uidx -le $ntusers.Count) {
                $hiveU = 'HKLM\OMG_OFF_U'
                reg unload $hiveU 2>$null | Out-Null
                $r = reg load $hiveU $ntusers[$uidx - 1].FullName 2>&1
                if ($LASTEXITCODE -eq 0) { $script:HiveUser = $hiveU }
                else { Write-Host ('  (usuario no cargado: ' + $r + ')') -ForegroundColor DarkYellow }
            }
        }
    }
    Start-Sleep 1
}

# ---------- bucle principal ----------
while ($true) {
    Show-Header
    Write-Host ('  ' + (T 'MENU PRINCIPAL' 'MAIN MENU')) -ForegroundColor Yellow
    Write-Host ''
    Write-Host ('   [1] ' + (T 'Conectar / elegir Windows a reparar' 'Attach / choose the Windows to repair')) -ForegroundColor White
    Write-Host ('   [2] ' + (T 'Preset Minimal' 'Minimal preset')) -ForegroundColor White
    Write-Host ('   [3] ' + (T 'Preset Standard' 'Standard preset')) -ForegroundColor White
    Write-Host ('   [4] ' + (T 'Preset Advanced' 'Advanced preset')) -ForegroundColor White
    Write-Host ('   [5] ' + (T 'Aplicar por categoria' 'Apply by category')) -ForegroundColor White
    Write-Host ('   [6] ' + (T 'Revertir ultimo snapshot' 'Revert last snapshot')) -ForegroundColor White
    Write-Host ('   [7] ' + (T 'Terminal (cmd)' 'Terminal (cmd)')) -ForegroundColor White
    Write-Host ('   [8] ' + (T 'Idioma / Language') + ': ' + $script:Lang) -ForegroundColor Green
    Write-Host ('   [9] ' + (T 'Reiniciar el equipo' 'Reboot the computer')) -ForegroundColor White
    Write-Host ('   [0] ' + (T 'Salir (apagar)' 'Exit (shutdown)')) -ForegroundColor DarkGray
    Write-Host ''
    $op = Read-Host (T '  Opcion' 'Option')

    switch ($op) {
        '1' { Show-AttachMenu }
        '2' { Show-TweakMenu 'minimal' }
        '3' { Show-TweakMenu 'standard' }
        '4' { Show-TweakMenu 'advanced' }
        '5' { Show-CategoryMenu }
        '6' {
            if ($script:LastSnapshot -and (Test-Path $script:LastSnapshot)) {
                Restore-Snapshot $script:LastSnapshot
            } else {
                $sd = Join-Path $Root 'snapshots'
                if (Test-Path $sd) {
                    $latest = Get-ChildItem $sd -Directory | Sort-Object Name -Descending | Select-Object -First 1
                    if ($latest) { Restore-Snapshot $latest.FullName }
                }
            }
            Read-Host (T '  Enter para continuar' 'Enter to continue')
        }
        '7' {
            Show-Header
            Write-Host (T '  Escribe "exit" para volver al menu de OmegaUtility.' 'Type "exit" to return to the OmegaUtility menu.') -ForegroundColor DarkGray
            cmd /c cls
            cmd
        }
        '8' {
            if ($script:Lang -eq 'ES') { $script:Lang = 'EN'; $env:OMEGAPE_LANG = 'EN' }
            else { $script:Lang = 'ES'; $env:OMEGAPE_LANG = 'ES' }
        }
        '9' { wpeutil reboot }
        '0' { wpeutil shutdown }
        default { }
    }
}
