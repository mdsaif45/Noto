namespace Noto.Platform.Windows;

/// <summary>
/// The area a docked workspace is placed in and sized against (Dock mode, #203).
/// </summary>
/// <remarks>
/// <para>
/// <b>The work area, with Noto's own reservation added back.</b> Once Noto reserves its edge as an application desktop
/// toolbar, the display's work area shrinks by Noto's own width. Placing and clamping against that would shrink or
/// shift Noto on every re-dock, feeding on its own output. Every dock calculation therefore uses this area instead:
/// the same work area on every other side (a taskbar, another toolbar), and on the docked edge the reservation given
/// back.
/// </para>
/// <para>
/// <b>Idempotent.</b> The edge moves out to the reservation's outer side and never in, so it gives the same area
/// whether the work area has already shrunk (the reservation lies outside it) or not yet (it lies inside it). A
/// reservation on another display, or none, changes nothing.
/// </para>
/// </remarks>
public static class DockArea
{
    /// <summary>The dock area of one display.</summary>
    /// <param name="workArea">The display's work area, as Windows reports it now.</param>
    /// <param name="bounds">The whole display.</param>
    /// <param name="edge">The edge the workspace is docked to.</param>
    /// <param name="ownReservation">The rectangle Noto's reservation was granted, or <see langword="null"/> when there is none.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="edge"/> is not a dock edge.</exception>
    public static PixelRect For(PixelRect workArea, PixelRect bounds, DockEdge edge, PixelRect? ownReservation)
    {
        if (edge is not (DockEdge.Left or DockEdge.Right))
        {
            throw new ArgumentOutOfRangeException(nameof(edge), edge, "Not a dock edge.");
        }

        if (ownReservation is not PixelRect reserved || !Overlaps(reserved, bounds))
        {
            return workArea;
        }

        return edge == DockEdge.Right
            ? workArea with { Right = Math.Min(Math.Max(workArea.Right, reserved.Right), bounds.Right) }
            : workArea with { Left = Math.Max(Math.Min(workArea.Left, reserved.Left), bounds.Left) };
    }

    private static bool Overlaps(PixelRect a, PixelRect b) =>
        Math.Min(a.Right, b.Right) > Math.Max(a.Left, b.Left) && Math.Min(a.Bottom, b.Bottom) > Math.Max(a.Top, b.Top);
}
