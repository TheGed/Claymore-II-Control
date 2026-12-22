using System.IO;
using System.Text.Json;

namespace ClaymoreIIControl.Services;

/// <summary>v1.9.13: one app's notification light. Mode: own (its own effect and colours) | off (no light).</summary>
public sealed class NotifyAppRule
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Mode { get; set; } = "own";
    public string Style { get; set; } = "double";
    public string Color { get; set; } = "FFFFFF";
    public string Color2 { get; set; } = "0078FF";
}

/// <summary>App-only preferences (not used by the bridge), stored in %LOCALAPPDATA%\ClaymoreIIControl\app.json.</summary>
public sealed class AppSettings
{
    public bool CloseToTray { get; set; }
    public bool AskedCloseBehaviour { get; set; }
    public bool FirstRunDone { get; set; }
    /// <summary>v1.9.8: the tray icon's sign-in entry was switched on once by default (see StartupManager.TrayDefault).</summary>
    public bool TrayStartDefaultDone { get; set; }
    /// <summary>v1.9.4: the app tour was shown once (after the first-time setup); Settings › More plays it again.</summary>
    public bool TourDone { get; set; }
    /// <summary>Last applied lighting profile (shown in the Lighting page and tray).</summary>
    public string? ActiveProfile { get; set; }
    /// <summary>Recently picked colours (hex RRGGBB, newest first).</summary>
    public List<string> RecentColors { get; set; } = new();
    /// <summary>Ripple mode to restore when ripples are switched back on from the tray.</summary>
    public string LastRippleMode { get; set; } = "auto";
    /// <summary>v1.9.17 (U21): the lighting mode before the tray's "Lights off" (effect | static | follow).</summary>
    public string LastLightBase { get; set; } = "effect";
    /// <summary>Colour last used for painting fixed key colours (hex RRGGBB).</summary>
    public string PaintColor { get; set; } = "FF0000";
    /// <summary>OpenRGB.exe chosen by the user (null = detect automatically).</summary>
    public string? OpenRgbPath { get; set; }
    /// <summary>OpenRGB profile to start with: null = same as the OpenRGB sign-in task, "" = none.</summary>
    public string? OpenRgbProfile { get; set; }

    // ---- appearance (v1.6, Settings → Appearance) ----
    /// <summary>windows | graphite | midnight | ember | aurora | paper | mono</summary>
    public string Theme { get; set; } = "windows";
    /// <summary>v1.11 (D8): app language code (Services/L.Languages); null = the Windows display language</summary>
    public string? Language { get; set; }
    /// <summary>theme | windows | lighting</summary>
    string _accent = "theme";
    /// <summary>theme | windows ("lighting" from v1.6–1.8 is read as theme)</summary>
    public string Accent { get => _accent; set => _accent = value == "windows" ? "windows" : "theme"; }
    /// <summary>side | top (where the page list sits)</summary>
    public string Nav { get; set; } = "side";
    /// <summary>underline | pills | segmented</summary>
    public string TabStyle { get; set; } = "underline";
    /// <summary>glow | 3d | 3dsoft | real | fill | outline | minimal (keyboard map; 3d/3dsoft v1.9.2)</summary>
    /// <summary>v1.16 (user): the numpad side last seen (left | right | none), drawn until the keyboard answers</summary>
    public string LastSide { get; set; } = "right";
    public string KeyStyle { get; set; } = "3d";       // v1.23: 3d | neon (Switchyard) | glass (Porcelain) | ink (Key Atlas) | minimal (Signal Mosaic); older names: MainWindow.NormLook
    /// <summary>v1.9 Home cards in order, "id:S|M|L" (ids: status, control, profiles, look, battery, quick); null = standard</summary>
    public string? HomeCards { get; set; }
    /// <summary>v1.9.3: the map was added to a saved Home layout once (the user may hide it after that)</summary>
    public bool HomeMapCard { get; set; }
    /// <summary>v1.14 (D9): Home was switched to the simpler standard once (a saved layout moved to HomeCardsOld)</summary>
    public bool HomeSimple { get; set; }
    /// <summary>v1.14 (D9): the Home layout from before; "Restore old cards" (Edit Home) brings it back; null = none</summary>
    public string? HomeCardsOld { get; set; }
    /// <summary>v1.9.17 (U6): presets named "… look" were renamed to "… preset" once.</summary>
    public bool PresetsRenamed { get; set; }
    /// <summary>v1.9.17 (U20): Home tips the user closed (colour | keys | battery).</summary>
    public List<string> HomeTipsHidden { get; set; } = new();
    /// <summary>v1.9 switches on the Home "Quick Switches" card (ripples, locks, macros, openrgb, battery); null = standard</summary>
    public string? QuickSwitches { get; set; }
    /// <summary>v1.9.2 battery care (MainWindow.Battery.cs): notifications "charged, unplug" / "low, plug in"</summary>
    public bool ChargeNotify { get; set; } = true;
    /// <summary>v1.9.3: "unplug the cable" reminder at 80 / 90 / 100 (full) %, 0 = off; -1 = not set yet (from ChargeNotify)</summary>
    public int UnplugAt { get; set; } = -1;
    /// <summary>v1.9.3: "plug it in" reminder at 20 %; null = not set yet (from ChargeNotify)</summary>
    public bool? LowNotify { get; set; }
    /// <summary>v1.9.2: charging / charged / low badge on the tray icon</summary>
    public bool TrayBatteryIcon { get; set; } = true;
    /// <summary>v1.22 (F14, owner): an evening reminder when the battery won't last a usual day tomorrow</summary>
    public bool EveningBattery { get; set; } = true;
    /// <summary>v1.22: the hour (local, 17..23) from which the evening reminder may come</summary>
    public int EveningBatteryHour { get; set; } = 21;
    /// <summary>v1.22: the day (yyyy-MM-dd) the evening reminder last came, so it comes once a day, also after a restart</summary>
    public string EveningBatteryTold { get; set; } = "";

    // v1.9.4 focus timer (Pomodoro; user, 2026-11-18): classic defaults, every time changeable
    public int FocusMin { get; set; } = 25;
    public int ShortBreakMin { get; set; } = 5;
    public int LongBreakMin { get; set; } = 15;
    public int LongBreakEvery { get; set; } = 4;
    public bool FocusAutoNext { get; set; }
    /// <summary>v1.9.8 (user decision 2026-11-20): what starts by itself - off | all (focus and breaks) | breaks | focus.
    /// null = from the old FocusAutoNext switch.</summary>
    public string? FocusAuto { get; set; }
    /// <summary>v1.9.8: seconds to wait before an automatic start, so the end flash shows (user: default 5, changeable).</summary>
    public int FocusAutoWait { get; set; } = 5;
    /// <summary>v1.9.8 "Lock Me In": during a running focus session only these programs (file names) may be in front.</summary>
    public bool LockOn { get; set; }
    public List<string> LockApps { get; set; } = new();
    [System.Text.Json.Serialization.JsonIgnore]
    public string AutoMode => FocusAuto is "off" or "all" or "breaks" or "focus" ? FocusAuto : FocusAutoNext ? "all" : "off";
    public bool FocusFRow { get; set; } = true;
    public bool FocusNotify { get; set; } = true;
    public bool FocusLog { get; set; } = true;
    /// <summary>Which light flashes when a focus session or break ends: esc | logo | bars | frow | all | off (user: default Esc).</summary>
    public string FocusFlash { get; set; } = "esc";
    /// <summary>Old (v1.9.4) placeholder, unused since v1.9.13 (Lighting › Notification Light).</summary>
    public string NotifyFlash { get; set; } = "logo";

    // v1.9.13 notification light (user, 2026-11-30): the keyboard logo's two LEDs when a Windows notification arrives
    public bool NotifyOn { get; set; }
    /// <summary>static | split | flash | double | breathe | heartbeat | alternate | wave | rainbow (bridge LOGO_STYLES)</summary>
    public string NotifyStyle { get; set; } = "double";
    public string NotifyColor { get; set; } = "FFFFFF";
    public string NotifyColor2 { get; set; } = "0078FF";
    public double NotifySpeed { get; set; } = 1;
    public int NotifyBright { get; set; } = 100;
    public int NotifySeconds { get; set; } = 5;
    /// <summary>off | input (until the PC is used again) | cleared (until the notification is gone from Windows)</summary>
    public string NotifyRemind { get; set; } = "input";
    public string NotifyRemindStyle { get; set; } = "breathe";
    public bool NotifyQuiet { get; set; } = true;
    public bool NotifyWake { get; set; }
    /// <summary>Per-app looks: only apps the user changed from "the normal look".</summary>
    public List<NotifyAppRule> NotifyApps { get; set; } = new();
    /// <summary>v1.9.14: apps that ever sent a notification or were added by hand (id → name), so they stay in the
    /// Per App list to be turned on. Only names, never notification text.</summary>
    public Dictionary<string, string> NotifySeen { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>F-row colours per phase (RRGGBB; null = the classic red / green / blue).</summary>
    public string? FocusColor { get; set; }
    /// <summary>v2.0.1 (owner's laptop test): M1 / M2 got their default focus jobs once (start / pause, skip; together
    /// = focus mode on / off). Never again after that, so a key the user cleared stays clear.</summary>
    public bool FocusKeysDefaulted { get; set; }
    /// <summary>v2.0.1: the bridge's built-in "two M keys with timer jobs together" was written out as a [keys] combo, once.</summary>
    public bool FocusChordMigrated { get; set; }
    public string? BreakColor { get; set; }
    public string? LongColor { get; set; }
    /// <summary>v1.9.5 (user): used-up F keys: "black" | "normal" (the lighting shows through) | RRGGBB.</summary>
    public string FocusSpent { get; set; } = "black";
    /// <summary>v1.9.5 (user): brightness of the focus F-row, 10..100.</summary>
    public int FocusBright { get; set; } = 100;
    /// <summary>v1.9.5 (user): calm sounds (Services/FocusSounds: off | calm:id | win:file | file:path) and their volume 0..100.</summary>
    public string FocusSoundEnd { get; set; } = "calm:bowl";
    public string FocusSoundBreak { get; set; } = "calm:bell";
    public string FocusSoundWarn { get; set; } = "off";
    public int FocusVolume { get; set; } = 60;

    /// <summary>v1.9.16 (review D5): the extras switched on (Settings › Extras): focus, lock, drive, notify. null = an
    /// install from before v1.9.16, where all of them stay on; a new install starts with none (Load).</summary>
    public List<string>? Extras { get; set; }
    /// <summary>v1.9.16 (user): the see-through card at the top of the screen when the profile changes, and whether an
    /// app rule switching the profile shows it too.</summary>
    public bool ProfilePopup { get; set; } = true;
    public bool ProfilePopupRules { get; set; }

    /// <summary>v1.9.5 (user): check GitHub for a new app version at start and once a day (off unless turned on).</summary>
    public bool UpdateCheck { get; set; }
    public DateTime? LastUpdateCheck { get; set; }

    // v1.9.4 Google Drive backup (MainWindow.Drive.cs; the token and Drive state live in their own files, not here)
    /// <summary>Upload a backup once a day when something changed (keeps the last 10). Off by default.</summary>
    public bool DriveAuto { get; set; }
    /// <summary>Advanced: the user's own Google Cloud desktop client instead of the one built into the app.</summary>
    public string? DriveClientId { get; set; }
    /// <summary>v1.9.15 (review S10): the user's own client secret, encrypted for this Windows user (DPAPI, like the
    /// Drive token), so app.json and every backup hold only a blob that no other user or PC can read.</summary>
    public string? DriveClientSecretEnc { get; set; }
    /// <summary>Before v1.9.15 the secret was stored as plain text under this name; read once and moved to the encrypted one.</summary>
    [System.Text.Json.Serialization.JsonPropertyName("DriveClientSecret")]
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? LegacyClientSecret { get; set; }
    [System.Text.Json.Serialization.JsonIgnore]
    public string? DriveClientSecret
    {
        get
        {
            if (LegacyClientSecret is { Length: > 0 } l) return l;
            if (string.IsNullOrEmpty(DriveClientSecretEnc)) return null;
            try { return System.Text.Encoding.UTF8.GetString(DriveBackup.Dpapi(Convert.FromBase64String(DriveClientSecretEnc), protect: false)); }
            catch { return null; }   // from another PC / user (a restored backup): enter it again
        }
        set
        {
            LegacyClientSecret = null;
            try { DriveClientSecretEnc = string.IsNullOrEmpty(value) ? null : Convert.ToBase64String(DriveBackup.Dpapi(System.Text.Encoding.UTF8.GetBytes(value), protect: true)); }
            catch { DriveClientSecretEnc = null; }
        }
    }

    // next to the bridge settings, so CLAYMORE_DATA moves both
    static string FilePath => System.IO.Path.Combine(System.IO.Path.GetDirectoryName(BridgeIniPath())!, "app.json");

    public static AppSettings Load()
    {
        // v1.9.16 D5: no app.json yet = a new install: the extras start off (the UI test's copy keeps them on)
        if (!File.Exists(FilePath)) return UiTestMode.On ? new() : new() { Extras = new() };
        try
        {
            // v2.0.6 (review): the file can be held for a moment at sign-in (virus scanner, sync tool): try for a second
            string text = "";
            for (int tryNo = 1; ; tryNo++)
                try { text = File.ReadAllText(FilePath); break; }
                catch (Exception e) when (tryNo < 20 && e is not (FileNotFoundException or DirectoryNotFoundException) && e is IOException or UnauthorizedAccessException) { Thread.Sleep(50); }
            var a = JsonSerializer.Deserialize<AppSettings>(text) ?? new();
            if (a.LegacyClientSecret is { Length: > 0 } l) { a.DriveClientSecret = l; a.Save(); }   // v1.9.15: encrypt the old plain secret
            return a;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException && File.Exists(FilePath))
        {
            // v2.0.6 (review): still held: the file is fine, so run on defaults and never write them over it
            Frozen = true;
            AppLog.Write("app.json is in use by another program (" + e.Message + "): using defaults, nothing is saved until the app restarts");
            return new() { FirstRunDone = true, TourDone = true, PresetsRenamed = true, TrayStartDefaultDone = true, FocusKeysDefaulted = true, FocusChordMigrated = true, AskedCloseBehaviour = true, CloseToTray = true };
        }
        catch (Exception e)
        {
            // v1.9.15 (review S9): keep a broken file instead of overwriting it with defaults on the next save
            try { File.Copy(FilePath, FilePath + ".bad", true); } catch { }
            AppLog.Write("app.json couldn't be read (" + e.GetType().Name + "); kept as app.json.bad, using defaults");
            return new();
        }
    }

    /// <summary>v2.0.3 (review H4): set after a restore put another app.json in place; the window's copy is then
    /// older than the file and must not be written over it until the app restarts (or Undo puts the old file back).</summary>
    public static bool Frozen;

    public void Save()
    {
        if (Frozen) return;
        try
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(FilePath)!);
            // v1.9.15 (review S9): write a temporary file and swap it in, so a crash or power cut never leaves half a file
            string tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(this));
            File.Move(tmp, FilePath, true);
            _saveFailLogged = false;
        }
        catch (Exception e)    // v1.20 (review COD-8): a full disk or a locked file is logged once, not swallowed
        {
            if (!_saveFailLogged) { _saveFailLogged = true; AppLog.Write("App options couldn't be saved: " + e.Message); }
        }
    }
    static bool _saveFailLogged;

    /// <summary>The portable zip: a Portable.txt next to the exe keeps all settings in a Data folder beside it.</summary>
    public static bool IsPortable => File.Exists(System.IO.Path.Combine(AppContext.BaseDirectory, "Portable.txt"));

    /// <summary>Same rule as the bridge: %LOCALAPPDATA%\ClaymoreIIControl (CLAYMORE_DATA overrides; portable: .\Data).</summary>
    public static string BridgeIniPath()
    {
        string? env = Environment.GetEnvironmentVariable("CLAYMORE_DATA");
        if (string.IsNullOrEmpty(env) && IsPortable) env = System.IO.Path.Combine(AppContext.BaseDirectory, "Data");
        string dir = !string.IsNullOrEmpty(env) ? env
            : System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ClaymoreIIControl");
        return System.IO.Path.Combine(dir, "ClaymoreIIBridge.ini");
    }
}
