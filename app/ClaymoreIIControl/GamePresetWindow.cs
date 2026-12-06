using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using ClaymoreIIControl.Services;

namespace ClaymoreIIControl;

/// <summary>v1.13 (F11): "New game preset…" — pick the keys a game uses; they get one bright colour (per-key colours,
/// [fixed]) and the rest of the keyboard dims (the preset's brightness). Starts from a copy of the preset being edited,
/// so the dimmed rest keeps its effect. Nothing new in the bridge: fixed keys already beat the effect and have their own
/// brightness ([keyboard] fixed_brightness).</summary>
public sealed class GamePresetWindow : Window
{
    /// <summary>Key sets offered as chips (name, keys, on at the start).</summary>
    static readonly (string Name, string[] Keys, bool On)[] Sets =
    {
        ("W A S D", new[] { "W", "A", "S", "D" }, true),
        ("Q E R F", new[] { "Q", "E", "R", "F" }, true),
        ("1–5", new[] { "1", "2", "3", "4", "5" }, true),
        ("Space, Shift, Ctrl", new[] { "Space", "LeftShift", "LeftCtrl" }, true),
        ("Tab, Esc", new[] { "Tab", "Esc" }, false),
        ("Z X C V", new[] { "Z", "X", "C", "V" }, false),
        ("G T", new[] { "G", "T" }, false),
        ("6–0", new[] { "6", "7", "8", "9", "0" }, false),
        ("F1–F4", new[] { "F1", "F2", "F3", "F4" }, false),
        ("Arrows", new[] { "Up", "Left", "Down", "Right" }, false),
    };

    readonly List<ToggleButton> _chips = new();
    readonly TextBox _name = new() { Width = 260 };
    readonly Slider _dim = new() { Minimum = 0, Maximum = 60, Value = 15, Width = 200, IsSnapToTickEnabled = true, TickFrequency = 5, VerticalAlignment = VerticalAlignment.Center };
    readonly TextBlock _dimValue = new() { Width = 44, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
    readonly Button _colourBtn = new() { Width = 44, Height = 24, MinWidth = 0, Padding = new Thickness(0) };
    readonly TextBlock _error = new() { Foreground = Brushes.IndianRed, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) };
    Color _colour = Color.FromRgb(0xFF, 0x3B, 0x30);

    public string PresetName => _name.Text.Trim();
    public string ColourHex => ColorPickerWindow.Hex(_colour);
    public int RestBrightness => (int)_dim.Value;
    public string[] Keys => _chips.Where(c => c.IsChecked == true).SelectMany(c => (string[])c.Tag).Distinct().ToArray();

    public GamePresetWindow(string from, IEnumerable<string> recent)
    {
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        var root = new StackPanel();
        root.Children.Add(Ui.Sub(L.F($"Pick the keys your game uses. They stay bright while the rest of the keyboard dims. Your new preset starts as a copy of “{from}”."), 0, 10));

        var chips = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
        foreach (var (n, keys, on) in Sets)
        {
            var t = new ToggleButton { Content = L.T(n), Tag = keys, IsChecked = on, Margin = new Thickness(0, 0, 6, 6), Padding = new Thickness(10, 4, 10, 4) };
            System.Windows.Automation.AutomationProperties.SetName(t, L.T("Game keys ") + L.T(n));
            _chips.Add(t);
            chips.Children.Add(t);
        }
        root.Children.Add(chips);

        root.Children.Add(Row(L.T("Key colour"), _colourBtn));
        SetSwatch();
        _colourBtn.Click += (_, _) =>
        {
            var d = new ColorPickerWindow(_colour, recent, L.T("Colour of the game keys")) { Owner = this };
            if (d.ShowDialog() == true) { _colour = d.SelectedColor; SetSwatch(); }
        };
        System.Windows.Automation.AutomationProperties.SetName(_colourBtn, L.T("Key colour"));

        var dimRow = new StackPanel { Orientation = Orientation.Horizontal };
        dimRow.Children.Add(_dim); dimRow.Children.Add(_dimValue);
        _dim.ValueChanged += (_, _) => _dimValue.Text = $"{(int)_dim.Value}%";
        _dimValue.Text = $"{(int)_dim.Value}%";
        System.Windows.Automation.AutomationProperties.SetName(_dim, L.T("Rest of the keyboard"));
        root.Children.Add(Row(L.T("Rest of the keyboard"), dimRow));

        _name.Text = UniqueName(L.T("Game Preset"));
        root.Children.Add(Row(L.T("Preset name"), _name));
        root.Children.Add(_error);
        root.Children.Add(Ui.Foot(L.T("To use this preset automatically when the game is in the foreground, add the game in Apps & Games.")));

        var ok = new Button { Content = L.T("Create"), Width = 90, IsDefault = true, Style = (Style)FindResource("AccentButtonStyle") };
        ok.Click += (_, _) =>
        {
            string? err = Keys.Length == 0 ? L.T("Choose at least one group of keys.")
                : ProfileStore.Validate(PresetName) ?? (ProfileStore.Exists(PresetName) ? L.T("A preset with that name already exists") : null);
            if (err is null) DialogResult = true; else _error.Text = err;
        };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
        buttons.Children.Add(ok);
        buttons.Children.Add(new Button { Content = L.T("Cancel"), Width = 90, IsCancel = true, Margin = new Thickness(8, 0, 0, 0) });
        root.Children.Add(buttons);
        Ui.MakeCardWindow(this, L.T("New Game Preset"), root, 420, 520);
    }

    static UIElement Row(string label, UIElement control)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
        p.Children.Add(Ui.Themed(new TextBlock { Text = label, Width = 150, VerticalAlignment = VerticalAlignment.Center }, TextBlock.ForegroundProperty, "TextBrush"));
        p.Children.Add(control);
        return p;
    }

    void SetSwatch() => _colourBtn.Background = new SolidColorBrush(_colour);

    static string UniqueName(string stem)
    {
        string n = stem;
        for (int i = 2; ProfileStore.Exists(n); i++) n = $"{stem} {i}";
        return n;
    }

    /// <summary>Makes the preset: a copy of <paramref name="from"/>, dimmed, the game keys in one colour at full brightness.</summary>
    public void Create(string from)
    {
        LookStore.Create(PresetName, from);
        var p = new IniFile(LookStore.FileOf(PresetName));
        p.Set("effect", "brightness", RestBrightness.ToString(System.Globalization.CultureInfo.InvariantCulture));
        p.Set("keyboard", "fixed_brightness", "100");
        foreach (var k in Keys) p.Set("fixed", k, ColourHex);
        p.Save();
    }
}
