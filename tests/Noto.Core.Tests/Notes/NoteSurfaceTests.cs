using Noto.Core.Notes;
using Xunit;

namespace Noto.Core.Tests.Notes;

/// <summary>
/// The card's effective surface colour (2026-12-02): the one value the card, the editor's background and its hidden
/// markup agree on, so a coloured card is its colour read or edited.
/// </summary>
public sealed class NoteSurfaceTests
{
    private static readonly SurfaceColor White = SurfaceColor.Opaque(255, 255, 255);
    private static readonly SurfaceColor DarkCard = SurfaceColor.Opaque(0x2D, 0x2D, 0x2D);

    // Light's Blue tint, #403A96F5, over the card.
    private static readonly SurfaceColor BlueTint = new(0x40, 0x3A, 0x96, 0xF5);

    [Fact]
    public void A_translucent_layer_is_laid_over_the_card_per_channel_rounded_to_the_nearest_step()
    {
        // 64/255 of each tint channel plus the rest of the card: 255 - 64/255 * (255 - c), so 206, 229, 252.
        Assert.Equal(new SurfaceColor(255, 206, 229, 252), NoteSurface.Over(BlueTint, White));

        // Over a dark card it is the same operator: 45 + 64/255 * (c - 45), so 48, 71, 95.
        Assert.Equal(new SurfaceColor(255, 48, 71, 95), NoteSurface.Over(BlueTint, DarkCard));
    }

    [Fact]
    public void An_opaque_layer_is_what_shows_and_a_transparent_one_changes_nothing()
    {
        SurfaceColor fill = SurfaceColor.Opaque(0xD6, 0xE9, 0xFB);

        Assert.Equal(fill, NoteSurface.Over(fill, White));
        Assert.Equal(White, NoteSurface.Over(new SurfaceColor(0, 12, 34, 56), White));
        Assert.Equal(default, NoteSurface.Over(default, default));
    }

    [Fact]
    public void Each_style_draws_the_colour_the_way_its_card_does()
    {
        SurfaceColor fill = SurfaceColor.Opaque(0xD6, 0xE9, 0xFB);

        // Background: the tint over the card. Bar: the card's own. Fill: the fill, the whole card.
        Assert.Equal(NoteSurface.Over(BlueTint, White), NoteSurface.Of(NoteColorStyle.Background, White, BlueTint, fill));
        Assert.Equal(White, NoteSurface.Of(NoteColorStyle.Bar, White, BlueTint, fill));
        Assert.Equal(fill, NoteSurface.Of(NoteColorStyle.Fill, White, BlueTint, fill));
    }

    [Theory]
    [InlineData(NoteColorStyle.Background)]
    [InlineData(NoteColorStyle.Bar)]
    [InlineData(NoteColorStyle.Fill)]
    public void A_note_with_no_colour_is_the_cards_own_in_every_style(NoteColorStyle style) =>
        Assert.Equal(DarkCard, NoteSurface.Of(style, DarkCard, null, null));

    [Theory]
    [InlineData(NoteColorStyle.Background)]
    [InlineData(NoteColorStyle.Fill)]
    public void High_contrast_never_colours_a_card_because_its_layers_have_no_alpha(NoteColorStyle style)
    {
        // Colors.xaml's HighContrast brushes are the Window colour at opacity 0: the editor stays the user's Window.
        SurfaceColor window = SurfaceColor.Opaque(0, 0, 0);
        var clear = new SurfaceColor(0, 0, 0, 0);

        Assert.Equal(window, NoteSurface.Of(style, window, clear, clear));
    }

    [Fact]
    public void The_result_over_an_opaque_card_is_opaque()
    {
        Assert.True(NoteSurface.Of(NoteColorStyle.Background, White, BlueTint, null).IsOpaque);
        Assert.True(NoteSurface.Of(NoteColorStyle.Fill, White, null, new SurfaceColor(0x80, 1, 2, 3)).IsOpaque);
    }
}
