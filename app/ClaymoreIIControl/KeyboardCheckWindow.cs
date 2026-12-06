using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using ClaymoreIIControl.Services;

namespace ClaymoreIIControl;

/// <summary>
/// "Keyboard Check": lets the user see, without any tools, (1) which profile the keyboard reports right now (Fn + 1…6),
/// (2) that M1–M4 and the wheel are recognised (tiles light up, with the macro that runs), and optionally (3) what
/// the keyboard sends that isn't an ordinary key (bridge LEARN mode, in memory; macros are paused meanwhile). The list
/// can be saved to keyboard-check.txt when the user presses Save, so it can be looked at later.
/// </summary>
public sealed class KeyboardCheckWindow : Window
{
    readonly BridgeClient _bridge;
    readonly Func<string, string?> _actionOf;
    readonly DispatcherTimer _poll = new() { Interval = TimeSpan.FromMilliseconds(300) };
    readonly TextBlock _profile = new() { FontSize = 20, FontWeight = FontWeights.Bold };
    readonly TextBlock _profileHint = new() { TextWrapping = TextWrapping.Wrap };
    readonly Dictionary<string, (Border tile, TextBlock text, int count, DateTime lit)> _tiles = new();
    readonly CheckBox _raw = new() { Content = L.T("4. Show the raw codes the keyboard sends (only needed if something above doesn't react) — macros are paused while this is on"), Margin = new Thickness(0, 16, 0, 0) };
    readonly ListBox _events = new() { Height = 150, Margin = new Thickness(0, 6, 0, 0), FontFamily = new FontFamily("Consolas") };
    readonly Button _save = new() { Content = L.T("Save the list to a file"), Margin = new Thickness(0, 6, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, IsEnabled = false };
    readonly TextBlock _msg = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) };
    readonly List<string> _log = new();
    // v1.24.2 wheel speed (bridge WHEEL MEASURE): the bridge lets go of the wheel while measuring
    readonly Button _wheelBtn = new() { Content = L.T("Start measuring"), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 8, 0, 0) };
    readonly TextBlock _wheelNow = new() { Margin = new Thickness(0, 8, 0, 0) };
    readonly ProgressBar _wheelBar = new() { Maximum = 40, Height = 6, Margin = new Thickness(0, 4, 0, 0) };
    readonly TextBlock _wheelTurns = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) };
    readonly TextBlock _wheelResult = new() { TextWrapping = TextWrapping.Wrap, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 4, 0, 0) };
    bool _measuring;
    int _wheelLogged;                                   // finished turns already written to the list
    int _lastProfile = -2, _rawN = -1;
    bool _busy;

    public KeyboardCheckWindow(BridgeClient bridge, Func<string, string?> actionOf)
    {
        _bridge = bridge; _actionOf = actionOf;
        Title = L.T("Keyboard Check");

        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        Ui.Muted(_profileHint); Ui.Muted(_msg);
        // v1.19: the long check box text wraps instead of running out of the window
        _raw.Content = new TextBlock { Text = (string)_raw.Content, TextWrapping = TextWrapping.Wrap };

        var root = new StackPanel();
        root.Children.Add(Title2(L.T("1. Profiles: Fn + 1 … Fn + 6")));
        root.Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap, Text = L.T("Press Fn + 1, then Fn + 2 … Fn + 6. A tile lights up when Claymore II Control sees the keys; the line below shows the profile the keyboard is on now (it should follow within a second).") });
        var fnTiles = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        for (int i = 1; i <= 6; i++)
        {
            var t = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 12 };
            var b = new Border { Width = 86, Height = 46, Margin = new Thickness(0, 0, 6, 6), Padding = new Thickness(6, 3, 6, 3), CornerRadius = new CornerRadius(6),
                                 BorderThickness = new Thickness(1), Child = t };
            b.SetResourceReference(Border.BorderBrushProperty, "LineBrush");     // v1.19: theme line colour (was white, unseen in light themes)
            fnTiles.Children.Add(b);
            _tiles["Fn" + i] = (b, t, -1, DateTime.MinValue);
        }
        root.Children.Add(fnTiles);
        root.Children.Add(_profile);
        root.Children.Add(_profileHint);

        root.Children.Add(Title2(L.T("2. Numpad keys")));
        root.Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap, Text = L.T("Press M1–M4 and turn the wheel. A tile lights up when the key is recognised and shows the macro it runs (from the key set of the profile in use).") });
        var tiles = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        foreach (var (name, label) in KeyboardLayout.SpecialKeys)
        {
            var t = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 12 };
            var b = new Border { Width = 175, Height = 58, Margin = new Thickness(0, 0, 8, 8), Padding = new Thickness(8, 4, 8, 4), CornerRadius = new CornerRadius(6),
                                 BorderThickness = new Thickness(1), Child = t };
            b.SetResourceReference(Border.BorderBrushProperty, "LineBrush");     // v1.19: theme line colour (was white, unseen in light themes)
            tiles.Children.Add(b);
            _tiles[name] = (b, t, -1, DateTime.MinValue);
        }
        root.Children.Add(tiles);

        root.Children.Add(Title2(L.T("3. Wheel speed")));
        root.Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap, Text = L.T("Shows whether the keyboard's own volume wheel speeds up when you turn it fast. While measuring, Claymore II Control lets go of the wheel, so it changes the volume. Turn it one full turn slowly, then one full turn fast, starting and stopping at the same spot.") });
        root.Children.Add(_wheelBtn);
        root.Children.Add(_wheelNow);
        root.Children.Add(_wheelBar);
        root.Children.Add(_wheelTurns);
        root.Children.Add(_wheelResult);
        Ui.Muted(_wheelTurns);
        ShowWheelRows(false);

        root.Children.Add(_raw);
        root.Children.Add(_events);
        root.Children.Add(_save);
        root.Children.Add(_msg);
        var close = new Button { Content = L.T("Close"), Width = 90, IsCancel = true, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 16, 0, 0) };
        close.Click += (_, _) => Close();
        root.Children.Add(close);
        Ui.MakeCardWindow(this, Title, root, 572, 572);   // v1.19: the same look as every other dialog

        _events.Visibility = _save.Visibility = Visibility.Collapsed;   // v1.24.2: the list only when it's wanted (window height)
        _raw.Checked += async (_, _) => { _events.Visibility = _save.Visibility = Visibility.Visible; _rawN = -1; await _bridge.CommandAsync("LEARN ON"); Add(L.T("— started —")); };
        _raw.Unchecked += async (_, _) => await _bridge.CommandAsync("LEARN OFF");
        _save.Click += (_, _) => Save();
        _wheelBtn.Click += async (_, _) =>
        {
            _measuring = !_measuring;
            _wheelBtn.Content = _measuring ? L.T("Stop measuring") : L.T("Start measuring");
            await _bridge.CommandAsync(_measuring ? "WHEEL MEASURE ON" : "WHEEL MEASURE OFF");
            if (_measuring) { _wheelTurns.Text = ""; _wheelResult.Text = ""; _wheelNow.Text = L.T("Turn the wheel…"); _wheelLogged = 0; Add(L.T("Wheel speed: measuring")); }
            else if (_wheelResult.Text.Length > 0) Add(_wheelResult.Text);
            _wheelBar.Value = 0;
            ShowWheelRows(_measuring);
        };
        _poll.Tick += async (_, _) => await Poll();
        Loaded += (_, _) => { ShowTiles(); _poll.Start(); };
        Closed += async (_, _) => { _poll.Stop(); if (_raw.IsChecked == true) await _bridge.CommandAsync("LEARN OFF"); if (_measuring) await _bridge.CommandAsync("WHEEL MEASURE OFF"); };
    }

    static TextBlock Title2(string t) => new() { Text = t, FontSize = 15, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 14, 0, 4) };

    void ShowTiles()
    {
        for (int i = 1; i <= 6; i++)
        {
            var (b, t, count, lit) = _tiles["Fn" + i];
            b.Background = (DateTime.UtcNow - lit).TotalMilliseconds < 900 ? new SolidColorBrush(Color.FromRgb(30, 140, 70)) : Brushes.Transparent;
            t.Text = L.F($"Fn + {i}\n") + (count > 0 ? L.F($"Seen {count}×") : L.T("Not yet"));
        }
        foreach (var (name, label) in KeyboardLayout.SpecialKeys)
        {
            var (b, t, count, lit) = _tiles[name];
            string? a = _actionOf(name);
            bool on = (DateTime.UtcNow - lit).TotalMilliseconds < 700;
            b.Background = on ? new SolidColorBrush(Color.FromRgb(30, 140, 70)) : Brushes.Transparent;
            t.Text = $"{label}\n" + (count > 0 ? L.F($"Pressed {count}× ") : L.T("Not pressed yet ")) + (a is { Length: > 0 } ? $"→ {a}" : L.T("(no macro)"));
        }
    }

    /// <summary>The live rows show only while measuring; finished turns and the result stay after Stop.</summary>
    void ShowWheelRows(bool measuring)
    {
        _wheelNow.Visibility = _wheelBar.Visibility = measuring ? Visibility.Visible : Visibility.Collapsed;
        _wheelTurns.Visibility = measuring || _wheelTurns.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        _wheelResult.Visibility = measuring || _wheelResult.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    async Task PollWheel()
    {
        string? r = await _bridge.CommandAsync("WHEEL MEASURE GET");
        if (r is null || !r.StartsWith("WHEEL rate=")) return;
        var kv = r.Split(' ', StringSplitOptions.RemoveEmptyEntries).Skip(1).Select(p => p.Split('=', 2)).Where(p => p.Length == 2).ToDictionary(p => p[0], p => p[1]);
        int rate = int.TryParse(kv.GetValueOrDefault("rate"), out int rt) ? rt : 0;
        _wheelNow.Text = L.F($"Now: {rate} steps a second");
        _wheelBar.Value = Math.Min(rate, _wheelBar.Maximum);
        var turns = new List<(int steps, double sec, bool up)>();
        foreach (var t in (kv.GetValueOrDefault("turns") ?? "-").Split(';'))
        {
            var a = t.Split(':');
            if (a.Length == 2 && int.TryParse(a[0].TrimStart('+', '-'), out int st) && int.TryParse(a[1], out int ms)) turns.Add((st, Math.Max(ms, 1) / 1000.0, !a[0].StartsWith('-')));
        }
        int total = int.TryParse(kv.GetValueOrDefault("n"), out int tt) ? tt : turns.Count;
        var lines = new List<string>();
        for (int i = 0; i < turns.Count; i++)
        {
            var (st, sec, up) = turns[i];
            // numbered over the whole measurement (the bridge keeps the last 6); ↑ / ↓ = direction
            lines.Add((up ? "↑ " : "↓ ") + L.F($"Turn {total - turns.Count + i + 1}: {st} steps in {sec:0.0} s ({st / sec:0} a second)"));
        }
        _wheelTurns.Text = string.Join("\n", lines);
        // v1.24.2: finished turns also go to the list, so "Save the list to a file" keeps them
        int n = int.TryParse(kv.GetValueOrDefault("n"), out int tn) ? tn : 0;
        for (int i = Math.Max(0, lines.Count - (n - _wheelLogged)); i < lines.Count && n > _wheelLogged; i++) Add(lines[i]);
        _wheelLogged = n;
        if (turns.Count < 2) { _wheelResult.Text = turns.Count == 1 ? L.T("Now one full turn at a clearly different speed.") : ""; return; }
        var slow = turns.MinBy(t => t.steps / t.sec); var fast = turns.MaxBy(t => t.steps / t.sec);
        if (fast.steps / fast.sec < 2 * (slow.steps / slow.sec)) _wheelResult.Text = L.T("Now one full turn at a clearly different speed.");
        else if (fast.steps >= 1.3 * slow.steps) _wheelResult.Text = L.F($"The fast turn gave more steps ({fast.steps} instead of {slow.steps}): the keyboard speeds the wheel up itself.");
        else _wheelResult.Text = L.F($"Fast and slow turns gave about the same number of steps ({fast.steps} and {slow.steps}): the keyboard doesn't speed the wheel up, it only sends the steps faster.");
    }

    void Add(string line)
    {
        string l = $"{DateTime.Now:HH:mm:ss}  {line}";
        _log.Add(l);
        _events.Items.Add(l);
        _events.ScrollIntoView(l);
        _save.IsEnabled = true;
        _events.Visibility = _save.Visibility = Visibility.Visible;
    }

    async Task Poll()
    {
        if (_busy) return;
        _busy = true;
        try
        {
            string? r = await _bridge.CommandAsync("KEYS");
            if (r is null || !r.StartsWith("KEYS")) { _profile.Text = L.T("The background helper isn't running"); return; }
            var kv = r.Split(' ', StringSplitOptions.RemoveEmptyEntries).Skip(1).Select(p => p.Split('=', 2)).Where(p => p.Length == 2).ToDictionary(p => p[0], p => p[1]);
            int prof = int.TryParse(kv.GetValueOrDefault("profile"), out int p) ? p : -1;
            int slot = int.TryParse(kv.GetValueOrDefault("slot"), out int sl) ? sl : 0;
            _profile.Text = prof is >= 1 and <= SlotStore.Count ? L.F($"Keyboard reports: profile {prof}  ({SlotStore.Name(prof)})") : L.T("Keyboard reports: —");
            bool onboard = kv.GetValueOrDefault("control") == "onboard";
            _profileHint.Text = (onboard ? L.T("Stored lighting: the keyboard switches its own profiles.") : L.T("This app controls the lights: it switches the profile when it sees Fn + number."))
                              + (slot > 0 && slot != prof && !onboard ? L.F($" In use right now: profile {slot} (an app rule).") : "");
            var fn = (kv.GetValueOrDefault("fn") ?? "").Split(',');
            for (int i = 0; i < 6 && i < fn.Length; i++)
            {
                if (!int.TryParse(fn[i], out int c)) continue;
                var tile = _tiles["Fn" + (i + 1)];
                if (tile.count >= 0 && c > tile.count) { tile.lit = DateTime.UtcNow; Add(L.F($"Fn + {i + 1} seen")); }
                tile.count = c;
                _tiles["Fn" + (i + 1)] = tile;
            }
            if (prof != _lastProfile)
            {
                if (_lastProfile != -2) Add(L.F($"Keyboard reports profile {prof}"));
                _lastProfile = prof;
            }
            foreach (var part in (kv.GetValueOrDefault("counts") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                var nc = part.Split(':');
                if (nc.Length != 2 || !_tiles.TryGetValue(nc[0], out var tile) || !int.TryParse(nc[1], out int c)) continue;
                if (tile.count >= 0 && c > tile.count) { tile.lit = DateTime.UtcNow; Add(L.F($"{nc[0]} pressed")); }
                tile.count = c;
                _tiles[nc[0]] = tile;
            }
            if (_measuring) await PollWheel();
            if (_raw.IsChecked == true)
            {
                string? g = await _bridge.CommandAsync("LEARN GET");
                if (g is not null && g.StartsWith("LEARN n="))
                {
                    var gk = g.Split(' ', StringSplitOptions.RemoveEmptyEntries).Skip(1).Select(x => x.Split('=', 2)).Where(x => x.Length == 2).ToDictionary(x => x[0], x => x[1]);
                    int n = int.TryParse(gk.GetValueOrDefault("n"), out int nn) ? nn : 0;
                    var ev = (gk.GetValueOrDefault("ev") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries);
                    if (_rawN >= 0) foreach (var e in ev.Skip(Math.Max(0, ev.Length - Math.Min(n - _rawN, ev.Length)))) Add("sent: " + e);
                    _rawN = n;
                }
            }
            ShowTiles();
        }
        finally { _busy = false; }
    }

    void Save()
    {
        try
        {
            string path = Path.Combine(Path.GetDirectoryName(AppSettings.BridgeIniPath())!, "keyboard-check.txt");
            File.WriteAllLines(path, new[] { L.F($"Claymore II Control keyboard check, {DateTime.Now:yyyy-MM-dd HH:mm}") }.Concat(_log));
            _msg.Text = L.T("Saved to ") + path + ".";
        }
        catch (Exception ex) { _msg.Text = L.T("Couldn't save: ") + ex.Message; }
    }
}
