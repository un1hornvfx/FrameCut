Add-Type -AssemblyName PresentationCore, WindowsBase
$ms = New-Object System.IO.MemoryStream
$size = 256
$visual = New-Object System.Windows.Media.DrawingVisual
$dc = $visual.RenderOpen()
$mint = [System.Windows.Media.BrushConverter]::new().ConvertFromString('#69EEBA')
$dark = [System.Windows.Media.BrushConverter]::new().ConvertFromString('#0E2826')
$dc.DrawRoundedRectangle($mint,$null,[System.Windows.Rect]::new(0,0,$size,$size),60,60)
$dc.DrawGeometry($dark,$null,[System.Windows.Media.Geometry]::Parse('M76,55 Q76,42 89,49 L140,79 L95,197 L89,201 Q76,209 76,194 Z M159,90 L211,120 Q222,127 211,134 L121,185 Z'))
$dc.Close()
$rt = [System.Windows.Media.Imaging.RenderTargetBitmap]::new($size,$size,96,96,[System.Windows.Media.PixelFormats]::Pbgra32)
$rt.Render($visual)
$png = [System.Windows.Media.Imaging.PngBitmapEncoder]::new()
$png.Frames.Add([System.Windows.Media.Imaging.BitmapFrame]::Create($rt))
$png.Save($ms)
$bw = [System.IO.BinaryWriter]::new([System.IO.File]::Create((Join-Path $PSScriptRoot 'src\FrameCut.ico')))
$bw.Write([byte[]](0,0,1,0,1,0,0,0,0,0,1,0,32,0))
$bw.Write([int]$ms.Length)
$bw.Write([int]22)
$bw.Write($ms.ToArray())
$bw.Dispose()
