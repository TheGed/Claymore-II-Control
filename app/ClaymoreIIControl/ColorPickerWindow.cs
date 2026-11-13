using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace ClaymoreIIControl;

/// <summary>
/// Modern colour picker (replaces the WinForms ColorDialog): saturation/brightness square, hue bar, hex field,
/// presets and recent colours. <see cref="Preview"/> is called live while picking so the keyboard can show the colour.
/// </summary>
public sealed class ColorPickerWindow : Window
{
    const double SqW = 260, SqH = 200, HueW = 22;
    static readonly string[] Presets =
    {
        "FFFFFF", "FF0000", "FF5000", "FFB000", "FFFF00", "80FF00", "00FF40", "00FFC8",
        "00C8FF", "009BFF", "0040FF", "6000FF", "B000FF", "FF00C8", "FF008C", "000000",
    };

    double _h, _s, _v;
    bool _updating;
    readonly Color _original;
    readonly Border _square = new() { Width = SqW, Height = SqH, CornerRadius = new CornerRadius(4), ClipToBounds = true };
    readonly Canvas _sqCanvas = new() { Width = SqW, Height = SqH, Background = Brushes.Transparent };
    readonly Ellipse _sqThumb = new() { Width = 14, Height = 14, Stroke = Brushes.White, StrokeThickness = 2, IsHitTestVisible = false };
    readonly Canvas _hueCanvas = new() { Width = HueW, Height = SqH, Background = Brushes.Transparent };
    readonly Border _hueThumb = new() { Width = HueW + 6, Height = 6, BorderBrush = Brushes.White, BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(3), IsHitTestVisible = false };
    readonly Border _newSwatch = new() { Height = 36, CornerRadius = new CornerRadius(0, 4, 4, 0) };
    readonly TextBox _hex = new() { Width = 110, FontFamily = new FontFamily("Consolas"), FontSize = 14 };

    public Color SelectedColor { get; private set; }
    public Action<Color>? Preview { get; set; }

    public ColorPickerWindow(Color initial, IEnumerable<string> recent, string title = "Pick a colour")
    {
        Title = title;
        SizeToContent = SizeToContent.WidthAndHeight;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        _original = SelectedColor = initial;
        (_h, _s, _v) = ToHsv(initial);

        // saturation/value square: hue fill + white→transparent (left→right) + transparent→black (top→bottom)
        var layers = new Grid();
        layers.Children.Add(new Rectangle { Fill = new LinearGradientBrush(Colors.White, Color.FromArgb(0, 255, 255, 255), 0) });
        layers.Children.Add(new Rectangle { Fill = new LinearGradientBrush(Color.FromArgb(0, 0, 0, 0), Colors.Black, 90) });
        layers.Children.Add(_sqCanvas);
        _sqCanvas.Children.Add(_sqThumb);
        _square.Child = layers;
        Hook(_sqCanvas, p => { _s = Clamp(p.X / SqW); _v = 1 - Clamp(p.Y / SqH); Update(true); });

        var hue = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
        for (int i = 0; i <= 6; i++) hue.GradientStops.Add(new GradientStop(FromHsv(i * 60 % 360, 1, 1), i / 6.0));
        var hueBar = new Grid { Margin = new Thickness(12, 0, 0, 0) };
        hueBar.Children.Add(new Border { Width = HueW, Height = SqH, CornerRadius = new CornerRadius(4), Background = hue });
        hueBar.Children.Add(_hueCanvas);
        _hueCanvas.Children.Add(_hueThumb);
        Hook(_hueCanvas, p => { _h = Clamp(p.Y / SqH) * 359.999; Update(true); });

        // right column: old/new preview, hex
        var oldSwatch = new Border { Height = 36, CornerRadius = new CornerRadius(4, 0, 0, 4), Background = new SolidColorBrush(initial), Cursor = Cursors.Hand, ToolTip = "Back to the original colour" };
        oldSwatch.MouseLeftButtonUp += (_, _) => SetColor(_original);
        var swatches = new UniformGrid { Columns = 2, Width = 120 };
        swatches.Children.Add(oldSwatch); swatches.Children.Add(_newSwatch);
        _hex.TextChanged += (_, _) =>
        {
            if (_updating) return;
            if (TryHex(_hex.Text, out var c)) SetColor(c, fromHex: true);
        };
        var right = new StackPanel { Margin = new Thickness(16, 0, 0, 0), Width = 130 };
        right.Children.Add(new TextBlock { Text = "Before  ·  After", Opacity = 0.7, Margin = new Thickness(0, 0, 0, 4) });
        right.Children.Add(swatches);
        right.Children.Add(new TextBlock { Text = "Hex", Opacity = 0.7, Margin = new Thickness(0, 12, 0, 4) });
        right.Children.Add(_hex);

        var top = new StackPanel { Orientation = Orientation.Horizontal };
        top.Children.Add(_square); top.Children.Add(hueBar); top.Children.Add(right);

        var root = new StackPanel { Margin = new Thickness(20) };
        root.Children.Add(top);
        root.Children.Add(new TextBlock { Text = "Presets", Opacity = 0.7, Margin = new Thickness(0, 14, 0, 4) });
        root.Children.Add(SwatchRow(Presets));
        var rec = recent.Where(r => TryHex(r, out _)).Take(16).ToList();
        if (rec.Count > 0)
        {
            root.Children.Add(new TextBlock { Text = "Recent", Opacity = 0.7, Margin = new Thickness(0, 10, 0, 4) });
            root.Children.Add(SwatchRow(rec));
        }
        var ok = new Button { Content = "OK", Width = 90, IsDefault = true, Style = (Style)FindResource("AccentButtonStyle") };
        var cancel = new Button { Content = "Cancel", Width = 90, IsCancel = true, Margin = new Thickness(8, 0, 0, 0) };
        ok.Click += (_, _) => { DialogResult = true; };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 16, 0, 0) };
        buttons.Children.Add(ok); buttons.Children.Add(cancel);
        root.Children.Add(buttons);
        Content = root;

        Closed += (_, _) => { if (DialogResult != true) Preview?.Invoke(_original); };   // cancel = put the old colour back
        Update(false);
    }

    WrapPanel SwatchRow(IEnumerable<string> hexes)
    {
        var w = new WrapPanel { MaxWidth = SqW + HueW + 12 + 16 + 130 };
        foreach (var h in hexes)
        {
            TryHex(h, out var c);
            var b = new Border
            {
                Width = 26, Height = 26, Margin = new Thickness(0, 0, 6, 6), CornerRadius = new CornerRadius(4), Background = new SolidColorBrush(c),
                BorderBrush = new SolidColorBrush(Color.FromArgb(90, 128, 128, 128)), BorderThickness = new Thickness(1), Cursor = Cursors.Hand, ToolTip = "#" + h.ToUpperInvariant()
            };
            b.MouseLeftButtonUp += (_, _) => SetColor(c);
            w.Children.Add(b);
        }
        return w;
    }

    static void Hook(Canvas c, Action<Point> onPoint)
    {
        c.MouseLeftButtonDown += (_, e) => { c.CaptureMouse(); onPoint(e.GetPosition(c)); };
        c.MouseMove += (_, e) => { if (c.IsMouseCaptured) onPoint(e.GetPosition(c)); };
        c.MouseLeftButtonUp += (_, _) => c.ReleaseMouseCapture();
    }

    void SetColor(Color c, bool fromHex = false)
    {
        var (h, s, v) = ToHsv(c);
        if (s > 0 && v > 0) _h = h;          // keep the hue for greys/black so the square doesn't jump
        _s = s; _v = v;
        Update(true, fromHex);
    }

    void Update(bool notify, bool fromHex = false)
    {
        _updating = true;
        SelectedColor = FromHsv(_h, _s, _v);
        _square.Background = new SolidColorBrush(FromHsv(_h, 1, 1));
        Canvas.SetLeft(_sqThumb, _s * SqW - 7); Canvas.SetTop(_sqThumb, (1 - _v) * SqH - 7);
        _sqThumb.Stroke = _v > 0.6 && _s < 0.4 ? Brushes.Black : Brushes.White;
        Canvas.SetLeft(_hueThumb, -3); Canvas.SetTop(_hueThumb, _h / 360 * SqH - 3);
        _newSwatch.Background = new SolidColorBrush(SelectedColor);
        if (!fromHex) _hex.Text = Hex(SelectedColor);
        _updating = false;
        if (notify) Preview?.Invoke(SelectedColor);
    }

    public static string Hex(Color c) => $"{c.R:X2}{c.G:X2}{c.B:X2}";

    public static bool TryHex(string s, out Color c)
    {
        s = s.Trim().TrimStart('#');
        c = Colors.Black;
        if (s.Length != 6 || !int.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int v)) return false;
        c = Color.FromRgb((byte)(v >> 16), (byte)(v >> 8), (byte)v);
        return true;
    }

    static double Clamp(double d) => Math.Max(0, Math.Min(1, d));

    static (double h, double s, double v) ToHsv(Color c)
    {
        double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0;
        double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), d = max - min;
        double h = d == 0 ? 0 : max == r ? 60 * (((g - b) / d) % 6) : max == g ? 60 * ((b - r) / d + 2) : 60 * ((r - g) / d + 4);
        if (h < 0) h += 360;
        return (h, max == 0 ? 0 : d / max, max);
    }

    static Color FromHsv(double h, double s, double v)
    {
        double c = v * s, x = c * (1 - Math.Abs(h / 60 % 2 - 1)), m = v - c;
        (double r, double g, double b) = (h % 360) switch
        {
            < 60 => (c, x, 0d), < 120 => (x, c, 0d), < 180 => (0d, c, x),
            < 240 => (0d, x, c), < 300 => (x, 0d, c), _ => (c, 0d, x)
        };
        return Color.FromRgb((byte)Math.Round((r + m) * 255), (byte)Math.Round((g + m) * 255), (byte)Math.Round((b + m) * 255));
    }
}
