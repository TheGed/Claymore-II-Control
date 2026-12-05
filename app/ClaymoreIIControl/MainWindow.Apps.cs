using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ClaymoreIIControl.Services;

namespace ClaymoreIIControl;

// v1.3 "Per-key & per-app": fixed key colours (painted on the preview or set from the macro editor), key sets,
// and the Apps & games page (lighting profile + macro set per foreground program).
public partial class MainWindow
{
    // ---- fixed key colours ([fixed] in the bridge settings: <key> = RRGGBB) ---------------------------
    readonly Dictionary<string, string> _fixed = new(StringComparer.OrdinalIgnoreCase);

    bool OnFixedKeys => _page == "Lighting" && CurrentTab == "Fixed";
    bool Painting => OnFixedKeys && (PaintToggle.IsChecked == true || EraseToggle.IsChecked == true);

    void LoadFixed()
    {
        _fixed.Clear();
        foreach (var (k, v) in _lookIni.Entries("fixed")) if (v.Length == 6) _fixed[k] = v.ToUpperInvariant();
        SetSwatch(PaintColorBtn, _app.PaintColor);
        ShowPaintInfo();
        ResetKeyBorders();
    }

    void ShowPaintInfo()
    {
        PaintInfo.Text = _fixed.Count == 0 ? L.T("No per-key colours yet.") : L.F($"{_fixed.Count} per-key colour(s) — marked with a brush badge on the map.");
        RenderFixedList();
    }

    /// <summary>Normal thin border on every key; keys with a fixed colour get a brush badge in that colour (the battery
    /// bars and the logo show their colour themselves and get no badge).</summary>
    void ResetKeyBorders()
    {
        foreach (var (_, (b, brush)) in _keys)
        {
            if (b.Tag is "LogoLeft" or "LogoRight") { b.BorderBrush = Brushes.Transparent; continue; }    // the logo never gets a box
            bool bar = b.Tag is string t && t.StartsWith("Bar");
            b.BorderBrush = bar ? _skin.BarRim : KeyEdge(brush);    // v1.23: each style has its own cap edge and bar rim
            b.BorderThickness = new Thickness(bar ? 0.6 : EdgeWidth);
        }
        foreach (var n in _badges.Keys) ShowFixedBadge(n, _fixed.GetValueOrDefault(n));
        foreach (var (n, b) in _specialTiles) { b.BorderBrush = n == "Wheel" ? _skin.WheelRim : UnlitEdge; b.BorderThickness = new Thickness(EdgeWidth); }
        // v1.23: picked keys show the style's selection marks (an overlay, so nothing moves); the wheel keeps an accent rim
        ShowSelectionMarks();
        foreach (var n in _sel)
        {
            if (_keyStates.ContainsKey(n)) continue;
            Border? sb = _keys.TryGetValue(KeyboardLayout.LightIndex(n), out var kb) ? kb.border : _specialTiles.GetValueOrDefault(n);
            if (sb is null) continue;
            sb.BorderBrush = (Brush)FindResource("AccentBrush"); sb.BorderThickness = new Thickness(2);
        }
    }

    /// <summary>Gives a key a fixed colour (hex) or hands it back to the normal lighting (null).</summary>
    void SetFixed(string key, string? hex)
    {
        if (hex is null) { if (!_fixed.Remove(key)) return; Set("fixed", key, ""); }
        else { if (_fixed.TryGetValue(key, out var old) && old == hex) return; _fixed[key] = hex; Set("fixed", key, hex); }
        ShowPaintInfo();
        ResetKeyBorders();
    }

    void PaintKey(object sender)
    {
        if (sender is not Border { Tag: string name }) return;
        SetFixed(name, EraseToggle.IsChecked == true ? null : _app.PaintColor);
    }

    void Key_PaintDown(object sender, MouseButtonEventArgs e)
    {
        if (Painting) { PaintKey(sender); e.Handled = true; return; }
        if (sender is Border { Tag: string n }) SelectDown(n);          // key popup selection (MainWindow.KeyPopup.cs)
    }
    void Key_PaintEnter(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed) return;
        if (Painting) PaintKey(sender);
        else if (sender is Border { Tag: string n }) SelectEnter(n);
    }

    internal void Paint_Click(object sender, RoutedEventArgs e)
    {
        // paint and erase exclude each other
        if (sender == PaintToggle && PaintToggle.IsChecked == true) EraseToggle.IsChecked = false;
        if (sender == EraseToggle && EraseToggle.IsChecked == true) PaintToggle.IsChecked = false;
    }

    void StopPainting() { PaintToggle.IsChecked = false; EraseToggle.IsChecked = false; }

    internal void PaintColor_Click(object sender, RoutedEventArgs e)
    {
        if (PickColour(PaintColorBtn, L.T("Paint colour")) is not { } hex) return;
        _app.PaintColor = hex; _app.Save();
        EraseToggle.IsChecked = false; PaintToggle.IsChecked = true;
    }

    internal void PaintClear_Click(object sender, RoutedEventArgs e)
    {
        if (_fixed.Count == 0) return;
        if (!Dialog.Confirm(this, L.T("Clear all per-key colours?"), L.F($"All {_fixed.Count} per-key colour(s) in this preset go back to the lighting effect."),
                L.T("Clear all"), danger: true)) return;
        FlushPending();
        var undo = UndoFiles();
        int cleared = _fixed.Count;
        foreach (var k in _fixed.Keys.ToList()) SetFixed(k, null);
        FlushPending();
        OfferUndo((cleared == 1 ? L.T("1 per-key colour cleared") : L.F($"{cleared} per-key colours cleared")), undo);
    }

    /// <summary>Opens the colour picker for a swatch button; returns the picked hex (and updates the swatch) or null.</summary>
    string? PickColour(Button swatch, string title)
    {
        var cur = (swatch.Background as SolidColorBrush)?.Color ?? Colors.White;
        var dlg = new ColorPickerWindow(cur, _app.RecentColors, title, recommended: KeyColourRecommendation(),
                                        recommendedWhy: L.T("Stands out from your lighting")) { Owner = this };
        if (dlg.ShowDialog() != true) return null;
        string hex = ColorPickerWindow.Hex(dlg.SelectedColor);
        SetSwatch(swatch, hex);
        _app.RecentColors.Remove(hex);
        _app.RecentColors.Insert(0, hex);
        if (_app.RecentColors.Count > 16) _app.RecentColors.RemoveRange(16, _app.RecentColors.Count - 16);
        _app.Save();
        return hex;
    }

    // ---- fixed colour from the macro editor ------------------------------------------------------------
    /// <summary>v1.9.17 (U22): the key editor only shows the key's per-key colour; it is set under Lighting › Keys &amp;
    /// Groups (one place).</summary>
    void ShowMacroFixed(string key)
    {
        bool on = _fixed.TryGetValue(key, out var hex);
        try { MacrosPage.MacroFixedSwatch.Background = on ? new SolidColorBrush((Color)ColorConverter.ConvertFromString("#" + hex!.TrimStart('#'))) : Brushes.Transparent; }
        catch { MacrosPage.MacroFixedSwatch.Background = Brushes.Transparent; }
        MacrosPage.MacroFixedSwatch.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        MacrosPage.MacroFixedText.Text = on ? L.F($"#{hex!.TrimStart('#').ToUpperInvariant()} · change it under ") : L.T("None · set it under ");
    }

    // ---- key sets --------------------------------------------------------------------------------------
    IniFile? _setIni;                                        // file of the set being edited (null = Default = [keys] in the main settings)

    /// <summary>The .ini that holds the [keys] of the macro set shown on the Macros page, freshly loaded.</summary>
    IniFile KeysIni()
    {
        if (_setIni is null) { FlushPending(); _ini.Load(); return _ini; }
        _setIni.Load();
        return _setIni;
    }

    void LoadMacroSets()
    {
        bool was = _loading; _loading = true;
        string cur = Get("macros", "set", MacroSetStore.Default);
        if (!MacroSetStore.Exists(cur)) cur = MacroSetStore.Default;
        MacroSetBox.Items.Clear();
        foreach (var n in MacroSetStore.List()) MacroSetBox.Items.Add(n);
        MacroSetBox.SelectedItem = MacroSetBox.Items.Cast<string>().FirstOrDefault(n => n.Equals(cur, StringComparison.OrdinalIgnoreCase)) ?? MacroSetStore.Default;
        _loading = was;
        UseMacroSet((string)MacroSetBox.SelectedItem);
    }

    void UseMacroSet(string name)
    {
        _setIni = MacroSetStore.IsDefault(name) ? null : new IniFile(MacroSetStore.FileOf(name));
        MacroSetDelete.IsEnabled = MacroSetRename.IsEnabled = _setIni is not null;
        // v1.12 (D3): the keys belong to the profile; sharing is named only when it happens
        var others = SharedWith(_slot, name, false);
        MacroSetFor.Text = others.Count == 0 ? L.F($"Keys you change here belong to {SlotStore.Label(_slot)}.")
            : L.F($"These keys are shared with {string.Join(", ", others)}: a change works there too.");
        if (_page == "Macros") RefreshMacroList();
        else UpdateKeyTips();          // v1.17 (user): the map's M badges follow the set on every page, not only after visiting Macros
    }

    internal void MacroSet_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || MacroSetBox.SelectedItem is not string name) return;
        Set("macros", "set", name);
        FlushPending();
        UseMacroSet(name);
    }

    internal void MacroSetNew_Click(object sender, RoutedEventArgs e)
    {
        var d = new InputDialog(L.T("New key set"), L.T("Name (for example the game it is for)"), L.T("Gaming"), n =>
            ProfileStore.Validate(n) ?? (MacroSetStore.Exists(n.Trim()) ? L.T("A key set with that name already exists.") : null)) { Owner = this };
        if (d.ShowDialog() != true) return;
        try { MacroSetStore.Create(d.Value); } catch (Exception ex) { StatusText.Text = L.T("Couldn't create the key set: ") + ex.Message; return; }
        Set("macros", "set", d.Value);
        FlushPending();
        LoadMacroSets();
    }

    internal void MacroSetDuplicate_Click(object sender, RoutedEventArgs e)
    {
        if (MacroSetBox.SelectedItem is not string name) return;
        string suggest = name + " copy";
        for (int i = 2; MacroSetStore.Exists(suggest); i++) suggest = $"{name} copy {i}";
        var d = new InputDialog(L.T("Duplicate key set"), L.F($"Name for the copy of “{name}”"), suggest, n =>
            ProfileStore.Validate(n) ?? (MacroSetStore.Exists(n.Trim()) ? L.T("A key set with that name already exists.") : null)) { Owner = this };
        if (d.ShowDialog() != true) return;
        FlushPending();
        try { MacroSetStore.Duplicate(name, d.Value.Trim(), _ini); } catch (Exception ex) { StatusText.Text = L.T("Couldn't copy the key set: ") + ex.Message; return; }
        Set("macros", "set", d.Value.Trim());      // the active profile uses the copy, ready to edit
        FlushPending();
        LoadMacroSets();
    }

    internal void MacroSetRename_Click(object sender, RoutedEventArgs e)
    {
        if (MacroSetBox.SelectedItem is not string name || MacroSetStore.IsDefault(name)) return;
        var d = new InputDialog(L.T("Rename key set"), L.T("New name"), name, n =>
            ProfileStore.Validate(n) ?? (!n.Trim().Equals(name, StringComparison.OrdinalIgnoreCase) && MacroSetStore.Exists(n.Trim()) ? L.T("A key set with that name already exists.") : null)) { Owner = this };
        if (d.ShowDialog() != true || d.Value.Trim() == name) return;
        FlushPending();
        try { MacroSetStore.Rename(name, d.Value.Trim()); } catch (Exception ex) { StatusText.Text = L.T("Couldn't rename the key set: ") + ex.Message; return; }
        _slotIni.Load();
        LoadMacroSets();
    }

    /// <summary>v1.9.5 (user): clears every key of the selected macro set after a warning (the set itself stays).</summary>
    internal void MacroSetReset_Click(object sender, RoutedEventArgs e)
    {
        if (MacroSetBox.SelectedItem is not string name) return;
        var ini = KeysIni();
        int n = ini.Entries("keys").Select(e => e.Key).Union(ini.Entries("hold").Select(e => e.Key), StringComparer.OrdinalIgnoreCase).Count();
        if (n == 0) { MacroSetFor.Text = L.F($"“{name}” has no changed keys — nothing to reset."); return; }
        if (!Dialog.Confirm(this, L.F($"Reset all keys in “{name}”?"), (n == 1 ? L.T("1 changed key (a macro, remap or focus job) goes back to what it normally does.") : L.F($"{n} changed keys (macros, remaps, focus jobs) go back to what they normally do.")),
                L.T("Reset all keys"), danger: true)) return;
        var undo = UndoFiles();
        ini.RemoveSection("keys"); ini.RemoveSection("hold"); ini.Save();
        RefreshMacroList();
        MacroSetFor.Text = L.F($"✓ All {n} keys in “{name}” are back to normal.");
        OfferUndo(L.F($"Keys in “{name}” reset"), undo);
    }

    internal void MacroSetDelete_Click(object sender, RoutedEventArgs e)
    {
        if (MacroSetBox.SelectedItem is not string name || MacroSetStore.IsDefault(name)) return;
        if (!Dialog.Confirm(this, L.F($"Delete the key set “{name}”?"), L.T("Its key assignments are deleted too. Profiles that use it go back to the Default set."),
                L.T("Delete"), danger: true)) return;
        FlushPending();
        var undo = UndoFiles();
        MacroSetStore.Delete(name);
        SlotStore.ForgetMacroSet(name);
        foreach (var r in AppRuleStore.List().Where(r => r.Macros.Equals(name, StringComparison.OrdinalIgnoreCase)))
            AppRuleStore.Save(r with { Macros = "" });
        Set("macros", "set", MacroSetStore.Default);
        FlushPending();
        LoadMacroSets();
        OfferUndo(L.F($"Key set “{name}” deleted"), undo);
    }

    // ---- Apps & games: program -> profile (its lighting and macro set) ---------------------------------------
    void LoadApps()
    {
        string? selExe = (AppList.SelectedItem as ListBoxItem)?.Tag as string;
        int sel = AppProfile.SelectedIndex;
        AppProfile.Items.Clear();
        bool was = _loading; _loading = true;
        for (int n = 1; n <= SlotStore.Count; n++) AppProfile.Items.Add(new ComboBoxItem { Tag = n.ToString(), Content = SlotStore.Label(n) });
        AppProfile.Items.Add(new ComboBoxItem { Tag = "own", Content = L.T("Own profile for this program") });
        AppProfile.SelectedIndex = sel >= 0 ? sel : 0;
        _loading = was;
        ShowOwnPanel();

        AppList.Items.Clear();
        List<AppRule> rules;
        try { rules = AppRuleStore.List(); } catch { rules = new(); }
        // v1.9.2 (mockup 3): each row = program name, its profile underneath, and a remove button
        foreach (var r in rules)
        {
            string what = r.Own ? L.F($"Own profile · preset {new IniFile(GameStore.FileOf(r.Exe)).Get("profile", "look") ?? "?"}")
                : r.Slot > 0 ? SlotStore.Label(r.Slot)
                : L.T("Old rule: pick a profile and save");
            var row = new DockPanel();
            var del = new Button { Content = "", FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), Padding = new Thickness(8, 4, 8, 4), MinWidth = 0, ToolTip = L.T("Remove this rule"), VerticalAlignment = VerticalAlignment.Center };
            System.Windows.Automation.AutomationProperties.SetName(del, L.T("Remove rule for ") + r.Exe);
            string exe = r.Exe;
            del.Click += (_, _) => { AppExe.Text = exe; AppRemove_Click(del, new RoutedEventArgs()); };
            DockPanel.SetDock(del, Dock.Right);
            row.Children.Add(del);
            var txt = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            txt.Children.Add(new TextBlock { Text = r.Exe, FontWeight = FontWeights.Bold, TextTrimming = TextTrimming.CharacterEllipsis });
            txt.Children.Add(new TextBlock { Text = what, Opacity = 0.7, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis });
            row.Children.Add(txt);
            AppList.Items.Add(new ListBoxItem { Tag = r.Exe, Content = row, Padding = new Thickness(8, 4, 4, 4) });
        }
        if (selExe is not null) AppList.SelectedItem = AppList.Items.Cast<ListBoxItem>().FirstOrDefault(i => (string)i.Tag == selExe);
        // no rules yet: an invitation instead of the hint and an empty grey list (user, v1.8)
        bool none = rules.Count == 0;
        var ap = AppsPage;
        ap.AppEmpty.Visibility = none ? Visibility.Visible : Visibility.Collapsed;
        foreach (var e in new FrameworkElement[] { AppList, AppNow }) e.Visibility = none ? Visibility.Collapsed : Visibility.Visible;
        if (_last is not null) ShowAppNow(_last);
        ShowEditTitle();
        if (ap.AppRunning.Items.Count == 0) FillRunning();
    }

    void ShowAppNow(BridgeStatus s) =>
        AppNow.Text = !s.Reachable ? "" : s.App.Length > 0 ? L.F($"Active now: the rule for {s.App}.") : L.T("No rule is active right now.");

    internal void AppList_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (AppList.SelectedItem is not ListBoxItem { Tag: string exe }) return;
        var r = AppRuleStore.List().FirstOrDefault(x => x.Exe == exe);
        if (r is null) return;
        AppExe.Text = r.Exe;
        if (r.Own) SelectTag(AppProfile, "own");
        else if (r.Slot > 0) SelectTag(AppProfile, r.Slot.ToString());
        AppMsg.Text = r.Slot > 0 || r.Own ? "" : L.T("This rule is from an older version: pick a profile and press Save rule.");
        ShowOwnPanel(); ShowEditTitle();
    }

    /// <summary>Programs running now that have a window (file names), without this app.</summary>
    static SortedSet<string> RunningPrograms()
    {
        var names = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        // v1.22 (owner: README pictures must not show his programs): developer pictures can list sample names instead
        if (UiTestMode.On && Environment.GetEnvironmentVariable("CLAYMORE_SHOT_PROGRAMS") is { Length: > 0 } sample)
        {
            foreach (var n in sample.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)) names.Add(n);
            return names;
        }
        foreach (var p in Process.GetProcesses())
        {
            try { if (p.MainWindowHandle != IntPtr.Zero && p.ProcessName.Length > 0) names.Add(p.ProcessName.ToLowerInvariant() + ".exe"); }
            catch { }
            finally { p.Dispose(); }
        }
        // this app and Windows' own windows (never a game)
        foreach (var w in new[] { "claymoreiicontrol.exe", "claymorecontrol.exe", "applicationframehost.exe", "explorer.exe", "systemsettings.exe",
                                  "textinputhost.exe", "shellexperiencehost.exe", "searchhost.exe", "startmenuexperiencehost.exe", "lockapp.exe" })
            names.Remove(w);
        return names;
    }

    /// <summary>Fills the program list with what is running now (programs that have a window).</summary>
    internal void AppExe_DropDownOpened(object sender, EventArgs e)
    {
        string text = AppExe.Text;
        AppExe.Items.Clear();
        foreach (var n in RunningPrograms()) AppExe.Items.Add(n);
        AppExe.Text = text;
    }

    /// <summary>v1.9.2 (mockup 3): the "Running Now" list; programs that already have a rule are marked.</summary>
    internal void FillRunning()
    {
        var list = AppsPage.AppRunning;
        HashSet<string> ruled;
        try { ruled = AppRuleStore.List().Select(r => r.Exe).ToHashSet(StringComparer.OrdinalIgnoreCase); } catch { ruled = new(); }
        bool was = _loading; _loading = true;
        list.Items.Clear();
        foreach (var n in RunningPrograms())
            list.Items.Add(new ListBoxItem { Tag = n, Content = ruled.Contains(n) ? n + L.T("   (has a rule)") : n });
        _loading = was;
    }

    internal void AppRunning_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || AppsPage.AppRunning.SelectedItem is not ListBoxItem { Tag: string exe }) return;
        var existing = AppList.Items.Cast<ListBoxItem>().FirstOrDefault(i => (string)i.Tag == exe);
        if (existing is not null) { AppList.SelectedItem = existing; return; }   // already a rule: edit that one
        AppList.SelectedItem = null;
        AppExe.Text = exe;
        AppMsg.Text = L.T("Choose a profile, then Save rule.");
        ShowOwnPanel(); ShowEditTitle();
    }

    internal void AppAdd_Click(object sender, RoutedEventArgs e)
    {
        AppList.SelectedItem = null;
        AppsPage.AppRunning.SelectedItem = null;
        AppExe.Text = "";
        AppMsg.Text = L.T("Pick a program under Running now, or type its name.");
        ShowOwnPanel(); ShowEditTitle();
        AppExe.Focus();
    }

    void ShowEditTitle()
    {
        // v1.9.10 UI pass: Remove only shows for a rule that exists (a new rule has nothing to remove yet)
        bool exists = AppRuleStore.Normalise(AppExe.Text) is { } exe && AppRuleStore.List().Any(r => r.Exe == exe);
        AppsPage.AppEditTitle.Text = AppRuleStore.Normalise(AppExe.Text) is { } x ? (exists ? L.T("Rule for ") : L.T("New rule for ")) + x : L.T("New rule");
        AppsPage.AppRemoveBtn.Visibility = exists ? Visibility.Visible : Visibility.Collapsed;
    }

    internal void AppBrowse_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Title = L.T("Pick the Game or Program"), Filter = L.T("Programs") + " (*.exe)|*.exe" };
        if (UiTestMode.ShowDialog(dlg, this)) AppExe.Text = System.IO.Path.GetFileName(dlg.FileName).ToLowerInvariant();
    }

    void AppSaved() => AppMsg.Foreground = (Brush)FindResource("AccentBrush");

    internal void AppSave_Click(object sender, RoutedEventArgs e)
    {
        AppMsg.Foreground = (Brush)FindResource("MutedBrush");
        if (AppRuleStore.Normalise(AppExe.Text) is not { } exe) { AppsPage.AppExeHint.Visibility = Visibility.Visible; AppMsg.Text = ""; AppExe.Focus(); return; }
        AppsPage.AppExeHint.Visibility = Visibility.Collapsed;
        FlushPending();
        if ((AppProfile.SelectedItem as ComboBoxItem)?.Tag as string == "own")
        {
            // v1.9 game profile: made on the first save, as a copy of the active profile (and of its look)
            string? made = null;
            try
            {
                if (!GameStore.Exists(exe)) made = GameStore.Create(exe, _slot);
                AppRuleStore.Save(new AppRule(exe, 0, Own: true));
            }
            catch (Exception ex) { AppMsg.Text = L.T("Couldn't save: ") + ex.Message; return; }
            AppExe.Text = exe;
            AppSaved();
            AppMsg.Text = made is not null ? L.F($"✓ Saved. Own profile made from {SlotStore.Label(_slot)}, with the preset “{made}”.") : L.F($"✓ Saved. {exe} uses its own profile.");
            FillLooks();
            LoadApps();
            return;
        }
        if (!int.TryParse((AppProfile.SelectedItem as ComboBoxItem)?.Tag as string, out int slot)) { AppMsg.Text = L.T("Choose a profile for this program."); return; }
        try { AppRuleStore.Save(new AppRule(exe, slot)); }
        catch (Exception ex) { AppMsg.Text = L.T("Couldn't save: ") + ex.Message; return; }
        AppExe.Text = exe;
        AppSaved();
        AppMsg.Text = L.F($"✓ Saved. {SlotStore.Label(slot)} is used while {exe} is in front.");
        LoadApps();
        FillRunning();
    }

    internal void AppRemove_Click(object sender, RoutedEventArgs e)
    {
        if (AppRuleStore.Normalise(AppExe.Text) is not { } exe) return;
        bool own = GameStore.Exists(exe);
        var undo = UndoFiles();
        try { AppRuleStore.Remove(exe); GameStore.Delete(exe); } catch (Exception ex) { AppMsg.Text = L.T("Couldn't remove: ") + ex.Message; return; }
        AppMsg.Text = L.F($"Removed the rule for {exe}.") + (own ? L.T(" Its preset stays in your presets.") : "");
        LoadApps();
        FillRunning();
        OfferUndo(L.F($"Rule for {exe} removed"), undo);
    }

    // ---- v1.9 game profiles: the rule's own look / macro set / wheel, saved straight to Games\<exe>.ini -------
    void ShowOwnPanel()
    {
        var ap = AppsPage;
        bool own = (AppProfile.SelectedItem as ComboBoxItem)?.Tag as string == "own";
        ap.AppOwnPanel.Visibility = own ? Visibility.Visible : Visibility.Collapsed;
        if (!own) return;
        string? exe = AppRuleStore.Normalise(AppExe.Text);
        bool exists = exe is not null && GameStore.Exists(exe) && AppRuleStore.List().Any(r => r.Exe == exe && r.Own);
        ap.AppOwnEdit.Visibility = exists ? Visibility.Visible : Visibility.Collapsed;
        ap.AppOwnHint.Text = exists ? L.T("Only in the app, not stored in the keyboard. Changes are saved at once.")
                                    : L.F($"Save rule makes it a copy of {SlotStore.Label(_slot)} and its preset; then edit it here.");
        if (!exists) return;
        var g = new IniFile(GameStore.FileOf(exe!));
        bool was = _loading; _loading = true;
        ap.AppOwnLook.Items.Clear();
        foreach (var n in ProfileStore.List()) ap.AppOwnLook.Items.Add(new ComboBoxItem { Content = n, Tag = n });
        SelectTag(ap.AppOwnLook, g.Get("profile", "look") ?? "");
        ap.AppOwnMacros.Items.Clear();
        foreach (var n in MacroSetStore.List()) ap.AppOwnMacros.Items.Add(new ComboBoxItem { Content = n, Tag = n });
        string set = g.Get("macros", "set") ?? MacroSetStore.Default;
        SelectTag(ap.AppOwnMacros, MacroSetStore.Exists(set) ? set : MacroSetStore.Default);
        SelectTag(ap.AppOwnWheel, g.Get("wheel", "mode") ?? "volume");
        _loading = was;
    }

    internal void AppProfile_Changed(object sender, SelectionChangedEventArgs e) { if (!_loading) ShowOwnPanel(); }

    internal void AppOwn_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || sender is not ComboBox { Tag: string what } box || box.SelectedItem is not ComboBoxItem { Tag: string v }) return;
        if (AppRuleStore.Normalise(AppExe.Text) is not { } exe || !GameStore.Exists(exe)) return;
        try
        {
            var g = new IniFile(GameStore.FileOf(exe));
            if (what == "look") g.Set("profile", "look", v); else if (what == "macros") g.Set("macros", "set", v); else g.Set("wheel", "mode", v);
            g.Save();
            AppMsg.Text = "Saved.";
        }
        catch (Exception ex) { AppMsg.Text = L.T("Couldn't save: ") + ex.Message; }
        if (what == "look") LoadApps();
    }

    internal void AppOwnEditLook_Click(object sender, RoutedEventArgs e)
    {
        if (AppsPage.AppOwnLook.SelectedItem is not ComboBoxItem { Tag: string look }) return;
        FlushPending();
        EditLook(look); LoadValues();
        Select("Lighting", "Looks");
    }
}
