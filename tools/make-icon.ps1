<#
.SYNOPSIS
  Renders the Ferrydpi app icon (docs/DESIGN.md "İkonlar") into a multi-size .ico.
  Accent rounded square with the Lucide "ship" outline in white. Run with Windows PowerShell (WPF is needed).
#>
param([string]$Out = (Join-Path $PSScriptRoot '..\src\Ferrydpi.App\Assets\ferrydpi.ico'))

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationCore, WindowsBase

$ship = 'M12 2v2 M12 9.189V13 M19 12V6a2 2 0 0 0-2-2H7a2 2 0 0 0-2 2v6 M19.38 19A11.6 11.6 0 0 0 21 13l-8.188-3.639a2 2 0 0 0-1.624 0L3 13.001a11.6 11.6 0 0 0 2.81 7.76 M2 20c.6.5 1.2 1 2.5 1 2.5 0 2.5-2 5-2 1.3 0 1.9.5 2.5 1s1.2 1 2.5 1c2.5 0 2.5-2 5-2 1.3 0 1.9.5 2.5 1'
$accent = [Windows.Media.Color]::FromRgb(0xFF, 0x6A, 0x3D)
$sizes = 16, 20, 24, 32, 40, 48, 64, 256

function Render([int]$size) {
    $visual = New-Object Windows.Media.DrawingVisual
    $dc = $visual.RenderOpen()
    $r = $size * 0.22
    $dc.DrawRoundedRectangle((New-Object Windows.Media.SolidColorBrush $accent), $null, (New-Object Windows.Rect 0, 0, $size, $size), $r, $r)

    $geometry = [Windows.Media.Geometry]::Parse($ship)
    $scale = $size * 0.62 / 24.0
    $offset = ($size - 24.0 * $scale) / 2
    $group = New-Object Windows.Media.TransformGroup
    $group.Children.Add((New-Object Windows.Media.ScaleTransform $scale, $scale))
    $group.Children.Add((New-Object Windows.Media.TranslateTransform $offset, $offset))
    $dc.PushTransform($group)
    $stroke = if ($size -le 24) { 2.4 } else { 2.0 }
    $pen = New-Object Windows.Media.Pen ([Windows.Media.Brushes]::White), $stroke
    $pen.StartLineCap = 'Round'; $pen.EndLineCap = 'Round'; $pen.LineJoin = 'Round'
    $dc.DrawGeometry($null, $pen, $geometry)
    $dc.Pop()
    $dc.Close()

    $bitmap = New-Object Windows.Media.Imaging.RenderTargetBitmap $size, $size, 96, 96, ([Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($visual)
    $encoder = New-Object Windows.Media.Imaging.PngBitmapEncoder
    $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
    $ms = New-Object IO.MemoryStream
    $encoder.Save($ms)
    return , $ms.ToArray()
}

# ICO container with PNG-compressed entries (supported since Windows Vista).
$images = foreach ($s in $sizes) { , (Render $s) }
$ms = New-Object IO.MemoryStream
$w = New-Object IO.BinaryWriter $ms
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]; $len = $images[$i].Length
    $w.Write([byte]($s % 256)); $w.Write([byte]($s % 256)); $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([uint16]1); $w.Write([uint16]32); $w.Write([uint32]$len); $w.Write([uint32]$offset)
    $offset += $len
}
foreach ($img in $images) { $w.Write($img) }
$w.Flush()
New-Item -ItemType Directory -Force (Split-Path $Out) | Out-Null
[IO.File]::WriteAllBytes((Resolve-Path -LiteralPath (Split-Path $Out)).Path + '\' + (Split-Path $Out -Leaf), $ms.ToArray())
# A 256 px preview for review.
[IO.File]::WriteAllBytes([IO.Path]::ChangeExtension((Resolve-Path -LiteralPath (Split-Path $Out)).Path + '\' + (Split-Path $Out -Leaf), '.png'), $images[-1])
Write-Host "Icon: $Out ($($sizes -join ', ') px)"
