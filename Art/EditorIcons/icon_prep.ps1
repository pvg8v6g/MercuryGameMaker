param([string]$Root, [string]$List, [string]$Out)
Add-Type -AssemblyName PresentationCore, PresentationFramework, WindowsBase
[Threading.Thread]::CurrentThread.CurrentCulture = [Globalization.CultureInfo]::InvariantCulture

$em = 2048.0; $pad = 128.0; $box = $em - 2 * $pad

function Load($name) {
  $svg = Get-Content -Raw (Join-Path $Root ($name + '.svg'))
  $d = [regex]::Match($svg, '<path[^>]*\sd="([^"]+)"').Groups[1].Value
  $g = [Windows.Media.PathGeometry]::CreateFromGeometry([Windows.Media.Geometry]::Parse($d))
  $g.FillRule = [Windows.Media.FillRule]::Nonzero
  return $g
}

# scales a geometry so its bounds fit a square of $size at ($x, $y), centred
function Fit($geo, $x, $y, $size) {
  $b = $geo.Bounds
  $side = [math]::Max($b.Width, $b.Height)
  $s = $size / $side
  $tg = New-Object Windows.Media.TransformGroup
  $tg.Children.Add((New-Object Windows.Media.TranslateTransform (-$b.X - ($side - $b.Width) / 2), (-$b.Y - ($side - $b.Height) / 2)))
  $tg.Children.Add((New-Object Windows.Media.ScaleTransform $s, $s))
  $tg.Children.Add((New-Object Windows.Media.TranslateTransform $x, $y))
  $g = $geo.Clone(); $g.Transform = $tg
  # bakes the transform into the points (CreateFromGeometry keeps it as a separate Transform)
  $p = $g.GetOutlinedPathGeometry()
  $p.FillRule = [Windows.Media.FillRule]::Nonzero
  return $p
}

$result = New-Object Collections.Generic.List[string]
foreach ($line in (Get-Content $List | Where-Object { $_.Trim() -ne '' })) {
  $key, $src = $line.Split('|')
  if ($src.Contains('+')) {
    # back shape up-left, front shape down-right, with a see-through ring cut around the front one
    $backName, $frontName = $src.Split('+')
    $backSize = $box * 0.74; $frontSize = $box * 0.70
    $back = Fit (Load $backName) $pad $pad $backSize
    $front = Fit (Load $frontName) ($pad + $box - $frontSize) ($pad + $box - $frontSize) $frontSize
    $ring = 110.0
    $pen = New-Object Windows.Media.Pen ([Windows.Media.Brushes]::Black), ($ring * 2)
    $pen.LineJoin = [Windows.Media.PenLineJoin]::Round
    $halo = [Windows.Media.Geometry]::Combine($front, $front.GetWidenedPathGeometry($pen), [Windows.Media.GeometryCombineMode]::Union, $null)
    $cut = [Windows.Media.Geometry]::Combine($back, $halo, [Windows.Media.GeometryCombineMode]::Exclude, $null)
    $geo = [Windows.Media.Geometry]::Combine($cut, $front, [Windows.Media.GeometryCombineMode]::Union, $null)
    $geo.FillRule = [Windows.Media.FillRule]::Nonzero
  } else {
    $geo = Fit (Load $src) $pad $pad $box
  }
  $d = $geo.ToString([Globalization.CultureInfo]::InvariantCulture) -replace '^F[01]\s*', ''
  $result.Add("$key|$d")
}
[IO.File]::WriteAllLines($Out, $result)
"wrote $($result.Count)"
