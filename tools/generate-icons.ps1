<#
.SYNOPSIS
Generates crisp multi-resolution Windows .ico files and extension PNGs
matching the canonical minimal Swiss monochrome SVGs in assets/icons/.
#>
$ErrorActionPreference = 'Stop'

Add-Type -AssemblyName System.Drawing

$ScriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$RepoRoot = (Resolve-Path "$ScriptDir\..").Path
$AppAssetsDir = Join-Path $RepoRoot "CmplPiler\Assets"
New-Item -ItemType Directory -Force -Path $AppAssetsDir | Out-Null

function New-RoundedRectPath([float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $r * 2
    $path.AddArc($x, $y, $d, $d, 180, 90)
    $path.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $path.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $path.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    return $path
}

function New-PointArray([float[]]$coords) {
    $pts = New-Object 'System.Drawing.PointF[]' ($coords.Length / 2)
    for ($i = 0; $i -lt $coords.Length; $i += 2) {
        $pts[$i / 2] = [System.Drawing.PointF]::new($coords[$i], $coords[$i + 1])
    }
    return ,$pts
}

function Render-CmplAppBitmap([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)

    $s = $size / 256.0
    $g.ScaleTransform([float]$s, [float]$s)

    # Matte obsidian Swiss tile with tight corners and subtle neutral hairline
    $bgPath = New-RoundedRectPath 12 12 232 232 28
    $bgBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 17, 17, 19))
    $g.FillPath($bgBrush, $bgPath)

    $borderWidth = if ($size -le 24) { 8.0 } else { 4.0 }
    $borderPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 44, 44, 48), [float]$borderWidth)
    $g.DrawPath($borderPen, $bgPath)

    $whiteBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 250, 250, 250))
    $silverBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 161, 161, 170))

    # Architectural 45-degree chamfered C
    $cPts = New-PointArray @(
        132, 56,  82, 56,  54, 84,  54, 172,  82, 200,  132, 200,
        132, 172, 94, 172, 82, 160, 82, 96,   94, 84,   132, 84
    )
    $g.FillPolygon($whiteBrush, $cPts)

    # Sharp 45-degree mitered chevron (>)
    $chevPts = New-PointArray @(
        120, 92,  144, 92,  180, 128,  144, 164,  120, 164,  156, 128
    )
    $g.FillPolygon($whiteBrush, $chevPts)

    # Brushed silver block cursor / underscore
    $g.FillRectangle($silverBrush, [float]148, [float]176, [float]54, [float]24)

    $silverBrush.Dispose(); $whiteBrush.Dispose()
    $borderPen.Dispose(); $bgBrush.Dispose(); $bgPath.Dispose()
    $g.Dispose()
    return $bmp
}

function Render-CmplFileBitmap([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)

    $s = $size / 256.0
    $g.ScaleTransform([float]$s, [float]$s)

    # Sharp 45-degree dog-ear document silhouette
    $docPts = New-PointArray @(
        36, 18,  158, 18,  220, 80,  220, 238,  36, 238
    )
    $docBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 20, 20, 23))
    $g.FillPolygon($docBrush, $docPts)

    # Subtle folded corner fill
    $foldPts = New-PointArray @(
        158, 18,  158, 80,  220, 80
    )
    $foldBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 42, 42, 48))
    $g.FillPolygon($foldBrush, $foldPts)

    $outlineWidth = if ($size -le 24) { 14.0 } else { 10.0 }
    $outlinePen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 212, 212, 216), [float]$outlineWidth)
    $outlinePen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Miter
    $g.DrawPolygon($outlinePen, $docPts)
    $g.DrawLines($outlinePen, $foldPts)

    $whiteBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 250, 250, 250))
    $silverBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 161, 161, 170))

    # Chamfered C inside document
    $cPts = New-PointArray @(
        124, 108,  84, 108,  64, 128,  64, 184,  84, 204,  124, 204,
        124, 182,  94, 182,  86, 174,  86, 138,  94, 130,  124, 130
    )
    $g.FillPolygon($whiteBrush, $cPts)

    # Sharp 45-degree chevron (>) in silver
    $chevPts = New-PointArray @(
        134, 124,  156, 124,  188, 156,  156, 188,  134, 188,  166, 156
    )
    $g.FillPolygon($silverBrush, $chevPts)

    $silverBrush.Dispose(); $whiteBrush.Dispose()
    $outlinePen.Dispose(); $foldBrush.Dispose(); $docBrush.Dispose()
    $g.Dispose()
    return $bmp
}

function Convert-BitmapToIcoDib([System.Drawing.Bitmap]$bmp) {
    $w = $bmp.Width
    $h = $bmp.Height
    $xorSize = $w * $h * 4
    $andStride = [int](([math]::Floor(($w + 31) / 32)) * 4)
    $andSize = $andStride * $h

    $ms = New-Object System.IO.MemoryStream
    $bw = New-Object System.IO.BinaryWriter($ms)
    try {
        # BITMAPINFOHEADER (40 bytes) — height is 2*h for XOR + AND masks
        $bw.Write([uint32]40)                 # biSize
        $bw.Write([int32]$w)                  # biWidth
        $bw.Write([int32]($h * 2))            # biHeight
        $bw.Write([uint16]1)                  # biPlanes
        $bw.Write([uint16]32)                 # biBitCount
        $bw.Write([uint32]0)                  # biCompression (BI_RGB)
        $bw.Write([uint32]($xorSize + $andSize)) # biSizeImage
        $bw.Write([int32]0)                   # biXPelsPerMeter
        $bw.Write([int32]0)                   # biYPelsPerMeter
        $bw.Write([uint32]0)                  # biClrUsed
        $bw.Write([uint32]0)                  # biClrImportant

        # XOR mask: bottom-up 32-bit BGRA rows
        for ($y = $h - 1; $y -ge 0; $y--) {
            for ($x = 0; $x -lt $w; $x++) {
                $px = $bmp.GetPixel($x, $y)
                $bw.Write([byte]$px.B)
                $bw.Write([byte]$px.G)
                $bw.Write([byte]$px.R)
                $bw.Write([byte]$px.A)
            }
        }

        # AND mask: bottom-up 1-bit transparency mask (1 = transparent where A == 0)
        for ($y = $h - 1; $y -ge 0; $y--) {
            $row = New-Object byte[] $andStride
            for ($x = 0; $x -lt $w; $x++) {
                $px = $bmp.GetPixel($x, $y)
                if ($px.A -eq 0) {
                    $byteIndex = [int]([math]::Floor($x / 8))
                    $bitMask = 1 -shl (7 - ($x % 8))
                    $row[$byteIndex] = $row[$byteIndex] -bor $bitMask
                }
            }
            $bw.Write($row)
        }

        $bw.Flush()
        return ,$ms.ToArray()
    }
    finally {
        $bw.Dispose()
        $ms.Dispose()
    }
}

function Write-MultiResIco([string]$outputPath, [scriptblock]$renderer, [int[]]$sizes) {
    $blobs = @()
    foreach ($sz in $sizes) {
        $bmp = & $renderer $sz
        try {
            if ($sz -ge 256) {
                # 256x256 uses PNG compression per Microsoft Vista+ ICO spec
                $ms = New-Object System.IO.MemoryStream
                try {
                    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
                    $blobs += ,($sz, $ms.ToArray())
                }
                finally {
                    $ms.Dispose()
                }
            }
            else {
                # Standard sizes (<256) use 32-bit BGRA DIB for universal Win32/WinForms compatibility
                $dib = Convert-BitmapToIcoDib $bmp
                $blobs += ,($sz, $dib)
            }
        }
        finally {
            $bmp.Dispose()
        }
    }

    $fs = [System.IO.File]::Create($outputPath)
    $bw = New-Object System.IO.BinaryWriter($fs)
    try {
        $bw.Write([uint16]0)
        $bw.Write([uint16]1)
        $bw.Write([uint16]$blobs.Count)

        $offset = 6 + (16 * $blobs.Count)
        foreach ($entry in $blobs) {
            $sz = [int]$entry[0]
            $bytes = [byte[]]$entry[1]
            $dim = if ($sz -ge 256) { [byte]0 } else { [byte]$sz }
            $bw.Write($dim)
            $bw.Write($dim)
            $bw.Write([byte]0)
            $bw.Write([byte]0)
            $bw.Write([uint16]1)
            $bw.Write([uint16]32)
            $bw.Write([uint32]$bytes.Length)
            $bw.Write([uint32]$offset)
            $offset += $bytes.Length
        }

        foreach ($entry in $blobs) {
            $bw.Write([byte[]]$entry[1])
        }
    }
    finally {
        $bw.Dispose()
        $fs.Dispose()
    }
    Write-Host "Generated ICO: $outputPath ($($sizes -join ', ') px)"
}

$icoSizes = @(16, 24, 32, 48, 64, 128, 256)
Write-MultiResIco (Join-Path $AppAssetsDir "cmpl.ico") ${function:Render-CmplAppBitmap} $icoSizes
Write-MultiResIco (Join-Path $AppAssetsDir "cmpl-file.ico") ${function:Render-CmplFileBitmap} $icoSizes

# High-DPI 256x256 PNG for VS Code Marketplace / Open VSX
$vscodeIconPath = Join-Path $RepoRoot "editors\vscode-cmpl\icon.png"
$app256 = Render-CmplAppBitmap 256
$app256.Save($vscodeIconPath, [System.Drawing.Imaging.ImageFormat]::Png)
$app256.Dispose()
Write-Host "Generated PNG: $vscodeIconPath (256x256)"
