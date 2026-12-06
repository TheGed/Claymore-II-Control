using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ClaymoreIIControl.Services;

namespace ClaymoreIIControl;

/// <summary>v1.9.2 Profiles page (user picked mockup 4): the six profiles as cards in a 3 x 2 grid, each with its
/// preset, macro set, wheel mode and how many app rules use it. The active one is outlined; a click switches to it
/// (keyboard, lighting and macros follow, as with the header buttons). Editing stays in the card below.</summary>
public partial class MainWindow
{
    /// <summary>v1.12 (D3): the other profiles (labels) that use the same preset (look = true) or macro set as profile n.</summary>
    static List<string> SharedWith(int n, string name, bool look)
    {
        var list = new List<string>();
        for (int i = 1; i <= SlotStore.Count; i++)
        {
            if (i == n) continue;
            string? other = look ? LookStore.LookOf(i) : SlotStore.MacroSet(i);
            if (other is not null && other.Equals(name, StringComparison.OrdinalIgnoreCase)) list.Add(SlotStore.Label(i));
        }
        return list;
    }

    static string WheelName(string? mode) => mode switch
    {
        "scroll" => L.T("Scroll"), "hscroll" => L.T("Scroll sideways"), "zoom" => L.T("Zoom"), "brightness" => L.T("Brightness"),
        "macros" => L.T("Shortcuts"), _ => L.T("Volume")
    };

    void BuildProfileCards()
    {
        var host = ProfilesPage?.ProfileCards;
        if (host is null) return;
        host.Children.Clear();
        List<AppRule> rules;
        try { rules = AppRuleStore.List(); } catch { rules = new(); }
        var accent = (Brush)FindResource("AccentBrush");
        for (int n = 1; n <= SlotStore.Count; n++)
        {
            int slot = n;
            bool active = n == _slot;
            var ini = new IniFile(SlotStore.FileOf(n));
            int apps = rules.Count(r => r.Slot == n);
            var muted = new Style(typeof(TextBlock), (Style)FindResource("Hint")) { Setters = { new Setter(TextBlock.MarginProperty, new Thickness(0, 1, 0, 0)), new Setter(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis), new Setter(TextBlock.TextWrappingProperty, TextWrapping.NoWrap) } };
            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
            if (active)
            {
                var chip = new Border
                {
                    Background = accent, CornerRadius = new CornerRadius(6), Padding = new Thickness(7, 1, 7, 2), VerticalAlignment = VerticalAlignment.Center,
                    Child = new TextBlock { Text = L.T("Active"), FontSize = 11, Foreground = Brushes.White }
                };
                DockPanel.SetDock(chip, Dock.Right);
                head.Children.Add(chip);
            }
            head.Children.Add(new TextBlock { Text = SlotStore.Label(n), FontSize = 15, FontWeight = FontWeights.Bold, TextTrimming = TextTrimming.CharacterEllipsis });
            var body = new StackPanel();
            body.Children.Add(head);
            // v1.12 (D3): "Lighting" / "Keys" of the profile; "shared" when another profile uses the same
            string? look = LookStore.LookOf(n); string set = SlotStore.MacroSet(n);
            bool lookShared = look is not null && SharedWith(n, look, true).Count > 0, keysShared = SharedWith(n, set, false).Count > 0;
            body.Children.Add(new TextBlock { Style = muted, Text = L.T("Lighting: ") + (look ?? "—") + (lookShared ? L.T(" (shared)") : "") });
            body.Children.Add(new TextBlock { Style = muted, Text = L.T("Keys: ") + (MacroSetStore.IsDefault(set) ? L.T("Default set") : set) + (keysShared ? L.T(" (shared)") : "") + L.T(" · Wheel: ") + WheelName(ini.Get("wheel", "mode")) });
            body.Children.Add(new TextBlock { Style = muted, Text = apps == 0 ? L.T("No app rules") : apps == 1 ? L.T("Used by 1 app rule") : L.F($"Used by {apps} app rules") });
            var card = new Border
            {
                Style = (Style)FindResource("Card"), Margin = new Thickness(6, 0, 6, 12), Child = body, Cursor = active ? Cursors.Arrow : Cursors.Hand,
                BorderThickness = new Thickness(active ? 2 : 1), Padding = new Thickness(active ? 15 : 16),
                ToolTip = active ? L.T("The active profile") : L.T("Switch to this profile (the keyboard switches too)")
            };
            if (active) card.BorderBrush = accent;
            System.Windows.Automation.AutomationProperties.SetName(card, L.T("Profile card ") + n);
            card.MouseLeftButtonUp += async (_, _) =>
            {
                if (slot == _slot) return;
                await SelectProfile(slot);
                LoadProfiles();                  // the edit card's profile box; also rebuilds these cards
            };
            host.Children.Add(card);
        }
        FillProfileSettings();
    }

    // ---- "Edit the active profile": every profile-bound setting in one card (user, 2026-11-18) -----------------
    // Preset is ProfileLookBox (MainWindow.Backup.cs). Macro set and wheel mode go through the Keys page's own
    // MacroSetBox / WheelModeBox, so saving and the other pages stay exactly as before.
    void FillProfileSettings()
    {
        var pp = ProfilesPage;
        bool was = _loading; _loading = true;
        try
        {
            string set = SlotStore.MacroSet(_slot);
            pp.ProfileMacroBox.Items.Clear();
            foreach (var n in MacroSetStore.List()) pp.ProfileMacroBox.Items.Add(new ComboBoxItem { Content = n, Tag = n });
            SelectTag(pp.ProfileMacroBox, MacroSetStore.Exists(set) ? set : MacroSetStore.Default);
            if (pp.ProfileMacroBox.SelectedItem is null && pp.ProfileMacroBox.Items.Count > 0) pp.ProfileMacroBox.SelectedIndex = 0;
            // v1.12 (D3): sharing is named next to the list, only when another profile uses the same
            var ks = SharedWith(_slot, set, false);
            pp.ProfileKeysShare.Text = ks.Count == 0 ? "" : L.F($"Shared with {string.Join(", ", ks)}");
            var lk = LookStore.LookOf(_slot);
            var ls = lk is null ? new List<string>() : SharedWith(_slot, lk, true);
            pp.ProfileLookShare.Text = ls.Count == 0 ? "" : L.F($"Shared with {string.Join(", ", ls)}");

            if (pp.ProfileWheelBox.Items.Count == 0)
                foreach (ComboBoxItem it in WheelModeBox.Items) pp.ProfileWheelBox.Items.Add(new ComboBoxItem { Content = it.Content, Tag = it.Tag });
            SelectTag(pp.ProfileWheelBox, new IniFile(SlotStore.FileOf(_slot)).Get("wheel", "mode") ?? "volume");

            if (pp.ProfileIndicatorBox.Items.Count == 0)
                foreach (ComboBoxItem it in IndicatorBox.Items) pp.ProfileIndicatorBox.Items.Add(new ComboBoxItem { Content = it.Content, Tag = it.Tag });
            SelectTag(pp.ProfileIndicatorBox, Get("battery", "indicator", "default") is "lighting_levels" ? "lighting" : Get("battery", "indicator", "default"));
            pp.ProfileIndicatorBox.ToolTip = L.T("What the 4 light bars next to the keyboard logo show in this profile");

            var onb = OnboardStore.Load();
            string fx = _slot - 1 < onb.Length ? onb[_slot - 1].Effect : "";
            pp.ProfileOnbText.Text = OnboardStore.Effects.FirstOrDefault(e => e.Tag == fx).Label ?? L.T("Leave unchanged");
        }
        finally { _loading = was; }
    }

    internal void ProfileMacro_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || ProfilesPage.ProfileMacroBox.SelectedItem is not ComboBoxItem { Tag: string name }) return;
        var item = MacroSetBox.Items.Cast<string>().FirstOrDefault(n => n.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (item is null) { LoadMacroSets(); item = MacroSetBox.Items.Cast<string>().FirstOrDefault(n => n.Equals(name, StringComparison.OrdinalIgnoreCase)); }
        if (item is not null) MacroSetBox.SelectedItem = item;      // MacroSet_Changed saves it in this profile
        BuildProfileCards();
    }

    internal void ProfileIndicator_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || ProfilesPage.ProfileIndicatorBox.SelectedItem is not ComboBoxItem { Tag: string v }) return;
        SelectTag(IndicatorBox, v);                                  // Combo_Changed saves it in this profile
    }

    internal void ProfileWheel_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || ProfilesPage.ProfileWheelBox.SelectedItem is not ComboBoxItem { Tag: string mode }) return;
        SelectTag(WheelModeBox, mode);                               // WheelMode_Changed saves it in this profile
        BuildProfileCards();
    }

    internal void ProfileEditKeys_Click(object sender, RoutedEventArgs e) => Select("Macros", "Keys");
    internal void ProfileEditWheel_Click(object sender, RoutedEventArgs e) => Select("Macros", "Wheel");
    internal void ProfileEditOnboard_Click(object sender, RoutedEventArgs e) { Select("Profiles"); ShowOnbEditor(true); }
}
