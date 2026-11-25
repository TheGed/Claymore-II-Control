// Claymore II Control bridge — keyboard driver for the ASUS ROG Claymore II (keyboard only).
//
// Runs in the signed-in user's session, no admin rights. Drives the Claymore II (0B05:1934 wired,
// 0B05:196B 2.4 GHz dongle) over HID: built-in effects, key-press "droplet" ripples on top of any
// lighting, battery gauge, software macros/remap, and black on sleep/shutdown. It never touches other
// RGB devices.
// Optional sync with OpenRGB: OpenRGB 1.1 has no Claymore II driver, so add an E1.31 device in OpenRGB
// (127.0.0.1, 147 LEDs = 21 x 7 grid, universe 1) and choose base = follow.
//
//   ClaymoreIIBridge.exe            run (settings: %LOCALAPPDATA%\ClaymoreIIControl\ClaymoreIIBridge.ini, re-read on change)
//   ClaymoreIIBridge.exe --test     colour test on the keyboard (writes to the log)
//   Options: --numpad left|right (force side), --universe N
// Local ports (127.0.0.1 only): 5568 E1.31 in, 5570 control for the Claymore II Control app.
//
// Keyboard protocol (learned from SignalRGB's public Claymore II plugin, re-implemented):
//   HID interface 1, usage page 0xFF00, 65-byte output reports:
//   [00, C0, 81, 0x90 - 0x0F*n, 00] + 15 x (key_index, R, G, B), 8 packets per frame.
// Detachable numpad: side from the 0x12 status reply (byte 17) and live events [03 81 04 00 side] on
// usage page 0xFFC0. 0x00 = left, 0x01/0xFF = right.
// Onboard profiles, battery indicator and power settings: see docs/protocol.md (from OpenRGB and ASUS's own
// GearLink code for the same command family, verified on the keyboard).
//
// Build:  csc /platform:x64 /target:winexe /r:System.Windows.Forms.dll /out:ClaymoreIIBridge.exe ClaymoreIIBridge.cs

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

static class ClaymoreIIBridge
{
    const int GRID_W = 21, GRID_H = 7, GRID_LEDS = GRID_W * GRID_H;
    const int E131_PORT = 5568, CONTROL_PORT = 5570;
    const string VERSION = "1.9.9";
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
    //   - otherwise the ids that test found on the user's keyboard: 22, 30, 38, 46 (row 6, columns 2-5) - see docs/protocol.md.
    // The finder (IND commands, IND_GUESS) stays in the bridge; the app no longer shows it (v1.9).
    const int BARS = 4, FRAME_SLOTS = 120;
    static readonly int[] IND_GUESS = { 22, 30, 38, 46, 54, 62, 7, 15, 23, 31, 39, 47 };
    // Found with the finder on the user's keyboard (2026-11-13, stored as indicator_leds = 22,30,38,46; the user
    // confirmed all lights were found): bars 1-4 left to right. Used when indicator_leds = auto.
    static readonly int[] IND_FOUND = { 22, 30, 38, 46 };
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
    static int sideRaw = -1;
    static readonly object writeLock = new object();

    static void SetSide(byte b, string src)
    {
        // Verified on the keyboard (wired, 2026-11-14): 0x00 = left, 0x01 = right, 0xFF = no numpad. While the numpad is
        // being attached the value bounces between 0xFF and the side for a second. "none" draws with the right-side
        // key ids (the main keys then sit where they do with the numpad on the right; lights checked OK by the user).
        if (b != sideRaw) { Log("Numpad byte 0x" + (sideRaw < 0 ? "--" : sideRaw.ToString("X2")) + " -> 0x" + b.ToString("X2") + " (" + src + ")"); sideRaw = b; }
        if (forcedSide != null) return;
        string s = b == 0x00 ? "left" : b == 0xFF ? "none" : "right";
        if (s != side) { Log("Numpad side -> " + s + " (" + src + ", byte 0x" + b.ToString("X2") + ")"); side = s; sideChanged = true; Wake(); }
    }

    static volatile int battery = -1, batteryState = -1;   // percent, charging state (as reported)
    static volatile bool noBattery;                     // v1.9.5: cable in, battery voltage 0 = no battery connected (verified)
    static int zeroVoltReads;                           // v1.9.7: zero-voltage readings in a row (reader thread only)
    static volatile string powerRaw = "";              // v1.9.5: last 00 12 01 reply as hex (desk test D5, battery presence)
    static volatile int batteryMv = -1;
    static DateTime batteryReadAt = DateTime.MinValue;   // v1.9.8: last real battery answer (history writes only fresh readings)                   // v1.9.2: battery voltage in mV (unverified meaning)
    // read back from the keyboard (-1 = not reported yet)
    static volatile int kbIdle = -1, kbSaving = -1, kbLowLevel = -1, indicatorMode = -1;
    static volatile int profileCount = -1, activeProfile = -1, onboardFx = -1;
    static volatile string firmware = "";
    static volatile string dongleFw = "", numpadFw = "";    // v1.9.3: from 12 00 too (see the reader)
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
                // v1.9.5 (desk test D5, verified 2026-11-18 on the cable): with the battery disconnected the voltage bytes
                // [12..13] read 00 00 while [6] and [9] still claim a level and "charging". Then: no battery, the keyboard
                // runs on USB power; level and charging are reported as unknown (-1) so nothing shows a made-up level.
                // v1.9.7: just after the cable is plugged in the first reading is also 00 00 with the battery in (seen
                // 2026-11-19: "No battery" at plug-in, "Battery found again" 28 s later). So only 3 zero readings in a
                // row (about a minute) count as "no battery"; a real voltage counts at once.
                bool zero = usbKind == "wired" && buf[12] == 0 && buf[13] == 0;
                zeroVoltReads = zero ? zeroVoltReads + 1 : 0;
                bool none = zero ? (noBattery || zeroVoltReads >= 3) : false;
                if (none != noBattery) { noBattery = none; dirty = true; settingsTouched = true; Wake(); Log(none ? "No battery: the keyboard runs on USB power" : "Battery found again"); }
                if (none) { battery = -1; batteryState = -1; }
                else if (buf[6] <= 100) { bool changed = battery != buf[6]; battery = buf[6]; batteryState = buf[9]; if (changed) { dirty = true; Wake(); } }
                kbIdle = buf[7]; kbSaving = buf[8]; kbLowLevel = buf[10];
                // v1.9.2: [12..13] little-endian looks like the battery voltage in mV (UNVERIFIED: 3.89-3.95 V charging,
                // 3.66-3.82 V on battery with a new cell). [11] has so far always equalled [6].
                int mv = buf[12] | (buf[13] << 8);
                batteryMv = mv >= 2500 && mv <= 4500 ? mv : -1;
                batteryReadAt = DateTime.UtcNow;
                powerRaw = BitConverter.ToString(buf, 0, Math.Min(n, 24)).Replace("-", " ");
            }
            else if (n > 6 && buf[1] == 0x12 && buf[2] == 0x02) indicatorMode = buf[6];        // 0 follows lighting, 1 battery
            else if (n > 17 && buf[1] == 0x12 && buf[2] == 0x00)
            {
                // device info 00 12 00: [5..8] firmware (LE), [9] onboard profiles, [10] active profile's effect,
                // [11] active profile (1-based), [17] numpad side.
                // v1.9.3 (verified 2026-11-18 on the dongle, numbers match ASUS's firmware post): on the dongle [5..8] is the
                // DONGLE's firmware (2.00.04) and [13..16] the keyboard's (30.93.04); [18..21] = numpad firmware (2.00.03).
                // On the cable [5..8] is the keyboard (30.93.04, verified earlier); [13..16] / [18..21] there: unverified.
                if (usbKind == "dongle")
                {
                    dongleFw = Ver(buf, 5);
                    string kb = n > 16 ? Ver(buf, 13) : "";
                    if (kb.Length > 0) firmware = kb;
                }
                else firmware = Ver(buf, 5);
                numpadFw = n > 21 && buf[17] != 0xFF ? Ver(buf, 18) : "";
                int rp = buf[11], target = switchTarget;
                rawProfile = rp;
                if (target > 0 && rp == target) switchTarget = -1;                                         // the switch is confirmed
                else if (target > 0 && DateTime.UtcNow.Ticks < Interlocked.Read(ref switchUntilTicks)) rp = activeProfile;   // a reply from before the switch
                else if (target > 0) { switchTarget = -1; Log("Profile switch to " + target + " not confirmed; the keyboard reports " + rp); }
                bool switched = activeProfile != rp;
                profileCount = buf[9]; onboardFx = buf[10]; activeProfile = rp;
                if (switched) Wake();                          // the loop loads that profile's settings
                infoStamp = DateTime.UtcNow;
                SetSide(buf[17], "status");
            }
            if (n > 2 && buf[1] == 0x12) { lastReply = DateTime.UtcNow; LinkReplied(); }      // the keyboard answered a status query
            else if (n > 4 && buf[0] == 0x03 && buf[1] == 0x81 && buf[2] == 0x04 && buf[3] == 0x00) SetSide(buf[4], "event");
            else SpecialReport(buf, n);
            // other reports on the event interface (key states) are only compared with the learned numpad-key codes,
            // or kept in memory while the learn window is open; they are never logged or saved
        }
    }

    // ---- numpad extra keys: learning and matching ----------------------------------------------
    static DateTime learnUntil = DateTime.MinValue, macrosPausedUntil = DateTime.MinValue;
    static long lastNormalKey;
    static readonly Dictionary<string, bool> specialDown = new Dictionary<string, bool>();   // numpad keys held now (reader thread)                           // ticks of the last ordinary key event (from the key hook)
    static readonly List<string> learned = new List<string>();
    static int learnCount;

    static void LearnAdd(string code, bool fromHid)
    {
        // an ordinary key also makes the keyboard send reports: skip anything that comes with one, so only the
        // keys without a normal key code (M1-M4, the wheel) are kept
        if (fromHid && (DateTime.UtcNow.Ticks - lastNormalKey) < TimeSpan.TicksPerMillisecond * 150) return;
        lock (learned)
        {
            if (learned.Count > 0 && learned[learned.Count - 1] == code) return;
            learned.Add(code); learnCount++;
            if (learned.Count > 10) learned.RemoveAt(0);
        }
    }

    static readonly object specialLock = new object();
    static void SpecialReport(byte[] buf, int n)
    {
        // one reader thread per HID collection calls this; the key-state tables below are shared between them
        lock (specialLock) SpecialReportLocked(buf, n);
    }
    static void SpecialReportLocked(byte[] buf, int n)
    {
        if (n < 2) return;
        if (buf[0] == 0x00 && (buf[1] == 0x12 || buf[1] == 0x51 || buf[1] == 0x50 || buf[1] == 0xC0)) return;   // answers to our own commands
        // key-state bitmap: a learned key is pressed when its bit turns on and released when it turns off (also while
        // other keys are held). Releases arrive as reports with that bit clear, so this runs before the empty check.
        var s = cfg;
        FnNumbers(buf, n);
        if (DateTime.UtcNow >= learnUntil)
            foreach (var sb in s.SpecialBits)
            {
                if (buf[0] != sb.Report || sb.Index >= n) continue;
                bool on = (buf[sb.Index] & sb.Mask) != 0, was;
                specialDown.TryGetValue(sb.Name, out was);            // kept outside the settings, which are rebuilt on change
                if (on == was) continue;
                specialDown[sb.Name] = on;
                SpecialKey(sb.Name, on);
            }
        int last = n - 1;
        while (last > 0 && buf[last] == 0) last--;
        if (last < 1) return;                                // nothing after the report id: a release
        string hex = BitConverter.ToString(buf, 0, last + 1).Replace("-", "");
        if (DateTime.UtcNow < learnUntil) { LearnAdd("hid:" + hex, true); return; }
        string name;
        if (s.SpecialHid.TryGetValue(hex, out name)) RunSpecial(name);
    }

    // Fn + 1..6 pick the keyboard's profiles 1..6. Verified on the user's keyboard (wired): in the key-state report 03,
    // Fn = byte 1 / 0x80 and the numbers are byte 5..10 / 0x04, 0x08, 0x10, 0x20, 0x40, 0x80. While Claymore II Control
    // draws the lighting the keyboard ignores Fn + number (it reports no profile change), so in app control the bridge
    // switches the profile itself; in onboard-memory mode the keyboard does it on its own.
    static readonly int[] FN_INDEX = { 5, 6, 7, 8, 9, 10 };
    static readonly byte[] FN_MASK = { 0x04, 0x08, 0x10, 0x20, 0x40, 0x80 };
    static readonly bool[] fnDown = new bool[6];
    static readonly int[] fnCount = new int[6];

    static void FnNumbers(byte[] buf, int n)
    {
        if (buf[0] != 0x03 || n <= 10) return;
        bool fn = (buf[1] & 0x80) != 0;
        for (int i = 0; i < 6; i++)
        {
            bool on = fn && (buf[FN_INDEX[i]] & FN_MASK[i]) != 0;
            if (on && !fnDown[i])
            {
                Interlocked.Increment(ref fnCount[i]);
                int slot = i + 1;
                if (!onboardMode && onboardState != "syncing" && slot <= Math.Max(1, profileCount))
                    ThreadPool.QueueUserWorkItem(_ =>
                    {
                        try { SwitchProfileTo(slot); Log("Fn + " + slot + ": profile -> " + slot); }
                        catch (IOException e) { Log("Profile switch failed: " + e.Message); }
                    });
            }
            fnDown[i] = on;
        }
    }

    /// <summary>Press / release of a numpad key: a single-key remap is held like a real key, anything else runs on press.</summary>
    static void SpecialKey(string name, bool down)
    {
        if (down && !name.StartsWith("Wheel")) CountSpecial(name);
        if (name == "WheelUp" || name == "WheelDown") return;      // steps come from the consumer interface (ConsumerReader)
        var s = cfg;
        string action; int vk;
        if (!s.MacrosEnabled || DateTime.UtcNow < macrosPausedUntil || !s.Keys.TryGetValue(name, out action)) return;
        if (IsOwn(action)) return;                          // "own": its media key is let through (see MKeysTakeOver)
        // its built-in media key is held back (KeyHook), also the keyboard's repeats of it while the M key is held
        long now = DateTime.UtcNow.Ticks;
        Interlocked.Exchange(ref lastMJobTicks, now);
        int mi = Array.IndexOf(SPECIAL_NAMES, name);
        if (mi >= 0 && mi < 4) Interlocked.Exchange(ref mJobHeldSince[mi], down ? now : 0);
        string a = action.Trim();
        if (a.Equals("none", StringComparison.OrdinalIgnoreCase)) return;          // no job: only its media key is dropped
        if (a.StartsWith("focus:", StringComparison.OrdinalIgnoreCase)) { FocusKeyEdge(mi, a.Substring(6), down); return; }
        if (a.StartsWith("wheel:", StringComparison.OrdinalIgnoreCase)) WheelAction(a.Substring(6), down);
        else if (a.StartsWith("key:", StringComparison.OrdinalIgnoreCase) && a.IndexOf('+') < 0 && VK.TryGetValue(a.Substring(4).Trim(), out vk)) SendVk(vk, !down);
        else if (down) ThreadPool.QueueUserWorkItem(_ => RunAction(a));
    }

    // ---- the numpad wheel ---------------------------------------------------------------------------
    // The keyboard turns its wheel into volume up/down itself (consumer keys) AND reports it on 0xFFC0. In every mode
    // except "volume" the key hook holds back volume keys and lets them through again only if no wheel step was seen
    // around them (so volume keys of other devices keep working, ~150 ms later).
    static long lastWheelTicks;
    static int consumerPrev;
    const int INJECT_MARK = 0x434C4D43;                // dwExtraInfo of keys / wheel turns the bridge sends itself

    // Verified 2026-11-13 (wired): every wheel step = consumer report 01 00 04 00 (up) / 01 00 02 00 (down), then
    // 01 00 00 00, and Windows injects VK_VOLUME_UP / DOWN for it. The 0xFFC0 bits only change now and then.
    static void ConsumerReader(object o)
    {
        var t = (Tuple<SafeFileHandle, int>)o;
        var buf = new byte[Math.Max(4, t.Item2)];
        int n;
        while (ctrl != null && ReadFile(t.Item1, buf, buf.Length, out n, IntPtr.Zero))
        {
            if (n < 3 || buf[0] != 0x01) continue;
            int bits = buf[2], fresh = bits & ~consumerPrev;
            consumerPrev = bits;
            if ((fresh & 0x06) == 0) continue;
            Interlocked.Exchange(ref lastWheelTicks, DateTime.UtcNow.Ticks);
            bool up = (fresh & 0x04) != 0;
            CountSpecial(up ? "WheelUp" : "WheelDown");
            WheelTurn(up);
        }
    }

    /// <summary>The proper spelling of a key name from the settings (M1-M4 or a key of the key table), or null.</summary>
    static string KeyNameOf(string v)
    {
        foreach (string n in SPECIAL_NAMES) if (string.Equals(n, v, StringComparison.OrdinalIgnoreCase)) return n;
        foreach (string n in KEY_NAMES) if (string.Equals(n, v, StringComparison.OrdinalIgnoreCase)) return n;
        return null;
    }

    static bool IsWheelMode(string v)
    {
        return v == "volume" || v == "scroll" || v == "hscroll" || v == "zoom" || v == "brightness" || v == "macros";
    }

    // "wheel:cycle" (M3 by default) picks another mode for now; it lasts until the profile or the program in front
    // changes (nothing is written to the settings). "wheel:hold" (M4 by default) gives the wheel its hold mode while held.
    static volatile string wheelPicked;                 // mode picked with wheel:cycle, or null = the profile's mode
    static string wheelPickedFor = "";                  // profile + program it was picked for
    static volatile bool wheelHeld;

    static string WheelModeNow()
    {
        var s = cfg;
        if (wheelHeld) return s.WheelHold;
        string picked = wheelPicked;
        return picked != null && wheelPickedFor == s.Slot + "|" + s.RuleExe ? picked : s.WheelMode;
    }

    // M1–M4 also send a media key of their own (Windows injects it, like the wheel's volume keys). While an M key has a
    // job, media keys are held back a moment and only sent on when no M key with a job was pressed around them.
    // Verified 2026-11-13 (wired): M1 = previous track (0xB1), M2 = next track (0xB0), M3 = play/pause (0xB3),
    // M4 = mute (0xAD); held, the keyboard repeats them (down/up pairs every 30–300 ms).
    static long lastMJobTicks;
    static readonly long[] mJobHeldSince = new long[4];
    /// <summary>An M key with a job is down now (30 s cap, in case a release report is lost).</summary>
    static bool MJobHeld(long now)
    {
        for (int i = 0; i < 4; i++)
        {
            long t = Interlocked.Read(ref mJobHeldSince[i]);
            if (t != 0 && now - t < TimeSpan.TicksPerSecond * 30) return true;
        }
        return false;
    }
    static bool MKeysTakeOver()
    {
        var s = cfg;
        if (!s.MacrosEnabled || DateTime.UtcNow < macrosPausedUntil || DateTime.UtcNow < learnUntil) return false;
        string a;
        for (int i = 0; i < 4; i++) if (s.Keys.TryGetValue(SPECIAL_NAMES[i], out a) && !IsOwn(a)) return true;
        return false;
    }
    /// <summary>"own" = an M key keeps the keyboard's own media function (previous / next / play-pause / mute).</summary>
    static bool IsOwn(string action) { return action.Trim().Equals("own", StringComparison.OrdinalIgnoreCase); }

    static bool WheelTakesOver()
    {
        var s = cfg;
        return WheelModeNow() != "volume" && s.MacrosEnabled && DateTime.UtcNow >= macrosPausedUntil && DateTime.UtcNow >= learnUntil;
    }

    static readonly string[] WHEEL_TEXT = { "volume", "Volume", "scroll", "Scroll", "hscroll", "Sideways scroll", "zoom", "Zoom",
                                            "brightness", "Screen brightness", "macros", "Shortcuts" };
    static string WheelText(string mode)
    {
        for (int i = 0; i < WHEEL_TEXT.Length; i += 2) if (WHEEL_TEXT[i] == mode) return WHEEL_TEXT[i + 1];
        return mode;
    }

    /// <summary>A "wheel:..." macro: cycle | hold (down/up) | one of the modes (pick it directly).</summary>
    static void WheelAction(string arg, bool down)
    {
        var s = cfg;
        arg = arg.Trim().ToLowerInvariant();
        if (arg == "hold")
        {
            if (wheelHeld == down) return;
            wheelHeld = down;
            if (s.WheelHint) ShowHint(down ? "Wheel: " + WheelText(s.WheelHold) + " (held)" : "Wheel: " + WheelText(WheelModeNow()));
            return;
        }
        if (!down) return;
        string next;
        if (arg == "cycle" || arg == "next")
        {
            string cur = WheelModeNow();
            int i = Array.IndexOf(s.WheelCycle, cur);
            next = s.WheelCycle[(i + 1) % s.WheelCycle.Length];
        }
        else if (IsWheelMode(arg)) next = arg;
        else return;
        wheelPickedFor = s.Slot + "|" + s.RuleExe;
        wheelPicked = next;
        Log("Wheel mode -> " + next);
        if (s.WheelHint) ShowHint("Wheel: " + WheelText(next));
    }

    /// <summary>A wheel action from a key whose release isn't seen: "hold" switches on and off with each press.</summary>
    static void WheelPress(string arg)
    {
        WheelAction(arg, arg.Trim().ToLowerInvariant() != "hold" || !wheelHeld);
    }

    static void WheelTurn(bool up)
    {
        if (!WheelTakesOver()) return;
        string mode = WheelModeNow();
        if (mode == "scroll") MouseWheel(up ? 120 : -120, false);
        else if (mode == "hscroll") MouseWheel(up ? -120 : 120, false, true);    // up = left, like Shift + mouse wheel
        else if (mode == "zoom") MouseWheel(up ? 120 : -120, true);
        else if (mode == "brightness") Brightness(up ? 10 : -10);
        else if (mode == "macros")
        {
            string action;
            if (cfg.Keys.TryGetValue(up ? "WheelUp" : "WheelDown", out action)) { string a = action.Trim(); ThreadPool.QueueUserWorkItem(_ => RunAction(a)); }
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    struct MOUSE_INPUT { public uint type, pad0; public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr extra; }
    [DllImport("user32.dll", EntryPoint = "SendInput")] static extern uint SendMouse(uint n, MOUSE_INPUT[] inputs, int size);

    static void MouseWheel(int delta, bool ctrl, bool sideways = false)
    {
        if (ctrl) SendVk(0x11, false);
        // 0x0800 = MOUSEEVENTF_WHEEL, 0x1000 = MOUSEEVENTF_HWHEEL (positive = right)
        SendMouse(1, new[] { new MOUSE_INPUT { type = 0, mouseData = unchecked((uint)delta), dwFlags = sideways ? 0x1000u : 0x0800u, extra = (IntPtr)INJECT_MARK } }, Marshal.SizeOf(typeof(MOUSE_INPUT)));
        if (ctrl) SendVk(0x11, true);
    }

    // ---- small on-screen note near the mouse (wheel mode changes) ----------------------------------------
    static PowerWindow uiWindow;                        // the bridge's hidden window: its thread shows the note

    static void ShowHint(string text)
    {
        var w = uiWindow;
        if (w == null || !w.IsHandleCreated) return;
        try { w.BeginInvoke(new Action(() => HintForm.Show(text))); } catch (InvalidOperationException) { }
    }

    class HintForm : Form
    {
        static HintForm one;
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 1300 };
        readonly Label label = new Label { AutoSize = true, ForeColor = System.Drawing.Color.White, Padding = new Padding(10, 6, 10, 6),
                                           Font = new System.Drawing.Font("Segoe UI", 10f) };
        HintForm()
        {
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual;
            BackColor = System.Drawing.Color.FromArgb(32, 32, 32); AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Controls.Add(label);
            timer.Tick += (a, b) => { timer.Stop(); Hide(); };
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            // tool window, never takes focus, clicks go through
            get { var p = base.CreateParams; p.ExStyle |= 0x80 | 0x08000000 | 0x20 | 0x08; return p; }
        }
        public static void Show(string text)
        {
            if (one == null || one.IsDisposed) one = new HintForm();
            one.label.Text = text;
            var c = Cursor.Position;
            one.Location = new System.Drawing.Point(c.X + 18, c.Y + 18);
            if (!one.Visible) one.Show();
            one.timer.Stop(); one.timer.Start();
        }
    }

    // brightness over DDC/CI (dxva2, no admin) on the monitor under the mouse; steps are added up and sent by one
    // worker because a DDC call takes ~50 ms. UNVERIFIED on a real monitor (the test PC's monitor wasn't tried).
    [StructLayout(LayoutKind.Sequential)] struct POINT { public int x, y; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct PHYSICAL_MONITOR { public IntPtr h; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string desc; }
    [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(POINT p, uint flags);
    [DllImport("dxva2.dll")] static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr mon, out uint n);
    [DllImport("dxva2.dll")] static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr mon, uint n, [Out] PHYSICAL_MONITOR[] arr);
    [DllImport("dxva2.dll")] static extern bool DestroyPhysicalMonitors(uint n, PHYSICAL_MONITOR[] arr);
    [DllImport("dxva2.dll")] static extern bool GetMonitorBrightness(IntPtr h, out uint min, out uint cur, out uint max);
    [DllImport("dxva2.dll")] static extern bool SetMonitorBrightness(IntPtr h, uint value);
    static int brightnessPending, brightnessBusy;

    static void Brightness(int step)
    {
        Interlocked.Add(ref brightnessPending, step);
        if (Interlocked.Exchange(ref brightnessBusy, 1) == 1) return;          // the worker picks the steps up
        ThreadPool.QueueUserWorkItem(_ =>
        {
            try
            {
                int d;
                while ((d = Interlocked.Exchange(ref brightnessPending, 0)) != 0)
                {
                    POINT p; GetCursorPos(out p);
                    IntPtr mon = MonitorFromPoint(p, 2);
                    uint n;
                    if (!GetNumberOfPhysicalMonitorsFromHMONITOR(mon, out n) || n == 0) { Log("Brightness: monitor not reachable over DDC/CI"); break; }
                    var arr = new PHYSICAL_MONITOR[n];
                    if (!GetPhysicalMonitorsFromHMONITOR(mon, n, arr)) break;
                    try
                    {
                        foreach (var m in arr)
                        {
                            uint min, cur, max;
                            if (!GetMonitorBrightness(m.h, out min, out cur, out max)) { Log("Brightness: the monitor doesn't answer (DDC/CI off?)"); continue; }
                            int range = (int)(max - min);
                            int v = (int)cur + d * Math.Max(1, range) / 100;
                            SetMonitorBrightness(m.h, (uint)Math.Max((int)min, Math.Min((int)max, v)));
                        }
                    }
                    finally { DestroyPhysicalMonitors(n, arr); }
                }
            }
            catch (Exception e) { Log("Brightness failed: " + e.Message); }
            finally { Interlocked.Exchange(ref brightnessBusy, 0); }
        });
    }

    /// <summary>Runs the macro of M1-M4 / a wheel action; false when it has none (or macros are off/paused).</summary>
    static bool RunSpecial(string name)
    {
        CountSpecial(name);
        var s = cfg;
        string action;
        if (!s.MacrosEnabled || DateTime.UtcNow < macrosPausedUntil || DateTime.UtcNow < learnUntil || !s.Keys.TryGetValue(name, out action)) return false;
        string a = action.Trim();
        if (IsOwn(a)) return false;                       // the keyboard's own media function goes through
        if (a.StartsWith("wheel:", StringComparison.OrdinalIgnoreCase)) { WheelPress(a.Substring(6)); return true; }   // no release seen here: hold toggles
        ThreadPool.QueueUserWorkItem(_ => RunAction(a));
        return true;
    }

    // presses of M1-M4 / the wheel since the bridge started: only these keys, only a number, for the app's keyboard check
    static readonly int[] specialCount = new int[8];
    static void CountSpecial(string name)
    {
        int i = Array.IndexOf(SPECIAL_NAMES, name);
        if (i >= 0) Interlocked.Increment(ref specialCount[i]);
    }

    static string KeysReply()
    {
        var parts = new List<string>();
        for (int i = 0; i < SPECIAL_NAMES.Length; i++) parts.Add(SPECIAL_NAMES[i] + ":" + specialCount[i]);
        var fn = new List<string>();
        for (int i = 0; i < 6; i++) fn.Add(fnCount[i].ToString());
        return "KEYS profile=" + activeProfile + " slot=" + cfg.Slot + " control=" + (onboardMode ? "onboard" : "app") +
               " counts=" + string.Join(",", parts.ToArray()) + " fn=" + string.Join(",", fn.ToArray()) + " wheel=" + cfg.WheelMode;
    }

    static string LearnCommand(string req)
    {
        // LEARN ON (60 s, renewed by GET) | LEARN GET | LEARN OFF. Macros are paused meanwhile.
        if (req == "LEARN ON") { lock (learned) { learned.Clear(); learnCount = 0; } learnUntil = DateTime.UtcNow.AddSeconds(60); return "LEARN ok"; }
        if (req == "LEARN OFF") { learnUntil = DateTime.MinValue; lock (learned) learned.Clear(); return "LEARN ok"; }
        if (req == "LEARN GET")
        {
            if (learnUntil == DateTime.MinValue) return "LEARN off";
            learnUntil = DateTime.UtcNow.AddSeconds(60);
            lock (learned) return "LEARN n=" + learnCount + " profile=" + activeProfile + " ev=" + string.Join(",", learned.ToArray());
        }
        return "LEARN error=unknown";
    }

    static void QueryBattery()
    {
        try { HidWrite(new byte[] { 0x00, 0x12, 0x01 }); HidWrite(new byte[] { 0x00, 0x12, 0x02 }); queryFailed = null; }
        catch (IOException e) { LogQueryFailure("Battery query", e); }
    }

    // Status queries run every few seconds: log a failure once, not every time (a lost keyboard shows up in the frame
    // writes, which reconnect). Cleared by the next query that works.
    static string queryFailed;
    static void LogQueryFailure(string what, IOException e)
    {
        string msg = what + " failed: " + e.Message;
        if (msg == queryFailed) return;
        queryFailed = msg; Log(msg);
    }

    // Keyboard settings (verified against ASUS's own code and read back with 12 01 / 12 02):
    // keyboard_sleep: 1,2,3,5,10 minutes or never (51 38). power_saving: off | leds_off | dim (51 39).
    // battery indicator: battery | lighting (51 0A: 1 shows the battery, 0 follows the lighting). "default" = leave alone.
    static string appliedPower = "";
    static DateTime powerAppliedAt = DateTime.MinValue;
    static void ApplyPower()
    {
        var s = cfg;
        bool awake = FocusAwake();
        string sig = s.KbSleep + "|" + s.PowerSaving + "|" + s.Indicator + "|" + noBattery + "|" + s.Control + "|" + awake;
        if (sig == appliedPower || ctrl == null) return;
        try
        {
            // v1.9.7: keyboard_sleep is our own timer (lights off after n minutes, see SleepLimit); the keyboard itself is
            // always set to its shortest time, 1 min (code 0), so it really sleeps 1 min after our lights went off.
            // Never = FF. The keyboard only knows 0-4 and FF; any other code is stored as FF (verified 2026-11-19).
            // Onboard-memory mode: we send nothing, so there the keyboard's own timer does the job with the chosen time.
            byte code = s.KbSleep == "never" ? (byte)0xFF : (byte)0x00;
            // v1.9.8 (user): while focus mode is on the keyboard never sleeps (FF), back to the normal code afterwards
            if (s.Control == "onboard" && !awake) { var real = new Dictionary<string, byte> { { "1", 0 }, { "2", 1 }, { "3", 2 }, { "default", 2 }, { "5", 3 }, { "10", 4 } }; byte rc; if (real.TryGetValue(s.KbSleep, out rc)) code = rc; }
            if (awake) code = 0xFF;
            focusAwakeApplied = awake;
            HidWrite(new byte[] { 0x00, 0x51, 0x38, 0x00, 0x00, code });
            var saveCodes = new Dictionary<string, byte> { { "off", 0x00 }, { "leds_off", 0x01 }, { "dim", 0x02 } };
            if (saveCodes.TryGetValue(s.PowerSaving, out code)) HidWrite(new byte[] { 0x00, 0x51, 0x39, 0x00, 0x00, code });
            if (s.Indicator == "battery" || s.Indicator == "lighting" || s.Indicator == "levels" || s.Indicator == "off" || s.Indicator == "lighting_levels")   // v1.9.6: off = we keep the bars dark
                HidWrite(new byte[] { 0x00, 0x51, 0x0A, 0x00, 0x00, (byte)(s.Indicator == "battery" && !noBattery ? 1 : 0) });   // v1.9.5: no battery -> never the keyboard's own charge display
            appliedPower = sig; powerAppliedAt = DateTime.UtcNow;
            Log("Keyboard settings applied: sleep=" + (awake ? "never (focus mode)" : s.KbSleep) + " saving=" + s.PowerSaving + " indicator=" + s.Indicator);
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
    static DateTime onboardShowUntil;
    static DateTime releasedUntil = DateTime.MinValue;
    // v1.9.4 focus timer (Pomodoro): the app runs the timer and sends FOCUS <phase> <left s> <total s> <paused> every few
    // seconds; the bridge draws the F-row countdown on top of the lighting (gone 15 s after the last FOCUS). FLASH <target>
    // <RRGGBB> flashes a light three times (target: esc | logo | bars | frow | all).
    // State (user, 2026-11-18): 0 running, 1 paused (v1.9.9: a spot sweeps over the lit keys and back), 2 ready = focus mode on but
    // nothing started (v1.9.9: all 12 keys breathe in the next phase's colour). The colour comes from the app.
    static string focusPhase = ""; static double focusLeft, focusTotal; static int focusState;
    static byte[] focusColor = { 255, 24, 24 };
    static byte[] focusSpent = { 0, 0, 0 };                // v1.9.5: used-up keys; null = the normal lighting shows through
    static DateTime focusStamp, focusUntil;
    // v1.9.8 (user, 2026-11-20): focus mode on = the keyboard never sleeps. The app sends FOCUS ... (F-row on) or
    // FOCUS AWAKE (F-row off) every second while focus mode is on; 15 s without one = focus mode is over.
    static DateTime focusAwakeUntil = DateTime.MinValue;
    static bool focusAwakeApplied;
    static bool FocusAwake() { return DateTime.UtcNow < focusAwakeUntil; }
    // presses of a "focus:" key job, read by the app. "stop" = focus mode off, "mode" = focus mode on / off.
    static readonly string[] FOCUS_JOBS = { "toggle", "skip", "stop", "break", "long", "focus", "mode" };
    static readonly int[] focusPresses = new int[7];
    // numpad keys (M1-M4) with a focus job: a tap runs the job on release; two of them pressed together = focus mode
    // on / off and neither runs its own job (v1.9.5, user: replaces "hold M1 1 s")
    static readonly long[] focusKeyDown = new long[4];      // 0 up, >0 down since (ticks), -1 used up by a chord

    static void CountFocus(string job)
    {
        job = job.Trim().ToLowerInvariant();
        if (job == "off") job = "stop";
        int j = Array.IndexOf(FOCUS_JOBS, job);
        Interlocked.Increment(ref focusPresses[j < 0 ? 0 : j]);
    }

    static void FocusKeyEdge(int i, string job, bool down)
    {
        if (i < 0 || i >= 4) { if (down) CountFocus(job); return; }
        if (down)
        {
            if (Interlocked.Read(ref focusKeyDown[i]) != 0) return;            // the keyboard's repeats while held
            bool chord = false;
            for (int j = 0; j < 4; j++)
                if (j != i && Interlocked.Read(ref focusKeyDown[j]) > 0) { Interlocked.Exchange(ref focusKeyDown[j], -1); chord = true; }
            if (chord) { Interlocked.Exchange(ref focusKeyDown[i], -1); CountFocus("mode"); }
            else Interlocked.Exchange(ref focusKeyDown[i], DateTime.UtcNow.Ticks);
        }
        else
        {
            long t = Interlocked.Exchange(ref focusKeyDown[i], 0);
            if (t > 0) CountFocus(job);                     // a tap (-1 = part of a chord, already handled)
        }
    }
    static string flashTarget = ""; static byte[] flashColor; static DateTime flashStart;       // v1.9.4: RELEASE 1 = keyboard closed for ASUS's firmware updater                    // the app renews SHOW while its Onboard page is open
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
            try { SwitchProfileTo(n); }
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
                onboardShow = on; dirty = true; resendFrame = true;
                // per-key colours keep the keyboard in software mode, and a profile switch alone doesn't end it. Any
                // effect command does (SignalRGB hands the keyboard back the same way); it is not saved, and re-selecting
                // the active profile then reloads the profile's saved effect.
                if (on) HandBack();
                Log(on ? "Showing the onboard lighting (our lighting paused)" : "Our lighting resumed");
            }
            return "ONBOARD ok";
        }
        return "ONBOARD error=unknown";
    }

    /// <summary>Gives the lighting back to the keyboard's onboard memory. Per-key colours keep the keyboard in software
    /// mode, and a profile switch alone doesn't end it. Any effect command does (SignalRGB hands the keyboard back the
    /// same way); it is not saved, and re-selecting the active profile then reloads the profile's saved effect.</summary>
    // v1.9.6 (user: "the active profile sometimes turns back to the old one, and lags"): the keyboard's first status
    // reply after a switch can still name the old profile, and over the dongle a reply can be lost; the next query came
    // seconds later, so the app (2 s guard) switched back. Now the switch takes effect here at once (lighting follows
    // without waiting for the reply), replies naming another profile are ignored for 2.5 s, and the keyboard is asked
    // again a few times; after that window whatever the keyboard reports wins.
    // Seen in the UI test 2026-11-19: 3 switches 150 ms apart (3, 4, 3) over the dongle - the keyboard took 4 but
    // dropped the last 3 (it is still loading the previous profile), so it ended on 4. Now an unconfirmed switch is
    // sent again (twice at most) while the keyboard still names another profile.
    static volatile int switchTarget = -1, rawProfile = -1;
    static long switchUntilTicks;
    static int switchSerial;
    static void SwitchProfileTo(int n)
    {
        HidWrite(new byte[] { 0x00, 0x51, 0x00, 0x00, 0x00, (byte)n });
        Interlocked.Exchange(ref switchUntilTicks, DateTime.UtcNow.AddSeconds(2.5).Ticks);
        switchTarget = n;
        int serial = Interlocked.Increment(ref switchSerial);
        if (activeProfile != n) { activeProfile = n; Wake(); }
        HidWrite(new byte[] { 0x00, 0x12 });
        ThreadPool.QueueUserWorkItem(_ =>
        {
            for (int attempt = 0; attempt < 3; attempt++)
            {
                Thread.Sleep(450);
                if (switchTarget != n || switchSerial != serial) return;        // confirmed, or a newer switch took over
                try { HidWrite(new byte[] { 0x00, 0x12 }); } catch (IOException) { }
                Thread.Sleep(300);
                if (switchTarget != n || switchSerial != serial) return;
                if (attempt == 2) return;                                         // the window ends; the keyboard's word wins
                try
                {
                    HidWrite(new byte[] { 0x00, 0x51, 0x00, 0x00, 0x00, (byte)n });
                    Interlocked.Exchange(ref switchUntilTicks, DateTime.UtcNow.AddSeconds(1.5).Ticks);
                    Log("Profile switch to " + n + " sent again (keyboard still reports " + rawProfile + ")");
                }
                catch (IOException) { }
            }
        });
    }

    static bool HandBack()
    {
        if (activeProfile < 1) return false;
        try
        {
            Thread.Sleep(100);
            HidWrite(new byte[] { 0x00, 0x51, 0x2C, 0x00, 0x00, 0xFF, 0x00, 0x00, 0xFF, 0xFF });
            Thread.Sleep(100);
            HidWrite(new byte[] { 0x00, 0x51, 0x00, 0x00, 0x00, (byte)activeProfile });
            return true;
        }
        catch (IOException) { return false; }
    }

    // Onboard-memory mode ([keyboard] control = onboard): Claymore II Control sends no lighting at all; the keyboard shows
    // its stored profiles and switches them itself with Fn + 1..6. Macros and remaps keep working (they aren't lighting).
    static volatile bool onboardMode, handBackPending;

    static bool OpenKeyboard()
    {
        var listen = new List<Tuple<SafeFileHandle, int>>();
        var consumer = new List<Tuple<SafeFileHandle, int>>();
        // v1.9.2 (user): the dongle usually stays plugged in; when the USB cable is in too, the cable wins. Only the
        // interfaces of one device are opened (both at once mixed the dongle's replies into the cable's, e.g. onboard memory).
        var paths = new List<string>(HidPaths());
        string want = "pid_" + (WiredPresent(paths) ? "1934" : "196b");
        foreach (string path in paths)
        {
            string p = path.ToLowerInvariant();
            if (!p.Contains("vid_0b05") || !p.Contains(want)) continue;
            HIDP_CAPS caps;
            var h = OpenHid(path, out caps);
            if (h == null)
            {
                // the consumer-control collection (volume keys = the numpad wheel) only opens for reading
                var ch = CreateFile(path, 0x80000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
                IntPtr cpp; var cc = new HIDP_CAPS();
                if (!ch.IsInvalid && HidD_GetPreparsedData(ch, out cpp)) { HidP_GetCaps(cpp, ref cc); HidD_FreePreparsedData(cpp); }
                if (!ch.IsInvalid && cc.UsagePage == 0x0C && cc.InputReportByteLength > 0) consumer.Add(Tuple.Create(ch, (int)cc.InputReportByteLength));
                else ch.Dispose();
                continue;
            }
            if (caps.UsagePage == 0xFF00 && caps.Usage == 1 && caps.OutputReportByteLength >= 65 && ctrl == null)
            {
                ctrl = h; reportLen = caps.OutputReportByteLength;
                usbKind = path.IndexOf("pid_196b", StringComparison.OrdinalIgnoreCase) >= 0 ? "dongle" : "wired";   // v1.9.1: for the bug-report summary
                Log("Opened Claymore II: " + path);
                HIDP_CAPS c2; var rh = OpenHid(path, out c2);
                if (rh != null) listen.Add(Tuple.Create(rh, (int)caps.InputReportByteLength));
            }
            else if (caps.UsagePage == 0xFFC0 && caps.InputReportByteLength > 0) listen.Add(Tuple.Create(h, (int)caps.InputReportByteLength));
            else if (caps.UsagePage == 0x0C && caps.InputReportByteLength > 0) consumer.Add(Tuple.Create(h, (int)caps.InputReportByteLength));
            else h.Dispose();
        }
        if (ctrl == null) { foreach (var l in listen) l.Item1.Dispose(); foreach (var l in consumer) l.Item1.Dispose(); return false; }
        foreach (var l in listen) { readers.Add(l.Item1); var th = new Thread(Reader); th.IsBackground = true; th.Start(l); }
        foreach (var l in consumer) { readers.Add(l.Item1); var th = new Thread(ConsumerReader); th.IsBackground = true; th.Start(l); }
        if (consumer.Count == 0) Log("Wheel: the keyboard's volume-key interface couldn't be opened");
        QuerySide();
        return true;
    }

    /// <summary>v1.9.2: is the keyboard on the USB cable (0B05:1934)?</summary>
    static bool WiredPresent(IEnumerable<string> paths)
    {
        foreach (string path in paths) { string p = path.ToLowerInvariant(); if (p.Contains("vid_0b05") && p.Contains("pid_1934")) return true; }
        return false;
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
        byte[] buf = data;
        if (data.Length != reportLen)                    // short commands are padded to the report size; frame packets already fit
        {
            buf = new byte[reportLen];
            Array.Copy(data, buf, Math.Min(data.Length, reportLen));
        }
        int w;
        // a suspended keyboard (e.g. after sleep with wake disabled) can block a write forever: never wait long for the lock
        if (!Monitor.TryEnter(writeLock, 500)) throw new IOException("keyboard busy / not responding");
        try
        {
            var h = ctrl;
            if (h == null || !WriteFile(h, buf, buf.Length, out w, IntPtr.Zero)) throw new IOException("HID write failed: " + Marshal.GetLastWin32Error());
            if (data.Length >= 2 && data[1] == 0x12) LinkQuerySent();
        }
        finally { Monitor.Exit(writeLock); }
    }

    // ---- v1.9.6 (user: "ms or rssi or anything which shows dongle connection quality") ----------------------------
    // The keyboard reports no signal strength that we know of, so the bridge measures what it can: how long the
    // keyboard takes to answer a status query (sent every 3 s) and how many of the last 20 got no answer within 1 s.
    static readonly object linkLock = new object();
    static long linkSentTicks; static bool linkPending;
    // v1.9.8 (user: "6 ms and it said weak"): a query only counts as lost once the keyboard has answered since it was
    // opened or woke up (the first queries after a wake / reconnect go unanswered while the radio links up - those
    // made a good link read "weak"), and not during a profile switch (the keyboard drops replies while loading one).
    static bool linkAnswered;
    static DateTime pauseEndedAt = DateTime.MinValue;     // v1.9.8 item 6: when our idle pause ended (for the log line)
    static readonly int[] linkMs = new int[20]; static readonly bool[] linkLost = new bool[20];
    static int linkCount, linkPos;
    static void LinkRecord(bool lost, int ms) { linkLost[linkPos] = lost; linkMs[linkPos] = ms; linkPos = (linkPos + 1) % 20; if (linkCount < 20) linkCount++; }
    static void LinkQuerySent()
    {
        lock (linkLock)
        {
            long now = DateTime.UtcNow.Ticks;
            if (linkPending && now - linkSentTicks < TimeSpan.TicksPerSecond) return;     // still waiting for the last one
            if (linkPending && linkAnswered && now >= Interlocked.Read(ref switchUntilTicks)) LinkRecord(true, 0);
            linkSentTicks = now; linkPending = true;
        }
    }
    static void LinkReplied()
    {
        lock (linkLock)
        {
            if (!linkAnswered && pauseEndedAt != DateTime.MinValue)
            {
                Log("Keyboard answers again " + (DateTime.UtcNow - pauseEndedAt).TotalSeconds.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " s after input came back");
                pauseEndedAt = DateTime.MinValue;
            }
            linkAnswered = true;
            if (!linkPending) return;
            linkPending = false;
            LinkRecord(false, (int)((DateTime.UtcNow.Ticks - linkSentTicks) / TimeSpan.TicksPerMillisecond));
        }
    }
    static void LinkReset() { lock (linkLock) { linkPending = false; linkCount = 0; linkPos = 0; linkAnswered = false; pauseEndedAt = DateTime.MinValue; } }
    /// <summary>v1.9.8: the keyboard may have slept (our idle pause ended): wait for its first answer before counting losses.</summary>
    static void LinkAfterSleep() { lock (linkLock) { linkPending = false; linkAnswered = false; pauseEndedAt = DateTime.UtcNow; } }
    /// <summary>"link_ms=<median of answered> link_lost=<% of the last n> link_n=<n>".</summary>
    static string LinkStatus()
    {
        lock (linkLock)
        {
            var ms = new List<int>(); int lost = 0;
            for (int i = 0; i < linkCount; i++) { if (linkLost[i]) lost++; else ms.Add(linkMs[i]); }
            ms.Sort();
            return " link_ms=" + (ms.Count > 0 ? ms[ms.Count / 2] : -1) + " link_lost=" + (linkCount > 0 ? lost * 100 / linkCount : -1) + " link_n=" + linkCount;
        }
    }

    // Runs a keyboard operation with a time limit, on one long-lived I/O thread (it used to start a thread per call,
    // i.e. per frame). A call that hangs is left behind: it finishes when the device comes back or disappears, and
    // while it is still stuck no new operation is started. Only the worker loop calls this.
    static Thread ioThread;
    static readonly AutoResetEvent ioGo = new AutoResetEvent(false);
    static readonly ManualResetEvent ioDone = new ManualResetEvent(true);
    static Action ioJob;
    static Exception ioError;
    static bool ioStuck, reportedStuck;
    static void IoLoop()
    {
        while (true)
        {
            ioGo.WaitOne();
            try { ioJob(); } catch (Exception e) { ioError = e; }
            ioDone.Set();
        }
    }
    static bool TimedIo(Action a, int ms, string what)
    {
        if (ioStuck)
        {
            if (!ioDone.WaitOne(0)) return false;
            ioStuck = false; Log("Keyboard responded again");
        }
        if (ioThread == null) { ioThread = new Thread(IoLoop) { IsBackground = true, Name = "keyboard I/O" }; ioThread.Start(); }
        ioError = null; ioJob = a;
        ioDone.Reset(); ioGo.Set();
        if (!ioDone.WaitOne(ms))
        {
            ioStuck = true;
            if (!reportedStuck) { reportedStuck = true; Log("Keyboard not responding (" + what + "); waiting for it to come back (replug if it stays dark)"); }
            return false;
        }
        reportedStuck = false;
        Exception err = ioError;
        if (err is IOException) throw (IOException)err;
        if (err != null) throw new IOException(err.Message);
        return true;
    }
    // the frame the I/O thread sends: one delegate for every frame instead of a new closure each time
    static byte[] ioFrame;
    static readonly Action sendFrameJob = () => SendKeys(ioFrame);

    static void QuerySide() { try { HidWrite(new byte[] { 0x00, 0x12 }); } catch (IOException e) { LogQueryFailure("Numpad side query", e); } }

    // colours: one RGB triple per key, in table order
    static void SendKeys(byte[] keyRgb)
    {
        int[] keys = side == "left" ? KEYS_LEFT : KEYS_RIGHT;
        byte[] data = frameData;                         // reused: frames are only sent from the keyboard I/O thread
        for (int i = 0; i < data.Length; i++) data[i] = 0xFF;
        for (int i = 0; i < keys.Length; i++)
        {
            data[i * 4] = (byte)keys[i];
            data[i * 4 + 1] = keyRgb[i * 3]; data[i * 4 + 2] = keyRgb[i * 3 + 1]; data[i * 4 + 3] = keyRgb[i * 3 + 2];
        }
        // indicator bars (see BARS above): the finder test, the stored ids, or the found defaults. When the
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
            if (guess) ids = IND_FOUND;
            for (int j = 0; j < ids.Length && slot < FRAME_SLOTS; j++, slot++)
            {
                // ids are in left-to-right order, one per bar
                int bar = ids.Length == 1 ? 0 : (int)Math.Round(j * (BARS - 1) / (double)(ids.Length - 1));
                int src = (keys.Length + Math.Max(0, Math.Min(BARS - 1, bar))) * 3;
                data[slot * 4] = (byte)ids[j];
                data[slot * 4 + 1] = keyRgb[src]; data[slot * 4 + 2] = keyRgb[src + 1]; data[slot * 4 + 3] = keyRgb[src + 2];
            }
        }
        // The 8 packets of a frame go out as one unit: a command from another thread (profile switch, onboard sync,
        // status query) waits for the frame to finish instead of landing in the middle of it.
        if (framePkt == null || framePkt.Length != Math.Max(65, reportLen)) framePkt = new byte[Math.Max(65, reportLen)];
        byte[] pkt = framePkt;
        if (!Monitor.TryEnter(writeLock, 500)) throw new IOException("keyboard busy / not responding");
        try
        {
            for (int n = 0; n < 8; n++)
            {
                pkt[1] = 0xC0; pkt[2] = 0x81; pkt[3] = (byte)(0x90 - 0x0F * n);
                Array.Copy(data, n * 60, pkt, 5, 60);
                HidWrite(pkt);
            }
        }
        finally { Monitor.Exit(writeLock); }
    }
    static readonly byte[] frameData = new byte[480];
    static byte[] framePkt;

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
        public string Indicator = "default";       // battery indicator: default | battery | lighting | levels (v1.6: the bridge draws the bars per level)
        public int[] BarSteps = { 75, 50, 25 };    // v1.9.6 (user): [battery] bar_steps = 4 bars above the 1st %, 3 above the 2nd, 2 above the 3rd
        public byte[][] BarColors = { new byte[] { 0x3D, 0xDC, 0x84 }, new byte[] { 0x3D, 0xDC, 0x84 }, new byte[] { 0xF5, 0xB9, 0x42 }, new byte[] { 0xFF, 0x4D, 0x4D } };   // [battery] bar_colors: 4 bars, 3, 2, 1
        public string Look = "";                    // [profile] look in the profile file (v1.6): Profiles\<look>.ini holds the lighting
        public bool LocksOn;                        // [locks] on (in the look): Caps / Num / Scroll Lock lit while on, beats every layer
        public byte[] LockColor = { 0xFF, 0xFF, 0xFF };
        public int[] IndicatorLeds;                 // LED ids of the indicator bars, left to right (null = IND_FOUND)
        public Dictionary<int, byte[]> Fixed = new Dictionary<int, byte[]>();   // key index -> permanent colour ([fixed])
        public string MacroSet = "Default";         // [macros] set: Default = [keys] here, else Macros\<name>.ini
        public string Control = "app";              // app (Claymore II Control draws the lighting) | onboard (onboard memory only)
        public string FollowIdle = "hold";          // OpenRGB mode while OpenRGB sends nothing: hold | effect
        public string RuleExe = "";                 // program whose app rule is active right now ("" = none)
        public Dictionary<string, string> Keys = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public bool MacrosEnabled = true;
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
                if (line[0] == '[') { string exe = line.Trim('[', ']').Trim().ToLowerInvariant(); cur = null; if (exe.Length > 0) d[exe] = cur = new AppRule(); continue; }
                int eq = line.IndexOf('='); if (eq < 0 || cur == null) continue;
                string k = line.Substring(0, eq).Trim().ToLowerInvariant(), v = line.Substring(eq + 1).Trim();
                if (k == "profile") cur.Profile = v; else if (k == "macros") cur.Macros = v;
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

    /// <summary>A look's [battery] own = true: its battery lights replace the PC-wide ones.</summary>
    static bool LookHasOwnBattery(string path)
    {
        string section = "";
        foreach (string raw in File.ReadAllLines(path))
        {
            string line = raw.Trim();
            if (line.StartsWith("[")) { section = line.Trim('[', ']').Trim().ToLowerInvariant(); continue; }
            if (section == "battery" && line.Replace(" ", "").Equals("own=true", StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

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
            string legacyProf = rule != null && rule.Slot == 0 && !rule.Own && rule.Profile.Length > 0 ? Path.Combine(dir, "Profiles", rule.Profile + ".ini") : null;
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
                if (pvLook != null && File.Exists(Path.Combine(dir, "Profiles", pvLook + ".ini"))) s.Look = pvLook;   // v1.9.6 preview
                // v1.6: the profile names its look; the look file holds all lighting (and its own fixed keys)
                // A named look that is missing (e.g. for a moment while a backup is restored) stays in the signature: its
                // stamp changes when the file comes back, so the bridge reloads then (v1.7 fix: it used to drop the path
                // and ignore the look until another file changed). Meanwhile the profile's own old lighting is used.
                string lookPath = s.Look.Length > 0 ? Path.Combine(dir, "Profiles", s.Look + ".ini") : null;
                if (lookPath != lastLookPath) { lastLookPath = lookPath; if (pass < 3) continue; }   // look changed: redo with it in the signature
                if (lookPath != null && File.Exists(lookPath)) { s.Fixed.Clear(); ParseIni(lookPath, s, 4); }   // v1.9.6 (user): battery lights are per profile, never from the look
                else if (lookPath != null && lookPath != loggedMissingLook) { loggedMissingLook = lookPath; Log("Look \"" + s.Look + "\" not found; using the profile's own lighting until it is back"); }
                if (lookPath != null && File.Exists(lookPath)) loggedMissingLook = null;
                if (legacyProf != null) ParseIni(legacyProf, s, 1);
                if (rule != null && rule.Slot == 0 && !rule.Own && rule.Macros.Length > 0) s.MacroSet = rule.Macros;
                string setPath = IsDefaultSet(s.MacroSet) ? null : Path.Combine(dir, "Macros", s.MacroSet + ".ini");
                if (setPath != lastSetPath) { lastSetPath = setPath; if (pass < 3) continue; }   // the set changed: redo with its file in the signature
                if (setPath != null) { s.Keys.Clear(); ParseIni(setPath, s, 2); }
                s.RuleExe = rule != null ? exe : "";
                s.Slot = slotPath != null || gamePath != null ? slot : 0;
                s.BuildSpecial();
                appliedSig = sig;
                cfg = s;
                dirty = true; resendFrame = true;
                lastBridgeActivity = DateTime.UtcNow;            // a settings change counts as activity (idle pause)
                Log("Settings loaded: profile=" + s.Slot + " base=" + s.Base + " effect=" + s.Effect + " macros=" + s.MacroSet);
                if (s.RuleExe != loggedRule)
                {
                    loggedRule = s.RuleExe;
                    Log(rule == null ? "App rule ended (normal settings)" : "App rule -> " + exe + (rule.Own ? " (own game profile" + (gamePath == null ? ", file missing" : "") + ")" : rule.Slot > 0 ? " (profile " + rule.Slot + ")" :
                        " (look " + (rule.Profile.Length > 0 ? rule.Profile : "-") + ", macros " + (rule.Macros.Length > 0 ? rule.Macros : "-") + ")"));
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
                if (mode == 2 && section != "keys") continue;
                if (section == "profile") { if (k == "look" && mode == 3) s.Look = v; continue; }
                bool lighting = (section == "effect" && k != "fps") || section == "ripple" || (section == "keyboard" && (k == "base" || k == "base_color" || k == "fixed_brightness"));
                if (mode >= 4)
                {
                    // a look: lighting, its fixed keys and lock-key lights; battery lights only when it has its own (mode 5)
                    bool batteryLights = mode == 5 && section == "battery" && (k == "gauge" || k == "low" || k == "indicator" || k == "bar_colors" || k == "bar_steps");
                    if (!lighting && section != "fixed" && section != "locks" && !batteryLights) continue;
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
                if (mode == 3 && !lighting && !(section == "macros" && k == "set") && section != "wheel" && !(section == "battery" && (k == "indicator" || k == "gauge" || k == "low" || k == "bar_colors" || k == "bar_steps"))) continue;   // v1.9.6: all battery lights per profile   // v1.9.3: indicator per profile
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

    // ---- ripple renderer --------------------------------------------------------------------
    struct Ripple { public double X, Y; public DateTime T; }
    static readonly List<Ripple> ripples = new List<Ripple>();
    static readonly object rippleLock = new object();
    static volatile bool blackout, dirty = true;
    static volatile bool loopAnimating;                 // the worker loop is sending frames at the effect's rate
    static byte[] lastGrid;              // last OpenRGB frame (follow mode)
    static DateTime lastGridTime = DateTime.MinValue;

    // properties, not fields: KEY_NAMES is declared further down and static fields initialise in source order
    // (looked up once, on first use: both are read for every key press)
    static int isoHash = -2, ansiBackslash = -2;
    static int ISO_HASH { get { if (isoHash == -2) isoHash = Array.IndexOf(KEY_NAMES, "IsoHash"); return isoHash; } }
    static int ANSI_BACKSLASH { get { if (ansiBackslash == -2) ansiBackslash = Array.IndexOf(KEY_NAMES, "Backslash"); return ansiBackslash; } }
    static int[] scanIndex;                              // scan code -> key index (-1 = not on the key table)

    /// <summary>Key index for a scan code. On ISO boards scan 0x2B is the key next to Enter, not the ANSI backslash.</summary>
    static int KeyIndex(int scan)
    {
        if (scan == 0x2B && cfg.Iso) return ISO_HASH;
        int[] t = scanIndex;
        if (t == null)
        {
            t = new int[0x200];
            for (int i = 0; i < t.Length; i++) t[i] = -1;
            for (int i = 0; i < SCAN.Length; i++) if (SCAN[i] >= 0 && SCAN[i] < t.Length && t[SCAN[i]] < 0) t[SCAN[i]] = i;
            scanIndex = t;
        }
        return scan >= 0 && scan < t.Length ? t[scan] : -1;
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

    static bool onlyEffectAnimates;                     // the last frame moves only because of the effect (no ripple, no pulse)
    static volatile bool sessionLocked, displayOff;     // from the hidden window's session / display notifications
    // v1.9.6 (user: "the sleep is broken"): in app mode we send a frame at least once a second and ask for the status
    // every 3 s; that probably counts as activity, so the keyboard's own sleep timer (keyboard_sleep) never ran out.
    // UNVERIFIED on the keyboard (desk test G3). Now, when a sleep time is set and nobody has touched the PC for a
    // 10 s (user; was 1 min) (GetLastInputInfo: only the time of the last input, never which key), the bridge stops writing to the
    // keyboard; the first input afterwards resumes at once.
    [StructLayout(LayoutKind.Sequential)] struct LASTINPUTINFO { public uint cbSize; public uint dwTime; }
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUTINFO li);
    static double IdleSeconds()
    {
        var li = new LASTINPUTINFO(); li.cbSize = 8;
        if (!GetLastInputInfo(ref li)) return 0;
        return unchecked((uint)Environment.TickCount - li.dwTime) / 1000.0;
    }
    static bool kbIdlePaused, idleBlackSent;
    static DateTime lastPowerFix = DateTime.MinValue;
    static DateTime lastBridgeActivity = DateTime.UtcNow;   // settings changes and app orders (PREVIEW, FOCUS, ...) also end the idle pause
    // v1.9.7 (user design, 2026-11-19): our own sleep timer. Effects run normally until the chosen time; then one
    // all-black frame (fixed keys, bars, lock lights too) and no more writes. On the dongle the keyboard (set to its
    // shortest sleep, 1 min) really sleeps 1 min later - then only a key wakes it (G3). On the cable it never sleeps
    // (G1), the black frame just stays. Any input brings the lighting back. Seconds, or 0 = never.
    static double SleepLimit()
    {
        string v = usbKind == "wired" ? cfg.CableSleep : cfg.KbSleep;
        if (v == "never" || FocusAwake()) return 0;          // v1.9.8: never while focus mode is on
        if (v == "default" || v == "") return usbKind == "wired" ? 0 : 180;   // ASUS's default is 3 min (GearLink)
        int m; if (!int.TryParse(v, out m) || m <= 0) return 0;
        return Math.Min(m, 240) * 60.0;
    }
    static byte[] frameBuf;
    static readonly List<Ripple> liveRipples = new List<Ripple>();
    static readonly byte[] BLACK = new byte[3];

    static bool Render(DateTime now, out byte[] keyRgb)
    {
        var s = cfg;
        int[] pos = Positions();                         // keys + indicator bars
        int n = pos.Length / 2;
        // one buffer for every frame (the worker loop is the only caller; the frame is sent before the next one is drawn)
        if (frameBuf == null || frameBuf.Length != n * 3) frameBuf = new byte[n * 3];
        keyRgb = frameBuf;
        Array.Clear(keyRgb, 0, keyRgb.Length);
        if (blackout) return false;
        List<Ripple> live = liveRipples;
        lock (rippleLock)
        {
            double maxAge = s.Life + s.Width / s.Speed;
            for (int i = ripples.Count - 1; i >= 0; i--) if ((now - ripples[i].T).TotalSeconds > maxAge) ripples.RemoveAt(i);
            live.Clear(); live.AddRange(ripples);
        }
        // OpenRGB mode: use OpenRGB's last frame; optionally fall back to the built-in effect when it has sent nothing for 5 s
        bool follow = s.BaseId == BASE_FOLLOW;
        bool idle = follow && s.FollowIdle == "effect" && (now - lastGridTime).TotalSeconds > 5;
        byte[] grid = follow && !idle ? lastGrid : null;
        bool effect = s.BaseId == BASE_EFFECT || idle;
        bool ripplesOn = s.RippleId != RIPPLE_OFF, rippleOwnColor = s.RippleId == RIPPLE_COLOR;
        bool heatLeft = false;
        double tsec = (now - startTime).TotalSeconds;
        if (effect && s.FxId == FX_AUDIO) ReadSoundMeter(now, s.EffectSpeed); else DropSoundMeter();
        if (effect && (s.FxId == FX_EQ || s.FxId == FX_BASS)) ReadSpectrum(now, s.EffectSpeed); else DropSpectrum();
        heatFade = 25 / Math.Max(0.1, s.EffectSpeed);       // v1.9.5: speed = how fast typed keys cool down
        for (int i = 0; i < n; i++)
        {
            int x = pos[i * 2], y = pos[i * 2 + 1];
            byte r, g, b;
            double bk = s.Brightness;
            if (grid != null) { int c = (y * GRID_W + x) * 3; r = (byte)(grid[c] * bk); g = (byte)(grid[c + 1] * bk); b = (byte)(grid[c + 2] * bk); }
            else if (s.BaseId == BASE_STATIC) { r = (byte)(s.BaseColor[0] * bk); g = (byte)(s.BaseColor[1] * bk); b = (byte)(s.BaseColor[2] * bk); }
            else if (effect) EffectColor(s, x, y, i, now, tsec, ref heatLeft, out r, out g, out b);
            else { r = g = b = 0; }                 // [keyboard] base = off (v1.9.6): black; per-key colours etc. go on top
            double amt = 0;
            if (ripplesOn)
                for (int q = 0; q < live.Count; q++)
                {
                    Ripple rp = live[q];
                    double t = (now - rp.T).TotalSeconds;
                    double dx = x - rp.X, dy = (y - rp.Y) * 1.15, dist = Math.Sqrt(dx * dx + dy * dy);
                    double ring = 1 - Math.Abs(dist - t * s.Speed) / s.Width;
                    double fade = 1 - t / s.Life;
                    if (ring > 0 && fade > 0) amt = Math.Max(amt, ring * fade * s.Strength);
                }
            if (amt > 0)
            {
                byte rr, rg, rb;
                if (rippleOwnColor) { rr = s.RippleColor[0]; rg = s.RippleColor[1]; rb = s.RippleColor[2]; }
                else Complement(r, g, b, out rr, out rg, out rb);
                double rbk = s.RippleBright;
                rr = (byte)(rr * rbk); rg = (byte)(rg * rbk); rb = (byte)(rb * rbk);
                amt = Math.Min(1, amt);
                r = (byte)(r + (rr - r) * amt); g = (byte)(g + (rg - g) * amt); b = (byte)(b + (rb - b) * amt);
            }
            keyRgb[i * 3] = r; keyRgb[i * 3 + 1] = g; keyRgb[i * 3 + 2] = b;
        }
        bool pulsing = DrawBatteryGauge(keyRgb, s, now);
        DrawBatteryBars(keyRgb, s, n);
        // permanent key colours (the look's fixed keys), then the lock-key lights: nothing draws over those
        double fbk = s.FixedBright;
        foreach (var f in s.Fixed)
            if (f.Key < n) { keyRgb[f.Key * 3] = (byte)(f.Value[0] * fbk); keyRgb[f.Key * 3 + 1] = (byte)(f.Value[1] * fbk); keyRgb[f.Key * 3 + 2] = (byte)(f.Value[2] * fbk); }
        if (s.LocksOn)
        {
            lockState = LockState();
            for (int li = 0; li < 3; li++)
            {
                if ((lockState & (1 << li)) == 0) continue;
                int ki = LOCK_KEYS[li];
                if (ki >= 0 && ki < n) { keyRgb[ki * 3] = s.LockColor[0]; keyRgb[ki * 3 + 1] = s.LockColor[1]; keyRgb[ki * 3 + 2] = s.LockColor[2]; }
            }
        }
        bool focusMoves = DrawFocus(keyRgb, n, now), flashing = DrawFlash(keyRgb, n, now);
        bool effectAnimates = effect && (s.FxId == FX_HEATMAP ? heatLeft : s.FxId != FX_STATIC && s.FxId != FX_GRADIENT);
        onlyEffectAnimates = effectAnimates && live.Count == 0 && !pulsing && !focusMoves && !flashing;
        return live.Count > 0 || pulsing || effectAnimates || focusMoves || flashing;
    }

    // ---- v1.9.4 sound meter effect ---------------------------------------------------------------
    // Reads ONLY the loudness meter of the default speaker / headphone output (IAudioMeterInformation: the same peak
    // value the Windows volume mixer shows). No sound is recorded or captured, the microphone is never opened, and
    // nothing is kept: two numbers (left / right level) live in memory for the next frame. Used only while the
    // "Sound meter" effect is drawn; STATUS reports audio=1 while it is.
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumeratorCom { }
    [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int dataFlow, int stateMask, out IntPtr devices);
        [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice endpoint);
    }
    [Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object iface);
    }
    [Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioMeterInformation
    {
        [PreserveSig] int GetPeakValue(out float peak);
        [PreserveSig] int GetMeteringChannelCount(out int count);
        [PreserveSig] int GetChannelsPeakValues(int count, [Out, MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 0)] float[] peaks);
    }

    static IAudioMeterInformation audioMeter;
    static DateTime audioMeterAt = DateTime.MinValue, audioUsedAt = DateTime.MinValue, audioLastFrame = DateTime.MinValue;
    static double audioL, audioR;
    static readonly float[] audioPeaks = new float[8];

    /// <summary>Updates audioL / audioR (0..1, fast rise, slow fall) from the output's meter. Silent = 0 when there is
    /// no output device. The endpoint is looked up again every 3 s, so a switch to headphones is followed.</summary>
    static void ReadSoundMeter(DateTime now, double speed)
    {
        audioUsedAt = now;
        double dt = audioLastFrame == DateTime.MinValue ? 0.05 : Math.Min(0.5, (now - audioLastFrame).TotalSeconds);
        audioLastFrame = now;
        double l = 0, r = 0;
        try
        {
            if (audioMeter == null || (now - audioMeterAt).TotalSeconds > 3)
            {
                audioMeterAt = now;
                if (audioMeter != null) { Marshal.ReleaseComObject(audioMeter); audioMeter = null; }
                var en = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
                IMMDevice dev;
                if (en.GetDefaultAudioEndpoint(0 /* eRender: output only */, 1 /* eMultimedia */, out dev) == 0 && dev != null)
                {
                    Guid iid = typeof(IAudioMeterInformation).GUID; object o;
                    if (dev.Activate(ref iid, 23 /* CLSCTX_ALL */, IntPtr.Zero, out o) == 0) audioMeter = (IAudioMeterInformation)o;
                    Marshal.ReleaseComObject(dev);
                }
                Marshal.ReleaseComObject(en);
            }
            if (audioMeter != null)
            {
                int ch;
                if (audioMeter.GetMeteringChannelCount(out ch) == 0 && ch >= 2)
                {
                    ch = Math.Min(ch, audioPeaks.Length);
                    if (audioMeter.GetChannelsPeakValues(ch, audioPeaks) == 0) { l = audioPeaks[0]; r = audioPeaks[1]; }
                }
                else { float p; if (audioMeter.GetPeakValue(out p) == 0) l = r = p; }
            }
        }
        catch { audioMeter = null; }
        // a curve so quiet music still moves the lights, then fast rise / slow fall like a VU meter
        l = Math.Pow(Math.Max(0, Math.Min(1, l)), 0.6); r = Math.Pow(Math.Max(0, Math.Min(1, r)), 0.6);
        double fall = Math.Exp(-dt * 2.5 * Math.Max(0.1, speed));      // v1.9.5: speed = how fast the lights fall back
        audioL = Math.Max(l, audioL * fall); audioR = Math.Max(r, audioR * fall);
    }

    /// <summary>True while the sound meter was read in the last 2 s (STATUS audio=1; the app shows a note then).</summary>
    static bool SoundMeterInUse { get { return (DateTime.UtcNow - audioUsedAt).TotalSeconds < 2; } }

    /// <summary>Releases the meter when the effect is no longer drawn.</summary>
    static void DropSoundMeter()
    {
        if (audioMeter == null || SoundMeterInUse) return;
        try { Marshal.ReleaseComObject(audioMeter); } catch { }
        audioMeter = null; audioL = audioR = 0; audioLastFrame = DateTime.MinValue;
    }

    // ---- v1.9.5 music spectrum (EQ bars, bass pulse) ------------------------------------------------
    // User decision 2026-11-19: the music effects listen to what the speakers play (WASAPI loopback on the default
    // OUTPUT device, the way OBS records desktop audio). Never the microphone, nothing is saved or sent: the last
    // 2048 samples live in memory, are turned into 21 band levels each frame and overwritten. Only while the EQ or
    // bass effect is drawn (STATUS audio=1); released 2 s after. No admin. Whether Windows lists this anywhere under
    // privacy settings is UNVERIFIED.
    [Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioClient
    {
        [PreserveSig] int Initialize(int shareMode, int streamFlags, long bufferDuration, long periodicity, IntPtr format, IntPtr sessionGuid);
        [PreserveSig] int GetBufferSize(out uint frames);
        [PreserveSig] int GetStreamLatency(out long latency);
        [PreserveSig] int GetCurrentPadding(out uint padding);
        [PreserveSig] int IsFormatSupported(int shareMode, IntPtr format, out IntPtr closest);
        [PreserveSig] int GetMixFormat(out IntPtr format);
        [PreserveSig] int GetDevicePeriod(out long defPeriod, out long minPeriod);
        [PreserveSig] int Start();
        [PreserveSig] int Stop();
        [PreserveSig] int Reset();
        [PreserveSig] int SetEventHandle(IntPtr handle);
        [PreserveSig] int GetService(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object service);
    }
    [Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioCaptureClient
    {
        [PreserveSig] int GetBuffer(out IntPtr data, out int frames, out int flags, out long devicePos, out long qpcPos);
        [PreserveSig] int ReleaseBuffer(int frames);
        [PreserveSig] int GetNextPacketSize(out int frames);
    }

    const int SPEC_N = 2048;
    static IAudioClient loopClient; static IAudioCaptureClient loopCapture;
    static int loopChannels, loopBits, loopRate; static bool loopFloat;
    static DateTime loopOpenedAt = DateTime.MinValue, loopDataAt = DateTime.MinValue, specLastFrame = DateTime.MinValue;
    static readonly double[] specRing = new double[SPEC_N]; static int specPos;
    static readonly double[] specBands = new double[GRID_W], specPeaks = new double[GRID_W], specLv = new double[GRID_W];
    static readonly double[] fftRe = new double[SPEC_N], fftIm = new double[SPEC_N];
    static double specBass, specCeil = -40;

    static void OpenLoopback(DateTime now)
    {
        CloseLoopback();
        loopOpenedAt = now;
        IntPtr fmt = IntPtr.Zero;
        try
        {
            var en = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
            IMMDevice dev;
            if (en.GetDefaultAudioEndpoint(0 /* eRender: output only */, 1, out dev) != 0 || dev == null) { Marshal.ReleaseComObject(en); return; }
            Guid iid = typeof(IAudioClient).GUID; object o;
            int hr = dev.Activate(ref iid, 23, IntPtr.Zero, out o);
            Marshal.ReleaseComObject(dev); Marshal.ReleaseComObject(en);
            if (hr != 0) return;
            var client = (IAudioClient)o;
            if (client.GetMixFormat(out fmt) != 0) { Marshal.ReleaseComObject(client); return; }
            int tag = (ushort)Marshal.ReadInt16(fmt, 0);
            loopChannels = (ushort)Marshal.ReadInt16(fmt, 2); loopRate = Marshal.ReadInt32(fmt, 4); loopBits = (ushort)Marshal.ReadInt16(fmt, 14);
            loopFloat = tag == 3 || (tag == 0xFFFE && Marshal.ReadInt32(fmt, 24) == 3);
            if (client.Initialize(0 /* shared */, 0x00020000 /* LOOPBACK */, 2000000 /* 200 ms */, 0, fmt, IntPtr.Zero) != 0) { Marshal.ReleaseComObject(client); return; }
            Guid cid = typeof(IAudioCaptureClient).GUID; object c;
            if (client.GetService(ref cid, out c) != 0) { Marshal.ReleaseComObject(client); return; }
            loopCapture = (IAudioCaptureClient)c; loopClient = client;
            loopClient.Start();
        }
        catch { CloseLoopback(); }
        finally { if (fmt != IntPtr.Zero) Marshal.FreeCoTaskMem(fmt); }
    }

    static void CloseLoopback()
    {
        try { if (loopClient != null) loopClient.Stop(); } catch { }
        try { if (loopCapture != null) Marshal.ReleaseComObject(loopCapture); } catch { }
        try { if (loopClient != null) Marshal.ReleaseComObject(loopClient); } catch { }
        loopCapture = null; loopClient = null;
    }

    static readonly byte[] sampleBytes = new byte[4];

    /// <summary>Pulls what the speakers played since the last frame, then updates specBands (0..1 per column, bass
    /// left), specPeaks and specBass. Speed = how fast the bars fall back. Silent = bars fall to 0.</summary>
    static void ReadSpectrum(DateTime now, double speed)
    {
        audioUsedAt = now;
        double dt = specLastFrame == DateTime.MinValue ? 0.05 : Math.Min(0.5, (now - specLastFrame).TotalSeconds);
        specLastFrame = now;
        // (re)open: at start, and every 3 s without data (default output changed, device gone)
        bool reopen = loopCapture == null ? (now - loopOpenedAt).TotalSeconds > 3
                                          : (now - loopDataAt).TotalSeconds > 3 && (now - loopOpenedAt).TotalSeconds > 3;
        if (reopen) OpenLoopback(now);
        bool got = false;
        try
        {
            int pkt;
            while (loopCapture != null && loopCapture.GetNextPacketSize(out pkt) == 0 && pkt > 0)
            {
                IntPtr data; int frames, flags; long dp, qp;
                if (loopCapture.GetBuffer(out data, out frames, out flags, out dp, out qp) != 0) break;
                int bytes = loopBits / 8, stride = bytes * loopChannels, chs = Math.Min(2, Math.Max(1, loopChannels));
                for (int f = 0; f < frames; f++)
                {
                    double v = 0;
                    if ((flags & 2) == 0 && loopChannels > 0)                              // 2 = AUDCLNT_BUFFERFLAGS_SILENT
                        for (int ch = 0; ch < chs; ch++)
                        {
                            int off = f * stride + ch * bytes;
                            if (loopFloat && bytes == 4)
                            {
                                int raw = Marshal.ReadInt32(data, off);
                                sampleBytes[0] = (byte)raw; sampleBytes[1] = (byte)(raw >> 8); sampleBytes[2] = (byte)(raw >> 16); sampleBytes[3] = (byte)(raw >> 24);
                                v += BitConverter.ToSingle(sampleBytes, 0);
                            }
                            else if (bytes == 2) v += Marshal.ReadInt16(data, off) / 32768.0;
                            else if (bytes == 4) v += Marshal.ReadInt32(data, off) / 2147483648.0;
                        }
                    specRing[specPos] = v / chs; specPos = (specPos + 1) % SPEC_N;
                }
                loopCapture.ReleaseBuffer(frames);
                got = true;
            }
        }
        catch { CloseLoopback(); }
        if (got) loopDataAt = now;
        double sp = Math.Max(0.1, speed), fall = Math.Exp(-dt * 3.0 * sp);
        bool fresh = (now - loopDataAt).TotalSeconds < 0.3;
        // FFT of the last 2048 samples (Hann window)
        double energy = 0;
        for (int i = 0; i < SPEC_N; i++)
        {
            double w = 0.5 - 0.5 * Math.Cos(2 * Math.PI * i / (SPEC_N - 1));
            double v = fresh ? specRing[(specPos + i) % SPEC_N] : 0;
            fftRe[i] = v * w; fftIm[i] = 0; energy += v * v;
        }
        for (int c = 0; c < GRID_W; c++) specLv[c] = 0;
        if (energy > 1e-7)
        {
            Fft(fftRe, fftIm);
            double rate = loopRate > 0 ? loopRate : 48000, lo = 40, hi = Math.Min(16000, rate / 2 - 100), maxDb = -200;
            for (int c = 0; c < GRID_W; c++)
            {
                double f0 = lo * Math.Pow(hi / lo, c / (double)GRID_W), f1 = lo * Math.Pow(hi / lo, (c + 1) / (double)GRID_W);
                int b0 = Math.Max(1, (int)(f0 * SPEC_N / rate)), b1 = Math.Max(b0, (int)(f1 * SPEC_N / rate));
                double m = 0;
                for (int k = b0; k <= b1 && k < SPEC_N / 2; k++) m = Math.Max(m, fftRe[k] * fftRe[k] + fftIm[k] * fftIm[k]);
                double db = 10 * Math.Log10(m + 1e-12) + 3 * Math.Log(1 + c, 2);      // tilt: treble is naturally quieter
                specLv[c] = db; if (db > maxDb) maxDb = db;
            }
            // automatic level: the loudest band sets the top (falls back slowly), 45 dB below it is the bottom
            specCeil = maxDb > specCeil ? maxDb : specCeil - dt * 6;
            for (int c = 0; c < GRID_W; c++) specLv[c] = Math.Max(0, Math.Min(1, 1 - (specCeil - specLv[c]) / 45));
        }
        double bass = 0;
        for (int c = 0; c < GRID_W; c++)
        {
            specBands[c] = Math.Max(specLv[c], specBands[c] * fall);
            specPeaks[c] = Math.Max(specBands[c], specPeaks[c] - dt * 0.6 * sp);
            if (c < 4) bass += specLv[c] / 4;
        }
        bass = bass * bass;                                                              // only real bass hits pulse
        specBass = Math.Max(bass, specBass * Math.Exp(-dt * 6 * sp));
    }

    static void DropSpectrum()
    {
        if (loopClient == null || SoundMeterInUse) return;
        CloseLoopback();
        for (int c = 0; c < GRID_W; c++) { specBands[c] = 0; specPeaks[c] = 0; }
        specBass = 0; specLastFrame = DateTime.MinValue; loopOpenedAt = DateTime.MinValue;
    }

    static void Fft(double[] re, double[] im)
    {
        int n = re.Length;
        for (int i = 1, j = 0; i < n; i++)
        {
            int bit = n >> 1;
            for (; (j & bit) != 0; bit >>= 1) j ^= bit;
            j ^= bit;
            if (i < j) { double t = re[i]; re[i] = re[j]; re[j] = t; t = im[i]; im[i] = im[j]; im[j] = t; }
        }
        for (int len = 2; len <= n; len <<= 1)
        {
            double ang = -2 * Math.PI / len, wr = Math.Cos(ang), wi = Math.Sin(ang);
            for (int i = 0; i < n; i += len)
            {
                double cr = 1, ci = 0;
                for (int k = 0; k < len / 2; k++)
                {
                    int a = i + k, b = a + len / 2;
                    double xr = re[b] * cr - im[b] * ci, xi = re[b] * ci + im[b] * cr;
                    re[b] = re[a] - xr; im[b] = im[a] - xi; re[a] += xr; im[a] += xi;
                    double nr = cr * wr - ci * wi; ci = cr * wi + ci * wr; cr = nr;
                }
            }
        }
    }

    // ---- v1.9.4 focus timer and flash overlays ----------------------------------------------------
    static int KeyIdx(string name) { return Array.FindIndex(KEY_NAMES, k => k.Equals(name, StringComparison.OrdinalIgnoreCase)); }
    static readonly string[] FROW = { "F1", "F2", "F3", "F4", "F5", "F6", "F7", "F8", "F9", "F10", "F11", "F12" };

    static void Put(byte[] rgb, int i, int n, byte r, byte g, byte b) { if (i >= 0 && i < n) { rgb[i * 3] = r; rgb[i * 3 + 1] = g; rgb[i * 3 + 2] = b; } }

    /// <summary>F1..F12 lit for the time left (F12 goes out first), red focus / green break / blue long break; the last
    /// minute pulses. Returns true while it needs frames faster than once a second (pulsing).</summary>
    static bool DrawFocus(byte[] rgb, int n, DateTime now)
    {
        if (focusPhase.Length == 0 || now > focusUntil || focusTotal <= 0) return false;
        double ts = (now - startTime).TotalSeconds;
        byte r = focusColor[0], g = focusColor[1], b = focusColor[2];
        if (focusState == 2)
        {
            // ready: v1.9.9 (user picked "B"): all 12 keys breathe together in the next phase's colour, faint <-> full, 3 s
            double k = 0.15 + 0.85 * (0.5 - 0.5 * Math.Cos(ts * Math.PI * 2 / 3.0));
            for (int i = 0; i < 12; i++) Put(rgb, KeyIdx(FROW[i]), n, (byte)(r * k), (byte)(g * k), (byte)(b * k));
            return true;
        }
        bool paused = focusState == 1;
        double left = paused ? focusLeft : Math.Max(0, focusLeft - (now - focusStamp).TotalSeconds);
        int lit = (int)Math.Ceiling(12 * left / focusTotal);
        bool pulse = !paused && left <= 60 && left > 0;
        double kk = pulse ? 0.35 + 0.65 * (0.5 + 0.5 * Math.Cos(ts * Math.PI * 2)) : 1;        // last minute pulses
        // v1.9.9 (user picked "E"): paused = the lit keys dim, a bright spot sweeps over only the still-lit keys and back,
        // 3 s there and back (one lit key: it breathes instead)
        double spot = -99;
        if (paused && lit > 1) { double c = (ts / 3.0) % 1.0; spot = (c < 0.5 ? c * 2 : 2 - c * 2) * (lit - 1); }
        for (int i = 0; i < 12; i++)
        {
            int idx = KeyIdx(FROW[i]);
            var sp = focusSpent;
            double k = !paused ? kk
                     : lit > 1 ? 0.12 + 0.88 * Math.Max(0, 1 - Math.Abs(i - spot) / 1.6)
                     : 0.12 + 0.88 * (0.5 - 0.5 * Math.Cos(ts * Math.PI * 2 / 2.5));
            if (i < lit) Put(rgb, idx, n, (byte)(r * k), (byte)(g * k), (byte)(b * k)); else if (sp != null) Put(rgb, idx, n, sp[0], sp[1], sp[2]);
        }
        return pulse || paused;
    }

    /// <summary>Three flashes (300 ms on, 300 ms off) of the chosen light.</summary>
    static bool DrawFlash(byte[] rgb, int n, DateTime now)
    {
        var c = flashColor;
        if (flashTarget.Length == 0 || c == null) return false;
        double t = (now - flashStart).TotalMilliseconds;
        if (t > 1800) { flashTarget = ""; return false; }
        bool on = ((int)(t / 300)) % 2 == 0;
        byte r = on ? c[0] : (byte)0, g = on ? c[1] : (byte)0, b = on ? c[2] : (byte)0;
        switch (flashTarget)
        {
            case "esc": Put(rgb, KeyIdx("Esc"), n, r, g, b); break;
            case "logo": Put(rgb, KeyIdx("LogoLeft"), n, r, g, b); Put(rgb, KeyIdx("LogoRight"), n, r, g, b); break;
            case "bars": for (int i = 0; i < BARS; i++) Put(rgb, KEY_NAMES.Length + i, n, r, g, b); break;
            case "frow": foreach (var k in FROW) Put(rgb, KeyIdx(k), n, r, g, b); break;
            case "all": for (int i = 0; i < n; i++) Put(rgb, i, n, r, g, b); break;
        }
        return true;
    }

    static string FocusCommand(string req)
    {
        // FOCUS OFF | FOCUS POLL | FOCUS <focus|break|long> <left s> <total s> <state 0 running|1 paused|2 ready> [RRGGBB|-]
        // [used-up keys RRGGBB | none = normal lighting] (v1.9.5);
        // the reply carries the key-job counts
        var p = req.Split(' ');
        if (p.Length >= 2 && p[1] == "OFF") { focusPhase = ""; dirty = true; focusAwakeUntil = DateTime.MinValue; }
        else if (p.Length >= 2 && p[1] == "AWAKE") focusAwakeUntil = DateTime.UtcNow.AddSeconds(15);
        else if (p.Length >= 5)
        {
            double l, t;
            if (double.TryParse(p[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out l) &&
                double.TryParse(p[3], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out t))
            {
                focusPhase = p[1] == "focus" || p[1] == "long" ? p[1] : "break"; focusLeft = l; focusTotal = t;
                focusState = p[4] == "1" ? 1 : p[4] == "2" ? 2 : 0;
                byte[] c = p.Length >= 6 ? Hex(p[5], null) : null;
                focusSpent = p.Length >= 7 ? (p[6] == "none" ? null : (Hex(p[6], null) ?? new byte[3])) : new byte[3];
                focusColor = c ?? (focusPhase == "focus" ? new byte[] { 255, 24, 24 } : focusPhase == "long" ? new byte[] { 24, 90, 255 } : new byte[] { 24, 220, 60 });
                focusStamp = DateTime.UtcNow; focusUntil = focusStamp.AddSeconds(15); dirty = true; focusAwakeUntil = focusUntil;
            }
        }
        return "FOCUS toggles=" + focusPresses[0] + " skips=" + focusPresses[1] + " stops=" + focusPresses[2] + " breaks=" + focusPresses[3] + " longs=" + focusPresses[4] + " focuses=" + focusPresses[5] + " modes=" + focusPresses[6];
    }

    static string FlashCommand(string req)
    {
        var p = req.Split(' ');
        if (p.Length < 3) return "FLASH error=usage";
        byte[] c = Hex(p[2], null);
        string t = p[1].ToLowerInvariant();
        if (c == null || Array.IndexOf(new[] { "esc", "logo", "bars", "frow", "all" }, t) < 0) return "FLASH error=bad_args";
        flashColor = c; flashStart = DateTime.UtcNow; flashTarget = t; dirty = true;
        return "FLASH ok";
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

    /// <summary>v1.9.6: a point 0..1 along the colour list, first colour at 0, last at 1.</summary>
    static void Pal(byte[][] c, double p, out byte r, out byte g, out byte b)
    {
        if (c.Length == 1) { r = c[0][0]; g = c[0][1]; b = c[0][2]; return; }
        p = Math.Max(0, Math.Min(1, p)) * (c.Length - 1);
        int i = Math.Min(c.Length - 2, (int)p);
        Mix(c[i], c[i + 1], p - i, out r, out g, out b);
    }

    /// <summary>v1.9.6: the colour list as a loop (the last blends back into the first); p wraps every 1.0. Smooth
    /// steps, so two colours look like the old sine wave.</summary>
    static void PalLoop(byte[][] c, double p, out byte r, out byte g, out byte b)
    {
        if (c.Length == 1) { r = c[0][0]; g = c[0][1]; b = c[0][2]; return; }
        p = (p % 1 + 1) % 1 * c.Length;
        int i = Math.Min(c.Length - 1, (int)p); double f = p - i; f = f * f * (3 - 2 * f);
        Mix(c[i], c[(i + 1) % c.Length], f, out r, out g, out b);
    }

    static byte[] Pick(byte[][] c, double h) { return c[Math.Min(c.Length - 1, (int)(h * c.Length))]; }

    // typing heatmap: how "warm" each key is (0..1). Kept in memory only while the heatmap effect is on; it fades
    // by itself and is never saved or logged.
    static readonly double[] heatVal = new double[160];
    static readonly DateTime[] heatTime = new DateTime[160];
    static readonly object heatLock = new object();
    static double heatFade = 25;                         // seconds for a key to cool to about a third (25 / speed, v1.9.5)

    static void AddHeat(int key)
    {
        if (key < 0 || key >= heatVal.Length) return;
        lock (heatLock)
        {
            DateTime now = DateTime.UtcNow;
            double v = heatVal[key] * Math.Exp(-(now - heatTime[key]).TotalSeconds / heatFade);
            heatVal[key] = Math.Min(1, v + 0.2); heatTime[key] = now;
        }
    }

    /// <summary>Colour of one light for the built-in effect. x, y = grid cell, key = index in the light table.</summary>
    static void EffectColor(Settings s, int x, int y, int key, DateTime now, double t, ref bool heatLeft, out byte r, out byte g, out byte b)
    {
        double sp = s.EffectSpeed, fx = x / (double)(GRID_W - 1);
        switch (s.FxId)
        {
            case FX_GRADIENT:   // colour 1 on the left blending into colour 2 on the right (still)
                Pal(s.Fg, s.Reverse ? 1 - fx : fx, out r, out g, out b); break;
            case FX_AURORA:     // slow soft bands of the two colours drifting across the keyboard
                {
                    double p = 0.5 + 0.5 * Math.Sin(x * 0.35 + t * sp * 0.6 + Math.Sin(y * 0.8 + t * sp * 0.4) * 1.2);
                    double q = 0.3 + 0.7 * (0.5 + 0.5 * Math.Sin(x * 0.21 - t * sp * 0.35 + y * 0.55));
                    Pal(s.Fg, p, out r, out g, out b);
                    r = (byte)(r * q); g = (byte)(g * q); b = (byte)(b * q);
                    break;
                }
            case FX_FIRE:       // flames rising from the bottom row: colour 2 = flame, colour 1 = hot core
                {
                    double flame = 0.5 + 0.25 * Math.Sin(x * 1.3 + t * sp * 5.1) + 0.25 * Math.Sin(x * 0.7 - t * sp * 3.7 + 1.9);
                    double height = 0.3 + 0.65 * flame, up = 1 - y / (double)(GRID_H - 1);          // up: 0 bottom row .. 1 top
                    double heat = Math.Max(0, Math.Min(1, (height - up) * 2.2 + 0.12 * Math.Sin(x * 2.9 + y * 1.7 + t * sp * 9)));
                    Pal(s.FireRamp, heat, out r, out g, out b);         // v1.9.6: black -> last colour ... -> first (core)
                    break;
                }
            case FX_HEATMAP:    // keys you use glow from colour 2 (idle) to colour 1 (hot) and cool down again
                {
                    double h = 0;
                    if (key < heatVal.Length)
                        lock (heatLock) h = heatVal[key] * Math.Exp(-(now - heatTime[key]).TotalSeconds / heatFade);
                    if (h > 0.01) heatLeft = true;
                    Pal(s.HeatRamp, h, out r, out g, out b);              // v1.9.6: idle -> last colour ... -> first (hot)
                    break;
                }
            case FX_AUDIO:      // v1.9.4 sound meter: lights spread from the middle with the left / right loudness
                {
                    double dist = Math.Abs(fx - 0.5) * 2, level = fx < 0.5 ? audioL : audioR;
                    double amt = Math.Max(0, Math.Min(1, (level * 1.05 - dist) * 6));
                    byte br, bg, bb; Pal(s.Fg, dist, out br, out bg, out bb);
                    Mix(BLACK, s.Fg[0], 0.08, out r, out g, out b);                  // a faint glow while it's quiet
                    r = (byte)(r + (br - r) * amt); g = (byte)(g + (bg - g) * amt); b = (byte)(b + (bb - b) * amt);
                    break;
                }
            case FX_EQ:         // v1.9.5 equalizer: one bar per column, bass on the left, treble on the right
                {
                    int col = Math.Max(0, Math.Min(GRID_W - 1, s.Reverse ? GRID_W - 1 - x : x));
                    double lv = specBands[col] * GRID_H, pk = specPeaks[col] * GRID_H;
                    int up = GRID_H - 1 - y;                                                // 0 = bottom row
                    double amt = Math.Max(0, Math.Min(1, lv - up));
                    Pal(s.Fg, up / (double)(GRID_H - 1), out r, out g, out b);   // first colour at the bottom, last at the top
                    byte[] top = s.Fg[s.Fg.Length - 1];
                    if (pk >= 1 && up == (int)Math.Min(GRID_H - 1, pk - 0.5) && amt < 1) { r = top[0]; g = top[1]; b = top[2]; amt = 1; }  // falling peak dot
                    r = (byte)(r * amt); g = (byte)(g * amt); b = (byte)(b * amt);
                    break;
                }
            case FX_BASS:       // v1.9.5 bass pulse: a glow from the middle that grows with the bass
                {
                    double dx = (x - (GRID_W - 1) / 2.0) / (GRID_W / 2.0), dy = (y - (GRID_H - 1) / 2.0) / (GRID_W / 2.0);
                    double dist = Math.Sqrt(dx * dx + dy * dy * 4), rad = 0.15 + specBass * 1.1;
                    double amt = Math.Max(0.06, Math.Max(0, Math.Min(1, (rad - dist) * 3)) * (0.25 + 0.75 * specBass));
                    Pal(s.Fg, Math.Min(1, dist), out r, out g, out b);
                    r = (byte)(r * amt); g = (byte)(g * amt); b = (byte)(b * amt);
                    break;
                }
            case FX_STARRY:     // v1.9.5 starry night: some keys twinkle (colour 1) on a dim sky (colour 2)
                {
                    double h1 = Hash01(key * 7 + 1), h2 = Hash01(key * 13 + 5);
                    bool star = h1 < 0.15 + s.BeamWidth * 1.4;                               // "how many stars"
                    double tw = star ? Math.Pow(Math.Max(0, Math.Sin(t * sp * (0.6 + h2 * 1.4) + h2 * 40)), 6) : 0;
                    Mix(s.Bg, Pick(s.Fg, Hash01(key * 29 + 7)), tw, out r, out g, out b);   // v1.9.6: each star one of the colours
                    double sky = 0.35 + 0.65 * tw;
                    r = (byte)(r * sky); g = (byte)(g * sky); b = (byte)(b * sky);
                    break;
                }
            case FX_RAIN:       // v1.9.5 rain: drops fall down the columns with a fading trail (reverse: they rise)
                {
                    double trail = 1 + s.BeamWidth * 10;                                     // "trail length" in keys
                    double h1 = Hash01(x * 31 + 3), h2 = Hash01(x * 17 + 11);
                    double span = GRID_H + trail + 3 * h2;
                    double pos = ((t * sp * (2.5 + 2 * h1) + h2 * span) % span) - 1;          // head position in rows
                    int row = s.Reverse ? GRID_H - 1 - y : y;
                    double d = pos - row, amt = d >= 0 && d < trail ? Math.Pow(1 - d / trail, 2) : 0;
                    // v1.9.6: each column's drops take one of the colours; the trail fades into the background
                    Mix(s.Bg, Pick(s.Fg, Hash01(x * 53 + 19)), d >= 0 && d < 1 ? 1 : amt * 0.75, out r, out g, out b);
                    break;
                }
            case FX_SPOT:       // v1.9.5 spotlight: a soft spot of colour 1 wanders over colour 2
                {
                    double cx = 0.5 + 0.42 * Math.Sin(t * sp * 0.7), cy = 0.5 + 0.42 * Math.Sin(t * sp * 0.53 + 1.3);
                    double dx = fx - cx, dy = (y / (double)(GRID_H - 1) - cy) * GRID_H / GRID_W;
                    double dist = Math.Sqrt(dx * dx + dy * dy), rad = 0.06 + s.BeamWidth * 0.6;  // "spot size"
                    double amt = Math.Max(0, Math.Min(1, 1 - dist / rad)); amt = amt * amt * (3 - 2 * amt);
                    byte sr, sg, sb; PalLoop(s.Fg, t * sp * 0.04, out sr, out sg, out sb);   // v1.9.6: the spot slowly changes colour
                    Mix(s.Bg, new[] { sr, sg, sb }, amt, out r, out g, out b);
                    break;
                }
            default:
                EffectColorAt(s, fx, t, out r, out g, out b); return;
        }
        r = (byte)(r * s.Brightness); g = (byte)(g * s.Brightness); b = (byte)(b * s.Brightness);
    }

    static double Hash01(int n) { unchecked { uint h = (uint)n * 2654435761u; h ^= h >> 15; h *= 2246822519u; h ^= h >> 13; return (h & 0xFFFF) / 65535.0; } }

    // fx = position 0..1 along the effect direction (keyboard left->right, PC front->back); < 0 = background
    static void EffectColorAt(Settings s, double fx, double t, out byte r, out byte g, out byte b, double beamWidth = -1)
    {
        if (beamWidth <= 0) beamWidth = s.BeamWidth;
        double sp = s.EffectSpeed;
        if (s.Reverse && fx >= 0) fx = 1 - fx;
        switch (s.FxId)
        {
            case FX_BREATHING:
            case FX_BREATHE2:   // v1.9.6: breathing takes turns through the colour list (breathe2 = the old two-colour name)
                {
                    double ph = t * sp * 2.0, p = 0.5 - 0.5 * Math.Cos(ph);
                    byte[] c = s.Fg[(int)((long)Math.Floor(ph / (2 * Math.PI)) % s.Fg.Length)];
                    Mix(BLACK, c, p, out r, out g, out b); break;
                }
            case FX_CYCLE:
                if (s.AllColours) Hsv(t * sp * 0.08, out r, out g, out b); else PalLoop(s.Fg, t * sp * 0.08, out r, out g, out b); break;
            case FX_RAINBOW:
                if (s.AllColours) Hsv(fx * 0.9 - t * sp * 0.25, out r, out g, out b); else PalLoop(s.Fg, fx * 0.9 - t * sp * 0.25, out r, out g, out b); break;
            case FX_WAVE:   // the colours flowing across the keyboard (v1.9.6: any number; two look as before)
                PalLoop(s.Fg, (fx * 2.0 - t * sp * 0.5) * 2.0 / s.Fg.Length, out r, out g, out b); break;
            case FX_VISOR:  // a beam sweeping left <-> right over a background
                {
                    double period = 2.4 / sp, ph = (t % (2 * period)) / period;          // 0..2
                    bool back = ph > 1; double pos = back ? 2 - ph : ph;                    // 0..1..0
                    pos = pos * pos * (3 - 2 * pos);                                        // ease at the ends
                    // v1.9.6: the beam takes the next colour on each sweep, over the background
                    byte[] beam = s.Fg[(int)((long)Math.Floor(t / period) % s.Fg.Length)];
                    double amt = fx < 0 ? 0 : Math.Max(0, 1 - Math.Abs(fx - pos) / beamWidth);
                    amt = amt * amt * (3 - 2 * amt);                                        // soft beam edge
                    Mix(s.Bg, beam, amt, out r, out g, out b);
                    break;
                }
            default:       // static
                r = s.Color1[0]; g = s.Color1[1]; b = s.Color1[2]; break;
        }
        r = (byte)(r * s.Brightness); g = (byte)(g * s.Brightness); b = (byte)(b * s.Brightness);
    }

    // ---- v1.6: lock-key lights and battery bars per level ------------------------------------
    [DllImport("user32.dll")] static extern short GetKeyState(int vk);
    // built on first use: KEY_NAMES is declared further down, so a static initialiser here would see it as null
    static int[] lockKeys;
    static int[] LOCK_KEYS { get { return lockKeys ?? (lockKeys = new[] { Array.IndexOf(KEY_NAMES, "CapsLock"), Array.IndexOf(KEY_NAMES, "NumLock"), Array.IndexOf(KEY_NAMES, "ScrollLock") }); } }
    static int lockState = -1;
    /// <summary>Bit 0 = Caps Lock on, 1 = Num Lock, 2 = Scroll Lock (toggle state).</summary>
    static int LockState()
    {
        return ((GetKeyState(0x14) & 1) != 0 ? 1 : 0) | ((GetKeyState(0x90) & 1) != 0 ? 2 : 0) | ((GetKeyState(0x91) & 1) != 0 ? 4 : 0);
    }

    /// <summary>[battery] indicator = levels: the 4 stacked bars show the charge, in the colour set for that many bars
    /// (4 bars above 75 %, 3 above 50 %, 2 above 25 %, else 1 — the keyboard's own steps are unverified). Unlit bars are dark.</summary>
    static int BarsLit(Settings s) { return battery > s.BarSteps[0] ? 4 : battery > s.BarSteps[1] ? 3 : battery > s.BarSteps[2] ? 2 : 1; }

    static void DrawBatteryBars(byte[] keyRgb, Settings s, int n)
    {
        if (s.Indicator == "off")           // v1.9.6 (user): battery bars dark, whatever the lighting shows
        {
            for (int bar = 0; bar < BARS; bar++) { int i = KEY_NAMES.Length + bar; if (i >= n) break; keyRgb[i * 3] = keyRgb[i * 3 + 1] = keyRgb[i * 3 + 2] = 0; }
            return;
        }
        if (s.Indicator == "lighting_levels")   // v1.9.6 (user): the bars keep the lighting's colours, only as many lit as the charge
        {
            if (battery < 0) return;
            int litL = BarsLit(s);
            for (int bar = litL; bar < BARS; bar++) { int i = KEY_NAMES.Length + bar; if (i >= n) break; keyRgb[i * 3] = keyRgb[i * 3 + 1] = keyRgb[i * 3 + 2] = 0; }
            return;
        }
        if (s.Indicator != "levels" || battery < 0) return;
        int lit = BarsLit(s);
        byte[] c = s.BarColors[4 - lit];
        for (int bar = 0; bar < BARS; bar++)
        {
            int i = KEY_NAMES.Length + bar;                // Bar1 (bottom) .. Bar4 (top)
            if (i >= n) break;
            bool on = bar < lit;
            keyRgb[i * 3] = on ? c[0] : (byte)0; keyRgb[i * 3 + 1] = on ? c[1] : (byte)0; keyRgb[i * 3 + 2] = on ? c[2] : (byte)0;
        }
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

    // Wakes the worker loop out of its wait (it sleeps in Socket.Select). Other threads call this after changing
    // something the loop must act on at once: one empty datagram to the loop's own control port, at most one in flight.
    static Socket wakeSocket;
    static readonly IPEndPoint wakeTarget = new IPEndPoint(IPAddress.Loopback, CONTROL_PORT);
    static readonly byte[] WAKE = { 0 };
    static int wakeSent;
    static void Wake()
    {
        if (Interlocked.Exchange(ref wakeSent, 1) == 1) return;
        try
        {
            var w = wakeSocket;
            if (w != null) w.SendTo(WAKE, wakeTarget);
        }
        catch (SocketException) { }          // the loop wakes within a second anyway
        catch (ObjectDisposedException) { }  // shutting down
    }

    // set whenever the keyboard may show something other than our last frame (reconnect, onboard lighting shown,
    // settings or profile changed): the next frame is then sent even if it equals the last one
    static volatile bool resendFrame = true;

    static bool SameBytes(byte[] a, byte[] b)
    {
        if (a.Length != b.Length) return false;
        for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
        return true;
    }

    static void BridgeLoop()
    {
        var e131 = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        e131.Bind(new IPEndPoint(IPAddress.Loopback, E131_PORT));
        var control = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        control.Bind(new IPEndPoint(IPAddress.Loopback, CONTROL_PORT));
        wakeSocket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        Log("Listening: E1.31 127.0.0.1:" + E131_PORT + " universe " + universe + ", app control :" + CONTROL_PORT);
        var buf = new byte[1500];
        var list = new List<Socket>(2);
        byte[] sentFrame = null; object sentSide = null, sentTest = null, sentIds = null;   // what the keyboard shows now
        DateTime lastQuery = DateTime.MinValue, lastSend = DateTime.MinValue, lastIni = DateTime.MinValue, lastBattery = DateTime.MinValue, lastHistory = DateTime.UtcNow;
        bool animating = false;
        // While the keyboard is gone the loop doesn't sleep: it waits for the next open try in Socket.Select, so app
        // commands are still answered and OpenRGB packets don't pile up.
        DateTime retryAt = DateTime.MinValue;
        while (true)
        {
            DateTime now = DateTime.UtcNow;
            // also re-read at once when the keyboard reports another active profile (switched with its own key)
            // Settings: when the watcher saw a change, when the program in front or the keyboard's profile changed, once
            // a second while an app rule is active (LoadSettings then checks its program is still in front), and
            // otherwise every 10 s as a safety net (every second without a watcher).
            double sinceIni = (now - lastIni).TotalSeconds;
            if (settingsTouched || sinceIni > (watching && activeExe.Length == 0 && !settingsFailed ? 10 : 1) || pendingExe != activeExe || activeProfile != loadedKbSlot)
            { settingsTouched = false; settingsFailed = false; LoadSettings(); ApplyPower(); lastIni = now; }
            else if (ctrl != null && FocusAwake() != focusAwakeApplied) ApplyPower();      // v1.9.8: focus mode on / off -> keyboard sleep code
            if (reopenKeyboard)
            {
                // after a wake Windows often re-plugs the keyboard a few seconds later: drop the old handle, wait,
                // and for the next 90 s make sure the keyboard really answers after every reconnect
                reopenKeyboard = false; CloseKeyboard(); watchdogUntil = DateTime.UtcNow.AddSeconds(90); retryAt = now.AddSeconds(3);
            }
            if (releasedUntil != DateTime.MinValue && now >= releasedUntil) { releasedUntil = DateTime.MinValue; Log("Keyboard taken back (release timed out after 30 min)"); }
            if (ctrl == null && now >= retryAt && releasedUntil == DateTime.MinValue)
            {
                bool opened = false;
                try { if (!TimedIo(() => opened = OpenKeyboard(), 3000, "open")) opened = false; } catch (IOException) { opened = false; }
                now = DateTime.UtcNow;
                if (!opened) retryAt = now.AddSeconds(2);
                else
                {
                    dirty = true; resendFrame = true; appliedPower = ""; lastQuery = DateTime.MinValue; openedAt = now; answerLogged = false; LinkReset();
                    if (onboardMode) handBackPending = true;     // after a reconnect / wake: make sure the keyboard shows its own lighting
                }
            }
            if (ctrl != null && DateTime.UtcNow < watchdogUntil)
            {
                double since = (DateTime.UtcNow - openedAt).TotalSeconds;
                if (lastReply >= openedAt && !answerLogged) { answerLogged = true; Log("Keyboard answered after reconnect (" + since.ToString("0.0") + " s)"); }
                else if (lastReply < openedAt && since > 3)
                {
                    Log("Keyboard connected but not answering; reconnecting");
                    CloseKeyboard(); retryAt = now.AddSeconds(3);
                }
                else if (lastReply < openedAt && (now - lastQuery).TotalSeconds > 1) { QuerySide(); lastQuery = now; }
            }
            // status query (numpad side, active profile): every 3 s, so switching the profile on the keyboard is picked up
            // quickly (UNVERIFIED whether the keyboard also sends an event for that; the learn window shows it)
            // v1.9.7: our own sleep timer (SleepLimit): lights off after the chosen time without input, then no writes
            double limit = SleepLimit();
            bool idleNow = ctrl != null && !blackout && limit > 0 && cfg.Control != "onboard" &&
                           Math.Min(IdleSeconds(), (DateTime.UtcNow - lastBridgeActivity).TotalSeconds) >= limit;
            if (idleNow != kbIdlePaused)
            {
                kbIdlePaused = idleNow; idleBlackSent = false;
                if (idleNow) { dirty = true; Log("No input for " + (limit / 60).ToString("0.#") + " min: lights off" + (usbKind == "wired" ? "" : ", the keyboard sleeps 1 min later")); }
                else { dirty = true; resendFrame = true; lastQuery = DateTime.MinValue; LinkAfterSleep(); if (!blackout) Log("Input again: lighting back"); }
            }
            if (ctrl != null && !kbIdlePaused && (now - lastQuery).TotalSeconds > 3)
            {
                QuerySide(); lastQuery = now;
                // v1.9.2: on the dongle and the USB cable got plugged in -> move over to the cable; on the cable, note
                // whether the dongle is plugged in too (STATUS dongle=1: the app shows "dongle on standby")
                var hp = new List<string>(HidPaths());
                donglePresent = usbKind == "dongle" || hp.Exists(x => x.ToLowerInvariant().Contains("vid_0b05") && x.ToLowerInvariant().Contains("pid_196b"));
                if (usbKind == "dongle" && WiredPresent(hp))
                { Log("USB cable plugged in: switching from the dongle to the cable"); CloseKeyboard(); retryAt = now.AddSeconds(1); continue; }
            }
            // v1.9.8: on the cable the keyboard never sleeps, so the battery is still read during our idle pause (the
            // charging history goes on overnight); on the dongle a sleeping keyboard is left alone
            if (ctrl != null && (!kbIdlePaused || usbKind == "wired") && (now - lastBattery).TotalSeconds > 30) { QueryBattery(); lastBattery = now; }
            // v1.9.6: the keyboard read back "shows the battery" while we had set "follows the lighting" (the write came
            // with a profile switch and was dropped while the keyboard loaded the profile). Send it again when the
            // read-back differs (at most every 10 s).
            if (ctrl != null && appliedPower != "" && indicatorMode >= 0 && (now - lastPowerFix).TotalSeconds > 10 && (DateTime.UtcNow - powerAppliedAt).TotalSeconds > 3)
            {
                string im = cfg.Indicator;
                int want = im == "battery" ? (noBattery ? 0 : 1) : (im == "lighting" || im == "levels" || im == "off" || im == "lighting_levels") ? 0 : -1;
                if (want >= 0 && indicatorMode != want)
                { lastPowerFix = now; appliedPower = ""; Log("Keyboard's indicator setting read back as " + indicatorMode + ", not " + want + ": sent again"); }
            }
            if (ctrl != null && cfg.BatteryHistory && (now - lastHistory).TotalSeconds >= 60) { WriteHistory(); lastHistory = now; }

            list.Clear(); list.Add(e131); list.Add(control);
            // Wait: one frame time while animating. Otherwise until the next once-a-second frame is due - other threads
            // call Wake() when something changes - or 250 ms while something is pending that this loop has to time itself.
            int waitUs;
            if (animating) waitUs = 1000000 / cfg.Fps;
            else
            {
                bool pending = settingsTouched || settingsFailed || activeExe.Length > 0 || pendingExe != activeExe || onboardShow || indTest != null || handBackPending || dirty ||
                               DateTime.UtcNow < watchdogUntil || activeProfile != loadedKbSlot || cfg.LocksOn;
                // no frames go out while the keyboard shows its own lighting or isn't connected: nothing is "due" then
                bool sending = ctrl != null && !((onboardShow || onboardMode) && !(blackout && !blackShown));
                double due = sending ? 1000 - (now - lastSend).TotalMilliseconds : 1000;
                waitUs = (int)Math.Max(20, Math.Min(pending ? 250 : 1000, due + 5)) * 1000;
            }
            if (ctrl == null) waitUs = (int)Math.Max(20000, Math.Min(waitUs, (retryAt - now).TotalMilliseconds * 1000));
            Socket.Select(list, null, null, waitUs);
            Interlocked.Exchange(ref wakeSent, 0);
            foreach (var sock in list)
            {
                EndPoint ep = new IPEndPoint(IPAddress.Any, 0);
                int len;
                if (sock == e131)
                {
                    // Take everything that is waiting and keep only the newest frame: when OpenRGB sends faster than
                    // the keyboard takes frames, old ones would queue up and the lighting would lag behind.
                    for (int taken = 0; taken < 64; taken++)
                    {
                        try { len = sock.ReceiveFrom(buf, ref ep); } catch (SocketException) { break; }
                        if (len >= 126 && buf[4] == (byte)'A' && buf[5] == (byte)'S' && buf[6] == (byte)'C' && buf[125] == 0 &&
                            ((buf[113] << 8) | buf[114]) == universe)
                        {
                            int count = Math.Max(0, Math.Min(Math.Min(((buf[123] << 8) | buf[124]) - 1, len - 126), GRID_LEDS * 3));
                            byte[] g = lastGrid;
                            if (g == null) g = new byte[GRID_LEDS * 3];
                            Array.Copy(buf, 126, g, 0, count);
                            Array.Clear(g, count, g.Length - count);
                            lastGrid = g; lastGridTime = now; dirty = true;
                        }
                        if (sock.Available <= 0) break;
                    }
                    continue;
                }
                try { len = sock.ReceiveFrom(buf, ref ep); } catch (SocketException) { continue; }
                if (sock == control)
                {
                    if (len == 1 && buf[0] == 0) continue;       // Wake(): nothing to answer

                    // app requests: STATUS, FRAME, ONBOARD ... Replies go back to the sender (localhost only).
                    string req = System.Text.Encoding.ASCII.GetString(buf, 0, len).Trim();
                    // only this Windows user may give orders: every request starts with the key from control.key
                    if (controlKey == null || !req.StartsWith(controlKey + " ", StringComparison.Ordinal)) continue;
                    req = req.Substring(controlKey.Length + 1).Trim();
                    // an order from the app (not a question) counts as "someone is using it" for the idle pause
                    if (req != "STATUS" && req != "FRAME" && req != "KEYS" && req != "LEARN GET" && req != "FOCUS POLL") lastBridgeActivity = DateTime.UtcNow;
                    string reply = null;
                    if (req == "STATUS")
                        reply = "STATUS connected=" + (ctrl != null ? 1 : 0) + " side=" + side + " sideraw=" + sideRaw + " battery=" + battery +
                                " state=" + batteryState + " mv=" + batteryMv + " nobat=" + (noBattery ? 1 : 0) + " blackout=" + (blackout ? 1 : 0) + " version=" + VERSION +
                                " sync=" + ((DateTime.UtcNow - lastGridTime).TotalSeconds < 3 ? 1 : 0) + " base=" + cfg.Base +
                                " fw=" + (firmware.Length > 0 ? firmware : "-") + " dongle_fw=" + (dongleFw.Length > 0 ? dongleFw : "-") +
                                " numpad_fw=" + (numpadFw.Length > 0 ? numpadFw : "-") + " profiles=" + profileCount + " profile=" + activeProfile +
                                " fx=" + onboardFx + " idle=" + kbIdle + " saving=" + kbSaving + " lowlevel=" + kbLowLevel +
                                " indicator=" + indicatorMode + " onboard=" + onboardState + " show=" + (onboardShow ? 1 : 0) +
                                " paused=" + ((sessionLocked || displayOff) && cfg.PauseLocked ? 1 : 0) +
                                " app=" + (cfg.RuleExe.Length > 0 ? cfg.RuleExe.Replace(' ', '_') : "-") + " slot=" + cfg.Slot + " control=" + (onboardMode ? "onboard" : "app") + " usb=" + usbKind + " dongle=" + (donglePresent ? 1 : 0) + " released=" + (releasedUntil != DateTime.MinValue ? 1 : 0) + " audio=" + (SoundMeterInUse ? 1 : 0) +
                                " indleds=" + (cfg.IndicatorLeds == null ? "auto" : string.Join(",", Array.ConvertAll(cfg.IndicatorLeds, x => x.ToString()))) + LinkStatus();
                    else if (req.StartsWith("LEARN")) reply = LearnCommand(req);
                    else if (req == "POWERRAW") { try { HidWrite(new byte[] { 0x00, 0x12, 0x01 }); } catch { } Thread.Sleep(150); reply = "POWERRAW " + powerRaw; }   // v1.9.5: D5
                    else if (req.StartsWith("KBSLEEP "))
                    {
                        // v1.9.7 desk test: send a raw sleep code (51 38, ASUS only uses 0-4 and FF) and read it back ([7] of 12 01)
                        byte code;
                        if (byte.TryParse(req.Substring(8).Trim(), System.Globalization.NumberStyles.HexNumber, null, out code))
                        {
                            try { HidWrite(new byte[] { 0x00, 0x51, 0x38, 0x00, 0x00, code }); Thread.Sleep(150); HidWrite(new byte[] { 0x00, 0x12, 0x01 }); } catch { }
                            Thread.Sleep(200); Log("Test: sleep code " + code.ToString("X2") + " sent, read back " + kbIdle.ToString("X2"));
                            reply = "KBSLEEP sent=" + code.ToString("X2") + " readback=" + kbIdle.ToString("X2");
                        }
                        else reply = "KBSLEEP bad";
                    }
                    else if (req.StartsWith("PREVIEW "))
                    {
                        string pl = req.Substring(8).Trim();
                        bool changed = (pl == "-" ? null : pl) != PreviewLook();
                        previewLook = pl == "-" || pl.Length == 0 || pl.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ? null : pl;
                        previewUntil = DateTime.UtcNow.AddSeconds(15);
                        if (changed) { Log(previewLook != null ? "Preview of preset \"" + previewLook + "\"" : "Preview ended"); settingsTouched = true; Wake(); }   // v1.9.6: reload now (Wake alone waited up to 10 s)
                        reply = "PREVIEW " + (previewLook ?? "-");
                    }
                    else if (req.StartsWith("FRONT "))
                    {
                        string fe = req.Substring(6).Trim().ToLowerInvariant();
                        testFront = fe == "-" || fe.Length == 0 ? null : fe; testFrontUntil = DateTime.UtcNow.AddMinutes(2);
                        string front = FrontExe(GetForegroundWindow()); var rr = rules;
                        pendingExe = rr.ContainsKey(front) ? front : ""; pendingAt = DateTime.UtcNow; Wake();
                        reply = "FRONT " + (testFront ?? "-");
                    }
                    else if (req == "KEYS") { QuerySide(); reply = KeysReply(); }      // also asks the keyboard for its profile again
                    else if (req == "PAUSE 1" || req == "PAUSE 0")
                    {
                        // the app records a key press for a macro: let keys through untouched for up to 30 s
                        macrosPausedUntil = req == "PAUSE 1" ? DateTime.UtcNow.AddSeconds(30) : DateTime.MinValue;
                        reply = "PAUSE ok";
                    }
                    else if (req == "RELEASE 1" || req == "RELEASE 0")
                    {
                        // v1.9.4 firmware update: let go of the keyboard so ASUS's updater can use it (30 min at most)
                        if (req == "RELEASE 1") { releasedUntil = DateTime.UtcNow.AddMinutes(30); CloseKeyboard(); Log("Keyboard released for a firmware update"); }
                        else if (releasedUntil != DateTime.MinValue) { releasedUntil = DateTime.MinValue; retryAt = DateTime.UtcNow; Log("Keyboard taken back after the firmware update"); }
                        reply = "RELEASE ok";
                    }
                    else if (req.StartsWith("FOCUS")) reply = FocusCommand(req);
                    else if (req.StartsWith("FLASH")) reply = FlashCommand(req);
                    else if (req.StartsWith("ONBOARD")) reply = OnboardCommand(req);
                    else if (req.StartsWith("IND")) reply = IndCommand(req);
                    else if (req == "FRAME")
                    {
                        var f = lastFrame;
                        var sb = new System.Text.StringBuilder("FRAME side=" + side + " ");
                        if (f != null) foreach (byte x in f) sb.Append(x.ToString("X2"));
                        reply = sb.ToString();
                    }
                    if (reply != null) { var rb = System.Text.Encoding.ASCII.GetBytes(reply); try { control.SendTo(rb, ep); } catch (SocketException) { /* the asker is gone */ } }
                }
            }
            if (sideChanged) { sideChanged = false; dirty = true; }
            if (cfg.LocksOn && LockState() != lockState) dirty = true;   // a lock key was toggled: redraw its light
            if (onboardShow && DateTime.UtcNow > onboardShowUntil) { onboardShow = false; dirty = true; resendFrame = true; Log("Our lighting resumed"); }
            if (indTest != null && DateTime.UtcNow > indTestUntil) { indTest = null; dirty = true; }
            bool wantOnboard = cfg.Control == "onboard";
            if (wantOnboard != onboardMode)
            {
                onboardMode = wantOnboard; dirty = true; resendFrame = true; handBackPending = wantOnboard;
                Log(wantOnboard ? "Onboard-memory mode: the keyboard shows its own profiles" : "App control: Claymore II Control draws the lighting");
            }
            if (ctrl == null) continue;                    // no keyboard: nothing to draw until the next open try
            if (handBackPending && activeProfile >= 1 && !blackout) handBackPending = !HandBack();
            // the keyboard shows its onboard effect; a blackout still sends its one black frame
            if ((onboardShow || onboardMode) && !(blackout && !blackShown)) { dirty = false; animating = false; loopAnimating = false; continue; }
            // v1.9.7 sleep timer: after the one black frame nothing more is sent (so the keyboard's own 1-min sleep runs)
            bool idleBlack = kbIdlePaused && !(blackout && !blackShown);
            if (idleBlack && idleBlackSent) { animating = false; loopAnimating = false; dirty = false; continue; }
            if (!idleBlack && !dirty && !animating && (now - lastSend).TotalSeconds < 1) continue;
            // cleared before drawing, not after sending: a key press that arrives while this frame is drawn or sent
            // sets it again and gets its own frame (it used to be lost until the next once-a-second frame)
            dirty = false;
            byte[] rgb;
            animating = Render(DateTime.UtcNow, out rgb);
            if (idleBlack) { rgb = new byte[rgb.Length]; animating = false; resendFrame = true; }   // everything black: fixed keys, bars, lock lights
            // Nobody is looking while the PC is locked or the screen is off: the effect then stands still (it moves on
            // with the once-a-second frame). Ripples and the low-battery pulse still play.
            if (animating && onlyEffectAnimates && (sessionLocked || displayOff) && cfg.PauseLocked) animating = false;
            loopAnimating = animating;
            lastFrame = rgb;
            // Nothing new to show (a still OpenRGB picture, a cooled-down heatmap, ...): skip the 8 packets. A frame
            // still goes out once a second, as before, so the keyboard never waits longer than that for our lighting.
            byte[] test = indTest; int[] ids = cfg.IndicatorLeds; string sideNow = side;
            if (sentFrame != null && !resendFrame && (now - lastSend).TotalSeconds < 1 && ReferenceEquals(sentSide, sideNow) && ReferenceEquals(sentTest, test) &&
                ReferenceEquals(sentIds, ids) && SameBytes(sentFrame, rgb))
            { if (blackout) { blackShown = true; blackSent.Set(); } continue; }
            try
            {
                ioFrame = rgb;
                if (!TimedIo(sendFrameJob, 1500, "write")) { dirty = true; CloseKeyboard(); retryAt = DateTime.UtcNow.AddSeconds(1); continue; }
                lastSend = now;
                if (blackout) { blackShown = true; blackSent.Set(); }
                if (sentFrame == null || sentFrame.Length != rgb.Length) sentFrame = new byte[rgb.Length];
                Buffer.BlockCopy(rgb, 0, sentFrame, 0, rgb.Length);
                sentSide = sideNow; sentTest = test; sentIds = ids; resendFrame = false;
                if (idleBlack) idleBlackSent = true;
            }
            catch (IOException ex) { dirty = true; Log("Keyboard write failed (" + ex.Message + "); reconnecting"); CloseKeyboard(); }
        }
    }

    // Sleep / shutdown: the worker sends the black frame (it owns all keyboard writes); this only asks for it and
    // waits a moment so Windows doesn't go on before the keyboard is dark. Never writes to the keyboard itself.
    static readonly ManualResetEvent blackSent = new ManualResetEvent(false);
    static volatile bool blackShown;
    static void Blackout(string why)
    {
        lock (rippleLock) ripples.Clear();
        blackSent.Reset(); blackShown = false;
        blackout = true; dirty = true;
        Wake();
        bool done = ctrl != null && blackSent.WaitOne(1500);
        Log("Keyboard black (" + why + ")" + (done ? "" : ctrl == null ? " - not connected" : " - the keyboard didn't take the frame in time"));
    }

    // hidden window: receives sleep / resume / shutdown notifications
    class PowerWindow : Form
    {
        public PowerWindow()
        {
            ShowInTaskbar = false; FormBorderStyle = FormBorderStyle.None; Opacity = 0; Width = 1; Height = 1;
            WindowState = FormWindowState.Minimized; Load += (a, b) => Hide();
        }
        // lock / unlock and screen on / off notifications for this window (no polling, no admin rights)
        [DllImport("wtsapi32.dll")] static extern bool WTSRegisterSessionNotification(IntPtr hwnd, int flags);
        [DllImport("user32.dll")] static extern IntPtr RegisterPowerSettingNotification(IntPtr recipient, ref Guid setting, int flags);
        static Guid GUID_CONSOLE_DISPLAY_STATE = new Guid("6FE69556-704A-47A0-8F24-C28D936FDA47");
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                WTSRegisterSessionNotification(Handle, 0);                                  // NOTIFY_FOR_THIS_SESSION
                RegisterPowerSettingNotification(Handle, ref GUID_CONSOLE_DISPLAY_STATE, 0);
            }
            catch (Exception ex) { Log("Lock / screen notifications not available: " + ex.Message); }
        }
        protected override void WndProc(ref Message m)
        {
            const int WM_QUERYENDSESSION = 0x11, WM_ENDSESSION = 0x16, WM_POWERBROADCAST = 0x218, WM_WTSSESSION_CHANGE = 0x2B1;
            if (m.Msg == WM_WTSSESSION_CHANGE)
            {
                int what = m.WParam.ToInt32();                                              // 7 = locked, 8 = unlocked
                if (what == 7 || what == 8) { sessionLocked = what == 7; dirty = true; Wake(); }
            }
            else if (m.Msg == WM_POWERBROADCAST && m.WParam.ToInt32() == 0x8013 && m.LParam != IntPtr.Zero)   // PBT_POWERSETTINGCHANGE
            {
                // POWERBROADCAST_SETTING: GUID (16 bytes), data length (4), data. Display state: 0 = off, 1 = on, 2 = dimmed
                var setting = (Guid)Marshal.PtrToStructure(m.LParam, typeof(Guid));
                if (setting == GUID_CONSOLE_DISPLAY_STATE && Marshal.ReadInt32(m.LParam, 16) >= 4)
                { displayOff = Marshal.ReadInt32(m.LParam, 20) == 0; dirty = true; Wake(); }
            }
            // WM_QUERYENDSESSION is only a question (another program may still cancel the shutdown): agree and wait.
            // The keyboard goes black on WM_ENDSESSION with wParam set, which means the session really ends.
            if (m.Msg == WM_QUERYENDSESSION) { m.Result = (IntPtr)1; return; }
            if (m.Msg == WM_ENDSESSION && m.WParam != IntPtr.Zero)
            {
                if (cfg.BlackOnShutdown) Blackout("shutdown / sign-out");
            }
            else if (m.Msg == WM_POWERBROADCAST)
            {
                int ev = m.WParam.ToInt32();
                if (ev == 4 && cfg.BlackOnSleep) Blackout("sleep");                                         // PBT_APMSUSPEND
                else if (ev == 0x12 || ev == 7)                                                              // resume
                {
                    // the keyboard is often re-enumerated after sleep: drop the old handle and reopen it
                    blackout = false; reopenKeyboard = true; dirty = true; resendFrame = true; Wake();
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
        var i = new INPUT { type = 1, wVk = (ushort)(vk & 0xFF), extra = (IntPtr)INJECT_MARK };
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
            // v1.9.4: "focus:toggle|skip|stop" = a key job for the app's focus timer; the app reads the count
            if (kind == "focus") { CountFocus(arg); return; }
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
            else if (kind == "wheel") { WheelPress(arg); return; }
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
            // read the fields directly (PtrToStructure makes a boxed copy for every key event); x64 layout
            KBDLLHOOKSTRUCT k;
            k.vkCode = (uint)Marshal.ReadInt32(lParam, 0); k.scanCode = (uint)Marshal.ReadInt32(lParam, 4);
            k.flags = (uint)Marshal.ReadInt32(lParam, 8); k.time = 0; k.extra = Marshal.ReadIntPtr(lParam, 16);
            int msg = wParam.ToInt32();
            // the numpad wheel's volume keys and the M keys' media keys (Windows injects them): held back while the wheel
            // / an M key has another job; one that wasn't them (no wheel step / M key with a job within 150 ms) is sent on
            bool volKey = k.vkCode == 0xAF || k.vkCode == 0xAE, mediaKey = k.vkCode >= 0xAD && k.vkCode <= 0xB7;
            if (mediaKey && k.extra != (IntPtr)INJECT_MARK)
            {
                bool byWheel = volKey && WheelTakesOver(), byM = MKeysTakeOver();
                if (byWheel || byM)
                {
                    int vkv = (int)k.vkCode | 0x1000; long t = DateTime.UtcNow.Ticks; bool isUp = msg == 0x101 || msg == 0x105;
                    ThreadPool.QueueUserWorkItem(_ =>
                    {
                        Thread.Sleep(100);
                        long near = TimeSpan.TicksPerMillisecond * 150;
                        bool eaten = (byWheel && Math.Abs(Interlocked.Read(ref lastWheelTicks) - t) <= near)
                                  || (byM && (Math.Abs(Interlocked.Read(ref lastMJobTicks) - t) <= near || MJobHeld(t)
                                              || MJobHeld(DateTime.UtcNow.Ticks)));
                        if (!eaten) SendVk(vkv, isUp);
                    });
                    return (IntPtr)1;
                }
            }
            if ((k.flags & 0x10) != 0) return CallNextHookEx(IntPtr.Zero, code, wParam, lParam);   // injected keys (ours too)
            int scan = (int)k.scanCode | ((k.flags & 1) != 0 ? 0x100 : 0);
            if (k.vkCode == 0x13) scan = 0x45;            // Pause
            else if (k.vkCode == 0x90) scan = 0x145;      // NumLock
            else if (k.vkCode == 0x2C) scan = 0x137;      // PrintScreen
            bool down = msg == 0x100 || msg == 0x104, up = msg == 0x101 || msg == 0x105;
            bool first = down && held.Add(scan);
            if (first)
            {
                // only when the press changes the picture (it used to cost a frame, and a second of animation, per
                // key press even with ripples off). While the loop is idle it is woken so the ripple starts at once.
                var lit = cfg;
                bool ripple = lit.RippleMode != "off", heat = lit.Effect == "heatmap";
                if (ripple) AddRipple(scan);
                if (heat) AddHeat(KeyIndex(scan));
                if (ripple || heat) { dirty = true; if (!loopAnimating) Wake(); }
            }
            else if (up) held.Remove(scan);

            // macros / remap
            var s = cfg;
            int idx = KeyIndex(scan);
            if (idx >= 0) lastNormalKey = DateTime.UtcNow.Ticks;
            else
            {
                // a key that isn't on the key table (media / volume keys, maybe the numpad's wheel or M keys)
                string sname;
                if (DateTime.UtcNow < learnUntil) { if (first) LearnAdd("vk:" + k.vkCode.ToString("X2"), false); }
                else if (s.SpecialVk.TryGetValue((int)k.vkCode, out sname) && s.Keys.ContainsKey(sname))
                {
                    if (first && !RunSpecial(sname)) return CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
                    if (s.MacrosEnabled && DateTime.UtcNow >= macrosPausedUntil) return (IntPtr)1;
                }
            }
            string action = null;
            bool paused = DateTime.UtcNow < macrosPausedUntil || DateTime.UtcNow < learnUntil;
            if (s.MacrosEnabled && !paused && idx >= 0 && (s.Keys.TryGetValue(KEY_NAMES[idx], out action)
                || (idx == ISO_HASH && s.Keys.TryGetValue(KEY_NAMES[ANSI_BACKSLASH], out action))))
            {
                string a = action.Trim();
                if (a.Equals("disabled", StringComparison.OrdinalIgnoreCase)) return (IntPtr)1;
                if (a.StartsWith("wheel:", StringComparison.OrdinalIgnoreCase))
                {
                    if (first || up) WheelAction(a.Substring(6), !up);     // hold: while the key is down
                    return (IntPtr)1;
                }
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
    static volatile bool donglePresent;   // v1.9.2: the 2.4 GHz dongle is plugged in (also while the cable is used)
    static string usbKind = "-";   // wired | dongle, from the opened device path (STATUS usb=)
    static readonly object logLock = new object();
    // The control port listens on 127.0.0.1, which every Windows user on this PC can reach. A fresh random key is
    // written at every start to control.key in the data folder (readable by this user only); the app and the test
    // scripts put it in front of every request, and requests without it are ignored.
    static string keyPath, controlKey;

    // ---- v1.9.3 battery history -------------------------------------------------------------------
    // One line a minute while the keyboard is connected: local time, keyboard %, charging state, mV (unverified meaning),
    // wired|dongle. Rows older than 90 days are dropped once a day. No key data, only the battery.
    /// <summary>A firmware number as ASUS writes it: LE bytes 04 93 30 00 -> "30.93.04"; "" when all zero / FF.</summary>
    static string Ver(byte[] b, int i)
    {
        if ((b[i] | b[i + 1] | b[i + 2]) == 0 || (b[i] & b[i + 1] & b[i + 2]) == 0xFF) return "";
        return b[i + 2].ToString("X") + "." + b[i + 1].ToString("X2") + "." + b[i].ToString("X2");
    }

    static string historyPath;
    static DateTime historyTrimmed = DateTime.MinValue;
    static void WriteHistory()
    {
        // v1.9.8: only a fresh reading (answered in the last 90 s). While the keyboard sleeps we don't ask it, and the
        // old code kept writing the last value for hours - rows that looked like readings (seen 2026-11-23).
        if (historyPath == null || battery < 0 || (DateTime.UtcNow - batteryReadAt).TotalSeconds > 90) return;
        try
        {
            DateTime t = DateTime.Now;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            if (!File.Exists(historyPath)) File.WriteAllText(historyPath, "time,percent,charging,mv,usb\r\n");
            File.AppendAllText(historyPath, t.ToString("yyyy-MM-dd HH:mm", inv) + "," + battery + "," + batteryState + "," + batteryMv + "," + usbKind + "\r\n");
            if (t.Date != historyTrimmed.Date)
            {
                historyTrimmed = t;
                string cut = t.AddDays(-90).ToString("yyyy-MM-dd HH:mm", inv);
                string[] lines = File.ReadAllLines(historyPath);
                var keep = new List<string>(lines.Length);
                for (int i = 0; i < lines.Length; i++)
                    if (i == 0 || string.CompareOrdinal(lines[i], 0, cut, 0, cut.Length) >= 0) keep.Add(lines[i]);
                if (keep.Count < lines.Length) File.WriteAllLines(historyPath, keep.ToArray());
            }
        }
        catch (Exception ex) { Log("Battery history: " + ex.Message); }
    }
    static void WriteControlKey()
    {
        var bytes = new byte[16];
        using (var rng = new System.Security.Cryptography.RNGCryptoServiceProvider()) rng.GetBytes(bytes);
        string key = BitConverter.ToString(bytes).Replace("-", "");
        try
        {
            var sec = new System.Security.AccessControl.FileSecurity();
            sec.SetAccessRuleProtection(true, false);                 // no inherited rules: this user only
            sec.AddAccessRule(new System.Security.AccessControl.FileSystemAccessRule(
                System.Security.Principal.WindowsIdentity.GetCurrent().User,
                System.Security.AccessControl.FileSystemRights.FullControl, System.Security.AccessControl.AccessControlType.Allow));
            if (File.Exists(keyPath)) File.Delete(keyPath);
            using (var f = File.Create(keyPath, 64, FileOptions.None, sec))
            {
                var b = System.Text.Encoding.ASCII.GetBytes(key);
                f.Write(b, 0, b.Length);
            }
            controlKey = key;
        }
        catch (Exception e) { Log("Could not write control.key (" + e.Message + "); the app can't control the bridge"); }
    }

    static void Log(string msg)
    {
        lock (logLock)
        {
            try
            {
                var fi = new FileInfo(logPath);
                if (fi.Exists && fi.Length > 1000000)
                {
                    string old = logPath + ".old";       // keep the previous megabyte: what led up to a problem is usually there
                    try { File.Delete(old); File.Move(logPath, old); } catch { fi.Delete(); }
                }
                File.AppendAllText(logPath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + msg + Environment.NewLine);
            }
            catch { }   // nowhere left to report a failing log
        }
    }

    // ---- self-check: renders every effect without a keyboard -------------------------------------
    // "ClaymoreIIBridge.exe --selfcheck [file]": no device, no settings file, nothing is sent. Writes one line per case
    // (name, "animates" flag, checksum of the frame) and returns the number of failed checks. build.ps1 runs it.
    static string CheckFrame(System.Text.StringBuilder sb, string name, double t, out byte[] rgb)
    {
        bool anim = Render(startTime.AddSeconds(t), out rgb);
        uint h = 2166136261;
        foreach (byte x in rgb) h = (h ^ x) * 16777619;
        string line = name + " t=" + t.ToString("0.00", CultureInfo.InvariantCulture) + " anim=" + (anim ? 1 : 0) + " " + h.ToString("X8");
        sb.AppendLine(line);
        return line.Substring(line.IndexOf(" anim="));
    }

    static int SelfCheck(string outPath)
    {
        var sb = new System.Text.StringBuilder();
        int fails = 0;
        Action<bool, string> check = (ok, what) => { if (!ok) { fails++; sb.AppendLine("FAIL " + what); } };
        string[] effects = { "static", "breathing", "cycle", "rainbow", "wave", "visor", "gradient", "aurora", "fire", "heatmap" };
        double[] times = { 0, 0.37, 1.9, 12.5 };
        byte[] rgb;
        battery = -1;
        foreach (string sd in new[] { "right", "left" })
        {
            side = sd;
            foreach (string fx in effects)
            {
                var s = new Settings { Effect = fx, RippleMode = "off", Gauge = "off" };
                s.BuildSpecial(); cfg = s;
                lock (heatLock) { Array.Clear(heatVal, 0, heatVal.Length); heatVal[40] = 0.8; heatTime[40] = startTime; }
                string first = null; bool moved = false, anim = false;
                foreach (double t in times)
                {
                    string r = CheckFrame(sb, sd + " effect " + fx, t, out rgb);
                    anim |= r.StartsWith(" anim=1");
                    if (first == null) first = r.Substring(8); else if (r.Substring(8) != first) moved = true;
                }
                bool still = fx == "static" || fx == "gradient";
                check(moved != still, fx + (still ? " must not move" : " must move"));
                check(anim != still, fx + " animates flag");
            }
            // ripples over a static colour, both colour modes; a fixed key and the battery gauge on top
            foreach (string mode in new[] { "auto", "color" })
            {
                var s = new Settings { Base = "static", RippleMode = mode, Gauge = "always" };
                s.Fixed[5] = new byte[] { 1, 2, 3 };
                s.BuildSpecial(); cfg = s;
                battery = 73;
                foreach (double t in times)
                {
                    lock (rippleLock) { ripples.Clear(); ripples.Add(new Ripple { X = 8, Y = 3, T = startTime.AddSeconds(t - 0.2) }); ripples.Add(new Ripple { X = 15, Y = 5, T = startTime.AddSeconds(t - 0.5) }); }
                    string r = CheckFrame(sb, sd + " ripple " + mode, t, out rgb);
                    check(r.StartsWith(" anim=1"), "a live ripple animates");
                    check(rgb[15] == 1 && rgb[16] == 2 && rgb[17] == 3, "fixed key keeps its colour");
                    check(rgb[9] == 0 && rgb[10] == 255 && rgb[11] == 40, "battery gauge on F1");
                }
                lock (rippleLock) ripples.Clear();
                battery = -1;
            }
            // OpenRGB mode: a test grid, then the idle fallback to the built-in effect
            {
                var g = new byte[GRID_LEDS * 3];
                for (int i = 0; i < g.Length; i++) g[i] = (byte)(i * 7 + 3);
                lastGrid = g; lastGridTime = startTime.AddSeconds(1.9);
                var s = new Settings { Base = "follow", RippleMode = "off", Gauge = "off", FollowIdle = "effect" };
                s.BuildSpecial(); cfg = s;
                check(CheckFrame(sb, sd + " follow", 1.9, out rgb).StartsWith(" anim=0"), "OpenRGB frame is still");
                check(CheckFrame(sb, sd + " follow idle", 12.5, out rgb).StartsWith(" anim=1"), "idle fallback animates");
                lastGrid = null; lastGridTime = DateTime.MinValue;
            }
        }
        blackout = true;
        CheckFrame(sb, "blackout", 1, out rgb);
        check(Array.TrueForAll(rgb, x => x == 0), "blackout is black");
        blackout = false;
        sb.AppendLine(fails == 0 ? "OK" : "FAILED " + fails);
        if (outPath != null) File.WriteAllText(outPath, sb.ToString()); else Console.Write(sb.ToString());
        return fails;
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
            else if (args[i] == "--selfcheck") return SelfCheck(i + 1 < args.Length ? args[i + 1] : null);
            else if (args[i] == "--numpad" && i + 1 < args.Length) { forcedSide = args[++i]; side = forcedSide; cmdLineSide = true; }
            else if (args[i] == "--universe" && i + 1 < args.Length) universe = int.Parse(args[++i]);
        }
        // settings + log: %LOCALAPPDATA%\ClaymoreIIControl (CLAYMORE_DATA overrides; the portable zip — a Portable.txt
        // next to the exe — keeps them in a Data folder beside it). The app uses the same rule.
        string dir = Environment.GetEnvironmentVariable("CLAYMORE_DATA");
        string exeDir = AppDomain.CurrentDomain.BaseDirectory;
        if (string.IsNullOrEmpty(dir) && File.Exists(Path.Combine(exeDir, "Portable.txt"))) dir = Path.Combine(exeDir, "Data");
        if (string.IsNullOrEmpty(dir))
            dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ClaymoreIIControl");
        try { Directory.CreateDirectory(dir); } catch { }
        iniPath = Path.Combine(dir, "ClaymoreIIBridge.ini");
        logPath = Path.Combine(dir, "ClaymoreIIBridge.log");
        keyPath = Path.Combine(dir, "control.key");
        historyPath = Path.Combine(dir, "battery-history.csv");
        if (test) return Test();

        bool created;
        using (new Mutex(true, "Local\\ClaymoreIIBridge", out created))
        {
            if (!created) { Log("Another instance is already running; exiting"); return 0; }
            try
            {
                WriteControlKey();
                LoadSettings();
                WatchSettings();
                // key hook in this process (ripples + macros); keyboard/effects loop on a worker thread
                // The hook has a thread of its own that does nothing else: every key press on the PC waits for it, so it
                // must never share a thread with work that can block (sleep / shutdown handling, the on-screen note).
                hookDelegate = KeyHook;
                var hookThread = new Thread(() =>
                {
                    if (SetWindowsHookEx(13, hookDelegate, GetModuleHandle(null), 0) == IntPtr.Zero)
                    { Log("Keyboard hook failed (ripples/macros off): " + Marshal.GetLastWin32Error()); return; }
                    Application.Run();                       // message loop: Windows delivers the hook calls through it
                });
                hookThread.IsBackground = true; hookThread.Name = "key hook"; hookThread.Start();
                // foreground-window events for app rules (EVENT_SYSTEM_FOREGROUND, delivered on this thread's message loop)
                winEventDelegate = ForegroundChanged;
                if (SetWinEventHook(3, 3, IntPtr.Zero, winEventDelegate, 0, 0, 0) == IntPtr.Zero) Log("Foreground hook failed (app rules off)");
                var worker = new Thread(() => { try { BridgeLoop(); } catch (Exception e) { Log("Fatal: " + e); Environment.Exit(1); } });
                worker.IsBackground = true; worker.Start();
                Log("Started (keyboard, effects, ripples, macros)");
                uiWindow = new PowerWindow();
                Application.Run(uiWindow);
                return 0;
            }
            catch (Exception e) { Log("Fatal: " + e); return 1; }
        }
    }
}
