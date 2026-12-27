param([Parameter(Mandatory)][string]$OutputPath)
Add-Type -AssemblyName System.Drawing

function New-SnapPinFrame([int]$Size) {
    $bitmap = [Drawing.Bitmap]::new($Size,$Size)
    $graphics = [Drawing.Graphics]::FromImage($bitmap)
    $tile = [Drawing.Drawing2D.GraphicsPath]::new()
    $pin = [Drawing.Drawing2D.GraphicsPath]::new()
    $fill = [Drawing.Drawing2D.LinearGradientBrush]::new(
        [Drawing.Point]::new(14,0),[Drawing.Point]::new(107,128),
        [Drawing.Color]::FromArgb(0,150,130),[Drawing.Color]::FromArgb(0,87,82))
    $corner = [Drawing.Pen]::new([Drawing.Color]::FromArgb(158,255,225),8)
    $stream = [IO.MemoryStream]::new()
    try {
        $graphics.SmoothingMode = 'AntiAlias'
        $graphics.ScaleTransform($Size/128.0,$Size/128.0)
        $tile.AddArc(2,2,56,56,180,90)
        $tile.AddArc(70,2,56,56,270,90)
        $tile.AddArc(70,70,56,56,0,90)
        $tile.AddArc(2,70,56,56,90,90)
        $tile.CloseFigure()
        $graphics.FillPath($fill,$tile)

        # A crop frame around a diagonal pushpin, legible at tray size.
        $corner.LineJoin = 'Round'
        $corner.StartCap = 'Round'
        $corner.EndCap = 'Round'
        $graphics.TranslateTransform(64,64)
        for ($i=0; $i -lt 4; $i++) {
            $graphics.DrawLines($corner,[Drawing.Point[]]@(
                [Drawing.Point]::new(-42,-24),
                [Drawing.Point]::new(-42,-42),
                [Drawing.Point]::new(-24,-42)))
            $graphics.RotateTransform(90)
        }
        $graphics.RotateTransform(38)
        $pin.AddArc(-21,-36,10,10,90,180)
        $pin.AddArc(11,-36,10,10,270,180)
        $pin.AddLine(13,-26,16,-5)
        $pin.AddBezier(16,-5,24,-1,26,5,26,11)
        $pin.AddLine(26,11,5,11)
        $pin.AddLine(5,11,2,38)
        $pin.AddLine(2,38,0,43)
        $pin.AddLine(0,43,-3,37)
        $pin.AddLine(-3,37,-5,11)
        $pin.AddLine(-5,11,-26,11)
        $pin.AddBezier(-26,11,-26,5,-24,-1,-16,-5)
        $pin.AddLine(-16,-5,-13,-26)
        $pin.CloseFigure()
        $graphics.FillPath([Drawing.Brushes]::White,$pin)
        $bitmap.Save($stream,[Drawing.Imaging.ImageFormat]::Png)
        return ,$stream.ToArray()
    } finally {
        $stream.Dispose()
        $corner.Dispose()
        $fill.Dispose()
        $pin.Dispose()
        $tile.Dispose()
        $graphics.Dispose()
        $bitmap.Dispose()
    }
}

$sizes = @(16,20,24,32,40,48,64,128,256)
$frames = @{}
foreach ($size in $sizes) { $frames[$size] = New-SnapPinFrame $size }
$file = [IO.BinaryWriter]::new([IO.File]::Create($OutputPath))
try {
    $file.Write([byte[]](0,0,1,0,$sizes.Count,0))
    $offset = 6 + 16 * $sizes.Count
    foreach ($size in $sizes) {
        $side = $size % 256
        $file.Write([byte[]]($side,$side,0,0,1,0,32,0))
        $file.Write([int]$frames[$size].Length)
        $file.Write([int]$offset)
        $offset += $frames[$size].Length
    }
    foreach ($size in $sizes) { $file.Write([byte[]]$frames[$size]) }
} finally { $file.Dispose() }
