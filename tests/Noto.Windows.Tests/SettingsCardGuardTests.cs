using System.Xml.Linq;
using Xunit;

namespace Noto.Windows.Tests;

/// <summary>
/// The Settings surface as Windows 11 Settings draws it (design system v2, D13 to D20), and the one selection indicator,
/// held in the source: every setting is its own card in a captioned group, the page title is larger, and a selected row
/// shows a 3 by 16 pill flush to its left edge. What a running window shows is the visual harness's, measured.
/// </summary>
public sealed class SettingsCardGuardTests
{
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static readonly string Root = Path.GetDirectoryName(Path.GetDirectoryName(SourcePath("src", "Noto.UI", "Tokens", "Tokens.xaml")))!;
    private static readonly XDocument Page = XDocument.Load(SourcePath("src", "Noto.Windows", "SettingsPage.xaml"));
    private static readonly Dictionary<string, string> Tokens = XDocument.Load(SourcePath("src", "Noto.UI", "Tokens", "Tokens.xaml")).Root!.Elements()
        .Where(e => e.Attribute(X + "Key") is not null)
        .ToDictionary(e => (string)e.Attribute(X + "Key")!, e => e.Value.Trim() is { Length: > 0 } text ? text : (string?)e.Attribute("ResourceKey") ?? string.Empty);

    [Fact]
    public void Every_settings_page_is_its_title_then_groups_each_started_by_a_caption()
    {
        XElement host = Named("SettingsScroll").Elements().Single();
        var failures = new List<string>();

        foreach (XElement page in host.Elements())
        {
            string name = (string)page.Attribute(X + "Name")!;
            var children = page.Elements().ToList();

            if (children.Count < 3 || (children.Count - 1) % 2 != 0 || (children.Count - 1) / 2 > 4)
            {
                failures.Add($"{name} has {children.Count} children: a title, then 1 to 4 pairs of caption and group");
                continue;
            }

            if ((string?)children[0].Attribute("Style") != "{StaticResource SettingsPageTitleStyle}" || (string?)children[0].Attribute("AutomationProperties.HeadingLevel") != "Level2")
            {
                failures.Add($"{name} does not start with its title");
            }

            for (int i = 1; i < children.Count; i += 2)
            {
                XElement caption = children[i];
                XElement group = children[i + 1];

                if (caption.Name.LocalName != "TextBlock" || (string?)caption.Attribute("Style") != "{StaticResource SettingsGroupCaptionStyle}"
                    || (string?)caption.Attribute("AutomationProperties.HeadingLevel") != "Level3" || string.IsNullOrWhiteSpace((string?)caption.Attribute("Text")))
                {
                    failures.Add($"{name}: child {i} is not a caption");
                }

                if (group.Name.LocalName != "StackPanel" || (string?)group.Attribute("Style") != "{StaticResource SettingsCardGroupStyle}" || !group.Elements().Any())
                {
                    failures.Add($"{name}: child {i + 1} is not a group of cards after its caption");
                }
            }

            var captions = children.Where(c => (string?)c.Attribute("Style") == "{StaticResource SettingsGroupCaptionStyle}").Select(c => (string?)c.Attribute("Text")).ToList();
            Assert.Equal(captions.Count, captions.Distinct().Count());
        }

        Assert.True(failures.Count == 0, string.Join("; ", failures));
    }

    [Fact]
    public void Every_setting_is_its_own_card_and_the_old_one_box_group_is_gone_from_the_pages()
    {
        // The row is the card: the card fill, the Medium radius (D17) and the card padding, from tokens; the group has no
        // fill, border or padding and spaces its cards by the card gap. No page holds a Border of the old group style.
        XElement row = Style("SettingRowStyle");
        Assert.Equal("{ThemeResource SurfaceCardBrush}", Setter(row, "Background"));
        Assert.Equal("{StaticResource RadiusMedium}", Setter(row, "CornerRadius"));
        Assert.Equal("{StaticResource SettingCardPadding}", Setter(row, "Padding"));
        Assert.Equal("{ThemeResource BorderSubtleBrush}", Setter(row, "BorderBrush")); // the edge high contrast shows

        Assert.Equal("4", Tokens["GapCard"]);
        Assert.Equal("12", Tokens["RadiusMedium"]);
        Assert.Equal("16,12,16,12", Tokens["SettingCardPadding"]);

        XElement group = Style("SettingsCardGroupStyle");
        Assert.Equal("StackPanel", (string?)group.Attribute("TargetType"));
        Assert.Equal("{StaticResource GapCard}", Setter(group, "Spacing"));
        Assert.Equal(["Spacing"], group.Elements(Xaml + "Setter").Select(s => (string?)s.Attribute("Property")));

        Assert.DoesNotContain(Page.Descendants(), e => ((string?)e.Attribute("Style"))?.Contains("SettingsGroupStyle", StringComparison.Ordinal) == true);
        Assert.DoesNotContain(Page.Descendants(Xaml + "Border"), _ => true);
        Assert.All(Page.Descendants(Xaml + "Grid").Where(g => (string?)g.Attribute("Style") == "{StaticResource SettingRowStyle}"), g =>
        {
            Assert.Equal("StackPanel", g.Parent!.Name.LocalName);
            Assert.Equal("{StaticResource SettingsCardGroupStyle}", (string?)g.Parent.Attribute("Style"));
        });
    }

    [Fact]
    public void The_page_title_is_28_over_38_bold_the_caption_is_14_semibold_and_the_drawers_title_is_its_own()
    {
        Assert.Equal("28", Tokens["FontSizePageTitle"]);
        Assert.Equal("38", Tokens["LineHeightPageTitle"]);

        XElement title = Style("SettingsPageTitleStyle");
        Assert.Equal("{StaticResource FontSizePageTitle}", DesignSystemGuardTests.EffectiveSetter("SettingsPageTitleStyle", "FontSize"));
        Assert.Equal("{StaticResource LineHeightPageTitle}", DesignSystemGuardTests.EffectiveSetter("SettingsPageTitleStyle", "LineHeight"));
        Assert.Equal("{StaticResource FontWeightTitle}", DesignSystemGuardTests.EffectiveSetter("SettingsPageTitleStyle", "FontWeight"));
        Assert.Equal("Left", Setter(title, "HorizontalAlignment"));

        XElement caption = Style("SettingsGroupCaptionStyle");
        Assert.Equal("{StaticResource FontSizeBody}", DesignSystemGuardTests.EffectiveSetter("SettingsGroupCaptionStyle", "FontSize"));
        Assert.Equal("{StaticResource FontWeightEmphasis}", DesignSystemGuardTests.EffectiveSetter("SettingsGroupCaptionStyle", "FontWeight"));
        Assert.Equal("{ThemeResource TextSecondaryBrush}", DesignSystemGuardTests.EffectiveSetter("SettingsGroupCaptionStyle", "Foreground")); // quiet: the settings under it are what is read
        Assert.Equal("{StaticResource SettingsGroupCaptionMargin}", Setter(caption, "Margin"));
        Assert.Equal("0,24,0,12", Tokens["SettingsGroupCaptionMargin"]); // 24 above, 12 over its first card

        // The drawer's title is not the Settings page's.
        Assert.Equal("{StaticResource FontSizeHeading}", DesignSystemGuardTests.EffectiveSetter("SurfaceTitleStyle", "FontSize"));
    }

    [Fact]
    public void A_settings_name_and_description_stop_at_the_reading_width_so_they_never_run_under_the_control()
    {
        Assert.Equal("ReadingWidth", Tokens["SettingTextMaxWidth"]);
        Assert.Equal("440", Tokens["ReadingWidth"]);

        foreach (string key in new[] { "SettingLabelStyle", "SettingDescriptionStyle" })
        {
            Assert.Equal("{StaticResource SettingTextMaxWidth}", Setter(Style(key), "MaxWidth"));
            Assert.Equal("Left", Setter(Style(key), "HorizontalAlignment")); // a stretched, capped block would be centred
            Assert.Equal("Wrap", Setter(Style(key), "TextWrapping"));
        }
    }

    [Fact]
    public void The_selection_indicator_is_one_3_by_16_pill_flush_left_in_every_selected_row_template()
    {
        // D18: one geometry everywhere, from the four tokens; no template draws its own.
        Assert.Equal("3", Tokens["SelectionIndicatorWidth"]);
        Assert.Equal("16", Tokens["SelectionIndicatorHeight"]);
        Assert.Equal("0", Tokens["SelectionIndicatorMargin"]); // flush: no inset
        Assert.Equal("1.5", Tokens["RadiusIndicator"]); // half the width: round ends

        var pills = Directory.EnumerateFiles(Root, "*.xaml", SearchOption.AllDirectories)
            .Concat(Directory.EnumerateFiles(Path.Join(Path.GetDirectoryName(Root)!, "Noto.Windows"), "*.xaml"))
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal) && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .SelectMany(f => XDocument.Load(f).Descendants(Xaml + "Border").Where(b => ((string?)b.Attribute(X + "Name"))?.Contains("SelectionIndicator", StringComparison.Ordinal) == true).Select(b => (File: Path.GetFileName(f), Pill: b)))
            .ToList();

        // The one list-row template carries it (the drawer's folder rows, the Settings pages list); a note's card shows selection by its edge.
        Assert.Equal(["ListRow.xaml"], pills.Select(p => p.File));
        XElement pill = pills.Single().Pill;
        Assert.Equal("{StaticResource SelectionIndicatorMargin}", (string?)pill.Attribute("Margin"));
        Assert.Equal("{StaticResource SelectionIndicatorWidth}", (string?)pill.Attribute("Width"));
        Assert.Equal("{StaticResource SelectionIndicatorHeight}", (string?)pill.Attribute("Height"));
        Assert.Equal("{StaticResource RadiusIndicator}", (string?)pill.Attribute("CornerRadius"));
        Assert.Equal("{ThemeResource SelectionIndicatorBrush}", (string?)pill.Attribute("Background"));
        Assert.Equal("Left", (string?)pill.Attribute("HorizontalAlignment"));
        Assert.Equal("Center", (string?)pill.Attribute("VerticalAlignment"));
        Assert.Equal("0", (string?)pill.Attribute("Opacity"));

        // Drawn after the focus ring, so a selected row with keyboard focus keeps its pill at the edge.
        var layers = pill.Parent!.Elements().Select(e => (string?)e.Attribute(X + "Name")).ToList();
        Assert.True(layers.IndexOf("SelectionIndicator") > layers.IndexOf("FocusRing"), "The pill must be drawn over the focus ring");

        foreach (string state in new[] { "Selected", "PointerOverSelected", "PressedSelected" })
        {
            var setters = pill.Ancestors(Xaml + "ControlTemplate").Single().Descendants(Xaml + "VisualState").Single(s => (string?)s.Attribute(X + "Name") == state)
                .Descendants(Xaml + "Setter").Select(s => ((string?)s.Attribute("Target"), (string?)s.Attribute("Value"))).ToList();
            Assert.Contains(("SelectionIndicator.Opacity", "1"), setters);
        }
    }

    [Fact]
    public void A_page_in_the_Settings_list_is_a_36_tall_folder_row_four_apart()
    {
        XElement nav = Style("SettingsNavRowStyle");
        Assert.Equal("{StaticResource FolderRowStyle}", (string?)nav.Attribute("BasedOn"));
        Assert.Equal("{StaticResource SettingsNavRowMargin}", Setter(nav, "Margin"));
        Assert.Equal("0,0,0,4", Tokens["SettingsNavRowMargin"]);

        // 8 + 20 + 8: the padding around a body line is the nav row's 36. Its own: a folder's row holds two lines and a tile.
        XElement folder = XDocument.Load(Path.Join(Root, "Styles", "FolderRow.xaml")).Descendants(Xaml + "Style").Single(s => (string?)s.Attribute(X + "Key") == "FolderRowStyle");
        Assert.Equal("{StaticResource SettingsNavRowPadding}", Setter(nav, "Padding"));
        Assert.Equal("{StaticResource FontSizeBody}", Setter(folder, "FontSize"));
        Assert.Equal("12,8,12,8", Tokens["SettingsNavRowPadding"]);
        Assert.Equal("20", Tokens["LineHeightBody"]);
        Assert.Equal("14", Tokens["FontSizeBody"]);
    }

    private static XElement Named(string name) => Page.Descendants().Single(e => (string?)e.Attribute(X + "Name") == name);

    private static XElement Style(string key) =>
        XDocument.Load(Path.Join(Root, "Styles", "Settings.xaml")).Descendants(Xaml + "Style").Single(s => (string?)s.Attribute(X + "Key") == key);

    private static string? Setter(XElement style, string property) =>
        (string?)style.Elements(Xaml + "Setter").SingleOrDefault(s => (string?)s.Attribute("Property") == property)?.Attribute("Value");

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
