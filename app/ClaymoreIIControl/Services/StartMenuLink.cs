using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

namespace ClaymoreIIControl.Services;

/// <summary>v1.9.5: Windows ties a notification to an unpackaged app only through a Start-menu shortcut that carries the
/// app's id (System.AppUserModel.ID). Without it, clicking the notification makes Windows look for the app in the
/// Microsoft Store. This finds the shortcut to this exe (per-user or all-users Start menu) and gives it the id; when
/// there is none (portable copy) it makes a per-user one. No admin (an all-users shortcut that can't be written is skipped).</summary>
static class StartMenuLink
{
    public static void Ensure(string aumid, string exe)
    {
        try
        {
            var dirs = new[] { Environment.GetFolderPath(Environment.SpecialFolder.Programs), Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms) };
            bool found = false;
            foreach (var dir in dirs.Where(Directory.Exists))
                foreach (var lnk in Directory.EnumerateFiles(dir, "*.lnk", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true }))
                {
                    var (target, id) = Read(lnk);
                    if (string.IsNullOrWhiteSpace(target)) continue;     // URL / shell-item links have no file path
                    try { target = Path.GetFullPath(target); } catch { continue; }
                    if (!string.Equals(target,Path.GetFullPath(exe), StringComparison.OrdinalIgnoreCase)) continue;
                    found = true;
                    if (id != aumid) try { Write(lnk, exe, aumid); } catch { }
                }
            if (!found) Write(Path.Combine(dirs[0], "Claymore II Control.lnk"), exe, aumid);
        }
        catch (Exception ex) { AppLog.Write("Start menu shortcut: " + ex.Message); }
    }

    static (string? Target, string? Id) Read(string lnk)
    {
        var link = (IShellLinkW)new CShellLink();
        try
        {
            ((IPersistFile)link).Load(lnk, 0);
            var sb = new System.Text.StringBuilder(520);
            link.GetPath(sb, sb.Capacity, IntPtr.Zero, 0);
            var store = (IPropertyStore)link;
            var key = AumidKey;
            store.GetValue(ref key, out var pv);
            string? id = pv.vt == 31 ? Marshal.PtrToStringUni(pv.p) : null;
            PropVariantClear(ref pv);
            return (sb.ToString(), id);
        }
        catch { return (null, null); }
        finally { Marshal.ReleaseComObject(link); }
    }

    static void Write(string lnk, string exe, string aumid)
    {
        var link = (IShellLinkW)new CShellLink();
        try
        {
            if (File.Exists(lnk)) ((IPersistFile)link).Load(lnk, 2);
            else { link.SetPath(exe); link.SetWorkingDirectory(Path.GetDirectoryName(exe)!); }
            var store = (IPropertyStore)link;
            var key = AumidKey;
            var pv = new PropVariant { vt = 31, p = Marshal.StringToCoTaskMemUni(aumid) };
            store.SetValue(ref key, ref pv);
            store.Commit();
            PropVariantClear(ref pv);
            ((IPersistFile)link).Save(lnk, true);
        }
        finally { Marshal.ReleaseComObject(link); }
    }

    static PropertyKey AumidKey => new() { fmtid = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), pid = 5 };

    [StructLayout(LayoutKind.Sequential, Pack = 4)] struct PropertyKey { public Guid fmtid; public uint pid; }
    [StructLayout(LayoutKind.Sequential)] struct PropVariant { public ushort vt; public ushort r1, r2, r3; public IntPtr p; public IntPtr p2; }
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref PropVariant pv);

    [ComImport, Guid("00021401-0000-0000-C000-000000000046")] class CShellLink { }

    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
    interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder pszFile, int cch, IntPtr pfd, uint fFlags);
        void GetIDList(out IntPtr ppidl);
        void SetIDList(IntPtr pidl);
        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder pszName, int cch);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string pszName);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder pszDir, int cch);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string pszDir);
        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder pszArgs, int cch);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string pszArgs);
        void GetHotkey(out short pwHotkey);
        void SetHotkey(short wHotkey);
        void GetShowCmd(out int piShowCmd);
        void SetShowCmd(int iShowCmd);
        void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder pszIconPath, int cch, out int piIcon);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string pszIconPath, int iIcon);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string pszPathRel, uint dwReserved);
        void Resolve(IntPtr hwnd, uint fFlags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string pszFile);
    }

    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99")]
    interface IPropertyStore
    {
        void GetCount(out uint cProps);
        void GetAt(uint iProp, out PropertyKey pkey);
        void GetValue(ref PropertyKey key, out PropVariant pv);
        void SetValue(ref PropertyKey key, ref PropVariant pv);
        void Commit();
    }
}
