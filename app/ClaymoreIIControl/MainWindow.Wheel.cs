using System.Windows;
using System.Windows.Controls;
using ClaymoreIIControl.Services;

namespace ClaymoreIIControl;

/// <summary>Profiles → Wheel tab (v1.5): the wheel's mode, ready-made shortcut pairs, the next-mode key and the modes
/// it steps through ([wheel] cycle_key, cycle), the hold key and its mode ([wheel] hold_key, hold) and the on-screen
/// note ([wheel] hint, global). All but the note belong to the profile. The bridge gives the two keys the jobs
/// "wheel:cycle" / "wheel:hold" unless they have a macro of their own.</summary>
public partial class MainWindow
{
    static readonly (string Tag, string Label)[] WheelModes =
    {
        // v1.24 (spec B §8): one set of names everywhere (and translated: three were English in every language)
        ("volume", L.T("Volume")), ("scroll", L.T("Vertical scroll")), ("hscroll", L.T("Horizontal scroll")), ("zoom", L.T("Zoom")),
        ("brightness", L.T("Screen brightness")), ("macros", L.T("Shortcuts / macros")),
    };

    /// <summary>Ready-made pairs for "Shortcut or macro per direction": (label, turning up, turning down).</summary>
    static readonly (string Label, string Up, string Down)[] WheelPresets =
    {
        ("Brush size in image editors  ( ] / [ )", "key:RightBracket", "key:LeftBracket"),
        ("Redo / undo  (Ctrl+Y / Ctrl+Z)", "key:Ctrl+Y", "key:Ctrl+Z"),
        ("Previous / next tab  (Ctrl+Shift+Tab / Ctrl+Tab)", "key:Ctrl+Shift+Tab", "key:Ctrl+Tab"),
        ("Arrow keys right / left  (frame by frame)", "key:Right", "key:Left"),
        ("Arrow keys up / down", "key:Up", "key:Down"),
        ("Page up / page down", "key:PageUp", "key:PageDown"),
        ("Zoom keys  (Ctrl+= / Ctrl+-)", "key:Ctrl+Equals", "key:Ctrl+Minus"),
        ("Next / previous track", "media:next", "media:prev"),
    };

    string WheelKey(string which) => Get("wheel", which, which == "cycle_key" ? "M3" : "M4");

    /// <summary>What a key does by itself because it is the profile's next-mode or hold key (null = nothing).</summary>
    string? BuiltInAction(string key) =>
        key.Equals(WheelKey("cycle_key"), StringComparison.OrdinalIgnoreCase) ? L.T("next wheel mode")
        : key.Equals(WheelKey("hold_key"), StringComparison.OrdinalIgnoreCase) ? L.T("hold for the second wheel mode")
        : MKeyMedia(key) is not null ? "nothing"
        : null;

    /// <summary>M1–M4's own media function (verified wired 2026-11-13); only used when the key is set to "own".</summary>
    static string? MKeyMedia(string key) => key switch
    {
        "M1" => L.T("previous track"), "M2" => L.T("next track"), "M3" => "play / pause", "M4" => "mute", _ => null
    };

    bool _wheelUiReady;

    void InitWheelUi()
    {
        if (_wheelUiReady) return;
        _wheelUiReady = true;
        WheelPreset.Items.Add(new ComboBoxItem { Content = L.T("Ready-made shortcuts…"), IsEnabled = false });
        foreach (var p in WheelPresets) WheelPreset.Items.Add(new ComboBoxItem { Content = p.Label, Tag = p });
        WheelPreset.SelectedIndex = 0;
        foreach (var (tag, label) in WheelModes)
        {
            var cb = new CheckBox { Content = label, Tag = tag, MinHeight = 32, Margin = new Thickness(0, 0, 16, 0) };
            cb.Checked += WheelCycle_Click; cb.Unchecked += WheelCycle_Click;
            WheelCyclePanel.Children.Add(cb);
            WheelHoldBox.Items.Add(new ComboBoxItem { Content = label, Tag = tag });
        }
        // the keys that can take the jobs: none, the numpad's M keys, then every key with its local label
        foreach (var box in new[] { WheelCycleKeyBox, WheelHoldKeyBox })
        {
            box.Items.Add(new ComboBoxItem { Content = L.T("None"), Tag = "none" });
            foreach (var m in new[] { "M1", "M2", "M3", "M4" }) box.Items.Add(new ComboBoxItem { Content = m + L.T(" (numpad)"), Tag = m });
            foreach (var n in KeyboardLayout.NamesFor(true).Concat(new[] { "Backslash" }).Distinct()
                         .Where(n => n is not ("LogoLeft" or "LogoRight" or "Fn")))
                box.Items.Add(new ComboBoxItem { Content = KeyboardLayout.DisplayName(n), Tag = n });
        }
        MacroWheelAct.Items.Add(new ComboBoxItem { Content = L.T("Next wheel mode"), Tag = "cycle" });
        MacroWheelAct.Items.Add(new ComboBoxItem { Content = L.T("Hold for the second wheel mode"), Tag = "hold" });
        foreach (var (tag, label) in WheelModes) MacroWheelAct.Items.Add(new ComboBoxItem { Content = L.T("Wheel: ") + label, Tag = tag });
        MacroWheelAct.SelectedIndex = 0;
    }

    /// <summary>Shows the profile's wheel extras and the global note setting (called while loading values).</summary>
    void LoadWheelExtras()
    {
        InitWheelUi();
        var cycle = Get("wheel", "cycle", "volume,scroll,zoom").Split(',', StringSplitOptions.TrimEntries);
        foreach (CheckBox cb in WheelCyclePanel.Children) cb.IsChecked = cycle.Contains(cb.Tag as string);
        SelectTag(WheelHoldBox, Get("wheel", "hold", "hscroll"));
        SelectTag(WheelCycleKeyBox, WheelKey("cycle_key"));
        SelectTag(WheelHoldKeyBox, WheelKey("hold_key"));
        WheelHintBox.IsChecked = GetB("wheel", "hint", true);
    }

    void WheelCycle_Click(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        var on = WheelCyclePanel.Children.OfType<CheckBox>().Where(c => c.IsChecked == true).Select(c => (string)c.Tag).ToList();
        if (on.Count < 2 && sender is CheckBox last) { _loading = true; last.IsChecked = true; _loading = false; }      // v2.0.6 (review): the box shows what stays in use
        if (on.Count < 2) { StatusText.Text = L.T("Pick at least two modes to step through"); return; }
        Set("wheel", "cycle", string.Join(",", on));
        FlushPending();
    }

    internal void WheelHold_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || WheelHoldBox.SelectedItem is not ComboBoxItem { Tag: string t }) return;
        Set("wheel", "hold", t);
        FlushPending();
    }

    internal void WheelKeyBox_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || sender is not ComboBox { Tag: string which } box || box.SelectedItem is not ComboBoxItem { Tag: string key }) return;
        // one key can't do both jobs
        var other = box == WheelCycleKeyBox ? WheelHoldKeyBox : WheelCycleKeyBox;
        if (key != "none" && (other.SelectedItem as ComboBoxItem)?.Tag as string == key)
        {
            Set("wheel", other == WheelCycleKeyBox ? "cycle_key" : "hold_key", "none");
            bool was = _loading; _loading = true; SelectTag(other, "none"); _loading = was;
        }
        Set("wheel", which, key);
        FlushPending();
        string? own = key == "none" ? null : KeysIni().Get("keys", key);
        StatusText.Text = own is { Length: > 0 }
            ? L.F($"{key} already has a macro ({own}); remove the macro in Macros & Wheel to use this key here")
            : key == "none" ? L.T("No key assigned") : $"{key}: " + BuiltInAction(key);
        UpdateKeyTips();
    }

    internal void WheelHintBox_Click(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        Set("wheel", "hint", WheelHintBox.IsChecked == true ? "1" : "0");
        FlushPending();
    }

    internal void WheelPreset_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (WheelPreset.SelectedItem is not ComboBoxItem { Tag: ValueTuple<string, string, string> p }) return;
        var ini = KeysIni();
        ini.Set("keys", "WheelUp", p.Item2); ini.Set("keys", "WheelDown", p.Item3); ini.Save();
        WheelPreset.SelectedIndex = 0;
        RefreshMacroList();
        StatusText.Text = L.T("Wheel: ") + p.Item1.Split("  ")[0];
    }

    /// <summary>Profiles → Wheel: edit the two directions in the macro editor.</summary>
    internal void WheelEditKeys_Click(object sender, RoutedEventArgs e)
    {
        Select("Macros");
        MacroKey.SelectedItem = "Wheel";
        ShowMacro();
    }

    /// <summary>Macro editor → the wheel's mode and switching settings.</summary>
    internal void WheelSettings_Click(object sender, RoutedEventArgs e) => Select("Macros", "Wheel");
}
