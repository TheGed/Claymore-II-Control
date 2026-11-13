using System.Windows;
using System.Windows.Controls;

namespace ClaymoreIIControl.Pages;

/// <summary>v1.6 step 1: the page's controls; its logic still lives in MainWindow (handlers forward there).</summary>
public partial class HomePage : UserControl
{
    public HomePage() { InitializeComponent(); }

    void Control_Changed(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.Control_Changed(sender, e); }
    void KeyboardCheck_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.KeyboardCheck_Click(sender, e); }
}
