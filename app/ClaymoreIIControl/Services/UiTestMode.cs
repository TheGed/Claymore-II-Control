using System.IO;
using System.Runtime.InteropServices;

namespace ClaymoreIIControl.Services;

/// <summary>v1.9.10 "--uitest" (tools/uitest.ps1, user 2026-11-25: "the test must not affect my use of the PC or the
/// keyboard"). The test starts the app with its own data folder (CLAYMORE_DATA) and the sandbox bridge's port
/// (CLAYMORE_PORT). In this mode the app runs next to the user's own copy (another single-instance name), shows no
/// tray icon, starts / watches no bridge, changes no sign-in entries, plays no sound, shows no notification, looks for
/// no updates, skips the first-run window and the tour, and none of its windows ever shows on the screen or takes the
/// front: every top-level window of the UI thread is cloaked (DWM: drawn nowhere, still there for UI Automation) and
/// refused activation (v2.0.0: the cloak doesn't hold for drop-downs; the real guard is uitest.ps1's own desktop). File dialogs are not opened: the path comes from "uitest-file.txt" in the data folder.</summary>
public static class UiTestMode
{
    public static bool On { get; private set; }

    const int WH_CBT = 5, HCBT_ACTIVATE = 5, HCBT_CREATEWND = 3, DWMWA_CLOAK = 13, GWL_STYLE = -16;
    const long WS_CHILD = 0x40000000;
    delegate IntPtr CbtProc(int code, IntPtr wParam, IntPtr lParam);
    static CbtProc? _proc;        // kept alive for the hook
    [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int id, CbtProc fn, IntPtr mod, uint thread);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, IntPtr l);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern IntPtr GetWindowLongPtr(IntPtr h, int i);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int value, int size);

    /// <summary>Called first thing at start (UI thread), only with "--uitest".</summary>
    public static void Start()
    {
        On = true;
        _proc = Cbt;
        // a hook for this thread only: no DLL, nothing outside this process is touched
        SetWindowsHookEx(WH_CBT, _proc, IntPtr.Zero, GetCurrentThreadId());
    }

    static IntPtr Cbt(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code == HCBT_ACTIVATE) return 1;                 // never activated: the user's window keeps the front
        if (code == HCBT_CREATEWND && (GetWindowLongPtr(wParam, GWL_STYLE).ToInt64() & WS_CHILD) == 0)
        {
            int on = 1;                                       // top-level (windows, dialogs, menus, drop-downs): cloaked
            DwmSetWindowAttribute(wParam, DWMWA_CLOAK, ref on, 4);
        }
        return CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
    }

    /// <summary>Shows a file dialog, or in test mode takes the path the test left in uitest-file.txt (none = cancelled).</summary>
    public static bool ShowDialog(Microsoft.Win32.FileDialog d, System.Windows.Window? owner)
    {
        if (!On) return owner is null ? d.ShowDialog() == true : d.ShowDialog(owner) == true;
        string f = Path.Combine(Path.GetDirectoryName(AppSettings.BridgeIniPath())!, "uitest-file.txt");
        try
        {
            if (!File.Exists(f)) return false;
            string path = File.ReadAllText(f).Trim(); File.Delete(f);
            if (path.Length == 0) return false;
            d.FileName = path; return true;
        }
        catch { return false; }
    }
}
