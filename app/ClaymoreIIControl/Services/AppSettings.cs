using System.IO;
using System.Text.Json;

namespace ClaymoreIIControl.Services;

/// <summary>App-only preferences (not used by the bridge), stored in %LOCALAPPDATA%\ClaymoreIIControl\app.json.</summary>
public sealed class AppSettings
{
    public bool CloseToTray { get; set; }
    public bool AskedCloseBehaviour { get; set; }
    public bool FirstRunDone { get; set; }
    /// <summary>Last applied lighting profile (shown in the Lighting page and tray).</summary>
    public string? ActiveProfile { get; set; }
    /// <summary>Recently picked colours (hex RRGGBB, newest first).</summary>
    public List<string> RecentColors { get; set; } = new();
    /// <summary>Ripple mode to restore when ripples are switched back on from the tray.</summary>
    public string LastRippleMode { get; set; } = "auto";
    /// <summary>Colour last used for painting fixed key colours (hex RRGGBB).</summary>
    public string PaintColor { get; set; } = "FF0000";
    /// <summary>OpenRGB.exe chosen by the user (null = detect automatically).</summary>
    public string? OpenRgbPath { get; set; }
    /// <summary>OpenRGB profile to start with: null = same as the OpenRGB sign-in task, "" = none.</summary>
    public string? OpenRgbProfile { get; set; }

    // ---- appearance (v1.6, Settings → Appearance) ----
    /// <summary>windows | graphite | midnight | ember | aurora | paper | mono</summary>
    public string Theme { get; set; } = "windows";
    /// <summary>theme | windows | lighting</summary>
    string _accent = "theme";
    /// <summary>theme | windows ("lighting" from v1.6–1.8 is read as theme)</summary>
    public string Accent { get => _accent; set => _accent = value == "windows" ? "windows" : "theme"; }
    /// <summary>side | top (where the page list sits)</summary>
    public string Nav { get; set; } = "side";
    /// <summary>underline | pills | segmented</summary>
    public string TabStyle { get; set; } = "underline";
    /// <summary>glow | 3d | 3dsoft | real | fill | outline | minimal (keyboard map; 3d/3dsoft v1.9.2)</summary>
    public string KeyStyle { get; set; } = "glow";
    /// <summary>v1.9 Home cards in order, "id:S|M|L" (ids: status, control, profiles, look, battery, quick); null = standard</summary>
    public string? HomeCards { get; set; }
    /// <summary>v1.9.3: the map was added to a saved Home layout once (the user may hide it after that)</summary>
    public bool HomeMapCard { get; set; }
    /// <summary>v1.9 switches on the Home "Quick switches" card (ripples, locks, macros, openrgb, battery); null = standard</summary>
    public string? QuickSwitches { get; set; }
    /// <summary>v1.9.2 battery care (MainWindow.Battery.cs): notifications "charged, unplug" / "low, plug in"</summary>
    public bool ChargeNotify { get; set; } = true;
    /// <summary>v1.9.3: "unplug the cable" reminder at 80 / 90 / 100 (full) %, 0 = off; -1 = not set yet (from ChargeNotify)</summary>
    public int UnplugAt { get; set; } = -1;
    /// <summary>v1.9.3: "plug it in" reminder at 20 %; null = not set yet (from ChargeNotify)</summary>
    public bool? LowNotify { get; set; }
    /// <summary>v1.9.2: warn when the charging voltage stays above 4.26 V</summary>
    public bool VoltageWarn { get; set; } = true;
    /// <summary>v1.9.2: charging / charged / low badge on the tray icon</summary>
    public bool TrayBatteryIcon { get; set; } = true;

    // next to the bridge settings, so CLAYMORE_DATA moves both
    static string FilePath => System.IO.Path.Combine(System.IO.Path.GetDirectoryName(BridgeIniPath())!, "app.json");

    public static AppSettings Load()
    {
        try { return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new(); }
        catch { return new(); }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this));
        }
        catch { }
    }

    /// <summary>The portable zip: a Portable.txt next to the exe keeps all settings in a Data folder beside it.</summary>
    public static bool IsPortable => File.Exists(System.IO.Path.Combine(AppContext.BaseDirectory, "Portable.txt"));

    /// <summary>Same rule as the bridge: %LOCALAPPDATA%\ClaymoreIIControl (CLAYMORE_DATA overrides; portable: .\Data).</summary>
    public static string BridgeIniPath()
    {
        string? env = Environment.GetEnvironmentVariable("CLAYMORE_DATA");
        if (string.IsNullOrEmpty(env) && IsPortable) env = System.IO.Path.Combine(AppContext.BaseDirectory, "Data");
        string dir = !string.IsNullOrEmpty(env) ? env
            : System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ClaymoreIIControl");
        if (string.IsNullOrEmpty(env) && !_moved) { _moved = true; MoveOldData(dir); }
        return System.IO.Path.Combine(dir, "ClaymoreIIBridge.ini");
    }

    static bool _moved;

    /// <summary>v1.7 rename: copies the v1.6 settings folder %LOCALAPPDATA%\ClaymoreControl once into the new folder
    /// (the old one stays as a safety copy). Same code as the bridge's MoveOldData — keep the two in step.</summary>
    static void MoveOldData(string dir)
    {
        string old = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ClaymoreControl");
        if (Directory.Exists(dir) || !Directory.Exists(old)) return;
        using var m = new System.Threading.Mutex(false, "Local\\ClaymoreIIDataMove");
        bool got = false;
        try
        {
            try { got = m.WaitOne(30000); } catch (System.Threading.AbandonedMutexException) { got = true; }
            if (Directory.Exists(dir)) return;
            string tmp = dir + ".moving";
            if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
            CopyDir(old, tmp);
            RenameIn(tmp, "ClaymoreBridge.ini", "ClaymoreIIBridge.ini");
            RenameIn(tmp, "ClaymoreBridge.log", "ClaymoreIIBridge.log");
            Directory.Move(tmp, dir);
            try
            {
                File.WriteAllText(System.IO.Path.Combine(old, "MOVED.txt"), "Claymore II Control (v1.7 and later) keeps its settings in\r\n" + dir +
                    $"\r\nThey were copied from this folder on {DateTime.Now:yyyy-MM-dd HH:mm}. This folder is only a safety copy now and can be deleted.\r\n");
            }
            catch { }
        }
        catch (Exception e)
        {
            try { File.AppendAllText(System.IO.Path.Combine(old, "MOVE-FAILED.txt"), $"{DateTime.Now:yyyy-MM-dd HH:mm} {e.Message}\r\n"); } catch { }
        }
        finally { if (got) m.ReleaseMutex(); }
    }

    static void CopyDir(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var f in Directory.GetFiles(from))
        {
            try { File.Copy(f, System.IO.Path.Combine(to, System.IO.Path.GetFileName(f))); }
            catch when (f.EndsWith(".log", StringComparison.OrdinalIgnoreCase)) { }   // a busy log isn't worth failing for
        }
        foreach (var d in Directory.GetDirectories(from)) CopyDir(d, System.IO.Path.Combine(to, System.IO.Path.GetFileName(d)));
    }

    static void RenameIn(string dir, string from, string to)
    {
        string a = System.IO.Path.Combine(dir, from), b = System.IO.Path.Combine(dir, to);
        if (File.Exists(a) && !File.Exists(b)) File.Move(a, b);
    }
}
