using Noto.Platform.Windows;
using Xunit;

namespace Noto.Windows.Tests;

/// <summary>
/// Dock mode's geometry (#203): the dock area that gives Noto's own reservation back to the work area, and the
/// rectangles asked of and taken from the shell. Constructed displays only; nothing here talks to the shell.
/// </summary>
public sealed class DockAreaTests
{
    private static readonly PixelRect Bounds = new(0, 0, 1920, 1080);
    private static readonly PixelRect Work = new(0, 0, 1920, 1032);
    private static readonly FrameInset Inset = new(7, 0, 7, 7);

    private static DisplayMonitor Display(PixelRect work, uint dpi = 96) =>
        new(MonitorId.From("dock#id"), "\\\\.\\DISPLAY1", Bounds, work, dpi, isPrimary: true);

    // ------------------------------------------------------------ the dock area

    [Fact]
    public void Without_a_reservation_the_dock_area_is_the_work_area()
    {
        Assert.Equal(Work, DockArea.For(Work, Bounds, DockEdge.Right, null));
        Assert.Equal(Work, DockArea.For(Work, Bounds, DockEdge.Left, null));
    }

    [Fact]
    public void A_right_reservation_the_shell_has_taken_out_of_the_work_area_is_given_back()
    {
        var reserved = new PixelRect(1560, 0, 1920, 1032);
        var shrunk = Work with { Right = 1560 };

        Assert.Equal(Work, DockArea.For(shrunk, Bounds, DockEdge.Right, reserved));
    }

    [Fact]
    public void A_left_reservation_the_shell_has_taken_out_of_the_work_area_is_given_back()
    {
        var reserved = new PixelRect(0, 0, 360, 1032);
        var shrunk = Work with { Left = 360 };

        Assert.Equal(Work, DockArea.For(shrunk, Bounds, DockEdge.Left, reserved));
    }

    [Fact]
    public void The_dock_area_is_the_same_before_and_after_the_work_area_shrinks()
    {
        // The shell updates the work area after SETPOS, not at it: either reading must give one answer, or a re-dock
        // taken in between would move Noto.
        var reserved = new PixelRect(1560, 0, 1920, 1032);

        Assert.Equal(
            DockArea.For(Work, Bounds, DockEdge.Right, reserved),
            DockArea.For(Work with { Right = 1560 }, Bounds, DockEdge.Right, reserved));
    }

    [Fact]
    public void Every_other_side_keeps_what_the_shell_reports()
    {
        // A taskbar on the left and one at the top stay out of the area.
        var work = new PixelRect(48, 40, 1560, 1080);
        var reserved = new PixelRect(1560, 40, 1920, 1080);

        Assert.Equal(new PixelRect(48, 40, 1920, 1080), DockArea.For(work, Bounds, DockEdge.Right, reserved));
    }

    [Fact]
    public void A_reservation_on_another_display_changes_nothing()
    {
        var elsewhere = new PixelRect(3480, 0, 3840, 1032);

        Assert.Equal(Work, DockArea.For(Work, Bounds, DockEdge.Right, elsewhere));
    }

    [Fact]
    public void The_area_never_reaches_past_the_display()
    {
        Assert.Equal(Work, DockArea.For(Work, Bounds, DockEdge.Right, new PixelRect(1560, 0, 2200, 1032)));
    }

    [Fact]
    public void An_undefined_edge_is_refused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => DockArea.For(Work, Bounds, (DockEdge)7, null));
    }

    // ------------------------------------------------------------ no feedback

    [Theory]
    [InlineData(DockEdge.Right)]
    [InlineData(DockEdge.Left)]
    public void Docking_against_the_shrunk_work_area_gives_the_plain_dock(DockEdge edge)
    {
        PixelRect plain = DockGeometry.VisibleBounds(Display(Work), edge, 360).Bounds;
        PixelRect shrunkWork = edge == DockEdge.Right ? Work with { Right = plain.Left } : Work with { Left = plain.Right };

        // Noto's own strip is out of the work area: it must dock where it docks without Dock, at the same width.
        PixelRect again = DockGeometry.VisibleBounds(Display(shrunkWork), edge, 360, plain).Bounds;

        Assert.Equal(plain, again);
    }

    [Fact]
    public void Without_the_reservation_given_back_the_dock_would_move_inward_each_time()
    {
        // The loop the dock area prevents, shown: docked against the shrunk work area alone, Noto lands inside it.
        var shrunk = Work with { Right = 1560 };

        Assert.Equal(new PixelRect(1200, 0, 1560, 1032), DockGeometry.VisibleBounds(Display(shrunk), DockEdge.Right, 360).Bounds);
        Assert.Equal(new PixelRect(1560, 0, 1920, 1032), DockGeometry.VisibleBounds(Display(shrunk), DockEdge.Right, 360, new PixelRect(1560, 0, 1920, 1032)).Bounds);
    }

    [Fact]
    public void The_widest_width_is_half_of_the_dock_area_not_of_the_work_area_left_over()
    {
        // 1920 wide: half is 960, capped at 900. Against the 1560 left after a 360 strip the cap would be 780.
        var reserved = new PixelRect(1560, 0, 1920, 1032);
        var shrunk = Work with { Right = 1560 };

        Assert.Equal(900, DockGeometry.VisibleBounds(Display(shrunk), DockEdge.Right, 2000, reserved).Bounds.Width);
        Assert.Equal(780, DockGeometry.VisibleBounds(Display(shrunk), DockEdge.Right, 2000).Bounds.Width);
    }

    [Fact]
    public void The_outer_bounds_of_a_reserved_dock_overhang_the_strip_by_the_inset()
    {
        var reserved = new PixelRect(1560, 0, 1920, 1032);
        var shrunk = Work with { Right = 1560 };

        Assert.Equal(new PixelRect(1553, 0, 1927, 1039), DockGeometry.OuterBounds(Display(shrunk), DockEdge.Right, 360, Inset, reserved));
    }

    [Fact]
    public void A_drag_step_is_refitted_against_the_dock_area()
    {
        var reserved = new PixelRect(1560, 0, 1920, 1032);
        var shrunk = Work with { Right = 1560 };

        // The inner edge dragged out to 1000 wide (visible) on a shrunk work area: 900 is the cap, from the dock area.
        PixelRect fitted = DockGeometry.ResizedOuterBounds(Display(shrunk), DockEdge.Right, new PixelRect(913, 0, 1927, 1039), Inset, reserved);

        Assert.Equal(900, fitted.Width - Inset.Left - Inset.Right);
        Assert.Equal(1927, fitted.Right);
    }

    [Fact]
    public void The_position_guard_sends_a_foreign_move_back_to_the_strip()
    {
        var reserved = new PixelRect(1560, 0, 1920, 1032);
        var shrunk = Work with { Right = 1560 };
        var current = new PixelRect(1553, 0, 1927, 1039);

        PixelRect? target = DockedWindow.GuardTarget([Display(shrunk)], DockEdge.Right, current, new PixelRect(100, 100, 474, 600), 360, 360, Inset, reserved);

        Assert.Equal(current, target);
    }

    // ------------------------------------------------------------ the shell's rectangles

    [Fact]
    public void The_request_is_the_display_height_on_the_display_edge()
    {
        Assert.Equal(new PixelRect(1560, 0, 1920, 1080), AppBarGeometry.Request(DockEdge.Right, 360, Bounds));
        Assert.Equal(new PixelRect(0, 0, 360, 1080), AppBarGeometry.Request(DockEdge.Left, 360, Bounds));
    }

    [Fact]
    public void A_request_follows_a_display_with_an_offset_origin()
    {
        var left = new PixelRect(-1920, 78, 0, 1158);

        Assert.Equal(new PixelRect(-360, 78, 0, 1158), AppBarGeometry.Request(DockEdge.Right, 360, left));
    }

    [Fact]
    public void The_grant_keeps_the_width_and_gives_up_only_the_inner_side()
    {
        // The shell moved the right edge in 48 px (a taskbar there) and cut the bottom: width is still 360.
        var queried = new PixelRect(1500, 0, 1872, 1032);

        Assert.Equal(new PixelRect(1512, 0, 1872, 1032), AppBarGeometry.Grant(DockEdge.Right, 360, queried));
        Assert.Equal(new PixelRect(48, 0, 408, 1032), AppBarGeometry.Grant(DockEdge.Left, 360, new PixelRect(48, 0, 420, 1032)));
    }

    [Fact]
    public void The_shell_edges_are_the_documented_values()
    {
        Assert.Equal(0u, AppBarGeometry.ShellEdge(DockEdge.Left));
        Assert.Equal(2u, AppBarGeometry.ShellEdge(DockEdge.Right));
        Assert.Throws<ArgumentOutOfRangeException>(() => AppBarGeometry.ShellEdge((DockEdge)7));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void A_strip_needs_a_positive_width(int width)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => AppBarGeometry.Request(DockEdge.Right, width, Bounds));
        Assert.Throws<ArgumentOutOfRangeException>(() => AppBarGeometry.Grant(DockEdge.Right, width, Bounds));
    }
}
