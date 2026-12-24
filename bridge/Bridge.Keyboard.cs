// Claymore II Control bridge — The keyboard itself: reading its reports (status, battery, profile), onboard memory, the indicator-light finder,
// opening it and writing to it (with time limits), the v1.9.10 sandbox (simulated keyboard), link quality.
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
        if (s != savedSide) { savedSide = s; try { if (sidePath != null) File.WriteAllText(sidePath, s); } catch { } }
    }

    // v1.16 (user): until the keyboard answers, the map shows the side it had the last time instead of always "right"
    static string sidePath, savedSide;
    static void LoadLastSide()
    {
        try { string t = File.Exists(sidePath) ? File.ReadAllText(sidePath).Trim() : ""; if (t == "left" || t == "right" || t == "none") { side = t; savedSide = t; } } catch { }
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
        int n, gen = openGen;
        // v2.0.3 (review H6): a handle closed under the read (unplug, reopen) ends this thread quietly instead of
        // throwing on a background thread, and a late report of an old connection is dropped
        try { while (ctrl != null && gen == openGen && ReadFile(t.Item1, buf, buf.Length, out n, IntPtr.Zero)) { if (gen != openGen) return; HandleReport(buf, n); } }
        catch (ObjectDisposedException) { return; }
        catch (Exception e) { if (gen != openGen) return; Log("Keyboard read error: " + e.GetType().Name); }
        // v1.9.11: a read that fails while this handle is still in use = the device went away (unplugged, re-plugged
        // by Windows after a wake). The loop reopens it; on the dongle we no longer reopen on every resume.
        if (ctrl != null && gen == openGen) { Log("Keyboard read stopped (error " + Marshal.GetLastWin32Error() + "); reopening"); reopenKeyboard = true; Wake(); }
    }

    // v1.25 desk test (Fn + F12 research, owner's F12 key is broken): QUERYRAW sends one READ-ONLY query (first byte 12 =
    // the Get* family in Armoury's HAL) and returns the first reply that echoes it, or FF AA = "not supported". GearLink's
    // dongle sub-queries name 3 "PowerChargeMode", so "12 03" / "12 00 03" are the candidates. Never sends anything else.
    static volatile byte[] queryWant;
    static volatile string queryReply;

    // v1.25 (owner 2026-12-06: "try them all, Fn + Esc fixes it"): RAWSEND sends ONE of the unknown write commands from
    // Armoury's HAL, nothing else: 43 00/01 (SwitchKeyLog), 41 00-03 (SwitchSync / OpenRGB's "allow remote control"),
    // 51 31 … (SetPollingRate), 51 37 … (SetPower, mice-style power config). Returns the keyboard's echo or FF AA.
    static volatile bool rawWrite;
    static string RawSend(string hex)
    {
        var parts = hex.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2 || parts.Length > 10) return "RAWSEND bad";
        var q = new byte[parts.Length];
        for (int i = 0; i < parts.Length; i++)
            if (!byte.TryParse(parts[i], System.Globalization.NumberStyles.HexNumber, null, out q[i])) return "RAWSEND bad";
        bool ok = (q[0] == 0x43 && q[1] <= 1) || (q[0] == 0x41 && q[1] <= 3) || (q[0] == 0x51 && (q[1] == 0x31 || q[1] == 0x37));
        if (!ok) return "RAWSEND only 43 / 41 / 51 31 / 51 37";
        rawWrite = true;
        try { return "RAWSEND " + QueryRaw(hex, true).Substring(9); } finally { rawWrite = false; }
    }

    static string QueryRaw(string hex, bool write = false)
    {
        var parts = hex.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2 || parts.Length > (write ? 10 : 4)) return "QUERYRAW bad";
        var q = new byte[parts.Length];
        for (int i = 0; i < parts.Length; i++)
            if (!byte.TryParse(parts[i], System.Globalization.NumberStyles.HexNumber, null, out q[i])) return "QUERYRAW bad";
        if (q[0] != 0x12 && !(write && rawWrite)) return "QUERYRAW only 12 xx (read-only)";
        queryReply = null;
        queryWant = q;
        var pkt = new byte[q.Length + 1];
        Array.Copy(q, 0, pkt, 1, q.Length);
        try { HidWrite(pkt); } catch (Exception e) { queryWant = null; return "QUERYRAW error=" + e.Message; }
        for (int i = 0; i < 15 && queryReply == null; i++) Thread.Sleep(100);
        queryWant = null;
        string r = queryReply ?? "none";
        Log("Test: " + (write ? "WRITE " : "query ") + BitConverter.ToString(q).Replace("-", " ") + " -> " + r);
        return "QUERYRAW " + r;
    }

    /// <summary>One report from the keyboard (reader threads; in the sandbox the simulated keyboard's answers).</summary>
    static void HandleReport(byte[] buf, int n)
    {
        var want = queryWant;
        if (want != null && n > 2 && ((buf[1] == want[0] && (buf[2] == want[1] || want[0] != 0x12)) || (buf[1] == 0xFF && buf[2] == 0xAA)))
            queryReply = BitConverter.ToString(buf, 0, Math.Min(n, 24)).Replace("-", " ");
        if (PairReply(buf, n, false)) return;            // v1.9.11: a reply to the dongle pairing (Bridge.Hardware.cs)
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
                else if (buf[6] <= 100) { bool changed = battery != buf[6] || batteryState != buf[9]; battery = buf[6]; batteryState = buf[9]; if (changed) { dirty = true; Wake(); } }
                kbIdle = buf[7]; kbSaving = buf[8]; kbLowLevel = buf[10];
                // v1.9.2: [12..13] little-endian looks like the battery voltage in mV (UNVERIFIED: 3.89-3.95 V charging,
                // 3.66-3.82 V on battery with a new cell). [11] has so far always equalled [6].
                int mv = buf[12] | (buf[13] << 8);
                // v2.0.4 (owner 2026-12-14): kept as the keyboard sends it, also above 4.5 V (right after a full charge it
                // reported 4.87 V on the dongle for hours: no cell reaches that, but it is how the keyboard behaves and the
                // history should show it). Only nonsense (no reading, > 6 V) is dropped. The app's learning uses 3.49-4.11 V only.
                batteryMv = mv >= 2500 && mv <= 6000 ? mv : -1;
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
                // v1.9.11: on the dongle [12] = FF while the keyboard sleeps / is off (verified 2026-11-25, Armoury capture):
                // then all keyboard fields are 0 (and just after link-up [12] = 01 with [9] still 0). Those used to set
                // profile 0 and numpad side "left"; now they only tell us the link state.
                if (usbKind == "dongle" && n > 12)
                {
                    if (buf[12] == 0xFF) SetLink(false, "status reply");
                    else if (linkState != 1) SetLink(true, "status reply", linkState == 0);
                }
                bool kbFields = usbKind != "dongle" || (n > 12 && buf[12] != 0xFF && buf[9] != 0);
                if (!kbFields) { dongleFw = Ver(buf, 5); DiagInfo(buf, n); }
                else if (usbKind == "dongle")
                {
                    dongleFw = Ver(buf, 5);
                    string kb = n > 16 ? Ver(buf, 13) : "";
                    if (kb.Length > 0) firmware = kb;
                    DiagInfo(buf, n);
                }
                else firmware = Ver(buf, 5);
                if (kbFields) {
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
            }
            if (n > 2 && buf[1] == 0x12) { lastReply = DateTime.UtcNow; LinkReplied(); }      // the keyboard answered a status query
            else if (n > 4 && buf[0] == 0x03 && buf[1] == 0x81 && buf[2] == 0x04 && buf[3] == 0x00) SetSide(buf[4], "event");
            else if (n > 4 && buf[0] == 0x03 && buf[1] == 0x81 && buf[2] == 0x03 && buf[3] == 0x00 && buf[4] <= 1 && usbKind == "dongle" && RestZero(buf, 5, n))
                SetLink(buf[4] == 1, "dongle event");        // v1.9.11: 03 81 03 00 01 = link up, 00 = link down
            else SpecialReport(buf, n);
            // other reports on the event interface (key states) are only compared with the learned numpad-key codes,
            // or kept in memory while the learn window is open; they are never logged or saved
        }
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
    // numpad keys (M1-M4) with a focus job: a tap runs the job on release. v2.0.1: the old built-in chord (two M keys
    // with focus jobs together = focus mode) is gone; together-presses are the [keys] combos now (ComboEdge).
    static readonly long[] focusKeyDown = new long[4];      // 0 up, >0 down since (ticks)

    static void CountFocus(string job)
    {
        job = job.Trim().ToLowerInvariant();
        if (job == "off") job = "stop";
        int j = Array.IndexOf(FOCUS_JOBS, job);
        Interlocked.Increment(ref focusPresses[j < 0 ? 0 : j]);
        // v1.9.16 (review O1): wake the app, which then reads the counts once (it no longer asks every second);
        // v1.10 (D1): pushed over the control pipe instead of a named event
        PushAll("EVENT FOCUSKEY", false);
    }

    static void FocusKeyEdge(int i, string job, bool down)
    {
        if (i < 0 || i >= 4) { if (down) CountFocus(job); return; }
        if (down)
        {
            if (Interlocked.Read(ref focusKeyDown[i]) != 0) return;            // the keyboard's repeats while held
            Interlocked.Exchange(ref focusKeyDown[i], DateTime.UtcNow.Ticks);
        }
        else if (Interlocked.Exchange(ref focusKeyDown[i], 0) > 0) CountFocus(job);    // a tap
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

    // v2.0.3 (review H5): Sync and a hardware key action both write into a stored profile; one at a time
    static readonly object storeLock = new object();

    static void SyncOnboard()
    {
        onboardState = "syncing";
        lock (storeLock)
        try
        {
            if (cfg.ReadOnly) throw new IOException("[debug] read_only is on, nothing can be written");   // v2.0.3 (M14)
            switchTarget = -1; Interlocked.Increment(ref switchSerial);   // v2.0.3 (H5): a pending profile-switch retry stops
            var slots = ReadOnboard();
            if (!RefreshInfo(1000)) throw new IOException("the keyboard didn't answer");
            int back = activeProfile, n = Math.Min(6, profileCount), done = 0;
            for (int i = 1; i <= n; i++)
            {
                var s = slots[i];
                if (s.Fx < 0) continue;
                // v2.0.3 (review H5): nothing is written until the keyboard itself says this slot is the active one, so
                // a late or lost switch can't put the effect into the profile that was active before
                bool on = false;
                for (int tryNo = 0; tryNo < 3 && !on; tryNo++)
                {
                    HidWrite(new byte[] { 0x00, 0x51, 0x00, 0x00, 0x00, (byte)i });
                    Thread.Sleep(150 + 150 * tryNo);
                    on = RefreshInfo(1000) && activeProfile == i;
                }
                if (!on) throw new IOException("the keyboard didn't switch to slot " + i + " (it reports slot " + activeProfile + "); nothing was written to it");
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

    // v1.21 (review COD-10): the loop's open runs on the I/O thread with a 3 s limit. openWaiting says the loop still
    // waits for it; an open that finds the keyboard after the loop gave up closes what it opened instead of handing a
    // handle to a loop that skipped the "just opened" steps (the next try opens it again).
    static readonly object openLock = new object();
    static bool openGuarded, openWaiting, openResult;

    static bool OpenKeyboard()
    {
        if (sandbox) return Publish(Sandbox.Open, null);
        var listen = new List<Tuple<SafeFileHandle, int>>();
        var consumer = new List<Tuple<SafeFileHandle, int>>();
        // v1.9.2 (user): the dongle usually stays plugged in; when the USB cable is in too, the cable wins. Only the
        // interfaces of one device are opened (both at once mixed the dongle's replies into the cable's, e.g. onboard memory).
        var paths = new List<string>(HidPaths());
        string want = "pid_" + (WiredPresent(paths) ? "1934" : "196b");
        SafeFileHandle mine = null; string minePath = null; int mineLen = 0;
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
            if (caps.UsagePage == 0xFF00 && caps.Usage == 1 && caps.OutputReportByteLength >= 65 && mine == null)
            {
                mine = h; minePath = path; mineLen = caps.OutputReportByteLength;
                HIDP_CAPS c2; var rh = OpenHid(path, out c2);
                if (rh != null) listen.Add(Tuple.Create(rh, (int)caps.InputReportByteLength));
            }
            else if (caps.UsagePage == 0xFFC0 && caps.InputReportByteLength > 0) listen.Add(Tuple.Create(h, (int)caps.InputReportByteLength));
            else if (caps.UsagePage == 0x0C && caps.InputReportByteLength > 0) consumer.Add(Tuple.Create(h, (int)caps.InputReportByteLength));
            else h.Dispose();
        }
        Action dropAll = () => { if (mine != null) mine.Dispose(); foreach (var l in listen) l.Item1.Dispose(); foreach (var l in consumer) l.Item1.Dispose(); };
        if (mine == null || ctrl != null) { dropAll(); return false; }
        bool ok = Publish(() =>
        {
            ctrl = OverlappedTwin(mine, minePath); reportLen = mineLen; kbOpenedAt = DateTime.UtcNow;
            usbKind = minePath.IndexOf("pid_196b", StringComparison.OrdinalIgnoreCase) >= 0 ? "dongle" : "wired";   // v1.9.1: for the bug-report summary
            Log("Opened Claymore II: " + minePath);
            StartReaders(listen, consumer);
            return true;
        }, dropAll);
        if (ok) LinkProbe();                             // the reply tells us whether the keyboard is linked (dongle [12]); outside the lock
        return ok;
    }

    /// <summary>v1.21 (COD-10): makes an open the loop's handle only while the loop still waits for it.</summary>
    static bool Publish(Func<bool> publish, Action drop)
    {
        lock (openLock)
        {
            if (openGuarded && !openWaiting)
            {
                if (drop != null) drop();
                Log("Keyboard found after the open's time limit; let go, the next try opens it again");
                return false;
            }
            bool ok = publish();
            if (openGuarded) { openWaiting = false; openResult = ok; }
            return ok;
        }
    }

    static void StartReaders(List<Tuple<SafeFileHandle, int>> listen, List<Tuple<SafeFileHandle, int>> consumer)
    {
        lock (readers) { foreach (var l in listen) readers.Add(l.Item1); foreach (var l in consumer) readers.Add(l.Item1); }
        foreach (var l in listen) { var th = new Thread(Reader); th.IsBackground = true; th.Start(l); }
        foreach (var l in consumer) { var th = new Thread(ConsumerReader); th.IsBackground = true; th.Start(l); }
        if (consumer.Count == 0) Log("Wheel: the keyboard's volume-key interface couldn't be opened");
        linkState = usbKind == "dongle" ? -1 : 1; Interlocked.Exchange(ref linkUpTicks, 0);
    }

    // ---- v1.9.10 sandbox (tools/uitest.ps1, user 2026-11-25: "the test must not affect my use of the PC or the keyboard")
    // "--sandbox" runs a second bridge next to the real one: its own data folder (CLAYMORE_DATA, required) and control
    // port (CLAYMORE_PORT, default 5580), no HID device opened, no key hook, no foreground hook (the test says which
    // program is in front with FRONT), no on-screen hints, no OpenRGB port, never dark. A simulated Claymore II on the
    // cable answers the status / power / indicator queries and takes profile switches and keyboard settings in memory.
    // Frames are drawn as usual (FRAME shows them) and then dropped.
    static bool sandbox;
    static class Sandbox
    {
        static volatile int profile = 1, sleepCode = 2, saving = 0, lowLevel = 20, indicator = 0;
        public static bool Open()
        {
            ctrl = new SafeFileHandle(new IntPtr(1), false); kbOpenedAt = DateTime.UtcNow;      // a stand-in: nothing is ever read from or written to it
            reportLen = 65; usbKind = "wired";
            Log("Sandbox: simulated Claymore II (no device opened)");
            QuerySide();
            return true;
        }
        public static void Write(byte[] b)
        {
            if (b.Length < 3) return;
            if (b[1] == 0x51)
            {
                if (b[2] == 0x00 && b[5] >= 1 && b[5] <= 6) profile = b[5];
                else if (b[2] == 0x38) sleepCode = b[5];
                else if (b[2] == 0x39) saving = b[5];
                else if (b[2] == 0x0A) indicator = b[5];
                else if (b[2] == 0x3A) lowLevel = b[5];
                return;
            }
            if (b[1] != 0x12) return;                             // frames and the rest: nothing to answer
            var r = new byte[65]; r[1] = 0x12; r[2] = b[2];
            if (b[2] == 0x00)
            {
                r[5] = 0x04; r[6] = 0x93; r[7] = 0x30;                 // firmware 30.93.04
                r[9] = 6; r[10] = 0; r[11] = (byte)profile; r[17] = 0x00; // 6 profiles, numpad on the left
                r[18] = 0x03; r[19] = 0x00; r[20] = 0x02;              // numpad firmware 2.00.03
            }
            else if (b[2] == 0x01)
            {
                r[6] = 80; r[7] = (byte)sleepCode; r[8] = (byte)saving; r[9] = 0; r[10] = (byte)lowLevel; r[11] = 80;
                r[12] = 3850 & 0xFF; r[13] = 3850 >> 8;                // 3.85 V
            }
            else if (b[2] == 0x02) r[6] = (byte)indicator;
            else return;
            ThreadPool.QueueUserWorkItem(_ => { Thread.Sleep(3); if (ctrl != null) HandleReport(r, r.Length); });
        }
    }

    /// <summary>v1.9.2: is the keyboard on the USB cable (0B05:1934)?</summary>
    static bool WiredPresent(IEnumerable<string> paths)
    {
        foreach (string path in paths) { string p = path.ToLowerInvariant(); if (p.Contains("vid_0b05") && p.Contains("pid_1934")) return true; }
        return false;
    }

    static void CloseKeyboard()
    {
        var h = ctrl; ctrl = null; openGen++;
        if (h != null) { if (!sandbox) CancelIoEx(h, IntPtr.Zero); h.Dispose(); }     // v1.24 (COD-4): a stuck write ends too
        lock (readers)                                   // v2.0.4 (Neon review #8): the open may add readers on its own thread
        {
            foreach (var r in readers) { CancelIoEx(r, IntPtr.Zero); r.Dispose(); }
            readers.Clear();
        }
    }

    static readonly HashSet<int> readOnlyLogged = new HashSet<int>();

    // ---- v1.24 (review COD-4): a time limit on every write -------------------------------------------------------
    // Before, only frames and the open went through TimedIo; status questions, the link probe, the battery query,
    // ApplyPower and the hand-back wrote straight from the worker loop on a blocking handle, and a write that met a
    // suspended keyboard could stop the loop (no frames, no answers to the app: "Helper not responding"). Now the control
    // handle is a second, overlapped handle on the same interface: each write waits at most WRITE_LIMIT_MS, then it is
    // cancelled and fails like any other write (callers already handle IOException).
    const int WRITE_LIMIT_MS = 1000, LOCK_LIMIT_MS = WRITE_LIMIT_MS + 100;   // v2.0.6: a slow write of another thread is waited for, not taken for a dead keyboard
    static volatile bool ctrlOverlapped;
    static ManualResetEvent writeEvent = new ManualResetEvent(false);   // v2.0.4 (Neon review #5): replaced with the blocks below
    static IntPtr writeOv, writeBuf;                     // unmanaged: the driver may touch them until the write completes
    static int writeBufLen;

    /// <summary>The handle writes go through: an overlapped twin of <paramref name="h"/> when Windows gives one (the
    /// blocking handle is then closed), else <paramref name="h"/> itself.</summary>
    static SafeFileHandle OverlappedTwin(SafeFileHandle h, string path)
    {
        ctrlOverlapped = false;
        if (sandbox || h == null) return h;
        var o = CreateFile(path, 0xC0000000, 3, IntPtr.Zero, 3, 0x40000000 /* FILE_FLAG_OVERLAPPED */, IntPtr.Zero);
        if (o.IsInvalid) { Log("Keyboard writes: no overlapped handle (" + Marshal.GetLastWin32Error() + "), writes have no time limit"); return h; }
        h.Dispose();
        ctrlOverlapped = true;
        return o;
    }

    /// <summary>One overlapped write with a time limit (called under writeLock, so one at a time).</summary>
    static void WriteLimited(SafeFileHandle h, byte[] buf)
    {
        if (writeOv == IntPtr.Zero) writeOv = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(NativeOverlapped)));
        if (writeBufLen < buf.Length) { if (writeBuf != IntPtr.Zero) Marshal.FreeHGlobal(writeBuf); writeBuf = Marshal.AllocHGlobal(buf.Length); writeBufLen = buf.Length; }
        Marshal.Copy(buf, 0, writeBuf, buf.Length);
        writeEvent.Reset();
        var ov = new NativeOverlapped { EventHandle = writeEvent.SafeWaitHandle.DangerousGetHandle() };
        Marshal.StructureToPtr(ov, writeOv, false);
        int done;
        if (!WriteFile(h, writeBuf, buf.Length, IntPtr.Zero, writeOv))
        {
            int err = Marshal.GetLastWin32Error();
            if (err != 997) throw new IOException("HID write failed: " + err);       // 997 = ERROR_IO_PENDING
            if (!writeEvent.WaitOne(WRITE_LIMIT_MS))
            {
                try { CancelIoEx(h, writeOv); } catch (ObjectDisposedException) { }     // v2.0.6: closed meanwhile (that cancels it too)
                if (!writeEvent.WaitOne(1000))
                {
                    // the driver didn't finish the cancel yet: it may still use these blocks, so never reuse them
                    writeOv = IntPtr.Zero; writeBuf = IntPtr.Zero; writeBufLen = 0;
                    // v2.0.4 (Neon review #5): the event too: the late finish would set it during a later write
                    writeEvent = new ManualResetEvent(false);
                }
                throw new IOException("keyboard write timed out (" + WRITE_LIMIT_MS + " ms)");
            }
        }
        if (!GetOverlappedResult(h, writeOv, out done, false)) throw new IOException("HID write failed: " + Marshal.GetLastWin32Error());
    }

    /// <summary>v2.0.3 (review M14): a write on a blocking (non-overlapped) handle with the same time limit as the
    /// overlapped one: it runs on a pool thread; after WRITE_LIMIT_MS it is cancelled and fails like any other write
    /// (the pool thread may stay blocked until the device goes away, the caller doesn't).</summary>
    static void BlockingWriteLimited(SafeFileHandle h, byte[] buf)
    {
        Exception err = null;
        var done = new ManualResetEvent(false);
        int owners = 2;                                  // v2.0.4 (Neon review #9): the last of the two closes the event
        ThreadPool.QueueUserWorkItem(_ =>
        {
            try { int w; if (!WriteFile(h, buf, buf.Length, out w, IntPtr.Zero)) err = new IOException("HID write failed: " + Marshal.GetLastWin32Error()); }
            catch (Exception e) { err = e; }
            done.Set();
            if (Interlocked.Decrement(ref owners) == 0) done.Dispose();
        });
        bool finished = done.WaitOne(WRITE_LIMIT_MS);
        if (Interlocked.Decrement(ref owners) == 0) done.Dispose();
        if (!finished) { try { CancelIoEx(h, IntPtr.Zero); } catch { } throw new IOException("HID write timed out"); }
        if (err != null) throw err as IOException ?? new IOException(err.Message);
    }

    static void HidWrite(byte[] data)
    {
        byte[] buf = data;
        if (data.Length != reportLen)                    // short commands are padded to the report size; frame packets already fit
        {
            buf = new byte[reportLen];
            Array.Copy(data, buf, Math.Min(data.Length, reportLen));
        }

        // a suspended keyboard (e.g. after sleep with wake disabled) can block a write forever: never wait long for the lock
        // v1.9.11 (Armoury's way): over the dongle nothing at all is sent while the keyboard isn't linked or the link is
        // still settling - only the status probe that asks the dongle whether it is linked.
        // v1.21 (review PUB-9): [debug] read_only (for trying the code on another keyboard): lighting frames (00 C0) and
        // questions (00 12) only; settings, onboard memory and hand-back writes are dropped and logged once per command
        var rc = cfg;
        if (rc != null && rc.ReadOnly && data.Length >= 2 && data[1] != 0xC0 && data[1] != 0x12)
        {
            int cmd = data.Length >= 3 ? data[1] << 8 | data[2] : data[1] << 8;
            lock (readOnlyLogged) if (readOnlyLogged.Add(cmd)) Log("Read-only ([debug] read_only): not sent " + data[1].ToString("X2") + (data.Length >= 3 ? " " + data[2].ToString("X2") : ""));
            return;
        }
        if (pairingActive && !pairWriter) throw new IOException("dongle pairing in progress");
        if (!sandbox && usbKind == "dongle" && !linkProbe && !pairWriter && ctrl != null && !FramesReady()) throw new IOException("keyboard not linked (dongle link " + LinkWord() + ")");
        if (!Monitor.TryEnter(writeLock, LOCK_LIMIT_MS)) throw new IOException("keyboard busy / not responding");
        try
        {
            var h = ctrl;
            if (sandbox) { if (h == null) throw new IOException("HID write failed: closed"); }
            else if (h == null) throw new IOException("HID write failed: closed");
            else if (ctrlOverlapped) WriteLimited(h, buf);
            else BlockingWriteLimited(h, buf);            // v2.0.3 (review M14): the fallback handle gets the time limit too
            if (data.Length >= 2 && data[1] == 0x12) { LinkQuerySent(); Interlocked.Exchange(ref queryQuietUntil, DateTime.UtcNow.Ticks + QUERY_QUIET_MS * TimeSpan.TicksPerMillisecond); }
            if (sandbox) Sandbox.Write(buf);
        }
        // v2.0.6 (review): the keyboard was closed (unplugged, reopened) under this write. Callers on pool threads only expect
        // an IOException; anything else would end the bridge.
        catch (ObjectDisposedException) { throw new IOException("HID write failed: closed"); }
        finally { Monitor.Exit(writeLock); }
    }

    // ---- v1.9.11 dongle link, Armoury's way (user, 2026-11-25: "replace our dongle wake code with Armoury's - maybe
    // ours breaks the connection"; not proven, but the safest change). Armoury (captured 2026-11-25):
    //  - the dongle sends 03 81 03 00 01 when the keyboard links up (wake, switch to 2.4 GHz) and 03 81 03 00 00 when
    //    the link drops (sleep) - "00" seen once in the pcap, the rest of the report is 0;
    //  - while the link is down Armoury sends nothing; it starts asking again ~6 s after link-up; it sends nothing
    //    extra on wake (the keyboard keeps its state).
    // Here: linkState from that event, with the 12 00 reply byte [12] (FF / 01) as a fallback. KbReady() = cable, or
    // dongle linked for LINK_SETTLE_S. Every write (frames, queries, settings, profile switches) waits for it.
    // v1.9.11 desk check (user, 2026-11-26): with 6 s of silence the keyboard showed its own onboard profile after every
    // wake. User decision: our lighting frames go out after FRAME_SETTLE_S; queries, settings and HW still wait 6 s.
    const double LINK_SETTLE_S = 6;
    const double FRAME_SETTLE_S = 1;
    static volatile int linkState = 1;       // dongle: -1 unknown (just opened), 0 down, 1 up; the cable is always 1
    static long linkUpTicks;                 // when the link came up (0 = up since we opened: no settling wait)
    static volatile int openGen;             // +1 on every close (a reader of an old handle can tell)
    [ThreadStatic] static bool linkProbe;
    static DateTime linkDownAt = DateTime.MinValue;
    // v1.9.11 (user: "when I turn off the keyboard the app thinks it's sleeping"): the dongle reports the same "link down"
    // for sleep and power-off. In app control the bridge resends the lights every second, so the keyboard doesn't sleep
    // while they are on: a drop then means switched off / out of range / flat battery (UNVERIFIED, desk test M12).
    // 0 = lights were off (our sleep timer / PC asleep: the keyboard sleeps), 1 = lights were on, 2 = onboard mode (can't tell)
    static volatile int linkDownWhy;
    // v1.15 (user: "asleep, but the app said off or out of range"): the log showed two such cases, both with a sleeping
    // keyboard: a mouse move brought our lights back ("Input again") while the keyboard slept on (only its own keys wake
    // it, G3), and a bridge start while it slept. In app mode the keyboard sleeps only after our sleep timer (the user's
    // "Sleep after" setting, no input) turned the lights off, plus its own 1 min. So it can only be asleep when none of
    // its keys was pressed for that long (user: tied to the setting); a drop sooner still means off / out of range.
    static bool KbMaySleep()
    {
        double limit = SleepLimit();
        return limit > 0 && DateTime.UtcNow.Ticks - Interlocked.Read(ref lastNormalKey) >= (long)((limit + 60) * TimeSpan.TicksPerSecond);
    }
    static bool KbReady() { return LinkUpFor(LINK_SETTLE_S); }
    /// <summary>Lighting frames may go out (dongle linked for FRAME_SETTLE_S); also the HidWrite gate.</summary>
    static bool FramesReady() { return LinkUpFor(FRAME_SETTLE_S); }
    static bool LinkUpFor(double s)
    {
        if (ctrl == null || pairingActive) return false;
        if (sandbox || usbKind != "dongle") return true;
        return linkState == 1 && DateTime.UtcNow.Ticks >= Interlocked.Read(ref linkUpTicks) + (long)(s * TimeSpan.TicksPerSecond);
    }
    /// <summary>For STATUS link=: none | cable | up | wait (settling) | down (asleep) | off (switched off) | lost (either) | unknown.</summary>
    static string LinkWord()
    {
        if (ctrl == null) return "none";
        if (sandbox || usbKind != "dongle") return "cable";
        return linkState == 0 ? (linkDownWhy == 1 ? "off" : linkDownWhy == 2 ? "lost" : "down") : linkState < 0 ? "unknown" : KbReady() ? "up" : "wait";
    }
    static bool RestZero(byte[] b, int from, int n) { for (int i = from; i < Math.Min(n, 16); i++) if (b[i] != 0) return false; return true; }
    static void SetLink(bool up, string src, bool settle = true)
    {
        int want = up ? 1 : 0, was = linkState;
        if (was == want) return;
        linkState = want;
        DateTime now = DateTime.UtcNow;
        if (up)
        {
            Interlocked.Exchange(ref linkUpTicks, settle ? now.Ticks : 0);
            Log("Dongle link up (" + src + ")" + (settle ? ", lighting again in " + FRAME_SETTLE_S + " s, questions in " + LINK_SETTLE_S + " s" : "") +
                (linkDownAt != DateTime.MinValue && was == 0 ? "; it was down " + (now - linkDownAt).TotalSeconds.ToString("0") + " s" : ""));
            LinkAfterSleep();
            // (no key release here: the keyboard is usually woken by a key press, and that key is really held - 2026-11-30)
        }
        else
        {
            linkDownAt = now;
            // v2.0.6 (review): the keyboard's last report still had keys down: Windows' driver goes on repeating them, and a
            // repeat pressed the key (or its remap) again 30 ms after we had let go of it
            ReleaseHeld("dongle link down", null, Interlocked.Read(ref ksBitsTicks) != 0 && Interlocked.Read(ref ksEmptyTicks) == 0);
            linkDownWhy = onboardMode ? 2 : (kbIdlePaused || blackout || KbMaySleep()) ? 0 : 1;
            Log("Dongle link down (" + src + "): " + (linkDownWhy == 0 ? "the keyboard sleeps (lights were off, or no key pressed for the sleep time + 1 min)" : linkDownWhy == 1 ? "a key was pressed within the sleep time + 1 min, so the keyboard was probably switched off or is out of range" : "the keyboard sleeps or is off") + "; sending nothing until it links up");
        }
        Wake();
    }
    /// <summary>The one status query allowed while the dongle link is down or unknown (the dongle answers it itself).</summary>
    static void LinkProbe()
    {
        linkProbe = true;
        try { HidWrite(new byte[] { 0x00, 0x12 }); } catch (IOException e) { LogQueryFailure("Link probe", e); }
        finally { linkProbe = false; }
    }

    // ---- v1.9.10 link diagnostics (user, 2026-11-25: twice the dongle stayed plugged in but the keyboard stopped
    // talking to it; unplugging the dongle or switching the keyboard off and on didn't help, only the cable did).
    // The dongle may answer the device-info query itself, so "answered" doesn't prove the keyboard is linked. Log:
    // the device-info reply on the dongle whenever it changes (dongle fw, keyboard fw, profile, side - raw bytes too),
    // when battery answers (they need the keyboard, unverified) stop / come back on the dongle, and the dongle being
    // plugged in or removed while we use the cable. Nothing about key presses is logged.
    static string diagInfo = "";
    static DateTime diagSince = DateTime.MinValue;       // when we started expecting answers (open / input again)
    static bool diagBatteryMissing;
    static void DiagInfo(byte[] buf, int n)
    {
        if (n < 22) return;
        string raw = BitConverter.ToString(buf, 5, 17).Replace("-", " ");
        if (raw == diagInfo) return;
        diagInfo = raw;
        // v1.9.11 P1: the dongle reporting no keyboard firmware = the keyboard is momentarily not linked (seen flapping
        // every few seconds before keys got stuck): let go of held keys and treat the link as weak for 30 s
        if (usbKind == "dongle" && buf[13] == 0 && buf[14] == 0)
        { }   // nothing done here (only logged): no key release: this reply may only be the dongle answering for a busy keyboard (unverified), and letting go of a key the user really holds (Shift, W) would be worse
        Log("Dongle reports: dongle fw " + Ver(buf, 5) + ", keyboard fw " + Ver(buf, 13) + ", profile " + buf[11] +
            ", numpad byte 0x" + buf[17].ToString("X2") + " (bytes 5-21: " + raw + ")");
    }
    static void DiagReset(DateTime now) { diagInfo = ""; diagSince = now; diagBatteryMissing = false; }
    /// <summary>Called by the loop every pass while the dongle is open and the keyboard should be awake.</summary>
    static void DiagBattery(DateTime now)
    {
        DateTime from = batteryReadAt > diagSince ? batteryReadAt : diagSince;
        double gap = (now - from).TotalSeconds;
        if (!diagBatteryMissing && diagSince != DateTime.MinValue && gap > 90)
        {
            diagBatteryMissing = true;
            Log("No battery answer over the dongle for " + gap.ToString("0") + " s (keyboard not linked?); the dongle itself last answered " +
                (lastReply == DateTime.MinValue ? "never" : (now - lastReply).TotalSeconds.ToString("0") + " s ago") + LinkStatus());
        }
        else if (diagBatteryMissing && batteryReadAt > diagSince && (now - batteryReadAt).TotalSeconds < 5)
        {
            diagBatteryMissing = false;
            Log("Battery answers over the dongle again (keyboard linked), " + (batteryReadAt - diagSince).TotalSeconds.ToString("0") + " s after we started asking");
        }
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
    /// <summary>v1.9.11 P1: % of the last status checks without an answer (0 until 5 were measured).</summary>
    static int LinkLostPct()
    {
        lock (linkLock)
        {
            if (linkCount < 5) return 0;
            int lost = 0; for (int i = 0; i < linkCount; i++) if (linkLost[i]) lost++;
            return lost * 100 / linkCount;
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
        if (!Monitor.TryEnter(writeLock, LOCK_LIMIT_MS)) throw new IOException("keyboard busy / not responding");
        try
        {
            for (int n = 0; n < 8; n++)
            {
                pkt[1] = 0xC0; pkt[2] = 0x81; pkt[3] = (byte)(0x90 - 0x0F * n);
                Array.Copy(data, n * 60, pkt, 5, 60);
                HidWrite(pkt);
            }
            Interlocked.Increment(ref framesSent);
        }
        finally { Monitor.Exit(writeLock); }
    }
    static int framesSent;                               // v2.0.7: since the last battery history row
    static readonly byte[] frameData = new byte[480];
    static byte[] framePkt;
}
