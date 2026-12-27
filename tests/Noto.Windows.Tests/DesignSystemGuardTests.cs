using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Noto.Core.Themes;
using Xunit;

namespace Noto.Windows.Tests;

/// <summary>
/// Slice 1 (interaction foundation): the design system's rules, held by the build (ADR-011). The XAML is read as XML,
/// not run: an unresolved resource ends the process at start-up (0xC0000C04) before any handler sees it, and the
/// themes, contrast and states are properties of the dictionaries themselves. What a running window shows is validated
/// on a frozen build, with screenshots, separately.
/// </summary>
public sealed class DesignSystemGuardTests
{
    internal static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    internal static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";
    private static readonly string[] Themes = ["Light", "Dark", "HighContrast"];
    private static readonly string[] LightAndDark = ["Light", "Dark"];
    private static readonly string[] SelectedStates = ["Selected", "PointerOverSelected", "PressedSelected"];

    internal static readonly string DesignSystem = Path.GetDirectoryName(Path.GetDirectoryName(SourcePath("src", "Noto.UI", "Themes", "Generic.xaml")))!;
    internal static readonly string MainWindowPath = SourcePath("src", "Noto.Windows", "MainWindow.xaml");
    private static readonly string AppPath = SourcePath("src", "Noto.Windows", "App.xaml.cs");

    // Every view: the window and the surfaces it hosts (Slice 1 adds Settings). App.xaml only merges the system.
    private static readonly string[] Views = Directory.EnumerateFiles(Path.GetDirectoryName(MainWindowPath)!, "*.xaml")
        .Where(f => !f.EndsWith("App.xaml", StringComparison.OrdinalIgnoreCase))
        .ToArray();

    // The OS supplies these to every dictionary: high contrast's palette (and the Windows accent shades, which Light and Dark no longer use).
    private static readonly Regex SystemKey = new(@"^System(Color\w+Color|AccentColor((Light|Dark)[123])?)$");

    internal static readonly Regex Reference = new(@"\{(StaticResource|ThemeResource)\s+(?:ResourceKey=)?(\w+)\s*\}");

    // ---------------------------------------------------------------- themes

    [Fact]
    public void Every_theme_defines_exactly_the_same_keys()
    {
        // ADR-011: "No token may exist in only one theme — a missing dark value is a bug, not a fallback."
        var keys = Themes.ToDictionary(t => t, t => ThemeDictionary(t).Elements().Select(KeyOf).ToHashSet());

        Assert.True(keys["Light"].Count > 0);
        foreach (string theme in Themes)
        {
            Assert.True(keys["Light"].SetEquals(keys[theme]), $"{theme} differs from Light: {string.Join(", ", keys["Light"].Except(keys[theme]).Concat(keys[theme].Except(keys["Light"])))}");
        }
    }

    /// <summary>Design system v2, slice V2 (colour.md section 1): every key a Colour and a Brush, in all three themes.</summary>
    private static readonly string[] V2Keys =
    [
        "SurfaceControl", "SurfaceControlHover", "SurfaceControlPressed", "SurfaceControlDisabled", "SurfaceFloating",
        "TextOnAccent", "TextOnAccentHover", "TextOnDanger", "TextOnDangerHover", "TextSelection",
        "BorderControl", "BorderStrong", "BorderElevated", "BorderEdge",
        "BorderCardSelected", "ActionFill", "ActionFillHover", "ActionFillPressed", "TextOnAction", "TextOnActionHover",
        "AccentFill", "AccentFillHover", "AccentFillPressed", "AccentForeground", "SelectionIndicator",
        "DangerFill", "DangerFillHover", "DangerFillPressed", "InteractionSelectedHover", "InteractionSelectedPressed",
    ];

    [Fact]
    public void Required_keys_exist_in_all_three_themes()
    {
        // V2Keys: the colour and state ladder slice. A later slice adds its own array; the failure names the slice.
        var missing = new List<string>();
        foreach (string theme in Themes)
        {
            var present = ThemeDictionary(theme).Elements().Select(KeyOf).OfType<string>().ToHashSet();
            missing.AddRange(V2Keys.SelectMany(k => new[] { k + "Color", k + "Brush" }).Where(k => !present.Contains(k)).Select(k => $"{theme} {k}"));
        }

        Assert.True(missing.Count == 0, "V2 keys missing: " + string.Join(", ", missing));
    }

    [Fact]
    public void Colours_and_brushes_are_declared_only_inside_a_theme_dictionary()
    {
        // A brush outside the theme dictionaries is one object shared by every theme, so it cannot follow a theme set
        // on the window's content at run time (Slice 1's Light/Dark setting). One per theme, as WinUI declares its own.
        var outside = DesignSystemFiles()
            .SelectMany(f => Load(f).Descendants()
                .Where(e => e.Name.LocalName is "SolidColorBrush" or "Color" && e.Attribute(X + "Key") is not null)
                .Where(e => !e.Ancestors(Xaml + "ResourceDictionary").Any(d => Themes.Contains((string?)d.Attribute(X + "Key"))))
                .Select(e => $"{Path.GetFileName(f)}: {KeyOf(e)}"))
            .ToList();

        Assert.True(outside.Count == 0, "Outside a theme dictionary: " + string.Join(", ", outside));
    }

    [Fact]
    public void Text_and_the_focus_ring_meet_WCAG_contrast_in_light_and_dark()
    {
        // Text 4.5:1 (WCAG 1.4.3); the focus ring 3:1 against every fill it is drawn on (1.4.11). High contrast is the
        // user's own palette, so it is not Noto's to measure. Disabled text is exempt by definition (DesignContrastGuardTests
        // holds it at the house bar of 3:1 and holds the rest of the ladder to its thresholds).
        (string Fore, string Back, double Minimum)[] pairs =
        [
            ("TextPrimaryColor", "SurfaceSidebarColor", 4.5),
            ("TextPrimaryColor", "SurfaceInputColor", 4.5),
            ("TextSecondaryColor", "SurfaceSidebarColor", 4.5),
            ("TextSecondaryColor", "SurfaceInputColor", 4.5),
            ("TextDangerColor", "SurfaceSidebarColor", 4.5),
            ("InteractionTextColor", "InteractionHoverColor", 4.5),
            ("InteractionTextColor", "InteractionPressedColor", 4.5),
            ("InteractionSelectedTextColor", "InteractionSelectedColor", 4.5),
            ("TextPrimaryColor", "SurfaceCardColor", 4.5),
            ("TextSecondaryColor", "SurfaceCardColor", 4.5),
            ("InteractionTextColor", "SurfaceCardHoverColor", 4.5),
            ("InteractionSelectedTextColor", "SurfaceCardSelectedColor", 4.5),
            ("TextLinkColor", "SurfaceCardColor", 4.5),
            ("MarkTextColor", "MarkColor", 4.5),
            ("BorderFocusColor", "SurfaceCardColor", 3),
            ("BorderFocusColor", "SurfaceSidebarColor", 3),
            ("BorderFocusColor", "SurfaceInputColor", 3),
            ("BorderFocusColor", "InteractionHoverColor", 3),
            ("BorderFocusColor", "InteractionPressedColor", 3),
            ("BorderFocusColor", "InteractionSelectedColor", 3),
            ("InteractionTextColor", "SurfaceControlHoverColor", 4.5),
            ("InteractionTextColor", "SurfaceControlPressedColor", 4.5),
            ("TextPrimaryColor", "SurfaceControlColor", 4.5),
            ("TextPrimaryColor", "SurfaceFloatingColor", 4.5),
            ("TextOnActionColor", "ActionFillColor", 4.5),
            ("TextOnActionHoverColor", "ActionFillHoverColor", 4.5),
            ("TextOnActionHoverColor", "ActionFillPressedColor", 4.5),

            // The accent carries a mark, never text (a switch's knob, the New button's plus): non-text, 3:1.
            ("TextOnAccentColor", "AccentFillColor", 3),
            ("TextOnAccentHoverColor", "AccentFillHoverColor", 3),
            ("TextOnAccentHoverColor", "AccentFillPressedColor", 3),
            ("BorderCardSelectedColor", "SurfaceSidebarColor", 3),
            ("TextOnDangerColor", "DangerFillColor", 4.5),
            ("TextOnDangerHoverColor", "DangerFillHoverColor", 4.5),
            ("TextOnDangerHoverColor", "DangerFillPressedColor", 4.5),
            ("BorderControlColor", "SurfaceSidebarColor", 3),
            ("BorderControlColor", "SurfaceCardColor", 3),
            ("BorderControlColor", "SurfaceControlColor", 3),
            ("AccentForegroundColor", "SurfaceCardColor", 3),
            ("AccentFillColor", "SurfaceCardColor", 3),
            ("BorderEdgeColor", "SurfaceSidebarColor", 2),
        ];

        var failures = new List<string>();

        foreach (string theme in new[] { "Light", "Dark" })
        {
            var colours = ThemeDictionary(theme);

            foreach (var (fore, back, minimum) in pairs)
            {
                double ratio = ThemeColor.Contrast(ColourOf(colours, fore), ColourOf(colours, back));

                if (ratio < minimum)
                {
                    failures.Add($"{theme} {fore} on {back}: {ratio:F2} < {minimum}");
                }
            }
        }

        Assert.True(failures.Count == 0, string.Join("; ", failures));
    }

    [Fact]
    public void High_contrast_pairs_every_highlight_with_highlight_text_and_draws_focus_in_the_users_colours()
    {
        // Hover and selection both fill with Highlight there, as in WinUI's own list; the text on it must be
        // HighlightText, the colour the user paired with it, and the pill and weight tell selection apart.
        var hc = ThemeDictionary("HighContrast");

        Assert.Equal("SystemColorHighlightColor", Target(hc, "InteractionHoverBrush"));
        Assert.Equal("SystemColorHighlightColor", Target(hc, "InteractionPressedBrush"));
        Assert.Equal("SystemColorHighlightColor", Target(hc, "InteractionSelectedBrush"));
        Assert.Equal("SystemColorHighlightTextColor", Target(hc, "InteractionTextBrush"));
        Assert.Equal("SystemColorHighlightTextColor", Target(hc, "InteractionSelectedTextBrush"));
        Assert.Equal("SystemColorHighlightTextColor", Target(hc, "SelectionIndicatorBrush"));
        Assert.Equal("SystemColorWindowTextColor", Target(hc, "BorderFocusBrush"));
        Assert.Equal("SystemColorWindowColor", Target(hc, "BorderFocusInnerBrush"));

        // Design system v2 (colour.md section 1): the new keys, one by one, to the system colours the spec maps. A switch track is a
        // shape, not a text fill, so it does not invert on hover (Highlight throughout, the knob HighlightText).
        (string Key, string System)[] mapped =
        [
            ("SurfaceControlBrush", "SystemColorWindowColor"), ("SurfaceControlHoverBrush", "SystemColorHighlightColor"), ("SurfaceControlPressedBrush", "SystemColorHighlightColor"),
            ("SurfaceControlDisabledBrush", "SystemColorWindowColor"), ("SurfaceFloatingBrush", "SystemColorWindowColor"),
            ("TextOnAccentBrush", "SystemColorHighlightTextColor"), ("TextOnAccentHoverBrush", "SystemColorHighlightColor"),
            ("TextOnDangerBrush", "SystemColorWindowColor"), ("TextOnDangerHoverBrush", "SystemColorHighlightTextColor"), ("TextSelectionBrush", "SystemColorHighlightColor"),
            ("BorderControlBrush", "SystemColorWindowTextColor"), ("BorderStrongBrush", "SystemColorHighlightColor"), ("BorderElevatedBrush", "SystemColorWindowTextColor"), ("BorderEdgeBrush", "SystemColorWindowTextColor"),
            ("BorderCardSelectedBrush", "SystemColorHighlightTextColor"), ("ActionFillBrush", "SystemColorHighlightColor"), ("ActionFillHoverBrush", "SystemColorHighlightTextColor"),
            ("ActionFillPressedBrush", "SystemColorHighlightTextColor"), ("TextOnActionBrush", "SystemColorHighlightTextColor"), ("TextOnActionHoverBrush", "SystemColorHighlightColor"),
            ("AccentFillBrush", "SystemColorHighlightColor"), ("AccentFillHoverBrush", "SystemColorHighlightTextColor"), ("AccentFillPressedBrush", "SystemColorHighlightTextColor"),
            ("AccentForegroundBrush", "SystemColorHotlightColor"), ("DangerFillBrush", "SystemColorWindowTextColor"),
            ("DangerFillHoverBrush", "SystemColorHighlightColor"), ("DangerFillPressedBrush", "SystemColorHighlightColor"),
            ("InteractionSelectedHoverBrush", "SystemColorHighlightColor"), ("InteractionSelectedPressedBrush", "SystemColorHighlightColor"),
            ("ToggleSwitchFillOn", "SystemColorHighlightColor"), ("ToggleSwitchFillOnPointerOver", "SystemColorHighlightColor"), ("ToggleSwitchFillOnPressed", "SystemColorHighlightColor"),
            ("ToggleSwitchStrokeOn", "SystemColorHighlightColor"), ("ToggleSwitchStrokeOnPointerOver", "SystemColorHighlightColor"), ("ToggleSwitchStrokeOnPressed", "SystemColorHighlightColor"),
            ("ToggleSwitchKnobFillOn", "SystemColorHighlightTextColor"), ("ToggleSwitchKnobFillOnPointerOver", "SystemColorHighlightTextColor"), ("ToggleSwitchKnobFillOnPressed", "SystemColorHighlightTextColor"),
            ("ToggleSwitchFillOnDisabled", "SystemColorGrayTextColor"), ("ToggleSwitchStrokeOnDisabled", "SystemColorGrayTextColor"), ("ToggleSwitchKnobFillOnDisabled", "SystemColorWindowColor"),
        ];
        Assert.All(mapped, m => Assert.Equal(m.System, Target(hc, m.Key)));

        // A Highlight background carries HighlightText: every text or glyph key drawn over one (the combo's face and its items, in
        // each state it is a Highlight) is InteractionText, which is HighlightText there; the switch's knob is not its track.
        string[][] fillAndInk =
        [
            ["ComboBoxBackgroundPointerOver", "ComboBoxForegroundPointerOver", "ComboBoxDropDownGlyphForegroundPointerOver"],
            ["ComboBoxBackgroundPressed", "ComboBoxForegroundPressed", "ComboBoxDropDownGlyphForegroundPressed"],
            ["ComboBoxItemBackgroundPointerOver", "ComboBoxItemForegroundPointerOver"],
            ["ComboBoxItemBackgroundPressed", "ComboBoxItemForegroundPressed"],
        ];
        foreach (string[] row in fillAndInk)
        {
            Assert.Equal("SystemColorHighlightColor", Target(hc, Target(hc, row[0])));
            Assert.All(row.Skip(1), ink => Assert.Equal("InteractionTextBrush", Target(hc, ink)));
        }

        Assert.NotEqual(Target(hc, "ToggleSwitchFillOn"), Target(hc, "ToggleSwitchKnobFillOn"));
        Assert.NotEqual(Target(hc, "ToggleSwitchFillOnDisabled"), Target(hc, "ToggleSwitchKnobFillOnDisabled"));

        // Nothing in high contrast is a colour Noto chose.
        Assert.Empty(hc.Elements(Xaml + "Color"));
        Assert.DoesNotContain(hc.Elements(), e => Regex.IsMatch((string?)e.Attribute("Color") ?? string.Empty, "^#"));
    }

    [Fact]
    public void Every_note_colour_keeps_a_cards_text_readable_its_marker_visible_and_high_contrast_ignores_it()
    {
        // F7 (#150): a tint over the card's fill, in every state a card is drawn in, never takes a text colour below
        // 4.5:1; the marker, the colour's second signal, is 3:1 against the card. Translucent, so hover and selection
        // still show through.
        (string Fill, string[] Texts)[] states =
        [
            ("SurfaceCardColor", ["TextPrimaryColor", "TextSecondaryColor", "TextLinkColor"]),
            ("SurfaceCardHoverColor", ["InteractionTextColor", "TextSecondaryColor", "TextLinkColor"]),
            ("SurfaceCardSelectedColor", ["InteractionSelectedTextColor", "TextSecondaryColor", "TextLinkColor"]),
        ];
        var failures = new List<string>();

        foreach (string theme in new[] { "Light", "Dark" })
        {
            var colours = ThemeDictionary(theme);

            for (int n = 1; n <= 6; n++)
            {
                var tint = ColourOf(colours, $"Note{n}TintColor");
                Assert.True(tint.A is > 0 and < 255, $"{theme} Note{n}TintColor must be translucent");

                foreach (var (fill, texts) in states)
                {
                    var card = ColourOf(colours, fill);
                    ThemeColor tinted = tint.Over(card);

                    foreach (string text in texts)
                    {
                        double ratio = ThemeColor.Contrast(ColourOf(colours, text), tinted);

                        if (ratio < 4.5)
                        {
                            failures.Add($"{theme} {text} on Note{n} over {fill}: {ratio:F2}");
                        }
                    }

                }

                double marker = ThemeColor.Contrast(ColourOf(colours, $"Note{n}MarkerColor"), ColourOf(colours, "SurfaceCardColor"));

                if (marker < 3)
                {
                    failures.Add($"{theme} Note{n}MarkerColor on the card: {marker:F2}");
                }
            }
        }

        Assert.True(failures.Count == 0, string.Join("; ", failures));

        // High contrast: the user's colours win. No tint at all, and the marker in the window text colour.
        var hc = ThemeDictionary("HighContrast");

        for (int n = 1; n <= 6; n++)
        {
            Assert.Equal("0", (string?)hc.Elements().Single(e => KeyOf(e) == $"Note{n}TintBrush").Attribute("Opacity"));
            Assert.Equal("SystemColorWindowTextColor", Target(hc, $"Note{n}MarkerBrush"));
        }
    }

    [Fact]
    public void Every_note_fill_keeps_text_readable_also_under_the_hover_veil_and_high_contrast_never_fills()
    {
        // The Fill style (2026-12-02): the note colour as the whole card. The primary, secondary and link text, and the
        // text a hovered card takes, each keep 4.5:1 (WCAG 1.4.3) on every fill in Light and Dark, and on the fill under
        // the translucent veil a filled card shows under the pointer (the card's own hover fill is hidden by the fill).
        // A fill is opaque; the veil is translucent.
        string[] texts = ["TextPrimaryColor", "TextSecondaryColor", "TextLinkColor", "InteractionTextColor"];
        var failures = new List<string>();

        foreach (string theme in new[] { "Light", "Dark" })
        {
            var colours = ThemeDictionary(theme);
            var veil = ColourOf(colours, "NoteFillHoverColor");
            Assert.True(veil.A is > 0 and < 255, $"{theme} NoteFillHoverColor must be translucent");

            for (int n = 1; n <= 6; n++)
            {
                var fill = ColourOf(colours, $"Note{n}FillColor");
                Assert.Equal(255, fill.A);

                foreach (string text in texts)
                {
                    foreach ((string name, ThemeColor back) in new[] { ("fill", fill), ("fill under the veil", veil.Over(fill)) })
                    {
                        double ratio = ThemeColor.Contrast(ColourOf(colours, text), back);

                        if (ratio < 4.5)
                        {
                            failures.Add($"{theme} {text} on Note{n} {name}: {ratio:F2}");
                        }
                    }
                }
            }
        }

        Assert.True(failures.Count == 0, string.Join("; ", failures));

        // High contrast: the user's colours win. Nothing is filled and no veil is drawn.
        var hc = ThemeDictionary("HighContrast");

        for (int n = 1; n <= 6; n++)
        {
            Assert.Equal("0", (string?)hc.Elements().Single(e => KeyOf(e) == $"Note{n}FillBrush").Attribute("Opacity"));
        }

        Assert.Equal("0", (string?)hc.Elements().Single(e => KeyOf(e) == "NoteFillHoverBrush").Attribute("Opacity"));
    }

    [Fact]
    public void High_contrast_draws_the_design_systems_own_colours_and_the_framework_adds_no_backplate()
    {
        // Measured on the frozen Release build: with the framework's automatic high-contrast adjustment left on, a
        // selected row's text came out white over a black backplate inside the Highlight fill, not HighlightText. Noto
        // turns it off for the application, which every element defers to by default (ElementHighContrastAdjustment.
        // Application), so the design system's high-contrast brushes are what is drawn.
        string app = File.ReadAllText(AppPath);
        // (Only the installer's hooks and the installed identity come before InitializeComponent: PackagingGuardTests.)
        Assert.Matches(@"public App\(\)\s*\{[\s\S]*?\n        InitializeComponent\(\);[^}]*\bHighContrastAdjustment = ApplicationHighContrastAdjustment\.None;\s*\}", app);

        // Nothing turns it back on: one assignment, no Auto anywhere, and no element of Noto's own overriding its default.
        string code = string.Join('\n', Directory.EnumerateFiles(Path.GetDirectoryName(AppPath)!, "*.cs").Select(f => Regex.Replace(File.ReadAllText(f), @"//.*", string.Empty)));
        Assert.Equal(1, Regex.Count(code, @"\bHighContrastAdjustment\s*="));
        Assert.DoesNotMatch(@"(Application|Element)HighContrastAdjustment\.(Auto|Application)", code);
        var overridden = DesignSystemFiles().Append(MainWindowPath).Concat(Directory.EnumerateFiles(Path.GetDirectoryName(AppPath)!, "*.xaml"))
            .Where(f => Load(f).Descendants().Any(e => e.Attributes().Any(a => a.Name.LocalName.EndsWith("HighContrastAdjustment", StringComparison.Ordinal))))
            .Select(Path.GetFileName)
            .ToList();
        Assert.True(overridden.Count == 0, "Overrides the application's high-contrast adjustment: " + string.Join(", ", overridden));

        // A selected row, and a selected card, in all three of their states, is the selected fill with the selected
        // text on it ...
        var row = Load(Path.Join(DesignSystem, "Styles", "ListRow.xaml")).Descendants(Xaml + "ControlTemplate").Single();
        var card = Load(Path.Join(DesignSystem, "Styles", "NoteRow.xaml")).Descendants(Xaml + "ControlTemplate").Single(t => (string?)t.Attribute(X + "Key") == "NoteCardTemplate");
        foreach (var (template, fill) in new[] { (row, "InteractionSelectedBrush"), (card, "SurfaceCardSelectedBrush") })
        {
            foreach (var setters in SelectedStates.Select(state => Setters(State(template, state))))
            {
                Assert.Contains(("Root.Background", $"{{ThemeResource {fill}}}"), setters);
                Assert.Contains(("Content.Foreground", "{ThemeResource InteractionSelectedTextBrush}"), setters);
            }
        }

        // ... which in high contrast are Highlight and HighlightText ...
        var hc = ThemeDictionary("HighContrast");
        Assert.Equal("SystemColorHighlightColor", Target(hc, "InteractionSelectedBrush"));
        Assert.Equal("SystemColorHighlightColor", Target(hc, "SurfaceCardSelectedBrush"));
        Assert.Equal("SystemColorHighlightTextColor", Target(hc, "InteractionSelectedTextBrush"));

        // ... and everything in the row takes that text: in both lists neither the bound title nor a marker glyph (the
        // pin; the folder; the fold) sets a colour of its own. Measured: a marker in TextSecondary was GrayText on
        // Highlight in high contrast, 1.37:1.
        XDocument window = Load(MainWindowPath);
        foreach (string list in new[] { "FolderList", "NoteList" })
        {
            XElement view = window.Descendants().Single(e => (string?)e.Attribute(X + "Name") == list);
            var texts = view.Descendants(Xaml + "TextBlock").Where(t => !t.Ancestors(Xaml + "Button").Any()).ToList();
            var rendered = view.Descendants("{using:Noto}MarkdownReadView").ToList();
            // The bound title, and on a folder row its note count (#147), whose style sets no colour either.
            Assert.Equal(list == "FolderList" ? 2 : 1, texts.Count(t => ((string?)t.Attribute("Text"))?.StartsWith("{x:Bind", StringComparison.Ordinal) == true)
                + rendered.Count(r => ((string?)r.Attribute("Source"))?.StartsWith("{x:Bind", StringComparison.Ordinal) == true));
            var glyphs = view.Descendants(Xaml + "FontIcon").Where(g => g.Ancestors(Xaml + "Button").FirstOrDefault() is null).ToList();
            Assert.Single(glyphs, g => (string?)g.Attribute("Glyph") == "{StaticResource IconPin}" && (string?)g.Attribute("Visibility") == "{x:Bind PinnedMarkerVisibility}");
            Assert.All(texts.Concat(rendered).Concat(glyphs), t => Assert.Null(t.Attribute("Foreground")));
        }

        XElement count = Load(Path.Join(DesignSystem, "Styles", "FolderPane.xaml")).Descendants(Xaml + "Style").Single(s => (string?)s.Attribute(X + "Key") == "FolderRowCountStyle");
        Assert.DoesNotContain(count.Elements(Xaml + "Setter"), s => (string?)s.Attribute("Property") == "Foreground");

        // A card's rendered read view (ADR-017) colours markers and links in Light and Dark, and none in high contrast,
        // where the row's text colour must win on a selected row.
        string readView = File.ReadAllText(Path.Join(Path.GetDirectoryName(AppPath)!, "MarkdownReadView.cs"));
        Assert.Matches(@"bool highContrast = _paper is null && new Windows\.UI\.ViewManagement\.AccessibilitySettings\(\)\.HighContrast;\s*Brush\? markup = highContrast \? null : MarkupBrush;\s*Brush\? link = highContrast \? null : LinkBrush;", readView);
        Assert.DoesNotMatch(@"run\.Foreground = (markup|link);", readView);

        // Secondary text elsewhere keeps its brush: it is still a token in every theme, used by the design system.
        Assert.All(Themes, theme => Assert.Single(ThemeDictionary(theme).Elements(), e => KeyOf(e) == "TextSecondaryBrush"));
        Assert.Contains(DesignSystemFiles(), f => File.ReadAllText(f).Contains("{ThemeResource TextSecondaryBrush}", StringComparison.Ordinal));

        // Light and Dark are unchanged by it: their selection is still Noto's own colours, a neutral fill under the
        // primary text (the visual refresh: the accent is the pill's and the card's edge, not the fill's).
        Assert.Equal("#E2DCE9", ThemeDictionary("Light").Elements().Single(e => KeyOf(e) == "InteractionSelectedColor").Value.Trim());
        Assert.Equal("#342D40", ThemeDictionary("Dark").Elements().Single(e => KeyOf(e) == "InteractionSelectedColor").Value.Trim());
        Assert.All(LightAndDark, theme => Assert.Equal(
            "TextPrimaryColor",
            (string?)ThemeDictionary(theme).Elements().Single(e => KeyOf(e) == "InteractionSelectedTextColor").Attribute("ResourceKey")));
    }

    [Fact]
    public void In_high_contrast_a_native_control_with_no_hover_text_key_never_fills_with_highlight()
    {
        // A Highlight fill must carry HighlightText. The ComboBox's face and the switch's track have no key for the
        // text or knob drawn over them on hover, so in high contrast they show hover as a Highlight border instead.
        var hc = ThemeDictionary("HighContrast");

        // By role, whether a key names the brush or, where a template animates it as a colour, the colour.
        string[] highlightFills =
        [
            "InteractionHoverBrush", "InteractionPressedBrush", "InteractionSelectedBrush",
            "InteractionHoverColor", "InteractionPressedColor", "InteractionSelectedColor",
            "SurfaceControlHoverBrush", "SurfaceControlPressedBrush", "SurfaceControlHoverColor", "SurfaceControlPressedColor",
        ];
        // (Design system v2 gave the combo's face its text and glyph keys for hover and pressed, so it may fill with Highlight:
        // High_contrast_pairs_every_highlight_with_highlight_text... holds its HighlightText. Its disabled face stays the window.)
        string[] noTextKey =
        [
            "ComboBoxBackgroundDisabled",
            "ToggleSwitchFillOffPointerOver", "ToggleSwitchFillOffPressed", "ToggleSwitchFillOffDisabled",
        ];

        var filled = noTextKey.Where(k => highlightFills.Contains((string?)hc.Elements().Single(e => KeyOf(e) == k).Attribute("ResourceKey"))).ToList();

        Assert.True(filled.Count == 0, "Highlight fill under window text: " + string.Join(", ", filled));
    }

    [Fact]
    public void Every_key_a_native_template_animates_as_a_colour_is_given_a_colour_in_every_theme()
    {
        // WinUI's templates set some states through a colour animation (a ColorKeyFrame's Value is a Color), for
        // example the switch's track stroke and fill on hover, press and disable. Given a brush there, the animation has
        // no colour to run to and the stroke is not drawn (measured: in high contrast a hovered off switch lost its
        // outline, leaving only its knob). Read from the framework's own templates, so a key added later is held too.
        HashSet<string> animatedAsColour = WinUiColourAnimatedKeys();
        string[] switchStates =
        [
            "ToggleSwitchStrokeOffPointerOver", "ToggleSwitchFillOffPointerOver", "ToggleSwitchStrokeOffPressed",
            "ToggleSwitchFillOffPressed", "ToggleSwitchStrokeOffDisabled", "ToggleSwitchFillOffDisabled",
        ];
        Assert.All(switchStates, k => Assert.Contains(k, animatedAsColour));

        var brushes = new List<string>();
        foreach (string theme in Themes)
        {
            XElement dictionary = ThemeDictionary(theme);
            foreach (XElement element in dictionary.Elements().Where(e => KeyOf(e) is { } key && animatedAsColour.Contains(key)))
            {
                if (ResolvedKind(dictionary, element) != "Color")
                {
                    brushes.Add($"{theme}: {KeyOf(element)}");
                }
            }
        }

        Assert.True(brushes.Count == 0, "A colour-animated key given a brush: " + string.Join(", ", brushes));

        // The roles are unchanged: in high contrast a hovered off switch is a Highlight border on the window colour,
        // and in Light and Dark its border is the primary text colour, as before.
        var hc = ThemeDictionary("HighContrast");
        Assert.Equal("SystemColorHighlightColor", Target(hc, Target(hc, "ToggleSwitchStrokeOffPointerOver")));
        Assert.Equal("SystemColorWindowColor", Target(hc, Target(hc, "ToggleSwitchFillOffPointerOver")));
        foreach (string theme in new[] { "Light", "Dark" })
        {
            Assert.Equal("TextPrimaryColor", Target(ThemeDictionary(theme), "ToggleSwitchStrokeOffPointerOver"));
            Assert.Equal("InteractionHoverColor", Target(ThemeDictionary(theme), "ToggleSwitchFillOffPointerOver"));
        }

        // At rest the template takes brushes, unchanged: the off switch's outline is still the secondary text.
        Assert.All(Themes, t => Assert.Equal("TextSecondaryBrush", Target(ThemeDictionary(t), "ToggleSwitchStrokeOff")));

        // Noto restyles only the off switch's colours and text, and the on switch's fill, outline and knob, which take the accent
        // fill so a theme's accent shows there (#269, ADR-023 §7; design system v2): the switch's shape (its outline's
        // thickness among it) stays WinUI's own in every theme. The new on-state keys are brushes WinUI does not animate as colours.
        string[] restyled =
        [
            "ToggleSwitchContentForeground", "ToggleSwitchContentForegroundDisabled", "ToggleSwitchHeaderForeground",
            "ToggleSwitchHeaderForegroundDisabled", "ToggleSwitchFillOff", "ToggleSwitchStrokeOff", "ToggleSwitchKnobFillOff",
            "ToggleSwitchKnobFillOffPointerOver", "ToggleSwitchKnobFillOffPressed", "ToggleSwitchKnobFillOffDisabled",
            "ToggleSwitchFillOn", "ToggleSwitchFillOnPointerOver", "ToggleSwitchFillOnPressed", .. switchStates,
            // Design system v2: the on switch in full, so its knob, outline and disabled colours are Noto's too (colour.md section 4).
            "ToggleSwitchFillOnDisabled", "ToggleSwitchStrokeOn", "ToggleSwitchStrokeOnPointerOver", "ToggleSwitchStrokeOnPressed", "ToggleSwitchStrokeOnDisabled",
            "ToggleSwitchKnobFillOn", "ToggleSwitchKnobFillOnPointerOver", "ToggleSwitchKnobFillOnPressed", "ToggleSwitchKnobFillOnDisabled",
        ];
        Assert.All(Themes, t => Assert.Equal(
            restyled.Order(StringComparer.Ordinal),
            ThemeDictionary(t).Elements().Select(KeyOf).OfType<string>().Where(k => k.StartsWith("ToggleSwitch", StringComparison.Ordinal)).Order(StringComparer.Ordinal)));
    }

    /// <summary>Every theme key WinUI's own templates use as a ColorKeyFrame's value, read from the restored package.</summary>
    private static HashSet<string> WinUiColourAnimatedKeys() =>
        Regex.Matches(WinUiGenericXaml(), @"<(?:Linear|Discrete|Easing|Spline)ColorKeyFrame[^>]*Value=""\{ThemeResource (\w+)\}""")
            .Select(m => m.Groups[1].Value)
            .ToHashSet();

    /// <summary>WinUI's own generic.xaml (its default templates), read from the restored package.</summary>
    private static string WinUiGenericXaml()
    {
        string assets = SourcePath("src", "Noto.Windows", "obj", "project.assets.json");
        using var json = System.Text.Json.JsonDocument.Parse(File.ReadAllText(assets));
        string library = json.RootElement.GetProperty("libraries").EnumerateObject()
            .Single(l => l.Name.StartsWith("Microsoft.WindowsAppSDK.WinUI/", StringComparison.OrdinalIgnoreCase)).Value.GetProperty("path").GetString()!;
        string generic = json.RootElement.GetProperty("packageFolders").EnumerateObject()
            .Select(f => Path.Join(f.Name, library))
            .Where(Directory.Exists)
            .SelectMany(d => Directory.EnumerateFiles(d, "generic.xaml", SearchOption.AllDirectories))
            .First();

        return File.ReadAllText(generic);
    }

    /// <summary>What a theme entry finally is: a Color, a SolidColorBrush, or a system colour, following aliases.</summary>
    private static string ResolvedKind(XElement theme, XElement element)
    {
        for (int depth = 0; depth < 8; depth++)
        {
            if (element.Name.LocalName is "Color" or "SolidColorBrush")
            {
                return element.Name.LocalName;
            }

            string target = (string?)element.Attribute("ResourceKey") ?? string.Empty;
            if (SystemKey.IsMatch(target))
            {
                return target.EndsWith("Color", StringComparison.Ordinal) ? "Color" : "SolidColorBrush";
            }

            element = theme.Elements().Single(e => KeyOf(e) == target);
        }

        return "unresolved";
    }

    [Fact]
    public void Notos_own_light_and_dark_pass_the_full_theme_readability_table()
    {
        // ADR-023 §4: one table, in Core, holds installed themes and Noto's own colours alike. The accent is Noto's own
        // since design system v2 (D9), so it is measured (accent: true).
        foreach (string theme in LightAndDark)
        {
            XElement colours = ThemeDictionary(theme);
            var own = OwnPaletteKeys.ToDictionary(k => k.Key, k => ColourOf(colours, k.Colour));
            Assert.Equal(ThemePalette.Keys.Order(StringComparer.Ordinal), own.Keys.Order(StringComparer.Ordinal));

            var failures = ThemePalette.Measure(own, theme == "Light" ? ThemeMode.Light : ThemeMode.Dark, accent: true);
            Assert.True(failures.Count == 0, $"{theme}: " + string.Join("; ", failures.Select(f => f.Reason)));
        }
    }

    [Fact]
    public void A_light_or_dark_brush_carries_its_colour_as_a_literal_equal_to_its_colour_entry()
    {
        // ADR-023 §6 (#269): ThemeColors reads these brushes from managed code at start-up. A brush naming a colour
        // ({StaticResource XColor}) is resolved by that read in the APPLICATION's theme (Windows' app mode), not its
        // dictionary's, and the wrong colour is cached on the shared object (a Light drop-down drawn #2D2D2D, measured).
        // A literal resolves nothing. Noto's own blue is the accent since design system v2 (D9, ADR-011's 2026-12-15 amendment), so
        // no brush is a reference to a Windows accent shade any more.
        foreach (string theme in LightAndDark)
        {
            XElement dictionary = ThemeDictionary(theme);
            var windowsAccent = dictionary.Descendants().SelectMany(e => e.Attributes()).Where(a => a.Value.Contains("SystemAccentColor", StringComparison.Ordinal)).Select(a => a.Value).ToList();
            Assert.True(windowsAccent.Count == 0, $"{theme} still names a Windows accent shade: " + string.Join(", ", windowsAccent));
            var brushes = dictionary.Elements(Xaml + "SolidColorBrush").ToList();
            Assert.True(brushes.Count > 30);
            foreach (XElement brush in brushes)
            {
                string key = KeyOf(brush)!;
                string colour = (string?)brush.Attribute("Color") ?? string.Empty;

                Assert.True(Regex.IsMatch(colour, "^#([0-9A-Fa-f]{6}|[0-9A-Fa-f]{8})$"), $"{theme} {key} must be a literal, not '{colour}'");
                Assert.Equal(ColourOf(dictionary, key[..^"Brush".Length] + "Color"), ColourOfHex(colour));
            }
        }
    }

    [Fact]
    public void Each_switch_colour_alias_is_the_colour_of_the_palette_key_ThemeColors_records_for_it()
    {
        // ThemeColors never reads these aliases (that would resolve them in the application's theme); the own colour it
        // restores is its role's brush, so the two have to be the same colour in Light and Dark.
        (string Source, string Palette, string Entry)[] roles =
        [
            ("Hover", ThemePalette.Hover, "ToggleSwitchFillOffPointerOver"), ("Pressed", ThemePalette.Pressed, "ToggleSwitchFillOffPressed"),
            ("\"background\"", "background", "ToggleSwitchFillOffDisabled"), ("\"text\"", "text", "ToggleSwitchStrokeOffPointerOver"),
            ("\"text\"", "text", "ToggleSwitchStrokeOffPressed"), ("\"textDisabled\"", "textDisabled", "ToggleSwitchStrokeOffDisabled"),
        ];
        string colours = File.ReadAllText(Path.Join(Path.GetDirectoryName(AppPath)!, "ThemeColors.cs"));
        foreach ((string source, string palette, string entry) in roles)
        {
            Assert.Contains($"({source}, \"{entry}\"),", colours, StringComparison.Ordinal);
            foreach (XElement dictionary in LightAndDark.Select(t => ThemeDictionary(t)))
            {
                Assert.Equal(ColourOf(dictionary, OwnPaletteKeys.Single(k => k.Key == palette).Colour), ColourOf(dictionary, entry));
            }
        }
    }

    [Fact]
    public void The_start_up_trace_of_Notos_own_colours_is_what_the_harness_expects()
    {
        // Invoke-Visual.ps1 case 21 compares Noto's start-up trace (`Noto.Theme own light.card=#ffffff ...`) with these;
        // they are Colors.xaml's, so the harness line is held to the file, and the trace's keys to ThemeColors'.
        string harness = File.ReadAllText(SourcePath("tools", "validation", "Invoke-Visual.ps1"));
        string colours = File.ReadAllText(Path.Join(Path.GetDirectoryName(AppPath)!, "ThemeColors.cs"));
        Assert.Contains("TracedKeys = [\"background\", \"card\", \"text\"];", colours, StringComparison.Ordinal);
        foreach (string theme in LightAndDark)
        {
            XElement dictionary = ThemeDictionary(theme);
            foreach ((string key, string colour) in new[] { ("background", "SurfaceSidebarColor"), ("card", "SurfaceCardColor"), ("text", "TextPrimaryColor") })
            {
                Assert.Contains($"{theme.ToLowerInvariant()}.{key}={ColourOf(dictionary, colour)}", harness, StringComparison.OrdinalIgnoreCase);
            }
        }
    }

    [Fact]
    public void The_quote_is_the_secondary_text_the_task_mark_the_text_and_every_alias_a_theme_reaches_names_the_brush()
    {
        // ADR-023 §7: two tokens in all three dictionaries. A checkbox is as dark as the text since the redesign (#375).
        foreach (string theme in Themes)
        {
            XElement dictionary = ThemeDictionary(theme);
            foreach (string token in new[] { "TextQuote", "TaskMark" })
            {
                Assert.Single(dictionary.Elements(), e => KeyOf(e) == token + "Brush");
                Assert.Equal(theme == "HighContrast" ? "SystemColorGrayTextColor" : token == "TaskMark" ? "TextPrimaryColor" : "TextSecondaryColor", (string?)dictionary.Elements().Single(e => KeyOf(e) == token + "Color").Attribute("ResourceKey"));
            }
        }

        // ADR-023 rule 6: an alias of a colour a theme sets or derives names the brush, so it follows the theme. The six
        // keys WinUI's switch template animates as colours cannot (Every_key_a_native_template_animates_as_a_colour...):
        // ThemeColors writes their values instead, and they are exactly the colour aliases left.
        string[] themeColours = [.. OwnPaletteKeys.Select(k => k.Colour), "SurfaceSidebarColor", "SurfaceWindowColor", "SurfaceInputColor", "SurfaceCardSelectedColor", "InteractionTextColor", "InteractionSelectedTextColor"];
        var aliasesPerTheme = LightAndDark.Select(theme => ThemeDictionary(theme).Elements(Xaml + "StaticResource")
            .Where(e => themeColours.Contains((string?)e.Attribute("ResourceKey")) && !(KeyOf(e) ?? string.Empty).EndsWith("Color", StringComparison.Ordinal))
            .Select(KeyOf)
            .Order(StringComparer.Ordinal));
        foreach (var colourAliases in aliasesPerTheme)
        {
            Assert.Equal(
                ["ToggleSwitchFillOffDisabled", "ToggleSwitchFillOffPointerOver", "ToggleSwitchFillOffPressed", "ToggleSwitchStrokeOffDisabled", "ToggleSwitchStrokeOffPointerOver", "ToggleSwitchStrokeOffPressed"],
                colourAliases);
        }

        string colours = File.ReadAllText(Path.Join(Path.GetDirectoryName(AppPath)!, "ThemeColors.cs"));
        foreach (string key in new[] { "ToggleSwitchFillOffDisabled", "ToggleSwitchFillOffPointerOver", "ToggleSwitchFillOffPressed", "ToggleSwitchStrokeOffDisabled", "ToggleSwitchStrokeOffPointerOver", "ToggleSwitchStrokeOffPressed" })
        {
            Assert.Contains($"\"{key}\")", colours, StringComparison.Ordinal);
        }
    }

    /// <summary>Colours no theme file reaches, and why (ADR-023 §3, colour.md section 6.2): a new colour key is themeable or is declared here.</summary>
    private static readonly Dictionary<string, string> NotThemeable = new()
    {
        ["BorderFocusColor"] = "the two-tone focus ring is fixed (ADR-023 §3), so it shows on every fill",
        ["BorderFocusInnerColor"] = "the two-tone focus ring is fixed (ADR-023 §3), so it shows on every fill",
        ["SurfaceScrimColor"] = "the scrim is translucent black over the drawer: a theme's colour would not make the picture stand out",
        ["BorderCardColor"] = "no line at all: a card is lifted by its shadow (the redesign, phase 3); high contrast has the line",
        ["SurfaceTileColor"] = "a translucent tile over whatever a row sits on: black in Light, white in Dark (the redesign, phase 3)",
        ["SurfacePaneColor"] = "a translucent veil that darkens the surface's own colour, so the pane follows a theme (the redesign, phase 6)",
        ["BorderRimColor"] = "the floating drawer's rim is a fixed translucent ring (white in Dark, black in Light), so it reads on any wallpaper; a theme's opaque colour would not (D10)",
        ["ElevationShadowColor"] = "the floating drawer's shadow is fixed translucent black; a theme's colour would not read as depth (D10)",
        ["SearchMatchColor"] = "a search match is fixed (ADR-018) so it reads the same under every theme",
        ["SearchMatchTextColor"] = "a search match is fixed (ADR-018) so it reads the same under every theme",
        ["NoteFillHoverColor"] = "a translucent veil over any note colour: black in Light, white in Dark (ADR-011, #331)",
        ["InteractionOverlayHoverColor"] = "translucent over whatever a button sits on: a theme's text and background keep the mode, so the shade still moves toward the text (ADR-011, #324)",
        ["InteractionOverlayPressedColor"] = "translucent over whatever a button sits on (ADR-011, #324)",
        ["ScrollBarThumbColor"] = "translucent over whatever the page is: a theme's text and background keep the mode, so it still reads (ADR-011, #328)",
        ["ScrollBarThumbHoverColor"] = "translucent over whatever the page is (ADR-011, #328)",
        ["DangerFillColor"] = "a destructive fill is red in every theme; a theme could not make it read as destructive (colour.md section 6.2)",
        ["DangerFillHoverColor"] = "a destructive fill is red in every theme (colour.md section 6.2)",
        ["DangerFillPressedColor"] = "a destructive fill is red in every theme (colour.md section 6.2)",
        ["TextOnDangerColor"] = "the text on the fixed red fill (colour.md section 6.2)",
        ["TextOnDangerHoverColor"] = "the text on the fixed red fill (colour.md section 6.2)",
        ["TextOnSunriseColor"] = "the plus on the New button's sunrise, which is Noto's own in every theme (the redesign, phase 2)",
        ["InteractionSelectedTextColor"] = "an alias of the text colour, which a theme sets (TextPrimary)",
        ["InteractionTextColor"] = "an alias of the text colour, which a theme sets (TextPrimary)",
    };

    [Fact]
    public void Every_colour_key_is_themeable_or_declared_not()
    {
        // A colour a theme file cannot reach has to say why. Themeable means ThemeColors sets its brush (BrushTargets, the
        // note colours by ThemeFile.Notes): a derived key is one a theme reaches through the colours it derives from.
        string source = File.ReadAllText(Path.Join(Path.GetDirectoryName(AppPath)!, "ThemeColors.cs"));
        string targets = source[source.IndexOf("BrushTargets =", StringComparison.Ordinal)..source.IndexOf("ColourTargets =", StringComparison.Ordinal)];
        var themeable = Regex.Matches(targets, "\"(\\w+)Brush\"").Select(m => m.Groups[1].Value + "Color").ToHashSet();

        // (A colour: a Color entry, or an alias of one. TextControlSelectionHighlightColor is WinUI's name for a brush.)
        var colours = ThemeDictionary("Light").Elements()
            .Where(e => e.Name.LocalName == "Color" || ((string?)e.Attribute("ResourceKey"))?.EndsWith("Color", StringComparison.Ordinal) == true)
            .Select(KeyOf).OfType<string>()
            .Where(k => k.EndsWith("Color", StringComparison.Ordinal) && !SystemKey.IsMatch(k))
            // Note1Fill to Note6Fill are Noto's own in every theme (ADR-011, #331): the theme schema has a tint and a marker per note colour.
            .Where(k => !Regex.IsMatch(k, @"^Note\d(Tint|Marker|Fill)Color$"))
            .ToList();

        var unclaimed = colours.Where(k => !themeable.Contains(k) && !NotThemeable.ContainsKey(k)).ToList();
        Assert.True(unclaimed.Count == 0, "Neither themeable (a ThemeColors target) nor declared not themeable with a reason: " + string.Join(", ", unclaimed));

        // The declaration is not a way round the rule: a declared key exists, carries a reason, and is not also a target.
        Assert.All(NotThemeable, n =>
        {
            Assert.Contains(n.Key, colours);
            Assert.False(string.IsNullOrWhiteSpace(n.Value));
        });
        Assert.DoesNotContain(NotThemeable.Keys.Where(k => k is not ("InteractionSelectedTextColor" or "InteractionTextColor")), themeable.Contains);
        Assert.True(Regex.IsMatch(targets, "Note\\{i \\+ 1\\}TintBrush") && Regex.IsMatch(targets, "Note\\{i \\+ 1\\}MarkerBrush"));
    }

    [Fact]
    public void Control_alias_blocks_agree_between_light_and_dark()
    {
        // The native-control aliases (TextControl*, ComboBox*, ToggleSwitch*, the focus visual) differ between Light and Dark
        // only in the colours they name, never in which role they name: one block of roles, two dictionaries.
        static Dictionary<string, string> Aliases(XElement dictionary) => dictionary.Elements(Xaml + "StaticResource")
            .Where(e => KeyOf(e) is { } k && Regex.IsMatch(k, "^(TextControl|ComboBox|ToggleSwitch|SystemControl)"))
            .ToDictionary(e => KeyOf(e)!, e => (string?)e.Attribute("ResourceKey") ?? string.Empty);
        Dictionary<string, string> light = Aliases(ThemeDictionary("Light")), dark = Aliases(ThemeDictionary("Dark"));

        Assert.True(light.Count > 60);
        Assert.Equal(light.OrderBy(a => a.Key, StringComparer.Ordinal), dark.OrderBy(a => a.Key, StringComparer.Ordinal));
    }

    [Fact]
    public void Native_control_aliases_use_the_border_ladder()
    {
        // colour.md section 4: a field's outline is BorderControl (3:1), under the pointer BorderStrong, a disabled one the
        // quiet BorderSubtle (high contrast keeps its GrayText); the drop-down's hairline is BorderElevated, on SurfaceFloating.
        foreach (XElement dictionary in Themes.Select(ThemeDictionary))
        {
            Assert.Equal("BorderControlBrush", Target(dictionary, "TextControlBorderBrush"));
            Assert.Equal("BorderStrongBrush", Target(dictionary, "TextControlBorderBrushPointerOver"));
            Assert.Equal("TextSelectionBrush", Target(dictionary, "TextControlSelectionHighlightColor"));
            Assert.Equal("SurfaceControlDisabledBrush", Target(dictionary, "TextControlBackgroundDisabled"));
            Assert.Equal("SurfaceFloatingBrush", Target(dictionary, "ComboBoxDropDownBackground"));
            Assert.Equal("BorderElevatedBrush", Target(dictionary, "ComboBoxDropDownBorderBrush"));
            Assert.Equal("SurfaceControlBrush", Target(dictionary, "ComboBoxBackground"));
            Assert.Equal("SurfaceControlHoverBrush", Target(dictionary, "ComboBoxBackgroundPointerOver"));
            Assert.Equal("SurfaceControlPressedBrush", Target(dictionary, "ComboBoxBackgroundPressed"));
            Assert.Equal("SurfaceControlHoverBrush", Target(dictionary, "ComboBoxItemBackgroundPointerOver"));
            Assert.Equal("SurfaceControlPressedBrush", Target(dictionary, "ComboBoxItemBackgroundPressed"));
        }

        // A focused field is edged in the text colour, as the focus ring is: the accent is kept for the New button and an on switch.
        Assert.All(LightAndDark, theme => Assert.Equal("TextPrimaryBrush", Target(ThemeDictionary(theme), "TextControlBorderBrushFocused")));
        Assert.Equal("AccentForegroundBrush", Target(ThemeDictionary("HighContrast"), "TextControlBorderBrushFocused"));
        Assert.All(LightAndDark, theme => Assert.Equal("BorderSubtleBrush", Target(ThemeDictionary(theme), "TextControlBorderBrushDisabled")));

        // A drop-down has no edge in Light and Dark, as the button beside it has none; in high contrast its fill is the window's, so the edge is all there is.
        foreach (string state in new[] { "", "PointerOver", "Pressed", "Disabled" })
        {
            Assert.All(LightAndDark, theme => Assert.Equal("BorderCardBrush", Target(ThemeDictionary(theme), "ComboBoxBorderBrush" + state)));
        }

        Assert.Equal("BorderControlBrush", Target(ThemeDictionary("HighContrast"), "ComboBoxBorderBrush"));
        Assert.Equal("BorderStrongBrush", Target(ThemeDictionary("HighContrast"), "ComboBoxBorderBrushPointerOver"));

        // The switch: on is Noto's accent fill with a TextOnAccent knob, so it reads as on whatever Windows' accent is (BTN-8, S12).
        Assert.All(LightAndDark, theme =>
        {
            XElement dictionary = ThemeDictionary(theme);
            Assert.Equal("AccentFillBrush", Target(dictionary, "ToggleSwitchFillOn"));
            Assert.Equal("AccentFillHoverBrush", Target(dictionary, "ToggleSwitchFillOnPointerOver"));
            Assert.Equal("AccentFillPressedBrush", Target(dictionary, "ToggleSwitchFillOnPressed"));
            Assert.Equal("TextOnAccentBrush", Target(dictionary, "ToggleSwitchKnobFillOn"));
            Assert.Equal("TextDisabledBrush", Target(dictionary, "ToggleSwitchFillOnDisabled"));
        });
    }

    [Fact]
    public void ThemeColors_targets_the_accent_family_and_derived_ladders_and_never_the_fixed_pairs()
    {
        // Source text: the targets are what a theme can recolour (ADR-023 §2), and the fixed pairs are never among them.
        string source = File.ReadAllText(Path.Join(Path.GetDirectoryName(AppPath)!, "ThemeColors.cs"));
        string targets = source[source.IndexOf("BrushTargets =", StringComparison.Ordinal)..source.IndexOf("ColourTargets =", StringComparison.Ordinal)];

        foreach (string expected in new[]
        {
            "(\"accent\", [\"AccentForegroundBrush\", \"SelectionIndicatorBrush\"])", "(AccentFill, [\"AccentFillBrush\"])", "(AccentHover, [\"AccentFillHoverBrush\"])",
            "(AccentPressed, [\"AccentFillPressedBrush\"])", "(OnAccent, [\"TextOnAccentBrush\", \"TextOnAccentHoverBrush\"])", "(Selection, [\"TextSelectionBrush\"])",
            "\"SurfaceFloatingBrush\"", "\"BorderStrongBrush\"", "(ThemePalette.Control, [\"SurfaceControlBrush\"])", "(ControlHover, [\"SurfaceControlHoverBrush\"])",
            "(ControlPressed, [\"SurfaceControlPressedBrush\"])", "(ControlDisabled, [\"SurfaceControlDisabledBrush\"])", "(SelectedHover, [\"InteractionSelectedHoverBrush\"])",
            "(SelectedPressed, [\"InteractionSelectedPressedBrush\"])", "(BorderControl, [\"BorderControlBrush\", \"BorderCardSelectedBrush\"])", "(BorderElevated, [\"BorderElevatedBrush\"])", "(Edge, [\"BorderEdgeBrush\"])",
            "(ActionHover, [\"ActionFillHoverBrush\"])", "(ActionPressed, [\"ActionFillPressedBrush\"])", "\"ActionFillBrush\"", "\"TextOnActionBrush\", \"TextOnActionHoverBrush\"",
        })
        {
            Assert.Contains(expected, targets, StringComparison.Ordinal);
        }

        // The accent's on switch follows through aliases to AccentFill*, not through brushes of its own.
        Assert.DoesNotContain("ToggleSwitchFillOn", targets, StringComparison.Ordinal);
        foreach (string fixedPair in new[] { "DangerFill", "TextOnDanger", "BorderFocus", "SearchMatch", "SurfaceScrim" })
        {
            Assert.DoesNotContain($"\"{fixedPair}", targets, StringComparison.Ordinal);
        }

        // A theme that sets the background, card or text re-derives the neutral ladders; one that sets accent, the accent family.
        Assert.Contains("touched.UnionWith([Hover, Pressed, Selected, CardHover, SelectedHover, SelectedPressed, ThemePalette.Control, ControlHover, ControlPressed, ControlDisabled, BorderControl, BorderElevated, Edge, ActionHover, ActionPressed]);", source, StringComparison.Ordinal);
        Assert.Contains("touched.UnionWith([AccentFill, AccentHover, AccentPressed, OnAccent, Selection]);", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Notos_own_derived_colours_equal_what_ThemePalette_derives_from_its_inputs()
    {
        // The control ladder, the borders and the accent family are literals in Colors.xaml and derivations in Core, so a theme that
        // sets only a background gets what Noto's own would be. They agree to a channel (Core rounds a half to even: #262626 where
        // the file has #272727). The accent family derives from the accent fill, which in Dark is not the accent ink.
        // One known difference: Core puts white or black on a theme's accent, whichever reads better, so it holds text on any accent.
        // Noto's own accent carries only a mark (a switch's knob, the New button's plus), white on Light's orange and the ink on
        // Dark's, and its states step away from that mark. So onAccent, accentHover and accentPressed are not compared.
        foreach (string theme in LightAndDark)
        {
            XElement colours = ThemeDictionary(theme);
            ThemeColor Own(string key) => ColourOf(colours, key);
            var own = OwnPaletteKeys.ToDictionary(k => k.Key, k => Own(k.Colour));
            var set = new Dictionary<string, ThemeColor>
            {
                ["background"] = own["background"],
                ["card"] = own["card"],
                ["text"] = own["text"],
                ["accent"] = own[ThemePalette.AccentFill],
            };
            Dictionary<string, ThemeColor> derived = ThemePalette.Resolve(own, set);

            string[] keys =
            [
                ThemePalette.SelectedHover, ThemePalette.SelectedPressed, ThemePalette.Control, ThemePalette.ControlHover, ThemePalette.ControlPressed,
                ThemePalette.ControlDisabled, ThemePalette.BorderControl, ThemePalette.BorderElevated, ThemePalette.Edge,
                ThemePalette.ActionHover, ThemePalette.ActionPressed, ThemePalette.AccentFill, ThemePalette.Selection,
            ];
            foreach (string key in keys)
            {
                ThemeColor a = own[key], b = derived[key];
                Assert.True(a.A == b.A && Math.Abs(a.R - b.R) <= 1 && Math.Abs(a.G - b.G) <= 1 && Math.Abs(a.B - b.B) <= 1, $"{theme} {key}: Colors.xaml {a}, Core {b}");
            }
        }
    }

    /// <summary>Each palette key of ADR-023 and the Colors.xaml colour it reads in Noto's own Light and Dark.</summary>
    private static readonly (string Key, string Colour)[] OwnPaletteKeys =
    [
        ("background", "SurfaceSidebarColor"), ("card", "SurfaceCardColor"), ("code", "SurfaceCodeColor"), ("text", "TextPrimaryColor"),
        ("textSecondary", "TextSecondaryColor"), ("textDisabled", "TextDisabledColor"), ("link", "TextLinkColor"), ("quote", "TextQuoteColor"),
        ("checkmark", "TaskMarkColor"), ("danger", "TextDangerColor"), ("accent", "AccentForegroundColor"), ("border", "BorderSubtleColor"),
        ("highlight", "MarkColor"), ("highlightText", "MarkTextColor"),
        .. Enumerable.Range(1, 6).SelectMany(n => new[] { ($"note{n}.tint", $"Note{n}TintColor"), ($"note{n}.marker", $"Note{n}MarkerColor") }),
        (ThemePalette.Hover, "InteractionHoverColor"), (ThemePalette.Pressed, "InteractionPressedColor"), (ThemePalette.Selected, "InteractionSelectedColor"),
        (ThemePalette.CardHover, "SurfaceCardHoverColor"), (ThemePalette.Focus, "BorderFocusColor"), (ThemePalette.FocusInner, "BorderFocusInnerColor"),
        (ThemePalette.SelectedHover, "InteractionSelectedHoverColor"), (ThemePalette.SelectedPressed, "InteractionSelectedPressedColor"),
        (ThemePalette.Control, "SurfaceControlColor"), (ThemePalette.ControlHover, "SurfaceControlHoverColor"), (ThemePalette.ControlPressed, "SurfaceControlPressedColor"),
        (ThemePalette.ControlDisabled, "SurfaceControlDisabledColor"), (ThemePalette.BorderControl, "BorderControlColor"), (ThemePalette.BorderElevated, "BorderElevatedColor"),
        (ThemePalette.Edge, "BorderEdgeColor"), (ThemePalette.ActionHover, "ActionFillHoverColor"), (ThemePalette.ActionPressed, "ActionFillPressedColor"),
        (ThemePalette.AccentFill, "AccentFillColor"), (ThemePalette.AccentHover, "AccentFillHoverColor"),
        (ThemePalette.AccentPressed, "AccentFillPressedColor"), (ThemePalette.OnAccent, "TextOnAccentColor"), (ThemePalette.Selection, "TextSelectionColor"),
    ];

    // ---------------------------------------------------------------- resolution

    [Fact]
    public void Every_resource_reference_resolves_within_its_own_dictionarys_merge_tree_and_is_defined_before_use()
    {
        // ADR-011 rule 6: a reference inside a merged dictionary resolves against that dictionary and what IT merges,
        // never a sibling. Inside a theme dictionary, only that theme's keys. A StaticResource must also be defined
        // before it is used. Each failure here is a start-up crash, not a wrong colour.
        var failures = new List<string>();

        foreach (string file in DesignSystemFiles())
        {
            var document = Load(file);
            var merged = Closure(file).Where(f => f != file).SelectMany(f => KeysOf(Load(f))).ToHashSet();
            var elements = document.Descendants().ToList();

            foreach (var (element, kind, key) in References(document))
            {
                if (SystemKey.IsMatch(key))
                {
                    continue;
                }

                XElement? theme = element.Ancestors(Xaml + "ResourceDictionary").FirstOrDefault(d => Themes.Contains((string?)d.Attribute(X + "Key")));
                var local = (theme?.Descendants() ?? document.Descendants())
                    .Where(e => KeyOf(e) == key && e.Parent?.Name.LocalName != "ThemeDictionaries")
                    .ToList();

                if (local.Count == 0 && (theme is not null || !merged.Contains(key)))
                {
                    failures.Add($"{Path.GetFileName(file)}: {key} does not resolve{(theme is null ? string.Empty : " in " + KeyOf(theme))}");
                }
                else if (kind == "StaticResource" && local.Count > 0 && !merged.Contains(key) && elements.IndexOf(local[0]) > elements.IndexOf(element))
                {
                    failures.Add($"{Path.GetFileName(file)}: {key} is used before it is defined");
                }
            }
        }

        Assert.True(failures.Count == 0, string.Join("; ", failures));
    }

    [Fact]
    public void The_dictionaries_are_one_chain_so_each_is_read_once()
    {
        // ADR-011 rule 6. A dictionary merged in two places is read, kept and searched for theme colours twice: with each
        // merging all it used, Colors.xaml was read 24 times at every start (#375).
        const string Prefix = "ms-appx:///Noto.UI/";
        string file = Path.Join(DesignSystem, "Themes", "Generic.xaml");
        var chain = new List<string>();

        while (true)
        {
            chain.Add(Path.GetFullPath(file));
            var merged = Load(file).Descendants(Xaml + "ResourceDictionary").Select(d => (string?)d.Attribute("Source")).OfType<string>().ToList();
            Assert.True(merged.Count <= 1, $"{Path.GetFileName(file)} merges {merged.Count} dictionaries, not one");

            if (merged.Count == 0)
            {
                break;
            }

            file = Path.Join(DesignSystem, merged[0][Prefix.Length..]);
            Assert.DoesNotContain(Path.GetFullPath(file), chain);
        }

        Assert.Equal(DesignSystemFiles().Select(Path.GetFullPath).Order(), chain.Order());
    }

    [Fact]
    public void The_window_uses_only_the_design_systems_own_resources()
    {
        // Views consume Noto's semantic tokens and components, never WinUI's or a primitive (ADR-011), and every one it
        // names exists in the dictionary the application merges, or is a string the view keeps for itself.
        var available = Closure(Path.Join(DesignSystem, "Themes", "Generic.xaml")).SelectMany(f => KeysOf(Load(f)))
            .Concat(Views.SelectMany(v => Load(v).Descendants(X + "String").Select(KeyOf).OfType<string>())).ToHashSet();
        Assert.Contains(Views, v => v.EndsWith("SettingsPage.xaml", StringComparison.Ordinal));
        var missing = Views.SelectMany(v => References(Load(v))).Select(r => r.Key).Where(k => !available.Contains(k)).Distinct().ToList();

        Assert.True(missing.Count == 0, "Not in the design system: " + string.Join(", ", missing));
    }

    // ---------------------------------------------------------------- literals

    [Fact]
    public void No_view_or_component_style_carries_a_literal_visual_value()
    {
        // ADR-011 rule 1. Values live in Tokens.xaml and Colors.xaml only; everything else names a token. Zero, Auto, *
        // and Transparent are absences, not values, and 0/1 opacity is a state switch.
        string[] visual =
        [
            "Background", "Foreground", "BorderBrush", "Fill", "Stroke", "Color", "Margin", "Padding", "FontSize",
            "FontFamily", "FontWeight", "CornerRadius", "BorderThickness", "Width", "Height", "MinWidth", "MinHeight",
            "MaxWidth", "MaxHeight", "Spacing", "RowSpacing", "ColumnSpacing", "LineHeight", "Opacity", "Duration",
        ];

        var files = Directory.EnumerateFiles(Path.Join(DesignSystem, "Styles"), "*.xaml").Concat(Views);
        var literals = new List<string>();

        foreach (string file in files)
        {
            foreach (XElement element in Load(file).Descendants())
            {
                var settings = element.Name.LocalName == "Setter"
                    ? [((string?)element.Attribute("Property") ?? (string?)element.Attribute("Target") ?? string.Empty, (string?)element.Attribute("Value") ?? string.Empty)]
                    : element.Attributes().Select(a => (a.Name.LocalName, a.Value));

                foreach (var (property, value) in settings)
                {
                    string name = property.Split('.')[^1];

                    if (visual.Contains(name) && !IsAllowed(name, value))
                    {
                        literals.Add($"{Path.GetFileName(file)}: {property}=\"{value}\"");
                    }
                }

                literals.AddRange(element.Attributes()
                    .Where(a => Regex.IsMatch(a.Value, "#[0-9A-Fa-f]{3,8}\\b"))
                    .Select(a => $"{Path.GetFileName(file)}: {a.Name.LocalName}=\"{a.Value}\""));
            }
        }

        Assert.True(literals.Count == 0, "Literal visual values: " + string.Join("; ", literals.Distinct()));

        static bool IsAllowed(string property, string value) =>
            value.StartsWith('{') || value is "0" or "Auto" or "*" or "Transparent" || (property == "Opacity" && value == "1");
    }

    // ---------------------------------------------------------------- states and focus

    [Fact]
    public void Every_control_template_draws_the_two_tone_focus_ring_for_keyboard_focus_only()
    {
        // ADR-011 rule 3, "focus is mandatory": a ring whose outer and inner strokes are opposite tones, so it shows on
        // every fill, shown in Focused and never in PointerFocused, so a click leaves no ring behind.
        var templates = DesignSystemFiles().SelectMany(f => Load(f).Descendants(Xaml + "ControlTemplate").Select(t => (File: f, Template: t))).ToList();
        var failures = new List<string>();

        Assert.NotEmpty(templates);

        foreach (var (file, template) in templates)
        {
            // The scroll bar is never a tab stop (its style says so, held by the scroll bar's own test below): keyboard
            // focus is in the content it scrolls, so it and its parts have no ring to draw.
            // Nor is a shared component: what is inside it takes the focus and draws the ring.
            // The search field is a text box: its edge is stronger while the keyboard is in it, however it got there (the test below).
            // A menu's rows and a dialog are the framework's to focus: the system's ring, in Noto's colours (MenuGuardTests).
            if (InScrollBar(template) || IsPassive(template) || IsSearchField(template) || IsMenuOrDialog(template))
            {
                continue;
            }

            string name = $"{Path.GetFileName(file)}:{(string?)template.Attribute(X + "Key") ?? template.Ancestors(Xaml + "Style").Select(KeyOf).FirstOrDefault()}";
            XElement? ring = template.Descendants(Xaml + "Border").FirstOrDefault(b => (string?)b.Attribute(X + "Name") == "FocusRing");

            bool twoTone = ring is not null
                && (string?)ring.Attribute("BorderBrush") == "{ThemeResource BorderFocusBrush}"
                && ring.Elements(Xaml + "Border").Any(inner => (string?)inner.Attribute("BorderBrush") == "{ThemeResource BorderFocusInnerBrush}");
            bool keyboardOnly = Setters(State(template, "Focused")).Contains(("FocusRing.Opacity", "1"))
                && State(template, "PointerFocused") is { } pointer && Setters(pointer).Count == 0;

            if (!twoTone || !keyboardOnly)
            {
                failures.Add($"{name} (two-tone {twoTone}, keyboard only {keyboardOnly})");
            }
        }

        // A style that turns off the system's focus visual must bring its own.
        failures.AddRange(DesignSystemFiles().SelectMany(f => Load(f).Descendants(Xaml + "Style")
            .Where(s => s.Elements(Xaml + "Setter").Any(x => (string?)x.Attribute("Property") == "UseSystemFocusVisuals" && (string?)x.Attribute("Value") == "False"))
            .Where(s => !s.Elements(Xaml + "Setter").Any(x => (string?)x.Attribute("Property") == "Template"))
            .Select(s => $"{KeyOf(s)} hides the system focus visual and has no template")));

        Assert.True(failures.Count == 0, string.Join("; ", failures));
    }

    [Fact]
    public void The_search_field_says_it_has_the_keyboard_by_its_edge_and_keeps_its_fill_under_the_pointer()
    {
        // As WinUI's text boxes do: typing goes to it whether it was clicked or tabbed to. The text colour is WindowText in
        // high contrast, and the edge is wider than the line it replaces, so it is not told by colour alone.
        XElement template = Load(Path.Join(DesignSystem, "Styles", "Components.xaml")).Descendants(Xaml + "ControlTemplate").Single(IsSearchField);
        XElement edge = template.Descendants(Xaml + "Border").Single(b => (string?)b.Attribute(X + "Name") == "Edge");
        Assert.Equal(("{ThemeResource TextPrimaryBrush}", "{StaticResource BorderThicknessField}", "Collapsed"), ((string?)edge.Attribute("BorderBrush"), (string?)edge.Attribute("BorderThickness"), (string?)edge.Attribute("Visibility")));
        Assert.Equal(("Edge.Visibility", "Visible"), Assert.Single(Setters(State(template, "Focused"))));
        Assert.Equal(("Field.BorderBrush", "{ThemeResource BorderStrongBrush}"), Assert.Single(Setters(State(template, "PointerOver"))));
        Assert.Equal([("HintText.Visibility", "Collapsed"), ("ClearButton.Visibility", "Visible")], Setters(State(template, "Typed")));
    }

    [Fact]
    public void A_list_row_has_every_state_and_only_selection_shows_the_pill()
    {
        var template = Load(Path.Join(DesignSystem, "Styles", "ListRow.xaml")).Descendants(Xaml + "ControlTemplate").Single();
        string[] selected = ["Selected", "PointerOverSelected", "PressedSelected"];
        string[] others = ["Normal", "PointerOver", "Pressed", "Disabled", "Focused", "PointerFocused"];

        foreach (string state in others.Concat(selected))
        {
            Assert.True(State(template, state) is not null, $"No {state} state");
        }

        foreach (XElement state in template.Descendants(Xaml + "VisualState"))
        {
            bool pill = Setters(state).Contains(("SelectionIndicator.Opacity", "1"));
            Assert.True(pill == selected.Contains((string?)state.Attribute(X + "Name")), $"{(string?)state.Attribute(X + "Name")} pill={pill}");
        }

        foreach (string row in new[] { "FolderRow.xaml", "NoteRow.xaml" })
        {
            Assert.Contains(
                Load(Path.Join(DesignSystem, "Styles", row)).Descendants(Xaml + "Setter"),
                s => (string?)s.Attribute("Property") == "Template" && (string?)s.Attribute("Value") == "{StaticResource ListRowTemplate}");
        }
    }

    [Fact]
    public void The_interaction_overlays_are_the_text_colour_at_8_and_14_percent_and_read_on_every_surface_and_note_colour()
    {
        // #324: a control with no fill of its own hovers as a shade of what is behind it, so a coloured card's button is not a grey
        // box. The glyph over it keeps 3:1 (WCAG 1.4.11) on every surface, and on each note's tint over the card's fills.
        string[] cards = ["SurfaceCardColor", "SurfaceCardHoverColor", "SurfaceCardSelectedColor"];
        var failures = new List<string>();

        foreach (string theme in LightAndDark)
        {
            XElement colours = ThemeDictionary(theme);
            ThemeColor text = ColourOf(colours, "TextPrimaryColor"), glyph = ColourOf(colours, "InteractionTextColor");

            foreach ((string role, int alpha) in new[] { ("InteractionOverlayHoverColor", 0x14), ("InteractionOverlayPressedColor", 0x24) })
            {
                ThemeColor overlay = ColourOf(colours, role);
                Assert.Equal(text with { A = (byte)alpha }, overlay);

                foreach (string surface in cards.Concat(["SurfaceWindowColor", "SurfaceSidebarColor", "SurfaceInputColor"]))
                {
                    ThemeColor under = ColourOf(colours, surface);
                    Check(surface, under);
                    for (int n = 1; n <= 6 && cards.Contains(surface); n++)
                    {
                        Check($"Note{n} over {surface}", ColourOf(colours, $"Note{n}TintColor").Over(under));
                    }
                }

                void Check(string what, ThemeColor under)
                {
                    if (ThemeColor.Contrast(glyph, overlay.Over(under)) is var ratio and < 3)
                    {
                        failures.Add($"{theme} {role} on {what}: {ratio:F2}");
                    }
                }
            }
        }

        XElement hc = ThemeDictionary("HighContrast");
        foreach (string role in new[] { "InteractionOverlayHover", "InteractionOverlayPressed" })
        {
            Assert.Equal("SystemColorHighlightColor", Target(hc, $"{role}Color"));
            Assert.Equal("SystemColorHighlightColor", Target(hc, $"{role}Brush"));
        }
        Assert.True(failures.Count == 0, string.Join("; ", failures));
    }

    [Fact]
    public void Hover_and_press_set_the_text_that_belongs_on_their_fill_in_every_template()
    {
        // In high contrast the hover and pressed fills are Highlight; text left as WindowText on Highlight is the
        // pairing the OS never makes. Every template sets InteractionText with the fill. The fill is a step of one of the
        // colour spec's ladders (section 2), hover and pressed from the same one, with the ink that belongs on it: a row
        // takes the Interaction ladder; a neutral button with a fill (Secondary) takes the button step; one with none (Subtle,
        // Icon, the icon toggle) lays the overlays on what it sits on, a coloured card included (#324); Primary takes the action family and Destructive the
        // danger family, each with the text that reads on it (V3); a card takes its own (SurfaceCardHover), which high contrast
        // also makes Highlight.
        var failures = new List<string>();
        var hc = ThemeDictionary("HighContrast");
        const string InteractionInk = "{ThemeResource InteractionTextBrush}";
        (string Hover, string Pressed, string Ink)[] ladders =
        [
            ("{ThemeResource InteractionHoverBrush}", "{ThemeResource InteractionPressedBrush}", InteractionInk),
            ("{ThemeResource ButtonHoverBrush}", "{ThemeResource ButtonPressedBrush}", InteractionInk),
            ("{ThemeResource InteractionOverlayHoverBrush}", "{ThemeResource InteractionOverlayPressedBrush}", InteractionInk),
            ("{ThemeResource ActionFillHoverBrush}", "{ThemeResource ActionFillPressedBrush}", "{ThemeResource TextOnActionHoverBrush}"),
            ("{ThemeResource DangerFillHoverBrush}", "{ThemeResource DangerFillPressedBrush}", "{ThemeResource TextOnDangerHoverBrush}"),
        ];
        Assert.Equal("SystemColorHighlightColor", Target(hc, "SurfaceCardHoverBrush"));
        Assert.Equal("SystemColorHighlightColor", Target(hc, "SurfaceControlHoverBrush"));
        Assert.Equal("SystemColorHighlightColor", Target(hc, "SurfaceControlPressedBrush"));

        // (The scroll bar draws no text: its thumb's hover is the scroll bar's own test. A menu row's parts have the framework's
        // names, so the same rule is held for them by MenuGuardTests.)
        foreach (XElement template in DesignSystemFiles().SelectMany(f => Load(f).Descendants(Xaml + "ControlTemplate")).Where(t => !InScrollBar(t) && !IsPassive(t) && !IsSearchField(t) && !IsMenuOrDialog(t)))
        {
            bool card = (string?)template.Attribute(X + "Key") == "NoteCardTemplate";
            string name = (string?)template.Attribute(X + "Key") ?? template.Ancestors(Xaml + "Style").Select(KeyOf).FirstOrDefault() ?? (string?)template.Attribute("TargetType") ?? "template";
            var hover = Setters(State(template, "PointerOver"));
            var pressed = Setters(State(template, "Pressed"));
            var ladder = ladders.FirstOrDefault(l => Fill(hover) == l.Hover && Fill(pressed) == l.Pressed);
            bool onOneLadder = ladder.Ink is not null;

            foreach (var (state, setters) in new[] { ("PointerOver", hover), ("Pressed", pressed) })
            {
                bool fillOk = card ? Fill(setters) == "{ThemeResource SurfaceCardHoverBrush}" : onOneLadder;
                string ink = card ? InteractionInk : ladder.Ink ?? InteractionInk;

                if (!fillOk || !setters.Contains(("Content.Foreground", ink)))
                {
                    failures.Add($"{name} {state}");
                }
            }

            // Disabled dims the ink and never sets a border to a text colour (BTN-1: a disabled subtle button grew an outline,
            // and the button changed shape): a fill is allowed only on the control ladder, one step down it, and a border only
            // as the hairline a Secondary button rests in (a filled button's ink would not read on its fill).
            var disabled = Setters(State(template, "Disabled"));
            if (disabled.Any(s => s.Target.EndsWith(".BorderBrush", StringComparison.Ordinal) && s.Value != "{ThemeResource BorderSubtleBrush}"))
            {
                failures.Add($"{name} Disabled sets a border");
            }

            if (disabled.FirstOrDefault(s => s.Target == "Root.Background") is { Value: { Length: > 0 } fill } && fill != "{ThemeResource SurfaceControlDisabledBrush}")
            {
                failures.Add($"{name} Disabled fills with {fill}");
            }
        }

        Assert.True(failures.Count == 0, string.Join("; ", failures));

        static string Fill(List<(string Target, string Value)> setters) => setters.FirstOrDefault(s => s.Target == "Root.Background").Value ?? string.Empty;
    }

    // ---------------------------------------------------------------- accessibility and harness contracts

    [Fact]
    public void Every_interactive_control_has_an_accessible_name_and_focus_follows_the_visual_order()
    {
        // A screen reader announces each control by its name; tab order is the document order, which is the visual
        // order, so nothing may reorder it.
        var window = new XElement("Views", Views.Select(v => Load(v).Root));
        var unnamed = window.Descendants()
            .Where(e => e.Name.LocalName is "Button" or "ToggleButton" or "TextBox" or "ListView" or "ToggleSwitch" or "ComboBox")
            .Where(e => e.Attribute("AutomationProperties.Name") is null)
            .Select(e => (string?)e.Attribute(X + "Name") ?? e.Name.LocalName)
            .ToList();
        var reordering = window.Descendants().SelectMany(e => e.Attributes())
            .Where(a => a.Name.LocalName is "TabIndex" || a.Name.LocalName.StartsWith("XYFocus", StringComparison.Ordinal))
            .Select(a => a.Name.LocalName)
            .ToList();

        Assert.True(unnamed.Count == 0, "No accessible name: " + string.Join(", ", unnamed));
        Assert.True(reordering.Count == 0, "Focus order overridden: " + string.Join(", ", reordering));
    }

    [Fact]
    public void Every_element_the_validation_harness_finds_by_automation_id_still_exists()
    {
        // The runtime harness finds elements by their x:Name (their UI Automation id). Renaming one breaks every
        // script that uses it, silently, until the next desktop run.
        string[] contract = ["FolderList", "NoteList", "NoteEditor", "NoteNoticeText", "FolderNameInput", "BackButton", "FoldersMoreButton", "NotesMoreButton", "NewNoteButton"];
        // A component's own parts are named in its template.
        var names = Views.Append(Path.Join(DesignSystem, "Styles", "Components.xaml")).SelectMany(v => Load(v).Descendants())
            .SelectMany(e => new[] { (string?)e.Attribute(X + "Name"), (string?)e.Attribute("AutomationProperties.AutomationId") })
            .OfType<string>()
            // A shared component names the parts it makes in code (the action bar's More).
            .Concat(Directory.EnumerateFiles(Path.Join(DesignSystem, "Controls"), "*.cs").SelectMany(f => Regex.Matches(File.ReadAllText(f), @"SetAutomationId\(\w+, ""(\w+)""\)").Select(m => m.Groups[1].Value)))
            .ToHashSet();
        string scripts = string.Join('\n', Directory.EnumerateFiles(Path.Join(Path.GetDirectoryName(Path.GetDirectoryName(DesignSystem))!, "tools", "validation"), "*.ps1").Select(File.ReadAllText));

        var lookedUp = Regex.Matches(scripts, @"(?<![\w-])(?:Find-ById|Items|Visible-Id|FirstItem|Element)\s+(?:\$[\w.]+\s+)?['""](\w+)['""]")
            .Select(m => m.Groups[1].Value)
            .Where(id => id != "Noto")
            .ToHashSet();

        Assert.True(contract.All(names.Contains), "Missing: " + string.Join(", ", contract.Where(id => !names.Contains(id))));
        Assert.True(lookedUp.All(names.Contains), "The harness looks up ids the window lacks: " + string.Join(", ", lookedUp.Where(id => !names.Contains(id))));
        Assert.True(contract.All(id => scripts.Contains($"'{id}'", StringComparison.Ordinal)), "A contract id is no longer used by the harness; update the list.");
    }

    [Fact]
    public void A_control_whose_tooltip_ends_in_a_chord_names_it_as_its_accelerator_key_too()
    {
        // shortcuts.md rule 5: a chord is labelled in the tooltip AND in AutomationProperties.AcceleratorKey, so a screen
        // reader announces what the tooltip shows. The card's Colour button is the one exception: its tooltip names a range.
        var chordTip = new Regex(@"\((Ctrl|Alt)\+[^)]*\)$");
        string[] exempt = ["Colour (Ctrl+1 to Ctrl+6; Ctrl+0 for none)"];
        var tipped = Views.SelectMany(f => Load(f).Descendants()
            .Select(e => (File: Path.GetFileName(f), Element: e, Tip: e.Attributes().FirstOrDefault(a => a.Name.LocalName is "ToolTip" or "ToolTipService.ToolTip")?.Value))
            .Where(t => t.Tip is not null && chordTip.IsMatch(t.Tip) && !exempt.Contains(t.Tip)))
            .ToList();

        // 14 since the two bottom + buttons became one header New button (D10), whose tooltip is set in code from its first.
        Assert.True(tipped.Count >= 14, "The rule found too few tooltips with a chord; the pattern no longer matches the XAML.");
        var missing = tipped.Where(t => string.IsNullOrWhiteSpace((string?)t.Element.Attribute("AutomationProperties.AcceleratorKey"))).Select(t => $"{t.File}: {t.Tip}").ToList();
        Assert.True(missing.Count == 0, "No AcceleratorKey: " + string.Join("; ", missing));
        Assert.Contains(Views.SelectMany(f => Load(f).Descendants()), e => (string?)e.Attribute("ToolTipService.ToolTip") == exempt[0]);
    }

    // ---------------------------------------------------------------- the scroll bar (#328)

    private static readonly string[] ScrollBarPartNames =
    [
        "HorizontalRoot", "HorizontalSmallDecrease", "HorizontalLargeDecrease", "HorizontalThumb", "HorizontalLargeIncrease", "HorizontalSmallIncrease",
        "VerticalRoot", "VerticalSmallDecrease", "VerticalLargeDecrease", "VerticalThumb", "VerticalLargeIncrease", "VerticalSmallIncrease",
    ];

    private static readonly string[] ScrollBarRootNames = ["HorizontalRoot", "VerticalRoot"];

    private static XElement ScrollBarTemplate() =>
        Load(Path.Join(DesignSystem, "Styles", "ScrollBar.xaml")).Descendants(Xaml + "ControlTemplate").Single(t => (string?)t.Attribute("TargetType") == "ScrollBar" && (string?)t.Attribute(X + "Key") is null);

    private static bool InScrollBar(XElement template) =>
        template.AncestorsAndSelf(Xaml + "ControlTemplate").Any(t => (string?)t.Attribute("TargetType") == "ScrollBar");

    /// <summary>Whether a template is a menu row's, a menu's line or a dialog's: the framework's parts, held by <c>MenuGuardTests</c>.</summary>
    private static bool IsMenuOrDialog(XElement template) =>
        (string?)template.Attribute("TargetType") is "MenuFlyoutItem" or "MenuFlyoutSubItem" or "ToggleMenuFlyoutItem" or "MenuFlyoutSeparator" or "ContentDialog";

    /// <summary>Whether a template is the search field's: the one component that takes the keyboard itself.</summary>
    private static bool IsSearchField(XElement template) => (string?)template.Attribute("TargetType") == "ui:SearchField";

    /// <summary>A shared component's template whose control says it is not a tab stop (Noto.UI/Controls).</summary>
    private static bool IsPassive(XElement template) =>
        (string?)template.Attribute("TargetType") is { } type && type.StartsWith("ui:", StringComparison.Ordinal)
        && File.ReadAllText(Path.Join(DesignSystem, "Controls", type["ui:".Length..] + ".cs")).Contains("IsTabStop = false;", StringComparison.Ordinal);

    /// <summary>What a named style sets a property to, following BasedOn through every style file.</summary>
    internal static string? EffectiveSetter(string key, string property)
    {
        var styles = DesignSystemFiles().SelectMany(f => Load(f).Descendants(Xaml + "Style")).Where(s => KeyOf(s) is not null).ToDictionary(s => KeyOf(s)!);

        for (string? at = key; at is not null; at = (string?)styles[at].Attribute("BasedOn") is { } basedOn ? Reference.Match(basedOn).Groups[2].Value : null)
        {
            if (styles[at].Elements(Xaml + "Setter").SingleOrDefault(s => (string?)s.Attribute("Property") == property) is { } setter)
            {
                return (string?)setter.Attribute("Value");
            }
        }

        return null;
    }

    private static double Token(string key) =>
        double.Parse(Load(Path.Join(DesignSystem, "Tokens", "Tokens.xaml")).Descendants(X + "Double").Single(e => KeyOf(e) == key).Value, CultureInfo.InvariantCulture);

    [Fact]
    public void The_scroll_bar_is_one_keyed_and_implicit_style_in_the_design_system_that_keeps_the_frameworks_parts_states_and_patterns()
    {
        // #328: every ScrollViewer, ListView and RichEditBox gets the bar by an implicit style, merged by Generic.xaml.
        string file = Path.Join(DesignSystem, "Styles", "ScrollBar.xaml");
        Assert.True(Closure(Path.Join(DesignSystem, "Themes", "Generic.xaml")).Contains(Path.GetFullPath(file)), "Generic.xaml does not merge ScrollBar.xaml");

        // KEYED AND IMPLICIT (#328): the style is NotoScrollBarStyle, which Noto.Windows' ScrollBars behaviour sets on a bar by
        // key (so no bar depends on how WinUI resolves an implicit style inside a framework template), and an unkeyed
        // style over the same type, based on it, stays for any bar the behaviour does not reach.
        List<XElement> styles = Load(file).Descendants(Xaml + "Style").ToList();
        Assert.Equal(2, styles.Count);
        XElement style = Assert.Single(styles, s => (string?)s.Attribute(X + "Key") == "NotoScrollBarStyle");
        Assert.Equal("ScrollBar", (string?)style.Attribute("TargetType"));
        Assert.Null(style.Attribute("BasedOn"));

        XElement implicitStyle = Assert.Single(styles, s => (string?)s.Attribute(X + "Key") is null);
        Assert.Equal("ScrollBar", (string?)implicitStyle.Attribute("TargetType"));
        Assert.Equal("{StaticResource NotoScrollBarStyle}", (string?)implicitStyle.Attribute("BasedOn"));
        Assert.Empty(implicitStyle.Elements());

        // No other file declares a bar or a style for one, so there is one look.
        var others = DesignSystemFiles().Where(f => !f.EndsWith("ScrollBar.xaml", StringComparison.Ordinal)).Concat(Views)
            .Where(f => Load(f).Descendants().Any(e => e.Name.LocalName == "ScrollBar" || (e.Name.LocalName == "Style" && (string?)e.Attribute("TargetType") == "ScrollBar")))
            .Select(Path.GetFileName)
            .ToList();
        Assert.True(others.Count == 0, "Declares a scroll bar of its own: " + string.Join(", ", others));

        // Not a tab stop (so its template has no focus ring, see the focus test), a transparent track, and the strip's
        // size a token.
        var setters = style.Elements(Xaml + "Setter").ToDictionary(s => (string)s.Attribute("Property")!, s => (string?)s.Attribute("Value"));
        Assert.Equal("False", setters["IsTabStop"]);
        Assert.Equal("Transparent", setters["Background"]);
        Assert.Equal("{StaticResource ScrollBarThickness}", setters["MinWidth"]);
        Assert.Equal("{StaticResource ScrollBarThickness}", setters["MinHeight"]);

        // The framework's ScrollBar looks its template up by part name and drives it by state name. Every part and
        // state here is one that the Windows App SDK's own template has, read from the restored package.
        XElement template = ScrollBarTemplate();
        string framework = WinUiGenericXaml();
        int start = framework.IndexOf("x:Key=\"DefaultScrollBarStyle\"", StringComparison.Ordinal);
        Assert.True(start > 0, "WinUI's DefaultScrollBarStyle was not found");
        string frameworkStyle = framework[start..framework.IndexOf("</Style>", start, StringComparison.Ordinal)];
        HashSet<string> frameworkNames = Regex.Matches(frameworkStyle, @"x:Name=""(\w+)""").Select(m => m.Groups[1].Value).ToHashSet();
        HashSet<string> names = template.Descendants().Select(e => (string?)e.Attribute(X + "Name")).OfType<string>().ToHashSet();

        Assert.All(ScrollBarPartNames, part => Assert.Contains(part, frameworkNames));
        Assert.All(ScrollBarPartNames, part => Assert.Contains(part, names));
        Assert.True(names.IsSubsetOf(frameworkNames), "Not in the framework's template: " + string.Join(", ", names.Except(frameworkNames)));
        string[] groups = ["CommonStates", "ScrollingIndicatorStates", "ConsciousStates"];
        Assert.All(groups, g => Assert.Contains(template.Descendants(Xaml + "VisualStateGroup"), v => (string?)v.Attribute(X + "Name") == g));
        string[] states = ["Normal", "Disabled", "NoIndicator", "TouchIndicator", "MouseIndicator", "Collapsed", "Expanded", "CollapsedWithoutAnimation", "ExpandedWithoutAnimation"];
        Assert.All(states, st => Assert.NotNull(State(template, st)));

        // No arrow buttons and no track fill: the step buttons stay as parts, collapsed and empty, the track buttons
        // keep paging and draw nothing.
        Assert.All(ScrollBarPartNames.Where(n => n.Contains("Small", StringComparison.Ordinal)), n =>
            Assert.Equal("Collapsed", (string?)template.Descendants().Single(e => (string?)e.Attribute(X + "Name") == n).Attribute("Visibility")));
        Assert.Empty(template.Descendants(Xaml + "FontIcon"));
        Assert.Empty(template.Descendants(Xaml + "Rectangle"));
        Assert.DoesNotContain(template.Descendants().SelectMany(e => e.Attributes()), a => a.Name.LocalName == "Glyph");

        // Only the pointer on the bar takes hits: the roots start transparent to them and the indicator state turns it on.
        Assert.All(ScrollBarRootNames, root =>
        {
            Assert.Equal("False", (string?)template.Descendants().Single(e => (string?)e.Attribute(X + "Name") == root).Attribute("IsHitTestVisible"));
            Assert.Contains((root + ".IsHitTestVisible", "True"), Setters(State(template, "MouseIndicator")));
        });
    }

    [Fact]
    public void The_scroll_bars_thumb_is_thin_at_rest_wider_under_the_pointer_and_every_value_is_a_token()
    {
        // 4 px at rest and 6 under the pointer or while dragged (#335; Invoke-Visual case 22 measures them: at most 8), never
        // shorter than a hand can hit, and the strip it lives in holds the widened thumb and its inset.
        double rest = Token("ScrollBarThumbWidth");
        double expanded = Token("ScrollBarThumbWidthExpanded");
        Assert.Equal(4, rest);
        Assert.Equal(6, expanded);
        Assert.True(Token("ScrollBarThumbMinLength") >= 24, "A thumb below 24 is hard to grab");

        string vertical = Load(Path.Join(DesignSystem, "Tokens", "Tokens.xaml")).Descendants(Xaml + "Thickness").Single(e => KeyOf(e) == "ScrollBarVerticalThumbMargin").Value;
        double inset = double.Parse(vertical.Split(',')[2], CultureInfo.InvariantCulture);
        Assert.True(Token("ScrollBarThickness") >= expanded + inset, "The strip cannot hold the widened thumb and its inset");

        // The template names them: the thumb's size, length, colours and corners, and their widened values.
        XElement template = ScrollBarTemplate();
        XElement VerticalThumb() => template.Descendants().Single(e => (string?)e.Attribute(X + "Name") == "VerticalThumb");
        XElement HorizontalThumb() => template.Descendants().Single(e => (string?)e.Attribute(X + "Name") == "HorizontalThumb");

        Assert.Equal("{StaticResource ScrollBarThumbWidth}", (string?)VerticalThumb().Attribute("Width"));
        Assert.Equal("{StaticResource ScrollBarThumbMinLength}", (string?)VerticalThumb().Attribute("MinHeight"));
        Assert.Equal("{StaticResource ScrollBarThumbWidth}", (string?)HorizontalThumb().Attribute("Height"));
        Assert.Equal("{StaticResource ScrollBarThumbMinLength}", (string?)HorizontalThumb().Attribute("MinWidth"));
        Assert.All(new[] { VerticalThumb(), HorizontalThumb() }, thumb =>
        {
            Assert.Equal("{ThemeResource ScrollBarThumbBrush}", (string?)thumb.Attribute("Background"));
            Assert.Equal("{ThemeResource ScrollBarThumbIdleOpacity}", (string?)thumb.Attribute("Opacity"));
            Assert.Equal("{StaticResource RadiusScrollBarThumb}", (string?)thumb.Attribute("CornerRadius"));
        });

        foreach (var setters in new List<string> { "Expanded", "ExpandedWithoutAnimation" }.Select(state => Setters(State(template, state))))
        {
            Assert.Contains(("VerticalThumb.Background", "{ThemeResource ScrollBarThumbHoverBrush}"), setters);
            Assert.Contains(("HorizontalThumb.Background", "{ThemeResource ScrollBarThumbHoverBrush}"), setters);
        }

        var widened = Setters(State(template, "ExpandedWithoutAnimation"));
        Assert.Contains(("VerticalThumb.Width", "{StaticResource ScrollBarThumbWidthExpanded}"), widened);
        Assert.Contains(("HorizontalThumb.Height", "{StaticResource ScrollBarThumbWidthExpanded}"), widened);
        var expandedTo = State(template, "Expanded")!.Descendants(Xaml + "DoubleAnimation").Select(a => (string?)a.Attribute("To")).ToList();
        Assert.Equal(2, expandedTo.Count);
        Assert.All(expandedTo, to => Assert.Equal("{StaticResource ScrollBarThumbWidthExpanded}", to));
        Assert.All(template.Descendants(Xaml + "DoubleAnimation").Where(a => ((string?)a.Attribute("Storyboard.TargetProperty") ?? string.Empty) is "Width" or "Height"), a =>
            Assert.Equal("True", (string?)a.Attribute("EnableDependentAnimation")));

        // Idle is a fade, not a hide: nothing in a state collapses a root or a thumb.
        Assert.DoesNotContain(template.Descendants(Xaml + "Setter"), s => ((string?)s.Attribute("Target") ?? string.Empty).EndsWith(".Visibility", StringComparison.Ordinal));
    }

    [Fact]
    public void The_scroll_bars_thumb_colours_are_overlays_that_read_on_every_surface_and_high_contrast_uses_system_colours()
    {
        // Light and Dark: the primary text colour as an overlay, translucent, the pointer's stronger than the rest, and
        // each 3:1 against every surface a bar is drawn over (WCAG 1.4.11); the idle indicator is deliberately fainter.
        string[] surfaces = ["SurfaceWindowColor", "SurfaceSidebarColor", "SurfaceInputColor", "SurfaceCardColor", "SurfaceCardHoverColor"];
        var failures = new List<string>();

        foreach (string theme in LightAndDark)
        {
            XElement colours = ThemeDictionary(theme);
            var text = ColourOf(colours, "TextPrimaryColor");
            var rest = ColourOf(colours, "ScrollBarThumbColor");
            var hover = ColourOf(colours, "ScrollBarThumbHoverColor");

            Assert.All(new[] { rest, hover }, c =>
            {
                Assert.InRange(c.A / 255.0, 0.3, 0.9);
                Assert.Equal((text.R, text.G, text.B), (c.R, c.G, c.B));
            });
            Assert.True(hover.A > rest.A, $"{theme}: the thumb under the pointer must be stronger than at rest");
            double idle = double.Parse(colours.Elements(X + "Double").Single(e => KeyOf(e) == "ScrollBarThumbIdleOpacity").Value, CultureInfo.InvariantCulture);
            Assert.InRange(idle, 0.2, 0.8);

            foreach (string surface in surfaces)
            {
                foreach (var (name, colour) in new[] { ("ScrollBarThumbColor", rest), ("ScrollBarThumbHoverColor", hover) })
                {
                    double ratio = ThemeColor.Contrast(colour, ColourOf(colours, surface));

                    if (ratio < 3)
                    {
                        failures.Add($"{theme} {name} on {surface}: {ratio:F2}");
                    }
                }
            }

        }

        Assert.True(failures.Count == 0, string.Join("; ", failures));

        // High contrast is the user's palette: WindowText, Highlight under the pointer, fully opaque, no colour of Noto's.
        XElement hc = ThemeDictionary("HighContrast");
        Assert.Equal("SystemColorWindowTextColor", Target(hc, "ScrollBarThumbBrush"));
        Assert.Equal("SystemColorWindowTextColor", Target(hc, "ScrollBarThumbColor"));
        Assert.Equal("SystemColorHighlightColor", Target(hc, "ScrollBarThumbHoverBrush"));
        Assert.Equal("SystemColorHighlightColor", Target(hc, "ScrollBarThumbHoverColor"));
        Assert.Equal("1", hc.Elements(X + "Double").Single(e => KeyOf(e) == "ScrollBarThumbIdleOpacity").Value.Trim());
        Assert.Empty(hc.Elements(Xaml + "Color"));

        // Every key is in every theme (the same-keys test holds the sets equal; this names the ones this role adds).
        string[] keys = ["ScrollBarThumbColor", "ScrollBarThumbHoverColor", "ScrollBarThumbBrush", "ScrollBarThumbHoverBrush", "ScrollBarThumbIdleOpacity"];
        Assert.All(Themes, theme => Assert.All(keys, key => Assert.Contains(ThemeDictionary(theme).Elements(), e => KeyOf(e) == key)));
    }

    private static Thickness ThicknessToken(string key) =>
        Thickness.Parse(Load(Path.Join(DesignSystem, "Tokens", "Tokens.xaml")).Descendants(Xaml + "Thickness").Single(e => KeyOf(e) == key).Value);

    private sealed record Thickness(double Left, double Top, double Right, double Bottom)
    {
        public static Thickness Parse(string text)
        {
            double[] v = text.Split(',').Select(p => double.Parse(p, CultureInfo.InvariantCulture)).ToArray();
            return v.Length == 4 ? new Thickness(v[0], v[1], v[2], v[3]) : new Thickness(v[0], v[0], v[0], v[0]);
        }
    }

    [Fact]
    public void A_pages_left_and_right_margins_are_equal_and_hold_the_widened_bar_with_a_gap_each_side()
    {
        // #335: the bar lives in the page's right margin, never over a card, a row or a control. The margin is the widened
        // thumb and a gap on each side (the gap on the content's side, and the thumb's own inset from the window's edge), and
        // the left margin is the same number, so the cards are the same distance from both edges.
        Thickness page = ThicknessToken("PanePadding");
        double gap = Token("ScrollBarGapToContent");
        Assert.Equal(page.Left, page.Right);
        Assert.True(page.Right >= Token("ScrollBarThumbWidthExpanded") + 2 * gap, "The margin cannot hold the widened bar and a gap each side");
        Assert.True(gap >= 1, "The bar must not touch the content");

        // The strip the bar draws in is the widened thumb and its inset from the viewer's edge: the thumb sits in the margin,
        // and what is left of the margin is the gap to the content.
        Thickness vertical = ThicknessToken("ScrollBarVerticalThumbMargin");
        Assert.Equal(Token("ScrollBarThumbWidthExpanded") + vertical.Right, Token("ScrollBarThickness"));
        Assert.True(page.Right - Token("ScrollBarThickness") >= gap, "The strip reaches into the content");

        // The viewer reaches into the right margin by exactly that margin, and pads its content back by the same, so the
        // content ends where the page's content area ends and the bar is drawn beyond it.
        Assert.Equal(-page.Right, ThicknessToken("ScrollBleed").Right);
        Assert.Equal(page.Right, ThicknessToken("ScrollInset").Right);

        // It reaches into the left margin by as much, so a card's soft shadow is not cut at the card's own edge.
        Assert.Equal((-page.Left, page.Left), (ThicknessToken("ScrollBleed").Left, ThicknessToken("ScrollInset").Left));
        Assert.All(new[] { ThicknessToken("ScrollBleed"), ThicknessToken("ScrollInset") }, t => Assert.Equal((0d, 0d), (t.Top, t.Bottom)));
    }

    [Fact]
    public void The_one_sided_scroll_bar_gutter_is_gone()
    {
        // Replaced by PanePadding, ScrollBleed and ScrollInset (#335): a gutter on the right alone made a page asymmetric.
        Assert.DoesNotContain(Load(Path.Join(DesignSystem, "Tokens", "Tokens.xaml")).Descendants(), e => KeyOf(e) == "ScrollBarGutter");
        Assert.DoesNotContain(Views.Concat(DesignSystemFiles()), v => File.ReadAllText(v).Contains("StaticResource ScrollBarGutter", StringComparison.Ordinal));
    }

    // ---------------------------------------------------------------- helpers

    private static IEnumerable<string> DesignSystemFiles() =>
        Directory.EnumerateFiles(DesignSystem, "*.xaml", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal));

    internal static XDocument Load(string path) => XDocument.Load(path);

    internal static string? KeyOf(XElement element) => (string?)element.Attribute(X + "Key");

    private static IEnumerable<string> KeysOf(XDocument document) => document.Descendants().Select(KeyOf).OfType<string>();

    internal static XElement ThemeDictionary(string theme) =>
        Load(Path.Join(DesignSystem, "Themes", "Colors.xaml")).Descendants(Xaml + "ResourceDictionary").Single(d => KeyOf(d) == theme);

    /// <summary>This file and every dictionary it merges, recursively.</summary>
    private static HashSet<string> Closure(string file)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var pending = new Stack<string>([Path.GetFullPath(file)]);

        while (pending.TryPop(out string? next))
        {
            if (!seen.Add(next))
            {
                continue;
            }

            foreach (string source in Load(next).Descendants(Xaml + "ResourceDictionary").Select(d => (string?)d.Attribute("Source")).OfType<string>())
            {
                const string Prefix = "ms-appx:///Noto.UI/";
                Assert.StartsWith(Prefix, source, StringComparison.Ordinal);
                string merged = Path.GetFullPath(Path.Join(DesignSystem, source[Prefix.Length..]));
                Assert.True(File.Exists(merged), $"{Path.GetFileName(next)} merges a missing dictionary: {source}");
                pending.Push(merged);
            }
        }

        return seen;
    }

    private static IEnumerable<(XElement Element, string Kind, string Key)> References(XDocument document)
    {
        foreach (XElement element in document.Descendants())
        {
            if (element.Name.LocalName == "StaticResource" && (string?)element.Attribute("ResourceKey") is { } aliased)
            {
                yield return (element, "StaticResource", aliased);
            }

            foreach (XAttribute attribute in element.Attributes())
            {
                foreach (Match match in Reference.Matches(attribute.Value))
                {
                    yield return (element, match.Groups[1].Value, match.Groups[2].Value);
                }
            }
        }
    }

    internal static XElement? State(XElement template, string name) =>
        template.Descendants(Xaml + "VisualState").FirstOrDefault(s => (string?)s.Attribute(X + "Name") == name);

    internal static List<(string Target, string Value)> Setters(XElement? state) =>
        state is null ? [] : state.Descendants(Xaml + "Setter").Select(s => ((string?)s.Attribute("Target") ?? string.Empty, (string?)s.Attribute("Value") ?? string.Empty)).ToList();

    /// <summary>The system colour a high-contrast brush or alias names.</summary>
    private static string Target(XElement theme, string key)
    {
        XElement element = theme.Elements().Single(e => KeyOf(e) == key);
        string value = (string?)element.Attribute("Color") ?? (string?)element.Attribute("ResourceKey") ?? string.Empty;
        return Reference.Match(value) is { Success: true } match ? match.Groups[2].Value : value;
    }

    /// <summary>A colour's value; an alias is followed within its theme. Alpha is kept for compositing.</summary>
    internal static ThemeColor ColourOf(XElement theme, string key)
    {
        XElement element = theme.Elements().Single(e => KeyOf(e) == key);

        if ((string?)element.Attribute("ResourceKey") is { } alias)
        {
            return ColourOf(theme, alias);
        }

        return ColourOfHex(element.Value);
    }

    /// <summary>XAML's #rrggbb or #aarrggbb: alpha first, as a theme file's is not.</summary>
    internal static ThemeColor ColourOfHex(string text)
    {
        string hex = text.Trim().TrimStart('#');
        uint value = uint.Parse(hex.Length == 6 ? "FF" + hex : hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return new ThemeColor((byte)(value >> 16), (byte)(value >> 8), (byte)value, (byte)(value >> 24));
    }

    /// <summary>Walks up to the repository root; a guard that silently skips is worse than none.</summary>
    private static string SourcePath(params string[] parts)
    {
        string relative = Path.Join(parts);

        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            string candidate = Path.Join(directory.FullName, relative);

            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new FileNotFoundException($"Could not locate {relative} by walking up from {AppContext.BaseDirectory}");
    }
}
