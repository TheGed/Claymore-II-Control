using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using ClaymoreIIControl.Services;

namespace ClaymoreIIControl;

/// <summary>v1.18 (user: "this window can be the colour picker itself, no empty space anywhere"): a colour picker that
/// lives inside a card (Lighting › Effects › Static colour). Saturation/brightness square, hue bar, hex field, recent
/// colours and one colour set. <see cref="Changed"/> fires live while picking; <see cref="Committed"/> once a pick is
/// finished (mouse up, a swatch, a typed hex), for the recent list.</summary>
public sealed class InlineColorPicker : UserControl
{
    const double SqW = 250, SqH = 140, HueW = 18;
    double _h, _s, _v;
    bool _updating;
    readonly Border _square = new() { Width = SqW, Height = SqH, CornerRadius = new CornerRadius(6), ClipToBounds = true };
    readonly Canvas _sqCanvas = new() { Width = SqW, Height = SqH, Background = Brushes.Transparent, Cursor = Cursors.Cross };
    readonly Ellipse _sqThumb = new() { Width = 14, Height = 14, Stroke = Brushes.White, StrokeThickness = 2, IsHitTestVisible = false };
    readonly Canvas _hueCanvas = new() { Width = HueW, Height = SqH, Background = Brushes.Transparent, Cursor = Cursors.SizeNS };
    readonly Border _hueThumb = new() { Width = HueW + 6, Height = 6, BorderBrush = Brushes.White, BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(3), IsHitTestVisible = false };
    readonly Border _now = new() { Height = 40, CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(Color.FromArgb(90, 128, 128, 128)) };
    readonly TextBox _hex = new() { Width = 96, HorizontalAlignment = HorizontalAlignment.Left, FontFamily = new FontFamily("Consolas"), FontSize = 14 };
    readonly WrapPanel _recent = new(), _set = new();
    readonly TextBlock _recentLabel;
    readonly List<(Border b, string hex)> _swatches = new();

    public Color Color { get; private set; } = Colors.Blue;
    public event Action<Color>? Changed;
    public event Action<Color>? Committed;

    public InlineColorPicker()
    {
        var layers = new Grid();
        layers.Children.Add(new Rectangle { Fill = new LinearGradientBrush(Colors.White, Color.FromArgb(0, 255, 255, 255), 0) });
        layers.Children.Add(new Rectangle { Fill = new LinearGradientBrush(Color.FromArgb(0, 0, 0, 0), Colors.Black, 90) });
        layers.Children.Add(_sqCanvas);
        _sqCanvas.Children.Add(_sqThumb);
        _square.Child = layers;
        Hook(_sqCanvas, p => { _s = Clamp(p.X / SqW); _v = 1 - Clamp(p.Y / SqH); Update(true); });

        var hue = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
        for (int i = 0; i <= 6; i++) hue.GradientStops.Add(new GradientStop(ColorPickerWindow.FromHsv(i * 60 % 360, 1, 1), i / 6.0));
        var hueBar = new Grid { Margin = new Thickness(10, 0, 0, 0) };
        hueBar.Children.Add(new Border { Width = HueW, Height = SqH, CornerRadius = new CornerRadius(6), Background = hue });
        hueBar.Children.Add(_hueCanvas);
        _hueCanvas.Children.Add(_hueThumb);
        Hook(_hueCanvas, p => { _h = Clamp(p.Y / SqH) * 359.999; Update(true); });

        _hex.TextChanged += (_, _) =>
        {
            if (_updating || !ColorPickerWindow.TryHex(_hex.Text, out var c)) return;
            SetColor(c, fromHex: true); Committed?.Invoke(Color);
        };
        var right = new StackPanel { Margin = new Thickness(14, 0, 0, 0), Width = 110 };
        right.Children.Add(_now);
        right.Children.Add(Ui.Sub(L.T("Hex"), 10, 4));
        right.Children.Add(_hex);

        var top = new StackPanel { Orientation = Orientation.Horizontal };
        top.Children.Add(_square); top.Children.Add(hueBar); top.Children.Add(right);

        var root = new StackPanel();
        root.Children.Add(top);
        _recentLabel = Ui.Sub(L.T("Recent"), 12, 4);
        root.Children.Add(_recentLabel);
        root.Children.Add(_recent);
        root.Children.Add(Ui.Sub(L.T(ColourLibrary.Sets[0].Name), 8, 4));
        foreach (var h in ColourLibrary.Sets[0].Colors) _set.Children.Add(Swatch(h));
        root.Children.Add(_set);
        Content = root;
        Update(false);
    }

    /// <summary>Shows a colour (from the settings) without firing <see cref="Changed"/>.</summary>
    public void Show(string hex, IEnumerable<string> recent)
    {
        _recent.Children.Clear();
        _swatches.RemoveAll(s => s.b.Tag as string == "recent");
        foreach (var r in recent.Where(x => ColorPickerWindow.TryHex(x, out _)).Take(12)) _recent.Children.Add(Swatch(r, "recent"));
        _recentLabel.Visibility = _recent.Visibility = _recent.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (ColorPickerWindow.TryHex(hex, out var c)) SetColor(c, notify: false);
    }

    Border Swatch(string hex, string kind = "")
    {
        ColorPickerWindow.TryHex(hex, out var c);
        var b = new Border
        {
            Width = 24, Height = 24, Margin = new Thickness(0, 0, 5, 5), CornerRadius = new CornerRadius(5), Background = new SolidColorBrush(c),
            BorderThickness = new Thickness(1), Cursor = Cursors.Hand, ToolTip = "#" + hex.TrimStart('#').ToUpperInvariant(), Tag = kind
        };
        b.MouseLeftButtonDown += (_, _) => { SetColor(c); Committed?.Invoke(Color); };
        _swatches.Add((b, hex.TrimStart('#').ToUpperInvariant()));
        return b;
    }

    void Hook(Canvas c, Action<Point> onPoint)
    {
        c.MouseLeftButtonDown += (_, e) => { c.CaptureMouse(); onPoint(e.GetPosition(c)); };
        c.MouseMove += (_, e) => { if (c.IsMouseCaptured) onPoint(e.GetPosition(c)); };
        c.MouseLeftButtonUp += (_, _) => { if (!c.IsMouseCaptured) return; c.ReleaseMouseCapture(); Committed?.Invoke(Color); };
    }

    static double Clamp(double d) => Math.Max(0, Math.Min(1, d));

    void SetColor(Color c, bool fromHex = false, bool notify = true)
    {
        var (h, s, v) = ColorPickerWindow.ToHsv(c);
        if (s > 0 && v > 0) _h = h;
        _s = s; _v = v;
        Update(notify, fromHex, c);
    }

    void Update(bool notify, bool fromHex = false, Color? exact = null)
    {
        _updating = true;
        Color = exact ?? ColorPickerWindow.FromHsv(_h, _s, _v);
        _square.Background = new SolidColorBrush(ColorPickerWindow.FromHsv(_h, 1, 1));
        Canvas.SetLeft(_sqThumb, _s * SqW - 7); Canvas.SetTop(_sqThumb, (1 - _v) * SqH - 7);
        _sqThumb.Stroke = _v > 0.6 && _s < 0.4 ? Brushes.Black : Brushes.White;
        Canvas.SetLeft(_hueThumb, -3); Canvas.SetTop(_hueThumb, _h / 360 * SqH - 3);
        _now.Background = new SolidColorBrush(Color);
        if (!fromHex) _hex.Text = ColorPickerWindow.Hex(Color);
        _updating = false;
        string cur = ColorPickerWindow.Hex(Color);
        var accent = TryFindResource("AccentFillColorDefaultBrush") as Brush ?? Brushes.DodgerBlue;
        var plain = new SolidColorBrush(Color.FromArgb(90, 128, 128, 128));
        foreach (var (b, h) in _swatches) { bool on = h == cur; b.BorderBrush = on ? accent : plain; b.BorderThickness = new Thickness(on ? 3 : 1); }
        if (notify) Changed?.Invoke(Color);
    }
}
