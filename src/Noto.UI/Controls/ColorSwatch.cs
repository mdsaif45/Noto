using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Noto.UI.Controls;

/// <summary>
/// A note's colour as a small disc, or every colour in one when the note has none. A picture of the state: what holds it (a
/// button) says it in words.
/// </summary>
public sealed partial class ColorSwatch : Control
{
    public static readonly DependencyProperty ColorProperty =
        DependencyProperty.Register(nameof(Color), typeof(string), typeof(ColorSwatch), new PropertyMetadata("NoColor", (d, _) => ((ColorSwatch)d).Show()));

    public ColorSwatch()
    {
        IsTabStop = false;
        IsHitTestVisible = false;
    }

    /// <summary>The colour's state, as a card's: <c>Note1</c> to <c>Note6</c>, or <c>NoColor</c>.</summary>
    public string Color
    {
        get => (string)GetValue(ColorProperty);
        set => SetValue(ColorProperty, value);
    }

    protected override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        Show();
    }

    private void Show() => _ = VisualStateManager.GoToState(this, Color, useTransitions: false);
}
