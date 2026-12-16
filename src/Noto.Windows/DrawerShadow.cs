using System.Diagnostics;
using System.Numerics;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.UI;
using Windows.UI.ViewManagement;

namespace Noto;

/// <summary>
/// The floating drawer's shadow (D10, shape-elevation-motion.md section 4): a composition <see cref="DropShadow"/> on a
/// visual of its own, beside the card and not under its clip, so the card's rounded clip does not cut it, and inside what
/// slides, so it slides with the card.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why not <c>ThemeShadow</c>.</b> It casts onto a receiver element; on a see-through window the surface beside the
/// card is the desktop, which is no receiver, so it would draw nothing there.
/// </para>
/// <para>
/// The shadow takes the card's shape from the caster, a rectangle under the card the size of the card, rounded as it is
/// (its alpha mask, taken again whenever the size changes). Its blur and offset are the design system's tokens and its
/// colour the theme's, read by key; a missing token, or high contrast, builds nothing, as <c>Motion.Read</c> does: the
/// drawer is complete without it. Never in high contrast, where the user's palette wants edges, not depth.
/// </para>
/// </remarks>
internal sealed class DrawerShadow
{
    private readonly FrameworkElement _host;
    private readonly Rectangle _caster;
    private readonly Border _colour;
    private Look? _look;
    private SpriteVisual? _sprite;
    private DropShadow? _shadow;
    private bool _wired;

    /// <summary>The drawer card's drop shadow, a composition shadow on a visual behind the card.</summary>
    /// <param name="host">What carries the shadow's visual: as large as the card, in its place.</param>
    /// <param name="caster">A rectangle in <paramref name="host"/>, the size of the card: the shadow's shape.</param>
    /// <param name="colour">An element on the card whose background is the theme's shadow brush.</param>
    public DrawerShadow(FrameworkElement host, Rectangle caster, Border colour)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _caster = caster ?? throw new ArgumentNullException(nameof(caster));
        _colour = colour ?? throw new ArgumentNullException(nameof(colour));
    }

    /// <summary>Casts the shadow, round as the card is, or takes it away.</summary>
    public void Apply(bool on, double radius)
    {
        _caster.RadiusX = radius;
        _caster.RadiusY = radius;

        if (!on || new AccessibilitySettings().HighContrast || Read() is not Look look)
        {
            Remove();
            return;
        }

        _look = look;
        _caster.Visibility = Visibility.Visible;

        if (!_wired)
        {
            _wired = true;
            _caster.SizeChanged += (_, _) => Update();
            _colour.ActualThemeChanged += (_, _) => Retint();
        }

        Retint();
    }

    private void Remove()
    {
        _look = null;
        _caster.Visibility = Visibility.Collapsed;

        if (_sprite is not null)
        {
            ElementCompositionPreview.SetElementChildVisual(_host, null);
            _sprite = null;
            _shadow = null;
        }
    }

    /// <summary>The colour is the theme's: set again whenever the theme changes, then the shadow is redrawn.</summary>
    private void Retint()
    {
        if (_look is { } look && _colour.Background is SolidColorBrush brush)
        {
            _look = look with { Colour = brush.Color };
        }

        Update();
    }

    private void Update()
    {
        if (_look is not { } look || _caster.ActualWidth <= 0 || _caster.ActualHeight <= 0)
        {
            return;
        }

        if (_sprite is null)
        {
            Compositor compositor = ElementCompositionPreview.GetElementVisual(_host).Compositor;
            _shadow = compositor.CreateDropShadow();
            _sprite = compositor.CreateSpriteVisual();
            _sprite.Shadow = _shadow;
            ElementCompositionPreview.SetElementChildVisual(_host, _sprite);
        }

        _shadow!.BlurRadius = (float)look.Blur;
        _shadow.Offset = new Vector3(0, (float)look.OffsetY, 0);
        _shadow.Color = look.Colour;
        _shadow.Mask = _caster.GetAlphaMask();
        _sprite.Size = new Vector2((float)_caster.ActualWidth, (float)_caster.ActualHeight);
    }

    private Look? Read()
    {
        ResourceDictionary resources = Application.Current.Resources;

        if (!resources.TryGetValue("ElevationFloatingBlur", out object? blur) || blur is not double b
            || !resources.TryGetValue("ElevationFloatingOffsetY", out object? offset) || offset is not double y
            || _colour.Background is not SolidColorBrush brush)
        {
            Trace.WriteLine("Noto.Shadow unavailable reason=resources");
            return null;
        }

        return new Look(b, y, brush.Color);
    }

    private readonly record struct Look(double Blur, double OffsetY, Color Colour);
}
