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
                L.F($"{moved.Length} key assignment(s) of the key set “{setName}” live in the keyboard. Write the setup again, or give those keys back to the app?"),
                L.T("Write again"), L.T("Back to the app"));
            if (c is null) return;
            back = c == false;
        }
        if (back) { await TravelBack(set, moved); return; }

        var keys = set.Entries("keys").ToList();
        var hold = set.Entries("hold").Select(kv => kv.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        bool Special(string k) => k == "Wheel" || k.StartsWith("Wheel", StringComparison.Ordinal) || KeyboardLayout.SpecialKeys.Any(s => s.Name == k);
        var candidates = keys.Where(kv => !kv.Value.TrimStart().StartsWith("hw:", StringComparison.OrdinalIgnoreCase) && !hold.Contains(kv.Key) && !Special(kv.Key) && CanTravel(kv.Value)).ToList();
        var stays = keys.Where(kv => !kv.Value.TrimStart().StartsWith("hw:", StringComparison.OrdinalIgnoreCase) && !candidates.Contains(kv)).Select(kv => KeyWord(kv.Key)).ToList();

        string text = L.T("Writes your setup into the keyboard, so it looks and works the same on a PC without the app:") + "\n\n"
            + L.T("• Lighting: every profile stored on the keyboard gets the keyboard effect closest to its preset.") + "\n"
            + L.F($"• Keys: {candidates.Count} key assignment(s) of the profile “{SlotStore.Name(_slot)}” (key set “{setName}”) move into the keyboard.") + "\n"
            + (stays.Count > 0 ? L.F($"• Stay in the app (the keyboard can't hold them): {string.Join(", ", stays.Take(8))}{(stays.Count > 8 ? " …" : "")}") + "\n" : "")
            + "\n" + L.T("Key assignments are stored in this profile only (checked on the keyboard): the other profiles keep their own keys. Take them back any time with Travel mode › Back to the app.");
        if (!Dialog.Confirm(this, L.T("Travel mode"), text, L.T("Write to keyboard"))) return;

        // 1. lighting: closest effect for every profile, then one Sync
        var notes = new List<string>();
        for (int i = 0; i < _slots.Length; i++)
            if (MatchLookInto(i) is string why) notes.Add(SlotStore.Label(i + 1) + ": " + why);
        SaveSlots();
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
                OnbSyncStatus.Text = L.F($"Writing {KeyWord(k)} to the keyboard…");
                string? r = await _bridge.SlowCommandAsync("HW " + k + " " + v.Trim());
                if (r == "HW ok")
                {
                    set.Set("keys", k, "hw:" + v.Trim());
                    if (!done.Contains(k, StringComparer.OrdinalIgnoreCase)) done.Add(k);
                    continue;
                }
                if (r is null || r.Contains("not_linked") || r.Contains("not_connected") || r.Contains("busy"))
                {
                    notes.Add(L.T("The keyboard stopped answering (asleep or unplugged) — press a key and run Travel mode again."));
                    break;
                }
                // v1.24.2 (owner's desk test): say why, not only which key
                string why = r.Contains("key_not_supported") ? L.T("the keyboard can't change this key")
                           : r.Contains("action_not_supported") ? L.T("the keyboard can't store this action")
                           : L.T("the write failed");
                refused.Add($"{KeyWord(k)} ({why})");
            }
        }
        finally
        {
            if (done.Count > 0) set.Set("travel", "keys", string.Join(",", done));
            set.Save();
            _syncing = false; OnbSyncBtn.IsEnabled = true;
        }
        if (refused.Count > 0) notes.Add(L.F($"The keyboard didn't take: {string.Join(", ", refused)} (they stay in the app)."));
        RefreshMacroList();
        int inKb = set.Entries("keys").Count(kv => kv.Value.TrimStart().StartsWith("hw:", StringComparison.OrdinalIgnoreCase));
        OnbSyncStatus.Text = L.F($"✔ Travel mode: lighting stored, {inKb} key assignment(s) in the keyboard.");
        Dialog.Info(this, L.T("Travel mode"), lightDone + "\n" + OnbSyncStatus.Text + (notes.Count > 0 ? "\n\n" + string.Join("\n", notes) : ""));
    }

    /// <summary>Gives the keys travel mode moved back to the app: the keyboard's job back to normal, the setting without hw:.</summary>
    async Task TravelBack(IniFile set, string[] moved)
    {
        var left = new List<string>();
        _syncing = true; OnbSyncBtn.IsEnabled = false;
        try
        {
            foreach (var k in moved)
            {
                string v = (set.Get("keys", k) ?? "").Trim();
                if (!v.StartsWith("hw:", StringComparison.OrdinalIgnoreCase)) continue;      // changed on Macros since
                OnbSyncStatus.Text = L.F($"Giving {KeyWord(k)} back to the app…");
                if (await _bridge.SlowCommandAsync("HW " + k + " default") != "HW ok") { left.Add(k); continue; }
                set.Set("keys", k, v[3..]);
            }
            if (left.Count > 0) set.Set("travel", "keys", string.Join(",", left)); else set.RemoveSection("travel");
            set.Save();
        }
        finally { _syncing = false; OnbSyncBtn.IsEnabled = true; }
        RefreshMacroList();
        OnbSyncStatus.Text = left.Count == 0
            ? L.T("✔ Travel mode off: the keys are back in the app. The stored lighting stays.")
            : L.F($"{left.Count} key(s) are still in the keyboard (asleep or unplugged?) — press a key and try again.");
    }
}
