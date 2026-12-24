namespace Noto.Platform.Windows;

/// <summary>Where the Settings window goes, and whether it has to be raised above the drawer.</summary>
/// <param name="Outer">The window's outer rectangle, in physical pixels.</param>
/// <param name="RaiseWhileActive">
/// The window could not be kept clear of the drawer, which is topmost while shown, so it is raised above it while it is
/// the active window (ADR-007, "The Settings window", the fallback of decision D4).
/// </param>
public readonly record struct SettingsWindowPlace(PixelRect Outer, bool RaiseWhileActive);

/// <summary>
/// Where the Settings window is put (#386, ADR-007): centred on the part of the display the drawer does not cover, so the
/// topmost drawer never sits over it. A pure function of rectangles, so it is tested without a display.
/// </summary>
/// <remarks>
/// <para>
/// <b>The free part</b> is the dock area (<see cref="DockArea"/>, so Dock mode's strip is already outside it) less the
/// drawer, when the drawer is shown: the wider of the two sides it leaves. The drawer is docked to a side edge, so what it
/// leaves is a rectangle; with no drawer, or one that does not touch the dock area, it is the whole dock area.
/// </para>
/// <para>
/// <b>The size</b> is the wanted one, shrunk to fit the free part but not below the minimum. A free part smaller than the
/// minimum is not used: the window is centred on the whole dock area, shrunk to it, and raised while it is active.
/// </para>
/// </remarks>
public static class SettingsWindowPlacement
{
    /// <summary>Places a window of <paramref name="width"/> by <paramref name="height"/> pixels.</summary>
    /// <param name="dockArea">The area the drawer docks in, on the display the drawer is on.</param>
    /// <param name="drawer">The drawer's rectangle while it is shown; <see langword="null"/> when it is hidden.</param>
    /// <param name="width">The wanted outer width.</param>
    /// <param name="height">The wanted outer height.</param>
    /// <param name="minWidth">The window's minimum width.</param>
    /// <param name="minHeight">The window's minimum height.</param>
    public static SettingsWindowPlace Place(PixelRect dockArea, PixelRect? drawer, int width, int height, int minWidth, int minHeight)
    {
        PixelRect free = FreePart(dockArea, drawer);
        bool fits = free.Width >= minWidth && free.Height >= minHeight;
        PixelRect within = fits ? free : dockArea;

        int w = Math.Min(width, within.Width);
        int h = Math.Min(height, within.Height);
        int left = within.Left + ((within.Width - w) / 2);
        int top = within.Top + ((within.Height - h) / 2);
        var outer = new PixelRect(left, top, left + w, top + h);

        return new SettingsWindowPlace(outer, RaiseWhileActive: !fits && drawer is PixelRect d && Overlaps(d, outer));
    }

    private static PixelRect FreePart(PixelRect area, PixelRect? drawer)
    {
        if (drawer is not PixelRect d || !Overlaps(d, area))
        {
            return area;
        }

        PixelRect before = area with { Right = Math.Clamp(d.Left, area.Left, area.Right) };
        PixelRect after = area with { Left = Math.Clamp(d.Right, area.Left, area.Right) };

        return before.Width >= after.Width ? before : after;
    }

    private static bool Overlaps(PixelRect a, PixelRect b) =>
        Math.Min(a.Right, b.Right) > Math.Max(a.Left, b.Left) && Math.Min(a.Bottom, b.Bottom) > Math.Max(a.Top, b.Top);
}
