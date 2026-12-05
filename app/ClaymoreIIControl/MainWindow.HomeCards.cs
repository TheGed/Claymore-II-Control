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
        var accent = (Brush)FindResource("AccentBrush");
        var muted = (Brush)(TryFindResource("MutedBrush") ?? Brushes.Gray);
        if (_homeHist.Count < 2)
        {
            foreach (double g in new[] { 0.0, 0.5, 1.0 })
                c.Children.Add(new Line { X1 = 0, X2 = w, Y1 = g * (h - 2) + 1, Y2 = g * (h - 2) + 1, Stroke = Brushes.Gray, StrokeThickness = 0.5, Opacity = 0.35 });
            HP.HomeHistNow.Text = "";
            HP.HomeHistHint.Text = L.T("No readings yet (Device › Battery).");
            HP.HomeHistLegend.Children.Clear();
            return;
        }
        // v1.23 (owner: "a slow drain can't be seen"): the level axis spans only what the day used (5 % steps, at least
        // 10 % tall) instead of 0-100 %, with its two ends written on the left
        int pmin = _homeHist.Min(r => r.Pct), pmax = _homeHist.Max(r => r.Pct);
        int lo = Math.Max(0, (pmin - 1) / 5 * 5), hi = Math.Min(100, (pmax + 5) / 5 * 5);
        if (hi - lo < 10) { if (hi + (10 - (hi - lo)) <= 100) hi = lo + 10; else lo = hi - 10; }
        const double PadL = 30;
        var start = DateTime.Now.AddHours(-24);
        double X(DateTime t) => PadL + Math.Clamp((t - start).TotalHours / 24, 0, 1) * (w - PadL);
        double Y(int p) => (1 - (p - lo) / (double)(hi - lo)) * (h - 2) + 1;
        foreach (int g in new[] { lo, (lo + hi) / 2, hi })
        {
            c.Children.Add(new Line { X1 = PadL, X2 = w, Y1 = Y(g), Y2 = Y(g), Stroke = Brushes.Gray, StrokeThickness = 0.5, Opacity = 0.35 });
            if (g != (lo + hi) / 2)
            {
                var tb = new TextBlock { Text = g + "%", FontSize = 10, Foreground = muted };
                Canvas.SetLeft(tb, 0); Canvas.SetTop(tb, Math.Clamp(Y(g) - 7, -1, h - 13)); c.Children.Add(tb);
            }
        }
        // one polyline per stretch of readings; a stretch without readings (> 10 min) is a flat line at the last level,
        // coloured by why there was none (MainWindow.BatteryGaps.cs)
        var kinds = new List<GapKind>();
        Polyline? line = null;
        for (int i = 0; i < _homeHist.Count; i++)
        {
            var r = _homeHist[i];
            if (i > 0 && (r.T - _homeHist[i - 1].T).TotalMinutes > 10)
            {
                var p = _homeHist[i - 1];
                kinds.AddRange(DrawGap(c, p.T, r.T, Y(p.Pct), Y(r.Pct), X));
                line = null;
            }
            if (line is null || (i > 0 && r.K != _homeHist[i - 1].K))
            {
                // v1.23: coloured by what the reading was (on battery / charging / plugged in, full), joined to the last point
                var prevPt = line is not null ? line.Points[^1] : (Point?)null;
                line = new Polyline { Stroke = LineBrush(r.K), StrokeThickness = 2, StrokeLineJoin = PenLineJoin.Round };
                if (prevPt is Point pp) line.Points.Add(pp);
                c.Children.Add(line);
            }
            line.Points.Add(new Point(X(r.T), Y(r.Pct)));
        }
        var lastRow = _homeHist[^1];
        if ((DateTime.Now - lastRow.T).TotalMinutes > 10) kinds.AddRange(DrawGap(c, lastRow.T, DateTime.Now, Y(lastRow.Pct), null, X));
        FillLegend(HP.HomeHistLegend, kinds.Contains(GapKind.Unknown), muted);
        var first = _homeHist[0]; var now = _homeHist[^1];
        // v1.9.17 (U13): "Now" is the same number as the Battery card (the history may be a minute old)
        int nowPct = _last is { } ls && Services.BatteryMath.Shown(ls) is >= 0 and var live ? live : now.Pct;
        HP.HomeHistNow.Text = L.F($"Now {nowPct}%");
        int drop = first.Pct - now.Pct;
        // v1.9.17 (fitcheck): short line, the gaps note is in the tooltip
        HP.HomeHistHint.Text = L.F($"From {first.T:HH:mm} at {first.Pct}%") + (drop > 0 ? L.F($" · used {drop}%") : drop < 0 ? L.F($" · charged {-drop}%") : "");
    }
}
