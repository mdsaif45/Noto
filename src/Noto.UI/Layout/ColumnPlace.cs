namespace Noto.UI.Layout;

/// <summary>
/// Where a column that has a widest size goes in the room it is given. Pure, so it is unit tested without a window;
/// <c>CenteredColumn</c> is its only caller.
/// </summary>
public static class ColumnPlace
{
    /// <summary>
    /// A column at most <paramref name="most"/> wide in <paramref name="room"/>: in the middle, or all of the room there is.
    /// Nothing about its content is asked, so two pages in the same room always start at the same place.
    /// </summary>
    public static (double Start, double Width) In(double room, double most)
    {
        double width = Math.Min(room, most);
        return (double.IsInfinity(room) ? 0 : (room - width) / 2, width);
    }
}
