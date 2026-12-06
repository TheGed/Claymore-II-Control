using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using ClaymoreIIControl.Services;

namespace ClaymoreIIControl;

/// <summary>
/// One-page first-run setup: layout, numpad side, start with Windows (+ tray), starting look. Can be run again from Settings.
/// </summary>
public sealed class FirstRunWindow : Window
{
    readonly IniFile _ini;
    readonly AppSettings _app;
    readonly RadioButton _iso = new() { Content = L.T("ISO — tall Enter, short left Shift with an extra key next to it"), GroupName = "layout" };
    bool _layoutAuto, _layoutStart;
    readonly RadioButton _ansi = new() { Content = L.T("ANSI — wide Enter, long left Shift"), GroupName = "layout", Margin = new Thickness(0, 6, 0, 0) };
    readonly ComboBox _numpad = new() { Width = 220, HorizontalAlignment = HorizontalAlignment.Left };
    readonly CheckBox _start = new() { Content = L.T("Start keyboard lighting when I sign in"), IsChecked = true };
    readonly CheckBox _tray = new() { Content = L.T("Also put the Claymore II Control icon in the tray (quick switching)"), Margin = new Thickness(0, 6, 0, 0) };
    // v1.21 (review UX-7): every preset at once, two columns of radio buttons (the old list showed four rows, scrolled
    // and kept the grey list look in light themes)
    readonly System.Windows.Controls.Primitives.UniformGrid _looks = new() { Columns = 2, HorizontalAlignment = HorizontalAlignment.Left };
    string? _pick;                      // the preset picked; null = keep the current lighting

    /// <summary>True when the chosen look is "Sync with OpenRGB" (the caller then opens the Lighting page).</summary>
    public bool WantsOpenRgb { get; private set; }

    public FirstRunWindow(IniFile ini, AppSettings app)
    {
        _ini = ini; _app = app;
        Title = L.T("Welcome to Claymore II Control");

        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        _ini.Load();

        // layout: what's saved, else ISO (same default as the bridge; Windows can't tell the physical layout)
        string? layout = _ini.Get("keyboard", "layout");
        bool iso = layout is null || !layout.Equals("ansi", StringComparison.OrdinalIgnoreCase);
        (iso ? _iso : _ansi).IsChecked = true;
        // v1.25: "auto" (or nothing yet) stays auto unless the person picks the other layout here
        _layoutAuto = layout is null || layout.Equals("auto", StringComparison.OrdinalIgnoreCase);
        _layoutStart = iso;

        foreach (var (tag, text) in new[] { ("auto", L.T("Detect automatically")), ("left", L.T("Always left")), ("right", L.T("Always right")) })
            _numpad.Items.Add(new ComboBoxItem { Tag = tag, Content = text });
        string np = _ini.Get("keyboard", "numpad") ?? "auto";
        _numpad.SelectedItem = _numpad.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == np) ?? _numpad.Items[0];

        _start.IsChecked = StartupManager.GetDelaySeconds() is not null || !_app.FirstRunDone;
        _tray.IsChecked = StartupManager.TrayAtSignIn;          // v1.9.8: on by default (StartupManager.TrayDefault)

        foreach (var n in new string?[] { null }.Concat(ProfileStore.List()))
        {
            var rb = new RadioButton
            {
                GroupName = "firstrun-look", IsChecked = n is null, Margin = new Thickness(0, 0, 16, 6), MinWidth = 200,
                Content = new TextBlock { Text = n ?? L.T("Keep my current lighting"), TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 210 },
                ToolTip = n,
            };
            string? name = n;
            rb.Checked += (_, _) => _pick = name;
            _looks.Children.Add(rb);
        }

        var root = new StackPanel();
        root.Children.Add(new TextBlock { Text = L.T("Let's set up your Claymore II"), FontSize = 20, FontWeight = FontWeights.Bold });
        root.Children.Add(Hint(L.T("Everything here can be changed later in the app. Nothing needs admin rights.")));
        root.Children.Add(Section(L.T("1.  Keyboard layout")));
        root.Children.Add(_iso); root.Children.Add(_ansi);
        root.Children.Add(Section(L.T("2.  Numpad side")));
        root.Children.Add(_numpad);
        root.Children.Add(Hint(L.T("The Claymore II's numpad can be attached on either side; automatic detection works for most people.")));
        root.Children.Add(Section(L.T("3.  Start with Windows")));
        root.Children.Add(_start); root.Children.Add(_tray);
        root.Children.Add(Section(L.T("4.  Starting preset")));
        root.Children.Add(_looks);
        root.Children.Add(Hint(L.T("“Sync with OpenRGB” lets OpenRGB colour the keyboard together with the rest of your PC — you'll be taken to the Lighting page to add the keyboard to OpenRGB.")));

        var done = new Button { Content = L.T("Done"), Width = 110, IsDefault = true, Style = (Style)FindResource("AccentButtonStyle") };
        done.Click += (_, _) => Finish();
        var skip = new Button { Content = L.T("Skip"), Width = 90, IsCancel = true, Margin = new Thickness(8, 0, 0, 0) };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 20, 0, 0) };
        buttons.Children.Add(done); buttons.Children.Add(skip);
        root.Children.Add(buttons);
        Ui.MakeCardWindow(this, Title, root, 512, 512, showTitle: false);   // v1.19: the same look as every other dialog
    }

    static TextBlock Section(string t) => new() { Text = t, FontSize = 15, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 18, 0, 8) };
    static TextBlock Hint(string t) => Ui.Muted(new() { Text = t, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) });

    void Finish()
    {
        try
        {
            _ini.Load();
            bool isoNow = _iso.IsChecked == true;
            _ini.Set("keyboard", "layout", _layoutAuto && isoNow == _layoutStart ? "auto" : isoNow ? "iso" : "ansi");
            _ini.Set("keyboard", "numpad", (_numpad.SelectedItem as ComboBoxItem)?.Tag as string ?? "auto");
            _ini.Save();

            // keep an existing delay; otherwise start right after sign-in
            int? cur = StartupManager.GetDelaySeconds();
            string? err = StartupManager.Set(_start.IsChecked == true ? (cur ?? 0) : null);
            StartupManager.TrayAtSignIn = _tray.IsChecked == true;
            if (_tray.IsChecked == true && !_app.CloseToTray) { _app.CloseToTray = true; _app.AskedCloseBehaviour = true; }

            // the profile in use gets the picked look (v1.6: profiles name their look)
            SlotStore.EnsureCreated(_ini);
            if (_pick is string look && ProfileStore.Exists(look))
            {
                LookStore.SetLook(SlotStore.ActiveFromIni(_ini), look);
                _app.ActiveProfile = look;
                WantsOpenRgb = new IniFile(LookStore.FileOf(look)).Get("keyboard", "base") == "follow";
            }
            _app.Save();
            if (err is not null) Dialog.Info(this, L.T("Couldn't set up starting with Windows"), err);
            DialogResult = true;
        }
        catch (Exception ex) { Dialog.Info(this, L.T("Couldn't save"), ex.Message); }
    }
}
