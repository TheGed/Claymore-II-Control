using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace ClaymoreIIControl;

/// <summary>v1.23 (design review): a small lamp in the top-right corner of Caps Lock, Num Lock and Scroll Lock while that
/// lock is on. The state is Windows' own toggle state (read when a frame arrives; never guessed from the key's colour).
/// The lamp's look comes from the keyboard style (LockLampLook).</summary>
public partial class MainWindow
{
    static readonly (string Name, Key Key)[] LockKeys = { ("CapsLock", Key.CapsLock), ("NumLock", Key.NumLock), ("ScrollLock", Key.Scroll) };
    readonly Dictionary<string, Border> _lockLamps = new();
    int _lockBits = -1;

    /// <summary>Creates the (hidden) lamp of a lock key whose cap is at (x, y) with width w.</summary>
    void AddLockLamp(List<UIElement> into, string name, double x, double y, double w)
    {
        if (!LockKeys.Any(l => l.Name == name) || _lockLamps.ContainsKey(name)) return;
        var lamp = new Border { IsHitTestVisible = false, Visibility = Visibility.Collapsed };
        var (lx, ly) = LockLampLook(lamp, w);
        Canvas.SetLeft(lamp, x + lx); Canvas.SetTop(lamp, y + ly);
        into.Add(lamp);
        _lockLamps[name] = lamp;
    }

    /// <summary>Shows the lamps of the locks that are on; only touches them when a lock changed (or force).</summary>
    void PollLocks(bool force = false)
    {
        int bits = 0;
        for (int i = 0; i < LockKeys.Length; i++)
            if (Keyboard.IsKeyToggled(LockKeys[i].Key)) bits |= 1 << i;
        if (bits == _lockBits && !force) return;
        _lockBits = bits;
        for (int i = 0; i < LockKeys.Length; i++)
            if (_lockLamps.TryGetValue(LockKeys[i].Name, out var lamp))
                lamp.Visibility = (bits & (1 << i)) != 0 ? Visibility.Visible : Visibility.Collapsed;
    }
}
