using Noto.Core.Notes;
using Xunit;

namespace Noto.Core.Tests.Notes;

/// <summary>#341 (J24): <see cref="NewNoteColour.Pick"/>, the colour a new note starts with.</summary>
public sealed class NewNoteColourTests
{
    [Fact]
    public void Random_can_reach_all_six_colours_when_there_is_no_previous_note()
    {
        var picked = Enumerable.Range(0, 6).Select(i => NewNoteColour.Pick(NewNoteColour.Random, null, i)).ToList();

        Assert.Equal(NoteColor.Keys.Order(), picked.Order());
    }

    [Theory]
    [InlineData("note1")]
    [InlineData("note4")]
    [InlineData("note6")]
    public void Random_never_gives_the_previous_colour_and_still_reaches_the_other_five(string previous)
    {
        var picked = Enumerable.Range(0, 60).Select(i => NewNoteColour.Pick(NewNoteColour.Random, previous, i)).ToList();

        Assert.DoesNotContain(previous, picked);
        Assert.Equal(NoteColor.Keys.Where(k => k != previous).Order(), picked.Distinct().Order());
    }

    [Theory]
    [InlineData(-7)]
    [InlineData(int.MaxValue)]
    [InlineData(int.MinValue)]
    public void Any_random_number_gives_a_palette_colour(int randomIndex) =>
        Assert.Contains(NewNoteColour.Pick(NewNoteColour.Random, "note2", randomIndex), NoteColor.Keys);

    [Fact]
    public void None_gives_no_colour_whatever_came_before()
    {
        Assert.Null(NewNoteColour.Pick(NewNoteColour.None, null, 3));
        Assert.Null(NewNoteColour.Pick(NewNoteColour.None, "note2", 0));
    }

    [Fact]
    public void A_named_colour_gives_that_colour_even_when_it_is_the_previous_one()
    {
        Assert.All(NoteColor.Keys, key => Assert.Equal(key, NewNoteColour.Pick(key, key, 2)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("note7")]
    [InlineData("Blue")]
    [InlineData(" ")]
    public void A_missing_or_invalid_setting_reads_as_random(string? setting)
    {
        var picked = Enumerable.Range(0, 5).Select(i => NewNoteColour.Pick(setting, "note1", i)).ToList();

        Assert.All(picked, key => Assert.Contains(key, NoteColor.Keys));
        Assert.DoesNotContain("note1", picked);
        Assert.True(picked.Distinct().Count() > 1);
    }

    [Fact]
    public void The_setting_is_valid_as_random_none_or_a_palette_key()
    {
        Assert.True(NewNoteColour.IsValidSetting("random"));
        Assert.True(NewNoteColour.IsValidSetting(string.Empty));
        Assert.All(NoteColor.Keys, key => Assert.True(NewNoteColour.IsValidSetting(key)));
        Assert.False(NewNoteColour.IsValidSetting(null));
        Assert.False(NewNoteColour.IsValidSetting("Random"));
        Assert.False(NewNoteColour.IsValidSetting("note0"));
    }
}
