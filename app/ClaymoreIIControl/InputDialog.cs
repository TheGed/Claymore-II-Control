using System.Windows;
using System.Windows.Controls;

namespace ClaymoreIIControl;

/// <summary>Small "enter a name" dialog. <paramref name="validate"/> returns an error message or null.</summary>
public sealed class InputDialog : Window
{
    readonly TextBox _box = new() { Width = 300 };
    readonly TextBlock _error = new() { Foreground = System.Windows.Media.Brushes.IndianRed, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) };
    public string Value => _box.Text.Trim();

    public InputDialog(string title, string prompt, string initial, Func<string, string?> validate)
    {
        Title = title;
        SizeToContent = SizeToContent.WidthAndHeight;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        _box.Text = initial;
        var ok = new Button { Content = "OK", Width = 90, IsDefault = true, Style = (Style)FindResource("AccentButtonStyle") };
        ok.Click += (_, _) =>
        {
            string? err = validate(Value);
            if (err is null) DialogResult = true; else _error.Text = err;
        };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
        buttons.Children.Add(ok);
        buttons.Children.Add(new Button { Content = "Cancel", Width = 90, IsCancel = true, Margin = new Thickness(8, 0, 0, 0) });
        var root = new StackPanel { Margin = new Thickness(20) };
        root.Children.Add(new TextBlock { Text = prompt, Margin = new Thickness(0, 0, 0, 6) });
        root.Children.Add(_box);
        root.Children.Add(_error);
        root.Children.Add(buttons);
        Content = root;
        Loaded += (_, _) => { _box.Focus(); _box.SelectAll(); };
    }
}
