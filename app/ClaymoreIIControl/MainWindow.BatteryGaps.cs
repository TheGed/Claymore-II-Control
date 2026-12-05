using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using ClaymoreIIControl.Services;

namespace ClaymoreIIControl;

/// <summary>v1.23 (owner 2026-12-05: "the gaps in the battery chart look broken; draw them as a flat line with a colour
/// for PC off, app off and sleep, the meanings small underneath"). The bridge writes battery-events.csv ("time,event":
/// start, exit, close, fatal, shutdown, sleep, wake; "boot" = Windows started, only in a file filled by hand). Between
/// those events the PC was on and the background helper running, so a stretch without readings there = the keyboard
/// was asleep or away. Times before the file's first event are "no record". Owner: the app never reads Windows' own
/// logs (a new user could take it the wrong way).</summary>
public partial class MainWindow
{
    internal enum GapKind { Keyboard, Sleep, Off, App, Unknown }

    static string EventsPath => System.IO.Path.Combine(System.IO.Path.GetDirectoryName(AppSettings.BridgeIniPath())!, "battery-events.csv");
    static List<(DateTime T, string E)> _fileEvents = new();
    static long _eventsLen = -1;

    /// <summary>The bridge's events in time order (re-read only when the file changed size).</summary>
    static List<(DateTime T, string E)> ReadEvents()
    {
        try
        {
            var fi = new FileInfo(EventsPath);
            if (!fi.Exists) { _fileEvents = new(); _eventsLen = -1; }
            else if (fi.Length != _eventsLen)
            {
                var list = new List<(DateTime, string)>();
                using var fs = new FileStream(EventsPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var rd = new StreamReader(fs);
                string? line;
                while ((line = rd.ReadLine()) is not null)
                {
                    int c = line.IndexOf(',');
                    if (c > 0 && DateTime.TryParseExact(line[..c], "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t))
                        list.Add((t, line[(c + 1)..].Trim()));
                }
                list.Sort((x, y) => x.Item1.CompareTo(y.Item1));
                _fileEvents = list; _eventsLen = fi.Length;
            }
        }
        catch (IOException) { }
        return _fileEvents;
    }

    static GapKind AfterEvent(string e, GapKind cur) => e switch
    {
        "sleep" => GapKind.Sleep,
        "shutdown" => GapKind.Off,
        "exit" or "close" or "fatal" => GapKind.App,
        "start" or "wake" or "boot" => GapKind.Keyboard,
        _ => cur,
    };

    /// <summary>The stretch a..b without readings, cut into kinds (neighbours of the same kind joined).</summary>
    internal static List<(DateTime From, DateTime To, GapKind K)> GapParts(DateTime a, DateTime b)
    {
        var ev = ReadEvents();
        var parts = new List<(DateTime, DateTime, GapKind)>();
        if (b <= a) return parts;
        GapKind cur = ev.Count > 0 && a >= ev[0].T ? GapKind.Keyboard : GapKind.Unknown;
        string lastE = "";
        foreach (var e in ev) { if (e.T > a) break; cur = AfterEvent(e.E, cur); lastE = e.E; }
        DateTime t = a;
        foreach (var e in ev)
        {
            if (e.T <= a) continue;
            if (e.T >= b) break;
            // Windows started without a shut-down before it: the PC went off without saying (power cut, sleep that
            // ended in hibernate or a flat laptop battery) - it was off up to here
            if (e.E == "boot" && cur != GapKind.Off) cur = GapKind.Off;
            // the helper started again without a quit, a Windows start or a wake before it: it ended without saying
            if (e.E == "start" && cur == GapKind.Keyboard && lastE is not ("boot" or "wake" or "start")) cur = GapKind.Unknown;
            if (e.T > t) parts.Add((t, e.T, cur));
            t = e.T;
            cur = AfterEvent(e.E, cur);
            lastE = e.E;
        }
        parts.Add((t, b, cur));
        var joined = new List<(DateTime, DateTime, GapKind)>();
        foreach (var p in parts)
            if (joined.Count > 0 && joined[^1].Item3 == p.Item3) joined[^1] = (joined[^1].Item1, p.Item2, p.Item3);
            else joined.Add(p);
        return joined;
    }

    internal static Brush GapBrush(GapKind k) => k switch
    {
        GapKind.Keyboard => GapFrozen(Color.FromRgb(0x8E, 0x9A, 0xAB)),   // slate: keyboard asleep / away
        GapKind.Sleep => GapFrozen(Color.FromRgb(0xA3, 0x84, 0xF0)),      // violet: PC asleep
        GapKind.Off => GapFrozen(Color.FromRgb(0x6E, 0x6E, 0x6E)),        // grey: PC off
        GapKind.App => GapFrozen(Color.FromRgb(0xE0, 0x7A, 0x5F)),        // coral: app closed
        _ => GapFrozen(Color.FromArgb(0x70, 0x90, 0x90, 0x90)),            // faint: no record
    };
    static SolidColorBrush GapFrozen(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }

    internal static string GapWord(GapKind k) => k switch
    {
        GapKind.Keyboard => L.T("Keyboard asleep"),
        GapKind.Sleep => L.T("PC asleep"),
        GapKind.Off => L.T("PC off"),
        GapKind.App => L.T("App closed"),
        _ => L.T("No record"),
    };

    /// <summary>Draws a stretch without readings as flat lines at the last level, one colour per kind, and a thin step
    /// to the next reading. Returns the kinds it drew.</summary>
    internal static IEnumerable<GapKind> DrawGap(Canvas c, DateTime a, DateTime b, double yA, double? yB, Func<DateTime, double> x)
    {
        var kinds = new List<GapKind>();
        foreach (var (f, t, k) in GapParts(a, b))
        {
            double x1 = x(f), x2 = x(t);
            if (x2 - x1 < 0.5) continue;
            c.Children.Add(new Line { X1 = x1, X2 = x2, Y1 = yA, Y2 = yA, Stroke = GapBrush(k), StrokeThickness = 2, StrokeStartLineCap = PenLineCap.Flat });
            kinds.Add(k);
        }
        if (yB is double y2 && Math.Abs(y2 - yA) > 0.5)
            c.Children.Add(new Line { X1 = x(b), X2 = x(b), Y1 = yA, Y2 = y2, Stroke = GapBrush(GapKind.Unknown), StrokeThickness = 1 });
        return kinds;
    }

    /// <summary>The small legend under a chart: a colour bar + word per item.</summary>
    internal static void FillLegend(WrapPanel p, IEnumerable<(Brush B, string Word)> items, Brush fg)
    {
        p.Children.Clear();
        foreach (var (b, w) in items)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 12, 0) };
            sp.Children.Add(new Border { Width = 12, Height = 3, CornerRadius = new CornerRadius(1.5), Background = b, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 1, 5, 0) });
            sp.Children.Add(new TextBlock { Text = w, FontSize = 11, Foreground = fg });
            p.Children.Add(sp);
        }
    }

    /// <summary>The gap colours for the legend (owner: "all of them, from the start - a user can't know one until they
    /// see it"): the four kinds always, "no record" only when the chart shows one.</summary>
    internal static IEnumerable<(Brush, string)> GapLegend(IEnumerable<GapKind> drawn)
        => new[] { GapKind.Keyboard, GapKind.Sleep, GapKind.Off, GapKind.App }
            .Concat(drawn.Contains(GapKind.Unknown) ? [GapKind.Unknown] : Array.Empty<GapKind>())
            .Select(k => (GapBrush(k), GapWord(k)));
}
