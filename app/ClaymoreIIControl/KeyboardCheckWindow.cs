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
    readonly TextBlock _profile = new() { FontSize = 22, FontWeight = FontWeights.SemiBold };
    readonly TextBlock _profileHint = new() { TextWrapping = TextWrapping.Wrap };
    readonly Dictionary<string, (Border tile, TextBlock text, int count, DateTime lit)> _tiles = new();
    readonly CheckBox _raw = new() { Content = L.T("3. Show the raw codes the keyboard sends (only needed if something above doesn't react) — macros are paused while this is on"), Margin = new Thickness(0, 16, 0, 0) };
    readonly ListBox _events = new() { Height = 150, Margin = new Thickness(0, 6, 0, 0), FontFamily = new FontFamily("Consolas") };
    readonly Button _save = new() { Content = L.T("Save the list to a file"), Margin = new Thickness(0, 6, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, IsEnabled = false };
    readonly TextBlock _msg = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) };
    readonly List<string> _log = new();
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
        root.Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap, Text = L.T("Press M1–M4 and turn the wheel. A tile lights up when the key is recognised and shows the macro it runs (from the macro set of the profile in use).") });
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

        root.Children.Add(_raw);
        root.Children.Add(_events);
        root.Children.Add(_save);
        root.Children.Add(_msg);
        var close = new Button { Content = L.T("Close"), Width = 90, IsCancel = true, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 16, 0, 0) };
        close.Click += (_, _) => Close();
        root.Children.Add(close);
        Ui.MakeCardWindow(this, Title, root, 572, 572);   // v1.19: the same look as every other dialog

        _raw.Checked += async (_, _) => { _rawN = -1; await _bridge.CommandAsync("LEARN ON"); Add(L.T("— started —")); };
        _raw.Unchecked += async (_, _) => await _bridge.CommandAsync("LEARN OFF");
        _save.Click += (_, _) => Save();
        _poll.Tick += async (_, _) => await Poll();
        Loaded += (_, _) => { ShowTiles(); _poll.Start(); };
        Closed += async (_, _) => { _poll.Stop(); if (_raw.IsChecked == true) await _bridge.CommandAsync("LEARN OFF"); };
    }

    static TextBlock Title2(string t) => new() { Text = t, FontSize = 16, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 14, 0, 4) };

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

    void Add(string line)
    {
        string l = $"{DateTime.Now:HH:mm:ss}  {line}";
        _log.Add(l);
        _events.Items.Add(l);
        _events.ScrollIntoView(l);
        _save.IsEnabled = true;
    }

    async Task Poll()
    {
        if (_busy) return;
        _busy = true;
        try
        {
            string? r = await _bridge.CommandAsync("KEYS");
            if (r is null || !r.StartsWith("KEYS")) { _profile.Text = L.T("The background service isn't running"); return; }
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
