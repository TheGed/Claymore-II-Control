namespace ClaymoreIIControl.Services;

/// <summary>v1.9.4 firmware check (user decision 2026-11-18): no flasher and no live checks. The latest ASUS versions
/// are built in and updated with each app release; the app compares the keyboard's own report with them and shows
/// ASUS's download page and the steps.</summary>
static class FirmwareInfo
{
    /// <summary>When the list below was last checked (shown in the app).</summary>
    public const string CheckedOn = "18 Nov 2026";
    public const string Keyboard = "30.93.04", Dongle = "2.00.04", Numpad = "2.00.03";
    // v1.9.5 (user): ASUS's ROG forum post with the standalone package ("MA02 FW update.zip", keyboard 30.93.04, dongle
    // 2.00.04, numpad 2.00.03); the product page only offers Armoury Crate
    public const string AsusPage = "https://rog-forum.asus.com/t5/gaming-keyboards/rog-claymore-ii-firmware-update-to-improve-battery-longevity/td-p/977958";

    /// <summary>-1 = older than the latest, 0 = the same, 1 = newer, null = not known (empty or unreadable).</summary>
    public static int? Compare(string have, string latest)
    {
        if (!TryParts(have, out var a) || !TryParts(latest, out var b)) return null;
        for (int i = 0; i < Math.Max(a.Length, b.Length); i++)
        {
            int x = i < a.Length ? a[i] : 0, y = i < b.Length ? b[i] : 0;
            if (x != y) return x < y ? -1 : 1;
        }
        return 0;
    }

    static bool TryParts(string v, out int[] parts)
    {
        parts = Array.Empty<int>();
        if (string.IsNullOrWhiteSpace(v)) return false;
        var s = v.Split('.');
        parts = new int[s.Length];
        for (int i = 0; i < s.Length; i++) if (!int.TryParse(s[i], out parts[i])) return false;
        return true;
    }
}
