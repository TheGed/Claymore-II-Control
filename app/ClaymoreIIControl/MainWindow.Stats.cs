using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace ClaymoreIIControl;

/// <summary>v1.23 (owner 2026-12-05: "a statistics page: how long the keyboard was on, on the dongle or the cable, …,
/// no typing data; written statistics on the battery page too; a Home card"). Everything comes from
/// battery-history.csv (one row per minute the keyboard answered: the cable / dongle column says which connection the
/// bridge used) and battery-events.csv (PC sleep / off, app closed). Shown on Device › Statistics, in the Summary card
/// on Device › Battery and in the Home card "Keyboard Usage".</summary>
public partial class MainWindow
{
    sealed record Usage(
        double OnToday, double On7, double On30, double Wired7, double Dongle7, double Wired30, double Dongle30,
        double[] DayWired, double[] DayDongle, DateTime[] Days, bool[] DayZero,
        int Charges30, TimeSpan AvgCharge, int Runs, TimeSpan AvgRun, TimeSpan LongestRun, double AvgDrain,
        DateTime? PcFrom, TimeSpan PcOn, TimeSpan PcAsleep, int Sleeps, int Shutdowns, TimeSpan KbAsleep, TimeSpan AppClosed);

    Usage? _usage;
    DateTime _usageAt = DateTime.MinValue;

    /// <summary>The numbers, worked out again at most every 5 minutes (or when forced).</summary>
    Usage GetUsage(bool force = false)
    {
        if (!force && _usage is not null && DateTime.UtcNow - _usageAt < TimeSpan.FromMinutes(5)) return _usage;
        _usageAt = DateTime.UtcNow;
        return _usage = ComputeUsage(ReadHistory(), DateTime.Now);
    }

    static Usage ComputeUsage(List<BhRow> rows, DateTime now)
    {
        // minutes on: one row per minute the keyboard answered (a restart can write the same minute twice)
        var seen = new HashSet<DateTime>();
        var mins = rows.Where(r => seen.Add(r.T)).ToList();
        // bridges before v1.9.8 (until 2026-11-24) kept writing the last reading while a dongle keyboard slept: drop
        // dongle rows from then that repeat the same reading 3+ times in a row (as BatteryLearn does), else those
        // nights count as "on"
        var stale = new DateTime(2026, 11, 25);
        bool Same(int a, int b) => b >= 0 && b < mins.Count && mins[a].Mv == mins[b].Mv && mins[a].Pct == mins[b].Pct && mins[a].Usb == mins[b].Usb;
        mins = mins.Where((r, i) =>
        {
            if (r.T >= stale || r.Usb == "wired") return true;
            int n = 1; for (int j = i - 1; Same(i, j); j--) n++; for (int j = i + 1; Same(i, j); j++) n++;
            return n < 3;
        }).ToList();
        DateTime d7 = now.AddDays(-7), d30 = now.AddDays(-30), today = now.Date;
        double Count(DateTime from, Func<BhRow, bool> f) => mins.Count(r => r.T >= from && f(r));
        bool Wired(BhRow r) => r.Usb == "wired";
        var days = Enumerable.Range(0, 14).Select(i => today.AddDays(i - 13)).ToArray();
        var dw = new double[14]; var dd = new double[14];
        foreach (var r in mins)
        {
            int i = (int)(r.T.Date - days[0]).TotalDays;
            if (i < 0 || i > 13) continue;
            if (Wired(r)) dw[i]++; else dd[i]++;
        }
        // v1.24 (spec C §5, review R07): a day without a single reading is "no readings", not 0 - it is a confirmed zero only
        // when the whole elapsed day is covered by recorded PC-asleep / PC-off stretches
        var zero = new bool[14];
        for (int i = 0; i < 14; i++)
        {
            if (dw[i] + dd[i] > 0 || days[i].AddDays(1) > now) continue;
            var parts = GapParts(days[i], days[i].AddDays(1));
            zero[i] = parts.Count > 0 && parts.All(p => p.K is GapKind.Sleep or GapKind.Off);
        }
        // charges: stretches with the charging flag below 100 % (breaks up to 15 minutes allowed), 5 minutes or more
        var charges = new List<(DateTime A, DateTime B)>();
        DateTime? ca = null; DateTime cb = default;
        foreach (var r in mins)
        {
            bool charging = r.State == 1 && r.Pct < 100;
            if (charging && ca is not null && r.T - cb <= TimeSpan.FromMinutes(15)) { cb = r.T; continue; }
            if (ca is not null) { charges.Add((ca.Value, cb)); ca = null; }
            if (charging) { ca = r.T; cb = r.T; }
        }
        if (ca is not null) charges.Add((ca.Value, cb));
        var ch30 = charges.Where(c => c.B >= d30 && c.B - c.A >= TimeSpan.FromMinutes(5)).ToList();
        // runs on battery (same rule as the Charges table): finished ones only
        var runs = new List<List<BhRow>>(); List<BhRow>? cur = null;
        foreach (var r in mins)
        {
            if (r.OnBattery) { cur ??= new(); cur.Add(r); }
            else if (cur is not null) { runs.Add(cur); cur = null; }
        }
        runs = runs.Where(r => r[^1].T - r[0].T >= TimeSpan.FromHours(1)).ToList();
        var lens = runs.Select(r => r[^1].T - r[0].T).ToList();
        var rates = runs.Select(AvgRate).Where(x => x > 0).ToList();
        // PC and sleep over the last 7 days, from the events (only since they were recorded)
        var ev = ReadEvents();
        DateTime? pcFrom = ev.Count > 0 ? (ev[0].T > d7 ? ev[0].T : d7) : null;
        TimeSpan on = default, asleep = default, kb = default, app = default; int sleeps = 0, offs = 0;
        if (pcFrom is DateTime pf)
        {
            foreach (var (f, t, k) in GapParts(pf, now))
            {
                var span = t - f;
                if (k == GapKind.Sleep) asleep += span;
                else if (k == GapKind.App) { app += span; on += span; }
                else if (k is GapKind.Keyboard or GapKind.Unknown) { kb += span; on += span; }
            }
            double awake = mins.Count(r => r.T >= pf);
            kb -= TimeSpan.FromMinutes(Math.Min(awake, kb.TotalMinutes));     // keyboard asleep = PC on and the app running, minus the minutes it answered
            DateTime last = DateTime.MinValue;
            foreach (var e in ev.Where(e => e.T >= pf))
            {
                if (e.E == "sleep" && e.T - last > TimeSpan.FromMinutes(2)) { sleeps++; last = e.T; }
                if (e.E == "shutdown") offs++;
            }
        }
        return new Usage(
            Count(today, _ => true), Count(d7, _ => true), Count(d30, _ => true),
            Count(d7, Wired), Count(d7, r => !Wired(r)), Count(d30, Wired), Count(d30, r => !Wired(r)),
            dw, dd, days, zero,
            ch30.Count, ch30.Count > 0 ? TimeSpan.FromMinutes(ch30.Average(c => (c.B - c.A).TotalMinutes)) : default,
            runs.Count, lens.Count > 0 ? TimeSpan.FromMinutes(lens.Average(l => l.TotalMinutes)) : default,
            lens.Count > 0 ? lens.Max() : default, rates.Count > 0 ? rates.Average() : 0,
            pcFrom, on, asleep, sleeps, offs, kb, app);
    }

    static string Mins(double m) => Span(TimeSpan.FromMinutes(m));

    // ---- Device › Statistics -------------------------------------------------------------------------------------------
    internal void StatsOpen() => Select("Device", "Stats");

    /// <summary>"—" for a period with no readings at all (R07: not the same as 0).</summary>
    static string MinsOrDash(double m) => m > 0 ? Mins(m) : "—";

    void FillStats(bool force)
    {
        var u = GetUsage(force);
        var dp = DevicePage;
        dp.StOnToday.Text = MinsOrDash(u.OnToday);
        dp.StOn7.Text = MinsOrDash(u.On7);
        dp.StOn30.Text = MinsOrDash(u.On30);
        dp.StOn7Avg.Text = u.On7 > 0 ? L.F($"{Mins(u.On7 / 7)} a day") : "";
        dp.StOn30Avg.Text = u.On30 > 0 ? L.F($"{Mins(u.On30 / 30)} a day") : "";
        DrawStatsDays();
        var muted = (Brush)(TryFindResource("MutedBrush") ?? Brushes.Gray);
        // legend: Dongle (solid), Cable (hatched), No readings (hollow, dashed), 0 min (a tick on the baseline)
        dp.StDaysLegend.Children.Clear();
        foreach (var (mark, word) in new (FrameworkElement, string)[]
                 { (UsageMark(false, 12, 10), L.T("Dongle")), (UsageMark(true, 12, 10), L.T("Cable")), (MissingMark(), L.T("No readings")), (ZeroMark(), L.T("0 min")) })
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 16, 0) };
            mark.Margin = new Thickness(0, 0, 6, 0); mark.VerticalAlignment = VerticalAlignment.Center;
            sp.Children.Add(mark);
            sp.Children.Add(new TextBlock { Text = word, FontSize = 12, Foreground = muted, VerticalAlignment = VerticalAlignment.Center });
            dp.StDaysLegend.Children.Add(sp);
        }
        // cable or dongle: one share rail per period, values in two columns under it
        dp.StShare.Children.Clear();
        foreach (var (label, wired, dongle) in new[] { (L.T("Last 7 days"), u.Wired7, u.Dongle7), (L.T("Last 30 days"), u.Wired30, u.Dongle30) })
        {
            double total = wired + dongle;
            dp.StShare.Children.Add(new TextBlock { Text = label, Foreground = muted, FontSize = 12, Height = 18, Margin = new Thickness(0, dp.StShare.Children.Count > 0 ? 12 : 0, 0, 4) });
            var bar = new Grid { Height = 8 };
            if (total > 0)
            {
                bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(dongle, GridUnitType.Star) });
                bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(wired, GridUnitType.Star) });
                var a = UsageMark(false, double.NaN, 8); var b = UsageMark(true, double.NaN, 8);
                a.HorizontalAlignment = b.HorizontalAlignment = HorizontalAlignment.Stretch;
                Grid.SetColumn(b, 1); bar.Children.Add(a); bar.Children.Add(b);
            }
            var bed = new Border { CornerRadius = new CornerRadius(2), ClipToBounds = true, Child = bar, Height = 8 };
            bed.SetResourceReference(Border.BackgroundProperty, "PlotBrush");
            dp.StShare.Children.Add(bed);
            var vals = new Grid { Height = 18, Margin = new Thickness(0, 6, 0, 0) };
            vals.ColumnDefinitions.Add(new ColumnDefinition()); vals.ColumnDefinitions.Add(new ColumnDefinition());
            if (total == 0) vals.Children.Add(new TextBlock { Text = L.T("No readings"), FontSize = 12, Foreground = muted });
            else
            {
                vals.Children.Add(new TextBlock { Text = L.F($"Dongle {Mins(dongle)} · {dongle / total:P0}"), FontSize = 12 });
                var cb = new TextBlock { Text = L.F($"Cable {Mins(wired)} · {wired / total:P0}"), FontSize = 12, HorizontalAlignment = HorizontalAlignment.Right };
                Grid.SetColumn(cb, 1); vals.Children.Add(cb);
            }
            dp.StShare.Children.Add(vals);
        }
        // v1.24 (review R08): "charging sessions" (Battery › Time on Battery is the other table)
        Rows(dp.StCharges, new (string, string)[]
        {
            (L.T("Sessions in 30 days"), u.Charges30.ToString()),
            (L.T("Average charging time"), u.Charges30 > 0 ? L.F($"about {Span(u.AvgCharge)}") : "—"),
            (L.T("Avg. time on battery"), u.Runs > 0 ? L.F($"about {Span(u.AvgRun)}") : "—"),
            (L.T("Longest on battery"), u.Runs > 0 ? Span(u.LongestRun) : "—"),
            (L.T("Average drain"), u.AvgDrain > 0 ? $"≈{u.AvgDrain:0.#}% / h" : "—"),
        });
        // PC and sleep (rows kept with "—" while nothing was recorded)
        bool pc = u.PcFrom is not null;
        Rows(dp.StPc, new (string, string)[]
        {
            (L.T("PC on"), pc ? Span(u.PcOn) : "—"),
            (L.T("PC asleep"), pc && u.Sleeps > 0 ? L.F($"{Span(u.PcAsleep)} · {u.Sleeps}×") : "—"),
            (L.T("Shutdowns"), pc ? u.Shutdowns.ToString() : "—"),
            (L.T("Keyboard asleep"), pc ? Span(u.KbAsleep) : "—"),
            (L.T("App closed"), pc && u.AppClosed > TimeSpan.Zero ? Span(u.AppClosed) : "—"),
        });
        if (dp.StPc.Children.Count > 6 && dp.StPc.Children[6] is TextBlock kbl)
            kbl.ToolTip = L.T("Estimated from gaps in battery readings while the PC was on and the background service was running.");
        dp.StPcHint.Text = u.PcFrom is DateTime pf && pf > DateTime.Now.AddDays(-7).AddMinutes(1) ? L.F($"Since {pf:d MMM HH:mm}")
            : u.PcFrom is null ? L.T("No PC events recorded") : L.T("Last 7 days");
        ShowStatsDetail();
    }

    /// <summary>Label / value rows (spec C: 26 px, a 1 px line between, labels muted, values right-aligned).</summary>
    void Rows(Grid g, (string Label, string Value)[] rows)
    {
        g.Children.Clear(); g.RowDefinitions.Clear(); g.ColumnDefinitions.Clear();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var muted = (Brush)(TryFindResource("MutedBrush") ?? Brushes.Gray);
        for (int i = 0; i < rows.Length; i++)
        {
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(26) });
            var l = new TextBlock { Text = rows[i].Label, Foreground = muted, Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            var v = new TextBlock { Text = rows[i].Value, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetRow(l, i); Grid.SetRow(v, i); Grid.SetColumn(v, 1);
            g.Children.Add(l); g.Children.Add(v);
            if (i < rows.Length - 1)
            {
                var line = new Border { Height = 1, VerticalAlignment = VerticalAlignment.Bottom };
                line.SetResourceReference(Border.BackgroundProperty, "LineBrush");
                Grid.SetRow(line, i); Grid.SetColumnSpan(line, 2); g.Children.Add(line);
            }
        }
    }

    // ---- the 14-day chart -----------------------------------------------------------------------------------------------
    // v1.24 (spec C §5): dongle = solid blue, cable = green with diagonal strokes (both on every usage mark), a day without
    // readings = a hollow dashed mark, a confirmed zero = a tick. A fixed detail row says what is pointed at or picked.
    int _stSel = 13;                 // the picked day (Today at rest)
    int _stSelPart;                  // 0 = the whole day, 1 = dongle, 2 = cable
    (int Day, int Part)? _stHover;

    /// <summary>1 px diagonal strokes rising to the right every 6 px, in the bed colour at 55 %.</summary>
    Brush Hatch()
    {
        var bed = ((SolidColorBrush)FindResource("PlotBrush")).Color;
        var tile = new DrawingGroup();
        tile.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, 0, 6, 6))));
        var pen = new Pen(new SolidColorBrush(Color.FromArgb(0x8C, bed.R, bed.G, bed.B)), 1);
        tile.Children.Add(new GeometryDrawing(null, pen, new LineGeometry(new Point(-1, 7), new Point(7, -1))));
        var b = new DrawingBrush(tile) { TileMode = TileMode.Tile, Viewport = new Rect(0, 0, 6, 6), ViewportUnits = BrushMappingMode.Absolute, Stretch = Stretch.None };
        b.Freeze();
        return b;
    }

    /// <summary>A usage swatch / rail part: blue (dongle) or green + hatch (cable).</summary>
    FrameworkElement UsageMark(bool cable, double w, double h)
    {
        var g = new Grid { Width = w, Height = h };
        g.Children.Add(new Border { Background = LineBrush(cable ? LineKind.Plugged : LineKind.Battery) });
        if (cable) g.Children.Add(new Border { Background = Hatch() });
        return g;
    }

    FrameworkElement MissingMark()
    {
        var c = new Canvas { Width = 12, Height = 10 };
        var muted = (Brush)FindResource("MutedBrush");
        c.Children.Add(new Rectangle { Width = 10, Height = 8, Stroke = muted, StrokeThickness = 1, StrokeDashArray = new DoubleCollection { 2, 2 } });
        c.Children.Add(new Line { X1 = 1, Y1 = 7, X2 = 9, Y2 = 1, Stroke = muted, StrokeThickness = 1 });
        Canvas.SetLeft(c.Children[0], 1); Canvas.SetTop(c.Children[0], 1);
        return c;
    }

    FrameworkElement ZeroMark() => new Border { Width = 10, Height = 2, Background = (Brush)FindResource("MutedBrush") };

    internal void DrawStatsDays()
    {
        var c = DevicePage.StDays;
        c.Children.Clear(); _stParts.Clear();
        if (_usage is not { } u) return;
        double w = c.ActualWidth, h = c.ActualHeight;
        if (w < 50 || h < 50) return;
        var muted = (Brush)FindResource("MutedBrush");
        var grid = (Brush)FindResource("PlotGridBrush");
        const double PadL = 46, PadR = 12, PadT = 10, PadB = 22;
        double pw = w - PadL - PadR, ph = h - PadT - PadB;
        double max = Enumerable.Range(0, 14).Max(i => u.DayWired[i] + u.DayDongle[i]) / 60.0;
        bool any = max > 0 || u.DayZero.Any(z => z);
        // y: the first step of 1, 2, 3, 4, 6, 8 h giving at most four intervals (at least two)
        double step = new[] { 1.0, 2, 3, 4, 6, 8 }.FirstOrDefault(st => Math.Ceiling(max / st) <= 4, 8);
        int n = Math.Max(2, (int)Math.Ceiling(max / step));
        double top = n * step;
        double Y(double minutes) => PadT + ph - minutes / 60 / top * ph;
        if (max > 0)
            for (int k = 0; k <= n; k++)
            {
                double y = Math.Round(Y(k * step * 60)) + 0.5;
                c.Children.Add(new Line { X1 = PadL, X2 = w - PadR, Y1 = y, Y2 = y, Stroke = k == 0 ? (Brush)FindResource("PlotBaseBrush") : grid, StrokeThickness = 1 });
                var tb = new TextBlock { Text = L.F($"{k * step:0} h"), FontSize = 11, Foreground = muted, Width = PadL - 8, TextAlignment = TextAlignment.Right };
                Canvas.SetLeft(tb, 0); Canvas.SetTop(tb, y - 8); c.Children.Add(tb);
            }
        else
        {
            var none = new TextBlock { Text = L.T("No readings in the last 14 days"), FontSize = 12, Foreground = muted };
            none.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Canvas.SetLeft(none, (w - none.DesiredSize.Width) / 2); Canvas.SetTop(none, PadT + ph / 2 - 10); c.Children.Add(none);
            c.Children.Add(new Line { X1 = PadL, X2 = w - PadR, Y1 = PadT + ph + 0.5, Y2 = PadT + ph + 0.5, Stroke = (Brush)FindResource("PlotBaseBrush"), StrokeThickness = 1 });
        }
        double slot = pw / 14, barW = Math.Min(32, slot * 0.6), baseY = PadT + ph;
        var text = (Brush)FindResource("TextBrush");
        var accent = ((SolidColorBrush)FindResource("AccentBrush")).Color;
        double lastLabelRight = double.MaxValue;
        for (int i = 13; i >= 0; i--)
        {
            int day = i;
            double sx = PadL + i * slot, x = sx + (slot - barW) / 2;
            double dg = u.DayDongle[i], wd = u.DayWired[i];
            // the picked day: an 8 % accent slot and a 2 px marker on the baseline
            bool picked = _stSel == i;
            if (picked && _stSelPart == 0)
            {
                var tint = new Rectangle { Width = slot - 2, Height = ph, Fill = new SolidColorBrush(Color.FromArgb(0x14, accent.R, accent.G, accent.B)) };
                Canvas.SetLeft(tint, sx + 1); Canvas.SetTop(tint, PadT); c.Children.Add(tint);
            }
            if (picked)
            {
                var m = new Rectangle { Width = barW, Height = 2, Fill = (Brush)FindResource("AccentMarkBrush") };
                Canvas.SetLeft(m, x); Canvas.SetTop(m, baseY + 1); c.Children.Add(m);
            }
            // the whole slot is the hit area for the day
            var hit = new Rectangle { Width = slot, Height = ph + PadB, Fill = Brushes.Transparent, Cursor = System.Windows.Input.Cursors.Hand };
            Canvas.SetLeft(hit, sx); Canvas.SetTop(hit, PadT);
            hit.MouseEnter += (_, _) => { _stHover = (day, 0); ShowStatsDetail(); PlaceStatsOutline(); };
            hit.MouseLeave += (_, _) => { _stHover = null; ShowStatsDetail(); PlaceStatsOutline(); };
            hit.MouseLeftButtonUp += (_, _) => { _stSel = day; _stSelPart = 0; DrawStatsDays(); ShowStatsDetail(); };
            c.Children.Add(hit);
            if (dg + wd <= 0)
            {
                if (u.DayZero[i]) { var z = ZeroMark(); Canvas.SetLeft(z, sx + slot / 2 - 5); Canvas.SetTop(z, baseY - 2); z.IsHitTestVisible = false; c.Children.Add(z); }
                else { var mm = MissingMark(); Canvas.SetLeft(mm, sx + slot / 2 - 6); Canvas.SetTop(mm, baseY - 10); mm.IsHitTestVisible = false; c.Children.Add(mm); }
            }
            void Part(double from, double len, bool cable, int part, bool topmost)
            {
                if (len <= 0) return;
                double y0 = Y(from + len), hh = Math.Max(1, Y(from) - y0);
                var shape = new Path
                {
                    Data = TopRounded(barW, hh, topmost ? 2 : 0), Fill = LineBrush(cable ? LineKind.Plugged : LineKind.Battery), Cursor = System.Windows.Input.Cursors.Hand,
                };
                Canvas.SetLeft(shape, x); Canvas.SetTop(shape, y0); c.Children.Add(shape);
                if (cable) { var ht = new Path { Data = TopRounded(barW, hh, topmost ? 2 : 0), Fill = Hatch(), IsHitTestVisible = false }; Canvas.SetLeft(ht, x); Canvas.SetTop(ht, y0); c.Children.Add(ht); }
                _stParts[(day, part)] = new Rect(x, y0, barW, hh);
                // hover moves one outline (no redraw: a redraw under the mouse would fire MouseEnter again)
                shape.MouseEnter += (_, _) => { _stHover = (day, part); ShowStatsDetail(); PlaceStatsOutline(); };
                shape.MouseLeave += (_, _) => { _stHover = null; ShowStatsDetail(); PlaceStatsOutline(); };
                shape.MouseLeftButtonUp += (_, e) => { e.Handled = true; _stSel = day; _stSelPart = part; DrawStatsDays(); ShowStatsDetail(); };
            }
            Part(0, dg, false, 1, wd <= 0);
            Part(dg, wd, true, 2, true);
            // x labels on alternate slots counting back from Today (Today always), thinned if they would touch
            if ((13 - i) % 2 == 0)
            {
                var tb = new TextBlock { Text = i == 13 ? L.T("Today") : u.Days[i].ToString("d MMM"), FontSize = 11, Foreground = muted };
                tb.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                double lx = Math.Clamp(sx + slot / 2 - tb.DesiredSize.Width / 2, PadL, w - tb.DesiredSize.Width);
                if (lx + tb.DesiredSize.Width + 12 <= lastLabelRight || i == 13)
                {
                    Canvas.SetLeft(tb, lx); Canvas.SetTop(tb, baseY + 5); c.Children.Add(tb);
                    lastLabelRight = lx;
                }
            }
        }
        _stOutline = new Rectangle { Stroke = text, StrokeThickness = 2, IsHitTestVisible = false, Visibility = Visibility.Collapsed };
        c.Children.Add(_stOutline);
        PlaceStatsOutline();
        DevicePage.StPrev.IsEnabled = _stSel > 0;
        DevicePage.StNext.IsEnabled = _stSel < 13;
    }

    readonly Dictionary<(int, int), Rect> _stParts = new();
    Rectangle? _stOutline;
    /// <summary>The 2 px outline (inset 1) on the pointed part, or the picked part when nothing is pointed at.</summary>
    void PlaceStatsOutline()
    {
        if (_stOutline is null) return;
        var (day, part) = _stHover ?? (_stSel, _stSelPart);
        if (part == 0 || !_stParts.TryGetValue((day, part), out var r)) { _stOutline.Visibility = Visibility.Collapsed; return; }
        _stOutline.Width = Math.Max(1, r.Width - 2); _stOutline.Height = Math.Max(1, r.Height - 2);
        Canvas.SetLeft(_stOutline, r.X + 1); Canvas.SetTop(_stOutline, r.Y + 1);
        _stOutline.Visibility = Visibility.Visible;
    }

    /// <summary>A w x h bar with only its top corners rounded (r), flat baseline and seam.</summary>
    static Geometry TopRounded(double w, double h, double r)
    {
        r = Math.Min(r, Math.Min(w / 2, h));
        var g = Geometry.Parse(FormattableString.Invariant($"M0,{h} V{r} Q0,0 {r},0 H{w - r} Q{w},0 {w},{r} V{h} Z"));
        g.Freeze();
        return g;
    }

    /// <summary>The fixed detail row: date | the pointed / picked part (or both parts) | the day's total.</summary>
    void ShowStatsDetail()
    {
        if (_usage is not { } u) return;
        var dp = DevicePage;
        var (day, part) = _stHover ?? (_stSel, _stSelPart);
        double dg = u.DayDongle[day], wd = u.DayWired[day];
        bool missing = dg + wd <= 0 && !u.DayZero[day];
        dp.StDetailDate.Text = day == 13 ? L.T("Today") : u.Days[day].ToString("d MMM");
        var sp = dp.StDetailPart;
        sp.Children.Clear();
        void Item(bool cable, double m)
        {
            var mark = UsageMark(cable, 12, 10); mark.Margin = new Thickness(0, 0, 6, 0); mark.VerticalAlignment = VerticalAlignment.Center;
            sp.Children.Add(mark);
            sp.Children.Add(new TextBlock { Text = (cable ? L.T("Cable") : L.T("Dongle")) + " ", VerticalAlignment = VerticalAlignment.Center });
            sp.Children.Add(new TextBlock { Text = Mins(m), FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) });
        }
        if (missing) sp.Children.Add(new TextBlock { Text = L.T("No readings"), Foreground = (Brush)FindResource("MutedBrush") });
        else if (part == 1) Item(false, dg);
        else if (part == 2) Item(true, wd);
        else { Item(false, dg); Item(true, wd); }
        dp.StDetailTotal.Text = missing ? L.T("Total —") : L.F($"Total {Mins(dg + wd)}");
        System.Windows.Automation.AutomationProperties.SetHelpText(dp.StPlot, dp.StDetailDate.Text + " · " + dp.StDetailTotal.Text);
    }

    /// <summary>Arrows / Left-Right step the picked day (whole-day mode) inside the 14 days.</summary>
    internal void StatsStep(int d)
    {
        _stSel = Math.Clamp(_stSel + d, 0, 13); _stSelPart = 0; _stHover = null;
        DrawStatsDays(); ShowStatsDetail();
    }

    internal void StatsKey(System.Windows.Input.KeyEventArgs e)
    {
        if (_usage is not { } u) return;
        switch (e.Key)
        {
            case System.Windows.Input.Key.Left: StatsStep(-1); break;
            case System.Windows.Input.Key.Right: StatsStep(1); break;
            case System.Windows.Input.Key.Home: StatsStep(-13); break;
            case System.Windows.Input.Key.End: StatsStep(13); break;
            case System.Windows.Input.Key.Up: if (u.DayWired[_stSel] > 0) { _stSelPart = 2; DrawStatsDays(); ShowStatsDetail(); } break;
            case System.Windows.Input.Key.Down: if (u.DayDongle[_stSel] > 0) { _stSelPart = 1; DrawStatsDays(); ShowStatsDetail(); } break;
            case System.Windows.Input.Key.Escape: _stSelPart = 0; DrawStatsDays(); ShowStatsDetail(); break;
            default: return;
        }
        e.Handled = true;
    }

    // ---- Device › Battery › Summary ------------------------------------------------------------------------------------
    void FillBatterySummary(bool force)
    {
        // v1.24 (spec C §6): four short rows, a label and a value each (no sentences)
        var u = GetUsage(force);
        double t7 = u.Wired7 + u.Dongle7;
        Rows(DevicePage.BhSummary, new (string, string)[]
        {
            (L.T("Today & 7 days"), u.On7 > 0 ? L.F($"{MinsOrDash(u.OnToday)} · {Mins(u.On7)} · {Mins(u.On7 / 7)}/day") : "—"),
            (L.T("Cable vs. dongle (7 days)"), t7 > 0 ? L.F($"Dongle {u.Dongle7 / t7:P0} · Cable {u.Wired7 / t7:P0}") : "—"),
            (L.T("Time on battery"), u.Runs > 0 ? L.F($"About {Span(u.AvgRun)} · Max {Span(u.LongestRun)}") : "—"),
            (L.T("Average charging time"), u.Charges30 > 0 ? L.F($"About {Span(u.AvgCharge)} · {u.Charges30} in 30 days") : "—"),
        });
        foreach (var r in DevicePage.BhSummary.RowDefinitions) r.Height = new GridLength(28);
    }

    // ---- Home › Keyboard Usage -----------------------------------------------------------------------------------------
    void UpdateHomeUsage()
    {
        if (!_homeCards.Any(c => c.Id == "usage")) return;
        var u = GetUsage();
        HP.HomeUsageToday.Text = u.OnToday > 0 ? L.F($"{Mins(u.OnToday)} today") : L.T("No readings today");
        HP.HomeUsageWeek.Text = u.On7 > 0 ? L.F($"{Mins(u.On7)} in 7 days") : "";
        double t = u.Wired7 + u.Dongle7;
        var g = HP.HomeUsageShare;
        g.Children.Clear(); g.ColumnDefinitions.Clear();
        if (t > 0)
        {
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(u.Dongle7, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(u.Wired7, GridUnitType.Star) });
            var a = UsageMark(false, double.NaN, 8); var b = UsageMark(true, double.NaN, 8); Grid.SetColumn(b, 1);
            g.Children.Add(a); g.Children.Add(b);
        }
        HP.HomeUsageShareText.Text = t > 0 ? L.F($"Dongle {u.Dongle7 / t:P0} · Cable {u.Wired7 / t:P0}") : "";
    }
}
