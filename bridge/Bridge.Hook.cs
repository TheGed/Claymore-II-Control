// Claymore II Control bridge — The low-level key hook: ripples on key presses, macros and remaps, sending keys.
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

    // v1.9.11: mouse buttons as a key action ("mouse:left|right|middle|back|forward"; Armoury's "Mouse function").
    // A key with it acts like that button: pressed while the key is held. MOUSEINPUT layout for x64 (INPUT = 40 bytes).
    [StructLayout(LayoutKind.Explicit, Size = 40)]
    struct MINPUT { [FieldOffset(0)] public uint type; [FieldOffset(8)] public int dx; [FieldOffset(12)] public int dy; [FieldOffset(16)] public uint mouseData; [FieldOffset(20)] public uint dwFlags; [FieldOffset(24)] public uint time; [FieldOffset(32)] public IntPtr extra; }
    [DllImport("user32.dll", EntryPoint = "SendInput", SetLastError = true)] static extern uint SendMouseInput(uint n, MINPUT[] inputs, int size);
    static bool IsMouseButton(string b) { b = b.Trim().ToLowerInvariant(); return b == "left" || b == "right" || b == "middle" || b == "back" || b == "forward"; }
    static void SendMouse(string button, bool up)
    {
        uint f, data = 0;
        switch (button.Trim().ToLowerInvariant())
        {
            case "left": f = up ? 0x4u : 0x2u; break;
            case "right": f = up ? 0x10u : 0x8u; break;
            case "middle": f = up ? 0x40u : 0x20u; break;
            case "back": f = up ? 0x100u : 0x80u; data = 1; break;          // XBUTTON1
            case "forward": f = up ? 0x100u : 0x80u; data = 2; break;       // XBUTTON2
            default: return;
        }
        SendMouseInput(1, new[] { new MINPUT { type = 0, dwFlags = f, mouseData = data, extra = (IntPtr)INJECT_MARK } }, Marshal.SizeOf(typeof(MINPUT)));
    }

    static void RunAction(string action)
    {
        try
        {
            int colon = action.IndexOf(':');
            string kind = (colon < 0 ? action : action.Substring(0, colon)).Trim().ToLowerInvariant();
            string arg = colon < 0 ? "" : action.Substring(colon + 1).Trim();
            // v1.9.4: "focus:toggle|skip|stop" = a key job for the app's focus timer; the app reads the count
            if (kind == "focus") { CountFocus(arg); return; }
            // v1.9.18 F4: microphone mute (the Macros list writes it as media:micmute)
            if (kind == "mic" || (kind == "media" && arg.Equals("micmute", StringComparison.OrdinalIgnoreCase))) { MicAction(kind == "mic" ? arg : "toggle"); return; }
            var list = new List<INPUT>();
            if (kind == "key" || kind == "media")
            {
                var vks = new List<int>();
                foreach (var part in arg.Split('+')) { int v; if (VK.TryGetValue(part.Trim(), out v)) vks.Add(v); }
                foreach (var v in vks) list.Add(KeyInput(v, false));
                for (int i = vks.Count - 1; i >= 0; i--) list.Add(KeyInput(vks[i], true));
            }
            else if (kind == "text") AddTextInputs(list, ExpandTextFields(arg));   // v1.9.19 F8: {date} {time} {clipboard}
            else if (kind == "seq") { RunSeq(action.Trim(), arg); return; }       // v1.9.19 F7: recorded steps
            else if (kind == "wheel") { WheelPress(arg); return; }
            else if (kind == "mouse") { SendMouse(arg, false); SendMouse(arg, true); return; }      // v1.9.11: a click
            else if (kind == "run" && arg.Length > 0)
            {
                if (!RunAllowed(arg)) { Log("Macro: refused to open a network path or an unknown link type (only local programs / files and http(s) links)"); return; }
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(arg) { UseShellExecute = true });
                return;
            }
            if (list.Count > 0) SendInput((uint)list.Count, list.ToArray(), Marshal.SizeOf(typeof(INPUT)));
        }
        catch (Exception e) { Log("Macro failed: " + e.Message); }
    }

    /// <summary>v1.9.15 (review S2): what a run: macro may open. Allowed: http(s) links, a bare program name
    /// ("notepad.exe", found by Windows), or a path on a local drive ("C:\Games\game.exe"). Refused: network paths
    /// (\\host\share, also as \\?\UNC), relative paths with folders, and every other link type (ms-..., file:, ...).</summary>
    static bool RunAllowed(string arg)
    {
        string a = arg.Trim();
        if (a.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || a.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) return true;
        if (a.StartsWith("\\\\") || a.StartsWith("//")) return false;                      // UNC, \\?\ and \\.\ device paths
        bool drive = a.Length >= 3 && char.IsLetter(a[0]) && a[1] == ':' && (a[2] == '\\' || a[2] == '/');
        if (drive)
        {
            try { return new DriveInfo(a.Substring(0, 1)).DriveType != DriveType.Network; }   // a mapped network drive counts as network
            catch { return false; }
        }
        return a.IndexOfAny(new[] { '\\', '/', ':' }) < 0;                                   // bare name only
    }

    // ---- v1.9.11 P1 safeguards (user, 2026-11-26: on the dongle, while typing with Type heat, keys stayed pressed and
    // the lights stuttered until the dongle was replugged). A key-up the keyboard sent can be lost when the radio link
    // drops; Windows then keeps the key pressed (and repeats it). On every link drop / link-up / momentary unlink the
    // bridge lets go of every key our hook still sees held. Only the count is logged, never which keys.
    static void ReleaseHeld(string why)
    {
        int[] keys;
        lock (held) { keys = new int[held.Count]; held.CopyTo(keys); held.Clear(); }
        if (keys.Length == 0) return;
        var list = new List<INPUT>();
        foreach (int sc in keys)
            list.Add(new INPUT { type = 1, wScan = (ushort)(sc & 0xFF), dwFlags = (uint)(0x8 | 0x2 | ((sc & 0x100) != 0 ? 0x1 : 0)), extra = (IntPtr)INJECT_MARK });
        try { SendInput((uint)list.Count, list.ToArray(), Marshal.SizeOf(typeof(INPUT))); } catch { }
        Log("Released " + keys.Length + " held key(s) so none stays pressed (" + why + ")");
    }

    // ---- v1.9.15 (review F9) panic keys: holding BOTH Ctrl keys + Esc for 2 s turns macros and key changes off (saved
    // in the settings, so they stay off until the user turns them on again in the app) and shows a note. A remap of
    // Enter or Ctrl can then never lock anyone out. Only physical keys count (injected ones are skipped above), and the
    // check runs before the macros, so it works even when these keys themselves are remapped. Stored hardware remaps
    // (hw:) live in the keyboard and are not touched.
    static long panicSince;
    static void PanicCheck()
    {
        bool all; lock (held) all = held.Contains(0x01) && held.Contains(0x1D) && held.Contains(0x11D);
        if (!all) { panicSince = 0; return; }
        long now = DateTime.UtcNow.Ticks;
        if (panicSince == 0) { panicSince = now; return; }
        if (panicSince < 0 || now - panicSince < TimeSpan.TicksPerSecond * 2) return;
        panicSince = -1;                                  // once per hold
        StopSequences();                                  // v1.9.19: a recorded macro playing again and again stops too
        ThreadPool.QueueUserWorkItem(_ =>
        {
            try { SetIniValue(iniPath, "macros", "enabled", "false"); } catch (Exception e) { Log("Panic keys: could not save (" + e.Message + ")"); }
            settingsTouched = true; Wake();
            Log("Panic keys (both Ctrl + Esc): macros and key changes turned off");
            var t = new Thread(() => MessageBox.Show("Macros and key changes are off now (you held both Ctrl keys + Esc).\n\n" +
                "Turn them on again in Claymore II Control › Macros & Wheel.", "Claymore II Control", MessageBoxButtons.OK,
                MessageBoxIcon.Information, MessageBoxDefaultButton.Button1, MessageBoxOptions.DefaultDesktopOnly));
            t.IsBackground = true; t.SetApartmentState(ApartmentState.STA); t.Start();
        });
    }

    /// <summary>Sets one value in an .ini (adds the section / key when missing); used by the panic keys.</summary>
    static void SetIniValue(string path, string section, string key, string value)
    {
        var lines = new List<string>(File.Exists(path) ? File.ReadAllLines(path) : new string[0]);
        int sec = -1, end = lines.Count;
        for (int i = 0; i < lines.Count; i++)
        {
            string t = lines[i].Trim();
            if (t.StartsWith("["))
            {
                if (sec >= 0) { end = i; break; }
                if (t.Trim('[', ']').Trim().Equals(section, StringComparison.OrdinalIgnoreCase)) sec = i;
                continue;
            }
            int eq = t.IndexOf('=');
            if (sec >= 0 && eq > 0 && t.Substring(0, eq).Trim().Equals(key, StringComparison.OrdinalIgnoreCase)) { lines[i] = key + " = " + value; File.WriteAllLines(path, lines.ToArray()); return; }
        }
        if (sec < 0) { lines.Add(""); lines.Add("[" + section + "]"); lines.Add(key + " = " + value); }
        else lines.Insert(end, key + " = " + value);
        File.WriteAllLines(path, lines.ToArray());
    }

    // the hook must stay fast (Windows drops a slow hook and keys feel stuck): the slowest call is logged once a minute
    static long hookMaxTicks;
    static IntPtr KeyHook(int code, IntPtr wParam, IntPtr lParam)
    {
        long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
        try { return KeyHookBody(code, wParam, lParam); }
        finally { long d = System.Diagnostics.Stopwatch.GetTimestamp() - t0; if (d > hookMaxTicks) hookMaxTicks = d; }
    }
    static void HookTimingLog()
    {
        long ms = hookMaxTicks * 1000 / System.Diagnostics.Stopwatch.Frequency; hookMaxTicks = 0;
        if (ms >= 15) Log("Slowest key hook call in the last minute: " + ms + " ms (should stay under 15)");
    }

    static IntPtr KeyHookBody(int code, IntPtr wParam, IntPtr lParam)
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
            if (up) LangKeyUp();                         // v1.12 F3: Win + Space / Alt + Shift may have switched the language
            // v1.9.11 gaming mode (per profile): Alt + Tab / Alt + F4 swallowed (LLKHF_ALTDOWN = 0x20). Only the Tab / F4
            // press is dropped; Alt itself goes through. Paused while the app records a key.
            var gm = cfg;
            if ((gm.BlockAltTab || gm.BlockAltF4) && (k.flags & 0x20) != 0 && DateTime.UtcNow >= macrosPausedUntil &&
                ((gm.BlockAltTab && k.vkCode == 0x09) || (gm.BlockAltF4 && k.vkCode == 0x73)))
                return (IntPtr)1;
            bool first; lock (held) first = down && held.Add(scan);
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
            else if (up) lock (held) held.Remove(scan);
            if (down && (scan == 0x01 || scan == 0x1D || scan == 0x11D)) PanicCheck();   // v1.9.15 panic keys (key repeat keeps calling it)
            else if (up && panicSince != 0 && (scan == 0x01 || scan == 0x1D || scan == 0x11D)) panicSince = 0;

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
            // v1.12 F5 tap / hold (Bridge.Macros.cs): a key let go or auto-repeating while it is ours, another key deciding
            // a waiting press, then a new press of a key with a [hold] job
            if (idx >= 0 && thCount > 0)
            {
                if (up && TapHoldUp(idx)) return (IntPtr)1;
                if (down && !first && TapHoldIsHeld(idx)) return (IntPtr)1;
            }
            if (first && thPendingAny && idx >= 0 && TapHoldDecideOther(idx) && !s.Keys.ContainsKey(KEY_NAMES[idx]) && !s.Hold.ContainsKey(KEY_NAMES[idx]))
            {
                SendVk((int)k.vkCode | ((k.flags & 1) != 0 ? 0x1000 : 0), false);   // after the held key, in that order
                return (IntPtr)1;
            }
            string holdJob;
            if (first && s.MacrosEnabled && !paused && idx >= 0 && s.Hold.TryGetValue(KEY_NAMES[idx], out holdJob))
            {
                TapHoldDown(idx, (int)k.vkCode | ((k.flags & 1) != 0 ? 0x1000 : 0), holdJob.Trim(), s);
                return (IntPtr)1;
            }
            if (s.MacrosEnabled && !paused && idx >= 0 && (s.Keys.TryGetValue(KEY_NAMES[idx], out action)
                || (idx == ISO_HASH && s.Keys.TryGetValue(KEY_NAMES[ANSI_BACKSLASH], out action))))
            {
                string a = action.Trim();
                // v1.9.11: "hw:..." = stored in the keyboard itself; the keyboard already sends the new key, so let it be
                if (a.StartsWith("hw:", StringComparison.OrdinalIgnoreCase)) return CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
                if (a.Equals("disabled", StringComparison.OrdinalIgnoreCase)) return (IntPtr)1;
                if (a.StartsWith("wheel:", StringComparison.OrdinalIgnoreCase))
                {
                    if (first || up) WheelAction(a.Substring(6), !up);     // hold: while the key is down
                    return (IntPtr)1;
                }
                if (a.StartsWith("mouse:", StringComparison.OrdinalIgnoreCase) && IsMouseButton(a.Substring(6)))
                {
                    if (first || up) SendMouse(a.Substring(6), up);   // held like the button (no auto-repeat clicks)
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
}
