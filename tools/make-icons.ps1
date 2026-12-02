# v1.17 (user pick 2026-12-02, option 7): the app icon = the map's "C II" mark (keycap-font C + slanted II, same shape
# as Services/MapLogo.cs) in a cyan -> magenta gradient on a dark keycap tile. Writes:
#   app/ClaymoreIIControl/app.ico            16-256 px (exe, window, taskbar, tray, notifications, installer)
#   app/ClaymoreIIControl/Assets/logo.png    256 px (Settings > About)
#   docs/logo.png                            256 px (README)
#   install/wizard-large.bmp, wizard-small.bmp (setup wizard pictures)
# Run with Windows PowerShell (needs WPF):  powershell -STA -File tools\make-icons.ps1
Add-Type -AssemblyName PresentationCore,PresentationFramework,WindowsBase
$root = Split-Path $PSScriptRoot -Parent
$fam = New-Object Windows.Media.FontFamily((New-Object Uri "$root\app\ClaymoreIIControl\Fonts\"), './#Chakra Petch')
$tf = New-Object Windows.Media.Typeface($fam, [Windows.FontStyles]::Normal, [Windows.FontWeights]::Bold, [Windows.FontStretches]::Normal)
function Col($hex){ [Windows.Media.Color][Windows.Media.ColorConverter]::ConvertFromString($hex) }
$Tile = Col '#1D1F24'; $From = Col '#22D3EE'; $To = Col '#E5199B'

# --- the mark (same numbers as MapLogo.OwnParts) ---
$ft = New-Object Windows.Media.FormattedText('C',[Globalization.CultureInfo]::InvariantCulture,[Windows.FlowDirection]::LeftToRight,$tf,100,[Windows.Media.Brushes]::White,1.0)
$c = $ft.BuildGeometry((New-Object Windows.Point 0,0))
$pen = New-Object Windows.Media.Pen([Windows.Media.Brushes]::White, 6); $pen.LineJoin = 'Miter'
$c = [Windows.Media.Geometry]::Combine($c, $c.GetWidenedPathGeometry($pen), 'Union', $null)
$b = $c.Bounds; $MarkH = 100; $Bar = 26; $Slant = 18; $Gap = 13; $Between = 8
$sc = $MarkH / $b.Height; $x0 = $b.Width * $sc + $Gap; $x1 = $x0 + $Bar + $Between; $MarkW = $x1 + $Slant + $Bar
$tg = New-Object Windows.Media.TransformGroup
$tg.Children.Add((New-Object Windows.Media.TranslateTransform (-$b.Left), (-$b.Top))); $tg.Children.Add((New-Object Windows.Media.ScaleTransform $sc,$sc))
$cg = $c.Clone(); $cg.Transform = $tg
$Mark = New-Object Windows.Media.GeometryGroup; $Mark.Children.Add($cg)
foreach ($x in @($x0, $x1)) { $Mark.Children.Add([Windows.Media.Geometry]::Parse(("M {0} 0 L {1} 0 L {2} {3} L {4} {3} Z" -f ($x+$Slant),($x+$Slant+$Bar),($x+$Bar),$MarkH,$x).Replace(',','.'))) }
$Grad = New-Object Windows.Media.LinearGradientBrush($From, $To, (New-Object Windows.Point 0,0), (New-Object Windows.Point $MarkW,$MarkH)); $Grad.MappingMode = 'Absolute'

function Draw-Icon($dc, [double]$x, [double]$y, [double]$sz) {
    $rad = $sz * 0.22
    $dc.DrawRoundedRectangle((New-Object Windows.Media.SolidColorBrush $Tile), $null, (New-Object Windows.Rect $x,$y,$sz,$sz), $rad, $rad)
    # v1.18 (user: "the taskbar icon is too small to read"): small sizes fill the tile almost edge to edge
    $f = if ($sz -le 20) { 0.86 } elseif ($sz -le 32) { 0.80 } else { 0.72 }   # room round the mark at every size
    $mw = $sz * $f; $k = $mw / $MarkW; $mh = $MarkH * $k
    $dc.PushTransform((New-Object Windows.Media.MatrixTransform $k,0,0,$k,($x + ($sz-$mw)/2),($y + ($sz-$mh)/2)))
    $dc.DrawGeometry($Grad, $null, $Mark); $dc.Pop()
}
function Render([int]$w, [int]$h, [scriptblock]$paint) {
    $dv = New-Object Windows.Media.DrawingVisual; $dc = $dv.RenderOpen(); & $paint $dc; $dc.Close()
    $bmp = New-Object Windows.Media.Imaging.RenderTargetBitmap $w,$h,96,96,'Pbgra32'; $bmp.Render($dv); $bmp
}
function Png-Bytes($bmp) { $enc = New-Object Windows.Media.Imaging.PngBitmapEncoder; $enc.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bmp)); $ms = New-Object IO.MemoryStream; $enc.Save($ms); $ms.ToArray() }
function Pixels($bmp) { $w = $bmp.PixelWidth; $h = $bmp.PixelHeight; $px = New-Object byte[] ($w*$h*4); $bmp.CopyPixels($px, $w*4, 0); $px }
# 32-bit DIB rows bottom-up (premultiplied BGRA, what AlphaBlend / icons expect for fully opaque or fully clear pixels)
function Dib-Rows($bmp) { $w = $bmp.PixelWidth; $h = $bmp.PixelHeight; $px = Pixels $bmp; $out = New-Object byte[] ($w*$h*4)
    for ($r = 0; $r -lt $h; $r++) { [Array]::Copy($px, ($h-1-$r)*$w*4, $out, $r*$w*4, $w*4) }; $out }
function Info-Header([int]$w, [int]$h) { $ms = New-Object IO.MemoryStream; $bw = New-Object IO.BinaryWriter $ms
    $bw.Write([int]40); $bw.Write([int]$w); $bw.Write([int]$h); $bw.Write([int16]1); $bw.Write([int16]32); $bw.Write([int]0); $bw.Write([int]($w*[math]::Abs($h)*4)); $bw.Write([int]3780); $bw.Write([int]3780); $bw.Write([int]0); $bw.Write([int]0); $bw.Flush(); $ms.ToArray() }
function Save-Bmp($bmp, $path) { $w = $bmp.PixelWidth; $h = $bmp.PixelHeight; $rows = [byte[]](Dib-Rows $bmp); $info = [byte[]](Info-Header $w $h)
    $fs = [IO.File]::Create($path); $bw = New-Object IO.BinaryWriter $fs
    $bw.Write([byte]0x42); $bw.Write([byte]0x4D); $bw.Write([int](14 + 40 + $rows.Length)); $bw.Write([int]0); $bw.Write([int](14 + 40)); $bw.Write($info); $bw.Write($rows); $bw.Close() }

# --- app.ico: small sizes as DIB (+ empty AND mask), 128 / 256 as PNG ---
$sizes = 16,20,24,32,40,48,64,128,256
$frames = foreach ($s in $sizes) {
    $bmp = Render $s $s { param($dc) Draw-Icon $dc 0 0 $s }
    if ($s -ge 128) { ,(Png-Bytes $bmp) }
    else { $mask = New-Object byte[] ([math]::Ceiling($s/32.0)*4*$s); $info = Info-Header $s ($s*2); ,([byte[]]($info + (Dib-Rows $bmp) + $mask)) }
}
$fs = [IO.File]::Create("$root\app\ClaymoreIIControl\app.ico"); $bw = New-Object IO.BinaryWriter $fs
$bw.Write([int16]0); $bw.Write([int16]1); $bw.Write([int16]$sizes.Count)
$off = 6 + 16*$sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) { $s = $sizes[$i]; $len = $frames[$i].Length
    $bw.Write([byte]($s % 256)); $bw.Write([byte]($s % 256)); $bw.Write([byte]0); $bw.Write([byte]0); $bw.Write([int16]1); $bw.Write([int16]32); $bw.Write([int]$len); $bw.Write([int]$off); $off += $len }
foreach ($f in $frames) { $bw.Write([byte[]]$f) }; $bw.Close()

# --- logo pngs ---
$logo = Render 256 256 { param($dc) Draw-Icon $dc 0 0 256 }
New-Item -ItemType Directory -Force "$root\app\ClaymoreIIControl\Assets" | Out-Null
[IO.File]::WriteAllBytes("$root\app\ClaymoreIIControl\Assets\logo.png", (Png-Bytes $logo))
[IO.File]::WriteAllBytes("$root\docs\logo.png", (Png-Bytes $logo))

# --- setup wizard pictures (2x of Inno's 164 x 314 and 55 x 55) ---
$lab = New-Object Windows.Media.Typeface((New-Object Windows.Media.FontFamily 'Segoe UI'), [Windows.FontStyles]::Normal, [Windows.FontWeights]::SemiBold, [Windows.FontStretches]::Normal)
$labI = New-Object Windows.Media.Typeface((New-Object Windows.Media.FontFamily 'Segoe UI'), [Windows.FontStyles]::Italic, [Windows.FontWeights]::Normal, [Windows.FontStretches]::Normal)
$large = Render 328 628 { param($dc)
    $dc.DrawRectangle((New-Object Windows.Media.SolidColorBrush (Col '#141518')), $null, (New-Object Windows.Rect 0,0,328,628))
    Draw-Icon $dc 64 150 200
    $t = New-Object Windows.Media.FormattedText('Claymore II Control',[Globalization.CultureInfo]::InvariantCulture,'LeftToRight',$lab,28,[Windows.Media.Brushes]::White,1.0)
    $dc.DrawText($t, (New-Object Windows.Point ((328-$t.Width)/2), 390))
    $m = New-Object Windows.Media.FormattedText('Control what you own…',[Globalization.CultureInfo]::InvariantCulture,'LeftToRight',$labI,20,(New-Object Windows.Media.SolidColorBrush (Col '#22D3EE')),1.0)
    $dc.DrawText($m, (New-Object Windows.Point ((328-$m.Width)/2), 432)) }
Save-Bmp $large "$root\install\wizard-large.bmp"
$small = Render 110 110 { param($dc) Draw-Icon $dc 5 5 100 }
Save-Bmp $small "$root\install\wizard-small.bmp"
'icons written'
