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
        new("Home", null, "Welcome to Claymore II Control",
            "This tour shows what each page does — about a minute. Home shows what the keyboard is doing right now. " +
            "On the dongle it also shows how good the wireless connection is. Edit Home lets you add, move, resize and hide " +
            "cards (the focus timer card too)."),
        new("Profiles", null, "Profiles",
            "Six profiles, the same six as the keyboard's own (Fn + 1…5 and Default, or the Active profile buttons at the top, " +
            "switch them). Each picks a lighting preset, a macro set, what the numpad wheel does and its own battery lights. " +
            "The Keyboard Memory card edits the lighting stored on the keyboard itself."),
        new("Lighting", null, "Lighting",
            "Presets with an effect (1–6 colours, or a ready-made palette), a solid colour, OpenRGB sync or Off. Picking " +
            "another preset previews it on the keyboard. Click any key on the map to give it a per-key colour; Keys & groups " +
            "colours whole sets of keys. The Battery lights tab sets what the 4 bars next to the ROG logo show."),
        new("Macros", null, "Macros & Wheel",
            "Click a key to change what it does: another key or shortcut, typed text, open a program or website, a media " +
            "key, the wheel, or the focus timer. Macro sets keep different jobs per profile."),
        new("Apps", null, "Apps & Games",
            "Pick a program and the keyboard switches to a profile while that program is in front — and back when it isn't."),
        new("Focus", null, "Focus Timer",
            "A Pomodoro timer. Switch focus mode on and F1–F12 count down; off, they show your lighting again. " +
            "Timer keys (suggested: M1 = start / pause, M2 = skip, M1 + M2 together = focus mode on / off) work it without " +
            "opening the app."),
        new("Device", null, "Device",
            "Battery level, voltage and charge reminders, the keyboard's own sleep timer, firmware versions with ASUS's " +
            "update steps, numpad side and layout, and the Keyboard check."),
        new("Settings", null, "Settings and the tray",
            "Themes, start with Windows, backup (also to Google Drive) and bug-report logs. Closing the window keeps the " +
            "lighting running; right-click the tray icon to switch profiles, effects and the focus timer. " +
            "This tour is under Settings › More › Show the app tour."),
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
        _title = Ui.Title(""); _title.FontSize = 14;
        _text = Ui.Body(""); _text.Margin = new Thickness(0, 6, 0, 0); _text.MinHeight = 80;
        _count = Ui.Foot("");
        body.Children.Add(_title); body.Children.Add(_text);
        var row = new DockPanel { Margin = new Thickness(0, 12, 0, 0) };
        _count.Margin = new Thickness(0); _count.VerticalAlignment = VerticalAlignment.Center;
        var close = new Button { Content = "Close", Margin = new Thickness(8, 0, 0, 0), IsCancel = true };
        close.Click += (_, _) => Close();
        _next = new Button { Content = "Next", MinWidth = 80, Margin = new Thickness(8, 0, 0, 0), IsDefault = true };
        if (TryFindResource("AccentButtonStyle") is Style s) _next.Style = s;
        _next.Click += (_, _) => { if (_i == Steps.Length - 1) Close(); else Show(_i + 1); };
        _back = new Button { Content = "Back", MinWidth = 70 };
        _back.Click += (_, _) => Show(_i - 1);
        foreach (var b in new[] { close, _next, _back }) { DockPanel.SetDock(b, Dock.Right); row.Children.Add(b); }
        row.Children.Add(_count);
        body.Children.Add(row);
        Ui.MakeCardWindow(this, "App tour", body, 380, 420);
        Loaded += (_, _) => { Place(); Show(0); };
        owner.LocationChanged += OwnerMoved; owner.SizeChanged += OwnerMoved;
        Closed += (_, _) => { owner.LocationChanged -= OwnerMoved; owner.SizeChanged -= OwnerMoved; };
    }

    void OwnerMoved(object? s, EventArgs e) => Place();

    /// <summary>Bottom-right corner of the main window, where it covers the least.</summary>
    void Place()
    {
        if (Owner is null) return;
        var o = Owner.WindowState == WindowState.Maximized ? SystemParameters.WorkArea : new Rect(Owner.Left, Owner.Top, Owner.ActualWidth, Owner.ActualHeight);
        Left = o.Right - ActualWidth - 16; Top = o.Bottom - ActualHeight - 16;
    }

    void Show(int i)
    {
        _i = Math.Clamp(i, 0, Steps.Length - 1);
        var st = Steps[_i];
        _title.Text = st.Title; _text.Text = st.Text;
        _count.Text = $"{_i + 1} of {Steps.Length}";
        _back.IsEnabled = _i > 0;
        _next.Content = _i == Steps.Length - 1 ? "Done" : "Next";
        _go(st);
        Dispatcher.BeginInvoke(Place, System.Windows.Threading.DispatcherPriority.Loaded);
    }
}
