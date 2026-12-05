using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using ClaymoreIIControl.Services;

namespace ClaymoreIIControl;

/// <summary>v1.9.8 "Lock Me In" (user idea 2026-11-20, decisions 2026-11-20 / 11-25): during a running focus session
/// only the programs on the list may be in front. Another program in front for 1.5 s → a "back to work" banner at the top
/// of the screen and the last allowed program comes back by itself; the banner offers "Allow 5 min" and "Add to the
/// list". Breaks, pauses and focus mode off: no lock. The Windows shell (taskbar, Start, search, Task Manager) and this
/// app are always allowed. Per-user window event hook, no admin. Sites / Edge tab groups: a later version.</summary>
public partial class MainWindow
{
    ForegroundWatch? _fgWatch;
    IntPtr _lastAllowed;
    DateTime _lockAllowUntil = DateTime.MinValue;
    readonly DispatcherTimer _lockCheck = new() { Interval = TimeSpan.FromSeconds(1.5) };
    readonly DispatcherTimer _lockPoll = new() { Interval = TimeSpan.FromSeconds(2) };
    Window? _lockBanner;
    TextBlock? _lockBannerText;
    Button? _lockBannerAdd;
    string _lockBlocked = "";

    static readonly HashSet<string> LockAlwaysAllowed = new(StringComparer.OrdinalIgnoreCase)
    {
        "ClaymoreIIControl.exe", "explorer.exe", "ShellExperienceHost.exe", "StartMenuExperienceHost.exe", "SearchHost.exe",
        "SearchApp.exe", "TextInputHost.exe", "LockApp.exe", "ShellHost.exe", "Taskmgr.exe", "dwm.exe", "ApplicationFrameHost.exe", ""
    };

    bool LockActive => _app.LockOn && _app.LockApps.Count > 0 && DateTime.Now >= _lockAllowUntil &&
                       _focus is { Phase: "focus", Started: true, Paused: false };

    bool LockAllowed(string exe) => LockAlwaysAllowed.Contains(exe) || _app.LockApps.Contains(exe, StringComparer.OrdinalIgnoreCase);

    // v1.9.9 (user: "Edge minimised or closed must warn and bring Edge back"): explorer.exe stays allowed (taskbar, Start,
    // File Explorer windows for dragging / uploading files - user) except the bare desktop, where you land after
    // minimising; no window in front or a minimised one in front counts as away too.
    static bool IsDesktop(IntPtr hwnd) => ForegroundWatch.ClassOf(hwnd) is "Progman" or "WorkerW";

    bool LockAllowedWindow(IntPtr hwnd, string exe)
    {
        if (hwnd == IntPtr.Zero || ForegroundWatch.Minimized(hwnd)) return false;
        if (exe.Equals("explorer.exe", StringComparison.OrdinalIgnoreCase)) return !IsDesktop(hwnd);
        return LockAllowed(exe);
    }

    // full path of each allowed program seen in front, to start it again after it was closed
    readonly Dictionary<string, string> _lockPaths = new(StringComparer.OrdinalIgnoreCase);
    DateTime _lockReopenAt = DateTime.MinValue;

    void InitLock()
    {
        _lockCheck.Tick += (_, _) => { _lockCheck.Stop(); LockCheckNow(); };
        _lockBannerHide.Tick += (_, _) => HideLockBanner();
        // v1.9.9 (user: "does nothing"): also check every 2 s, so a program already in front when the session starts
        // (or after the banner went away) is caught too, and keep the state line on the Focus page current
        _lockPoll.Tick += (_, _) =>
        {
            ShowLockState();
            if (LockActive && _lockBanner?.IsVisible != true && !_lockCheck.IsEnabled) LockCheckNow();
        };
        Closed += (_, _) => _fgWatch?.Dispose();
        _lockReady = true;
        LockSync();
        ShowLockSettings();
    }

    /// <summary>v1.9.16 (review O5 + D5): the foreground hook and the 2 s check run only while Lock me in can act:
    /// the extra and the switch on, programs on the list and focus mode on. Otherwise nothing of it runs.</summary>
    bool _lockReady;
    void LockSync()
    {
        bool want = ExtraOn("lock") && ExtraOn("focus") && _app.LockOn && _app.LockApps.Count > 0 && _focus is { Active: true };
        if (want)
        {
            if (_fgWatch is null)
                try { _fgWatch = new ForegroundWatch(); _fgWatch.Changed += LockForeground; }
                catch (Exception ex) { AppLog.Write("Lock me in: no foreground watch: " + ex.Message); }
            if (!_lockPoll.IsEnabled) _lockPoll.Start();
        }
        else
        {
            _fgWatch?.Dispose(); _fgWatch = null;
            _lockPoll.Stop(); _lockCheck.Stop();
            HideLockBanner();
            ShowLockState();
        }
    }

    void LockForeground(IntPtr hwnd, string exe)
    {
        if (_app.LockApps.Contains(exe, StringComparer.OrdinalIgnoreCase))
        {
            // v1.9.9 (user: "the written warning never shows, only Edge comes back"): the banner used to hide the moment
            // the allowed program was back, i.e. at once. It now stays 4 s more so it can be read (or Allow 5 min pressed).
            _lastAllowed = hwnd;
            if (_lockBanner?.IsVisible == true) { _lockBannerHide.Stop(); _lockBannerHide.Interval = TimeSpan.FromSeconds(4); _lockBannerHide.Start(); }
            if (!_lockPaths.ContainsKey(exe) && ForegroundWatch.PathOf(hwnd) is { Length: > 0 } path) _lockPaths[exe] = path;
            return;
        }
        if (LockAllowedWindow(hwnd, exe) || !LockActive) return;
        _lockCheck.Stop(); _lockCheck.Start();          // Alt + Tab passing through doesn't count: check again in 1.5 s
    }

    void LockCheckNow()
    {
        if (!LockActive) return;
        IntPtr fg = ForegroundWatch.GetForegroundWindow();
        string exe = fg == IntPtr.Zero ? "" : ForegroundWatch.ExeOf(fg);
        if (LockAllowedWindow(fg, exe)) return;
        bool desktop = fg == IntPtr.Zero || ForegroundWatch.Minimized(fg) || (exe.Equals("explorer.exe", StringComparison.OrdinalIgnoreCase) && IsDesktop(fg));
        IntPtr back = _lastAllowed;
        if (!ForegroundWatch.Alive(back)) back = _lastAllowed = ForegroundWatch.FindWindowOf(_app.LockApps);   // v1.9.9
        bool reopen = !ForegroundWatch.Alive(back);
        _lockBlocked = desktop || _app.LockApps.Contains(exe, StringComparer.OrdinalIgnoreCase) ? "" : exe;
        ShowLockBanner(_lockBlocked, reopen ? L.T("Your program was closed: opening it again.") : desktop ? L.T("Your program was minimised.") : null);
        // our banner is in front now, so this app may hand the front to the allowed program
        if (!reopen) Dispatcher.BeginInvoke(() => ForegroundWatch.Bring(back), DispatcherPriority.Background);
        else if (DateTime.Now >= _lockReopenAt) LockReopen();
        AppLog.Write("Lock me in: back to work (" + (reopen ? "allowed program closed" : desktop ? "minimised / desktop" : "another program in front") + ")");   // no program names in the log
    }

    /// <summary>v1.9.9: all allowed programs closed: start the last one seen in front again (or the first on the list).</summary>
    void LockReopen()
    {
        _lockReopenAt = DateTime.Now.AddSeconds(20);          // a slow start isn't started twice
        string? exe = _app.LockApps.FirstOrDefault(x => _lockPaths.ContainsKey(x)) ?? _app.LockApps.FirstOrDefault();
        if (exe is null) return;
        string target = _lockPaths.TryGetValue(exe, out var p) && System.IO.File.Exists(p) ? p : exe;   // a name alone works via App Paths (Edge)
        // v1.9.15 (review S7): app.json can come from a restored backup, so only a path seen running this session or a
        // bare "name.exe" is started (never a path, link or network share written into the file)
        if (target == exe && !System.Text.RegularExpressions.Regex.IsMatch(exe, @"^[A-Za-z0-9][A-Za-z0-9 ._\-]{0,80}\.exe$")) { AppLog.Write("Lock me in: the allowed program's name isn't a plain .exe name; not opened"); return; }
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(target) { UseShellExecute = true })?.Dispose(); }
        catch (Exception ex) { AppLog.Write("Lock me in: couldn't open the allowed program again: " + ex.Message); }
    }

    void ShowLockBanner(string exe, string? why = null)
    {
        if (_lockBanner is null)
        {
            _lockBannerText = new TextBlock { FontSize = 13, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, MaxWidth = 420 };
            _lockBannerText.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
            var allow = new Button { Content = L.T("Allow 5 min"), Margin = new Thickness(12, 0, 0, 0) };
            allow.Click += (_, _) => { _lockAllowUntil = DateTime.Now.AddMinutes(5); HideLockBanner(); AppLog.Write("Lock me in: allowed for 5 min"); };
            _lockBannerAdd = new Button { Margin = new Thickness(8, 0, 0, 0) };
            _lockBannerAdd.Click += (_, _) =>
            {
                if (_lockBlocked.Length > 0 && !_app.LockApps.Contains(_lockBlocked, StringComparer.OrdinalIgnoreCase)) { _app.LockApps.Add(_lockBlocked); _app.Save(); ShowLockSettings(); }
                HideLockBanner();
            };
            var close = new Button { Content = "✕", Margin = new Thickness(8, 0, 0, 0), ToolTip = L.T("Close") };
            close.Click += (_, _) => HideLockBanner();
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(new TextBlock { Text = "🔒", FontSize = 18, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) });
            row.Children.Add(_lockBannerText);
            row.Children.Add(allow); row.Children.Add(_lockBannerAdd); row.Children.Add(close);
            var card = Ui.Card(new Border { Padding = new Thickness(16, 10, 12, 10), Child = row });
            _lockBanner = new Window
            {
                WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent, Topmost = true,
                ShowInTaskbar = false, ResizeMode = ResizeMode.NoResize, SizeToContent = SizeToContent.WidthAndHeight,
                Content = Ui.Shadowed(card), Title = L.T("Back to Work"), WindowStartupLocation = WindowStartupLocation.Manual
            };
            _lockBanner.SourceInitialized += (_, _) => PlaceLockBanner();
            _lockBanner.SizeChanged += (_, _) => PlaceLockBanner();
        }
        _lockBannerText!.Text = why is not null ? L.T("Back to work: ") + why : L.F($"Back to work: {(exe.Length > 0 ? exe : L.T("that program"))} isn't on your Lock me in list.");
        _lockBannerAdd!.Content = L.F($"Add {(exe.Length > 0 ? exe : "it")}");
        _lockBannerAdd.Visibility = exe.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        _lockBanner.Show();
        _lockBanner.Activate();
        _lockBannerHide.Stop(); _lockBannerHide.Interval = TimeSpan.FromSeconds(8); _lockBannerHide.Start();
    }
    readonly DispatcherTimer _lockBannerHide = new() { Interval = TimeSpan.FromSeconds(10) };

    void PlaceLockBanner()
    {
        if (_lockBanner is null) return;
        var wa = SystemParameters.WorkArea;
        _lockBanner.Left = wa.Left + (wa.Width - _lockBanner.ActualWidth) / 2;
        _lockBanner.Top = wa.Top + 12;
    }

    void HideLockBanner() { _lockBannerHide.Stop(); _lockBanner?.Hide(); }

    // ---- Focus page › Lock Me In ------------------------------------------------------------------------------
    void ShowLockSettings()
    {
        LockSync();
        bool was = _focusLoading; _focusLoading = true;
        FP.LockOnSwitch.IsChecked = _app.LockOn;
        _focusLoading = was;
        FP.LockList.Items.Clear();
        foreach (var exe in _app.LockApps.OrderBy(x => x, StringComparer.OrdinalIgnoreCase)) FP.LockList.Items.Add(exe);
        FP.LockRemove.IsEnabled = FP.LockList.SelectedItem is not null;
        ShowLockState();
    }

    /// <summary>v1.9.9 (user: "Lock me in does nothing"): say plainly whether it is working right now and why not.</summary>
    void ShowLockState()
    {
        string t = !_app.LockOn ? (_app.LockApps.Count == 0 ? L.T("No programs yet: add the ones you work in.") : "Off.")
                 : _app.LockApps.Count == 0 ? L.T("On, but the list is empty, so nothing is locked: add the programs you work in.")
                 : DateTime.Now < _lockAllowUntil ? L.F($"Allowed for {Math.Max(1, (int)Math.Ceiling((_lockAllowUntil - DateTime.Now).TotalMinutes))} more min.")
                 : LockActive ? L.T("Working now: other programs bring the “back to work” banner.")
                 : L.T("Waiting: it locks only while a focus session runs (not before Start, in breaks or in a pause).");
        if (FP.LockEmpty.Text != t) FP.LockEmpty.Text = t;
    }

    internal void LockOn_Click()
    {
        if (_focusLoading) return;
        _app.LockOn = FP.LockOnSwitch.IsChecked == true;
        _app.Save();
        LockSync();
    }

    internal void LockAdd_Click(Button anchor)
    {
        var menu = new ContextMenu { PlacementTarget = anchor, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        foreach (var (exe, title) in ForegroundWatch.Running())
        {
            if (LockAlwaysAllowed.Contains(exe) || _app.LockApps.Contains(exe, StringComparer.OrdinalIgnoreCase)) continue;
            var item = new MenuItem { Header = $"{exe}  ·  {(title.Length > 40 ? title[..39] + "…" : title)}" };
            item.Click += (_, _) => { _app.LockApps.Add(exe); _app.Save(); ShowLockSettings(); };
            menu.Items.Add(item);
        }
        var browse = new MenuItem { Header = L.T("Choose a program file…") };
        browse.Click += (_, _) =>
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Filter = L.T("Programs") + " (*.exe)|*.exe", Title = L.T("Allowed Program") };
            if (UiTestMode.ShowDialog(dlg, this))
            {
                string exe = System.IO.Path.GetFileName(dlg.FileName);
                if (!_app.LockApps.Contains(exe, StringComparer.OrdinalIgnoreCase)) { _app.LockApps.Add(exe); _app.Save(); ShowLockSettings(); }
            }
        };
        if (menu.Items.Count > 0) menu.Items.Add(new Separator());
        menu.Items.Add(browse);
        menu.IsOpen = true;
    }

    internal void LockRemove_Click()
    {
        if (FP.LockList.SelectedItem is not string exe) return;
        _app.LockApps.RemoveAll(x => x.Equals(exe, StringComparison.OrdinalIgnoreCase));
        _app.Save();
        ShowLockSettings();
    }

    internal void LockList_Changed() => FP.LockRemove.IsEnabled = FP.LockList.SelectedItem is not null;
}
