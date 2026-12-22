using ClaymoreIIControl.Services;

namespace ClaymoreIIControl;

/// <summary>v2.0.6 (review): key jobs stored in the keyboard ("hw:" in a key set). The keyboard keeps them per profile, but
/// a key set is shared by profiles, so the set also says where each one is: [hw] CapsLock = 1,3. In the other profiles the
/// bridge runs the job itself. Keys stored before v2.0.6 have no [hw] line and count as stored in the active profile.</summary>
public partial class MainWindow
{
    static bool IsHw(string? action) => (action ?? "").TrimStart().StartsWith("hw:", StringComparison.OrdinalIgnoreCase);

    static List<int> HwSlots(IniFile ini, string key) =>
        (ini.Get("hw", key) ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(t => int.TryParse(t, out int n) ? n : 0).Where(n => n is >= 1 and <= SlotStore.Count).Distinct().OrderBy(n => n).ToList();

    /// <summary>Notes that profile <paramref name="slot"/> stores (or no longer stores) the key; doesn't save the file. False
    /// when another profile still stores it: its "hw:" entry then has to stay.</summary>
    static bool MarkHw(IniFile ini, string key, int slot, bool stored)
    {
        var slots = HwSlots(ini, key).Where(n => n != slot).ToList();
        if (stored) slots.Add(slot);
        if (slots.Count == 0) ini.Remove("hw", key); else ini.Set("hw", key, string.Join(",", slots.OrderBy(n => n)));
        return stored || slots.Count == 0;
    }

    /// <summary>The key is stored, but not in the keyboard's active profile: nothing to take back here.</summary>
    bool HwElsewhere(IniFile ini, string key) => HwSlots(ini, key) is { Count: > 0 } s && !s.Contains(_slot);

    string HwLeftText(IEnumerable<string> keys) =>
        L.F($"Still stored on the keyboard: {string.Join(", ", keys.Select(KeyWord))}. Switch to the profile they were stored in, wake the keyboard and try again.");

    /// <summary>Gives the set's stored keys (all, or only <paramref name="only"/>) their normal job back in the keyboard and
    /// keeps the job in the app instead. False (and a note) when one couldn't: it stays marked as stored.</summary>
    async Task<bool> HwToApp(IniFile ini, IEnumerable<string>? only)
    {
        var pick = only?.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var left = new List<string>();
        foreach (var (k, v) in ini.Entries("keys").Where(e => IsHw(e.Value) && (pick is null || pick.Contains(e.Key))).ToList())
        {
            int slot = _slot;
            if (HwElsewhere(ini, k) || await _bridge.SlowCommandAsync("HW " + k + " default") != "HW ok") { left.Add(k); continue; }
            ini.Load();                                    // edited elsewhere meanwhile: only this key changes
            if (MarkHw(ini, k, slot, false)) ini.Set("keys", k, v.Trim()[3..]); else left.Add(k);      // another profile still has it
            ini.Save();
        }
        if (left.Count == 0) return true;
        Dialog.Info(this, L.T("Not saved"), HwLeftText(left));
        return false;
    }
}
