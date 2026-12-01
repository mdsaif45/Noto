namespace Noto.Core.Notes;

/// <summary>A colour as one byte per channel, straight (not premultiplied) alpha: what a card's layers are, measured.</summary>
public readonly record struct SurfaceColor(byte A, byte R, byte G, byte B)
{
    /// <summary>An opaque colour.</summary>
    public static SurfaceColor Opaque(byte r, byte g, byte b) => new(255, r, g, b);

    /// <summary>Whether nothing shows through it.</summary>
    public bool IsOpaque => A == 255;
}

/// <summary>
/// The one answer to "what colour is this card's surface" (ADR-017, ADR-011 amendments, 2026-12-02): a card is its
/// colour the same in the read view and while it is edited, so the editor's background, the colour it draws hidden
/// markup in (ADR-017 hides markup by drawing it in the surface's own colour) and the card's paint all come from here.
/// </summary>
/// <remarks>
/// Pure: the caller resolves the theme's card colour, the note colour's tint and its fill (the palette's brushes, for
/// the theme in force) and this lays them over each other the way the card's layers draw, so the editor's opaque
/// background is the card's colour to within a rounding step, never a card-coloured box inside a tint. What shows
/// through nothing is the card's own fill.
/// </remarks>
public static class NoteSurface
{
    /// <summary>
    /// The card's effective opaque colour: <see cref="NoteColorStyle.Background"/> lays the <paramref name="tint"/> over
    /// the <paramref name="card"/>, <see cref="NoteColorStyle.Fill"/> lays the <paramref name="fill"/> over it, and
    /// <see cref="NoteColorStyle.Bar"/> keeps the card's own. A note with no colour (<see langword="null"/> layers), and
    /// a layer with no alpha (high contrast's, which never colours a card), leave the card as it is.
    /// </summary>
    /// <param name="style">How a coloured card shows its colour.</param>
    /// <param name="card">The card's fill in the state drawn: opaque.</param>
    /// <param name="tint">The note colour's translucent tint, or <see langword="null"/> for a note with no colour.</param>
    /// <param name="fill">The note colour's fill, or <see langword="null"/> for a note with no colour.</param>
    public static SurfaceColor Of(NoteColorStyle style, SurfaceColor card, SurfaceColor? tint, SurfaceColor? fill) => style switch
    {
        NoteColorStyle.Bar => card,
        NoteColorStyle.Fill => fill is { } f ? Over(f, card) : card,
        _ => tint is { } t ? Over(t, card) : card,
    };

    /// <summary>
    /// <paramref name="top"/> laid over <paramref name="under"/>: the straight-alpha "over" operator per channel, each
    /// channel rounded to the nearest step (halves away from zero), which is how the compositor blends a translucent
    /// brush over an opaque one.
    /// </summary>
    public static SurfaceColor Over(SurfaceColor top, SurfaceColor under)
    {
        double a1 = top.A / 255.0;
        double a2 = under.A / 255.0;
        double alpha = a1 + (a2 * (1 - a1));

        if (alpha <= 0)
        {
            return default;
        }

        return new SurfaceColor(
            ToByte(alpha * 255),
            Channel(top.R, under.R),
            Channel(top.G, under.G),
            Channel(top.B, under.B));

        byte Channel(byte f, byte b) => ToByte(((f * a1) + (b * a2 * (1 - a1))) / alpha);
    }

    private static byte ToByte(double value) => (byte)Math.Clamp(Math.Round(value, MidpointRounding.AwayFromZero), 0, 255);
}
