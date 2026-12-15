using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ClaymoreIIControl.Services;

/// <summary>
/// v1.9.11 (user decision 2026-11-25: import + export): Armoury Crate's profile file for the Claymore II (".rog").
/// Format (verified 2026-11-25 with an exported file): base64( URL-encoded( JSON ) ), no encryption or signature.
/// JSON: deviceType "2", modelName "MA02", swProfileName, buttons {keyList, gammingMode {alttab, altf4, fan}},
/// lighting {switchStatus, previousSetting, deviceSetting {effectID, colorType, backgroundType, backgroundColor,
/// brightness 0-4, speed 0-2, direction, pattern {colors…}}}, indicator {effectMode}, power {timeToSleep,
/// lowPowerMode, powerSaving, powerSavingMode, …}.
/// effectID = the keyboard's own effect type (verified: Armoury's Starry Night profile sent 51 2C 06, static 51 2C 00).
/// Key functions use Armoury's own key codes and are not taken over (Armoury doesn't export macros either).
/// UNVERIFIED: Armoury's slow / fast speed codes (normal = 1 = our 3 is verified), whether Armoury accepts our export
/// (it has no keyList), and the meaning of powerSavingMode 2.
/// </summary>
public static class RogFile
{
    public sealed record Profile(string Name, OnboardSlot Lighting, string Indicator, string Sleep, string LowAlert, string Saving, bool BlockAltTab, bool BlockAltF4);

    static readonly string[] Fx = { "static", "breathing", "cycle", "reactive", "wave", "ripple", "starry", "quicksand", "current", "raindrop" };

    public static Profile Read(string path)
    {
        string text = File.ReadAllText(path).Trim();
        string json;
        try { json = Uri.UnescapeDataString(Encoding.UTF8.GetString(Convert.FromBase64String(text))); }
        catch (FormatException) { json = text; }                       // a plain JSON file works too
        var j = JsonNode.Parse(json) as JsonObject ?? throw new InvalidDataException(L.T("not an Armoury Crate profile"));
        if (S(j["modelName"]) is { Length: > 0 } model && model != "MA02") throw new InvalidDataException(L.F($"this profile is for another device ({model}), not the Claymore II"));

        var slot = new OnboardSlot();
        var d = j["lighting"]?["deviceSetting"] as JsonObject;
        // v2.0.4 (Neon review #12): true / false, or 1 / 0 as text or number
        bool on = j["lighting"]?["switchStatus"] is not JsonNode sw || sw.GetValueKind() == JsonValueKind.True || S(sw) == "1";
        if (d is not null)
        {
            int id = I(d["effectID"], 0);
            string fx = id >= 0 && id < Fx.Length ? Fx[id] : "static";
            if (fx == "quicksand") { fx = "current"; slot.Note = L.T("Armoury Crate's Quicksand was saved as Current (the closest matching effect)"); }
            slot.Effect = fx;
            var colors = d["pattern"]?["colors"] as JsonArray;
            string? C(int i) => colors is not null && colors.Count > i ? Rgb(colors[i]) : null;
            slot.Color1 = C(0) ?? "FF0000";
            string type = S(d["colorType"]) ?? "Single";
            slot.Color2 = type == "Double" ? C(1) : null;
            slot.Random = type == "Random";
            slot.Background = S(d["backgroundType"]) == "Single" ? Rgb(d["backgroundColor"]) : null;
            slot.Brightness = on ? Math.Clamp(I(d["brightness"], 4), 0, 4) * 25 : 0;
            slot.Speed = I(d["speed"], 1) switch { 0 => 1, 2 => 5, _ => 3 };   // slow / normal / fast (slow, fast: guessed)
        }
        string indicator = S(j["indicator"]?["effectMode"]) == "1" ? "battery" : "lighting";
        var p = j["power"] as JsonObject;
        int sleep = I(p?["timeToSleep"], -2);
        string sleepTag = sleep switch { 0 or -1 => "never", 1 or 2 or 3 or 5 or 10 => sleep.ToString(), _ => "default" };
        int low = I(p?["lowPowerMode"], -1);
        string lowTag = low switch { 0 => "never", 25 => "25", 50 => "50", _ => "default" };
        bool savingOn = p?["powerSaving"] is JsonNode ps && (ps.GetValueKind() == JsonValueKind.True || S(ps) == "1");
        string saving = p is null ? "default" : !savingOn ? "off" : S(p["powerSavingMode"]) == "2" ? "dim" : "leds_off";
        var gm = j["buttons"]?["gammingMode"];
        return new Profile(S(j["swProfileName"]) ?? Path.GetFileNameWithoutExtension(path), slot, indicator, sleepTag, lowTag, saving,
                           S(gm?["alttab"]) == "1", S(gm?["altf4"]) == "1");
    }

    public static void Write(string path, Profile pr)
    {
        var s = pr.Lighting;
        int id = Math.Max(0, Array.IndexOf(Fx, s.Effect is { Length: > 0 } e ? e : "static"));
        JsonObject Col(int key, string hex) => new() { ["key"] = key.ToString(), ["r"] = Convert.ToInt32(hex[..2], 16).ToString(), ["g"] = Convert.ToInt32(hex[2..4], 16).ToString(), ["b"] = Convert.ToInt32(hex[4..6], 16).ToString() };
        var colors = new JsonArray { Col(1, s.Color1) };
        if (s.Color2 is { } c2) colors.Add(Col(2, c2));
        var dev = new JsonObject
        {
            ["effectID"] = id.ToString(),
            ["colorType"] = s.Random ? "Random" : s.Color2 is not null ? "Double" : "Single",
            ["backgroundType"] = s.Background is not null ? "Single" : "Off",
            ["backgroundColor"] = Col(1, s.Background ?? "FF0000"),
            ["singleMulti"] = s.Color2 is not null ? "1" : "0",
            ["brightness"] = Math.Clamp((int)Math.Round(s.Brightness / 25.0), 0, 4).ToString(),
            ["speed"] = (s.Speed <= 2 ? 0 : s.Speed >= 4 ? 2 : 1).ToString(),
            ["direction"] = "-1", ["random"] = "-1", ["width"] = "-1",
            ["pattern"] = new JsonObject { ["key"] = "-1", ["colorNumber"] = colors.Count, ["colors"] = colors, ["singleColor"] = new JsonArray { Col(1, s.Color1) } },
        };
        int sleep = pr.Sleep == "never" ? 0 : int.TryParse(pr.Sleep, out int m) ? m : 3;
        var j = new JsonObject
        {
            ["deviceType"] = "2", ["modelName"] = "MA02", ["swProfileName"] = pr.Name,
            ["buttons"] = new JsonObject { ["keyList"] = new JsonObject(), ["gammingMode"] = new JsonObject { ["alttab"] = pr.BlockAltTab ? "1" : "0", ["altf4"] = pr.BlockAltF4 ? "1" : "0", ["fan"] = "0" } },
            ["lighting"] = new JsonObject { ["switchStatus"] = s.Brightness > 0, ["previousSetting"] = new JsonObject(), ["deviceSetting"] = dev },
            ["indicator"] = new JsonObject { ["effectMode"] = pr.Indicator == "battery" ? "1" : "0" },
            ["power"] = new JsonObject
            {
                ["timeToSleep"] = sleep.ToString(), ["lowPowerMode"] = pr.LowAlert is "25" or "50" ? pr.LowAlert : "0",
                ["powerSaving"] = pr.Saving is "dim" or "leds_off", ["powerSavingMode"] = pr.Saving == "dim" ? "2" : "1",
            },
        };
        string json = j.ToJsonString();
        File.WriteAllText(path, Convert.ToBase64String(Encoding.UTF8.GetBytes(Uri.EscapeDataString(json))));
    }

    static string? S(JsonNode? n) => n is null ? null : n.GetValueKind() == JsonValueKind.String ? n.GetValue<string>() : n.ToJsonString();
    static int I(JsonNode? n, int def) => int.TryParse(S(n), out int v) ? v : def;
    static string? Rgb(JsonNode? c)
    {
        if (c is null) return null;
        int r = I(c["r"], -1), g = I(c["g"], -1), b = I(c["b"], -1);
        return r < 0 || g < 0 || b < 0 ? null : $"{Math.Clamp(r, 0, 255):X2}{Math.Clamp(g, 0, 255):X2}{Math.Clamp(b, 0, 255):X2}";
    }
}
