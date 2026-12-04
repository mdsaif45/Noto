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
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";
    private static readonly string[] Themes = ["Light", "Dark", "HighContrast"];
    private static readonly string[] LightAndDark = ["Light", "Dark"];
    private static readonly string[] SelectedStates = ["Selected", "PointerOverSelected", "PressedSelected"];

    private static readonly string DesignSystem = Path.GetDirectoryName(Path.GetDirectoryName(SourcePath("src", "Noto.UI", "Themes", "Generic.xaml")))!;
    private static readonly string MainWindowPath = SourcePath("src", "Noto.Windows", "MainWindow.xaml");
    private static readonly string AppPath = SourcePath("src", "Noto.Windows", "App.xaml.cs");

    // Every view: the window and the surfaces it hosts (Slice 1 adds Settings). App.xaml only merges the system.
    private static readonly string[] Views = Directory.EnumerateFiles(Path.GetDirectoryName(MainWindowPath)!, "*.xaml")
        .Where(f => !f.EndsWith("App.xaml", StringComparison.OrdinalIgnoreCase))
        .ToArray();

    // The OS supplies these to every dictionary: high contrast's palette and the user's accent.
    private static readonly Regex SystemKey = new(@"^System(Color\w+Color|AccentColor((Light|Dark)[123])?)$");

    private static readonly Regex Reference = new(@"\{(StaticResource|ThemeResource)\s+(?:ResourceKey=)?(\w+)\s*\}");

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
        // user's own palette and the selection pill is the user's accent, so neither is Noto's to measure. Disabled
        // text is exempt by definition.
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

        // Nothing in high contrast is a colour Noto chose.
        Assert.Empty(hc.Elements(Xaml + "Color"));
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
                ThemeColor hovered = veil.Over(fill);

                foreach (string text in texts)
                {
                    foreach ((string name, ThemeColor back) in new[] { ("fill", fill), ("fill under the veil", hovered) })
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
            var texts = view.Descendants(Xaml + "TextBlock").ToList();
            var rendered = view.Descendants("{using:Noto}MarkdownReadView").ToList();
            // The bound title, and on a folder row its note count (#147), whose style sets no colour either.
            Assert.Equal(list == "FolderList" ? 2 : 1, texts.Count(t => ((string?)t.Attribute("Text"))?.StartsWith("{x:Bind", StringComparison.Ordinal) == true)
                + rendered.Count(r => ((string?)r.Attribute("Source"))?.StartsWith("{x:Bind", StringComparison.Ordinal) == true));
            var glyphs = view.Descendants(Xaml + "FontIcon").Where(g => g.Ancestors(Xaml + "Button").FirstOrDefault() is null).ToList();
            Assert.Single(glyphs, g => (string?)g.Attribute("Glyph") == "\uE718" && (string?)g.Attribute("Visibility") == "{x:Bind PinnedMarkerVisibility}");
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
        Assert.Equal("#E1E1E1", ThemeDictionary("Light").Elements().Single(e => KeyOf(e) == "InteractionSelectedColor").Value.Trim());
        Assert.Equal("#383838", ThemeDictionary("Dark").Elements().Single(e => KeyOf(e) == "InteractionSelectedColor").Value.Trim());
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
        ];
        string[] noTextKey =
        [
            "ComboBoxBackgroundPointerOver", "ComboBoxBackgroundPressed", "ComboBoxBackgroundDisabled",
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

        // Noto restyles only the off switch's colours and text, and the on switch's fill, which takes the accent through
        // SelectionIndicator so a theme's accent shows there (#269, ADR-023 §7): the switch's shape (its outline's
        // thickness among it) stays WinUI's own in every theme.
        string[] restyled =
        [
            "ToggleSwitchContentForeground", "ToggleSwitchContentForegroundDisabled", "ToggleSwitchHeaderForeground",
            "ToggleSwitchHeaderForegroundDisabled", "ToggleSwitchFillOff", "ToggleSwitchStrokeOff", "ToggleSwitchKnobFillOff",
            "ToggleSwitchKnobFillOffPointerOver", "ToggleSwitchKnobFillOffPressed", "ToggleSwitchKnobFillOffDisabled",
            "ToggleSwitchFillOn", "ToggleSwitchFillOnPointerOver", "ToggleSwitchFillOnPressed", .. switchStates,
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
        // ADR-023 §4: one table, in Core, holds installed themes and Noto's own colours alike. The accent is the user's
        // Windows accent, not Noto's to measure (accent: false).
        foreach (string theme in LightAndDark)
        {
            XElement colours = ThemeDictionary(theme);
            var own = OwnPaletteKeys.ToDictionary(k => k.Key, k => ColourOf(colours, k.Colour));
            Assert.Equal(ThemePalette.Keys.Order(StringComparer.Ordinal), own.Keys.Order(StringComparer.Ordinal));

            var failures = ThemePalette.Measure(own, theme == "Light" ? ThemeMode.Light : ThemeMode.Dark, accent: false);
            Assert.True(failures.Count == 0, $"{theme}: " + string.Join("; ", failures.Select(f => f.Reason)));
        }
    }

    [Fact]
    public void A_light_or_dark_brush_carries_its_colour_as_a_literal_equal_to_its_colour_entry()
    {
        // ADR-023 §6 (#269): ThemeColors reads these brushes from managed code at start-up. A brush naming a colour
        // ({StaticResource XColor}) is resolved by that read in the APPLICATION's theme (Windows' app mode), not its
        // dictionary's, and the wrong colour is cached on the shared object (a Light drop-down drawn #2D2D2D, measured).
        // A literal resolves nothing. Only the accent shades are references, and they are the same in every theme.
        string[] accent = ["SelectionIndicatorBrush", "ToggleSwitchFillOnPointerOver", "ToggleSwitchFillOnPressed"];
        foreach (string theme in LightAndDark)
        {
            XElement dictionary = ThemeDictionary(theme);
            var brushes = dictionary.Elements(Xaml + "SolidColorBrush").ToList();
            Assert.True(brushes.Count > 30);
            foreach (XElement brush in brushes)
            {
                string key = KeyOf(brush)!;
                string colour = (string?)brush.Attribute("Color") ?? string.Empty;
                if (accent.Contains(key))
                {
                    Assert.Matches(@"^\{ThemeResource SystemAccentColor(Dark|Light)\d\}$", colour);
                    continue;
                }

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
    public void The_quote_and_task_mark_tokens_are_the_secondary_text_and_every_alias_a_theme_reaches_names_the_brush()
    {
        // ADR-023 §7: two new tokens in all three dictionaries; Noto's own look is unchanged by them.
        foreach (string theme in Themes)
        {
            XElement dictionary = ThemeDictionary(theme);
            foreach (string token in new[] { "TextQuote", "TaskMark" })
            {
                Assert.Single(dictionary.Elements(), e => KeyOf(e) == token + "Brush");
                Assert.Equal(theme == "HighContrast" ? "SystemColorGrayTextColor" : "TextSecondaryColor", (string?)dictionary.Elements().Single(e => KeyOf(e) == token + "Color").Attribute("ResourceKey"));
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

    /// <summary>Each palette key of ADR-023 and the Colors.xaml colour it reads in Noto's own Light and Dark.</summary>
    private static readonly (string Key, string Colour)[] OwnPaletteKeys =
    [
        ("background", "SurfaceSidebarColor"), ("card", "SurfaceCardColor"), ("code", "SurfaceCodeColor"), ("text", "TextPrimaryColor"),
        ("textSecondary", "TextSecondaryColor"), ("textDisabled", "TextDisabledColor"), ("link", "TextLinkColor"), ("quote", "TextQuoteColor"),
        ("checkmark", "TaskMarkColor"), ("danger", "TextDangerColor"), ("accent", "TextPrimaryColor"), ("border", "BorderSubtleColor"),
        ("highlight", "MarkColor"), ("highlightText", "MarkTextColor"),
        .. Enumerable.Range(1, 6).SelectMany(n => new[] { ($"note{n}.tint", $"Note{n}TintColor"), ($"note{n}.marker", $"Note{n}MarkerColor") }),
        (ThemePalette.Hover, "InteractionHoverColor"), (ThemePalette.Pressed, "InteractionPressedColor"), (ThemePalette.Selected, "InteractionSelectedColor"),
        (ThemePalette.CardHover, "SurfaceCardHoverColor"), (ThemePalette.Focus, "BorderFocusColor"), (ThemePalette.FocusInner, "BorderFocusInnerColor"),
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
    public void The_window_uses_only_the_design_systems_own_resources()
    {
        // Views consume Noto's semantic tokens and components, never WinUI's or a primitive (ADR-011), and every one it
        // names exists in the dictionary the application merges.
        var available = Closure(Path.Join(DesignSystem, "Themes", "Generic.xaml")).SelectMany(f => KeysOf(Load(f))).ToHashSet();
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
            if (InScrollBar(template))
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
    public void The_interaction_overlays_are_the_text_colour_at_8_and_14_percent_and_high_contrast_keeps_Highlight()
    {
        // A control with no fill of its own hovers as a shade of what is behind it, so a coloured card's button is not
        // a grey box (#324). The shade is the text colour, translucent; the flat greys of InteractionHover and
        // InteractionPressed, which list rows, the filled button, the pill and the ToggleSwitch aliases use, are
        // unchanged.
        foreach (string theme in LightAndDark)
        {
            var colours = ThemeDictionary(theme);
            var text = ColourOf(colours, "TextPrimaryColor");
            var hover = ColourOf(colours, "InteractionOverlayHoverColor");
            var pressed = ColourOf(colours, "InteractionOverlayPressedColor");

            Assert.Equal((text.R, text.G, text.B), (hover.R, hover.G, hover.B));
            Assert.Equal((text.R, text.G, text.B), (pressed.R, pressed.G, pressed.B));
            Assert.InRange(hover.A, 18, 22);
            Assert.InRange(pressed.A, 33, 38);
            Assert.Equal(hover, ColourOfHex(Target(colours, "InteractionOverlayHoverBrush")));
            Assert.Equal(pressed, ColourOfHex(Target(colours, "InteractionOverlayPressedBrush")));
        }

        Assert.Equal("#EAEAEA", ThemeDictionary("Light").Elements().Single(e => KeyOf(e) == "InteractionHoverColor").Value.Trim());
        Assert.Equal("#DADADA", ThemeDictionary("Light").Elements().Single(e => KeyOf(e) == "InteractionPressedColor").Value.Trim());
        Assert.Equal("#2D2D2D", ThemeDictionary("Dark").Elements().Single(e => KeyOf(e) == "InteractionHoverColor").Value.Trim());
        Assert.Equal("#333333", ThemeDictionary("Dark").Elements().Single(e => KeyOf(e) == "InteractionPressedColor").Value.Trim());

        // High contrast is the user's palette: Highlight, with HighlightText (InteractionText) on it, as hover is.
        var hc = ThemeDictionary("HighContrast");
        foreach (string role in new[] { "InteractionOverlayHover", "InteractionOverlayPressed" })
        {
            Assert.Equal("SystemColorHighlightColor", Target(hc, $"{role}Color"));
            Assert.Equal("SystemColorHighlightColor", Target(hc, $"{role}Brush"));
        }
    }

    [Fact]
    public void The_icon_glyph_keeps_3_to_1_over_the_hover_and_pressed_overlay_on_every_surface_and_note_colour()
    {
        // WCAG 1.4.11, non-text: the glyph of a hovered or pressed icon button, over the overlay, over what the button
        // is on: the window, the sidebar, the toolbar's input surface, a card in each of its fills, and each note
        // colour's tint over the card in each of its fills (the card bar's buttons).
        string[] surfaces = ["SurfaceWindowColor", "SurfaceSidebarColor", "SurfaceInputColor", "SurfaceCardColor", "SurfaceCardHoverColor", "SurfaceCardSelectedColor"];
        string[] cards = ["SurfaceCardColor", "SurfaceCardHoverColor", "SurfaceCardSelectedColor"];
        var failures = new List<string>();

        foreach (string theme in LightAndDark)
        {
            var colours = ThemeDictionary(theme);
            var glyph = ColourOf(colours, "InteractionTextColor");

            foreach (string role in new[] { "InteractionOverlayHoverColor", "InteractionOverlayPressedColor" })
            {
                var overlay = ColourOf(colours, role);

                foreach (string surface in surfaces)
                {
                    var under = ColourOf(colours, surface);
                    Check($"{theme} {role} on {surface}", overlay.Over(under));

                    if (cards.Contains(surface))
                    {
                        for (int n = 1; n <= 6; n++)
                        {
                            Check($"{theme} {role} on Note{n} over {surface}", overlay.Over(ColourOf(colours, $"Note{n}TintColor").Over(under)));
                        }
                    }
                }

                void Check(string what, ThemeColor background)
                {
                    double ratio = ThemeColor.Contrast(glyph, background);

                    if (ratio < 3)
                    {
                        failures.Add($"{what}: {ratio:F2}");
                    }
                }
            }
        }

        Assert.True(failures.Count == 0, string.Join("; ", failures));
    }

    [Fact]
    public void Hover_and_press_set_the_text_that_belongs_on_their_fill_in_every_template()
    {
        // In high contrast the hover and pressed fills are Highlight; text left as WindowText on Highlight is the
        // pairing the OS never makes. Every template sets InteractionText with the fill. A row fills with the
        // interaction fills; a card with its own (SurfaceCardHover), which high contrast also makes Highlight. A control
        // with no fill of its own (the subtle button, the header toggle) lays the InteractionOverlay roles over what it
        // is on, so it suits a coloured card; high contrast makes those Highlight too.
        var failures = new List<string>();
        var hc = ThemeDictionary("HighContrast");
        string[] rowFills = ["{ThemeResource InteractionHoverBrush}", "{ThemeResource InteractionPressedBrush}"];
        string[] overlayFills = ["{ThemeResource InteractionOverlayHoverBrush}", "{ThemeResource InteractionOverlayPressedBrush}"];
        Assert.Equal("SystemColorHighlightColor", Target(hc, "SurfaceCardHoverBrush"));

        // (The scroll bar draws no text: its thumb's hover is the scroll bar's own test.)
        foreach (XElement template in DesignSystemFiles().SelectMany(f => Load(f).Descendants(Xaml + "ControlTemplate")).Where(t => !InScrollBar(t)))
        {
            bool card = (string?)template.Attribute(X + "Key") == "NoteCardTemplate";
            bool overlay = (string?)template.Ancestors(Xaml + "Style").FirstOrDefault()?.Attribute(X + "Key") is "SubtleButtonStyle" or "HeaderToggleButtonStyle";

            foreach (string state in new[] { "PointerOver", "Pressed" })
            {
                var setters = Setters(State(template, state));
                string fill = card ? "{ThemeResource SurfaceCardHoverBrush}" : (overlay ? overlayFills : rowFills)[state == "Pressed" ? 1 : 0];

                if (!setters.Contains(("Root.Background", fill))
                    || !setters.Contains(("Content.Foreground", "{ThemeResource InteractionTextBrush}")))
                {
                    failures.Add($"{(string?)template.Attribute(X + "Key") ?? (string?)template.Attribute("TargetType")} {state}");
                }
            }
        }

        Assert.True(failures.Count == 0, string.Join("; ", failures));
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
        string[] contract = ["FolderList", "NoteList", "NoteEditor", "NoteNoticeText", "FolderNameInput", "BackButton", "PinToggle"];
        var names = Views.SelectMany(v => Load(v).Descendants())
            .SelectMany(e => new[] { (string?)e.Attribute(X + "Name"), (string?)e.Attribute("AutomationProperties.AutomationId") })
            .OfType<string>()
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
        // 4 px at rest and 8 under the pointer or while dragged (#335; Invoke-Visual case 22 measures them: at most 8), never
        // shorter than a hand can hit, and the strip it lives in holds the widened thumb and its inset.
        double rest = Token("ScrollBarThumbWidth");
        double expanded = Token("ScrollBarThumbWidthExpanded");
        Assert.Equal(4, rest);
        Assert.Equal(8, expanded);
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
                Assert.InRange(c.A, 77, 230);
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

            Assert.Equal(rest, ColourOfHex(Target(colours, "ScrollBarThumbBrush")));
            Assert.Equal(hover, ColourOfHex(Target(colours, "ScrollBarThumbHoverBrush")));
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
        Thickness page = ThicknessToken("PagePadding");
        double gap = Token("ScrollBarGapToContent");
        Assert.Equal(page.Left, page.Right);
        Assert.True(page.Right >= Token("ScrollBarThumbWidthExpanded") + 2 * gap, "The margin cannot hold the widened bar and a gap each side");
        Assert.True(gap >= 4, "At least 4 px between the bar and the content");

        // The strip the bar draws in is the widened thumb and its inset from the viewer's edge: the thumb sits in the margin,
        // and what is left of the margin is the gap to the content.
        Thickness vertical = ThicknessToken("ScrollBarVerticalThumbMargin");
        Assert.Equal(Token("ScrollBarThumbWidthExpanded") + vertical.Right, Token("ScrollBarThickness"));
        Assert.True(page.Right - Token("ScrollBarThickness") >= gap, "The strip reaches into the content");

        // The viewer reaches into the right margin by exactly that margin, and pads its content back by the same, so the
        // content ends where the page's content area ends and the bar is drawn beyond it.
        Assert.Equal(-page.Right, ThicknessToken("ScrollBleed").Right);
        Assert.Equal(page.Right, ThicknessToken("ScrollInset").Right);
        Assert.All(new[] { ThicknessToken("ScrollBleed"), ThicknessToken("ScrollInset") }, t => Assert.Equal((0d, 0d, 0d), (t.Left, t.Top, t.Bottom)));
    }

    [Fact]
    public void The_one_sided_scroll_bar_gutter_is_gone()
    {
        // Replaced by PagePadding, ScrollBleed and ScrollInset (#335): a gutter on the right alone made a page asymmetric.
        Assert.DoesNotContain(Load(Path.Join(DesignSystem, "Tokens", "Tokens.xaml")).Descendants(), e => KeyOf(e) == "ScrollBarGutter");
        Assert.DoesNotContain(Views.Concat(DesignSystemFiles()), v => File.ReadAllText(v).Contains("StaticResource ScrollBarGutter", StringComparison.Ordinal));
    }

    // ---------------------------------------------------------------- helpers

    private static IEnumerable<string> DesignSystemFiles() =>
        Directory.EnumerateFiles(DesignSystem, "*.xaml", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal));

    private static XDocument Load(string path) => XDocument.Load(path);

    private static string? KeyOf(XElement element) => (string?)element.Attribute(X + "Key");

    private static IEnumerable<string> KeysOf(XDocument document) => document.Descendants().Select(KeyOf).OfType<string>();

    private static XElement ThemeDictionary(string theme) =>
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

    private static XElement? State(XElement template, string name) =>
        template.Descendants(Xaml + "VisualState").FirstOrDefault(s => (string?)s.Attribute(X + "Name") == name);

    private static List<(string Target, string Value)> Setters(XElement? state) =>
        state is null ? [] : state.Descendants(Xaml + "Setter").Select(s => ((string?)s.Attribute("Target") ?? string.Empty, (string?)s.Attribute("Value") ?? string.Empty)).ToList();

    /// <summary>The system colour a high-contrast brush or alias names.</summary>
    private static string Target(XElement theme, string key)
    {
        XElement element = theme.Elements().Single(e => KeyOf(e) == key);
        string value = (string?)element.Attribute("Color") ?? (string?)element.Attribute("ResourceKey") ?? string.Empty;
        return Reference.Match(value) is { Success: true } match ? match.Groups[2].Value : value;
    }

    /// <summary>A colour's value; an alias is followed within its theme. Alpha is kept for compositing.</summary>
    private static ThemeColor ColourOf(XElement theme, string key)
    {
        XElement element = theme.Elements().Single(e => KeyOf(e) == key);

        if ((string?)element.Attribute("ResourceKey") is { } alias)
        {
            return ColourOf(theme, alias);
        }

        return ColourOfHex(element.Value);
    }

    /// <summary>XAML's #rrggbb or #aarrggbb: alpha first, as a theme file's is not.</summary>
    private static ThemeColor ColourOfHex(string text)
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
