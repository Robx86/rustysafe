# Makes rustysafe.ico (the lock from the Windows icon font on metal). Only needed again to change the icon.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$pngs = foreach ($n in 16, 32, 48, 256) {
    $b = New-Object Drawing.Bitmap $n, $n
    $g = [Drawing.Graphics]::FromImage($b); $g.SmoothingMode = 'AntiAlias'; $g.TextRenderingHint = 'AntiAliasGridFit'
    $m = [Math]::Max(0.5, $n * 0.05); $l = $n - 2 * $m; $d = $l * 0.46
    $p = New-Object Drawing.Drawing2D.GraphicsPath
    $p.AddArc($m, $m, $d, $d, 180, 90); $p.AddArc($m + $l - $d, $m, $d, $d, 270, 90)
    $p.AddArc($m + $l - $d, $m + $l - $d, $d, $d, 0, 90); $p.AddArc($m, $m + $l - $d, $d, $d, 90, 90); $p.CloseFigure()
    $r = New-Object Drawing.RectangleF 0, 0, $n, $n
    $color = { param($h) [Drawing.ColorTranslator]::FromHtml($h) }
    $g.FillPath((New-Object Drawing.Drawing2D.LinearGradientBrush $r, (& $color '#8A8A93'), (& $color '#414148'), 90), $p)
    $fmt = New-Object Drawing.StringFormat; $fmt.Alignment = 'Center'; $fmt.LineAlignment = 'Center'
    $f = New-Object Drawing.Font 'Segoe Fluent Icons', ($n * 0.5), ([Drawing.FontStyle]::Regular), ([Drawing.GraphicsUnit]::Pixel)
    $g.DrawString([string][char]0xE72E, $f, (New-Object Drawing.SolidBrush (& $color '#F4F4F6')), $r, $fmt)
    $g.Dispose(); $s = New-Object IO.MemoryStream
    if ($n -eq 256) { $b.Save($s, [Drawing.Imaging.ImageFormat]::Png) }
    else {
        # Small sizes as BMP: not everything in Windows reads PNG at those sizes.
        $h = New-Object IO.BinaryWriter $s
        $h.Write([int]40); $h.Write([int]$n); $h.Write([int](2 * $n)); $h.Write([int16]1); $h.Write([int16]32); 1..6 | ForEach-Object { $h.Write([int]0) }
        for ($y = $n - 1; $y -ge 0; $y--) { for ($x = 0; $x -lt $n; $x++) { $h.Write([int]$b.GetPixel($x, $y).ToArgb()) } }
        $h.Write((New-Object byte[] ([int][Math]::Ceiling($n / 32) * 4 * $n)))
    }
    [pscustomobject]@{ N = $n; D = $s.ToArray() }
}
$o = New-Object IO.MemoryStream; $w = New-Object IO.BinaryWriter $o
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$pngs.Count); $pos = 6 + 16 * $pngs.Count
foreach ($i in $pngs) { $t = [byte]($i.N % 256); $w.Write($t); $w.Write($t); $w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]32); $w.Write([uint32]$i.D.Length); $w.Write([uint32]$pos); $pos += $i.D.Length }
foreach ($i in $pngs) { $w.Write([byte[]]$i.D) }
[IO.File]::WriteAllBytes((Join-Path $PSScriptRoot 'rustysafe.ico'), $o.ToArray())
