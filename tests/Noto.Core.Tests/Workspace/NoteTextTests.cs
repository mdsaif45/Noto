using Noto.Core.Settings;
using Noto.Core.Workspace;
using Xunit;

namespace Noto.Core.Tests.Workspace;

/// <summary>
/// F13 (#154): the note text's fonts and sizes, and the steps the size shortcuts take (G41, G42); #234: what its line
/// height and paragraph spacing presets measure.
/// </summary>
public sealed class NoteTextTests
{
    [Theory]
    [InlineData(14, 1, 15)]
    [InlineData(16, 1, 18)]
    [InlineData(24, 1, 24)]   // held at the top
    [InlineData(14, -1, 13)]
    [InlineData(18, -1, 16)]
    [InlineData(10, -1, 10)]  // held at the bottom
    [InlineData(17, 1, 18)]   // between steps: the next step up
    [InlineData(17, -1, 16)]  // between steps: the next step down
    public void A_size_steps_to_the_next_size_in_its_direction_and_holds_at_the_ends(double size, int direction, double expected)
    {
        Assert.Equal(expected, NoteText.Step(size, direction));
    }

    [Fact]
    public void Every_step_is_a_size_that_may_be_stored_and_the_default_is_one_of_them()
    {
        Assert.True(NoteText.IsSize(NoteText.DefaultSize));
        Assert.All(NoteText.Sizes, size => Assert.True(NoteText.IsSize(NoteText.Step(size, 1)) && NoteText.IsSize(NoteText.Step(size, -1))));
        Assert.Equal(NoteText.Sizes.Order(), NoteText.Sizes);
        Assert.False(NoteText.IsSize(17));
        Assert.False(NoteText.IsSize(double.NaN));
    }

    [Fact]
    public void A_font_is_the_default_or_one_of_the_listed_families_exactly()
    {
        Assert.True(NoteText.IsFont(NoteText.DefaultFont));
        Assert.All(NoteText.Fonts, font => Assert.True(NoteText.IsFont(font)));
        Assert.False(NoteText.IsFont("georgia"));
        Assert.False(NoteText.IsFont("Comic Sans MS"));
        Assert.DoesNotContain(NoteText.DefaultFont, NoteText.Fonts);
    }

    [Theory]
    [InlineData(TextSpacing.Compact, 1.15)]
    [InlineData(TextSpacing.Normal, 0)]     // the font's own: Noto's look before the setting
    [InlineData(TextSpacing.Relaxed, 1.5)]
    public void A_line_height_is_a_multiple_of_the_text_size_and_normal_keeps_the_fonts_own(TextSpacing spacing, double multiple)
    {
        Assert.Equal(multiple, NoteText.LineHeight(spacing));
    }

    [Theory]
    [InlineData(TextSpacing.Compact, 14, 0, false)]
    [InlineData(TextSpacing.Normal, 14, 0, true)]      // Noto's look before the setting: no space after, headings spaced
    [InlineData(TextSpacing.Relaxed, 14, 7, true)]
    [InlineData(TextSpacing.Relaxed, 24, 12, true)]    // half the size, at every size
    public void Paragraph_spacing_is_half_the_size_after_each_paragraph_relaxed_and_compact_spaces_nothing(TextSpacing spacing, double size, double after, bool headings)
    {
        Assert.Equal(after, NoteText.SpaceAfter(spacing, size));
        Assert.Equal(headings, NoteText.SpacesHeadings(spacing));
    }

    [Fact]
    public void Compact_is_tighter_and_relaxed_looser_than_normal()
    {
        Assert.True(NoteText.LineHeight(TextSpacing.Compact) < NoteText.LineHeight(TextSpacing.Relaxed));
        Assert.True(NoteText.LineHeight(TextSpacing.Relaxed) > 1.35);   // above the default family's own height
        Assert.True(NoteText.SpaceAfter(TextSpacing.Relaxed, NoteText.DefaultSize) > NoteText.SpaceAfter(TextSpacing.Normal, NoteText.DefaultSize));
    }

    [Fact]
    public void Both_settings_are_declared_normal_by_default_and_refuse_a_value_that_is_not_a_preset()
    {
        Assert.Equal([TextSpacing.Compact, TextSpacing.Normal, TextSpacing.Relaxed], Enum.GetValues<TextSpacing>());

        foreach ((SettingKey<TextSpacing> key, string name) in new[] { (SettingKeys.AppearanceLineHeight, "appearance.line-height"), (SettingKeys.AppearanceParagraphSpacing, "appearance.paragraph-spacing") })
        {
            Assert.Equal(name, key.Name);
            Assert.Equal(TextSpacing.Normal, key.Default);
            Assert.Equal(SettingValueKind.Enumeration, key.Kind);
            Assert.Contains(key, SettingKeys.All);
            Assert.All(Enum.GetValues<TextSpacing>(), v => Assert.True(key.IsValid(v)));
            Assert.False(key.IsValid((TextSpacing)3));
        }
    }

    [Fact]
    public void A_card_being_edited_shows_ten_lines()
    {
        Assert.Equal(10, NoteText.CollapsedLines);
    }

    [Theory]
    [InlineData(10, 20, 200)]
    [InlineData(10, 16.5, 165)]
    [InlineData(1, 18, 18)]
    public void Collapsed_the_editor_is_that_many_lines_tall(int lines, double lineHeight, double height)
    {
        Assert.Equal(height, NoteText.EditHeight(lines, lineHeight, expanded: false));
    }

    [Theory]
    [InlineData(10, 20)]
    [InlineData(1, 18)]
    [InlineData(10, 0)]
    public void Expanded_the_editor_has_no_limit(int lines, double lineHeight)
    {
        Assert.Equal(double.PositiveInfinity, NoteText.EditHeight(lines, lineHeight, expanded: true));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void With_no_line_height_known_yet_there_is_no_limit(double lineHeight)
    {
        Assert.Equal(double.PositiveInfinity, NoteText.EditHeight(10, lineHeight, expanded: false));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void Fewer_than_one_line_is_refused(int lines)
    {
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => NoteText.EditHeight(lines, 20, expanded: false));
    }

    [Fact]
    public void An_inactive_card_reads_five_lines_and_an_editing_one_ten()
    {
        Assert.Equal(5, NoteText.ReadLines);
        Assert.Equal(10, NoteText.CollapsedLines);
        Assert.True(NoteText.ReadLines < NoteText.CollapsedLines);
    }

    [Theory]
    [InlineData(5, 20, 100)]
    [InlineData(5, 16.5, 82.5)]
    [InlineData(1, 18, 18)]
    public void The_read_view_is_at_most_that_many_lines_tall(int lines, double lineHeight, double height)
    {
        Assert.Equal(height, NoteText.ReadHeight(lines, lineHeight));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void With_no_line_height_known_yet_the_read_view_has_no_limit(double lineHeight)
    {
        Assert.Equal(double.PositiveInfinity, NoteText.ReadHeight(NoteText.ReadLines, lineHeight));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void The_read_view_of_fewer_than_one_line_is_refused(int lines)
    {
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => NoteText.ReadHeight(lines, 20));
    }

    [Fact]
    public void The_read_view_and_the_editor_count_the_same_line_so_a_card_is_half_as_tall_inactive_as_editing()
    {
        foreach (TextSpacing line in Enum.GetValues<TextSpacing>())
        {
            foreach (TextSpacing paragraphs in Enum.GetValues<TextSpacing>())
            {
                double pitch = NoteText.EffectiveLineHeight(line, paragraphs, 14, 19);
                Assert.Equal(NoteText.EditHeight(NoteText.CollapsedLines, pitch, expanded: false) / 2, NoteText.ReadHeight(NoteText.ReadLines, pitch), 6);
            }
        }
    }

    [Theory]
    [InlineData(TextSpacing.Normal, TextSpacing.Normal, 14, 19, 19)]       // the font's own height, measured by the view
    [InlineData(TextSpacing.Compact, TextSpacing.Normal, 20, 99, 23)]      // 1.15 of the size; the measured height is not used
    [InlineData(TextSpacing.Relaxed, TextSpacing.Normal, 14, 99, 21)]      // 1.5 of the size
    [InlineData(TextSpacing.Normal, TextSpacing.Relaxed, 14, 19, 26)]      // the font's own height plus half the size after each paragraph
    [InlineData(TextSpacing.Relaxed, TextSpacing.Relaxed, 20, 99, 40)]     // 30 + 10
    [InlineData(TextSpacing.Compact, TextSpacing.Compact, 10, 99, 11.5)]   // compact paragraphs add nothing
    public void A_line_is_its_line_height_plus_the_space_after_its_paragraph(TextSpacing lineHeight, TextSpacing paragraphs, double size, double own, double expected)
    {
        Assert.Equal(expected, NoteText.EffectiveLineHeight(lineHeight, paragraphs, size, own), 6);
    }

    [Fact]
    public void Ten_lines_follow_the_note_text_size_and_both_spacing_settings()
    {
        double Cap(TextSpacing line, TextSpacing paragraphs, double size) =>
            NoteText.EditHeight(NoteText.CollapsedLines, NoteText.EffectiveLineHeight(line, paragraphs, size, size * 1.3), expanded: false);

        Assert.True(Cap(TextSpacing.Normal, TextSpacing.Normal, 18) > Cap(TextSpacing.Normal, TextSpacing.Normal, 14));
        Assert.True(Cap(TextSpacing.Relaxed, TextSpacing.Normal, 14) > Cap(TextSpacing.Compact, TextSpacing.Normal, 14));
        Assert.True(Cap(TextSpacing.Normal, TextSpacing.Relaxed, 14) > Cap(TextSpacing.Normal, TextSpacing.Normal, 14));
    }

    [Theory]
    [InlineData(0, 400, -120, 60)]       // one notch down is three lines
    [InlineData(100, 400, -240, 220)]    // two notches
    [InlineData(100, 400, 120, 40)]      // one notch up
    [InlineData(380, 400, -120, 400)]    // held to the bottom
    [InlineData(30, 400, 120, 0)]        // held to the top
    [InlineData(0, 400, -30, 15)]        // a touchpad's small step is proportional
    public void A_wheel_turn_moves_a_note_three_lines_a_notch_inside_its_card(double offset, double scrollable, int delta, double expected)
    {
        Assert.Equal(expected, NoteText.WheelTarget(offset, scrollable, delta, 20));
    }

    [Theory]
    [InlineData(0, 0, -120)]        // the note fits its card
    [InlineData(400, 400, -120)]    // already at the bottom: the wheel is the page's
    [InlineData(0, 400, 120)]       // already at the top
    [InlineData(0, 400, 0)]         // no movement asked for
    public void A_wheel_turn_the_note_cannot_follow_is_the_pages(double offset, double scrollable, int delta)
    {
        Assert.Null(NoteText.WheelTarget(offset, scrollable, delta, 20));
    }

    [Fact]
    public void A_wheel_turn_without_a_known_line_height_moves_nothing()
    {
        Assert.Null(NoteText.WheelTarget(0, 400, -120, 0));
    }

    [Theory]
    [InlineData(0, 300, 120, false)]        // a turn away from the user scrolls up: nothing above the top
    [InlineData(0, 300, -120, true)]        // down from the top
    [InlineData(150, 300, 120, true)]       // mid-way: both ways
    [InlineData(150, 300, -120, true)]
    [InlineData(300, 300, -120, false)]     // at the bottom: no more down
    [InlineData(300, 300, 120, true)]       // but up
    [InlineData(299.7, 300, -120, false)]   // a fractional offset is still the end
    [InlineData(0.3, 300, 120, false)]      // and still the top
    [InlineData(1, 300, 120, true)]
    [InlineData(299, 300, -120, true)]
    [InlineData(0, 0, -120, false)]         // nothing to scroll
    [InlineData(0, 0, 120, false)]
    [InlineData(100, 300, 0, false)]        // no turn, no direction
    public void A_scroller_can_scroll_a_wheel_turn_unless_it_is_at_that_end(double offset, double scrollable, int delta, bool expected)
    {
        Assert.Equal(expected, NoteText.CanScroll(offset, scrollable, delta));
    }

    [Theory]
    [InlineData(true, true, WheelScrollTarget.Editor)]    // the note can scroll that way: the note
    [InlineData(false, true, WheelScrollTarget.Page)]     // at its top or bottom: the page (chaining)
    [InlineData(false, false, WheelScrollTarget.Page)]    // fits its 10 lines, or expanded: the page
    [InlineData(true, false, WheelScrollTarget.Page)]     // nothing to scroll is never the note
    public void A_wheel_turn_scrolls_the_note_while_it_can_and_then_the_page(bool canScroll, bool overflows, WheelScrollTarget expected)
    {
        Assert.Equal(expected, NoteText.WheelTarget(canScroll, overflows));
    }
}
