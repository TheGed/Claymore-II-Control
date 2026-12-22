using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ClaymoreIIControl.Services;

namespace ClaymoreIIControl;

/// <summary>v1.9.5 (user: "reverse direction doesn't work in every effect", "tell what each slider does"): which
/// controls each built-in effect uses, and what they do for it. The bridge draws the effects (EffectColor /
/// EffectColorAt); keep these texts in step with it.
/// v1.9.6 (user: "selectable colour numbers … like other software", palettes in the colour picker): every effect takes
/// a list of 1–6 colours ([effect] colors), some also a background ([effect] background), rainbow / cycle can use
/// "all colours" ([effect] all_colours).</summary>
public partial class MainWindow
{
    /// <summary>What the colour list does (null = the effect has no colours), background label (null = none), whether
    /// "All colours" is offered, speed text (null = no speed), size slider label + text (null = not used), reverse
    /// text (null = no direction), and a note under the card.</summary>
    sealed record FxInfo(string? Colours, string? Bg, bool All, string? Speed, string? Size, string? SizeHint, string? Reverse, string Note = "");

    static readonly Dictionary<string, FxInfo> Fx = new()
    {
        ["breathing"] = new(L.T("Breathes in each colour in turn."), null, false, L.T("How fast it fades in and out."), null, null, null),
        ["cycle"] = new(L.T("The whole keyboard moves through your colours together."), null, true, L.T("How fast the colours change."), null, null, null),
        ["rainbow"] = new(L.T("Your colours flow across the keyboard."), null, true, L.T("How fast the colours move."), null, null, L.T("The colours move the other way.")),
        ["wave"] = new(L.T("The colours flow across the keyboard in order."), null, false, L.T("How fast the waves flow."), null, null, L.T("The waves flow the other way.")),
        ["visor"] = new(L.T("The beam takes the next colour on each sweep."), L.T("Background"), false, L.T("How fast the beam sweeps."), L.T("Beam width"), L.T("How wide the moving beam is."), null),
        ["spot"] = new(L.T("The spot slowly changes through your colours."), L.T("Background"), false, L.T("How fast the spot wanders."), L.T("Spot size"), L.T("How big the spot is."), null),
        ["gradient"] = new(L.T("A colour blend that doesn't move: the first colour is on the left, the last on the right."), null, false, null, null, null, L.T("Swaps left and right."),
            L.T("The effect stays still and doesn't need ongoing updates.")),
        ["aurora"] = new(L.T("Soft bands of your colours drift across the keyboard."), null, false, L.T("How fast the bands drift."), null, null, null),
        ["fire"] = new(L.T("The first colour is the hot core, the last the flame's edge."), null, false, L.T("How fast the flames flicker."), null, null, null),
        ["starry"] = new(L.T("Each star twinkles in one of your colours."), L.T("Sky"), false, L.T("How fast the stars twinkle."), L.T("Stars"), L.T("How many keys twinkle."), null),
        ["rain"] = new(L.T("Each column's drops take one of your colours."), L.T("Background"), false, L.T("How fast the drops fall."), L.T("Trail length"), L.T("How long the fading trail behind each drop is."), L.T("Drops rise instead of falling.")),
        ["heatmap"] = new(L.T("Most-used keys glow in the first colour, less-used ones in the later colours."), L.T("Idle keys"), false, L.T("How quickly pressed keys return to their idle colour."), null, null, null,
            L.T("Keys you use often glow warmer and cool down again. The counts stay in memory only while this effect is on; nothing is saved.")),
        ["audio"] = new(L.T("The first colour is in the middle, the last at the peaks."), null, false, L.T("How quickly the lights fade after a loud sound."), null, null, null,
            L.T("Reacts to the sound level on the left and right. It reads only the Windows volume meter: it doesn't record audio or use the microphone.")),
        ["eq"] = new(L.T("The first colour at the bottom, the last at the top and on the peaks."), null, false, L.T("How fast the bars fall back."), null, null, L.T("Treble on the left, bass on the right."),
            L.T("One bar per column: bass on the left, treble on the right. Listens to what your speakers play (never the microphone); nothing is recorded or saved.")),
        ["bass"] = new(L.T("The first colour in the middle, the last at the edges."), null, false, L.T("How fast the pulse fades after a beat."), null, null, null,
            L.T("A glow from the middle that grows with the bass. Listens to what your speakers play (never the microphone); nothing is recorded or saved.")),
    };

    /// <summary>Effects that used only colour 1 (+ colour 2 as background) before v1.9.6 — same list as the bridge's.</summary>
    static bool SingleColour(string eff) => eff is "breathing" or "visor" or "spot" or "starry" or "rain" or "heatmap";

    /// <summary>v1.9.6 (user: "speed, trail … should save to the effect, or effects should have defaults; colours and
    /// fps stay"): speed, size and reverse are remembered per effect in the look ([effect] speed_&lt;fx&gt;, beam_width_&lt;fx&gt;,
    /// reverse_&lt;fx&gt;); an effect never adjusted starts at its default. Colours, fps and brightness stay shared.
    /// The bridge still reads only the plain keys, which this keeps in step.</summary>
    static readonly (string Key, string Default)[] PerEffect = { ("speed", "1.0"), ("beam_width", "0.175"), ("reverse", "false") };

    string Current(string key, string def) => _pending.TryGetValue(("effect", key), out var v) ? v : Get("effect", key, def);

    /// <summary>The writes for switching from the current effect to <paramref name="to"/>: remember the old effect's
    /// values, then put back the new one's (or its defaults).</summary>
    (string s, string k, string v)[] EffectSwitch(string to)
    {
        string from = Current("name", "wave");
        var w = new List<(string, string, string)>();
        foreach (var (k, d) in PerEffect)
        {
            string now = Current(k, d);
            if (from != to) w.Add(("effect", k + "_" + from, now));
            w.Add(("effect", k, Current(k + "_" + to, from == to ? now : d)));
        }
        // v2.0.6 (review): one colour kept from e.g. Breathing leaves a wave, cycle or gradient flat; the page showed a second
        // one, but it was only saved with the next edit
        w.AddRange(PadColours(to));
        return w.ToArray();
    }

    /// <summary>The write that brings a stored colour list up to the fewest colours <paramref name="eff"/> needs, or none.</summary>
    List<(string s, string k, string v)> PadColours(string eff)
    {
        int stored = Current("colors", "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Length;
        return stored == 0 || stored >= MinColours(eff) ? new() : new() { ("effect", "colors", string.Join(",", EffColours(eff))) };
    }

    string ShownEffect => (EffectBox.SelectedItem as ComboBoxItem)?.Tag as string ?? "wave";

    void ShowEffectControls(string eff)
    {
        var fx = Fx.TryGetValue(eff, out var f) ? f : Fx["wave"];
        Visibility V(bool on) => on ? Visibility.Visible : Visibility.Collapsed;
        var lp = LightingPage;
        lp.ColorsLabel.Visibility = lp.ColorsRow.Visibility = V(fx.Colours is not null);
        lp.EffAllColours.Visibility = V(fx.All);
        lp.BgLabel.Text = fx.Bg ?? "";
        lp.BgLabel.Visibility = BgColorBtn.Visibility = V(fx.Bg is not null);
        lp.SpeedLabel.Visibility = lp.SpeedRow.Visibility = lp.SpeedValue.Visibility = V(fx.Speed is not null);
        lp.SpeedHint.Text = fx.Speed ?? "";
        BeamLabel.Visibility = lp.BeamRow.Visibility = V(fx.Size is not null);
        BeamLabel.Text = fx.Size ?? ""; lp.BeamHint.Text = fx.SizeHint ?? "";
        lp.FpsLabel.Visibility = lp.FpsRow.Visibility = lp.FpsValue.Visibility = V(eff != "gradient");   // a still picture needs no frame rate
        lp.ReverseRow.Visibility = V(fx.Reverse is not null);
        lp.ReverseHint.Text = fx.Reverse ?? "";
        EffectNote.Text = fx.Note;
        EffectNote.Visibility = V(fx.Note.Length > 0);
        ShowColors(eff);
    }

    // ---- v1.9.6: the colour list --------------------------------------------------------------------------------
    const int MaxColours = 6;

    /// <summary>Fewest colours an effect needs to show anything (checked 2026-11-19: one colour leaves a wave, cycle,
    /// own-colour rainbow or gradient standing still / flat).</summary>
    int MinColours(string eff) => eff is "wave" or "gradient" or "audio" or "eq" or "bass" ? 2
        : eff is "cycle" or "rainbow" && Current("all_colours", "true") == "false" ? 2 : 1;

    /// <summary>The effect's colours: [effect] colors, or (before v1.9.6) colour 1 / colour 1 + 2, as the bridge does.</summary>
    List<string> EffColours(string eff)
    {
        var list = Current("colors", "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(h => h.TrimStart('#').ToUpperInvariant()).Where(h => ColorPickerWindow.TryHex(h, out _)).Take(MaxColours).ToList();
        if (list.Count == 0)
        {
            string c1 = Current("color1", "009BFF").TrimStart('#').ToUpperInvariant(), c2 = Current("color2", "FF008C").TrimStart('#').ToUpperInvariant();
            list = SingleColour(eff) ? new() { c1 } : new() { c1, c2 };
        }
        while (list.Count < MinColours(eff)) list.Add(ColourLibrary.Recommend(list));   // shown, and saved with the next edit
        return list;
    }

    string EffBackground(string eff) =>
        Current("background", "") is { Length: 6 } b ? b : eff == "rain" ? "000000" : Current("color2", "FF008C").TrimStart('#');

    void SetColours(List<string> list, bool flush = true)
    {
        Set("effect", "colors", string.Join(",", list));
        // older readers (Home card swatches, onboard sync) still use colour 1 / 2
        Set("effect", "color1", list[0]);
        Set("effect", "color2", Fx.TryGetValue(ShownEffect, out var fx) && fx.Bg is not null ? EffBackground(ShownEffect) : list[Math.Min(1, list.Count - 1)]);
        if (flush) FlushPending();
        ShowColors(ShownEffect);
    }

    void ShowColors(string eff)
    {
        bool was = _loading; _loading = true;
        try
        {
            var lp = LightingPage;
            bool all = Fx.TryGetValue(eff, out var fx) && fx.All && Current("all_colours", "true") != "false";
            lp.EffAllColours.IsChecked = all;
            lp.ColorsPanel.Visibility = all ? Visibility.Collapsed : Visibility.Visible;
            lp.ColorsHint.Text = all ? L.T("The full rainbow. Untick to use your own colours.") : fx?.Colours ?? "";
            var list = EffColours(eff);
            ColorChips.Items.Clear();
            for (int i = 0; i < list.Count; i++)
            {
                var b = new Button { Width = 40, Height = 28, Margin = new Thickness(0, 0, 6, 0), Tag = i };
                SetSwatch(b, list[i]);
                b.ToolTip = L.F($"Colour {i + 1}: #{list[i]} (click to change, or pick a palette)");
                b.Click += ColourChip_Click;
                ColorChips.Items.Add(b);
            }
            lp.AddColorBtn.IsEnabled = list.Count < MaxColours;
            lp.RemoveColorBtn.IsEnabled = list.Count > MinColours(eff);
            lp.RemoveColorBtn.ToolTip = list.Count > MinColours(eff) ? L.T("Remove the last colour") : L.F($"Minimum colours for this effect: {MinColours(eff)}");
            string rec = ColourLibrary.Recommend(list);
            lp.AddColorBtn.ToolTip = list.Count < MaxColours ? L.F($"Add a colour that goes with these (#{rec}); up to {MaxColours}") : L.F($"Up to {MaxColours} colours");
            SetSwatch(BgColorBtn, EffBackground(eff));
            // v1.9.6 (user): recommended background, like the ripple colour
            _bgRec = ColourLibrary.RecommendBackground(list);
            lp.BgSuggest.Visibility = fx?.Bg is not null && !EffBackground(eff).Equals(_bgRec, StringComparison.OrdinalIgnoreCase) ? Visibility.Visible : Visibility.Collapsed;
            SetSwatch(lp.BgSuggestSwatch, _bgRec);
            ShowRippleSuggestion(list);
        }
        finally { _loading = was; }
    }

    ItemsControl ColorChips => LightingPage.ColorChips;

    void ColourChip_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: int i } b) return;
        var list = EffColours(ShownEffect);
        if (i >= list.Count) return;
        var cur = (b.Background as SolidColorBrush)?.Color ?? Colors.White;
        var others = list.Where((_, k) => k != i).ToList();
        var dlg = new ColorPickerWindow(cur, _app.RecentColors, L.F($"Colour {i + 1} of {list.Count}"), palettes: true,
                                        recommended: ColourLibrary.Recommend(others.Count > 0 ? others : list), currentList: list)
        {
            Owner = this,
            Preview = c => { var l = new List<string>(list) { [i] = ColorPickerWindow.Hex(c) }; Set("effect", "colors", string.Join(",", l)); },
        };
        if (dlg.ShowDialog() != true) { FlushPending(); return; }
        if (dlg.SelectedPalette is { } pal) { SetColours(pal.ToList()); return; }
        string hex = ColorPickerWindow.Hex(dlg.SelectedColor);
        list[i] = hex;
        SetColours(list);
        _app.RecentColors.Remove(hex);
        _app.RecentColors.Insert(0, hex);
        if (_app.RecentColors.Count > 16) _app.RecentColors.RemoveRange(16, _app.RecentColors.Count - 16);
        _app.Save();
    }

    /// <summary>v1.9.6 (UX pass): palettes one click away; opens the picker on the first colour.</summary>
    internal void Palettes_Click(object sender, RoutedEventArgs e)
    {
        if (ColorChips.Items.Count > 0 && ColorChips.Items[0] is Button first) ColourChip_Click(first, e);
    }

    internal void AddColor_Click(object sender, RoutedEventArgs e)
    {
        var list = EffColours(ShownEffect);
        if (list.Count >= MaxColours) return;
        list.Add(ColourLibrary.Recommend(list));        // user idea: recommend the next colour
        SetColours(list);
    }

    internal void RemoveColor_Click(object sender, RoutedEventArgs e)
    {
        var list = EffColours(ShownEffect);
        if (list.Count <= MinColours(ShownEffect)) return;
        list.RemoveAt(list.Count - 1);
        SetColours(list);
    }

    internal void AllColours_Click(object sender, RoutedEventArgs e)
    {
        Set("effect", "all_colours", LightingPage.EffAllColours.IsChecked == true ? "true" : "false");
        foreach (var (s, k, v) in PadColours(ShownEffect)) Set(s, k, v);
        FlushPending();
        ShowColors(ShownEffect);
    }

    string _bgRec = "";

    internal void BgSuggest_Click(object sender, RoutedEventArgs e)
    {
        if (_bgRec.Length != 6) return;
        Set("effect", "background", _bgRec);
        FlushPending();
        ShowColors(ShownEffect);
    }

    /// <summary>The recommended colour for a picker opened from a colour button (null = none).</summary>
    internal string? RecommendFor(string tag) => tag switch
    {
        "effect:background" => _bgRec.Length == 6 ? _bgRec : null,
        "ripple:color" => _rippleRec.Length == 6 ? _rippleRec : null,
        _ => null,
    };

    /// <summary>v1.9.6 (user: "recommended colour should be seen in the per-key colour palette"): a colour that
    /// stands out from what the lighting shows (effect colours, or the static colour); null for OpenRGB sync.</summary>
    internal string? KeyColourRecommendation()
    {
        string src = Get("keyboard", "base", "effect");
        if (src == "static") return ColourLibrary.Recommend(new List<string> { Get("keyboard", "base_color", "0040FF").TrimStart('#') });
        if (src != "effect") return null;
        if (ShownEffect is "cycle" or "rainbow" && Current("all_colours", "true") != "false") return "FFFFFF";
        return ColourLibrary.Recommend(EffColours(ShownEffect));
    }

    // ---- v1.9.6 (user idea): a ripple colour that goes with the effect's colours ------------------------------------
    string _rippleRec = "";

    void ShowRippleSuggestion(List<string> list)
    {
        var lp = LightingPage;
        _rippleRec = ColourLibrary.Recommend(list);
        bool effect = SrcEffect.IsChecked == true;
        string cur = Get("ripple", "color", "FFFFFF").TrimStart('#');
        lp.RippleSuggest.Visibility = effect && !cur.Equals(_rippleRec, StringComparison.OrdinalIgnoreCase) ? Visibility.Visible : Visibility.Collapsed;
        SetSwatch(lp.RippleSuggestSwatch, _rippleRec);
        lp.RippleSuggestSwatch.ToolTip = "#" + _rippleRec;
    }

    internal void RippleSuggest_Click(object sender, RoutedEventArgs e)
    {
        if (_rippleRec.Length != 6) return;
        Set("ripple", "color", _rippleRec);
        if (RipColor.IsChecked != true) { RipColor.IsChecked = true; Set("ripple", "mode", "color"); }
        FlushPending();
        SetSwatch(RippleColorBtn, _rippleRec);
        ShowRippleSettings();
        LightingPage.RippleSuggest.Visibility = Visibility.Collapsed;
    }

    /// <summary>v1.9.5 (user: "two static options"): the Static effect is gone from the list. A preset that used it
    /// becomes Source = Static colour with the same colour; its effect becomes Breathing (used only if the source is
    /// switched back to Effect, or as OpenRGB's fallback). v1.9.6: "Breathing, two colours" became Breathing with a
    /// list of two colours.</summary>
    void MigrateStaticEffect()
    {
        string name = Get("effect", "name", "wave");
        if (name != "static" && name != "breathe2") return;
        bool was = _loading; _loading = false;
        try
        {
            if (name == "breathe2")
            {
                if (Get("effect", "colors", "").Length == 0)
                    Set("effect", "colors", Get("effect", "color1", "009BFF").TrimStart('#') + "," + Get("effect", "color2", "FF008C").TrimStart('#'));
            }
            else if (Get("keyboard", "base", "effect") == "effect")
            {
                Set("keyboard", "base", "static");
                Set("keyboard", "base_color", Get("effect", "color1", "009BFF"));
            }
            Set("effect", "name", "breathing");
            FlushPending();
        }
        finally { _loading = was; }
    }
}
