# make_utility_logo.ps1 — genera el logo de OmegaUtility (familia visual OmegaSolver: Omega negro + dorado,
# con sliders de utilidad dentro en vez del triskelion). Salida: assets/logo.png (512x512, fondo transparente).
Add-Type -AssemblyName System.Drawing

$size = 512
$bmp = New-Object System.Drawing.Bitmap($size, $size)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$g.Clear([System.Drawing.Color]::Transparent)

$gold     = [System.Drawing.Color]::FromArgb(255, 242, 194, 0)
$goldDark = [System.Drawing.Color]::FromArgb(255, 160, 120, 0)
$black    = [System.Drawing.Color]::FromArgb(255, 12, 12, 12)

$cx = 256.0; $cy = 238.0; $r = 150.0

# ---- anillo del omega: halo dorado + cuerpo negro + filo dorado ----
$ringRect = [System.Drawing.RectangleF]::new($cx - $r, $cy - $r, 2*$r, 2*$r)
$g.DrawArc([System.Drawing.Pen]::new($gold, 52), $ringRect, 118, 304)   # halo exterior
$g.DrawArc([System.Drawing.Pen]::new($black, 38), $ringRect, 118, 304)  # cuerpo
$g.DrawArc([System.Drawing.Pen]::new($gold, 6),  $ringRect, 118, 304)   # filo interior

# ---- pies angulares (base del omega, estilo soporte mecanico) ----
function Foot($mirror) {
    # polygon del pie izquierdo; $mirror = true para el derecho
    $pts = @(
        [System.Drawing.PointF]::new(190, 340),
        [System.Drawing.PointF]::new(163, 388),
        [System.Drawing.PointF]::new(150, 428),
        [System.Drawing.PointF]::new(228, 428),
        [System.Drawing.PointF]::new(228, 408),
        [System.Drawing.PointF]::new(210, 372),
        [System.Drawing.PointF]::new(214, 344)
    )
    if ($mirror) { $pts = $pts | ForEach-Object { [System.Drawing.PointF]::new($size - $_.X, $_.Y) } }
    $path = [System.Drawing.Drawing2D.GraphicsPath]::new()
    $path.AddPolygon($pts)
    $g.FillPath([System.Drawing.SolidBrush]::new($black), $path)
    $pen = [System.Drawing.Pen]::new($gold, 5)
    $pen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round
    $g.DrawPath($pen, $path)
    $path.Dispose()
}
Foot $false
Foot $true

# ---- sliders de utilidad (identidad propia de OmegaUtility) ----
function Slider($x, $knobY) {
    $pen = [System.Drawing.Pen]::new($gold, 7)
    $pen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $pen.EndCap   = [System.Drawing.Drawing2D.LineCap]::Round
    $g.DrawLine($pen, $x, 168, $x, 318)
    # rombo del knob con filo negro
    $d = 17.0
    $pts = @(
        [System.Drawing.PointF]::new($x,     $knobY - $d),
        [System.Drawing.PointF]::new($x+$d,  $knobY),
        [System.Drawing.PointF]::new($x,     $knobY + $d),
        [System.Drawing.PointF]::new($x-$d,  $knobY)
    )
    $path = [System.Drawing.Drawing2D.GraphicsPath]::new()
    $path.AddPolygon($pts)
    $g.FillPath([System.Drawing.SolidBrush]::new($black), $path)
    $penK = [System.Drawing.Pen]::new($gold, 5)
    $penK.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round
    $g.DrawPath($penK, $path)
    # punto central dorado
    $g.FillEllipse([System.Drawing.SolidBrush]::new($gold), $x-4, $knobY-4, 8, 8)
}
Slider 196 236
Slider 256 200
Slider 316 272

$g.Dispose()

# ---- guardar ----
$outDir = Join-Path $PSScriptRoot "assets"
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
$outPath = Join-Path $outDir "logo.png"
$bmp.Save($outPath, [System.Drawing.Imaging.ImageFormat]::Png)
$bmp.Dispose()
Write-Host "Logo generado: $outPath"
