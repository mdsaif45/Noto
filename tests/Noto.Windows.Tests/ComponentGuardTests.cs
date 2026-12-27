using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;
using static Noto.Windows.Tests.DesignSystemGuardTests;

namespace Noto.Windows.Tests;

/// <summary>
/// The redesign's shared parts (docs/architecture/responsive-ui-plan.md, phase 2; ADR-011's 2026-12-26 amendment): one icon
/// list, one type ramp, one place that turns a width into a layout, and components that are presentation only. Source text
/// only; what they look like at each size is the gallery's to show (tools/Noto.Gallery).
/// </summary>
public sealed class ComponentGuardTests
{
    [Fact]
    public void A_soft_shadow_is_a_picture_the_theme_sets_the_strength_of_and_the_bar_over_text_wraps_in_a_narrow_drawer()
    {
        // The redesign's phase 3. A picture in nine parts, never a blur per card; high contrast has none, by its opacity.
        string shadow = File.ReadAllText(Path.Join(DesignSystem, "Controls", "SoftShadow.cs"));
        Assert.DoesNotContain("DropShadow", shadow, StringComparison.Ordinal);
        Assert.DoesNotContain("ThemeShadow", shadow, StringComparison.Ordinal);

        // A visual, not an Image: an Image past the card's edge makes the card as big as its shadow for Narrator.
        Assert.Contains("ElementCompositionPreview.SetElementChildVisual(this, _visual);", shadow, StringComparison.Ordinal);
        Assert.DoesNotContain("new Image", shadow, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Join(DesignSystem, "Assets", "CardShadow.png")) && File.Exists(Path.Join(DesignSystem, "Assets", "ButtonShadow.png")));
        string styles = string.Concat(Directory.GetFiles(Path.Join(DesignSystem, "Styles"), "*.xaml").Select(File.ReadAllText));
        Assert.All(
            Regex.Matches(styles, @"<\w+:SoftShadow\b[^>]*>").Select(m => m.Value),
            s => Assert.Contains("{ThemeResource ShadowOpacity}", s, StringComparison.Ordinal));

        // The formatting toolbar takes as many columns as fit (Core's rule, tested there), not a width of its own.
        string toolbar = File.ReadAllText(Path.Join(Windows, "NoteEditorHost.Toolbar.cs"));
        Assert.Contains("FormatToolbarLayout.Columns(", toolbar, StringComparison.Ordinal);
        Assert.Contains("FormatButtons.MaximumRowsOrColumns = ", toolbar, StringComparison.Ordinal);
    }

    private static readonly string Windows = Path.GetDirectoryName(MainWindowPath)!;
    private static readonly string Root = Path.GetFullPath(Path.Join(Windows, "..", ".."));
    private static readonly string Controls = Path.Join(DesignSystem, "Controls");

    /// <summary>Every source file of the application and the design system.</summary>
    private static IEnumerable<string> Sources => new[] { Windows, DesignSystem }
        .SelectMany(d => Directory.EnumerateFiles(d, "*.*", SearchOption.AllDirectories))
        .Where(f => f.EndsWith(".cs", StringComparison.Ordinal) || f.EndsWith(".xaml", StringComparison.Ordinal))
        .Where(f => !Regex.IsMatch(f, @"[\\/](bin|obj)[\\/]"));

    private static Dictionary<string, string> IconTokens => Load(Path.Join(DesignSystem, "Tokens", "Icons.xaml")).Root!
        .Elements(X + "String").ToDictionary(e => KeyOf(e)!, e => e.Value);

    // ---------------------------------------------------------------- icons

    [Fact]
    public void The_icon_list_for_code_is_the_one_for_XAML()
    {
        var code = Regex.Matches(File.ReadAllText(Path.Join(Controls, "Icons.cs")), "public const string (\\w+) = \"\\\\u([0-9A-F]{4})\";")
            .ToDictionary(m => "Icon" + m.Groups[1].Value, m => ((char)int.Parse(m.Groups[2].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture)).ToString());

        Assert.True(code.Count > 30);
        Assert.Equal(IconTokens.OrderBy(i => i.Key, StringComparer.Ordinal), code.OrderBy(i => i.Key, StringComparer.Ordinal));
    }

    [Fact]
    public void No_other_file_holds_a_glyph()
    {
        // As a character, an XML entity, a C# escape or a number: a glyph written anywhere else would not change with the list.
        string[] lists = [Path.Join(DesignSystem, "Tokens", "Icons.xaml"), Path.Join(Controls, "Icons.cs")];
        var found = Sources.Except(lists)
            .SelectMany(f => File.ReadLines(f).Select((line, i) => (File: f, Line: i + 1, Text: line)))
            .Where(l => Regex.IsMatch(l.Text, @"[\uE000-\uF8FF]|&#x[EF][0-9A-Fa-f]{3};|\\u[EF][0-8][0-9A-Fa-f]{2}|\b0x[EF][0-8][0-9A-Fa-f]{2}\b|new SymbolIcon"))
            .Select(l => $"{Path.GetFileName(l.File)}:{l.Line}")
            .ToList();

        Assert.True(found.Count == 0, "A glyph outside the icon list: " + string.Join(", ", found));
    }

    [Fact]
    public void Every_icon_in_the_list_is_used_and_every_icon_in_a_view_has_a_size_by_style()
    {
        string all = string.Join('\n', Sources.Where(f => !f.EndsWith("Icons.xaml", StringComparison.Ordinal) && !f.EndsWith("Icons.cs", StringComparison.Ordinal)).Select(File.ReadAllText));
        var unused = IconTokens.Keys.Where(k => !all.Contains("{StaticResource " + k + "}", StringComparison.Ordinal) && !Regex.IsMatch(all, $@"\bIcons\.{k["Icon".Length..]}\b")).ToList();
        Assert.True(unused.Count == 0, "In the list and drawn nowhere: " + string.Join(", ", unused));

        var unsized = Directory.EnumerateFiles(Windows, "*.xaml").SelectMany(f => Load(f).Descendants(Xaml + "FontIcon").Select(i => (File: f, Icon: i)))
            .Where(x => (string?)x.Icon.Attribute("Style") is not ("{StaticResource IconStyle}" or "{StaticResource IconSmallStyle}"))
            .Select(x => $"{Path.GetFileName(x.File)}: {(string?)x.Icon.Attribute("Glyph")}").ToList();
        Assert.True(unsized.Count == 0, "An icon without one of the icon styles: " + string.Join(", ", unsized));
    }

    // ---------------------------------------------------------------- type

    [Fact]
    public void Every_text_style_is_a_step_of_the_ramp()
    {
        var ramp = Load(Path.Join(DesignSystem, "Styles", "Typography.xaml")).Descendants(Xaml + "Style").ToList();
        Assert.All(ramp, s => Assert.DoesNotContain(s.Elements(Xaml + "Setter"), x => (string?)x.Attribute("Property") == "Foreground"));
        Assert.All(ramp, s => Assert.DoesNotContain(s.Elements(Xaml + "Setter"), x => (string?)x.Attribute("Property") is "Height" or "MaxHeight"));

        var stray = Directory.EnumerateFiles(Path.Join(DesignSystem, "Styles"), "*.xaml").Where(f => Path.GetFileName(f) != "Typography.xaml")
            .SelectMany(f => Load(f).Descendants(Xaml + "Style"))
            .Where(s => (string?)s.Attribute("TargetType") == "TextBlock")
            .Where(s => s.Attribute("BasedOn") is null || s.Elements(Xaml + "Setter").Any(x => (string?)x.Attribute("Property") is "FontSize" or "LineHeight" or "FontFamily"))
            .Select(KeyOf).ToList();
        Assert.True(stray.Count == 0, "A text style that chooses its own size: " + string.Join(", ", stray));
    }

    [Theory]
    [InlineData("TypeDisplayStyle", 28, 38)]
    [InlineData("TypeTitleLargeStyle", 26, 34)]
    [InlineData("TypeTitleStyle", 20, 26)]
    [InlineData("TypeRowTitleStyle", 15, 21)]
    [InlineData("TypeBodyStyle", 14, 20)]
    [InlineData("TypeSecondaryStyle", 13, 18)]
    [InlineData("TypeCaptionStyle", 12, 16)]
    public void The_ramp_is_the_designs(string style, int size, int line)
    {
        var tokens = Load(Path.Join(DesignSystem, "Tokens", "Tokens.xaml")).Root!.Elements().Where(e => KeyOf(e) is not null).ToDictionary(e => KeyOf(e)!, e => e.Value);
        string Value(string property) => tokens[Reference.Match(EffectiveSetter(style, property)!).Groups[2].Value];
        Assert.Equal((size, line), (int.Parse(Value("FontSize"), CultureInfo.InvariantCulture), int.Parse(Value("LineHeight"), CultureInfo.InvariantCulture)));
    }

    // ---------------------------------------------------------------- layout

    [Fact]
    public void Only_the_adaptive_host_turns_a_width_into_a_layout()
    {
        // The plan's rule: one vocabulary for small and large. A second reader of the rule would drift from the first.
        var readers = Sources.Where(f => File.ReadAllText(f).Contains("LayoutRules.", StringComparison.Ordinal)).Select(f => Path.GetFileName(f)!).ToList();
        Assert.Equal(["AdaptiveHost.cs"], readers);
        Assert.DoesNotContain(Sources.Where(f => f.EndsWith(".xaml", StringComparison.Ordinal)), f => File.ReadAllText(f).Contains("AdaptiveTrigger", StringComparison.Ordinal));
    }

    // ---------------------------------------------------------------- components

    [Fact]
    public void The_shared_components_are_presentation_only()
    {
        // ADR-011's amendment: a component knows its size, its slots and its states, never what is in them.
        var usings = Directory.EnumerateFiles(DesignSystem, "*.cs", SearchOption.AllDirectories).Where(f => !Regex.IsMatch(f, @"[\\/](bin|obj)[\\/]"))
            .SelectMany(f => Regex.Matches(File.ReadAllText(f), @"^using (?:static )?([\w.]+);", RegexOptions.Multiline).Select(m => (File: Path.GetFileName(f), Name: m.Groups[1].Value)))
            .Where(u => !Regex.IsMatch(u.Name, @"^(System|Microsoft\.UI|Windows)(\.|$)") && u.Name is not "Noto.UI.Layout")
            .Select(u => $"{u.File}: {u.Name}").ToList();
        Assert.True(usings.Count == 0, "Noto.UI reaches past presentation: " + string.Join(", ", usings));
    }

    [Fact]
    public void A_component_is_drawn_by_a_style_in_the_applications_resources()
    {
        // Not by a default style: the framework loads that from a second copy of the dictionaries, whose brushes a theme file
        // (ThemeColors) never reaches.
        var styled = Load(Path.Join(DesignSystem, "Styles", "Components.xaml")).Descendants(Xaml + "Style").Where(s => s.Attribute(X + "Key") is null).Select(s => ((string)s.Attribute("TargetType")!)["ui:".Length..]).Order().ToArray();
        Assert.Equal(["Card", "ColorSwatch", "EmptyState", "KeyCap", "KeyCaps", "Notice", "PaneRow", "SearchField", "SegmentedChoice", "SettingRow", "SettingsGroup", "SurfaceHeader", "Toast"], styled);
        Assert.DoesNotContain(Directory.EnumerateFiles(Controls, "*.cs"), f => File.ReadAllText(f).Contains("DefaultStyleKey", StringComparison.Ordinal));
    }

    [Fact]
    public void A_notice_is_its_text_announced_at_once_when_something_failed_and_politely_otherwise()
    {
        string notice = File.ReadAllText(Path.Join(Controls, "Notice.cs"));
        Assert.Contains("AutomationProperties.SetLiveSetting(this, error ? AutomationLiveSetting.Assertive : AutomationLiveSetting.Polite);", notice, StringComparison.Ordinal);
        Assert.Contains("RaiseAutomationEvent(AutomationEvents.LiveRegionChanged)", notice, StringComparison.Ordinal);
        Assert.Contains("protected override string GetNameCore() => ((Notice)Owner).Text;", notice, StringComparison.Ordinal);

        // A fixed name would hide the message, and a failure is never told by its colour alone: it has an icon.
        Assert.DoesNotContain(Directory.EnumerateFiles(Windows, "*.xaml").SelectMany(f => Load(f).Descendants(XName.Get("Notice", "using:Noto.UI.Controls"))), n => n.Attribute("AutomationProperties.Name") is not null || n.Attribute("Severity") is null);
        Assert.Contains("<Setter Target=\"Mark.Visibility\" Value=\"Visible\" />", File.ReadAllText(Path.Join(DesignSystem, "Styles", "Components.xaml")), StringComparison.Ordinal);
    }

    [Fact]
    public void The_gallery_shows_every_component_and_role_and_is_never_shipped()
    {
        string page = File.ReadAllText(Path.Join(Root, "tools", "Noto.Gallery", "GalleryPage.xaml"));
        foreach (string part in new[] { "SurfaceHeader", "ActionBar", "Notice", "EmptyState", "SettingRow", "SettingsGroup", "SegmentedChoice", "PaneRow", "SearchField", "DialogButtons", "AdaptiveHost", "KeyCaps" })
        {
            Assert.Contains("<ui:" + part, page, StringComparison.Ordinal);
        }

        foreach (string role in new[] { "NewButtonStyle", "PrimaryButtonStyle", "SecondaryButtonStyle", "SubtleButtonStyle", "DestructiveButtonStyle", "IconButtonStyle", "CardIconButtonStyle", "HeaderToggleButtonStyle", "SettingButtonStyle", "SettingKeysButtonStyle" })
        {
            Assert.Contains("{StaticResource " + role + "}", page, StringComparison.Ordinal);
        }

        Assert.Contains("<MenuFlyoutPresenter ", page, StringComparison.Ordinal);
        Assert.Contains("{StaticResource MenuItemDangerStyle}", page, StringComparison.Ordinal);

        Assert.DoesNotContain("Gallery", File.ReadAllText(Path.Join(Root, "tools", "packaging", "New-Release.ps1")), StringComparison.Ordinal);
        Assert.DoesNotContain("Gallery", File.ReadAllText(Path.Join(Windows, "Noto.Windows.csproj")), StringComparison.Ordinal);
    }
}
