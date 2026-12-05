<#
Generates the application icon assets from a single vector-like drawing.
Run from the repository root: powershell -ExecutionPolicy Bypass -File assets/generate-icon.ps1
#>
param(
    [string]$OutputDirectory = (Join-Path $PSScriptRoot '..\src\EyeProtection\Assets')
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$OutputDirectory = [System.IO.Path]::GetFullPath($OutputDirectory)
New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null

$size = 256
$bitmap = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$graphics = [System.Drawing.Graphics]::FromImage($bitmap)
$graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
$graphics.Clear([System.Drawing.Color]::Transparent)

function New-RoundedRectanglePath([float]$x, [float]$y, [float]$width, [float]$height, [float]$radius) {
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $diameter = $radius * 2
    $path.AddArc($x, $y, $diameter, $diameter, 180, 90)
    $path.AddArc($x + $width - $diameter, $y, $diameter, $diameter, 270, 90)
    $path.AddArc($x + $width - $diameter, $y + $height - $diameter, $diameter, $diameter, 0, 90)
    $path.AddArc($x, $y + $height - $diameter, $diameter, $diameter, 90, 90)
    $path.CloseFigure()
    return $path
}

$backgroundPath = New-RoundedRectanglePath 0 0 256 256 56
$backgroundBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 11, 15, 20))
$graphics.FillPath($backgroundBrush, $backgroundPath)

$eyePath = New-Object System.Drawing.Drawing2D.GraphicsPath
$eyePath.AddBezier(24, 128, 60, 90, 96, 66, 128, 66)
$eyePath.AddBezier(128, 66, 160, 66, 196, 90, 232, 128)
$eyePath.AddBezier(232, 128, 196, 166, 160, 190, 128, 190)
$eyePath.AddBezier(128, 190, 96, 190, 60, 166, 24, 128)
$eyePath.CloseFigure()

$eyePen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 79, 209, 197), 11)
$eyePen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round
$eyePen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
$eyePen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
$graphics.DrawPath($eyePen, $eyePath)

$irisBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 79, 209, 197))
$graphics.FillEllipse($irisBrush, 96, 96, 64, 64)

$pupilBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 11, 15, 20))
$graphics.FillEllipse($pupilBrush, 113, 113, 30, 30)

$highlightBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(235, 230, 255, 251))
$graphics.FillEllipse($highlightBrush, 132, 108, 13, 13)

$pngPath = Join-Path $OutputDirectory 'icon.png'
$bitmap.Save($pngPath, [System.Drawing.Imaging.ImageFormat]::Png)

# Build a multi-size ICO. PNG-compressed entries are supported by Windows Vista+.
$sizes = @(16, 24, 32, 48, 64, 128, 256)
$pngs = @()
foreach ($s in $sizes) {
    $scaled = New-Object System.Drawing.Bitmap($s, $s, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $scaledGraphics = [System.Drawing.Graphics]::FromImage($scaled)
    $scaledGraphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $scaledGraphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $scaledGraphics.DrawImage($bitmap, 0, 0, $s, $s)
    $scaledGraphics.Dispose()

    $stream = New-Object System.IO.MemoryStream
    $scaled.Save($stream, [System.Drawing.Imaging.ImageFormat]::Png)
    $pngs += ,@($s, $stream.ToArray())
    $stream.Dispose()
    $scaled.Dispose()
}

$icoPath = Join-Path $OutputDirectory 'eye_protection.ico'
$fileStream = [System.IO.File]::Create($icoPath)
$writer = New-Object System.IO.BinaryWriter($fileStream)

$writer.Write([uint16]0)
$writer.Write([uint16]1)
$writer.Write([uint16]$pngs.Count)

$offset = 6 + (16 * $pngs.Count)
foreach ($entry in $pngs) {
    $s = [int]$entry[0]
    $data = [byte[]]$entry[1]
    $dimension = if ($s -ge 256) { 0 } else { $s }

    $writer.Write([byte]$dimension)
    $writer.Write([byte]$dimension)
    $writer.Write([byte]0)
    $writer.Write([byte]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]32)
    $writer.Write([uint32]$data.Length)
    $writer.Write([uint32]$offset)
    $offset += $data.Length
}

foreach ($entry in $pngs) {
    $writer.Write([byte[]]$entry[1])
}

$writer.Flush()
$writer.Dispose()
$fileStream.Dispose()

$graphics.Dispose()
$bitmap.Dispose()
$backgroundBrush.Dispose()
$backgroundPath.Dispose()
$eyePath.Dispose()
$eyePen.Dispose()
$irisBrush.Dispose()
$pupilBrush.Dispose()
$highlightBrush.Dispose()

Write-Host "Generated $pngPath and $icoPath"
