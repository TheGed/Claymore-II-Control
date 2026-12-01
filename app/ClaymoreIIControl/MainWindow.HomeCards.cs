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
    List<(DateTime T, int Pct, bool Charging)> _homeHist = new();
    DateTime _homeHistRead = DateTime.MinValue;
    bool _homeHistHooked;

    // v1.9.11 (user: "home card titles should go to their tabs, and it should be easy to notice"): a card's title is a
    // link - a › after it, hand cursor, accent colour + underline on hover, tooltip naming the page. Not while editing Home.
    static readonly Dictionary<string, (string Page, string? Tab, string Name)> HomeTitleTargets = new()
    {
        ["control"] = ("Profiles", null, L.T("Profiles")), ["profiles"] = ("Profiles", null, L.T("Profiles")),
        ["look"] = ("Lighting", "Looks", L.T("Lighting › Effects")), ["battery"] = ("Device", "Battery", L.T("Device › Battery")),
        ["history"] = ("Device", "Battery", L.T("Device › Battery")), ["focus"] = ("Focus", "Timer", L.T("Focus")),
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
        if (!_homeCards.Any(c => c.Id == "history")) return;
        if (!_homeHistHooked) { _homeHistHooked = true; HP.HomeHistCanvas.SizeChanged += (_, _) => DrawHomeHistory(); }
        if ((DateTime.Now - _homeHistRead).TotalMinutes >= 5)
        {
            _homeHistRead = DateTime.Now;
            var from = DateTime.Now.AddHours(-24);
            _homeHist = ReadHistory().Where(r => r.T >= from && r.Pct >= 0).Select(r => (r.T, r.Pct, r.State == 1)).ToList();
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
        // guide lines at 100 / 50 / 0 %
        foreach (double g in new[] { 0.0, 0.5, 1.0 })
            c.Children.Add(new Line { X1 = 0, X2 = w, Y1 = g * (h - 2) + 1, Y2 = g * (h - 2) + 1, Stroke = Brushes.Gray, StrokeThickness = 0.5, Opacity = 0.35 });
        if (_homeHist.Count < 2)
        {
            HP.HomeHistNow.Text = "";
            HP.HomeHistHint.Text = L.T("No readings yet (Device › Battery).");
            return;
        }
        var start = DateTime.Now.AddHours(-24);
        double X(DateTime t) => Math.Clamp((t - start).TotalHours / 24 * w, 0, w);
        double Y(int p) => (1 - p / 100.0) * (h - 2) + 1;
        // one polyline per stretch without gaps (> 10 min without readings = the keyboard was off or asleep)
        Polyline? line = null;
        DateTime last = DateTime.MinValue;
        foreach (var r in _homeHist)
        {
            if (line is null || (r.T - last).TotalMinutes > 10)
            {
                line = new Polyline { Stroke = accent, StrokeThickness = 2, StrokeLineJoin = PenLineJoin.Round };
                c.Children.Add(line);
            }
            line.Points.Add(new Point(X(r.T), Y(r.Pct)));
            last = r.T;
        }
        var first = _homeHist[0]; var now = _homeHist[^1];
        // v1.9.17 (U13): "Now" is the same number as the Battery card (the history may be a minute old)
        int nowPct = _last is { } ls && Services.BatteryMath.Shown(ls) is >= 0 and var live ? live : now.Pct;
        HP.HomeHistNow.Text = L.F($"Now {nowPct}%");
        int drop = first.Pct - now.Pct;
        // v1.9.17 (fitcheck): short line, the gaps note is in the tooltip
        HP.HomeHistHint.Text = L.F($"From {first.T:HH:mm} at {first.Pct}%") + (drop > 0 ? L.F($" · used {drop}%") : drop < 0 ? L.F($" · charged {-drop}%") : "");
    }
}
