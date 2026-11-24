using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace ClaymoreIIControl.Services;

/// <summary>v1.9.8 "Lock me in": tells the app which program comes to the front (EVENT_SYSTEM_FOREGROUND, out-of-context,
/// per-user, no admin). Must be created on the UI thread (the hook's events arrive through its message loop).</summary>
sealed class ForegroundWatch : IDisposable
{
    delegate void WinEventProc(IntPtr hook, uint ev, IntPtr hwnd, int obj, int child, uint thread, uint time);
    [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, WinEventProc proc, uint pid, uint tid, uint flags);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr h, int flags, StringBuilder name, ref int size);

    const uint EVENT_SYSTEM_FOREGROUND = 3, WINEVENT_OUTOFCONTEXT = 0;
    readonly WinEventProc _proc;          // kept alive: the hook calls it
    IntPtr _hook;

    /// <summary>The window and its program's file name (e.g. "msedge.exe"; "" when it can't be read).</summary>
    public event Action<IntPtr, string>? Changed;

    public ForegroundWatch()
    {
        _proc = (_, _, hwnd, _, _, _, _) => { if (hwnd != IntPtr.Zero) Changed?.Invoke(hwnd, ExeOf(hwnd)); };
        _hook = SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND, IntPtr.Zero, _proc, 0, 0, WINEVENT_OUTOFCONTEXT);
    }

    public static string ExeOf(IntPtr hwnd)
    {
        GetWindowThreadProcessId(hwnd, out uint pid);
        if (pid == 0) return "";
        IntPtr h = OpenProcess(0x1000 /* QUERY_LIMITED_INFORMATION */, false, pid);
        if (h == IntPtr.Zero) return "";
        try
        {
            var sb = new StringBuilder(1024); int n = sb.Capacity;
            return QueryFullProcessImageName(h, 0, sb, ref n) ? System.IO.Path.GetFileName(sb.ToString()) : "";
        }
        finally { CloseHandle(h); }
    }

    /// <summary>Brings a window back to the front (works while this app's own window is in front, e.g. the banner).</summary>
    public static bool Bring(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero || !IsWindow(hwnd)) return false;
        if (IsIconic(hwnd)) ShowWindow(hwnd, 9 /* SW_RESTORE */);
        return SetForegroundWindow(hwnd);
    }

    public static bool Alive(IntPtr hwnd) => hwnd != IntPtr.Zero && IsWindow(hwnd);

    /// <summary>Programs with a visible main window now (for "Add a program"), file name + window title.</summary>
    public static List<(string Exe, string Title)> Running()
    {
        var list = new List<(string, string)>();
        foreach (var p in Process.GetProcesses())
        {
            try
            {
                if (p.MainWindowHandle == IntPtr.Zero || string.IsNullOrWhiteSpace(p.MainWindowTitle)) continue;
                string exe = ExeOf(p.MainWindowHandle);
                if (exe.Length > 0 && !list.Exists(x => x.Item1.Equals(exe, StringComparison.OrdinalIgnoreCase))) list.Add((exe, p.MainWindowTitle));
            }
            catch { }
            finally { p.Dispose(); }
        }
        return list.OrderBy(x => x.Item1, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public void Dispose()
    {
        if (_hook != IntPtr.Zero) { UnhookWinEvent(_hook); _hook = IntPtr.Zero; }
    }
}
