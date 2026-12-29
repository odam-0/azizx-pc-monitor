# Draws src\app.ico: a pulse line that forms the letter A. Only needed after changing the drawing.
Add-Type -AssemblyName System.Drawing
$sizes = 16, 20, 24, 32, 48, 64, 128, 256
$images = foreach ($n in $sizes) {
    $b = New-Object Drawing.Bitmap $n, $n
    $g = [Drawing.Graphics]::FromImage($b); $g.SmoothingMode = 'AntiAlias'; $g.PixelOffsetMode = 'HighQuality'
    $d = $n * 0.44; $p = New-Object Drawing.Drawing2D.GraphicsPath
    $p.AddArc(0, 0, $d, $d, 180, 90); $p.AddArc($n - $d, 0, $d, $d, 270, 90); $p.AddArc($n - $d, $n - $d, $d, $d, 0, 90); $p.AddArc(0, $n - $d, $d, $d, 90, 90); $p.CloseFigure()
    $g.FillPath((New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(0x1F, 0x6F, 0xD0))), $p)
    $pen = New-Object Drawing.Pen ([Drawing.Color]::White), ([single]($n * 0.095)); $pen.LineJoin = 'Round'; $pen.StartCap = 'Round'; $pen.EndCap = 'Round'
    $pts = (0.13, 0.62), (0.27, 0.62), (0.50, 0.20), (0.73, 0.80), (0.79, 0.62), (0.87, 0.62) | ForEach-Object { New-Object Drawing.PointF ([single]($_[0] * $n)), ([single]($_[1] * $n)) }
    $g.DrawLines($pen, [Drawing.PointF[]]$pts)
    $g.DrawLine($pen, [single](0.43 * $n), [single](0.62 * $n), [single](0.56 * $n), [single](0.62 * $n)); $g.Dispose()
    $m = New-Object IO.MemoryStream
    if ($n -ge 128) { $b.Save($m, 'Png') } else {   # small sizes as plain bitmaps, which every reader understands
        $w = New-Object IO.BinaryWriter $m; $w.Write(40); $w.Write($n); $w.Write($n * 2); $w.Write([int16]1); $w.Write([int16]32); 1..6 | ForEach-Object { $w.Write(0) }
        for ($y = $n - 1; $y -ge 0; $y--) { for ($x = 0; $x -lt $n; $x++) { $w.Write($b.GetPixel($x, $y).ToArgb()) } }
        $w.Write((New-Object byte[] ([int][Math]::Ceiling($n / 32) * 4 * $n))); $w.Flush()
    }
    , $m.ToArray()
}
$o = New-Object IO.BinaryWriter ([IO.File]::Create("$PSScriptRoot\src\app.ico"))
$o.Write([int16]0); $o.Write([int16]1); $o.Write([int16]$sizes.Count); $at = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) { $s = [byte]($sizes[$i] % 256); $o.Write($s); $o.Write($s); $o.Write([int16]0); $o.Write([int16]1); $o.Write([int16]32); $o.Write($images[$i].Length); $o.Write($at); $at += $images[$i].Length }
$images | ForEach-Object { $o.Write([byte[]]$_) }; $o.Close()
