namespace Noto.Platform.Windows;

/// <summary>
/// The shape of the drawer's card (owner decision D10, 2026-12-16), decided in one place from whether Noto is docked.
/// </summary>
/// <remarks>
/// <para>
/// Not docked, the drawer floats: a card inset from the window on every side, rounded on all four corners, with a rim
/// and a shadow. Docked (Dock reserves the screen edge), it is flush: no inset, square corners, no rim and no shadow,
/// against the screen edge it holds. Which edge the drawer is on makes no difference to the card, so it is not a
/// parameter; it only picks the Dock button's glyph.
/// </para>
/// <para>
/// The values a floating card takes are the design system's tokens (<c>DrawerFloatInset</c>,
/// <c>RadiusDrawerFloating</c>), read by the caller and passed in, so no number is written here.
/// </para>
/// </remarks>
/// <param name="Inset">Transparent room between the window and the card, on every side, in DIPs.</param>
/// <param name="Radius">The card's corner radius, on all four corners, in DIPs.</param>
/// <param name="Rim">Whether the card has its 1 px rim.</param>
/// <param name="Shadow">Whether the card casts its shadow.</param>
public readonly record struct DrawerShape(double Inset, double Radius, bool Rim, bool Shadow)
{
    /// <summary>The docked card: flush with the window, square, no rim, no shadow.</summary>
    public static DrawerShape Flush { get; } = new(0, 0, false, false);

    /// <summary>The card for a drawer that is <paramref name="docked"/> or not.</summary>
    /// <param name="docked">Dock is on: the drawer holds its screen edge.</param>
    /// <param name="floatInset">The floating card's inset (<c>DrawerFloatInset</c>).</param>
    /// <param name="floatRadius">The floating card's radius (<c>RadiusDrawerFloating</c>).</param>
    public static DrawerShape For(bool docked, double floatInset, double floatRadius) =>
        docked ? Flush : new DrawerShape(floatInset, floatRadius, Rim: true, Shadow: true);
}
