using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using ClaymoreIIControl.Services;

namespace ClaymoreIIControl;

/// <summary>v1.9.8 "Lock me in" (user idea 2026-11-20, decisions 2026-11-20 / 11-25): during a running focus session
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

    void InitLock()
    {
        try { _fgWatch = new ForegroundWatch(); _fgWatch.Changed += LockForeground; }
        catch (Exception ex) { AppLog.Write("Lock me in: no foreground watch: " + ex.Message); }
        _lockCheck.Tick += (_, _) => { _lockCheck.Stop(); LockCheckNow(); };
        _lockBannerHide.Tick += (_, _) => HideLockBanner();
        Closed += (_, _) => _fgWatch?.Dispose();
        ShowLockSettings();
    }

    void LockForeground(IntPtr hwnd, string exe)
    {
        if (_app.LockApps.Contains(exe, StringComparer.OrdinalIgnoreCase)) { _lastAllowed = hwnd; HideLockBanner(); return; }
        if (LockAllowed(exe) || !LockActive) return;
        _lockCheck.Stop(); _lockCheck.Start();          // Alt + Tab passing through doesn't count: check again in 1.5 s
    }

    void LockCheckNow()
    {
        if (!LockActive) return;
        IntPtr fg = ForegroundWatch.GetForegroundWindow();
        string exe = ForegroundWatch.ExeOf(fg);
        if (LockAllowed(exe)) return;
        _lockBlocked = exe;
        ShowLockBanner(exe);
        // our banner is in front now, so this app may hand the front to the allowed program
        IntPtr back = _lastAllowed;
        if (ForegroundWatch.Alive(back)) Dispatcher.BeginInvoke(() => ForegroundWatch.Bring(back), DispatcherPriority.Background);
        AppLog.Write("Lock me in: back to work (" + (exe.Length > 0 ? "another program" : "?") + " was in front)");   // no program names in the log
    }

    void ShowLockBanner(string exe)
    {
        if (_lockBanner is null)
        {
            _lockBannerText = new TextBlock { FontSize = 14, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, MaxWidth = 420 };
            _lockBannerText.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
            var allow = new Button { Content = "Allow 5 min", Margin = new Thickness(12, 0, 0, 0) };
            allow.Click += (_, _) => { _lockAllowUntil = DateTime.Now.AddMinutes(5); HideLockBanner(); AppLog.Write("Lock me in: allowed for 5 min"); };
            _lockBannerAdd = new Button { Margin = new Thickness(8, 0, 0, 0) };
            _lockBannerAdd.Click += (_, _) =>
            {
                if (_lockBlocked.Length > 0 && !_app.LockApps.Contains(_lockBlocked, StringComparer.OrdinalIgnoreCase)) { _app.LockApps.Add(_lockBlocked); _app.Save(); ShowLockSettings(); }
                HideLockBanner();
            };
            var close = new Button { Content = "✕", Margin = new Thickness(8, 0, 0, 0), ToolTip = "Close" };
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
                Content = card, Title = "Back to work", WindowStartupLocation = WindowStartupLocation.Manual
            };
            _lockBanner.SourceInitialized += (_, _) => PlaceLockBanner();
            _lockBanner.SizeChanged += (_, _) => PlaceLockBanner();
        }
        _lockBannerText!.Text = $"Back to work: {(exe.Length > 0 ? exe : "that program")} isn't on your Lock me in list.";
        _lockBannerAdd!.Content = $"Add {(exe.Length > 0 ? exe : "it")}";
        _lockBannerAdd.Visibility = exe.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        _lockBanner.Show();
        _lockBanner.Activate();
        _lockBannerHide.Stop(); _lockBannerHide.Start();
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

    // ---- Focus page › Lock me in ------------------------------------------------------------------------------
    void ShowLockSettings()
    {
        bool was = _focusLoading; _focusLoading = true;
        FP.LockOnSwitch.IsChecked = _app.LockOn;
        _focusLoading = was;
        FP.LockList.Items.Clear();
        foreach (var exe in _app.LockApps.OrderBy(x => x, StringComparer.OrdinalIgnoreCase)) FP.LockList.Items.Add(exe);
        FP.LockEmpty.Visibility = _app.LockApps.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        FP.LockRemove.IsEnabled = FP.LockList.SelectedItem is not null;
    }

    internal void LockOn_Click()
    {
        if (_focusLoading) return;
        _app.LockOn = FP.LockOnSwitch.IsChecked == true;
        _app.Save();
        if (!_app.LockOn) HideLockBanner();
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
        var browse = new MenuItem { Header = "Choose a program file…" };
        browse.Click += (_, _) =>
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "Programs (*.exe)|*.exe", Title = "Allowed program" };
            if (dlg.ShowDialog(this) == true)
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
