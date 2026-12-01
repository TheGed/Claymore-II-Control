using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using ClaymoreIIControl.Services;

namespace ClaymoreIIControl;

/// <summary>The ROG logo on the map is one target; a click opens a small chooser: left light, right light or both,
/// each shown as the logo with that part lit. Picking one opens the colour picker (live on the keyboard); the colour is
/// a fixed colour of the look being edited. "Follow lighting" hands the light back to the look's effect.</summary>
public partial class MainWindow
{
    Popup? _logoPopup;

    void ShowLogoPopup(FrameworkElement anchor)
    {
        if (_logoPopup is { IsOpen: true }) { _logoPopup.IsOpen = false; return; }
        var panel = new StackPanel { Margin = new Thickness(14) };
        panel.Children.Add(Themed(new TextBlock { Text = L.T("ROG logo"), FontSize = 15, FontWeight = FontWeights.SemiBold }, TextBlock.ForegroundProperty, "TextBrush"));
        panel.Children.Add(Themed(new TextBlock { Text = L.T("The logo has two lights. Choose which one to colour:"), Margin = new Thickness(0, 2, 0, 10), FontSize = 12 },
                                  TextBlock.ForegroundProperty, "MutedBrush"));
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(LogoChoice(L.T("Left light"), new[] { "LogoLeft" }, 0));
        row.Children.Add(LogoChoice(L.T("Right light"), new[] { "LogoRight" }, 1));
        row.Children.Add(LogoChoice(L.T("Both"), new[] { "LogoLeft", "LogoRight" }, -1));
        panel.Children.Add(row);
        panel.Children.Add(Themed(new TextBlock
        {
            Text = L.F($"Saved in the preset “{_look}”."),
            FontSize = 11, TextWrapping = TextWrapping.Wrap, MaxWidth = 330, Margin = new Thickness(0, 10, 0, 0)
        }, TextBlock.ForegroundProperty, "MutedBrush"));
        var card = Ui.Card(panel);
        _logoPopup = new Popup
        {
            Child = card, PlacementTarget = anchor, Placement = PlacementMode.Bottom, StaysOpen = false, AllowsTransparency = true,
            PopupAnimation = PopupAnimation.Fade, IsOpen = true
        };
    }

    static T Themed<T>(T e, DependencyProperty p, string key) where T : FrameworkElement { e.SetResourceReference(p, key); return e; }

    /// <summary>One choice: the logo with the chosen half (or all of it) in its colour, the other half dimmed.</summary>
    FrameworkElement LogoChoice(string label, string[] lights, int half)
    {
        const double W = 72, H = 40;
        var geo = Geometry.Parse(RogLogo.Path); geo.Freeze();
        var pic = new Canvas { Width = W, Height = H, Margin = new Thickness(0, 2, 0, 6) };
        for (int j = 0; j < 2; j++)
        {
            bool on = half < 0 || half == j;
            Brush fill = _fixed.TryGetValue(KeyboardLayout.Names[j], out var hx) ? new SolidColorBrush((Color)ColorConverter.ConvertFromString("#" + hx))
                       : _keys.TryGetValue(j, out var k) ? k.brush : Brushes.Gray;     // live: what the light shows now
            var path = new Path { Data = geo, Fill = fill, Stretch = Stretch.Uniform, Width = W, Height = H, Opacity = on ? 1 : 0.18 };
            var clip = new Canvas { Width = W / 2, Height = H, ClipToBounds = true };
            Canvas.SetLeft(path, j == 0 ? 0 : -W / 2); clip.Children.Add(path);
            Canvas.SetLeft(clip, j * W / 2); pic.Children.Add(clip);
        }
        bool anyFixed = lights.Any(_fixed.ContainsKey);
        string state = !anyFixed ? L.T("Follows lighting")
                     : lights.All(l => _fixed.TryGetValue(l, out var v) && v == _fixed.GetValueOrDefault(lights[0])) ? "#" + _fixed[lights[0]] : L.T("Mixed");
        var body = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
        body.Children.Add(pic);
        body.Children.Add(new TextBlock { Text = label, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center });
        body.Children.Add(Themed(new TextBlock { Text = state, FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center }, TextBlock.ForegroundProperty, "MutedBrush"));
        var pick = new Button { Content = body, Width = 104, Padding = new Thickness(6, 8, 6, 8), Cursor = System.Windows.Input.Cursors.Hand, ToolTip = L.T("Choose a colour for the ") + label.ToLowerInvariant() };
        pick.Click += (_, _) => { _logoPopup!.IsOpen = false; PickFixedColour(L.T("Logo – ") + label.ToLowerInvariant(), lights); };
        var col = new StackPanel { Margin = new Thickness(0, 0, 8, 0) };
        col.Children.Add(pick);
        var reset = new Button
        {
            Content = L.T("Follow lighting"), FontSize = 11, Margin = new Thickness(0, 4, 0, 0), HorizontalAlignment = HorizontalAlignment.Stretch,
            IsEnabled = anyFixed, ToolTip = L.T("Give this light back to the lighting effect")
        };
        reset.Click += (_, _) => { _logoPopup!.IsOpen = false; foreach (var l in lights) SetFixed(l, null); FlushPending(); };
        col.Children.Add(reset);
        return col;
    }

    /// <summary>Colour picker for one or more lights (logo halves, keys, bars), live on the keyboard; Cancel puts the old
    /// colours back. Returns true when a colour was picked.</summary>
    bool PickFixedColour(string title, string[] lights)
    {
        var old = lights.ToDictionary(l => l, l => _fixed.TryGetValue(l, out var v) ? v : null);
        string start = old.Values.FirstOrDefault(v => v is not null) ?? _app.PaintColor;
        var dlg = new ColorPickerWindow((Color)ColorConverter.ConvertFromString("#" + start), _app.RecentColors, title,
                                        recommended: KeyColourRecommendation(), recommendedWhy: L.T("Stands out from your lighting"))   // v1.9.6 (user)
        {
            Owner = this,
            Preview = c => { foreach (var l in lights) Set("fixed", l, ColorPickerWindow.Hex(c)); }   // live on the keyboard (debounced save)
        };
        if (dlg.ShowDialog() != true)
        {
            foreach (var (l, v) in old) Set("fixed", l, v ?? "");      // cancel: put the old colours back
            FlushPending();
            return false;
        }
        string hex = ColorPickerWindow.Hex(dlg.SelectedColor);
        foreach (var l in lights) { _fixed.Remove(l); SetFixed(l, hex); }
        FlushPending();
        AddRecentColour(hex);
        return true;
    }

    void AddRecentColour(string hex)
    {
        _app.RecentColors.Remove(hex); _app.RecentColors.Insert(0, hex);
        if (_app.RecentColors.Count > 16) _app.RecentColors.RemoveRange(16, _app.RecentColors.Count - 16);
        _app.Save();
    }
}
