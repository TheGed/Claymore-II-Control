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
        double[] DayWired, double[] DayDongle, DateTime[] Days,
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
            dw, dd, days,
            ch30.Count, ch30.Count > 0 ? TimeSpan.FromMinutes(ch30.Average(c => (c.B - c.A).TotalMinutes)) : default,
            runs.Count, lens.Count > 0 ? TimeSpan.FromMinutes(lens.Average(l => l.TotalMinutes)) : default,
            lens.Count > 0 ? lens.Max() : default, rates.Count > 0 ? rates.Average() : 0,
            pcFrom, on, asleep, sleeps, offs, kb, app);
    }

    static string Mins(double m) => Span(TimeSpan.FromMinutes(m));

    // ---- Device › Statistics -------------------------------------------------------------------------------------------
    internal void StatsOpen() => Select("Device", "Stats");

    void FillStats(bool force)
    {
        var u = GetUsage(force);
        var dp = DevicePage;
        dp.StOnToday.Text = Mins(u.OnToday);
        dp.StOn7.Text = Mins(u.On7);
        dp.StOn30.Text = Mins(u.On30);
        dp.StOn7Avg.Text = L.F($"{Mins(u.On7 / 7)} a day");
        dp.StOn30Avg.Text = L.F($"{Mins(u.On30 / 30)} a day");
        DrawStatsDays();
        var muted = (Brush)(TryFindResource("MutedBrush") ?? Brushes.Gray);
        dp.StDaysLegend.Children.Clear();
        foreach (var (b, w) in new[] { (LineBrush(LineKind.Battery), L.T("Dongle")), (LineBrush(LineKind.Plugged), L.T("Cable")) })
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 12, 0) };
            sp.Children.Add(new Border { Width = 10, Height = 10, CornerRadius = new CornerRadius(2), Background = b, Margin = new Thickness(0, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center });
            sp.Children.Add(new TextBlock { Text = w, FontSize = 11, Foreground = muted });
            dp.StDaysLegend.Children.Add(sp);
        }
        // cable or dongle: one share bar per period
        dp.StShare.Children.Clear();
        foreach (var (label, wired, dongle) in new[] { (L.T("Last 7 days"), u.Wired7, u.Dongle7), (L.T("Last 30 days"), u.Wired30, u.Dongle30) })
        {
            double total = wired + dongle;
            dp.StShare.Children.Add(new TextBlock { Text = label, Foreground = muted, FontSize = 12, Margin = new Thickness(0, dp.StShare.Children.Count > 0 ? 10 : 0, 0, 4) });
            var bar = new Grid { Height = 8 };
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(dongle, 0.001), GridUnitType.Star) });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(wired, 0.001), GridUnitType.Star) });
            var a = new Border { Background = LineBrush(LineKind.Battery), CornerRadius = new CornerRadius(4, 0, 0, 4) };
            var b = new Border { Background = LineBrush(LineKind.Plugged), CornerRadius = new CornerRadius(0, 4, 4, 0) };
            Grid.SetColumn(b, 1); bar.Children.Add(a); bar.Children.Add(b);
            if (total > 0)
            {
                Hover(a, new[] { a, b }, L.F($"{label}: dongle {Mins(dongle)} ({dongle / total:P0})"));
                Hover(b, new[] { a, b }, L.F($"{label}: cable {Mins(wired)} ({wired / total:P0})"));
            }
            var bed = new Border { CornerRadius = new CornerRadius(4), ClipToBounds = true, Child = bar };
            bed.SetResourceReference(Border.BackgroundProperty, "LineBrush");
            if (total == 0) bar.Visibility = Visibility.Hidden;
            dp.StShare.Children.Add(bed);
            dp.StShare.Children.Add(new TextBlock
            {
                Text = total == 0 ? L.T("No readings yet") : L.F($"Dongle {Mins(dongle)} ({dongle / total:P0}) · Cable {Mins(wired)} ({wired / total:P0})"),
                Margin = new Thickness(0, 4, 0, 0),
            });
        }
        // charges
        Rows(dp.StCharges, new (string, string)[]
        {
            (L.T("Charges in 30 days"), u.Charges30.ToString()),
            (L.T("A charge takes"), u.Charges30 > 0 ? L.F($"about {Span(u.AvgCharge)}") : "—"),
            (L.T("One charge lasts"), u.Runs > 0 ? L.F($"about {Span(u.AvgRun)}") : "—"),
            (L.T("Longest on one charge"), u.Runs > 0 ? Span(u.LongestRun) : "—"),
            (L.T("Average drain"), u.AvgDrain > 0 ? $"~{u.AvgDrain:0.#}% / h" : "—"),
        });
        // PC and sleep
        Rows(dp.StPc, u.PcFrom is null ? [] : new (string, string)[]
        {
            (L.T("PC on"), Span(u.PcOn)),
            (L.T("PC asleep"), u.Sleeps > 0 ? L.F($"{Span(u.PcAsleep)} ({u.Sleeps}×)") : "—"),
            (L.T("Shut downs"), u.Shutdowns.ToString()),
            (L.T("Keyboard asleep while the PC was on"), Span(u.KbAsleep)),
            (L.T("App closed"), u.AppClosed > TimeSpan.Zero ? Span(u.AppClosed) : "—"),
        });
        dp.StPcHint.Text = u.PcFrom is DateTime pf && pf > DateTime.Now.AddDays(-7).AddMinutes(1)
            ? L.F($"Recorded since {pf:d MMM HH:mm}.") : u.PcFrom is null ? L.T("Nothing recorded yet.") : "";
        dp.StPcHint.Visibility = dp.StPcHint.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Label / value rows in a two-column grid (labels muted).</summary>
    void Rows(Grid g, (string Label, string Value)[] rows)
    {
        g.Children.Clear(); g.RowDefinitions.Clear(); g.ColumnDefinitions.Clear();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var muted = (Brush)(TryFindResource("MutedBrush") ?? Brushes.Gray);
        for (int i = 0; i < rows.Length; i++)
        {
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var l = new TextBlock { Text = rows[i].Label, Foreground = muted, Margin = new Thickness(0, 3, 12, 3), TextTrimming = TextTrimming.CharacterEllipsis };
            var v = new TextBlock { Text = rows[i].Value, Margin = new Thickness(0, 3, 0, 3), HorizontalAlignment = HorizontalAlignment.Right };
            Grid.SetRow(l, i); Grid.SetRow(v, i); Grid.SetColumn(v, 1);
            g.Children.Add(l); g.Children.Add(v);
        }
    }

    /// <summary>14 days of keyboard-on time, one stacked bar a day (dongle below, cable on top).</summary>
    internal void DrawStatsDays()
    {
        var c = DevicePage.StDays;
        c.Children.Clear();
        if (_usage is not { } u) return;
        double w = c.ActualWidth, h = c.Height;
        if (w < 50) return;
        var muted = (Brush)(TryFindResource("MutedBrush") ?? Brushes.Gray);
        double max = Math.Max(60, Enumerable.Range(0, 14).Max(i => u.DayWired[i] + u.DayDongle[i]));
        double maxH = Math.Ceiling(max / 60);
        const double B = 16, T = 14;
        double colW = w / 14, barW = Math.Max(4, colW * 0.6);
        double Y(double m) => h - B - m / (maxH * 60) * (h - B - T);
        var top = new TextBlock { Text = L.F($"{maxH:0} h"), FontSize = 10, Foreground = muted };
        Canvas.SetLeft(top, 0); Canvas.SetTop(top, 0); c.Children.Add(top);
        c.Children.Add(new Line { X1 = 0, X2 = w, Y1 = Y(maxH * 60), Y2 = Y(maxH * 60), Stroke = Brushes.Gray, StrokeThickness = 0.5, Opacity = 0.35 });
        var parts = new List<FrameworkElement>();
        for (int i = 0; i < 14; i++)
        {
            double x = i * colW + (colW - barW) / 2;
            double dg = u.DayDongle[i], wd = u.DayWired[i];
            // v1.23 (owner): pointing at a part shows that part's own time (and the day's total); the part stays bright
            void Bar(double from, double len, Brush b, string what)
            {
                if (len <= 0) return;
                var r = new Rectangle { Width = barW, Height = Math.Max(1, Y(from) - Y(from + len)), Fill = b, RadiusX = 2, RadiusY = 2 };
                Hover(r, parts, $"{u.Days[i]:ddd d MMM} · {what} {Mins(len)}" + (dg > 0 && wd > 0 ? L.F($" · total {Mins(dg + wd)}") : ""));
                parts.Add(r);
                Canvas.SetLeft(r, x); Canvas.SetTop(r, Y(from + len)); c.Children.Add(r);
            }
            Bar(0, dg, LineBrush(LineKind.Battery), L.T("Dongle"));
            Bar(dg, wd, LineBrush(LineKind.Plugged), L.T("Cable"));
            if (i % 2 == 1 || i == 13)
            {
                var tb = new TextBlock { Text = i == 13 ? L.T("Today") : u.Days[i].ToString("d MMM"), FontSize = 10, Foreground = muted };
                tb.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                Canvas.SetLeft(tb, Math.Clamp(i * colW + colW / 2 - tb.DesiredSize.Width / 2, 0, w - tb.DesiredSize.Width)); Canvas.SetTop(tb, h - 13); c.Children.Add(tb);
            }
        }
    }

    /// <summary>v1.23 (owner): a chart part shows its value at once when pointed at, and the other parts of the same
    /// chart fade, so the pointed part stands out.</summary>
    static void Hover(FrameworkElement part, IEnumerable<FrameworkElement> group, string text)
    {
        part.ToolTip = text;
        ToolTipService.SetInitialShowDelay(part, 0);
        ToolTipService.SetBetweenShowDelay(part, 0);
        part.Cursor = Cursors.Hand;
        part.MouseEnter += (_, _) => { foreach (var o in group) o.Opacity = o == part ? 1 : 0.35; };
        part.MouseLeave += (_, _) => { foreach (var o in group) o.Opacity = 1; };
    }

    // ---- Device › Battery › Summary ------------------------------------------------------------------------------------
    void FillBatterySummary(bool force)
    {
        var u = GetUsage(force);
        var p = DevicePage.BhSummary;
        p.Children.Clear();
        double t7 = u.Wired7 + u.Dongle7;
        string[] lines =
        {
            L.F($"On {Mins(u.OnToday)} today, {Mins(u.On7)} in 7 days ({Mins(u.On7 / 7)} a day)"),
            t7 > 0 ? L.F($"Last 7 days: {u.Dongle7 / t7:P0} on the dongle, {u.Wired7 / t7:P0} on the cable") : L.T("No readings in the last 7 days"),
            u.Runs > 0 ? L.F($"One charge lasts about {Span(u.AvgRun)} (longest {Span(u.LongestRun)})") : L.T("No full run on battery recorded yet"),
            u.Charges30 > 0 ? L.F($"A charge takes about {Span(u.AvgCharge)} ({u.Charges30} in 30 days)") : L.T("No charge in the last 30 days"),
        };
        foreach (var s in lines)
            p.Children.Add(new TextBlock { Text = s, Margin = new Thickness(0, 1, 0, 1), TextTrimming = TextTrimming.CharacterEllipsis });
    }

    // ---- Home › Keyboard Usage -----------------------------------------------------------------------------------------
    void UpdateHomeUsage()
    {
        if (!_homeCards.Any(c => c.Id == "usage")) return;
        var u = GetUsage();
        HP.HomeUsageToday.Text = L.F($"{Mins(u.OnToday)} today");
        HP.HomeUsageWeek.Text = L.F($"{Mins(u.On7)} in 7 days · {Mins(u.On7 / 7)} a day");
        double t = u.Wired7 + u.Dongle7;
        var g = HP.HomeUsageShare;
        g.Children.Clear(); g.ColumnDefinitions.Clear();
        if (t > 0)
        {
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(u.Dongle7, 0.001), GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(u.Wired7, 0.001), GridUnitType.Star) });
            var b = new Border { Background = LineBrush(LineKind.Plugged) }; Grid.SetColumn(b, 1);
            g.Children.Add(new Border { Background = LineBrush(LineKind.Battery) }); g.Children.Add(b);
        }
        HP.HomeUsageShareText.Text = t > 0 ? L.F($"Dongle {u.Dongle7 / t:P0} · Cable {u.Wired7 / t:P0}") : L.T("No readings yet");
    }
}
