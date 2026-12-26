namespace Noto.Core.Workspace;

/// <summary>
/// The note text's font and size (F13, #154; parity D47, D48, D51, G41, G42, J12, J13): what may be stored, and the
/// steps the size shortcuts take; and what its line height and paragraph spacing measure (#234).
/// </summary>
/// <remarks>
/// <para>
/// <b>Fonts are a closed list of families Windows ships</b>, plus <see cref="DefaultFont"/>, the design system's own.
/// A list Noto can name is a list it can test; any installed font would need the system's font enumeration, and a font
/// that is gone later still falls back (D51): the view puts the design system's family after the chosen one.
/// </para>
/// <para>
/// <b>Sizes are steps, not any number</b>, so the shortcuts move through the same values the setting offers and a
/// stored size is always one of them.
/// </para>
/// </remarks>
public static class NoteText
{
    /// <summary>The design system's own family, stored as the empty string so it follows the design system.</summary>
    public const string DefaultFont = "";

    /// <summary>The size a note starts at: the design system's body size.</summary>
    public const double DefaultSize = 14;

    /// <summary>The families that may be chosen, besides <see cref="DefaultFont"/>.</summary>
    public static IReadOnlyList<string> Fonts { get; } = ["Segoe UI", "Calibri", "Cambria", "Georgia", "Verdana", "Consolas"];

    /// <summary>The sizes that may be chosen, in order: the steps the size shortcuts take.</summary>
    public static IReadOnlyList<double> Sizes { get; } = [10, 11, 12, 13, 14, 15, 16, 18, 20, 22, 24];

    /// <summary>Whether a font may be stored: <see cref="DefaultFont"/> or one of <see cref="Fonts"/>, exactly.</summary>
    public static bool IsFont(string font) => font == DefaultFont || Fonts.Contains(font, StringComparer.Ordinal);

    /// <summary>Whether a size may be stored: one of <see cref="Sizes"/>.</summary>
    public static bool IsSize(double size) => Sizes.Contains(size);

    /// <summary>
    /// The next size up (<paramref name="direction"/> &gt; 0) or down (&lt; 0) from <paramref name="size"/>, held at the
    /// ends. A size between steps moves to the nearest step in that direction.
    /// </summary>
    public static double Step(double size, int direction) => direction switch
    {
        > 0 => Sizes.FirstOrDefault(s => s > size, Sizes[^1]),
        < 0 => Sizes.LastOrDefault(s => s < size, Sizes[0]),
        _ => size,
    };

    /// <summary>
    /// A line's height as a multiple of its text's size (#234; D49, J14): 1.15 Compact, 1.5 Relaxed, and 0 for
    /// Normal, which keeps the font's own line height, Noto's look before the setting. A heading's lines take the
    /// multiple of the heading's size, so it is never cut.
    /// </summary>
    /// <remarks>
    /// A multiple of the size, not of the font's own height, so the editor (RichEdit's exact line spacing) and the read
    /// view (a block's line height) draw the same lines from the same number. Most families' own height is about 1.2 to
    /// 1.35 of their size, so Compact is tighter and Relaxed looser than Normal.
    /// </remarks>
    public static double LineHeight(TextSpacing spacing) => spacing switch
    {
        TextSpacing.Compact => 1.15,
        TextSpacing.Relaxed => 1.5,
        _ => 0,
    };

    /// <summary>
    /// The space after each paragraph, in DIPs, at the note text's <paramref name="size"/> (#234; D50, J15): half the
    /// size Relaxed, none otherwise. Normal had none before the setting: what Compact takes away from it is a heading's
    /// space above (<see cref="SpacesHeadings"/>).
    /// </summary>
    public static double SpaceAfter(TextSpacing spacing, double size) => spacing == TextSpacing.Relaxed ? size / 2 : 0;

    /// <summary>
    /// Whether a heading that is not the note's first line keeps its space above, which separates sections in the
    /// editor (#234): every preset but Compact, which spaces nothing.
    /// </summary>
    public static bool SpacesHeadings(TextSpacing spacing) => spacing != TextSpacing.Compact;

    /// <summary>How many lines the card being edited shows before the rest is reached by the caret (#326, ADR-016 §2).</summary>
    public const int CollapsedLines = 10;

    /// <summary>How many lines a card that is not being edited shows of its note (the owner's card model, #339, ADR-016 §2).</summary>
    public const int ReadLines = 5;

    /// <summary>
    /// What one line of the note text takes up in the editor, in DIPs (#326): its line height plus the space after its
    /// paragraph. A line of a note is usually a paragraph of its own, so this is the pitch 10 lines are measured in.
    /// </summary>
    /// <param name="lineHeight">The line height preset (#234).</param>
    /// <param name="paragraphs">The paragraph spacing preset (#234).</param>
    /// <param name="size">The note text's size.</param>
    /// <param name="ownLineHeight">
    /// The font's own line height at <paramref name="size"/>, which only Normal uses: the view measures it, as it is the
    /// font's and no number Core knows.
    /// </param>
    public static double EffectiveLineHeight(TextSpacing lineHeight, TextSpacing paragraphs, double size, double ownLineHeight)
    {
        double multiple = LineHeight(lineHeight);
        return (multiple > 0 ? multiple * size : ownLineHeight) + SpaceAfter(paragraphs, size);
    }

    /// <summary>
    /// The tallest the card's editor is (#326): <paramref name="lines"/> lines of <paramref name="lineHeight"/>, or no
    /// limit when <paramref name="expanded"/> (the note at its full length). A note shorter than that is as tall as its
    /// text: this is a cap, not a height. No limit either while no line height is known yet (not laid out).
    /// </summary>
    public static double EditHeight(int lines, double lineHeight, bool expanded)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(lines, 1);

        return expanded || double.IsNaN(lineHeight) || lineHeight <= 0 || double.IsInfinity(lineHeight) ? double.PositiveInfinity : lines * lineHeight;
    }

    /// <summary>
    /// The tallest a card's read view is (#339): <paramref name="lines"/> lines of <paramref name="lineHeight"/>
    /// (<see cref="EffectiveLineHeight"/>, the same line the editor's <see cref="EditHeight"/> counts). A cap, not a
    /// height: a note shorter than that is as tall as its text, and whatever is taller, a picture or any block, is cut
    /// there. No limit while no line height is known yet (not laid out).
    /// </summary>
    public static double ReadHeight(int lines, double lineHeight)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(lines, 1);

        return !double.IsFinite(lineHeight) || lineHeight <= 0 ? double.PositiveInfinity : lines * lineHeight;
    }

    /// <summary>How many lines of the note one notch of the mouse wheel moves it inside its card (#340).</summary>
    public const int WheelLines = 3;

    /// <summary>
    /// Where a wheel turn of <paramref name="wheelDelta"/> (120 per notch, positive away from the user, as Windows reports
    /// it) takes a note scrolled to <paramref name="offset"/> inside its card (#340): <see cref="WheelLines"/> lines of
    /// <paramref name="lineHeight"/> a notch, held to the note's own <paramref name="scrollableHeight"/>. Null when the
    /// note cannot move that way (it fits its card, or is already at that end): the wheel then belongs to the page.
    /// </summary>
    public static double? WheelTarget(double offset, double scrollableHeight, int wheelDelta, double lineHeight)
    {
        if (double.IsNaN(scrollableHeight) || scrollableHeight <= 0 || wheelDelta == 0 || double.IsNaN(lineHeight) || lineHeight <= 0)
        {
            return null;
        }

        double target = Math.Clamp(offset - (wheelDelta / 120.0 * WheelLines * lineHeight), 0, scrollableHeight);
        return Math.Abs(target - offset) < 0.5 ? null : target;
    }
}
