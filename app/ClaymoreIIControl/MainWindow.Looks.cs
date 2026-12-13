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

    /// <summary>Starts editing a look (null = the first one; a fresh look is made when there is none).</summary>
    void EditLook(string? name)
    {
        if (name is null || !ProfileStore.Exists(name))
        {
            name = ProfileStore.List().FirstOrDefault();
            if (name is null) { name = SlotStore.Name(_slot) + " preset"; LookStore.Create(name, null); LookStore.SetLook(_slot, name); }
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
            LookBox.Items.Add(new ComboBoxItem { Content = n, Tag = n,   // v1.20 (review UX-6): "used by" made the box cut off; the line beside it says "Shared by"
                ToolTip = used.Count > 0 ? L.F($"{n}  ·  used by {string.Join(", ", used)}") : null });
            if (n.Equals(_look, StringComparison.OrdinalIgnoreCase)) LookBox.SelectedIndex = LookBox.Items.Count - 1;
        }
        var u = _look is null ? new List<string>() : LookStore.UsedBy(_look);
        LookDelete.IsEnabled = _look is not null && u.Count == 0;
        LookUse.IsEnabled = _look is not null && !string.Equals(LookStore.LookOf(_slot), _look, StringComparison.OrdinalIgnoreCase);
        // v1.12 (D3): say "shared" only when more than the active profile uses it
        LookInfo.Text = u.Count == 0 ? L.T("No profile uses this preset yet.")
            : u.Count == 1 ? L.F($"The lighting of {u[0]}.")
            : L.F($"Shared by {string.Join(", ", u)}: changes apply to every profile that uses this preset.");
        _loading = was;
        UpdatePreview();
    }

    // ---- v1.9.6 (user picked "live preview + banner"): a preset that isn't the profile's shows on the keyboard -------
    bool Previewing => _look is not null && LookStore.LookOf(_slot) is { } l && !l.Equals(_look, StringComparison.OrdinalIgnoreCase);
    bool _previewSent;
    bool PreviewPlace => _page == "Lighting" && OnTab("Looks") && IsVisible && WindowState != WindowState.Minimized;

    /// <summary>Shows / hides the banner and tells the bridge (repeated from the status timer while it lasts).</summary>
    void UpdatePreview()
    {
        bool on = Previewing && PreviewPlace;
        var lp = LightingPage;
        if (lp is null) return;
        lp.PreviewBanner.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        if (on)
        {
            string own = LookStore.LookOf(_slot)!;
            var used = LookStore.UsedBy(_look!);
            lp.PreviewText.Text = L.F($"Previewing “{_look}” on the keyboard. Profile {SlotStore.Label(_slot)} still uses “{own}”. ")
                + L.F($"Changes here are saved to “{_look}”") + (used.Count > 0 ? L.F($" and show in profile {string.Join(", ", used)}.") : ".");
            _ = _bridge.CommandAsync("PREVIEW " + _look);
            _previewSent = true;
        }
        else if (_previewSent)
        {
            _ = _bridge.CommandAsync("PREVIEW -");
            _previewSent = false;
        }
    }

    /// <summary>Called on every page / tab change: away from Lighting › Presets, back to the profile's own preset.</summary>
    void EndPreviewIfAway()
    {
        if (!Previewing || PreviewPlace) { UpdatePreview(); return; }
        FlushPending();
        EditLook(LookStore.LookOf(_slot));
        LoadValues();                       // calls FillLooks -> UpdatePreview (ends it)
    }

    internal void PreviewBack_Click(object sender, RoutedEventArgs e)
    {
        FlushPending();
        EditLook(LookStore.LookOf(_slot));
        LoadValues();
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
        var d = new InputDialog(title, L.T("Preset name"), initial, n => ProfileStore.Validate(n) ?? (ProfileStore.Exists(n) ? L.T("A preset with that name already exists") : null)) { Owner = this };
        return d.ShowDialog() == true ? d.Value : null;
    }

    internal void LookNew_Click(object sender, RoutedEventArgs e)
    {
        if (AskLookName(L.T("New preset"), L.T("New preset")) is not { } n) return;
        FlushPending();
        LookStore.Create(n, null); EditLook(n); LoadValues();
    }

    internal void LookDuplicate_Click(object sender, RoutedEventArgs e)
    {
        if (_look is null || AskLookName(L.T("Duplicate preset"), _look + " copy") is not { } n) return;
        FlushPending();
        LookStore.Create(n, _look); EditLook(n); LoadValues();
    }

    // ---- v1.13 (F11): game preset — the game's keys bright in one colour, the rest dimmed -------------------------
    internal void LookGame_Click(object sender, RoutedEventArgs e)
    {
        FlushPending();
        string from = _look ?? LookStore.LookOf(_slot) ?? "";
        if (!ProfileStore.Exists(from)) return;
        var d = new GamePresetWindow(from, _app.RecentColors) { Owner = this };
        if (d.ShowDialog() != true) return;
        try { d.Create(from); }
        catch (Exception ex) { StatusText.Text = L.T("Couldn't create the preset: ") + ex.Message; return; }
        EditLook(d.PresetName); LoadValues();
        StatusText.Text = L.F($"Game preset “{d.PresetName}” created. You're previewing it now. Select “Use for this profile” to assign it.");
    }

    // ---- v1.13 (F13): a preset as a short code (colours and effect only) -------------------------------------------
    internal void LookCopyCode_Click(object sender, RoutedEventArgs e)
    {
        if (_look is null) return;
        FlushPending();
        try
        {
            Clipboard.SetText(PresetCode.Encode(new IniFile(LookStore.FileOf(_look))));
            StatusText.Text = L.F($"Code for “{_look}” copied. Paste it with Manage… › Paste code… on another PC.");
        }
        catch (Exception ex) { StatusText.Text = L.T("Couldn't copy the code: ") + ex.Message; }
    }

    internal void LookPasteCode_Click(object sender, RoutedEventArgs e)
    {
        string initial = "";
        try { if (Clipboard.ContainsText() && Clipboard.GetText().Trim() is { } c && c.StartsWith(PresetCode.Prefix, StringComparison.Ordinal)) initial = c; } catch { }
        List<(string, string, string)>? values = null;
        var d = new InputDialog(L.T("Paste preset code"), L.T("A preset code holds only colours and effect settings: no names, macros or programs."), initial,
            t => { values = PresetCode.Decode(t, out var err); return err; }) { Owner = this };
        if (d.ShowDialog() != true || values is null) return;
        string stem = L.T("Shared preset"), name = stem;
        for (int i = 2; ProfileStore.Exists(name); i++) name = $"{stem} {i}";
        if (AskLookName(L.T("Name the preset"), name) is not { } n) return;
        FlushPending();
        try { PresetCode.CreateFrom(n, values); }
        catch (Exception ex) { StatusText.Text = L.T("Couldn't create the preset: ") + ex.Message; return; }
        EditLook(n); LoadValues();
        StatusText.Text = L.F($"Preset “{n}” added from the code. You're previewing it now. Select “Use for this profile” to assign it.");
    }

    internal void LookRename_Click(object sender, RoutedEventArgs e)
    {
        if (_look is null || AskLookName(L.T("Rename preset"), _look) is not { } n) return;
        FlushPending();
        try { LookStore.Rename(_look, n); EditLook(n); _slotIni.Load(); }
        catch (Exception ex) { StatusText.Text = L.T("Couldn't rename: ") + ex.Message; }
        LoadValues();
    }

    internal void LookDelete_Click(object sender, RoutedEventArgs e)
    {
        if (_look is null || LookStore.UsedBy(_look).Count > 0) return;
        if (!Dialog.Confirm(this, L.F($"Delete the preset “{_look}”?"), L.T("No profile uses it."), L.T("Delete"), danger: true)) return;
        FlushPending();
        if (TakeUndo() is not { } undo) return;   // v2.0.3 (review H3)
        string gone = _look;
        ProfileStore.Delete(_look);
        EditLook(LookStore.LookOf(_slot));
        LoadValues();
        OfferUndo(L.F($"Preset “{gone}” deleted"), undo);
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
        var dlg = new ColorPickerWindow(cur, _app.RecentColors, L.F($"Colour for this many lit bars: {4 - i}")) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        var bars = BarColors(); bars[i] = ColorPickerWindow.Hex(dlg.SelectedColor);
        SetSwatch(b, bars[i]);
        Set("battery", "bar_colors", string.Join(",", bars));
        FlushPending();
        ShowBarPresets();
    }

    // ---- v1.9.6 (user): changeable steps (% for 4 / 3 / 2 bars) for "follows the lighting + charge" and "in my colours" ----
    static readonly int[] DefaultSteps = { 75, 50, 25 };
    int[] BarSteps()
    {
        var p = (Get("battery", "bar_steps", "") ?? "").Split(',', StringSplitOptions.TrimEntries);
        var st = new int[3];
        for (int i = 0; i < 3; i++) if (i >= p.Length || !int.TryParse(p[i], out st[i]) || st[i] < 1 || st[i] > 99 || (i > 0 && st[i] >= st[i - 1])) return (int[])DefaultSteps.Clone();
        return st;
    }

    void ShowBarSteps()
    {
        var st = BarSteps(); var lp = LightingPage;
        lp.BarStep1.Text = st[0].ToString(); lp.BarStep2.Text = st[1].ToString(); lp.BarStep3.Text = st[2].ToString();
        lp.Bar4Label.Text = L.F($"4 bars · over {st[0]}%");
        lp.Bar3Label.Text = L.F($"3 bars · {st[0]}–{st[1] + 1}%");
        lp.Bar2Label.Text = L.F($"2 bars · {st[1]}–{st[2] + 1}%");
        lp.Bar1Label.Text = L.F($"1 bar · {st[2]}% or less");
        ShowIndicatorParts();
    }

    internal void BarSteps_Commit()
    {
        var lp = LightingPage;
        var st = new int[3]; bool ok = true;
        var boxes = new[] { lp.BarStep1, lp.BarStep2, lp.BarStep3 };
        for (int i = 0; i < 3; i++) ok &= int.TryParse(boxes[i].Text.Trim().TrimEnd('%'), out st[i]) && st[i] >= 1 && st[i] <= 99 && (i == 0 || st[i] < st[i - 1]);
        if (!ok) { StatusText.Text = L.T("Enter battery levels from highest to lowest, each between 1% and 99% (for example 75, 50, 25)."); ShowBarSteps(); return; }
        if (st.SequenceEqual(BarSteps())) { ShowBarSteps(); return; }
        Set("battery", "bar_steps", string.Join(",", st));
        FlushPending();
        ShowBarSteps();
    }

    internal void BarStepsReset_Click()
    {
        Set("battery", "bar_steps", string.Join(",", DefaultSteps));
        FlushPending();
        ShowBarSteps();
    }

    /// <summary>v1.9.6 (user): 4-colour presets for "Battery level in my colours" (4 bars → 1 bar; the last one
    /// always warns). The preset in use is outlined.</summary>
    void ShowBarPresets()
    {
        var panel = LightingPage.BarPresets;
        panel.Children.Clear();
        var cur = BarColors();
        var accent = TryFindResource("AccentFillColorDefaultBrush") as Brush ?? Brushes.DodgerBlue;
        foreach (var p in ColourLibrary.BatteryPresets)
        {
            bool on = ColourLibrary.Same(p.Colors, cur);
            var bar = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var h in p.Colors) bar.Children.Add(new Border { Width = 14, Height = 18, Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#" + h)) });
            var b = new Button
            {
                Content = bar, Padding = new Thickness(3), Margin = new Thickness(0, 0, 6, 6), MinWidth = 0,
                BorderThickness = new Thickness(on ? 2 : 1), ToolTip = p.Name + L.T(": 4 bars → 1 bar") + (on ? L.T(" (in use)") : ""),
            };
            if (on) b.BorderBrush = accent;
            System.Windows.Automation.AutomationProperties.SetName(b, L.T("Battery colours ") + p.Name);
            var cols = p.Colors;
            b.Click += (_, _) =>
            {
                Set("battery", "bar_colors", string.Join(",", cols));
                FlushPending();
                Button[] btn = { Bar4Btn, Bar3Btn, Bar2Btn, Bar1Btn };
                for (int i = 0; i < 4; i++) SetSwatch(btn[i], cols[i]);
                ShowBarPresets();
            };
            panel.Children.Add(b);
        }
    }

    void LoadLookValues()
    {
        LocksOnBox.IsChecked = GetB("locks", "on", false);
        SetSwatch(LockColorBtn, Get("locks", "color", "FFFFFF"));
        OwnBatteryNote.Text = L.F($"Battery lights are saved per profile. These are for profile {SlotStore.Label(_slot)}.");
        var bars = BarColors();
        Button[] btn = { Bar4Btn, Bar3Btn, Bar2Btn, Bar1Btn };
        for (int i = 0; i < 4; i++) SetSwatch(btn[i], bars[i]);
        ShowBarSteps();
        ShowBarPresets();
        FillProfileLook();
    }
}
