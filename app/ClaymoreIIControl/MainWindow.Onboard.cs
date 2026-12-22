using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ClaymoreIIControl.Services;

namespace ClaymoreIIControl;

// Onboard memory page + keyboard read-back (battery indicator, power settings).
// The app is the master: slots are edited and stored locally; only "Sync to keyboard" writes them to the keyboard.
public partial class MainWindow
{
    OnboardSlot[] _slots = Array.Empty<OnboardSlot>();
    bool _onbLoading, _syncing, _keepNote;

    void LoadOnboard()
    {
        _onbLoading = true;
        try
        {
            _slots = OnboardStore.Load();
            if (OnbSlot.Items.Count == 0)
            {
                for (int i = 1; i <= OnboardStore.Slots; i++) OnbSlot.Items.Add(new ComboBoxItem { Tag = i });
                foreach (var (tag, label) in OnboardStore.Effects) OnbEffect.Items.Add(new ComboBoxItem { Content = label, Tag = tag });
                OnbSlot.SelectedIndex = 0;
            }
            foreach (ComboBoxItem it in OnbSlot.Items) it.Content = SlotStore.Label((int)it.Tag);   // names can change
            // the Stored-on-keyboard tab edits the profile picked at the top of the Profiles page
            OnbSlotRow.Visibility = Visibility.Collapsed;
            if (_slot >= 1 && _slot <= OnbSlot.Items.Count) OnbSlot.SelectedIndex = _slot - 1;
            ShowSlot();
        }
        finally { _onbLoading = false; }
    }

    OnboardSlot CurSlot => _slots[Math.Max(0, OnbSlot.SelectedIndex)];

    void ShowSlot()
    {
        if (_slots.Length == 0) return;
        bool was = _onbLoading; _onbLoading = true;
        try
        {
            var s = CurSlot;
            SelectTag(OnbEffect, s.Effect);
            OnbRandom.IsChecked = s.Random;
            SetSwatch(OnbC1Btn, s.Color1);
            OnbUseC2.IsChecked = s.Color2 is not null; SetSwatch(OnbC2Btn, s.Color2 ?? "FFFFFF");
            OnbUseBg.IsChecked = s.Background is not null; SetSwatch(OnbBgBtn, s.Background ?? "000000");
            SelectTag(OnbDir, s.Direction);
            OnbSpeed.Value = s.Speed;
            OnbBright.Value = s.Brightness;
            UpdateOnbOptions();
            UpdateOnbSummary();
        }
        finally { _onbLoading = was; }
        ShowOnbNote();
    }

    void ShowOnbNote()
    {
        string? n = _slots.Length > 0 ? CurSlot.Note : null;
        OnbNote.Text = n ?? "";
        OnbNoteBox.Visibility = n is null ? Visibility.Collapsed : Visibility.Visible;
    }

    void UpdateOnbOptions()
    {
        var s = CurSlot;
        string fx = s.Effect;
        Visibility V(bool b) => b ? Visibility.Visible : Visibility.Collapsed;
        OnbOptions.Visibility = V(fx != "");
        OnbRandom.Visibility = V(OnboardStore.HasRandom(fx));
        bool colours = !(OnboardStore.HasRandom(fx) && s.Random);
        OnbColours.Visibility = V(colours);
        OnbUseC2.Visibility = OnbC2Btn.Visibility = V(OnboardStore.HasSecondColour(fx));
        OnbC2Btn.IsEnabled = s.Color2 is not null;
        OnbBgRow.Visibility = V(OnboardStore.HasBackground(fx));
        OnbBgBtn.IsEnabled = s.Background is not null;
        OnbDirRow.Visibility = V(OnboardStore.HasDirection(fx));
        OnbSpeedRow.Visibility = V(OnboardStore.HasSpeed(fx));
    }

    void UpdateOnbSummary()
    {
        var lines = _slots.Select((s, i) =>
        {
            string fx = OnboardStore.Effects.FirstOrDefault(e => e.Tag == s.Effect).Label ?? "?";
            if (s.Effect == "") return L.F($"{SlotStore.Label(i + 1)}: leave unchanged");
            string col = OnboardStore.HasRandom(s.Effect) && s.Random ? L.T("random colours") : "#" + s.Color1 + (s.Color2 is null ? "" : " + #" + s.Color2);
            return $"{SlotStore.Label(i + 1)}: {fx}, {col}" + (s.Note is null ? "" : L.T(" (closest match)"));
        });
        OnbSummary.Text = string.Join("\n", lines);
        // v1.9.4 footer card: one line for all six
        OnbOverview.Text = string.Join(" · ", _slots.Select((s, i) => (i + 1 == OnboardStore.Slots ? L.T("Default") : (i + 1).ToString()) + " " +
            (s.Effect == "" ? L.T("unchanged") : OnboardStore.Effects.FirstOrDefault(e => e.Tag == s.Effect).Label ?? "?")));
    }

    internal void OnbEditToggle_Click(object sender, RoutedEventArgs e) => ShowOnbEditor(OnbEditor.Visibility != Visibility.Visible);

    void ShowOnbEditor(bool show)
    {
        OnbEditor.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        // v1.23 (review: "Edit stored lighting…" was on the page twice): the Active Profile row opens the editor, this
        // button only shows while it is open, to close it
        OnbEditBtn.Content = L.T("Close the editor");
        OnbEditBtn.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        if (show) OnbEditor.BringIntoView();
    }

    void SaveSlots()
    {
        if (_onbLoading) return;
        if (!_keepNote && _slots.Length > 0) CurSlot.Note = null;    // edited by hand: no longer "the closest match"
        try { OnboardStore.Save(_slots); OnbSyncStatus.Text = L.T("Changed in the app — not synced to the keyboard yet."); }
        catch (Exception ex) { OnbSyncStatus.Text = L.T("Couldn't save: ") + ex.Message; }
        UpdateOnbOptions();
        UpdateOnbSummary();
        ShowOnbNote();
    }

    internal void OnbSlot_Changed(object sender, SelectionChangedEventArgs e) => ShowSlot();

    internal void OnbEdit_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_onbLoading || _slots.Length == 0) return;
        var s = CurSlot;
        s.Effect = (OnbEffect.SelectedItem as ComboBoxItem)?.Tag as string ?? "";
        s.Direction = (OnbDir.SelectedItem as ComboBoxItem)?.Tag as string ?? "right";
        SaveSlots();
    }

    internal void OnbEdit_Click(object sender, RoutedEventArgs e)
    {
        if (_onbLoading || _slots.Length == 0) return;
        var s = CurSlot;
        s.Random = OnbRandom.IsChecked == true;
        s.Color2 = OnbUseC2.IsChecked == true ? s.Color2 ?? Hex(OnbC2Btn) : null;
        s.Background = OnbUseBg.IsChecked == true ? s.Background ?? Hex(OnbBgBtn) : null;
        SaveSlots();
    }

    internal void OnbSlider_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_onbLoading || _slots.Length == 0) return;
        CurSlot.Speed = (int)OnbSpeed.Value;
        CurSlot.Brightness = (int)OnbBright.Value;
        SaveSlots();
    }

    static string Hex(Button b) => ColorPickerWindow.Hex((b.Background as SolidColorBrush)?.Color ?? Colors.White);

    internal void OnbPickColor_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string which } b || _slots.Length == 0) return;
        var cur = (b.Background as SolidColorBrush)?.Color ?? Colors.White;
        string title = which == "bg" ? L.T("Background colour") : which == "c2" ? L.T("Second colour") : L.T("Colour");
        var dlg = new ColorPickerWindow(cur, _app.RecentColors, title) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        string hex = ColorPickerWindow.Hex(dlg.SelectedColor);
        SetSwatch(b, hex);
        var s = CurSlot;
        if (which == "c1") s.Color1 = hex; else if (which == "c2") s.Color2 = hex; else s.Background = hex;
        SaveSlots();
    }

    /// <summary>Puts the closest built-in effect to the profile's app lighting into the selected slot.</summary>
    internal void OnbCopyLook_Click(object sender, RoutedEventArgs e)
    {
        if (_slots.Length == 0) return;
        FlushPending();
        if (MatchLookInto(OnbSlot.SelectedIndex) is string err) { OnbSyncStatus.Text = err; return; }
        _keepNote = true;
        ShowSlot();
        SaveSlots();
        _keepNote = false;
    }

    /// <summary>v1.22: fills stored profile <paramref name="index"/> (0-based) with the keyboard effect closest to that
    /// profile's preset. Returns why it couldn't (OpenRGB sync), or null. Doesn't save or redraw.</summary>
    string? MatchLookInto(int index)
    {
        // v1.9: the lighting is in the profile's look (since v1.6); the slot file only names it
        var slotIni = new IniFile(SlotStore.FileOf(index + 1));
        string? look = slotIni.Get("profile", "look");
        var p = look is { Length: > 0 } && ProfileStore.Exists(look) ? new IniFile(ProfileStore.FileOf(look)) : slotIni;
        string Get(string sec, string key, string def) => p.Get(sec, key) ?? def;
        double GetD(string sec, string key, double def) =>
            double.TryParse(p.Get(sec, key), NumberStyles.Float, CultureInfo.InvariantCulture, out double d) ? d : def;
        bool GetB(string sec, string key, bool def) => p.Get(sec, key) is { } v ? v is "true" or "1" : def;
        string bas = Get("keyboard", "base", "effect"), eff = Get("effect", "name", "wave");
        if (bas == "follow") return L.T("This profile uses OpenRGB sync, which can't run on the keyboard by itself — choose a stored lighting effect here instead.");
        if (bas == "onboard") return null;      // v1.25: the preset already uses the stored lighting: keep it as it is
        var s = _slots[index];
        string c1 = Get("effect", "color1", "009BFF").TrimStart('#').ToUpperInvariant(), c2 = Get("effect", "color2", "FF008C").TrimStart('#').ToUpperInvariant();
        s.Random = false; s.Color2 = null; s.Background = null;
        s.Brightness = (int)Math.Clamp(GetD("effect", "brightness", 100), 0, 100);
        s.Speed = (int)Math.Clamp(Math.Round(GetD("effect", "speed", 1.0) * 1.5 + 1.5), 1, 5);
        s.Direction = GetB("effect", "reverse", false) ? "left" : "right";
        // the keyboard's own effects can't show these app effects: take the closest and say so on the slot (user, v1.9)
        string? missing = null;
        if (bas == "off") { s.Effect = "static"; s.Color1 = "000000"; s.Brightness = 0; }      // v1.9.6: lights off
        else if (bas == "static") { s.Effect = "static"; s.Color1 = Get("keyboard", "base_color", "0040FF").TrimStart('#').ToUpperInvariant(); }     // v2.0.6 (review): with the preset's brightness (it was always 100)
        else switch (eff)
        {
            case "static": s.Effect = "static"; s.Color1 = c1; break;
            case "breathing":                                                                        // v1.9.6: Breathing takes a colour list
                s.Effect = "breathing"; s.Color1 = c1;
                if (Get("effect", "colors", "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) is { Length: > 1 } bl) { s.Color2 = bl[1].TrimStart('#').ToUpperInvariant(); if (bl.Length > 2) missing = L.T("Breathing with more than two colours (the keyboard supports only two)"); }
                break;
            case "breathe2": s.Effect = "breathing"; s.Color1 = c1; s.Color2 = c2; break;          // v1.9.5 (keyboard's breathing takes two colours)
            case "starry": s.Effect = "starry"; s.Color1 = c1; s.Color2 = c2; missing = L.T("Starry night (the keyboard's own Starry looks different)"); break;
            case "rain": s.Effect = "raindrop"; s.Color1 = c1; s.Color2 = c2; missing = L.T("Rain (the keyboard's own Raindrop looks different)"); break;
            case "eq": s.Effect = "breathing"; s.Color1 = c1; s.Color2 = c2; missing = L.T("Equalizer bars"); break;
            case "bass": s.Effect = "breathing"; s.Color1 = c1; s.Color2 = c2; missing = L.T("Bass pulse"); break;
            case "spot": s.Effect = "wave"; s.Color1 = c1; s.Color2 = c2; missing = L.T("Spotlight"); break;
            case "cycle": s.Effect = "cycle"; s.Random = true; break;
            case "rainbow": s.Effect = "wave"; s.Random = true; break;
            case "wave": s.Effect = "wave"; s.Color1 = c1; s.Color2 = c2; break;
            case "gradient": s.Effect = "static"; s.Color1 = c1; missing = L.T("Gradient"); break;
            case "heatmap": s.Effect = "reactive"; s.Color1 = c1; s.Color2 = c2; missing = L.T("Typing heatmap"); break;
            case "fire": s.Effect = "breathing"; s.Color1 = c1; s.Color2 = c2; missing = L.T("Fire"); break;
            case "audio": s.Effect = "breathing"; s.Color1 = c1; s.Color2 = c2; missing = L.T("Sound meter"); break;
            case "aurora": s.Effect = "wave"; s.Color1 = c1; s.Color2 = c2; missing = L.T("Aurora"); break;
            default: s.Effect = "wave"; s.Color1 = c1; s.Color2 = c2; missing = L.T("Visor"); break;
        }
        var notes = new List<string>();
        string label = OnboardStore.Effects.FirstOrDefault(x => x.Tag == s.Effect).Label ?? s.Effect;
        if (missing is not null) notes.Add(L.F($"Stored as {label}: the keyboard doesn't support {missing}."));
        if (Get("ripple", "mode", "off") != "off") notes.Add(L.T("Key ripples stay in the app."));
        s.Note = notes.Count > 0 ? string.Join(" ", notes) : null;
        return null;
    }

    /// <summary>v1.9.8: Macros › "A key presses twice?" - after Fn + Esc (factory reset) the profiles go back with Sync.</summary>
    internal void MacroResetHelp()
    {
        Select("Profiles");
        ShowOnbEditor(true);
        OnbSyncStatus.Text = L.T("After resetting with Fn + Esc: select Sync to keyboard to restore your 6 profiles.");
    }

    internal async void OnbSync_Click(object sender, RoutedEventArgs e) => await SyncOnboardAsync();

    /// <summary>Writes the stored profiles to the keyboard and waits for it (status in OnbSyncStatus). v1.22: also used
    /// by travel mode; true = the keyboard saved them.</summary>
    async Task<bool> SyncOnboardAsync()
    {
        if (_syncing) return false;
        if (_slots.All(s => s.Effect == "")) { OnbSyncStatus.Text = L.T("Every profile is set to “Leave unchanged” — nothing to sync."); return false; }
        try { OnboardStore.Save(_slots); } catch (Exception ex) { OnbSyncStatus.Text = L.T("Couldn't save: ") + ex.Message; return false; }
        _syncing = true; OnbSyncBtn.IsEnabled = false; OnbSyncStatus.Text = L.T("Writing to the keyboard…");
        try
        {
            string? r = await _bridge.OnboardAsync("SYNC");
            if (r is null) { OnbSyncStatus.Text = L.T("The background service didn't respond — check that it's running."); return false; }
            if (!r.Contains("started")) { OnbSyncStatus.Text = L.T("Couldn't start: ") + r.Replace("ONBOARD", "").Replace('_', ' ').Trim(); return false; }
            for (int i = 0; i < 60; i++)
            {
                await Task.Delay(500);
                var s = await _bridge.StatusAsync();
                if (!s.Reachable || s.Onboard == "syncing") continue;
                _last = s;
                OnbSyncStatus.Text = s.Onboard.StartsWith("done")
                    ? L.F($"✔ Profiles saved on the keyboard: {s.Onboard[5..]} — {DateTime.Now:HH:mm}.")
                    : L.T("Sync failed: ") + s.Onboard.Replace("error:", "").Replace('_', ' ');
                UpdateKeyboardReadback(s);
                return s.Onboard.StartsWith("done");
            }
            OnbSyncStatus.Text = L.T("The keyboard didn't respond in time — check the log.");
            return false;
        }
        finally { _syncing = false; OnbSyncBtn.IsEnabled = true; }
    }



    async Task OnbSwitch(int n) => await SelectProfile(n);

    /// <summary>Shows what the keyboard reports: battery indicator, power settings, onboard profiles.</summary>
    // ---- battery indicator lights ------------------------------------------------------------------
    string? _syncWhy;

    void UpdateKeyboardReadback(BridgeStatus s)
    {
        bool ok = s.Reachable && s.Connected;
        IndicatorNow.Text = ok && s.Indicator >= 0 ? L.T("On the keyboard now: ") + (s.Indicator == 1 ? L.T("shows battery level") : L.T("follows the lighting")) : "";
        if (ok && s.Idle >= 0)
        {
            string idle = s.Idle switch { 0 => L.T("1 minute"), 1 => L.T("2 minutes"), 2 => L.T("3 minutes"), 3 => L.T("5 minutes"), 4 => L.T("10 minutes"), 255 => L.T("never"), _ => L.T("code ") + s.Idle };
            string saving = s.Saving switch { 0 => L.T("off"), 1 => L.T("lights off"), 2 => L.T("dim the lights"), _ => L.T("code ") + s.Saving };
            // v1.9.7: in app mode the keyboard is set to 1 minute on purpose (it sleeps 1 min after our lights go off)
            KbPowerNow.Text = L.F($"The keyboard reports: {(s.Idle == 255 ? L.T("never sleeps") : L.T("sleeps ") + idle + L.T(" after the last light change"))} · battery saving {saving}") +
                              (s.LowLevel is > 0 and <= 100 ? L.F($" · low-battery warning at {s.LowLevel}%") : "");
        }
        else KbPowerNow.Text = ok ? L.T("Waiting for the keyboard to report its settings…") : "";

        // v1.24 (spec B §5, R11): Sync's state and its reason are worked out here for Profiles too (not only while Home shows),
        // and a greyed-out Sync says why in one line under its buttons (and in its tooltip)
        bool canSync = ok && s.Profiles > 0;
        string why = !s.Reachable ? L.T("The background service isn't running.") : !s.Connected ? L.T("Keyboard not connected.") : L.T("Waiting for keyboard profiles…");
        if (!_syncing)
        {
            OnbSyncBtn.IsEnabled = canSync;
            OnbSyncBtn.ToolTip = canSync ? null : why;
            if (!canSync) { OnbSyncStatus.Text = why; _syncWhy = why; }
            else if (_syncWhy is not null && OnbSyncStatus.Text == _syncWhy) { OnbSyncStatus.Text = ""; _syncWhy = null; }
        }
        if (HomePage.Visibility != Visibility.Visible) return;      // "Profiles on the Keyboard" card lives on Home
        if (!canSync)
        {
            OnbInfo.Text = why;
            OnbSwitchPanel.Children.Clear();
            return;
        }
        // v1.9.17 (no scrolling at 1300): one short line, the rest in the tooltip
        OnbInfo.Text = L.F($"Active: {SlotStore.Label(s.Profile)} · stored effect: {OnboardStore.FxName(s.OnboardFx)}");
        OnbInfo.ToolTip = L.F($"{s.Profiles} profiles stored on the keyboard") + (s.Firmware.Length > 0 ? L.F($" · firmware {s.Firmware}") : "");
        int count = Math.Min(OnboardStore.Slots, s.Profiles);
        if (OnbSwitchPanel.Children.Count != count)
        {
            OnbSwitchPanel.Children.Clear();
            for (int i = 1; i <= count; i++)
            {
                int n = i;
                var b = new Button { Content = n.ToString(CultureInfo.InvariantCulture), Width = 44, Height = 32, Margin = new Thickness(0, 0, 6, 0), ToolTip = L.T("Switch to ") + SlotStore.Label(n) };
                b.Click += async (_, _) => await OnbSwitch(n);
                OnbSwitchPanel.Children.Add(b);
            }
        }
        foreach (Button b in OnbSwitchPanel.Children)
            b.FontWeight = b.Content as string == s.Profile.ToString(CultureInfo.InvariantCulture) ? FontWeights.Bold : FontWeights.Normal;
        foreach (Button b in OnbSwitchPanel.Children)
            b.BorderThickness = new Thickness(b.Content as string == s.Profile.ToString(CultureInfo.InvariantCulture) ? 2 : 1);
    }
}
