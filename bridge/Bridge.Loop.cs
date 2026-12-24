// Claymore II Control bridge — The main loop (app requests from the control pipe, E1.31 in, settings reload, frames out) and the hidden window for sleep / lock.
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
    // ---- bridge main loop -------------------------------------------------------------------
    static int universe = 1;

    // Wakes the worker loop out of its wait (it sleeps in Socket.Select). Other threads call this after changing
    // something the loop must act on at once: one empty datagram to the loop's own wake socket, at most one in flight.
    static Socket wakeSocket;
    static IPEndPoint wakeTarget;                        // set in BridgeLoop (the port is known only then)
    static readonly byte[] WAKE = { 0 };
    static int wakeSent;
    static void Wake()
    {
        if (Interlocked.Exchange(ref wakeSent, 1) == 1) return;
        try
        {
            var w = wakeSocket;
            if (w != null && wakeTarget != null) w.SendTo(WAKE, wakeTarget);
        }
        catch (SocketException) { }          // the loop wakes within a second anyway
        catch (ObjectDisposedException) { }  // shutting down
    }

    // set whenever the keyboard may show something other than our last frame (reconnect, onboard lighting shown,
    // settings or profile changed): the next frame is then sent even if it equals the last one
    static volatile bool resendFrame = true;
    // v1.9.11 (user, 2026-11-26: "I don't want to find the app closed - if the bridge runs, the app runs too"): every
    // 30 s the bridge checks that the app (tray icon) runs in this session and starts it if not. It uses the app's own
    // sign-in entry (HKCU Run "Claymore II Control (tray)"), so "start the tray icon with Windows" off = left alone.
    // A deliberate Exit from the tray / an update tells the bridge (APP EXIT); it then waits until the app is seen again.
    static DateTime appCheckAt = DateTime.UtcNow.AddSeconds(20);   // at sign-in the Run entry starts it first
    static volatile bool appExitedByUser, quitRequested, quitByClose;
    static string appStartFailed;
    static void KeepAppRunning(DateTime now)
    {
        if (sandbox || now < appCheckAt) return;
        appCheckAt = now.AddSeconds(30);
        try
        {
            // v1.9.16 (review O4): the app holds this mutex while it runs (session-local), no process list
            bool running = false;
            Mutex m;
            if (Mutex.TryOpenExisting(@"Local\ClaymoreIIControlApp", out m)) { running = true; m.Dispose(); }
            if (running) { appExitedByUser = false; return; }
            if (appExitedByUser) return;
            string cmd;
            using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))
                cmd = k == null ? null : k.GetValue("Claymore II Control (tray)") as string;
            if (string.IsNullOrEmpty(cmd)) return;                  // the tray icon isn't wanted at sign-in: leave it
            cmd = cmd.Trim();
            string exe, args = "";
            if (cmd.StartsWith("\"")) { int q = cmd.IndexOf('"', 1); exe = q > 0 ? cmd.Substring(1, q - 1) : cmd.Trim('"'); args = q > 0 ? cmd.Substring(q + 1).Trim() : ""; }
            else { int sp = cmd.IndexOf(' '); exe = sp > 0 ? cmd.Substring(0, sp) : cmd; args = sp > 0 ? cmd.Substring(sp + 1).Trim() : ""; }
            if (!File.Exists(exe)) return;
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe, args) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(exe) }).Dispose();
            Log("The app wasn't running: started its tray icon");
            appStartFailed = null;
        }
        catch (Exception e) { string m = "Couldn't start the app: " + e.Message; if (m != appStartFailed) { appStartFailed = m; Log(m); } }
    }

    // v1.24: the app said "helper not responding" for up to ~40 s after the bridge's own start while the dongle link was
    // down (not reproduced with the link up). A pass that holds the loop (and so every app request) for over 2 s is
    // logged with the part it was in, at most once every 30 s, so the next desk check shows where the time goes.
    static string loopPhase = "";
    static DateTime slowLogged = DateTime.MinValue;
    static void SlowPass(System.Diagnostics.Stopwatch sw)
    {
        long ms = sw.ElapsedMilliseconds;
        if (ms < 2000 || (DateTime.UtcNow - slowLogged).TotalSeconds < 30) return;
        slowLogged = DateTime.UtcNow;
        Log("Slow loop pass: " + ms + " ms (in: " + loopPhase + ", link " + LinkWord() + ")");
    }

    static bool kbWasReady;                                   // v1.9.11: KbReady() in the last loop pass
    static DateTime linkProbeAt = DateTime.MinValue;          // v1.9.11: last fallback probe while the dongle link is down

    static bool SameBytes(byte[] a, byte[] b)
    {
        if (a.Length != b.Length) return false;
        for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
        return true;
    }

    /// <summary>v1.10: one app request (a line from the control pipe), answered on the worker loop. null = no reply.</summary>
    static string HandleControl(string req, ref DateTime retryAt)
    {
        // an order from the app (not a question) counts as "someone is using it" for the idle pause
        if (req != "STATUS" && req != "FRAME" && req != "LAYERS" && req != "KEYS" && req != "WHEEL MEASURE GET" && req != "LEARN GET" && req != "FOCUS POLL" && !req.StartsWith("NOTIFY")) lastBridgeActivity = DateTime.UtcNow;
        string reply = null;
        // v1.9.15 (review S6): desk-test commands only with [debug] desk_tests = true (or in the sandbox)
        bool deskCmd = req == "POWERRAW" || req.StartsWith("QUERYRAW ") || req.StartsWith("RAWSEND ") || req.StartsWith("KBSLEEP ") || req.StartsWith("FRONT ") || req == "PAIR CLEAR" || req == "PAIR UNPAIR";   // v1.25: PAIR NUDGE is in the Keyboard check window (owner)
        if (deskCmd && !cfg.DeskTests && !sandbox) { reply = req.Split(' ')[0] + " error=off"; req = ""; }
        // v1.9.15 (review S5): a failing command must never end the bridge (lighting and macros would stop)
        try {
        if (req.Length == 0) { }
        else if (req == "STATUS") reply = StatusLine();
        else if (req.StartsWith("LEARN")) reply = LearnCommand(req);
        else if (req.StartsWith("KEYSTATE")) reply = KeyStateCommand(req);   // v2.0.5: stuck-key research, counts only
        else if (req.StartsWith("RAWSEND ")) reply = RawSend(req.Substring(8));       // v1.25: the four unknown write commands, desk test only
        else if (req.StartsWith("QUERYRAW ")) reply = QueryRaw(req.Substring(9));   // v1.25: read-only 12 xx probe (Fn + F12 research)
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
            previewLook = pl == "-" || pl.Length == 0 || SafeName(pl, "preview").Length == 0 ? null : pl;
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
        else if (req == "KEYS") { QuerySide(); reply = KeysReply(); }
        else if (req.StartsWith("WHEEL MEASURE")) reply = WheelMeasureCommand(req);   // v1.24.2 Keyboard check: wheel speed      // also asks the keyboard for its profile again
        else if (req == "PAUSE 1" || req == "PAUSE 0")
        {
            // the app records a key press for a macro: let keys through untouched for up to 30 s
            macrosPausedUntil = req == "PAUSE 1" ? DateTime.UtcNow.AddSeconds(30) : DateTime.MinValue;
            if (req == "PAUSE 1") { StopSequences(); ReleaseRemaps("macros paused"); }   // v1.20 (COD-1); v2.0.4 (Neon review #4): a looping recorded macro stops too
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
        else if (req.StartsWith("NOTIFY")) reply = NotifyCommand(req);          // v1.9.13 notification light (logo)
        else if (req.StartsWith("ONBOARD")) reply = OnboardCommand(req);
        else if (req.StartsWith("HW ")) reply = HwCommand(req);                  // v1.9.11 hardware remap / macro
        else if (req.StartsWith("PAIR")) reply = PairCommand(req);               // v1.9.11 re-pair the dongle
        else if (req == "APP QUIT") { appExitedByUser = true; quitRequested = true; reply = "APP ok"; }   // v1.9.11 (user): tray Exit stops the bridge too
else if (req == "APP EXIT") { appExitedByUser = true; reply = "APP ok"; Log("App closed by the user (not restarted until it runs again)"); }
        else if (req.StartsWith("IND")) reply = IndCommand(req);
        else if (req == "LAYERS") reply = LayersCommand();                      // v1.9.18 D4 / F1
        else if (req == "FRAME") reply = FrameLine();
        } catch (Exception cex) { reply = "ERROR " + cex.GetType().Name; Log("Control command failed (" + req.Split(' ')[0] + "): " + cex.GetType().Name + " " + cex.Message); }
        return reply;
    }

    static string StatusLine()
    {
        return "STATUS connected=" + (ctrl != null ? 1 : 0) + " side=" + side + " sideraw=" + sideRaw + " battery=" + battery +
                                " state=" + batteryState + " mv=" + batteryMv + " nobat=" + (noBattery ? 1 : 0) + " blackout=" + (blackout ? 1 : 0) + " version=" + VERSION +
                                " sync=" + ((DateTime.UtcNow - lastGridTime).TotalSeconds < 3 ? 1 : 0) + " base=" + cfg.Base +
                                " fw=" + (firmware.Length > 0 ? firmware : "-") + " dongle_fw=" + (dongleFw.Length > 0 ? dongleFw : "-") +
                                " numpad_fw=" + (numpadFw.Length > 0 ? numpadFw : "-") + " profiles=" + profileCount + " profile=" + activeProfile +
                                " fx=" + onboardFx + " idle=" + kbIdle + " saving=" + kbSaving + " lowlevel=" + kbLowLevel +
                                " indicator=" + indicatorMode + " onboard=" + onboardState + " show=" + (onboardShow ? 1 : 0) +
                                " paused=" + ((sessionLocked || displayOff) && cfg.PauseLocked ? 1 : 0) +
                                " app=" + (cfg.RuleExe.Length > 0 ? cfg.RuleExe.Replace(' ', '_') : "-") + " slot=" + cfg.Slot + " control=" + (onboardMode ? "onboard" : "app") + " usb=" + usbKind + " link=" + LinkWord() + " pair=" + pairState.Replace(' ', '_') + " dongle=" + (donglePresent ? 1 : 0) + " released=" + (releasedUntil != DateTime.MinValue ? 1 : 0) + " audio=" + (SoundMeterInUse ? 1 : 0) +
                                " idlepause=" + (kbIdlePaused ? 1 : 0) + " evening=" + (int)Math.Round(EveningFactor(cfg) * 100) + " dongledim=" + (int)Math.Round(DongleFactor(cfg) * 100) + " lit=" + LitPercent() + " mic=" + micState + " lang=" + (langNow.Length > 0 ? langNow : "-") +
                                " indleds=" + (cfg.IndicatorLeds == null ? "auto" : string.Join(",", Array.ConvertAll(cfg.IndicatorLeds, x => x.ToString()))) + LinkStatus();
    }

    static bool e131Failed;
    /// <summary>v1.20 (COD-2): the E1.31 socket on 127.0.0.1:5568, or null when the port is taken (logged once).</summary>
    static Socket OpenE131(bool first)
    {
        var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        try
        {
            // v1.9.14 (Kaan's PR #3): exclusive, so no other program (or Windows user) can bind the same port beside us
            s.ExclusiveAddressUse = true;
            s.Bind(new IPEndPoint(IPAddress.Loopback, sandbox ? 0 : E131_PORT));     // sandbox: no OpenRGB input
            if (e131Failed) Log("OpenRGB input: port " + E131_PORT + " is free again, listening");
            e131Failed = false;
            return s;
        }
        catch (SocketException e)
        {
            s.Close();
            if (!e131Failed) Log("OpenRGB input: port " + E131_PORT + " is in use by another program or Windows user (" + e.SocketErrorCode + "); running without it, trying again every 30 s");
            e131Failed = true;
            return null;
        }
    }

    static void BridgeLoop()
    {
        // v1.20 (review COD-2): a taken port 5568 (a second signed-in Windows user, another sACN receiver) no longer
        // ends the bridge: it runs without OpenRGB input and tries again every 30 s
        // v1.25 (SEC-7 rest, owner 2026-12-06): the port is open only while OpenRGB sync is on (base = follow), so
        // nothing listens on 5568 when sync is off. Desk test: OpenRGB's effect must still start cleanly after sync on.
        Socket e131 = cfg.Base == "follow" ? OpenE131(true) : null;
        DateTime e131Retry = DateTime.UtcNow.AddSeconds(30);
        bool e131Wanted = e131 != null;
        var control = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        control.ExclusiveAddressUse = true;
        control.Bind(new IPEndPoint(IPAddress.Loopback, 0));           // v1.10: only wakes the loop (app control = named pipe)
        wakeTarget = (IPEndPoint)control.LocalEndPoint;
        var ws = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        ws.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        // v1.20 (review SEC-8): connected to our own wake socket, so Windows drops datagrams from anyone else
        control.Connect(ws.LocalEndPoint);
        wakeSocket = ws;
        Log("Listening: E1.31 127.0.0.1:" + (sandbox ? "- (sandbox)" : e131 == null ? E131_PORT + " only while OpenRGB sync is on" : E131_PORT.ToString()) + " universe " + universe + ", app control: named pipe");
        var buf = new byte[1500];
        var list = new List<Socket>(2);
        byte[] sentFrame = null; object sentSide = null, sentTest = null, sentIds = null;   // what the keyboard shows now
        DateTime lastQuery = DateTime.MinValue, lastSend = DateTime.MinValue, lastIni = DateTime.MinValue, lastBattery = DateTime.MinValue, lastHistory = DateTime.UtcNow;
        bool animating = false;
        DateTime lastPass = DateTime.UtcNow;
        // While the keyboard is gone the loop doesn't sleep: it waits for the next open try in Socket.Select, so app
        // commands are still answered and OpenRGB packets don't pile up.
        DateTime retryAt = DateTime.MinValue;
        try   // v1.20 (COD-6): the sockets are closed when a pass throws, so the worker can start the loop again
        {
        var passSw = System.Diagnostics.Stopwatch.StartNew();
        while (true)
        {
            SlowPass(passSw); passSw.Restart(); loopPhase = "settings";
            DateTime now = DateTime.UtcNow;
            // v2.0.6 (review): the PC's clock was set back: everything the loop times would wait that long (no frames over the
            // dongle, no questions, no reconnect). Start all of it anew.
            if ((lastPass - now).TotalSeconds > 1)
            {
                Log("The PC's clock went back " + (lastPass - now).TotalSeconds.ToString("0") + " s");
                lastSend = lastQuery = lastBattery = lastIni = retryAt = linkProbeAt = lastDeviceList = lastWiredLook = lastLightSample = lastHookLog = lastPowerFix = DateTime.MinValue;
                lastHistory = openedAt = e131Retry = appCheckAt = now;
                if (linkDownAt > now) linkDownAt = now;
                if (watchdogUntil > now.AddSeconds(90)) watchdogUntil = now.AddSeconds(90);
                Interlocked.Exchange(ref queryQuietUntil, 0);
                if (Interlocked.Read(ref linkUpTicks) > now.Ticks) Interlocked.Exchange(ref linkUpTicks, 0);
                dirty = true;
            }
            lastPass = now;
            // v2.0.6 (review): the PC goes to sleep / shuts down and the keyboard has the black frame: nothing more is sent, as
            // in our idle pause. Before, a black frame a second, questions and settings went on into a USB device being
            // suspended ("write timed out" 3 s after "Keyboard black (sleep)") and kept restarting the keyboard's own
            // sleep countdown.
            bool dark = blackout && blackShown;
            if (quitRequested)
            {
                // the keyboard gets its own (onboard) lighting back, then the bridge ends (macros, remaps, effects stop)
                try { if (ctrl != null && FramesReady() && activeProfile >= 1) HandBack(); } catch (Exception ex) { Log("Hand-back on quit failed: " + ex.Message); }
                Log(quitByClose ? "Stopped: asked to close (Setup or uninstall)" : "Stopped: the user quit the app from the tray (the bridge starts again with the app or at the next sign-in)");
                PowerEvent(quitByClose ? "close" : "exit");      // v1.23 battery chart: the app was off from here
                EndSequences();                                  // v2.0.6: a playing macro lets go of its keys
                ReleaseRemaps("quit");                           // v1.20 (COD-1)
                try { CloseKeyboard(); } catch { }
                Environment.Exit(0);
            }
            // also re-read at once when the keyboard reports another active profile (switched with its own key)
            // Settings: when the watcher saw a change, when the program in front or the keyboard's profile changed, once
            // a second while an app rule is active (LoadSettings then checks its program is still in front), and
            // otherwise every 10 s as a safety net (every second without a watcher).
            double sinceIni = (now - lastIni).TotalSeconds;
            if (settingsTouched || sinceIni > (watching && activeExe.Length == 0 && !settingsFailed ? 10 : 1) || pendingExe != activeExe || activeProfile != loadedKbSlot)
            { settingsTouched = false; settingsFailed = false; LoadSettings(); if (!dark) ApplyPower(); lastIni = now; }
            else if (ctrl != null && !dark && FocusAwake() != focusAwakeApplied) ApplyPower();      // v1.9.8: focus mode on / off -> keyboard sleep code
            if (reopenKeyboard)
            {
                // after a wake Windows often re-plugs the keyboard a few seconds later: drop the old handle, wait,
                // and for the next 90 s make sure the keyboard really answers after every reconnect
                reopenKeyboard = false; CloseKeyboard(); watchdogUntil = DateTime.UtcNow.AddSeconds(90); retryAt = now.AddSeconds(3);
            }
            if (releasedUntil != DateTime.MinValue && now >= releasedUntil) { releasedUntil = DateTime.MinValue; Log("Keyboard taken back (release timed out after 30 min)"); }
            loopPhase = "open";
            if (ctrl == null && now >= retryAt && releasedUntil == DateTime.MinValue)
            {
                // v1.21 (review COD-10): an open that finishes after the 3 s limit lets go of what it found (Publish)
                bool opened = false;
                lock (openLock) { openGuarded = true; openWaiting = true; openResult = false; }
                try { TimedIo(() => OpenKeyboard(), 3000, "open"); } catch (IOException) { }
                lock (openLock) { opened = openResult && ctrl != null; openWaiting = false; }
                now = DateTime.UtcNow;
                if (!opened)
                {
                    retryAt = now.AddSeconds(2);
                    // v1.25 (DT-16): nothing could be opened, so the dongle can't be in either; it stayed "present" (STATUS
                    // dongle=1) because the check that clears it runs only while a keyboard is open
                    if (donglePresent && !sandbox) { bool any = false; foreach (string x in HidPaths()) if (x.IndexOf("pid_196b", StringComparison.OrdinalIgnoreCase) >= 0) { any = true; break; } if (!any) { donglePresent = false; Log("Dongle removed"); } }
                }
                else
                {
                    dirty = true; resendFrame = true; appliedPower = ""; lastQuery = DateTime.MinValue; openedAt = now; answerLogged = false; LinkReset(); DiagReset(now);
                    idleBlackSent = false;                       // v2.0.6: a reconnect during the idle pause gets its black frame again
                    if (blackout) { blackShown = false; dark = false; }
                    lastBattery = DateTime.MinValue;               // v2.0.3 (review M3): a new connection (dongle -> cable) asks for the battery and charging state at once
                    if (onboardMode) handBackPending = true;     // after a reconnect / wake: make sure the keyboard shows its own lighting
                }
            }
            if (ctrl != null && !dark && DateTime.UtcNow < watchdogUntil && !pairingActive)   // pairing: our writes are held back, no "not answering"
            {
                // v1.9.11: on the dongle the dongle itself answers the status probe even while the keyboard sleeps, so
                // "not answering" here means the dongle's USB side is stuck, never that the keyboard is asleep
                double since = (DateTime.UtcNow - openedAt).TotalSeconds;
                if (lastReply >= openedAt && !answerLogged) { answerLogged = true; Log("Keyboard answered after reconnect (" + since.ToString("0.0") + " s)"); }
                else if (lastReply < openedAt && since > 3)
                {
                    Log("Keyboard connected but not answering; reconnecting");
                    CloseKeyboard(); retryAt = now.AddSeconds(3);
                }
                else if (lastReply < openedAt && (now - lastQuery).TotalSeconds > 1) { LinkProbe(); lastQuery = now; }
            }
            // v1.9.11 dongle link (Armoury's way, see Bridge.Keyboard.cs): once the link has settled, draw and ask again.
            // Nothing extra is sent: no settings, no hand-back - only our frame when the app draws the lighting.
            loopPhase = "link";
            bool readyNow = KbReady();
            if (readyNow != kbWasReady)
            {
                kbWasReady = readyNow;
                if (readyNow && ctrl != null && usbKind == "dongle")
                {
                    dirty = true; resendFrame = true; lastQuery = DateTime.MinValue; lastBattery = DateTime.MinValue; DiagReset(now);
                    Log("Dongle link settled: talking to the keyboard again");
                }
            }
            // missed link-up event (fallback): while the link is down and someone uses the PC, ask the dongle at most
            // once a minute whether the keyboard is linked (the dongle answers this itself; the keyboard isn't touched)
            if (ctrl != null && !dark && usbKind == "dongle" && linkState == 0 && IdleSeconds() < 2 && (now - linkProbeAt).TotalSeconds > 60)
            { linkProbeAt = now; LinkProbe(); }
            // v2.0.3 (review M4): the first answer after opening the dongle got lost: the link stays "unknown" and nothing
            // would ask again, so ask every 5 s until the dongle says linked or not
            else if (ctrl != null && !dark && usbKind == "dongle" && linkState == -1 && (now - openedAt).TotalSeconds > 3 && (now - linkProbeAt).TotalSeconds > 5)
            { linkProbeAt = now; LinkProbe(); }
            loopPhase = "query";
            // status query (numpad side, active profile): every 3 s, so switching the profile on the keyboard is picked up
            // quickly (UNVERIFIED whether the keyboard also sends an event for that; the learn window shows it)
            // v1.9.7: our own sleep timer (SleepLimit): lights off after the chosen time without input, then no writes
            double limit = SleepLimit();
            // v2.0.6 (review): also not with a preset on "Stored lighting" (nothing is drawn then; the keyboard's own timer
            // gets the chosen time, see ApplyPower)
            bool idleNow = ctrl != null && limit > 0 && !onboardMode &&
                           Math.Min(IdleSeconds(), (DateTime.UtcNow - lastBridgeActivity).TotalSeconds) >= limit;
            // v1.21 (review COD-9, owner: yes): PCs with Modern Standby never send "suspend", only "display off". With
            // "When the PC sleeps" on, a screen that is off with no input for a minute turns the lights off the same way
            // (on a desktop too, whenever the monitor turns off); input / screen on brings them back. Unverified on a
            // Modern Standby laptop (DT-6).
            bool screenDark = ctrl != null && cfg.BlackOnSleep && !onboardMode && displayOff && IdleSeconds() >= 60;
            if (screenDark && !idleNow) { idleNow = true; if (!kbIdlePaused) screenDarkLogged = true; }
            if (idleNow != kbIdlePaused && !blackout)              // v2.0.6: a PC sleep leaves the pause as it is
            {
                kbIdlePaused = idleNow; idleBlackSent = false;
                if (idleNow && screenDarkLogged) { screenDarkLogged = false; dirty = true; Log("Screen off for a minute (\"When the PC sleeps\" is on): lights off"); }
                else if (idleNow) { dirty = true; Log("No input for " + (limit / 60).ToString("0.#") + " min: lights off" + (usbKind == "wired" ? "" : ", the keyboard sleeps 1 min later")); }
                else { dirty = true; resendFrame = true; lastQuery = DateTime.MinValue; LinkAfterSleep(); DiagReset(now); if (!blackout) Log("Input again: lighting back"); }
            }
            // v1.25 (owner 2026-12-06: "the app takes the lighting over late after plugging the cable in"): plugging the
            // cable in drops the dongle link first and the keyboard shows up on the cable a moment later, but the cable
            // check below runs only every 10 s while typing on the dongle (log: link down 14:34:18, cable seen 14:34:28).
            // For 20 s after a link drop the device list is checked once a second.
            if (ctrl != null && !sandbox && usbKind == "dongle" && linkState == 0 && (now - linkDownAt).TotalSeconds < 20 && (now - lastWiredLook).TotalSeconds >= 1)
            {
                lastWiredLook = now;
                if (WiredPresent(HidPaths())) { Log("USB cable plugged in: switching from the dongle to the cable (seen right after the link drop)"); CloseKeyboard(); retryAt = now.AddSeconds(1); continue; }
            }
            // v1.9.11: on the dongle a question waits until no frame went out for 100 ms (one in flight made the keyboard drop the answer)
            if (ctrl != null && !dark && (now - lastQuery).TotalSeconds > QueryGap(now) && !(usbKind == "dongle" && !sandbox && readyNow && (now - lastSend).TotalMilliseconds < 100 && (now - lastQuery).TotalSeconds < QueryGap(now) + 5))   // never held back more than 5 s (an animation sends every 67 ms)
            {
                // v1.9.11: the status query only goes out when the keyboard can take it (dongle linked and settled) and
                // isn't in our idle pause; the cable / dongle check below only looks at Windows' device list
                if (readyNow && !kbIdlePaused) QuerySide();
                lastQuery = now;
                // v1.9.2: on the dongle and the USB cable got plugged in -> move over to the cable; on the cable, note
                // whether the dongle is plugged in too (STATUS dongle=1: the app shows "dongle on standby")
                // v1.9.16 (review O3, [performance] device_watch): only after Windows reported a device change, or 60 s
                var hp = new List<string>();
                bool listNow = !cfg.DeviceWatch || devicesChanged || (now - lastDeviceList).TotalSeconds > 60;
                if (listNow) { devicesChanged = false; lastDeviceList = now; hp.AddRange(HidPaths()); }
                bool dp = !listNow ? donglePresent : usbKind == "dongle" || hp.Exists(x => x.ToLowerInvariant().Contains("vid_0b05") && x.ToLowerInvariant().Contains("pid_196b"));
                if (dp != donglePresent && usbKind == "wired") Log(dp ? "Dongle plugged in (on standby while the cable is used)" : "Dongle removed");   // v1.9.10 diagnostics
                donglePresent = dp;
                if (listNow && usbKind == "dongle" && WiredPresent(hp))
                { Log("USB cable plugged in: switching from the dongle to the cable"); CloseKeyboard(); retryAt = now.AddSeconds(1); continue; }
            }
            // v1.9.8: on the cable the keyboard never sleeps, so the battery is still read during our idle pause (the
            // charging history goes on overnight); on the dongle a sleeping keyboard is left alone
            if (readyNow && !dark && (!kbIdlePaused || usbKind == "wired") && (now - lastBattery).TotalSeconds > (battery >= 0 && battery <= cfg.GaugeLow && cfg.Gauge == "low" ? 5 : 30)) { QueryBattery(); lastBattery = now; }   // v2.0.3 (review M3): every 5 s while Esc pulses, so plugging in stops it quickly
            if (readyNow && usbKind == "dongle" && !kbIdlePaused && !dark && !sandbox) DiagBattery(now);       // v1.9.10 link diagnostics
            // v1.9.6: the keyboard read back "shows the battery" while we had set "follows the lighting" (the write came
            // with a profile switch and was dropped while the keyboard loaded the profile). Send it again when the
            // read-back differs (at most every 10 s).
            if (readyNow && !dark && appliedPower != "" && indicatorMode >= 0 && (now - lastPowerFix).TotalSeconds > 10 && (DateTime.UtcNow - powerAppliedAt).TotalSeconds > 3)
            {
                string im = cfg.Indicator;
                int want = im == "battery" ? (noBattery ? 0 : 1) : (im == "lighting" || im == "levels" || im == "off" || im == "lighting_levels") ? 0 : -1;
                if (want >= 0 && indicatorMode != want)
                { lastPowerFix = now; appliedPower = ""; Log("Keyboard's indicator setting read back as " + indicatorMode + ", not " + want + ": sent again"); }
            }
            if (ctrl != null && cfg.BatteryHistory && (now - lastHistory).TotalSeconds >= 60) { WriteHistory(); lastHistory = now; }
            if ((now - lastHookLog).TotalSeconds >= 60) { lastHookLog = now; HookTimingLog(); }
            if (heatAny && cfg.Effect != "heatmap") ClearHeat();
            if ((now - lastLightSample).TotalSeconds >= 1) { lastLightSample = now; SampleLight(sentFrame, ctrl != null && !onboardMode && !onboardShow); }
            KeepAppRunning(now);                               // v1.9.11: bridge runs -> the app's tray icon runs
            if (ctrl != null && !kbIdlePaused) PollLoad(now);  // v1.22: system load bar, once a second while it's on
            if (ctrl != null && !kbIdlePaused) PollMic(now);   // v1.9.18 F4: mute flag once a second while a mic key is set
            if (ctrl != null && !kbIdlePaused) PollLang(now);  // v1.12 F3: input language in front, ~1 s (250 ms after a key-up)

            bool wantE131 = cfg.Base == "follow";
            if (!wantE131 && e131 != null) { e131.Close(); e131 = null; Log("OpenRGB input: sync is off, port " + E131_PORT + " closed"); }
            else if (wantE131 && e131 == null && (now >= e131Retry || !e131Wanted))
            {
                e131 = OpenE131(false); e131Retry = now.AddSeconds(30);
                if (e131 != null && !e131Wanted) Log("OpenRGB input: sync is on, listening on port " + E131_PORT);
            }
            e131Wanted = wantE131;
            list.Clear(); if (e131 != null) list.Add(e131); list.Add(control);
            // Wait: one frame time while animating. Otherwise until the next once-a-second frame is due - other threads
            // call Wake() when something changes - or 250 ms while something is pending that this loop has to time itself.
            int waitUs;
            if (animating) waitUs = 1000000 / cfg.Fps;
            else
            {
                bool pending = settingsTouched || settingsFailed || activeExe.Length > 0 || pendingExe != activeExe || onboardShow || indTest != null || handBackPending || dirty ||
                               DateTime.UtcNow < watchdogUntil || activeProfile != loadedKbSlot || cfg.LocksOn || LangChecking ||
                               (ctrl != null && usbKind == "dongle" && linkState == 1 && !readyNow);        // v1.9.11: link settling
                // no frames go out while the keyboard shows its own lighting or isn't connected: nothing is "due" then
                bool sending = ctrl != null && !dark && !((onboardShow || onboardMode) && !(blackout && !blackShown));
                double due = sending ? 1000 - (now - lastSend).TotalMilliseconds : 1000;
                waitUs = (int)Math.Max(20, Math.Min(pending ? 250 : 1000, due + 5)) * 1000;
            }
            if (ctrl == null) waitUs = (int)Math.Max(20000, Math.Min(waitUs, (retryAt - now).TotalMilliseconds * 1000));
            else if ((dirty || animating) && FramesReady())      // v2.0.6 (review): with the dongle link down nothing can go out; the loop woke every 5 ms for it
            {
                // v1.9.11 P1: on the dongle the next frame waits for the frame gap (no busy loop, no 250 ms delay either)
                double g = DongleGap(now, lastSend);
                if (g > 0)
                {
                    int left = (int)Math.Max(5000, (g - (now - lastSend).TotalSeconds) * 1000000);
                    waitUs = animating ? Math.Max(waitUs, left) : Math.Min(waitUs, left);
                }
            }
            SlowPass(passSw);
            Socket.Select(list, null, null, waitUs);
            passSw.Restart(); loopPhase = "after wait";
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
                        if (len >= 126 && IsAcnId(buf) && buf[125] == 0 &&
                            ((buf[113] << 8) | buf[114]) == universe)
                        {
                            int count = Math.Max(0, Math.Min(Math.Min(((buf[123] << 8) | buf[124]) - 1, len - 126), GRID_LEDS * 3));
                            byte[] g = lastGrid;
                            if (g == null) g = new byte[GRID_LEDS * 3];
                            Array.Copy(buf, 126, g, 0, count);
                            Array.Clear(g, count, g.Length - count);
                            lastGrid = g; lastGridTime = now;
                            // v1.20 (review SEC-7): no redraws while sync is off; v2.0.6: locked / screen off with "pause when locked":
                            // the picture moves on with the once-a-second frame, like our own effects
                            if (cfg.Base == "follow" && !((sessionLocked || displayOff) && cfg.PauseLocked)) dirty = true;
                        }
                        if (sock.Available <= 0) break;
                    }
                    continue;
                }
                if (sock == control)
                {
                    // v1.10 (D1): this socket only wakes the loop (Wake()); app requests come through the named pipe
                    // (Bridge.Pipe.cs). v1.20 (SEC-8): everything waiting is read in one pass and dropped.
                    for (int taken = 0; taken < 64; taken++)
                    {
                        try { sock.Receive(buf); } catch (SocketException) { break; }
                        if (sock.Available <= 0) break;
                    }
                }
            }
            loopPhase = "app requests";
            PipeService(now, ref retryAt);                 // v1.10 (D1): answer the app's requests, push status / frame
            if (sideChanged) { sideChanged = false; dirty = true; }
            if (cfg.LocksOn && LockState() != lockState) dirty = true;   // a lock key was toggled: redraw its light
            if (onboardShow && DateTime.UtcNow > onboardShowUntil) { onboardShow = false; dirty = true; resendFrame = true; Log("Our lighting resumed"); }
            if (indTest != null && DateTime.UtcNow > indTestUntil) { indTest = null; dirty = true; }
            // v1.25 (owner): a preset can use the lighting stored on the keyboard (Lighting mode "Stored lighting",
            // base = onboard): then this profile hands the lighting to the keyboard like control = onboard, and Fn + n /
            // a profile whose preset has another mode takes it back
            bool wantOnboard = cfg.Control == "onboard" || cfg.Base == "onboard";
            if (wantOnboard != onboardMode)
            {
                onboardMode = wantOnboard; dirty = true; resendFrame = true; handBackPending = wantOnboard;
                Log(wantOnboard ? "Onboard-memory mode: the keyboard shows its own profiles" : "App control: Claymore II Control draws the lighting");
            }
            DropSoundMeter(); DropSpectrum();             // v2.0.3 (review M15): also when nothing is drawn (no keyboard, onboard); each waits 2 s after its last use
            if (ctrl == null) continue;                    // no keyboard: nothing to draw until the next open try
            // v1.9.11: dongle link down or just up: send nothing; our frame goes out FRAME_SETTLE_S (1 s) after link-up
            if (!FramesReady()) { animating = false; loopAnimating = false; resendFrame = true; continue; }
            if (handBackPending && activeProfile >= 1 && !blackout) handBackPending = !HandBack();
            // the keyboard shows its onboard effect; a blackout still sends its one black frame
            if ((onboardShow || onboardMode) && !(blackout && !blackShown)) { dirty = false; animating = false; loopAnimating = false; continue; }
            if (blackout && blackShown) { dirty = false; animating = false; loopAnimating = false; continue; }     // v2.0.6: dark for the PC's sleep, see above
            // v1.9.7 sleep timer: after the one black frame nothing more is sent (so the keyboard's own 1-min sleep runs)
            bool idleBlack = kbIdlePaused && !(blackout && !blackShown);
            if (idleBlack && idleBlackSent) { animating = false; loopAnimating = false; dirty = false; continue; }
            if (!idleBlack && !dirty && !animating && (now - lastSend).TotalSeconds < cfg.StillResend) continue;   // v1.9.16 O2: 1 s unless [performance] still_resend
            // v1.9.11 P1: over the dongle at most 15 frames a second (2 on a weak link); a key press in between keeps
            // "dirty" and is drawn with the next frame. The black frame (sleep / idle) is never held back.
            double frameGap = DongleGap(now, lastSend);
            if (frameGap > 0 && !idleBlack && !(blackout && !blackShown) && (now - lastSend).TotalSeconds < frameGap) continue;
            // cleared before drawing, not after sending: a key press that arrives while this frame is drawn or sent
            // sets it again and gets its own frame (it used to be lost until the next once-a-second frame)
            dirty = false;
            byte[] rgb;
            bool black = blackout;      // v2.0.6 (review): asked before drawing: a lit frame already on its way never counts as the black one
            animating = Render(DateTime.UtcNow, out rgb);
            if (idleBlack) { rgb = new byte[rgb.Length]; animating = false; resendFrame = true; }   // everything black: fixed keys, bars, lock lights
            // Nobody is looking while the PC is locked or the screen is off: the effect then stands still (it moves on
            // with the once-a-second frame). Ripples and the low-battery pulse still play.
            if (animating && onlyEffectAnimates && (sessionLocked || displayOff) && cfg.PauseLocked) animating = false;
            loopAnimating = animating;
            lastFrame = rgb;
            if (frameWatchers > 0) PushFrame(now);         // v1.10 (D1): the app's preview gets the frame pushed
            // Nothing new to show (a still OpenRGB picture, a cooled-down heatmap, ...): skip the 8 packets. A frame
            // still goes out once a second, as before, so the keyboard never waits longer than that for our lighting.
            byte[] test = indTest; int[] ids = cfg.IndicatorLeds; string sideNow = side;
            if (sentFrame != null && !resendFrame && (now - lastSend).TotalSeconds < cfg.StillResend && ReferenceEquals(sentSide, sideNow) && ReferenceEquals(sentTest, test) &&
                ReferenceEquals(sentIds, ids) && SameBytes(sentFrame, rgb))
            { if (black) { blackShown = true; blackSent.Set(); } continue; }
            try
            {
                ioFrame = rgb; loopPhase = "frame";
                if (!TimedIo(sendFrameJob, 1500, "write")) { dirty = true; CloseKeyboard(); retryAt = DateTime.UtcNow.AddSeconds(1); continue; }
                lastSend = now;
                if (black) { blackShown = true; blackSent.Set(); }
                if (sentFrame == null || sentFrame.Length != rgb.Length) sentFrame = new byte[rgb.Length];
                Buffer.BlockCopy(rgb, 0, sentFrame, 0, rgb.Length);
                sentSide = sideNow; sentTest = test; sentIds = ids; resendFrame = false;
                if (idleBlack) idleBlackSent = true;
            }
            catch (IOException ex) { dirty = true; Log("Keyboard write failed (" + ex.Message + "); reconnecting"); CloseKeyboard(); }
        }
        }
        finally
        {
            try { if (e131 != null) e131.Close(); } catch { }
            try { control.Close(); } catch { }
            try { wakeSocket = null; ws.Close(); } catch { }
        }
    }

    // ---- v1.9.11 P1 safeguards: less radio traffic over the dongle (user, 2026-11-26: keys stuck + lights stuttering
    // while typing with Type heat; the log showed 35-60 % of status checks lost). Type heat / ripples used to send a
    // frame (8 packets) per key press and per animation step at the effect's frame rate.
    // Desk test 2026-11-26 22:08: the "lost" status answers were our own traffic (static colour 0 %, Type heat 21-40 %),
    // not the radio, and the user saw no missing lights - so no slowdown on lost answers any more. The frame cap stays,
    // and after every status question no frame goes out for QUERY_QUIET_MS so the keyboard can answer.
    static DateTime weakUntil = DateTime.MinValue, lastHookLog = DateTime.MinValue, lastLightSample = DateTime.MinValue;

    // v1.9.11 (user, 2026-11-26, before a full run-down): the battery voltage is read under load and the load is our
    // lighting (dark Type heat read 4.2-4.3 V at 89 %, bright effects ~4.1 V when full). So every history row also gets
    // "light" = how much the keyboard was lit over that minute: the average of all R, G, B values we sent, 0-100
    // (all white at full brightness = 100). -1 = unknown (the keyboard drew its own onboard lighting most of the minute).
    static long lightSum; static int lightN, lightUnknown;
    static void SampleLight(byte[] frame, bool ours)
    {
        if (!ours || frame == null || frame.Length == 0) { lightUnknown++; return; }
        long s = 0; for (int i = 0; i < frame.Length; i++) s += frame[i];
        lightSum += s * 100 / (255L * frame.Length); lightN++;
    }
    static string TakeLight()
    {
        string v = lightN > 0 && lightUnknown <= lightN ? (lightSum / lightN).ToString() : "-1";
        lightSum = 0; lightN = 0; lightUnknown = 0;
        return v;
    }
    const double DONGLE_FRAME_GAP_S = 1.0 / 15;
    const int QUERY_QUIET_MS = 150;
    static long queryQuietUntil;                         // ticks: no frame before this (set when a 00 12 question goes out)
    static double DongleGap(DateTime now, DateTime lastSend)
    {
        if (usbKind != "dongle" || sandbox) return 0;
        double quiet = (Interlocked.Read(ref queryQuietUntil) - now.Ticks) / (double)TimeSpan.TicksPerSecond;
        return quiet > 0 ? quiet + (now - lastSend).TotalSeconds : DONGLE_FRAME_GAP_S;
    }
    /// <summary>Status query interval: 3 s, on the dongle 10 s while typing or while the link is weak.</summary>
    static DateTime lastWiredLook = DateTime.MinValue;   // v1.25: fast cable check after a dongle link drop
    static double QueryGap(DateTime now)
    {
        return usbKind == "dongle" && !sandbox && IdleSeconds() < 5 ? 10 : 3;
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
        // v1.9.11: over the dongle with the link down the keyboard is asleep (already dark): nothing is sent then
        bool asleep = ctrl != null && !FramesReady();         // v2.0.6: frames go out 1 s after link-up, not 6
        bool done = ctrl != null && !asleep && blackSent.WaitOne(1500);
        Log("Keyboard black (" + why + ")" + (done ? "" : ctrl == null ? " - not connected" : asleep ? " - keyboard asleep / link settling, nothing sent" : " - the keyboard didn't take the frame in time"));
    }

    static volatile bool devicesChanged = true;          // v1.9.16 O3
    static DateTime lastDeviceList = DateTime.MinValue;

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
            const int WM_QUERYENDSESSION = 0x11, WM_ENDSESSION = 0x16, WM_POWERBROADCAST = 0x218, WM_WTSSESSION_CHANGE = 0x2B1, WM_DEVICECHANGE = 0x219;
            if (m.Msg == WM_DEVICECHANGE) { devicesChanged = true; Wake(); }          // v1.9.16 O3: DBT_DEVNODES_CHANGED etc. (top-level window, no registration)
            // v1.20 (review SEC-12): "taskkill" without /F (Setup, uninstall) sends WM_CLOSE: quit the same way as the tray's
            // Exit, so the keyboard gets its own lighting back and no remapped key stays down
            if (m.Msg == 0x10) { quitByClose = true; quitRequested = true; Wake(); return; }
            if (sandbox) { base.WndProc(ref m); return; }                               // v1.9.10: a test run ignores lock / sleep
            if (m.Msg == WM_WTSSESSION_CHANGE)
            {
                int what = m.WParam.ToInt32();                                              // 7 = locked, 8 = unlocked
                if (what == 7 || what == 8) { sessionLocked = what == 7; dirty = true; Wake(); }
                if (what == 8) Rehook("unlock");                                            // v1.20 (COD-5)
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
                PowerEvent("shutdown");                                                     // v1.23
                if (cfg.BlackOnShutdown) Blackout("shutdown / sign-out");
            }
            else if (m.Msg == WM_POWERBROADCAST)
            {
                int ev = m.WParam.ToInt32();
                if (ev == 4) PowerEvent("sleep");                                                            // v1.23
                if (ev == 4 && cfg.BlackOnSleep) Blackout("sleep");                                         // PBT_APMSUSPEND
                else if (ev == 0x12 || ev == 7)                                                              // resume
                {
                    if (ev == 0x12) PowerEvent("wake");                                                      // v1.23 (7 comes too: count one)
                    // the keyboard is often re-enumerated after sleep: drop the old handle and reopen it.
                    // v1.9.11 (Armoury's way): on the dongle nothing is done on resume. The dongle reports the link
                    // itself (03 81 03 00 01) and we start again 6 s after it; if Windows re-plugged the dongle, the
                    // failing read on the old handle reopens it (Reader).
                    blackout = false; dirty = true; resendFrame = true; idleBlackSent = false;
                    if (onboardMode) handBackPending = true;                                // v2.0.6 (review): the black frame took the lighting over; the keyboard gets its own back
                    Rehook("resume");                                                       // v1.20 (COD-5)
                    if (usbKind == "dongle" && ctrl != null) Log("Resume: waiting for the dongle to report the keyboard's link (link " + LinkWord() + ")");
                    else { reopenKeyboard = true; Log("Resume: reopening the keyboard and restoring the lighting"); }
                    Wake();
                }
            }
            base.WndProc(ref m);
        }
    }
}
