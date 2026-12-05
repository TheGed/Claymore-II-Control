using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using ClaymoreIIControl.Services;

namespace ClaymoreIIControl;

/// <summary>v1.24 (GPT spec A §4.20, review R12/R13): the keyboard map can be used from the keyboard. The map is one Tab
/// stop on pages where it does something (Home, Key Colours, Overview, Macros › Keys); arrows go to the nearest key in
/// that direction, Home / End to the first / last, Enter or Space does what a click does. The focused key gets a dashed
/// outline over a solid backing stroke (so it shows on any lighting colour).</summary>
public partial class MainWindow
{
    string _mapFocus = "Escape";
    Canvas? _mapFocusMark;
    bool _mapFocusHooked;

    /// <summary>The clickable map parts by name (a key drawn in two pieces = one part over both).</summary>
    Dictionary<string, (Rect R, Border B)> MapTargets()
    {
        var d = new Dictionary<string, (Rect, Border)>();
        foreach (var b in KeyCanvas.Children.OfType<Border>())
        {
            if (b.Tag is not string name || b.Cursor != Cursors.Hand || name is "LogoLeft" or "LogoRight") continue;
            var r = new Rect(Canvas.GetLeft(b), Canvas.GetTop(b), b.Width, b.Height);
            if (double.IsNaN(r.X) || double.IsNaN(r.Width)) continue;
            d[name] = d.TryGetValue(name, out var old) ? (Rect.Union(old.Item1, r), old.Item2) : (r, b);
        }
        return d;
    }

    void HookMapFocus()
    {
        if (_mapFocusHooked) return;
        _mapFocusHooked = true;
        KeyCanvas.FocusVisualStyle = null;
        KeyboardNavigation.SetIsTabStop(KeyCanvas, true);
        KeyCanvas.GotKeyboardFocus += (_, _) => ShowMapFocus();
        KeyCanvas.LostKeyboardFocus += (_, _) => { if (_mapFocusMark is not null) _mapFocusMark.Visibility = Visibility.Collapsed; };
        KeyCanvas.PreviewKeyDown += MapKeyDown;
        KeyCanvas.MouseDown += (_, _) => { };      // a click doesn't move the keyboard focus here (pointer users never see the ring)
    }

    /// <summary>Called from PageShown: a Tab stop only where the map does something.</summary>
    void UpdateMapFocusable()
    {
        HookMapFocus();
        bool on = !PassiveMap && _page != "Settings" && PreviewCard.IsHitTestVisible;
        KeyCanvas.Focusable = on;
        System.Windows.Automation.AutomationProperties.SetName(KeyCanvas, L.T("Keyboard map"));
    }

    void ShowMapFocus()
    {
        var t = MapTargets();
        if (t.Count == 0) return;
        if (!t.ContainsKey(_mapFocus)) _mapFocus = t.Keys.First();
        var r = t[_mapFocus].R;
        if (_mapFocusMark is null || !KeyCanvas.Children.Contains(_mapFocusMark))
        {
            _mapFocusMark = new Canvas { IsHitTestVisible = false };
            KeyCanvas.Children.Add(_mapFocusMark);
        }
        _mapFocusMark.Children.Clear();
        var focus = ((SolidColorBrush)FindResource("FocusBrush")).Color;
        var back = ThemeManager.Contrast(focus, Color.FromRgb(0x10, 0x10, 0x10)) > ThemeManager.Contrast(focus, Colors.White) ? Color.FromRgb(0x10, 0x10, 0x10) : Colors.White;
        // the map sits in a Viewbox: strokes are given in map units so they come out about 2 px on screen
        double k = MapBox.ActualHeight > 0 ? KeyCanvas.Height / MapBox.ActualHeight : 1.5;
        foreach (var (brush, w, dash) in new (Brush, double, DoubleCollection?)[] { (new SolidColorBrush(back), 4 * k, null), (new SolidColorBrush(focus), 2 * k, new DoubleCollection { 1.5, 1 }) })
        {
            var rect = new Rectangle { Width = r.Width + 6, Height = r.Height + 6, RadiusX = 3, RadiusY = 3, Stroke = brush, StrokeThickness = w, StrokeDashArray = dash };
            Canvas.SetLeft(rect, r.X - 3); Canvas.SetTop(rect, r.Y - 3);
            _mapFocusMark.Children.Add(rect);
        }
        _mapFocusMark.Visibility = Visibility.Visible;
        System.Windows.Automation.AutomationProperties.SetHelpText(KeyCanvas, KeyboardLayout.DisplayName(_mapFocus));
        // Lighting › Overview: keyboard focus inspects the key like pointing at it
        if (_page == "Lighting" && OnTab("Layers")) { _hoverKey = _mapFocus; ShowHover(); }
    }

    void MapKeyDown(object sender, KeyEventArgs e)
    {
        var t = MapTargets();
        if (t.Count == 0 || !t.TryGetValue(_mapFocus, out var cur)) { _mapFocus = t.Keys.FirstOrDefault() ?? _mapFocus; ShowMapFocus(); return; }
        Point c = new(cur.R.X + cur.R.Width / 2, cur.R.Y + cur.R.Height / 2);
        string? next = null;
        switch (e.Key)
        {
            case Key.Left: next = Nearest(t, c, -1, 0); break;
            case Key.Right: next = Nearest(t, c, 1, 0); break;
            case Key.Up: next = Nearest(t, c, 0, -1); break;
            case Key.Down: next = Nearest(t, c, 0, 1); break;
            case Key.Home: next = t.OrderBy(x => x.Value.R.Y).ThenBy(x => x.Value.R.X).First().Key; break;
            case Key.End: next = t.OrderBy(x => x.Value.R.Bottom).ThenBy(x => x.Value.R.Right).Last().Key; break;
            case Key.Enter or Key.Space:
                if (!e.IsRepeat) Key_Click(cur.B, null!);         // the same path as a click (no repeats from a held key)
                e.Handled = true;
                return;
            default: return;
        }
        e.Handled = true;
        if (next is null) return;
        _mapFocus = next;
        ShowMapFocus();
    }

    /// <summary>The nearest part in a direction: distance along it plus twice the distance across it.</summary>
    static string? Nearest(Dictionary<string, (Rect R, Border B)> t, Point c, int dx, int dy)
    {
        string? best = null; double bestScore = double.MaxValue;
        foreach (var (name, (r, _)) in t)
        {
            var p = new Point(r.X + r.Width / 2, r.Y + r.Height / 2);
            double along = (p.X - c.X) * dx + (p.Y - c.Y) * dy, across = Math.Abs((p.X - c.X) * dy) + Math.Abs((p.Y - c.Y) * dx);
            if (along <= 1) continue;
            double score = along + 2 * across;
            if (score < bestScore) { bestScore = score; best = name; }
        }
        return best;
    }
}
