// Part of the ClaymoreIIBridge class (see ClaymoreIIBridge.cs).
// v2.0.1 (owner's laptop): typing on ANOTHER keyboard (a laptop's own) made key ripples and Type heat on the Claymore,
// because the low-level key hook can't tell keyboards apart. Raw Input can: every press comes with the device it came
// from. The hook keeps doing everything it did (macros and key changes work on every keyboard); only its ripple / heat
// for a press waits RAW_DELAY_MS, and is dropped when Raw Input reports the same key from a keyboard that is not a
// Claymore. Any failure (no Raw Input, no Claymore keyboard in the device list, a late message) falls back to the old
// behaviour: the press lights up. [input] claymore_only = 1 (default) / 0. No admin rights (desktop User32 calls).
// Unverified on the keyboard: which HID paths the Claymore's keys come from (cable / dongle / numpad), the timing.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

static partial class ClaymoreIIBridge
{
    const int RAW_DELAY_MS = 50, RAW_MATCH_MS = 150;
    static RawSink rawSink;
    static volatile bool rawReady;                       // registered and a Claymore keyboard is in the device list
    static readonly object rawLock = new object();
    static readonly List<long[]> rawPending = new List<long[]>();    // hook presses waiting: { scan, ticks, id }
    static readonly List<long[]> rawForeign = new List<long[]>();    // other keyboards' presses seen first: { scan, ticks }
    static long rawSeq;
    static readonly Dictionary<IntPtr, bool> rawIsClaymore = new Dictionary<IntPtr, bool>();   // sink thread only
    static readonly IntPtr rawBuf = Marshal.AllocHGlobal(64);
    // v2.0.3 (review M2): keys held on each keyboard (sink thread only), so a key's repeats while held never count as
    // new presses, and its release ends anything still remembered for it
    static readonly HashSet<long> rawHeld = new HashSet<long>();

    /// <summary>A first press the hook saw, with ripples and / or heat on: lights up now, or after RAW_DELAY_MS unless
    /// another keyboard turns out to have sent it.</summary>
    static void ReactiveKey(int scan, bool ripple, bool heat)
    {
        if (!rawReady || !cfg.ClaymoreOnly) { ApplyReactive(scan, ripple, heat); return; }
        long now = DateTime.UtcNow.Ticks, id;
        lock (rawLock)
        {
            PruneRaw(now);
            for (int i = 0; i < rawForeign.Count; i++)
                if (rawForeign[i][0] == scan) { rawForeign.RemoveAt(i); return; }      // another keyboard's press came first
            id = ++rawSeq;
            rawPending.Add(new long[] { scan, now, id, ripple ? 1 : 0, heat ? 1 : 0 });
            // v2.0.4 (Neon review #7): one timer for all waiting presses instead of a sleeping pool thread per key; it is
            // armed by the first one, RawDue arms it again for the rest
            if (rawPending.Count == 1) rawTimer.Change(RAW_DELAY_MS, Timeout.Infinite);
        }
    }

    static readonly System.Threading.Timer rawTimer = new System.Threading.Timer(_ => RawDue(), null, Timeout.Infinite, Timeout.Infinite);

    /// <summary>Lights up every waiting press older than RAW_DELAY_MS (no other keyboard claimed it), then waits for
    /// the next one.</summary>
    static void RawDue()
    {
        var due = new List<long[]>();
        long next = -1;
        lock (rawLock)
        {
            long now = DateTime.UtcNow.Ticks, wait = TimeSpan.TicksPerMillisecond * RAW_DELAY_MS;
            for (int i = 0; i < rawPending.Count; i++)
            {
                long age = now - rawPending[i][1];
                if (age >= wait || age < 0) { due.Add(rawPending[i]); rawPending.RemoveAt(i--); }
                else { long left = wait - age; if (next < 0 || left < next) next = left; }
            }
            if (next >= 0) rawTimer.Change(Math.Max(1, (int)(next / TimeSpan.TicksPerMillisecond) + 1), Timeout.Infinite);
        }
        foreach (var e in due) ApplyReactive((int)e[0], e[3] != 0, e[4] != 0);
    }

    static void ApplyReactive(int scan, bool ripple, bool heat)
    {
        if (ripple) AddRipple(scan);
        if (heat) AddHeat(KeyIndex(scan));
        if (ripple || heat) { dirty = true; if (!loopAnimating) Wake(); }
    }

    /// <summary>v2.0.3 (review M2): Raw Input saw the Claymore send this key: the hook's waiting press of it lights up
    /// now (so a press on another keyboard right after can't take it), and a remembered press of the same key from
    /// another keyboard is forgotten.</summary>
    static void ClaymorePress(int scan)
    {
        long[] hit = null;
        lock (rawLock)
        {
            for (int i = 0; i < rawPending.Count; i++)
                if (rawPending[i][0] == scan) { hit = rawPending[i]; rawPending.RemoveAt(i); break; }
            rawForeign.RemoveAll(e => e[0] == scan);
        }
        if (hit != null) ApplyReactive(scan, hit[3] != 0, hit[4] != 0);
    }

    /// <summary>A press from a keyboard that isn't a Claymore: drops the hook's waiting press of that key, or is
    /// remembered for a moment in case the hook's press comes later.</summary>
    static void ForeignPress(int scan)
    {
        long now = DateTime.UtcNow.Ticks;
        lock (rawLock)
        {
            PruneRaw(now);
            for (int i = 0; i < rawPending.Count; i++)
                if (rawPending[i][0] == scan) { rawPending.RemoveAt(i); return; }
            rawForeign.Add(new long[] { scan, now });
        }
    }

    static void PruneRaw(long now)
    {
        long max = RAW_MATCH_MS * TimeSpan.TicksPerMillisecond;
        rawForeign.RemoveAll(e => now - e[1] > max);
        if (rawForeign.Count > 32) rawForeign.RemoveRange(0, rawForeign.Count - 32);
        if (rawPending.Count > 64) rawPending.RemoveRange(0, rawPending.Count - 64);
    }

    // ---- Raw Input --------------------------------------------------------------------------------------------
    [StructLayout(LayoutKind.Sequential)]
    struct RAWINPUTDEVICE { public ushort UsagePage, Usage; public int Flags; public IntPtr Target; }
    [DllImport("user32.dll", SetLastError = true)] static extern bool RegisterRawInputDevices(RAWINPUTDEVICE[] devices, int count, int size);
    [DllImport("user32.dll")] static extern int GetRawInputData(IntPtr hRawInput, int command, IntPtr data, ref int size, int headerSize);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetRawInputDeviceInfoW")]
    static extern int GetRawInputDeviceInfo(IntPtr device, int command, StringBuilder data, ref int size);
    [DllImport("user32.dll")] static extern int GetRawInputDeviceList(IntPtr list, ref int count, int size);

    const int RID_INPUT = 0x10000003, RIDI_DEVICENAME = 0x20000007, RIM_TYPEKEYBOARD = 1, HEADER = 24;   // x64 layout

    /// <summary>On the main thread (it has a message loop), before Application.Run. Never in the sandbox.</summary>
    static void StartRawInput()
    {
        try
        {
            rawSink = new RawSink();
            var d = new[] { new RAWINPUTDEVICE { UsagePage = 0x01, Usage = 0x06, Flags = 0x100 | 0x2000, Target = rawSink.Handle } };   // keyboards, INPUTSINK | DEVNOTIFY
            if (!RegisterRawInputDevices(d, 1, Marshal.SizeOf(typeof(RAWINPUTDEVICE))))
            { Log("Raw input unavailable (other keyboards also make ripples): " + Marshal.GetLastWin32Error()); return; }
            RawDevicesChanged();
        }
        catch (Exception e) { Log("Raw input unavailable: " + e.Message); }
    }

    /// <summary>Is a Claymore keyboard in Windows' raw device list? (also after plugging in / out)</summary>
    static void RawDevicesChanged()
    {
        rawIsClaymore.Clear();
        int count = 0, size = IntPtr.Size * 2;
        bool found = false;
        if (GetRawInputDeviceList(IntPtr.Zero, ref count, size) == 0 && count > 0)
        {
            IntPtr list = Marshal.AllocHGlobal(size * count);
            try
            {
                int n = GetRawInputDeviceList(list, ref count, size);
                for (int i = 0; i < n && !found; i++)
                {
                    IntPtr dev = Marshal.ReadIntPtr(list, i * size);
                    int type = Marshal.ReadInt32(list, i * size + IntPtr.Size);
                    if (type == RIM_TYPEKEYBOARD && IsClaymoreDevice(dev)) found = true;
                }
            }
            finally { Marshal.FreeHGlobal(list); }
        }
        if (found != rawReady) Log(found ? "Raw input: Claymore keyboard found (only its keys make ripples / heat)" : "Raw input: no Claymore keyboard in the device list (every keyboard makes ripples / heat)");
        rawReady = found;
    }

    static bool IsClaymoreDevice(IntPtr dev)
    {
        bool yes;
        if (rawIsClaymore.TryGetValue(dev, out yes)) return yes;
        int chars = 0;
        GetRawInputDeviceInfo(dev, RIDI_DEVICENAME, null, ref chars);
        if (chars <= 0 || chars > 1024) return false;                 // not cached: tried again next time
        var sb = new StringBuilder(chars + 1);
        if (GetRawInputDeviceInfo(dev, RIDI_DEVICENAME, sb, ref chars) <= 0) return false;
        string name = sb.ToString().ToUpperInvariant();
        yes = name.Contains("VID_0B05&PID_1934") || name.Contains("VID_0B05&PID_196B");
        rawIsClaymore[dev] = yes;
        return yes;
    }

    /// <summary>WM_INPUT: a key press from a keyboard that isn't a Claymore cancels the hook's ripple / heat for it.</summary>
    static void RawInputMessage(IntPtr hRaw)
    {
        int size = 64;
        if (GetRawInputData(hRaw, RID_INPUT, rawBuf, ref size, HEADER) <= 0) return;
        if (Marshal.ReadInt32(rawBuf, 0) != RIM_TYPEKEYBOARD) return;
        IntPtr dev = Marshal.ReadIntPtr(rawBuf, 8);
        if (dev == IntPtr.Zero) return;                                  // injected / unknown: not another keyboard
        int make = (ushort)Marshal.ReadInt16(rawBuf, HEADER), flags = (ushort)Marshal.ReadInt16(rawBuf, HEADER + 2);
        int vk = (ushort)Marshal.ReadInt16(rawBuf, HEADER + 6);
        if (vk == 0xFF || make == 0xFF) return;                          // a fake shift, an overrun
        if (!rawReady || !cfg.ClaymoreOnly) { rawHeld.Clear(); return; }
        // the same scan code the hook uses
        int scan = make | ((flags & 2) != 0 ? 0x100 : 0);
        if (vk == 0x13) scan = 0x45; else if (vk == 0x90) scan = 0x145; else if (vk == 0x2C) scan = 0x137;
        bool claymore = IsClaymoreDevice(dev);
        long key = dev.ToInt64() * 4096 + scan;
        if ((flags & 1) != 0)                                              // v2.0.3 (M2): a release
        {
            rawHeld.Remove(key);
            if (!claymore) lock (rawLock) rawForeign.RemoveAll(e => e[0] == scan);
            return;
        }
        if (!rawHeld.Add(key)) return;                                     // the keyboard's repeat of a held key
        if (rawHeld.Count > 64) rawHeld.Clear();                           // lost releases (sleep, unplug): start over
        if (claymore) ClaymorePress(scan); else ForeignPress(scan);
    }

    /// <summary>A message-only window for WM_INPUT (background delivery) and device changes.</summary>
    class RawSink : NativeWindow
    {
        public RawSink() { CreateHandle(new CreateParams { Parent = (IntPtr)(-3) }); }     // HWND_MESSAGE
        protected override void WndProc(ref Message m)
        {
            try
            {
                if (m.Msg == 0x00FF) RawInputMessage(m.LParam);              // WM_INPUT
                else if (m.Msg == 0x00FE) RawDevicesChanged();               // WM_INPUT_DEVICE_CHANGE
            }
            catch (Exception e) { Log("Raw input: " + e.Message); }
            base.WndProc(ref m);
        }
    }
}
