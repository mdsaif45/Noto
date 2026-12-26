using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;

namespace Noto.UI.Controls;

/// <summary>
/// The head of a surface: its Back button, its title with a quiet second line, and its actions at the right. One height and
/// one title everywhere, and a long title ends in an ellipsis instead of pushing the actions out.
/// </summary>
/// <remarks>The buttons are the surface's own, given in the slots, so their names, handlers and automation ids stay with it.</remarks>
[ContentProperty(Name = nameof(Actions))]
public sealed partial class SurfaceHeader : Control
{
    public static readonly DependencyProperty TitleProperty =
        DependencyProperty.Register(nameof(Title), typeof(string), typeof(SurfaceHeader), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty SubtitleProperty =
        DependencyProperty.Register(nameof(Subtitle), typeof(string), typeof(SurfaceHeader), new PropertyMetadata(string.Empty, OnSlotChanged));

    public static readonly DependencyProperty LeadingProperty =
        DependencyProperty.Register(nameof(Leading), typeof(object), typeof(SurfaceHeader), new PropertyMetadata(null, OnSlotChanged));

    public static readonly DependencyProperty ActionsProperty =
        DependencyProperty.Register(nameof(Actions), typeof(object), typeof(SurfaceHeader), new PropertyMetadata(null));

    public SurfaceHeader()
    {
        IsTabStop = false;
    }

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    /// <summary>The line under the title: a count, or what the surface is for. Empty shows none.</summary>
    public string Subtitle
    {
        get => (string)GetValue(SubtitleProperty);
        set => SetValue(SubtitleProperty, value);
    }

    /// <summary>What leads the title: Back.</summary>
    public object? Leading
    {
        get => GetValue(LeadingProperty);
        set => SetValue(LeadingProperty, value);
    }

    /// <summary>The surface's actions, at the right.</summary>
    public object? Actions
    {
        get => GetValue(ActionsProperty);
        set => SetValue(ActionsProperty, value);
    }

    protected override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        ApplySlots();
    }

    private static void OnSlotChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e) => ((SurfaceHeader)sender).ApplySlots();

    private void ApplySlots()
    {
        _ = VisualStateManager.GoToState(this, Leading is null ? "NoLeading" : "WithLeading", useTransitions: false);
        _ = VisualStateManager.GoToState(this, string.IsNullOrEmpty(Subtitle) ? "NoSubtitle" : "WithSubtitle", useTransitions: false);
    }
}
