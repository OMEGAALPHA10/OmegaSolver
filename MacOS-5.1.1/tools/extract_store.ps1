$ErrorActionPreference = 'Stop'
$src = 'C:\Users\ARMON\Desktop\OMEGASOLVER MODULAR'
$dst = 'C:\Users\ARMON\Desktop\proyecto\OmegaSolverV5\Resources'
$utf8 = New-Object System.Text.UTF8Encoding($false)

function Eval-DataBlock([string]$file, [string]$outJson, [string]$varName) {
    $text = [System.IO.File]::ReadAllText((Join-Path $src $file))
    $text = $text -replace '(?m)^\s*#[^\r\n]*\r?\n', ''
    $text = $text -replace '\$script:', '$'
    Invoke-Expression $text.Trim()
    $data = @(Get-Variable -Name $varName -ValueOnly)
    if ($data.Count -eq 1 -and $data[0] -is [array]) { $data = $data[0] }
    $json = $data | ConvertTo-Json -Depth 5
    [System.IO.File]::WriteAllText((Join-Path $dst $outJson), $json, $utf8)
    Write-Host ("OK " + $outJson + " (" + $data.Count + " items)")
}
Eval-DataBlock 'Modules/Tienda/Catalogo-223-345.ps1' 'store_catalog.json' 'OmegaAppCatalog'
Eval-DataBlock 'Modules/Tienda/Catalogo-212-221.ps1' 'store_categories.json' 'OmegaAppCategories'
