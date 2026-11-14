using System.Windows;
using System.Windows.Controls;

namespace ClaymoreIIControl.Pages;

/// <summary>v1.6 step 1: the page's controls; its logic still lives in MainWindow (handlers forward there).</summary>
public partial class DevicePage : UserControl
{
    public DevicePage() { InitializeComponent(); }

    void Check_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.Check_Click(sender, e); }
    void BatteryLights_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.BatteryLights_Click(sender, e); }
    void Combo_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.Combo_Changed(sender, e); }
    void KeyboardCheck_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.KeyboardCheck_Click(sender, e); }
    void Labels_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.Labels_Changed(sender, e); }
    void Layout_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.Layout_Changed(sender, e); }
    void LearnKeys_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.LearnKeys_Click(sender, e); }
    void Tabs_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.Tabs_Changed(sender, e); }
}
