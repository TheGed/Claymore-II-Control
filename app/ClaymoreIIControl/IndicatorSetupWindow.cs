using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using ClaymoreIIControl.Services;

namespace ClaymoreIIControl;

/// <summary>
/// "Find the indicator lights": the battery indicator (logo + light bars, top-left of the keyboard) has LEDs whose
/// ids aren't documented anywhere. The bridge lights six hidden LEDs at a time, each in its own colour (IND ROUND n);
/// the user clicks the colours that showed up. A last step puts the found lights in left-to-right order. The result is
/// stored as [battery] indicator_leds, which the bridge then colours like keys.
/// </summary>
public sealed class IndicatorSetupWindow : Window
{
    static readonly (string Name, Color Color)[] Palette =
    {
        ("Red", Color.FromRgb(255, 0, 0)), ("Green", Color.FromRgb(0, 220, 0)), ("Blue", Color.FromRgb(0, 80, 255)),
        ("Yellow", Color.FromRgb(255, 230, 0)), ("Cyan", Color.FromRgb(0, 230, 230)), ("Magenta", Color.FromRgb(255, 0, 255)),
    };

    readonly BridgeClient _bridge;
    readonly IniFile _ini;
    readonly string _oldMode;
    readonly TextBlock _title = new() { FontSize = 20, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
    readonly TextBlock _text = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 14) };
    readonly TextBlock _status = new() { Opacity = 0.7, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 12, 0, 0) };
    readonly WrapPanel _colors = new();
    readonly Button _next = new() { Width = 150, IsDefault = true };
    readonly Button _finish = new() { Content = "All lights respond", Width = 150, Margin = new Thickness(8, 0, 0, 0) };
    readonly Button _undo = new() { Content = "Undo", Width = 90, Margin = new Thickness(8, 0, 0, 0), Visibility = Visibility.Collapsed };
    readonly DispatcherTimer _keepAlive = new() { Interval = TimeSpan.FromSeconds(3) };
    readonly List<int> _found = new();          // ids that light something on the indicator
    readonly List<int> _order = new();          // the same ids, left to right (last step)
    int[] _ids = [];                            // ids lit in the current round, in palette order
    int _round, _rounds = 1;
    bool _ordering, _saved;
    string _command = "";

    public IndicatorSetupWindow(BridgeClient bridge, IniFile ini)
    {
        _bridge = bridge; _ini = ini;
        Title = "Find the indicator lights";
        Width = 560; SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        _ini.Load();
        _oldMode = _ini.Get("battery", "indicator") ?? "default";

        _next.Style = (Style)FindResource("AccentButtonStyle");
        _next.Click += async (_, _) => await Next();
        _finish.Click += async (_, _) => await StartOrdering();
        _undo.Click += (_, _) => { if (_order.Count > 0) _order.RemoveAt(_order.Count - 1); ShowOrder(); };
        var cancel = new Button { Content = "Cancel", Width = 90, IsCancel = true, Margin = new Thickness(8, 0, 0, 0) };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 20, 0, 0) };
        buttons.Children.Add(_next); buttons.Children.Add(_finish); buttons.Children.Add(_undo); buttons.Children.Add(cancel);
        var root = new StackPanel { Margin = new Thickness(24) };
        root.Children.Add(_title); root.Children.Add(_text); root.Children.Add(_colors); root.Children.Add(_status); root.Children.Add(buttons);
        Content = root;

        _keepAlive.Tick += async (_, _) => { if (_command.Length > 0) await _bridge.IndAsync(_command); };
        Loaded += async (_, _) => await Begin();
        Closed += async (_, _) =>
        {
            _keepAlive.Stop();
            await _bridge.IndAsync("OFF");
            if (!_saved && _oldMode != "lighting") WriteIni("indicator", _oldMode);     // cancelled: put the old mode back
        };
    }

    void WriteIni(string key, string value)
    {
        try { _ini.Load(); _ini.Set("battery", key, value); _ini.Save(); } catch { }
    }

    async Task Begin()
    {
        _title.Text = "Look at the battery lights";
        _text.Text = "They are at the top-left of the keyboard: the logo and the small light bars next to it.\n\n" +
                     "In each step some hidden lights are switched on, each in a different colour. Click every colour you can see " +
                     "on the battery lights, then press Next. If nothing changed, just press Next.";
        // the bars only take colours while the indicator follows the lighting
        if (_oldMode != "lighting") { WriteIni("indicator", "lighting"); _status.Text = "Switching the indicator to “follows the lighting”…"; await Task.Delay(1800); }
        await ShowRound();
    }

    async Task ShowRound()
    {
        _command = $"ROUND {_round}" + (_found.Count > 0 ? " " + string.Join(",", _found) : "");
        string? r = await _bridge.IndAsync(_command);
        if (r is null || !r.StartsWith("IND ids="))
        {
            _status.Text = "The keyboard service didn't answer. Check that the keyboard is connected, then open this window again.";
            _next.IsEnabled = _finish.IsEnabled = false; _command = "";
            return;
        }
        var kv = r.Split(' ').Skip(1).Select(p => p.Split('=', 2)).Where(p => p.Length == 2).ToDictionary(p => p[0], p => p[1]);
        _ids = kv["ids"].Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray();
        _rounds = int.TryParse(kv.GetValueOrDefault("rounds"), out int n) ? n : 1;
        _colors.Children.Clear();
        for (int i = 0; i < _ids.Length; i++)
            _colors.Children.Add(new ToggleButton { Content = Palette[i].Name, Tag = _ids[i], Width = 78, Height = 44, Margin = new Thickness(0, 0, 6, 6),
                                                    Background = new SolidColorBrush(Palette[i].Color), Foreground = Brushes.Black, FontWeight = FontWeights.SemiBold });
        _next.Content = _round + 1 < _rounds ? "Next" : "Finish";
        _finish.IsEnabled = _found.Count > 0;
        _status.Text = $"Step {_round + 1} of {_rounds}" + (_found.Count > 0
            ? $"  ·  {_found.Count} light(s) found so far — they are white now. When every battery light is white or coloured, press “All lights respond”."
            : "  ·  most keyboards are done after the first two steps.");
        _keepAlive.Start();
    }

    async Task Next()
    {
        if (_ordering) { Save(); return; }
        foreach (ToggleButton b in _colors.Children)
            if (b.IsChecked == true && b.Tag is int id && !_found.Contains(id)) _found.Add(id);
        if (_round + 1 < _rounds && _found.Count < 6) { _round++; await ShowRound(); }
        else await StartOrdering();
    }

    async Task StartOrdering()
    {
        foreach (ToggleButton b in _colors.Children.OfType<ToggleButton>())
            if (b.IsChecked == true && b.Tag is int id && !_found.Contains(id)) _found.Add(id);
        if (_found.Count == 0)
        {
            _keepAlive.Stop(); _command = ""; await _bridge.IndAsync("OFF");
            _title.Text = "No light responded";
            _text.Text = "None of the hidden lights changed the battery indicator. On this keyboard the indicator can't be coloured " +
                         "live, so it keeps the colour of the active onboard profile. Nothing was changed.";
            _colors.Children.Clear(); _status.Text = "";
            _next.Visibility = _finish.Visibility = Visibility.Collapsed;
            return;
        }
        _ordering = true;
        _finish.Visibility = Visibility.Collapsed; _undo.Visibility = Visibility.Visible;
        _next.Content = "Save";
        if (_found.Count == 1) { _order.Add(_found[0]); Save(); return; }
        _command = "SHOW " + string.Join(",", _found);
        await _bridge.IndAsync(_command);
        _title.Text = "Last step: left to right";
        _text.Text = "Every found light now has its own colour. Click the colours in the order you see them on the keyboard, from left to right.";
        _colors.Children.Clear();
        for (int i = 0; i < _found.Count; i++)
        {
            int id = _found[i];
            var b = new Button { Content = Palette[i].Name, Width = 78, Height = 44, Margin = new Thickness(0, 0, 6, 6),
                                 Background = new SolidColorBrush(Palette[i].Color), Foreground = Brushes.Black, FontWeight = FontWeights.SemiBold };
            b.Click += (_, _) => { if (!_order.Contains(id)) _order.Add(id); ShowOrder(); };
            _colors.Children.Add(b);
        }
        ShowOrder();
    }

    void ShowOrder()
    {
        _status.Text = _order.Count == 0 ? "Nothing clicked yet."
            : "Order: " + string.Join("  →  ", _order.Select(id => Palette[_found.IndexOf(id)].Name));
    }

    void Save()
    {
        foreach (int id in _found) if (!_order.Contains(id)) _order.Add(id);      // anything not clicked goes last
        WriteIni("indicator_leds", string.Join(",", _order));
        _saved = true;
        DialogResult = true;
    }
}
