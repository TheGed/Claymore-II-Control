using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace ClaymoreIIControl.Services;

/// <summary>v1.17 (user): the logo drawn on the keyboard map. By default the app's own design (not the ASUS ROG
/// logo). Anyone who wants another logo, such as the official one, puts a file into the settings folder (README
/// "The logo on the keyboard map"):
/// <list type="bullet">
/// <item><c>logo.svg</c>: every <c>d="…"</c> path is drawn (other SVG shapes, transforms and colours are ignored), up to 1 MB;</item>
/// <item><c>logo.png</c>: its non-transparent pixels are the shape (transparent background needed), up to 1 MB,
/// read at most 1024 px on its longer side.</item>
/// </list>
/// logo.svg wins when both are there. The shape is scaled to fit a 2:1 box and painted in the colours the logo's two
/// lights show. The app never ships the ASUS logo itself.</summary>
public static class MapLogo
{
    /// <summary>Own design (user, 2026-12-02): "C II" in a 200 x 100 frame. The C is the keycap font's C (Chakra Petch
    /// Bold, the font the map's keys use) and lights with the LEFT logo light; the slanted II lights with the RIGHT one.</summary>
    static Geometry[]? _own;
    /// <summary>The own design's two parts (C, II) in the 200 x 100 frame (also the tray icon, Services/TrayIconArt).</summary>
    public static Geometry[] OwnMarkParts() => OwnParts();

    static Geometry[] OwnParts()
    {
        if (_own is not null) return _own;
        var tf = new Typeface(new FontFamily(new Uri("pack://application:,,,/"), "./Fonts/#Chakra Petch, Bahnschrift, Segoe UI"),
                              FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
        var ft = new FormattedText("C", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, tf, 100, Brushes.White, 1.0);
        Geometry c = ft.BuildGeometry(new Point(0, 0));
        // user pick 2026-12-02 (mockup 3): bigger, a bit bolder than the font's Bold (outline widened by 6 font units)
        var pen = new Pen(Brushes.White, 6) { LineJoin = PenLineJoin.Miter };
        c = Geometry.Combine(c, c.GetWidenedPathGeometry(pen), GeometryCombineMode.Union, null);
        Rect b = c.Bounds;
        const double H = 100, Bar = 26, Slant = 18, Gap = 13, Between = 8;   // v1.18 (user): Bar 19 -> 26, each I as thick as the C
        double s = H / b.Height, cw = b.Width * s;
        double x0 = cw + Gap, x1 = x0 + Bar + Between, total = x1 + Slant + Bar;
        double dx = (200 - total) / 2, dy = (100 - H) / 2;
        var tc = new TransformGroup();
        tc.Children.Add(new TranslateTransform(-b.Left, -b.Top));
        tc.Children.Add(new ScaleTransform(s, s));
        tc.Children.Add(new TranslateTransform(dx, dy));
        var cg = new GeometryGroup { FillRule = FillRule.Nonzero, Transform = tc };
        cg.Children.Add(c);
        var ii = new GeometryGroup { FillRule = FillRule.Nonzero };
        foreach (double x in new[] { x0, x1 }) ii.Children.Add(Bar4(dx + x, dy, Bar, Slant, H));
        cg.Freeze(); ii.Freeze();
        return _own = new Geometry[] { cg, ii };
    }

    /// <summary>A bar leaning right: bottom-left at (x, y + h), top shifted right by <paramref name="slant"/>.</summary>
    static Geometry Bar4(double x, double y, double w, double slant, double h)
    {
        var f = new PathFigure { StartPoint = new Point(x + slant, y), IsClosed = true, IsFilled = true };
        f.Segments.Add(new PolyLineSegment(new[] { new Point(x + slant + w, y), new Point(x + w, y + h), new Point(x, y + h) }, true));   // v1.24: stroked, or the rim only showed on the closing edge
        return new PathGeometry(new[] { f });
    }

    public const long MaxPngBytes = 1024 * 1024;
    static string Folder => System.IO.Path.GetDirectoryName(AppSettings.BridgeIniPath())!;
    public static string SvgPath => System.IO.Path.Combine(Folder, "logo.svg");
    public static string PngPath => System.IO.Path.Combine(Folder, "logo.png");

    static Geometry? _geo;
    static ImageBrush? _mask;
    static string _stamp = "?";

    /// <summary>"svg", "png" or null (the app's own logo).</summary>
    public static string? Source { get; private set; }

    /// <summary>Re-reads the logo files when they changed.</summary>
    public static void Load()
    {
        string stamp = Stamp(SvgPath) + "|" + Stamp(PngPath);
        if (stamp == _stamp) return;
        _stamp = stamp; _geo = null; _mask = null; Source = null;
        if (File.Exists(SvgPath) && FromSvg(SvgPath) is { } g) { _geo = g; Source = "svg"; }
        else if (File.Exists(PngPath) && FromPng(PngPath) is { } m) { _mask = m; Source = "png"; }
        _geo?.Freeze();
    }

    /// <summary>The part of the logo that light <paramref name="j"/> (0 = left, 1 = right) shows, w x h: the own logo's
    /// C or II; a user file is split down the middle.</summary>
    public static FrameworkElement Part(int j, Brush fill, double w, double h)
    {
        Load();
        if (Source is null)
        {
            var canvas = new System.Windows.Controls.Canvas { Width = 200, Height = 100 };
            canvas.Children.Add(new System.Windows.Shapes.Path { Data = OwnParts()[j], Fill = fill });
            return new System.Windows.Controls.Viewbox { Child = canvas, Width = w, Height = h, Stretch = Stretch.Uniform };
        }
        var e = Shape(fill, w, h);
        e.Clip = new RectangleGeometry(new Rect(j == 0 ? 0 : w / 2, 0, w / 2, h));
        return e;
    }

    /// <summary>Where the left light's part ends in a w x h logo box: between the C and the II of the own logo, the
    /// middle for a user file.</summary>
    public static double SplitX(double w, double h)
    {
        Load();
        if (Source is not null) return w / 2;
        var p = OwnParts();
        double k = Math.Min(w / 200, h / 100), ox = (w - 200 * k) / 2;     // Viewbox Uniform: the 200 x 100 frame, centred
        return ox + k * (p[0].Bounds.Right + p[1].Bounds.Left) / 2;
    }

    /// <summary>v1.24 (GPT style specs): the whole logo silhouette as a static under-copy - stroked with
    /// <paramref name="stroke"/> <paramref name="thick"/> DIP wide (half shows outside the live fills drawn over it) and
    /// filled with <paramref name="fill"/> (a substrate, or null). A PNG logo gets only the fill (no rim).</summary>
    public static FrameworkElement? Outline(Brush stroke, double thick, Brush? fill, double w, double h)
    {
        Load();
        if (Source is null)
        {
            double k = Math.Min(w / 200, h / 100);
            var canvas = new System.Windows.Controls.Canvas { Width = 200, Height = 100 };
            foreach (var g in OwnParts())
                canvas.Children.Add(new System.Windows.Shapes.Path { Data = g, Fill = fill, Stroke = stroke, StrokeThickness = thick / k, StrokeLineJoin = PenLineJoin.Round });
            return new System.Windows.Controls.Viewbox { Child = canvas, Width = w, Height = h, Stretch = Stretch.Uniform, IsHitTestVisible = false };
        }
        if (_geo is not null)
            return new System.Windows.Shapes.Path { Data = _geo, Fill = fill, Stroke = stroke, StrokeThickness = thick, StrokeLineJoin = PenLineJoin.Round,
                                                    Stretch = Stretch.Uniform, Width = w, Height = h, IsHitTestVisible = false };
        return fill is null ? null : new Rectangle { Width = w, Height = h, Fill = fill, OpacityMask = _mask, IsHitTestVisible = false };
    }

    /// <summary>The logo, w x h, filled with <paramref name="fill"/> (kept by reference, so a live brush stays live).</summary>
    public static FrameworkElement Shape(Brush fill, double w, double h)
    {
        Load();
        if (_mask is not null) return new Rectangle { Width = w, Height = h, Fill = fill, OpacityMask = _mask };
        return new System.Windows.Shapes.Path { Data = _geo, Fill = fill, Stretch = Stretch.Uniform, Width = w, Height = h };
    }

    static string Stamp(string f)
    {
        try { var i = new FileInfo(f); return i.Exists ? i.Length + "@" + i.LastWriteTimeUtc.Ticks : ""; } catch { return ""; }
    }

    /// <summary>All path data of a simple SVG as one geometry; null when nothing usable is in it.</summary>
    static Geometry? FromSvg(string file)
    {
        try
        {
            if (new FileInfo(file).Length > MaxPngBytes) return null;   // v1.18: same 1 MB limit as logo.png
            string text = File.ReadAllText(file);
            var group = new GeometryGroup { FillRule = FillRule.Nonzero };
            foreach (Match m in Regex.Matches(text, @"\sd\s*=\s*[""']([^""']+)[""']"))
                try { group.Children.Add(Geometry.Parse(m.Groups[1].Value)); } catch { }
            return group.Children.Count > 0 ? group : null;
        }
        catch { return null; }
    }

    /// <summary>A PNG as an opacity mask (its alpha = the shape); null when too big or unreadable.</summary>
    static ImageBrush? FromPng(string file)
    {
        try
        {
            if (new FileInfo(file).Length > MaxPngBytes) return null;
            // v1.18 (review): read the size from the header first, so a small file with a huge picture is never
            // unpacked at full size; the map needs ~100 px, so decode at most 1024 px on the longer side.
            int pw, ph;
            using (var fs = File.OpenRead(file))
            {
                var frame = BitmapDecoder.Create(fs, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Frames[0];
                pw = frame.PixelWidth; ph = frame.PixelHeight;
            }
            if (pw <= 0 || ph <= 0) return null;
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;            // don't keep the file open
            bmp.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
            if (pw >= ph && pw > 1024) bmp.DecodePixelWidth = 1024;
            else if (ph > pw && ph > 1024) bmp.DecodePixelHeight = 1024;
            bmp.UriSource = new Uri(file);
            bmp.EndInit();
            bmp.Freeze();
            var brush = new ImageBrush(bmp) { Stretch = Stretch.Uniform };
            brush.Freeze();
            return brush;
        }
        catch { return null; }
    }
}
