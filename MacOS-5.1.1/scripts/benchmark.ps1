#Requires -Version 5.1
<#
    Benchmarks: V5 publicada vs V4.4.4 modular (copia en TEMP, el original no se toca).
    - Arranque en frio hasta que la ventana principal responde (3 corridas, mediana).
    - RAM (working set) tras 4 s de inactividad.
    - Tamano del ejecutable.
    Uso:
        powershell -ExecutionPolicy Bypass -File scripts\benchmark.ps1
        powershell -ExecutionPolicy Bypass -File scripts\benchmark.ps1 -Runs 5
#>
[CmdletBinding()]
param(
    [int]$Runs = 3,
    [int]$TimeoutSeconds = 240
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$v5Exe = Join-Path $root 'dist\win-x64\OmegaSolver.exe'
$v4Dir = 'C:\Users\ARMON\Desktop\OMEGASOLVER MODULAR'
$v4Exe = Join-Path $v4Dir 'OmegaSolver.exe'
$benchDir = Join-Path $env:TEMP 'omega-v4-bench'

if (-not (Test-Path $v5Exe)) { throw "No existe $v5Exe. Ejecuta scripts\publish.ps1 primero." }
if (-not (Test-Path $v4Exe)) { throw "No existe $v4Exe." }

# El original V4.4.4 se copia a TEMP para no escribir nada dentro de su carpeta.
if (-not (Test-Path $benchDir)) {
    Write-Host 'Copiando V4.4.4 a TEMP (el original no se toca)...' -ForegroundColor Cyan
    New-Item -ItemType Directory -Path $benchDir | Out-Null
    Copy-Item (Join-Path $v4Dir '*') $benchDir -Recurse -Force
}
$v4Copy = Join-Path $benchDir 'OmegaSolver.exe'

function Stop-BenchApps {
    # V4 es un stub ps12exe: la ventana real la muestra powershell.exe.
    Get-Process -ErrorAction SilentlyContinue | Where-Object {
        $_.ProcessName -eq 'OmegaSolver' -or ($_.MainWindowTitle -like '*OmegaSolver*')
    } | ForEach-Object {
        try { $_.CloseMainWindow() | Out-Null } catch { }
        Start-Sleep -Milliseconds 500
        try { if (-not $_.HasExited) { $_.Kill() } } catch { }
    }
    Start-Sleep -Milliseconds 800
}

function Find-OmegaWindow([string]$TitlePattern) {
    Get-Process -ErrorAction SilentlyContinue | Where-Object {
        $_.MainWindowTitle -like $TitlePattern
    } | Select-Object -First 1
}

function Measure-App([string]$Path, [string]$WorkDir, [string]$Label, [string]$TitlePattern) {
    Write-Host ("`n=== {0} ===" -f $Label) -ForegroundColor Cyan
    $starts = @()
    $rams = @()
    $cpus = @()
    for ($i = 1; $i -le $Runs; $i++) {
        Stop-BenchApps
        Start-Sleep -Seconds 8
        $sw = [System.Diagnostics.Stopwatch]::StartNew()
        $launcher = Start-Process -FilePath $Path -WorkingDirectory $WorkDir -PassThru
        $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
        $target = $null
        while (-not $target -and (Get-Date) -lt $deadline) {
            $target = Find-OmegaWindow $TitlePattern
            if (-not $target) { Start-Sleep -Milliseconds 120 }
        }
        $sw.Stop()
        $startMs = [int]$sw.ElapsedMilliseconds
        $cpuSec = 0
        if ($target) {
            try { $target.Refresh(); $cpuSec = [math]::Round($target.TotalProcessorTime.TotalSeconds, 1) } catch { }
        }
        Start-Sleep -Seconds 4
        $ramMb = 0
        if ($target) {
            try { $target.Refresh(); if (-not $target.HasExited) { $ramMb = [math]::Round($target.WorkingSet64 / 1MB, 1) } } catch { }
        }
        $starts += $startMs
        $rams += $ramMb
        $cpus += $cpuSec
        Write-Host ("  corrida {0}: arranque {1} ms, CPU {2} s, RAM {3} MB, ventana='{4}'" -f $i, $startMs, $cpuSec, $ramMb, ($target.MainWindowTitle))
    }
    Stop-BenchApps

    $sorted = $starts | Sort-Object
    $median = $sorted[[int][math]::Floor($sorted.Count / 2)]
    $sRam = $rams | Sort-Object
    $medianRam = $sRam[[int][math]::Floor($sRam.Count / 2)]
    $sCpu = $cpus | Sort-Object
    $medianCpu = $sCpu[[int][math]::Floor($sCpu.Count / 2)]
    return [pscustomobject]@{
        App            = $Label
        ArranqueMin    = ($starts | Measure-Object -Minimum).Minimum
        ArranqueMediana = $median
        ArranqueMax    = ($starts | Measure-Object -Maximum).Maximum
        'CPU_mediana_s' = $medianCpu
        'RAM_mediana_MB' = $medianRam
        Tamano_MB      = [math]::Round((Get-Item $Path).Length / 1MB, 1)
    }
}

$r5 = Measure-App $v5Exe (Split-Path -Parent $v5Exe) 'V5.1.0 (C# .NET 10)' '*OmegaSolver V5*'
$r4 = Measure-App $v4Copy $benchDir 'V4.4.4 (scripted)' '*OmegaSolver V4*'

Write-Host "`n=== Resumen ===" -ForegroundColor Cyan
$r5, $r4 | Format-Table -AutoSize | Out-String | Write-Host

$factor = [math]::Round($r4.ArranqueMediana / [math]::Max($r5.ArranqueMediana, 1), 1)
$v4FolderMb = [math]::Round(((Get-ChildItem $benchDir -Recurse -File | Measure-Object Length -Sum).Sum) / 1MB, 1)
Write-Host ''
if ($factor -ge 1) {
    Write-Host ("Arranque: V4 = {0} ms, V5 = {1} ms  ->  V5 arranca {2}x mas rapido (mediana)" -f `
        $r4.ArranqueMediana, $r5.ArranqueMediana, $factor)
} else {
    Write-Host ("Arranque: V4 = {0} ms, V5 = {1} ms  ->  V5 tarda {2}x mas (disco lento)" -f `
        $r4.ArranqueMediana, $r5.ArranqueMediana, [math]::Round($r5.ArranqueMediana / [math]::Max($r4.ArranqueMediana, 1), 1))
}
Write-Host ("RAM: V4 = {0} MB, V5 = {1} MB" -f $r4.'RAM_mediana_MB', $r5.'RAM_mediana_MB')
Write-Host ("CPU hasta primer render: V4 = {0} s, V5 = {1} s" -f $r4.'CPU_mediana_s', $r5.'CPU_mediana_s')
Write-Host ("Tamano: V5 = {0} MB (single-file); V4 = {1} MB de carpeta (stub de {2} MB + scripts)" -f `
    $r5.Tamano_MB, $v4FolderMb, $r4.Tamano_MB)
exit 0
