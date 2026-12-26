Add-Type -AssemblyName System.Drawing
$bitmap = [Drawing.Bitmap]::new(64,64)
$graphics = [Drawing.Graphics]::FromImage($bitmap)
$graphics.SmoothingMode = 'AntiAlias'
$fill = [Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(0,112,103))
$graphics.FillEllipse($fill,0,0,64,64)
$pen = [Drawing.Pen]::new([Drawing.Color]::White,5)
$graphics.DrawLine($pen,18,19,46,19)
$graphics.DrawLine($pen,32,18,32,48)
$graphics.DrawLine($pen,13,36,13,46)
$graphics.DrawLine($pen,11,46,22,46)
$graphics.DrawLine($pen,51,36,51,46)
$graphics.DrawLine($pen,53,46,42,46)
$stream = [IO.MemoryStream]::new()
$bitmap.Save($stream,[Drawing.Imaging.ImageFormat]::Png)
$file = [IO.BinaryWriter]::new([IO.File]::Create("$PSScriptRoot\bin\SnapTrans.ico"))
try {
    $file.Write([byte[]](0,0,1,0,1,0,64,64,0,0,1,0,32,0))
    $file.Write([int]$stream.Length)
    $file.Write([int]22)
    $file.Write($stream.ToArray())
} finally {
    $file.Dispose()
    $stream.Dispose()
    $graphics.Dispose()
    $bitmap.Dispose()
    $pen.Dispose()
    $fill.Dispose()
}
