using System.Windows;
using System.Windows.Controls;

namespace ClaymoreIIControl.Pages;

/// <summary>v1.6 step 1: the page's controls; its logic still lives in MainWindow (handlers forward there).</summary>
public partial class ProfilesPage : UserControl
{
    public ProfilesPage() { InitializeComponent(); Services.L.Apply(this); }

    void ProfileIndicator_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.ProfileIndicator_Changed(sender, e); }
    void ProfileEditBattery_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.BatteryLights_Click(sender, e); }

    void OnbCopyLook_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.OnbCopyLook_Click(sender, e); }
    void OnbEdit_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.OnbEdit_Changed(sender, e); }
    void OnbEdit_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.OnbEdit_Click(sender, e); }
    void OnbPickColor_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.OnbPickColor_Click(sender, e); }
    void OnbSlider_Changed(object sender, RoutedPropertyChangedEventArgs<double> e) { if (MainWindow.Ready) MainWindow.Instance.OnbSlider_Changed(sender, e); }
    void OnbSlot_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.OnbSlot_Changed(sender, e); }
    void OnbSync_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.OnbSync_Click(sender, e); }
    void OnbTravel_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.OnbTravel_Click(sender, e); }
    void ProfileRename_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.ProfileRename_Click(sender, e); }
    void RogImport_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.RogImport_Click(sender, e); }
    void RogExport_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.RogExport_Click(sender, e); }
    void Profile_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.Profile_Changed(sender, e); }
    void Tabs_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.Tabs_Changed(sender, e); }
    void ProfileLook_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.ProfileLook_Changed(sender, e); }
    void ProfileMacro_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.ProfileMacro_Changed(sender, e); }
    void ProfileWheel_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.ProfileWheel_Changed(sender, e); }
    void ProfileEditKeys_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.ProfileEditKeys_Click(sender, e); }
    void ProfileEditWheel_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.ProfileEditWheel_Click(sender, e); }
    void ProfileEditOnboard_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.ProfileEditOnboard_Click(sender, e); }
    void OnbEditToggle_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.OnbEditToggle_Click(sender, e); }
    void ProfileEditLook_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.ProfileEditLook_Click(sender, e); }
}
