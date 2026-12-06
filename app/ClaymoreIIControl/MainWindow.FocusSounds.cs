using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ClaymoreIIControl.Services;

namespace ClaymoreIIControl;

/// <summary>v1.9.5 Focus page extras (user): calm sounds per event + volume, the used-up keys colour, F-row brightness.</summary>
public partial class MainWindow
{
    bool _focusExtrasLoading;

    void LoadFocusExtras()
    {
        _focusExtrasLoading = true;
        try
        {
            FillSoundBox(FP.SoundEndBox, _app.FocusSoundEnd);
            FillSoundBox(FP.SoundBreakBox, _app.FocusSoundBreak);
            FillSoundBox(FP.SoundWarnBox, _app.FocusSoundWarn);
            FP.FocusVolumeSlider.Value = Math.Clamp(_app.FocusVolume, 0, 100);
            FP.FocusVolumeValue.Text = $"{_app.FocusVolume}%";
            FP.FocusBrightSlider.Value = Math.Clamp(_app.FocusBright, 10, 100);
            FP.FocusBrightValue.Text = $"{_app.FocusBright}%";
            string mode = _app.FocusSpent is "black" or "normal" ? _app.FocusSpent : "color";
            SelectByTag(FP.FocusSpentBox, mode);
            FP.FocusSpentColor.Visibility = mode == "color" ? Visibility.Visible : Visibility.Collapsed;
            FP.FocusSpentColor.Background = new SolidColorBrush(FromHex(Hex6(_app.FocusSpent, "202020")));
        }
        finally { _focusExtrasLoading = false; }
    }

    /// <summary>Off, the calm sounds made by the app, calm Windows sounds, the user's own file (if set) and "Your own file…".</summary>
    static void FillSoundBox(ComboBox box, string current)
    {
        box.Items.Clear();
        box.Items.Add(new ComboBoxItem { Content = L.T("Off"), Tag = "off" });
        foreach (var (id, label) in FocusSounds.Calm) box.Items.Add(new ComboBoxItem { Content = label, Tag = "calm:" + id });
        foreach (var (file, label) in FocusSounds.WindowsSounds()) box.Items.Add(new ComboBoxItem { Content = L.T("Windows: ") + label, Tag = "win:" + file });
        if (current.StartsWith("file:")) box.Items.Add(new ComboBoxItem { Content = FocusSounds.Label(current), Tag = current, ToolTip = current[5..] });
        box.Items.Add(new ComboBoxItem { Content = L.T("Your own file…"), Tag = "pick" });
        if (!box.Items.Cast<ComboBoxItem>().Any(i => (string)i.Tag == current)) current = "off";
        box.SelectedItem = box.Items.Cast<ComboBoxItem>().First(i => (string)i.Tag == current);
    }

    internal void FocusSound_Changed(object sender)
    {
        if (_focusExtrasLoading || sender is not ComboBox { Tag: string ev, SelectedItem: ComboBoxItem { Tag: string choice } }) return;
        if (choice == "pick")
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Title = L.T("Pick a Sound"), Filter = L.T("Sounds") + " (*.wav;*.mp3;*.wma;*.m4a)|*.wav;*.mp3;*.wma;*.m4a" };
            if (!UiTestMode.ShowDialog(dlg, this)) { LoadFocusExtras(); return; }
            choice = "file:" + dlg.FileName;
        }
        if (ev == "end") _app.FocusSoundEnd = choice; else if (ev == "break") _app.FocusSoundBreak = choice; else _app.FocusSoundWarn = choice;
        _app.Save();
        LoadFocusExtras();
        FocusSounds.Play(choice, _app.FocusVolume);
    }

    internal void FocusSoundTest(string ev) =>
        FocusSounds.Play(ev == "end" ? _app.FocusSoundEnd : ev == "break" ? _app.FocusSoundBreak : _app.FocusSoundWarn, _app.FocusVolume);

    internal void FocusVolume_Changed()
    {
        if (_focusExtrasLoading) return;
        _app.FocusVolume = (int)FP.FocusVolumeSlider.Value;
        FP.FocusVolumeValue.Text = $"{_app.FocusVolume}%";
        _app.Save();
    }

    internal void FocusBright_Changed()
    {
        if (_focusExtrasLoading) return;
        _app.FocusBright = (int)FP.FocusBrightSlider.Value;
        FP.FocusBrightValue.Text = $"{_app.FocusBright}%";
        _app.Save();
        _ = FocusNow();
    }

    internal void FocusSpent_Changed()
    {
        if (_focusExtrasLoading || FP.FocusSpentBox.SelectedItem is not ComboBoxItem { Tag: string mode }) return;
        if (mode == "color") { FocusSpentColor_Click(); return; }
        _app.FocusSpent = mode;
        _app.Save();
        LoadFocusExtras();
        _ = FocusNow();
    }

    internal void FocusSpentColor_Click()
    {
        string rec = Services.ColourLibrary.RecommendSpent(new[] { PhaseColor("focus"), PhaseColor("break"), PhaseColor("long") });
        var dlg = new ColorPickerWindow(FromHex(Hex6(_app.FocusSpent, rec)), _app.RecentColors, L.T("Elapsed time"),
            recommended: rec, recommendedWhy: L.T("Choose a dim colour that looks different from your focus and break colours")) { Owner = this };
        if (dlg.ShowDialog() == true) { _app.FocusSpent = ColorPickerWindow.Hex(dlg.SelectedColor); _app.Save(); }
        LoadFocusExtras();
        _ = FocusNow();
    }
}
