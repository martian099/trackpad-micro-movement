# Generates the app icons: icon.ico (enabled), icon-off.ico (disabled, gray) and icon.png (256 px, for the README).
# A touchpad with a fingertip and a short trail of shrinking dots: a tiny movement.
# Run: powershell -ExecutionPolicy Bypass -File icon\Make-Icon.ps1
Add-Type -AssemblyName System.Drawing
$out = $PSScriptRoot

function New-RoundRect([single]$x, [single]$y, [single]$w, [single]$h, [single]$r) {
  $p = New-Object System.Drawing.Drawing2D.GraphicsPath
  $d = 2 * $r
  $p.AddArc($x, $y, $d, $d, 180, 90); $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
  $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90); $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
  $p.CloseFigure(); $p
}

function New-IconBitmap([int]$s, [bool]$on) {
  $bmp = New-Object System.Drawing.Bitmap $s, $s, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
  $g = [System.Drawing.Graphics]::FromImage($bmp)
  $g.SmoothingMode = 'AntiAlias'; $g.PixelOffsetMode = 'HighQuality'; $g.Clear([System.Drawing.Color]::Transparent)
  if ($on) { $c1 = [System.Drawing.Color]::FromArgb(255, 59, 130, 246); $c2 = [System.Drawing.Color]::FromArgb(255, 29, 78, 216) }
  else     { $c1 = [System.Drawing.Color]::FromArgb(255, 148, 163, 184); $c2 = [System.Drawing.Color]::FromArgb(255, 100, 116, 139) }
  # background tile
  $bg = New-RoundRect 0 0 ($s - 0.5) ($s - 0.5) ($s * 0.22)
  $br = New-Object System.Drawing.Drawing2D.LinearGradientBrush (New-Object System.Drawing.PointF 0, 0), (New-Object System.Drawing.PointF 0, $s), $c1, $c2
  $g.FillPath($br, $bg)
  # touchpad surface
  $m = $s * 0.14; $pw = $s - 2 * $m; $ph = $s * 0.56; $py = ($s - $ph) / 2
  $pad = New-RoundRect $m $py $pw $ph ($s * 0.09)
  $g.FillPath((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(70, 255, 255, 255))), $pad)
  # fingertip + trail of shrinking dots (a tiny movement to the right)
  $cy = $s / 2; $fx = $s * 0.64; $fr = $s * 0.13
  $trail = @(@(0.44, 0.075, 150), @(0.30, 0.05, 100))
  if ($s -lt 24) { $trail = @(@(0.38, 0.07, 140)) }
  foreach ($t in $trail) {
    $r = [math]::Max($s * $t[1], 0.9)
    $g.FillEllipse((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb([int]$t[2], 255, 255, 255))), ($s * $t[0] - $r), ($cy - $r), (2 * $r), (2 * $r))
  }
  $g.FillEllipse([System.Drawing.Brushes]::White, ($fx - $fr), ($cy - $fr), (2 * $fr), (2 * $fr))
  $g.Dispose(); $bmp
}

# Writes an .ico: classic 32-bit DIB frames (best compatibility), PNG for 256 px.
function Write-Ico([string]$path, [bool]$on) {
  $sizes = 16, 20, 24, 32, 40, 48, 64, 256
  $frames = foreach ($s in $sizes) {
    $bmp = New-IconBitmap $s $on
    if ($s -eq 256) {
      $ms = New-Object IO.MemoryStream; $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png); , $ms.ToArray()
    } else {
      $ms = New-Object IO.MemoryStream; $w = New-Object IO.BinaryWriter $ms
      $w.Write([int]40); $w.Write([int]$s); $w.Write([int]($s * 2)); $w.Write([int16]1); $w.Write([int16]32)
      $w.Write([int]0); $w.Write([int]0); $w.Write([int]0); $w.Write([int]0); $w.Write([int]0); $w.Write([int]0)
      for ($y = $s - 1; $y -ge 0; $y--) { for ($x = 0; $x -lt $s; $x++) { $c = $bmp.GetPixel($x, $y); $w.Write([byte]$c.B); $w.Write([byte]$c.G); $w.Write([byte]$c.R); $w.Write([byte]$c.A) } }
      $maskRow = [int]([math]::Ceiling($s / 32.0) * 4); $w.Write((New-Object byte[] ($maskRow * $s)))
      $w.Flush(); , $ms.ToArray()
    }
    $bmp.Dispose()
  }
  $fs = [IO.File]::Create($path); $w = New-Object IO.BinaryWriter $fs
  $w.Write([int16]0); $w.Write([int16]1); $w.Write([int16]$sizes.Count)
  $offset = 6 + 16 * $sizes.Count
  for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]; $b = if ($s -ge 256) { 0 } else { $s }
    $w.Write([byte]$b); $w.Write([byte]$b); $w.Write([byte]0); $w.Write([byte]0); $w.Write([int16]1); $w.Write([int16]32)
    $w.Write([int]$frames[$i].Length); $w.Write([int]$offset); $offset += $frames[$i].Length
  }
  foreach ($f in $frames) { $w.Write($f) }
  $w.Close()
}

Write-Ico (Join-Path $out 'icon.ico') $true
Write-Ico (Join-Path $out 'icon-off.ico') $false
$png = New-IconBitmap 256 $true; $png.Save((Join-Path $out 'icon.png'), [System.Drawing.Imaging.ImageFormat]::Png); $png.Dispose()
'icons written to ' + $out
