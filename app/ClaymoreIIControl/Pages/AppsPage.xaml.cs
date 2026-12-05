using System.Windows;
using System.Windows.Controls;

namespace ClaymoreIIControl.Pages;

/// <summary>v1.6 step 1: the page's controls; its logic still lives in MainWindow (handlers forward there).</summary>
public partial class AppsPage : UserControl
{
    public AppsPage()
    {
        InitializeComponent(); Services.L.Apply(this);
        // v1.24: Save rule follows what is typed in the program box
        AppExe.AddHandler(System.Windows.Controls.Primitives.TextBoxBase.TextChangedEvent, new TextChangedEventHandler((_, _) => { if (MainWindow.Ready) MainWindow.Instance.AppExeTyped(); }));
    }

    void AppBrowse_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.AppBrowse_Click(sender, e); }
    void AppExe_DropDownOpened(object sender, EventArgs e) { if (MainWindow.Ready) MainWindow.Instance.AppExe_DropDownOpened(sender, e); }
    void AppList_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.AppList_Changed(sender, e); }
    void AppRemove_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.AppRemove_Click(sender, e); }
    void AppSave_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.AppSave_Click(sender, e); }
    void AppProfile_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.AppProfile_Changed(sender, e); }
    void AppOwn_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.AppOwn_Changed(sender, e); }
    void AppAdd_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.AppAdd_Click(sender, e); }
    void AppRunningRefresh_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.FillRunning(); }
    void AppRunning_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.AppRunning_Changed(sender, e); }
    void AppCancel_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.AppCancel(); }             // v1.24
    void AppOpenRule_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.AppOpenRule(); }
    void AppExe_Selected(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.AppExe_Selected(); }
    void AppOwnEditLook_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.AppOwnEditLook_Click(sender, e); }
}
