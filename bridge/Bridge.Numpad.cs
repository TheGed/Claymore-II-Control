// Claymore II Control bridge — The numpad extras: learning their codes, the wheel (volume / brightness / scroll / macros), the on-screen note,
// press counts for the keyboard check, battery / power queries and the keyboard's own power settings.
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

    // ---- v2.0.5 desk test (stuck Tab / Shift / Ctrl on the dongle): does the keyboard's own key-state bitmap (report
    // 03 on 0xFFC0) list every held key, modifiers too, and go empty when all are let go? KEYSTATE ON (120 s) | GET | OFF.
    // Only counts are kept, in memory: "h<ms>:<keys the hook sees held>" and "r<ms>:<bits set in the bitmap>". Never
    // which key, never logged.
    static long ksUntil, ksStart;
    static readonly List<string> ksLog = new List<string>();
    static void KsNote(char src, int count)
    {
        long now = DateTime.UtcNow.Ticks;
        if (now >= Interlocked.Read(ref ksUntil)) return;
        lock (ksLog)
        {
            string e = src.ToString() + ((now - ksStart) / TimeSpan.TicksPerMillisecond) + ":" + count;
            if (ksLog.Count < 1500) ksLog.Add(e);
        }
    }
    static string KeyStateCommand(string req)
    {
        if (req == "KEYSTATE ON") { lock (ksLog) { ksLog.Clear(); ksStart = DateTime.UtcNow.Ticks; } Interlocked.Exchange(ref ksUntil, DateTime.UtcNow.AddSeconds(120).Ticks); return "KEYSTATE ok"; }
        if (req == "KEYSTATE OFF") { Interlocked.Exchange(ref ksUntil, 0); return "KEYSTATE ok"; }
        if (req == "KEYSTATE GET") lock (ksLog) return "KEYSTATE n=" + ksLog.Count + " ev=" + string.Join(",", ksLog.ToArray());
        return "KEYSTATE error=unknown";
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
        if (buf[0] == 0x03)
        {
            int bits = 0;
            for (int i = 1; i < n; i++) for (int b = buf[i]; b != 0; b &= b - 1) bits++;
            KsNote('r', bits);
            KeyStateReport(bits);                            // v2.0.5 stuck-key guard (Bridge.Hook.cs)
        }
        if (buf[0] == 0x00 && (buf[1] == 0x12 || buf[1] == 0x51 || buf[1] == 0x50 || buf[1] == 0xC0)) return;   // answers to our own commands
        // key-state bitmap: a learned key is pressed when its bit turns on and released when it turns off (also while
        // other keys are held). Releases arrive as reports with that bit clear, so this runs before the empty check.
        var s = cfg;
        FnNumbers(buf, n);
        // v2.0.1 (review): releases first, then presses, so one report can't pair a key let go with one pressed (combos)
        if (DateTime.UtcNow >= learnUntil)
            for (int pass = 0; pass < 2; pass++)
                foreach (var sb in s.SpecialBits)
                {
                    if (buf[0] != sb.Report || sb.Index >= n) continue;
                    bool on = (buf[sb.Index] & sb.Mask) != 0, was;
                    specialDown.TryGetValue(sb.Name, out was);            // kept outside the settings, which are rebuilt on change
                    if (on == was || on != (pass == 1)) continue;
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
                        try { SwitchProfileTo(slot); Log("Profile -> " + slot + " (switched on the keyboard)"); }   // v2.0.3 (review H1): no key names in the log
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
        int mi = Array.IndexOf(SPECIAL_NAMES, name);
        // up: its media key is held back no longer (one already waiting still belongs to it, see MediaWorker)
        if (!down && mi >= 0 && mi < 4 && Interlocked.Exchange(ref mJobHeldSince[mi], 0) != 0) Interlocked.Exchange(ref lastMJobTicks, DateTime.UtcNow.Ticks);
        if (!down && ReleaseRemap("n:" + name))                   // v1.20 (COD-1): let go of what its press sent, whatever cfg says now
        {
            if (mi >= 0 && mi < 4) Interlocked.Exchange(ref comboDown[mi], 0);
            return;
        }
        var s = cfg;
        // v2.0.1 (review): a key waiting for its combo partner or holding its own job is always let go, also while
        // macros are off or paused (otherwise the delayed press could start later, or a hold job never end)
        if (!down && mi >= 0 && mi < 4 && Interlocked.Read(ref comboDown[mi]) != 0) { ComboRelease(s, name, mi); return; }
        if (!MacrosOn(s)) return;
        if (mi >= 0 && mi < 4 && ComboEdge(s, name, mi, down)) return;
        SpecialJob(s, name, mi, down);
    }

    // v2.0.1 (owner): two neighbouring M keys pressed together have a job of their own: [keys] "M1+M2", "M2+M3",
    // "M3+M4" (macros, key jobs and focus jobs alike). A key that is part of a combo with a job waits up to COMBO_MS
    // for its neighbour: neighbour down in time = the combo runs (as a tap) and neither key runs its own job; no
    // neighbour = its own job starts then (a hold job keeps holding), or as a tap when it was let go earlier.
    // Keys in no combo with a job work as before. Unverified on the keyboard: dongle timing of a together-press.
    static readonly string[] COMBO_NAMES = { "M1+M2", "M2+M3", "M3+M4" };
    const int COMBO_MS = 200;
    static readonly long[] comboDown = new long[4];         // 0 up, >0 waiting since (ticks), -1 used by a combo, -2 own job started

    static string ComboJob(Settings s, int first)
    {
        string a;
        if (first < 0 || first > 2 || !s.Keys.TryGetValue(COMBO_NAMES[first], out a)) return null;
        a = a.Trim();
        return a.Length == 0 || a.Equals("none", StringComparison.OrdinalIgnoreCase) || IsOwn(a) ? null : a;
    }

    /// <summary>Handles a press / release of M key <paramref name="i"/> when it is part of a combo with a job; false =
    /// not part of one (the normal path runs).</summary>
    static bool ComboEdge(Settings s, string name, int i, bool down)
    {
        string left = ComboJob(s, i - 1), right = ComboJob(s, i);
        if (left == null && right == null && Interlocked.Read(ref comboDown[i]) == 0) return false;
        long now = DateTime.UtcNow.Ticks;
        if (down)
        {
            if (Interlocked.Read(ref comboDown[i]) != 0) return true;           // the keyboard's repeats while held
            Interlocked.Exchange(ref lastMJobTicks, now);                        // its media key is held back (KeyHook)
            Interlocked.Exchange(ref mJobHeldSince[i], now);
            // the neighbour is waiting: the combo runs
            for (int side = 0; side < 2; side++)
            {
                int j = side == 0 ? i - 1 : i + 1;
                string job = side == 0 ? left : right;
                if (job == null || j < 0 || j > 3) continue;
                long t = Interlocked.Read(ref comboDown[j]);
                // only within COMBO_MS of the neighbour's press (its delayed job may start late on a busy thread pool)
                if (t > 0 && now - t <= COMBO_MS * TimeSpan.TicksPerMillisecond && Interlocked.CompareExchange(ref comboDown[j], -1, t) == t)
                {
                    Interlocked.Exchange(ref comboDown[i], -1);
                    string combo = COMBO_NAMES[Math.Min(i, j)];
                    RunJob(combo, job, -1, true); RunJob(combo, job, -1, false);
                    return true;
                }
            }
            Interlocked.Exchange(ref comboDown[i], now);
            int gen = comboGen;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                Thread.Sleep(COMBO_MS);
                // still waiting alone: its own job starts now and is let go on release. Under the same lock as the key
                // reports (v2.0.1 review), so a release can't slip in between the check and the press. v2.0.3 (review
                // H7): a link drop, pause, learn window or settings change in the meantime (CancelCombos) drops it, and
                // it runs with the settings of the press, not whatever came later.
                lock (specialLock)
                {
                    if (gen != comboGen) return;
                    if (!MacrosOn(cfg)) Interlocked.CompareExchange(ref comboDown[i], -1, now);   // paused meanwhile: nothing
                    else if (Interlocked.CompareExchange(ref comboDown[i], -2, now) == now && !KeepsMedia(s, name)) SpecialJob(s, name, i, true);
                }
            });
            return true;
        }
        ComboRelease(s, name, i);
        return true;
    }

    /// <summary>Release of a combo member: a quick tap runs its own job now, a started own job is let go.</summary>
    static void ComboRelease(Settings s, string name, int i)
    {
        long was = Interlocked.Exchange(ref comboDown[i], 0);
        Interlocked.Exchange(ref mJobHeldSince[i], 0);
        // v2.0.3 (review M5): a member that keeps its own media function (or has no job) had its media key held back
        // while the combo was possible; used alone, that media key is sent once now
        if (KeepsMedia(s, name)) { if (was > 0 && MacrosOn(s) || was == -2) ReplayMedia(i); }
        else if (was > 0 && MacrosOn(s)) { SpecialJob(s, name, i, true); SpecialJob(s, name, i, false); }   // a quick tap
        else if (was == -2) SpecialJob(s, name, i, false);
        // -1: used by the combo (or dropped while paused)
    }

    static volatile int comboGen;
    /// <summary>v2.0.3 (review H7): drops every combo press still waiting, so no delayed job can press a key after a
    /// link drop, pause, learn window or settings change (called from ReleaseRemaps, before it lets go).</summary>
    static void CancelCombos()
    {
        comboGen++;
        for (int k = 0; k < 4; k++) Interlocked.Exchange(ref comboDown[k], 0);
        // v2.0.6 (review): mJobHeldSince stays until the key goes up (SpecialKey) or the link drops (ReleaseHeld): a settings
        // change while an M key was held let the keyboard's repeats of its media key through (mute on / off / on ...)
        // wait for a delayed job that is running right now (it holds specialLock), so it can't press after the let-go
        if (!Monitor.IsEntered(specialLock) && Monitor.TryEnter(specialLock, 500)) Monitor.Exit(specialLock);
    }

    static bool KeepsMedia(Settings s, string name)
    {
        string a;
        return !s.Keys.TryGetValue(name, out a) || a.Trim().Length == 0 || IsOwn(a);
    }

    // M1 previous, M2 next, M3 play / pause, M4 mute (verified 2026-11-13, see below)
    static readonly int[] M_MEDIA = { 0xB1 | 0x1000, 0xB0 | 0x1000, 0xB3 | 0x1000, 0xAD | 0x1000 };   // 0x1000 = extended key
    static void ReplayMedia(int i)
    {
        if (i < 0 || i > 3) return;
        try { SendVk(M_MEDIA[i], false); SendVk(M_MEDIA[i], true); } catch { }
    }

    static bool MacrosOn(Settings s)
    {
        return s.MacrosEnabled && DateTime.UtcNow >= macrosPausedUntil;
    }

    /// <summary>The key's own job ([keys] M1..M4).</summary>
    static void SpecialJob(Settings s, string name, int mi, bool down)
    {
        string action;
        if (!s.Keys.TryGetValue(name, out action)) return;
        if (IsOwn(action)) return;                          // "own": its media key is let through (see MKeysTakeOver)
        // its built-in media key is held back (KeyHook), also the keyboard's repeats of it while the M key is held
        long now = DateTime.UtcNow.Ticks;
        Interlocked.Exchange(ref lastMJobTicks, now);
        if (mi >= 0 && mi < 4) Interlocked.Exchange(ref mJobHeldSince[mi], down ? now : 0);
        RunJob(name, action, mi, down);
    }

    /// <summary>Runs a numpad job: a single-key remap / mouse button is held until <paramref name="down"/> = false,
    /// anything else runs on the press. <paramref name="id"/> = the key or combo name (remaps are tracked by it).</summary>
    static void RunJob(string id, string action, int mi, bool down)
    {
        int vk;
        string a = action.Trim();
        if (a.Equals("none", StringComparison.OrdinalIgnoreCase)) return;          // no job: only its media key is dropped
        if (a.StartsWith("focus:", StringComparison.OrdinalIgnoreCase)) { FocusKeyEdge(mi, a.Substring(6), down); return; }
        if (a.StartsWith("mouse:", StringComparison.OrdinalIgnoreCase) && IsMouseButton(a.Substring(6)))   // v1.9.11; v1.20 held in sentDown
        { if (down) PressRemap("n:" + id, -1, a.Substring(6).Trim().ToLowerInvariant()); else ReleaseRemap("n:" + id); return; }
        if (a.StartsWith("wheel:", StringComparison.OrdinalIgnoreCase)) WheelAction(a.Substring(6), down);
        else if (a.StartsWith("key:", StringComparison.OrdinalIgnoreCase) && a.IndexOf('+') < 0 && VK.TryGetValue(a.Substring(4).Trim(), out vk))
        { if (down) PressRemap("n:" + id, vk, null); else ReleaseRemap("n:" + id); }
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
        int gen = openGen;
        try { ConsumerLoop(t.Item1, buf, gen); }
        catch (ObjectDisposedException) { }                  // v2.0.3 (review H6): closed under the read (unplug, reopen)
        catch (Exception e) { if (gen == openGen) Log("Wheel read error: " + e.GetType().Name); }
    }

    static void ConsumerLoop(SafeFileHandle h, byte[] buf, int gen)
    {
        int n;
        while (ctrl != null && gen == openGen && ReadFile(h, buf, buf.Length, out n, IntPtr.Zero))
        {
            if (gen != openGen) return;                      // a late report of an old connection
            if (n < 3 || buf[0] != 0x01) continue;
            int bits = buf[2], fresh = bits & ~consumerPrev;
            consumerPrev = bits;
            if ((fresh & 0x06) == 0) continue;
            Interlocked.Exchange(ref lastWheelTicks, DateTime.UtcNow.Ticks);
            bool up = (fresh & 0x04) != 0;
            if (DateTime.UtcNow < wheelMeasureUntil) WheelMeasureStep(up);
            CountSpecial(up ? "WheelUp" : "WheelDown");
            LevelBarStep(WheelModeNow() == "volume" || WheelTakesOver() ? WheelModeNow() : "volume");    // v1.9.18 F2 (macros off: the wheel is volume)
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
        for (int i = 0; i < 3; i++) if (ComboJob(s, i) != null) return true;   // v2.0.3 (review M5): combos hold media back too
        return false;
    }
    /// <summary>"own" = an M key keeps the keyboard's own media function (previous / next / play-pause / mute).</summary>
    static bool IsOwn(string action) { return action.Trim().Equals("own", StringComparison.OrdinalIgnoreCase); }

    static bool WheelTakesOver()
    {
        var s = cfg;
        return WheelModeNow() != "volume" && s.MacrosEnabled && DateTime.UtcNow >= macrosPausedUntil && DateTime.UtcNow >= learnUntil
               && DateTime.UtcNow >= wheelMeasureUntil;    // v1.24.2: the measurement lets go of the wheel (keyboard's own volume)
    }

    static readonly string[] WHEEL_TEXT = { "volume", "Volume", "scroll", "Scroll", "hscroll", "Sideways scroll", "zoom", "Zoom",
                                            "brightness", "Screen brightness", "macros", "Shortcuts" };
    static string WheelText(string mode)
    {
        for (int i = 0; i < WHEEL_TEXT.Length; i += 2) if (WHEEL_TEXT[i] == mode) return WHEEL_TEXT[i + 1];
        return mode;
    }

    /// <summary>v1.21 (UX-2): "Wheel: Volume" / "Wheel: Volume (held)" in the app's language (BridgeTexts.ini).</summary>
    static string WheelHint(string mode, bool held)
    {
        string en = "Wheel: " + WheelText(mode) + (held ? " (held)" : "");
        return Text("wheel_" + mode + (held ? "_held" : ""), en);
    }

    /// <summary>v1.21 (review UX-2): a text the app wrote in its language to BridgeTexts.ini (next to the settings);
    /// English when the file or the line is missing. Read when it is shown (rare), at most 300 characters.</summary>
    static string Text(string key, string english)
    {
        try
        {
            string path = Path.Combine(Path.GetDirectoryName(iniPath), "BridgeTexts.ini");
            if (!File.Exists(path) || new FileInfo(path).Length > 16384) return english;
            foreach (string raw in File.ReadAllLines(path, System.Text.Encoding.UTF8))
            {
                int eq = raw.IndexOf('=');
                if (eq <= 0 || raw.TrimStart().StartsWith(";")) continue;
                if (!raw.Substring(0, eq).Trim().Equals(key, StringComparison.OrdinalIgnoreCase)) continue;
                string v = raw.Substring(eq + 1).Trim();
                return v.Length == 0 ? english : v.Length > 300 ? v.Substring(0, 300) : v;
            }
        }
        catch (Exception) { }
        return english;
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
            if (s.WheelHint) ShowHint(down ? WheelHint(s.WheelHold, true) : WheelHint(WheelModeNow(), false));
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
        if (s.WheelHint) ShowHint(WheelHint(next, false));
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
        else if (mode == "zoom") MouseWheel(up ? 120 : -120, true);                    // zoom stays one step: big jumps feel wrong
        else if (mode == "brightness") Brightness(up ? 2 : -2);                       // like the volume: 2 % a step, ~36 % a turn
        else if (mode == "macros")
        {
            string action;
            if (cfg.Keys.TryGetValue(up ? "WheelUp" : "WheelDown", out action)) { string a = action.Trim(); ThreadPool.QueueUserWorkItem(_ => RunAction(a)); }
        }
    }

    // v1.24.2 (measured 2026-12-06, Keyboard check › Wheel speed): the keyboard's own volume wheel does NOT speed up -
    // about 18 steps a full turn at 25 or 150 steps a second alike; a fast turn only sends its steps faster. So every mode
    // is one unit a step, like the volume (2 %), and the old guessed speed-up (v1.9.11: < 45 ms = 3, < 100 ms = 2) is gone:
    // a normal turn has 7-40 ms between steps, so it made almost every step count 3 times.

    [StructLayout(LayoutKind.Sequential)]
    struct MOUSE_INPUT { public uint type, pad0; public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr extra; }
    [DllImport("user32.dll", EntryPoint = "SendInput")] static extern uint SendMouse(uint n, MOUSE_INPUT[] inputs, int size);

    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
    static void MouseWheel(int delta, bool ctrl, bool sideways = false)
    {
        // v2.0.4 (Neon review #12): a Ctrl the user already holds stays down (we only add and remove our own)
        if (ctrl && (GetAsyncKeyState(0x11) & 0x8000) != 0) ctrl = false;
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
        if (w == null || !w.IsHandleCreated || sandbox) return;     // v1.9.10: the sandbox shows nothing on the screen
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
    // worker because a DDC call takes ~50 ms. v1.19: the owner's monitor (Generic PnP Monitor) doesn't answer DDC/CI
    // (GetMonitorBrightness fails, error 203), so the DDC path is still UNVERIFIED on a monitor that has it; a laptop
    // panel goes through WMI (WmiBrightness), also unverified until the laptop test (desk test Z5).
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
    static bool brightnessToldNone;

    /// <summary>v1.19: brightness through WMI (root\wmi WmiMonitorBrightness), the way the Windows slider sets a laptop
    /// screen. False when Windows has no such screen (a desktop monitor) or the call fails.</summary>
    static bool WmiBrightness(int step)
    {
        try
        {
            int cur = -1;
            using (var q = new System.Management.ManagementObjectSearcher(@"root\wmi", "SELECT CurrentBrightness FROM WmiMonitorBrightness WHERE Active=TRUE"))
                using (var all = q.Get()) foreach (System.Management.ManagementObject o in all) { using (o) { if (cur < 0) cur = Convert.ToInt32(o["CurrentBrightness"]); } }
            if (cur < 0) return false;
            int nv = Math.Max(0, Math.Min(100, cur + step));
            bool set = false;
            using (var q = new System.Management.ManagementObjectSearcher(@"root\wmi", "SELECT * FROM WmiMonitorBrightnessMethods WHERE Active=TRUE"))
                using (var all = q.Get()) foreach (System.Management.ManagementObject o in all) { using (o) { o.InvokeMethod("WmiSetBrightness", new object[] { (uint)1, (byte)nv }); set = true; } }
            if (!set) return false;
            monitorLevel = nv / 100.0;
            dirty = true; Wake();
            return true;
        }
        catch (Exception e)
        {
            // A desktop monitor has no Windows brightness ("not supported"): say it once, not on every wheel step.
            if (!wmiBrightnessToldFail) { wmiBrightnessToldFail = true; Log("Brightness (Windows) failed: " + e.Message); }
            return false;
        }
    }
    static bool wmiBrightnessToldFail;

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
                    bool done = false;
                    if (!GetNumberOfPhysicalMonitorsFromHMONITOR(mon, out n) || n == 0) n = 0;
                    var arr = new PHYSICAL_MONITOR[n];
                    if (n > 0 && !GetPhysicalMonitorsFromHMONITOR(mon, n, arr)) n = 0;
                    try
                    {
                        foreach (var m in n > 0 ? arr : new PHYSICAL_MONITOR[0])
                        {
                            uint min, cur, max;
                            if (!GetMonitorBrightness(m.h, out min, out cur, out max)) continue;
                            int range = (int)(max - min);
                            int v = (int)cur + d * Math.Max(1, range) / 100;
                            uint nv = (uint)Math.Max((int)min, Math.Min((int)max, v));
                            SetMonitorBrightness(m.h, nv);
                            monitorLevel = range > 0 ? (nv - min) / (double)range : -1;     // v1.9.18 F2 level bar
                            dirty = true; Wake(); done = true;
                        }
                    }
                    finally { if (n > 0) DestroyPhysicalMonitors(n, arr); }
                    // v1.19: a screen without DDC/CI (a laptop's own panel, or DDC/CI switched off in the monitor's menu)
                    // takes the brightness through Windows (WMI, no admin), like the Windows brightness slider
                    if (!done && !WmiBrightness(d) && !brightnessToldNone)
                    {
                        brightnessToldNone = true;
                        Log("Brightness: this screen answers neither DDC/CI nor Windows' brightness control (DDC/CI off in the monitor's menu?)");
                    }
                }
            }
            catch (Exception e) { Log("Brightness failed: " + e.Message); }
            finally
            {
                Interlocked.Exchange(ref brightnessBusy, 0);
                // v2.0.4 (Neon review #8): a step that came in just before the flag cleared would wait for the next turn
                if (Volatile.Read(ref brightnessPending) != 0) Brightness(0);
            }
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

    // ---- v1.24.2 wheel speed measurement (owner, 2026-12-06: "make the wheel feel native") ----------------------
    // While the Keyboard check window measures, the bridge lets go of the wheel (WheelTakesOver = false): the volume keys
    // go to Windows untouched, as the keyboard's own volume wheel. Every wheel step is one consumer report, the same
    // stream Windows turns into VK_VOLUME_UP / DOWN, so steps per full turn, slow vs fast, show whether the keyboard
    // itself speeds up. In memory only, no key data; ends 60 s after the last GET.
    static DateTime wheelMeasureUntil = DateTime.MinValue;
    static readonly object wheelMeasureLock = new object();
    static readonly List<long> wheelSteps = new List<long>();        // step times (ticks) of the turn going on
    static readonly List<string> wheelTurns = new List<string>();    // finished turns: "steps:ms"
    static int wheelTurnsTotal;                                       // finished turns since ON (the list keeps 6)
    const long WHEEL_TURN_GAP = 700 * TimeSpan.TicksPerMillisecond;  // a pause this long ends a turn

    static bool wheelTurnUp;
    static void WheelMeasureStep(bool up)
    {
        long now = DateTime.UtcNow.Ticks;
        lock (wheelMeasureLock)
        {
            // a change of direction ends the turn too (up then straight back down = two turns)
            EndWheelTurn(up != wheelTurnUp && wheelSteps.Count > 0 ? long.MaxValue : now);
            wheelTurnUp = up; wheelSteps.Add(now);
        }
    }

    static void EndWheelTurn(long now)
    {
        if (wheelSteps.Count == 0 || now - wheelSteps[wheelSteps.Count - 1] < WHEEL_TURN_GAP) return;
        long ms = (wheelSteps[wheelSteps.Count - 1] - wheelSteps[0]) / TimeSpan.TicksPerMillisecond;
        if (wheelSteps.Count >= 3) { wheelTurns.Add((wheelTurnUp ? "+" : "-") + wheelSteps.Count + ":" + ms); wheelTurnsTotal++; if (wheelTurns.Count > 6) wheelTurns.RemoveAt(0); }
        wheelSteps.Clear();
    }

    static string WheelMeasureCommand(string req)
    {
        if (req == "WHEEL MEASURE OFF") { wheelMeasureUntil = DateTime.MinValue; lock (wheelMeasureLock) { wheelSteps.Clear(); wheelTurns.Clear(); } return "WHEEL ok"; }
        if (req == "WHEEL MEASURE ON") { lock (wheelMeasureLock) { wheelSteps.Clear(); wheelTurns.Clear(); wheelTurnsTotal = 0; } }
        else if (req != "WHEEL MEASURE GET") return "WHEEL error=unknown";
        else if (DateTime.UtcNow >= wheelMeasureUntil) return "WHEEL off";   // GET renews a running measurement, never starts one
        wheelMeasureUntil = DateTime.UtcNow.AddSeconds(60);
        long now = DateTime.UtcNow.Ticks;
        lock (wheelMeasureLock)
        {
            EndWheelTurn(now);
            int rate = 0; foreach (long t in wheelSteps) if (now - t <= TimeSpan.TicksPerSecond) rate++;
            string cur = wheelSteps.Count == 0 ? "-" : wheelSteps.Count + ":" + (wheelSteps[wheelSteps.Count - 1] - wheelSteps[0]) / TimeSpan.TicksPerMillisecond;
            return "WHEEL rate=" + rate + " cur=" + cur + " n=" + wheelTurnsTotal + " turns=" + (wheelTurns.Count == 0 ? "-" : string.Join(";", wheelTurns.ToArray()));
        }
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
        if (req == "LEARN ON") { ReleaseRemaps("learn window"); lock (learned) { learned.Clear(); learnCount = 0; } learnUntil = DateTime.UtcNow.AddSeconds(60); return "LEARN ok"; }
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
        bool awake = FocusAwake(), stored = s.Control == "onboard" || s.Base == "onboard";   // v2.0.6 (review): a preset with "Stored lighting" too
        string sig = s.KbSleep + "|" + s.PowerSaving + "|" + s.LowAlert + "|" + s.Indicator + "|" + noBattery + "|" + stored + "|" + awake;
        if (sig == appliedPower || !KbReady()) return;          // v1.9.11: nothing while the dongle link is down / settling
        try
        {
            // v1.9.7: keyboard_sleep is our own timer (lights off after n minutes, see SleepLimit); the keyboard itself is
            // always set to its shortest time, 1 min (code 0), so it really sleeps 1 min after our lights went off.
            // Never = FF. The keyboard only knows 0-4 and FF; any other code is stored as FF (verified 2026-11-19).
            // Onboard-memory mode: we send nothing, so there the keyboard's own timer does the job with the chosen time.
            byte code = s.KbSleep == "never" ? (byte)0xFF : (byte)0x00;
            // v1.9.8 (user): while focus mode is on the keyboard never sleeps (FF), back to the normal code afterwards
            if (stored && !awake) { var real = new Dictionary<string, byte> { { "1", 0 }, { "2", 1 }, { "3", 2 }, { "default", 2 }, { "5", 3 }, { "10", 4 } }; byte rc; if (real.TryGetValue(s.KbSleep, out rc)) code = rc; }
            if (awake) code = 0xFF;
            focusAwakeApplied = awake;
            HidWrite(new byte[] { 0x00, 0x51, 0x38, 0x00, 0x00, code });
            var saveCodes = new Dictionary<string, byte> { { "off", 0x00 }, { "leds_off", 0x01 }, { "dim", 0x02 } };
            if (saveCodes.TryGetValue(s.PowerSaving, out code)) HidWrite(new byte[] { 0x00, 0x51, 0x39, 0x00, 0x00, code });
            if (s.Indicator == "battery" || s.Indicator == "lighting" || s.Indicator == "levels" || s.Indicator == "off" || s.Indicator == "lighting_levels")   // v1.9.6: off = we keep the bars dark
                HidWrite(new byte[] { 0x00, 0x51, 0x0A, 0x00, 0x00, (byte)(s.Indicator == "battery" && !noBattery ? 1 : 0) });   // v1.9.5: no battery -> never the keyboard's own charge display
            // v1.9.11: the keyboard's own low-battery lighting alert (51 3A 00 00 p; 0 = never, 25 / 50 % = Armoury's
            // choices; verified on the wire 2026-11-25, read back in 12 01 [10]). "default" = leave it alone.
            if (s.LowAlert == "never" || s.LowAlert == "25" || s.LowAlert == "50")
                HidWrite(new byte[] { 0x00, 0x51, 0x3A, 0x00, 0x00, (byte)(s.LowAlert == "never" ? 0 : int.Parse(s.LowAlert)) });
            appliedPower = sig; powerAppliedAt = DateTime.UtcNow;
            Log("Keyboard settings applied: sleep=" + (awake ? "never (focus mode)" : s.KbSleep) + " saving=" + s.PowerSaving + " low_alert=" + s.LowAlert + " indicator=" + s.Indicator);
            QueryBattery();                                   // read the values back
        }
        catch (IOException e) { Log("Keyboard settings failed: " + e.Message); }
    }
}
