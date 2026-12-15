// Claymore II Control bridge — v1.10 (review D1): the app talks to the bridge over a named pipe instead of UDP 5570.
// Part of the ClaymoreIIBridge class (see ClaymoreIIBridge.cs).
//
// Pipe \\.\pipe\ClaymoreIIControl-<user SID> (sandbox: ...-sandbox-<CLAYMORE_PORT>), access for this Windows user only
// (no inherited rules), so no key file is needed: another user can neither connect nor answer in our place (the app
// connects with CurrentUserOnly, which checks the pipe's owner). Up to 8 clients (the app, a test script, ...).
// Text lines in UTF-8, "\n" at the end. A client sends one request line and gets one reply line (the same commands
// as the old control port: STATUS, FRAME, ONBOARD ..., unknown = "ERROR unknown"). Between replies the bridge pushes
// lines that start with "EVENT ":
//   EVENT STATUS ...   the STATUS line, whenever it changed (checked at most every 500 ms; at once for a new client)
//   EVENT FRAME ...    the FRAME line, at most ~15 a second, only after "WATCH FRAME 1" (until "WATCH FRAME 0")
//   EVENT FOCUSKEY     a focus-timer key job ran (the app reads FOCUS POLL once)
//   EVENT PROFILE      the profile in use changed (profile pop-up)
// Requests are answered by the worker loop (they used to arrive on its UDP socket): the reader thread queues them and
// wakes the loop. Writes go through a queue per client, so a client that stops reading never blocks the loop.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;

static partial class ClaymoreIIBridge
{
    static string pipeName;

    class PipeClient
    {
        public NamedPipeServerStream Pipe;
        public readonly BlockingCollection<string> Out = new BlockingCollection<string>(new ConcurrentQueue<string>(), 256);
        public volatile bool WatchFrame;
    }
    class PipeRequest { public string Text, Reply; public readonly ManualResetEventSlim Done = new ManualResetEventSlim(false); }   // v1.20 (COD-12): disposed after use

    static readonly List<PipeClient> pipeClients = new List<PipeClient>();
    static readonly ConcurrentQueue<PipeRequest> pipeRequests = new ConcurrentQueue<PipeRequest>();
    static volatile int pipeCount, frameWatchers;
    static volatile bool statusPushNow, framePushPending;
    static DateTime statusPushAt = DateTime.MinValue, framePushAt = DateTime.MinValue;
    static string lastPushedStatus;

    static string PipeName()
    {
        return "ClaymoreIIControl-" + WindowsIdentity.GetCurrent().User.Value + (sandbox ? "-sandbox-" + CONTROL_PORT : "");
    }

    static void StartPipeServer()
    {
        pipeName = PipeName();
        try { if (File.Exists(keyPath)) File.Delete(keyPath); } catch { }      // the v1.9 control.key is no longer used
        var t = new Thread(PipeAcceptLoop) { IsBackground = true, Name = "control pipe" };
        t.Start();
    }

    static void PipeAcceptLoop()
    {
        var sec = new PipeSecurity();
        sec.SetAccessRuleProtection(true, false);                // no inherited rules: this user only
        sec.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User, PipeAccessRights.FullControl, AccessControlType.Allow));
        // v1.20 (review SEC-6): never from another PC, even signed in as the same account (deny wins over allow)
        sec.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid, null), PipeAccessRights.FullControl, AccessControlType.Deny));
        int fails = 0; bool told = false;
        while (true)
        {
            NamedPipeServerStream p = null;
            try
            {
                p = new NamedPipeServerStream(pipeName, PipeDirection.InOut, 8, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 4096, 65536, sec);
                if (!told) { told = true; Log("App control: named pipe for this Windows user"); }
                fails = 0;
                p.WaitForConnection();
                var c = new PipeClient { Pipe = p };
                lock (pipeClients) { pipeClients.Add(c); pipeCount = pipeClients.Count; }
                statusPushNow = true; Wake();                    // the new client gets the status at once
                var r = new Thread(() => PipeReader(c)) { IsBackground = true, Name = "pipe reader" };
                var w = new Thread(() => PipeWriter(c)) { IsBackground = true, Name = "pipe writer" };
                r.Start(); w.Start();
            }
            catch (Exception e)
            {
                if (p != null) try { p.Dispose(); } catch { }
                // all 8 in use, or the name is taken (another user's program would show up here as "access denied")
                if (fails++ == 0) Log("App control pipe: " + e.GetType().Name + " " + e.Message);
                Thread.Sleep(Math.Min(10000, 500 * fails));
            }
        }
    }

    // v1.19 (security review): a line longer than max is skipped up to its end instead of being held in memory whole.
    // Returns null at the end of the stream; "\n" ends a line and "\r" is dropped (no Peek: it would wait on the pipe).
    static string ReadLineCapped(StreamReader sr, int max, out bool tooLong)
    {
        tooLong = false;
        var sb = new StringBuilder();
        int ch, skipped = 0;
        bool any = false;
        while ((ch = sr.Read()) != -1)
        {
            any = true;
            if (ch == '\n') break;
            if (ch == '\r') continue;
            if (tooLong) { if (++skipped > 1024 * 1024) return null; continue; }   // v2.0.4 (Neon review #16): 1 MB without a line end = gone
            if (sb.Length >= max) { tooLong = true; sb.Clear(); continue; }
            sb.Append((char)ch);
        }
        if (!any) return null;
        return tooLong ? "" : sb.ToString();
    }

    static void PipeReader(PipeClient c)
    {
        try
        {
            var sr = new StreamReader(c.Pipe, new UTF8Encoding(false), false, 4096, true);
            string line;
            bool tooLong;
            while ((line = ReadLineCapped(sr, 8192, out tooLong)) != null)
            {
                if (tooLong) { PipeSend(c, "ERROR too_long"); continue; }
                line = line.Trim();
                if (line.Length == 0) continue;
                if (line == "WATCH FRAME 1" || line == "WATCH FRAME 0")
                {
                    bool on = line[12] == '1';
                    if (on != c.WatchFrame) { c.WatchFrame = on; CountWatchers(); }
                    if (on) { framePushPending = true; framePushAt = DateTime.MinValue; Wake(); }
                    PipeSend(c, "WATCH ok");
                    continue;
                }
                var r = new PipeRequest { Text = line };
                pipeRequests.Enqueue(r);
                Wake();
                if (!r.Done.Wait(15000)) r.Reply = "ERROR timeout";
                else r.Done.Dispose();                       // a late Set() after a timeout must still find it
                PipeSend(c, r.Reply ?? "ERROR unknown");
            }
        }
        catch (Exception) { }
        finally { PipeGone(c); }
    }

    static void PipeWriter(PipeClient c)
    {
        try
        {
            var enc = new UTF8Encoding(false);
            foreach (string s in c.Out.GetConsumingEnumerable())
            {
                byte[] b = enc.GetBytes(s + "\n");
                c.Pipe.Write(b, 0, b.Length);
            }
        }
        catch (Exception) { }
        finally { PipeGone(c); }
    }

    static void PipeSend(PipeClient c, string line)
    {
        try { c.Out.TryAdd(line); } catch (InvalidOperationException) { }     // completed / disposed: the client is gone
    }

    static void PipeGone(PipeClient c)
    {
        lock (pipeClients) { if (!pipeClients.Remove(c)) return; pipeCount = pipeClients.Count; }
        CountWatchers();
        try { c.Out.CompleteAdding(); } catch { }
        try { c.Pipe.Dispose(); } catch { }
    }

    static void CountWatchers()
    {
        int n = 0;
        lock (pipeClients) foreach (var c in pipeClients) if (c.WatchFrame) n++;
        frameWatchers = n;
    }

    /// <summary>Sends a line to every client (frame lines only to those that watch frames and aren't behind).</summary>
    static void PushAll(string line, bool frame)
    {
        if (pipeCount == 0) return;
        PipeClient[] cs;
        lock (pipeClients) cs = pipeClients.ToArray();
        foreach (var c in cs)
        {
            if (frame && (!c.WatchFrame || c.Out.Count > 4)) continue;     // a slow reader skips frames, never queues them
            PipeSend(c, line);
        }
    }

    // ---- called from the worker loop ----------------------------------------------------------------------
    /// <summary>Answers the queued pipe requests (worker loop only), then pushes a changed status / a due frame.</summary>
    static void PipeService(DateTime now, ref DateTime retryAt)
    {
        PipeRequest pr;
        while (pipeRequests.TryDequeue(out pr))
        {
            try { pr.Reply = HandleControl(pr.Text, ref retryAt); }
            catch (Exception e) { pr.Reply = "ERROR " + e.GetType().Name; }
            pr.Done.Set();
        }
        if (pipeCount == 0) return;
        if (statusPushNow || (now - statusPushAt).TotalMilliseconds >= 500)
        {
            bool force = statusPushNow;
            statusPushNow = false; statusPushAt = now;
            string st = StatusLine();
            // "lit=" moves with every animated frame: compared only as dark / not dark (the app needs it for "Why dark?")
            string cmp = LitAsDark(st);                  // v1.20 (COD-12): no regular expression every 500 ms
            if (force || cmp != lastPushedStatus) { lastPushedStatus = cmp; PushAll("EVENT " + st, false); }
        }
        if (framePushPending) PushFrame(now);
    }

    /// <summary>The status line with " lit=n" cut down to " lit=0" or " lit=1".</summary>
    static string LitAsDark(string st)
    {
        int i = st.IndexOf(" lit=", StringComparison.Ordinal);
        if (i < 0) return st;
        int a = i + 5, b = a;
        while (b < st.Length && st[b] >= '0' && st[b] <= '9') b++;
        if (b == a) return st;
        return st.Substring(0, a) + (b - a == 1 && st[a] == '0' ? "0" : "1") + st.Substring(b);
    }

    /// <summary>After a frame was drawn: pushes it to the watching clients, at most every 66 ms (the rest later).</summary>
    static void PushFrame(DateTime now)
    {
        if (frameWatchers == 0) { framePushPending = false; return; }
        if ((now - framePushAt).TotalMilliseconds < 66) { framePushPending = true; return; }
        framePushPending = false; framePushAt = now;
        PushAll("EVENT " + FrameLine(), true);
    }

    static string FrameLine()
    {
        var f = lastFrame;
        var sb = new StringBuilder("FRAME side=" + side + " ");
        if (f != null) foreach (byte x in f) sb.Append(x.ToString("X2"));
        return sb.ToString();
    }
}
