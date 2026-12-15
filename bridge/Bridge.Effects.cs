// Claymore II Control bridge — Everything that draws a frame: ripples, sound meter, music effects, focus timer / flash, built-in effects,
// lock-key lights and battery bars.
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
    // ---- ripple renderer --------------------------------------------------------------------
    struct Ripple { public double X, Y; public DateTime T; }
    static readonly List<Ripple> ripples = new List<Ripple>();
    static readonly object rippleLock = new object();
    static volatile bool blackout, dirty = true;
    static volatile bool loopAnimating;                 // the worker loop is sending frames at the effect's rate
    static byte[] lastGrid;              // last OpenRGB frame (follow mode)
    static DateTime lastGridTime = DateTime.MinValue;

    // properties, not fields: KEY_NAMES is declared further down and static fields initialise in source order
    // (looked up once, on first use: both are read for every key press)
    static int isoHash = -2, ansiBackslash = -2;
    static int ISO_HASH { get { if (isoHash == -2) isoHash = Array.IndexOf(KEY_NAMES, "IsoHash"); return isoHash; } }
    static int ANSI_BACKSLASH { get { if (ansiBackslash == -2) ansiBackslash = Array.IndexOf(KEY_NAMES, "Backslash"); return ansiBackslash; } }
    static int[] scanIndex;                              // scan code -> key index (-1 = not on the key table)

    /// <summary>Key index for a scan code. On ISO boards scan 0x2B is the key next to Enter, not the ANSI backslash.</summary>
    static int KeyIndex(int scan)
    {
        if (scan == 0x2B && cfg.Iso) return ISO_HASH;
        int[] t = scanIndex;
        if (t == null)
        {
            t = new int[0x200];
            for (int i = 0; i < t.Length; i++) t[i] = -1;
            for (int i = 0; i < SCAN.Length; i++) if (SCAN[i] >= 0 && SCAN[i] < t.Length && t[SCAN[i]] < 0) t[SCAN[i]] = i;
            scanIndex = t;
        }
        return scan >= 0 && scan < t.Length ? t[scan] : -1;
    }

    static void AddRipple(int scan)
    {
        int idx = KeyIndex(scan);
        if (idx < 0) return;
        int[] pos = side == "left" ? POS_LEFT : POS_RIGHT;
        lock (rippleLock)
        {
            if (ripples.Count > 40) ripples.RemoveAt(0);
            ripples.Add(new Ripple { X = pos[idx * 2], Y = pos[idx * 2 + 1], T = DateTime.UtcNow });
        }
    }

    static void Complement(byte r, byte g, byte b, out byte cr, out byte cg, out byte cb)
    {
        double R = r / 255.0, G = g / 255.0, B = b / 255.0;
        double mx = Math.Max(R, Math.Max(G, B)), mn = Math.Min(R, Math.Min(G, B)), dl = mx - mn, h = 0;
        if (mx < 0.08 || dl < 0.08) { cr = cg = cb = 255; return; }   // dark or grey base -> white ripple
        if (mx == R) h = ((G - B) / dl) % 6; else if (mx == G) h = (B - R) / dl + 2; else h = (R - G) / dl + 4;
        h = (h * 60 + 180 + 360) % 360;
        double c = 1.0, x = c * (1 - Math.Abs((h / 60) % 2 - 1));
        double r1 = 0, g1 = 0, b1 = 0;
        if (h < 60) { r1 = c; g1 = x; } else if (h < 120) { r1 = x; g1 = c; } else if (h < 180) { g1 = c; b1 = x; }
        else if (h < 240) { g1 = x; b1 = c; } else if (h < 300) { r1 = x; b1 = c; } else { r1 = c; b1 = x; }
        cr = (byte)(r1 * 255); cg = (byte)(g1 * 255); cb = (byte)(b1 * 255);
    }

    static bool onlyEffectAnimates;                     // the last frame moves only because of the effect (no ripple, no pulse)
    static volatile bool sessionLocked, displayOff;     // from the hidden window's session / display notifications
    // v1.9.6 (user: "the sleep is broken"): in app mode we send a frame at least once a second and ask for the status
    // every 3 s; that probably counts as activity, so the keyboard's own sleep timer (keyboard_sleep) never ran out.
    // UNVERIFIED on the keyboard (desk test G3). Now, when a sleep time is set and nobody has touched the PC for a
    // 10 s (user; was 1 min) (GetLastInputInfo: only the time of the last input, never which key), the bridge stops writing to the
    // keyboard; the first input afterwards resumes at once.
    [StructLayout(LayoutKind.Sequential)] struct LASTINPUTINFO { public uint cbSize; public uint dwTime; }
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUTINFO li);
    static double IdleSeconds()
    {
        var li = new LASTINPUTINFO(); li.cbSize = 8;
        if (!GetLastInputInfo(ref li)) return 0;
        return unchecked((uint)Environment.TickCount - li.dwTime) / 1000.0;
    }
    static bool kbIdlePaused, idleBlackSent, screenDarkLogged;   // v1.21 (COD-9): screenDarkLogged = this pause came from "screen off"
    static DateTime lastPowerFix = DateTime.MinValue;
    static DateTime lastBridgeActivity = DateTime.UtcNow;   // settings changes and app orders (PREVIEW, FOCUS, ...) also end the idle pause
    // v1.9.7 (user design, 2026-11-19): our own sleep timer. Effects run normally until the chosen time; then one
    // all-black frame (fixed keys, bars, lock lights too) and no more writes. On the dongle the keyboard (set to its
    // shortest sleep, 1 min) really sleeps 1 min later - then only a key wakes it (G3). On the cable it never sleeps
    // (G1), the black frame just stays. Any input brings the lighting back. Seconds, or 0 = never.
    static double SleepLimit()
    {
        string v = usbKind == "wired" ? cfg.CableSleep : cfg.KbSleep;
        if (v == "never" || FocusAwake() || sandbox) return 0;   // v1.9.10: the sandbox never goes dark (nobody types on it)          // v1.9.8: never while focus mode is on
        if (v == "default" || v == "") return usbKind == "wired" ? 0 : 180;   // ASUS's default is 3 min (GearLink)
        int m; if (!int.TryParse(v, out m) || m <= 0) return 0;
        return Math.Min(m, 240) * 60.0;
    }
    static byte[] frameBuf;
    static readonly List<Ripple> liveRipples = new List<Ripple>();
    static readonly byte[] BLACK = new byte[3];

    static bool Render(DateTime now, out byte[] keyRgb)
    {
        var s = cfg;
        int[] pos = Positions();                         // keys + indicator bars
        int n = pos.Length / 2;
        // one buffer for every frame (the worker loop is the only caller; the frame is sent before the next one is drawn)
        if (frameBuf == null || frameBuf.Length != n * 3) frameBuf = new byte[n * 3];
        keyRgb = frameBuf;
        Array.Clear(keyRgb, 0, keyRgb.Length);
        if (blackout) return false;
        List<Ripple> live = liveRipples;
        lock (rippleLock)
        {
            double maxAge = s.Life + s.Width / s.Speed;
            for (int i = ripples.Count - 1; i >= 0; i--) if ((now - ripples[i].T).TotalSeconds > maxAge) ripples.RemoveAt(i);
            live.Clear(); live.AddRange(ripples);
        }
        // OpenRGB mode: use OpenRGB's last frame; optionally fall back to the built-in effect when it has sent nothing for 5 s
        bool follow = s.BaseId == BASE_FOLLOW;
        bool idle = follow && s.FollowIdle == "effect" && (now - lastGridTime).TotalSeconds > 5;
        byte[] grid = follow && !idle ? lastGrid : null;
        bool effect = s.BaseId == BASE_EFFECT || idle;
        bool ripplesOn = s.RippleId != RIPPLE_OFF, rippleOwnColor = s.RippleId == RIPPLE_COLOR;
        bool heatLeft = false;
        double tsec = RunSeconds(now);
        if (effect && s.FxId == FX_AUDIO) ReadSoundMeter(now, s.EffectSpeed); else DropSoundMeter();
        if (effect && (s.FxId == FX_EQ || s.FxId == FX_BASS)) ReadSpectrum(now, s.EffectSpeed); else DropSpectrum();
        heatFade = 25 / Math.Max(0.1, s.EffectSpeed);       // v1.9.5: speed = how fast typed keys cool down
        LayersBegin(n);                                     // v1.9.18 D4: which layer colours each key (only while the app asks)
        for (int i = 0; i < n; i++)
        {
            int x = pos[i * 2], y = pos[i * 2 + 1];
            byte r, g, b;
            double bk = s.Brightness;
            if (grid != null) { int c = (y * GRID_W + x) * 3; r = (byte)(grid[c] * bk); g = (byte)(grid[c + 1] * bk); b = (byte)(grid[c + 2] * bk); }
            else if (s.BaseId == BASE_STATIC) { r = (byte)(s.BaseColor[0] * bk); g = (byte)(s.BaseColor[1] * bk); b = (byte)(s.BaseColor[2] * bk); }
            else if (effect) EffectColor(s, x, y, i, now, tsec, ref heatLeft, out r, out g, out b);
            else { r = g = b = 0; }                 // [keyboard] base = off (v1.9.6): black; per-key colours etc. go on top
            double amt = 0;
            if (ripplesOn)
                for (int q = 0; q < live.Count; q++)
                {
                    Ripple rp = live[q];
                    double t = (now - rp.T).TotalSeconds;
                    double dx = x - rp.X, dy = (y - rp.Y) * 1.15, dist = Math.Sqrt(dx * dx + dy * dy);
                    double ring = 1 - Math.Abs(dist - t * s.Speed) / s.Width;
                    double fade = 1 - t / s.Life;
                    if (ring > 0 && fade > 0) amt = Math.Max(amt, ring * fade * s.Strength);
                }
            if (amt > 0)
            {
                byte rr, rg, rb;
                if (rippleOwnColor) { rr = s.RippleColor[0]; rg = s.RippleColor[1]; rb = s.RippleColor[2]; }
                else Complement(r, g, b, out rr, out rg, out rb);
                double rbk = s.RippleBright;
                rr = (byte)(rr * rbk); rg = (byte)(rg * rbk); rb = (byte)(rb * rbk);
                amt = Math.Min(1, amt);
                r = (byte)(r + (rr - r) * amt); g = (byte)(g + (rg - g) * amt); b = (byte)(b + (rb - b) * amt);
            }
            LayerOwn(i, amt > 0 ? L_RIPPLE : (r | g | b) != 0 ? L_BASE : L_NONE);
            keyRgb[i * 3] = r; keyRgb[i * 3 + 1] = g; keyRgb[i * 3 + 2] = b;
        }
        LayerSnap(keyRgb); bool pulsing = DrawBatteryGauge(keyRgb, s, now); LayerMark(keyRgb, L_GAUGE);
        LayerSnap(keyRgb); DrawBatteryBars(keyRgb, s, n); LayerMark(keyRgb, L_BARS);
        // permanent key colours (the look's fixed keys), then the lock-key lights: nothing draws over those
        double fbk = s.FixedBright;
        foreach (var f in s.Fixed)
            if (f.Key < n) { keyRgb[f.Key * 3] = (byte)(f.Value[0] * fbk); keyRgb[f.Key * 3 + 1] = (byte)(f.Value[1] * fbk); keyRgb[f.Key * 3 + 2] = (byte)(f.Value[2] * fbk); LayerOwn(f.Key, L_FIXED); }
        if (s.LocksOn)
        {
            lockState = LockState();
            for (int li = 0; li < 3; li++)
            {
                if ((lockState & (1 << li)) == 0) continue;
                int ki = LOCK_KEYS[li];
                if (ki >= 0 && ki < n) { keyRgb[ki * 3] = s.LockColor[0]; keyRgb[ki * 3 + 1] = s.LockColor[1]; keyRgb[ki * 3 + 2] = s.LockColor[2]; LayerOwn(ki, L_LOCKS); }
            }
        }
        // v1.9.18: the wheel's level bar (1..0) and the mic mute light, then focus, logo, flash as before
        LayerSnap(keyRgb); DrawLoadBar(keyRgb, s, n); LayerMark(keyRgb, L_LOAD);             // v1.22: system load (under the wheel's bar)
        LayerSnap(keyRgb); bool levelShows = DrawLevelBar(keyRgb, n, now); LayerMark(keyRgb, L_LEVEL);
        DrawMic(keyRgb, s, n); LayerOwnIf(s.MicIdx >= 0 && micState == 1, s.MicIdx, L_MIC);
        LayerSnap(keyRgb); bool focusMoves = DrawFocus(keyRgb, n, now); LayerMark(keyRgb, L_FOCUS);
        LayerSnap(keyRgb); bool logoMoves = DrawLogo(keyRgb, s, n, now); LayerMark(keyRgb, L_LOGO);
        DrawLang(keyRgb, s, n);                          // v1.12 F3: over the logo's own look, under a notification
        LayerSnap(keyRgb); bool flashing = DrawFlash(keyRgb, n, now); LayerMark(keyRgb, L_FLASH);
        ApplyEvening(keyRgb, s);                         // v1.9.18 F12: every layer, last
        bool effectAnimates = effect && (s.FxId == FX_HEATMAP ? heatLeft : s.FxId != FX_STATIC && s.FxId != FX_GRADIENT);
        onlyEffectAnimates = effectAnimates && live.Count == 0 && !pulsing && !focusMoves && !flashing && !logoMoves && !levelShows;
        return live.Count > 0 || pulsing || effectAnimates || focusMoves || flashing || logoMoves || levelShows;
    }

    // ---- v1.9.4 sound meter effect ---------------------------------------------------------------
    // Reads ONLY the loudness meter of the default speaker / headphone output (IAudioMeterInformation: the same peak
    // value the Windows volume mixer shows). No sound is recorded or captured, the microphone is never opened, and
    // nothing is kept: two numbers (left / right level) live in memory for the next frame. Used only while the
    // "Sound meter" effect is drawn; STATUS reports audio=1 while it is.
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumeratorCom { }
    [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int dataFlow, int stateMask, out IntPtr devices);
        [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice endpoint);
    }
    [Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object iface);
    }
    [Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioMeterInformation
    {
        [PreserveSig] int GetPeakValue(out float peak);
        [PreserveSig] int GetMeteringChannelCount(out int count);
        [PreserveSig] int GetChannelsPeakValues(int count, [Out, MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 0)] float[] peaks);
    }

    static IAudioMeterInformation audioMeter;
    static DateTime audioMeterAt = DateTime.MinValue, audioUsedAt = DateTime.MinValue, audioLastFrame = DateTime.MinValue;
    static double audioL, audioR;
    static readonly float[] audioPeaks = new float[8];

    /// <summary>Updates audioL / audioR (0..1, fast rise, slow fall) from the output's meter. Silent = 0 when there is
    /// no output device. The endpoint is looked up again every 3 s, so a switch to headphones is followed.</summary>
    static void ReadSoundMeter(DateTime now, double speed)
    {
        audioUsedAt = now; meterUsedAt = now;
        double dt = audioLastFrame == DateTime.MinValue ? 0.05 : Math.Min(0.5, (now - audioLastFrame).TotalSeconds);
        audioLastFrame = now;
        double l = 0, r = 0;
        try
        {
            if (audioMeter == null || (now - audioMeterAt).TotalSeconds > 3)
            {
                audioMeterAt = now;
                if (audioMeter != null) { Marshal.ReleaseComObject(audioMeter); audioMeter = null; }
                var en = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
                IMMDevice dev;
                if (en.GetDefaultAudioEndpoint(0 /* eRender: output only */, 1 /* eMultimedia */, out dev) == 0 && dev != null)
                {
                    Guid iid = typeof(IAudioMeterInformation).GUID; object o;
                    if (dev.Activate(ref iid, 23 /* CLSCTX_ALL */, IntPtr.Zero, out o) == 0) audioMeter = (IAudioMeterInformation)o;
                    Marshal.ReleaseComObject(dev);
                }
                Marshal.ReleaseComObject(en);
            }
            if (audioMeter != null)
            {
                int ch;
                if (audioMeter.GetMeteringChannelCount(out ch) == 0 && ch >= 2)
                {
                    ch = Math.Min(ch, audioPeaks.Length);
                    if (audioMeter.GetChannelsPeakValues(ch, audioPeaks) == 0) { l = audioPeaks[0]; r = audioPeaks[1]; }
                }
                else { float p; if (audioMeter.GetPeakValue(out p) == 0) l = r = p; }
            }
        }
        catch { audioMeter = null; }
        // a curve so quiet music still moves the lights, then fast rise / slow fall like a VU meter
        l = Math.Pow(Math.Max(0, Math.Min(1, l)), 0.6); r = Math.Pow(Math.Max(0, Math.Min(1, r)), 0.6);
        double fall = Math.Exp(-dt * 2.5 * Math.Max(0.1, speed));      // v1.9.5: speed = how fast the lights fall back
        audioL = Math.Max(l, audioL * fall); audioR = Math.Max(r, audioR * fall);
    }

    /// <summary>True while the sound meter was read in the last 2 s (STATUS audio=1; the app shows a note then).</summary>
    static bool SoundMeterInUse { get { return (DateTime.UtcNow - audioUsedAt).TotalSeconds < 2; } }
    // v2.0.3 (review M15): each audio reader has its own clock, so using one never keeps the other open
    static DateTime meterUsedAt = DateTime.MinValue, specUsedAt = DateTime.MinValue;

    /// <summary>Releases the meter when the effect is no longer drawn.</summary>
    static void DropSoundMeter()
    {
        if (audioMeter == null || (DateTime.UtcNow - meterUsedAt).TotalSeconds < 2) return;
        try { Marshal.ReleaseComObject(audioMeter); } catch { }
        audioMeter = null; audioL = audioR = 0; audioLastFrame = DateTime.MinValue;
    }

    // ---- v1.9.5 music spectrum (EQ bars, bass pulse) ------------------------------------------------
    // User decision 2026-11-19: the music effects listen to what the speakers play (WASAPI loopback on the default
    // OUTPUT device, the way OBS records desktop audio). Never the microphone, nothing is saved or sent: the last
    // 2048 samples live in memory, are turned into 21 band levels each frame and overwritten. Only while the EQ or
    // bass effect is drawn (STATUS audio=1); released 2 s after. No admin. Whether Windows lists this anywhere under
    // privacy settings is UNVERIFIED.
    [Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioClient
    {
        [PreserveSig] int Initialize(int shareMode, int streamFlags, long bufferDuration, long periodicity, IntPtr format, IntPtr sessionGuid);
        [PreserveSig] int GetBufferSize(out uint frames);
        [PreserveSig] int GetStreamLatency(out long latency);
        [PreserveSig] int GetCurrentPadding(out uint padding);
        [PreserveSig] int IsFormatSupported(int shareMode, IntPtr format, out IntPtr closest);
        [PreserveSig] int GetMixFormat(out IntPtr format);
        [PreserveSig] int GetDevicePeriod(out long defPeriod, out long minPeriod);
        [PreserveSig] int Start();
        [PreserveSig] int Stop();
        [PreserveSig] int Reset();
        [PreserveSig] int SetEventHandle(IntPtr handle);
        [PreserveSig] int GetService(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object service);
    }
    [Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioCaptureClient
    {
        [PreserveSig] int GetBuffer(out IntPtr data, out int frames, out int flags, out long devicePos, out long qpcPos);
        [PreserveSig] int ReleaseBuffer(int frames);
        [PreserveSig] int GetNextPacketSize(out int frames);
    }

    const int SPEC_N = 2048;
    static IAudioClient loopClient; static IAudioCaptureClient loopCapture;
    static int loopChannels, loopBits, loopRate; static bool loopFloat;
    static DateTime loopOpenedAt = DateTime.MinValue, loopDataAt = DateTime.MinValue, specLastFrame = DateTime.MinValue;
    static readonly double[] specRing = new double[SPEC_N]; static int specPos;
    static readonly double[] specBands = new double[GRID_W], specPeaks = new double[GRID_W], specLv = new double[GRID_W];
    static readonly double[] fftRe = new double[SPEC_N], fftIm = new double[SPEC_N];
    static double specBass, specCeil = -40;

    static void OpenLoopback(DateTime now)
    {
        CloseLoopback();
        loopOpenedAt = now;
        IntPtr fmt = IntPtr.Zero;
        try
        {
            var en = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
            IMMDevice dev;
            if (en.GetDefaultAudioEndpoint(0 /* eRender: output only */, 1, out dev) != 0 || dev == null) { Marshal.ReleaseComObject(en); return; }
            Guid iid = typeof(IAudioClient).GUID; object o;
            int hr = dev.Activate(ref iid, 23, IntPtr.Zero, out o);
            Marshal.ReleaseComObject(dev); Marshal.ReleaseComObject(en);
            if (hr != 0) return;
            var client = (IAudioClient)o;
            if (client.GetMixFormat(out fmt) != 0) { Marshal.ReleaseComObject(client); return; }
            int tag = (ushort)Marshal.ReadInt16(fmt, 0);
            loopChannels = (ushort)Marshal.ReadInt16(fmt, 2); loopRate = Marshal.ReadInt32(fmt, 4); loopBits = (ushort)Marshal.ReadInt16(fmt, 14);
            loopFloat = tag == 3 || (tag == 0xFFFE && Marshal.ReadInt32(fmt, 24) == 3);
            if (client.Initialize(0 /* shared */, 0x00020000 /* LOOPBACK */, 2000000 /* 200 ms */, 0, fmt, IntPtr.Zero) != 0) { Marshal.ReleaseComObject(client); return; }
            Guid cid = typeof(IAudioCaptureClient).GUID; object c;
            if (client.GetService(ref cid, out c) != 0) { Marshal.ReleaseComObject(client); return; }
            loopCapture = (IAudioCaptureClient)c; loopClient = client;
            loopClient.Start();
        }
        catch { CloseLoopback(); }
        finally { if (fmt != IntPtr.Zero) Marshal.FreeCoTaskMem(fmt); }
    }

    static void CloseLoopback()
    {
        try { if (loopClient != null) loopClient.Stop(); } catch { }
        try { if (loopCapture != null) Marshal.ReleaseComObject(loopCapture); } catch { }
        try { if (loopClient != null) Marshal.ReleaseComObject(loopClient); } catch { }
        loopCapture = null; loopClient = null;
    }

    static readonly byte[] sampleBytes = new byte[4];

    /// <summary>Pulls what the speakers played since the last frame, then updates specBands (0..1 per column, bass
    /// left), specPeaks and specBass. Speed = how fast the bars fall back. Silent = bars fall to 0.</summary>
    static void ReadSpectrum(DateTime now, double speed)
    {
        audioUsedAt = now; specUsedAt = now;
        double dt = specLastFrame == DateTime.MinValue ? 0.05 : Math.Min(0.5, (now - specLastFrame).TotalSeconds);
        specLastFrame = now;
        // (re)open: at start, and every 3 s without data (default output changed, device gone)
        bool reopen = loopCapture == null ? (now - loopOpenedAt).TotalSeconds > 3
                                          : (now - loopDataAt).TotalSeconds > 3 && (now - loopOpenedAt).TotalSeconds > 3;
        if (reopen) OpenLoopback(now);
        bool got = false;
        try
        {
            int pkt;
            while (loopCapture != null && loopCapture.GetNextPacketSize(out pkt) == 0 && pkt > 0)
            {
                IntPtr data; int frames, flags; long dp, qp;
                if (loopCapture.GetBuffer(out data, out frames, out flags, out dp, out qp) != 0) break;
                int bytes = loopBits / 8, stride = bytes * loopChannels, chs = Math.Min(2, Math.Max(1, loopChannels));
                for (int f = 0; f < frames; f++)
                {
                    double v = 0;
                    if ((flags & 2) == 0 && loopChannels > 0)                              // 2 = AUDCLNT_BUFFERFLAGS_SILENT
                        for (int ch = 0; ch < chs; ch++)
                        {
                            int off = f * stride + ch * bytes;
                            if (loopFloat && bytes == 4)
                            {
                                int raw = Marshal.ReadInt32(data, off);
                                sampleBytes[0] = (byte)raw; sampleBytes[1] = (byte)(raw >> 8); sampleBytes[2] = (byte)(raw >> 16); sampleBytes[3] = (byte)(raw >> 24);
                                v += BitConverter.ToSingle(sampleBytes, 0);
                            }
                            else if (bytes == 2) v += Marshal.ReadInt16(data, off) / 32768.0;
                            else if (bytes == 4) v += Marshal.ReadInt32(data, off) / 2147483648.0;
                            else if (bytes == 3) v += ((Marshal.ReadByte(data, off) | (Marshal.ReadByte(data, off + 1) << 8) | ((sbyte)Marshal.ReadByte(data, off + 2) << 16))) / 8388608.0;   // v2.0.4 (Neon review #12): 24-bit packed PCM
                        }
                    specRing[specPos] = v / chs; specPos = (specPos + 1) % SPEC_N;
                }
                loopCapture.ReleaseBuffer(frames);
                got = true;
            }
        }
        catch { CloseLoopback(); }
        if (got) loopDataAt = now;
        double sp = Math.Max(0.1, speed), fall = Math.Exp(-dt * 3.0 * sp);
        bool fresh = (now - loopDataAt).TotalSeconds < 0.3;
        // FFT of the last 2048 samples (Hann window)
        double energy = 0;
        for (int i = 0; i < SPEC_N; i++)
        {
            double w = 0.5 - 0.5 * Math.Cos(2 * Math.PI * i / (SPEC_N - 1));
            double v = fresh ? specRing[(specPos + i) % SPEC_N] : 0;
            fftRe[i] = v * w; fftIm[i] = 0; energy += v * v;
        }
        for (int c = 0; c < GRID_W; c++) specLv[c] = 0;
        if (energy > 1e-7)
        {
            Fft(fftRe, fftIm);
            double rate = loopRate > 0 ? loopRate : 48000, lo = 40, hi = Math.Min(16000, rate / 2 - 100), maxDb = -200;
            for (int c = 0; c < GRID_W; c++)
            {
                double f0 = lo * Math.Pow(hi / lo, c / (double)GRID_W), f1 = lo * Math.Pow(hi / lo, (c + 1) / (double)GRID_W);
                int b0 = Math.Max(1, (int)(f0 * SPEC_N / rate)), b1 = Math.Max(b0, (int)(f1 * SPEC_N / rate));
                double m = 0;
                for (int k = b0; k <= b1 && k < SPEC_N / 2; k++) m = Math.Max(m, fftRe[k] * fftRe[k] + fftIm[k] * fftIm[k]);
                double db = 10 * Math.Log10(m + 1e-12) + 3 * Math.Log(1 + c, 2);      // tilt: treble is naturally quieter
                specLv[c] = db; if (db > maxDb) maxDb = db;
            }
            // automatic level: the loudest band sets the top (falls back slowly), 45 dB below it is the bottom
            specCeil = maxDb > specCeil ? maxDb : specCeil - dt * 6;
            for (int c = 0; c < GRID_W; c++) specLv[c] = Math.Max(0, Math.Min(1, 1 - (specCeil - specLv[c]) / 45));
        }
        double bass = 0;
        for (int c = 0; c < GRID_W; c++)
        {
            specBands[c] = Math.Max(specLv[c], specBands[c] * fall);
            specPeaks[c] = Math.Max(specBands[c], specPeaks[c] - dt * 0.6 * sp);
            if (c < 4) bass += specLv[c] / 4;
        }
        bass = bass * bass;                                                              // only real bass hits pulse
        specBass = Math.Max(bass, specBass * Math.Exp(-dt * 6 * sp));
    }

    static void DropSpectrum()
    {
        if (loopClient == null || (DateTime.UtcNow - specUsedAt).TotalSeconds < 2) return;
        CloseLoopback();
        for (int c = 0; c < GRID_W; c++) { specBands[c] = 0; specPeaks[c] = 0; }
        specBass = 0; specLastFrame = DateTime.MinValue; loopOpenedAt = DateTime.MinValue;
    }

    static void Fft(double[] re, double[] im)
    {
        int n = re.Length;
        for (int i = 1, j = 0; i < n; i++)
        {
            int bit = n >> 1;
            for (; (j & bit) != 0; bit >>= 1) j ^= bit;
            j ^= bit;
            if (i < j) { double t = re[i]; re[i] = re[j]; re[j] = t; t = im[i]; im[i] = im[j]; im[j] = t; }
        }
        for (int len = 2; len <= n; len <<= 1)
        {
            double ang = -2 * Math.PI / len, wr = Math.Cos(ang), wi = Math.Sin(ang);
            for (int i = 0; i < n; i += len)
            {
                double cr = 1, ci = 0;
                for (int k = 0; k < len / 2; k++)
                {
                    int a = i + k, b = a + len / 2;
                    double xr = re[b] * cr - im[b] * ci, xi = re[b] * ci + im[b] * cr;
                    re[b] = re[a] - xr; im[b] = im[a] - xi; re[a] += xr; im[a] += xi;
                    double nr = cr * wr - ci * wi; ci = cr * wi + ci * wr; cr = nr;
                }
            }
        }
    }

    // ---- v1.9.4 focus timer and flash overlays ----------------------------------------------------
    static int KeyIdx(string name) { return Array.FindIndex(KEY_NAMES, k => k.Equals(name, StringComparison.OrdinalIgnoreCase)); }
    static readonly string[] FROW = { "F1", "F2", "F3", "F4", "F5", "F6", "F7", "F8", "F9", "F10", "F11", "F12" };

    static void Put(byte[] rgb, int i, int n, byte r, byte g, byte b) { if (i >= 0 && i < n) { rgb[i * 3] = r; rgb[i * 3 + 1] = g; rgb[i * 3 + 2] = b; } }

    /// <summary>F1..F12 lit for the time left (F12 goes out first), red focus / green break / blue long break; the last
    /// minute pulses. Returns true while it needs frames faster than once a second (pulsing).</summary>
    static bool DrawFocus(byte[] rgb, int n, DateTime now)
    {
        if (focusPhase.Length == 0 || now > focusUntil || focusTotal <= 0) return false;
        double ts = RunSeconds(now);
        byte r = focusColor[0], g = focusColor[1], b = focusColor[2];
        if (focusState == 2)
        {
            // ready: v1.9.9 (user picked "B"): all 12 keys breathe together in the next phase's colour, faint <-> full, 3 s
            double k = 0.15 + 0.85 * (0.5 - 0.5 * Math.Cos(ts * Math.PI * 2 / 3.0));
            for (int i = 0; i < 12; i++) Put(rgb, KeyIdx(FROW[i]), n, (byte)(r * k), (byte)(g * k), (byte)(b * k));
            return true;
        }
        bool paused = focusState == 1;
        double left = paused ? focusLeft : Math.Max(0, focusLeft - (now - focusStamp).TotalSeconds);
        int lit = (int)Math.Ceiling(12 * left / focusTotal);
        bool pulse = !paused && left <= 60 && left > 0;
        double kk = pulse ? 0.35 + 0.65 * (0.5 + 0.5 * Math.Cos(ts * Math.PI * 2)) : 1;        // last minute pulses
        // v1.9.9 (user picked "E"): paused = the lit keys dim, a bright spot sweeps over only the still-lit keys and back,
        // 3 s there and back (one lit key: it breathes instead)
        double spot = -99;
        if (paused && lit > 1) { double c = (ts / 3.0) % 1.0; spot = (c < 0.5 ? c * 2 : 2 - c * 2) * (lit - 1); }
        for (int i = 0; i < 12; i++)
        {
            int idx = KeyIdx(FROW[i]);
            var sp = focusSpent;
            double k = !paused ? kk
                     : lit > 1 ? 0.12 + 0.88 * Math.Max(0, 1 - Math.Abs(i - spot) / 1.6)
                     : 0.12 + 0.88 * (0.5 - 0.5 * Math.Cos(ts * Math.PI * 2 / 2.5));
            if (i < lit) Put(rgb, idx, n, (byte)(r * k), (byte)(g * k), (byte)(b * k)); else if (sp != null) Put(rgb, idx, n, sp[0], sp[1], sp[2]);
        }
        return pulse || paused;
    }

    /// <summary>Three flashes (300 ms on, 300 ms off) of the chosen light.</summary>
    static bool DrawFlash(byte[] rgb, int n, DateTime now)
    {
        var c = flashColor;
        if (flashTarget.Length == 0 || c == null) return false;
        double t = (now - flashStart).TotalMilliseconds;
        if (t > 1800) { flashTarget = ""; return false; }
        bool on = ((int)(t / 300)) % 2 == 0;
        byte r = on ? c[0] : (byte)0, g = on ? c[1] : (byte)0, b = on ? c[2] : (byte)0;
        switch (flashTarget)
        {
            case "esc": Put(rgb, KeyIdx("Esc"), n, r, g, b); break;
            case "logo": Put(rgb, KeyIdx("LogoLeft"), n, r, g, b); Put(rgb, KeyIdx("LogoRight"), n, r, g, b); break;
            case "bars": for (int i = 0; i < BARS; i++) Put(rgb, KEY_NAMES.Length + i, n, r, g, b); break;
            case "frow": foreach (var k in FROW) Put(rgb, KeyIdx(k), n, r, g, b); break;
            case "all": for (int i = 0; i < n; i++) Put(rgb, i, n, r, g, b); break;
        }
        return true;
    }

    // ---- v1.9.13 notification light: the ROG logo's two LEDs (LogoLeft / LogoRight) --------------------------------
    // The app watches Windows' notification list (it reads only which app sent one, never the text) and sends
    //   NOTIFY SHOW <style> <RRGGBB> <RRGGBB> <speed> <seconds> <brightness 0-100> [wake]   one notification
    //   NOTIFY REMIND <style> <RRGGBB> <RRGGBB> <speed> <brightness>   unread ones remain (gone 15 s after the last)
    //   NOTIFY REMIND OFF | NOTIFY OFF
    // Order on the logo: a notification > the reminder > [logo] own look > the lighting. FLASH (focus) still wins.
    // NOTIFY is not "someone is using the PC" (the reminder must not stop the sleep timer); only "wake" counts.
    static readonly string[] LOGO_STYLES = { "static", "split", "flash", "double", "breathe", "heartbeat", "alternate", "wave", "rainbow", "off" };
    static string notifyStyle = "", remindStyle = "";
    static byte[] notifyC1, notifyC2, remindC1, remindC2;
    static double notifySpeed = 1, notifyBright = 1, remindSpeed = 1, remindBright = 1;
    static DateTime notifyStart, notifyUntil, remindUntil;
    static int logoL = -2, logoR = -2;

    static bool DrawLogo(byte[] rgb, Settings s, int n, DateTime now)
    {
        if (logoL == -2) { logoL = KeyIdx("LogoLeft"); logoR = KeyIdx("LogoRight"); }
        double t = RunSeconds(now);
        if (notifyStyle.Length > 0)
        {
            if (now < notifyUntil) { LogoLook(rgb, n, notifyStyle, notifyC1, notifyC2, notifySpeed, notifyBright, (now - notifyStart).TotalSeconds); return true; }
            notifyStyle = "";
        }
        if (remindStyle.Length > 0)
        {
            if (now < remindUntil) return LogoLook(rgb, n, remindStyle, remindC1, remindC2, remindSpeed, remindBright, t);
            remindStyle = "";
        }
        if (s.LogoOwn) return LogoLook(rgb, n, s.LogoStyle, s.LogoColor, s.LogoColor2, s.LogoSpeed, s.LogoBright, t);
        return false;
    }

    /// <summary>Draws one logo style on the two LEDs; true while it moves.</summary>
    static bool LogoLook(byte[] rgb, int n, string style, byte[] c1, byte[] c2, double speed, double bright, double t)
    {
        if (c1 == null) c1 = new byte[] { 255, 255, 255 };
        if (c2 == null) c2 = c1;
        speed = Math.Max(0.1, speed);
        double kl = 1, kr = 1, f; byte[] cl = c1, cr = c1;
        bool moves = true;
        switch (style)
        {
            case "off": kl = kr = 0; moves = false; break;
            case "split": cr = c2; moves = false; break;
            case "flash": kl = kr = (t * speed / 0.6) % 1.0 < 0.5 ? 1 : 0; break;                       // 0.6 s on / off
            case "double":                                                                             // two quick blinks, then a pause
                f = (t * speed / 1.6) % 1.0; kl = kr = (f < 0.12 || (f >= 0.24 && f < 0.36)) ? 1 : 0; break;
            case "breathe": kl = kr = 0.05 + 0.95 * (0.5 - 0.5 * Math.Cos(t * speed * Math.PI * 2 / 2.5)); break;
            case "heartbeat":
                f = (t * speed / 1.2) % 1.0; kl = kr = Math.Max(Bump(f, 0.08), 0.7 * Bump(f, 0.28)); break;
            case "alternate":                                                                          // left c1 / right c2 in turn
                bool a = (t * speed / 0.8) % 1.0 < 0.5; kl = a ? 1 : 0; kr = a ? 0 : 1; cr = c2; break;
            case "wave":                                                                               // colours flow across, L and R opposite
            {
                f = 0.5 - 0.5 * Math.Cos(t * speed * Math.PI * 2 / 2.0);
                byte[] m1 = Mix(c1, c2, f), m2 = Mix(c1, c2, 1 - f);
                cl = m1; cr = m2; break;
            }
            case "rainbow":
            {
                double h = (t * speed * 90) % 360;
                cl = Hue(h); cr = Hue((h + 45) % 360); break;
            }
            default: moves = false; break;                                                              // static
        }
        Put(rgb, logoL, n, (byte)(cl[0] * kl * bright), (byte)(cl[1] * kl * bright), (byte)(cl[2] * kl * bright));
        Put(rgb, logoR, n, (byte)(cr[0] * kr * bright), (byte)(cr[1] * kr * bright), (byte)(cr[2] * kr * bright));
        return moves;
    }
    static double Bump(double f, double at) { double d = Math.Abs(f - at); return d < 0.08 ? 1 - d / 0.08 : 0; }
    static byte[] Mix(byte[] a, byte[] b, double f) { return new[] { (byte)(a[0] + (b[0] - a[0]) * f), (byte)(a[1] + (b[1] - a[1]) * f), (byte)(a[2] + (b[2] - a[2]) * f) }; }
    static byte[] Hue(double h)
    {
        double x = 1 - Math.Abs((h / 60) % 2 - 1), r = 0, g = 0, b = 0;
        if (h < 60) { r = 1; g = x; } else if (h < 120) { r = x; g = 1; } else if (h < 180) { g = 1; b = x; }
        else if (h < 240) { g = x; b = 1; } else if (h < 300) { r = x; b = 1; } else { r = 1; b = x; }
        return new[] { (byte)(r * 255), (byte)(g * 255), (byte)(b * 255) };
    }

    static string NotifyCommand(string req)
    {
        var p = req.Split(' ');
        if (p.Length >= 2 && p[1] == "OFF") { notifyStyle = remindStyle = ""; dirty = true; return "NOTIFY ok"; }
        if (p.Length >= 3 && p[1] == "REMIND" && p[2] == "OFF") { if (remindStyle.Length > 0) dirty = true; remindStyle = ""; return "NOTIFY ok"; }
        double sp, sec, br;
        if (p.Length >= 8 && p[1] == "SHOW" && Array.IndexOf(LOGO_STYLES, p[2]) >= 0 && Fin(p[5], out sp) &&
            Fin(p[6], out sec) && Fin(p[7], out br))
        {
            notifyC1 = Hex(p[3], new byte[] { 255, 255, 255 }); notifyC2 = Hex(p[4], notifyC1);
            notifySpeed = Math.Max(0.1, Math.Min(5, sp)); notifyBright = Math.Max(0, Math.Min(100, br)) / 100.0;
            notifyStart = DateTime.UtcNow; notifyUntil = notifyStart.AddSeconds(Math.Max(0.5, Math.Min(600, sec)));
            notifyStyle = p[2]; dirty = true;
            if (p.Length >= 9 && p[8] == "wake") lastBridgeActivity = DateTime.UtcNow;   // the user chose: light up a dark keyboard
            return "NOTIFY ok";
        }
        if (p.Length >= 7 && p[1] == "REMIND" && Array.IndexOf(LOGO_STYLES, p[2]) >= 0 && Fin(p[5], out sp) && Fin(p[6], out br))
        {
            remindC1 = Hex(p[3], new byte[] { 255, 255, 255 }); remindC2 = Hex(p[4], remindC1);
            remindSpeed = Math.Max(0.1, Math.Min(5, sp)); remindBright = Math.Max(0, Math.Min(100, br)) / 100.0;
            if (remindStyle != p[2]) dirty = true;
            remindStyle = p[2]; remindUntil = DateTime.UtcNow.AddSeconds(15);
            return "NOTIFY ok";
        }
        return "NOTIFY error=usage";
    }

    static string FocusCommand(string req)
    {
        // FOCUS OFF | FOCUS POLL | FOCUS <focus|break|long> <left s> <total s> <state 0 running|1 paused|2 ready> [RRGGBB|-]
        // [used-up keys RRGGBB | none = normal lighting] (v1.9.5);
        // the reply carries the key-job counts
        var p = req.Split(' ');
        if (p.Length >= 2 && p[1] == "OFF") { focusPhase = ""; dirty = true; focusAwakeUntil = DateTime.MinValue; }
        else if (p.Length >= 2 && p[1] == "AWAKE") focusAwakeUntil = DateTime.UtcNow.AddSeconds(15);
        else if (p.Length >= 5)
        {
            double l, t;
            if (Fin(p[2], out l) &&
                Fin(p[3], out t))
            {
                focusPhase = p[1] == "focus" || p[1] == "long" ? p[1] : "break"; focusLeft = l; focusTotal = t;
                focusState = p[4] == "1" ? 1 : p[4] == "2" ? 2 : 0;
                byte[] c = p.Length >= 6 ? Hex(p[5], null) : null;
                focusSpent = p.Length >= 7 ? (p[6] == "none" ? null : (Hex(p[6], null) ?? new byte[3])) : new byte[3];
                focusColor = c ?? (focusPhase == "focus" ? new byte[] { 255, 24, 24 } : focusPhase == "long" ? new byte[] { 24, 90, 255 } : new byte[] { 24, 220, 60 });
                focusStamp = DateTime.UtcNow; focusUntil = focusStamp.AddSeconds(15); dirty = true; focusAwakeUntil = focusUntil;
            }
        }
        return "FOCUS toggles=" + focusPresses[0] + " skips=" + focusPresses[1] + " stops=" + focusPresses[2] + " breaks=" + focusPresses[3] + " longs=" + focusPresses[4] + " focuses=" + focusPresses[5] + " modes=" + focusPresses[6];
    }

    static string FlashCommand(string req)
    {
        var p = req.Split(' ');
        if (p.Length < 3) return "FLASH error=usage";
        byte[] c = Hex(p[2], null);
        string t = p[1].ToLowerInvariant();
        if (c == null || Array.IndexOf(new[] { "esc", "logo", "bars", "frow", "all" }, t) < 0) return "FLASH error=bad_args";
        flashColor = c; flashStart = DateTime.UtcNow; flashTarget = t; dirty = true;
        return "FLASH ok";
    }

    // ---- built-in effects (standalone mode) -------------------------------------------------
    static readonly DateTime startTime = DateTime.UtcNow;
    // v2.0.4 (Neon review #2): the wall clock can step back (time sync, wake); a time before the start gave a negative
    // colour index (IndexOutOfRange in Breathing / Visor). The effect time never goes below 0, indexes always wrap.
    static double RunSeconds(DateTime now) { return Math.Max(0, (now - startTime).TotalSeconds); }
    /// <summary>Index into a list of n that is never negative.</summary>
    static int Wrap(double v, int n) { long i = (long)Math.Floor(v) % n; return (int)(i < 0 ? i + n : i); }

    static void Hsv(double h, out byte r, out byte g, out byte b)
    {
        h = ((h % 1) + 1) % 1 * 6; int i = (int)h; double f = h - i, q = 1 - f;
        double R = 0, G = 0, B = 0;
        switch (i) { case 0: R = 1; G = f; break; case 1: R = q; G = 1; break; case 2: G = 1; B = f; break;
                     case 3: G = q; B = 1; break; case 4: R = f; B = 1; break; default: R = 1; B = q; break; }
        r = (byte)(R * 255); g = (byte)(G * 255); b = (byte)(B * 255);
    }

    static void Mix(byte[] a, byte[] c, double t, out byte r, out byte g, out byte b)
    {
        t = Math.Max(0, Math.Min(1, t));
        r = (byte)(a[0] + (c[0] - a[0]) * t); g = (byte)(a[1] + (c[1] - a[1]) * t); b = (byte)(a[2] + (c[2] - a[2]) * t);
    }

    /// <summary>v1.9.6: a point 0..1 along the colour list, first colour at 0, last at 1.</summary>
    static void Pal(byte[][] c, double p, out byte r, out byte g, out byte b)
    {
        if (c.Length == 1) { r = c[0][0]; g = c[0][1]; b = c[0][2]; return; }
        p = Math.Max(0, Math.Min(1, p)) * (c.Length - 1);
        int i = Math.Min(c.Length - 2, (int)p);
        Mix(c[i], c[i + 1], p - i, out r, out g, out b);
    }

    /// <summary>v1.9.6: the colour list as a loop (the last blends back into the first); p wraps every 1.0. Smooth
    /// steps, so two colours look like the old sine wave.</summary>
    static void PalLoop(byte[][] c, double p, out byte r, out byte g, out byte b)
    {
        if (c.Length == 1) { r = c[0][0]; g = c[0][1]; b = c[0][2]; return; }
        p = (p % 1 + 1) % 1 * c.Length;
        int i = Math.Min(c.Length - 1, (int)p); double f = p - i; f = f * f * (3 - 2 * f);
        Mix(c[i], c[(i + 1) % c.Length], f, out r, out g, out b);
    }

    static byte[] Pick(byte[][] c, double h) { return c[Math.Min(c.Length - 1, (int)(h * c.Length))]; }

    // typing heatmap: how "warm" each key is (0..1). Kept in memory only while the heatmap effect is on; it fades
    // by itself and is never saved or logged.
    static readonly double[] heatVal = new double[160];
    static readonly DateTime[] heatTime = new DateTime[160];
    static readonly object heatLock = new object();
    static double heatFade = 25;                         // seconds for a key to cool to about a third (25 / speed, v1.9.5)

    static void AddHeat(int key)
    {
        if (key < 0 || key >= heatVal.Length) return;
        lock (heatLock)
        {
            DateTime now = DateTime.UtcNow;
            double v = heatVal[key] * Math.Exp(-(now - heatTime[key]).TotalSeconds / heatFade);
            heatVal[key] = Math.Min(1, v + 0.2); heatTime[key] = now; heatAny = true;
        }
    }
    // v1.9.11 (user, privacy: "turning Type heat on showed keys lit from before"): the heat is forgotten as soon as
    // another effect is chosen, so nothing about earlier typing is kept while the effect is off
    static volatile bool heatAny;
    static void ClearHeat() { lock (heatLock) { Array.Clear(heatVal, 0, heatVal.Length); heatAny = false; } }

    /// <summary>Colour of one light for the built-in effect. x, y = grid cell, key = index in the light table.</summary>
    static void EffectColor(Settings s, int x, int y, int key, DateTime now, double t, ref bool heatLeft, out byte r, out byte g, out byte b)
    {
        double sp = s.EffectSpeed, fx = x / (double)(GRID_W - 1);
        switch (s.FxId)
        {
            case FX_GRADIENT:   // colour 1 on the left blending into colour 2 on the right (still)
                Pal(s.Fg, s.Reverse ? 1 - fx : fx, out r, out g, out b); break;
            case FX_AURORA:     // slow soft bands of the two colours drifting across the keyboard
                {
                    double p = 0.5 + 0.5 * Math.Sin(x * 0.35 + t * sp * 0.6 + Math.Sin(y * 0.8 + t * sp * 0.4) * 1.2);
                    double q = 0.3 + 0.7 * (0.5 + 0.5 * Math.Sin(x * 0.21 - t * sp * 0.35 + y * 0.55));
                    Pal(s.Fg, p, out r, out g, out b);
                    r = (byte)(r * q); g = (byte)(g * q); b = (byte)(b * q);
                    break;
                }
            case FX_FIRE:       // flames rising from the bottom row: colour 2 = flame, colour 1 = hot core
                {
                    double flame = 0.5 + 0.25 * Math.Sin(x * 1.3 + t * sp * 5.1) + 0.25 * Math.Sin(x * 0.7 - t * sp * 3.7 + 1.9);
                    double height = 0.3 + 0.65 * flame, up = 1 - y / (double)(GRID_H - 1);          // up: 0 bottom row .. 1 top
                    double heat = Math.Max(0, Math.Min(1, (height - up) * 2.2 + 0.12 * Math.Sin(x * 2.9 + y * 1.7 + t * sp * 9)));
                    Pal(s.FireRamp, heat, out r, out g, out b);         // v1.9.6: black -> last colour ... -> first (core)
                    break;
                }
            case FX_HEATMAP:    // keys you use glow from colour 2 (idle) to colour 1 (hot) and cool down again
                {
                    double h = 0;
                    if (key < heatVal.Length)
                        lock (heatLock) h = heatVal[key] * Math.Exp(-(now - heatTime[key]).TotalSeconds / heatFade);
                    if (h > 0.01) heatLeft = true;
                    Pal(s.HeatRamp, h, out r, out g, out b);              // v1.9.6: idle -> last colour ... -> first (hot)
                    break;
                }
            case FX_AUDIO:      // v1.9.4 sound meter: lights spread from the middle with the left / right loudness
                {
                    double dist = Math.Abs(fx - 0.5) * 2, level = fx < 0.5 ? audioL : audioR;
                    double amt = Math.Max(0, Math.Min(1, (level * 1.05 - dist) * 6));
                    byte br, bg, bb; Pal(s.Fg, dist, out br, out bg, out bb);
                    Mix(BLACK, s.Fg[0], 0.08, out r, out g, out b);                  // a faint glow while it's quiet
                    r = (byte)(r + (br - r) * amt); g = (byte)(g + (bg - g) * amt); b = (byte)(b + (bb - b) * amt);
                    break;
                }
            case FX_EQ:         // v1.9.5 equalizer: one bar per column, bass on the left, treble on the right
                {
                    int col = Math.Max(0, Math.Min(GRID_W - 1, s.Reverse ? GRID_W - 1 - x : x));
                    double lv = specBands[col] * GRID_H, pk = specPeaks[col] * GRID_H;
                    int up = GRID_H - 1 - y;                                                // 0 = bottom row
                    double amt = Math.Max(0, Math.Min(1, lv - up));
                    Pal(s.Fg, up / (double)(GRID_H - 1), out r, out g, out b);   // first colour at the bottom, last at the top
                    byte[] top = s.Fg[s.Fg.Length - 1];
                    if (pk >= 1 && up == (int)Math.Min(GRID_H - 1, pk - 0.5) && amt < 1) { r = top[0]; g = top[1]; b = top[2]; amt = 1; }  // falling peak dot
                    r = (byte)(r * amt); g = (byte)(g * amt); b = (byte)(b * amt);
                    break;
                }
            case FX_BASS:       // v1.9.5 bass pulse: a glow from the middle that grows with the bass
                {
                    double dx = (x - (GRID_W - 1) / 2.0) / (GRID_W / 2.0), dy = (y - (GRID_H - 1) / 2.0) / (GRID_W / 2.0);
                    double dist = Math.Sqrt(dx * dx + dy * dy * 4), rad = 0.15 + specBass * 1.1;
                    double amt = Math.Max(0.06, Math.Max(0, Math.Min(1, (rad - dist) * 3)) * (0.25 + 0.75 * specBass));
                    Pal(s.Fg, Math.Min(1, dist), out r, out g, out b);
                    r = (byte)(r * amt); g = (byte)(g * amt); b = (byte)(b * amt);
                    break;
                }
            case FX_STARRY:     // v1.9.5 starry night: some keys twinkle (colour 1) on a dim sky (colour 2)
                {
                    double h1 = Hash01(key * 7 + 1), h2 = Hash01(key * 13 + 5);
                    bool star = h1 < 0.15 + s.BeamWidth * 1.4;                               // "how many stars"
                    double tw = star ? Math.Pow(Math.Max(0, Math.Sin(t * sp * (0.6 + h2 * 1.4) + h2 * 40)), 6) : 0;
                    Mix(s.Bg, Pick(s.Fg, Hash01(key * 29 + 7)), tw, out r, out g, out b);   // v1.9.6: each star one of the colours
                    double sky = 0.35 + 0.65 * tw;
                    r = (byte)(r * sky); g = (byte)(g * sky); b = (byte)(b * sky);
                    break;
                }
            case FX_RAIN:       // v1.9.5 rain: drops fall down the columns with a fading trail (reverse: they rise)
                {
                    double trail = 1 + s.BeamWidth * 10;                                     // "trail length" in keys
                    double h1 = Hash01(x * 31 + 3), h2 = Hash01(x * 17 + 11);
                    double span = GRID_H + trail + 3 * h2;
                    double pos = ((t * sp * (2.5 + 2 * h1) + h2 * span) % span) - 1;          // head position in rows
                    int row = s.Reverse ? GRID_H - 1 - y : y;
                    double d = pos - row, amt = d >= 0 && d < trail ? Math.Pow(1 - d / trail, 2) : 0;
                    // v1.9.6: each column's drops take one of the colours; the trail fades into the background
                    Mix(s.Bg, Pick(s.Fg, Hash01(x * 53 + 19)), d >= 0 && d < 1 ? 1 : amt * 0.75, out r, out g, out b);
                    break;
                }
            case FX_SPOT:       // v1.9.5 spotlight: a soft spot of colour 1 wanders over colour 2
                {
                    double cx = 0.5 + 0.42 * Math.Sin(t * sp * 0.7), cy = 0.5 + 0.42 * Math.Sin(t * sp * 0.53 + 1.3);
                    double dx = fx - cx, dy = (y / (double)(GRID_H - 1) - cy) * GRID_H / GRID_W;
                    double dist = Math.Sqrt(dx * dx + dy * dy), rad = 0.06 + s.BeamWidth * 0.6;  // "spot size"
                    double amt = Math.Max(0, Math.Min(1, 1 - dist / rad)); amt = amt * amt * (3 - 2 * amt);
                    byte sr, sg, sb; PalLoop(s.Fg, t * sp * 0.04, out sr, out sg, out sb);   // v1.9.6: the spot slowly changes colour
                    Mix(s.Bg, new[] { sr, sg, sb }, amt, out r, out g, out b);
                    break;
                }
            default:
                EffectColorAt(s, fx, t, out r, out g, out b); return;
        }
        r = (byte)(r * s.Brightness); g = (byte)(g * s.Brightness); b = (byte)(b * s.Brightness);
    }

    static double Hash01(int n) { unchecked { uint h = (uint)n * 2654435761u; h ^= h >> 15; h *= 2246822519u; h ^= h >> 13; return (h & 0xFFFF) / 65535.0; } }

    // fx = position 0..1 along the effect direction (keyboard left->right, PC front->back); < 0 = background
    static void EffectColorAt(Settings s, double fx, double t, out byte r, out byte g, out byte b, double beamWidth = -1)
    {
        if (beamWidth <= 0) beamWidth = s.BeamWidth;
        double sp = s.EffectSpeed;
        if (s.Reverse && fx >= 0) fx = 1 - fx;
        switch (s.FxId)
        {
            case FX_BREATHING:
            case FX_BREATHE2:   // v1.9.6: breathing takes turns through the colour list (breathe2 = the old two-colour name)
                {
                    double ph = t * sp * 2.0, p = 0.5 - 0.5 * Math.Cos(ph);
                    byte[] c = s.Fg[Wrap(ph / (2 * Math.PI), s.Fg.Length)];
                    Mix(BLACK, c, p, out r, out g, out b); break;
                }
            case FX_CYCLE:
                if (s.AllColours) Hsv(t * sp * 0.08, out r, out g, out b); else PalLoop(s.Fg, t * sp * 0.08, out r, out g, out b); break;
            case FX_RAINBOW:
                if (s.AllColours) Hsv(fx * 0.9 - t * sp * 0.25, out r, out g, out b); else PalLoop(s.Fg, fx * 0.9 - t * sp * 0.25, out r, out g, out b); break;
            case FX_WAVE:   // the colours flowing across the keyboard (v1.9.6: any number; two look as before)
                PalLoop(s.Fg, (fx * 2.0 - t * sp * 0.5) * 2.0 / s.Fg.Length, out r, out g, out b); break;
            case FX_VISOR:  // a beam sweeping left <-> right over a background
                {
                    double period = 2.4 / sp, ph = (t % (2 * period)) / period;          // 0..2
                    bool back = ph > 1; double pos = back ? 2 - ph : ph;                    // 0..1..0
                    pos = pos * pos * (3 - 2 * pos);                                        // ease at the ends
                    // v1.9.6: the beam takes the next colour on each sweep, over the background
                    byte[] beam = s.Fg[Wrap(t / period, s.Fg.Length)];
                    double amt = fx < 0 ? 0 : Math.Max(0, 1 - Math.Abs(fx - pos) / beamWidth);
                    amt = amt * amt * (3 - 2 * amt);                                        // soft beam edge
                    Mix(s.Bg, beam, amt, out r, out g, out b);
                    break;
                }
            default:       // static
                r = s.Color1[0]; g = s.Color1[1]; b = s.Color1[2]; break;
        }
        r = (byte)(r * s.Brightness); g = (byte)(g * s.Brightness); b = (byte)(b * s.Brightness);
    }

    // ---- v1.6: lock-key lights and battery bars per level ------------------------------------
    [DllImport("user32.dll")] static extern short GetKeyState(int vk);
    // built on first use: KEY_NAMES is declared further down, so a static initialiser here would see it as null
    static int[] lockKeys;
    static int[] LOCK_KEYS { get { return lockKeys ?? (lockKeys = new[] { Array.IndexOf(KEY_NAMES, "CapsLock"), Array.IndexOf(KEY_NAMES, "NumLock"), Array.IndexOf(KEY_NAMES, "ScrollLock") }); } }
    static int lockState = -1;
    /// <summary>Bit 0 = Caps Lock on, 1 = Num Lock, 2 = Scroll Lock (toggle state).</summary>
    static int LockState()
    {
        return ((GetKeyState(0x14) & 1) != 0 ? 1 : 0) | ((GetKeyState(0x90) & 1) != 0 ? 2 : 0) | ((GetKeyState(0x91) & 1) != 0 ? 4 : 0);
    }

    /// <summary>[battery] indicator = levels: the 4 stacked bars show the charge, in the colour set for that many bars
    /// (4 bars above 75 %, 3 above 50 %, 2 above 25 %, else 1 — the keyboard's own steps are unverified). Unlit bars are dark.</summary>
    static int BarsLit(Settings s) { return battery > s.BarSteps[0] ? 4 : battery > s.BarSteps[1] ? 3 : battery > s.BarSteps[2] ? 2 : 1; }

    static void DrawBatteryBars(byte[] keyRgb, Settings s, int n)
    {
        if (s.Indicator == "off")           // v1.9.6 (user): battery bars dark, whatever the lighting shows
        {
            for (int bar = 0; bar < BARS; bar++) { int i = KEY_NAMES.Length + bar; if (i >= n) break; keyRgb[i * 3] = keyRgb[i * 3 + 1] = keyRgb[i * 3 + 2] = 0; }
            return;
        }
        if (s.Indicator == "lighting_levels")   // v1.9.6 (user): the bars keep the lighting's colours, only as many lit as the charge
        {
            if (battery < 0) return;
            int litL = BarsLit(s);
            for (int bar = litL; bar < BARS; bar++) { int i = KEY_NAMES.Length + bar; if (i >= n) break; keyRgb[i * 3] = keyRgb[i * 3 + 1] = keyRgb[i * 3 + 2] = 0; }
            return;
        }
        if (s.Indicator != "levels" || battery < 0) return;
        int lit = BarsLit(s);
        byte[] c = s.BarColors[4 - lit];
        for (int bar = 0; bar < BARS; bar++)
        {
            int i = KEY_NAMES.Length + bar;                // Bar1 (bottom) .. Bar4 (top)
            if (i >= n) break;
            bool on = bar < lit;
            keyRgb[i * 3] = on ? c[0] : (byte)0; keyRgb[i * 3 + 1] = on ? c[1] : (byte)0; keyRgb[i * 3 + 2] = on ? c[2] : (byte)0;
        }
    }

    // battery gauge: "always" -> F1..F10 show the level (green/yellow/red); "low" -> Esc pulses red at/below 'low'
    static bool DrawBatteryGauge(byte[] keyRgb, Settings s, DateTime now)
    {
        int lvl = battery;
        if (lvl < 0 || s.Gauge == "off") return false;
        byte gr, gg, gb;
        if (lvl > 50) { gr = 0; gg = 255; gb = 40; } else if (lvl > s.GaugeLow) { gr = 255; gg = 170; gb = 0; } else { gr = 255; gg = 0; gb = 0; }
        if (s.Gauge == "always")
        {
            int lit = (lvl + 9) / 10;                     // 1..10 keys
            for (int k = 0; k < 10; k++)
            {
                int i = 3 + k;                            // F1 is index 3 in the key table
                if (k < lit) { keyRgb[i * 3] = gr; keyRgb[i * 3 + 1] = gg; keyRgb[i * 3 + 2] = gb; }
                else { keyRgb[i * 3] = 0; keyRgb[i * 3 + 1] = 0; keyRgb[i * 3 + 2] = 0; }
            }
            return false;
        }
        if (lvl <= s.GaugeLow && batteryState != 1)   // v2.0.3 (owner): no low-battery pulse once it is charging
        {
            double p = 0.5 + 0.5 * Math.Sin(now.TimeOfDay.TotalSeconds * 4);
            int i = 2;                                    // Esc
            keyRgb[i * 3] = (byte)(255 * p); keyRgb[i * 3 + 1] = 0; keyRgb[i * 3 + 2] = 0;
            return true;
        }
        return false;
    }
}
