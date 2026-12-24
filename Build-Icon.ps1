# PuckLabs.svg uses a 128-unit viewBox and solid, filled paths.
[CmdletBinding()]
param([Parameter(Mandatory)][string] $OutDir)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName WindowsBase,PresentationCore,PresentationFramework
[xml]$source=Get-Content -LiteralPath (Join-Path $PSScriptRoot 'PuckLabs.svg') -Raw
$paths=foreach($p in $source.svg.path){
 [pscustomobject]@{ Brush=[Windows.Media.BrushConverter]::new().ConvertFromString($p.fill); Shape=[Windows.Media.Geometry]::Parse($p.d) }
}
function ConvertTo-PuckLabsPng([int]$Size){
 $visual=[Windows.Media.DrawingVisual]::new()
 $canvas=$visual.RenderOpen()
 $canvas.PushTransform([Windows.Media.ScaleTransform]::new($Size/128.0,$Size/128.0))
 foreach($path in $paths){ $canvas.DrawGeometry($path.Brush,$null,$path.Shape) }
 $canvas.Pop()
 $canvas.Close()
 $bitmap=[Windows.Media.Imaging.RenderTargetBitmap]::new($Size,$Size,96,96,[Windows.Media.PixelFormats]::Pbgra32)
 $bitmap.Render($visual)
 $png=[Windows.Media.Imaging.PngBitmapEncoder]::new()
 $png.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
 $buffer=[IO.MemoryStream]::new()
 try { $png.Save($buffer); return ,$buffer.ToArray() } finally { $buffer.Dispose() }
}
$icons=foreach($size in 16,20,24,32,40,48,64,96,128,256){
 [pscustomobject]@{Size=$size;Bytes=(ConvertTo-PuckLabsPng $size)}
}
$stream=[IO.File]::Create((Join-Path $OutDir 'PuckLabs.ico'))
$writer=[IO.BinaryWriter]::new($stream)
try{
 $writer.Write([uint16]0);$writer.Write([uint16]1);$writer.Write([uint16]$icons.Count)
 $offset=6+16*$icons.Count
 foreach($icon in $icons){
  $n=[byte]($icon.Size % 256)
  $writer.Write($n);$writer.Write($n);$writer.Write([uint16]0)
  $writer.Write([uint16]1);$writer.Write([uint16]32)
  $writer.Write([uint32]$icon.Bytes.Length);$writer.Write([uint32]$offset)
  $offset+=$icon.Bytes.Length
 }
 foreach($icon in $icons){$writer.Write([byte[]]$icon.Bytes)}
}finally{$writer.Dispose()}
[IO.File]::WriteAllBytes((Join-Path $OutDir 'PuckLabs.png'),(ConvertTo-PuckLabsPng 512))
