using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using ClaymoreIIControl.Services;

namespace ClaymoreIIControl;

/// <summary>v1.9.3 Device › Battery (user picked the mockup, 2026-11-18). The bridge writes battery-history.csv once a
/// minute while [battery] history = true ("time,percent,charging,mv,usb"; kept 90 days, no key data). This tab reads
/// it: "Now" (level, voltage, estimate, drop rate, time left), a voltage chart (24 h / 7 / 30 days, amber = charging,
/// blue = on battery) and one row per time the cable came out. The voltage meaning (12 01 [12..13]) is UNVERIFIED,
/// so every estimate says so.</summary>
public partial class MainWindow
{
    record BhRow(DateTime T, int Pct, int State, int Mv, string Usb)
    {
        public bool OnBattery => Usb == "dongle" && State != 1;
    }

    List<BhRow> _bhRows = new();
    DateTime _bhRead = DateTime.MinValue;

    bool OnDeviceBattery => _page == "Device" && OnTab("Battery");
    static string HistoryPath => System.IO.Path.Combine(System.IO.Path.GetDirectoryName(AppSettings.BridgeIniPath())!, "battery-history.csv");

    // v1.23 (optimisation): the file grows by one line a minute and holds up to 90 days (~130 000 lines, ~4.5 MB), and
    // Home, Device › Battery, the curve learner and the evening reminder all read it. The rows are kept here and only the
    // new lines are read on the next call; when the bridge rewrites the file (daily 90-day trim) its first line or size
    // changes and it is read again from the start (the trim keeps the header, so the oldest data row is compared too). Callers get their own copy (the learner runs on a worker thread).
    static readonly object _histLock = new();
    static readonly List<BhRow> _histRows = new();
    static long _histPos;
    static string _histFirst = "";

    static List<BhRow> ReadHistory()
    {
        lock (_histLock)
        {
            try
            {
                if (!File.Exists(HistoryPath)) { _histRows.Clear(); _histPos = 0; _histFirst = ""; return new(); }
                using var fs = new FileStream(HistoryPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                string first = "";
                using (var head = new StreamReader(fs, leaveOpen: true)) first = (head.ReadLine() ?? "") + "\n" + (head.ReadLine() ?? "");   // header + oldest row
                if (first != _histFirst || fs.Length < _histPos) { _histRows.Clear(); _histPos = 0; _histFirst = first; }
                fs.Position = _histPos;
                var buf = new byte[fs.Length - _histPos];
                int got = 0, n;
                while (got < buf.Length && (n = fs.Read(buf, got, buf.Length - got)) > 0) got += n;
                int end = got > 0 ? Array.LastIndexOf(buf, (byte)'\n', got - 1) : -1;   // only whole lines; a half-written one waits
                if (end >= 0)
                {
                    foreach (var line in System.Text.Encoding.UTF8.GetString(buf, 0, end + 1).Split('\n'))
                    {
                        var p = line.TrimEnd('\r').Split(',');
                        if (p.Length < 5 || !DateTime.TryParseExact(p[0], "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t)) continue;
                        if (!int.TryParse(p[1], out int pct) || !int.TryParse(p[2], out int st) || !int.TryParse(p[3], out int mv)) continue;
                        _histRows.Add(new BhRow(t, pct, st, mv, p[4].Trim()));
                    }
                    _histPos += end + 1;
                }
            }
            catch (IOException) { }
            return new List<BhRow>(_histRows);
        }
    }

    /// <summary>Called when the tab is shown and from RefreshStatus while it is open (the file is re-read at most once a minute).</summary>
    void UpdateBatteryHealth(BridgeStatus? s, bool force = false)
    {
        if (force && _page == "Device" && OnTab("Stats")) FillStats(true);      // v1.23 Device › Statistics (MainWindow.Stats.cs)
        if (!OnDeviceBattery) return;
        if (force || DateTime.UtcNow - _bhRead > TimeSpan.FromSeconds(60))
        {
            _bhRead = DateTime.UtcNow;
            _bhRows = ReadHistory();
            DrawBhChart();
            FillCharges();
            FillBatterySummary(force);
        }
        FillNow(s);
    }

    void FillNow(BridgeStatus? s)
    {
        bool known = s is { Reachable: true, Connected: true } && s.Battery >= 0;
        // v1.24 (spec B §4, R10): one big number - the keyboard's own %; the app's estimates are small and rounded
        BhBig.Text = known ? BatteryMath.ShownText(s) : "—";
        BhBig.ToolTip = known ? L.T("Battery level reported by the keyboard.") : null;
        System.Windows.Automation.AutomationProperties.SetName(BhBig, known ? L.F($"Keyboard reports {BatteryMath.Shown(s)}%") : L.T("Battery level unavailable"));
        string link = s is { Reachable: true, Connected: true } ? BatteryMath.LinkShort(s, true) : "";   // v1.25 (GPT plan): with the rating, also when no % is known
        bool charging = known && s!.BatteryState == 1;
        var run = CurrentRun();
        string state = s is null || !s.Reachable ? (StillConnecting ? L.T("Connecting…") : NotRunningText)
                     : !s.Connected ? L.T("Keyboard not connected") : BatteryMath.State(s) is { Length: > 0 } st ? st : L.T("Not reported");
        BhState.Text = state + (link.Length > 0 ? " · " + link : "");
        BhState.ToolTip = s is { Connected: true } ? BatteryMath.LinkDetail(s) : null;
        DevicePage.BhUnplugged.Text = known && run is not null && !charging && s!.Usb == "dongle" ? L.F($"Unplugged {run[0].T:d MMM, HH:mm}") : "";
        BhVolt.Text = known && s!.Mv > 0 ? $"{s.Mv / 1000.0:0.00} V" : "—";
        int est = known && !charging && s!.Mv > 0 ? BatteryMath.EstimateShown(s) : -1;
        BhEst.Text = est >= 0 ? RoundEstimate(est) : "—";
        BhEst.ToolTip = L.F($"Battery level estimated from voltage ({BatteryMath.CurveSource}), rounded to the nearest 5%. Only on battery.");
        double rate = run is null || charging ? 0 : DropRate(run);
        BhRate.Text = rate > 0 ? $"≈{rate:0.#}% / h" : "—";
        // time left from the learned model (awake time), else from the recent drop rate - rounded, never to the minute
        BhLeft.Text = est >= 0 && BatteryMath.TimeLeft(est) is TimeSpan tl ? RoundLeft(tl)
                    : rate > 0 && est > 0 ? RoundLeft(TimeSpan.FromHours(est / rate)) : "—";
        BhLeft.ToolTip = est >= 0 && BatteryMath.TimeLeft(est) is not null
            ? (BatteryMath.FullMinutes > 0 ? L.F($"Estimated use left on this charge, not counting sleep. From full to empty: ≈ {Span(TimeSpan.FromMinutes(BatteryMath.FullMinutes))} of use, based on battery history.") : null)
            : L.T("Estimated use left on this charge, not counting sleep. Based on recent use.");
    }

    /// <summary>v1.24 (R10): the voltage estimate to the nearest 5 % ("About 45%"), "Below 5%" / "Above 95%" at the ends.</summary>
    static string RoundEstimate(int est) => est < 3 ? L.T("Below 5%") : est >= 98 ? L.T("Above 95%")
        : L.F($"About {(int)Math.Round(est / 5.0, MidpointRounding.AwayFromZero) * 5}%");

    /// <summary>v1.24 (R10): time left - under 15 min, quarter hours below an hour, whole hours above ("About 1 d 3 h").</summary>
    static string RoundLeft(TimeSpan t, bool withLeft = false)
    {
        double m = t.TotalMinutes;
        int q = (int)Math.Round(m / 15, MidpointRounding.AwayFromZero) * 15, h = (int)Math.Round(m / 60, MidpointRounding.AwayFromZero);
        if (withLeft)   // v1.25 (owner): standing alone (sidebar) the time needs "left", as whole sentences per language
        {
            if (m < 15) return L.T("Under 15 min left");
            if (m < 60) return L.F($"About {q} min left");
            return h >= 24 ? L.F($"About {h / 24} d {h % 24} h left") : L.F($"About {h} h left");
        }
        if (m < 15) return L.T("Under 15 min");
        if (m < 60) return L.F($"About {q} min");
        return h >= 24 ? L.F($"About {h / 24} d {h % 24} h") : L.F($"About {h} h");
    }

    /// <summary>The rows of the battery run going on now (the last rows on the dongle, not charging), or null.</summary>
    List<BhRow>? CurrentRun()
    {
        if (_bhRows.Count == 0 || !_bhRows[^1].OnBattery || DateTime.Now - _bhRows[^1].T > TimeSpan.FromMinutes(10)) return null;
        int i = _bhRows.Count - 1;
        while (i > 0 && _bhRows[i - 1].OnBattery) i--;
        return _bhRows.GetRange(i, _bhRows.Count - i);
    }

    /// <summary>Estimated % per hour over the last 2 hours of a run (needs 30 minutes and a voltage).</summary>
    static double DropRate(List<BhRow> run)
    {
        var last = run[^1];
        var first = run.FirstOrDefault(r => last.T - r.T <= TimeSpan.FromHours(2) && r.Mv > 0);
        if (first is null || last.Mv <= 0) return 0;
        double h = (last.T - first.T).TotalHours;
        if (h < 0.5) return 0;
        // average a few readings at each end: the voltage jitters by ~0.03 V
        double a = run.Where(r => r.Mv > 0 && Math.Abs((r.T - first.T).TotalMinutes) <= 5).Average(r => BatteryMath.Estimate(r.Mv));
        double b = run.Where(r => r.Mv > 0 && (last.T - r.T).TotalMinutes <= 10).Average(r => BatteryMath.Estimate(r.Mv));
        double rate = (a - b) / h;
        return rate > 0.1 ? rate : 0;
    }

    static string Span(TimeSpan t) => t.TotalDays >= 1 ? L.F($"{(int)t.TotalDays} d {t.Hours} h")      // v1.22: "167 h 49 min" was cut off in the Charges table
        : t.TotalHours >= 1 ? L.F($"{(int)t.TotalHours} h {t.Minutes:00} min") : L.F($"{Math.Max(0, t.Minutes)} min");

    internal void BhRange_Changed(object sender, RoutedEventArgs e) { _bhViewFrom = _bhViewTo = null; if (BhChart is not null) DrawBhChart(); }

    // ---- v1.23 (owner: "30 days is hard to read: zoom with the wheel, and a button to go back") ------------------------
    DateTime? _bhViewFrom, _bhViewTo;
    double? _bhDragX; DateTime _bhDragFrom, _bhDragTo;

    (DateTime From, DateTime To) BhFull() { var to = DateTime.Now; return (to.AddDays(-BhDays), to); }

    /// <summary>The wheel zooms the time axis around the mouse (down to 30 minutes), up = closer.</summary>
    internal void BhChartWheel(double atX, int delta)
    {
        var (fFrom, fTo) = BhFull();
        DateTime from = _bhViewFrom ?? fFrom, to = _bhViewTo ?? fTo;
        double w = BhChart.ActualWidth;
        if (w < 60) return;
        double frac = Math.Clamp((atX - BhPadL) / (w - BhPadL - BhPadR), 0, 1);
        var at = from + (to - from) * frac;
        double span = (to - from).TotalMinutes * (delta > 0 ? 0.75 : 1 / 0.75);
        span = Math.Clamp(span, 30, (fTo - fFrom).TotalMinutes);
        var nf = at - TimeSpan.FromMinutes(span * frac);
        var nt = nf + TimeSpan.FromMinutes(span);
        if (nf < fFrom) { nt += fFrom - nf; nf = fFrom; }
        if (nt > fTo) { nf -= nt - fTo; nt = fTo; }
        bool whole = span >= (fTo - fFrom).TotalMinutes - 1;
        _bhViewFrom = whole ? null : nf; _bhViewTo = whole ? null : nt;
        DrawBhChart();
    }

    /// <summary>Dragging moves a zoomed chart sideways.</summary>
    internal void BhChartDrag(double? x)
    {
        if (x is null) { _bhDragX = null; return; }
        if (_bhViewFrom is null || _bhViewTo is null) return;
        if (_bhDragX is null) { _bhDragX = x; _bhDragFrom = _bhViewFrom.Value; _bhDragTo = _bhViewTo.Value; return; }
        var (fFrom, fTo) = BhFull();
        double w = BhChart.ActualWidth;
        if (Math.Abs(x.Value - _bhDragX.Value) < 4) return;           // spec C: a drag starts after 4 px, so a click stays a click
        var shift = TimeSpan.FromMinutes(-(x.Value - _bhDragX.Value) / (w - BhPadL - BhPadR) * (_bhDragTo - _bhDragFrom).TotalMinutes);
        var nf = _bhDragFrom + shift; var nt = _bhDragTo + shift;
        if (nf < fFrom) { nt += fFrom - nf; nf = fFrom; }
        if (nt > fTo) { nf -= nt - fTo; nt = fTo; }
        _bhViewFrom = nf; _bhViewTo = nt;
        DrawBhChart();
    }
    internal bool BhDragging => _bhDragX is not null;

    internal void BhZoomReset_Click(object sender, RoutedEventArgs e) { _bhViewFrom = _bhViewTo = null; DrawBhChart(); }
    internal void BhChart_SizeChanged(object sender, SizeChangedEventArgs e) => DrawBhChart();

    int BhDays => BhRange7.IsChecked == true ? 7 : BhRange30.IsChecked == true ? 30 : 1;

    // ---- v1.24 (GPT spec C §2-§4): History = Level + Voltage on one time axis ----------------------------------------
    // One plot style (bed, 1 px rules, 11 px labels, 2 px traces, a 6 px dot on the last reading), gaps found on the raw
    // minutes before any smoothing (> 10 min, flat dashed line at the last value, coloured + dashed by kind), and a fixed
    // detail row instead of a floating box. Both charts share the 24 h / 7 / 30 days view, the wheel zoom and the drag.
    const double BhPadL = 46, BhPadR = 12, BhPadT = 10;
    List<(double X, BhRow R, double YL, double YV, LineKind K)> _bhSamples = new();
    List<(double X1, double X2, DateTime A, DateTime B, GapKind K)> _bhGaps = new();
    Canvas? _bhProbeL, _bhProbeV;

    void DrawBhChart()
    {
        var cv = BhChart; var cl = DevicePage.BhLevel;
        cv.Children.Clear(); cl.Children.Clear(); _bhProbeL = _bhProbeV = null;
        double w = cv.ActualWidth, hv = cv.ActualHeight, hl = cl.ActualHeight;
        if (w < 50 || hv < 40 || hl < 40) return;
        var muted = (Brush)FindResource("MutedBrush");
        var grid = (Brush)FindResource("PlotGridBrush");
        var knock = (Brush)FindResource("PlotBrush");
        var (fullFrom, fullTo) = BhFull();
        DateTime from = _bhViewFrom ?? fullFrom, to = _bhViewTo ?? fullTo;
        DevicePage.BhZoomReset.IsEnabled = _bhViewFrom is not null;
        double X(DateTime t) => BhPadL + (t - from).TotalMinutes / (to - from).TotalMinutes * (w - BhPadL - BhPadR);
        // runs of readings, cut at gaps of more than 10 minutes on the raw minutes (before smoothing or thinning)
        // v1.24 owner (zoomed into a gap the chart went blank, and a gap at the view's edge wasn't drawn): the reading just
        // before and just after the view come along, so a line or gap that crosses an edge is drawn up to it (clipped)
        int i0 = _bhRows.FindLastIndex(r => r.T < from), i1 = _bhRows.FindIndex(r => r.T > to);
        var raw = _bhRows.Where(r => r.T >= from && r.T <= to).ToList();
        if (i0 >= 0) raw.Insert(0, _bhRows[i0]);
        if (i1 >= 0) raw.Add(_bhRows[i1]);
        var segs = new List<List<BhRow>>();
        foreach (var r in raw)
        {
            if (segs.Count == 0 || (r.T - segs[^1][^1].T).TotalMinutes > 10) segs.Add(new List<BhRow>());
            segs[^1].Add(r);
        }
        // in each run: the voltage as the median of 15 neighbours of the same state (it jitters ~0.03-0.05 V), then about
        // one point per 2 px, keeping the first and last reading
        int perPx = Math.Max(1, raw.Count / Math.Max(1, (int)(w / 2)));
        var runs = segs.Select(seg =>
        {
            var sm = seg.Select((r, i) =>
            {
                if (r.Mv <= 0) return r;
                var win = seg.Skip(Math.Max(0, i - 7)).Take(15).Where(q => q.State == r.State && q.Mv > 0).Select(q => q.Mv).OrderBy(v => v).ToList();
                return win.Count > 0 ? r with { Mv = win[win.Count / 2] } : r;
            }).ToList();
            return sm.Where((_, i) => i % perPx == 0 || i == sm.Count - 1).ToList();
        }).Where(x => x.Count > 0).ToList();
        var all = runs.SelectMany(x => x).ToList();
        bool none = all.Count == 0;
        // the scales follow the readings in view; with none in view (inside a gap) the two around it
        var inView = all.Where(r => r.T >= from && r.T <= to).ToList();
        if (inView.Count == 0) inView = all;
        // level bounds: 5-point multiples, at least 10 tall; voltage: 50 mV steps, at least 0.20 V
        int lo = 0, hi = 100;
        var lv = inView.Where(r => r.Pct >= 0).ToList();
        if (lv.Count > 0) { lo = Math.Max(0, lv.Min(r => r.Pct) / 5 * 5); hi = Math.Min(100, (lv.Max(r => r.Pct) + 4) / 5 * 5); if (hi - lo < 10) { if (lo + 10 <= 100) hi = lo + 10; else lo = hi - 10; } }
        double vmin = 3500, vmax = 4400;
        var vv = inView.Where(r => r.Mv > 0).ToList();
        if (vv.Count > 0)
        {
            vmin = Math.Max(3300, Math.Floor((vv.Min(r => r.Mv) - 20) / 50.0) * 50);
            vmax = Math.Min(5000, Math.Ceiling((vv.Max(r => r.Mv) + 20) / 50.0) * 50);   // v2.0.4: the keyboard's readings above 4.5 V are shown too
            if (vmax - vmin < 200) { double mid = (vmin + vmax) / 2; vmin = Math.Floor((mid - 100) / 50) * 50; vmax = vmin + 200; }
        }
        const double PadBL = 10, PadBV = 22;
        double YL(double p) => BhPadT + (hi - Math.Clamp(p, lo, hi)) / (hi - lo) * (hl - BhPadT - PadBL);
        double YV(double v) => BhPadT + (vmax - Math.Clamp(v, vmin, vmax)) / (vmax - vmin) * (hv - BhPadT - PadBV);
        void Label(Canvas c, string s, double y) { var tb = new TextBlock { Text = s, FontSize = 11, Foreground = muted, Width = BhPadL - 8, TextAlignment = TextAlignment.Right }; Canvas.SetLeft(tb, 0); Canvas.SetTop(tb, y - 8); c.Children.Add(tb); }
        void Rule(Canvas c, double y) { y = Math.Round(y) + 0.5; c.Children.Add(new Line { X1 = BhPadL, X2 = w - BhPadR, Y1 = y, Y2 = y, Stroke = grid, StrokeThickness = 1 }); }
        if (none)
        {
            foreach (var (c, hh) in new[] { (cl, hl), (cv, hv) })
            {
                var tb = new TextBlock { Text = BatHistory.IsChecked == true ? L.T("No battery readings") : L.T("Recording is off"), FontSize = 12, Foreground = muted };
                tb.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                Canvas.SetLeft(tb, (w - tb.DesiredSize.Width) / 2); Canvas.SetTop(tb, (hh - tb.DesiredSize.Height) / 2); c.Children.Add(tb);
            }
            DevicePage.BhLegend.Children.Clear();
            _bhSamples.Clear(); _bhGaps.Clear(); ShowBhDetail(null);
            return;
        }
        // rules + labels: the bounds and the multiples of 5 points / 50 mV between, at least 22 px apart
        double lastY = double.MaxValue;
        for (int p = lo; p <= hi; p += 5)
        {
            double y = YL(p);
            if (p != lo && p != hi && (lastY - y < 22 || y - YL(hi) < 22)) continue;
            Rule(cl, y); Label(cl, p + "%", y); lastY = y;
        }
        lastY = double.MaxValue;
        for (double v = vmin; v <= vmax + 1; v += 50)
        {
            double y = YV(v);
            if (v != vmin && Math.Abs(v - vmax) > 1 && (lastY - y < 22 || y - YV(vmax) < 22)) continue;
            Rule(cv, y); Label(cv, $"{v / 1000.0:0.00} V", y); lastY = y;
        }
        // the app's reference for full (4.35 V), a muted dashed guide where it is in range
        if (4350 >= vmin && 4350 <= vmax)
            cv.Children.Add(new Line { X1 = BhPadL, X2 = w - BhPadR, Y1 = YV(4350), Y2 = YV(4350), Stroke = muted, StrokeThickness = 1, StrokeDashArray = new DoubleCollection { 4, 4 },
                                       ToolTip = L.T("4.35 V is the app's full-charge reference, not a verified limit.") });
        // time labels: 5-7 on round steps, on the voltage chart only
        double spanH = (to - from).TotalHours;
        double stepH = new[] { 0.25, 0.5, 1, 2, 3, 4, 6, 8, 12, 24, 48, 120, 168, 240 }.FirstOrDefault(sh => spanH / sh <= 7, 240);
        DateTime tick = stepH < 24 ? from.Date.AddHours(Math.Ceiling((from - from.Date).TotalHours / stepH) * stepH) : from.Date.AddDays(1);
        bool multiDay = from.Date != to.Date;
        double lastRight = -1;
        for (; tick < to; tick = tick.AddHours(stepH))
        {
            string label = stepH >= 24 || (multiDay && tick.TimeOfDay == TimeSpan.Zero) ? tick.ToString("d MMM") : tick.ToString("HH:mm");
            var tb = new TextBlock { Text = label, FontSize = 11, Foreground = muted };
            tb.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double lx = Math.Clamp(X(tick) - tb.DesiredSize.Width / 2, BhPadL, w - tb.DesiredSize.Width);
            if (lx < lastRight + 12) continue;
            Canvas.SetLeft(tb, lx); Canvas.SetTop(tb, hv - PadBV + 5); cv.Children.Add(tb);
            lastRight = lx + tb.DesiredSize.Width;
        }
        // traces go on a layer clipped to the plot area (a reading outside the view may be one of their ends)
        Canvas Plot(Canvas c, double h)
        {
            var layer = new Canvas { Width = w, Height = h, Clip = new RectangleGeometry(new Rect(BhPadL - 5, 0, w - BhPadL - BhPadR + 10, h)) };
            c.Children.Add(layer);
            return layer;
        }
        var outL = cl; var outV = cv;
        cl = Plot(outL, hl); cv = Plot(outV, hv);
        // traces: per run, split where the kind of reading changes (the new colour starts at the new reading)
        var kinds = new List<GapKind>();
        _bhSamples = new(); _bhGaps = new();
        for (int ri = 0; ri < runs.Count; ri++)
        {
            var run = runs[ri];
            if (ri > 0)
            {
                var pa = runs[ri - 1][^1]; var pb = run[0];
                kinds.AddRange(DrawGap(cl, pa.T, pb.T, YL(pa.Pct), null, X));
                kinds.AddRange(DrawGap(cv, pa.T, pb.T, YV(pa.Mv > 0 ? pa.Mv : vmin), null, X));
                foreach (var (f, t, k) in GapParts(pa.T, pb.T)) _bhGaps.Add((X(f), X(t), f, t, k));
            }
            Polyline? pl = null, pv = null; LineKind cur = (LineKind)(-1);
            double runX0 = X(run[0].T);
            void Mark(LineKind k, double x0, double x1)
            {
                if (x1 - x0 < 28) return;
                double mx = (x0 + x1) / 2;
                var inside = _bhSamples.Where(q => q.X >= x0 - 0.5 && q.X <= x1 + 0.5).ToList();
                if (inside.Count == 0) return;
                var near = inside.MinBy(q => Math.Abs(q.X - mx));
                PutGlyph(cl, k, LineBrush(k), knock, near.X, near.YL);
                if (near.R.Mv > 0) PutGlyph(cv, k, LineBrush(k), knock, near.X, near.YV);
            }
            foreach (var r in run)
            {
                var k = LineOf(r.State, r.Pct, r.Usb);
                double x = X(r.T), yl = YL(r.Pct), yv = r.Mv > 0 ? YV(r.Mv) : double.NaN;
                if (pl is null || k != cur)
                {
                    if (pl is not null) Mark(cur, runX0, x);
                    var lastL = pl?.Points[^1]; var lastV = pv is { Points.Count: > 0 } ? pv.Points[^1] : (Point?)null;
                    pl = new Polyline { Stroke = LineBrush(k), StrokeThickness = 2, StrokeLineJoin = PenLineJoin.Miter };
                    pv = new Polyline { Stroke = LineBrush(k), StrokeThickness = 2, StrokeLineJoin = PenLineJoin.Round };
                    if (lastL is Point a) pl.Points.Add(a);
                    if (lastV is Point b) pv.Points.Add(b);
                    cl.Children.Add(pl); cv.Children.Add(pv); cur = k; runX0 = x;
                }
                if (pl.Points.Count > 0) pl.Points.Add(new Point(x, pl.Points[^1].Y));     // level: horizontal, then vertical
                pl.Points.Add(new Point(x, yl));
                if (!double.IsNaN(yv)) pv!.Points.Add(new Point(x, yv));                    // voltage: straight joins
                if (r.T >= from && r.T <= to) _bhSamples.Add((x, r, yl, yv, k));
            }
            Mark(cur, runX0, X(run[^1].T));
        }
        var last = all[^1];
        if (last.T <= to && (to - last.T).TotalMinutes > 10 && to >= DateTime.Now.AddMinutes(-1))
        {
            kinds.AddRange(DrawGap(cl, last.T, to, YL(last.Pct), null, X));
            kinds.AddRange(DrawGap(cv, last.T, to, YV(last.Mv > 0 ? last.Mv : vmin), null, X));
            foreach (var (f, t, k) in GapParts(last.T, to)) _bhGaps.Add((X(f), X(t), f, t, k));
        }
        // the dot on the last reading (never at the end of a gap)
        var lk = LineOf(last.State, last.Pct, last.Usb);
        foreach (var (c, y) in new[] { (cl, YL(last.Pct)), (cv, last.Mv > 0 ? YV(last.Mv) : double.NaN) })
            if (!double.IsNaN(y)) { var dot = ChartGlyph(LineKind.Battery, LineBrush(lk), knock); Canvas.SetLeft(dot, X(last.T)); Canvas.SetTop(dot, y); c.Children.Add(dot); }
        FillLegend(DevicePage.BhLegend, kinds.Contains(GapKind.Unknown), muted);
        ShowBhDetail(null);
    }

    /// <summary>Points at time x on both charts: a gap shows its interval + reason, otherwise the nearest reading of that run.</summary>
    internal void BhChartHover(Point? at)
    {
        var cl = DevicePage.BhLevel; var cv = BhChart;
        if (_bhProbeL is not null) cl.Children.Remove(_bhProbeL);
        if (_bhProbeV is not null) cv.Children.Remove(_bhProbeV);
        _bhProbeL = _bhProbeV = null;
        if (at is not Point p || _bhSamples.Count == 0 || p.X < BhPadL) { ShowBhDetail(null); return; }
        var gap = _bhGaps.FirstOrDefault(g => p.X > g.X1 && p.X < g.X2);
        double rx;
        if (gap.X2 > gap.X1) { rx = p.X; ShowBhDetail(gap); }
        else
        {
            var s = _bhSamples.MinBy(q => Math.Abs(q.X - p.X));
            rx = s.X; ShowBhDetail(s);
            _bhProbeL = Probe(cl, rx, s.YL); _bhProbeV = Probe(cv, rx, s.YV);
            return;
        }
        _bhProbeL = Probe(cl, rx, double.NaN); _bhProbeV = Probe(cv, rx, double.NaN);

        Canvas Probe(Canvas c, double x, double y)
        {
            var o = new Canvas { IsHitTestVisible = false };
            var rule = new Line { X1 = x, X2 = x, Y1 = BhPadT, Y2 = c.ActualHeight - 4, StrokeThickness = 1, Opacity = 0.65 };
            rule.SetResourceReference(Shape.StrokeProperty, "MutedBrush");
            o.Children.Add(rule);
            if (!double.IsNaN(y))
            {
                var ring = new Ellipse { Width = 8, Height = 8, StrokeThickness = 2 };
                ring.SetResourceReference(Shape.StrokeProperty, "TextBrush");
                Canvas.SetLeft(ring, x - 4); Canvas.SetTop(ring, y - 4); o.Children.Add(ring);
            }
            c.Children.Add(o);
            return o;
        }
    }

    static string BhWhen(DateTime t) => t.Date == DateTime.Today ? L.T("Today") + " " + t.ToString("HH:mm") : t.ToString("d MMM · HH:mm");

    /// <summary>The fixed detail row: a reading (time | kind | level · chart voltage) or a gap (interval | reason). null = the
    /// last reading in view (at rest).</summary>
    void ShowBhDetail(object? what)
    {
        var dp = DevicePage;
        dp.BhDetailWhat.Children.Clear();
        var muted = (Brush)FindResource("MutedBrush");
        void What(object kind, string word)
        {
            Brush ink = kind is LineKind lk ? LineBrush(lk) : GapBrush((GapKind)kind);
            var g = new Canvas { Width = 10, Height = 10, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
            PutGlyph(g, kind, ink, (Brush)FindResource("Surf2Brush"), 5, 5);
            dp.BhDetailWhat.Children.Add(g);
            dp.BhDetailWhat.Children.Add(new TextBlock { Text = word, FontSize = 12, VerticalAlignment = VerticalAlignment.Center });
        }
        if (what is null && _bhSamples.Count > 0) what = _bhSamples[^1];
        else if (what is null && _bhGaps.Count > 0)                      // zoomed into a gap: the gap the view sits in
        {
            double mid = BhChart.ActualWidth / 2;
            what = _bhGaps.OrderBy(g => mid >= g.X1 && mid <= g.X2 ? 0 : Math.Min(Math.Abs(mid - g.X1), Math.Abs(mid - g.X2))).First();
        }
        switch (what)
        {
            case ValueTuple<double, BhRow, double, double, LineKind> s:
                dp.BhDetailTime.Text = BhWhen(s.Item2.T);
                What(s.Item5, LineWord(s.Item5));
                dp.BhDetailValues.Text = (s.Item2.Pct >= 0 ? s.Item2.Pct + "%" : "—") + " · " + (s.Item2.Mv > 0 ? $"{s.Item2.Mv / 1000.0:0.00} V" : "—");
                dp.BhDetailValues.ToolTip = L.T("Battery level reported by the keyboard · smoothed voltage");
                break;
            case ValueTuple<double, double, DateTime, DateTime, GapKind> g:
                dp.BhDetailTime.Text = g.Item3.Date == g.Item4.Date ? $"{g.Item3:d MMM} · {g.Item3:HH:mm}–{g.Item4:HH:mm}" : $"{g.Item3:d MMM HH:mm} – {g.Item4:d MMM HH:mm}";
                What(g.Item5, GapWord(g.Item5) + " · " + L.T("No readings"));
                dp.BhDetailValues.Text = "";
                break;
            default:
                dp.BhDetailTime.Text = ""; dp.BhDetailValues.Text = "";
                break;
        }
    }

    /// <summary>One row per run on battery (dongle, not charging), newest first, at most 4 (v1.9.9: half-width card, no scrolling).</summary>
    void FillCharges()
    {
        var g = BhCharges;
        g.Children.Clear(); g.RowDefinitions.Clear(); g.ColumnDefinitions.Clear();
        var runs = new List<List<BhRow>>();
        List<BhRow>? cur = null;
        foreach (var r in _bhRows)
        {
            if (r.OnBattery) { cur ??= new(); cur.Add(r); }
            else if (cur is not null) { runs.Add(cur); cur = null; }
        }
        if (cur is not null) runs.Add(cur);
        runs = runs.Where(r => r[^1].T - r[0].T >= TimeSpan.FromMinutes(5)).ToList();
        if (runs.Count == 0) { BhChargesHint.Text = L.T("No time on battery recorded"); DevicePage.BhRunning.Text = ""; return; }
        bool running = CurrentRun() is not null;
        // v1.24 (spec B §11, C §6): "In progress" by the title, one short caption, fixed column fractions, 24 px rows
        DevicePage.BhRunning.Text = running ? L.T("In progress") : "";
        BhChargesHint.Text = L.T("One row per period on battery · Avg. drain is estimated");
        string[] heads = { L.T("Unplugged"), L.T("Duration"), L.T("Voltage"), L.T("Reported %"), L.T("Avg. drain") };
        foreach (var f in new[] { 24, 18, 22, 18, 18 }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(f, GridUnitType.Star) });
        var muted = (Brush)(TryFindResource("MutedBrush") ?? Brushes.Gray);
        void Cell(string s, int row, int col, bool head = false)
        {
            var tb = new TextBlock { Text = s, Margin = new Thickness(0, 0, 8, 0), TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center,
                                     HorizontalAlignment = col == 0 ? HorizontalAlignment.Left : HorizontalAlignment.Right, FontSize = head ? 12 : 13 };
            if (head) tb.Foreground = muted;
            Grid.SetRow(tb, row); Grid.SetColumn(tb, col); g.Children.Add(tb);
            if (col == 0 && row < 4)
            {
                var line = new Border { Height = 1, VerticalAlignment = VerticalAlignment.Bottom };
                line.SetResourceReference(Border.BackgroundProperty, "LineBrush");
                Grid.SetRow(line, row); Grid.SetColumnSpan(line, 5); g.Children.Add(line);
            }
        }
        g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(24) });
        for (int i = 0; i < heads.Length; i++) Cell(heads[i], 0, i, true);
        int row = 1;
        for (int k = runs.Count - 1; k >= 0 && row <= 4; k--, row++)
        {
            var run = runs[k];
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(24) });
            var a = run[0]; var b = run[^1];
            string day = a.T.Date == DateTime.Today ? L.T("Today") : a.T.Date == DateTime.Today.AddDays(-1) ? L.T("Yesterday") : a.T.ToString("d MMM");
            Cell($"{day} {a.T:HH:mm}", row, 0);
            Cell(Span(b.T - a.T), row, 1);
            Cell(a.Mv > 0 && b.Mv > 0 ? $"{a.Mv / 1000.0:0.00} → {b.Mv / 1000.0:0.00} V" : "—", row, 2);
            Cell($"{a.Pct} → {b.Pct}%", row, 3);
            double rate = AvgRate(run);
            Cell(rate > 0 ? $"≈{rate:0.#}% / h" : "—", row, 4);
        }
    }

    /// <summary>Estimated % per hour over a whole run (first and last 5 minutes averaged).</summary>
    static double AvgRate(List<BhRow> run)
    {
        var withV = run.Where(r => r.Mv > 0).ToList();
        if (withV.Count < 2) return 0;
        double h = (withV[^1].T - withV[0].T).TotalHours;
        if (h < 0.5) return 0;
        double a = withV.Where(r => (r.T - withV[0].T).TotalMinutes <= 5).Average(r => BatteryMath.Estimate(r.Mv));
        double b = withV.Where(r => (withV[^1].T - r.T).TotalMinutes <= 5).Average(r => BatteryMath.Estimate(r.Mv));
        double rate = (a - b) / h;
        return rate > 0.1 ? rate : 0;
    }

    internal void BatHistory_Click(object sender, RoutedEventArgs e)
    {
        Set("battery", "history", BatHistory.IsChecked == true ? "true" : "false");
        DrawBhChart();
    }

    internal void Unplug_Changed(object sender, RoutedEventArgs e)
    {
        if (sender is not RadioButton { Tag: string tag } || !int.TryParse(tag, out int v) || _app.UnplugAt == v) return;
        _app.UnplugAt = v;
        _fullTold = false;
        _app.Save();
        if (_last is not null) BatteryWatch(_last);
    }

    /// <summary>v1.9.3 Device › Overview › Firmware. ASUS's battery-longevity firmware (ROG forum, Dec 2023, edited
    /// Jul 2024) lists keyboard 30.93.04, dongle 2.00.04, numpad 2.00.03.</summary>
    void UpdateFirmware(BridgeStatus s)
    {
        // v1.9.4: the release button follows the bridge (also when the 30-minute limit took the keyboard back)
        var dp = DevicePage;
        dp.FwRelease.Content = s.Released ? L.T("Done — take the keyboard back") : L.T("Release the keyboard");
        dp.FwReleaseNote.Text = s.Released ? L.T("The app has stopped using the keyboard so ASUS's update tool can. Run the tool, then press Done. Otherwise the app takes it back after 30 minutes.") : "";
        if (s.Released) dp.FwHowTo.IsExpanded = true;
        if (!s.Reachable || !s.Connected) { FwText.Text = s.Released ? L.T("Ready for ASUS firmware update") : "—"; FwHint.Text = ""; return; }
        static string V(string v) => v.Length > 0 ? v : L.T("not known yet");
        // v1.25 (owner): an unplugged dongle no longer shows the version remembered from earlier
        FwText.Text = L.F($"Keyboard: {V(s.Firmware)} · Dongle: {(!s.DonglePresent ? L.T("plug it in to read") : s.DongleFirmware.Length > 0 ? s.DongleFirmware : s.Usb == "wired" ? L.T("unplug the cable to read") : L.T("not known yet"))} · Numpad: {(s.Side == "none" ? L.T("not attached") : V(s.NumpadFirmware))}");
        // v1.20: short on the line (fits at 1300 in every language), the reason in the tooltip
        FwText.ToolTip = s.DongleFirmware.Length == 0 && s.DonglePresent ? L.T("Use the keyboard wirelessly to check the dongle's firmware version.") : null;
        // v1.9.4 firmware check: compare with the built-in list of ASUS's latest versions (no live checks)
        var older = new List<string>();
        bool unknown = false;
        foreach (var (name, have, latest) in new[] { ("keyboard", s.Firmware, FirmwareInfo.Keyboard), ("dongle", s.DonglePresent ? s.DongleFirmware : "", FirmwareInfo.Dongle),
                                                     ("numpad", s.Side == "none" ? "" : s.NumpadFirmware, FirmwareInfo.Numpad) })
        {
            int? c = FirmwareInfo.Compare(have, latest);
            if (c is null) unknown = true; else if (c < 0) older.Add($"{name} {have} → {latest}");
        }
        // short enough not to wrap at the minimum width; the details are in the tooltip
        FwHint.Text = older.Count > 0
            ? L.T("Newer ASUS firmware for: ") + string.Join(", ", older.Select(o => o.Split(' ')[0])) + L.T(" (see below)")
            : (unknown ? L.T("Up to date for the versions reported") : L.T("Up to date")) + L.F($" (our list of {FirmwareInfo.CheckedOn})");
        FwHint.ToolTip = (older.Count > 0 ? string.Join("\n", older) + "\n" : "") +
            L.F($"Latest ASUS firmware versions this app knows about: keyboard {FirmwareInfo.Keyboard}, dongle {FirmwareInfo.Dongle}, numpad {FirmwareInfo.Numpad}. This list comes with the app and isn't checked online.");
    }

    internal void FwAsus_Click(object sender, RoutedEventArgs e)
    {
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(FirmwareInfo.AsusPage) { UseShellExecute = true }); }
        catch (Exception ex) { DevicePage.FwReleaseNote.Text = L.T("Couldn't open the page: ") + ex.Message; }
    }

    internal async void FwRelease_Click(object sender, RoutedEventArgs e)
    {
        bool release = _last is not { Released: true };
        string? r = await _bridge.CommandAsync(release ? "RELEASE 1" : "RELEASE 0");
        if (r is null) { DevicePage.FwReleaseNote.Text = L.T("The app's background service didn't respond."); return; }
        await RefreshStatus();
    }

    internal void OpenBatteryTab_Click(object sender, RoutedEventArgs e) => Select("Device", "Battery");
}
