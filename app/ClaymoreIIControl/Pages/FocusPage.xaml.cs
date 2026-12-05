using System.Windows;
using System.Windows.Controls;

namespace ClaymoreIIControl.Pages;

/// <summary>v1.9.4 focus timer page; its logic lives in MainWindow.Focus.cs (handlers forward there).</summary>
public partial class FocusPage : UserControl
{
    public FocusPage() { InitializeComponent(); Services.L.Apply(this); }

    void FocusStart_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.FocusStartPicked(); }
    void FocusSkip_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.FocusSkip(); }
    void FocusMode_Changed(object sender, RoutedEventArgs e) { if (MainWindow.Ready && sender is CheckBox c) MainWindow.Instance.FocusMode_Changed(c.IsChecked == true); }
    void FocusColor_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.FocusColor_Click(sender); }
    void FocusPhasePick_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.ShowFocus(); }   // v1.24
    void FocusMore_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.FocusMore((FrameworkElement)sender); }
    void FocusEnd_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.FocusEnd(); }
    void FocusBreakNow_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready && sender is Button { Tag: string p }) MainWindow.Instance.FocusStartNow(p); }
    void FocusSuggestedKeys_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.FocusSuggestedKeys(); }
    void FocusNum_Changed(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.FocusNum_Changed(sender); }
    void FocusNumSel_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.FocusNum_Changed(sender); }
    void FocusSwitch_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.FocusSwitch_Click(sender); }
    void FocusDatePick_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready && sender is DatePicker p && p.SelectedDate is DateTime d) MainWindow.Instance.FocusPickDay(d, fromPicker: true); }
    void FocusWeekMove_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.FocusWeekMove(int.Parse((string)((Button)sender).Tag)); }
    void Tabs_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.Tabs_Changed(sender, e); }
    void LockOn_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.LockOn_Click(); }
    void LockAdd_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.LockAdd_Click((Button)sender); }
    void LockRemove_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.LockRemove_Click(); }
    void LockList_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.LockList_Changed(); }
    void FocusAuto_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.FocusAuto_Changed(sender); }
    void FlashLight_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.FlashLight_Changed(sender); }
    void FocusTryFlash_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.FocusTryFlash(); }
    void FocusDefaults_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.FocusDefaults(); }
    void FocusOpenLog_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.FocusOpenLog(); }
    void FocusSpent_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.FocusSpent_Changed(); }
    void FocusSpentColor_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.FocusSpentColor_Click(); }
    void FocusBright_Changed(object sender, RoutedPropertyChangedEventArgs<double> e) { if (MainWindow.Ready) MainWindow.Instance.FocusBright_Changed(); }
    void FocusVolume_Changed(object sender, RoutedPropertyChangedEventArgs<double> e) { if (MainWindow.Ready) MainWindow.Instance.FocusVolume_Changed(); }
    void FocusSound_Changed(object sender, SelectionChangedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.FocusSound_Changed(sender); }
    void FocusSoundTest_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready && sender is Button { Tag: string t }) MainWindow.Instance.FocusSoundTest(t); }
    void FocusClearLog_Click(object sender, RoutedEventArgs e) { if (MainWindow.Ready) MainWindow.Instance.FocusClearLog(); }
}
