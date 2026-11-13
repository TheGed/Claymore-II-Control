using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using ClaymoreIIControl.Services;

namespace ClaymoreIIControl;

/// <summary>
/// "Learn the numpad keys": the numpad's M1–M4 keys and wheel send codes that aren't documented (UNVERIFIED what they
/// send). The bridge keeps what the keyboard sends while this window is open (LEARN ON / GET / OFF) — only events that
/// don't come with an ordinary key, in memory, never logged. The user presses each key once; the codes are stored as
/// [special] in the bridge settings. Once confirmed on a real keyboard they become built-in defaults for everyone.
/// A last, optional step checks whether the keyboard reports switching profiles with its own keys.
/// </summary>
public sealed class LearnKeysWindow : Window
{
    readonly BridgeClient _bridge;
    readonly IniFile _ini;
    readonly TextBlock _title = new() { FontSize = 20, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
    readonly TextBlock _text = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 6) };
    readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0), FontSize = 15 };
    readonly TextBox _summary = new() { IsReadOnly = true, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0), Visibility = Visibility.Collapsed, FontFamily = new System.Windows.Media.FontFamily("Consolas") };
    readonly Button _back = new() { Content = "Back", Width = 90 };
    readonly Button _skip = new() { Content = "Skip", Width = 90, Margin = new Thickness(8, 0, 0, 0) };
    readonly Button _save = new() { Content = "Save", Width = 110, Margin = new Thickness(8, 0, 0, 0), Visibility = Visibility.Collapsed, IsDefault = true };
    readonly DispatcherTimer _poll = new() { Interval = TimeSpan.FromMilliseconds(250) };
    readonly string?[] _codes = new string?[KeyboardLayout.SpecialKeys.Length];
    readonly List<string> _profileNotes = new();
    int _step, _baseN = -1, _baseProfile = -1;
    DateTime _stepStart;
    bool _busy, _saved;

    int Steps => KeyboardLayout.SpecialKeys.Length + 1;          // + the optional profile-switch check

    public LearnKeysWindow(BridgeClient bridge, IniFile ini)
    {
        _bridge = bridge; _ini = ini;
        Title = "Learn the numpad keys";
        Width = 560; SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        _save.Style = (Style)FindResource("AccentButtonStyle");
        _back.Click += (_, _) => { if (_step > 0) ShowStep(_step - 1); };
        _skip.Click += (_, _) => ShowStep(_step + 1);
        _save.Click += (_, _) => Save();
        var cancel = new Button { Content = "Cancel", Width = 90, IsCancel = true, Margin = new Thickness(8, 0, 0, 0) };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 20, 0, 0) };
        buttons.Children.Add(_back); buttons.Children.Add(_skip); buttons.Children.Add(_save); buttons.Children.Add(cancel);
        var root = new StackPanel { Margin = new Thickness(24) };
        root.Children.Add(_title); root.Children.Add(_text); root.Children.Add(_status); root.Children.Add(_summary); root.Children.Add(buttons);
        Content = root;

        _poll.Tick += async (_, _) => await Poll();
        Loaded += async (_, _) =>
        {
            string? r = await _bridge.CommandAsync("LEARN ON");
            if (r is null) { _title.Text = "The bridge isn't running"; _text.Text = "Start Claymore II Control's bridge (it runs at sign-in) and try again."; _skip.IsEnabled = false; return; }
            ShowStep(0);
            _poll.Start();
        };
        Closed += async (_, _) => { _poll.Stop(); await _bridge.CommandAsync("LEARN OFF"); };
    }

    void ShowStep(int step)
    {
        _step = step; _baseN = -1; _stepStart = DateTime.UtcNow;
        _back.IsEnabled = step > 0;
        if (step >= Steps) { ShowSummary(); return; }
        _summary.Visibility = Visibility.Collapsed; _save.Visibility = Visibility.Collapsed; _skip.Visibility = Visibility.Visible;
        if (step == Steps - 1)
        {
            _title.Text = "Optional: switch the profile on the keyboard (Fn + 1 … 6)";
            _text.Text = "Press Fn + another number (Fn + 1 … Fn + 6 pick profiles 1–6) once. This checks whether the keyboard tells Claymore II Control right away. Press Finish when done.";
            _status.Text = "Waiting…";
            _skip.Content = "Finish";
            return;
        }
        var (_, label) = KeyboardLayout.SpecialKeys[step];
        _title.Text = $"Step {step + 1} of {Steps - 1}: {label}";
        _text.Text = label.StartsWith("Wheel")
            ? $"{label.Replace("Wheel: ", "Wheel — ")}, one notch / once. Press only this, no other key."
            : $"Press {label.Replace(" (numpad)", "")} on the numpad once (the programmable keys). Press only this key.";
        _status.Text = _codes[step] is { } c ? $"Stored before: {c}. Press it again to replace, or Skip to keep it." : "Waiting for the key…";
        _skip.Content = "Skip";
    }

    async Task Poll()
    {
        if (_busy || _step >= Steps) return;
        _busy = true;
        try
        {
            string? r = await _bridge.CommandAsync("LEARN GET");
            if (r is null || !r.StartsWith("LEARN n=")) return;
            var kv = r.Split(' ', StringSplitOptions.RemoveEmptyEntries).Skip(1).Select(p => p.Split('=', 2)).Where(p => p.Length == 2)
                      .ToDictionary(p => p[0], p => p[1]);
            int n = int.TryParse(kv.GetValueOrDefault("n"), out int nn) ? nn : 0;
            int prof = int.TryParse(kv.GetValueOrDefault("profile"), out int pp) ? pp : -1;
            var ev = (kv.GetValueOrDefault("ev") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries);
            if (_baseN < 0) { _baseN = n; _baseProfile = prof; return; }
            int fresh = Math.Min(n - _baseN, ev.Length);

            if (_step == Steps - 1)
            {
                if (prof != _baseProfile && prof > 0) { _profileNotes.Add($"profile reported: {_baseProfile} → {prof}"); _baseProfile = prof; }
                if (fresh > 0) { _profileNotes.AddRange(ev.Skip(ev.Length - fresh)); _baseN = n; }
                _status.Text = _profileNotes.Count == 0 ? "Waiting…" : "Seen: " + string.Join(", ", _profileNotes) + "  — press Finish.";
                return;
            }
            if (fresh <= 0)
            {
                if ((DateTime.UtcNow - _stepStart).TotalSeconds > 12 && _codes[_step] is null)
                    _status.Text = "Nothing arrived yet. The key may send nothing until it's set up by ASUS software, or it sends an ordinary key (then it can be remapped directly). Press it again, or Skip.";
                return;
            }
            string code = ev[ev.Length - fresh];                  // the first new event = the press
            _baseN = n;
            int dup = Array.FindIndex(_codes, c => c == code);
            if (dup >= 0 && dup != _step)
            {
                _status.Text = $"That's the same code as {KeyboardLayout.SpecialKeys[dup].Label} ({code}). Press {KeyboardLayout.SpecialKeys[_step].Label} again, or Skip.";
                return;
            }
            _codes[_step] = code;
            _status.Text = $"✔ Got it: {code}";
            int was = _step;
            await Task.Delay(700);
            if (_step == was) ShowStep(_step + 1);
        }
        finally { _busy = false; }
    }

    void ShowSummary()
    {
        _poll.Stop();
        _title.Text = "Done";
        int found = _codes.Count(c => c is not null);
        _text.Text = found == 0
            ? "No key sent anything Claymore II Control can recognise. Nothing is changed."
            : $"{found} of {_codes.Length} found. Press Save; then the keys appear in the macro editor's key list and can get macros in every macro set.";
        var lines = KeyboardLayout.SpecialKeys.Select((k, i) => $"{k.Name} = {_codes[i] ?? "(skipped)"}").ToList();
        lines.Add("Profile switch: " + (_profileNotes.Count == 0 ? "nothing seen" : string.Join(", ", _profileNotes)));
        _summary.Text = string.Join(Environment.NewLine, lines);
        _summary.Visibility = Visibility.Visible;
        _status.Text = "These codes are kept in your settings ([special]); once they're confirmed they can be built in, so other people won't need this step.";
        _skip.Visibility = Visibility.Collapsed;
        _save.Visibility = found > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    void Save()
    {
        if (_saved) return;
        try
        {
            _ini.Load();
            for (int i = 0; i < _codes.Length; i++)
                if (_codes[i] is { } c) _ini.Set("special", KeyboardLayout.SpecialKeys[i].Name, c);
            _ini.Save();
            _saved = true;
            DialogResult = true;
        }
        catch (Exception ex) { _status.Text = "Couldn't save: " + ex.Message; }
    }
}
