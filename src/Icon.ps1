Add-Type -AssemblyName PresentationCore,WindowsBase
# Build the Ripple Windows icon: Material You shapes distorted by a directional ripple wave.
function New-RippledGeometry($cx, $cy, $radius, $lobes, $lobeAmp, $lobePhase, $waveAmp, $waveFreq, $wavePhase) {
    $pts = [Windows.Media.PointCollection]::new()
    $count = 180
    $waveAngle = -0.58
    for ($i = 0; $i -lt $count; $i++) {
        $a = $i * [Math]::PI * 2.0 / $count
        $baseR = $radius * (1.0 + $lobeAmp * [Math]::Cos($lobes * $a + $lobePhase))
        $proj = [Math]::Cos($a - $waveAngle)
        $perp = [Math]::Sin($a - $waveAngle)
        $ripple = $waveAmp * [Math]::Sin($proj * $waveFreq + $wavePhase) * (0.55 + 0.45 * [Math]::Abs($perp))
        $refract = $waveAmp * 0.32 * [Math]::Sin(2.0 * $a + 0.9)
        $r = [Math]::Max(2.0, $baseR + $ripple + $refract)
        $pts.Add([Windows.Point]::new($cx + $r * [Math]::Cos($a), $cy + $r * [Math]::Sin($a)))
    }
    $g = [Windows.Media.StreamGeometry]::new()
    $c = $g.Open()
    $c.BeginFigure($pts[0], $true, $true)
    $c.PolyLineTo($pts, $true, $true)
    $c.Close()
    $g.Freeze()
    return $g
}
function New-StrokePen($r, $g, $b, $alpha, $width) {
    $brush = [Windows.Media.SolidColorBrush]::new([Windows.Media.Color]::FromArgb($alpha, $r, $g, $b))
    $brush.Freeze()
    $pen = [Windows.Media.Pen]::new($brush, $width)
    $pen.LineJoin = [Windows.Media.PenLineJoin]::Round
    $pen.Freeze()
    return $pen
}
$bgBrush = [Windows.Media.SolidColorBrush]::new([Windows.Media.Color]::FromRgb(255,232,241))
$bgBrush.Freeze()
$coreBrush = [Windows.Media.SolidColorBrush]::new([Windows.Media.Color]::FromRgb(158,51,92))
$coreBrush.Freeze()

$outerLarge = New-RippledGeometry 50 50 38.0 6 0.065 0.2 3.4 4.4 0.45
$midLarge   = New-RippledGeometry 50 50 25.0 4 0.105 ([Math]::PI/4.0) 2.9 3.8 -0.55
$coreLarge  = New-RippledGeometry 50 50 12.2 3 0.085 -0.5 1.5 3.0 0.8

$outerSmall = New-RippledGeometry 50 50 39.0 6 0.065 0.2 3.0 4.4 0.45
$midSmall   = New-RippledGeometry 50 50 25.5 4 0.105 ([Math]::PI/4.0) 2.5 3.8 -0.55
$coreSmall  = New-RippledGeometry 50 50 13.5 3 0.085 -0.5 1.2 3.0 0.8

$penOuterL = New-StrokePen 158 51 92 84 3.2
$penMidL   = New-StrokePen 158 51 92 164 4.6
$penOuterS = New-StrokePen 158 51 92 98 5.2
$penMidS   = New-StrokePen 158 51 92 184 6.4

$images = foreach ($size in 16,24,32,48,64,128,256) {
    $isSmall = $size -le 32
    $v = [Windows.Media.DrawingVisual]::new()
    $d = $v.RenderOpen()
    $d.PushTransform([Windows.Media.ScaleTransform]::new($size/100,$size/100))
    $d.DrawEllipse($bgBrush, $null, [Windows.Point]::new(50,50), 47, 47)
    if ($isSmall) {
        $d.DrawGeometry($null, $penOuterS, $outerSmall)
        $d.DrawGeometry($null, $penMidS, $midSmall)
        $d.DrawGeometry($coreBrush, $null, $coreSmall)
    } else {
        $d.DrawGeometry($null, $penOuterL, $outerLarge)
        $d.DrawGeometry($null, $penMidL, $midLarge)
        $d.DrawGeometry($coreBrush, $null, $coreLarge)
    }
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
$w = [IO.BinaryWriter]::new([IO.File]::Create("$PSScriptRoot\RippleWindows.ico"))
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
    $colors = [Windows.Media.BrushConverter]::new()
    $blush = $colors.ConvertFromString('#FFD8E6')
    $pink = $colors.ConvertFromString('#9E335C')
    $ink = $colors.ConvertFromString('#3B001B')
    if ($big) {
        # The right side is reserved for the native installer text.
        $draw.DrawRoundedRectangle($blush,$null,[Windows.Rect]::new(7,7,150,298),22,22)
        $draw.PushClip([Windows.Media.RectangleGeometry]::new([Windows.Rect]::new(7,7,150,298),22,22))
        $draw.DrawGeometry($colors.ConvertFromString('#F8BED4'),$null,[Windows.Media.Geometry]::Parse('M-4 244 Q38 208 101 235 T167 210 V316 H-4 Z'))
        $draw.DrawGeometry($colors.ConvertFromString('#E893B4'),$null,[Windows.Media.Geometry]::Parse('M-4 248 Q66 286 168 225 V316 H-4 Z'))
        $draw.DrawGeometry($pink,$null,[Windows.Media.Geometry]::Parse('M-4 296 Q68 229 168 271 V316 H-4 Z'))
        $draw.Pop()
        $draw.DrawImage($bitmap,[Windows.Rect]::new(42,60,80,80))
        $font=[Windows.Media.Typeface]::new('Segoe UI Semibold')
        foreach($row in @(@('Ripple Windows',15,149),@('by Arpan',11,173))) {
            $text=[Windows.Media.FormattedText]::new($row[0],[Globalization.CultureInfo]::InvariantCulture,[Windows.FlowDirection]::LeftToRight,$font,$row[1],$ink)
            $draw.DrawText($text,[Windows.Point]::new(82-$text.Width/2,$row[2]))
        }
    } else {
        $draw.DrawRoundedRectangle($blush,$null,[Windows.Rect]::new(427,7,58,44),22,22)
        $draw.DrawImage($bitmap,[Windows.Rect]::new(437,10,38,38))
    }
    $draw.Close()
    $canvas = [Windows.Media.Imaging.RenderTargetBitmap]::new($width,$h,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $canvas.Render($view)
    $bmp = [Windows.Media.Imaging.BmpBitmapEncoder]::new()
    $bmp.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create([Windows.Media.Imaging.FormatConvertedBitmap]::new($canvas,[Windows.Media.PixelFormats]::Bgr24,$null,0)))
    $out = [IO.File]::Create("$PSScriptRoot\..\build\setup-$h.bmp")
    try { $bmp.Save($out) } finally { $out.Dispose() }
}
