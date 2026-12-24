// Claymore II Control bridge — Settings (ClaymoreIIBridge.ini, profiles, looks), the numpad keys' bits, app rules and the program in front.
// Part of the ClaymoreIIBridge class (v1.9.10: the one 3,600-line file was split by area; see ClaymoreIIBridge.cs).

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32.SafeHandles;

static partial class ClaymoreIIBridge
{
    // ---- settings ---------------------------------------------------------------------------
    // The effect / base / ripple mode as numbers, worked out once when settings load (Settings.BuildSpecial), so
    // drawing a frame doesn't compare text for every key. An unknown effect name draws as "static".
    const int FX_STATIC = 0, FX_BREATHING = 1, FX_CYCLE = 2, FX_RAINBOW = 3, FX_WAVE = 4, FX_VISOR = 5,
              FX_GRADIENT = 6, FX_AURORA = 7, FX_FIRE = 8, FX_HEATMAP = 9, FX_AUDIO = 10,
              FX_EQ = 11, FX_BASS = 12, FX_STARRY = 13, FX_RAIN = 14, FX_BREATHE2 = 15, FX_SPOT = 16;   // v1.9.5
    static readonly string[] APP_FX_NAMES = { "static", "breathing", "cycle", "rainbow", "wave", "visor", "gradient", "aurora", "fire", "heatmap", "audio",
                                              "eq", "bass", "starry", "rain", "breathe2", "spot" };
    const int BASE_NONE = 0, BASE_EFFECT = 1, BASE_FOLLOW = 2, BASE_STATIC = 3;
    const int RIPPLE_OFF = 0, RIPPLE_AUTO = 1, RIPPLE_COLOR = 2;

    class Settings
    {
        public int FxId, BaseId, RippleId;          // set by BuildSpecial from Effect / Base / RippleMode

        public string Base = "effect";              // effect | follow | static
        public byte[] BaseColor = { 0x00, 0x40, 0xFF };
        public string Effect = "wave";              // see APP_FX_NAMES (v1.9.5 adds eq, bass, starry, rain, breathe2, spot)
        public byte[] Color1 = { 0x00, 0x9B, 0xFF }, Color2 = { 0xFF, 0x00, 0x8C };
        // v1.9.6 (user: "selectable colour numbers"): [effect] colors = 1..6 hex colours, background, all_colours
        // (rainbow / cycle: the full spectrum instead of the list). Missing = built from color1 / color2 as before.
        public byte[][] ColorList; public byte[] Background; public bool AllColours = true;
        public byte[][] Fg, FireRamp, HeatRamp; public byte[] Bg;   // set by BuildSpecial
        public double EffectSpeed = 1.0, Brightness = 1.0;
        public bool Reverse;
        public int Fps = 30;
        public string RippleMode = "auto";          // auto | color | off
        public byte[] RippleColor = { 0xFF, 0xFF, 0xFF };
        // v1.9.5 (user): [effect] brightness now dims every lighting source (effect, static colour, OpenRGB); ripples and
        // per-key colours have their own ([ripple] brightness, [keyboard] fixed_brightness, 0..100, saved in the preset)
        public double RippleBright = 1, FixedBright = 1;
        public double Speed = 16, Width = 1.6, Life = 0.9, Strength = 1.0;
        public bool BlackOnSleep = true, BlackOnShutdown = true;
        public bool PauseLocked = true;             // [power] pause_locked: effects stand still while the PC is locked / the screen is off
        public string Gauge = "low";                // off | low | always
        public bool BatteryHistory = true;          // v1.9.3 [battery] history: one reading a minute into battery-history.csv
        public int GaugeLow = 20;
        public string KbSleep = "default", PowerSaving = "default", CableSleep = "never";
        public bool BlockAltTab, BlockAltF4;          // v1.9.11 [gaming] block_alt_tab / block_alt_f4 (per profile: Slots\<n>.ini, Games\<exe>.ini)
        public string LowAlert = "default";          // v1.9.11 [power] low_alert = default | never | 25 | 50 (51 3A)
        public string Indicator = "default";       // battery indicator: default | battery | lighting | levels (v1.6: the bridge draws the bars per level)
        public int[] BarSteps = { 75, 50, 25 };    // v1.9.6 (user): [battery] bar_steps = 4 bars above the 1st %, 3 above the 2nd, 2 above the 3rd
        public byte[][] BarColors = { new byte[] { 0x3D, 0xDC, 0x84 }, new byte[] { 0x3D, 0xDC, 0x84 }, new byte[] { 0xF5, 0xB9, 0x42 }, new byte[] { 0xFF, 0x4D, 0x4D } };   // [battery] bar_colors: 4 bars, 3, 2, 1
        public string Look = "";                    // [profile] look in the profile file (v1.6): Profiles\<look>.ini holds the lighting
        public bool LocksOn;                        // [locks] on (in the look): Caps / Num / Scroll Lock lit while on, beats every layer
        public byte[] LockColor = { 0xFF, 0xFF, 0xFF };
        // v1.9.13 (user): [logo] = the ROG logo's own look (main settings only). own = the logo never shows the lighting,
        // only this look (and notifications on top); off = the lighting shows on it except while a notification plays.
        public bool LogoOwn;
        public string LogoStyle = "static";
        public byte[] LogoColor = { 0xFF, 0xFF, 0xFF }, LogoColor2 = { 0x00, 0x78, 0xFF };
        public double LogoSpeed = 1, LogoBright = 1;
        public int[] IndicatorLeds;                 // LED ids of the indicator bars, left to right (null = IND_FOUND)
        public Dictionary<int, byte[]> Fixed = new Dictionary<int, byte[]>();   // key index -> permanent colour ([fixed])
        // v1.9.16 (review O2 / O3, off until the user's desk test): [performance] still_resend = seconds between two
        // sends of an unchanged picture (1 = as before, up to 10); device_watch = true: list the HID devices only when
        // Windows reports a device change (WM_DEVICECHANGE), with a 60 s safety net, instead of at every status query
        public double StillResend = 1;
        public bool DeviceWatch;
        // v1.9.18 new lights (main settings only, Bridge.Layers.cs): [evening] dimming, [levelbar] wheel level on 1..0,
        // [mic] mute light key (+ toggle)
        public bool EveningOn; public int EveningFrom = 23 * 60, EveningTo = 7 * 60; public double EveningLevel = 0.3;
        public bool DongleDim; public double DongleLevel = 0.5;      // v2.0.7 (owner): [dongle] dim / level (5..100 %), every profile
        public bool LevelBar = true;
        // v1.22: [loadbar] system load on a key row (Bridge.Load.cs): on, source = cpu | ram, row = numrow | frow
        public bool LoadOn; public string LoadSource = "cpu", LoadRow = "numrow";
        public string MicKey = "none"; public int MicIdx = -1; public byte[] MicColor = { 0xFF, 0x00, 0x00 }; public bool MicToggle = true;
        // v1.12 F3: [langlight] typing-language light (target "logo" or a key; colours per culture name, Bridge.Layers.cs)
        public bool LangOn; public string LangTarget = "logo"; public int LangIdx = -1;
        public Dictionary<string, byte[]> LangColors = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        public bool ReadOnly;                        // v1.21 (review PUB-9): [debug] read_only = true: only lighting frames and 12 xx questions are sent
        public bool DeskTests;                       // v1.9.15 (review S6): [debug] desk_tests = true lets the desk-test commands run
        public string MacroSet = "Default";         // [macros] set: Default = [keys] here, else Macros\<name>.ini
        public string Control = "app";              // app (Claymore II Control draws the lighting) | onboard (onboard memory only)
        public string FollowIdle = "hold";          // OpenRGB mode while OpenRGB sends nothing: hold | effect
        public string RuleExe = "";                 // program whose app rule is active right now ("" = none)
        public Dictionary<string, string> Keys = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        // v1.12 F5: [hold] key = job while the key is held ([keys] = its tap job); [macros] hold_ms = when a press counts as held
        public Dictionary<string, int> HwSlots = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);   // v2.0.6: [hw] key = 1,3: the profiles whose keyboard memory holds its "hw:" job (bit 0 = profile 1)
        public Dictionary<string, string> Hold = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public int HoldMs = 200;
        public bool MacrosEnabled = true;
        public bool ClaymoreOnly = true;            // v2.0.1 [input] claymore_only: ripples / heat only from the Claymore's keys
        public bool StuckGuard = true;              // v2.0.5 [input] stuck_guard: let go of keys the keyboard says are up
        public string WheelMode = "volume";         // [wheel] mode: volume | scroll | hscroll | zoom | brightness | macros (per profile)
        public string[] WheelCycle = { "volume", "scroll", "zoom" };   // [wheel] cycle: modes "wheel:cycle" (M3) steps through
        public string WheelHold = "hscroll";        // [wheel] hold: the mode while "wheel:hold" (M4) is held
        public bool WheelHint = true;               // [wheel] hint: small on-screen note when the mode changes
        public string WheelCycleKey = "M3", WheelHoldKey = "M4";   // [wheel] cycle_key / hold_key: key name or "none"
        public double BeamWidth = 0.175;            // visor beam half-width as a fraction of the sweep
        public bool Iso = true;                     // ISO layout: scan 0x2B is the key next to Enter (IsoHash)
        public int IniSlot = 1;                     // [profiles] active: profile in use when the keyboard can't tell us
        public int Slot;                            // profile whose lighting + macro set are in use now (0 = no profile files)
        public string[] SpecialCodes = (string[])SPECIAL_DEFAULTS.Clone();   // per SPECIAL_NAMES: hid:<hex> | vk:<hex> | ""
        public Dictionary<string, string> SpecialHid = new Dictionary<string, string>();   // whole report hex -> name
        public List<SpecialBit> SpecialBits = new List<SpecialBit>();                       // one bit in a key-state report
        public Dictionary<int, string> SpecialVk = new Dictionary<int, string>();          // virtual key -> name

        public void BuildSpecial()
        {
            FxId = Math.Max(0, Array.IndexOf(APP_FX_NAMES, Effect));
            bool single = FxId == FX_BREATHING || FxId == FX_VISOR || FxId == FX_SPOT || FxId == FX_STARRY || FxId == FX_RAIN || FxId == FX_HEATMAP || FxId == FX_STATIC;
            Fg = ColorList != null && ColorList.Length > 0 ? ColorList : single ? new[] { Color1 } : new[] { Color1, Color2 };
            Bg = Background ?? (FxId == FX_RAIN ? BLACK : Color2);
            var fire = new List<byte[]> { BLACK }; for (int i = Fg.Length - 1; i >= 0; i--) fire.Add(Fg[i]); FireRamp = fire.ToArray();
            var heat = new List<byte[]> { Bg }; for (int i = Fg.Length - 1; i >= 0; i--) heat.Add(Fg[i]); HeatRamp = heat.ToArray();
            BaseId = Base == "effect" ? BASE_EFFECT : Base == "follow" ? BASE_FOLLOW : Base == "static" ? BASE_STATIC : BASE_NONE;
            RippleId = RippleMode == "off" ? RIPPLE_OFF : RippleMode == "color" ? RIPPLE_COLOR : RIPPLE_AUTO;
            // the profile's next-mode / hold keys (M3 / M4 unless changed) get their job while they have no macro of their own
            if (WheelCycleKey != "none" && !Keys.ContainsKey(WheelCycleKey)) Keys[WheelCycleKey] = "wheel:cycle";
            if (WheelHoldKey != "none" && WheelHoldKey != WheelCycleKey && !Keys.ContainsKey(WheelHoldKey)) Keys[WheelHoldKey] = "wheel:hold";
            // user decision 2026-11-13: an M key without a job does nothing; its media function only with "M1 = own"
            for (int i = 0; i < 4; i++) if (!Keys.ContainsKey(SPECIAL_NAMES[i])) Keys[SPECIAL_NAMES[i]] = "none";
            // v1.9.18 F4: the mic light's key turns the mute on / off while it has no macro of its own
            if (MicIdx >= 0 && MicToggle && !Keys.ContainsKey(MicKey)) Keys[MicKey] = "mic:toggle";
            for (int i = 0; i < SPECIAL_NAMES.Length; i++)
            {
                string c = (SpecialCodes[i] ?? "").Trim().ToLowerInvariant();
                if (c.StartsWith("hid:") && c.Length > 4)
                {
                    string hex = c.Substring(4).ToUpperInvariant();
                    var bit = SpecialBit.From(hex, SPECIAL_NAMES[i]);
                    if (bit != null) SpecialBits.Add(bit); else SpecialHid[hex] = SPECIAL_NAMES[i];
                }
                else if (c.StartsWith("vk:")) { int vk; if (int.TryParse(c.Substring(3), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out vk) && vk > 0) SpecialVk[vk] = SPECIAL_NAMES[i]; }
            }
        }
    }

    // ---- numpad extra keys: M1-M4 and the wheel ----------------------------------------------
    // They have no light. What they send is UNVERIFIED: the app's "Learn the numpad keys" window records it once
    // (LEARN ON/GET/OFF below) and stores it in [special]. Codes confirmed on a real keyboard go into SPECIAL_DEFAULTS
    // so other users need no setup. Matching reports are never logged.
    // Verified on the user's keyboard (wired, firmware as of 2026-11): report 03 on usage page 0xFFC0 is a bitmap of the
    // pressed keys, and each of these sets one bit (byte index, mask): M1 19/08, M2 19/10, M3 18/04, M4 8/08,
    // wheel up 7/04, wheel down 6/02. The wheel has no press. 2.4 GHz dongle: UNVERIFIED (same codes expected).
    static readonly string[] SPECIAL_NAMES = { "M1", "M2", "M3", "M4", "WheelUp", "WheelDown" };
    static readonly string[] SPECIAL_DEFAULTS = {
        "hid:0300000000000000000000000000000000000008", "hid:0300000000000000000000000000000000000010",
        "hid:03000000000000000000000000000000000004", "hid:030000000000000008", "hid:0300000000000004", "hid:03000000000002" };

    /// <summary>A numpad key that shows up as one bit in a key-state report: report id, byte index, bit mask.</summary>
    class SpecialBit
    {
        public byte Report, Mask; public int Index; public string Name;
        /// <summary>From a learned report ("03 00 .. 08"): only when exactly one bit is set after the report id.</summary>
        public static SpecialBit From(string hex, string name)
        {
            if (hex.Length < 4 || hex.Length % 2 != 0) return null;
            var b = new byte[hex.Length / 2];
            for (int i = 0; i < b.Length; i++) if (!byte.TryParse(hex.Substring(i * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out b[i])) return null;
            SpecialBit r = null;
            for (int i = 1; i < b.Length; i++)
            {
                if (b[i] == 0) continue;
                if (r != null || (b[i] & (b[i] - 1)) != 0) return null;          // more than one bit: match the whole report instead
                r = new SpecialBit { Report = b[0], Index = i, Mask = b[i], Name = name };
            }
            return r;
        }
    }
    static volatile Settings cfg = new Settings();
    static string iniPath;

    const string DEFAULT_INI =
        "; Claymore II bridge settings - saved changes apply within a second.\r\n" +
        "[keyboard]\r\n" +
        "; control = app (Claymore II Control draws the lighting, Fn + 1..6 switch its profiles) | onboard (the keyboard shows\r\n" +
        "; its stored profiles only and switches them itself; macros keep working)\r\n" +
        "control = app\r\n" +
        "; base = effect  -> standalone: built-in effect below (no OpenRGB needed)\r\n" +
        "; base = follow  -> sync: use the colours OpenRGB sends to the keyboard (E1.31 device)\r\n" +
        "; base = static  -> one colour (base_color)\r\n" +
        "base = effect\r\n" +
        "base_color = 0040FF\r\n" +
        "; per-key colours ([fixed]) brightness 0..100\r\n" +
        "fixed_brightness = 100\r\n" +
        "; while OpenRGB controls the keyboard but sends nothing: hold (stay as it is) | effect (show the built-in effect)\r\n" +
        "follow_idle = hold\r\n" +
        "; numpad side: auto (detected live) | left | right\r\n" +
        "numpad = auto\r\n" +
        "; layout = iso (key next to Enter, short left Shift) | ansi\r\n" +
        "layout = iso\r\n" +
        "\r\n" +
        "[wheel]\r\n" +
        "; numpad wheel: volume (the keyboard's own volume control) | scroll (mouse wheel) | hscroll (sideways scroll) |\r\n" +
        "; zoom (Ctrl + mouse wheel) | brightness (monitor under the mouse, DDC/CI) | macros (WheelUp / WheelDown in [keys]).\r\n" +
        "; cycle = the modes a \"wheel:cycle\" key steps through (M3 by default); hold = the mode while a \"wheel:hold\" key\r\n" +
        "; is held (M4 by default). Each profile can set its own mode / cycle / hold in Slots\\<n>.ini; these are the fallback.\r\n" +
        "; cycle_key / hold_key = the keys with those jobs (M3 / M4; any key name, or none). A key's own macro wins.\r\n" +
        "; hint = 1 shows a small note near the mouse when the mode changes.\r\n" +
        "mode = volume\r\n" +
        "cycle = volume,scroll,zoom\r\n" +
        "hold = hscroll\r\n" +
        "hint = 1\r\n" +
        "\r\n" +
        "[effect]\r\n" +
        "; name = static | breathing | cycle | rainbow | wave | visor | gradient | aurora | fire | heatmap | audio | eq | bass | starry | rain | breathe2 | spot (eq / bass listen to the speaker output, never the microphone)\r\n" +
        "name = wave\r\n" +
        "color1 = 009BFF\r\n" +
        "color2 = FF008C\r\n" +
        "; speed 0.1..5, brightness 0..100 (every lighting source: effect, static colour, OpenRGB), reverse = true flips the direction, fps 10..60\r\n" +
        "speed = 1.0\r\n" +
        "brightness = 100\r\n" +
        "reverse = false\r\n" +
        "fps = 30\r\n" +
        "; visor beam half-width as a fraction of the sweep (0.03..0.6)\r\n" +
        "beam_width = 0.175\r\n" +
        "\r\n" +
        "[ripple]\r\n" +
        "; mode = auto (complementary colour of the base under each key) | color (ripple_color) | off\r\n" +
        "mode = auto\r\n" +
        "color = FFFFFF\r\n" +
        "; speed in keys per second, width in keys, life in seconds, strength 0..1\r\n" +
        "speed = 16\r\n" +
        "width = 1.6\r\n" +
        "life = 0.9\r\n" +
        "strength = 1.0\r\n" +
        "brightness = 100\r\n" +
        "\r\n" +
        "[power]\r\n" +
        "; turn the keyboard black on sleep and on shutdown / sign-out\r\n" +
        "black_on_sleep = true\r\n" +
        "black_on_shutdown = true\r\n" +
        "; effects stand still while the PC is locked or the screen is off (ripples and the low-battery pulse still play)\r\n" +
        "pause_locked = true\r\n" +
        "; lights off after this long without input on the dongle: default (3) | 1 | 2 | 3 | 5 | 10 | never (minutes);\r\n" +
        "; the keyboard itself then sleeps 1 minute later\r\n" +
        "keyboard_sleep = default\r\n" +
        "; lights off after this long without input on the USB cable: minutes (1-240) | never\r\n" +
        "cable_sleep = never\r\n" +
        "; keyboard power saving: default | off | leds_off | dim\r\n" +
        "power_saving = default\r\n" +
        "; the keyboard's own low-battery lighting alert: default (leave as is) | never | 25 | 50 (percent)\r\n" +
        "low_alert = default\r\n" +
        "\r\n" +
        "[battery]\r\n" +
        "; gauge = off | low (Esc pulses red at/below 'low') | always (F1-F10 show the level)\r\n" +
        "gauge = low\r\n" +
        "low = 20\r\n" +
        "; keyboard's battery indicator: default (leave alone) | battery (shows the level) | lighting (follows the lighting)\r\n" +
        "indicator = default\r\n" +
        "; LED ids of the indicator lights, left to right: auto, or the ids found by the app's \"Find the indicator lights\" test\r\n" +
        "indicator_leds = auto\r\n" +
        "; record one battery reading a minute in battery-history.csv (kept 90 days) for the app's Battery tab\r\n" +
        "history = true\r\n" +
        "\r\n" +
        "[fixed]\r\n" +
        "; <key> = RRGGBB   keys that always keep this colour, whatever the lighting does (paint them in the app)\r\n" +
        "\r\n" +
        "[macros]\r\n" +
        "enabled = true\r\n" +
        "; set = Default (the [keys] below) or the name of a macro set in Macros\\<name>.ini (each profile in Slots\\<n>.ini has its own)\r\n" +
        "set = Default\r\n" +
        "\r\n" +
        "[profiles]\r\n" +
        "; profile 1-6 in use while the keyboard can't report its active profile. A profile = Slots\\<n>.ini (lighting +\r\n" +
        "; macro set) + slot<n> in Onboard.ini (lighting stored on the keyboard). Edit them in the app.\r\n" +
        "active = 1\r\n" +
        "\r\n" +
        "[special]\r\n" +
        "; codes of the numpad's M1-M4 keys and wheel (WheelUp, WheelDown). Built in; only needed if a keyboard sends\r\n" +
        "; something else (the app's \"Learn the numpad keys\" window fills it in): hid:<report hex> or vk:<virtual key hex>\r\n" +
        "\r\n" +
        "[keys]\r\n" +
        "; <key> = <action>   (software macros; edit with the app)\r\n" +
        ";   key:Ctrl+Shift+Esc   key:Enter (a single key is a true remap, holding works)\r\n" +
        ";   text:hello           run:notepad.exe          media:playpause|next|prev|stop|mute|volup|voldown\r\n" +
        ";   text: may hold {date} {time} {clipboard} {space} (filled in when it runs; {space} keeps a space at the start or end)\r\n" +
        ";   seq:r1|+Ctrl|+C|w50|-C|-Ctrl   recorded steps (+ down, - up, w wait ms); r<n> plays n times, r0 until pressed again\r\n" +
        ";   disabled             none (M1-M4: do nothing; an M key without an entry does nothing too)\r\n" +
        ";   own (M1-M4 only: the keyboard's own previous / next / play-pause / mute)\r\n" +
        "; example:  CapsLock = key:Ctrl\r\n";

    static byte[] Hex(string s, byte[] fallback)
    {
        s = s.Trim().TrimStart('#');
        int v;
        if (s.Length == 6 && int.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v))
            return new byte[] { (byte)(v >> 16), (byte)(v >> 8), (byte)v };
        return fallback;
    }

    // ---- app rules: lighting profile + macro set per foreground program -------------------------
    // Apps.ini (written by the app): one section per program, e.g. [game.exe] with profile = <lighting profile>
    // and macros = <macro set>; either may be empty (= keep the normal one). While that program is in front, the
    // profile's lighting keys and the macro set are laid over the normal settings; nothing is written back.
    // v1.4: a rule names a profile (slot = 1..6: its lighting + macro set). Rules from v1.3 (profile = look name,
    // macros = set name) still work.
    // v1.9: own = true -> the rule has its own "game profile" in Games\<exe>.ini (same format as Slots\<n>.ini: look,
    // macro set, wheel). It is app-only: the keyboard's profile stays as it is.
    class AppRule { public string Profile = "", Macros = ""; public int Slot; public bool Own; }
    static volatile Dictionary<string, AppRule> rules = new Dictionary<string, AppRule>();
    static string rulesStamp = "";
    static volatile string pendingExe = "", activeExe = "";      // matched program names only (lower case), "" = no rule
    static DateTime pendingAt = DateTime.MinValue;
    // v1.9.5 selftest: "FRONT <exe>" pretends that program is in front (no window is touched), "FRONT -" ends it; 2 min at most
    // v1.9.6 (user: picking a preset should show it): "PREVIEW <look>" shows that look instead of the profile's,
    // "PREVIEW -" ends it. The app repeats it every 2 s; it ends by itself 15 s after the last one (app closed / crashed).
    static volatile string previewLook = null;
    static DateTime previewUntil = DateTime.MinValue;
    static string PreviewLook() { string p = previewLook; return p != null && DateTime.UtcNow < previewUntil ? p : null; }
    static volatile string testFront = null;
    static DateTime testFrontUntil = DateTime.MinValue;
    static string FrontExe(IntPtr hwnd)
    {
        string t = testFront;
        if (t != null && DateTime.UtcNow < testFrontUntil) return t;
        return ExeOf(hwnd);
    }
    static string appliedSig = "", lastSetPath = null, loggedRule = "";
    static int lastIniSlot = 1;

    // v1.9.16 (user): the app's profile pop-up. A named event wakes the app when the profile in use (or the app rule)
    // changed; the app then asks STATUS once. Only while the keyboard is connected and not in its first 8 s, so the
    // switch from [profiles] active to the keyboard's own profile at start-up or after wake shows nothing.
    static int signalledSlot = -1; static string signalledRule = "";
    static DateTime kbOpenedAt = DateTime.MinValue;
    // v2.0.0 (owner): a rule that only names a profile (no game profile of its own) shows nothing when that profile is
    // already in use - the pop-up is about what changed, and nothing did. Game profiles and old look rules still count.
    static void ProfileSignal(int slot, string rule)
    {
        bool changed = signalledSlot >= 0 && (slot != signalledSlot || rule != signalledRule);
        bool tell = changed && ctrl != null && (DateTime.UtcNow - kbOpenedAt).TotalSeconds > 8;
        signalledSlot = slot; signalledRule = rule;
        if (!tell) return;
        PushAll("EVENT PROFILE", false);               // v1.10 (D1): over the control pipe (was a named event)
    }
    static volatile int loadedKbSlot = -1;                      // keyboard profile the settings were last built for
    static bool rulesLoaded;
    static int frontMiss;

    // v1.9: write time AND size. A file read while it was still being written (empty or half) can keep the same write
    // time afterwards, so the finished file was never read again (seen with Apps.ini); the size tells them apart.
    static string Stamp(string path)
    {
        try { var f = new FileInfo(path); return f.Exists ? f.LastWriteTimeUtc.Ticks + ":" + f.Length : "-"; } catch { return "-"; }
    }

    static void LoadRules(string path)
    {
        string st = Stamp(path);
        if (rulesLoaded && st == rulesStamp) return;
        rulesLoaded = true; rulesStamp = st;
        var d = new Dictionary<string, AppRule>(StringComparer.OrdinalIgnoreCase);
        if (File.Exists(path))
        {
            AppRule cur = null;
            foreach (string raw in File.ReadAllLines(path))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == ';') continue;
                if (line[0] == '[') { string exe = SafeName(line.Trim('[', ']').Trim().ToLowerInvariant(), "Apps.ini program"); cur = null; if (exe.Length > 0) d[exe] = cur = new AppRule(); continue; }
                int eq = line.IndexOf('='); if (eq < 0 || cur == null) continue;
                string k = line.Substring(0, eq).Trim().ToLowerInvariant(), v = line.Substring(eq + 1).Trim();
                if (k == "profile") cur.Profile = SafeName(v, "Apps.ini profile"); else if (k == "macros") cur.Macros = SafeName(v, "Apps.ini macros");
                else if (k == "slot") { int sl = ParseInt(v, 0); cur.Slot = sl >= 1 && sl <= 6 ? sl : 0; }
                else if (k == "own") cur.Own = v.Equals("true", StringComparison.OrdinalIgnoreCase) || v == "1";
            }
        }
        rules = d;
        // a rule may have been added for the program that is in front right now
        string front = d.Count > 0 ? FrontExe(GetForegroundWindow()) : "";
        pendingExe = d.ContainsKey(front) ? front : ""; pendingAt = DateTime.MinValue;
        Log("App rules: " + d.Count);
    }

    /// <summary>v1.9.15 (review S1): a name read from a settings file becomes part of a file path. Only a plain file name
    /// is allowed: no invalid characters, no "..", not rooted (no UNC / drive), at most 100 characters. Anything else
    /// counts as empty (one log line), so a restored backup can't point the bridge at \host\share or ..\..</summary>
    static string SafeName(string v, string what)
    {
        if (v == null) return "";
        if (v.Length == 0) return v;
        if (v.Length <= 100 && v.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 && v.IndexOf("..", StringComparison.Ordinal) < 0 && v.Trim() == v) return v;
        Log("Ignored an unsafe name in the settings (" + what + ")");
        return "";
    }

    /// <summary>v1.9.15 (review S14): the whole E1.31 packet id "ASC-E1.17" + 3 zero bytes at offset 4 (was 3 bytes).</summary>
    static readonly byte[] ACN_ID = { 0x41, 0x53, 0x43, 0x2D, 0x45, 0x31, 0x2E, 0x31, 0x37, 0, 0, 0 };
    static bool IsAcnId(byte[] b)
    {
        for (int i = 0; i < ACN_ID.Length; i++) if (b[4 + i] != ACN_ID[i]) return false;
        return true;
    }

    /// <summary>v1.9.15 (review S5): a number that is finite ("NaN" / "Infinity" parse but break AddSeconds and clamps).</summary>
    static bool Fin(string v, out double d)
    {
        return double.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out d) && !double.IsNaN(d) && !double.IsInfinity(d);
    }

    static bool IsDefaultSet(string name) { return name.Length == 0 || name.Equals("Default", StringComparison.OrdinalIgnoreCase); }

    // The settings folder is watched (the .ini files, Slots, Macros, Profiles), so a change is picked up at once and the
    // loop doesn't have to look at the files every second. A slow check stays as a safety net (network folders and
    // some tools don't raise events), and every second again if the watcher can't be started.
    static FileSystemWatcher settingsWatcher;
    static volatile bool settingsTouched = true, watching, settingsFailed;
    static void WatchSettings()
    {
        try
        {
            var w = new FileSystemWatcher(Path.GetDirectoryName(iniPath));
            w.IncludeSubdirectories = true;
            w.NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite | NotifyFilters.Size;
            FileSystemEventHandler changed = (a, e) =>
            {
                string n = e.Name ?? "";
                if (n.EndsWith(".log", StringComparison.OrdinalIgnoreCase) || n.EndsWith(".old", StringComparison.OrdinalIgnoreCase)) return;   // our own log
                settingsTouched = true; Wake();
            };
            w.Changed += changed; w.Created += changed; w.Deleted += changed;
            w.Renamed += (a, e) => { settingsTouched = true; Wake(); };
            w.Error += (a, e) => { watching = false; settingsTouched = true; Log("Settings watcher stopped; checking the files every second instead"); };
            w.EnableRaisingEvents = true;
            settingsWatcher = w; watching = true;
        }
        catch (Exception e) { watching = false; Log("Settings watcher not available (" + e.Message + "); checking the files every second instead"); }
    }

    static string lastLookPath, loggedMissingLook;

    static void LoadSettings()
    {
        try
        {
            if (!File.Exists(iniPath)) File.WriteAllText(iniPath, DEFAULT_INI);
            string dir = Path.GetDirectoryName(iniPath);
            LoadRules(Path.Combine(dir, "Apps.ini"));
            // Closing a program doesn't always raise a foreground event (nothing may come to the front), so while a
            // rule is active - and only then - check once a second that its program is still in front.
            if (activeExe.Length > 0 && pendingExe == activeExe)
            {
                string front = FrontExe(GetForegroundWindow());
                if (front == activeExe) frontMiss = 0;
                // "" = Windows reports no front window; that also happens for a moment while windows change, so wait for a second look
                else if (front.Length > 0 || ++frontMiss >= 2) { frontMiss = 0; pendingExe = rules.ContainsKey(front) ? front : ""; pendingAt = DateTime.UtcNow; }
            }
            if (pendingExe != activeExe && (DateTime.UtcNow - pendingAt).TotalMilliseconds > 300) activeExe = pendingExe;   // Alt-Tab debounce
            string exe = activeExe;
            AppRule rule = null;
            if (exe.Length > 0) rules.TryGetValue(exe, out rule);
            // profiles: the keyboard's active profile decides (also when it was switched with the keyboard's own key);
            // [profiles] active is used while the keyboard can't tell. A rule for the program in front wins.
            int kb = activeProfile;
            loadedKbSlot = kb;
            string legacyProf = rule != null && rule.Slot == 0 && !rule.Own && rule.Profile.Length > 0 ? NamedFile("Profiles", rule.Profile) : null;
            string gamePath = rule != null && rule.Own ? Path.Combine(dir, "Games", exe + ".ini") : null;
            if (gamePath != null && !File.Exists(gamePath)) gamePath = null;
            for (int pass = 0; ; pass++)
            {
                int slot = rule != null && rule.Slot > 0 ? rule.Slot : ctrl != null && kb >= 1 && kb <= 6 ? kb : lastIniSlot;
                string slotPath = gamePath ?? Path.Combine(dir, "Slots", slot + ".ini");
                if (!File.Exists(slotPath)) slotPath = null;                 // no profile files yet (before v1.4): main settings only
                string sig = Stamp(iniPath) + "|" + (rule != null ? exe : "") + "|" + slot + "|" + slotPath + (slotPath != null ? Stamp(slotPath) : "") +
                             "|" + legacyProf + (legacyProf != null ? Stamp(legacyProf) : "") +
                             "|" + lastSetPath + (lastSetPath != null ? Stamp(lastSetPath) : "") +
                             "|" + lastLookPath + (lastLookPath != null ? Stamp(lastLookPath) : "") + "|pv=" + (PreviewLook() ?? "");
                if (pass == 0 && sig == appliedSig) return;
                var s = new Settings();
                ParseIni(iniPath, s, 0);
                if (s.IniSlot != lastIniSlot) { lastIniSlot = s.IniSlot; if (pass < 3) continue; }
                if (slotPath != null) ParseIni(slotPath, s, 3);
                string pvLook = PreviewLook();
                if (pvLook != null && File.Exists(NamedFile("Profiles", pvLook))) s.Look = pvLook;   // v1.9.6 preview
                // v1.6: the profile names its look; the look file holds all lighting (and its own fixed keys)
                // A named look that is missing (e.g. for a moment while a backup is restored) stays in the signature: its
                // stamp changes when the file comes back, so the bridge reloads then (v1.7 fix: it used to drop the path
                // and ignore the look until another file changed). Meanwhile the profile's own old lighting is used.
                string lookPath = s.Look.Length > 0 ? NamedFile("Profiles", s.Look) : null;
                if (lookPath != lastLookPath) { lastLookPath = lookPath; if (pass < 3) continue; }   // look changed: redo with it in the signature
                if (lookPath != null && File.Exists(lookPath)) { s.Fixed.Clear(); ParseIni(lookPath, s, 4); }   // v1.9.6 (user): battery lights are per profile, never from the look
                else if (lookPath != null && lookPath != loggedMissingLook) { loggedMissingLook = lookPath; Log("Look \"" + s.Look + "\" not found; using the profile's own lighting until it is back"); }
                if (lookPath != null && File.Exists(lookPath)) loggedMissingLook = null;
                if (legacyProf != null) ParseIni(legacyProf, s, 1);
                if (rule != null && rule.Slot == 0 && !rule.Own && rule.Macros.Length > 0) s.MacroSet = rule.Macros;
                string setPath = IsDefaultSet(s.MacroSet) ? null : NamedFile("Macros", s.MacroSet);
                if (setPath != lastSetPath) { lastSetPath = setPath; if (pass < 3) continue; }   // the set changed: redo with its file in the signature
                if (setPath != null) { s.Keys.Clear(); s.Hold.Clear(); s.HwSlots.Clear(); ParseIni(setPath, s, 2); }
                s.RuleExe = rule != null ? exe : "";
                s.Slot = slotPath != null || gamePath != null ? slot : 0;
                if (panicOverride >= 0) { if (s.MacrosEnabled != panicFileWas) panicOverride = -1; else s.MacrosEnabled = panicOverride == 1; }   // v2.0.3 (review H8)
                if (safeStart) { s.MacrosEnabled = false; s.BlockAltTab = false; s.BlockAltF4 = false; }   // v1.9.15 --safe
                s.BuildSpecial();
                appliedSig = sig;
                cfg = s;
                ReleaseRemaps("settings changed");               // v1.20 (COD-1): a held remap of the old settings lets go
                StopOrphanSequences(s);
                ProfileSignal(s.Slot, rule != null && rule.Slot > 0 && !rule.Own ? "" : s.RuleExe);   // v2.0.0: plain profile rule = only the slot counts
                dirty = true; resendFrame = true;
                lastBridgeActivity = DateTime.UtcNow;            // a settings change counts as activity (idle pause)
                Log("Settings loaded: profile=" + s.Slot + " base=" + s.Base + " effect=" + s.Effect + " macros=" + s.MacroSet);
                if (s.RuleExe != loggedRule)
                {
                    loggedRule = s.RuleExe;
                    Log(rule == null ? "App rule ended (normal settings)" : "App rule on" + (rule.Own ? " (own game profile" + (gamePath == null ? ", file missing" : "") + ")" : rule.Slot > 0 ? " (profile " + rule.Slot + ")" : " (preset / key set)"));   // v2.0.6: never the program's name (PRIVACY.md)
                }
                return;
            }
        }
        catch (Exception e) { settingsFailed = true; Log("Settings error: " + e.Message); }   // e.g. still being written: tried again a second later
    }

    /// <summary>Reads an .ini into s. mode 0 = everything (the main settings), 1 = lighting keys only (a profile
    /// laid over the settings by an app rule), 2 = the [keys] section only (a macro set).</summary>
    static void ParseIni(string path, Settings s, int mode)
    {
        if (File.Exists(path))
        {
            string section = "";
            foreach (string raw in File.ReadAllLines(path))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == ';') continue;
                if (line[0] == '[') { section = line.Trim('[', ']').Trim().ToLowerInvariant(); continue; }
                int eq = line.IndexOf('='); if (eq < 0) continue;
                string k = line.Substring(0, eq).Trim().ToLowerInvariant(), v = line.Substring(eq + 1).Trim();
                if (mode == 2 && section != "keys" && section != "hold" && section != "hw") continue;
                if (section == "profile") { if (k == "look" && mode == 3) s.Look = SafeName(v, "look"); continue; }
                bool lighting = (section == "effect" && k != "fps") || section == "ripple" || (section == "keyboard" && (k == "base" || k == "base_color" || k == "fixed_brightness"));
                if (mode >= 4)
                {
                    // a look: lighting, its fixed keys and lock-key lights; battery lights only when it has its own (mode 5)
                    bool batteryLights = mode == 5 && section == "battery" && (k == "gauge" || k == "low" || k == "indicator" || k == "bar_colors" || k == "bar_steps");
                    if (!lighting && section != "fixed" && section != "locks" && !batteryLights) continue;
                }
                if (section == "input")                                   // v2.0.1, main settings only
                {
                    if (k == "claymore_only" && mode == 0) s.ClaymoreOnly = !(v == "0" || v.Equals("false", StringComparison.OrdinalIgnoreCase));
                    if (k == "stuck_guard" && mode == 0) s.StuckGuard = !(v == "0" || v.Equals("false", StringComparison.OrdinalIgnoreCase));
                    continue;
                }
                if (section == "locks")
                {
                    if (k == "on") s.LocksOn = v.Equals("true", StringComparison.OrdinalIgnoreCase) || v == "1";
                    else if (k == "color") { byte[] lc = Hex(v, null); if (lc != null) s.LockColor = lc; }
                    continue;
                }
                if (section == "battery" && k == "bar_steps")
                {
                    string[] parts = v.Split(','); int[] st = new int[3]; bool ok = parts.Length == 3;
                    for (int bi = 0; ok && bi < 3; bi++) ok = int.TryParse(parts[bi].Trim(), out st[bi]) && st[bi] >= 1 && st[bi] <= 99 && (bi == 0 || st[bi] < st[bi - 1]);
                    if (ok) s.BarSteps = st;
                    continue;
                }
                if (section == "battery" && k == "bar_colors")
                {
                    string[] parts = v.Split(',');
                    for (int bi = 0; bi < 4 && bi < parts.Length; bi++) { byte[] bc = Hex(parts[bi].Trim(), null); if (bc != null) s.BarColors[bi] = bc; }
                    continue;
                }
                if (mode == 1 && !lighting) continue;
                if (mode == 3 && !lighting && !(section == "macros" && k == "set") && section != "wheel" && section != "gaming" && !(section == "battery" && (k == "indicator" || k == "gauge" || k == "low" || k == "bar_colors" || k == "bar_steps"))) continue;   // v1.9.6: all battery lights per profile   // v1.9.3: indicator per profile
                if (section == "logo")
                {
                    if (mode != 0) continue;
                    double ld; bool lnum = Fin(v, out ld);
                    if (k == "own") s.LogoOwn = v.Equals("true", StringComparison.OrdinalIgnoreCase) || v == "1";
                    else if (k == "style" && Array.IndexOf(LOGO_STYLES, v.ToLowerInvariant()) >= 0) s.LogoStyle = v.ToLowerInvariant();
                    else if (k == "color") s.LogoColor = Hex(v, s.LogoColor);
                    else if (k == "color2") s.LogoColor2 = Hex(v, s.LogoColor2);
                    else if (k == "speed" && lnum) s.LogoSpeed = Math.Max(0.1, Math.Min(5, ld));
                    else if (k == "brightness" && lnum) s.LogoBright = Math.Max(0, Math.Min(100, ld)) / 100.0;
                    continue;
                }
                if (section == "evening" || section == "dongle" || section == "levelbar" || section == "mic" || section == "langlight" || section == "loadbar") { if (mode == 0) ParseNewLights(s, section, k, v); continue; }   // v1.9.18, v1.12, v1.22
                if (section == "wheel")
                {
                    v = v.ToLowerInvariant();
                    if (k == "mode" && IsWheelMode(v)) s.WheelMode = v;
                    else if (k == "hold" && IsWheelMode(v)) s.WheelHold = v;
                    else if (k == "hint") s.WheelHint = v != "0" && v != "false" && v != "off";
                    else if (k == "cycle_key" || k == "hold_key")
                    {
                        string key = v == "none" || v.Length == 0 ? "none" : KeyNameOf(v);
                        if (key == null) continue;
                        if (k == "cycle_key") s.WheelCycleKey = key; else s.WheelHoldKey = key;
                    }
                    else if (k == "cycle")
                    {
                        var list = new List<string>();
                        foreach (string m in v.Split(',')) { string t = m.Trim(); if (IsWheelMode(t) && !list.Contains(t)) list.Add(t); }
                        if (list.Count > 0) s.WheelCycle = list.ToArray();
                    }
                    continue;
                }
                if (section == "gaming")
                {
                    // v1.9.11 Armoury's "Gaming mode preference": Alt + Tab / Alt + F4 are swallowed by our hook (Armoury
                    // does it in software too - toggling it sent only 50 55)
                    bool gon = v.Equals("true", StringComparison.OrdinalIgnoreCase) || v == "1";
                    if (k == "block_alt_tab") s.BlockAltTab = gon; else if (k == "block_alt_f4") s.BlockAltF4 = gon;
                    continue;
                }
                if (section == "profiles")
                {
                    if (k == "active") { int a = ParseInt(v, 1); s.IniSlot = a >= 1 && a <= 6 ? a : 1; }
                    continue;
                }
                if (section == "special")
                {
                    int si = Array.FindIndex(SPECIAL_NAMES, n => n.Equals(k, StringComparison.OrdinalIgnoreCase));
                    if (si >= 0 && v.Length > 0) s.SpecialCodes[si] = v;
                    continue;
                }
                if (section == "fixed")
                {
                    int fi = Array.FindIndex(KEY_NAMES, n => n.Equals(k, StringComparison.OrdinalIgnoreCase));
                    // Bar1..Bar4 = the battery-indicator bars (rendered right after the key table)
                    if (fi < 0 && k.StartsWith("bar") && k.Length == 4 && k[3] >= '1' && k[3] < '1' + BARS) fi = KEY_NAMES.Length + (k[3] - '1');
                    byte[] fc = Hex(v, null);
                    if (fi >= 0 && fc != null) s.Fixed[fi] = fc;
                    continue;
                }
                if (section == "performance" && k == "still_resend") { double sr; if (Fin(v, out sr)) s.StillResend = Math.Max(1, Math.Min(10, sr)); continue; }
                if (section == "performance" && k == "device_watch") { s.DeviceWatch = v.Equals("true", StringComparison.OrdinalIgnoreCase) || v == "1"; continue; }
                if (section == "debug" && k == "read_only") { s.ReadOnly = v.Equals("true", StringComparison.OrdinalIgnoreCase) || v == "1"; continue; }
                if (section == "debug" && k == "desk_tests") { s.DeskTests = v.Equals("true", StringComparison.OrdinalIgnoreCase) || v == "1"; continue; }
                if (section == "macros" && k == "set") { s.MacroSet = SafeName(v, "macro set"); continue; }
                if (section == "keys") { if (v.Length > 0) s.Keys[line.Substring(0, eq).Trim()] = v; continue; }
                if (section == "hw") { int hs = 0, hn; foreach (string p in v.Split(',')) if (int.TryParse(p.Trim(), out hn) && hn >= 1 && hn <= 6) hs |= 1 << (hn - 1); if (hs != 0) s.HwSlots[line.Substring(0, eq).Trim()] = hs; continue; }   // v2.0.6
                if (section == "hold") { if (v.Length > 0) s.Hold[line.Substring(0, eq).Trim()] = v; continue; }   // v1.12 F5
                if (section == "macros" && k == "hold_ms") { int hm; if (int.TryParse(v, out hm)) s.HoldMs = Math.Max(100, Math.Min(1000, hm)); continue; }
                if (section == "battery" && k == "low") { int lo; if (int.TryParse(v, out lo)) s.GaugeLow = Math.Max(1, Math.Min(99, lo)); continue; }
                if (section == "macros" && k == "enabled") { s.MacrosEnabled = !v.Equals("false", StringComparison.OrdinalIgnoreCase) && v != "0"; continue; }
                if (section == "effect")
                {
                    double ev; bool en = Fin(v, out ev);
                    switch (k)
                    {
                        case "name": s.Effect = v.ToLowerInvariant(); break;
                        case "color1": s.Color1 = Hex(v, s.Color1); break;
                        case "color2": s.Color2 = Hex(v, s.Color2); break;
                        case "colors":       // v1.9.6
                            {
                                var list = new List<byte[]>();
                                foreach (var part in v.Split(',')) { var c = Hex(part, null); if (c != null && list.Count < 6) list.Add(c); }
                                s.ColorList = list.Count > 0 ? list.ToArray() : null; break;
                            }
                        case "background": s.Background = Hex(v, null); break;
                        case "all_colours": s.AllColours = !(v.Equals("false", StringComparison.OrdinalIgnoreCase) || v == "0"); break;
                        case "speed": if (en) s.EffectSpeed = Math.Max(0.1, Math.Min(5, ev)); break;
                        case "brightness": if (en) s.Brightness = Math.Max(0, Math.Min(100, ev)) / 100.0; break;
                        case "reverse": s.Reverse = v.Equals("true", StringComparison.OrdinalIgnoreCase) || v == "1"; break;
                        case "fps": if (en) s.Fps = (int)Math.Max(10, Math.Min(60, ev)); break;
                        case "beam_width": if (en) s.BeamWidth = Math.Max(0.03, Math.Min(0.6, ev)); break;
                    }
                    continue;
                }
                double d; bool isNum = Fin(v, out d);
                bool on = v.Equals("true", StringComparison.OrdinalIgnoreCase) || v == "1" || v.Equals("yes", StringComparison.OrdinalIgnoreCase);
                switch (k)
                {
                    case "base": s.Base = v.ToLowerInvariant(); break;
                    case "layout": s.Iso = !v.Equals("ansi", StringComparison.OrdinalIgnoreCase); break;
                    case "numpad":
                        if (!cmdLineSide)
                        {
                            string nv = v.ToLowerInvariant();
                            if (nv == "left" || nv == "right") { if (forcedSide != nv) { forcedSide = nv; side = nv; sideChanged = true; } }
                            else if (forcedSide != null) { forcedSide = null; QuerySide(); }   // back to auto-detect
                        }
                        break;
                    case "base_color": s.BaseColor = Hex(v, s.BaseColor); break;
                    case "mode": s.RippleMode = v.ToLowerInvariant(); break;
                    case "color": s.RippleColor = Hex(v, s.RippleColor); break;
                    case "speed": if (isNum && d > 0) s.Speed = d; break;
                    case "width": if (isNum && d > 0) s.Width = d; break;
                    case "life": if (isNum && d > 0) s.Life = d; break;
                    case "strength": if (isNum) s.Strength = Math.Max(0, Math.Min(1, d)); break;
                    case "brightness": if (isNum && section == "ripple") s.RippleBright = Math.Max(0, Math.Min(100, d)) / 100.0; break;   // v1.9.5
                    case "fixed_brightness": if (isNum) s.FixedBright = Math.Max(0, Math.Min(100, d)) / 100.0; break;                  // v1.9.5
                    case "black_on_sleep": s.BlackOnSleep = on; break;
                    case "black_on_shutdown": s.BlackOnShutdown = on; break;
                    case "pause_locked": s.PauseLocked = on; break;
                    case "gauge": s.Gauge = v.ToLowerInvariant(); break;
                    case "history": if (section == "battery") s.BatteryHistory = on; break;
                    case "keyboard_sleep": s.KbSleep = v.ToLowerInvariant(); break;
                    case "cable_sleep": s.CableSleep = v.ToLowerInvariant(); break;
                    case "power_saving": s.PowerSaving = v.ToLowerInvariant(); break;
                    case "low_alert": s.LowAlert = v.ToLowerInvariant(); break;
                    case "indicator": s.Indicator = v.ToLowerInvariant(); break;
                    case "indicator_leds": s.IndicatorLeds = ParseIds(v); break;
                    case "follow_idle": s.FollowIdle = v.ToLowerInvariant(); break;
                    case "control": s.Control = v.Equals("onboard", StringComparison.OrdinalIgnoreCase) ? "onboard" : "app"; break;
                }
            }
        }
    }

    // ---- foreground program (for app rules) --------------------------------------------------
    // Windows calls ForegroundChanged when another window comes to the front (an event, no polling). Only the names
    // of programs that have a rule are kept; nothing else is stored or logged.
    delegate void WinEventProc(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);
    [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint evMin, uint evMax, IntPtr mod, WinEventProc fn, uint pid, uint tid, uint flags);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr h, int flags, System.Text.StringBuilder name, ref int size);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    static WinEventProc winEventDelegate;

    /// <summary>File name (lower case) of the program that owns a window, or "".</summary>
    static string ExeOf(IntPtr hwnd)
    {
        try
        {
            uint pid;
            if (hwnd == IntPtr.Zero || GetWindowThreadProcessId(hwnd, out pid) == 0 || pid == 0) return "";
            IntPtr h = OpenProcess(0x1000, false, pid);                 // PROCESS_QUERY_LIMITED_INFORMATION: no admin needed
            if (h == IntPtr.Zero) return "";
            try
            {
                var sb = new System.Text.StringBuilder(520); int size = sb.Capacity;
                return QueryFullProcessImageName(h, 0, sb, ref size) ? Path.GetFileName(sb.ToString(0, size)).ToLowerInvariant() : "";
            }
            finally { CloseHandle(h); }
        }
        catch { return ""; }
    }

    static void ForegroundChanged(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
    {
        var r = rules;
        if (r.Count == 0) { pendingExe = ""; return; }
        string exe = FrontExe(hwnd);
        pendingExe = r.ContainsKey(exe) ? exe : "";
        pendingAt = DateTime.UtcNow;
        if (pendingExe != activeExe) Wake();
    }
}
