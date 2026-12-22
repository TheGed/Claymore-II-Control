// Claymore II Control bridge — v1.9.19: text fields in "text:" macros (F8) and recorded step macros "seq:" (F7).
// Part of the ClaymoreIIBridge class (see ClaymoreIIBridge.cs).
//
// text:  {date} {time} {clipboard} {space} are filled in when the macro runs (date / time in the Windows format of this user;
//        the clipboard's text, at most 5,000 characters). The clipboard text is never logged.
// seq:   r<n>|step|step|...   n = how often it plays (1-99), r0 = again and again until the key is pressed again.
//        Steps: +Name = key down, -Name = key up (names as in key:), w<ms> = wait (0-60000 ms).
//        Pressing the key (any trigger with the same macro) while it plays stops it; keys it still holds are let go.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

static partial class ClaymoreIIBridge
{
    // ---- v1.12 F5 tap / hold ---------------------------------------------------------------------------------------
    // [hold] Key = job: the key does its [keys] job (or itself) when tapped and this job when held for [macros] hold_ms
    // (200 ms by default). Never decided by waiting inside the hook: a timer fires the hold, the key-up decides a tap,
    // and pressing another key while it is down decides "held" at once (CapsLock held + C = Ctrl + C, the held key goes
    // first). A held "key:X" (one key) or "mouse:X" stays down until the key is let go; other jobs run once.
    sealed class TapHoldPress
    {
        public int Idx, Vk; public string Tap, Hold;
        public bool Fired, Released; public int HoldVk = -1; public string HoldMouse;
        public System.Threading.Timer T;
    }
    static readonly object thLock = new object();
    static TapHoldPress thPending;                       // the one press not decided yet
    static readonly Dictionary<int, TapHoldPress> thHeld = new Dictionary<int, TapHoldPress>();   // key index -> press still down
    static volatile int thCount;
    static volatile bool thPendingAny;

    static void TapHoldDown(int idx, int vk, string hold, Settings s)
    {
        string tap;
        var p = new TapHoldPress { Idx = idx, Vk = vk, Hold = hold, Tap = s.Keys.TryGetValue(KEY_NAMES[idx], out tap) ? tap.Trim() : null };
        lock (thLock) { thHeld[idx] = p; thPending = p; thCount = thHeld.Count; thPendingAny = true; }
        p.T = new System.Threading.Timer(_ =>
        {
            lock (thLock) { if (thPending != p) return; thPending = null; thPendingAny = false; }
            FireHold(p);
        }, null, s.HoldMs, System.Threading.Timeout.Infinite);
    }

    static bool TapHoldIsHeld(int idx) { lock (thLock) return thHeld.ContainsKey(idx); }

    /// <summary>v2.0.4 (Neon review #4): lets go of every tap / hold press (a link drop, the quick switch, a pause, a
    /// settings change, quitting): a waiting press is dropped (its timer can't fire any more), a held key or mouse
    /// button goes up. The key's own later key-up then finds nothing and passes through.</summary>
    static void ReleaseTapHold()
    {
        TapHoldPress[] all;
        lock (thLock)
        {
            if (thHeld.Count == 0) return;
            all = new TapHoldPress[thHeld.Count]; thHeld.Values.CopyTo(all, 0);
            thHeld.Clear(); thCount = 0; thPending = null; thPendingAny = false;
        }
        foreach (var p in all)
        {
            if (p.T != null) try { p.T.Dispose(); } catch { }
            lock (p) p.Fired = true;
            try { LetGo(p); } catch { }
        }
    }

    /// <summary>The key of a tap / hold press went up: a tap (not decided yet) runs the tap job, a hold lets go.</summary>
    static bool TapHoldUp(int idx)
    {
        TapHoldPress p; bool tap;
        lock (thLock)
        {
            if (!thHeld.TryGetValue(idx, out p)) return false;
            thHeld.Remove(idx); thCount = thHeld.Count;
            tap = thPending == p;
            if (tap) { thPending = null; thPendingAny = false; }
        }
        if (p.T != null) p.T.Dispose();
        if (tap) ThreadPool.QueueUserWorkItem(_ => RunTap(p));
        else LetGo(p);
        return true;
    }

    /// <summary>v2.0.6 (review): nothing is sent inside lock (p). SendInput waits for our own key hook, and the hook thread
    /// may be waiting for that lock (a [hold] key let go just as its timer fires): every key on the PC stood still until
    /// Windows gave up on the hook.</summary>
    static void LetGo(TapHoldPress p)
    {
        int vk; string mouse;
        lock (p) { p.Released = true; vk = p.HoldVk; mouse = p.HoldMouse; p.HoldVk = -1; p.HoldMouse = null; }
        if (vk >= 0) SendVk(vk, true);
        if (mouse != null) SendMouse(mouse, true);
    }

    /// <summary>Another key went down while a press waits: it counts as held now. True when that put a key down
    /// (so the caller sends the other key again after it, keeping the order).</summary>
    static bool TapHoldDecideOther(int idx)
    {
        TapHoldPress p;
        lock (thLock) { p = thPending; if (p == null || p.Idx == idx) return false; thPending = null; thPendingAny = false; }
        if (p.T != null) p.T.Dispose();
        FireHold(p);
        lock (p) return p.HoldVk >= 0;
    }

    static void FireHold(TapHoldPress p)
    {
        lock (p) { if (p.Fired) return; p.Fired = true; }
        string a = p.Hold, mouse = null; int vk;
        if (a.StartsWith("key:", StringComparison.OrdinalIgnoreCase) && a.IndexOf('+') < 0 && VK.TryGetValue(a.Substring(4).Trim(), out vk)) SendVk(vk, false);
        else if (a.StartsWith("mouse:", StringComparison.OrdinalIgnoreCase) && IsMouseButton(a.Substring(6))) { vk = -1; mouse = a.Substring(6); SendMouse(mouse, false); }
        else { ThreadPool.QueueUserWorkItem(_ => RunAction(a)); return; }
        bool gone;
        lock (p) { gone = p.Released; if (!gone) { p.HoldVk = vk; p.HoldMouse = mouse; } }
        if (!gone) return;                                  // let go while it was being pressed: up again
        if (vk >= 0) SendVk(vk, true); else SendMouse(mouse, true);
    }

    static void RunTap(TapHoldPress p)
    {
        string a = p.Tap;
        if (a == null || a.StartsWith("hw:", StringComparison.OrdinalIgnoreCase) || a.Equals("own", StringComparison.OrdinalIgnoreCase) || a.Equals("none", StringComparison.OrdinalIgnoreCase))
        { SendVk(p.Vk, false); SendVk(p.Vk, true); return; }     // its own key
        if (a.Equals("disabled", StringComparison.OrdinalIgnoreCase) || a.StartsWith("wheel:", StringComparison.OrdinalIgnoreCase)) return;
        RunAction(a);
    }

    // ---- F8: fields in typed text ---------------------------------------------------------------------
    static string ExpandTextFields(string s)
    {
        if (s.IndexOf('{') < 0) return s;
        var now = DateTime.Now;
        // v1.21 (review COD-13): {space} = a space the settings file would lose at the start or end of the text; filled in
        // first, so a clipboard that holds "{space}" is typed as it is
        if (s.IndexOf("{space}", StringComparison.OrdinalIgnoreCase) >= 0) s = ReplaceField(s, "{space}", " ");
        if (s.IndexOf("{date}", StringComparison.OrdinalIgnoreCase) >= 0) s = ReplaceField(s, "{date}", now.ToString("d", CultureInfo.CurrentCulture));
        if (s.IndexOf("{time}", StringComparison.OrdinalIgnoreCase) >= 0) s = ReplaceField(s, "{time}", now.ToString("t", CultureInfo.CurrentCulture));
        if (s.IndexOf("{clipboard}", StringComparison.OrdinalIgnoreCase) >= 0) s = ReplaceField(s, "{clipboard}", ClipboardText());
        return s;
    }

    static string ReplaceField(string s, string field, string value)
    {
        var sb = new StringBuilder();
        int i = 0;
        while (true)
        {
            int f = s.IndexOf(field, i, StringComparison.OrdinalIgnoreCase);
            if (f < 0) { sb.Append(s, i, s.Length - i); break; }
            sb.Append(s, i, f - i).Append(value);
            i = f + field.Length;
        }
        return sb.ToString();
    }

    /// <summary>The clipboard's text (STA thread, 1 s at most); "" when it holds no text.</summary>
    static string ClipboardText()
    {
        string r = "";
        var t = new Thread(() => { try { if (Clipboard.ContainsText()) r = Clipboard.GetText(); } catch { } });
        t.IsBackground = true; t.SetApartmentState(ApartmentState.STA); t.Start();
        if (!t.Join(1000)) return "";
        if (r.Length > 5000) r = r.Substring(0, 5000);
        return r;
    }

    /// <summary>Key events that type a text: Unicode characters; line breaks as Enter, tabs as Tab.</summary>
    static void AddTextInputs(List<INPUT> list, string text)
    {
        for (int i = 0; i < text.Length; i++)
        {
            char ch = text[i];
            if (ch == '\r') { if (i + 1 < text.Length && text[i + 1] == '\n') continue; ch = '\n'; }
            if (ch == '\n' || ch == '\t')
            {
                int vk = ch == '\n' ? 0x0D : 0x09;
                list.Add(KeyInput(vk, false)); list.Add(KeyInput(vk, true));
                continue;
            }
            list.Add(new INPUT { type = 1, wScan = ch, dwFlags = 0x4, extra = (IntPtr)INJECT_MARK });
            list.Add(new INPUT { type = 1, wScan = ch, dwFlags = 0x4 | 0x2, extra = (IntPtr)INJECT_MARK });
        }
    }

    // ---- F7: recorded step macros ------------------------------------------------------------------------
    class SeqRun { public volatile bool Stop, Endless; }
    static int seqActive;                     // v2.0.6: macros playing right now (also ones already told to stop)
    static readonly Dictionary<string, SeqRun> seqRunning = new Dictionary<string, SeqRun>();

    /// <summary>Plays a seq: macro on the calling (thread-pool) thread; a second trigger of the same macro stops it.</summary>
    static void RunSeq(string action, string arg)
    {
        var run = new SeqRun();
        lock (seqRunning)
        {
            SeqRun old;
            if (seqRunning.TryGetValue(action, out old)) { old.Stop = true; seqRunning.Remove(action); return; }
            seqRunning[action] = run;
        }
        var down = new List<int>();               // keys this macro holds right now
        Interlocked.Increment(ref seqActive);
        try
        {
            string[] parts = arg.Split('|');
            int repeat = 1;
            var steps = new List<KeyValuePair<char, int>>();    // ('+'|'-', vk) or ('w', ms)
            foreach (string raw in parts)
            {
                string p = raw.Trim();
                if (p.Length < 2) continue;
                char c = p[0];
                if (c == 'r' || c == 'R') { int n; if (int.TryParse(p.Substring(1), out n)) repeat = Math.Max(0, Math.Min(99, n)); continue; }
                if (c == 'w' || c == 'W') { int ms; if (int.TryParse(p.Substring(1), out ms)) steps.Add(new KeyValuePair<char, int>('w', Math.Max(0, Math.Min(60000, ms)))); continue; }
                int vk;
                if ((c == '+' || c == '-') && VK.TryGetValue(p.Substring(1).Trim(), out vk)) steps.Add(new KeyValuePair<char, int>(c, vk));
                if (steps.Count >= 500) break;
            }
            if (steps.Count == 0) return;
            run.Endless = repeat == 0;
            int totalWait = 0;
            foreach (var st in steps) if (st.Key == 'w') totalWait += st.Value;
            for (int round = 0; repeat == 0 || round < repeat; round++)
            {
                foreach (var st in steps)
                {
                    if (run.Stop || !cfg.MacrosEnabled) return;      // macros switched off while it plays
                    if (st.Key == 'w') { SeqSleep(run, st.Value); continue; }
                    bool up = st.Key == '-';
                    if (!up && down.Contains(st.Value)) continue;
                    SendVk(st.Value, up);
                    if (up) down.Remove(st.Value); else down.Add(st.Value);
                }
                // let go of keys the recording didn't release, so nothing stays pressed between rounds
                for (int i = down.Count - 1; i >= 0; i--) SendVk(down[i], true);
                down.Clear();
                if (repeat != 1 && totalWait < 20) SeqSleep(run, 20);   // a loop without waits never spins the CPU
            }
        }
        catch (Exception e) { Log("Recorded macro failed: " + e.Message); }
        finally
        {
            for (int i = down.Count - 1; i >= 0; i--) try { SendVk(down[i], true); } catch { }
            lock (seqRunning) { SeqRun cur; if (seqRunning.TryGetValue(action, out cur) && cur == run) seqRunning.Remove(action); }
            Interlocked.Decrement(ref seqActive);
        }
    }

    static void SeqSleep(SeqRun run, int ms)
    {
        while (ms > 0 && !run.Stop) { int d = Math.Min(ms, 50); Thread.Sleep(d); ms -= d; }
    }

    /// <summary>v2.0.6 (review): the bridge is about to end: stop the playing macros and give them up to 300 ms to let go
    /// of the keys they hold (their clean-up doesn't run once the process ends).</summary>
    static void EndSequences()
    {
        StopSequences();
        for (int i = 0; i < 30 && Thread.VolatileRead(ref seqActive) > 0; i++) Thread.Sleep(10);
    }

    /// <summary>v2.0.6 (review): a "repeat until pressed again" macro whose key set is no longer in use stops: the key that
    /// would stop it has another job now. Macros with an end play on (one may have started the program that switched).</summary>
    static void StopOrphanSequences(Settings s)
    {
        lock (seqRunning)
        {
            if (seqRunning.Count == 0) return;
            var gone = new List<string>();
            foreach (var r in seqRunning)
            {
                if (!r.Value.Endless) continue;
                bool there = false;
                foreach (var a in s.Keys.Values) if (a.Trim() == r.Key) { there = true; break; }
                if (!there) foreach (var a in s.Hold.Values) if (a.Trim() == r.Key) { there = true; break; }
                if (!there) { r.Value.Stop = true; gone.Add(r.Key); }
            }
            foreach (string a in gone) seqRunning.Remove(a);
        }
    }

    /// <summary>Stops every playing step macro (panic keys, macros turned off).</summary>
    static void StopSequences()
    {
        lock (seqRunning) { foreach (var r in seqRunning.Values) r.Stop = true; seqRunning.Clear(); }
    }
}
