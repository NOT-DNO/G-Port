# Draws gport.ico from the logo's shapes in src\Welcome\Emblem.cs: a dark rounded tile with the silver orbit, in every size Windows uses.
param([string]$Out = (Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) 'gport.ico'))
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationCore, WindowsBase
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$source = [IO.File]::ReadAllText("$here\src\Welcome\Emblem.cs")
$orbit = [Windows.Media.Geometry]::Parse([regex]::Match($source, 'string Orbit = "([^"]+)"').Groups[1].Value)

function New-Grey([int]$v) { [Windows.Media.Color]::FromRgb($v, $v, [Math]::Min(255, $v + 2)) }
function Add-Stops($brush, $stops) { foreach ($s in $stops) { $brush.GradientStops.Add((New-Object Windows.Media.GradientStop $s[0], $s[1])) } }

$tile = New-Object Windows.Media.LinearGradientBrush
$tile.StartPoint = '0,0'; $tile.EndPoint = '0.4,1'
Add-Stops $tile @(@([Windows.Media.Color]::FromRgb(38, 43, 54), 0), @([Windows.Media.Color]::FromRgb(9, 11, 15), 1))
$metal = New-Object Windows.Media.LinearGradientBrush
$metal.MappingMode = 'Absolute'; $metal.StartPoint = '130,760'; $metal.EndPoint = '1130,170'
Add-Stops $metal @(@((New-Grey 200), 0), @((New-Grey 255), 0.13), @((New-Grey 226), 0.32), @((New-Grey 184), 0.5), @((New-Grey 246), 0.68), @((New-Grey 255), 0.86), @((New-Grey 186), 1))
$ball = New-Object Windows.Media.RadialGradientBrush
$ball.Center = '0.42,0.24'; $ball.GradientOrigin = '0.38,0.2'; $ball.RadiusX = 0.82; $ball.RadiusY = 0.82
Add-Stops $ball @(@((New-Grey 255), 0), @((New-Grey 226), 0.25), @((New-Grey 168), 0.6), @((New-Grey 112), 1))

$sizes = 256, 128, 64, 48, 32, 24, 16
$pictures = foreach ($n in $sizes) {
    $small = $n -le 48
    $v = New-Object Windows.Media.DrawingVisual
    $d = $v.RenderOpen()
    $edge = New-Object Windows.Media.Pen (New-Object Windows.Media.SolidColorBrush ([Windows.Media.Color]::FromArgb(70, 255, 255, 255))), ($n / 128)
    $m = $n * 0.02
    $d.DrawRoundedRectangle($tile, $(if ($small) { $null } else { $edge }), (New-Object Windows.Rect $m, $m, ($n - 2 * $m), ($n - 2 * $m)), ($n * 0.21), ($n * 0.21))
    # Small icons get a bigger mark, a thicker ring and a bigger ball, or the thin parts would vanish.
    $k = $n * $(if ($small) { 0.9 } else { 0.8 }) / 1012
    $d.PushTransform((New-Object Windows.Media.MatrixTransform $k, 0, 0, $k, ($n / 2 - 605 * $k), ($n / 2 - 408.5 * $k)))
    $line = $null
    if ($small) { $line = New-Object Windows.Media.Pen $metal, $(if ($n -le 24) { 40 } else { 22 }); $line.LineJoin = 'Round' }
    $d.DrawGeometry($metal, $line, $orbit)
    $r = if ($n -le 24) { 118 } elseif ($small) { 102 } else { 87 }
    $d.DrawEllipse($ball, $null, (New-Object Windows.Point 620, 384), $r, $r)
    $d.Pop()
    $d.Close()
    $b = New-Object Windows.Media.Imaging.RenderTargetBitmap $n, $n, 96, 96, ([Windows.Media.PixelFormats]::Pbgra32)
    $b.Render($v)
    $e = New-Object Windows.Media.Imaging.PngBitmapEncoder
    $e.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($b))
    $s = New-Object IO.MemoryStream
    $e.Save($s)
    , $s.ToArray()
}

$w = New-Object IO.BinaryWriter ([IO.File]::Create($Out))
$w.Write([byte[]](0, 0, 1, 0, $sizes.Count, 0))
$at = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $n = $sizes[$i] % 256 # 256 is written as 0
    $w.Write([byte[]]($n, $n, 0, 0, 1, 0, 32, 0)); $w.Write([int]$pictures[$i].Length); $w.Write([int]$at)
    $at += $pictures[$i].Length
}
foreach ($p in $pictures) { $w.Write([byte[]]$p) }
$w.Close()
