// Claymore II Control bridge — v1.9.18 "new lights": evening dimming (F12), the wheel's level bar on the number row
// (F2), the microphone mute light + mic:toggle (F4), and the layer list the app shows on Lighting › Layers (D4) and
// uses for "Why is my keyboard dark?" (F1). v1.12: the typing-language light (F3).
// Part of the ClaymoreIIBridge class (see ClaymoreIIBridge.cs).

using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;

static partial class ClaymoreIIBridge
{
    // ---- the layers, bottom to top (the order Render draws them) ------------------------------------------------
    // Each key remembers which layer gave it its colour in the last frame, but only while the app asked for LAYERS in
    // the last 5 s (comparing the frame before / after each layer costs a little, so nobody pays for it otherwise).
    // A layer that paints a key in the colour it already had isn't seen as its owner (rare, harmless).
    const byte L_NONE = 0, L_BASE = 1, L_RIPPLE = 2, L_GAUGE = 3, L_BARS = 4, L_FIXED = 5, L_LOCKS = 6, L_LEVEL = 7,
               L_MIC = 8, L_FOCUS = 9, L_LOGO = 10, L_FLASH = 11, L_LANG = 12, L_LOAD = 13;
    static readonly string[] LAYER_IDS = { "none", "base", "ripple", "gauge", "bars", "fixed", "locks", "level", "mic", "focus", "logo", "flash", "lang", "load" };
    static byte[] layerOwner = new byte[0], layerSnap = new byte[0];
    static long layersAskedTicks;
    static bool layerTrack;                              // this frame records owners

    static void LayersBegin(int n)
    {
        layerTrack = DateTime.UtcNow.Ticks - Interlocked.Read(ref layersAskedTicks) < TimeSpan.TicksPerSecond * 5;
        if (!layerTrack) return;
        if (layerOwner.Length != n) layerOwner = new byte[n];
        if (layerSnap.Length != n * 3) layerSnap = new byte[n * 3];
    }
    static void LayerOwn(int i, byte layer) { if (layerTrack && i < layerOwner.Length) layerOwner[i] = layer; }
    static void LayerOwnIf(bool yes, int i, byte layer) { if (yes && i >= 0) LayerOwn(i, layer); }
    static void LayerSnap(byte[] rgb) { if (layerTrack) Buffer.BlockCopy(rgb, 0, layerSnap, 0, Math.Min(rgb.Length, layerSnap.Length)); }
    static void LayerMark(byte[] rgb, byte layer)
    {
        if (!layerTrack) return;
        int n = Math.Min(layerOwner.Length, rgb.Length / 3);
        for (int i = 0; i < n; i++)
        {
            int j = i * 3;
            if (rgb[j] != layerSnap[j] || rgb[j + 1] != layerSnap[j + 1] || rgb[j + 2] != layerSnap[j + 2]) layerOwner[i] = layer;
        }
    }

    /// <summary>LAYERS: which layers are switched on, the evening factor, and the owner of every light in the last
    /// frame (one hex digit per light, keys then bars; 0 = dark / nothing). Asking starts the recording for 5 s, so
    /// the first answer may still have an empty owner list.</summary>
    static string LayersCommand()
    {
        Interlocked.Exchange(ref layersAskedTicks, DateTime.UtcNow.Ticks);
        Wake();
        var s = cfg; var now = DateTime.UtcNow;
        var on = new System.Collections.Generic.List<string>();
        on.Add("base");
        if (s.RippleId != RIPPLE_OFF) on.Add("ripple");
        if (s.Gauge == "always" || s.Gauge == "low") on.Add("gauge");
        if (s.Indicator == "off" || s.Indicator == "levels" || s.Indicator == "lighting_levels") on.Add("bars");
        if (s.Fixed.Count > 0) on.Add("fixed");
        if (s.LocksOn) on.Add("locks");
        if (s.LevelBar) on.Add("level");
        if (s.LoadOn) on.Add("load");
        if (s.MicIdx >= 0) on.Add("mic");
        if (s.LangOn) on.Add("lang");
        if (focusPhase.Length > 0 && now < focusUntil) on.Add("focus");
        if (s.LogoOwn || notifyStyle.Length > 0 || remindStyle.Length > 0) on.Add("logo");
        if (flashTarget.Length > 0) on.Add("flash");
        var sb = new System.Text.StringBuilder("LAYERS on=" + string.Join(",", on.ToArray()));
        sb.Append(" base=" + (s.BaseId == BASE_EFFECT ? "effect:" + s.Effect : s.Base));
        sb.Append(" evening=" + (int)Math.Round(EveningFactor(s) * 100));
        sb.Append(" dongledim=" + (int)Math.Round(DongleFactor(s) * 100));
        sb.Append(" mic=" + micState);
        sb.Append(" lang=" + (langNow.Length > 0 ? langNow : "-"));
        sb.Append(" idle=" + (kbIdlePaused ? 1 : 0));
        sb.Append(" owner=");
        var o = layerOwner;
        if (o.Length == 0) sb.Append('-');
        else foreach (byte b in o) sb.Append("0123456789ABCDEF"[b & 15]);
        return sb.ToString();
    }

    // ---- F12 evening dimming --------------------------------------------------------------------------------------
    // [evening] on / from / to (HH:mm, local time) / level (0..100 % of the normal light). Fades over 10 minutes at
    // both ends. Scales the whole frame (every layer), only while the app draws the lighting (not the stored lights).
    const double EVENING_FADE_MIN = 10;
    static double EveningFactor(Settings s)
    {
        if (!s.EveningOn || s.EveningFrom == s.EveningTo) return 1;
        double m = DateTime.Now.TimeOfDay.TotalMinutes;
        double len = (s.EveningTo - s.EveningFrom + 1440) % 1440;
        double into = (m - s.EveningFrom + 1440) % 1440;
        if (into >= len) return 1;
        double ramp = Math.Min(1, Math.Min(into, len - into) / EVENING_FADE_MIN);
        return 1 - (1 - s.EveningLevel) * ramp;
    }
    /// <summary>v2.0.7 (owner): [dongle] dim: every light the app draws at level % while the keyboard runs on the dongle, in
    /// every profile; full light on the cable. On top of evening dimming.</summary>
    static double DongleFactor(Settings s) { return s.DongleDim && usbKind == "dongle" ? s.DongleLevel : 1; }
    static void ApplyEvening(byte[] rgb, Settings s)
    {
        double k = EveningFactor(s) * DongleFactor(s);
        if (k >= 1) return;
        for (int i = 0; i < rgb.Length; i++) rgb[i] = (byte)(rgb[i] * k);
    }
    /// <summary>"23:00" -> minutes after midnight, or -1.</summary>
    static int ParseClock(string v)
    {
        string[] p = v.Split(':');
        int h, m = 0;
        if (p.Length < 1 || p.Length > 2 || !int.TryParse(p[0].Trim(), out h) || (p.Length == 2 && !int.TryParse(p[1].Trim(), out m))) return -1;
        if (h < 0 || h > 23 || m < 0 || m > 59) return -1;
        return h * 60 + m;
    }

    // ---- F2 wheel level bar ---------------------------------------------------------------------------------------
    // [levelbar] on: turning the numpad wheel in the Volume or Screen brightness mode shows the level on 1..0 for a
    // moment (1.2 s after the last notch). Volume = the Windows master volume of the default output (a number, never
    // sound); brightness = what the bridge last set on the monitor (unknown until the wheel changed it once).
    static readonly string[] NUM_ROW = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "0" };
    static DateTime levelUntil = DateTime.MinValue;
    static volatile string levelMode = "";
    static double monitorLevel = -1;                     // 0..1, set by Brightness()

    static void LevelBarStep(string mode)
    {
        if (!cfg.LevelBar || (mode != "volume" && mode != "brightness")) return;
        levelMode = mode; levelUntil = DateTime.UtcNow.AddSeconds(1.2);
        dirty = true; Wake();
    }

    static bool DrawLevelBar(byte[] rgb, int n, DateTime now)
    {
        string mode = levelMode;
        if (mode.Length == 0) return false;
        if (now > levelUntil) { levelMode = ""; return false; }
        bool muted = false;
        double v = mode == "volume" ? ReadOutputVolume(out muted) : monitorLevel;
        if (v < 0) return true;                          // not known (yet): the lighting stays, frames keep coming
        double lit = Math.Max(0, Math.Min(1, v)) * NUM_ROW.Length;
        for (int k = 0; k < NUM_ROW.Length; k++)
        {
            double part = Math.Max(0, Math.Min(1, lit - k));
            byte r, g, b;
            if (muted) { r = g = b = 90; }
            else if (mode == "brightness") { r = 255; g = 240; b = 200; }
            else { double t = k / 9.0; r = (byte)(t < 0.5 ? 510 * t : 255); g = (byte)(t < 0.5 ? 255 : 255 - 510 * (t - 0.5)); b = 0; }   // green -> yellow -> red
            if (part <= 0) { r = g = b = 14; part = 1; }                 // the empty part of the bar: a faint grey
            Put(rgb, KeyIdx(NUM_ROW[k]), n, (byte)(r * part), (byte)(g * part), (byte)(b * part));
        }
        return true;
    }

    [Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioEndpointVolume
    {
        [PreserveSig] int RegisterControlChangeNotify(IntPtr notify);
        [PreserveSig] int UnregisterControlChangeNotify(IntPtr notify);
        [PreserveSig] int GetChannelCount(out int count);
        [PreserveSig] int SetMasterVolumeLevel(float levelDb, ref Guid context);
        [PreserveSig] int SetMasterVolumeLevelScalar(float level, ref Guid context);
        [PreserveSig] int GetMasterVolumeLevel(out float levelDb);
        [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
        [PreserveSig] int SetChannelVolumeLevel(uint channel, float levelDb, ref Guid context);
        [PreserveSig] int SetChannelVolumeLevelScalar(uint channel, float level, ref Guid context);
        [PreserveSig] int GetChannelVolumeLevel(uint channel, out float levelDb);
        [PreserveSig] int GetChannelVolumeLevelScalar(uint channel, out float level);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid context);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
    }

    /// <summary>The volume control of the default output (dataFlow 0) or microphone (1), or null.</summary>
    static IAudioEndpointVolume EndpointVolume(int dataFlow)
    {
        try
        {
            var en = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
            try
            {
                IMMDevice dev;
                if (en.GetDefaultAudioEndpoint(dataFlow, 0 /* eConsole = Windows' default device */, out dev) != 0 || dev == null) return null;
                try
                {
                    Guid iid = typeof(IAudioEndpointVolume).GUID; object o;
                    return dev.Activate(ref iid, 23, IntPtr.Zero, out o) == 0 ? (IAudioEndpointVolume)o : null;
                }
                finally { Marshal.ReleaseComObject(dev); }
            }
            finally { Marshal.ReleaseComObject(en); }
        }
        catch { return null; }
    }

    static IAudioEndpointVolume outVolume;
    static DateTime outVolumeAt = DateTime.MinValue;
    /// <summary>Master volume 0..1 of the default output (looked up again every 3 s), -1 = none.</summary>
    static double ReadOutputVolume(out bool muted)
    {
        muted = false;
        var now = DateTime.UtcNow;
        try
        {
            if (outVolume == null || (now - outVolumeAt).TotalSeconds > 3)
            {
                outVolumeAt = now;
                if (outVolume != null) { Marshal.ReleaseComObject(outVolume); outVolume = null; }
                outVolume = EndpointVolume(0);
            }
            if (outVolume == null) return -1;
            float v; bool m;
            if (outVolume.GetMasterVolumeLevelScalar(out v) != 0) return -1;
            if (outVolume.GetMute(out m) == 0) muted = m;
            return v;
        }
        catch { outVolume = null; return -1; }
    }

    // ---- F4 microphone mute light + mic:toggle -------------------------------------------------------------------
    // [mic] key = a key of the key table (or none), color, toggle = true: that key also turns the mute on / off.
    // Reads only the default microphone's mute flag (never sound); the worker asks once a second while a key is set.
    // "mic:toggle | mute | unmute" (and the Macros list's "media:micmute") work as a job on any key.
    static volatile int micState = -1;                   // 1 muted, 0 not muted, -1 unknown / no microphone / off
    static IAudioEndpointVolume micVolume;
    static DateTime micReadAt = DateTime.MinValue, micDeviceAt = DateTime.MinValue;

    /// <summary>Called by the worker loop: re-reads the mute flag once a second; a change redraws.</summary>
    static void PollMic(DateTime now)
    {
        if (cfg.MicIdx < 0)
        {
            if (micVolume != null) { try { Marshal.ReleaseComObject(micVolume); } catch { } micVolume = null; }
            micState = -1; return;
        }
        if ((now - micReadAt).TotalSeconds < 1) return;
        micReadAt = now;
        int st = -1;
        try
        {
            if (micVolume == null || (now - micDeviceAt).TotalSeconds > 5)
            {
                micDeviceAt = now;
                if (micVolume != null) { Marshal.ReleaseComObject(micVolume); micVolume = null; }
                micVolume = EndpointVolume(1);
            }
            bool m;
            if (micVolume != null && micVolume.GetMute(out m) == 0) st = m ? 1 : 0;
        }
        catch { micVolume = null; }
        if (st != micState) { micState = st; dirty = true; }
    }

    static void MicAction(string arg)
    {
        arg = arg.Trim().ToLowerInvariant();
        var v = EndpointVolume(1);
        if (v == null) { Log("Microphone: no default microphone"); return; }
        try
        {
            bool m; if (v.GetMute(out m) != 0) return;
            bool want = arg == "mute" ? true : arg == "unmute" ? false : !m;
            Guid ctx = Guid.Empty;
            if (want != m && v.SetMute(want, ref ctx) == 0) { micState = want ? 1 : 0; micReadAt = DateTime.UtcNow; dirty = true; Wake(); }
        }
        catch (Exception e) { Log("Microphone mute failed: " + e.Message); }
        finally { Marshal.ReleaseComObject(v); }
    }

    static bool DrawMic(byte[] rgb, Settings s, int n)
    {
        if (s.MicIdx < 0 || micState != 1) return false;
        Put(rgb, s.MicIdx, n, s.MicColor[0], s.MicColor[1], s.MicColor[2]);
        return false;
    }

    // ---- v1.12 F3 typing-language light ---------------------------------------------------------------------------
    // [langlight] on, target = logo | a key name, then one line per input language: <culture name> = RRGGBB
    // (tr-TR = FF2020; a bare "tr" matches every tr-*). Reads only the keyboard-layout id of the program in front
    // (GetKeyboardLayout of its thread), never what is typed. Checked about once a second, and every loop round
    // (250 ms) for 1.5 s after a key is let go - Win + Space / Alt + Shift switch the language with a key press.
    // Drawn above the mic light and the logo's own look; a notification on the logo still wins (target = logo).
    static volatile string langNow = "";                 // culture name of the language in front, "" = unknown / off
    static IntPtr langHkl = IntPtr.Zero;
    static DateTime langReadAt = DateTime.MinValue;
    static long langCheckUntil;                          // UTC ticks: check every round until then

    [DllImport("user32.dll")] static extern IntPtr GetKeyboardLayout(uint thread);

    /// <summary>Called by the key hook on every key-up (cheap: one tick write + Wake).</summary>
    static void LangKeyUp()
    {
        if (!cfg.LangOn) return;
        Interlocked.Exchange(ref langCheckUntil, DateTime.UtcNow.AddSeconds(1.5).Ticks);
        Wake();
    }
    static bool LangChecking { get { return DateTime.UtcNow.Ticks < Interlocked.Read(ref langCheckUntil); } }

    static void PollLang(DateTime now)
    {
        if (!cfg.LangOn) { if (langNow.Length > 0) { langNow = ""; langHkl = IntPtr.Zero; } return; }
        if (!LangChecking && (now - langReadAt).TotalMilliseconds < 900) return;
        langReadAt = now;
        IntPtr hkl = IntPtr.Zero;
        try
        {
            IntPtr w = GetForegroundWindow(); uint pid;
            if (w != IntPtr.Zero) { uint tid = GetWindowThreadProcessId(w, out pid); if (tid != 0) hkl = GetKeyboardLayout(tid); }
        }
        catch { }
        if (hkl == IntPtr.Zero || (hkl == langHkl && langNow.Length > 0)) return;   // nothing in front (lock screen): keep the last
        langHkl = hkl;
        int id = (int)((long)hkl & 0xFFFF);
        string name;
        try { name = new CultureInfo(id).Name; } catch { name = id.ToString("X4"); }
        if (name != langNow) { langNow = name; dirty = true; Wake(); }
    }

    static byte[] LangColor(Settings s, string name)
    {
        if (name.Length == 0) return null;
        byte[] c;
        if (s.LangColors.TryGetValue(name, out c)) return c;
        int dash = name.IndexOf('-');
        return dash > 0 && s.LangColors.TryGetValue(name.Substring(0, dash), out c) ? c : null;
    }

    static void DrawLang(byte[] rgb, Settings s, int n)
    {
        if (!s.LangOn) return;
        byte[] c = LangColor(s, langNow);
        if (c == null) return;
        if (s.LangTarget == "logo")
        {
            if (notifyStyle.Length > 0 || remindStyle.Length > 0) return;   // the notification light wins
            int l = KeyIdx("LogoLeft"), r = KeyIdx("LogoRight");
            Put(rgb, l, n, c[0], c[1], c[2]); Put(rgb, r, n, c[0], c[1], c[2]);
            LayerOwnIf(true, l, L_LANG); LayerOwnIf(true, r, L_LANG);
        }
        else if (s.LangIdx >= 0) { Put(rgb, s.LangIdx, n, c[0], c[1], c[2]); LayerOwnIf(true, s.LangIdx, L_LANG); }
    }

    // ---- F1 how lit the keyboard is (STATUS lit=) ----------------------------------------------------------------
    /// <summary>Average of each light's brightest channel in the last frame we sent, 0..100; -1 = nothing sent yet.</summary>
    static int LitPercent()
    {
        var f = lastFrame;
        if (f == null || f.Length < 3) return -1;
        long sum = 0; int n = f.Length / 3;
        for (int i = 0; i < n; i++) sum += Math.Max(f[i * 3], Math.Max(f[i * 3 + 1], f[i * 3 + 2]));
        return (int)(sum * 100 / (255L * n));
    }

    /// <summary>[evening] / [levelbar] / [loadbar] / [mic] / [langlight] (main settings only). True when the line was one of them.</summary>
    static bool ParseNewLights(Settings s, string section, string k, string v)
    {
        bool on = v.Equals("true", StringComparison.OrdinalIgnoreCase) || v == "1";
        if (section == "dongle")
        {
            double dl;
            if (k == "dim") s.DongleDim = on;
            else if (k == "level" && Fin(v, out dl)) s.DongleLevel = Math.Max(5, Math.Min(100, dl)) / 100.0;
            return true;
        }
        if (section == "evening")
        {
            double d;
            if (k == "on") s.EveningOn = on;
            else if (k == "from") { int t = ParseClock(v); if (t >= 0) s.EveningFrom = t; }
            else if (k == "to") { int t = ParseClock(v); if (t >= 0) s.EveningTo = t; }
            else if (k == "level" && Fin(v, out d)) s.EveningLevel = Math.Max(0, Math.Min(100, d)) / 100.0;
            return true;
        }
        if (section == "levelbar") { if (k == "on") s.LevelBar = on; return true; }
        if (section == "loadbar")                        // v1.22 (Bridge.Load.cs)
        {
            string lv = v.ToLowerInvariant();
            if (k == "on") s.LoadOn = on;
            else if (k == "source" && (lv == "cpu" || lv == "ram")) s.LoadSource = lv;
            else if (k == "row" && (lv == "numrow" || lv == "frow")) s.LoadRow = lv;
            return true;
        }
        if (section == "langlight")
        {
            if (k == "on") s.LangOn = on;
            else if (k == "target")
            {
                string name = v.Equals("logo", StringComparison.OrdinalIgnoreCase) ? null : KeyNameOf(v);
                s.LangTarget = name ?? "logo"; s.LangIdx = name == null ? -1 : KeyIdx(name);
            }
            else { byte[] c = Hex(v, null); if (c != null && k.Length >= 2 && k.Length <= 16) s.LangColors[k] = c; }
            return true;
        }
        if (section == "mic")
        {
            if (k == "key") { string name = v.Length == 0 || v.Equals("none", StringComparison.OrdinalIgnoreCase) ? null : KeyNameOf(v); s.MicKey = name ?? "none"; s.MicIdx = name == null ? -1 : KeyIdx(name); }
            else if (k == "color") s.MicColor = Hex(v, s.MicColor);
            else if (k == "toggle") s.MicToggle = on;
            return true;
        }
        return false;
    }
}
