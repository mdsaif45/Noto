using Noto.UI.Layout;
using Xunit;

namespace Noto.Windows.Tests;

/// <summary>The redesign's layout classes and overflow rule (docs/architecture/responsive-ui-plan.md, section 2), at their edges.</summary>
public sealed class LayoutRulesTests
{
    [Theory]
    [InlineData(240, LayoutClass.Compact)]
    [InlineData(319.9, LayoutClass.Compact)]
    [InlineData(320, LayoutClass.Regular)]
    [InlineData(360, LayoutClass.Regular)]
    [InlineData(559.9, LayoutClass.Regular)]
    [InlineData(560, LayoutClass.Wide)]
    [InlineData(900, LayoutClass.Wide)]
    public void A_surface_first_shown_takes_the_class_of_its_width(double width, LayoutClass expected) =>
        Assert.Equal(expected, LayoutRules.WidthClass(width, 1));

    [Theory]
    // Growing: 16 past the boundary before it changes.
    [InlineData(335.9, LayoutClass.Compact, LayoutClass.Compact)]
    [InlineData(336, LayoutClass.Compact, LayoutClass.Regular)]
    [InlineData(575.9, LayoutClass.Regular, LayoutClass.Regular)]
    [InlineData(576, LayoutClass.Regular, LayoutClass.Wide)]
    // Shrinking: 16 below it.
    [InlineData(544, LayoutClass.Wide, LayoutClass.Wide)]
    [InlineData(543.9, LayoutClass.Wide, LayoutClass.Regular)]
    [InlineData(304, LayoutClass.Regular, LayoutClass.Regular)]
    [InlineData(303.9, LayoutClass.Regular, LayoutClass.Compact)]
    // A jump over both boundaries lands where it should.
    [InlineData(240, LayoutClass.Wide, LayoutClass.Compact)]
    [InlineData(900, LayoutClass.Compact, LayoutClass.Wide)]
    public void A_class_changes_only_16_past_its_boundary(double width, LayoutClass current, LayoutClass expected) =>
        Assert.Equal(expected, LayoutRules.WidthClass(width, 1, current));

    [Theory]
    [InlineData(360, 1.0, LayoutClass.Regular)]
    [InlineData(360, 1.125, LayoutClass.Regular)]
    [InlineData(360, 1.25, LayoutClass.Compact)]
    [InlineData(700, 1.25, LayoutClass.Wide)]
    [InlineData(700, 1.5, LayoutClass.Regular)]
    [InlineData(700, 2.25, LayoutClass.Compact)]
    [InlineData(1260, 2.25, LayoutClass.Wide)]
    public void Larger_text_is_laid_out_as_a_narrower_surface(double width, double scale, LayoutClass expected) =>
        Assert.Equal(expected, LayoutRules.WidthClass(width, scale));

    [Theory]
    // Settings, whose controls are wide, has its two panes from 640 (SettingsWideFrom), with the same margin.
    [InlineData(639.9, null, LayoutClass.Regular)]
    [InlineData(640, null, LayoutClass.Wide)]
    [InlineData(624, LayoutClass.Wide, LayoutClass.Wide)]
    [InlineData(655.9, LayoutClass.Regular, LayoutClass.Regular)]
    public void A_surface_can_say_where_it_has_room_for_two_panes(double width, LayoutClass? current, LayoutClass expected) =>
        Assert.Equal(expected, LayoutRules.WidthClass(width, 1, current, 640));

    [Theory]
    // 184 beside the notes, 224 from 800, with the same margin; at 150 % text, both and the boundary are half as large again.
    [InlineData(576, 1, null, 184)]
    [InlineData(799.9, 1, null, 184)]
    [InlineData(800, 1, null, 224)]
    [InlineData(790, 1, 224.0, 224)]
    [InlineData(783.9, 1, 224.0, 184)]
    [InlineData(810, 1, 184.0, 184)]
    [InlineData(816, 1, 184.0, 224)]
    [InlineData(900, 1.5, null, 276)]
    [InlineData(1200, 1.5, null, 336)]
    public void The_pane_is_wider_where_there_is_room_and_grows_with_the_text(double width, double scale, double? current, double expected) =>
        Assert.Equal(expected, LayoutRules.PaneWidth(width, scale, current));

    [Theory]
    [InlineData(479.9, null, true)]
    [InlineData(480, null, false)]
    [InlineData(495.9, true, true)]
    [InlineData(496, true, false)]
    [InlineData(464, false, false)]
    [InlineData(463.9, false, true)]
    public void A_low_surface_is_short_with_the_same_margin(double height, bool? current, bool expected) =>
        Assert.Equal(expected, LayoutRules.IsShort(height, 1, current));

    [Fact]
    public void Dragging_an_edge_back_and_forth_over_a_boundary_changes_nothing()
    {
        LayoutClass at = LayoutRules.WidthClass(330, 1);

        foreach (double width in new[] { 318, 322, 310, 334, 306, 320 })
        {
            at = LayoutRules.WidthClass(width, 1, at);
            Assert.Equal(LayoutClass.Regular, at);
        }
    }

    [Theory]
    // Three buttons of 80, 160 and 70, 8 apart, and a More of 36: 326 in all.
    [InlineData(326, "")]
    [InlineData(325, "2")]
    [InlineData(292, "2")]
    [InlineData(291, "1,2")]
    [InlineData(124, "1,2")]
    [InlineData(123, "0,1,2")]
    public void The_lowest_priority_goes_to_More_first_and_More_itself_is_counted(double room, string expected)
    {
        bool[] over = ActionFit.Overflowed(Widths, Priorities, 8, 36, room);
        Assert.Equal(expected, string.Join(',', over.Select((o, i) => (o, i)).Where(x => x.o).Select(x => x.i)));
    }

    [Fact]
    public void Among_equals_the_last_goes_first_and_an_action_that_is_not_shown_takes_no_room()
    {
        Assert.Equal([false, false, true], ActionFit.Overflowed(Widths, Equal, 8, 36, 300));
        Assert.Equal([false, false, false], ActionFit.Overflowed(WithHidden, Equal, 8, 36, 158));
    }

    [Theory]
    [InlineData(400, 0, 400)]
    [InlineData(640, 0, 640)]
    [InlineData(788, 74, 640)]
    [InlineData(1284, 322, 640)]
    [InlineData(double.PositiveInfinity, 0, 640)]
    public void A_column_is_in_the_middle_of_its_room_and_never_wider_than_it_may_be(double room, double start, double width) =>
        Assert.Equal((start, width), ColumnPlace.In(room, 640));

    private static readonly double[] Widths = [80, 160, 70];
    private static readonly double[] WithHidden = [80, 0, 70];
    private static readonly int[] Priorities = [2, 1, 0];
    private static readonly int[] Equal = [0, 0, 0];
}
