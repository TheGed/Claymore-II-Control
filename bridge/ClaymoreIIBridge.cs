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
// Local port (127.0.0.1 only): 5568 E1.31 in. The Claymore II Control app talks over a named pipe (v1.10, Bridge.Pipe.cs).
//
// Keyboard protocol (learned from SignalRGB's public Claymore II plugin, re-implemented):
//   HID interface 1, usage page 0xFF00, 65-byte output reports:
//   [00, C0, 81, 0x90 - 0x0F*n, 00] + 15 x (key_index, R, G, B), 8 packets per frame.
// Detachable numpad: side from the 0x12 status reply (byte 17) and live events [03 81 04 00 side] on
// usage page 0xFFC0. 0x00 = left, 0x01/0xFF = right.
// Onboard profiles, battery indicator and power settings: see docs/protocol.md (from OpenRGB and ASUS's own
// GearLink code for the same command family, verified on the keyboard).
//
// Build:  csc /platform:x64 /target:winexe /r:System.Windows.Forms.dll /out:ClaymoreIIBridge.exe *.cs
// Files (v1.9.10): this one = key tables, Win32 HID, log, battery history, self-check, entry; Bridge.Keyboard.cs,
// Bridge.Numpad.cs, Bridge.Settings.cs, Bridge.Effects.cs, Bridge.Loop.cs, Bridge.Hook.cs = the rest by area.
// v1.9.11: Bridge.Hardware.cs = things stored in the keyboard (HW key / macro) and the dongle re-pairing.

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
    const int GRID_W = 21, GRID_H = 7, GRID_LEDS = GRID_W * GRID_H;
    const int E131_PORT = 5568;
    static int CONTROL_PORT = 5570;                      // v1.10: only the sandbox id (CLAYMORE_PORT, default 5580) in its pipe name
    const string VERSION = "2.0.7";
    static volatile byte[] lastFrame;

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
    // v1.24 (review COD-4): overlapped writes on the control handle, so every write has a time limit
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool WriteFile(SafeFileHandle h, IntPtr buf, int len, IntPtr written, IntPtr ov);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetOverlappedResult(SafeFileHandle h, IntPtr ov, out int done, bool wait);

    static IEnumerable<string> HidPaths()
    {
        Guid g; HidD_GetHidGuid(out g);
        IntPtr info = SetupDiGetClassDevs(ref g, null, IntPtr.Zero, 0x12);
        if (info == IntPtr.Zero || info == new IntPtr(-1)) yield break;   // v2.0.4 (Neon review #3): INVALID_HANDLE_VALUE
        try
        {
            for (int i = 0; ; i++)
            {
                var d = new SP_DEVICE_INTERFACE_DATA(); d.cbSize = Marshal.SizeOf(d);
                if (!SetupDiEnumDeviceInterfaces(info, IntPtr.Zero, ref g, i, ref d)) yield break;
                int need; SetupDiGetDeviceInterfaceDetail(info, ref d, IntPtr.Zero, 0, out need, IntPtr.Zero);
                if (need < 8) continue;                  // v2.0.4 (Neon review #3): no size = no detail; never write past a tiny buffer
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


    // ---- logging / entry --------------------------------------------------------------------
    static string logPath;
    static volatile bool donglePresent;   // v1.9.2: the 2.4 GHz dongle is plugged in (also while the cable is used)
    static string usbKind = "-";   // wired | dongle, from the opened device path (STATUS usb=)
    static readonly object logLock = new object();
    // v1.10 (D1): the app talks over a named pipe for this Windows user only (Bridge.Pipe.cs); the v1.9 control.key
    // (keyPath) is deleted at start.
    static bool safeStart;                               // v1.9.15 --safe
    static string keyPath;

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
        int frames = Interlocked.Exchange(ref framesSent, 0);      // v2.0.7: also when this minute gets no row
        // v1.9.8: only a fresh reading (answered in the last 90 s). While the keyboard sleeps we don't ask it, and the
        // old code kept writing the last value for hours - rows that looked like readings (seen 2026-11-23).
        if (historyPath == null || battery < 0 || (DateTime.UtcNow - batteryReadAt).TotalSeconds > 90) return;
        try
        {
            DateTime t = DateTime.Now;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            if (!File.Exists(historyPath)) File.WriteAllText(historyPath, "time,percent,charging,mv,usb,light,frames\r\n");   // v1.9.11: + light; v2.0.7: + frames = lighting frames sent in that minute (older rows have 5 / 6 columns)
            File.AppendAllText(historyPath, t.ToString("yyyy-MM-dd HH:mm", inv) + "," + battery + "," + batteryState + "," + batteryMv + "," + usbKind + "," + TakeLight() + "," + frames + "\r\n");
            if (t.Date != historyTrimmed.Date)
            {
                historyTrimmed = t;
                string cut = t.AddDays(-90).ToString("yyyy-MM-dd HH:mm", inv);
                string[] lines = File.ReadAllLines(historyPath);
                var keep = new List<string>(lines.Length);
                for (int i = 0; i < lines.Length; i++)
                    if (i == 0 || string.CompareOrdinal(lines[i], 0, cut, 0, cut.Length) >= 0) keep.Add(lines[i]);
                if (keep.Count < lines.Length) WriteAtomic(historyPath, keep.ToArray());   // v1.20 (COD-8)
            }
        }
        catch (Exception ex) { Log("Battery history: " + ex.Message); }
    }
    // v1.23 (owner: "show the gaps in the battery chart as flat lines, a colour for PC off, app off and sleep"): one line
    // per start / quit / shutdown / sleep / wake in battery-events.csv ("time,event"), so the app can tell why there
    // were no readings. Kept 90 days (trimmed at start). Nothing about keys or programs.
    static string eventsPath;
    static void PowerEvent(string what)
    {
        if (eventsPath == null || !cfg.BatteryHistory) return;
        try
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            if (!File.Exists(eventsPath)) File.WriteAllText(eventsPath, "time,event\r\n");
            File.AppendAllText(eventsPath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", inv) + "," + what + "\r\n");
        }
        catch (Exception ex) { Log("Battery events: " + ex.Message); }
    }
    static void TrimEvents()
    {
        try
        {
            if (eventsPath == null || !File.Exists(eventsPath)) return;
            string cut = DateTime.Now.AddDays(-90).ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture);
            string[] lines = File.ReadAllLines(eventsPath);
            var keep = new List<string>(lines.Length);
            for (int i = 0; i < lines.Length; i++)
                if (i == 0 || string.CompareOrdinal(lines[i], 0, cut, 0, cut.Length) >= 0) keep.Add(lines[i]);
            if (keep.Count < lines.Length) WriteAtomic(eventsPath, keep.ToArray());
        }
        catch (Exception ex) { Log("Battery events: " + ex.Message); }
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
        // v1.9.19 F8: text fields (the clipboard is not read here) and line breaks as Enter
        check(ExpandTextFields("a{DATE}b") == "a" + DateTime.Now.ToString("d", CultureInfo.CurrentCulture) + "b", "{date} field");
        check(ExpandTextFields("{x}{time") == "{x}{time", "unknown fields stay as written");
        { var l = new List<INPUT>(); AddTextInputs(l, "a\r\nb\tc"); check(l.Count == 10 && l[2].wVk == 0x0D && l[6].wVk == 0x09, "line break = Enter, tab = Tab"); }
        blackout = true;
        CheckFrame(sb, "blackout", 1, out rgb);
        check(Array.TrueForAll(rgb, x => x == 0), "blackout is black");
        blackout = false;
        // v2.0.7: dongle brightness: half the light on the dongle, all of it on the cable
        {
            string usb = usbKind; var c0 = cfg; byte[] full, dim;
            var c1 = new Settings { Effect = "static", Base = "static", BaseColor = new byte[] { 200, 100, 50 }, RippleMode = "off", Gauge = "off", DongleDim = true, DongleLevel = 0.5 };
            c1.BuildSpecial(); cfg = c1;
            usbKind = "wired"; Render(DateTime.UtcNow, out full); full = (byte[])full.Clone();
            usbKind = "dongle"; Render(DateTime.UtcNow, out dim); dim = (byte[])dim.Clone();
            bool half = false; for (int i = 0; i < full.Length; i++) { if (dim[i] != full[i] / 2) { half = false; break; } if (full[i] > 0) half = true; }
            check(half, "dongle brightness 50 % halves every light");
            usbKind = usb; cfg = c0;
        }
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
            else if (args[i] == "--sandbox") sandbox = true;
            else if (args[i] == "--safe") safeStart = true;         // v1.9.15 (review F9): macros, key changes and gaming mode off for this run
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
        if (sandbox)
        {
            // v1.9.10: never on the user's own data folder or port
            string std = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ClaymoreIIControl");
            if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("CLAYMORE_DATA")) || string.Equals(Path.GetFullPath(dir).TrimEnd('\\'), std, StringComparison.OrdinalIgnoreCase)) return 2;
            int port; CONTROL_PORT = int.TryParse(Environment.GetEnvironmentVariable("CLAYMORE_PORT"), out port) && port > 1024 && port != 5570 && port != E131_PORT ? port : 5580;
        }
        try { Directory.CreateDirectory(dir); } catch { }
        iniPath = Path.Combine(dir, "ClaymoreIIBridge.ini");
        logPath = Path.Combine(dir, "ClaymoreIIBridge.log");
        keyPath = Path.Combine(dir, "control.key");
        historyPath = Path.Combine(dir, "battery-history.csv");
        eventsPath = Path.Combine(dir, "battery-events.csv");      // v1.23
        sidePath = Path.Combine(dir, "numpad-side.txt");   // v1.16: last known numpad side, shown until the keyboard answers
        LoadLastSide();
        if (test) return Test();

        // v2.0.6 (review): an error nobody caught on a pool / reader thread ends the bridge: say so in the log (it used to
        // stop without a line) and let go of keys first
        AppDomain.CurrentDomain.UnhandledException += (o, e) => { try { Log("Fatal (unhandled): " + e.ExceptionObject); PowerEvent("fatal"); ReleaseRemaps("fatal"); } catch { } };

        bool created;
        // v1.10: one mutex per sandbox id, so test runs in parallel (other checkouts) don't block each other
        using (new Mutex(true, sandbox ? "Local\\ClaymoreIIBridgeSandbox-" + CONTROL_PORT : "Local\\ClaymoreIIBridge", out created))
        {
            if (!created) { Log("Another instance is already running; exiting"); return 0; }
            try
            {
                StartPipeServer();          // v1.10 (D1): app control over a named pipe (Bridge.Pipe.cs)
                LoadSettings();
                TrimEvents(); PowerEvent("start");                       // v1.23
                WatchSettings();
                // key hook in this process (ripples + macros); keyboard/effects loop on a worker thread
                // The hook has a thread of its own that does nothing else: every key press on the PC waits for it, so it
                // must never share a thread with work that can block (sleep / shutdown handling, the on-screen note).
                hookDelegate = KeyHook;
                if (!sandbox)                                // v1.9.10: the sandbox hooks nothing (FRONT tells it the program in front)
                {
                var hookThread = new Thread(() =>
                {
                    hookThreadId = GetCurrentThreadId();
                    hookHandle = SetWindowsHookEx(13, hookDelegate, GetModuleHandle(null), 0);
                    if (hookHandle == IntPtr.Zero)
                    { Log("Keyboard hook failed (ripples/macros off): " + Marshal.GetLastWin32Error()); return; }
                    Application.AddMessageFilter(new RehookFilter());   // v1.20 (COD-5): "install the hook again" messages
                    Application.Run();                       // message loop: Windows delivers the hook calls through it
                });
                hookThread.IsBackground = true; hookThread.Name = "key hook"; hookThread.Start();
                // foreground-window events for app rules (EVENT_SYSTEM_FOREGROUND, delivered on this thread's message loop)
                winEventDelegate = ForegroundChanged;
                if (SetWinEventHook(3, 3, IntPtr.Zero, winEventDelegate, 0, 0, 0) == IntPtr.Zero) Log("Foreground hook failed (app rules off)");
                }
                // v1.20 (review COD-6): one unexpected error no longer ends the bridge: the loop starts again; only 5
                // errors within a minute end it (the sign-in task then restarts it, up to 3 times)
                var worker = new Thread(() =>
                {
                    var fails = new Queue<DateTime>();
                    while (true)
                    {
                        try { BridgeLoop(); return; }
                        catch (Exception e)
                        {
                            DateTime t = DateTime.UtcNow;
                            fails.Enqueue(t);
                            while (fails.Count > 0 && (t - fails.Peek()).TotalSeconds > 60) fails.Dequeue();
                            if (fails.Count >= 5) { Log("Fatal (5 errors within a minute): " + e); PowerEvent("fatal"); EndSequences(); ReleaseRemaps("fatal"); Environment.Exit(1); }
                            Log("Worker loop error, starting it again: " + e);
                            dirty = true; resendFrame = true;
                            Thread.Sleep(1000);
                        }
                    }
                });
                worker.IsBackground = true; worker.Start();
                Log(sandbox ? "Started in the sandbox (simulated keyboard, no key hook, sandbox id " + CONTROL_PORT + ")" : "Started (keyboard, effects, ripples, macros)");
                uiWindow = new PowerWindow();
                if (!sandbox) StartRawInput();         // v2.0.1: ripples / heat only from the Claymore (Bridge.RawInput.cs)
                Application.Run(uiWindow);
                return 0;
            }
            catch (Exception e) { Log("Fatal: " + e); return 1; }
        }
    }
}
