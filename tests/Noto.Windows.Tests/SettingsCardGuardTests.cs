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
    private static readonly XNamespace Ui = "using:Noto.UI.Controls";

    private static readonly string Root = Path.GetDirectoryName(Path.GetDirectoryName(SourcePath("src", "Noto.UI", "Tokens", "Tokens.xaml")))!;
    private static readonly XDocument Page = XDocument.Load(SourcePath("src", "Noto.Windows", "SettingsPage.xaml"));
    private static readonly Dictionary<string, string> Tokens = XDocument.Load(SourcePath("src", "Noto.UI", "Tokens", "Tokens.xaml")).Root!.Elements()
        .Where(e => e.Attribute(X + "Key") is not null)
        .ToDictionary(e => (string)e.Attribute(X + "Key")!, e => e.Value.Trim() is { Length: > 0 } text ? text : (string?)e.Attribute("ResourceKey") ?? string.Empty);

    [Fact]
    public void Every_settings_page_is_one_to_four_captioned_groups_under_the_one_title()
    {
        // The redesign, phase 6: one title for the page shown, then each page's groups, SpaceXL apart; Appearance opens with its preview.
        XElement host = Named("SettingsPages");
        XElement title = host.Elements().First();
        Assert.Equal("SettingsPageTitle", (string?)title.Attribute(X + "Name"));
        Assert.Equal("{StaticResource SettingsPageTitleStyle}", (string?)title.Attribute("Style"));
        Assert.Equal("Level2", (string?)title.Attribute("AutomationProperties.HeadingLevel"));

        foreach (XElement page in host.Elements().Skip(1))
        {
            string name = (string)page.Attribute(X + "Name")!;
            Assert.Equal("{StaticResource SpaceXL}", (string?)page.Attribute("Spacing"));
            var groups = page.Elements().ToList();

            if (name == "AppearancePage")
            {
                Assert.Equal("{StaticResource SettingsPreviewStyle}", (string?)groups[0].Attribute("Style"));
                groups.RemoveAt(0);
            }

            if (name == "ShortcutsPage")
            {
                Assert.Equal("ShortcutsHint", (string?)groups[0].Attribute(X + "Name"));
                groups.RemoveAt(0);
            }

            Assert.InRange(groups.Count, 1, 4);
            Assert.All(groups, g => Assert.Equal(Ui + "SettingsGroup", g.Name));
            var captions = groups.Select(g => (string?)g.Attribute("Caption")).ToList();
            Assert.DoesNotContain(captions, string.IsNullOrWhiteSpace);
            Assert.Equal(captions.Count, captions.Distinct().Count());
        }
    }

    [Fact]
    public void A_group_is_one_card_with_a_hairline_between_its_settings()
    {
        // The redesign, phase 6 (it was a card for each setting, D16): the shared Card holds the group, the row has no surface of its own.
        XElement group = Component("ui:SettingsGroup");
        Assert.Single(group.Descendants(Ui + "Card"));
        XElement caption = group.Descendants(Xaml + "TextBlock").Single();
        Assert.Equal("{StaticResource SettingsGroupLabelStyle}", (string?)caption.Attribute("Style"));
        Assert.Equal("Level3", (string?)caption.Attribute("AutomationProperties.HeadingLevel"));

        XElement row = Component("ui:SettingRow");
        Assert.Single(row.Descendants(Xaml + "Border"), b => (string?)b.Attribute(X + "Name") == "Divider" && (string?)b.Attribute("BorderBrush") == "{ThemeResource BorderSubtleBrush}");
        Assert.DoesNotContain(row.Descendants(), e => e.Attribute("Background") is not null);
        Assert.Equal(["Side", "Under"], row.Descendants(Xaml + "VisualStateGroup").Single(g => (string?)g.Attribute(X + "Name") == "PlaceStates").Elements().Select(s => (string?)s.Attribute(X + "Name")));

        foreach (string gone in new[] { "GapCard", "SettingCardPadding", "SettingsGroupCaptionMargin" })
        {
            Assert.DoesNotContain(gone, Tokens.Keys);
        }
    }

    [Fact]
    public void Settings_is_laid_out_by_its_own_width_a_pane_from_640_and_a_button_with_the_same_list_below()
    {
        XElement host = Page.Root!.Elements().Single();
        Assert.Equal(Ui + "AdaptiveHost", host.Name);
        Assert.Equal("{StaticResource SettingsWideFrom}", (string?)host.Attribute("WideFrom"));
        Assert.Equal("640", Tokens["SettingsWideFrom"]);
        Assert.Equal("640", Tokens["SettingsMaxWidth"]);

        // One column, placed by the room alone: a MaxWidth in a scroller is centred by its words, so each page started elsewhere.
        foreach (string name in new[] { "SettingsPages", "SettingsNoticeText" })
        {
            XElement column = Named(name).Parent!;
            Assert.Equal(Ui + "CenteredColumn", column.Name);
            Assert.Equal("{StaticResource SettingsMaxWidth}", (string?)column.Attribute("ColumnWidth"));
            Assert.Null(Named(name).Attribute("MaxWidth"));
        }

        foreach (string narrow in new[] { "Regular", "Compact" })
        {
            var setters = host.Descendants(Xaml + "VisualState").Single(s => (string?)s.Attribute(X + "Name") == narrow).Descendants(Xaml + "Setter").Select(s => ((string?)s.Attribute("Target"), (string?)s.Attribute("Value")));
            Assert.Equal([("SettingsPane.Visibility", "Collapsed"), ("SettingsPageButton.Visibility", "Visible"), ("SettingsPageTitle.Visibility", "Collapsed")], setters);
        }

        // The button's menu is made from the list, so a page is in both or in neither; the keyboard is never left on what went away.
        string code = File.ReadAllText(SourcePath("src", "Noto.Windows", "SettingsPage.xaml.cs"));
        Assert.Contains("foreach (PaneRow page in SettingsNav.Items.OfType<PaneRow>())", code, StringComparison.Ordinal);
        Assert.Contains("(wide ? ReferenceEquals(focused, SettingsPageButton) : focused is PaneRow)", code, StringComparison.Ordinal);
    }

    [Fact]
    public void Appearance_shows_a_note_in_the_cards_own_style_and_reader()
    {
        XElement note = Named("NotePreview");
        Assert.Equal("{StaticResource NoteCardStyle}", (string?)note.Attribute("Style"));
        Assert.Equal("MarkdownReadView", note.Elements().Single().Name.LocalName);

        // A picture of a note: nothing to press or reach.
        Assert.Equal("False", (string?)note.Attribute("IsTabStop"));
        Assert.Equal("False", (string?)note.Attribute("IsHitTestVisible"));

        string code = File.ReadAllText(SourcePath("src", "Noto.Windows", "SettingsPage.xaml.cs"));
        Assert.Equal(3, System.Text.RegularExpressions.Regex.Count(code, @"\bShowPreview\(")); // its own line, on showing what is stored, and after every change
        Assert.Contains("NotePalette.StateOf(preferences.NoteColorStyle)", code, StringComparison.Ordinal);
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

        Assert.Equal("{StaticResource FontSizeBody}", DesignSystemGuardTests.EffectiveSetter("SettingsGroupLabelStyle", "FontSize"));
        Assert.Equal("{StaticResource FontWeightEmphasis}", DesignSystemGuardTests.EffectiveSetter("SettingsGroupLabelStyle", "FontWeight"));
        Assert.Equal("{ThemeResource TextSecondaryBrush}", DesignSystemGuardTests.EffectiveSetter("SettingsGroupLabelStyle", "Foreground")); // quiet: the settings under it are what is read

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

        // The one list-row template carries it (the drawer's folder rows); a note's card shows selection by its edge, a page in the Settings list by its card and its icon.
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
    public void A_page_in_the_Settings_list_is_a_36_tall_row_four_apart_a_card_with_an_accent_icon_when_shown()
    {
        XElement row = Component("ui:PaneRow");
        Assert.Equal("{StaticResource SettingsNavRowMargin}", Setter(row, "Margin"));
        Assert.Equal("0,0,0,4", Tokens["SettingsNavRowMargin"]);

        // 8 + 20 + 8: the padding around a body line is the row's 36.
        Assert.Equal("{StaticResource SettingsNavRowPadding}", Setter(row, "Padding"));
        Assert.Equal("{StaticResource FontSizeBody}", Setter(row, "FontSize"));
        Assert.Equal("12,8,12,8", Tokens["SettingsNavRowPadding"]);
        Assert.Equal("20", Tokens["LineHeightBody"]);
        Assert.Equal("14", Tokens["FontSizeBody"]);

        // Shown by its fill, its weight and its icon's accent, which is Highlight's text in high contrast.
        foreach (string state in new[] { "Selected", "PointerOverSelected", "PressedSelected" })
        {
            var setters = row.Descendants(Xaml + "VisualState").Single(s => (string?)s.Attribute(X + "Name") == state).Descendants(Xaml + "Setter").Select(s => ((string?)s.Attribute("Target"), (string?)s.Attribute("Value"))).ToList();
            Assert.Contains(("Root.Background", "{ThemeResource SurfaceCardSelectedBrush}"), setters);
            Assert.Contains(("Icon.Foreground", "{ThemeResource ControlSelectedGlyphBrush}"), setters);
        }
    }

    private static XElement Named(string name) => Page.Descendants().Single(e => (string?)e.Attribute(X + "Name") == name);

    private static XElement Component(string type) =>
        XDocument.Load(Path.Join(Root, "Styles", "Components.xaml")).Descendants(Xaml + "Style").Single(s => (string?)s.Attribute("TargetType") == type);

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
