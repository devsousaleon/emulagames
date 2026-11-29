param([Parameter(Mandatory=$true)][string]$OutputPath)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

function Color([string]$hex) {
    [Drawing.ColorTranslator]::FromHtml($hex)
}

function FillRoundRectangle($graphics, $brush, [float]$x, [float]$y, [float]$width, [float]$height, [float]$radius) {
    $path = [Drawing.Drawing2D.GraphicsPath]::new()
    try {
        $diameter = 2 * $radius
        $path.AddArc($x, $y, $diameter, $diameter, 180, 90)
        $path.AddArc(($x + $width - $diameter), $y, $diameter, $diameter, 270, 90)
        $path.AddArc(($x + $width - $diameter), ($y + $height - $diameter), $diameter, $diameter, 0, 90)
        $path.AddArc($x, ($y + $height - $diameter), $diameter, $diameter, 90, 90)
        $path.CloseFigure()
        $graphics.FillPath($brush, $path)
    } finally { $path.Dispose() }
}

function New-Controller([int]$size) {
    $bitmap = [Drawing.Bitmap]::new($size, $size)
    $graphics = [Drawing.Graphics]::FromImage($bitmap)
    $plate = [Drawing.Drawing2D.LinearGradientBrush]::new([Drawing.Rectangle]::new(0,0,128,128), (Color '#D0BBFF'), (Color '#8860EF'), [float]63)
    $body = [Drawing.SolidBrush]::new((Color '#211736'))
    $cross = [Drawing.SolidBrush]::new((Color '#E4D5FF'))
    $button = [Drawing.SolidBrush]::new((Color '#A989FA'))
    $controller = [Drawing.Drawing2D.GraphicsPath]::new()
    try {
        $graphics.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $graphics.ScaleTransform($size / 128.0, $size / 128.0)
        FillRoundRectangle $graphics $plate 3 3 122 122 29
        $controller.StartFigure()
        $controller.AddBezier(42,40, 28,40, 23,52, 19,73)
        $controller.AddBezier(19,73, 15,96, 27,106, 42,92)
        $controller.AddBezier(42,92, 48,86, 50,83, 64,83)
        $controller.AddBezier(64,83, 78,83, 81,86, 87,92)
        $controller.AddBezier(87,92, 102,106, 113,96, 109,73)
        $controller.AddBezier(109,73, 105,52, 100,40, 86,40)
        $controller.CloseFigure()
        $graphics.FillPath($body, $controller)
        FillRoundRectangle $graphics $cross 37 51 8 25 2
        FillRoundRectangle $graphics $cross 29 59 24 8 2
        $graphics.FillEllipse($button, 87, 49, 9, 9)
        $graphics.FillEllipse($cross, 77, 59, 9, 9)
        $graphics.FillEllipse($cross, 97, 59, 9, 9)
        $graphics.FillEllipse($button, 87, 69, 9, 9)
        return $bitmap
    } finally {
        $controller.Dispose()
        $button.Dispose()
        $cross.Dispose()
        $body.Dispose()
        $plate.Dispose()
        $graphics.Dispose()
    }
}

$frames = @(16, 24, 32, 48, 64, 128, 256) | ForEach-Object {
    $iconSize = $_
    $bitmap = New-Controller $iconSize
    $buffer = [IO.MemoryStream]::new()
    try {
        $bitmap.Save($buffer, [Drawing.Imaging.ImageFormat]::Png)
        if ($iconSize -eq 128) { [IO.File]::WriteAllBytes((Join-Path $OutputPath 'controller.png'), $buffer.ToArray()) }
        @{ Size=$iconSize; Bytes=$buffer.ToArray() }
    } finally {
        $buffer.Dispose()
        $bitmap.Dispose()
    }
}

$writer = [IO.BinaryWriter]::new([IO.File]::Create((Join-Path $OutputPath 'controller.ico')))
try {
    $writer.Write([UInt16]0)
    $writer.Write([UInt16]1)
    $writer.Write([UInt16]$frames.Count)
    $offset = 6 + 16 * $frames.Count
    foreach ($frame in $frames) {
        $writer.Write([byte]($frame.Size % 256))
        $writer.Write([byte]($frame.Size % 256))
        $writer.Write([UInt16]0)
        $writer.Write([UInt16]1)
        $writer.Write([UInt16]32)
        $writer.Write([Int32]$frame.Bytes.Length)
        $writer.Write([Int32]$offset)
        $offset += $frame.Bytes.Length
    }
    foreach ($frame in $frames) { $writer.Write([byte[]]$frame.Bytes) }
} finally { $writer.Dispose() }
