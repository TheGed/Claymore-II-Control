using System.Windows;
using System.Windows.Controls;
using ClaymoreIIControl.Services;

namespace ClaymoreIIControl;

/// <summary>Keys &amp; macros › Groups (v1.8, user mockup 1B "chips"): every key group as a chip; the picked group's
/// keys get the accent outline on the map (the shared <c>_sel</c> of the key popup). A click on the map adds or takes
/// away a key. Actions: colour the keys (the active profile's look, like the Home popup), give them back to the
/// lighting, save the pick as a new group, rename / delete your own groups. Groups only select keys
/// (Services/KeyGroups.cs); colours stay per key in the look's [fixed].</summary>
public partial class MainWindow
{
    bool _groupMode;          // _sel belongs to the Groups tab (cleared when leaving it)
    string? _groupName;       // the chip last picked (kept while its keys are edited)

    bool OnGroupsTab => _page == "Macros" && OnTab("Groups");

    /// <summary>Called from PageShown: draws the tab when it is open, drops its pick when it is left.</summary>
    void GroupsShown()
    {
        if (OnGroupsTab) { _groupMode = true; RenderGroups(); return; }
        if (!_groupMode) return;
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
        var host = MacrosPage.GroupsHost;
        host.Children.Clear();
        var groups = Groups();
        var keys = _sel.ToArray();
        string? match = keys.Length > 0 ? GroupOf(keys) : null;

        host.Children.Add(Ui.Sub("Pick a group: its keys light up on the map. Click keys on the map to add or take them away.", 0, 8));
        var chips = new WrapPanel();
        foreach (var (n, gk, _) in groups) chips.Children.Add(Chip(n, n == match, () => PickGroup(n, gk)));
        chips.Children.Add(Chip("+ New group", false, NewGroup));
        host.Children.Add(chips);

        // what is picked, and what can be done with it
        bool custom = match is not null && groups.Any(g => g.Name == match && g.Custom);
        string what = keys.Length == 0 ? "Nothing picked yet."
            : match is not null ? $"{match} · {keys.Length} key{(keys.Length == 1 ? "" : "s")} · {(custom ? "your group" : "built in")}"
            : $"{keys.Length} key{(keys.Length == 1 ? "" : "s")} picked" + (_groupName is not null ? $" (changed from “{_groupName}”)" : "");
        host.Children.Add(Ui.Themed(new TextBlock { Text = what, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 10, 0, 6) }, TextBlock.ForegroundProperty, "TextBrush"));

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
        Btn("Colour these keys…", () => { EditActiveLook(); PickFixedColour(match ?? $"{keys.Length} keys", keys); RenderGroups(); }, true, any);
        Btn("Follow lighting", () => { EditActiveLook(); foreach (var k in keys) SetFixed(k, null); FlushPending(); RenderGroups(); },
            on: any && keys.Any(_fixed.ContainsKey)).ToolTip = "Give these keys back to the lighting effect";
        if (any && match is null) Btn("Save as group…", () => SaveGroupFromTab(keys));
        if (_groupName is not null && match is null && groups.Any(g => g.Name == _groupName && g.Custom))
            Btn($"Save to “{_groupName}”", () => { KeyGroups.Save(_groupName, keys); RenderGroups(); });
        if (custom)
        {
            Btn("Rename…", () => RenameGroup(match!, keys));
            Btn("Delete", () =>
            {
                if (!Dialog.Confirm(this, $"Delete the group “{match}”?", "Only the group goes. The keys keep their colours.", "Delete", danger: true)) return;
                KeyGroups.Delete(match!); _groupName = null; _sel.Clear(); ResetKeyBorders(); RenderGroups();
            });
        }
        host.Children.Add(row);
        host.Children.Add(Ui.Foot($"Colours go into “{LookStore.LookOf(_slot) ?? _look}”, the preset of the active profile {SlotStore.Label(_slot)}. Your groups are kept for every profile."));
    }

    void NewGroup()
    {
        if (_sel.Count == 0) { _groupName = null; RenderGroups(); Dialog.Info(this, "New group", "Click the keys you want on the map first, then press “Save as group…”."); return; }
        SaveGroupFromTab(_sel.ToArray());
    }

    void SaveGroupFromTab(string[] keys)
    {
        var dlg = new InputDialog("Save as group", "A name for these keys, e.g. “Gaming keys”:", "", n => KeyGroups.CheckName(n)) { Owner = this };
        if (dlg.ShowDialog() != true) return;
        KeyGroups.Save(dlg.Value, keys);
        _groupName = dlg.Value;
        RenderGroups();
    }

    void RenameGroup(string old, string[] keys)
    {
        var dlg = new InputDialog("Rename group", "New name:", old,
            n => n.Equals(old, StringComparison.OrdinalIgnoreCase) ? null : KeyGroups.CheckName(n) ??
                 (KeyGroups.Custom().Any(g => g.Name.Equals(n, StringComparison.OrdinalIgnoreCase)) ? "You already have a group with that name." : null)) { Owner = this };
        if (dlg.ShowDialog() != true || dlg.Value == old) return;
        KeyGroups.Delete(old);
        KeyGroups.Save(dlg.Value, keys);
        _groupName = dlg.Value;
        RenderGroups();
    }
}
