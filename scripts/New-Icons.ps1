#Requires -Version 5.1
<#
.SYNOPSIS
    Draws the tray and program icons (headphones on a rounded square) and writes multi-size .ico files.
.DESCRIPTION
    The icons are generated, not downloaded, so their source is this script. Run it only when the
    design changes; the resulting .ico files are committed under assets/.
#>
[CmdletBinding()]
param(
    [string]$OutputDirectory = (Join-Path $PSScriptRoot '..\assets')
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

function New-IconBitmap {
    param([int]$Size, [System.Drawing.Color]$Background)

    $bmp = New-Object System.Drawing.Bitmap $Size, $Size
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.Clear([System.Drawing.Color]::Transparent)

    $s = $Size / 32.0
    $radius = 7 * $s
    $rect = New-Object System.Drawing.RectangleF (0.5 * $s), (0.5 * $s), (31 * $s), (31 * $s)
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = 2 * $radius
    $path.AddArc($rect.X, $rect.Y, $d, $d, 180, 90)
    $path.AddArc($rect.Right - $d, $rect.Y, $d, $d, 270, 90)
    $path.AddArc($rect.Right - $d, $rect.Bottom - $d, $d, $d, 0, 90)
    $path.AddArc($rect.X, $rect.Bottom - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    $g.FillPath((New-Object System.Drawing.SolidBrush $Background), $path)

    $white = [System.Drawing.Color]::White
    $pen = New-Object System.Drawing.Pen $white, ([Math]::Max(1.5, 2.6 * $s))
    $pen.StartCap = 'Round'; $pen.EndCap = 'Round'
    # headband
    $g.DrawArc($pen, 7 * $s, 6.5 * $s, 18 * $s, 18 * $s, 180, 180)
    # ear cups
    $brush = New-Object System.Drawing.SolidBrush $white
    $g.FillRectangle($brush, 5.6 * $s, 15.5 * $s, 5.2 * $s, 9 * $s)
    $g.FillRectangle($brush, 21.2 * $s, 15.5 * $s, 5.2 * $s, 9 * $s)
    $g.Dispose()
    return $bmp
}

function Save-Ico {
    param([string]$Path, [System.Drawing.Color]$Background)

    $sizes = 16, 20, 24, 32, 48, 64, 256
    $images = foreach ($size in $sizes) {
        $bmp = New-IconBitmap -Size $size -Background $Background
        $ms = New-Object System.IO.MemoryStream
        $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
        $bmp.Dispose()
        , $ms.ToArray()
    }

    $out = New-Object System.IO.MemoryStream
    $w = New-Object System.IO.BinaryWriter $out
    $w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count)
    $offset = 6 + 16 * $sizes.Count
    for ($i = 0; $i -lt $sizes.Count; $i++) {
        $dim = if ($sizes[$i] -ge 256) { 0 } else { $sizes[$i] }
        $w.Write([byte]$dim); $w.Write([byte]$dim); $w.Write([byte]0); $w.Write([byte]0)
        $w.Write([uint16]1); $w.Write([uint16]32)
        $w.Write([uint32]$images[$i].Length); $w.Write([uint32]$offset)
        $offset += $images[$i].Length
    }
    foreach ($img in $images) { $w.Write($img) }
    $w.Flush()
    [System.IO.File]::WriteAllBytes($Path, $out.ToArray())
    Write-Host "wrote $Path"
}

New-Item -ItemType Directory -Force $OutputDirectory | Out-Null
Save-Ico -Path (Join-Path $OutputDirectory 'icon-on.ico') -Background ([System.Drawing.Color]::FromArgb(255, 14, 124, 102))
Save-Ico -Path (Join-Path $OutputDirectory 'icon-off.ico') -Background ([System.Drawing.Color]::FromArgb(255, 110, 118, 129))
