using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Noto.UI.Layout;
using Windows.Foundation;

namespace Noto.UI.Controls;

/// <summary>
/// One column in the middle of the room it is given, as wide as it may be: where it starts depends on the room alone, so
/// every page of a surface starts at the same place whatever is on it.
/// </summary>
/// <remarks>
/// A MaxWidth on the content does not do this in a ScrollViewer: Windows centres such content by the width its words wish
/// for, so each Settings page started somewhere else in a window with room to spare, and the widest ran past the edge.
/// </remarks>
public sealed partial class CenteredColumn : Panel
{
    public static readonly DependencyProperty ColumnWidthProperty =
        DependencyProperty.Register(nameof(ColumnWidth), typeof(double), typeof(CenteredColumn), new PropertyMetadata(double.PositiveInfinity, (sender, _) => ((CenteredColumn)sender).InvalidateMeasure()));

    /// <summary>The widest the column gets.</summary>
    public double ColumnWidth
    {
        get => (double)GetValue(ColumnWidthProperty);
        set => SetValue(ColumnWidthProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        double width = ColumnPlace.In(availableSize.Width, ColumnWidth).Width;
        double height = 0;

        foreach (UIElement child in Children)
        {
            child.Measure(new Size(width, availableSize.Height));
            height = Math.Max(height, child.DesiredSize.Height);
        }

        return new Size(double.IsInfinity(width) ? 0 : width, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        (double start, double width) = ColumnPlace.In(finalSize.Width, ColumnWidth);

        foreach (UIElement child in Children)
        {
            child.Arrange(new Rect(start, 0, width, finalSize.Height));
        }

        return finalSize;
    }
}
