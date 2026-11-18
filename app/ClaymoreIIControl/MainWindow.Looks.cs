using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ClaymoreIIControl.Services;

namespace ClaymoreIIControl;

/// <summary>v1.6 looks (Lighting › Looks): all lighting settings are saved into the look being edited
/// (<see cref="_lookIni"/>); a profile names its look ([profile] look). Editing a look changes every profile using it.</summary>
public partial class MainWindow
{
    string? _look;
    IniFile _lookIni = new(Path.Combine(Path.GetTempPath(), "claymore-nolook.ini"));

    bool LookOwnsBattery => _lookIni.Get("battery", "own") == "true";

    /// <summary>Starts editing a look (null = the first one; a fresh look is made when there is none).</summary>
    void EditLook(string? name)
    {
        if (name is null || !ProfileStore.Exists(name))
        {
            name = ProfileStore.List().FirstOrDefault();
            if (name is null) { name = SlotStore.Name(_slot) + " look"; LookStore.Create(name, null); LookStore.SetLook(_slot, name); }
        }
        _look = name;
        _lookIni = new IniFile(LookStore.FileOf(name));
    }

    /// <summary>The active profile's look file (what the keyboard shows now).</summary>
    IniFile ActiveLookIni() => LookStore.LookOf(_slot) is { } l && ProfileStore.Exists(l) ? new IniFile(LookStore.FileOf(l)) : _lookIni;

    void FillLooks()
    {
        bool was = _loading; _loading = true;
        LookBox.Items.Clear();
        foreach (var n in ProfileStore.List())
        {
            var used = LookStore.UsedBy(n);
            LookBox.Items.Add(new ComboBoxItem { Content = used.Count > 0 ? $"{n}  ·  used by {string.Join(", ", used)}" : n, Tag = n });
            if (n.Equals(_look, StringComparison.OrdinalIgnoreCase)) LookBox.SelectedIndex = LookBox.Items.Count - 1;
        }
        var u = _look is null ? new List<string>() : LookStore.UsedBy(_look);
        LookDelete.IsEnabled = _look is not null && u.Count == 0;
        LookUse.IsEnabled = _look is not null && !string.Equals(LookStore.LookOf(_slot), _look, StringComparison.OrdinalIgnoreCase);
        LookInfo.Text = u.Count == 0 ? "No profile uses this preset yet — changes show on the keyboard once a profile uses it."
            : $"Changes show in every profile that uses this preset ({string.Join(", ", u)}).";
        _loading = was;
    }

    internal void Look_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || LookBox.SelectedItem is not ComboBoxItem { Tag: string n } || n == _look) return;
        FlushPending();
        EditLook(n);
        LoadValues();
    }

    string? AskLookName(string title, string initial)
    {
        var d = new InputDialog(title, "Preset name", initial, n => ProfileStore.Validate(n) ?? (ProfileStore.Exists(n) ? "A preset with that name already exists" : null)) { Owner = this };
        return d.ShowDialog() == true ? d.Value : null;
    }

    internal void LookNew_Click(object sender, RoutedEventArgs e)
    {
        if (AskLookName("New preset", "New preset") is not { } n) return;
        FlushPending();
        LookStore.Create(n, null); EditLook(n); LoadValues();
    }

    internal void LookDuplicate_Click(object sender, RoutedEventArgs e)
    {
        if (_look is null || AskLookName("Duplicate preset", _look + " copy") is not { } n) return;
        FlushPending();
        LookStore.Create(n, _look); EditLook(n); LoadValues();
    }

    internal void LookRename_Click(object sender, RoutedEventArgs e)
    {
        if (_look is null || AskLookName("Rename preset", _look) is not { } n) return;
        FlushPending();
        try { LookStore.Rename(_look, n); EditLook(n); _slotIni.Load(); }
        catch (Exception ex) { StatusText.Text = "Couldn't rename: " + ex.Message; }
        LoadValues();
    }

    internal void LookDelete_Click(object sender, RoutedEventArgs e)
    {
        if (_look is null || LookStore.UsedBy(_look).Count > 0) return;
        if (!Dialog.Confirm(this, $"Delete the preset “{_look}”?", "No profile uses it. This can't be undone.", "Delete", danger: true)) return;
        FlushPending();
        ProfileStore.Delete(_look);
        EditLook(LookStore.LookOf(_slot));
        LoadValues();
    }

    /// <summary>The active profile uses the look being edited.</summary>
    internal void LookUse_Click(object sender, RoutedEventArgs e)
    {
        if (_look is null) return;
        FlushPending();
        LookStore.SetLook(_slot, _look); _slotIni.Load();
        LoadValues();
    }

    /// <summary>Tray "Lighting preset": the active profile uses it.</summary>
    void ApplyLook(string name)
    {
        if (!ProfileStore.Exists(name)) return;
        FlushPending();
        LookStore.SetLook(_slot, name); _slotIni.Load();
        EditLook(name);
        if (IsVisible) LoadValues();
    }

    /// <summary>Lighting › Battery lights: this look gets its own battery lights (a copy of the PC-wide ones).</summary>
    internal void OwnBattery_Click(object sender, RoutedEventArgs e)
    {
        bool on = OwnBatteryBox.IsChecked == true;
        FlushPending();
        _ini.Load(); _lookIni.Load();
        if (on) foreach (var k in LookStore.BatteryKeys) if (_ini.Get("battery", k) is { } v && _lookIni.Get("battery", k) is null) _lookIni.Set("battery", k, v);
        _lookIni.Set("battery", "own", on ? "true" : "false");
        _lookIni.Save();
        LoadValues();
    }

    static readonly string[] DefaultBars = { "3DDC84", "3DDC84", "F5B942", "FF4D4D" };
    string[] BarColors()
    {
        var p = (Get("battery", "bar_colors", "") ?? "").Split(',', StringSplitOptions.TrimEntries);
        return Enumerable.Range(0, 4).Select(i => i < p.Length && p[i].Length == 6 ? p[i] : DefaultBars[i]).ToArray();
    }

    /// <summary>Battery bar colour for 4 / 3 / 2 / 1 lit bars (Tag 0–3).</summary>
    internal void BarColor_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string t } b || !int.TryParse(t, out int i)) return;
        var cur = (b.Background as SolidColorBrush)?.Color ?? Colors.White;
        var dlg = new ColorPickerWindow(cur, _app.RecentColors, $"Colour with {4 - i} bar(s) lit") { Owner = this };
        if (dlg.ShowDialog() != true) return;
        var bars = BarColors(); bars[i] = ColorPickerWindow.Hex(dlg.SelectedColor);
        SetSwatch(b, bars[i]);
        Set("battery", "bar_colors", string.Join(",", bars));
        FlushPending();
    }

    void LoadLookValues()
    {
        LocksOnBox.IsChecked = GetB("locks", "on", false);
        SetSwatch(LockColorBtn, Get("locks", "color", "FFFFFF"));
        OwnBatteryBox.IsChecked = LookOwnsBattery;
        OwnBatteryNote.Text = LookOwnsBattery ? $"These battery lights belong to the preset “{_look}”." : "These battery lights are the same for every preset (PC-wide).";
        var bars = BarColors();
        Button[] btn = { Bar4Btn, Bar3Btn, Bar2Btn, Bar1Btn };
        for (int i = 0; i < 4; i++) SetSwatch(btn[i], bars[i]);
        FillProfileLook();
    }
}
