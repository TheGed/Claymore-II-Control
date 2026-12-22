using System.Windows;
using ClaymoreIIControl.Services;

namespace ClaymoreIIControl;

/// <summary>v1.22 (F16, owner 2026-12-02): travel mode. One click writes the setup into the keyboard so it behaves the
/// same on a PC without the app: every stored profile gets the keyboard effect closest to its preset (as "Match
/// preset" + Sync), and the active profile's simple key changes become hardware key jobs (`HW key action`, as the
/// "Store on the keyboard" tick on Macros › Keys). Keys it moved are listed in the key set's `[travel] keys`, so
/// "Back to the app" can give them back. Verified on the keyboard (owner, 2026-12-06 desk tests M5/M6): hardware key jobs are kept per
/// stored profile, and they work with no software running (desk tests H / AC).</summary>
public partial class MainWindow
{
    /// <summary>Actions the bridge's HwTarget / HwComboSteps can store (the rest is refused by the bridge anyway).</summary>
    static bool CanTravel(string action)
    {
        string a = action.Trim().ToLowerInvariant();
        return a is "disabled" or "mouse:left" or "mouse:right" or "media:volup" or "media:mute"
            || (a.StartsWith("key:") && a.Length > 4 && a.Split('+').Length <= 7);
    }

    /// <summary>The key set file the active profile uses (the main settings for "Default").</summary>
    IniFile ActiveKeySet(out string name)
    {
        name = SlotStore.MacroSet(_slot);
        if (MacroSetStore.IsDefault(name) || !MacroSetStore.Exists(name)) { name = MacroSetStore.Default; FlushPending(); _ini.Load(); return _ini; }
        return new IniFile(MacroSetStore.FileOf(name));
    }

    internal async void OnbTravel_Click(object sender, RoutedEventArgs e)
    {
        if (_syncing || _slots.Length == 0) return;
        FlushPending();
        var set = ActiveKeySet(out string setName);
        var moved = (set.Get("travel", "keys") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        bool back = false;
        if (moved.Length > 0)
        {
            bool? c = Dialog.Choose(this, L.T("Travel mode is on"),
                L.F($"Key assignments from “{setName}” stored on the keyboard: {moved.Length}. Store the setup again or move the assignments back to the app?"),
                L.T("Store again"), L.T("Back to the app"));
            if (c is null) return;
            back = c == false;
        }
        if (back) { await TravelBack(set, moved); return; }

        var keys = set.Entries("keys").ToList();
        var hold = set.Entries("hold").Select(kv => kv.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        bool Special(string k) => k == "Wheel" || k.StartsWith("Wheel", StringComparison.Ordinal) || KeyboardLayout.IsSpecial(k);
        var candidates = keys.Where(kv => !kv.Value.TrimStart().StartsWith("hw:", StringComparison.OrdinalIgnoreCase) && !hold.Contains(kv.Key) && !Special(kv.Key) && CanTravel(kv.Value)).ToList();
        var stays = keys.Where(kv => !kv.Value.TrimStart().StartsWith("hw:", StringComparison.OrdinalIgnoreCase) && !candidates.Contains(kv)).Select(kv => KeyWord(kv.Key)).ToList();

        string text = L.T("Stores supported key assignments and lighting on the keyboard for use without the app:") + "\n\n"
            + L.T("• Lighting: each stored profile uses the effect on the keyboard that best matches its preset.") + "\n"
            + L.F($"• Key assignments to store on the keyboard: {candidates.Count} from profile “{SlotStore.Name(_slot)}” (key set “{setName}”).") + "\n"
            + (stays.Count > 0 ? L.F($"• Key assignments that stay in the app (not supported by the keyboard): {string.Join(", ", stays.Take(8))}{(stays.Count > 8 ? " …" : "")}") + "\n" : "")
            + "\n" + L.T("Key assignments are stored only in the profile active on the keyboard. Other profiles keep their own assignments. Move these assignments back any time with Travel mode › Back to the app.");
        if (!Dialog.Confirm(this, L.T("Travel mode"), text, L.T("Store on keyboard"))) return;

        // 1. lighting: closest effect for every profile, then one Sync
        var notes = new List<string>();
        for (int i = 0; i < _slots.Length; i++)
            if (MatchLookInto(i) is string why) notes.Add(SlotStore.Label(i + 1) + ": " + why);
        _keepNote = true; SaveSlots(); _keepNote = false;       // v2.0.6: "closest match" stays on the shown profile too
        ShowSlot();
        if (!await SyncOnboardAsync()) return;
        string lightDone = OnbSyncStatus.Text;

        // 2. keys: one HW write each; stop on "asleep / not connected", skip what the keyboard refuses
        var done = moved.ToList();
        var refused = new List<string>();
        OnbSyncBtn.IsEnabled = false; _syncing = true;
        try
        {
            foreach (var (k, v) in candidates)
            {
                int slot = _slot;
                OnbSyncStatus.Text = L.F($"Storing {KeyWord(k)} on the keyboard…");
                string? r = await _bridge.SlowCommandAsync("HW " + k + " " + v.Trim());
                if (r == "HW ok")
                {
                    if (!done.Contains(k, StringComparer.OrdinalIgnoreCase)) done.Add(k);
                    // v2.0.6 (review): written at once into the file as it is now; at the end it lost to any page that reloaded
                    // the settings, or overwrote a key changed meanwhile
                    set.Load();
                    set.Set("keys", k, "hw:" + v.Trim()); MarkHw(set, k, slot, true);
                    set.Set("travel", "keys", string.Join(",", done));
                    set.Save();
                    continue;
                }
                if (r is null || r.Contains("not_linked") || r.Contains("not_connected") || r.Contains("busy"))
                {
                    notes.Add(L.T("The keyboard stopped responding (it may be asleep or unplugged) — wake it or reconnect it, then run Travel mode again."));
                    break;
                }
                // v1.24.2 (owner's desk test): say why, not only which key
                string why = r.Contains("key_not_supported") ? L.T("the keyboard can't store an assignment for this key")
                           : r.Contains("action_not_supported") ? L.T("the keyboard can't store this action")
                           : L.T("couldn't save to the keyboard");
                refused.Add($"{KeyWord(k)} ({why})");
            }
        }
        finally
        {
            _syncing = false; OnbSyncBtn.IsEnabled = true;
        }
        if (refused.Count > 0) notes.Add(L.F($"Couldn't store these key assignments on the keyboard: {string.Join(", ", refused)}. They stay in the app."));
        RefreshMacroList();
        int inKb = set.Entries("keys").Count(kv => kv.Value.TrimStart().StartsWith("hw:", StringComparison.OrdinalIgnoreCase));
        OnbSyncStatus.Text = L.F($"✔ Travel mode: lighting stored on the keyboard. Key assignments stored: {inKb}.");
        Dialog.Info(this, L.T("Travel mode"), lightDone + "\n" + OnbSyncStatus.Text + (notes.Count > 0 ? "\n\n" + string.Join("\n", notes) : ""));
    }

    /// <summary>Gives the keys travel mode moved back to the app: the keyboard's job back to normal, the setting without hw:.</summary>
    async Task TravelBack(IniFile set, string[] moved)
    {
        List<string> left = new(), other = new();
        _syncing = true; OnbSyncBtn.IsEnabled = false;
        try
        {
            foreach (var k in moved)
            {
                string v = (set.Get("keys", k) ?? "").Trim();
                if (!v.StartsWith("hw:", StringComparison.OrdinalIgnoreCase)) continue;      // changed on Macros since
                if (HwElsewhere(set, k)) { left.Add(k); other.Add(k); continue; }          // v2.0.6: stored in another profile
                int slot = _slot;
                OnbSyncStatus.Text = L.F($"Moving {KeyWord(k)} back to the app…");
                if (await _bridge.SlowCommandAsync("HW " + k + " default") != "HW ok") { left.Add(k); continue; }
                set.Load();
                if (MarkHw(set, k, slot, false)) set.Set("keys", k, v[3..]); else { left.Add(k); other.Add(k); }
                set.Save();
            }
            set.Load();
            if (left.Count > 0) set.Set("travel", "keys", string.Join(",", left)); else set.RemoveSection("travel");
            set.Save();
        }
        finally { _syncing = false; OnbSyncBtn.IsEnabled = true; }
        RefreshMacroList();
        OnbSyncStatus.Text = other.Count > 0 ? HwLeftText(other) : left.Count == 0
            ? L.T("✔ Travel mode off: key assignments are back in the app. Lighting stays on the keyboard.")
            : L.F($"Key assignments still on the keyboard: {left.Count}. The keyboard may be asleep or unplugged — wake it or reconnect it, then try again.");
    }
}
