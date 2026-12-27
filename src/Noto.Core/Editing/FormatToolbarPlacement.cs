namespace Noto.Core.Editing;

/// <summary>Where the formatting toolbar shows when text is selected, or that it does not (parity D25, J6).</summary>
public enum FormatToolbarPlacement
{
    /// <summary>Above the selection: Noto's behaviour before the setting had three choices, and the default.</summary>
    Above = 0,

    /// <summary>Below the selection.</summary>
    Below,

    /// <summary>Never shown. The keys and the Format menu still format.</summary>
    Off,
}

/// <summary>The side of a selection the toolbar is drawn on.</summary>
public enum FormatToolbarSide
{
    /// <summary>Above the selection's first line.</summary>
    Above,

    /// <summary>Below the selection's last line.</summary>
    Below,
}

/// <summary>Which side of the selection the toolbar takes, and in how many columns, from the room there is.</summary>
public static class FormatToolbarLayout
{
    /// <summary>
    /// The side to draw the toolbar on: the preferred one when it has room, otherwise the other one.
    /// </summary>
    /// <param name="placement">The chosen placement; <see cref="FormatToolbarPlacement.Off"/> has no side.</param>
    /// <param name="roomAbove">Whether the toolbar fits above the selection.</param>
    /// <param name="roomBelow">Whether the toolbar fits below the selection.</param>
    /// <returns>The side, or <see langword="null"/> when the placement is Off.</returns>
    /// <remarks>
    /// Room on both sides: the preferred one. Room on one side only: that side. Room on neither: the side that is not
    /// preferred, which for Above is what the toolbar always did (below, when there was no room above).
    /// </remarks>
    public static FormatToolbarSide? Side(FormatToolbarPlacement placement, bool roomAbove, bool roomBelow) => placement switch
    {
        FormatToolbarPlacement.Above => roomAbove ? FormatToolbarSide.Above : FormatToolbarSide.Below,
        FormatToolbarPlacement.Below => roomBelow ? FormatToolbarSide.Below : FormatToolbarSide.Above,
        _ => null,
    };

    /// <summary>How many buttons go in a row: all of them when they fit, else half, so the toolbar is two even rows.</summary>
    /// <param name="buttons">How many buttons there are.</param>
    /// <param name="width">The width of all of them in one row, the toolbar's own padding included.</param>
    /// <param name="room">The width there is.</param>
    public static int Columns(int buttons, double width, double room) => width <= room ? buttons : (buttons + 1) / 2;
}
