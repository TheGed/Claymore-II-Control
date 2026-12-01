using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using ClaymoreIIControl.Services;

namespace ClaymoreIIControl;

/// <summary>v1.9.19 (F7): records key presses into a step macro ("seq:r1|+Ctrl|w80|+C|-C|-Ctrl") and edits it.
/// Only key presses inside this window are recorded (user decision: no recording in other programs). "Record delays"
/// (on by default) is chosen before recording; afterwards every wait can be changed or deleted, and so can every key
/// step. Repeat: once, n times, or again and again until the key is pressed again (pressing it while it plays stops it).</summary>
public sealed class MacroRecorderWindow : Window
{
    /// <summary>One step: Kind '+' (press), '-' (release) or 'w' (wait, Value = ms).</summary>
    public sealed class Step { public char Kind; public string Key = ""; public int Ms; }

    readonly List<Step> _steps = new();
    readonly StackPanel _list = new();
    readonly ScrollViewer _scroll;
    readonly TextBlock _empty, _status;
    readonly CheckBox _delays = new() { Content = L.T("Record delays"), IsChecked = true, VerticalAlignment = VerticalAlignment.Center,
        ToolTip = L.T("On: the pauses between your key presses are kept. Off: the keys follow each other at once (you can add waits afterwards).") };
    readonly Button _record = new() { Content = L.T("Record"), MinWidth = 110 };
    readonly ComboBox _repeat = new() { Width = 300 };
    readonly Func<string, Task> _command;
    readonly Stopwatch _clock = new();
    readonly HashSet<string> _down = new();
    readonly DispatcherTimer _pauseTimer = new() { Interval = TimeSpan.FromSeconds(20) };
    bool _recording;
    long _lastMs;

    /// <summary>The macro as a [keys] value (without "seq:"), set when OK is clicked.</summary>
    public string Value { get; private set; } = "";

    public MacroRecorderWindow(string key, string value, Func<string, Task> command)
    {
        _command = command;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        int repeat = Parse(value, _steps);

        var root = new StackPanel();
        root.Children.Add(Ui.Sub(L.F($"For {key}. Click Record and press the keys; only key presses in this window are recorded. Click Stop when you are done."), 0, 10));

        var top = new StackPanel { Orientation = Orientation.Horizontal };
        _record.Click += (_, _) => { if (_recording) StopRecording(); else StartRecording(); };
        top.Children.Add(_record);
        _delays.Margin = new Thickness(16, 0, 0, 0);
        top.Children.Add(_delays);
        root.Children.Add(top);
        _status = Ui.Sub("", 6, 4);
        root.Children.Add(_status);

        _empty = Ui.Sub(L.T("No steps yet."), 4, 4);
        root.Children.Add(_empty);
        _scroll = new ScrollViewer { Content = _list, MaxHeight = 300, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(0, 4, 0, 0) };
        AutomationName(_scroll, L.T("Steps"));
        root.Children.Add(_scroll);

        var edit = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
        var addWait = new Button { Content = L.T("Add a wait"), ToolTip = L.T("Adds a 100 ms wait at the end; change it in the list") };
        addWait.Click += (_, _) => { _steps.Add(new Step { Kind = 'w', Ms = 100 }); Rebuild(); _scroll.ScrollToEnd(); };
        var clear = new Button { Content = L.T("Delete all steps"), Margin = new Thickness(8, 0, 0, 0) };
        clear.Click += (_, _) => { _steps.Clear(); Rebuild(); };
        edit.Children.Add(addWait);
        edit.Children.Add(clear);
        root.Children.Add(edit);

        var rep = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 0) };
        rep.Children.Add(new TextBlock { Text = L.T("Plays"), Width = 60, VerticalAlignment = VerticalAlignment.Center });
        foreach (var (n, text) in new[] { (1, L.T("Once")), (2, L.T("2 times")), (3, L.T("3 times")), (5, L.T("5 times")), (10, L.T("10 times")), (0, L.T("Again and again until the key is pressed again")) })
            _repeat.Items.Add(new ComboBoxItem { Content = text, Tag = n });
        if (repeat is not (0 or 1 or 2 or 3 or 5 or 10)) _repeat.Items.Insert(_repeat.Items.Count - 1, new ComboBoxItem { Content = L.F($"{repeat} times"), Tag = repeat });
        _repeat.SelectedItem = _repeat.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (int)i.Tag == repeat) ?? _repeat.Items[0];
        AutomationName(_repeat, L.T("Plays"));
        rep.Children.Add(_repeat);
        root.Children.Add(rep);
        root.Children.Add(Ui.Foot(L.T("Pressing the key again while the macro plays stops it. Keys still held at the end are let go.")));

        var ok = new Button { Content = "OK", Width = 90, Style = (Style)FindResource("AccentButtonStyle") };
        ok.Click += (_, _) =>
        {
            StopRecording();
            if (_steps.Count(s => s.Kind != 'w') == 0) { _status.Text = L.T("Record at least one key first."); return; }
            Value = Build((int)((ComboBoxItem)_repeat.SelectedItem).Tag, _steps);
            DialogResult = true;
        };
        var cancel = new Button { Content = L.T("Cancel"), Width = 90, IsCancel = true, Margin = new Thickness(8, 0, 0, 0) };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
        buttons.Children.Add(ok);
        buttons.Children.Add(cancel);
        root.Children.Add(buttons);
        Ui.MakeCardWindow(this, L.T("Record a macro"), root, 480, 560);

        PreviewKeyDown += OnKeyDown;
        PreviewKeyUp += OnKeyUp;
        Deactivated += (_, _) => StopRecording();          // only this window records
        Closed += (_, _) => StopRecording();
        _pauseTimer.Tick += (_, _) => _ = _command("PAUSE 1");     // the bridge's pause lasts 30 s
        Rebuild();
    }

    static void AutomationName(DependencyObject o, string name) => System.Windows.Automation.AutomationProperties.SetName(o, name);

    // ---- recording ----------------------------------------------------------------------------------------
    void StartRecording()
    {
        _recording = true;
        _down.Clear();
        _lastMs = -1;
        _clock.Restart();
        _record.Content = L.T("Stop");
        _delays.IsEnabled = false;
        _status.Text = L.T("Recording… press the keys now.");
        _ = _command("PAUSE 1");          // the bridge would otherwise run macros instead of letting the keys through
        _pauseTimer.Start();
        Keyboard.Focus(_record);
    }

    void StopRecording()
    {
        if (!_recording) return;
        _recording = false;
        _pauseTimer.Stop();
        _ = _command("PAUSE 0");
        // a key still held when Stop was clicked: its release is added so the macro never leaves it pressed
        foreach (var k in _down.ToList()) _steps.Add(new Step { Kind = '-', Key = k });
        _down.Clear();
        _record.Content = L.T("Record again");
        _delays.IsEnabled = true;
        _status.Text = L.F($"{_steps.Count} steps recorded. Change or delete any step below.");
        Rebuild();
    }

    static int VkOf(KeyEventArgs e) => KeyInterop.VirtualKeyFromKey(e.Key == Key.System ? e.SystemKey : e.Key == Key.ImeProcessed ? e.ImeProcessedKey : e.Key);

    void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (!_recording) return;
        e.Handled = true;
        if (e.IsRepeat || KeyNames.FromVk(VkOf(e)) is not { } name || !_down.Add(name)) return;
        Add('+', name);
    }

    void OnKeyUp(object sender, KeyEventArgs e)
    {
        if (!_recording) return;
        e.Handled = true;
        if (KeyNames.FromVk(VkOf(e)) is not { } name || !_down.Remove(name)) return;
        Add('-', name);
    }

    void Add(char kind, string name)
    {
        if (_steps.Count >= 480) { StopRecording(); _status.Text = L.T("That is the most steps one macro can have."); return; }
        long now = _clock.ElapsedMilliseconds;
        if (_delays.IsChecked == true && _lastMs >= 0 && now - _lastMs > 0)
            _steps.Add(new Step { Kind = 'w', Ms = (int)Math.Min(60000, now - _lastMs) });
        _lastMs = now;
        _steps.Add(new Step { Kind = kind, Key = name });
        _status.Text = L.F($"Recording… {_steps.Count} steps.");
        Rebuild();
        _scroll.ScrollToEnd();
    }

    // ---- the step list ------------------------------------------------------------------------------------
    void Rebuild()
    {
        _list.Children.Clear();
        _empty.Visibility = _steps.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        for (int i = 0; i < _steps.Count; i++)
        {
            var s = _steps[i];
            int at = i;
            var row = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
            var del = new Button { Content = "✕", Padding = new Thickness(8, 2, 8, 2), ToolTip = L.T("Delete this step"), IsEnabled = !_recording };
            AutomationName(del, L.F($"Delete step {i + 1}"));
            del.Click += (_, _) => { _steps.RemoveAt(at); Rebuild(); };
            DockPanel.SetDock(del, Dock.Right);
            row.Children.Add(del);
            var left = new StackPanel { Orientation = Orientation.Horizontal };
            left.Children.Add(Ui.Themed(new TextBlock { Text = $"{i + 1}.", Width = 36, VerticalAlignment = VerticalAlignment.Center }, TextBlock.ForegroundProperty, "MutedBrush"));
            if (s.Kind == 'w')
            {
                left.Children.Add(new TextBlock { Text = L.T("Wait"), Width = 70, VerticalAlignment = VerticalAlignment.Center });
                var box = new TextBox { Text = s.Ms.ToString(), Width = 80, IsEnabled = !_recording };
                AutomationName(box, L.F($"Wait of step {i + 1} in milliseconds"));
                box.TextChanged += (_, _) => { if (int.TryParse(box.Text.Trim(), out int ms)) s.Ms = Math.Clamp(ms, 0, 60000); };
                box.LostFocus += (_, _) => box.Text = s.Ms.ToString();
                left.Children.Add(box);
                left.Children.Add(new TextBlock { Text = "ms", Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
            }
            else
            {
                left.Children.Add(new TextBlock { Text = s.Kind == '+' ? L.T("Press") : L.T("Release"), Width = 70, VerticalAlignment = VerticalAlignment.Center });
                left.Children.Add(new TextBlock { Text = s.Key, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
            }
            row.Children.Add(left);
            _list.Children.Add(row);
        }
    }

    // ---- the [keys] format ----------------------------------------------------------------------------------
    /// <summary>Reads "r1|+Ctrl|w80|-Ctrl" into steps; returns the repeat count (0 = until pressed again).</summary>
    public static int Parse(string value, List<Step> steps)
    {
        int repeat = 1;
        foreach (var raw in value.Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (raw.Length < 2) continue;
            char c = raw[0];
            if (c is 'r' or 'R' && int.TryParse(raw[1..], out int n)) repeat = Math.Clamp(n, 0, 99);
            else if (c is 'w' or 'W' && int.TryParse(raw[1..], out int ms)) steps.Add(new Step { Kind = 'w', Ms = Math.Clamp(ms, 0, 60000) });
            else if (c is '+' or '-') steps.Add(new Step { Kind = c, Key = raw[1..].Trim() });
        }
        return repeat;
    }

    public static string Build(int repeat, IEnumerable<Step> steps) =>
        "r" + repeat + string.Concat(steps.Select(s => "|" + (s.Kind == 'w' ? "w" + s.Ms : s.Kind + s.Key)));

    /// <summary>"plays 6 steps", "plays 6 steps 3 times", "plays 6 steps until pressed again".</summary>
    public static string Describe(string value)
    {
        var steps = new List<Step>();
        int r = Parse(value, steps);
        int keys = steps.Count(s => s.Kind == '+');
        string what = (keys == 1 ? L.T("plays a recorded macro (1 key)") : L.F($"plays a recorded macro ({keys} keys)"));
        return what + (r == 0 ? L.T(" until pressed again") : r > 1 ? L.F($" {r} times") : "");
    }
}
