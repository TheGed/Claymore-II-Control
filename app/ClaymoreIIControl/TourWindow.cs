using System.Windows;
using System.Windows.Controls;

namespace ClaymoreIIControl;

/// <summary>v1.9.4 app tour (user, 2026-11-18): a small card in the window's bottom-right corner that walks through the
/// pages one at a time and opens each page as it explains it. Shown once after the first-time setup; Settings › More
/// › "Show the app tour" plays it again. Not modal: the user can try things while it is open.</summary>
public sealed class TourWindow : Window
{
    public sealed record Step(string Page, string? Tab, string Title, string Text);

    public static readonly Step[] Steps =
    {
        new("Home", null, L.T("Welcome to Claymore II Control"),
            L.T("This tour shows what each page does — about a minute. Home shows what the keyboard is doing right now. ") +
            L.T("When you connect through the dongle, Home also shows wireless connection quality. Use Edit Home to add, move, resize or hide ") +
            L.T("cards, including the focus timer card.")),
        new("Profiles", null, L.T("Profiles"),
            L.T("Six profiles, the same six as the keyboard's own (Fn + 1…5 and Default, or the Active profile buttons at the top, ") +
            L.T("switch them). Each profile has its own lighting preset, key set, numpad wheel action and battery light settings. ") +
            L.T("Use the Keyboard Memory card to edit the lighting stored on the keyboard.")),
        new("Lighting", null, L.T("Lighting"),
            L.T("Choose a lighting preset: an effect (1–6 colours, or a ready-made palette), a solid colour, OpenRGB sync or Off. Selecting ") +
            L.T("another preset shows it on the keyboard. Click a key on the map to set its colour; Keys & groups ") +
            L.T("colours whole sets of keys. The Battery lights tab sets what the 4 bars next to the keyboard logo show.")),
        new("Macros", null, L.T("Macros & Wheel"),
            L.T("Click a key to change what it does: another key or shortcut, typed text, open a program or website, a media ") +
            L.T("key, the wheel, or the focus timer. Key sets keep different jobs per profile.")),
        new("Apps", null, L.T("Apps & Games"),
            L.T("In Apps & Games, choose a profile for an app. The keyboard switches to it while the app is in the foreground — and switches back when you leave the app.")),
        new("Focus", null, L.T("Focus Timer"),
            L.T("A timer for focus sessions and breaks. Turn on focus mode to show the countdown on F1–F12. Turn it off to restore your lighting. ") +
            L.T("Suggested timer keys: M1 = start / pause, M2 = skip, M1 + M2 together = focus mode on / off. These shortcuts work without ") +
            L.T("opening the app.")),
        new("Device", null, L.T("Device"),
            L.T("Check battery level and voltage, set charge reminders and the keyboard's sleep timer, and find firmware versions and ASUS's ") +
            L.T("update instructions. You can also set the numpad side and keyboard layout, and run Keyboard check.")),
        new("Settings", null, L.T("Settings and the tray"),
            L.T("Change themes, set the app to start with Windows, back up your settings (including to Google Drive) or find logs for bug reports. When you close the window, the app keeps running in the ") +
            L.T("system tray and keeps your lighting active. Right-click the tray icon to switch profiles or effects, or control the focus timer. ") +
            L.T("To see the tour again, go to Settings › More › Show the app tour.")),
    };

    readonly Action<Step> _go;
    readonly TextBlock _title, _text, _count;
    readonly Button _back, _next;
    int _i;

    public TourWindow(Window owner, Action<Step> go)
    {
        _go = go;
        Owner = owner; ShowInTaskbar = false; WindowStartupLocation = WindowStartupLocation.Manual;
        var body = new StackPanel { Width = 380 };
        _title = Ui.Title(""); _title.FontSize = 15;
        _text = Ui.Body(""); _text.Margin = new Thickness(0, 6, 0, 0); _text.MinHeight = 80;
        _count = Ui.Foot("");
        body.Children.Add(_title); body.Children.Add(_text);
        var row = new DockPanel { Margin = new Thickness(0, 12, 0, 0) };
        _count.Margin = new Thickness(0); _count.VerticalAlignment = VerticalAlignment.Center;
        var close = new Button { Content = L.T("Close"), Margin = new Thickness(8, 0, 0, 0), IsCancel = true };
        close.Click += (_, _) => Close();
        _next = new Button { Content = L.T("Next"), MinWidth = 80, Margin = new Thickness(8, 0, 0, 0), IsDefault = true };
        if (TryFindResource("AccentButtonStyle") is Style s) _next.Style = s;
        _next.Click += (_, _) => { if (_i == Steps.Length - 1) Close(); else Show(_i + 1); };
        _back = new Button { Content = L.T("Back"), MinWidth = 70 };
        _back.Click += (_, _) => Show(_i - 1);
        foreach (var b in new[] { close, _next, _back }) { DockPanel.SetDock(b, Dock.Right); row.Children.Add(b); }
        row.Children.Add(_count);
        body.Children.Add(row);
        Ui.MakeCardWindow(this, L.T("App tour"), body, 380, 420);
        Loaded += (_, _) => { Place(); Show(0); };
        owner.LocationChanged += OwnerMoved; owner.SizeChanged += OwnerMoved;
        Closed += (_, _) => { owner.LocationChanged -= OwnerMoved; owner.SizeChanged -= OwnerMoved; };
    }

    void OwnerMoved(object? s, EventArgs e) => Place();

    /// <summary>Bottom-right corner of the main window, where it covers the least.</summary>
    void Place()
    {
        if (Owner is null) return;
        // v2.0.6 (review): a maximized window's Left / Top are its old ones; ask where it is drawn (it can be on another monitor)
        var o = Owner.WindowState == WindowState.Maximized && PresentationSource.FromVisual(Owner)?.CompositionTarget is { } ct
            ? new Rect(ct.TransformFromDevice.Transform(Owner.PointToScreen(new Point(0, 0))), new Size(Owner.ActualWidth - 16, Owner.ActualHeight - 16)) : new Rect(Owner.Left, Owner.Top, Owner.ActualWidth, Owner.ActualHeight);
        Left = o.Right - ActualWidth - 16; Top = o.Bottom - ActualHeight - 16;
    }

    void Show(int i)
    {
        _i = Math.Clamp(i, 0, Steps.Length - 1);
        var st = Steps[_i];
        _title.Text = st.Title; _text.Text = st.Text;
        _count.Text = L.F($"{_i + 1} of {Steps.Length}");
        _back.IsEnabled = _i > 0;
        _next.Content = _i == Steps.Length - 1 ? L.T("Done") : L.T("Next");
        _go(st);
        Dispatcher.BeginInvoke(Place, System.Windows.Threading.DispatcherPriority.Loaded);
    }
}
