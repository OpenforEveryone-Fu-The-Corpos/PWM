# ============================================================================
# A Project by Studio DLLusion (https://www.dllusion.com)
# Required Notice: Copyright (c) 2026 DLLusion (https://www.dllusion.com) / .keng (https://www.youtube.com/channel/UC4IqXVd9iyJKWGw0u-aQWBg)
#
# Created for the free community, against corporate exploitation.
# Studio name "DLLusion", website "www.dllusion.com", author name ".keng"
# and the official YouTube channel link must remain intact and unaltered
# in all copies and derivative works.
# ============================================================================

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing

$outDir = Join-Path $PSScriptRoot "..\src\Pwm.App\Assets"
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
$icoPath = Join-Path $outDir "pwm.ico"

function New-RoundedRectPath([float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
    $gp = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $r * 2.0
    $gp.AddArc($x, $y, $d, $d, 180, 90)
    $gp.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $gp.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $gp.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $gp.CloseFigure()
    return $gp
}

function Render-LogoPngBytes([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)

    $s = $size / 64.0

    # 1. Obsidian rounded chassis
    $chassisPath = New-RoundedRectPath (2 * $s) (2 * $s) (60 * $s) (60 * $s) (13 * $s)
    $chassisBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        [System.Drawing.PointF]::new(0, 0),
        [System.Drawing.PointF]::new($size, $size),
        [System.Drawing.Color]::FromArgb(255, 9, 12, 19),
        [System.Drawing.Color]::FromArgb(255, 18, 24, 36))
    $chassisPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 37, 49, 70), [Math]::Max(1.0, 2.0 * $s))
    $g.FillPath($chassisBrush, $chassisPath)
    $g.DrawPath($chassisPen, $chassisPath)

    # 2. Crimson Studio DLLusion HUD corner accents (#FF1E2D)
    if ($size -ge 24) {
        $crimsonPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 255, 30, 45), [Math]::Max(1.2, 2.4 * $s))
        $g.DrawLines($crimsonPen, [System.Drawing.PointF[]]@(
            [System.Drawing.PointF]::new(8 * $s, 16 * $s),
            [System.Drawing.PointF]::new(8 * $s, 8 * $s),
            [System.Drawing.PointF]::new(16 * $s, 8 * $s)
        ))
        $g.DrawLines($crimsonPen, [System.Drawing.PointF[]]@(
            [System.Drawing.PointF]::new(48 * $s, 8 * $s),
            [System.Drawing.PointF]::new(56 * $s, 8 * $s),
            [System.Drawing.PointF]::new(56 * $s, 16 * $s)
        ))
        $crimsonPen.Dispose()
    }

    # 3. Shackle arch
    $shacklePen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 110, 231, 183), [Math]::Max(1.5, 4.4 * $s))
    $shacklePen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $shacklePen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $shacklePath = New-Object System.Drawing.Drawing2D.GraphicsPath
    $shacklePath.AddLine([float](23 * $s), [float](27 * $s), [float](23 * $s), [float](19.5 * $s))
    $shacklePath.AddArc([float](23 * $s), [float](10.5 * $s), [float](18 * $s), [float](18 * $s), 180, 180)
    $shacklePath.AddLine([float](41 * $s), [float](19.5 * $s), [float](41 * $s), [float](27 * $s))
    $g.DrawPath($shacklePen, $shacklePath)

    # 4. Emerald armored vault shield
    $shieldPath = New-Object System.Drawing.Drawing2D.GraphicsPath
    $shieldPath.AddLine([float](15 * $s), [float](25 * $s), [float](49 * $s), [float](25 * $s))
    $shieldPath.AddArc([float](46 * $s), [float](25 * $s), [float](6 * $s), [float](6 * $s), 270, 90)
    $shieldPath.AddLine([float](52 * $s), [float](28 * $s), [float](52 * $s), [float](39 * $s))
    $shieldPath.AddBezier(
        [System.Drawing.PointF]::new(52 * $s, 39 * $s),
        [System.Drawing.PointF]::new(52 * $s, 47.5 * $s),
        [System.Drawing.PointF]::new(43.5 * $s, 53.5 * $s),
        [System.Drawing.PointF]::new(32 * $s, 56.5 * $s))
    $shieldPath.AddBezier(
        [System.Drawing.PointF]::new(32 * $s, 56.5 * $s),
        [System.Drawing.PointF]::new(20.5 * $s, 53.5 * $s),
        [System.Drawing.PointF]::new(12 * $s, 47.5 * $s),
        [System.Drawing.PointF]::new(12 * $s, 39 * $s))
    $shieldPath.AddLine([float](12 * $s), [float](39 * $s), [float](12 * $s), [float](28 * $s))
    $shieldPath.AddArc([float](12 * $s), [float](25 * $s), [float](6 * $s), [float](6 * $s), 180, 90)
    $shieldPath.CloseFigure()

    $shieldBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        [System.Drawing.PointF]::new(12 * $s, 25 * $s),
        [System.Drawing.PointF]::new(52 * $s, 57 * $s),
        [System.Drawing.Color]::FromArgb(255, 52, 211, 153),
        [System.Drawing.Color]::FromArgb(255, 5, 150, 105))
    $shieldPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 167, 243, 208), [Math]::Max(1.0, 1.3 * $s))
    $g.FillPath($shieldBrush, $shieldPath)
    $g.DrawPath($shieldPen, $shieldPath)

    # 5. Keyhole
    $keyholeBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 7, 18, 14))
    $g.FillEllipse($keyholeBrush, [float]((32 - 4.6) * $s), [float]((36.6 - 4.6) * $s), [float](9.2 * $s), [float](9.2 * $s))
    $g.FillPolygon($keyholeBrush, [System.Drawing.PointF[]]@(
        [System.Drawing.PointF]::new(29.6 * $s, 39.2 * $s),
        [System.Drawing.PointF]::new(34.4 * $s, 39.2 * $s),
        [System.Drawing.PointF]::new(35.6 * $s, 48.5 * $s),
        [System.Drawing.PointF]::new(28.4 * $s, 48.5 * $s)
    ))

    if ($size -ge 32) {
        $dotBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 236, 253, 245))
        $g.FillEllipse($dotBrush, [float]((32 - 1.5) * $s), [float]((36.6 - 1.5) * $s), [float](3.0 * $s), [float](3.0 * $s))
        $dotBrush.Dispose()
    }

    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $bytes = $ms.ToArray()

    $ms.Dispose()
    $keyholeBrush.Dispose()
    $shieldPen.Dispose()
    $shieldBrush.Dispose()
    $shieldPath.Dispose()
    $shacklePath.Dispose()
    $shacklePen.Dispose()
    $chassisPen.Dispose()
    $chassisBrush.Dispose()
    $chassisPath.Dispose()
    $g.Dispose()
    $bmp.Dispose()

    return ,$bytes
}

$sizes = @(16, 24, 32, 48, 64, 128, 256)
$frames = @()
foreach ($sz in $sizes) {
    $frames += ,@{ Size = $sz; Bytes = (Render-LogoPngBytes $sz) }
}

$fs = [System.IO.File]::Create($icoPath)
$bw = New-Object System.IO.BinaryWriter($fs)
$bw.Write([uint16]0)             # Reserved
$bw.Write([uint16]1)             # Type = 1 (ICO)
$bw.Write([uint16]$frames.Count) # Image count

$offset = 6 + (16 * $frames.Count)
foreach ($f in $frames) {
    $szByte = if ($f.Size -eq 256) { [byte]0 } else { [byte]$f.Size }
    $bw.Write($szByte)
    $bw.Write($szByte)
    $bw.Write([byte]0)
    $bw.Write([byte]0)
    $bw.Write([uint16]1)
    $bw.Write([uint16]32)
    $bw.Write([uint32]$f.Bytes.Length)
    $bw.Write([uint32]$offset)
    $offset += $f.Bytes.Length
}

foreach ($f in $frames) {
    $bw.Write([byte[]]$f.Bytes)
}

$bw.Flush()
$bw.Dispose()
$fs.Dispose()
Write-Output "Generated multi-size icon: $icoPath ($((Get-Item $icoPath).Length) bytes)"
