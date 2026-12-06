using System.IO;

namespace ClaymoreIIControl.Services;

/// <summary>One onboard profile slot as the app stores it. Effect "" = the app leaves this slot alone on Sync.</summary>
public sealed class OnboardSlot
{
    public string Effect = "";               // "" | static | breathing | cycle | reactive | wave | ripple | starry | current | raindrop
    public string Color1 = "FF0000";
    public string? Color2;                   // second colour (null = one colour)
    public string? Background;               // background colour (null = none)
    public bool Random;                      // random / rainbow colours
    public int Speed = 3, Brightness = 100;  // speed 1 (slow) .. 5 (fast), brightness 0..100
    public string Direction = "right";       // wave: right | left | up | down
    public string? Note;                     // v1.9: why this is only the closest match ("Stored as Wave: …"); cleared on edit
}

/// <summary>
/// The 6 onboard profile slots, stored in Onboard.ini next to the bridge settings. Nothing reaches the keyboard until
/// the user presses Sync (the bridge then reads this file and writes every managed slot).
/// </summary>
public static class OnboardStore
{
    public const int Slots = 6;
    public static string FilePath => Path.Combine(Path.GetDirectoryName(AppSettings.BridgeIniPath())!, "Onboard.ini");

    /// <summary>Effects the keyboard can store, with labels and which options they use.</summary>
    public static readonly (string Tag, string Label)[] Effects =
    {
        ("", L.T("Leave unchanged")), ("static", L.T("Solid colour")), ("breathing", L.T("Breathing")), ("cycle", L.T("Colour cycle")),
        ("reactive", L.T("Reactive (lights up on keypress)")), ("wave", L.T("Wave")), ("ripple", L.T("Ripple")), ("starry", L.T("Starry night")),
        ("current", L.T("Current")), ("raindrop", L.T("Raindrop")),
    };

    public static bool HasSpeed(string fx) => fx is not ("" or "static");
    public static bool HasRandom(string fx) => fx is not ("" or "static");
    public static bool HasSecondColour(string fx) => fx is "breathing" or "reactive" or "wave" or "ripple" or "starry" or "current" or "raindrop";
    public static bool HasBackground(string fx) => fx is "reactive" or "starry" or "current" or "raindrop";
    public static bool HasDirection(string fx) => fx is "wave";

    public static OnboardSlot[] Load()
    {
        var slots = Enumerable.Range(0, Slots).Select(_ => new OnboardSlot()).ToArray();
        var ini = new IniFile(FilePath);
        for (int i = 0; i < Slots; i++)
        {
            string sec = "slot" + (i + 1);
            var s = slots[i];
            s.Effect = (ini.Get(sec, "effect") ?? "").ToLowerInvariant();
            if (!Effects.Any(e => e.Tag == s.Effect)) s.Effect = "";
            s.Color1 = Hex(ini.Get(sec, "color1")) ?? s.Color1;
            s.Color2 = Hex(ini.Get(sec, "color2"));
            s.Background = Hex(ini.Get(sec, "background"));
            s.Random = ini.Get(sec, "random") is "true" or "1";
            if (int.TryParse(ini.Get(sec, "speed"), out int sp)) s.Speed = Math.Clamp(sp, 1, 5);
            if (int.TryParse(ini.Get(sec, "brightness"), out int br)) s.Brightness = Math.Clamp(br, 0, 100);
            s.Direction = ini.Get(sec, "direction") is "left" or "up" or "down" ? ini.Get(sec, "direction")! : "right";
            s.Note = ini.Get(sec, "note") is { Length: > 0 } n ? n : null;
        }
        return slots;
    }

    public static void Save(OnboardSlot[] slots)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        var ini = new IniFile(FilePath);
        for (int i = 0; i < Slots && i < slots.Length; i++)
        {
            string sec = "slot" + (i + 1);
            var s = slots[i];
            ini.Set(sec, "effect", s.Effect);
            ini.Set(sec, "color1", s.Color1);
            ini.Set(sec, "color2", s.Color2 ?? "none");
            ini.Set(sec, "background", s.Background ?? "none");
            ini.Set(sec, "random", s.Random ? "true" : "false");
            ini.Set(sec, "speed", s.Speed.ToString());
            ini.Set(sec, "brightness", s.Brightness.ToString());
            ini.Set(sec, "direction", s.Direction);
            ini.Set(sec, "note", s.Note ?? "");
        }
        ini.Save();
    }

    static string? Hex(string? v)
    {
        v = v?.Trim().TrimStart('#');
        return v is { Length: 6 } && v.All(Uri.IsHexDigit) ? v.ToUpperInvariant() : null;
    }

    /// <summary>Name of a keyboard effect number as reported by the keyboard (12 00, byte 10).</summary>
    public static string FxName(int fx) => fx switch
    {
        0 => L.T("Solid colour"), 1 => L.T("Breathing"), 2 => L.T("Colour cycle"), 3 => L.T("Reactive"), 4 => L.T("Wave"), 5 => L.T("Ripple"),
        6 => L.T("Starry night"), 7 => L.T("Quicksand"), 8 => L.T("Current"), 9 => L.T("Raindrop"), _ => "—"
    };
}
