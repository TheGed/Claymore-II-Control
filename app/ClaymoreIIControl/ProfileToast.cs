using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;

namespace ClaymoreIIControl;

/// <summary>v1.9.16 (user, 2026-11-30): a see-through card at the top centre of the screen when the profile changes -
/// the profile's number and name and what it holds (lighting, macro set, an app rule). It follows the app's theme and
/// accent colour, never takes the focus and lets clicks through (WS_EX_NOACTIVATE | WS_EX_TRANSPARENT), fades out
/// after about 2.5 s. Shown on the screen with the mouse pointer. Settings › Extras › Profile Pop-up.</summary>
sealed class ProfileToast : Window
{
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
    const int GWL_EXSTYLE = -20, WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000, WS_EX_LAYERED = 0x80000;
    static readonly IntPtr HWND_TOPMOST = new(-1);
    const uint SWP_NOSIZE = 0x1, SWP_NOACTIVATE = 0x10;

    readonly TextBlock _badge = new() { FontSize = 15, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    readonly TextBlock _title = new() { FontSize = 15, FontWeight = FontWeights.Bold, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 380 };
    readonly TextBlock _kicker = new() { FontSize = 11, Text = "PROFILE" };
    readonly WrapPanel _chips = new() { Margin = new Thickness(0, 6, 0, 0), MaxWidth = 440 };
    readonly Border _card;
    readonly DispatcherTimer _hide = new() { Interval = TimeSpan.FromSeconds(2.5) };
    IntPtr _hwnd;

    public ProfileToast()
    {
        WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; Topmost = true;
        ShowInTaskbar = false; ResizeMode = ResizeMode.NoResize; SizeToContent = SizeToContent.WidthAndHeight;
        ShowActivated = false; Focusable = false; IsHitTestVisible = false; Title = L.T("Profile");
        WindowStartupLocation = WindowStartupLocation.Manual; Left = -10000; Top = -10000;

        var badge = new Border { Width = 38, Height = 38, CornerRadius = new CornerRadius(10), Child = _badge, Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center };
        badge.SetResourceReference(Border.BackgroundProperty, "AccentBrush");
        _badge.SetResourceReference(TextBlock.ForegroundProperty, "AccentInkBrush");
        _title.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
        _kicker.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(_kicker); text.Children.Add(_title); text.Children.Add(_chips);
        var row = new DockPanel();
        DockPanel.SetDock(badge, Dock.Left);
        row.Children.Add(badge); row.Children.Add(text);
        _card = new Border
        {
            Child = row, CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(1), Padding = new Thickness(14, 12, 20, 12),
            Margin = new Thickness(16), MinWidth = 280
        };
        Content = Ui.Shadowed(_card, new DropShadowEffect { BlurRadius = 24, ShadowDepth = 4, Opacity = 0.35 });   // v1.22: sharp text
        _hide.Tick += (_, _) => { _hide.Stop(); FadeOut(); };
        SourceInitialized += (_, _) =>
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            SetWindowLong(_hwnd, GWL_EXSTYLE, GetWindowLong(_hwnd, GWL_EXSTYLE) | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_LAYERED);
        };
        SizeChanged += (_, _) => Place();
    }

    /// <summary>Shows (or refreshes) the card. Chips: short "label: value" texts under the name.</summary>
    public void Show(string number, string name, IEnumerable<(string Icon, string Text)> chips, string? kicker = null, double seconds = 2.5)
    {
        _kicker.Text = kicker ?? "PROFILE"; _hide.Interval = TimeSpan.FromSeconds(seconds);   // v2.0.0: the Pause key note uses it too
        // see-through, in the theme's colours: the card surface at ~85 %, the border in the accent colour
        var surf = (Application.Current.TryFindResource("SurfBrush") as SolidColorBrush)?.Color ?? Color.FromRgb(32, 32, 36);
        var acc = (Application.Current.TryFindResource("AccentBrush") as SolidColorBrush)?.Color ?? Color.FromRgb(0, 120, 215);
        _card.Background = new SolidColorBrush(Color.FromArgb(0xD9, surf.R, surf.G, surf.B));
        _card.BorderBrush = new SolidColorBrush(Color.FromArgb(0xB0, acc.R, acc.G, acc.B));
        _badge.Text = number; _title.Text = name;
        _chips.Children.Clear();
        foreach (var (icon, t) in chips)
        {
            var chip = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(8, 2, 9, 3), Margin = new Thickness(0, 0, 6, 4),
                                    Background = new SolidColorBrush(Color.FromArgb(0x33, acc.R, acc.G, acc.B)) };
            var tb = new TextBlock { FontSize = 12, Text = icon.Length > 0 ? icon + "  " + t : t, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 260 };
            tb.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
            chip.Child = tb;
            _chips.Children.Add(chip);
        }
        _chips.Visibility = _chips.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        BeginAnimation(OpacityProperty, null);
        if (!IsVisible) { Opacity = 0; base.Show(); }
        Place();
        BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(160)));
        _hide.Stop(); _hide.Start();
    }

    void FadeOut()
    {
        var a = new DoubleAnimation(0, TimeSpan.FromMilliseconds(450));
        a.Completed += (_, _) => { if (Opacity < 0.05) Hide(); };
        BeginAnimation(OpacityProperty, a);
    }

    /// <summary>Top centre of the work area of the screen with the mouse pointer (in pixels, so any DPI works).</summary>
    void Place()
    {
        if (_hwnd == IntPtr.Zero || !GetWindowRect(_hwnd, out var r)) return;
        var area = System.Windows.Forms.Screen.FromPoint(System.Windows.Forms.Cursor.Position).WorkingArea;
        int w = r.R - r.L;
        SetWindowPos(_hwnd, HWND_TOPMOST, area.Left + (area.Width - w) / 2, area.Top + 4, 0, 0, SWP_NOSIZE | SWP_NOACTIVATE);
    }
}
