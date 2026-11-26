using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace ClaymoreIIControl;

/// <summary>v1.9.11 Home cards (user, 2026-11-26: "trim Status + add cards"): Battery history (the keyboard's % over the
/// last 24 hours, from battery-history.csv) and Macros (active macro set, changed keys, on / off).</summary>
public partial class MainWindow
{
    List<(DateTime T, int Pct, bool Charging)> _homeHist = new();
    DateTime _homeHistRead = DateTime.MinValue;
    bool _homeHistHooked;

    void UpdateHomeMacros()
    {
        string set = Get("macros", "set", "Default") is { Length: > 0 } ms ? ms : "Default";
        int n = KeysIni().Entries("keys").Count();
        bool on = (_ini.Get("macros", "enabled") ?? "true") is "true" or "1";
        HP.HomeMacroSet.Text = set;
        HP.HomeMacroCount.Text = (n == 0 ? "No keys changed" : n == 1 ? "1 key changed" : $"{n} keys changed") + (on ? "" : " · off");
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
            HP.HomeHistHint.Text = "No readings in the last 24 hours yet (Device › Battery › Record battery readings).";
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
        HP.HomeHistNow.Text = $"Now {now.Pct}%";
        int drop = first.Pct - now.Pct;
        HP.HomeHistHint.Text = $"{first.T:HH:mm} {first.Pct}% → {now.T:HH:mm} {now.Pct}%" + (drop > 0 ? $" · used {drop}%" : drop < 0 ? $" · charged {-drop}%" : "")
            + " · gaps = keyboard asleep or off";
    }
}
