# tools/export-legacy-data.ps1
# Exporta datos de la V4.4.4 (PowerShell) a JSON embebido para el port C#:
#   Resources/strings.json  - textos ES/EN/PT fusionados (base + Features)
#   Resources/themes.json   - 18 temas + 6 sub-paletas OMEGASOLVER
#   Resources/omega-logo.b64          - logo principal (base64 exacto)
#   Resources/omega-loading-logo.b64  - logo del cargador (base64 exacto)
# Uso: powershell -NoProfile -ExecutionPolicy Bypass -File tools\export-legacy-data.ps1

param(
    [string]$ModularRoot = 'C:\Users\ARMON\Desktop\OMEGASOLVER MODULAR',
    [string]$OutDir = (Join-Path $PSScriptRoot '..\Resources')
)

$ErrorActionPreference = 'Stop'
$OutDir = [System.IO.Path]::GetFullPath($OutDir)
if (-not (Test-Path -LiteralPath $OutDir)) { New-Item -ItemType Directory -Path $OutDir -Force | Out-Null }
$utf8 = New-Object System.Text.UTF8Encoding($false)

function Write-JsonFile([string]$Path, $Object) {
    $json = $Object | ConvertTo-Json -Depth 10
    [System.IO.File]::WriteAllText($Path, $json, $utf8)
    Write-Host ("  -> {0} ({1:N0} bytes)" -f $Path, ([System.IO.FileInfo]::new($Path)).Length)
}

# ---------- Textos (i18n base + Feature.Strings) ----------
. (Join-Path $ModularRoot 'Core\i18n-353-1769.ps1')
. (Join-Path $ModularRoot 'Features\Feature.Strings.ps1')

$plain = @{
    ES = @{}
    EN = @{}
    PT = @{}
}
foreach ($lang in @('ES', 'EN', 'PT')) {
    foreach ($key in $script:OmegaStrings[$lang].Keys) {
        $plain[$lang][$key] = [string]$script:OmegaStrings[$lang][$key]
    }
}
Write-Host ("Textos: ES={0} EN={1} PT={2}" -f $plain.ES.Count, $plain.EN.Count, $plain.PT.Count)
Write-JsonFile (Join-Path $OutDir 'strings.json') $plain

# ---------- Temas + sub-paletas ----------
. (Join-Path $ModularRoot 'Core\Theme-7263-7462.ps1')
. (Join-Path $ModularRoot 'Core\Theme-7191-7261.ps1')

$themes = @{}
foreach ($name in $script:OmegaThemes.Keys) {
    $entry = @{}
    foreach ($k in $script:OmegaThemes[$name].Keys) { $entry[$k] = [string]$script:OmegaThemes[$name][$k] }
    $themes[$name] = $entry
}
$subPalettes = @{}
foreach ($name in $script:OmegaSolverPalettes.Keys) {
    $entry = @{}
    foreach ($k in $script:OmegaSolverPalettes[$name].Keys) { $entry[$k] = [string]$script:OmegaSolverPalettes[$name][$k] }
    $subPalettes[[string]$name] = $entry
}
Write-Host ("Temas: {0} | Sub-paletas: {1}" -f $themes.Count, $subPalettes.Count)
Write-JsonFile (Join-Path $OutDir 'themes.json') @{ themes = $themes; subPalettes = $subPalettes }

# ---------- Logos base64 ----------
function Export-HereString([string]$Fragment, [string]$Variable, [string]$OutFile) {
    $raw = [System.IO.File]::ReadAllText((Join-Path $ModularRoot $Fragment))
    $marker = '$script:' + $Variable + " = @'"
    $start = $raw.IndexOf($marker, [System.StringComparison]::Ordinal)
    if ($start -lt 0) { throw "No se encontro $Variable en $Fragment" }
    $start = $raw.IndexOf("`n", $start) + 1
    $end = $raw.IndexOf("`n'@", $start, [System.StringComparison]::Ordinal)
    if ($end -lt 0) { throw "No se encontro cierre del here-string en $Fragment" }
    $b64 = $raw.Substring($start, $end - $start).Trim()
    [System.IO.File]::WriteAllText((Join-Path $OutDir $OutFile), $b64, $utf8)
    Write-Host ("  -> {0} ({1:N0} chars base64)" -f $OutFile, $b64.Length)
}
Export-HereString 'Core\Bootstrap-86-88.ps1'   'OmegaLogoB64'        'omega-logo.b64'
Export-HereString 'Core\Bootstrap-92-94.ps1'   'OmegaLoadingLogoB64' 'omega-loading-logo.b64'

Write-Host 'Export completo.'
