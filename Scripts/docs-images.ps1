<#  Composes the pictures of README and Docs from the captures of the player.
    Input: Scripts/docs-images.json. Nothing is drawn or retouched here: the script only scales, crops, tiles and labels.
    -Only <text> limits the run to outputs whose name contains the text.  #>
param([string]$Layout = "$PSScriptRoot/docs-images.json", [string]$Only = '')
$ErrorActionPreference = 'Stop'; Set-Location (Join-Path $PSScriptRoot '..'); Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System; using System.Drawing; using System.Drawing.Imaging; using System.Runtime.InteropServices;
public static class Diff {
  static byte[] Read(Bitmap b) { var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb); var a = new byte[d.Stride * b.Height]; Marshal.Copy(d.Scan0, a, 0, a.Length); b.UnlockBits(d); return a; }
  public static Bitmap Make(string p, string q, int gain, out string stats) {
    using (var a = new Bitmap(p)) using (var b = new Bitmap(q)) { byte[] x = Read(a), y = Read(b); long sum = 0, over = 0; int max = 0; var o = new byte[x.Length]; for (int i = 0; i < x.Length; i++) { int d = Math.Abs(x[i] - y[i]); sum += d; if (d > 8) over++; if (d > max) max = d; o[i] = (byte)Math.Min(255, d * gain); }
      stats = string.Format(System.Globalization.CultureInfo.InvariantCulture, "mean {0:F3}/255, above 8: {1:F3} %, max {2}", sum / (double)x.Length, over * 100.0 / x.Length, max); var r = new Bitmap(a.Width, a.Height, PixelFormat.Format24bppRgb); var l = r.LockBits(new Rectangle(0, 0, r.Width, r.Height), ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb); Marshal.Copy(o, 0, l.Scan0, o.Length); r.UnlockBits(l); return r; } } }
'@
$jpeg = [Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object MimeType -eq 'image/jpeg'
$spec = [IO.File]::ReadAllText((Resolve-Path $Layout)) | ConvertFrom-Json; $missing = 0
foreach ($o in $spec) {
    if ($Only -and $o.out -notlike "*$Only*") { continue }
    $lost = @($o.cells | ForEach-Object { $_.f; $_.minus } | Where-Object { $_ -and -not (Test-Path $_) }); if ($lost) { Write-Output "MISSING $($o.out): $($lost -join ', ')"; $missing++; continue }
    $gap = if ($null -ne $o.gap) { $o.gap } else { 6 }; $rows = [math]::Ceiling($o.cells.Count / $o.cols); $bw = $o.cols * $o.w + ($o.cols - 1) * $gap; $bh = $rows * $o.h + ($rows - 1) * $gap
    $bmp = New-Object Drawing.Bitmap $bw, $bh, ([Drawing.Imaging.PixelFormat]::Format24bppRgb); $g = [Drawing.Graphics]::FromImage($bmp); $g.Clear([Drawing.Color]::FromArgb(13, 17, 23)); $g.InterpolationMode = 'HighQualityBicubic'; $g.PixelOffsetMode = 'HighQuality'; $g.SmoothingMode = 'AntiAlias'; $g.TextRenderingHint = 'AntiAliasGridFit'
    $px = if ($o.font) { $o.font } else { [math]::Max(15, [math]::Round($o.h * .052)) }; $font = New-Object Drawing.Font 'Segoe UI Semibold', $px, ([Drawing.GraphicsUnit]::Pixel); $shade = New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(150, 8, 12, 20))
    for ($i = 0; $i -lt $o.cells.Count; $i++) {
        $c = $o.cells[$i]; $x = ($i % $o.cols) * ($o.w + $gap); $y = [math]::Floor($i / $o.cols) * ($o.h + $gap); $label = $c.label
        if ($c.minus) { $st = ''; $im = [Diff]::Make((Resolve-Path $c.f), (Resolve-Path $c.minus), $c.gain, [ref]$st); $label = $label.Replace('{stats}', $st); Write-Output "  $($o.out): $st" } else { $im = [Drawing.Image]::FromFile((Resolve-Path $c.f)) }
        $k = if ($c.crop) { $c.crop } else { 0, 0, 1, 1 }; $sx = $k[0] * $im.Width; $sy = $k[1] * $im.Height; $sw = $k[2] * $im.Width; $sh = $k[3] * $im.Height
        $r = $sw / $sh; $t = $o.w / $o.h; if ($r -gt $t) { $n = $sh * $t; $sx += ($sw - $n) / 2; $sw = $n } else { $n = $sw / $t; $sy += ($sh - $n) / 2; $sh = $n }   # fill the cell, never stretch
        $g.DrawImage($im, (New-Object Drawing.RectangleF $x, $y, $o.w, $o.h), (New-Object Drawing.RectangleF $sx, $sy, $sw, $sh), 'Pixel'); $im.Dispose()
        if ($label) { $m = $g.MeasureString($label, $font); $g.FillRectangle($shade, [single]$x, [single]($y + $o.h - $m.Height - 6), [single]($m.Width + 12), [single]($m.Height + 6)); $g.DrawString($label, $font, [Drawing.Brushes]::White, [single]($x + 6), [single]($y + $o.h - $m.Height - 3)) }
    }
    $dst = Join-Path (Get-Location) $o.out; New-Item -ItemType Directory -Force (Split-Path $dst) | Out-Null; $p = New-Object Drawing.Imaging.EncoderParameters 1; $q = if ($o.q) { $o.q } else { 87 }; $p.Param[0] = New-Object Drawing.Imaging.EncoderParameter ([Drawing.Imaging.Encoder]::Quality), ([long]$q)
    $bmp.Save($dst, $jpeg, $p); $g.Dispose(); $bmp.Dispose(); Write-Output ("{0}  {1}x{2}  {3:F0} KB" -f $o.out, $bw, $bh, ((Get-Item $dst).Length / 1KB))
}
if ($missing) { exit 1 }
