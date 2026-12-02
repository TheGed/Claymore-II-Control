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
/// <item><c>logo.svg</c>: every <c>d="…"</c> path is drawn (other SVG shapes, transforms and colours are ignored);</item>
/// <item><c>logo.png</c>: its non-transparent pixels are the shape (transparent background needed), up to 1 MB,
/// read at most 1024 px wide.</item>
/// </list>
/// logo.svg wins when both are there. The shape is scaled to fit a 2:1 box and painted in the colours the logo's two
/// lights show. The app never ships the ASUS logo itself.</summary>
public static class MapLogo
{
    /// <summary>Own design, 200 x 100: an upper and a lower blade sweeping to the right, a diamond between them.</summary>
    public const string Own =
        "M2,64 C52,34 118,10 198,2 L168,26 C112,32 62,46 2,64 Z " +
        "M26,84 C80,78 132,62 180,36 L162,66 C122,84 78,92 26,84 Z " +
        "M90,52 L106,41 L122,52 L106,63 Z";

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
        _geo ??= Geometry.Parse(Own);
        _geo.Freeze();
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
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;            // don't keep the file open
            bmp.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
            bmp.UriSource = new Uri(file);
            bmp.EndInit();
            if (bmp.PixelWidth > 1024)                              // big pictures: read smaller, the map needs ~100 px
            {
                bmp = new BitmapImage();
                bmp.BeginInit(); bmp.CacheOption = BitmapCacheOption.OnLoad; bmp.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
                bmp.DecodePixelWidth = 1024; bmp.UriSource = new Uri(file); bmp.EndInit();
            }
            bmp.Freeze();
            var brush = new ImageBrush(bmp) { Stretch = Stretch.Uniform };
            brush.Freeze();
            return brush;
        }
        catch { return null; }
    }
}
