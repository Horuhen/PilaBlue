<#
.SYNOPSIS
    Draws PilaBlue's original logo (a rounded blue battery) in every size the MSIX manifest uses.
.DESCRIPTION
    Writes PNGs to packaging/Assets. Run again after changing the drawing; the output is committed.
    Uses System.Drawing from Windows PowerShell 5.1 (no extra dependencies).
#>
[CmdletBinding()]
param(
    [string]$OutDir
)

$ErrorActionPreference = 'Stop'
if (-not $OutDir) { $OutDir = Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) '..\packaging\Assets' }
Add-Type -AssemblyName System.Drawing

$Blue = [System.Drawing.Color]::FromArgb(255, 0x25, 0x63, 0xEB)
$LightBlue = [System.Drawing.Color]::FromArgb(255, 0x60, 0xA5, 0xFA)

function New-RoundedPath([float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = [Math]::Min($r * 2, [Math]::Min($w, $h))
    $p.AddArc($x, $y, $d, $d, 180, 90)
    $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $p.CloseFigure()
    return $p
}

# Draws the battery centred in a W x H canvas, using `fraction` of the shorter side as its width.
function Save-Logo([string]$name, [int]$w, [int]$h, [double]$fraction = 0.78) {
    $bmp = New-Object System.Drawing.Bitmap($w, $h, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)

    $side = [Math]::Min($w, $h)
    $bw = $side * $fraction                 # body + tip width
    $tip = $bw * 0.08
    $bodyW = $bw - $tip
    $bodyH = $bw * 0.52
    $x = ($w - $bw) / 2
    $y = ($h - $bodyH) / 2
    $stroke = [Math]::Max(1.0, $bw * 0.075)
    $radius = $bodyH * 0.28

    # Body outline.
    $pen = New-Object System.Drawing.Pen($Blue, $stroke)
    $pen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round
    $half = $stroke / 2
    $body = New-RoundedPath ($x + $half) ($y + $half) ($bodyW - $stroke) ($bodyH - $stroke) $radius
    $g.DrawPath($pen, $body)

    # Tip.
    $tipH = $bodyH * 0.36
    $tipPath = New-RoundedPath ($x + $bodyW + $stroke * 0.25) ($y + ($bodyH - $tipH) / 2) ($tip - $stroke * 0.25) $tipH ($tip * 0.4)
    $g.FillPath((New-Object System.Drawing.SolidBrush($Blue)), $tipPath)

    # Charge level (three quarters), with a lighter-to-darker blue gradient.
    $gap = $stroke * 0.9
    $innerX = $x + $stroke + $gap
    $innerY = $y + $stroke + $gap
    $innerW = ($bodyW - 2 * ($stroke + $gap)) * 0.75
    $innerH = $bodyH - 2 * ($stroke + $gap)
    if ($innerW -gt 1 -and $innerH -gt 1) {
        $fill = New-RoundedPath $innerX $innerY $innerW $innerH ($radius * 0.55)
        $rect = New-Object System.Drawing.RectangleF($innerX, $innerY, $innerW, $innerH)
        $brush = New-Object System.Drawing.Drawing2D.LinearGradientBrush($rect, $LightBlue, $Blue, [System.Drawing.Drawing2D.LinearGradientMode]::Horizontal)
        $g.FillPath($brush, $fill)
    }

    $g.Dispose()
    $bmp.Save((Join-Path $OutDir $name), [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
}

New-Item -ItemType Directory -Force $OutDir | Out-Null

foreach ($scale in 100, 200, 400) {
    $f = $scale / 100
    Save-Logo "Square44x44Logo.scale-$scale.png"   ([int](44 * $f))  ([int](44 * $f))  0.92
    Save-Logo "Square150x150Logo.scale-$scale.png" ([int](150 * $f)) ([int](150 * $f)) 0.66
    Save-Logo "Wide310x150Logo.scale-$scale.png"   ([int](310 * $f)) ([int](150 * $f)) 0.66
    Save-Logo "Square310x310Logo.scale-$scale.png" ([int](310 * $f)) ([int](310 * $f)) 0.62
    Save-Logo "StoreLogo.scale-$scale.png"         ([int](50 * $f))  ([int](50 * $f))  0.92
}

# Taskbar / Start list sizes (plated and unplated look the same: transparent background).
foreach ($size in 16, 20, 24, 32, 48, 64, 256) {
    Save-Logo "Square44x44Logo.targetsize-$size.png" $size $size 0.94
    Save-Logo "Square44x44Logo.targetsize-${size}_altform-unplated.png" $size $size 0.94
}

Write-Host "Assets written to $((Resolve-Path $OutDir).Path)"
