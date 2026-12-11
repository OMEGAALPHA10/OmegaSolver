$ErrorActionPreference = 'Stop'
$src  = 'C:\Users\ARMON\Desktop\OMEGASOLVER MODULAR'
$dst  = 'C:\Users\ARMON\Desktop\proyecto\OmegaSolverV5\Resources'
$views = Join-Path $dst 'Views'
if (-not (Test-Path $views)) { New-Item -ItemType Directory -Force -Path $views | Out-Null }
$utf8 = New-Object System.Text.UTF8Encoding($false)

function Convert-Xaml([string]$text) {
    # emoji de PowerShell -> marcador
    $text = [regex]::Replace($text, '\$\(\[char\]::ConvertFromUtf32\((0x[0-9A-Fa-f]+)\)\)', '@@U+$1@@')
    $text = [regex]::Replace($text, '\[char\]::ConvertFromUtf32\((0x[0-9A-Fa-f]+)\)', '@@U+$1@@')
    # textos del diccionario de la tienda
    $text = [regex]::Replace($text, '\$\(\$t\.(\w+)\)', '@@T:$1@@')
    # cualquier otra subexpresion se reporta
    foreach ($m in [regex]::Matches($text, '\$\([^)]*\)')) { Write-Host ("AVISO subexpresion: " + $m.Value) }
    # variables simples
    $text = [regex]::Replace($text, '\$([A-Za-z_]\w*)', '@@$1@@')
    foreach ($m in [regex]::Matches($text, '\$')) { Write-Host ("AVISO dolar restante: " + $text.Substring([math]::Max(0,$m.Index-40), [math]::Min(90, $text.Length-[math]::Max(0,$m.Index-40)))) }
    return $text
}

function Extract-HereString([string]$file, [string]$varName, [string]$outName) {
    $lines = [System.IO.File]::ReadAllLines((Join-Path $src $file))
    $start = -1
    for ($i = 0; $i -lt $lines.Count; $i++) {
        if ($lines[$i] -match ('^\s*\$' + [regex]::Escape($varName) + '\s*=\s*@"\s*$')) { $start = $i + 1; break }
    }
    if ($start -lt 0) { throw "no encontrado $varName en $file" }
    $buf = New-Object System.Collections.Generic.List[string]
    for ($i = $start; $i -lt $lines.Count; $i++) {
        if ($lines[$i] -match '^"@\s*$') { break }
        $buf.Add($lines[$i])
    }
    $text = ($buf -join "`r`n")
    $text = Convert-Xaml $text
    [System.IO.File]::WriteAllText((Join-Path $views $outName), $text, $utf8)
    Write-Host ("OK " + $outName + " (" + $buf.Count + " lineas)")
}

Extract-HereString 'Features/Feature.Profile.ps1'            'pfXaml'     'Profile.xaml'
Extract-HereString 'Features/Feature.SettingsWindow.ps1'     'stXaml'     'Settings.xaml'
Extract-HereString 'Features/Feature.Office.ps1'             'ofXaml'     'Office.xaml'
Extract-HereString 'Features/Feature.RepairOptions.ps1'      'doXaml'     'DismOpt.xaml'
Extract-HereString 'Features/Feature.RepairOptions.ps1'      'ckXaml'     'ChkOpt.xaml'
Extract-HereString 'UI/AppStoreWindow-4878-5564.ps1'         'storeXaml'  'Store.xaml'
Extract-HereString 'UI/ShareWindow.ps1'                      'shareXaml'  'Share.xaml'
Extract-HereString 'Modules/Manual/ManualViewer-6412-7124.ps1' 'manualXaml' 'Manual.xaml'

# ---------- manual: 6 bloques en orden (avanzado ES/EN/PT, basico ES/EN/PT) ----------
$mvText = [System.IO.File]::ReadAllText((Join-Path $src 'Modules/Manual/ManualViewer-6412-7124.ps1'))
$blocks = New-Object System.Collections.Generic.List[object]
$rxStart = [regex]'\$(\w+Items)\s*=\s*@\('
$pos = 0
while ($true) {
    $m = $rxStart.Match($mvText, $pos)
    if (-not $m.Success) { break }
    $open = $m.Index + $m.Length - 1
    $depth = 0
    $quote = [char]0
    $end = -1
    for ($c = $open; $c -lt $mvText.Length; $c++) {
        $ch = $mvText[$c]
        if ($quote -ne [char]0) {
            if ($ch -eq $quote) {
                if ($quote -eq [char]39 -and $c + 1 -lt $mvText.Length -and $mvText[$c + 1] -eq [char]39) { $c++; continue }
                $quote = [char]0
            }
            continue
        }
        if ($ch -eq [char]39 -or $ch -eq [char]34) { $quote = $ch; continue }
        if ($ch -eq [char]40) { $depth++ }
        elseif ($ch -eq [char]41) { $depth--; if ($depth -eq 0) { $end = $c; break } }
    }
    if ($end -lt 0) { throw "bloque sin cierre: $($m.Groups[1].Value)" }
    $body = $mvText.Substring($open + 1, $end - $open - 1)
    $arr = @(Invoke-Expression ("@(" + $body + ")"))
    $blocks.Add([pscustomobject]@{ Name = $m.Groups[1].Value; Items = $arr })
    $pos = $end + 1
}
Write-Host ("bloques de manual: " + $blocks.Count)
$order = @('adv_es', 'adv_en', 'adv_pt', 'bas_es', 'bas_en', 'bas_pt')
for ($k = 0; $k -lt $blocks.Count; $k++) {
    $file = "manual_" + $order[$k] + ".txt"
    [System.IO.File]::WriteAllText((Join-Path $dst $file), (($blocks[$k].Items) -join "`r`n"), $utf8)
    Write-Host ("OK " + $file + " (" + $blocks[$k].Items.Count + " items)")
}

# ---------- tienda: catalogo y categorias ----------
function Eval-DataBlock([string]$file, [string]$outJson, [string]$varName) {
    $text = [System.IO.File]::ReadAllText((Join-Path $src $file))
    $text = $text -replace '(?m)^\s*#[^\r\n]*\r?\n', ''
    $text = $text -replace '\$script:', '$'
    Invoke-Expression $text.Trim()
    $data = @(Get-Variable -Name $varName -ValueOnly)
    $json = ConvertTo-Json -InputObject $data -Depth 5
    [System.IO.File]::WriteAllText((Join-Path $dst $outJson), $json, $utf8)
    Write-Host ("OK " + $outJson + " (" + $data.Count + " items)")
}
Eval-DataBlock 'Modules/Tienda/Catalogo-223-345.ps1' 'store_catalog.json' 'OmegaAppCatalog'
Eval-DataBlock 'Modules/Tienda/Catalogo-212-221.ps1' 'store_categories.json' 'OmegaAppCategories'
Write-Host 'FIN'
