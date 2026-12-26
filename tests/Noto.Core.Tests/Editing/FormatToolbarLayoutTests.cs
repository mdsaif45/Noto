using Noto.Core.Editing;
using Noto.Core.Settings;
using Xunit;

namespace Noto.Core.Tests.Editing;

/// <summary>The formatting toolbar's placement (parity D25, J6): the setting, and the side it takes for the room there is.</summary>
public sealed class FormatToolbarLayoutTests
{
    [Fact]
    public void The_placement_is_an_editor_setting_that_defaults_to_above()
    {
        Assert.Equal("editor.format-toolbar-placement", SettingKeys.EditorFormatToolbarPlacement.Name);
        Assert.Equal(FormatToolbarPlacement.Above, SettingKeys.EditorFormatToolbarPlacement.Default);
        Assert.Equal(SettingValueKind.Enumeration, SettingKeys.EditorFormatToolbarPlacement.Kind);
        Assert.Contains(SettingKeys.EditorFormatToolbarPlacement, SettingKeys.All);
        Assert.Equal([FormatToolbarPlacement.Above, FormatToolbarPlacement.Below, FormatToolbarPlacement.Off], Enum.GetValues<FormatToolbarPlacement>());
        Assert.True(SettingKeys.EditorFormatToolbarPlacement.IsValid(FormatToolbarPlacement.Off));
        Assert.False(SettingKeys.EditorFormatToolbarPlacement.IsValid((FormatToolbarPlacement)3));
    }

    [Theory]
    [InlineData(FormatToolbarPlacement.Above, true, true, FormatToolbarSide.Above)]
    [InlineData(FormatToolbarPlacement.Below, true, true, FormatToolbarSide.Below)]
    [InlineData(FormatToolbarPlacement.Above, true, false, FormatToolbarSide.Above)]
    [InlineData(FormatToolbarPlacement.Below, true, false, FormatToolbarSide.Above)]
    [InlineData(FormatToolbarPlacement.Above, false, true, FormatToolbarSide.Below)]
    [InlineData(FormatToolbarPlacement.Below, false, true, FormatToolbarSide.Below)]
    [InlineData(FormatToolbarPlacement.Above, false, false, FormatToolbarSide.Below)]
    [InlineData(FormatToolbarPlacement.Below, false, false, FormatToolbarSide.Above)]
    public void The_toolbar_takes_the_preferred_side_when_it_has_room_and_the_other_when_it_has_not(
        FormatToolbarPlacement placement, bool roomAbove, bool roomBelow, FormatToolbarSide expected)
    {
        Assert.Equal(expected, FormatToolbarLayout.Side(placement, roomAbove, roomBelow));
    }

    [Theory]
    [InlineData(8, 262, 300, 8)]
    [InlineData(8, 262, 262, 8)]
    [InlineData(8, 262, 261, 4)]
    [InlineData(7, 230, 160, 4)]
    public void The_toolbar_is_one_row_where_it_fits_and_two_even_rows_where_it_does_not(int buttons, double width, double room, int expected)
    {
        Assert.Equal(expected, FormatToolbarLayout.Columns(buttons, width, room));
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void Off_has_no_side_whatever_the_room(bool roomAbove, bool roomBelow)
    {
        Assert.Null(FormatToolbarLayout.Side(FormatToolbarPlacement.Off, roomAbove, roomBelow));
    }
}
