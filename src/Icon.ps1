Add-Type -AssemblyName PresentationCore,WindowsBase
$images = foreach ($size in 16,24,32,48,64,128,256) {
    $v = [Windows.Media.DrawingVisual]::new()
    $d = $v.RenderOpen()
    $d.PushTransform([Windows.Media.ScaleTransform]::new($size/100,$size/100))
    $d.DrawRoundedRectangle([Windows.Media.SolidColorBrush]::new([Windows.Media.Color]::FromRgb(0,107,80)), $null, [Windows.Rect]::new(2,2,96,96),32,32)
    $d.DrawGeometry([Windows.Media.SolidColorBrush]::new([Windows.Media.Color]::FromRgb(189,255,227)), $null, [Windows.Media.Geometry]::Parse('M17 44 L50 15 L83 44 L74 54 L50 33 L26 54 Z M17 71 L50 42 L83 71 L74 81 L50 60 L26 81 Z'))
    $d.Pop()
    $d.Close()
    $bitmap = [Windows.Media.Imaging.RenderTargetBitmap]::new($size,$size,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($v)
    $png = [Windows.Media.Imaging.PngBitmapEncoder]::new()
    $png.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
    $stream = [IO.MemoryStream]::new()
    $png.Save($stream)
    [pscustomobject]@{Size=$size;Data=$stream.ToArray()}
}
$w = [IO.BinaryWriter]::new([IO.File]::Create("$PSScriptRoot\Wisor.ico"))
try {
    $w.Write([int16]0); $w.Write([int16]1); $w.Write([int16]$images.Count)
    $pos = 6 + 16*$images.Count
    foreach ($im in $images) {
        $w.Write([byte]($im.Size % 256)); $w.Write([byte]($im.Size % 256)); $w.Write([int16]0)
        $w.Write([int16]1); $w.Write([int16]32); $w.Write([int]$im.Data.Length); $w.Write([int]$pos)
        $pos += $im.Data.Length
    }
    foreach ($im in $images) { $w.Write($im.Data) }
} finally { $w.Dispose() }

# Windows Installer's standard dialog and header sizes. Leave the text area white.
foreach ($h in 312,58) {
    $big = $h -eq 312
    $width = 493
    $view = [Windows.Media.DrawingVisual]::new()
    $draw = $view.RenderOpen()
    $draw.DrawRectangle([Windows.Media.Brushes]::White,$null,[Windows.Rect]::new(0,0,$width,$h))
    $mint = [Windows.Media.BrushConverter]::new().ConvertFromString('#BDF4DF')
    $leaf = [Windows.Media.BrushConverter]::new().ConvertFromString('#72CDB1')
    if ($big) {
        $draw.DrawRectangle($mint,$null,[Windows.Rect]::new(0,0,157,$h))
        $draw.DrawGeometry($leaf,$null,[Windows.Media.Geometry]::Parse('M0 242 Q58 173 157 270 V312 H0 Z'))
        $draw.DrawGeometry([Windows.Media.BrushConverter]::new().ConvertFromString('#006B50'),$null,[Windows.Media.Geometry]::Parse('M0 301 Q107 296 157 231 V312 H0 Z'))
        $draw.DrawImage($bitmap,[Windows.Rect]::new(37,103,83,83))
    } else {
        $draw.DrawImage($bitmap,[Windows.Rect]::new(443,9,39,39))
    }
    $draw.Close()
    $canvas = [Windows.Media.Imaging.RenderTargetBitmap]::new($width,$h,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $canvas.Render($view)
    $bmp = [Windows.Media.Imaging.BmpBitmapEncoder]::new()
    $bmp.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create([Windows.Media.Imaging.FormatConvertedBitmap]::new($canvas,[Windows.Media.PixelFormats]::Bgr24,$null,0)))
    $out = [IO.File]::Create("$PSScriptRoot\..\build\setup-$h.bmp")
    try { $bmp.Save($out) } finally { $out.Dispose() }
}


