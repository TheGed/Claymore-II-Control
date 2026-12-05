using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using ClaymoreIIControl.Services;
using Path = System.Windows.Shapes.Path;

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
    // v1.24 (GPT spec C §3, review R09): each kind also has its own dash pattern and glyph, so colour is never the only cue;
    // light themes use darker inks of the same hues.
    static bool ChartLight => ThemeManager.IsLight;
    internal static Brush GapBrush(GapKind k) => k switch
    {
        GapKind.Keyboard => GapFrozen(ChartLight ? Rgb(0x616976) : Rgb(0xB4BBC6)),   // grey: keyboard asleep / away
        GapKind.Sleep => GapFrozen(ChartLight ? Rgb(0x6740B1) : Rgb(0x9F7AEA)),      // violet: PC asleep
        GapKind.Off => GapFrozen(ChartLight ? Rgb(0xBC252B) : Rgb(0xE5484D)),        // red: PC off (owner)
        GapKind.App => GapFrozen(ChartLight ? Rgb(0x826400) : Rgb(0xF2D23C)),        // yellow: app closed (owner)
        _ => GapFrozen(ChartLight ? Rgb(0x666666) : Rgb(0x8B929E)),                  // no record
    };
    /// <summary>Dash lengths in DIP (spec C): divided by the 2 px stroke for WPF.</summary>
    static readonly Dictionary<GapKind, double[]> GapDash = new()
    {
        [GapKind.Keyboard] = new double[] { 6, 4 }, [GapKind.Sleep] = new double[] { 10, 4 }, [GapKind.Off] = new double[] { 2, 4 },
        [GapKind.App] = new double[] { 8, 3, 2, 3 }, [GapKind.Unknown] = new double[] { 2, 3, 2, 7 },
    };
    static DoubleCollection DashOf(GapKind k, double stroke) => new(GapDash[k].Select(d => d / stroke));

    internal enum LineKind { Battery, Charging, Plugged }

    /// <summary>What a reading was: on battery, charging, or plugged in and full. Owner: "plugged in, full" goes by the
    /// connection the bridge used (the usb column: "wired" = the cable to this PC), not only by the battery flag - on
    /// the dongle a reading is never "plugged in" (a wall charger at 100 % counts as on battery).</summary>
    internal static LineKind LineOf(int state, int pct, string usb)
        => state == 1 && pct < 100 ? LineKind.Charging : usb == "wired" ? LineKind.Plugged : LineKind.Battery;

    internal static Brush LineBrush(LineKind k) => k switch
    {
        LineKind.Charging => GapFrozen(ChartLight ? Rgb(0x9A5000) : Rgb(0xF0A030)),  // amber
        LineKind.Plugged => GapFrozen(ChartLight ? Rgb(0x20703A) : Rgb(0x45C46B)),   // green
        _ => GapFrozen(ChartLight ? Rgb(0x2164BD) : Rgb(0x4C9BFF)),                  // blue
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

    /// <summary>v1.24 (spec C §3): the 6 px glyph of a reading kind (filled circle / triangle / square) or a gap kind (open
    /// circle / open diamond / × / + / open square), centred on (0, 0) - placed with Canvas.Left/Top = centre.</summary>
    internal static Path ChartGlyph(object kind, Brush ink, Brush knock)
    {
        string d; bool fill;
        switch (kind)
        {
            case LineKind.Charging: d = "M0,-3 L3,2.5 L-3,2.5 Z"; fill = true; break;
            case LineKind.Plugged: d = "M-2.6,-2.6 H2.6 V2.6 H-2.6 Z"; fill = true; break;
            case LineKind: d = "M-3,0 A3,3 0 1 1 3,0 A3,3 0 1 1 -3,0 Z"; fill = true; break;
            case GapKind.Keyboard: d = "M-2.5,0 A2.5,2.5 0 1 1 2.5,0 A2.5,2.5 0 1 1 -2.5,0 Z"; fill = false; break;
            case GapKind.Sleep: d = "M0,-3 L3,0 L0,3 L-3,0 Z"; fill = false; break;
            case GapKind.Off: d = "M-2.5,-2.5 L2.5,2.5 M2.5,-2.5 L-2.5,2.5"; fill = false; break;
            case GapKind.App: d = "M0,-3 V3 M-3,0 H3"; fill = false; break;
            default: d = "M-2.5,-2.5 H2.5 V2.5 H-2.5 Z"; fill = false; break;
        }
        var g = Geometry.Parse(d); g.Freeze();
        // open glyphs get a filled knock-out of the bed colour, so a line under them doesn't run through
        return new Path { Data = g, Fill = fill ? ink : knock, Stroke = fill ? knock : ink, StrokeThickness = fill ? 1 : 1.25, IsHitTestVisible = false };
    }

    static void PutGlyph(Canvas c, object kind, Brush ink, Brush knock, double x, double y)
    {
        var p = ChartGlyph(kind, ink, knock);
        Canvas.SetLeft(p, x); Canvas.SetTop(p, y);
        c.Children.Add(p);
    }

    /// <summary>Draws a stretch without readings as flat lines at the last level, one colour + dash pattern per kind (the
    /// next reading starts its own line: no connector). A part too short for its dashes gets its glyph. Returns the kinds.</summary>
    internal IEnumerable<GapKind> DrawGap(Canvas c, DateTime a, DateTime b, double yA, double? yB, Func<DateTime, double> x)
    {
        var kinds = new List<GapKind>();
        var knock = (Brush)FindResource("PlotBrush");
        foreach (var (f, t, k) in GapParts(a, b))
        {
            double x1 = x(f), x2 = x(t);
            if (x2 - x1 < 0.5) continue;
            c.Children.Add(new Line { X1 = x1, X2 = x2, Y1 = yA, Y2 = yA, Stroke = GapBrush(k), StrokeThickness = 2, StrokeDashArray = DashOf(k, 2),
                                      StrokeStartLineCap = PenLineCap.Flat, StrokeEndLineCap = PenLineCap.Flat, StrokeDashCap = PenLineCap.Flat });
            if (x2 - x1 is >= 8 and < 20) PutGlyph(c, k, GapBrush(k), knock, (x1 + x2) / 2, yA);
            kinds.Add(k);
        }
        return kinds;
    }

    /// <summary>One legend key: a 26 x 14 swatch (a 26 px trace in the kind's dash, its glyph in the middle) + the word.</summary>
    StackPanel LegendKey(object kind, Brush fg)
    {
        Brush ink = kind is LineKind lk ? LineBrush(lk) : GapBrush((GapKind)kind);
        var sw = new Canvas { Width = 26, Height = 14, Margin = new Thickness(0, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center };
        var line = new Line { X1 = 0, X2 = 26, Y1 = 7, Y2 = 7, Stroke = ink, StrokeThickness = 2 };
        if (kind is GapKind gk) line.StrokeDashArray = DashOf(gk, 2);
        sw.Children.Add(line);
        PutGlyph(sw, kind, ink, (Brush)FindResource("SurfBrush"), 13, 7);
        var sp = new StackPanel { Orientation = Orientation.Horizontal };
        sp.Children.Add(sw);
        sp.Children.Add(new TextBlock { Text = kind is LineKind l2 ? LineWord(l2) : GapWord((GapKind)kind), FontSize = 12, Foreground = fg, VerticalAlignment = VerticalAlignment.Center });
        System.Windows.Automation.AutomationProperties.SetName(sp, ((TextBlock)sp.Children[1]).Text);
        return sp;
    }

    /// <summary>The legend under a chart. Every kind is listed from the start (owner: a user can't know a colour before seeing
    /// it); "no record" only when shown. v1.24 (spec C §3): Home = two columns of 15 px rows (On battery | Charging,
    /// Plugged in | -, Keyboard asleep | PC asleep, PC off | App closed, No record | -); Device = readings on row 1, gaps on
    /// row 2, "no record" on row 3 (18 px rows, all reserved).</summary>
    internal void FillLegend(Panel p, bool unknownShown, Brush fg, bool home = false)
    {
        p.Children.Clear();
        object?[][] rows = home
            ? new object?[][] { new object?[] { LineKind.Battery, LineKind.Charging }, new object?[] { LineKind.Plugged, null },
                                new object?[] { GapKind.Keyboard, GapKind.Sleep }, new object?[] { GapKind.Off, GapKind.App },
                                new object?[] { unknownShown ? GapKind.Unknown : null, null } }
            : new object?[][] { new object?[] { LineKind.Battery, LineKind.Charging, LineKind.Plugged },
                                new object?[] { GapKind.Keyboard, GapKind.Sleep, GapKind.Off, GapKind.App },
                                new object?[] { unknownShown ? GapKind.Unknown : null } };
        foreach (var row in rows)
        {
            var g = new Grid { Height = home ? 15 : 18 };
            if (home) { g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition()); }
            var wp = new StackPanel { Orientation = Orientation.Horizontal };
            if (!home) g.Children.Add(wp);
            for (int i = 0; i < row.Length; i++)
            {
                if (row[i] is not { } kind) continue;
                var key = LegendKey(kind, fg);
                if (home) { Grid.SetColumn(key, i); g.Children.Add(key); }
                else { key.Margin = new Thickness(0, 0, 12, 0); wp.Children.Add(key); }
            }
            p.Children.Add(g);
        }
    }
}
