using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using ClaymoreIIControl.Services;

namespace ClaymoreIIControl;

/// <summary>
/// Modern colour picker (replaces the WinForms ColorDialog): saturation/brightness square, hue bar, hex + RGB fields,
/// recommended colour, recent colours, colour sets and (for effect colours) palettes. <see cref="Preview"/> is called
/// live while picking so the keyboard can show the colour.
/// v1.9.6 (user: "show in the colour picker which one is recommended, even if it's chosen", "lists for single colours:
/// pastel, vibrant, matte …", "optimize the colour picker for UX and UI"): the colour in use is outlined wherever it
/// appears, double-click picks at once, sets and palettes are tabs, LED note at the bottom.
/// </summary>
public sealed class ColorPickerWindow : Window
{
    const double SqW = 280, SqH = 200, HueW = 22, BodyW = 560;
    static string _lastSet = "Vibrant", _lastPal = "4+";

    double _h, _s, _v;
    bool _updating;
    readonly Color _original;
    readonly Border _square = new() { Width = SqW, Height = SqH, CornerRadius = new CornerRadius(6), ClipToBounds = true };
    readonly Canvas _sqCanvas = new() { Width = SqW, Height = SqH, Background = Brushes.Transparent, Cursor = Cursors.Cross };
    readonly Ellipse _sqThumb = new() { Width = 16, Height = 16, Stroke = Brushes.White, StrokeThickness = 2, IsHitTestVisible = false };
    readonly Canvas _hueCanvas = new() { Width = HueW, Height = SqH, Background = Brushes.Transparent, Cursor = Cursors.SizeNS };
    readonly Border _hueThumb = new() { Width = HueW + 6, Height = 6, BorderBrush = Brushes.White, BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(3), IsHitTestVisible = false };
    readonly Border _newSwatch = new() { Height = 44, CornerRadius = new CornerRadius(0, 6, 6, 0) };
    readonly TextBox _hex = new() { Width = 120, HorizontalAlignment = HorizontalAlignment.Left, FontFamily = new FontFamily("Consolas"), FontSize = 13 };
    readonly TextBox[] _rgb = { new(), new(), new() };
    readonly List<(Border b, string hex)> _swatches = new();
    readonly TextBlock _recState = new() { FontSize = 12, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
    readonly string? _rec;
    // user: the colour-set tabs on one line (compact tabs in a row, not a wrapping panel)
    readonly WrapPanel _setPanel = new() { MaxWidth = BodyW }, _palPanel = new() { MaxWidth = BodyW };
    readonly StackPanel _setTabs = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) },
                        _palTabs = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
    readonly IList<string>? _currentList;
    Button? _use;

    public Color SelectedColor { get; private set; }
    public Action<Color>? Preview { get; set; }
    /// <summary>The palette clicked (v1.9.6), or null when a single colour was picked.</summary>
    public string[]? SelectedPalette { get; private set; }

    /// <param name="recommended">A colour that goes with the rest (hex), shown at the top and marked when in use.</param>
    /// <param name="palettes">Show palettes (effect colours): a click sets the whole list.</param>
    /// <param name="currentList">The effect's colour list, so its palette is outlined.</param>
    public ColorPickerWindow(Color initial, IEnumerable<string> recent, string? title = null, bool palettes = false,
                             string? recommended = null, string? recommendedWhy = null, IList<string>? currentList = null)
    {
        title ??= L.T("Pick a Colour"); recommendedWhy ??= L.T("Suggested colours");
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        _original = SelectedColor = initial;
        _rec = recommended is { } r && TryHex(r, out _) ? r.TrimStart('#').ToUpperInvariant() : null;
        _currentList = currentList;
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
        hueBar.Children.Add(new Border { Width = HueW, Height = SqH, CornerRadius = new CornerRadius(6), Background = hue });
        hueBar.Children.Add(_hueCanvas);
        _hueCanvas.Children.Add(_hueThumb);
        Hook(_hueCanvas, p => { _h = Clamp(p.Y / SqH) * 359.999; Update(true); });

        // right column: before/after, hex, R G B
        var oldSwatch = new Border { Height = 44, CornerRadius = new CornerRadius(6, 0, 0, 6), Background = new SolidColorBrush(initial), Cursor = Cursors.Hand, ToolTip = L.T("Click Before to restore the previous colour") };
        oldSwatch.MouseLeftButtonUp += (_, _) => SetColor(_original);
        var swatches = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2 };
        swatches.Children.Add(oldSwatch); swatches.Children.Add(_newSwatch);
        _hex.TextChanged += (_, _) => { if (!_updating && TryHex(_hex.Text, out var c)) SetColor(c, fromHex: true); };
        var rgbRow = new StackPanel { Orientation = Orientation.Horizontal };
        string[] names = { "R", "G", "B" };
        for (int i = 0; i < 3; i++)
        {
            var tb = _rgb[i]; tb.Width = 46; tb.Margin = new Thickness(0, 0, 6, 0); tb.ToolTip = names[i] + " (0–255)";
            tb.TextChanged += (_, _) => FromRgbFields();
            var col = new StackPanel();
            col.Children.Add(Ui.Sub(names[i], 0, 2));
            col.Children.Add(tb);
            rgbRow.Children.Add(col);
        }
        var right = new StackPanel { Margin = new Thickness(16, 0, 0, 0), Width = BodyW - SqW - HueW - 12 - 16 };
        right.Children.Add(Ui.Sub(L.T("Before  ·  After"), 0, 4));
        right.Children.Add(swatches);
        right.Children.Add(Ui.Sub(L.T("Hex"), 12, 4));
        right.Children.Add(_hex);
        right.Children.Add(rgbRow);

        var top = new StackPanel { Orientation = Orientation.Horizontal };
        top.Children.Add(_square); top.Children.Add(hueBar); top.Children.Add(right);

        var root = new StackPanel { Width = BodyW };
        root.Children.Add(top);

        // recommended (shown even when it is the colour in use — then marked "in use")
        if (_rec is not null)
        {
            TryHex(_rec, out var rc);
            var sw = Swatch(_rec, 34);
            var line = new StackPanel { Orientation = Orientation.Horizontal };
            line.Children.Add(sw);
            var txt = new StackPanel { Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            txt.Children.Add(new TextBlock { Text = L.T("★ Recommended"), FontWeight = FontWeights.Bold });
            txt.Children.Add(Ui.Sub(recommendedWhy + "  ·  #" + _rec, 0, 0));
            line.Children.Add(txt);
            line.Children.Add(_recState);
            _use = new Button { Content = L.T("Apply"), Margin = new Thickness(14, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            _use.Click += (_, _) => SetColor(rc);
            line.Children.Add(_use);
            line.Margin = new Thickness(0, 14, 0, 0);
            root.Children.Add(line);
        }

        var rec = recent.Where(x => TryHex(x, out _)).Take(16).ToList();
        if (rec.Count > 0)
        {
            root.Children.Add(Section(L.T("Recent"), 12));
            root.Children.Add(SwatchRow(rec));
        }

        // colour sets as tabs
        root.Children.Add(Section(L.T("Colour sets"), 12));
        root.Children.Add(_setTabs);
        root.Children.Add(_setPanel);
        ShowSet(_lastSet);

        if (palettes)
        {
            root.Children.Add(Section(L.T("Click a palette to set all colours for this effect"), 12));
            root.Children.Add(_palTabs);
            root.Children.Add(_palPanel);
            if (_currentList is not null && ColourLibrary.Find(_currentList) is { } cur) _lastPal = Group(cur);
            ShowPalettes(_lastPal);
        }

        root.Children.Add(Ui.Sub(L.T("Tip: double-click a colour to apply it. On the keyboard, pale colours look whiter and dark colours look dimmer than on screen."), 12, 0));
        var ok = new Button { Content = "OK", Width = 90, IsDefault = true, Style = (Style)FindResource("AccentButtonStyle") };
        var cancel = new Button { Content = L.T("Cancel"), Width = 90, IsCancel = true, Margin = new Thickness(8, 0, 0, 0) };
        ok.Click += (_, _) => { DialogResult = true; };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
        buttons.Children.Add(ok); buttons.Children.Add(cancel);
        root.Children.Add(buttons);

        var scroll = new ScrollViewer { Content = root, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = Math.Max(420, SystemParameters.WorkArea.Height - 140) };
        Ui.MakeCardWindow(this, title, scroll, 0, BodyW + 80);

        Closed += (_, _) => { if (DialogResult != true) Preview?.Invoke(_original); };   // cancel = put the old colour back
        Update(false);
    }

    static TextBlock Section(string text, double top) =>
        new() { Text = text, FontWeight = FontWeights.Bold, FontSize = 13, Margin = new Thickness(0, top, 0, 6) };

    Button Tab(string text, bool on, Action click)
    {
        var b = new Button { Content = text, Margin = new Thickness(0, 0, 4, 0), Padding = new Thickness(9, 2, 9, 3), FontSize = 12, MinWidth = 0 };
        if (on) b.Style = (Style)FindResource("AccentButtonStyle");
        b.Click += (_, _) => click();
        return b;
    }

    void ShowSet(string name)
    {
        _lastSet = name;
        _setTabs.Children.Clear();
        foreach (var (n, _) in ColourLibrary.Sets) _setTabs.Children.Add(Tab(L.T(n), n == name, () => ShowSet(n)));
        _setPanel.Children.Clear();
        _swatches.RemoveAll(s => s.b.Tag as string == "set");
        foreach (var h in ColourLibrary.Sets.First(s => s.Name == name).Colors) { var sw = Swatch(h, 30, "set"); _setPanel.Children.Add(sw); }
        Mark();
    }

    static string Group(ColourLibrary.Palette p) => p.Colors.Length switch { 2 => "2", 3 => "3", _ => "4+" };

    void ShowPalettes(string group)
    {
        _lastPal = group;
        _palTabs.Children.Clear();
        foreach (var g in new[] { "2", "3", "4+" })
            _palTabs.Children.Add(Tab(g + L.T(" colours"), g == group, () => ShowPalettes(g)));
        _palPanel.Children.Clear();
        foreach (var p in ColourLibrary.Palettes.Where(p => Group(p) == group))
        {
            var bar = new StackPanel { Orientation = Orientation.Horizontal };
            double w = Math.Max(14, 72.0 / p.Colors.Length);
            foreach (var h in p.Colors) { TryHex(h, out var c); bar.Children.Add(new Border { Width = w, Height = 24, Background = new SolidColorBrush(c) }); }
            bool current = _currentList is not null && ColourLibrary.Same(p.Colors, _currentList);
            var frame = new Border
            {
                Child = bar, CornerRadius = new CornerRadius(5), ClipToBounds = true, HorizontalAlignment = HorizontalAlignment.Left,
                BorderBrush = current ? Accent() : new SolidColorBrush(Color.FromArgb(90, 128, 128, 128)), BorderThickness = new Thickness(current ? 2 : 1),
            };
            var cell = new StackPanel { Margin = new Thickness(0, 0, 10, 8), Cursor = Cursors.Hand, Width = 96, ToolTip = L.T(p.Name) + (current ? L.T(" (in use)") : "") + ": " + string.Join(" ", p.Colors.Select(c => "#" + c)) };
            cell.Children.Add(frame);
            cell.Children.Add(new TextBlock { Text = L.T(p.Name) + (current ? " ✓" : ""), FontSize = 11, Margin = new Thickness(1, 2, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis });
            var cols = p.Colors;
            cell.MouseLeftButtonUp += (_, _) => { SelectedPalette = cols; DialogResult = true; };
            _palPanel.Children.Add(cell);
        }
    }

    Brush Accent() => TryFindResource("AccentFillColorDefaultBrush") as Brush ?? Brushes.DodgerBlue;

    Border Swatch(string hex, double size, string kind = "")
    {
        TryHex(hex, out var c);
        var b = new Border
        {
            Width = size, Height = size, Margin = new Thickness(0, 0, 6, 6), CornerRadius = new CornerRadius(5), Background = new SolidColorBrush(c),
            BorderThickness = new Thickness(1), Cursor = Cursors.Hand, ToolTip = "#" + hex.TrimStart('#').ToUpperInvariant(), Tag = kind,
        };
        b.MouseLeftButtonDown += (_, e) => { SetColor(c); if (e.ClickCount == 2) DialogResult = true; };
        _swatches.Add((b, hex.TrimStart('#').ToUpperInvariant()));
        return b;
    }

    WrapPanel SwatchRow(IEnumerable<string> hexes)
    {
        var w = new WrapPanel { MaxWidth = BodyW };
        foreach (var h in hexes) w.Children.Add(Swatch(h, 26));
        return w;
    }

    /// <summary>Outline every swatch that is the colour in use; mark the recommended one.</summary>
    void Mark()
    {
        string cur = Hex(SelectedColor);
        var accent = Accent(); var plain = new SolidColorBrush(Color.FromArgb(90, 128, 128, 128));
        foreach (var (b, h) in _swatches)
        {
            bool on = h == cur;
            b.BorderBrush = on ? accent : plain;
            b.BorderThickness = new Thickness(on ? 3 : 1);
        }
        if (_rec is not null)
        {
            _recState.Text = _rec == cur ? L.T("✓ in use") : "";
            if (_use is not null) _use.Visibility = _rec == cur ? Visibility.Collapsed : Visibility.Visible;   // user: no button once it's used
        }
    }

    void FromRgbFields()
    {
        if (_updating) return;
        var v = new byte[3];
        for (int i = 0; i < 3; i++)
            if (!byte.TryParse(_rgb[i].Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out v[i])) return;
        SetColor(Color.FromRgb(v[0], v[1], v[2]), fromRgb: true);
    }

    static void Hook(Canvas c, Action<Point> onPoint)
    {
        c.MouseLeftButtonDown += (_, e) => { c.CaptureMouse(); onPoint(e.GetPosition(c)); };
        c.MouseMove += (_, e) => { if (c.IsMouseCaptured) onPoint(e.GetPosition(c)); };
        c.MouseLeftButtonUp += (_, _) => c.ReleaseMouseCapture();
    }

    void SetColor(Color c, bool fromHex = false, bool fromRgb = false)
    {
        var (h, s, v) = ToHsv(c);
        if (s > 0 && v > 0) _h = h;          // keep the hue for greys/black so the square doesn't jump
        _s = s; _v = v;
        Update(true, fromHex, fromRgb, exact: c);
    }

    void Update(bool notify, bool fromHex = false, bool fromRgb = false, Color? exact = null)
    {
        _updating = true;
        SelectedColor = exact ?? FromHsv(_h, _s, _v);       // a typed / clicked colour stays exact (no HSV rounding)
        _square.Background = new SolidColorBrush(FromHsv(_h, 1, 1));
        Canvas.SetLeft(_sqThumb, _s * SqW - 8); Canvas.SetTop(_sqThumb, (1 - _v) * SqH - 8);
        _sqThumb.Stroke = _v > 0.6 && _s < 0.4 ? Brushes.Black : Brushes.White;
        Canvas.SetLeft(_hueThumb, -3); Canvas.SetTop(_hueThumb, _h / 360 * SqH - 3);
        _newSwatch.Background = new SolidColorBrush(SelectedColor);
        if (!fromHex) _hex.Text = Hex(SelectedColor);
        if (!fromRgb) { _rgb[0].Text = SelectedColor.R.ToString(CultureInfo.InvariantCulture); _rgb[1].Text = SelectedColor.G.ToString(CultureInfo.InvariantCulture); _rgb[2].Text = SelectedColor.B.ToString(CultureInfo.InvariantCulture); }
        _updating = false;
        Mark();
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

    internal static (double h, double s, double v) ToHsv(Color c)
    {
        double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0;
        double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), d = max - min;
        double h = d == 0 ? 0 : max == r ? 60 * (((g - b) / d) % 6) : max == g ? 60 * ((b - r) / d + 2) : 60 * ((r - g) / d + 4);
        if (h < 0) h += 360;
        return (h, max == 0 ? 0 : d / max, max);
    }

    internal static Color FromHsv(double h, double s, double v)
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
