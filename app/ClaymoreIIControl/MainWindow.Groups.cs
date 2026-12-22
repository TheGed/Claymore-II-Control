using System.Windows;
using System.Windows.Controls;
using ClaymoreIIControl.Services;

namespace ClaymoreIIControl;

/// <summary>Lighting › Keys &amp; groups (v1.8 Keys › Groups; v1.9.5 moved next to the per-key paint, user request), user mockup 1B "chips"): every key group as a chip; the picked group's
/// keys get the accent outline on the map (the shared <c>_sel</c> of the key popup). A click on the map adds or takes
/// away a key. Actions: colour the keys (the active profile's look, like the Home popup), give them back to the
/// lighting, save the pick as a new group, rename / delete your own groups. Groups only select keys
/// (Services/KeyGroups.cs); colours stay per key in the look's [fixed].</summary>
public partial class MainWindow
{
    /// <summary>v1.11: "1 key" / "5 keys" as whole texts (no English plural "s" glued on).</summary>
    static string KeysWord(int n) => n == 1 ? L.T("1 key") : L.F($"{n} keys");

    bool _groupMode;          // _sel belongs to the Groups tab (cleared when leaving it)
    string? _groupName;       // the chip last picked (kept while its keys are edited)

    bool OnGroupsTab => OnFixedKeys;

    /// <summary>Called from PageShown: draws the tab when it is open, drops its pick when it is left.</summary>
    void GroupsShown()
    {
        if (OnGroupsTab) { _groupMode = true; RenderGroups(); return; }
        // v1.18.1 (user): a key picked on the map (e.g. on Macros › Keys) loses its outline on any tab or page change
        if (!_groupMode) { CloseKeyPopup(); if (_sel.Count > 0) { _sel.Clear(); ResetKeyBorders(); } return; }
        _groupMode = false; _groupName = null; _sel.Clear(); ResetKeyBorders();
    }

    /// <summary>A click on the map while the Groups tab is open: add or take away the key.</summary>
    void GroupKeyClick(string name)
    {
        if (!OnMap(name)) return;
        if (!_sel.Remove(name)) _sel.Add(name);
        ResetKeyBorders();
        RenderGroups();
    }

    void PickGroup(string name, string[] keys)
    {
        _groupName = name;
        _sel.Clear(); _sel.AddRange(keys);
        ResetKeyBorders();
        RenderGroups();
    }

    void RenderGroups()
    {
        var host = LightingPage.GroupsHost;
        host.Children.Clear();
        var groups = Groups();
        var keys = _sel.ToArray();
        string? match = keys.Length > 0 ? GroupOf(keys) : null;

        host.Children.Add(Ui.Sub(L.T("Select a group to highlight its keys in the preview. Click a key to add it to or remove it from the group."), 0, 8));
        var chips = new WrapPanel();
        foreach (var (n, gk, _) in groups) chips.Children.Add(Chip(n, n == match, () => PickGroup(n, gk)));
        chips.Children.Add(Chip(L.T("+ New group"), false, NewGroup));
        host.Children.Add(chips);

        // what is picked, and what can be done with it
        bool custom = match is not null && groups.Any(g => g.Name == match && g.Custom);
        string what = keys.Length == 0 ? L.T("No keys selected yet.")
            : match is not null ? L.F($"{match} · {KeysWord(keys.Length)} · {(custom ? L.T("your group") : L.T("built in"))}")
            : L.F($"{KeysWord(keys.Length)} selected") + (_groupName is not null ? L.F($" (changed from “{_groupName}”)") : "");
        host.Children.Add(Ui.Themed(new TextBlock { Text = what, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 10, 0, 6) }, TextBlock.ForegroundProperty, "TextBrush"));

        var row = new WrapPanel();
        Button Btn(string text, Action click, bool accent = false, bool on = true)
        {
            var b = new Button { Content = text, Margin = new Thickness(0, 0, 8, 8), IsEnabled = on };
            if (accent) b.SetResourceReference(StyleProperty, "AccentButtonStyle");
            b.Click += (_, _) => click();
            row.Children.Add(b);
            return b;
        }
        bool any = keys.Length > 0;
        Btn(L.T("Colour these keys…"), () => { EditActiveLook(); PickFixedColour(match ?? L.F($"{keys.Length} keys"), keys); RenderGroups(); }, true, any);
        Btn(L.T("Follow the effect"), () => { EditActiveLook(); foreach (var k in keys) SetFixed(k, null); FlushPending(); RenderGroups(); },
            on: any && keys.Any(_fixed.ContainsKey)).ToolTip = L.T("Remove these keys' custom colours so they follow the effect");
        if (any && match is null) Btn(L.T("Save as group…"), () => SaveGroupFromTab(keys));
        if (_groupName is not null && match is null && groups.Any(g => g.Name == _groupName && g.Custom))
            Btn(L.F($"Save to “{_groupName}”"), () => { KeyGroups.Save(_groupName, keys.Concat(OffMap(_groupName))); RenderGroups(); });
        if (custom)
        {
            Btn(L.T("Rename…"), () => RenameGroup(match!, keys));
            Btn(L.T("Delete"), () =>
            {
                if (!Dialog.Confirm(this, L.F($"Delete the group “{match}”?"), L.T("Deleting the group doesn't change any key colours."), L.T("Delete"), danger: true)) return;
                if (TakeUndo() is not { } undo) return;   // v2.0.3 (review H3)
                KeyGroups.Delete(match!); _groupName = null; _sel.Clear(); ResetKeyBorders(); RenderGroups();
                OfferUndo(L.F($"Group “{match}” deleted"), undo);
            });
        }
        host.Children.Add(row);
        RenderFixedList();
        host.Children.Add(Ui.Foot(L.F($"Colours are saved to “{LookStore.LookOf(_slot) ?? _look}”, the preset used by the active profile {SlotStore.Label(_slot)}. Groups are available in every profile.")));
    }

    /// <summary>v1.9.5 (user: "show active groups or fixed keys"): what has a fixed colour now. Whole groups first
    /// (largest first, only when every key of the group is coloured and it adds keys not listed yet), then the
    /// remaining keys, one row per colour. Each row can pick those keys or give them back to the lighting.</summary>
    void RenderFixedList()
    {
        if (LightingPage?.FixedListHost is not { } host) return;
        host.Children.Clear();
        if (_fixed.Count == 0) { host.Children.Add(Ui.Sub(L.T("No per-key colours in this preset."), 0, 0)); return; }
        var left = new HashSet<string>(_fixed.Keys, StringComparer.OrdinalIgnoreCase);
        var rows = new List<(string Name, string[] Keys)>();
        foreach (var g in Groups().Where(g => g.Keys.Length > 1).OrderByDescending(g => g.Keys.Length))
            if (g.Keys.All(_fixed.ContainsKey) && g.Keys.Count(left.Contains) > 1) { rows.Add((g.Name, g.Keys)); foreach (var k in g.Keys) left.Remove(k); }
        foreach (var byColour in left.GroupBy(k => _fixed[k]).OrderByDescending(x => x.Count()))
        {
            var ks = byColour.ToArray();
            string names = string.Join(", ", ks.Take(8).Select(KeyTitle)) + (ks.Length > 8 ? $" +{ks.Length - 8}" : "");
            rows.Add((names, ks));
        }
        foreach (var (name, keys) in rows)
        {
            var colours = keys.Select(k => _fixed[k]).Distinct().ToArray();
            var row = new DockPanel { Margin = new Thickness(0, 0, 0, 6), LastChildFill = true };
            var sw = new Border { Width = 18, Height = 18, CornerRadius = new CornerRadius(4), Margin = new Thickness(0, 0, 10, 0), BorderThickness = new Thickness(1),
                Background = colours.Length == 1 ? new System.Windows.Media.SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#" + colours[0]))
                                                 : System.Windows.Media.Brushes.Transparent,
                ToolTip = colours.Length == 1 ? "#" + colours[0] : L.T("Several colours") };
            sw.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
            DockPanel.SetDock(sw, Dock.Left); row.Children.Add(sw);
            var off = new Button { Content = L.T("Follow the effect"), Margin = new Thickness(6, 0, 0, 0), ToolTip = L.T("Remove these keys' custom colours so they follow the effect") };
            off.Click += (_, _) => { EditActiveLook(); foreach (var k in keys) SetFixed(k, null); FlushPending(); RenderGroups(); };
            DockPanel.SetDock(off, Dock.Right); row.Children.Add(off);
            // v1.9.6 (user: "remove Pick, make it Edit, and it opens the colour picker"): outlines the keys and opens the picker
            var pick = new Button { Content = L.T("Edit"), Margin = new Thickness(6, 0, 0, 0), ToolTip = L.T("Change the colour of these keys") };
            pick.Click += (_, _) => { PickGroup(name, keys); EditActiveLook(); PickFixedColour(name, keys); RenderGroups(); };
            DockPanel.SetDock(pick, Dock.Right); row.Children.Add(pick);
            row.Children.Add(Ui.Themed(new TextBlock { Text = L.F($"{name} · {KeysWord(keys.Length)}"), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis },
                TextBlock.ForegroundProperty, "TextBrush"));
            host.Children.Add(row);
        }
    }

    void NewGroup()
    {
        if (_sel.Count == 0) { _groupName = null; RenderGroups(); Dialog.Info(this, L.T("New Group"), L.T("Select keys in the preview, then choose “Save as group…”.")); return; }
        SaveGroupFromTab(_sel.ToArray());
    }

    void SaveGroupFromTab(string[] keys)
    {
        var dlg = new InputDialog(L.T("Save as group"), L.T("A name for these keys, e.g. “Gaming keys”:"), "", n => KeyGroups.CheckName(n)) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        KeyGroups.Save(dlg.Value, keys);
        _groupName = dlg.Value;
        RenderGroups();
    }

    /// <summary>v2.0.6 (review): the group's keys that aren't on the map now (numpad off, the other layout): they stay in it.</summary>
    string[] OffMap(string group) =>
        KeyGroups.Custom().FirstOrDefault(g => g.Name.Equals(group, StringComparison.OrdinalIgnoreCase)).Keys?.Where(k => !OnMap(k)).ToArray() ?? Array.Empty<string>();

    void RenameGroup(string old, string[] keys)
    {
        var dlg = new InputDialog(L.T("Rename group"), L.T("New name:"), old,
            n => n.Equals(old, StringComparison.OrdinalIgnoreCase) ? null : KeyGroups.CheckName(n) ??
                 (KeyGroups.Custom().Any(g => g.Name.Equals(n, StringComparison.OrdinalIgnoreCase)) ? L.T("You already have a group with that name.") : null)) { Owner = this };
        if (dlg.ShowDialog() != true || dlg.Value == old) return;
        keys = keys.Concat(OffMap(old)).ToArray();
        KeyGroups.Delete(old);
        KeyGroups.Save(dlg.Value, keys);
        _groupName = dlg.Value;
        RenderGroups();
    }
}
