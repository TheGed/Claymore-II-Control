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
        add(0x5B | 0x1000, new[] { "Win", "LeftWin" }); add(0x5C | 0x1000, new[] { "RightWin" }); add(0x5D | 0x1000, new[] { "Menu", "Apps" });   // v2.0.5: RightWin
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

    [DllImport("user32.dll")] static extern uint MapVirtualKey(uint code, uint mapType);

    /// <summary>v2.0.5 (owner: Tab / Shift / Ctrl from macros sometimes stayed held in a browser): a key we send looks
    /// like one from a real keyboard. Shift / Ctrl / Alt go out as the LEFT key (VK_LSHIFT ...), and every key carries
    /// its scan code, as a keyboard's own presses do; before, a bare VK_SHIFT with scan code 0 came in, and programs
    /// that follow the left / right keys or the scan codes could lose track of its release. Media keys stay as they were.</summary>
    static INPUT KeyInput(int vk, bool up)
    {
        int v = vk & 0xFF;
        if (v == 0x10) v = 0xA0; else if (v == 0x11) v = 0xA2; else if (v == 0x12) v = 0xA4;
        ushort sc = 0;
        if (v < 0xA6 || (v >= 0xBA && v <= 0xFE)) { try { sc = (ushort)(MapVirtualKey((uint)v, 0) & 0xFF); } catch { } }
        var i = new INPUT { type = 1, wVk = (ushort)v, wScan = sc, extra = (IntPtr)INJECT_MARK };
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
            action = action.Trim();
            int colon = action.IndexOf(':');
            string rawKind = colon < 0 ? action : action.Substring(0, colon);
            // v1.20 (review SEC-2): a kind is one plain word; "run :x" or "run\t:x" is refused, not read as "run"
            if (rawKind.Length == 0) return;
            if (rawKind.Trim().Length != rawKind.Length || rawKind.IndexOfAny(new[] { ' ', '\t' }) >= 0) { Log("Macro: refused a job with a space in its kind"); return; }
            string kind = rawKind.ToLowerInvariant();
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
    // v2.0.6 (review): only = the keys the guard checked (one pressed in between stays held); ghosts = the Claymore still
    // had keys down, so Windows' keyboard driver goes on repeating them (GhostRepeat). They go up as the virtual key the
    // hook saw: Right Shift and NumLock have no scan code of their own to send them by.
    static void ReleaseHeld(string why, int[] only = null, bool ghosts = false)
    {
        var list = new List<INPUT>();
        ReleaseRemaps(why);                                // v1.20 (COD-1): their ups are lost too
        for (int i = 0; i < 4; i++) Interlocked.Exchange(ref mJobHeldSince[i], 0);
        long now = DateTime.UtcNow.Ticks;
        lock (held)
        {
            var keys = only;
            if (keys == null) { keys = new int[held.Count]; held.CopyTo(keys); }
            foreach (int sc in keys)
            {
                int vk; long since;
                if (!held.Remove(sc)) continue;
                if (heldVk.TryGetValue(sc, out vk)) list.Add(KeyInput(vk, true));
                if (ghosts && heldSince.TryGetValue(sc, out since)) ghosts_[sc] = new Ghost { Released = now, Until = Math.Max(now, since + RepeatDelayTicks()) + RepeatGapTicks() };
                heldSince.Remove(sc); heldVk.Remove(sc);
            }
        }
        if (list.Count == 0) return;
        try { SendInput((uint)list.Count, list.ToArray(), Marshal.SizeOf(typeof(INPUT))); } catch { }
        Log("Released " + list.Count + " held key(s) so none stays down (" + why + ")");   // v1.20 (COD-11): "pressed" is filtered out of bug reports
    }

    // ---- v2.0.5 (owner: Tab / Shift / Ctrl sometimes stayed held, on the dongle): a key-up lost on the radio leaves
    // Windows (and a remap such as PageDown -> Tab) holding the key. The keyboard also sends the state of every key as a
    // bitmap (report 03 on 0xFFC0; desk test 2026-12-15 on the dongle: its count matched the keys the hook saw held at
    // every step, Shift + A and Ctrl included, and it reads 0 when all are up). When it reads 0 and, 200 ms later, no
    // newer report came but the hook still holds keys pressed before it, those keys are let go (ReleaseHeld). The key's
    // own auto-repeat that may still come from Windows' keyboard driver is swallowed while it runs on without a gap.
    // Only counts are kept, never which key. [input] stuck_guard = false turns it off.
    static readonly Dictionary<int, long> heldSince = new Dictionary<int, long>();   // under the held lock: first down
    static readonly Dictionary<int, int> heldVk = new Dictionary<int, int>();         // under the held lock: its virtual key (0x1000 = extended)
    sealed class Ghost { public long Released, Until; public bool Sure; }              // Sure = a first repeat was told from a new press
    static readonly ManualResetEvent ksBitsEvent = new ManualResetEvent(false);        // set by a report 03 with bits (GhostRepeat waits on it)
    static readonly Dictionary<int, Ghost> ghosts_ = new Dictionary<int, Ghost>();    // under the held lock: let go by us, maybe still repeating
    static long ksEmptyTicks;                                                          // the newest report 03, 0 = it had bits
    static long ksBitsTicks;                                                           // v2.0.6: when a report 03 last had bits
    [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint action, uint param, out int value, uint winIni);
    /// <summary>Windows' keyboard repeat delay (0-3 = 250-1000 ms) and the gap allowed between two repeats (speed 0-31 =
    /// 2.5-30 a second), with room for a busy PC.</summary>
    static long RepeatDelayTicks()
    {
        int d; if (!SystemParametersInfo(0x16, 0, out d, 0)) d = 1;
        return TimeSpan.TicksPerMillisecond * 250 * (Math.Max(0, Math.Min(3, d)) + 1);
    }
    static long RepeatGapTicks()
    {
        int v; if (!SystemParametersInfo(0x0A, 0, out v, 0)) v = 31;
        double ms = 1000 / (2.5 + Math.Max(0, Math.Min(31, v)) * 27.5 / 31);
        return (long)(TimeSpan.TicksPerMillisecond * Math.Max(120, ms * 1.5 + 60));
    }
    static System.Threading.Timer stuckTimer;

    static void KeyStateReport(int bits)
    {
        long now = DateTime.UtcNow.Ticks;
        if (bits != 0) { Interlocked.Exchange(ref ksBitsTicks, now); Interlocked.Exchange(ref ksEmptyTicks, 0); ksBitsEvent.Set(); return; }
        Interlocked.Exchange(ref ksEmptyTicks, now);
        if (!cfg.StuckGuard) return;
        lock (held) if (held.Count == 0) return;
        if (stuckTimer == null) Interlocked.CompareExchange(ref stuckTimer, new System.Threading.Timer(_ => StuckCheck(), null, Timeout.Infinite, Timeout.Infinite), null);
        stuckTimer.Change(200, Timeout.Infinite);
    }

    static void StuckCheck()
    {
        try
        {
            long empty = Interlocked.Read(ref ksEmptyTicks);
            if (empty == 0 || !cfg.StuckGuard) return;
            int[] keys;
            lock (held)
            {
                if (held.Count == 0) return;
                foreach (int sc in held) { long t; if (!heldSince.TryGetValue(sc, out t) || t > empty - TimeSpan.TicksPerMillisecond * 30) return; }
                keys = new int[held.Count]; held.CopyTo(keys);
            }
            ReleaseHeld("the keyboard says no key is held", keys, true);
        }
        catch (Exception e) { Log("Stuck-key check: " + e.Message); }
    }

    /// <summary>A down from Windows for a key we let go: true while it is the driver's auto-repeat running on. v2.0.6
    /// (review): the first repeat may come only after Windows' repeat delay (up to 1 s after the press), the next ones a
    /// repeat gap apart. A real new press shows up in the keyboard's own key-state report: when none came since the
    /// release, one short wait is given to it, once per key let go (every key on the PC waits for this thread). After that
    /// it is a repeat until it stops or the key goes up, also when another key is pressed meanwhile.</summary>
    static bool GhostRepeat(int scan)
    {
        Ghost g;
        lock (held)
        {
            if (!ghosts_.TryGetValue(scan, out g)) return false;
            if (DateTime.UtcNow.Ticks > g.Until) { ghosts_.Remove(scan); return false; }
        }
        if (!g.Sure)
        {
            ksBitsEvent.Reset();
            if (Interlocked.Read(ref ksBitsTicks) <= g.Released) ksBitsEvent.WaitOne(10);
        }
        lock (held)
        {
            if (!g.Sure && Interlocked.Read(ref ksBitsTicks) > g.Released) { ghosts_.Remove(scan); return false; }
            g.Sure = true;
            g.Until = DateTime.UtcNow.Ticks + RepeatGapTicks();
            return true;
        }
    }

    // ---- v1.20 (review COD-1): what a one-key remap or a mouse-button key pressed for us, by physical key ("s:<scan>"
    // for a key on the hook, "n:<name>" for a numpad key). Its key-up lets go of exactly that, whatever the settings say
    // by then; a settings swap, a pause, the learn window, a link drop and quitting let go of everything in it, so no
    // remap target or mouse button can stay down.
    sealed class SentDown { public int Vk = -1; public string Mouse; }
    static readonly Dictionary<string, SentDown> sentDown = new Dictionary<string, SentDown>();

    static void PressRemap(string id, int vk, string mouse)
    {
        SentDown old, now = new SentDown { Vk = vk, Mouse = mouse };
        lock (sentDown)
        {
            if (sentDown.TryGetValue(id, out old) && (old.Vk != vk || old.Mouse != mouse)) SendUp(old);   // the job changed while held
            else if (old != null && mouse != null) return;          // a held mouse button: no auto-repeat clicks
            sentDown[id] = now;
        }
        if (mouse != null) SendMouse(mouse, false); else SendVk(vk, false);
    }

    static bool ReleaseRemap(string id)
    {
        SentDown s;
        lock (sentDown) { if (!sentDown.TryGetValue(id, out s)) return false; sentDown.Remove(id); }
        SendUp(s);
        return true;
    }

    static void ReleaseRemaps(string why)
    {
        SentDown[] all;
        CancelCombos();                                    // v2.0.3 (review H7): no delayed combo job presses after this
        wheelHeld = false;                                 // v2.0.6 (review): the key's release may not be its job any more
        ReleaseTapHold();                                  // v2.0.4 (Neon review #4): a held [hold] key's job lets go too
        lock (sentDown) { if (sentDown.Count == 0) return; all = new SentDown[sentDown.Count]; sentDown.Values.CopyTo(all, 0); sentDown.Clear(); }
        foreach (var s in all) try { SendUp(s); } catch { }
        Log("Let go of " + all.Length + " remapped key(s) / button(s) (" + why + ")");
    }

    // ---- v2.0.4 (Neon review #7): media keys held back by the hook are decided 100 ms later on one thread, in order
    sealed class HeldMedia { public int Vk; public bool Up, ByWheel, ByM; public long T; }
    static System.Collections.Concurrent.BlockingCollection<HeldMedia> mediaQueue;
    static readonly object mediaQueueLock = new object();

    static void MediaHeld(HeldMedia m)
    {
        lock (mediaQueueLock)
            if (mediaQueue == null)
            {
                mediaQueue = new System.Collections.Concurrent.BlockingCollection<HeldMedia>();
                new Thread(MediaWorker) { IsBackground = true, Name = "media keys" }.Start();
            }
        mediaQueue.Add(m);
    }

    static void MediaWorker()
    {
        foreach (var m in mediaQueue.GetConsumingEnumerable())
        {
            try
            {
                int wait = 100 - (int)((DateTime.UtcNow.Ticks - m.T) / TimeSpan.TicksPerMillisecond);
                if (wait > 0) Thread.Sleep(Math.Min(100, wait));
                long near = TimeSpan.TicksPerMillisecond * 150;
                bool eaten = (m.ByWheel && Math.Abs(Interlocked.Read(ref lastWheelTicks) - m.T) <= near)
                          || (m.ByM && (Math.Abs(Interlocked.Read(ref lastMJobTicks) - m.T) <= near || MJobHeld(m.T)
                                        || MJobHeld(DateTime.UtcNow.Ticks)));
                if (!eaten) SendVk(m.Vk, m.Up);
            }
            catch (Exception e) { Log("Media key: " + e.Message); }
        }
    }

    static void SendUp(SentDown s) { if (s.Mouse != null) SendMouse(s.Mouse, true); else if (s.Vk >= 0) SendVk(s.Vk, true); }

    // ---- v1.9.15 (review F9) panic keys, v2.0.0 (owner): hold PAUSE for 3 s (was both Ctrl + Esc, which nobody found
    // and is hard to press). Turns macros and key changes off (saved in the settings, so they stay off until the user
    // turns them on again in the app) and shows a note. A remap of Enter or Ctrl can then never lock anyone out. Only
    // physical keys count (injected ones are skipped above), and the check runs before the macros, so it works even when
    // Pause itself is remapped. A timer, not key repeat, measures the hold (Pause may not repeat). Stored hardware remaps
    // (hw:) live in the keyboard and are not touched.
    static System.Threading.Timer panicTimer;
    static volatile int panicOverride = -1;            // v2.0.3: -1 none, 0 off, 1 on (quick switch not saved yet)
    static volatile bool panicFileWas;
    static void PanicDown()
    {
        if (Volatile.Read(ref panicTimer) != null) return;
        // v2.0.4 (Neon review #8): hook thread and timer thread swap the timer atomically
        var t = new System.Threading.Timer(_ => PanicFire(), null, Timeout.Infinite, Timeout.Infinite);
        if (Interlocked.CompareExchange(ref panicTimer, t, null) != null) { t.Dispose(); return; }
        t.Change(3000, Timeout.Infinite);
    }
    static void PanicUp() { var t = Interlocked.Exchange(ref panicTimer, null); if (t != null) t.Dispose(); }
    static void PanicFire()
    {
        bool still; lock (held) still = held.Contains(0x45);
        PanicUp();
        if (!still) return;
        // v2.0.0 (owner): the same hold turns them on again; the app shows its own pop-up (EVENT PANIC on|off) instead
        // of the old message box. Without the app running nothing is shown, the switch still happens and is logged.
        bool on = !cfg.MacrosEnabled;
        // v2.0.3 (review H8): the switch takes effect at once in memory, whatever happens to the file; it holds until
        // the saved value changes (the app or the user wrote it) or saving worked
        panicFileWas = cfg.MacrosEnabled; panicOverride = on ? 1 : 0;
        cfg.MacrosEnabled = on;
        if (!on) { StopSequences(); CancelCombos(); ReleaseRemaps("quick switch"); }   // v1.9.19 + v2.0.3: nothing keeps running or stays held
        ThreadPool.QueueUserWorkItem(_ =>
        {
            try { SetIniValue(iniPath, "macros", "enabled", on ? "true" : "false"); panicOverride = -1; } catch (Exception e) { Log("Quick switch: could not save, it holds until the helper restarts (" + e.Message + ")"); }
            settingsTouched = true; Wake();
            Log("Quick switch: macros and key changes turned " + (on ? "on" : "off"));   // v2.0.3 (review H1): no key names in the log
            PushAll("EVENT PANIC " + (on ? "on" : "off"), false);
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
            if (sec >= 0 && eq > 0 && t.Substring(0, eq).Trim().Equals(key, StringComparison.OrdinalIgnoreCase)) { lines[i] = key + " = " + value; WriteAtomic(path, lines.ToArray()); return; }
        }
        if (sec < 0) { lines.Add(""); lines.Add("[" + section + "]"); lines.Add(key + " = " + value); }
        else lines.Insert(end, key + " = " + value);
        WriteAtomic(path, lines.ToArray());
    }

    /// <summary>v1.20 (review COD-8): writes a file through a temporary one, so a power cut leaves the old or the new
    /// file, never half of one.</summary>
    static void WriteAtomic(string path, string[] lines)
    {
        // v2.0.4 (Neon review #8): a temporary name of its own (the app writes the same file through "<file>.<pid>.<thread>.tmp")
        string tmp = path + "." + System.Diagnostics.Process.GetCurrentProcess().Id + "." + Thread.CurrentThread.ManagedThreadId + ".tmp";
        File.WriteAllLines(tmp, lines);
        if (!File.Exists(path)) { File.Move(tmp, path); return; }
        try { File.Replace(tmp, path, null); }
        catch (IOException) { File.Copy(tmp, path, true); File.Delete(tmp); }
        catch (PlatformNotSupportedException) { File.Copy(tmp, path, true); File.Delete(tmp); }
    }

    // the hook must stay fast (Windows drops a slow hook and keys feel stuck): the slowest call is logged once a minute
    static long hookMaxTicks;
    static IntPtr KeyHook(int code, IntPtr wParam, IntPtr lParam)
    {
        long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
        try { return KeyHookBody(code, wParam, lParam); }
        finally
        {
            long d = System.Diagnostics.Stopwatch.GetTimestamp() - t0; if (d > hookMaxTicks) hookMaxTicks = d;
            if (d * 1000 / System.Diagnostics.Stopwatch.Frequency > 200) Rehook("a slow hook call");   // Windows may have dropped it
        }
    }

    // ---- v1.20 (review COD-5): Windows removes a low-level hook without a word when a call is too slow (a busy PC right
    // after wake). The hook is installed again, on its own thread, after resume, unlock and a call over 200 ms.
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32.dll")] static extern bool PostThreadMessage(uint thread, uint msg, IntPtr w, IntPtr l);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    const int WM_REHOOK = 0x8001;                               // WM_APP + 1, a thread message to the hook thread
    static volatile uint hookThreadId;
    static IntPtr hookHandle;
    static long lastRehook;

    static void Rehook(string why)
    {
        if (hookThreadId == 0) return;
        long now = DateTime.UtcNow.Ticks, last = Interlocked.Read(ref lastRehook);
        if (now - last < TimeSpan.TicksPerSecond * 10 || Interlocked.CompareExchange(ref lastRehook, now, last) != last) return;
        rehookWhy = why;
        PostThreadMessage(hookThreadId, WM_REHOOK, IntPtr.Zero, IntPtr.Zero);
    }
    static volatile string rehookWhy;

    sealed class RehookFilter : IMessageFilter
    {
        public bool PreFilterMessage(ref Message m)
        {
            if (m.Msg != WM_REHOOK || m.HWnd != IntPtr.Zero) return false;
            IntPtr h = SetWindowsHookEx(13, hookDelegate, GetModuleHandle(null), 0);   // new one first: no gap without a hook
            if (h == IntPtr.Zero) { Log("Key hook: installing it again failed (" + Marshal.GetLastWin32Error() + "); the old one stays"); return true; }
            IntPtr old = hookHandle; hookHandle = h;
            if (old != IntPtr.Zero) UnhookWindowsHookEx(old);
            Log("Key hook installed again (" + rehookWhy + ")");
            return true;
        }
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
                    // v2.0.4 (Neon review #7): one queue, in the order they came, so a key-up never goes before its down
                    MediaHeld(new HeldMedia { Vk = vkv, Up = isUp, T = t, ByWheel = byWheel, ByM = byM });
                    return (IntPtr)1;
                }
            }
            if ((k.flags & 0x10) != 0) return CallNextHookEx(IntPtr.Zero, code, wParam, lParam);   // injected keys (ours too)
            int scan = (int)k.scanCode | ((k.flags & 1) != 0 ? 0x100 : 0);
            if (k.vkCode == 0x13) scan = 0x45;            // Pause
            else if (k.vkCode == 0x90) scan = 0x145;      // NumLock
            else if (k.vkCode == 0x2C) scan = 0x137;      // PrintScreen
            else if (k.vkCode == 0xA1 && (k.scanCode & 0x200) == 0) scan = 0x36;       // v2.0.6: Right Shift (the hook marks it extended, the key table and Raw Input don't)
            bool down = msg == 0x100 || msg == 0x104, up = msg == 0x101 || msg == 0x105;
            if (up) LangKeyUp();                         // v1.12 F3: Win + Space / Alt + Shift may have switched the language
            // v1.9.11 gaming mode (per profile): Alt + Tab / Alt + F4 swallowed (LLKHF_ALTDOWN = 0x20). Only the Tab / F4
            // press is dropped; Alt itself goes through. Paused while the app records a key.
            // v2.0.6 (review): presses only; a Tab held before Alt went down keeps its release
            var gm = cfg;
            if (down && (gm.BlockAltTab || gm.BlockAltF4) && (k.flags & 0x20) != 0 && DateTime.UtcNow >= macrosPausedUntil &&
                ((gm.BlockAltTab && k.vkCode == 0x09) || (gm.BlockAltF4 && k.vkCode == 0x73)))
            {
                bool seen; lock (held) seen = held.Contains(scan);
                if (!seen) downEaten.Add(scan);
                return (IntPtr)1;
            }
            if (down && ghosts_.Count > 0 && GhostRepeat(scan)) return (IntPtr)1;   // v2.0.5: repeat of a key let go above
            bool first; int heldN;
            lock (held)
            {
                first = down && held.Add(scan);
                if (first) { heldSince[scan] = DateTime.UtcNow.Ticks; heldVk[scan] = (int)k.vkCode | ((k.flags & 1) != 0 ? 0x1000 : 0); }
                heldN = held.Count;
            }
            if (first) KsNote('h', heldN);
            if (first)
            {
                // only when the press changes the picture (it used to cost a frame, and a second of animation, per
                // key press even with ripples off). While the loop is idle it is woken so the ripple starts at once.
                var lit = cfg;
                bool ripple = lit.RippleMode != "off", heat = lit.Effect == "heatmap";
                // v2.0.1: other keyboards' presses are filtered out (Bridge.RawInput.cs, [input] claymore_only)
                if (ripple || heat) ReactiveKey(scan, ripple, heat);
            }
            else if (up) { lock (held) { held.Remove(scan); heldSince.Remove(scan); heldVk.Remove(scan); ghosts_.Remove(scan); heldN = held.Count; } KsNote('h', heldN); }
            if (scan == 0x45) { if (first) PanicDown(); else if (up) PanicUp(); }   // v2.0.0 panic key: Pause held 3 s

            // v2.0.6 (review): Windows gets the release of exactly those keys whose press it got, whatever the settings are by
            // then: a W held while a profile with "W = disabled" comes in is still let go, and the up of a key recorded in
            // the macro editor isn't lost. Hook thread only.
            downResent = false;
            bool eat = KeyJob(ref k, scan, down, up, first);
            if (down) { if (!eat || downResent) downEaten.Remove(scan); else if (first) downEaten.Add(scan); }
            else if (up) eat = downEaten.Remove(scan);
            if (eat) return (IntPtr)1;
        }
        return CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
    }

    static readonly HashSet<int> downEaten = new HashSet<int>();     // keys whose press never reached Windows (hook thread)
    static bool downResent;                                          // the press was taken but sent again by us (hook thread)

    /// <summary>The key's job (remap, macro, tap / hold). True = keep the press from Windows. For a release the return
    /// value doesn't matter (see the caller).</summary>
    static bool KeyJob(ref KBDLLHOOKSTRUCT k, int scan, bool down, bool up, bool first)
    {
            // v1.20 (COD-1): the up of a key a remap pressed for lets go of what was sent, whatever cfg says now
            if (up && ReleaseRemap("s:" + scan)) return true;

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
                    if (first && !RunSpecial(sname)) return false;
                    if (s.MacrosEnabled && DateTime.UtcNow >= macrosPausedUntil) return true;
                }
            }
            string action = null;
            bool paused = DateTime.UtcNow < macrosPausedUntil || DateTime.UtcNow < learnUntil;
            // v1.12 F5 tap / hold (Bridge.Macros.cs): a key let go or auto-repeating while it is ours, another key deciding
            // a waiting press, then a new press of a key with a [hold] job
            if (idx >= 0 && thCount > 0)
            {
                if (up && TapHoldUp(idx)) return true;
                if (down && !first && TapHoldIsHeld(idx)) return true;
            }
            if (first && thPendingAny && idx >= 0 && TapHoldDecideOther(idx) && !s.Keys.ContainsKey(KEY_NAMES[idx]) && !s.Hold.ContainsKey(KEY_NAMES[idx]))
            {
                SendVk((int)k.vkCode | ((k.flags & 1) != 0 ? 0x1000 : 0), false);   // after the held key, in that order
                downResent = true;                                                            // its own release goes through
                return true;
            }
            string holdJob;
            if (first && s.MacrosEnabled && !paused && idx >= 0 && s.Hold.TryGetValue(KEY_NAMES[idx], out holdJob))
            {
                TapHoldDown(idx, (int)k.vkCode | ((k.flags & 1) != 0 ? 0x1000 : 0), holdJob.Trim(), s);
                return true;
            }
            if (s.MacrosEnabled && !paused && idx >= 0 && (s.Keys.TryGetValue(KEY_NAMES[idx], out action)
                || (idx == ISO_HASH && s.Keys.TryGetValue(KEY_NAMES[ANSI_BACKSLASH], out action))))
            {
                string a = action.Trim();
                // v1.9.11: "hw:..." = stored in the keyboard itself; the keyboard already sends the new key, so let it be
                if (a.StartsWith("hw:", StringComparison.OrdinalIgnoreCase))
                {
                    // v2.0.6 (review): the keyboard keeps the job in one profile, the key set is shared: in the other profiles we run it
                    int slots, p = activeProfile;
                    if (p < 1 || p > 6 || !s.HwSlots.TryGetValue(KEY_NAMES[idx], out slots) || (slots & (1 << (p - 1))) != 0) return false;
                    a = a.Substring(3).Trim();
                }
                if (a.Equals("disabled", StringComparison.OrdinalIgnoreCase)) return true;
                if (a.StartsWith("wheel:", StringComparison.OrdinalIgnoreCase))
                {
                    if (first || up) WheelAction(a.Substring(6), !up);     // hold: while the key is down
                    return true;
                }
                if (a.StartsWith("mouse:", StringComparison.OrdinalIgnoreCase) && IsMouseButton(a.Substring(6)))
                {
                    if (down) PressRemap("s:" + scan, -1, a.Substring(6).Trim().ToLowerInvariant());   // held like the button (no auto-repeat clicks)
                    return true;
                }
                int vk;
                if (a.StartsWith("key:", StringComparison.OrdinalIgnoreCase) && a.IndexOf('+') < 0 && VK.TryGetValue(a.Substring(4).Trim(), out vk))
                {
                    if (down) PressRemap("s:" + scan, vk, null);       // true remap: hold and auto-repeat work
                    return true;
                }
                if (first) ThreadPool.QueueUserWorkItem(_ => RunAction(a));
                return true;
            }
            return false;
    }
}
