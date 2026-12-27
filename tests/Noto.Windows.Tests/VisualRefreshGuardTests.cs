using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace Noto.Windows.Tests;

/// <summary>
/// The visual refresh's decisions, held by the build: notes are cards and lists are rows, every surface is headed
/// alike, the editor is the card's own surface, selection is shown by shape and stays inside the focus ring, and a
/// picture or a checkbox in a card follows the theme. The tokens, contrast and high contrast are
/// <c>DesignSystemGuardTests</c>'; what a running window shows is <c>Invoke-Visual.ps1</c>'s, measured.
/// </summary>
public sealed class VisualRefreshGuardTests
{
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static readonly string Windows = Path.GetDirectoryName(SourcePath("src", "Noto.Windows", "App.xaml.cs"))!;
    private static readonly string Styles = Path.Join(Path.GetDirectoryName(Path.GetDirectoryName(SourcePath("src", "Noto.UI", "Themes", "Generic.xaml")))!, "Styles");

    [Fact]
    public void Notes_in_the_stack_are_cards_and_search_results_and_the_bin_stay_rows()
    {
        Assert.Equal("{StaticResource NoteCardStyle}", ListStyle("MainWindow.xaml", "NoteList"));
        Assert.Equal("{StaticResource FolderRowStyle}", ListStyle("MainWindow.xaml", "FolderList"));
        Assert.Equal("{StaticResource CardRowStyle}", ListStyle("SearchResultsView.xaml", "ResultList"));
        Assert.Equal("{StaticResource CardRowStyle}", ListStyle("RecycleBinPage.xaml", "RecycleBinList"));
        Assert.Equal("{StaticResource NoteRowStyle}", (string?)Style("NoteRow.xaml", "CardRowStyle").Attribute("BasedOn"));

        // A card: its own fill, a soft shadow and no line (a line and no shadow in high contrast), the container radius (the focus ring follows it), card padding and the
        // gap below it; selected, a stronger quiet edge and no pill, which a card's edge makes redundant.
        XElement template = Template("NoteRow.xaml", "NoteCardTemplate");
        XElement root = template.Descendants(Xaml + "Grid").Single(g => (string?)g.Attribute(X + "Name") == "Root");
        Assert.Equal(XName.Get("SoftShadow", "using:Noto.UI.Controls"), root.ElementsBeforeSelf().Single().Name);
        Assert.Equal("{ThemeResource SurfaceCardBrush}", (string?)root.Attribute("Background"));
        Assert.Equal("{ThemeResource BorderCardBrush}", (string?)root.Attribute("BorderBrush"));
        Assert.Equal("{StaticResource RadiusCard}", (string?)root.Attribute("CornerRadius"));
        Assert.All(
            template.Descendants(Xaml + "Border").Where(b => (string?)b.Attribute(X + "Name") == "FocusRing").DescendantsAndSelf(Xaml + "Border"),
            b => Assert.Equal("{StaticResource RadiusCard}", (string?)b.Attribute("CornerRadius")));
        Assert.DoesNotContain(template.Descendants(), e => (string?)e.Attribute(X + "Name") == "SelectionIndicator");
        foreach (string state in new[] { "Selected", "PointerOverSelected", "PressedSelected" })
        {
            Assert.Contains(("Root.BorderBrush", "{ThemeResource BorderCardSelectedBrush}"), Setters(template, state));
        }

        // In high contrast a card at rest is the window's own colour, edged in window text; only hover and selection
        // take Highlight.
        string colours = File.ReadAllText(Path.Join(Path.GetDirectoryName(Styles)!, "Themes", "Colors.xaml"));
        Assert.Contains("<SolidColorBrush x:Key=\"SurfaceCardBrush\" Color=\"{ThemeResource SystemColorWindowColor}\" />", colours, StringComparison.Ordinal);
        Assert.Contains("<SolidColorBrush x:Key=\"BorderCardBrush\" Color=\"{ThemeResource SystemColorWindowTextColor}\" />", colours, StringComparison.Ordinal);
        Assert.Equal(["0.8", "1", "0"], System.Text.RegularExpressions.Regex.Matches(colours, @"<x:Double x:Key=""ShadowOpacity"">([\d.]+)<").Select(m => m.Groups[1].Value));

        XElement style = Style("NoteRow.xaml", "NoteCardStyle");
        Assert.Equal("{StaticResource CardPadding}", Setter(style, "Padding"));
        Assert.Equal("{StaticResource CardSpacing}", Setter(style, "Margin"));
        Assert.Equal("{StaticResource NoteCardTemplate}", Setter(style, "Template"));
    }

    [Fact]
    public void Selection_is_shown_by_a_flush_shape_drawn_over_the_focus_ring_and_never_by_weight()
    {
        XElement row = XDocument.Load(Path.Join(Styles, "ListRow.xaml")).Descendants(Xaml + "ControlTemplate").Single();
        XElement pill = row.Descendants(Xaml + "Border").Single(b => (string?)b.Attribute(X + "Name") == "SelectionIndicator");
        Assert.Equal("{StaticResource SelectionIndicatorMargin}", (string?)pill.Attribute("Margin"));
        Assert.Equal("0", File.ReadAllText(Path.Join(Path.GetDirectoryName(Styles)!, "Tokens", "Tokens.xaml")).Split("x:Key=\"SelectionIndicatorMargin\">")[1].Split("</Thickness>")[0]); // flush: no inset (D18)

        // Weight changed the row's width as it moved (reflow); the pill and the fill are the cue in every template but the two panes' (the
        // Settings pages', and the folders' beside the notes), whose rows are as wide as the pane whatever they say.
        Assert.DoesNotContain(
            Directory.EnumerateFiles(Styles, "*.xaml").SelectMany(f => XDocument.Load(f).Descendants(Xaml + "Setter"))
                .Where(s => s.Ancestors(Xaml + "ControlTemplate").FirstOrDefault()?.Attribute("TargetType")?.Value != "ui:PaneRow" && (string?)s.Ancestors(Xaml + "Style").FirstOrDefault()?.Attribute(X + "Key") != "FolderPaneRowStyle"),
            s => ((string?)s.Attribute("Target"))?.EndsWith(".FontWeight", StringComparison.Ordinal) == true);
    }

    [Fact]
    public void Every_drawer_surface_is_headed_by_Back_and_one_title_style()
    {
        XDocument window = XDocument.Load(Path.Join(Windows, "MainWindow.xaml"));
        XElement back = window.Descendants(Xaml + "Button").Single(b => (string?)b.Attribute(X + "Name") == "BackButton");
        Assert.Equal("{StaticResource IconButtonStyle}", (string?)back.Attribute("Style"));
        Assert.Equal("Back to folders", (string?)back.Attribute("AutomationProperties.Name"));
        Assert.Equal("Back to folders", (string?)back.Attribute("ToolTipService.ToolTip")); // not "(Esc)": Settings > Escape may hide Noto or do nothing
        Assert.Equal("{StaticResource IconBack}", (string?)back.Descendants(Xaml + "FontIcon").Single().Attribute("Glyph"));
        Assert.Contains("NoteFolderTitle.Text = results ? \"Search results\" : _openFolderName;", File.ReadAllText(Path.Join(Windows, "MainWindow.xaml.cs")), StringComparison.Ordinal);

        // Settings is a window of its own (#386, ADR-011): no Back button and no level-1 title row; its pages' titles are level 2.
        Assert.DoesNotContain(XDocument.Load(Path.Join(Windows, "SettingsPage.xaml")).Descendants(Xaml + "TextBlock"), t => (string?)t.Attribute("AutomationProperties.HeadingLevel") == "Level1");
        Assert.DoesNotContain(XDocument.Load(Path.Join(Windows, "SettingsPage.xaml")).Descendants(Xaml + "Button"), b => (string?)b.Attribute("AutomationProperties.Name") == "Back");

        // Inside a folder and on the Recycle Bin the title style stays. The folder list is the landing (D10), with a title of its
        // own, larger (LandingTitleStyle): one heading per surface, the landing's and the folder's never shown together.
        var titles = XDocument.Load(Path.Join(Windows, "MainWindow.xaml")).Descendants(Xaml + "TextBlock")
            .Where(t => (string?)t.Attribute("AutomationProperties.HeadingLevel") == "Level1")
            .ToDictionary(t => (string)t.Attribute(X + "Name")!, t => (string?)t.Attribute("Style"));
        Assert.Equal(new Dictionary<string, string?> { ["LandingTitle"] = "{StaticResource LandingTitleStyle}", ["NoteFolderTitle"] = "{StaticResource TypeTitleStyle}" }, titles);

        // The folder's name is in a button (its folders), so it is the same step of the ramp in the button's own colour, which holds
        // on the button's fill in high contrast; and cut, never pushing Search and More out.
        XElement folderTitle = window.Descendants(Xaml + "TextBlock").Single(t => (string?)t.Attribute(X + "Name") == "NoteFolderTitle");
        Assert.Equal("RecentFoldersButton", (string?)folderTitle.Ancestors(Xaml + "Button").Single().Attribute(X + "Name"));
        Assert.Equal("CharacterEllipsis", (string?)folderTitle.Attribute("TextTrimming"));
        Assert.Equal("{StaticResource TypeTitleStyle}", (string?)Style("FolderPane.xaml", "SurfaceTitleStyle").Attribute("BasedOn"));

        // The Recycle Bin's head is the shared one (the redesign's phase 2), whose title is the same style and a level-1 heading.
        XElement binHeader = Assert.Single(XDocument.Load(Path.Join(Windows, "RecycleBinPage.xaml")).Descendants(XName.Get("SurfaceHeader", "using:Noto.UI.Controls")));
        Assert.Equal("Recycle Bin", (string?)binHeader.Attribute("Title"));
        XElement binTitle = Assert.Single(
            XDocument.Load(Path.Join(Styles, "Components.xaml")).Descendants(Xaml + "TextBlock"),
            t => (string?)t.Attribute("AutomationProperties.HeadingLevel") == "Level1");
        Assert.Equal("{StaticResource SurfaceTitleStyle}", (string?)binTitle.Attribute("Style"));

        XElement surfaceTitle = Style("FolderPane.xaml", "SurfaceTitleStyle");
        Assert.Equal("{StaticResource FontSizeHeading}", DesignSystemGuardTests.EffectiveSetter("SurfaceTitleStyle", "FontSize"));
        Assert.Equal("{StaticResource FontWeightTitle}", DesignSystemGuardTests.EffectiveSetter("SurfaceTitleStyle", "FontWeight"));
        Assert.Equal("CharacterEllipsis", Setter(surfaceTitle, "TextTrimming"));
    }

    [Fact]
    public void Every_icon_leads_its_label_by_one_gap()
    {
        // A folder row and the Recycle Bin button are the same pair, an icon then its label; one token spaces both
        // (review: the button's gap was a step narrower than the rows').
        XDocument window = XDocument.Load(Path.Join(Windows, "MainWindow.xaml"));
        XElement folderRow = window.Descendants(Xaml + "ListView").Single(l => (string?)l.Attribute(X + "Name") == "FolderList").Descendants(Xaml + "Grid").First();
        XElement binButton = window.Descendants(Xaml + "Button").Single(b => (string?)b.Attribute(X + "Name") == "RecycleBinButton").Descendants(Xaml + "StackPanel").Single();

        Assert.Equal("{StaticResource IconLabelSpacing}", (string?)folderRow.Attribute("ColumnSpacing"));
        Assert.Equal("{StaticResource IconLabelSpacing}", (string?)binButton.Attribute("Spacing"));
    }

    [Fact]
    public void Decoration_is_not_read_aloud()
    {
        // The folder glyph and the pin and fold markers repeat what the row's name and its help text already say: a screen
        // reader skips them. (The application's name is no label in the drawer: the window has it, D10.)
        XDocument window = XDocument.Load(Path.Join(Windows, "MainWindow.xaml"));
        var decoration = window.Descendants(Xaml + "FontIcon").Where(g => !g.Ancestors(Xaml + "Button").Any() && !g.Ancestors(Xaml + "ToggleButton").Any())
            .ToList();

        Assert.True(decoration.Count >= 4, $"decoration found: {decoration.Count}");
        Assert.DoesNotContain(window.Descendants(Xaml + "TextBlock"), t => (string?)t.Attribute("Text") == "Noto" && !t.Ancestors(Xaml + "DataTemplate").Any()); // a shared picture of a note names it
        Assert.DoesNotContain("AppTitleStyle", File.ReadAllText(Path.Join(Windows, "MainWindow.xaml")), StringComparison.Ordinal);
        Assert.All(decoration, d => Assert.Equal("Raw", (string?)d.Attribute("AutomationProperties.AccessibilityView")));
    }

    [Fact]
    public void The_editor_is_the_cards_own_surface_with_no_box_or_padding_of_its_own()
    {
        XElement editor = Style("FolderPane.xaml", "NoteEditorStyle");
        Assert.Equal("{ThemeResource SurfaceCardBrush}", Setter(editor, "Background"));
        Assert.Equal("0", Setter(editor, "BorderThickness"));
        Assert.Equal("0", Setter(editor, "Padding"));

        // The focused and hovered editor draws the input surface, which is the card's fill in Light and Dark: no box
        // appears when editing starts.
        string colours = File.ReadAllText(Path.Join(Path.GetDirectoryName(Styles)!, "Themes", "Colors.xaml"));
        Assert.Equal(2, Regex.Count(colours, @"<StaticResource x:Key=""SurfaceCardColor"" ResourceKey=""SurfaceInputColor"" />"));
    }

    [Fact]
    public void A_cards_pictures_and_checkboxes_follow_the_theme()
    {
        string files = File.ReadAllText(Path.Join(Windows, "ImageFiles.cs"));
        Assert.Contains("CornerRadius = (CornerRadius)Application.Current.Resources[\"RadiusSmall\"],", files, StringComparison.Ordinal);
        Assert.Contains("Background = new ImageBrush { ImageSource = bitmap, Stretch = Stretch.Uniform },", files, StringComparison.Ordinal);
        Assert.Contains("return (ImageFiles.Picture(shown.Bitmap, drawnWidth, drawnHeight), drawnHeight);", File.ReadAllText(Path.Join(Windows, "NoteEditorHost.Images.cs")), StringComparison.Ordinal);

        string readView = File.ReadAllText(Path.Join(Windows, "MarkdownReadView.cs"));
        Assert.Contains("Border picture = ImageFiles.Picture(bitmap, width, height);", readView, StringComparison.Ordinal);
        Assert.Contains("var image = new Viewbox { Child = picture, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly,", readView, StringComparison.Ordinal);
        Assert.Matches(@"if \(box\)\s*\{\s*run\.FontFamily = \(FontFamily\)Application\.Current\.Resources\[""FontFamilySymbol""\];", readView);

        // The redesign (#375): a drawn box, with its character still in the text for a screen reader. High contrast has no
        // brush, and paper no theme: both keep the character.
        Assert.Contains("if (box && _paper is null && task is not null && _boxes < (IsCard ? CardBoxLimit : BoxLimit))", readView, StringComparison.Ordinal);
        Assert.Contains("Glyph = done ? Icons.CheckOn : Icons.CheckOff,", readView, StringComparison.Ordinal);
        Assert.Contains("IsHitTestVisible = false,", readView, StringComparison.Ordinal);
    }

    [Fact]
    public void A_notes_title_is_bold_on_its_card_and_in_its_editor()
    {
        string readView = File.ReadAllText(Path.Join(Windows, "MarkdownReadView.cs"));
        Assert.Matches(@"if \(_paper is null && ReferenceEquals\(block, document\.Title\)\)\s*\{\s*run\.FontWeight = FontWeights\.Bold;", readView);

        // Loaded and typed: both ways the editor is styled.
        string styling = File.ReadAllText(Path.Join(Windows, "NoteEditorHost.Styling.cs"));
        Assert.Equal(2, styling.Split("ReferenceEquals(block, document.Title)").Length - 1);
    }

    private static string? ListStyle(string view, string list) =>
        (string?)XDocument.Load(Path.Join(Windows, view)).Descendants(Xaml + "ListView").Single(l => (string?)l.Attribute(X + "Name") == list).Attribute("ItemContainerStyle");

    private static XElement Template(string file, string key) =>
        XDocument.Load(Path.Join(Styles, file)).Descendants(Xaml + "ControlTemplate").Single(t => (string?)t.Attribute(X + "Key") == key);

    private static XElement Style(string file, string key) =>
        XDocument.Load(Path.Join(Styles, file)).Descendants(Xaml + "Style").Single(s => (string?)s.Attribute(X + "Key") == key);

    private static string? Setter(XElement style, string property) =>
        (string?)style.Elements(Xaml + "Setter").SingleOrDefault(s => (string?)s.Attribute("Property") == property)?.Attribute("Value");

    private static List<(string Target, string Value)> Setters(XElement template, string state) =>
        template.Descendants(Xaml + "VisualState").Single(s => (string?)s.Attribute(X + "Name") == state)
            .Descendants(Xaml + "Setter").Select(s => ((string?)s.Attribute("Target") ?? string.Empty, (string?)s.Attribute("Value") ?? string.Empty)).ToList();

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
