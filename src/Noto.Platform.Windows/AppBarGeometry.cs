namespace Noto.Platform.Windows;

/// <summary>
/// The rectangles Dock mode hands the shell and takes back (#203, ADR-007 §4), as pure functions.
/// </summary>
/// <remarks>
/// <para>
/// <b>Request.</b> An application desktop toolbar asks for a strip on a screen edge of one display:
/// <c>ABM_QUERYPOS</c> takes a rectangle against the display's edge and moves it clear of what already holds space
/// there (a taskbar on that edge, another toolbar, or one along the top or bottom). The request is the display's
/// whole height and the width wanted, flush with the display's edge, never the work area: the work area is what the
/// shell derives from these reservations, so asking in it would ask for the space that is left, not for the edge.
/// </para>
/// <para>
/// <b>Grant.</b> What <c>ABM_QUERYPOS</c> returns may have moved the edge or the ends; Noto keeps the width it
/// wanted and gives up only the <i>inner</i> side, as the shell's documentation does, so the strip is the width the
/// user chose wherever the shell put its edge.
/// </para>
/// </remarks>
public static class AppBarGeometry
{
    /// <summary>The <c>ABE_*</c> edge value for a dock edge.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="edge"/> is not a dock edge.</exception>
    public static uint ShellEdge(DockEdge edge) => edge switch
    {
        DockEdge.Left => NativeMethods.ABE_LEFT,
        DockEdge.Right => NativeMethods.ABE_RIGHT,
        _ => throw new ArgumentOutOfRangeException(nameof(edge), edge, "Not a dock edge."),
    };

    /// <summary>The rectangle to put to <c>ABM_QUERYPOS</c>: the display's height, <paramref name="widthPx"/> wide, on its edge.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="edge"/> is not a dock edge, or the width is not positive.</exception>
    public static PixelRect Request(DockEdge edge, int widthPx, PixelRect displayBounds)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(widthPx);

        return edge switch
        {
            DockEdge.Left => displayBounds with { Right = displayBounds.Left + widthPx },
            DockEdge.Right => displayBounds with { Left = displayBounds.Right - widthPx },
            _ => throw new ArgumentOutOfRangeException(nameof(edge), edge, "Not a dock edge."),
        };
    }

    /// <summary>The strip to put to <c>ABM_SETPOS</c> and to move the window to: the queried rectangle, at the wanted width on its docked side.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="edge"/> is not a dock edge, or the width is not positive.</exception>
    public static PixelRect Grant(DockEdge edge, int widthPx, PixelRect queried)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(widthPx);

        return edge switch
        {
            DockEdge.Left => queried with { Right = queried.Left + widthPx },
            DockEdge.Right => queried with { Left = queried.Right - widthPx },
            _ => throw new ArgumentOutOfRangeException(nameof(edge), edge, "Not a dock edge."),
        };
    }
}
