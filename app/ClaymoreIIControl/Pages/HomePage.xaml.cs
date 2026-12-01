using System.Windows;
using System.Windows.Controls;

namespace ClaymoreIIControl.Pages;

/// <summary>v1.6 step 1: the page's controls; its logic still lives in MainWindow (handlers forward there).</summary>
public partial class HomePage : UserControl
{
    public HomePage() { InitializeComponent(); Services.L.Apply(this); }

    void Control_Changed(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.Control_Changed(sender, e); }
    void KeyboardCheck_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.KeyboardCheck_Click(sender, e); }
    void HomeEdit_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.HomeEdit_Click(sender, e); }
    void HomeDarkFix_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.HomeDarkFix_Click(); }   // v1.9.18 F1
    void HomeReset_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.HomeReset_Click(sender, e); }
    void HomeAdd_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.HomeAdd_Click(sender, e); }
    void HomeEditLook_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.HomeEditLook_Click(sender, e); }
    void HomeDevice_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.HomeDevice_Click(sender, e); }
    void HomeProfiles_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.HomeProfiles_Click(sender, e); }
    void HomeQuickPick_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.HomeQuickPick_Click(sender, e); }
    void HomeMacros_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.HomeMacros_Click(sender, e); }
    void HomeMacrosOn_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready && sender is CheckBox c) MainWindow.Instance.HomeMacrosOn(c.IsChecked == true); }
    void HomeFocusStart_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.FocusToggle(); }
    void HomeFocusSkip_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.FocusSkip(); }
    void HomeFocusMode_Changed(object sender, RoutedEventArgs e) { if (MainWindow.Ready && sender is CheckBox c) MainWindow.Instance.FocusMode_Changed(c.IsChecked == true); }
}
