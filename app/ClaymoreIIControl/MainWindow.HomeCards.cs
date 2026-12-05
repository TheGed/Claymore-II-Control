using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Automation;

namespace ClaymoreIIControl;

/// <summary>v1.9.11 Home cards (user, 2026-11-26: "trim Status + add cards"): Battery history (the keyboard's % over the
/// last 24 hours, from battery-history.csv) and Macros (active macro set, changed keys, on / off).</summary>
public partial class MainWindow
{
    List<(DateTime T, int Pct, LineKind K)> _homeHist = new();
    DateTime _homeHistRead = DateTime.MinValue;
    bool _homeHistHooked;

    // v1.9.11 (user: "home card titles should go to their tabs, and it should be easy to notice"): a card's title is a
    // link - a › after it, hand cursor, accent colour + underline on hover, tooltip naming the page. Not while editing Home.
    static readonly Dictionary<string, (string Page, string? Tab, string Name)> HomeTitleTargets = new()
    {
        ["control"] = ("Profiles", null, L.T("Profiles")), ["profiles"] = ("Profiles", null, L.T("Profiles")),
        ["look"] = ("Lighting", "Looks", L.T("Lighting › Effects")), ["battery"] = ("Device", "Battery", L.T("Device › Battery")),
        ["history"] = ("Device", "Battery", L.T("Device › Battery")), ["usage"] = ("Device", "Stats", L.T("Device › Statistics")), ["focus"] = ("Focus", "Timer", L.T("Focus")),
        ["macros"] = ("Macros", "Keys", L.T("Macros & Wheel")), ["quick"] = ("Lighting", null, L.T("Lighting")),
    };
    bool _homeTitlesHooked;
    void HookHomeTitles()
    {
        if (_homeTitlesHooked) return;
        _homeTitlesHooked = true;
        var title = (Style)FindResource("SectionTitle");
        foreach (var (id, card) in HomeCardMap())
        {
            if (!HomeTitleTargets.TryGetValue(id, out var to)) continue;
            var tb = FindTitle(card, title);
            if (tb is null) continue;
            var arrow = new System.Windows.Documents.Run("  ›") { Foreground = Brushes.Gray };
            tb.Inlines.Add(arrow);
            tb.Cursor = System.Windows.Input.Cursors.Hand;
            tb.ToolTip = L.T("Open ") + to.Name;
            AutomationProperties.SetName(tb, tb.Text.Replace("  ›", "") + L.T(" - open ") + to.Name);
            tb.MouseEnter += (_, _) => { if (_homeEdit) return; tb.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush"); tb.TextDecorations = TextDecorations.Underline; };
            tb.MouseLeave += (_, _) => { tb.ClearValue(TextBlock.ForegroundProperty); tb.TextDecorations = null; };
            tb.MouseLeftButtonUp += (_, e) => { if (_homeEdit) return; e.Handled = true; Select(to.Page, to.Tab); };
        }
    }
    static TextBlock? FindTitle(DependencyObject root, Style title)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var c = VisualTreeHelper.GetChild(root, i);
            if (c is TextBlock t && t.Style == title) return t;
            if (FindTitle(c, title) is TextBlock f) return f;
        }
        // not yet in the visual tree: walk the logical tree
        foreach (var c in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
        {
            if (c is TextBlock t && t.Style == title) return t;
            if (FindTitle(c, title) is TextBlock f) return f;
        }
        return null;
    }

    void UpdateHomeMacros()
    {
        string set = Get("macros", "set", "Default") is { Length: > 0 } ms ? ms : "Default";
        int n = KeysIni().Entries("keys").Count();
        bool on = (_ini.Get("macros", "enabled") ?? "true") is "true" or "1";
        HP.HomeMacroSet.Text = set;
        HP.HomeMacroCount.Text = (n == 0 ? L.T("No keys changed") : n == 1 ? L.T("1 key changed") : L.F($"{n} keys changed")) + (on ? "" : L.T(" · off"));
        HP.HomeMacrosOn.IsChecked = on;
    }

    internal void HomeMacrosOn(bool on) { TrayWrite(("macros", "enabled", on ? "true" : "false")); UpdateHomeCards(); }
    internal void HomeMacros_Click(object sender, RoutedEventArgs e) => Select("Macros");

    /// <summary>Reads the history at most every 5 minutes (the file grows by one line a minute) and redraws.</summary>
    void UpdateHomeHistory()
    {
        UpdateHomeUsage();
        if (!_homeCards.Any(c => c.Id == "history")) return;
        if (!_homeHistHooked) { _homeHistHooked = true; HP.HomeHistCanvas.SizeChanged += (_, _) => DrawHomeHistory(); }
        if ((DateTime.Now - _homeHistRead).TotalMinutes >= 5)
        {
            _homeHistRead = DateTime.Now;
            var from = DateTime.Now.AddHours(-24);
            _homeHist = ReadHistory().Where(r => r.T >= from && r.Pct >= 0).Select(r => (r.T, r.Pct, LineOf(r.State, r.Pct, r.Usb))).ToList();
        }
        DrawHomeHistory();
    }

    void DrawHomeHistory()
    {
        var c = HP.HomeHistCanvas;
        c.Children.Clear();
        double w = c.ActualWidth, h = c.Height;
        if (w < 10) return;
        var muted = (Brush)(TryFindResource("MutedBrush") ?? Brushes.Gray);
        if (_homeHist.Count < 1)
        {
            // v1.24 (spec C §4): an empty range = the bed and one centred line, no dummy axes
            var none = new TextBlock { Text = L.T("No battery readings"), FontSize = 12, Foreground = muted };
            none.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Canvas.SetLeft(none, (w - none.DesiredSize.Width) / 2); Canvas.SetTop(none, (h - none.DesiredSize.Height) / 2); c.Children.Add(none);
            HP.HomeHistNow.Text = "";
            HP.HomeHistHint.Text = "";
            HP.HomeHistLegend.Children.Clear();
            return;
        }
        // v1.24 (GPT spec C §2): one plot style - insets top 10, right 12, bottom 22 (x labels), left 38; 1 px rules
        // behind the data, 11 px axis labels, a 2 px step trace and a 6 px dot on the last reading
        const double PadL = 38, PadR = 12, PadT = 10, PadB = 22;
        // the level axis spans what the day used (5 % steps, at least 10 % tall)
        int pmin = _homeHist.Min(r => r.Pct), pmax = _homeHist.Max(r => r.Pct);
        int lo = Math.Max(0, pmin / 5 * 5), hi = Math.Min(100, (pmax + 4) / 5 * 5);
        if (hi - lo < 10) { if (lo + 10 <= 100) hi = lo + 10; else lo = hi - 10; }
        var start = DateTime.Now.AddHours(-24);
        double X(DateTime t) => PadL + Math.Clamp((t - start).TotalHours / 24, 0, 1) * (w - PadL - PadR);
        double Y(int p) => PadT + (1 - (p - lo) / (double)(hi - lo)) * (h - PadT - PadB);
        var grid = (Brush)FindResource("PlotGridBrush");
        foreach (int g in new[] { lo, hi })
        {
            double y = Math.Round(Y(g)) + 0.5;
            c.Children.Add(new Line { X1 = PadL, X2 = w - PadR, Y1 = y, Y2 = y, Stroke = grid, StrokeThickness = 1 });
            var tb = new TextBlock { Text = g + "%", FontSize = 11, Foreground = muted, Width = PadL - 8, TextAlignment = TextAlignment.Right };
            Canvas.SetLeft(tb, 0); Canvas.SetTop(tb, y - 8); c.Children.Add(tb);
        }
        foreach (var (t, label) in new[] { (start, start.ToString("HH:mm")), (DateTime.Now, L.T("Now")) })
        {
            var tb = new TextBlock { Text = label, FontSize = 11, Foreground = muted };
            tb.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Canvas.SetLeft(tb, Math.Clamp(X(t) - tb.DesiredSize.Width / 2, PadL, w - tb.DesiredSize.Width)); Canvas.SetTop(tb, h - PadB + 5); c.Children.Add(tb);
        }
        // one stepped polyline per run of the same kind of reading; a stretch without readings (> 10 min) is a flat dashed
        // line at the last level, coloured and dashed by why there was none (MainWindow.BatteryGaps.cs)
        var kinds = new List<GapKind>();
        var knock = (Brush)FindResource("PlotBrush");
        Polyline? line = null; double runStart = 0;
        void EndRun(LineKind k)
        {
            if (line is null || line.Points.Count < 2) return;
            double x0 = line.Points[0].X, x1 = line.Points[^1].X;
            if (x1 - x0 >= 28) PutGlyph(c, k, LineBrush(k), knock, (x0 + x1) / 2, line.Points.LastOrDefault(pt => pt.X <= (x0 + x1) / 2).Y);
        }
        for (int i = 0; i < _homeHist.Count; i++)
        {
            var r = _homeHist[i];
            if (i > 0 && (r.T - _homeHist[i - 1].T).TotalMinutes > 10)
            {
                var p = _homeHist[i - 1];
                EndRun(p.K);
                kinds.AddRange(DrawGap(c, p.T, r.T, Y(p.Pct), Y(r.Pct), X));
                line = null;
            }
            if (line is null || r.K != _homeHist[i - 1].K)
            {
                // coloured by what the reading was; on a change of kind the new colour starts at the new reading
                Point? prevPt = line is not null ? line.Points[^1] : null;
                if (line is not null) EndRun(_homeHist[i - 1].K);
                line = new Polyline { Stroke = LineBrush(r.K), StrokeThickness = 2, StrokeLineJoin = PenLineJoin.Miter };
                if (prevPt is Point pp) line.Points.Add(pp);
                c.Children.Add(line);
                runStart = X(r.T);
            }
            var pt = new Point(X(r.T), Y(r.Pct));
            if (line.Points.Count > 0) line.Points.Add(new Point(pt.X, line.Points[^1].Y));      // horizontal, then vertical
            line.Points.Add(pt);
        }
        EndRun(_homeHist[^1].K);
        var lastRow = _homeHist[^1];
        if ((DateTime.Now - lastRow.T).TotalMinutes > 10) kinds.AddRange(DrawGap(c, lastRow.T, DateTime.Now, Y(lastRow.Pct), null, X));
        { var lr = _homeHist[^1]; var dot = ChartGlyph(LineKind.Battery, LineBrush(lr.K), knock); Canvas.SetLeft(dot, X(lr.T)); Canvas.SetTop(dot, Y(lr.Pct)); c.Children.Add(dot); }
        FillLegend(HP.HomeHistLegend, kinds.Contains(GapKind.Unknown), muted, home: true);
        var first = _homeHist[0]; var now = _homeHist[^1];
        // v1.9.17 (U13): "Now" is the same number as the Battery card (the history may be a minute old)
        // v1.24 (R05): "Now" only for a live reading; otherwise the last recorded one, said as such
        bool isLive = _last is { Reachable: true, Connected: true } ls && Services.BatteryMath.Shown(ls) >= 0;
        HP.HomeHistNow.Text = isLive ? L.F($"Now {Services.BatteryMath.Shown(_last)}%") : L.F($"Last reading: {now.Pct}%");
        HP.HomeHistNow.ToolTip = isLive ? null : now.T.ToString("g");
        int drop = first.Pct - now.Pct;
        // v1.9.17 (fitcheck): short line, the gaps note is in the tooltip
        HP.HomeHistHint.Text = L.F($"From {first.T:HH:mm} · {first.Pct}% → {now.Pct}%");     // v1.24 (spec C §7): first and last reading
    }
}
