using System.Windows;
using System.Windows.Controls;

namespace ClaymoreIIControl.Pages;

/// <summary>v1.6 step 1: the page's controls; its logic still lives in MainWindow (handlers forward there).</summary>
public partial class SettingsPage : UserControl
{
    public SettingsPage() { InitializeComponent(); Services.L.Apply(this); }

    void Language_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.Language_Changed(); }
    void LanguageRestart_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.LanguageRestart_Click(); }

    void Appearance_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.Appearance_Changed(sender, e); }
    void Close_Changed(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.Close_Changed(sender, e); }
    void FirstRun_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.FirstRun_Click(sender, e); }
    void OpenIni_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.OpenIni_Click(sender, e); }
    void OpenLogs_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.OpenLogs_Click(sender, e); }
    void OpenOpenRGB_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.OpenOpenRGB_Click(sender, e); }
    void OrgbBrowse_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.OrgbBrowse_Click(sender, e); }
    void OrgbDetect_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.OrgbDetect_Click(sender, e); }
    void OrgbProfile_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.OrgbProfile_Changed(sender, e); }
    void StartDelay_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.StartDelay_Changed(sender, e); }
    void Startup_Changed(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.Startup_Changed(sender, e); }
    void TrayAtSignIn_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.TrayAtSignIn_Click(sender, e); }
    void ClaymoreOnly_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.ClaymoreOnly_Click(sender, e); }
    void StuckGuard_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.StuckGuard_Click(sender, e); }
    void Tabs_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.Tabs_Changed(sender, e); }
    void OpenBatteryTab_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.OpenBatteryTab_Click(sender, e); }
    void SaveLogs_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.SaveLogs_Click(sender, e); }
    void Backup_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.Backup_Click(sender, e); }
    void GoLighting_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.GoLighting_Click(sender, e); }
    void Restore_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.Restore_Click(sender, e); }
    void OpenLink_Click(object sender, RoutedEventArgs e)      // v1.17 About links (GitHub page + path in Tag)
    {
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://github.com/" + Services.Updater.Repo + (string)((Button)sender).Tag) { UseShellExecute = true }); } catch { }
    }
    void Tour_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.Tour_Click(sender, e); }
    void UpdateAuto_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.UpdateAuto_Click(); }
    async void UpdateCheck_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) await MainWindow.Instance.CheckUpdates(true); }
    async void UpdateInstall_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) await MainWindow.Instance.InstallUpdate(); }
    void DriveConnect_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.DriveConnect(); }
    void DriveNow_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.DriveNow(); }
    void DriveRestore_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.DriveRestore(); }
    void DriveDisconnect_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.DriveDisconnect(); }
    void DriveAuto_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.DriveAuto_Click(); }
    void Extra_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.Extra_Click((CheckBox)sender); }
    void Popup_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.Popup_Click((CheckBox)sender); }
    void PopupTry_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.PopupTry_Click(); }
    void DriveClientSave_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.DriveClientSave(); }
}
