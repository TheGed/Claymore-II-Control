using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ClaymoreIIControl;

/// <summary>The app's message box: follows the app theme (brushes from ThemeManager, Fluent buttons) instead of the
/// old Win32 MessageBox. Buttons say what they do ("Clear all", "Keep in tray"), never just OK / Yes / No.</summary>
public sealed class Dialog : Window
{
    int _result = -1;
    Button? _primaryBtn;

    Dialog(Window? owner, string title, string text, string[] buttons, int primary, bool danger, UIElement? extra = null)
    {
        if (owner is { IsLoaded: true }) { Owner = owner; WindowStartupLocation = WindowStartupLocation.CenterOwner; }
        else WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ShowInTaskbar = owner is null;

        var stack = new StackPanel();
        stack.Children.Add(Ui.Body(text));
        if (extra is not null) stack.Children.Add(extra);
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 20, 0, 0) };
        for (int i = 0; i < buttons.Length; i++)
        {
            int n = i;
            var b = new Button { Content = buttons[i], MinWidth = 96, Padding = new Thickness(14, 6, 14, 6), Margin = new Thickness(i == 0 ? 0 : 8, 0, 0, 0) };
            if (i == primary)
            {
                _primaryBtn = b;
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

    /// <summary>v1.19 developer check (--dialogshots): the dialog built but not shown.</summary>
    internal static Window Preview(Window? owner, string title, string text, string[] buttons, bool danger) =>
        new Dialog(owner, title, text, buttons, 0, danger);

    static int Show(Window? owner, string title, string text, string[] buttons, int primary, bool danger)
    {
        var d = new Dialog(owner, title, text, buttons, primary, danger);
        d.ShowDialog();
        return d._result;
    }

    /// <summary>True when the user picks <paramref name="action"/>; false on Cancel, Esc or the close button.</summary>
    public static bool Confirm(Window? owner, string title, string text, string action, bool danger = false) =>
        Show(owner, title, text, new[] { action, L.T("Cancel") }, 0, danger) == 0;

    /// <summary>Just a message with one button.</summary>
    public static void Info(Window? owner, string title, string text) => Show(owner, title, text, new[] { "OK" }, 0, false);

    /// <summary>v1.9: a list of check boxes (all ticked) plus <paramref name="action"/> / Cancel. Returns which are
    /// ticked, or null on Cancel / Esc / close. The action button is off while nothing is ticked.</summary>
    public static bool[]? Pick(Window? owner, string title, string text, string[] items, string action, bool[]? ticked = null, bool allowNone = false)
    {
        var list = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
        var boxes = items.Select((t, i) => new CheckBox { Content = t, IsChecked = ticked is null || (i < ticked.Length && ticked[i]), Margin = new Thickness(0, 2, 0, 2) }).ToArray();
        foreach (var b in boxes) list.Children.Add(b);
        var d = new Dialog(owner, title, text, new[] { action, L.T("Cancel") }, 0, false, list);
        void Update(object? s, RoutedEventArgs e)
        {
            bool any = boxes.Any(b => b.IsChecked == true);
            if (d._primaryBtn is not null) d._primaryBtn.IsEnabled = any || allowNone;
        }
        foreach (var b in boxes) { b.Checked += Update; b.Unchecked += Update; }
        d.Loaded += (_, _) => Update(null, new RoutedEventArgs());
        d.ShowDialog();
        return d._result == 0 ? boxes.Select(b => b.IsChecked == true).ToArray() : null;
    }

    /// <summary>v1.9.4: one of a list (radio buttons, the first picked) plus <paramref name="action"/> / Cancel.
    /// Returns the picked index, or -1 on Cancel / Esc / close.</summary>
    public static int PickOne(Window? owner, string title, string text, string[] items, string action)
    {
        var list = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
        var radios = items.Select((t, i) => new RadioButton { Content = t, IsChecked = i == 0, GroupName = "pickone", Margin = new Thickness(0, 2, 0, 2) }).ToArray();
        foreach (var r in radios) list.Children.Add(r);
        var d = new Dialog(owner, title, text, new[] { action, L.T("Cancel") }, 0, false, list);
        d.ShowDialog();
        return d._result == 0 ? Array.FindIndex(radios, r => r.IsChecked == true) : -1;
    }

    /// <summary>v1.9.14: one of a long list with a search box (e.g. the Start menu apps). Returns the picked index, or
    /// -1 on Cancel / Esc / close. Double-click picks too.</summary>
    public static int PickSearch(Window? owner, string title, string text, string[] items, string action)
    {
        var search = new TextBox { Margin = new Thickness(0, 12, 0, 8) };
        System.Windows.Automation.AutomationProperties.SetName(search, L.T("Search"));
        var list = new ListBox { Height = 300, Width = 420 };
        void Fill()
        {
            string q = search.Text.Trim();
            list.Items.Clear();
            for (int i = 0; i < items.Length; i++)
                if (q.Length == 0 || items[i].Contains(q, StringComparison.CurrentCultureIgnoreCase))
                    list.Items.Add(new ListBoxItem { Content = items[i], Tag = i });
            if (list.Items.Count > 0) list.SelectedIndex = 0;
        }
        search.TextChanged += (_, _) => Fill();
        Fill();
        var box = new StackPanel();
        box.Children.Add(search); box.Children.Add(list);
        var d = new Dialog(owner, title, text, new[] { action, L.T("Cancel") }, 0, false, box);
        list.MouseDoubleClick += (_, _) => { if (list.SelectedItem is not null) { d._result = 0; d.Close(); } };
        list.SelectionChanged += (_, _) => { if (d._primaryBtn is not null) d._primaryBtn.IsEnabled = list.SelectedItem is not null; };
        d.Loaded += (_, _) => search.Focus();
        d.ShowDialog();
        return d._result == 0 && list.SelectedItem is ListBoxItem it ? (int)it.Tag : -1;
    }

    /// <summary>Two choices plus Cancel: true = <paramref name="first"/>, false = <paramref name="second"/>, null = Cancel / Esc / close.</summary>
    public static bool? Choose(Window? owner, string title, string text, string first, string second) =>
        Show(owner, title, text, new[] { first, second, L.T("Cancel") }, 0, false) switch { 0 => true, 1 => false, _ => null };
}
