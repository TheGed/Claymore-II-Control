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
        if (!OnDeviceBattery) return;
        if (force || DateTime.UtcNow - _bhRead > TimeSpan.FromSeconds(60))
        {
            _bhRead = DateTime.UtcNow;
            _bhRows = ReadHistory();
            DrawBhChart();
            FillCharges();
        }
        FillNow(s);
    }

    void FillNow(BridgeStatus? s)
    {
        bool known = s is { Reachable: true, Connected: true } && s.Battery >= 0;
        BhBig.Text = known ? BatteryMath.ShownText(s) : "—";          // v1.9.8: the one battery number
        BhBig.ToolTip = known ? L.T("The keyboard's own battery level.") : null;
        string link = known ? BatteryMath.LinkShort(s!, false) : "";
        bool charging = known && s!.BatteryState == 1;
        var run = CurrentRun();
        string state = s is { Reachable: true, Connected: true } && BatteryMath.State(s) is { Length: > 0 } st ? st : L.T("Keyboard not connected");
        if (known && run is not null && !charging && s!.Usb == "dongle") state += L.F($" · unplugged {run[0].T:HH:mm} ({Span(DateTime.Now - run[0].T)} ago)");
        BhState.Text = state + (link.Length > 0 ? " · " + link : "");
        BhState.ToolTip = s is { Connected: true } ? BatteryMath.LinkDetail(s) : null;
        BhVolt.Text = known && s!.Mv > 0 ? $"{s.Mv / 1000.0:0.00} V" : "—";
        int est = known && !charging && s!.Mv > 0 ? BatteryMath.EstimateShown(s) : -1;
        BhEst.Text = est >= 0 ? BatteryMath.EstimateText(s) : "—";      // v1.9.11: the app's estimate, only here
        BhEst.ToolTip = L.F($"Estimated by the app from the voltage and how long each voltage lasted in use (curve: {BatteryMath.CurveSource}). Only on battery.");
        double rate = run is null || charging ? 0 : DropRate(run);
        BhRate.Text = rate > 0 ? $"~{rate:0.#}% / h" : "—";
        // v1.9.8: time left from the learned model (awake time; sleep costs almost nothing), else from the recent drop rate
        BhLeft.Text = est >= 0 && BatteryMath.TimeLeft(est) is TimeSpan tl ? L.F($"About {Span(tl)} awake")
                    : rate > 0 && est > 0 ? L.F($"About {Span(TimeSpan.FromHours(est / rate))}") : "—";
        BhLeft.ToolTip = BatteryMath.FullMinutes > 0 ? L.F($"Time the keyboard can still be in use (awake). Learned: full to empty ≈ {Span(TimeSpan.FromMinutes(BatteryMath.FullMinutes))} awake.") : null;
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

    internal void BhRange_Changed(object sender, RoutedEventArgs e) { if (BhChart is not null) DrawBhChart(); }
    internal void BhChart_SizeChanged(object sender, SizeChangedEventArgs e) => DrawBhChart();

    int BhDays => BhRange7.IsChecked == true ? 7 : BhRange30.IsChecked == true ? 30 : 1;

    void DrawBhChart()
    {
        var c = BhChart;
        c.Children.Clear();
        double w = c.ActualWidth, h = c.ActualHeight;
        if (w < 50 || h < 50) return;
        var muted = (Brush)(TryFindResource("MutedBrush") ?? Brushes.Gray);
        var line = (Brush)(TryFindResource("LineBrush") ?? Brushes.DimGray);
        var amber = new SolidColorBrush(Color.FromRgb(0xE7, 0xA5, 0x30));
        var blue = new SolidColorBrush(Color.FromRgb(0x5A, 0xA7, 0xFF));
        var green = new SolidColorBrush(Color.FromRgb(0x4C, 0xC2, 0x6A));
        DateTime to = DateTime.Now, from = to.AddDays(-BhDays);
        var raw = _bhRows.Where(r => r.T >= from && r.Mv > 0).ToList();
        // the reading jitters by ~0.03-0.05 V from minute to minute: draw the median of 15 neighbours (same state only; v1.23: was 7, the zoomed axis showed the jitter)
        var pts = raw.Select((r, i) =>
        {
            var win = raw.Skip(Math.Max(0, i - 7)).Take(15).Where(q => q.State == r.State).Select(q => q.Mv).OrderBy(v => v).ToList();
            return r with { Mv = win[win.Count / 2] };
        }).ToList();
        // downsample to about one point per 2 px
        int step = Math.Max(1, pts.Count / Math.Max(1, (int)(w / 2)));
        if (step > 1) pts = pts.Where((_, i) => i % step == 0).ToList();
        // v1.23 (owner: "a slow drain can't be seen"): the voltage axis spans what the readings in view used (50 mV steps,
        // at least 0.2 V tall) instead of a fixed 3.5-4.4 V
        double vmin = 3500, vmax = 4400;
        if (pts.Count > 0)
        {
            int lo = pts.Min(r => r.Mv), hi = pts.Max(r => r.Mv);
            vmin = Math.Max(3300, Math.Floor((lo - 20) / 50.0) * 50);
            vmax = Math.Min(4450, Math.Ceiling((hi + 20) / 50.0) * 50);
            if (vmax - vmin < 200) { double mid = (vmin + vmax) / 2; vmin = Math.Floor((mid - 100) / 50) * 50; vmax = vmin + 200; }
        }
        const double PadL = 46, B = 20, T = 6;
        double X(DateTime t) => PadL + (t - from).TotalMinutes / (to - from).TotalMinutes * (w - PadL - 4);
        double Y(double v) => T + (vmax - Math.Clamp(v, vmin, vmax)) / (vmax - vmin) * (h - T - B);
        void Text(string s, double x, double y) { var tb = new TextBlock { Text = s, FontSize = 11, Foreground = muted }; Canvas.SetLeft(tb, x); Canvas.SetTop(tb, y); c.Children.Add(tb); }
        int gstep = vmax - vmin <= 300 ? 50 : 100, lstep = vmax - vmin <= 300 ? 100 : 200;
        for (int v = (int)vmin; v <= vmax; v += gstep)
        {
            c.Children.Add(new Line { X1 = PadL, X2 = w - 4, Y1 = Y(v), Y2 = Y(v), Stroke = line, StrokeThickness = 1 });
            if (v % lstep == 0) Text($"{v / 1000.0:0.0#} V", 0, Y(v) - 8);
        }
        bool showFull = 4350 >= vmin && 4350 <= vmax;
        if (showFull)
            c.Children.Add(new Line { X1 = PadL, X2 = w - 4, Y1 = Y(4350), Y2 = Y(4350), Stroke = green, StrokeThickness = 1, StrokeDashArray = new DoubleCollection { 4, 4 } });
        // time ticks: every 4 h (24 h), every day (7 days), every 5 days (30 days)
        DateTime tick = BhDays == 1 ? from.Date.AddHours((from.Hour / 4 + 1) * 4) : from.Date.AddDays(1);
        var stepT = BhDays == 1 ? TimeSpan.FromHours(4) : TimeSpan.FromDays(BhDays == 7 ? 1 : 5);
        for (; tick < to; tick += stepT) Text(BhDays == 1 ? tick.ToString("HH:mm") : tick.ToString("d MMM"), X(tick) - 14, h - 16);
        // segments, coloured by state; a stretch without readings longer than 10 minutes is a flat line at the last
        // voltage, coloured by why there was none (v1.23, MainWindow.BatteryGaps.cs)
        Polyline? pl = null; int curState = -2;
        var kinds = new List<GapKind>();
        for (int i = 0; i < pts.Count; i++)
        {
            var r = pts[i];
            int st = r.State == 1 && r.Pct < 100 ? 1 : 0;   // v1.9.5: the flag stays on at 100 % (= on USB power), so 100 % counts as charged
            bool gap = i > 0 && r.T - pts[i - 1].T > TimeSpan.FromMinutes(10 * step);
            if (gap) kinds.AddRange(DrawGap(c, pts[i - 1].T, r.T, Y(pts[i - 1].Mv), Y(r.Mv), t => X(t)));
            if (pl is null || st != curState || gap)
            {
                var prev = pl is not null && !gap && i > 0 ? pts[i - 1] : null;
                pl = new Polyline { Stroke = st == 1 ? amber : blue, StrokeThickness = 2, StrokeLineJoin = PenLineJoin.Round };
                if (prev is not null) pl.Points.Add(new Point(X(prev.T), Y(prev.Mv)));
                c.Children.Add(pl); curState = st;
            }
            pl.Points.Add(new Point(X(r.T), Y(r.Mv)));
        }
        if (pts.Count > 0 && to - pts[^1].T > TimeSpan.FromMinutes(10)) kinds.AddRange(DrawGap(c, pts[^1].T, to, Y(pts[^1].Mv), null, t => X(t)));
        _bhPts = pts.Select(r => (X(r.T), Y(r.Mv), r)).ToList();
        _bhHover = null;
        BhChartHint.Text = pts.Count == 0
            ? (BatHistory.IsChecked == true ? L.T("No readings in this time yet. The background helper saves one a minute while the keyboard is connected.") : L.T("Recording is off."))
            : "";
        BhChartHint.Visibility = pts.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        var legend = new List<(Brush, string)> { (amber, L.T("Charging")), (blue, L.T("On battery or charged")) };
        if (showFull) legend.Add((green, L.T("4.35 V = charger's end")));
        DevicePage.BhLegend.Visibility = pts.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        FillLegend(DevicePage.BhLegend, pts.Count == 0 ? [] : legend.Concat(GapLegend(kinds)), muted);
    }

    // ---- v1.9.8 (user): pointing at the chart shows that reading ------------------------------------------------------
    List<(double X, double Y, BhRow R)> _bhPts = new();
    Canvas? _bhHover;

    internal void BhChartHover(Point? at)
    {
        var c = BhChart;
        if (_bhHover is not null) { c.Children.Remove(_bhHover); _bhHover = null; }
        if (at is not Point p || _bhPts.Count == 0) return;
        // nearest reading by time (x); nothing when the mouse is far from any line (a gap)
        var near = _bhPts.MinBy(q => Math.Abs(q.X - p.X));
        if (Math.Abs(near.X - p.X) > 12) return;
        var r = near.R;
        int pct = r.State == 1 ? r.Pct : BatteryMath.Estimate(r.Mv);
        string state = r.Usb == "wired" ? (r.State == 1 && r.Pct < 100 ? "charging" : L.T("on the cable")) : L.T("on battery");
        string day = r.T.Date == DateTime.Today ? L.T("Today") : r.T.Date == DateTime.Today.AddDays(-1) ? L.T("Yesterday") : r.T.ToString("ddd d MMM");
        var text = new TextBlock { FontSize = 12, LineHeight = 17 };
        text.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
        text.Inlines.Add(new System.Windows.Documents.Run($"{day} {r.T:HH:mm}") { FontWeight = FontWeights.Bold });
        text.Inlines.Add(new System.Windows.Documents.LineBreak());
        text.Inlines.Add(new System.Windows.Documents.Run($"{r.Mv / 1000.0:0.00} V · {(r.State == 1 ? "" : L.T("about "))}{pct}% · {state}"));
        text.Inlines.Add(new System.Windows.Documents.LineBreak());
        text.Inlines.Add(new System.Windows.Documents.Run(L.F($"Keyboard said {r.Pct}%")) { Foreground = (Brush)(TryFindResource("MutedBrush") ?? Brushes.Gray) });
        var box = new Border { Child = text, Padding = new Thickness(10, 6, 10, 6), CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1) };
        box.SetResourceReference(Border.BackgroundProperty, "SurfBrush");
        box.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
        var o = new Canvas { IsHitTestVisible = false };
        var accent = (Brush)(TryFindResource("AccentBrush") ?? Brushes.SteelBlue);
        o.Children.Add(new Line { X1 = near.X, X2 = near.X, Y1 = 0, Y2 = c.ActualHeight - 20, Stroke = accent, StrokeThickness = 1, StrokeDashArray = new DoubleCollection { 3, 3 } });
        var dot = new Ellipse { Width = 8, Height = 8, Fill = accent };
        Canvas.SetLeft(dot, near.X - 4); Canvas.SetTop(dot, near.Y - 4); o.Children.Add(dot);
        box.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double bw = box.DesiredSize.Width, bh = box.DesiredSize.Height;
        double bx = near.X + 12 + bw > c.ActualWidth ? near.X - 12 - bw : near.X + 12;
        double by = Math.Clamp(near.Y - bh / 2, 0, Math.Max(0, c.ActualHeight - 20 - bh));
        Canvas.SetLeft(box, Math.Max(0, bx)); Canvas.SetTop(box, by); o.Children.Add(box);
        c.Children.Add(o);
        _bhHover = o;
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
        if (runs.Count == 0) { BhChargesHint.Text = L.T("No time on battery recorded yet. One row appears each time the cable comes out."); return; }
        bool running = CurrentRun() is not null;
        // v1.22: "(running)" next to the time was cut off in the narrow column; the hint says it instead
        BhChargesHint.Text = running
            ? L.T("One row per time on battery, newest 4; the top one is still running. Average = estimated % per hour (unverified)")
            : L.T("One row per time on battery, newest 4. Average = estimated % per hour (unverified)");
        string[] heads = { L.T("Unplugged"), L.T("Ran for"), L.T("Voltage"), L.T("Keyboard"), L.T("Average") };
        foreach (var _ in heads) g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var muted = (Brush)(TryFindResource("MutedBrush") ?? Brushes.Gray);
        void Cell(string s, int row, int col, bool head = false)
        {
            var tb = new TextBlock { Text = s, Margin = new Thickness(0, 3, 8, 3), TextTrimming = TextTrimming.CharacterEllipsis };
            if (head) tb.Foreground = muted;
            Grid.SetRow(tb, row); Grid.SetColumn(tb, col); g.Children.Add(tb);
        }
        g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        for (int i = 0; i < heads.Length; i++) Cell(heads[i], 0, i, true);
        int row = 1;
        for (int k = runs.Count - 1; k >= 0 && row <= 4; k--, row++)
        {
            var run = runs[k];
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var a = run[0]; var b = run[^1];
            string day = a.T.Date == DateTime.Today ? L.T("Today") : a.T.Date == DateTime.Today.AddDays(-1) ? L.T("Yesterday") : a.T.ToString("d MMM");
            Cell($"{day} {a.T:HH:mm}", row, 0);
            Cell(Span(b.T - a.T), row, 1);
            Cell(a.Mv > 0 && b.Mv > 0 ? $"{a.Mv / 1000.0:0.00} → {b.Mv / 1000.0:0.00} V" : "—", row, 2);
            Cell($"{a.Pct} → {b.Pct}%", row, 3);
            double rate = AvgRate(run);
            Cell(rate > 0 ? $"~{rate:0.#}% / h" : "—", row, 4);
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
        dp.FwReleaseNote.Text = s.Released ? L.T("Released: the app isn't using the keyboard now. Run ASUS's tool, then press Done (it comes back by itself after 30 minutes).") : "";
        if (s.Released) dp.FwHowTo.IsExpanded = true;
        if (!s.Reachable || !s.Connected) { FwText.Text = s.Released ? L.T("Released for a firmware update") : "—"; FwHint.Text = ""; return; }
        static string V(string v) => v.Length > 0 ? v : L.T("not known yet");
        FwText.Text = L.F($"Keyboard {V(s.Firmware)} · Dongle {(s.DongleFirmware.Length > 0 ? s.DongleFirmware : (s.DonglePresent ? L.T("not known yet") : L.T("plug it in to read")))} · Numpad {(s.Side == "none" ? L.T("not attached") : V(s.NumpadFirmware))}");
        // v1.20: short on the line (fits at 1300 in every language), the reason in the tooltip
        FwText.ToolTip = s.DongleFirmware.Length == 0 && s.DonglePresent ? L.T("The dongle's version is read once the keyboard has been used wirelessly.") : null;
        // v1.9.4 firmware check: compare with the built-in list of ASUS's latest versions (no live checks)
        var older = new List<string>();
        bool unknown = false;
        foreach (var (name, have, latest) in new[] { ("keyboard", s.Firmware, FirmwareInfo.Keyboard), ("dongle", s.DongleFirmware, FirmwareInfo.Dongle),
                                                     ("numpad", s.Side == "none" ? "" : s.NumpadFirmware, FirmwareInfo.Numpad) })
        {
            int? c = FirmwareInfo.Compare(have, latest);
            if (c is null) unknown = true; else if (c < 0) older.Add($"{name} {have} → {latest}");
        }
        // short enough not to wrap at the minimum width; the details are in the tooltip
        FwHint.Text = older.Count > 0
            ? L.T("Newer ASUS firmware for: ") + string.Join(", ", older.Select(o => o.Split(' ')[0])) + L.T(" (see below)")
            : (unknown ? L.T("Up to date, as far as reported") : L.T("Up to date")) + L.F($" (our list of {FirmwareInfo.CheckedOn})");
        FwHint.ToolTip = (older.Count > 0 ? string.Join("\n", older) + "\n" : "") +
            L.F($"Latest known from ASUS: keyboard {FirmwareInfo.Keyboard}, dongle {FirmwareInfo.Dongle}, numpad {FirmwareInfo.Numpad} (built into this app version, no online check).");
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
        if (r is null) { DevicePage.FwReleaseNote.Text = L.T("The background helper didn't answer."); return; }
        await RefreshStatus();
    }

    internal void OpenBatteryTab_Click(object sender, RoutedEventArgs e) => Select("Device", "Battery");
}
