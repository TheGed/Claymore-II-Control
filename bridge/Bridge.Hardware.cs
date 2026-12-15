// Claymore II Control bridge — v1.9.11: things stored IN the keyboard (hardware key remap, hardware macros) and
// re-pairing the 2.4 GHz dongle. All from the Armoury Crate / ASUS Pairing Tool captures of 2026-11-25
// (docs/protocol.md "Settings", "Hardware macros", "Dongle pairing"); re-implemented from the protocol tables only.
// Part of the ClaymoreIIBridge class.

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Microsoft.Win32.SafeHandles;

static partial class ClaymoreIIBridge
{
    // ---- key ids for 51 20 / 53 --------------------------------------------------------------------------------
    // Verified on the Claymore II (Armoury captures, cable): F2 = 0x71, A = 0x1F, B = 0x32, C = 0x30. These are the
    // classic IBM "key position" numbers (Esc 110, F1-F12 112-123, numpad 90-108 match ASUS's Azoth list too), so the
    // rest of this table follows that numbering - UNVERIFIED per key until the desk test (docs/desk-tests.md M5 / M6).
    static readonly Dictionary<string, int> HW_IDS = BuildHwIds();
    static Dictionary<string, int> BuildHwIds()
    {
        var d = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        d["Backtick"] = 1;
        string digits = "1234567890"; for (int i = 0; i < 10; i++) d[digits[i].ToString()] = 2 + i;
        d["Minus"] = 12; d["Equals"] = 13; d["Backspace"] = 15; d["Tab"] = 16;
        string r1 = "QWERTYUIOP"; for (int i = 0; i < r1.Length; i++) d[r1[i].ToString()] = 17 + i;
        d["LeftBracket"] = 27; d["RightBracket"] = 28; d["Backslash"] = 29; d["CapsLock"] = 30;
        string r2 = "ASDFGHJKL"; for (int i = 0; i < r2.Length; i++) d[r2[i].ToString()] = 31 + i;
        d["Semicolon"] = 40; d["Quote"] = 41; d["IsoHash"] = 42; d["Enter"] = 43; d["LeftShift"] = 44; d["Shift"] = 44; d["IsoBackslash"] = 45;
        string r3 = "ZXCVBNM"; for (int i = 0; i < r3.Length; i++) d[r3[i].ToString()] = 46 + i;
        d["Comma"] = 53; d["Period"] = 54; d["Slash"] = 55; d["RightShift"] = 57;
        d["LeftCtrl"] = 58; d["Ctrl"] = 58; d["LeftAlt"] = 60; d["Alt"] = 60; d["Space"] = 61; d["RightAlt"] = 62; d["AltGr"] = 62; d["RightCtrl"] = 64;
        d["Insert"] = 75; d["Delete"] = 76; d["Left"] = 79; d["Home"] = 80; d["End"] = 81; d["Up"] = 83; d["Down"] = 84;
        d["PageUp"] = 85; d["PageDown"] = 86; d["Right"] = 89;
        d["NumLock"] = 90; d["Num7"] = 91; d["Num4"] = 92; d["Num1"] = 93; d["NumDivide"] = 95; d["Num8"] = 96; d["Num5"] = 97;
        d["Num2"] = 98; d["Num0"] = 99; d["NumMultiply"] = 100; d["Num9"] = 101; d["Num6"] = 102; d["Num3"] = 103;
        d["NumDecimal"] = 104; d["NumMinus"] = 105; d["NumPlus"] = 106; d["NumEnter"] = 108;
        d["Esc"] = 110; for (int i = 1; i <= 12; i++) d["F" + i] = 111 + i;
        d["PrintScreen"] = 124; d["ScrollLock"] = 125; d["Pause"] = 126; d["LeftWin"] = 127; d["Win"] = 127; d["Menu"] = 129;
        return d;
    }

    /// <summary>The 51 20 target bytes for an action, or null when it can't live in the keyboard.
    /// default FF · disabled 00 · key = its id · mouse left F0 01 / right F1 01 · media volup BB / mute B8 (verified).</summary>
    static byte[] HwTarget(string action)
    {
        string a = action.Trim().ToLowerInvariant();
        if (a == "default" || a == "none") return new byte[] { 0xFF };
        if (a == "disabled") return new byte[] { 0x00 };
        if (a == "mouse:left") return new byte[] { 0xF0, 0x01 };
        if (a == "mouse:right") return new byte[] { 0xF1, 0x01 };
        if (a == "media:volup") return new byte[] { 0xBB };
        if (a == "media:mute") return new byte[] { 0xB8 };
        int id;
        if (a.StartsWith("key:") && a.IndexOf('+') < 0 && HW_IDS.TryGetValue(a.Substring(4).Trim(), out id)) return new byte[] { (byte)id };
        return null;
    }

    /// <summary>A combo "key:Ctrl+Shift+S" as hardware macro steps (key id, 02 press / 01 release, delay after).</summary>
    static List<byte[]> HwComboSteps(string action)
    {
        string a = action.Trim();
        if (!a.StartsWith("key:", StringComparison.OrdinalIgnoreCase) || a.IndexOf('+') < 0) return null;
        var ids = new List<int>();
        foreach (var part in a.Substring(4).Split('+')) { int id; if (!HW_IDS.TryGetValue(part.Trim(), out id)) return null; ids.Add(id); }
        if (ids.Count < 2 || ids.Count > 7) return null;
        var steps = new List<byte[]>();
        foreach (int id in ids) steps.Add(new byte[] { (byte)id, 0x02, 10, 0 });                       // press, 10 ms
        for (int i = ids.Count - 1; i >= 0; i--) steps.Add(new byte[] { (byte)ids[i], 0x01, 10, 0 });  // release
        return steps;
    }

    // HW <key> <action>: writes one key's job into the keyboard's active profile and saves it (50 55).
    // <action> = default | disabled | key:<name> | key:<a>+<b>… (stored as a hardware macro) | mouse:left|right |
    // media:volup|mute. Unverified: whether it is kept per onboard profile, and that it works with no software running.
    static string HwCommand(string req)
    {
        var p = req.Split(new[] { ' ' }, 3, StringSplitOptions.RemoveEmptyEntries);
        if (p.Length < 3) return "HW error=usage";
        if (ctrl == null) return "HW error=not_connected";
        if (!KbReady()) return "HW error=not_linked";
        if (pairState == "running" || onboardState == "syncing") return "HW error=busy";   // v2.0.3 (H5): not during Sync
        if (cfg.ReadOnly) return "HW error=read_only";   // v2.0.3 (review M14): [debug] read_only drops the writes, so never claim "HW ok"
        string key = p[1], action = p[2];
        int src;
        if (!HW_IDS.TryGetValue(key, out src) || key.Equals("Shift", StringComparison.OrdinalIgnoreCase) || key.Equals("Ctrl", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("Alt", StringComparison.OrdinalIgnoreCase) || key.Equals("Win", StringComparison.OrdinalIgnoreCase)) return "HW error=key_not_supported";
        byte[] target = HwTarget(action);
        List<byte[]> steps = target == null ? HwComboSteps(action) : null;
        if (target == null && steps == null) return "HW error=action_not_supported";
        lock (storeLock)                                  // v2.0.3 (review H5): never at the same time as Sync
        try
        {
            if (target != null)
            {
                var pkt = new List<byte> { 0x00, 0x51, 0x20, (byte)src, 0x00 }; pkt.AddRange(target);
                HidWrite(pkt.ToArray()); Thread.Sleep(60);
            }
            else
            {
                // as Armoury does it: the key back to normal, play mode 01 (always, for the Claymore II), then the steps
                HidWrite(new byte[] { 0x00, 0x51, 0x20, (byte)src, 0x00, 0xFF }); Thread.Sleep(60);
                HidWrite(new byte[] { 0x00, 0x51, 0x18, 0x01 }); Thread.Sleep(60);
                steps.Add(new byte[] { 0xFF, 0, 0, 0 });                                                // end marker
                for (int at = 0, packet = 0; at < steps.Count; packet++)
                {
                    int count = Math.Min(15, steps.Count - at);
                    var pkt = new List<byte> { 0x00, 0x53, (byte)src, (byte)count, (byte)(packet == 0 ? 0 : 1) };
                    for (int i = 0; i < count; i++) pkt.AddRange(steps[at + i]);
                    HidWrite(pkt.ToArray()); Thread.Sleep(60);
                    at += count;
                }
            }
            HidWrite(new byte[] { 0x00, 0x50, 0x55 }); Thread.Sleep(150);
            Log("Hardware key action saved in the keyboard's profile " + activeProfile + (steps != null ? " (a macro)" : ""));   // v2.0.3 (review H1): which key and what it does stay out of the log
            return "HW ok";
        }
        catch (IOException e) { Log("Hardware key action failed: " + e.Message); return "HW error=" + e.Message.Replace(' ', '_'); }
    }

    // ---- dongle pairing (docs/protocol.md "Dongle pairing"; user OK 2026-11-25: build it, run it only at the desk) ----
    // Needs the keyboard on the cable (our ctrl) AND the dongle plugged in. Both are driven on the vendor interface.
    // While it runs nothing else is sent (KbReady is false, HidWrite refuses other threads).
    static volatile string pairState = "idle";          // idle | running | done | error:<text>
    static volatile bool pairingActive;
    static volatile int pairStopAt;                  // test commands: 2 = PAIR READ, 5 = PAIR CLEAR, 6 = PAIR UNPAIR, 0 = full pairing
    [ThreadStatic] static bool pairWriter;
    static readonly object pairLock = new object();
    static byte[] pairReplyK, pairReplyD;
    static readonly AutoResetEvent pairEvK = new AutoResetEvent(false), pairEvD = new AutoResetEvent(false);

    /// <summary>Reader threads: an FA reply (or FF AA) while pairing runs. True = taken.</summary>
    static bool PairReply(byte[] buf, int n, bool dongle)
    {
        if (!pairingActive || n < 3 || !(buf[1] == 0xFA || (buf[1] == 0xFF && buf[2] == 0xAA))) return false;
        var copy = new byte[n]; Array.Copy(buf, copy, n);
        lock (pairLock) { if (dongle) pairReplyD = copy; else pairReplyK = copy; }
        (dongle ? pairEvD : pairEvK).Set();
        return true;
    }

    static string PairCommand(string req)
    {
        if (req == "PAIR GET") return "PAIR state=" + pairState;
        // v1.9.11 desk test (user, 2026-11-26): PAIR CLEAR = steps 1-5 only (clear the old pairing on both sides, then
        // leave the mode), to check that clearing really unpairs before testing PAIR START. Not in the app's UI.
        // PAIR UNPAIR = steps 1-6: clear both, give the keyboard NEW pairing data and don't write it to the dongle, so
        // the two no longer match (desk test: PAIR CLEAR alone left them linked, even after a power cycle).
        // v1.24.2 (owner, 2026-12-06, third pairing loss): PAIR READ = unlock both, read both sides' pairing data
        // (FA 20 02), leave the mode - changes nothing; shows which side forgot. Result in "PAIR GET" and the log.
        // v1.25 (owner 2026-12-06, "gentle repair link", desk test only until the stuck link happens again): PAIR NUDGE =
        // unlock both, read both; only when they hold the SAME data run the pairing tool's closing RF steps (keyboard
        // 20 04, dongle 20 06 "check RF connection", keyboard 20 05) and leave the mode. Writes no pairing data.
        if (req != "PAIR START" && req != "PAIR CLEAR" && req != "PAIR UNPAIR" && req != "PAIR READ" && req != "PAIR NUDGE") return "PAIR error=unknown";
        if (pairState == "running") return "PAIR busy";
        if (onboardState == "syncing") return "PAIR busy";   // v2.0.4 (Neon review #6): never during Onboard Sync (like HW)
        if (sandbox) return "PAIR error=sandbox";
        // v1.25 (owner: "it must work with the dongle alone, that's when the link is stuck"): on the dongle, PAIR NUDGE
        // talks to the dongle only (unlock, read, "check RF connection", leave); nothing reaches the keyboard
        bool dongleOnly = req == "PAIR NUDGE" && ctrl != null && usbKind == "dongle";
        if (!dongleOnly && (ctrl == null || usbKind != "wired")) return "PAIR error=needs_cable";
        bool dp = false; foreach (var x in HidPaths()) { string l = x.ToLowerInvariant(); if (l.Contains("vid_0b05") && l.Contains("pid_196b")) dp = true; }
        if (!dp) return "PAIR error=needs_dongle";
        pairState = "running"; pairStopAt = req == "PAIR READ" ? 2 : req == "PAIR NUDGE" ? (dongleOnly ? 4 : 3) : req == "PAIR CLEAR" ? 5 : req == "PAIR UNPAIR" ? 6 : 0;
        new Thread(RunPairing) { IsBackground = true, Name = "dongle pairing" }.Start();
        return "PAIR started";
    }

    static void RunPairing()
    {
        SafeFileHandle dongle = null, dongleRead = null;
        Thread dReader = null;
        bool cleared = false;
        pairWriter = true;
        try
        {
            // open the dongle's vendor interface (usage page FF00, usage 1) next to the cable keyboard
            foreach (string path in HidPaths())
            {
                string l = path.ToLowerInvariant();
                if (!l.Contains("vid_0b05") || !l.Contains("pid_196b")) continue;
                HIDP_CAPS caps; var h = OpenHid(path, out caps);
                if (h == null) continue;
                // a second handle for reading: on one synchronous handle a write waits behind the pending read forever
                // (desk test 2026-11-26: PAIR hung at the dongle unlock)
                if (caps.UsagePage == 0xFF00 && caps.Usage == 1 && caps.OutputReportByteLength >= 65) { dongle = h; HIDP_CAPS c2; dongleRead = OpenHid(path, out c2); break; }
                h.Dispose();
            }
            if (dongle == null || dongleRead == null) throw new IOException("the dongle's interface couldn't be opened");
            var dh = dongle; var dr = dongleRead;
            dReader = new Thread(() =>
            {
                var b = new byte[65]; int rn;
                while (pairingActive && ReadFile(dr, b, b.Length, out rn, IntPtr.Zero)) PairReply(b, rn, true);
            }) { IsBackground = true };
            pairingActive = true;
            Thread.Sleep(300);                       // let a frame that is being sent finish
            dReader.Start();
            Log(pairStopAt == 4 ? "Dongle link nudge started (dongle only, writes no pairing data)" : pairStopAt == 3 ? "Dongle link nudge started (cable + dongle, writes no pairing data)" : pairStopAt == 2 ? "Dongle pairing data read started (cable + dongle, changes nothing)" : "Dongle pairing started (cable + dongle)");

            Func<bool, byte[], byte[]> xfer = (toDongle, cmd) =>
            {
                var ev = toDongle ? pairEvD : pairEvK;
                ev.Reset(); lock (pairLock) { if (toDongle) pairReplyD = null; else pairReplyK = null; }
                var buf = new byte[65]; Array.Copy(cmd, buf, Math.Min(cmd.Length, 65));
                if (toDongle) BlockingWriteLimited(dh, buf);   // v2.0.3 (review M14): with the time limit
                else HidWrite(cmd);
                if (!ev.WaitOne(1500)) throw new IOException((toDongle ? "dongle" : "keyboard") + " didn't answer " + BitConverter.ToString(cmd, 1, Math.Min(4, cmd.Length - 1)));
                Thread.Sleep(200);                   // the ASUS tool waits ~150-350 ms between steps
                lock (pairLock) return toDongle ? pairReplyD : pairReplyK;
            };
            Func<byte[], byte[], bool> echo = (cmd, r) => r != null && r.Length > 3 && r[1] == cmd[1] && r[2] == cmd[2] && (cmd.Length < 4 || r[3] == cmd[3]);
            Action<bool, byte[], string> step = (toDongle, cmd, what) =>
            {
                var r = xfer(toDongle, cmd);
                if (!echo(cmd, r)) throw new IOException(what + ": unexpected reply " + (r == null ? "none" : BitConverter.ToString(r, 1, Math.Min(6, r.Length - 1))));
            };

            byte[] unlock = { 0x00, 0xFA, 0x00, 0xD6, 0xA5 };
            if (pairStopAt == 4)
            {
                // v1.25: dongle-only nudge (the keyboard isn't reachable while the link is stuck)
                step(true, unlock, "dongle unlock");
                var dd = xfer(true, new byte[] { 0x00, 0xFA, 0x20, 0x02 });
                var rf = xfer(true, new byte[] { 0x00, 0xFA, 0x20, 0x06 });
                try { xfer(true, new byte[] { 0x00, 0xFA }); } catch (IOException) { }
                Func<byte[], string> h = r => r == null ? "none" : BitConverter.ToString(r, 1, Math.Min(6, r.Length - 1));
                Log("Link nudge (dongle only): read " + h(dd) + ", RF check " + h(rf) + " - press a key to wake the keyboard");
                // the dongle answers its pairing read; "check RF connection" alone is refused (FF AA, seen 2026-12-06), so the
                // read decides whether the dongle answered at all
                pairState = "dnudged:" + (dd != null && dd.Length > 2 && dd[1] == 0xFA ? "ok" : "no_answer");
                return;
            }
            step(false, unlock, "keyboard unlock");                                              // 1
            step(true, unlock, "dongle unlock");                                                 // 2
            var r3 = xfer(false, new byte[] { 0x00, 0xFA, 0x20, 0x02 });                         // 3 (FF AA the first time: harmless)
            if (pairStopAt == 2 || pairStopAt == 3)
            {
                Func<byte[], string> hex = r => r == null ? "none" : r.Length >= 21 && r[1] == 0xFA ? BitConverter.ToString(r, 4, 17).Replace("-", " ") : "reply " + BitConverter.ToString(r, 1, Math.Min(4, r.Length - 1));
                var k = r3 != null && r3[1] == 0xFA ? r3 : xfer(false, new byte[] { 0x00, 0xFA, 0x20, 0x02 });
                var d = xfer(true, new byte[] { 0x00, 0xFA, 0x20, 0x02 });
                bool nudged = false;
                if (pairStopAt == 3 && hex(k) == hex(d) && k != null && k.Length >= 21 && k[1] == 0xFA)
                {
                    step(false, new byte[] { 0x00, 0xFA, 0x20, 0x04 }, "keyboard 20 04");
                    var rf = xfer(true, new byte[] { 0x00, 0xFA, 0x20, 0x06 });
                    Log("Link nudge: dongle RF check reply " + hex(rf));
                    step(false, new byte[] { 0x00, 0xFA, 0x20, 0x05 }, "keyboard 20 05");
                    nudged = true;
                }
                try { xfer(false, new byte[] { 0x00, 0xFA }); } catch (IOException) { }
                try { xfer(true, new byte[] { 0x00, 0xFA }); } catch (IOException) { }
                string hk = hex(k), hd = hex(d);
                Log("Pairing data: keyboard " + hk + " | dongle " + hd + (hk == hd ? " (same)" : " (DIFFERENT)"));
                if (pairStopAt == 3) Log(nudged ? "Link nudge done: unplug the cable, replug the dongle if it doesn't link" : "Link nudge skipped: the pairing data differ (re-pair instead)");
                pairState = (pairStopAt == 3 ? (nudged ? "nudged:" : "nudge_skipped:") : "read:") + (hk == hd ? "same" : "different") + "|k=" + hk.Replace(' ', '.') + "|d=" + hd.Replace(' ', '.');
                return;
            }
            cleared = true;
            step(false, new byte[] { 0x00, 0xFA, 0x20, 0x00, 0x00, 0x01 }, "keyboard clear");    // 4
            step(true, new byte[] { 0x00, 0xFA, 0x20, 0x00, 0x00, 0x01 }, "dongle clear");       // 5
            if (pairStopAt == 6) step(false, new byte[] { 0x00, 0xFA, 0x20, 0x01 }, "keyboard new pairing data");
            if (pairStopAt > 0)
            {
                try { xfer(false, new byte[] { 0x00, 0xFA }); } catch (IOException) { }
                try { xfer(true, new byte[] { 0x00, 0xFA }); } catch (IOException) { }
                pairState = pairStopAt == 6 ? "unpaired" : "cleared";
                Log(pairStopAt == 6 ? "Dongle unpaired (PAIR UNPAIR test): the keyboard has new pairing data the dongle doesn't know"
                                    : "Dongle pairing cleared (PAIR CLEAR test): keyboard and dongle should no longer link");
                return;
            }
            step(false, new byte[] { 0x00, 0xFA, 0x20, 0x01 }, "keyboard new pairing data");     // 6
            var rk = xfer(false, new byte[] { 0x00, 0xFA, 0x20, 0x02 });                         // 7: read 17 bytes
            if (!echo(new byte[] { 0x00, 0xFA, 0x20, 0x02 }, rk) || rk.Length < 21) throw new IOException("keyboard didn't give its pairing data");
            var data = new byte[17]; Array.Copy(rk, 4, data, 0, 17);
            var write = new byte[21]; write[1] = 0xFA; write[2] = 0x20; write[3] = 0x03; Array.Copy(data, 0, write, 4, 17);
            step(true, write, "dongle write pairing data");                                      // 8
            var rd = xfer(true, new byte[] { 0x00, 0xFA, 0x20, 0x02 });                          // 9: verify
            for (int i = 0; i < 17; i++) if (rd == null || rd.Length < 21 || rd[4 + i] != data[i]) throw new IOException("the dongle kept other pairing data");
            step(false, new byte[] { 0x00, 0xFA, 0x20, 0x04 }, "keyboard 20 04");               // 10
            var rc = xfer(true, new byte[] { 0x00, 0xFA, 0x20, 0x06 });                          // 11: "check RF connection"
            bool same = rc != null && rc.Length >= 21; for (int i = 0; same && i < 17; i++) same = rc[4 + i] == data[i];
            if (!same) Log("Pairing: the dongle's check reply differs from the pairing data (logged only)");
            step(false, new byte[] { 0x00, 0xFA, 0x20, 0x05 }, "keyboard 20 05");               // 12
            try { xfer(false, new byte[] { 0x00, 0xFA }); } catch (IOException) { }             // 13: leave the mode
            try { xfer(true, new byte[] { 0x00, 0xFA }); } catch (IOException) { }
            pairState = "done";
            Log("Dongle pairing completed: unplug the cable and the keyboard should link over the dongle");
        }
        catch (Exception e)
        {
            // leave the service mode on both, whatever happened
            try { if (dongle != null) { var b = new byte[65]; b[1] = 0xFA; BlockingWriteLimited(dongle, b); } } catch { }
            try { HidWrite(new byte[] { 0x00, 0xFA }); } catch { }
            pairState = "error:" + (cleared ? "cleared_" : "") + e.Message.Replace(' ', '_');
            Log("Dongle pairing failed" + (cleared ? " after the old pairing was cleared (use the ASUS Pairing Tool if the dongle stays unpaired)" : " (nothing was changed)") + ": " + e.Message);
        }
        finally
        {
            pairingActive = false; pairWriter = false;
            if (dongleRead != null) { CancelIoEx(dongleRead, IntPtr.Zero); dongleRead.Dispose(); }
            if (dongle != null) dongle.Dispose();
            dirty = true; resendFrame = true; Wake();
        }
    }
}
