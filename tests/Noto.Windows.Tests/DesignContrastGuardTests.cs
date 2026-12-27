using System.Text.RegularExpressions;
using System.Xml.Linq;
using Noto.Core.Themes;
using Xunit;
using static Noto.Windows.Tests.DesignSystemGuardTests;

namespace Noto.Windows.Tests;

/// <summary>
/// Design system v2, slice V2: the colour ladder's contrast, measured from the dictionaries (colour.md section 7, delivery
/// section 3.1). Each row names the key a control is WIRED to, follows its aliases to a colour, and measures it with
/// <see cref="ThemeColor.Contrast"/>, the formula Core holds themes to, in Light and in Dark. High contrast is the user's own palette:
/// its mapping is asserted by DesignSystemGuardTests, never measured. Source-text and computed; nothing here runs the app.
/// </summary>
public sealed class DesignContrastGuardTests
{
    private static readonly string[] LightAndDark = ["Light", "Dark"];
    private static readonly string[] RingTones = ["BorderFocusBrush", "BorderFocusInnerBrush"];

    /// <summary>One rule: <paramref name="Fore"/> on each of <paramref name="Backs"/> (a back laid over <paramref name="Under"/> when it is translucent).</summary>
    private sealed record Row(string Id, string Fore, string[] Backs, double Minimum, string Rule, string? Under = null);

    private static readonly string[] Surfaces = ["SurfaceWindowBrush", "SurfaceSidebarBrush", "SurfaceInputBrush", "SurfaceCardBrush"];

    private static readonly Row[] Rows =
    [
        // Text, 4.5:1 (WCAG 1.4.3).
        new("T1", "TextPrimaryBrush", [.. Surfaces, "SurfaceCodeBrush", "SurfaceControlBrush", "SurfaceControlHoverBrush", "SurfaceControlPressedBrush", "ButtonHoverBrush", "ButtonPressedBrush", "SurfaceFloatingBrush"], 4.5, "1.4.3"),
        new("T2", "TextSecondaryBrush", [.. Surfaces, "SurfaceControlBrush", "InteractionHoverBrush", "InteractionPressedBrush", "InteractionSelectedBrush", "SurfaceCardHoverBrush"], 4.5, "1.4.3"),

        // Secondary ink on a control's hover and pressed fills is a glyph (the drop-down's chevron before it turns InteractionText),
        // so 3:1 (1.4.11). As text it would need 4.5, which Dark's #424242 and #4C4C4C do not give (4.23 and 3.61), and the fills cannot
        // be lowered to give it: pressed stays 1.08 above hover, and hover above rest. So no control draws secondary text
        // there. T2c (V3) measures the ink that is drawn: every hover and pressed state of a neutral template sets InteractionText
        // (held by Hover_and_press_set_the_text_that_belongs_on_their_fill_in_every_template), on the control ladder's fills and
        // on the button step's.
        new("T2g", "TextSecondaryBrush", ["SurfaceControlHoverBrush", "SurfaceControlPressedBrush", "ButtonHoverBrush", "ButtonPressedBrush"], 3, "1.4.11"),
        new("T2c", "InteractionTextBrush", ["SurfaceControlHoverBrush", "SurfaceControlPressedBrush", "ButtonHoverBrush", "ButtonPressedBrush"], 4.5, "1.4.3"),

        // Disabled text is exempt from WCAG; the house bar is 3:1 (ADR-023's floor for a theme stays 2:1).
        new("T3", "TextDisabledBrush", [.. Surfaces, "SurfaceControlDisabledBrush"], 3, "house"),

        // A disabled neutral button keeps its rest fill and only its ink dims (V3, BTN-1): Dark's rest fill is #373737, which
        // TextDisabled (#7C7C7C, pinned by ThemePaletteTests as Noto's own palette) reads on at 2.85, under the house bar. The
        // floor ADR-023 holds a theme's disabled text to is 2:1; this row holds that, and the report says it is under 3.
        new("T3r", "TextDisabledBrush", ["SurfaceControlBrush"], 2, "ADR-023 floor"),
        new("T4", "TextDangerBrush", [.. Surfaces, "SurfaceControlBrush"], 4.5, "1.4.3"),
        new("T5", "TextOnActionBrush", ["ActionFillBrush"], 4.5, "1.4.3"),
        new("T5h", "TextOnActionHoverBrush", ["ActionFillHoverBrush", "ActionFillPressedBrush"], 4.5, "1.4.3"),

        // The accent carries a mark, never text: a switch's knob, the New button's plus (the redesign, decision C).
        new("T5m", "TextOnAccentBrush", ["AccentFillBrush", "AccentFillHoverBrush", "AccentFillPressedBrush"], 3, "1.4.11"),
        new("T5d", "TextOnDangerBrush", ["DangerFillBrush"], 4.5, "1.4.3"),
        new("T5dh", "TextOnDangerHoverBrush", ["DangerFillHoverBrush", "DangerFillPressedBrush"], 4.5, "1.4.3"),

        // Non-text, 3:1 (1.4.11): a control's boundary. A text field and an off switch, on every surface they sit on and on
        // the control fill. A drop-down is a fill with no edge, as a neutral button is: its chevron says what it is. (Control boundaries only: not dividers, card edges or BorderSubtle.)
        new("N1-field", "TextControlBorderBrush", [.. Surfaces, "SurfaceControlBrush"], 3, "1.4.11"),
        new("N1-combo", "ComboBoxDropDownGlyphForeground", ["SurfaceControlBrush"], 3, "1.4.11"),
        new("N1-switch", "ToggleSwitchStrokeOff", [.. Surfaces, "SurfaceControlBrush"], 3, "1.4.11"),
        new("N2", "BorderFocusBrush", ["SurfaceCardBrush", "SurfaceSidebarBrush", "SurfaceControlBrush", "SurfaceControlPressedBrush", "SurfaceFloatingBrush"], 3, "1.4.11"),
        new("N3", "AccentFillBrush", ["SurfaceCardBrush", "SurfaceSidebarBrush"], 3, "1.4.11"),
        new("N5", "AccentForegroundBrush", [.. Surfaces, "SurfaceControlBrush", "InteractionSelectedBrush"], 3, "1.4.11"),

        // The glyph of an icon toggle that is on (V3, BTN-9): the ink on the selected fill and its hover and press steps.
        new("N7", "BorderCardSelectedBrush", ["SurfaceSidebarBrush", "SurfaceCardBrush"], 3, "1.4.11"),
        new("N6", "ControlSelectedGlyphBrush", ["InteractionSelectedBrush", "InteractionSelectedHoverBrush", "InteractionSelectedPressedBrush"], 3, "1.4.11"),

        // The drawer's edge against the sidebar and the window it is drawn on (the desktop side is a harness frame check).
        new("E1", "BorderEdgeBrush", ["SurfaceSidebarBrush", "SurfaceWindowBrush"], 2, "house, 2.2 designed"),
    ];

    /// <summary>Rows that fail today and belong to a later slice. A row in this list that passes fails the build ("remove it"); a failing row not in it fails too.</summary>
    private static readonly (string RowId, string Slice)[] Debt =
    [
        // Empty since V3: T2c moved to the ink a control draws on a hover or pressed fill (above), which passes.
    ];

    [Fact]
    public void Every_contrast_row_meets_its_threshold_in_light_and_dark()
    {
        var failures = new List<string>();

        foreach (Row row in Rows.Where(r => Debt.All(d => d.RowId != r.Id)))
        {
            failures.AddRange(Failures(row));
        }

        Assert.True(failures.Count == 0, string.Join("; ", failures));
    }

    [Fact]
    public void One_of_the_focus_rings_two_tones_reads_on_the_accent_and_the_action_fill()
    {
        // The ring has a dark and a light tone so that one of them shows on any fill (ADR-023 section 4 measures it so): on Dark's
        // light orange, and on a primary button, whose fill is the text colour, it is the inner one.
        foreach (string theme in LightAndDark)
        {
            foreach (string fill in new[] { "AccentFillBrush", "ActionFillBrush" })
            {
                ThemeColor back = Wired(theme, fill);
                double best = RingTones.Max(tone => ThemeColor.Contrast(Wired(theme, tone).Over(back), back));
                Assert.True(best >= 3, $"{theme} focus ring on {fill}: {best:F2}");
            }
        }
    }

    [Fact]
    public void The_debt_list_only_shrinks()
    {
        foreach ((string id, string slice) in Debt)
        {
            Assert.False(string.IsNullOrWhiteSpace(slice), $"{id} is in Debt without a slice");
            Row row = Rows.Single(r => r.Id == id);
            Assert.True(Failures(row).Count > 0, $"{id} passes in Light and Dark; remove it from Debt");
        }

        Assert.Equal(Debt.Length, Debt.Select(d => d.RowId).Distinct().Count());
    }

    [Fact]
    public void Each_state_ladder_steps_by_at_least_1_08_and_hover_differs_from_rest_in_light_and_dark()
    {
        // S1 (BTN-3): rest to hover, and hover to pressed, are a visible step on the fill the template draws. Read from the templates,
        // so what a button shows is what is measured. A transparent button's rest is the surface it sits on: the sidebar.
        XElement buttons = Load(Path.Join(DesignSystem, "Styles", "Buttons.xaml")).Root!;
        XElement Style(string key) => buttons.Elements(Xaml + "Style").Single(s => KeyOf(s) == key);
        XElement Template(string key) => buttons.Elements(Xaml + "ControlTemplate").Single(t => KeyOf(t) == key);
        XElement neutral = Template("ButtonTemplate"), subtle = Template("SubtleButtonTemplate"), toggle = Template("ToggleButtonTemplate");
        XElement primary = Template("PrimaryButtonTemplate"), destructive = Template("DestructiveButtonTemplate");

        (string Name, string AtRest, string Hover, string Pressed)[] ladders =
        [
            ("secondary button", Brush(Setter(Style("SecondaryButtonStyle"), "Background")), Fill(neutral, "PointerOver"), Fill(neutral, "Pressed")),
            ("subtle button, on the sidebar", "SurfaceSidebarBrush", Fill(subtle, "PointerOver"), Fill(subtle, "Pressed")),
            ("icon toggle, on the sidebar", "SurfaceSidebarBrush", Fill(toggle, "PointerOver"), Fill(toggle, "Pressed")),
            ("primary button", Brush(Setter(Style("PrimaryButtonStyle"), "Background")), Fill(primary, "PointerOver"), Fill(primary, "Pressed")),
            ("destructive button", Brush(Setter(Style("DestructiveButtonStyle"), "Background")), Fill(destructive, "PointerOver"), Fill(destructive, "Pressed")),
            ("combo box face", "ComboBoxBackground", "ComboBoxBackgroundPointerOver", "ComboBoxBackgroundPressed"),
            ("combo box item, in the drop-down", "SurfaceFloatingBrush", "ComboBoxItemBackgroundPointerOver", "ComboBoxItemBackgroundPressed"),
        ];
        Assert.Equal("SurfaceControlBrush", ladders[0].AtRest);
        Assert.Equal("ButtonHoverBrush", ladders[0].Hover);
        Assert.Equal("ActionFillHoverBrush", ladders[3].Hover);
        Assert.Equal("DangerFillHoverBrush", ladders[4].Hover);

        var failures = new List<string>();
        foreach (string theme in LightAndDark)
        {
            foreach ((string name, string rest, string hover, string pressed) in ladders)
            {
                // A translucent step (the overlays of a button with no fill) is measured laid over what it rests on.
                ThemeColor at = Wired(theme, rest), over = Wired(theme, hover).Over(at), press = Wired(theme, pressed).Over(at);
                double up = ThemeColor.Contrast(over, at);
                double down = ThemeColor.Contrast(press, over);
                if (over == at || up < 1.08 || down < 1.08)
                {
                    failures.Add($"{theme} {name}: rest to hover {up:F3}, hover to pressed {down:F3} (needs 1.08)");
                }
            }

            // S2: a selected icon toggle is a step from the row's own selected fill, and its hover and pressed steps another.
            foreach ((string a, string b, string what) in new[]
            {
                ("InteractionSelectedBrush", "InteractionHoverBrush", "selected against hover"),
                ("InteractionSelectedHoverBrush", "InteractionSelectedBrush", "selected hover against selected"),
                ("InteractionSelectedPressedBrush", "InteractionSelectedBrush", "selected pressed against selected"),
            })
            {
                double step = ThemeColor.Contrast(Wired(theme, a), Wired(theme, b));
                if (step < 1.06)
                {
                    failures.Add($"{theme} {what}: {step:F3} (needs 1.06)");
                }
            }

            // Disabled is not a step of its own: it must differ from the hover it is not.
            Assert.NotEqual(Wired(theme, "SurfaceControlHoverBrush"), Wired(theme, "SurfaceControlDisabledBrush"));
        }

        Assert.True(failures.Count == 0, string.Join("; ", failures));
    }

    [Fact]
    public void The_text_on_any_accent_is_white_or_black_and_reads_at_least_4_5()
    {
        // T5, as a property: whatever accent a theme sets, white or black reads on it (sqrt(21) - 0.05 = 4.58 at worst), so
        // TextOnAccent can always be derived. Noto's own carries a mark only: white on Light's orange, the ink on Dark's lighter one.
        var random = new Random(2026);
        var white = new ThemeColor(255, 255, 255);
        var black = new ThemeColor(0, 0, 0);
        for (int i = 0; i < 5000; i++)
        {
            var accent = new ThemeColor((byte)random.Next(256), (byte)random.Next(256), (byte)random.Next(256));
            Assert.True(Math.Max(ThemeColor.Contrast(white, accent), ThemeColor.Contrast(black, accent)) >= 4.5, accent.ToString());
        }

        foreach (string theme in LightAndDark)
        {
            ThemeColor mark = theme == "Light" ? white : Wired("Light", "TextPrimaryBrush");
            Assert.Equal(mark, Wired(theme, "TextOnAccentBrush"));
            Assert.Equal(mark, Wired(theme, "TextOnAccentHoverBrush"));
        }
    }

    [Fact]
    public void The_drawer_rim_is_drawn_in_the_rim_colour_and_a_field_in_the_control_border()
    {
        // The rows above measure the keys; this holds that the controls are wired to them (a row cannot know).
        // The floating drawer's rim is BorderRim, a translucent ring (D10); BorderEdge, the opaque 2.2:1 edge of the flush drawer
        // (row E1), is no longer drawn on the drawer, which has no border while docked.
        XElement edge = Load(MainWindowPath).Descendants(Xaml + "Border").Single(b => (string?)b.Attribute(X + "Name") == "DrawerEdge");
        Assert.Equal("BorderRimBrush", Brush((string?)edge.Attribute("BorderBrush")));

        // A button's disabled text is the disabled ink, and nothing else draws a field's border but the ladder.
        foreach (string theme in LightAndDark)
        {
            Assert.Equal(Wired(theme, "BorderControlBrush"), Wired(theme, "TextControlBorderBrush"));
            Assert.Equal(Wired(theme, "BorderCardBrush"), Wired(theme, "ComboBoxBorderBrush"));
            Assert.Equal(Wired(theme, "TextDisabledBrush"), Wired(theme, "TextControlForegroundDisabled"));
        }
    }

    [Fact]
    public void Selected_text_is_readable_as_the_editor_draws_it()
    {
        // An editor ignores the selection colour's alpha and writes the selected text in white, whatever the text's own colour.
        foreach (string theme in LightAndDark)
        {
            ThemeColor selection = Wired(theme, "TextSelectionBrush");
            Assert.True(selection.IsOpaque, $"{theme}: the selection is drawn solid, so it is measured solid");
            Assert.True(ThemeColor.Contrast(new ThemeColor(255, 255, 255), selection) >= 4.5, $"{theme}: {selection}");
        }
    }

    // ---------------------------------------------------------------- helpers

    private static List<string> Failures(Row row)
    {
        var failures = new List<string>();
        foreach (string theme in LightAndDark)
        {
            foreach (string back in row.Backs)
            {
                ThemeColor under = row.Under is null ? default : Wired(theme, row.Under);
                ThemeColor background = row.Under is null ? Wired(theme, back) : Wired(theme, back).Over(under);
                double ratio = ThemeColor.Contrast(Wired(theme, row.Fore), background);
                if (ratio < row.Minimum)
                {
                    failures.Add($"{row.Id} {theme} {row.Fore} on {back}: {ratio:F2} < {row.Minimum} ({row.Rule})");
                }
            }
        }

        return failures;
    }

    /// <summary>What a key draws: its aliases followed within the theme to a colour (a brush's literal), so a row tests the wired key.</summary>
    private static ThemeColor Wired(string theme, string key)
    {
        XElement dictionary = ThemeDictionary(theme);

        for (int depth = 0; depth < 8; depth++)
        {
            XElement element = dictionary.Elements().SingleOrDefault(e => KeyOf(e) == key)
                ?? throw new InvalidOperationException($"{theme} has no {key}: a contrast row never skips a key that is absent");

            if ((string?)element.Attribute("ResourceKey") is { } alias)
            {
                key = alias;
                continue;
            }

            return element.Name.LocalName == "SolidColorBrush" ? ColourOfHex((string?)element.Attribute("Color") ?? string.Empty) : ColourOfHex(element.Value);
        }

        throw new InvalidOperationException($"{theme} {key} does not resolve");
    }

    private static string Setter(XElement style, string property) =>
        (string?)style.Elements(Xaml + "Setter").Single(s => (string?)s.Attribute("Property") == property).Attribute("Value") ?? string.Empty;

    /// <summary>The fill a template sets on Root in a state.</summary>
    private static string Fill(XElement template, string state) =>
        Brush(Setters(State(template, state)).Single(s => s.Target == "Root.Background").Value);

    /// <summary>The key a <c>{ThemeResource X}</c> names, or the text itself.</summary>
    private static string Brush(string? value) => Reference.Match(value ?? string.Empty) is { Success: true } match ? match.Groups[2].Value : value ?? string.Empty;
}
