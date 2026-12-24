using Noto.Platform.Windows;
using Xunit;

namespace Noto.Windows.Tests;

/// <summary>
/// Where the Settings window goes (#386, ADR-007 "The Settings window"): on the part of the display the drawer does not
/// cover, centred, clamped, and raised only where it cannot be kept clear. Constructed rectangles only.
/// </summary>
public sealed class SettingsWindowPlacementTests
{
    private static readonly PixelRect Area = new(0, 0, 1920, 1032);

    // The default and the smallest size, at 100%.
    private const int W = 760;
    private const int H = 600;
    private const int MinW = 640;
    private const int MinH = 480;

    private static SettingsWindowPlace Place(PixelRect area, PixelRect? drawer, int width = W, int height = H) =>
        SettingsWindowPlacement.Place(area, drawer, width, height, MinW, MinH);

    [Fact]
    public void With_no_drawer_it_is_centred_on_the_dock_area()
    {
        SettingsWindowPlace place = Place(Area, null);

        Assert.Equal(new PixelRect(580, 216, 1340, 816), place.Outer);
        Assert.False(place.RaiseWhileActive);
    }

    [Fact]
    public void Beside_a_drawer_on_the_right_it_is_centred_on_what_is_left_of_it()
    {
        // 360 DIP wide drawer on the right edge: the free part is 0..1560.
        var drawer = new PixelRect(1560, 0, 1920, 1032);

        SettingsWindowPlace place = Place(Area, drawer);

        Assert.Equal(new PixelRect(400, 216, 1160, 816), place.Outer);
        Assert.False(place.RaiseWhileActive);
        Assert.True(place.Outer.Right <= drawer.Left);
    }

    [Fact]
    public void Beside_a_drawer_on_the_left_it_is_centred_on_what_is_right_of_it()
    {
        var drawer = new PixelRect(0, 0, 360, 1032);

        SettingsWindowPlace place = Place(Area, drawer);

        Assert.Equal(new PixelRect(760, 216, 1520, 816), place.Outer);
        Assert.False(place.RaiseWhileActive);
        Assert.True(place.Outer.Left >= drawer.Right);
    }

    [Fact]
    public void A_free_part_smaller_than_the_wanted_size_shrinks_the_window_down_to_its_minimum()
    {
        // 1100 wide display, 360 drawer on the right: 740 free, so 740 wide, not 760.
        var area = new PixelRect(0, 0, 1100, 1032);
        var drawer = new PixelRect(740, 0, 1100, 1032);

        SettingsWindowPlace place = Place(area, drawer);

        Assert.Equal(740, place.Outer.Width);
        Assert.Equal(H, place.Outer.Height);
        Assert.False(place.RaiseWhileActive);
        Assert.True(place.Outer.Right <= drawer.Left);
    }

    [Fact]
    public void Where_no_free_part_holds_the_minimum_it_is_centred_on_the_whole_area_and_raised()
    {
        // 900 wide display, 360 drawer: 540 free, under the 640 minimum. The fallback: raised above the topmost drawer.
        var area = new PixelRect(0, 0, 900, 700);
        var drawer = new PixelRect(540, 0, 900, 700);

        SettingsWindowPlace place = Place(area, drawer);

        Assert.Equal(new PixelRect(70, 50, 830, 650), place.Outer);
        Assert.True(place.RaiseWhileActive);
    }

    [Fact]
    public void A_display_smaller_than_the_window_clamps_it_to_the_display_and_still_never_leaves_it()
    {
        var area = new PixelRect(100, 50, 800, 450);

        SettingsWindowPlace place = Place(area, null);

        Assert.Equal(area, place.Outer);
    }

    [Fact]
    public void An_area_with_a_negative_origin_keeps_the_window_inside_it()
    {
        // A display arranged left of and above the primary has negative coordinates; nothing assumes (0, 0).
        var area = new PixelRect(-1920, -200, 0, 832);
        var drawer = new PixelRect(-360, -200, 0, 832);

        SettingsWindowPlace place = Place(area, drawer);

        Assert.True(place.Outer.Left >= area.Left && place.Outer.Top >= area.Top && place.Outer.Right <= drawer.Left && place.Outer.Bottom <= area.Bottom);
        Assert.False(place.RaiseWhileActive);
    }

    [Fact]
    public void A_drawer_that_does_not_touch_the_area_leaves_all_of_it()
    {
        // The drawer is on another display: it covers none of this one.
        var elsewhere = new PixelRect(2000, 0, 2360, 1032);

        Assert.Equal(Place(Area, null), Place(Area, elsewhere));
    }

    [Fact]
    public void The_window_is_always_inside_the_dock_area_and_never_under_the_drawer_unless_raised()
    {
        foreach (int display in new[] { 800, 1000, 1280, 1920, 2560 })
        {
            var area = new PixelRect(0, 0, display, 900);

            foreach (PixelRect drawer in new[] { new PixelRect(display - 360, 0, display, 900), new PixelRect(0, 0, 360, 900) })
            {
                SettingsWindowPlace place = Place(area, drawer);
                PixelRect o = place.Outer;

                Assert.True(o.Left >= area.Left && o.Right <= area.Right && o.Top >= area.Top && o.Bottom <= area.Bottom, $"{display}: {o}");

                bool overlaps = Math.Min(o.Right, drawer.Right) > Math.Max(o.Left, drawer.Left);
                Assert.True(!overlaps || place.RaiseWhileActive, $"{display}: {o} over {drawer} and not raised");
            }
        }
    }
}
