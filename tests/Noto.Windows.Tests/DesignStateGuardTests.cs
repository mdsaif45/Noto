using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Noto.Core.Themes;
using Xunit;
using static Noto.Windows.Tests.DesignSystemGuardTests;

namespace Noto.Windows.Tests;

/// <summary>
/// Design system v2, slice V3 (button roles): the states of every button template, held by the build
/// (delivery section 3.3). The XAML is read as XML and the colours are measured from the dictionaries with
/// <see cref="ThemeColor.Contrast"/>; nothing here runs the app.
/// </summary>
public sealed class DesignStateGuardTests
{
    private static readonly string[] LightAndDark = ["Light", "Dark"];
    private static readonly string[] BehindATransparentButton = ["SurfaceSidebarBrush", "SurfaceCardBrush", "SurfaceWindowBrush"];
    private static readonly string[] HoverStates = ["PointerOver", "Pressed"];
    private static readonly string[] DisabledStates = ["Disabled", "CheckedDisabled"];
    private static readonly string[] StateBlocks = ["Normal", "PointerOver", "Pressed", "Disabled", "Checked", "CheckedPointerOver", "CheckedPressed", "CheckedDisabled"];
    private static readonly string[] RoleStyles = ["PrimaryButtonStyle", "SecondaryButtonStyle", "SubtleButtonStyle", "DestructiveButtonStyle", "IconButtonStyle", "HeaderToggleButtonStyle"];

    private static XElement Buttons => Load(Path.Join(DesignSystem, "Styles", "Buttons.xaml")).Root!;

    private static IEnumerable<XElement> Templates => Buttons.Elements(Xaml + "ControlTemplate");

    private static XElement Style(string key) => Buttons.Elements(Xaml + "Style").Single(s => KeyOf(s) == key);

    /// <summary>A style's setter value, following <c>BasedOn</c> to the style that sets it.</summary>
    private static string? Effective(XElement style, string property)
    {
        for (XElement? at = style; at is not null;)
        {
            if (at.Elements(Xaml + "Setter").FirstOrDefault(s => (string?)s.Attribute("Property") == property) is { } setter)
            {
                return (string?)setter.Attribute("Value");
            }

            string? basedOn = (string?)at.Attribute("BasedOn");
            at = basedOn is null ? null : Style(Reference.Match(basedOn).Groups[2].Value);
        }

        return null;
    }

    private static XElement TemplateOf(string styleKey) =>
        Templates.Single(t => KeyOf(t) == Reference.Match(Effective(Style(styleKey), "Template")!).Groups[2].Value);

    private static string Key(string? value) => Reference.Match(value ?? string.Empty) is { Success: true } m ? m.Groups[2].Value : value ?? string.Empty;

    /// <summary>What a brush key draws in a theme: aliases followed to a literal brush. Null for Transparent.</summary>
    private static ThemeColor? Colour(string theme, string value)
    {
        if (value is "Transparent")
        {
            return null;
        }

        string key = Key(value);
        XElement dictionary = ThemeDictionary(theme);

        for (int depth = 0; depth < 8; depth++)
        {
            XElement element = dictionary.Elements().SingleOrDefault(e => KeyOf(e) == key) ?? throw new InvalidOperationException($"{theme} has no {key}");

            if ((string?)element.Attribute("ResourceKey") is { } alias)
            {
                key = alias;
                continue;
            }

            string hex = (string?)element.Attribute("Color") ?? element.Value;
            string digits = hex.Trim().TrimStart('#');
            uint argb = uint.Parse(digits.Length == 6 ? "FF" + digits : digits, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            return new ThemeColor((byte)(argb >> 16), (byte)(argb >> 8), (byte)argb, (byte)(argb >> 24));
        }

        throw new InvalidOperationException($"{theme} {key} does not resolve");
    }

    private static string? SetterValue(XElement template, string state, string target) =>
        Setters(State(template, state)).Where(s => s.Target == target).Select(s => s.Value).FirstOrDefault();

    [Fact]
    public void Hover_and_pressed_differ_from_rest_by_at_least_1_08_or_change_ink_or_border()
    {
        // BTN-3 would have been caught here: Dark's hover was the rest fill. Each role's rest is its style's Background, Foreground
        // and BorderBrush; a state is read from the template the role uses, and colours are compared as they resolve in the theme
        // (a different key for the same colour is no change). A transparent role rests on the surface it sits on, so it is measured
        // on the sidebar, the card and the window.
        var failures = new List<string>();

        foreach (string role in RoleStyles)
        {
            XElement style = Style(role);
            XElement template = TemplateOf(role);
            string restFill = Effective(style, "Background")!, restInk = Effective(style, "Foreground")!, restBorder = Effective(style, "BorderBrush") ?? "Transparent";
            string[] checkedStates = State(template, "Checked") is null ? [] : ["Checked", "CheckedPointerOver", "CheckedPressed"];

            foreach (string state in HoverStates.Concat(checkedStates))
            {
                string? fill = SetterValue(template, state, "Root.Background"), ink = SetterValue(template, state, "Content.Foreground"), border = SetterValue(template, state, "Root.BorderBrush");

                foreach (string theme in LightAndDark)
                {
                    bool inkChanges = ink is not null && Colour(theme, ink) != Colour(theme, restInk);
                    bool borderChanges = border is not null && Colour(theme, border) != Colour(theme, restBorder);

                    foreach (string behind in restFill is "Transparent" ? BehindATransparentButton : ["SurfaceCardBrush"])
                    {
                        ThemeColor under = Colour(theme, behind)!.Value;
                        ThemeColor rest = Colour(theme, restFill)?.Over(under) ?? under;
                        ThemeColor now = fill is null ? rest : Colour(theme, fill)?.Over(under) ?? under;
                        double ratio = ThemeColor.Contrast(now, rest);

                        if (ratio < 1.08 && !inkChanges && !borderChanges)
                        {
                            failures.Add($"{role} {state} {theme} on {behind}: fill step {ratio:F3}, no ink or border change");
                        }
                    }
                }
            }
        }

        Assert.True(failures.Count == 0, string.Join("; ", failures));
    }

    [Fact]
    public void Disabled_changes_ink_only_and_keeps_shape()
    {
        // BTN-1 and the reference: a disabled button is the button it was, with dimmer text. A neutral role sets its ink and nothing
        // else. A filled role, whose label would not read on its fill, takes the disabled fill and the hairline of a Secondary button
        // (never a text colour as a border, which grew an outline). No state sets a size, a thickness, a radius or an opacity.
        var failures = new List<string>();

        foreach (XElement template in Templates)
        {
            string name = KeyOf(template)!;
            bool filled = name is "PrimaryButtonTemplate" or "DestructiveButtonTemplate" or "NewButtonTemplate";

            foreach (string state in DisabledStates.Where(s => State(template, s) is not null))
            {
                var setters = Setters(State(template, state));
                string[] allowed = filled ? ["Root.Background", "Root.BorderBrush", "Content.Foreground"] : state == "CheckedDisabled" ? ["Root.Background", "Content.Foreground"] : ["Content.Foreground"];

                // The New button's sunrise is what says "press me", so a disabled one does not show it.
                allowed = name == "NewButtonTemplate" ? [.. allowed, "Disc.Visibility"] : allowed;

                failures.AddRange(setters.Where(s => !allowed.Contains(s.Target)).Select(s => $"{name} {state} sets {s.Target}"));
                if (setters.Count(s => s.Target == "Content.Foreground" && s.Value == "{ThemeResource TextDisabledBrush}") != 1)
                {
                    failures.Add($"{name} {state} does not dim its ink to TextDisabled");
                }

                if (setters.FirstOrDefault(s => s.Target == "Root.BorderBrush") is { Value: { } border } && (!filled || border != "{ThemeResource BorderSubtleBrush}"))
                {
                    failures.Add($"{name} {state} sets a border to {border}");
                }

                if (setters.FirstOrDefault(s => s.Target == "Root.Background") is { Value: { } fill }
                    && fill != (filled ? "{ThemeResource SurfaceControlDisabledBrush}" : "{ThemeResource InteractionSelectedBrush}"))
                {
                    failures.Add($"{name} {state} fills with {fill}");
                }
            }
        }

        Assert.True(failures.Count == 0, string.Join("; ", failures));
    }

    [Fact]
    public void Every_state_template_has_the_six_states_and_one_ring()
    {
        // Rest, hover, pressed, disabled and keyboard focus, and selected for a toggle: six. One ring, two-tone from the BorderFocus
        // brushes, drawn in Focused and in no other state (a click leaves none, PointerFocused is empty), never animated.
        var failures = new List<string>();
        Assert.NotEmpty(Templates);

        foreach (XElement template in Templates)
        {
            string name = KeyOf(template)!;
            bool toggle = (string?)template.Attribute("TargetType") == "ToggleButton";
            string[] states = ["Normal", "PointerOver", "Pressed", "Disabled", "Unfocused", "Focused", "PointerFocused"];
            string[] selected = ["Checked", "CheckedPointerOver", "CheckedPressed", "CheckedDisabled"];

            failures.AddRange(states.Concat(toggle ? selected : []).Where(s => State(template, s) is null).Select(s => $"{name} has no {s} state"));

            var rings = template.Descendants().Where(e => (string?)e.Attribute(X + "Name") == "FocusRing").ToList();
            if (rings.Count != 1)
            {
                failures.Add($"{name} has {rings.Count} FocusRing elements");
                continue;
            }

            XElement ring = rings[0];
            if ((string?)ring.Attribute("BorderBrush") != "{ThemeResource BorderFocusBrush}"
                || !ring.Elements(Xaml + "Border").Any(i => (string?)i.Attribute("BorderBrush") == "{ThemeResource BorderFocusInnerBrush}")
                || (string?)ring.Attribute("Opacity") != "0")
            {
                failures.Add($"{name}: the ring is not the two-tone BorderFocus ring at rest invisible");
            }

            foreach (XElement state in template.Descendants(Xaml + "VisualState"))
            {
                string stateName = (string)state.Attribute(X + "Name")!;
                bool drawsRing = Setters(state).Any(s => s.Target.StartsWith("FocusRing", StringComparison.Ordinal));
                if (drawsRing != (stateName == "Focused") || (stateName == "PointerFocused" && Setters(state).Count > 0))
                {
                    failures.Add($"{name} {stateName} ring={drawsRing}");
                }
            }

            if (template.Descendants().Any(e => e.Name.LocalName.EndsWith("Transition", StringComparison.Ordinal) && e.Ancestors().Any(a => (string?)a.Attribute(X + "Name") == "FocusRing")))
            {
                failures.Add($"{name}: the ring is animated");
            }
        }

        Assert.True(failures.Count == 0, string.Join("; ", failures));
    }

    [Fact]
    public void Transitions_use_motion_tokens_only()
    {
        // delivery 3.3: a state's change is a colour fade over a motion token, and nothing moves. Every transition or animation in the
        // styles and the views is a BrushTransition on a background (or a colour or opacity animation), its Duration a Motion*Duration
        // token whose value is WinUI's Faster (83 ms) or Fast (167 ms), the numbers Tokens.xaml documents; no storyboard, no
        // translation in a style, no layout animation. (A view's static RenderTransform, the editor's scroll-follow marks, is not an
        // animation; nor is a rotation at a token's angle with no name to move it by, the empty state's tilted cards.)
        string tokens = File.ReadAllText(Path.Join(DesignSystem, "Tokens", "Tokens.xaml"));
        var durations = Load(Path.Join(DesignSystem, "Tokens", "Tokens.xaml")).Descendants(X + "String")
            .Where(e => Regex.IsMatch(KeyOf(e) ?? string.Empty, @"^Motion\w+Duration$"))
            .ToDictionary(e => KeyOf(e)!, e => e.Value);
        Assert.Equal("0:0:0.083", durations["MotionStateDuration"]);
        Assert.Contains("ControlFasterAnimationDuration", tokens, StringComparison.Ordinal);

        string[] allowed = ["BrushTransition", "ColorAnimation", "ScalarTransition"];
        var files = Directory.EnumerateFiles(Path.Join(DesignSystem, "Styles"), "*.xaml").Concat(Directory.EnumerateFiles(Path.GetDirectoryName(MainWindowPath)!, "*.xaml"))
            // The scroll bar's thumb widens and fades by the framework's own states (#328): its values are held by its own tests.
            .Where(f => Path.GetFileName(f) != "ScrollBar.xaml");
        var failures = new List<string>();
        int transitions = 0;

        foreach (string file in files)
        {
            foreach (XElement e in Load(file).Descendants())
            {
                string element = e.Name.LocalName;

                if (element == "RotateTransform" && e.Attribute(X + "Name") is null && Key((string?)e.Attribute("Angle") ?? string.Empty).Length > 0)
                {
                    continue;
                }

                bool animated = element.EndsWith("Transition", StringComparison.Ordinal) || element.EndsWith("Animation", StringComparison.Ordinal)
                    || element is "Storyboard" || (file.StartsWith(Path.Join(DesignSystem, "Styles"), StringComparison.Ordinal) && element is "TranslateTransform" or "CompositeTransform" or "RotateTransform" or "ScaleTransform");
                bool property = element.Contains('.', StringComparison.Ordinal) && element.Split('.')[1].EndsWith("Transition", StringComparison.Ordinal);

                if (property && element.Split('.')[1] is not ("BackgroundTransition" or "OpacityTransition"))
                {
                    failures.Add($"{Path.GetFileName(file)}: {element} animates something that is not a brush or an opacity");
                }

                if (!animated || property)
                {
                    continue;
                }

                transitions++;
                string duration = (string?)e.Attribute("Duration") ?? string.Empty;
                string key = Key(duration);

                if (!allowed.Contains(element))
                {
                    failures.Add($"{Path.GetFileName(file)}: {element} is not a brush, colour or opacity transition");
                }
                else if (!durations.TryGetValue(key, out string? value) || TimeSpan.Parse(value, CultureInfo.InvariantCulture).TotalMilliseconds is not (83 or 167))
                {
                    failures.Add($"{Path.GetFileName(file)}: {element} Duration=\"{duration}\" is not a Motion duration token of 83 or 167 ms");
                }
            }
        }

        Assert.True(transitions >= 4, "The button templates carry their 83 ms fades");
        Assert.True(failures.Count == 0, string.Join("; ", failures));
    }

    [Fact]
    public void One_template_per_control_family()
    {
        // A template is written once and the roles that share its states share it. A XAML template cannot take its state brushes as
        // parameters, so a role whose steps belong to another colour family has its own; two templates with the same states are one
        // template written twice. So: templates are named resources (no style carries one inline), a TargetType's templates have
        // pairwise different state blocks, and the roles map to them as the file's header says.
        var failures = new List<string>();

        foreach (string file in Directory.EnumerateFiles(Path.Join(DesignSystem, "Styles"), "*.xaml"))
        {
            failures.AddRange(Load(file).Descendants(Xaml + "ControlTemplate")
                .Where(t => (string?)t.Attribute("TargetType") is "Button" or "ToggleButton")
                .Where(t => Path.GetFileName(file) != "Buttons.xaml" || KeyOf(t) is null)
                .Select(_ => $"{Path.GetFileName(file)}: a button template that is inline or outside Buttons.xaml"));
        }

        foreach (IGrouping<string?, XElement> family in Templates.GroupBy(t => (string?)t.Attribute("TargetType")))
        {
            var seen = new Dictionary<string, string>();
            foreach (XElement template in family)
            {
                string block = string.Join("|", StateBlocks
                    .Select(s => s + ":" + string.Join(",", Setters(State(template, s)).Select(x => x.Target + "=" + x.Value))));

                if (seen.TryGetValue(block, out string? first))
                {
                    failures.Add($"{KeyOf(template)} has the states of {first}: one template written twice");
                }

                seen[block] = KeyOf(template)!;
            }
        }

        Assert.Equal(["ButtonTemplate", "DestructiveButtonTemplate", "NewButtonTemplate", "PrimaryButtonTemplate", "SubtleButtonTemplate"], Templates.Where(t => (string?)t.Attribute("TargetType") == "Button").Select(KeyOf).OfType<string>().Order().ToArray());
        Assert.Equal(["ToggleButtonTemplate"], Templates.Where(t => (string?)t.Attribute("TargetType") == "ToggleButton").Select(KeyOf).OfType<string>().ToArray());

        Assert.Equal("ButtonTemplate", KeyOf(TemplateOf("SecondaryButtonStyle")));
        Assert.Equal("SubtleButtonTemplate", KeyOf(TemplateOf("SubtleButtonStyle")));
        Assert.Equal("SubtleButtonTemplate", KeyOf(TemplateOf("IconButtonStyle")));
        Assert.Equal("PrimaryButtonTemplate", KeyOf(TemplateOf("PrimaryButtonStyle")));
        Assert.Equal("DestructiveButtonTemplate", KeyOf(TemplateOf("DestructiveButtonStyle")));
        Assert.Equal("SubtleButtonTemplate", KeyOf(TemplateOf("CardIconButtonStyle")));
        Assert.Equal("NewButtonTemplate", KeyOf(TemplateOf("NewButtonStyle")));
        Assert.Equal("ToggleButtonTemplate", KeyOf(TemplateOf("HeaderToggleButtonStyle")));

        // The old names are aliases of the roles, not styles with a template of their own.
        foreach ((string alias, string role) in new[] { ("FolderPaneButtonStyle", "SecondaryButtonStyle"), ("HeaderButtonStyle", "IconButtonStyle") })
        {
            XElement style = Style(alias);
            Assert.Equal("{StaticResource " + role + "}", (string?)style.Attribute("BasedOn"));
            Assert.Empty(style.Elements());
        }

        Assert.True(failures.Count == 0, string.Join("; ", failures));
    }

    [Fact]
    public void Button_roles_take_their_size_and_shape_from_tokens()
    {
        // The redesign's sizes (phase 2). 40 tall on a surface (a MinHeight, so it grows with the text), 18px each side and no vertical
        // padding, the radius of the scale; 36 for an icon button in a header and a control in a setting's row; 32 for an icon button
        // inside a card or a toolbar. Only the fold pill, a caption line, and the icon buttons, which have a fixed Width and Height,
        // keep MinHeight 0.
        XElement secondary = Style("SecondaryButtonStyle");
        Assert.Equal("{StaticResource ControlHeight}", Effective(secondary, "MinHeight"));
        Assert.Equal("{StaticResource ButtonPadding}", Effective(secondary, "Padding"));
        Assert.Equal("{StaticResource RadiusControl}", Effective(secondary, "CornerRadius"));
        Assert.Equal("{StaticResource ControlHeightSmall}", Effective(Style("CompactButtonStyle"), "MinHeight"));
        foreach ((string icon, string size, string radius) in new[]
        {
            ("IconButtonStyle", "ControlHeightRow", "RadiusControl"), ("HeaderToggleButtonStyle", "ControlHeightRow", "RadiusControl"),
            ("CardIconButtonStyle", "ControlHeightCompact", "RadiusInner"),
        })
        {
            Assert.Equal($"{{StaticResource {size}}}", Effective(Style(icon), "Width"));
            Assert.Equal($"{{StaticResource {size}}}", Effective(Style(icon), "Height"));
            Assert.Equal($"{{StaticResource {radius}}}", Effective(Style(icon), "CornerRadius"));
        }

        Assert.Equal("{StaticResource NewButtonHeight}", Effective(Style("NewButtonStyle"), "MinHeight"));

        foreach (string role in new[] { "PrimaryButtonStyle", "DestructiveButtonStyle", "SubtleButtonStyle" })
        {
            Assert.Equal("{StaticResource ControlHeight}", Effective(Style(role), "MinHeight"));
            Assert.Equal("{StaticResource ButtonPadding}", Effective(Style(role), "Padding"));
        }

        foreach (string filled in new[] { "PrimaryButtonStyle", "DestructiveButtonStyle" })
        {
            Assert.Equal("{StaticResource FontWeightEmphasis}", Effective(Style(filled), "FontWeight"));
        }

        var zero = Buttons.Elements(Xaml + "Style").Where(s => s.Elements(Xaml + "Setter").Any(x => (string?)x.Attribute("Property") == "MinHeight" && (string?)x.Attribute("Value") == "0")).Select(KeyOf);
        Assert.Equal(["FoldPillButtonStyle", "HeaderToggleButtonStyle", "IconButtonStyle"], zero.OfType<string>().Order().ToArray());

        XElement tokens = Load(Path.Join(DesignSystem, "Tokens", "Tokens.xaml")).Root!;
        string Token(string key) => tokens.Elements().Single(e => KeyOf(e) == key) is { } e ? (string?)e.Attribute("ResourceKey") ?? e.Value : string.Empty;
        Assert.Equal("RadiusMedium", Token("RadiusControl"));
        Assert.Equal("RadiusRow", Token("RadiusInner"));
        Assert.Equal("18,0,18,0", Token("ButtonPadding"));
        Assert.Equal("40", Token("ControlHeight"));
        Assert.Equal("36", Token("ControlHeightRow"));
        Assert.Equal("48", Token("NewButtonHeight"));
        Assert.Equal("32", Token("ControlHeightCompact"));
        Assert.Equal("28", Token("ControlHeightSmall"));
    }

    [Fact]
    public void The_button_step_and_the_toggle_glyph_exist_in_every_theme_and_name_the_right_ladder()
    {
        // V3 keys: aliases, so a theme file that recolours the brush they name recolours them. Light and Dark step on the
        // control ladder, high contrast on its Highlight; an icon toggle that is on has the accent's glyph on the selected
        // fill, so Keep Noto open is seen at a glance (the redesign, phase 3), HighlightText on Highlight in high contrast.
        (string Theme, string Hover, string Pressed, string Glyph)[] expected =
        [
            ("Light", "SurfaceControlHoverBrush", "SurfaceControlPressedBrush", "AccentForegroundBrush"),
            ("Dark", "SurfaceControlHoverBrush", "SurfaceControlPressedBrush", "AccentForegroundBrush"),
            ("HighContrast", "SurfaceControlHoverBrush", "SurfaceControlPressedBrush", "InteractionSelectedTextBrush"),
        ];

        foreach ((string theme, string hover, string pressed, string glyph) in expected)
        {
            XElement dictionary = ThemeDictionary(theme);
            string Alias(string key) => (string?)dictionary.Elements(Xaml + "StaticResource").Single(e => KeyOf(e) == key).Attribute("ResourceKey") ?? string.Empty;

            Assert.Equal(hover, Alias("ButtonHoverBrush"));
            Assert.Equal(pressed, Alias("ButtonPressedBrush"));
            Assert.Equal(glyph, Alias("ControlSelectedGlyphBrush"));
        }
    }
}
