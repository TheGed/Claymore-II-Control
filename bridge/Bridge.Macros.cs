// Claymore II Control bridge — v1.9.19: text fields in "text:" macros (F8) and recorded step macros "seq:" (F7).
// Part of the ClaymoreIIBridge class (see ClaymoreIIBridge.cs).
//
// text:  {date} {time} {clipboard} are filled in when the macro runs (date / time in the Windows format of this user;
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
    // ---- F8: fields in typed text ---------------------------------------------------------------------
    static string ExpandTextFields(string s)
    {
        if (s.IndexOf('{') < 0) return s;
        var now = DateTime.Now;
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
    class SeqRun { public volatile bool Stop; }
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
        }
    }

    static void SeqSleep(SeqRun run, int ms)
    {
        while (ms > 0 && !run.Stop) { int d = Math.Min(ms, 50); Thread.Sleep(d); ms -= d; }
    }

    /// <summary>Stops every playing step macro (panic keys, macros turned off).</summary>
    static void StopSequences()
    {
        lock (seqRunning) { foreach (var r in seqRunning.Values) r.Stop = true; seqRunning.Clear(); }
    }
}
