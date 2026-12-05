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

    // v1.23 (owner: "keyboard asleep and PC off are far too alike; people use it plugged in too - think of every case,
    // but don't crowd the legend"): seven hues that stay apart on dark and light cards. Readings: blue / amber / green;
    // no readings: light grey (the common, calm case), violet, red (PC off), yellow (app closed) - owner picked red + yellow.
    internal static Brush GapBrush(GapKind k) => k switch
    {
        GapKind.Keyboard => GapFrozen(Color.FromRgb(0xB4, 0xBB, 0xC6)),   // light grey: keyboard asleep / away
        GapKind.Sleep => GapFrozen(Color.FromRgb(0x9F, 0x7A, 0xEA)),      // violet: PC asleep
        GapKind.Off => GapFrozen(Color.FromRgb(0xE5, 0x48, 0x4D)),        // red: PC off (owner)
        GapKind.App => GapFrozen(Color.FromRgb(0xF2, 0xD2, 0x3C)),        // yellow: app closed (owner)
        _ => GapFrozen(Color.FromArgb(0x70, 0x90, 0x90, 0x90)),            // faint: no record
    };

    internal enum LineKind { Battery, Charging, Plugged }

    /// <summary>What a reading was: on battery, charging, or plugged in and full. Owner: "plugged in, full" goes by the
    /// connection the bridge used (the usb column: "wired" = the cable to this PC), not only by the battery flag - on
    /// the dongle a reading is never "plugged in" (a wall charger at 100 % counts as on battery).</summary>
    internal static LineKind LineOf(int state, int pct, string usb)
        => state == 1 && pct < 100 ? LineKind.Charging : usb == "wired" ? LineKind.Plugged : LineKind.Battery;

    internal static Brush LineBrush(LineKind k) => k switch
    {
        LineKind.Charging => GapFrozen(Color.FromRgb(0xF0, 0xA0, 0x30)),  // amber
        LineKind.Plugged => GapFrozen(Color.FromRgb(0x45, 0xC4, 0x6B)),   // green
        _ => GapFrozen(Color.FromRgb(0x4C, 0x9B, 0xFF)),                   // blue
    };

    internal static string LineWord(LineKind k) => k switch
    {
        LineKind.Charging => L.T("Charging"),
        LineKind.Plugged => L.T("Plugged in, full"),
        _ => L.T("On battery"),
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

    /// <summary>The legend under a chart, two short rows: what a reading was, then why there were none. Every kind is
    /// listed from the start (owner: a user can't know a colour before seeing it); "no record" only when shown.</summary>
    internal static void FillLegend(StackPanel p, bool unknownShown, Brush fg)
    {
        p.Children.Clear();
        var lines = new[] { LineKind.Battery, LineKind.Charging, LineKind.Plugged }.Select(k => (LineBrush(k), LineWord(k)));
        var gaps = new[] { GapKind.Keyboard, GapKind.Sleep, GapKind.Off, GapKind.App }
            .Concat(unknownShown ? [GapKind.Unknown] : Array.Empty<GapKind>()).Select(k => (GapBrush(k), GapWord(k)));
        foreach (var row in new[] { lines, gaps })
        {
            var wp = new WrapPanel();
            foreach (var (b, w) in row)
            {
                var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 12, 0) };
                sp.Children.Add(new Border { Width = 12, Height = 3, CornerRadius = new CornerRadius(1.5), Background = b, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 1, 5, 0) });
                sp.Children.Add(new TextBlock { Text = w, FontSize = 11, Foreground = fg });
                wp.Children.Add(sp);
            }
            p.Children.Add(wp);
        }
    }
}
