using System.Numerics;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace Noto.UI.Controls;

/// <summary>Whose shadow a <see cref="SoftShadow"/> is: the two differ in how round and how high their caster is.</summary>
public enum ShadowShape
{
    /// <summary>A card's: close and light.</summary>
    Card,

    /// <summary>The New button's: rounder, and further down, because it floats over the notes.</summary>
    Button,
}

/// <summary>
/// The soft shadow under a card or the New button: put first in a Grid, behind what casts it, whose size it takes.
/// </summary>
/// <remarks>
/// A picture drawn as nine slices, not a blurred shadow: a list draws one for every card in sight and a card grows as it is
/// typed in, and a blur is made again at every size. It is a visual under this element and not an <see cref="Image"/> in it,
/// because Windows counts what an element draws past its edge as the element: each card would tell Narrator and other
/// assistive tools that it is as big as its shadow, over the cards next to it. It asks for no room, and it is never hit or
/// read. The colour theme says how much of it shows (ShadowOpacity): none in high contrast, where the card has an edge instead.
/// </remarks>
public sealed partial class SoftShadow : Panel
{
    public static readonly DependencyProperty ShapeProperty =
        DependencyProperty.Register(nameof(Shape), typeof(ShadowShape), typeof(SoftShadow), new PropertyMetadata(ShadowShape.Card, (d, _) => ((SoftShadow)d).Draw()));

    // One decoded picture and one brush for each shape, whatever the number of cards.
    private static readonly Dictionary<ShadowShape, CompositionBrush> Brushes = [];

    private readonly SpriteVisual _visual;
    private Thickness _spread;

    public SoftShadow()
    {
        IsHitTestVisible = false;
        AutomationProperties.SetAccessibilityView(this, AccessibilityView.Raw);
        _visual = ElementCompositionPreview.GetElementVisual(this).Compositor.CreateSpriteVisual();
        ElementCompositionPreview.SetElementChildVisual(this, _visual);
        Draw();
    }

    public ShadowShape Shape
    {
        get => (ShadowShape)GetValue(ShapeProperty);
        set => SetValue(ShapeProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize) => new(0, 0);

    protected override Size ArrangeOverride(Size finalSize)
    {
        // The spread is negative, as a margin that reaches out is.
        _visual.Offset = new Vector3((float)_spread.Left, (float)_spread.Top, 0);
        _visual.Size = new Vector2(
            (float)Math.Max(0, finalSize.Width - _spread.Left - _spread.Right),
            (float)Math.Max(0, finalSize.Height - _spread.Top - _spread.Bottom));
        return finalSize;
    }

    private void Draw()
    {
        _spread = (Thickness)Application.Current.Resources[$"{Shape}ShadowSpread"];

        if (!Brushes.TryGetValue(Shape, out CompositionBrush? brush))
        {
            var slice = (Thickness)Application.Current.Resources[$"{Shape}ShadowSlice"];
            var picture = LoadedImageSurface.StartLoadFromUri(new Uri($"ms-appx:///Noto.UI/Assets/{Shape}Shadow.png"));
            CompositionNineGridBrush slices = _visual.Compositor.CreateNineGridBrush();
            slices.SetInsets((float)slice.Left, (float)slice.Top, (float)slice.Right, (float)slice.Bottom);
            CompositionSurfaceBrush source = _visual.Compositor.CreateSurfaceBrush(picture);
            source.Stretch = CompositionStretch.Fill; // the slices do the stretching; anything else fits the whole picture inside
            slices.Source = source;
            brush = slices;
            Brushes[Shape] = brush;
        }

        _visual.Brush = brush;
        InvalidateArrange();
    }
}
