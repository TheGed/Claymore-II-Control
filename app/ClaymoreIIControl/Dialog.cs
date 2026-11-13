using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ClaymoreIIControl;

/// <summary>The app's message box: follows the app theme (brushes from ThemeManager, Fluent buttons) instead of the
/// old Win32 MessageBox. Buttons say what they do ("Clear all", "Keep in tray"), never just OK / Yes / No.</summary>
public sealed class Dialog : Window
{
    int _result = -1;

    Dialog(Window? owner, string title, string text, string[] buttons, int primary, bool danger)
    {
        if (owner is { IsLoaded: true }) { Owner = owner; WindowStartupLocation = WindowStartupLocation.CenterOwner; }
        else WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ShowInTaskbar = owner is null;

        var stack = new StackPanel();
        stack.Children.Add(Ui.Body(text));
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 20, 0, 0) };
        for (int i = 0; i < buttons.Length; i++)
        {
            int n = i;
            var b = new Button { Content = buttons[i], MinWidth = 96, Padding = new Thickness(14, 6, 14, 6), Margin = new Thickness(i == 0 ? 0 : 8, 0, 0, 0) };
            if (i == primary)
            {
                b.IsDefault = true;
                if (danger) { b.Background = new SolidColorBrush(Color.FromRgb(0xC4, 0x2B, 0x1C)); b.Foreground = Brushes.White; b.BorderThickness = new Thickness(0); }
                else if (TryFindResource("AccentButtonStyle") is Style s) b.Style = s;
            }
            if (i == buttons.Length - 1) b.IsCancel = true;      // Esc = the last button (Cancel)
            b.Click += (_, _) => { _result = n; Close(); };
            row.Children.Add(b);
        }
        stack.Children.Add(row);
        Ui.MakeCardWindow(this, title, stack);
    }

    static int Show(Window? owner, string title, string text, string[] buttons, int primary, bool danger)
    {
        var d = new Dialog(owner, title, text, buttons, primary, danger);
        d.ShowDialog();
        return d._result;
    }

    /// <summary>True when the user picks <paramref name="action"/>; false on Cancel, Esc or the close button.</summary>
    public static bool Confirm(Window? owner, string title, string text, string action, bool danger = false) =>
        Show(owner, title, text, new[] { action, "Cancel" }, 0, danger) == 0;

    /// <summary>Just a message with one button.</summary>
    public static void Info(Window? owner, string title, string text) => Show(owner, title, text, new[] { "OK" }, 0, false);

    /// <summary>Two choices plus Cancel: true = <paramref name="first"/>, false = <paramref name="second"/>, null = Cancel / Esc / close.</summary>
    public static bool? Choose(Window? owner, string title, string text, string first, string second) =>
        Show(owner, title, text, new[] { first, second, "Cancel" }, 0, false) switch { 0 => true, 1 => false, _ => null };
}
