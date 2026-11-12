// Claymore Control bridge — keyboard driver for the ASUS ROG Claymore II (keyboard only).
//
// Runs in the signed-in user's session, no admin rights. Drives the Claymore II (0B05:1934 wired,
// 0B05:196B 2.4 GHz dongle) over HID: built-in effects, key-press "droplet" ripples on top of any
// lighting, battery gauge, software macros/remap, and black on sleep/shutdown. It never touches other
// RGB devices.
// Optional sync with OpenRGB: OpenRGB 1.1 has no Claymore II driver, so add an E1.31 device in OpenRGB
// (127.0.0.1, 147 LEDs = 21 x 7 grid, universe 1) and choose base = follow.
//
//   ClaymoreBridge.exe            run (settings: %LOCALAPPDATA%\ClaymoreControl\ClaymoreBridge.ini, re-read on change)
//   ClaymoreBridge.exe --test     colour test on the keyboard (writes to the log)
//   Options: --numpad left|right (force side), --universe N
// Local ports (127.0.0.1 only): 5568 E1.31 in, 5570 control for the Claymore Control app.
//
// Keyboard protocol (learned from SignalRGB's public Claymore II plugin, re-implemented):
//   HID interface 1, usage page 0xFF00, 65-byte output reports:
//   [00, C0, 81, 0x90 - 0x0F*n, 00] + 15 x (key_index, R, G, B), 8 packets per frame.
// Detachable numpad: side from the 0x12 status reply (byte 17) and live events [03 81 04 00 side] on
// usage page 0xFFC0. 0x00 = left, 0x01/0xFF = right.
// Onboard profiles, battery indicator and power settings: see docs/protocol.md (from OpenRGB and ASUS's own
// GearLink code for the same command family, verified on the keyboard).
//
// Build:  csc /platform:x64 /target:winexe /r:System.Windows.Forms.dll /out:ClaymoreBridge.exe ClaymoreBridge.cs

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

static class ClaymoreBridge
{
    const int GRID_W = 21, GRID_H = 7, GRID_LEDS = GRID_W * GRID_H;
    const int E131_PORT = 5568, CONTROL_PORT = 5570;
    const string VERSION = "1.3";
    static volatile byte[] lastFrame;
    static readonly ushort[] PIDS = { 0x1934, 0x196B };

    // ---- key tables (same order everywhere) -------------------------------------------------
    // Logo L, Logo R, Esc, F1-F12, PrtSc, ScrLk, Pause, ` 1-0 - = Bksp, Ins Home PgUp, NumLk / * -,
    // Tab Q-P [ ] \, Del End PgDn, Num7 8 9 +, Caps A-L ; ' ISO# Enter, Num4 5 6,
    // LShift ISO< Z-M , . / RShift, Up, Num1 2 3 NumEnter, LCtrl LWin LAlt Space RAlt Fn Menu RCtrl,
    // Left Down Right, Num0 Num.
    // Battery indicator = the logo and the light bars at the top-left of the main keyboard (not on the numpad).
    // With the indicator set to "follows the lighting" the bars take per-key colours like any key, but their LED ids
    // are in no public table (SignalRGB only lists the two logo LEDs, 6 and 14). The bridge renders BARS extra
    // "virtual keys" after the key table (grid row 0, right of the logo) and sends their colours to:
    //   - the ids stored by the app's "Find the indicator lights" test ([battery] indicator_leds = a,b,c,d), or
    //   - until then, the most likely ids: rows 6 and 7 of the LED matrix (id = column * 8 + row) next to the logo.
    // UNVERIFIED on the keyboard until that test has been run once - see docs/protocol.md.
    const int BARS = 4, FRAME_SLOTS = 120;
    static readonly int[] IND_GUESS = { 22, 30, 38, 46, 54, 62, 7, 15, 23, 31, 39, 47 };
    static int[] posLeftAll, posRightAll;
    /// <summary>Grid positions of all rendered lights: the key table followed by the indicator bars.</summary>
    static int[] Positions()
    {
        if (posRightAll == null)
        {
            var l = new List<int>(POS_LEFT); var r = new List<int>(POS_RIGHT);
            for (int j = 0; j < BARS; j++) { l.Add(POS_LEFT[0] + 2 + j); l.Add(0); r.Add(POS_RIGHT[0] + 2 + j); r.Add(0); }
            posLeftAll = l.ToArray(); posRightAll = r.ToArray();
        }
        return side == "left" ? posLeftAll : posRightAll;
    }
    static readonly int[] KEYS_RIGHT = {
        6, 14,
        0, 24, 32, 40, 48, 64, 72, 80, 88, 96, 104, 112, 120, 128, 136, 144,
        1, 17, 25, 33, 41, 49, 57, 65, 73, 81, 89, 97, 105, 121, 129, 137, 145, 153, 161, 169, 177,
        2, 18, 26, 34, 42, 50, 58, 66, 74, 82, 90, 98, 106, 122, 130, 138, 146, 154, 162, 170, 178,
        3, 19, 27, 35, 43, 51, 59, 67, 75, 83, 91, 99, 107, 123, 155, 163, 171,
        4, 12, 20, 28, 36, 44, 52, 60, 68, 76, 84, 92, 124, 140, 156, 164, 172, 180,
        5, 13, 21, 53, 77, 93, 101, 125, 133, 141, 149, 157, 173 };
    static readonly int[] KEYS_LEFT = {
        6, 14,
        32, 56, 64, 72, 80, 96, 104, 112, 120, 128, 136, 144, 152, 160, 168, 176,
        33, 49, 57, 65, 73, 81, 89, 97, 105, 113, 121, 129, 137, 153, 161, 169, 177, 1, 9, 17, 25,
        34, 50, 58, 66, 74, 82, 90, 98, 106, 114, 122, 130, 138, 154, 162, 170, 178, 2, 10, 18, 26,
        35, 51, 59, 67, 75, 83, 91, 99, 107, 115, 123, 131, 139, 155, 3, 11, 19,
        36, 44, 52, 60, 68, 76, 84, 92, 100, 108, 116, 124, 156, 172, 4, 12, 20, 28,
        37, 45, 53, 85, 109, 125, 133, 157, 165, 173, 181, 5, 21 };
    static readonly int[] POS_RIGHT = {
        0,0, 1,0,
        0,1, 1,1, 2,1, 3,1, 4,1, 6,1, 7,1, 8,1, 9,1, 10,1, 11,1, 12,1, 13,1, 14,1, 15,1, 16,1,
        0,2, 1,2, 2,2, 3,2, 4,2, 5,2, 6,2, 7,2, 8,2, 9,2, 10,2, 11,2, 12,2, 13,2, 14,2, 15,2, 16,2, 17,2, 18,2, 19,2, 20,2,
        0,3, 1,3, 2,3, 3,3, 4,3, 5,3, 6,3, 7,3, 8,3, 9,3, 10,3, 11,3, 12,3, 13,3, 14,3, 15,3, 16,3, 17,3, 18,3, 19,3, 20,3,
        0,4, 1,4, 2,4, 3,4, 4,4, 5,4, 6,4, 7,4, 8,4, 9,4, 10,4, 11,4, 12,4, 13,4, 17,4, 18,4, 19,4,
        0,5, 1,5, 2,5, 3,5, 4,5, 5,5, 6,5, 7,5, 8,5, 9,5, 10,5, 11,5, 13,5, 15,5, 17,5, 18,5, 19,5, 20,5,
        0,6, 1,6, 2,6, 6,6, 10,6, 11,6, 12,6, 13,6, 14,6, 15,6, 16,6, 17,6, 19,6 };
    static readonly int[] POS_LEFT = {
        4,0, 5,0,
        4,1, 5,1, 6,1, 7,1, 8,1, 10,1, 11,1, 12,1, 13,1, 14,1, 15,1, 16,1, 17,1, 18,1, 19,1, 20,1,
        4,2, 5,2, 6,2, 7,2, 8,2, 9,2, 10,2, 11,2, 12,2, 13,2, 14,2, 15,2, 16,2, 17,2, 18,2, 19,2, 20,2, 0,2, 1,2, 2,2, 3,2,
        4,3, 5,3, 6,3, 7,3, 8,3, 9,3, 10,3, 11,3, 12,3, 13,3, 14,3, 15,3, 16,3, 17,3, 18,3, 19,3, 20,3, 0,3, 1,3, 2,3, 3,3,
        4,4, 5,4, 6,4, 7,4, 8,4, 9,4, 10,4, 11,4, 12,4, 13,4, 14,4, 15,4, 16,4, 17,4, 0,4, 1,4, 2,4,
        4,5, 5,5, 6,5, 7,5, 8,5, 9,5, 10,5, 11,5, 12,5, 13,5, 14,5, 15,5, 17,5, 19,5, 0,5, 1,5, 2,5, 3,5,
        4,6, 5,6, 6,6, 10,6, 14,6, 15,6, 16,6, 17,6, 18,6, 19,6, 20,6, 0,6, 2,6 };
    // Set-1 scan codes in the same order (0x100 = extended/E0 prefix, -1 = no scan code)
    static readonly int[] SCAN = {
        -1, -1,
        0x01, 0x3B, 0x3C, 0x3D, 0x3E, 0x3F, 0x40, 0x41, 0x42, 0x43, 0x44, 0x57, 0x58, 0x137, 0x46, 0x45,
        0x29, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07, 0x08, 0x09, 0x0A, 0x0B, 0x0C, 0x0D, 0x0E, 0x152, 0x147, 0x149, 0x145, 0x135, 0x37, 0x4A,
        0x0F, 0x10, 0x11, 0x12, 0x13, 0x14, 0x15, 0x16, 0x17, 0x18, 0x19, 0x1A, 0x1B, 0x2B, 0x153, 0x14F, 0x151, 0x47, 0x48, 0x49, 0x4E,
        0x3A, 0x1E, 0x1F, 0x20, 0x21, 0x22, 0x23, 0x24, 0x25, 0x26, 0x27, 0x28, -1, 0x1C, 0x4B, 0x4C, 0x4D,
        0x2A, 0x56, 0x2C, 0x2D, 0x2E, 0x2F, 0x30, 0x31, 0x32, 0x33, 0x34, 0x35, 0x36, 0x148, 0x4F, 0x50, 0x51, 0x11C,
        0x1D, 0x15B, 0x38, 0x39, 0x138, -1, 0x15D, 0x11D, 0x14B, 0x150, 0x14D, 0x52, 0x53 };

    // ---- Win32 HID --------------------------------------------------------------------------
    [StructLayout(LayoutKind.Sequential)]
    struct SP_DEVICE_INTERFACE_DATA { public int cbSize; public Guid InterfaceClassGuid; public int Flags; public IntPtr Reserved; }
    [StructLayout(LayoutKind.Sequential)]
    struct HIDP_CAPS
    {
        public ushort Usage, UsagePage, InputReportByteLength, OutputReportByteLength, FeatureReportByteLength;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 27)] public ushort[] Rest;
    }
    [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid g);
    [DllImport("hid.dll")] static extern bool HidD_GetPreparsedData(SafeFileHandle h, out IntPtr p);
    [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr p);
    [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr p, ref HIDP_CAPS caps);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern IntPtr SetupDiGetClassDevs(ref Guid g, string e, IntPtr hwnd, int flags);
    [DllImport("setupapi.dll")] static extern bool SetupDiEnumDeviceInterfaces(IntPtr info, IntPtr devInfo, ref Guid g, int idx, ref SP_DEVICE_INTERFACE_DATA d);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr info, ref SP_DEVICE_INTERFACE_DATA d, IntPtr detail, int size, out int required, IntPtr devInfo);
    [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr info);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr sec, uint disp, uint flags, IntPtr tmpl);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool WriteFile(SafeFileHandle h, byte[] buf, int len, out int written, IntPtr ov);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool ReadFile(SafeFileHandle h, byte[] buf, int len, out int read, IntPtr ov);
    [DllImport("kernel32.dll")] static extern bool CancelIoEx(SafeFileHandle h, IntPtr ov);

    static IEnumerable<string> HidPaths()
    {
        Guid g; HidD_GetHidGuid(out g);
        IntPtr info = SetupDiGetClassDevs(ref g, null, IntPtr.Zero, 0x12);
        try
        {
            for (int i = 0; ; i++)
            {
                var d = new SP_DEVICE_INTERFACE_DATA(); d.cbSize = Marshal.SizeOf(d);
                if (!SetupDiEnumDeviceInterfaces(info, IntPtr.Zero, ref g, i, ref d)) yield break;
                int need; SetupDiGetDeviceInterfaceDetail(info, ref d, IntPtr.Zero, 0, out need, IntPtr.Zero);
                IntPtr buf = Marshal.AllocHGlobal(need);
                try
                {
                    Marshal.WriteInt32(buf, IntPtr.Size == 8 ? 8 : 6);
                    if (SetupDiGetDeviceInterfaceDetail(info, ref d, buf, need, out need, IntPtr.Zero))
                        yield return Marshal.PtrToStringUni(buf + 4);
                }
                finally { Marshal.FreeHGlobal(buf); }
            }
        }
        finally { SetupDiDestroyDeviceInfoList(info); }
    }

    static SafeFileHandle OpenHid(string path, out HIDP_CAPS caps)
    {
        caps = new HIDP_CAPS();
        var h = CreateFile(path, 0xC0000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
        if (h.IsInvalid) return null;
        IntPtr pp;
        if (!HidD_GetPreparsedData(h, out pp)) { h.Dispose(); return null; }
        HidP_GetCaps(pp, ref caps);
        HidD_FreePreparsedData(pp);
        return h;
    }

    // ---- keyboard device --------------------------------------------------------------------
    static SafeFileHandle ctrl;
    static int reportLen = 65;
    static readonly List<SafeFileHandle> readers = new List<SafeFileHandle>();
    static string forcedSide;            // from --numpad (command line) or numpad = left|right in the settings
    static bool cmdLineSide;
    static volatile bool reopenKeyboard;
    static DateTime lastReply = DateTime.MinValue, openedAt = DateTime.MinValue, watchdogUntil = DateTime.MinValue;
    static bool answerLogged;
    static volatile string side = "right";
    static volatile bool sideChanged;
    static readonly object writeLock = new object();

    static void SetSide(byte b, string src)
    {
        if (forcedSide != null) return;
        string s = b == 0x00 ? "left" : "right";
        if (s != side) { Log("Numpad side -> " + s + " (" + src + ", byte 0x" + b.ToString("X2") + ")"); side = s; sideChanged = true; }
    }

    static volatile int battery = -1, batteryState = -1;   // percent, charging state (as reported)
    // read back from the keyboard (-1 = not reported yet)
    static volatile int kbIdle = -1, kbSaving = -1, kbLowLevel = -1, indicatorMode = -1;
    static volatile int profileCount = -1, activeProfile = -1, onboardFx = -1;
    static volatile string firmware = "";
    static DateTime infoStamp = DateTime.MinValue;

    static void Reader(object o)
    {
        var t = (Tuple<SafeFileHandle, int>)o;
        var buf = new byte[t.Item2];
        int n;
        while (ctrl != null && ReadFile(t.Item1, buf, buf.Length, out n, IntPtr.Zero))
        {
            if (n > 17 && buf[1] == 0x12 && buf[2] == 0x01)
            {
                // power info 00 12 01: [6] battery %, [7] sleep code, [8] power saving, [9] charging, [10] low-battery level
                if (buf[6] <= 100) { if (battery != buf[6]) dirty = true; battery = buf[6]; batteryState = buf[9]; }
                kbIdle = buf[7]; kbSaving = buf[8]; kbLowLevel = buf[10];
            }
            else if (n > 6 && buf[1] == 0x12 && buf[2] == 0x02) indicatorMode = buf[6];        // 0 follows lighting, 1 battery
            else if (n > 17 && buf[1] == 0x12 && buf[2] == 0x00)
            {
                // device info 00 12 00: [5..8] firmware (LE), [9] onboard profiles, [10] active profile's effect,
                // [11] active profile (1-based), [17] numpad side
                firmware = buf[7].ToString("X") + "." + buf[6].ToString("X2") + "." + buf[5].ToString("X2");
                profileCount = buf[9]; onboardFx = buf[10]; activeProfile = buf[11];
                infoStamp = DateTime.UtcNow;
                SetSide(buf[17], "status");
            }
            if (n > 2 && buf[1] == 0x12) lastReply = DateTime.UtcNow;      // the keyboard answered a status query
            else if (n > 4 && buf[0] == 0x03 && buf[1] == 0x81 && buf[2] == 0x04 && buf[3] == 0x00) SetSide(buf[4], "event");
            // other reports on the event interface (key states) are ignored and never logged
        }
    }

    static void QueryBattery()
    {
        try { HidWrite(new byte[] { 0x00, 0x12, 0x01 }); HidWrite(new byte[] { 0x00, 0x12, 0x02 }); } catch (IOException) { }
    }

    // Keyboard settings (verified against ASUS's own code and read back with 12 01 / 12 02):
    // keyboard_sleep: 1,2,3,5,10 minutes or never (51 38). power_saving: off | leds_off | dim (51 39).
    // battery indicator: battery | lighting (51 0A: 1 shows the battery, 0 follows the lighting). "default" = leave alone.
    static string appliedPower = "";
    static void ApplyPower()
    {
        var s = cfg;
        string sig = s.KbSleep + "|" + s.PowerSaving + "|" + s.Indicator;
        if (sig == appliedPower || ctrl == null) return;
        try
        {
            var sleepCodes = new Dictionary<string, byte> { { "1", 0x00 }, { "2", 0x01 }, { "3", 0x02 }, { "5", 0x03 }, { "10", 0x04 }, { "never", 0xFF } };
            byte code;
            if (sleepCodes.TryGetValue(s.KbSleep, out code)) HidWrite(new byte[] { 0x00, 0x51, 0x38, 0x00, 0x00, code });
            var saveCodes = new Dictionary<string, byte> { { "off", 0x00 }, { "leds_off", 0x01 }, { "dim", 0x02 } };
            if (saveCodes.TryGetValue(s.PowerSaving, out code)) HidWrite(new byte[] { 0x00, 0x51, 0x39, 0x00, 0x00, code });
            if (s.Indicator == "battery" || s.Indicator == "lighting")
                HidWrite(new byte[] { 0x00, 0x51, 0x0A, 0x00, 0x00, (byte)(s.Indicator == "battery" ? 1 : 0) });
            appliedPower = sig;
            Log("Keyboard settings applied: sleep=" + s.KbSleep + " saving=" + s.PowerSaving + " indicator=" + s.Indicator);
            QueryBattery();                                   // read the values back
        }
        catch (IOException e) { Log("Keyboard settings failed: " + e.Message); }
    }

    // ---- onboard memory (6 profiles stored on the keyboard) ----------------------------------
    // The app edits Onboard.ini; nothing is written until the app asks for ONBOARD SYNC.
    //   51 00 00 00 n   switch to profile n (1..6)        50 55   save current settings to the active profile
    //   51 2C type hi … lighting effect of the active profile (ASUS layout, see docs/protocol.md)
    static volatile string onboardState = "idle";       // idle | syncing | done | error:<text>
    static volatile bool onboardShow;                    // pause our lighting so the onboard effect is visible
    static DateTime onboardShowUntil;                    // the app renews SHOW while its Onboard page is open
    static readonly string[] FX_NAMES = { "static", "breathing", "cycle", "reactive", "wave", "ripple", "starry", "quicksand", "current", "raindrop" };
    // speed presets per effect (slow -> fast), from ASUS's code; static has none
    static readonly int[][] FX_SPEEDS = {
        new[] { 255, 255, 255, 255, 255 }, new[] { 42, 36, 30, 23, 15 }, new[] { 62, 46, 31, 25, 18 }, new[] { 22, 19, 15, 11, 8 },
        new[] { 70, 56, 21, 14, 7 }, new[] { 120, 107, 100, 90, 80 }, new[] { 10, 12, 15, 20, 25 }, new[] { 11, 9, 7, 5, 3 },
        new[] { 12, 10, 8, 6, 4 }, new[] { 27, 23, 20, 17, 14 } };

    class OnboardSlot
    {
        public int Fx = -1;                  // index into FX_NAMES, -1 = not managed by the app
        public byte[] C1 = { 0xFF, 0x00, 0x00 }, C2;
        public byte[] Bg;                    // background colour (reactive, starry, current, raindrop, ripple)
        public bool Random;                  // random / rainbow colours
        public int Speed = 3, Brightness = 100, Direction;   // speed 1..5, direction 0 LtR, 2 TtB, 4 RtL, 6 BtT
    }

    static OnboardSlot[] ReadOnboard()
    {
        var slots = new OnboardSlot[7];
        for (int i = 1; i <= 6; i++) slots[i] = new OnboardSlot();
        string path = Path.Combine(Path.GetDirectoryName(iniPath), "Onboard.ini");
        if (!File.Exists(path)) return slots;
        int cur = 0;
        foreach (string raw in File.ReadAllLines(path))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line[0] == ';') continue;
            if (line[0] == '[') { string sec = line.Trim('[', ']').Trim().ToLowerInvariant(); cur = sec.StartsWith("slot") ? ParseInt(sec.Substring(4), 0) : 0; if (cur < 1 || cur > 6) cur = 0; continue; }
            int eq = line.IndexOf('='); if (eq < 0 || cur == 0) continue;
            string k = line.Substring(0, eq).Trim().ToLowerInvariant(), v = line.Substring(eq + 1).Trim();
            var s = slots[cur];
            switch (k)
            {
                case "effect": s.Fx = Array.IndexOf(FX_NAMES, v.ToLowerInvariant()); break;
                case "color1": s.C1 = Hex(v, s.C1); break;
                case "color2": s.C2 = v.Length == 0 || v == "none" ? null : Hex(v, null); break;
                case "background": s.Bg = v.Length == 0 || v == "none" ? null : Hex(v, null); break;
                case "random": s.Random = v.Equals("true", StringComparison.OrdinalIgnoreCase) || v == "1"; break;
                case "speed": s.Speed = Math.Max(1, Math.Min(5, ParseInt(v, 3))); break;
                case "brightness": s.Brightness = Math.Max(0, Math.Min(100, ParseInt(v, 100))); break;
                case "direction": s.Direction = v == "left" ? 4 : v == "up" ? 6 : v == "down" ? 2 : 0; break;
            }
        }
        return slots;
    }

    static int ParseInt(string s, int def) { int v; return int.TryParse(s.Trim(), out v) ? v : def; }

    /// <summary>"22,30,38" -> LED ids (0..255, at most 12); null for "auto", empty or anything unreadable.</summary>
    static int[] ParseIds(string s)
    {
        var list = new List<int>();
        foreach (string part in s.Split(','))
        {
            int v = ParseInt(part, -1);
            if (v < 0 || v > 255) return null;
            if (!list.Contains(v) && list.Count < 12) list.Add(v);
        }
        return list.Count > 0 ? list.ToArray() : null;
    }

    // ---- indicator-light finder (driven by the app) ------------------------------------------
    // The app lights a few unknown LED ids at a time, each in its own colour, and the user says which colours showed
    // up on the indicator. IND ROUND n [keep ids] | IND SHOW ids | IND OFF. A test ends by itself after 10 s.
    static volatile byte[] indTest;                      // id, r, g, b quads sent instead of the indicator colours
    static DateTime indTestUntil;
    static readonly byte[][] IND_PALETTE = {
        new byte[] { 255, 0, 0 }, new byte[] { 0, 255, 0 }, new byte[] { 0, 0, 255 },
        new byte[] { 255, 255, 0 }, new byte[] { 0, 255, 255 }, new byte[] { 255, 0, 255 } };   // red green blue yellow cyan magenta

    /// <summary>LED ids that are not keys on the current numpad side, most likely first.</summary>
    static List<int> IndCandidates()
    {
        var used = new HashSet<int>(side == "left" ? KEYS_LEFT : KEYS_RIGHT);
        var list = new List<int>(IND_GUESS);
        for (int row = 6; row <= 7; row++)
            for (int col = 0; col < 23; col++) { int id = col * 8 + row; if (!used.Contains(id) && !list.Contains(id)) list.Add(id); }
        for (int id = 0; id < 192; id++) if (!used.Contains(id) && !list.Contains(id)) list.Add(id);
        return list;
    }

    static string IndCommand(string req)
    {
        var p = req.Split(' ');
        if (p.Length >= 2 && p[1] == "OFF") { indTest = null; dirty = true; return "IND ok"; }
        var cand = IndCandidates();
        int per = IND_PALETTE.Length, rounds = (cand.Count + per - 1) / per;
        var quads = new List<byte>();
        var shown = new List<string>();
        if (p.Length >= 3 && p[1] == "ROUND")
        {
            int n = ParseInt(p[2], -1);
            if (n < 0 || n >= rounds) return "IND error=bad_round rounds=" + rounds;
            for (int i = n * per; i < Math.Min(cand.Count, (n + 1) * per); i++)
            {
                quads.Add((byte)cand[i]); quads.AddRange(IND_PALETTE[i - n * per]); shown.Add(cand[i].ToString());
            }
            int[] keep = p.Length >= 4 ? ParseIds(p[3]) : null;                 // ids found earlier stay white
            if (keep != null) for (int i = 0; i < keep.Length && i < 6; i++) { quads.Add((byte)keep[i]); quads.Add(255); quads.Add(255); quads.Add(255); }
        }
        else if (p.Length >= 3 && p[1] == "SHOW")
        {
            int[] ids = ParseIds(p[2]);
            if (ids == null) return "IND error=bad_ids";
            for (int i = 0; i < ids.Length; i++) { quads.Add((byte)ids[i]); quads.AddRange(IND_PALETTE[i % per]); shown.Add(ids[i].ToString()); }
        }
        else return "IND error=unknown";
        indTestUntil = DateTime.UtcNow.AddSeconds(10);
        indTest = quads.ToArray(); dirty = true;
        return "IND ids=" + string.Join(",", shown.ToArray()) + " rounds=" + rounds;
    }

    // 7 rainbow stops (location, r, g, b), the keyboard's own rainbow as SignalRGB restores it
    static readonly byte[] RAINBOW_STOPS = {
        0x0E, 0xF5, 0x00, 0xFF, 0x1D, 0x00, 0x06, 0xFF, 0x2B, 0x00, 0xFA, 0xFF, 0x39, 0x01, 0xFF, 0x00,
        0x48, 0xFF, 0xF6, 0x00, 0x56, 0xFF, 0x78, 0x07, 0x64, 0xFF, 0x00, 0x0D };

    // the HID packets that set one effect on the active profile
    static List<byte[]> EffectPackets(OnboardSlot s)
    {
        var list = new List<byte[]>();
        byte type = (byte)s.Fx, speed = (byte)FX_SPEEDS[s.Fx][s.Speed - 1], bright = (byte)s.Brightness;
        byte[] bg = s.Bg ?? new byte[3];
        if (s.Fx == 4 || s.Fx == 5)
        {
            // wave / ripple, Claymore II layout (one packet, as SignalRGB's plugin sends it):
            // speed bright 00 direction width(2) count + count x (location 0..100, r, g, b)
            var pkt = new List<byte> { 0x00, 0x51, 0x2C, type, 0x00, speed, bright, 0x00, (byte)s.Direction, 0x02 };
            if (s.Random) { pkt.Add(7); pkt.AddRange(RAINBOW_STOPS); }
            else if (s.C2 == null) { pkt.Add(1); pkt.Add(100); pkt.AddRange(s.C1); }
            else { pkt.Add(2); pkt.Add(50); pkt.AddRange(s.C1); pkt.Add(100); pkt.AddRange(s.C2); }
            list.Add(pkt.ToArray());
        }
        else if (s.Fx == 7) throw new IOException("quicksand is not supported");
        else
        {
            // single packet: speed, brightness, flags (two colours << 4 | random), FF, FF, colour 1, colour 2, background
            bool two = s.C2 != null;
            var pkt = new List<byte> { 0x00, 0x51, 0x2C, type, 0x00, speed, bright, (byte)((two ? 0x10 : 0) | (s.Random ? 1 : 0)), 0xFF, 0xFF };
            pkt.AddRange(s.C1); pkt.AddRange(s.C2 ?? new byte[3]); pkt.AddRange(bg);
            list.Add(pkt.ToArray());
        }
        return list;
    }

    // waits for a fresh 12 00 reply (device info) and returns true when it arrived
    static bool RefreshInfo(int ms)
    {
        DateTime asked = DateTime.UtcNow;
        HidWrite(new byte[] { 0x00, 0x12 });
        while ((DateTime.UtcNow - asked).TotalMilliseconds < ms)
        {
            if (infoStamp > asked) return true;
            Thread.Sleep(20);
        }
        return false;
    }

    static void SyncOnboard()
    {
        onboardState = "syncing";
        try
        {
            var slots = ReadOnboard();
            if (!RefreshInfo(1000)) throw new IOException("the keyboard didn't answer");
            int back = activeProfile, n = Math.Min(6, profileCount), done = 0;
            for (int i = 1; i <= n; i++)
            {
                var s = slots[i];
                if (s.Fx < 0) continue;
                HidWrite(new byte[] { 0x00, 0x51, 0x00, 0x00, 0x00, (byte)i });
                Thread.Sleep(150);
                foreach (var pkt in EffectPackets(s)) { HidWrite(pkt); Thread.Sleep(40); }
                Thread.Sleep(100);
                HidWrite(new byte[] { 0x00, 0x50, 0x55 });
                Thread.Sleep(300);
                if (!RefreshInfo(1000) || activeProfile != i || onboardFx != s.Fx)
                    throw new IOException("slot " + i + " didn't take the effect (keyboard reports slot " + activeProfile + ", effect " + onboardFx + ")");
                done++;
            }
            if (back >= 1 && back <= n) { HidWrite(new byte[] { 0x00, 0x51, 0x00, 0x00, 0x00, (byte)back }); Thread.Sleep(150); RefreshInfo(1000); }
            onboardState = "done:" + done;
            Log("Onboard sync: " + done + " slot(s) written and saved");
        }
        catch (Exception e) { onboardState = "error:" + e.Message.Replace(' ', '_'); Log("Onboard sync failed: " + e.Message); }
    }

    static string OnboardCommand(string req)
    {
        // ONBOARD SYNC | ONBOARD SWITCH n | ONBOARD SHOW 1|0
        var p = req.Split(' ');
        if (ctrl == null) return "ONBOARD error=not_connected";
        if (p.Length >= 2 && p[1] == "SYNC")
        {
            if (onboardState == "syncing") return "ONBOARD busy";
            onboardState = "syncing";
            new Thread(SyncOnboard) { IsBackground = true }.Start();
            return "ONBOARD started";
        }
        if (p.Length >= 3 && p[1] == "SWITCH")
        {
            int n = ParseInt(p[2], 0);
            if (n < 1 || n > Math.Max(1, profileCount)) return "ONBOARD error=bad_slot";
            if (onboardState == "syncing") return "ONBOARD busy";
            try { HidWrite(new byte[] { 0x00, 0x51, 0x00, 0x00, 0x00, (byte)n }); HidWrite(new byte[] { 0x00, 0x12 }); }
            catch (IOException e) { return "ONBOARD error=" + e.Message.Replace(' ', '_'); }
            Log("Onboard profile -> " + n);
            return "ONBOARD ok";
        }
        if (p.Length >= 3 && p[1] == "SHOW")
        {
            bool on = p[2] == "1";
            if (on) onboardShowUntil = DateTime.UtcNow.AddSeconds(10);
            if (on != onboardShow)
            {
                onboardShow = on; dirty = true;
                // per-key colours keep the keyboard in software mode, and a profile switch alone doesn't end it. Any
                // effect command does (SignalRGB hands the keyboard back the same way); it is not saved, and re-selecting
                // the active profile then reloads the profile's saved effect.
                if (on && activeProfile >= 1)
                    try
                    {
                        Thread.Sleep(100);
                        HidWrite(new byte[] { 0x00, 0x51, 0x2C, 0x00, 0x00, 0xFF, 0x00, 0x00, 0xFF, 0xFF });
                        Thread.Sleep(100);
                        HidWrite(new byte[] { 0x00, 0x51, 0x00, 0x00, 0x00, (byte)activeProfile });
                    }
                    catch (IOException) { }
                Log(on ? "Showing the onboard lighting (our lighting paused)" : "Our lighting resumed");
            }
            return "ONBOARD ok";
        }
        return "ONBOARD error=unknown";
    }

    static bool OpenKeyboard()
    {
        var listen = new List<Tuple<SafeFileHandle, int>>();
        foreach (string path in HidPaths())
        {
            string p = path.ToLowerInvariant();
            if (!p.Contains("vid_0b05") || !Array.Exists(PIDS, pid => p.Contains("pid_" + pid.ToString("x4")))) continue;
            HIDP_CAPS caps;
            var h = OpenHid(path, out caps);
            if (h == null) continue;
            if (caps.UsagePage == 0xFF00 && caps.Usage == 1 && caps.OutputReportByteLength >= 65 && ctrl == null)
            {
                ctrl = h; reportLen = caps.OutputReportByteLength;
                Log("Opened Claymore II: " + path);
                HIDP_CAPS c2; var rh = OpenHid(path, out c2);
                if (rh != null) listen.Add(Tuple.Create(rh, (int)caps.InputReportByteLength));
            }
            else if (caps.UsagePage == 0xFFC0 && caps.InputReportByteLength > 0) listen.Add(Tuple.Create(h, (int)caps.InputReportByteLength));
            else h.Dispose();
        }
        if (ctrl == null) { foreach (var l in listen) l.Item1.Dispose(); return false; }
        foreach (var l in listen) { readers.Add(l.Item1); var th = new Thread(Reader); th.IsBackground = true; th.Start(l); }
        QuerySide();
        return true;
    }

    static void CloseKeyboard()
    {
        var h = ctrl; ctrl = null;
        if (h != null) h.Dispose();
        foreach (var r in readers) { CancelIoEx(r, IntPtr.Zero); r.Dispose(); }
        readers.Clear();
    }

    static void HidWrite(byte[] data)
    {
        var buf = new byte[reportLen];
        Array.Copy(data, buf, Math.Min(data.Length, reportLen));
        int w;
        // a suspended keyboard (e.g. after sleep with wake disabled) can block a write forever: never wait long for the lock
        if (!Monitor.TryEnter(writeLock, 500)) throw new IOException("keyboard busy / not responding");
        try
        {
            var h = ctrl;
            if (h == null || !WriteFile(h, buf, buf.Length, out w, IntPtr.Zero)) throw new IOException("HID write failed: " + Marshal.GetLastWin32Error());
        }
        finally { Monitor.Exit(writeLock); }
    }

    // Runs a keyboard operation with a time limit. A call that hangs is left behind (its thread finishes when the
    // device comes back or disappears); while it is still stuck no new operation is started.
    static Thread stuckIo;
    static bool reportedStuck;
    static bool TimedIo(Action a, int ms, string what)
    {
        if (stuckIo != null)
        {
            if (stuckIo.IsAlive) return false;
            stuckIo = null; Log("Keyboard responded again");
        }
        Exception err = null;
        var t = new Thread(() => { try { a(); } catch (Exception e) { err = e; } }) { IsBackground = true };
        t.Start();
        if (!t.Join(ms))
        {
            stuckIo = t;
            if (!reportedStuck) { reportedStuck = true; Log("Keyboard not responding (" + what + "); waiting for it to come back (replug if it stays dark)"); }
            return false;
        }
        reportedStuck = false;
        if (err is IOException) throw (IOException)err;
        if (err != null) throw new IOException(err.Message);
        return true;
    }

    static void QuerySide() { try { HidWrite(new byte[] { 0x00, 0x12 }); } catch (IOException) { } }

    // colours: one RGB triple per key, in table order
    static void SendKeys(byte[] keyRgb)
    {
        int[] keys = side == "left" ? KEYS_LEFT : KEYS_RIGHT;
        var data = new byte[480];
        for (int i = 0; i < data.Length; i++) data[i] = 0xFF;
        for (int i = 0; i < keys.Length; i++)
        {
            data[i * 4] = (byte)keys[i];
            data[i * 4 + 1] = keyRgb[i * 3]; data[i * 4 + 2] = keyRgb[i * 3 + 1]; data[i * 4 + 3] = keyRgb[i * 3 + 2];
        }
        // indicator bars (see BARS above): the app's finder test, the stored ids, or the guessed ids. When the
        // indicator shows the battery the keyboard draws it itself and ignores these.
        int slot = keys.Length;
        byte[] test = indTest;
        if (test != null)
        {
            for (int q = 0; q + 3 < test.Length && slot < FRAME_SLOTS; q += 4, slot++) Array.Copy(test, q, data, slot * 4, 4);
        }
        else if (keyRgb.Length >= (keys.Length + BARS) * 3)
        {
            int[] ids = cfg.IndicatorLeds;
            bool guess = ids == null;
            if (guess) ids = IND_GUESS;
            for (int j = 0; j < ids.Length && slot < FRAME_SLOTS; j++, slot++)
            {
                // stored ids are in left-to-right order; a guessed id takes the bar of its matrix column
                int bar = guess ? (ids[j] >> 3) - 2 : ids.Length == 1 ? 0 : (int)Math.Round(j * (BARS - 1) / (double)(ids.Length - 1));
                int src = (keys.Length + Math.Max(0, Math.Min(BARS - 1, bar))) * 3;
                data[slot * 4] = (byte)ids[j];
                data[slot * 4 + 1] = keyRgb[src]; data[slot * 4 + 2] = keyRgb[src + 1]; data[slot * 4 + 3] = keyRgb[src + 2];
            }
        }
        for (int n = 0; n < 8; n++)
        {
            var pkt = new byte[65];
            pkt[1] = 0xC0; pkt[2] = 0x81; pkt[3] = (byte)(0x90 - 0x0F * n);
            Array.Copy(data, n * 60, pkt, 5, 60);
            HidWrite(pkt);
        }
    }

    // ---- settings ---------------------------------------------------------------------------
    class Settings
    {
        public string Base = "effect";              // effect | follow | static
        public byte[] BaseColor = { 0x00, 0x40, 0xFF };
        public string Effect = "wave";              // static | breathing | cycle | rainbow | wave | visor | gradient | aurora | fire | heatmap
        public byte[] Color1 = { 0x00, 0x9B, 0xFF }, Color2 = { 0xFF, 0x00, 0x8C };
        public double EffectSpeed = 1.0, Brightness = 1.0;
        public bool Reverse;
        public int Fps = 30;
        public string RippleMode = "auto";          // auto | color | off
        public byte[] RippleColor = { 0xFF, 0xFF, 0xFF };
        public double Speed = 16, Width = 1.6, Life = 0.9, Strength = 1.0;
        public bool BlackOnSleep = true, BlackOnShutdown = true;
        public string Gauge = "low";                // off | low | always
        public int GaugeLow = 20;
        public string KbSleep = "default", PowerSaving = "default";
        public string Indicator = "default";       // battery indicator: default | battery | lighting
        public int[] IndicatorLeds;                 // LED ids of the indicator bars, left to right (null = guess)
        public Dictionary<int, byte[]> Fixed = new Dictionary<int, byte[]>();   // key index -> permanent colour ([fixed])
        public string MacroSet = "Default";         // [macros] set: Default = [keys] here, else Macros\<name>.ini
        public string FollowIdle = "hold";          // OpenRGB mode while OpenRGB sends nothing: hold | effect
        public string RuleExe = "";                 // program whose app rule is active right now ("" = none)
        public Dictionary<string, string> Keys = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public bool MacrosEnabled = true;
        public double BeamWidth = 0.175;            // visor beam half-width as a fraction of the sweep
        public bool Iso = true;                     // ISO layout: scan 0x2B is the key next to Enter (IsoHash)
    }
    static volatile Settings cfg = new Settings();
    static string iniPath;

    const string DEFAULT_INI =
        "; Claymore II bridge settings - saved changes apply within a second.\r\n" +
        "[keyboard]\r\n" +
        "; base = effect  -> standalone: built-in effect below (no OpenRGB needed)\r\n" +
        "; base = follow  -> sync: use the colours OpenRGB sends to the keyboard (E1.31 device)\r\n" +
        "; base = static  -> one colour (base_color)\r\n" +
        "base = effect\r\n" +
        "base_color = 0040FF\r\n" +
        "; while OpenRGB controls the keyboard but sends nothing: hold (stay as it is) | effect (show the built-in effect)\r\n" +
        "follow_idle = hold\r\n" +
        "; numpad side: auto (detected live) | left | right\r\n" +
        "numpad = auto\r\n" +
        "; layout = iso (key next to Enter, short left Shift) | ansi\r\n" +
        "layout = iso\r\n" +
        "\r\n" +
        "[effect]\r\n" +
        "; name = static | breathing | cycle | rainbow | wave | visor | gradient | aurora | fire | heatmap\r\n" +
        "name = wave\r\n" +
        "color1 = 009BFF\r\n" +
        "color2 = FF008C\r\n" +
        "; speed 0.1..5, brightness 0..100, reverse = true flips the direction, fps 10..60\r\n" +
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
        "\r\n" +
        "[power]\r\n" +
        "; turn the keyboard black on sleep and on shutdown / sign-out\r\n" +
        "black_on_sleep = true\r\n" +
        "black_on_shutdown = true\r\n" +
        "; keyboard's own sleep timeout: default | 1 | 2 | 3 | 5 | 10 | never (minutes)\r\n" +
        "keyboard_sleep = default\r\n" +
        "; keyboard power saving: default | off | leds_off | dim\r\n" +
        "power_saving = default\r\n" +
        "\r\n" +
        "[battery]\r\n" +
        "; gauge = off | low (Esc pulses red at/below 'low') | always (F1-F10 show the level)\r\n" +
        "gauge = low\r\n" +
        "low = 20\r\n" +
        "; keyboard's battery indicator: default (leave alone) | battery (shows the level) | lighting (follows the lighting)\r\n" +
        "indicator = default\r\n" +
        "; LED ids of the indicator lights, left to right: auto, or the ids found by the app's \"Find the indicator lights\" test\r\n" +
        "indicator_leds = auto\r\n" +
        "\r\n" +
        "[fixed]\r\n" +
        "; <key> = RRGGBB   keys that always keep this colour, whatever the lighting does (paint them in the app)\r\n" +
        "\r\n" +
        "[macros]\r\n" +
        "enabled = true\r\n" +
        "; set = Default (the [keys] below) or the name of a macro set in Macros\\<name>.ini\r\n" +
        "set = Default\r\n" +
        "\r\n" +
        "[keys]\r\n" +
        "; <key> = <action>   (software macros; edit with the app)\r\n" +
        ";   key:Ctrl+Shift+Esc   key:Enter (a single key is a true remap, holding works)\r\n" +
        ";   text:hello           run:notepad.exe          media:playpause|next|prev|stop|mute|volup|voldown\r\n" +
        ";   disabled\r\n" +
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
    class AppRule { public string Profile = "", Macros = ""; }
    static volatile Dictionary<string, AppRule> rules = new Dictionary<string, AppRule>();
    static DateTime rulesStamp = DateTime.MinValue;
    static volatile string pendingExe = "", activeExe = "";      // matched program names only (lower case), "" = no rule
    static DateTime pendingAt = DateTime.MinValue;
    static string appliedSig = "", lastMainSet = "Default", loggedRule = "";
    static bool rulesLoaded;
    static int frontMiss;

    static DateTime Stamp(string path)
    {
        try { return File.Exists(path) ? File.GetLastWriteTimeUtc(path) : DateTime.MinValue; } catch { return DateTime.MinValue; }
    }

    static void LoadRules(string path)
    {
        DateTime st = Stamp(path);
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
                if (line[0] == '[') { string exe = line.Trim('[', ']').Trim().ToLowerInvariant(); cur = null; if (exe.Length > 0) d[exe] = cur = new AppRule(); continue; }
                int eq = line.IndexOf('='); if (eq < 0 || cur == null) continue;
                string k = line.Substring(0, eq).Trim().ToLowerInvariant(), v = line.Substring(eq + 1).Trim();
                if (k == "profile") cur.Profile = v; else if (k == "macros") cur.Macros = v;
            }
        }
        rules = d;
        // a rule may have been added for the program that is in front right now
        string front = d.Count > 0 ? ExeOf(GetForegroundWindow()) : "";
        pendingExe = d.ContainsKey(front) ? front : ""; pendingAt = DateTime.MinValue;
        Log("App rules: " + d.Count);
    }

    static bool IsDefaultSet(string name) { return name.Length == 0 || name.Equals("Default", StringComparison.OrdinalIgnoreCase); }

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
                string front = ExeOf(GetForegroundWindow());
                if (front == activeExe) frontMiss = 0;
                // "" = Windows reports no front window; that also happens for a moment while windows change, so wait for a second look
                else if (front.Length > 0 || ++frontMiss >= 2) { frontMiss = 0; pendingExe = rules.ContainsKey(front) ? front : ""; pendingAt = DateTime.UtcNow; }
            }
            if (pendingExe != activeExe && (DateTime.UtcNow - pendingAt).TotalMilliseconds > 300) activeExe = pendingExe;   // Alt-Tab debounce
            string exe = activeExe;
            AppRule rule = null;
            if (exe.Length > 0) rules.TryGetValue(exe, out rule);
            string prof = rule != null && rule.Profile.Length > 0 ? Path.Combine(dir, "Profiles", rule.Profile + ".ini") : null;
            for (int pass = 0; ; pass++)
            {
                string set = rule != null && rule.Macros.Length > 0 ? rule.Macros : lastMainSet;
                string setPath = IsDefaultSet(set) ? null : Path.Combine(dir, "Macros", set + ".ini");
                string sig = Stamp(iniPath).Ticks + "|" + (rule != null ? exe : "") + "|" + prof + (prof != null ? Stamp(prof).Ticks.ToString() : "") +
                             "|" + setPath + (setPath != null ? Stamp(setPath).Ticks.ToString() : "");
                if (pass == 0 && sig == appliedSig) return;
                var s = new Settings();
                ParseIni(iniPath, s, 0);
                if (pass == 0 && !s.MacroSet.Equals(lastMainSet, StringComparison.OrdinalIgnoreCase)) { lastMainSet = s.MacroSet; continue; }   // set changed: redo with the right file
                if (prof != null) ParseIni(prof, s, 1);
                if (setPath != null) { s.Keys.Clear(); ParseIni(setPath, s, 2); }
                s.RuleExe = rule != null ? exe : "";
                appliedSig = sig;
                cfg = s;
                dirty = true;
                Log("Settings loaded: base=" + s.Base + " ripple=" + s.RippleMode + " speed=" + s.Speed + " width=" + s.Width + " life=" + s.Life);
                if (s.RuleExe != loggedRule)
                {
                    loggedRule = s.RuleExe;
                    Log(rule == null ? "App rule ended (normal settings)" : "App rule -> " + exe + " (profile " + (rule.Profile.Length > 0 ? rule.Profile : "-") + ", macros " + (rule.Macros.Length > 0 ? rule.Macros : "-") + ")");
                }
                return;
            }
        }
        catch (Exception e) { Log("Settings error: " + e.Message); }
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
                if (mode == 2 && section != "keys") continue;
                if (mode == 1 && !((section == "effect" && k != "fps") || section == "ripple" || (section == "keyboard" && (k == "base" || k == "base_color")))) continue;
                if (section == "fixed")
                {
                    int fi = Array.FindIndex(KEY_NAMES, n => n.Equals(k, StringComparison.OrdinalIgnoreCase));
                    byte[] fc = Hex(v, null);
                    if (fi >= 0 && fc != null) s.Fixed[fi] = fc;
                    continue;
                }
                if (section == "macros" && k == "set") { s.MacroSet = v; continue; }
                if (section == "keys") { if (v.Length > 0) s.Keys[line.Substring(0, eq).Trim()] = v; continue; }
                if (section == "battery" && k == "low") { int lo; if (int.TryParse(v, out lo)) s.GaugeLow = Math.Max(1, Math.Min(99, lo)); continue; }
                if (section == "macros" && k == "enabled") { s.MacrosEnabled = !v.Equals("false", StringComparison.OrdinalIgnoreCase) && v != "0"; continue; }
                if (section == "effect")
                {
                    double ev; bool en = double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out ev);
                    switch (k)
                    {
                        case "name": s.Effect = v.ToLowerInvariant(); break;
                        case "color1": s.Color1 = Hex(v, s.Color1); break;
                        case "color2": s.Color2 = Hex(v, s.Color2); break;
                        case "speed": if (en) s.EffectSpeed = Math.Max(0.1, Math.Min(5, ev)); break;
                        case "brightness": if (en) s.Brightness = Math.Max(0, Math.Min(100, ev)) / 100.0; break;
                        case "reverse": s.Reverse = v.Equals("true", StringComparison.OrdinalIgnoreCase) || v == "1"; break;
                        case "fps": if (en) s.Fps = (int)Math.Max(10, Math.Min(60, ev)); break;
                        case "beam_width": if (en) s.BeamWidth = Math.Max(0.03, Math.Min(0.6, ev)); break;
                    }
                    continue;
                }
                double d; bool isNum = double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out d);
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
                    case "black_on_sleep": s.BlackOnSleep = on; break;
                    case "black_on_shutdown": s.BlackOnShutdown = on; break;
                    case "gauge": s.Gauge = v.ToLowerInvariant(); break;
                    case "keyboard_sleep": s.KbSleep = v.ToLowerInvariant(); break;
                    case "power_saving": s.PowerSaving = v.ToLowerInvariant(); break;
                    case "indicator": s.Indicator = v.ToLowerInvariant(); break;
                    case "indicator_leds": s.IndicatorLeds = ParseIds(v); break;
                    case "follow_idle": s.FollowIdle = v.ToLowerInvariant(); break;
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
        string exe = ExeOf(hwnd);
        pendingExe = r.ContainsKey(exe) ? exe : "";
        pendingAt = DateTime.UtcNow;
    }

    // ---- ripple renderer --------------------------------------------------------------------
    struct Ripple { public double X, Y; public DateTime T; }
    static readonly List<Ripple> ripples = new List<Ripple>();
    static readonly object rippleLock = new object();
    static volatile bool blackout, dirty = true;
    static byte[] lastGrid;              // last OpenRGB frame (follow mode)
    static DateTime lastGridTime = DateTime.MinValue;

    // properties, not fields: KEY_NAMES is declared further down and static fields initialise in source order
    static int ISO_HASH { get { return Array.IndexOf(KEY_NAMES, "IsoHash"); } }
    static int ANSI_BACKSLASH { get { return Array.IndexOf(KEY_NAMES, "Backslash"); } }

    /// <summary>Key index for a scan code. On ISO boards scan 0x2B is the key next to Enter, not the ANSI backslash.</summary>
    static int KeyIndex(int scan)
    {
        if (scan == 0x2B && cfg.Iso) return ISO_HASH;
        return Array.IndexOf(SCAN, scan);
    }

    static void AddRipple(int scan)
    {
        int idx = KeyIndex(scan);
        if (idx < 0) return;
        int[] pos = side == "left" ? POS_LEFT : POS_RIGHT;
        lock (rippleLock)
        {
            if (ripples.Count > 40) ripples.RemoveAt(0);
            ripples.Add(new Ripple { X = pos[idx * 2], Y = pos[idx * 2 + 1], T = DateTime.UtcNow });
        }
    }

    static void Complement(byte r, byte g, byte b, out byte cr, out byte cg, out byte cb)
    {
        double R = r / 255.0, G = g / 255.0, B = b / 255.0;
        double mx = Math.Max(R, Math.Max(G, B)), mn = Math.Min(R, Math.Min(G, B)), dl = mx - mn, h = 0;
        if (mx < 0.08 || dl < 0.08) { cr = cg = cb = 255; return; }   // dark or grey base -> white ripple
        if (mx == R) h = ((G - B) / dl) % 6; else if (mx == G) h = (B - R) / dl + 2; else h = (R - G) / dl + 4;
        h = (h * 60 + 180 + 360) % 360;
        double c = 1.0, x = c * (1 - Math.Abs((h / 60) % 2 - 1));
        double r1 = 0, g1 = 0, b1 = 0;
        if (h < 60) { r1 = c; g1 = x; } else if (h < 120) { r1 = x; g1 = c; } else if (h < 180) { g1 = c; b1 = x; }
        else if (h < 240) { g1 = x; b1 = c; } else if (h < 300) { r1 = x; b1 = c; } else { r1 = c; b1 = x; }
        cr = (byte)(r1 * 255); cg = (byte)(g1 * 255); cb = (byte)(b1 * 255);
    }

    static bool Render(out byte[] keyRgb)
    {
        var s = cfg;
        int[] pos = Positions();                         // keys + indicator bars
        int n = pos.Length / 2;
        keyRgb = new byte[n * 3];
        if (blackout) return false;
        DateTime now = DateTime.UtcNow;
        List<Ripple> live;
        lock (rippleLock)
        {
            ripples.RemoveAll(r => (now - r.T).TotalSeconds > s.Life + s.Width / s.Speed);
            live = new List<Ripple>(ripples);
        }
        // OpenRGB mode: use OpenRGB's last frame; optionally fall back to the built-in effect when it has sent nothing for 5 s
        bool follow = s.Base == "follow";
        bool idle = follow && s.FollowIdle == "effect" && (now - lastGridTime).TotalSeconds > 5;
        byte[] grid = follow && !idle ? lastGrid : null;
        bool effect = s.Base == "effect" || idle;
        bool heatLeft = false;
        double tsec = (now - startTime).TotalSeconds;
        for (int i = 0; i < n; i++)
        {
            int x = pos[i * 2], y = pos[i * 2 + 1];
            byte r, g, b;
            if (grid != null) { int c = (y * GRID_W + x) * 3; r = grid[c]; g = grid[c + 1]; b = grid[c + 2]; }
            else if (s.Base == "static") { r = s.BaseColor[0]; g = s.BaseColor[1]; b = s.BaseColor[2]; }
            else if (effect) EffectColor(s, x, y, i, now, tsec, ref heatLeft, out r, out g, out b);
            else { r = g = b = 0; }
            double amt = 0;
            if (s.RippleMode != "off")
                foreach (var rp in live)
                {
                    double t = (now - rp.T).TotalSeconds;
                    double dx = x - rp.X, dy = (y - rp.Y) * 1.15, dist = Math.Sqrt(dx * dx + dy * dy);
                    double ring = 1 - Math.Abs(dist - t * s.Speed) / s.Width;
                    double fade = 1 - t / s.Life;
                    if (ring > 0 && fade > 0) amt = Math.Max(amt, ring * fade * s.Strength);
                }
            if (amt > 0)
            {
                byte rr, rg, rb;
                if (s.RippleMode == "color") { rr = s.RippleColor[0]; rg = s.RippleColor[1]; rb = s.RippleColor[2]; }
                else Complement(r, g, b, out rr, out rg, out rb);
                amt = Math.Min(1, amt);
                r = (byte)(r + (rr - r) * amt); g = (byte)(g + (rg - g) * amt); b = (byte)(b + (rb - b) * amt);
            }
            keyRgb[i * 3] = r; keyRgb[i * 3 + 1] = g; keyRgb[i * 3 + 2] = b;
        }
        bool pulsing = DrawBatteryGauge(keyRgb, s, now);
        // permanent key colours: the last layer, nothing draws over them
        foreach (var f in s.Fixed)
            if (f.Key < n) { keyRgb[f.Key * 3] = f.Value[0]; keyRgb[f.Key * 3 + 1] = f.Value[1]; keyRgb[f.Key * 3 + 2] = f.Value[2]; }
        bool effectAnimates = effect && (s.Effect == "heatmap" ? heatLeft : s.Effect != "static" && s.Effect != "gradient");
        return live.Count > 0 || pulsing || effectAnimates;
    }

    // ---- built-in effects (standalone mode) -------------------------------------------------
    static readonly DateTime startTime = DateTime.UtcNow;

    static void Hsv(double h, out byte r, out byte g, out byte b)
    {
        h = ((h % 1) + 1) % 1 * 6; int i = (int)h; double f = h - i, q = 1 - f;
        double R = 0, G = 0, B = 0;
        switch (i) { case 0: R = 1; G = f; break; case 1: R = q; G = 1; break; case 2: G = 1; B = f; break;
                     case 3: G = q; B = 1; break; case 4: R = f; B = 1; break; default: R = 1; B = q; break; }
        r = (byte)(R * 255); g = (byte)(G * 255); b = (byte)(B * 255);
    }

    static void Mix(byte[] a, byte[] c, double t, out byte r, out byte g, out byte b)
    {
        t = Math.Max(0, Math.Min(1, t));
        r = (byte)(a[0] + (c[0] - a[0]) * t); g = (byte)(a[1] + (c[1] - a[1]) * t); b = (byte)(a[2] + (c[2] - a[2]) * t);
    }

    // typing heatmap: how "warm" each key is (0..1). Kept in memory only while the heatmap effect is on; it fades
    // by itself and is never saved or logged.
    static readonly double[] heatVal = new double[160];
    static readonly DateTime[] heatTime = new DateTime[160];
    static readonly object heatLock = new object();
    const double HEAT_FADE = 25;                         // seconds for a key to cool to about a third

    static void AddHeat(int key)
    {
        if (key < 0 || key >= heatVal.Length) return;
        lock (heatLock)
        {
            DateTime now = DateTime.UtcNow;
            double v = heatVal[key] * Math.Exp(-(now - heatTime[key]).TotalSeconds / HEAT_FADE);
            heatVal[key] = Math.Min(1, v + 0.2); heatTime[key] = now;
        }
    }

    /// <summary>Colour of one light for the built-in effect. x, y = grid cell, key = index in the light table.</summary>
    static void EffectColor(Settings s, int x, int y, int key, DateTime now, double t, ref bool heatLeft, out byte r, out byte g, out byte b)
    {
        double sp = s.EffectSpeed, fx = x / (double)(GRID_W - 1);
        switch (s.Effect)
        {
            case "gradient":   // colour 1 on the left blending into colour 2 on the right (still)
                Mix(s.Color1, s.Color2, s.Reverse ? 1 - fx : fx, out r, out g, out b); break;
            case "aurora":     // slow soft bands of the two colours drifting across the keyboard
                {
                    double p = 0.5 + 0.5 * Math.Sin(x * 0.35 + t * sp * 0.6 + Math.Sin(y * 0.8 + t * sp * 0.4) * 1.2);
                    double q = 0.3 + 0.7 * (0.5 + 0.5 * Math.Sin(x * 0.21 - t * sp * 0.35 + y * 0.55));
                    Mix(s.Color1, s.Color2, p, out r, out g, out b);
                    r = (byte)(r * q); g = (byte)(g * q); b = (byte)(b * q);
                    break;
                }
            case "fire":       // flames rising from the bottom row: colour 2 = flame, colour 1 = hot core
                {
                    double flame = 0.5 + 0.25 * Math.Sin(x * 1.3 + t * sp * 5.1) + 0.25 * Math.Sin(x * 0.7 - t * sp * 3.7 + 1.9);
                    double height = 0.3 + 0.65 * flame, up = 1 - y / (double)(GRID_H - 1);          // up: 0 bottom row .. 1 top
                    double heat = Math.Max(0, Math.Min(1, (height - up) * 2.2 + 0.12 * Math.Sin(x * 2.9 + y * 1.7 + t * sp * 9)));
                    if (heat < 0.5) Mix(new byte[3], s.Color2, heat * 2, out r, out g, out b);
                    else Mix(s.Color2, s.Color1, (heat - 0.5) * 2, out r, out g, out b);
                    break;
                }
            case "heatmap":    // keys you use glow from colour 2 (idle) to colour 1 (hot) and cool down again
                {
                    double h = 0;
                    if (key < heatVal.Length)
                        lock (heatLock) h = heatVal[key] * Math.Exp(-(now - heatTime[key]).TotalSeconds / HEAT_FADE);
                    if (h > 0.01) heatLeft = true;
                    Mix(s.Color2, s.Color1, h, out r, out g, out b);
                    break;
                }
            default:
                EffectColorAt(s, fx, t, out r, out g, out b); return;
        }
        r = (byte)(r * s.Brightness); g = (byte)(g * s.Brightness); b = (byte)(b * s.Brightness);
    }

    // fx = position 0..1 along the effect direction (keyboard left->right, PC front->back); < 0 = background
    static void EffectColorAt(Settings s, double fx, double t, out byte r, out byte g, out byte b, double beamWidth = -1)
    {
        if (beamWidth <= 0) beamWidth = s.BeamWidth;
        double sp = s.EffectSpeed;
        if (s.Reverse && fx >= 0) fx = 1 - fx;
        switch (s.Effect)
        {
            case "breathing":
                { double p = 0.5 - 0.5 * Math.Cos(t * sp * 2.0); Mix(new byte[3], s.Color1, p, out r, out g, out b); break; }
            case "cycle":
                Hsv(t * sp * 0.08, out r, out g, out b); break;
            case "rainbow":
                Hsv(fx * 0.9 - t * sp * 0.25, out r, out g, out b); break;
            case "wave":   // two colours flowing across the keyboard
                { double p = 0.5 + 0.5 * Math.Sin((fx * 2.0 - t * sp * 0.5) * Math.PI * 2); Mix(s.Color1, s.Color2, p, out r, out g, out b); break; }
            case "visor":  // a beam sweeping left <-> right over a background
                {
                    double period = 2.4 / sp, ph = (t % (2 * period)) / period;          // 0..2
                    bool back = ph > 1; double pos = back ? 2 - ph : ph;                    // 0..1..0
                    pos = pos * pos * (3 - 2 * pos);                                        // ease at the ends
                    // colour 1 = beam, colour 2 = background (both fixed)
                    double amt = fx < 0 ? 0 : Math.Max(0, 1 - Math.Abs(fx - pos) / beamWidth);
                    amt = amt * amt * (3 - 2 * amt);                                        // soft beam edge
                    Mix(s.Color2, s.Color1, amt, out r, out g, out b);
                    break;
                }
            default:       // static
                r = s.Color1[0]; g = s.Color1[1]; b = s.Color1[2]; break;
        }
        r = (byte)(r * s.Brightness); g = (byte)(g * s.Brightness); b = (byte)(b * s.Brightness);
    }

    // battery gauge: "always" -> F1..F10 show the level (green/yellow/red); "low" -> Esc pulses red at/below 'low'
    static bool DrawBatteryGauge(byte[] keyRgb, Settings s, DateTime now)
    {
        int lvl = battery;
        if (lvl < 0 || s.Gauge == "off") return false;
        byte gr, gg, gb;
        if (lvl > 50) { gr = 0; gg = 255; gb = 40; } else if (lvl > s.GaugeLow) { gr = 255; gg = 170; gb = 0; } else { gr = 255; gg = 0; gb = 0; }
        if (s.Gauge == "always")
        {
            int lit = (lvl + 9) / 10;                     // 1..10 keys
            for (int k = 0; k < 10; k++)
            {
                int i = 3 + k;                            // F1 is index 3 in the key table
                if (k < lit) { keyRgb[i * 3] = gr; keyRgb[i * 3 + 1] = gg; keyRgb[i * 3 + 2] = gb; }
                else { keyRgb[i * 3] = 0; keyRgb[i * 3 + 1] = 0; keyRgb[i * 3 + 2] = 0; }
            }
            return false;
        }
        if (lvl <= s.GaugeLow)
        {
            double p = 0.5 + 0.5 * Math.Sin(now.TimeOfDay.TotalSeconds * 4);
            int i = 2;                                    // Esc
            keyRgb[i * 3] = (byte)(255 * p); keyRgb[i * 3 + 1] = 0; keyRgb[i * 3 + 2] = 0;
            return true;
        }
        return false;
    }

    // ---- bridge main loop -------------------------------------------------------------------
    static int universe = 1;

    static void BridgeLoop()
    {
        var e131 = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        e131.Bind(new IPEndPoint(IPAddress.Loopback, E131_PORT));
        var control = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        control.Bind(new IPEndPoint(IPAddress.Loopback, CONTROL_PORT));
        Log("Listening: E1.31 127.0.0.1:" + E131_PORT + " universe " + universe + ", app control :" + CONTROL_PORT);
        var buf = new byte[1500];
        DateTime lastQuery = DateTime.MinValue, lastSend = DateTime.MinValue, lastIni = DateTime.MinValue, lastBattery = DateTime.MinValue;
        bool animating = false;
        while (true)
        {
            DateTime now = DateTime.UtcNow;
            if ((now - lastIni).TotalSeconds > 1 || pendingExe != activeExe) { LoadSettings(); ApplyPower(); lastIni = now; }
            if (reopenKeyboard)
            {
                // after a wake Windows often re-plugs the keyboard a few seconds later: drop the old handle, wait,
                // and for the next 90 s make sure the keyboard really answers after every reconnect
                reopenKeyboard = false; CloseKeyboard(); watchdogUntil = DateTime.UtcNow.AddSeconds(90); Thread.Sleep(3000);
            }
            if (ctrl == null)
            {
                bool opened = false;
                try { if (!TimedIo(() => opened = OpenKeyboard(), 3000, "open")) opened = false; } catch (IOException) { opened = false; }
                if (!opened) { Thread.Sleep(2000); continue; }
                dirty = true; appliedPower = ""; lastQuery = DateTime.MinValue; openedAt = DateTime.UtcNow; answerLogged = false;
            }
            if (DateTime.UtcNow < watchdogUntil)
            {
                double since = (DateTime.UtcNow - openedAt).TotalSeconds;
                if (lastReply >= openedAt && !answerLogged) { answerLogged = true; Log("Keyboard answered after reconnect (" + since.ToString("0.0") + " s)"); }
                else if (lastReply < openedAt && since > 3)
                {
                    Log("Keyboard connected but not answering; reconnecting");
                    CloseKeyboard(); Thread.Sleep(3000); continue;
                }
                else if (lastReply < openedAt && (now - lastQuery).TotalSeconds > 1) { QuerySide(); lastQuery = now; }
            }
            if ((now - lastQuery).TotalSeconds > 10) { QuerySide(); lastQuery = now; }
            if ((now - lastBattery).TotalSeconds > 30) { QueryBattery(); lastBattery = now; }

            var list = new List<Socket> { e131, control };
            Socket.Select(list, null, null, animating ? 1000000 / cfg.Fps : 250000);   // frame time while animating
            foreach (var sock in list)
            {
                EndPoint ep = new IPEndPoint(IPAddress.Any, 0);
                int len;
                try { len = sock.ReceiveFrom(buf, ref ep); } catch (SocketException) { continue; }
                if (sock == e131)
                {
                    if (len >= 126 && buf[4] == (byte)'A' && buf[5] == (byte)'S' && buf[6] == (byte)'C' && buf[125] == 0 &&
                        ((buf[113] << 8) | buf[114]) == universe)
                    {
                        int count = Math.Min(((buf[123] << 8) | buf[124]) - 1, len - 126);
                        var g = new byte[GRID_LEDS * 3];
                        Array.Copy(buf, 126, g, 0, Math.Max(0, Math.Min(count, g.Length)));
                        lastGrid = g; lastGridTime = now; dirty = true;
                    }
                }
                else if (sock == control)
                {
                    // app requests: STATUS, FRAME, ONBOARD ... Replies go back to the sender (localhost only).
                    string req = System.Text.Encoding.ASCII.GetString(buf, 0, len).Trim();
                    string reply = null;
                    if (req == "STATUS")
                        reply = "STATUS connected=" + (ctrl != null ? 1 : 0) + " side=" + side + " battery=" + battery +
                                " state=" + batteryState + " blackout=" + (blackout ? 1 : 0) + " version=" + VERSION +
                                " sync=" + ((DateTime.UtcNow - lastGridTime).TotalSeconds < 3 ? 1 : 0) + " base=" + cfg.Base +
                                " fw=" + (firmware.Length > 0 ? firmware : "-") + " profiles=" + profileCount + " profile=" + activeProfile +
                                " fx=" + onboardFx + " idle=" + kbIdle + " saving=" + kbSaving + " lowlevel=" + kbLowLevel +
                                " indicator=" + indicatorMode + " onboard=" + onboardState + " show=" + (onboardShow ? 1 : 0) +
                                " app=" + (cfg.RuleExe.Length > 0 ? cfg.RuleExe.Replace(' ', '_') : "-") +
                                " indleds=" + (cfg.IndicatorLeds == null ? "auto" : string.Join(",", Array.ConvertAll(cfg.IndicatorLeds, x => x.ToString())));
                    else if (req.StartsWith("ONBOARD")) reply = OnboardCommand(req);
                    else if (req.StartsWith("IND")) reply = IndCommand(req);
                    else if (req == "FRAME")
                    {
                        var f = lastFrame;
                        var sb = new System.Text.StringBuilder("FRAME side=" + side + " ");
                        if (f != null) foreach (byte x in f) sb.Append(x.ToString("X2"));
                        reply = sb.ToString();
                    }
                    if (reply != null) { var rb = System.Text.Encoding.ASCII.GetBytes(reply); try { control.SendTo(rb, ep); } catch (SocketException) { } }
                }
            }
            if (sideChanged) { sideChanged = false; dirty = true; }
            if (onboardShow && DateTime.UtcNow > onboardShowUntil) { onboardShow = false; dirty = true; Log("Our lighting resumed"); }
            if (indTest != null && DateTime.UtcNow > indTestUntil) { indTest = null; dirty = true; }
            if (onboardShow) continue;                       // the keyboard shows its onboard effect
            if (!dirty && !animating && (now - lastSend).TotalSeconds < 1) continue;
            byte[] rgb;
            animating = Render(out rgb);
            lastFrame = rgb;
            try
            {
                if (!TimedIo(() => SendKeys(rgb), 1500, "write")) { CloseKeyboard(); Thread.Sleep(1000); continue; }
                lastSend = now; dirty = false;
            }
            catch (IOException ex) { Log("Keyboard write failed (" + ex.Message + "); reconnecting"); CloseKeyboard(); }
        }
    }

    static void Blackout(string why)
    {
        blackout = true; dirty = true;
        lock (rippleLock) ripples.Clear();
        try { if (ctrl != null) SendKeys(new byte[(KEYS_RIGHT.Length + BARS) * 3]); } catch (IOException) { }
        Log("Keyboard black (" + why + ")");
    }

    // hidden window: receives sleep / resume / shutdown notifications
    class PowerWindow : Form
    {
        public PowerWindow()
        {
            ShowInTaskbar = false; FormBorderStyle = FormBorderStyle.None; Opacity = 0; Width = 1; Height = 1;
            WindowState = FormWindowState.Minimized; Load += (a, b) => Hide();
        }
        protected override void WndProc(ref Message m)
        {
            const int WM_QUERYENDSESSION = 0x11, WM_ENDSESSION = 0x16, WM_POWERBROADCAST = 0x218;
            if (m.Msg == WM_QUERYENDSESSION || (m.Msg == WM_ENDSESSION && m.WParam != IntPtr.Zero))
            {
                if (cfg.BlackOnShutdown) Blackout("shutdown / sign-out");
                if (m.Msg == WM_QUERYENDSESSION) { m.Result = (IntPtr)1; return; }
            }
            else if (m.Msg == WM_POWERBROADCAST)
            {
                int ev = m.WParam.ToInt32();
                if (ev == 4 && cfg.BlackOnSleep) Blackout("sleep");                                         // PBT_APMSUSPEND
                else if (ev == 0x12 || ev == 7)                                                              // resume
                {
                    // the keyboard is often re-enumerated after sleep: drop the old handle and reopen it
                    blackout = false; reopenKeyboard = true; dirty = true;
                    Log("Resume: reopening the keyboard and restoring the lighting");
                }
            }
            base.WndProc(ref m);
        }
    }

    // ---- key hook: ripples + macros ----------------------------------------------------------
    delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);
    [StructLayout(LayoutKind.Sequential)] struct KBDLLHOOKSTRUCT { public uint vkCode, scanCode, flags, time; public IntPtr extra; }
    [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int id, HookProc fn, IntPtr mod, uint thread);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, IntPtr l);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
    static HookProc hookDelegate;
    static readonly HashSet<int> held = new HashSet<int>();

    // key names, same order as SCAN / KEYS_* (used in the [keys] section)
    public static readonly string[] KEY_NAMES = {
        "LogoLeft", "LogoRight",
        "Esc", "F1", "F2", "F3", "F4", "F5", "F6", "F7", "F8", "F9", "F10", "F11", "F12", "PrintScreen", "ScrollLock", "Pause",
        "Backtick", "1", "2", "3", "4", "5", "6", "7", "8", "9", "0", "Minus", "Equals", "Backspace", "Insert", "Home", "PageUp", "NumLock", "NumDivide", "NumMultiply", "NumMinus",
        "Tab", "Q", "W", "E", "R", "T", "Y", "U", "I", "O", "P", "LeftBracket", "RightBracket", "Backslash", "Delete", "End", "PageDown", "Num7", "Num8", "Num9", "NumPlus",
        "CapsLock", "A", "S", "D", "F", "G", "H", "J", "K", "L", "Semicolon", "Quote", "IsoHash", "Enter", "Num4", "Num5", "Num6",
        "LeftShift", "IsoBackslash", "Z", "X", "C", "V", "B", "N", "M", "Comma", "Period", "Slash", "RightShift", "Up", "Num1", "Num2", "Num3", "NumEnter",
        "LeftCtrl", "LeftWin", "LeftAlt", "Space", "RightAlt", "Fn", "Menu", "RightCtrl", "Left", "Down", "Right", "Num0", "NumDecimal" };

    // virtual-key codes for action targets (key:...). 0x1000 flag = extended key.
    static readonly Dictionary<string, int> VK = BuildVk();
    static Dictionary<string, int> BuildVk()
    {
        var d = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (char c = 'A'; c <= 'Z'; c++) d[c.ToString()] = c;
        for (char c = '0'; c <= '9'; c++) d[c.ToString()] = c;
        for (int i = 1; i <= 24; i++) d["F" + i] = 0x6F + i;
        for (int i = 0; i <= 9; i++) d["Num" + i] = 0x60 + i;
        Action<int, string[]> add = (v, names) => { foreach (var n in names) d[n] = v; };
        add(0x11, new[] { "Ctrl", "LeftCtrl" }); add(0xA3 | 0x1000, new[] { "RightCtrl" });
        add(0x10, new[] { "Shift", "LeftShift" }); add(0xA1, new[] { "RightShift" });
        add(0x12, new[] { "Alt", "LeftAlt" }); add(0xA5 | 0x1000, new[] { "RightAlt", "AltGr" });
        add(0x5B | 0x1000, new[] { "Win", "LeftWin" }); add(0x5D | 0x1000, new[] { "Menu", "Apps" });
        add(0x0D, new[] { "Enter" }); add(0x1B, new[] { "Esc", "Escape" }); add(0x09, new[] { "Tab" }); add(0x20, new[] { "Space" });
        add(0x08, new[] { "Backspace" }); add(0x2E | 0x1000, new[] { "Delete", "Del" }); add(0x2D | 0x1000, new[] { "Insert", "Ins" });
        add(0x24 | 0x1000, new[] { "Home" }); add(0x23 | 0x1000, new[] { "End" }); add(0x21 | 0x1000, new[] { "PageUp", "PgUp" }); add(0x22 | 0x1000, new[] { "PageDown", "PgDn" });
        add(0x26 | 0x1000, new[] { "Up" }); add(0x28 | 0x1000, new[] { "Down" }); add(0x25 | 0x1000, new[] { "Left" }); add(0x27 | 0x1000, new[] { "Right" });
        add(0x14, new[] { "CapsLock" }); add(0x2C | 0x1000, new[] { "PrintScreen" }); add(0x13, new[] { "Pause" }); add(0x91, new[] { "ScrollLock" }); add(0x90 | 0x1000, new[] { "NumLock" });
        add(0xBD, new[] { "Minus" }); add(0xBB, new[] { "Equals", "Plus" }); add(0xBC, new[] { "Comma" }); add(0xBE, new[] { "Period" }); add(0xBF, new[] { "Slash" });
        add(0xBA, new[] { "Semicolon" }); add(0xDE, new[] { "Quote" }); add(0xDB, new[] { "LeftBracket" }); add(0xDD, new[] { "RightBracket" }); add(0xDC, new[] { "Backslash" }); add(0xC0, new[] { "Backtick" });
        add(0x6A, new[] { "NumMultiply" }); add(0x6B, new[] { "NumPlus" }); add(0x6D, new[] { "NumMinus" }); add(0x6E, new[] { "NumDecimal" }); add(0x6F | 0x1000, new[] { "NumDivide" });
        add(0xB3 | 0x1000, new[] { "playpause" }); add(0xB0 | 0x1000, new[] { "next" }); add(0xB1 | 0x1000, new[] { "prev" }); add(0xB2 | 0x1000, new[] { "stop" });
        add(0xAD | 0x1000, new[] { "mute" }); add(0xAF | 0x1000, new[] { "volup" }); add(0xAE | 0x1000, new[] { "voldown" });
        return d;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct INPUT { public uint type, pad0; public ushort wVk, wScan; public uint dwFlags, time; public IntPtr extra; public ulong pad1; }
    [DllImport("user32.dll", SetLastError = true)] static extern uint SendInput(uint n, INPUT[] inputs, int size);

    static INPUT KeyInput(int vk, bool up)
    {
        var i = new INPUT { type = 1, wVk = (ushort)(vk & 0xFF) };
        i.dwFlags = (uint)((up ? 0x2 : 0) | ((vk & 0x1000) != 0 ? 0x1 : 0));
        return i;
    }
    static void SendVk(int vk, bool up) { SendInput(1, new[] { KeyInput(vk, up) }, Marshal.SizeOf(typeof(INPUT))); }

    static void RunAction(string action)
    {
        try
        {
            int colon = action.IndexOf(':');
            string kind = (colon < 0 ? action : action.Substring(0, colon)).Trim().ToLowerInvariant();
            string arg = colon < 0 ? "" : action.Substring(colon + 1).Trim();
            var list = new List<INPUT>();
            if (kind == "key" || kind == "media")
            {
                var vks = new List<int>();
                foreach (var part in arg.Split('+')) { int v; if (VK.TryGetValue(part.Trim(), out v)) vks.Add(v); }
                foreach (var v in vks) list.Add(KeyInput(v, false));
                for (int i = vks.Count - 1; i >= 0; i--) list.Add(KeyInput(vks[i], true));
            }
            else if (kind == "text")
            {
                foreach (char ch in arg)
                {
                    list.Add(new INPUT { type = 1, wScan = ch, dwFlags = 0x4 });
                    list.Add(new INPUT { type = 1, wScan = ch, dwFlags = 0x4 | 0x2 });
                }
            }
            else if (kind == "run" && arg.Length > 0)
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(arg) { UseShellExecute = true });
                return;
            }
            if (list.Count > 0) SendInput((uint)list.Count, list.ToArray(), Marshal.SizeOf(typeof(INPUT)));
        }
        catch (Exception e) { Log("Macro failed: " + e.Message); }
    }

    static IntPtr KeyHook(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code >= 0)
        {
            var k = (KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(KBDLLHOOKSTRUCT));
            if ((k.flags & 0x10) != 0) return CallNextHookEx(IntPtr.Zero, code, wParam, lParam);   // our own injected keys
            int msg = wParam.ToInt32();
            int scan = (int)k.scanCode | ((k.flags & 1) != 0 ? 0x100 : 0);
            if (k.vkCode == 0x13) scan = 0x45;            // Pause
            else if (k.vkCode == 0x90) scan = 0x145;      // NumLock
            else if (k.vkCode == 0x2C) scan = 0x137;      // PrintScreen
            bool down = msg == 0x100 || msg == 0x104, up = msg == 0x101 || msg == 0x105;
            bool first = down && held.Add(scan);
            if (first)
            {
                AddRipple(scan); dirty = true;
                if (cfg.Effect == "heatmap") AddHeat(KeyIndex(scan));
            }
            else if (up) held.Remove(scan);

            // macros / remap
            var s = cfg;
            int idx = KeyIndex(scan);
            string action = null;
            if (s.MacrosEnabled && idx >= 0 && (s.Keys.TryGetValue(KEY_NAMES[idx], out action)
                || (idx == ISO_HASH && s.Keys.TryGetValue(KEY_NAMES[ANSI_BACKSLASH], out action))))
            {
                string a = action.Trim();
                if (a.Equals("disabled", StringComparison.OrdinalIgnoreCase)) return (IntPtr)1;
                int vk;
                if (a.StartsWith("key:", StringComparison.OrdinalIgnoreCase) && a.IndexOf('+') < 0 && VK.TryGetValue(a.Substring(4).Trim(), out vk))
                {
                    if (down || up) SendVk(vk, up);       // true remap: hold and auto-repeat work
                    return (IntPtr)1;
                }
                if (first) ThreadPool.QueueUserWorkItem(_ => RunAction(a));
                return (IntPtr)1;
            }
        }
        return CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
    }

    // ---- logging / entry --------------------------------------------------------------------
    static string logPath;
    static readonly object logLock = new object();
    static void Log(string msg)
    {
        lock (logLock)
        {
            try
            {
                var fi = new FileInfo(logPath);
                if (fi.Exists && fi.Length > 1000000) fi.Delete();
                File.AppendAllText(logPath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + msg + Environment.NewLine);
            }
            catch { }
        }
    }

    static int Test()
    {
        if (!OpenKeyboard()) { Log("TEST: Claymore II not found"); return 1; }
        Thread.Sleep(500);
        Log("TEST: numpad side " + side);
        int n = KEYS_RIGHT.Length + BARS;
        foreach (var c in new[] { new byte[] { 255, 0, 0 }, new byte[] { 0, 255, 0 }, new byte[] { 0, 0, 255 }, new byte[] { 255, 255, 255 } })
        {
            var rgb = new byte[n * 3];
            for (int i = 0; i < n; i++) { rgb[i * 3] = c[0]; rgb[i * 3 + 1] = c[1]; rgb[i * 3 + 2] = c[2]; }
            SendKeys(rgb); Thread.Sleep(1500);
        }
        CloseKeyboard();
        Log("TEST: done");
        return 0;
    }

    [STAThread]
    static int Main(string[] args)
    {
        // Runs in the signed-in user's session; no admin rights needed.
        bool test = false;
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--test") test = true;
            else if (args[i] == "--numpad" && i + 1 < args.Length) { forcedSide = args[++i]; side = forcedSide; cmdLineSide = true; }
            else if (args[i] == "--universe" && i + 1 < args.Length) universe = int.Parse(args[++i]);
        }
        // settings + log: %LOCALAPPDATA%\ClaymoreControl (CLAYMORE_DATA overrides). The app uses the same rule.
        string dir = Environment.GetEnvironmentVariable("CLAYMORE_DATA");
        if (string.IsNullOrEmpty(dir)) dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ClaymoreControl");
        try { Directory.CreateDirectory(dir); } catch { }
        iniPath = Path.Combine(dir, "ClaymoreBridge.ini");
        logPath = Path.Combine(dir, "ClaymoreBridge.log");
        if (test) return Test();

        bool created;
        using (new Mutex(true, "Local\\ClaymoreIIBridge", out created))
        {
            if (!created) { Log("Another instance is already running; exiting"); return 0; }
            try
            {
                LoadSettings();
                // key hook in this process (ripples + macros); keyboard/effects loop on a worker thread
                hookDelegate = KeyHook;
                if (SetWindowsHookEx(13, hookDelegate, GetModuleHandle(null), 0) == IntPtr.Zero)
                    Log("Keyboard hook failed (ripples/macros off): " + Marshal.GetLastWin32Error());
                // foreground-window events for app rules (EVENT_SYSTEM_FOREGROUND, delivered on this thread's message loop)
                winEventDelegate = ForegroundChanged;
                if (SetWinEventHook(3, 3, IntPtr.Zero, winEventDelegate, 0, 0, 0) == IntPtr.Zero) Log("Foreground hook failed (app rules off)");
                var worker = new Thread(() => { try { BridgeLoop(); } catch (Exception e) { Log("Fatal: " + e); Environment.Exit(1); } });
                worker.IsBackground = true; worker.Start();
                Log("Started (keyboard, effects, ripples, macros)");
                Application.Run(new PowerWindow());
                return 0;
            }
            catch (Exception e) { Log("Fatal: " + e); return 1; }
        }
    }
}
