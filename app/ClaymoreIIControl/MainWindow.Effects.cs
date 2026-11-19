using System.Windows;

namespace ClaymoreIIControl;

/// <summary>v1.9.5 (user: "reverse direction doesn't work in every effect", "tell what each slider does"): which
/// controls each built-in effect uses, and what they do for it. The bridge draws the effects (EffectColor /
/// EffectColorAt); keep these texts in step with it.</summary>
public partial class MainWindow
{
    /// <summary>Colour 1 / colour 2 labels (null = not used), speed text (null = no speed), size slider label + text
    /// (null = not used), reverse text (null = no direction), and a note under the card.</summary>
    sealed record FxInfo(string? C1, string? C2, string? Speed, string? Size, string? SizeHint, string? Reverse, string Note = "");

    static readonly Dictionary<string, FxInfo> Fx = new()
    {
        ["breathing"] = new("Colour", null, "How fast it fades in and out.", null, null, null),
        ["breathe2"] = new("First colour", "Second colour", "How fast it fades in and out.", null, null, null,
            "Fades in and out, taking turns between the two colours."),
        ["cycle"] = new(null, null, "How fast the colours change.", null, null, null,
            "The whole keyboard goes through every colour together."),
        ["rainbow"] = new(null, null, "How fast the rainbow moves.", null, null, "The rainbow moves the other way."),
        ["wave"] = new("Colour 1", "Colour 2", "How fast the waves flow.", null, null, "The waves flow the other way."),
        ["visor"] = new("Beam", "Background", "How fast the beam sweeps.", "Beam width", "How wide the moving beam is.", null),
        ["spot"] = new("Spot", "Background", "How fast the spot wanders.", "Spot size", "How big the spot is.", null),
        ["gradient"] = new("Left", "Right", null, null, null, "Swaps left and right.",
            "A still blend from one colour to the other; it uses no CPU."),
        ["aurora"] = new("Colour 1", "Colour 2", "How fast the bands drift.", null, null, null),
        ["fire"] = new("Hot core", "Flame", "How fast the flames flicker.", null, null, null),
        ["starry"] = new("Stars", "Sky", "How fast the stars twinkle.", "Stars", "How many keys twinkle.", null),
        ["rain"] = new("Drop", "Trail", "How fast the drops fall.", "Trail length", "How long the fading trail behind each drop is.", "Drops rise instead of falling."),
        ["heatmap"] = new("Hot keys", "Idle keys", "How fast typed keys cool down again.", null, null, null,
            "Keys you use often glow warmer and cool down again. The counts stay in memory only while this effect is on; nothing is saved."),
        ["audio"] = new("Middle", "Loud (edges)", "How fast the lights fall back after a loud sound.", null, null, null,
            "Follows how loud your speakers play, left and right. Reads only the volume meter Windows shows: nothing is recorded, the microphone is never used."),
        ["eq"] = new("Bottom", "Top and peaks", "How fast the bars fall back.", null, null, "Treble on the left, bass on the right.",
            "One bar per column: bass on the left, treble on the right. Listens to what your speakers play (never the microphone); nothing is recorded or saved."),
        ["bass"] = new("Middle", "Edges", "How fast the pulse fades after a beat.", null, null, null,
            "A glow from the middle that grows with the bass. Listens to what your speakers play (never the microphone); nothing is recorded or saved."),
    };

    void ShowEffectControls(string eff)
    {
        var fx = Fx.TryGetValue(eff, out var f) ? f : Fx["wave"];
        Visibility V(bool on) => on ? Visibility.Visible : Visibility.Collapsed;
        Color1Label.Text = fx.C1 ?? ""; Color2Label.Text = fx.C2 ?? "";
        Color1Label.Visibility = Color1Btn.Visibility = V(fx.C1 is not null);
        Color2Label.Visibility = Color2Btn.Visibility = V(fx.C2 is not null);
        var lp = LightingPage;
        lp.SpeedLabel.Visibility = lp.SpeedRow.Visibility = lp.SpeedValue.Visibility = V(fx.Speed is not null);
        lp.SpeedHint.Text = fx.Speed ?? "";
        BeamLabel.Visibility = lp.BeamRow.Visibility = V(fx.Size is not null);
        BeamLabel.Text = fx.Size ?? ""; lp.BeamHint.Text = fx.SizeHint ?? "";
        lp.FpsLabel.Visibility = lp.FpsRow.Visibility = lp.FpsValue.Visibility = V(eff != "gradient");   // a still picture needs no frame rate
        lp.ReverseRow.Visibility = V(fx.Reverse is not null);
        lp.ReverseHint.Text = fx.Reverse ?? "";
        EffectNote.Text = fx.Note;
        EffectNote.Visibility = V(fx.Note.Length > 0);
    }

    /// <summary>v1.9.5 (user: "two static options"): the Static effect is gone from the list. A preset that used it
    /// becomes Source = Static colour with the same colour; its effect becomes Breathing (used only if the source is
    /// switched back to Effect, or as OpenRGB's fallback).</summary>
    void MigrateStaticEffect()
    {
        if (Get("effect", "name", "wave") != "static") return;
        bool was = _loading; _loading = false;
        try
        {
            if (Get("keyboard", "base", "effect") == "effect")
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
