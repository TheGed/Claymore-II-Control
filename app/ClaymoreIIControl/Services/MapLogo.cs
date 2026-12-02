using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Media;

namespace ClaymoreIIControl.Services;

/// <summary>v1.17 (user): the logo drawn on the keyboard map. By default the app's own design (two blades around a
/// small diamond, our own drawing, not the ASUS ROG logo). Anyone who wants the official logo can put a
/// <c>logo.svg</c> into the settings folder: every <c>d="…"</c> path in it is drawn instead (README "Logo").
/// The app never ships the ASUS logo itself.</summary>
public static class MapLogo
{
    /// <summary>Own design, 200 x 100: an upper and a lower blade sweeping to the right, a diamond between them.</summary>
    public const string Own =
        "M2,64 C52,34 118,10 198,2 L168,26 C112,32 62,46 2,64 Z " +
        "M26,84 C80,78 132,62 180,36 L162,66 C122,84 78,92 26,84 Z " +
        "M90,52 L106,41 L122,52 L106,63 Z";

    public static string FilePath => Path.Combine(Path.GetDirectoryName(AppSettings.BridgeIniPath())!, "logo.svg");

    static Geometry? _geo;
    static DateTime _stamp;

    /// <summary>True when the map draws the user's own logo.svg.</summary>
    public static bool FromFile { get; private set; }

    /// <summary>The logo shape (frozen); re-reads logo.svg when it changed.</summary>
    public static Geometry Get()
    {
        DateTime stamp = DateTime.MinValue;
        try { if (File.Exists(FilePath)) stamp = File.GetLastWriteTimeUtc(FilePath); } catch { }
        if (_geo is not null && stamp == _stamp) return _geo;
        _stamp = stamp;
        _geo = stamp != DateTime.MinValue ? FromSvg(FilePath) : null;
        FromFile = _geo is not null;
        _geo ??= Geometry.Parse(Own);
        _geo.Freeze();
        return _geo;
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
}
