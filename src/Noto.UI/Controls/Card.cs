using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Noto.UI.Controls;

/// <summary>
/// One white surface, round and lifted by a soft shadow, around what belongs together: the folders, what is in the Recycle
/// Bin. As tall as its content, and never taller than its place: a list in it then scrolls.
/// </summary>
public sealed partial class Card : ContentControl
{
    public static readonly DependencyProperty IsPlainProperty =
        DependencyProperty.Register(nameof(IsPlain), typeof(bool), typeof(Card), new PropertyMetadata(false, static (d, _) => ((Card)d).ShowState()));

    public Card()
    {
        IsTabStop = false;
        HorizontalAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Top;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
    }

    /// <summary>Whether the card has no surface of its own, for rows that are in a pane: the same content, on what is behind it.</summary>
    public bool IsPlain
    {
        get => (bool)GetValue(IsPlainProperty);
        set => SetValue(IsPlainProperty, value);
    }

    protected override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        ShowState();
    }

    private void ShowState() => _ = VisualStateManager.GoToState(this, IsPlain ? "Plain" : "Raised", useTransitions: false);
}
