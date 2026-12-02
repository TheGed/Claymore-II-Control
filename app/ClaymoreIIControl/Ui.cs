using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace ClaymoreIIControl;

/// <summary>One look for every popup and dialog (user, 2026-11-13: "all pop ups should look like the keyboard logo popup"):
/// a rounded card on SurfBrush with a LineBrush edge and a soft shadow, a 15 px title, a muted 12 px line under it and
/// an 11 px muted footnote. Map popups use <see cref="Card"/> inside a WPF Popup; dialogs are chromeless windows made
/// with <see cref="MakeCardWindow"/>.</summary>
public static class Ui
{
    public static T Themed<T>(T e, DependencyProperty p, string key) where T : FrameworkElement { e.SetResourceReference(p, key); return e; }

    public static Border Card(UIElement child)
    {
        var card = new Border
        {
            Child = child, CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1), Margin = new Thickness(8)
        };
        card.SetResourceReference(Border.BackgroundProperty, "SurfBrush");
        card.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
        return card;
    }

    /// <summary>v1.22 (owner: "the texts are never sharp, as if filtered"): an Effect on an element renders it and
    /// everything inside it as a bitmap, so the texts lose ClearType and get soft. The shadow therefore lives on its own
    /// empty layer that follows the card's size, place, corners, background and visibility; the card itself has no Effect.</summary>
    public static Border ShadowLayer(Border card, DropShadowEffect? fx = null)
    {
        var s = new Border { Effect = fx ?? new DropShadowEffect { BlurRadius = 18, ShadowDepth = 3, Opacity = 0.35 }, IsHitTestVisible = false, Tag = "shadow" };
        foreach (var (to, from) in new (DependencyProperty, DependencyProperty)[]
        {
            (FrameworkElement.MarginProperty, FrameworkElement.MarginProperty), (Border.CornerRadiusProperty, Border.CornerRadiusProperty),
            (Border.BackgroundProperty, Border.BackgroundProperty), (FrameworkElement.HorizontalAlignmentProperty, FrameworkElement.HorizontalAlignmentProperty),
            (FrameworkElement.VerticalAlignmentProperty, FrameworkElement.VerticalAlignmentProperty), (FrameworkElement.WidthProperty, FrameworkElement.ActualWidthProperty),
            (FrameworkElement.HeightProperty, FrameworkElement.ActualHeightProperty), (UIElement.VisibilityProperty, UIElement.VisibilityProperty),
            (UIElement.OpacityProperty, UIElement.OpacityProperty), (Grid.RowProperty, Grid.RowProperty), (Grid.ColumnProperty, Grid.ColumnProperty),
            (Grid.RowSpanProperty, Grid.RowSpanProperty), (Grid.ColumnSpanProperty, Grid.ColumnSpanProperty),
        })
            s.SetBinding(to, new Binding { Source = card, Path = new PropertyPath(from), Mode = BindingMode.OneWay });
        return s;
    }

    /// <summary>The card with its shadow layer behind it, ready to be a popup's or window's content.</summary>
    public static Grid Shadowed(Border card, DropShadowEffect? fx = null)
    {
        var g = new Grid();
        TextOptions.SetTextFormattingMode(g, TextFormattingMode.Display); TextOptions.SetTextRenderingMode(g, TextRenderingMode.Grayscale);   // code popups have no window to inherit it from
        g.Children.Add(ShadowLayer(card, fx));
        g.Children.Add(card);
        return g;
    }

    /// <summary>Moves a XAML card's Effect onto a shadow layer placed just behind it in the same panel.</summary>
    public static void LiftShadow(Border card)
    {
        if (card.Effect is not DropShadowEffect fx || card.Parent is not Panel p) return;
        card.Effect = null;
        p.Children.Insert(p.Children.IndexOf(card), ShadowLayer(card, fx));
    }

    public static TextBlock Title(string text) =>
        Themed(new TextBlock { Text = text, FontSize = 15, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap }, TextBlock.ForegroundProperty, "TextBrush");

    public static TextBlock Sub(string text, double top = 2, double bottom = 10) =>
        Themed(new TextBlock { Text = text, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, top, 0, bottom), Tag = "wrap" }, TextBlock.ForegroundProperty, "MutedBrush");

    public static TextBlock Body(string text) =>
        Themed(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, LineHeight = 20 }, TextBlock.ForegroundProperty, "TextBrush");

    public static TextBlock Foot(string text) =>
        Themed(new TextBlock { Text = text, FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0), Tag = "wrap" }, TextBlock.ForegroundProperty, "MutedBrush");

    /// <summary>A small text link ("Macro for this key →").</summary>
    public static Button Link(string text, RoutedEventHandler click)
    {
        var t = Themed(new TextBlock { Text = text, FontSize = 12 }, TextBlock.ForegroundProperty, "AccentBrush");
        var b = new Button { Content = t, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(2), Cursor = Cursors.Hand };
        b.Click += click;
        return b;
    }

    /// <summary>A title row with a small × on the right.</summary>
    public static UIElement TitleRow(string title, Action close)
    {
        var g = new DockPanel { LastChildFill = true };
        var x = new Button { Content = "✕", FontSize = 11, Padding = new Thickness(6, 2, 6, 2), Background = Brushes.Transparent, BorderThickness = new Thickness(0), Cursor = Cursors.Hand, ToolTip = L.T("Close (Esc)"), VerticalAlignment = VerticalAlignment.Top };
        x.SetResourceReference(Control.ForegroundProperty, "MutedBrush");
        x.Click += (_, _) => close();
        DockPanel.SetDock(x, Dock.Right);
        g.Children.Add(x);
        g.Children.Add(Title(title));
        return g;
    }

    /// <summary>Turns a window into a chromeless card (same look as the map popups): no title bar, rounded card with a
    /// shadow, dragged by its background, Esc closes it (the window's Cancel button does that when it has one).</summary>
    /// <summary>v1.19: a hint line in the muted text colour of the theme (was 70 % opacity of the text colour).</summary>
    public static TextBlock Muted(TextBlock t) => Themed(t, TextBlock.ForegroundProperty, "MutedBrush");

    /// v1.19 (user: "dialogs have different colours in places"): every dialog is a card window now, First run and
    /// Keyboard check too (they had the Windows frame in its own grey); <paramref name="showTitle"/> false = the body
    /// has its own big heading.
    public static void MakeCardWindow(Window w, string title, UIElement body, double minWidth = 360, double maxWidth = 520, bool showTitle = true)
    {
        w.Title = title;
        w.WindowStyle = WindowStyle.None;
        w.AllowsTransparency = true;
        w.Background = Brushes.Transparent;
        w.ResizeMode = ResizeMode.NoResize;
        w.SizeToContent = SizeToContent.WidthAndHeight;
        var stack = new StackPanel { Margin = new Thickness(20, 16, 20, 18), MinWidth = minWidth, MaxWidth = maxWidth, Background = Brushes.Transparent };
        var head = Title(title);
        var gap = new Border { Height = 8, Background = Brushes.Transparent };
        stack.SetResourceReference(TextElement.ForegroundProperty, "TextBrush");   // texts without their own colour
        if (showTitle) { stack.Children.Add(head); stack.Children.Add(gap); }
        stack.Children.Add(body);
        var card = Card(stack);
        card.Margin = new Thickness(14);
        // drag only from the card's own background and title — never from the content (the colour picker's square,
        // swatches and sliders need their clicks; DragMove would swallow them)
        card.MouseLeftButtonDown += (_, e) =>
        {
            if (e.OriginalSource != card && e.OriginalSource != stack && e.OriginalSource != head && e.OriginalSource != gap) return;
            if (e.ButtonState == MouseButtonState.Pressed) try { w.DragMove(); } catch { }
        };
        w.Content = Shadowed(card);
    }
}
