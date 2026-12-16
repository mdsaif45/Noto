using Noto.Core.Themes;
using Xunit;
using static Noto.Core.Tests.Themes.ThemeFileTests;

namespace Noto.Core.Tests.Themes;

/// <summary>#269 (ADR-023 §2, §4, §5): a theme resolved over Noto's own colours, its derived states, and the readability rules.</summary>
public sealed class ThemePaletteTests
{
    /// <summary>
    /// Noto's own colours as Colors.xaml has them (DesignSystemGuardTests holds the real dictionaries to the same rules);
    /// the accent is Noto's own blue (design system v2: the default accent in Light and Dark).
    /// </summary>
    internal static readonly Dictionary<ThemeMode, Dictionary<string, ThemeColor>> Own = new()
    {
        [ThemeMode.Light] = Palette(
            ("background", "#f3f3f3"), ("card", "#ffffff"), ("code", "#f0f0f0"), ("text", "#1a1a1a"), ("textSecondary", "#5e5e5e"),
            ("textDisabled", "#8a8a8a"), ("link", "#0b5cad"), ("quote", "#5e5e5e"), ("checkmark", "#5e5e5e"), ("danger", "#b42318"),
            ("accent", "#0f6cbd"), ("border", "#e0e0e0"), ("highlight", "#fff0a0"), ("highlightText", "#1a1a1a"),
            ("note1.tint", "#f5c40040"), ("note1.marker", "#a6780a"), ("note2.tint", "#3fb95040"), ("note2.marker", "#2d8a3e"),
            ("note3.tint", "#3a96f540"), ("note3.marker", "#1f6fd1"), ("note4.tint", "#a371f740"), ("note4.marker", "#8250df"),
            ("note5.tint", "#ec6cb040"), ("note5.marker", "#c2387f"), ("note6.tint", "#8b949e40"), ("note6.marker", "#6e7781"),
            (ThemePalette.Hover, "#eaeaea"), (ThemePalette.Pressed, "#dadada"), (ThemePalette.Selected, "#e1e1e1"),
            (ThemePalette.CardHover, "#f9f9f9"), (ThemePalette.Focus, "#000000e4"), (ThemePalette.FocusInner, "#ffffffb3"),
            (ThemePalette.SelectedHover, "#d9d9d9"), (ThemePalette.SelectedPressed, "#d5d5d5"), (ThemePalette.Control, "#ffffff"),
            (ThemePalette.ControlHover, "#f1f1f1"), (ThemePalette.ControlPressed, "#e6e6e6"), (ThemePalette.ControlDisabled, "#f9f9f9"),
            (ThemePalette.BorderControl, "#8a8a8a"), (ThemePalette.BorderElevated, "#dadada"), (ThemePalette.Edge, "#a5a5a5"),
            (ThemePalette.AccentFill, "#0f6cbd"), (ThemePalette.AccentHover, "#0e63ae"), (ThemePalette.AccentPressed, "#0d5b9f"),
            (ThemePalette.OnAccent, "#ffffff"), (ThemePalette.Selection, "#0f6cbd59")),
        [ThemeMode.Dark] = Palette(
            ("background", "#202020"), ("card", "#2d2d2d"), ("code", "#3a3a3a"), ("text", "#f2f2f2"), ("textSecondary", "#a8a8a8"),
            ("textDisabled", "#7c7c7c"), ("link", "#8cc2ff"), ("quote", "#a8a8a8"), ("checkmark", "#a8a8a8"), ("danger", "#ff99a4"),
            ("accent", "#60a5fa"), ("border", "#424242"), ("highlight", "#5a4b00"), ("highlightText", "#ffffff"),
            ("note1.tint", "#f5c40014"), ("note1.marker", "#f5c400"), ("note2.tint", "#3fb9501c"), ("note2.marker", "#3fb950"),
            ("note3.tint", "#3a96f521"), ("note3.marker", "#3a96f5"), ("note4.tint", "#a371f721"), ("note4.marker", "#a371f7"),
            ("note5.tint", "#ec6cb01f"), ("note5.marker", "#ec6cb0"), ("note6.tint", "#8b949e1f"), ("note6.marker", "#8b949e"),
            (ThemePalette.Hover, "#2d2d2d"), (ThemePalette.Pressed, "#333333"), (ThemePalette.Selected, "#383838"),
            (ThemePalette.CardHover, "#323232"), (ThemePalette.Focus, "#ffffff"), (ThemePalette.FocusInner, "#000000b3"),
            (ThemePalette.SelectedHover, "#404040"), (ThemePalette.SelectedPressed, "#484848"), (ThemePalette.Control, "#373737"),
            (ThemePalette.ControlHover, "#424242"), (ThemePalette.ControlPressed, "#4c4c4c"), (ThemePalette.ControlDisabled, "#272727"),
            (ThemePalette.BorderControl, "#828282"), (ThemePalette.BorderElevated, "#4d4d4d"), (ThemePalette.Edge, "#575757"),
            (ThemePalette.AccentFill, "#2d6ef5"), (ThemePalette.AccentHover, "#2965e1"), (ThemePalette.AccentPressed, "#265cce"),
            (ThemePalette.OnAccent, "#ffffff"), (ThemePalette.Selection, "#2d6ef559")),
    };

    [Theory]
    [InlineData(ThemeMode.Light)]
    [InlineData(ThemeMode.Dark)]
    public void Notos_own_colours_hold_every_key_and_pass_every_rule(ThemeMode mode)
    {
        Assert.Equal(ThemePalette.Keys.Order(), Own[mode].Keys.Order());
        Assert.Empty(ThemePalette.Measure(Own[mode], mode, accent: false));
    }

    [Theory]
    [InlineData(ThemeMode.Light)]
    [InlineData(ThemeMode.Dark)]
    public void The_example_passes_every_rule_with_nothing_dropped(ThemeMode mode)
    {
        Dictionary<string, ThemeColor> set = Read(Example()).ColoursFor(mode);

        Assert.Empty(ThemePalette.Problems(ThemePalette.Resolve(Own[mode], set), set, mode));
        Assert.Equal(0, ThemePalette.Fallback(Own[mode], set, mode).Dropped);
    }

    [Fact]
    public void States_are_derived_toward_the_text_whenever_the_background_card_or_text_is_set()
    {
        var set = new Dictionary<string, ThemeColor> { ["background"] = Colour("#ffffff"), ["text"] = Colour("#000000") };
        Dictionary<string, ThemeColor> palette = ThemePalette.Resolve(Own[ThemeMode.Light], set);

        Assert.Equal(Colour("#f5f5f5"), palette[ThemePalette.Hover]);       // 4 %
        Assert.Equal(Colour("#ebebeb"), palette[ThemePalette.Selected]);    // 8 %
        Assert.Equal(Colour("#e6e6e6"), palette[ThemePalette.Pressed]);     // 10 %
        Assert.Equal(Colour("#f9f9f9"), palette[ThemePalette.CardHover]);   // the card, 2.5 %

        // A theme that sets none of the three keeps Noto's own states.
        Dictionary<string, ThemeColor> linkOnly = ThemePalette.Resolve(Own[ThemeMode.Light], new Dictionary<string, ThemeColor> { ["link"] = Colour("#00f") });
        Assert.Equal(Own[ThemeMode.Light][ThemePalette.Hover], linkOnly[ThemePalette.Hover]);
    }

    [Theory]
    [InlineData(ThemeMode.Light)]
    [InlineData(ThemeMode.Dark)]
    public void Notos_own_derived_states_are_what_Resolve_derives_from_its_background_card_and_text(ThemeMode mode)
    {
        // Design system v2: the control, border and selected-toggle states are derived, so a theme that recolours the
        // background, card or text gets a coherent set. Resolving Noto's own three over themselves gives its own states.
        var set = new Dictionary<string, ThemeColor> { ["background"] = Own[mode]["background"], ["card"] = Own[mode]["card"], ["text"] = Own[mode]["text"] };
        Dictionary<string, ThemeColor> palette = ThemePalette.Resolve(Own[mode], set);

        foreach (string key in new[] { ThemePalette.SelectedHover, ThemePalette.SelectedPressed, ThemePalette.Control, ThemePalette.ControlHover, ThemePalette.ControlPressed, ThemePalette.ControlDisabled, ThemePalette.BorderControl, ThemePalette.BorderElevated, ThemePalette.Edge })
        {
            // Within a channel: Core rounds a half to even (#262626), Colors.xaml's literal is the half rounded up (#272727).
            ThemeColor own = Own[mode][key], derived = palette[key];
            Assert.True(Math.Abs(own.R - derived.R) <= 1 && Math.Abs(own.G - derived.G) <= 1 && Math.Abs(own.B - derived.B) <= 1, $"{mode} {key}: {own} vs {derived}");
        }
    }

    [Fact]
    public void A_background_only_theme_re_derives_the_control_ladder_and_the_edge_and_still_passes()
    {
        var set = new Dictionary<string, ThemeColor> { ["background"] = Colour("#e8eef3"), ["card"] = Colour("#f7fafc") };
        Dictionary<string, ThemeColor> palette = ThemePalette.Resolve(Own[ThemeMode.Light], set);

        Assert.Equal(palette["card"], palette[ThemePalette.Control]);
        Assert.NotEqual(Own[ThemeMode.Light][ThemePalette.ControlDisabled], palette[ThemePalette.ControlDisabled]);
        Assert.True(ThemeColor.Contrast(palette[ThemePalette.Edge], palette["background"]) >= 2.2);
        Assert.All(new[] { "card", "background", ThemePalette.Control }, back => Assert.True(ThemeColor.Contrast(palette[ThemePalette.BorderControl], palette[back]) >= 3.05));
        Assert.Empty(ThemePalette.Problems(palette, set, ThemeMode.Light));
    }

    [Theory]
    [InlineData(ThemeMode.Light, "#ffd400")]
    [InlineData(ThemeMode.Light, "#0f6cbd")]
    [InlineData(ThemeMode.Dark, "#2d6ef5")]
    [InlineData(ThemeMode.Dark, "#99ebff")]
    public void An_accent_theme_fills_with_the_accent_and_puts_readable_text_on_it(ThemeMode mode, string accent)
    {
        var set = new Dictionary<string, ThemeColor> { ["accent"] = Colour(accent) };
        Dictionary<string, ThemeColor> palette = ThemePalette.Resolve(Own[mode], set);

        Assert.Equal(Colour(accent), palette[ThemePalette.AccentFill]);
        Assert.Equal(0x59, palette[ThemePalette.Selection].A);

        // White or black, whichever is better: at least sqrt(21) - 0.05 = 4.58:1 on every accent, and the hover and
        // pressed fills (8 % and 16 % toward the other colour) keep the text above 4.5:1 too.
        foreach (string fill in new[] { ThemePalette.AccentFill, ThemePalette.AccentHover, ThemePalette.AccentPressed })
        {
            Assert.True(ThemeColor.Contrast(palette[ThemePalette.OnAccent], palette[fill]) >= 4.5, $"{accent} {fill}");
        }

        // A theme that does not set the accent keeps Noto's own blue fill.
        Assert.Equal(Own[mode][ThemePalette.AccentFill], ThemePalette.Resolve(Own[mode], new Dictionary<string, ThemeColor> { ["link"] = Colour("#00f") })[ThemePalette.AccentFill]);
    }

    [Fact]
    public void The_text_on_any_accent_is_at_least_4_58_to_1()
    {
        var random = new Random(269);
        for (int i = 0; i < 5000; i++)
        {
            var accent = new ThemeColor((byte)random.Next(256), (byte)random.Next(256), (byte)random.Next(256));
            var set = new Dictionary<string, ThemeColor> { ["accent"] = accent };
            Dictionary<string, ThemeColor> palette = ThemePalette.Resolve(Own[ThemeMode.Dark], set);

            Assert.True(ThemeColor.Contrast(palette[ThemePalette.OnAccent], accent) >= 4.58, accent.ToString());
        }
    }

    [Fact]
    public void Code_and_highlight_are_flattened_over_the_card_tints_and_borders_keep_their_alpha()
    {
        var set = new Dictionary<string, ThemeColor>
        {
            ["card"] = Colour("#000000"),
            ["code"] = Colour("#ffffff80"),
            ["highlight"] = Colour("#ff000080"),
            ["border"] = Colour("#ffffff1f"),
            ["note1.tint"] = Colour("#ff000040"),
        };
        Dictionary<string, ThemeColor> palette = ThemePalette.Resolve(Own[ThemeMode.Dark], set);

        Assert.Equal(Colour("#808080"), palette["code"]);
        Assert.Equal(Colour("#800000"), palette["highlight"]);
        Assert.Equal(0x1f, palette["border"].A);
        Assert.Equal(0x40, palette["note1.tint"].A);
    }

    [Fact]
    public void A_failing_pair_is_said_in_words_naming_the_mode_and_the_minimum()
    {
        var set = new Dictionary<string, ThemeColor> { ["textSecondary"] = Colour("#555555") };

        ThemeFailure failure = Assert.Single(ThemePalette.Problems(ThemePalette.Resolve(Own[ThemeMode.Dark], set), set, ThemeMode.Dark), f => f.Reason.StartsWith("Secondary text on a card", StringComparison.Ordinal));
        Assert.Matches(@"^Secondary text on a card is \d\.\d:1 in dark; it needs 4\.5:1$", failure.Reason);
    }

    [Fact]
    public void The_mode_is_honest_light_is_lighter_than_its_text()
    {
        var set = new Dictionary<string, ThemeColor> { ["background"] = Colour("#101010"), ["card"] = Colour("#181818"), ["text"] = Colour("#f0f0f0") };

        Assert.Contains(ThemePalette.Problems(ThemePalette.Resolve(Own[ThemeMode.Light], set), set, ThemeMode.Light), f => f.Reason == "In light, the background must be lighter than the text");
    }

    [Fact]
    public void The_accent_is_measured_only_when_the_theme_sets_it()
    {
        var background = new Dictionary<string, ThemeColor> { ["background"] = Colour("#005fb8"), ["text"] = Colour("#ffffff"), ["card"] = Colour("#003060") };
        Assert.DoesNotContain(ThemePalette.Measure(ThemePalette.Resolve(Own[ThemeMode.Dark], background), ThemeMode.Dark, accent: false), f => f.Reason.StartsWith("The accent", StringComparison.Ordinal));

        var accent = new Dictionary<string, ThemeColor> { ["accent"] = Colour("#2a2a2a") };
        Assert.Contains(ThemePalette.Problems(ThemePalette.Resolve(Own[ThemeMode.Dark], accent), accent, ThemeMode.Dark), f => f.Reason.StartsWith("The accent on the background", StringComparison.Ordinal));
    }

    [Fact]
    public void A_load_drops_the_foreground_first_and_keeps_what_is_readable()
    {
        // Text near the background fails; the background is fine with Noto's own text, so only the text goes.
        var set = new Dictionary<string, ThemeColor> { ["background"] = Colour("#eef2f5"), ["text"] = Colour("#c0c0c0"), ["link"] = Colour("#174f87") };

        (Dictionary<string, ThemeColor> palette, Dictionary<string, ThemeColor> kept, int dropped) = ThemePalette.Fallback(Own[ThemeMode.Light], set, ThemeMode.Light);

        Assert.Equal(1, dropped);
        Assert.Equal(["background", "link"], kept.Keys.Order());
        Assert.Equal(Own[ThemeMode.Light]["text"], palette["text"]);
        Assert.Empty(ThemePalette.Problems(palette, kept, ThemeMode.Light));
    }

    [Theory]
    [InlineData(ThemeMode.Light)]
    [InlineData(ThemeMode.Dark)]
    public void The_worst_theme_falls_back_to_notos_own_colours_and_ends(ThemeMode mode)
    {
        // Every colour the same mid grey: nothing is readable on anything.
        var set = ThemeFile.ColourKeys.ToDictionary(k => k, _ => Colour("#808080"));

        (Dictionary<string, ThemeColor> palette, Dictionary<string, ThemeColor> kept, _) = ThemePalette.Fallback(Own[mode], set, mode);

        Assert.Empty(ThemePalette.Measure(palette, mode, kept.ContainsKey("accent")));
        Assert.DoesNotContain("text", kept.Keys);
        Assert.DoesNotContain("background", kept.Keys);
        Assert.DoesNotContain("card", kept.Keys);
    }

    private static Dictionary<string, ThemeColor> Palette(params (string Key, string Colour)[] colours) =>
        colours.ToDictionary(c => c.Key, c => Colour(c.Colour));
}
