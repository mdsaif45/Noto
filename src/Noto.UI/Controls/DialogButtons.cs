using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace Noto.UI.Controls;

/// <summary>
/// The buttons of a question: at the end of one row, or, where they do not fit (a drawer can be 240 wide), one under the other
/// at full width with the last one, which says what will happen, on top. The keyboard's order is the children's in both.
/// </summary>
public sealed partial class DialogButtons : Panel
{
    public static readonly DependencyProperty SpacingProperty =
        DependencyProperty.Register(nameof(Spacing), typeof(double), typeof(DialogButtons), new PropertyMetadata(0.0, (d, _) => ((DialogButtons)d).InvalidateMeasure()));

    private bool _stacked;

    /// <summary>The room between two buttons, beside or under each other.</summary>
    public double Spacing
    {
        get => (double)GetValue(SpacingProperty);
        set => SetValue(SpacingProperty, value);
    }

    private UIElement[] Shown => [.. Children.Where(static child => child.Visibility == Visibility.Visible)];

    protected override Size MeasureOverride(Size availableSize)
    {
        UIElement[] shown = Shown;

        foreach (UIElement child in shown)
        {
            child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        }

        double gaps = Spacing * Math.Max(0, shown.Length - 1);
        double row = shown.Sum(static child => child.DesiredSize.Width) + gaps;
        _stacked = row > availableSize.Width;

        if (!_stacked)
        {
            return new Size(row, shown.Select(static child => child.DesiredSize.Height).DefaultIfEmpty().Max());
        }

        foreach (UIElement child in shown)
        {
            child.Measure(new Size(availableSize.Width, double.PositiveInfinity));
        }

        return new Size(availableSize.Width, shown.Sum(static child => child.DesiredSize.Height) + gaps);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        UIElement[] shown = Shown;

        if (_stacked)
        {
            double top = 0;

            for (int i = shown.Length - 1; i >= 0; i--)
            {
                UIElement child = shown[i];
                child.Arrange(new Rect(0, top, finalSize.Width, child.DesiredSize.Height));
                top += child.DesiredSize.Height + Spacing;
            }

            return finalSize;
        }

        double right = finalSize.Width;

        for (int i = shown.Length - 1; i >= 0; i--)
        {
            UIElement child = shown[i];
            right -= child.DesiredSize.Width;
            child.Arrange(new Rect(right, 0, child.DesiredSize.Width, finalSize.Height));
            right -= Spacing;
        }

        return finalSize;
    }
}
