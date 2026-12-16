using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Noto.Platform.Windows;
using Xunit;

namespace Noto.Windows.Tests;

/// <summary>
/// Owner decision D10 (2026-12-16), the drawer you can see: a floating card when Noto is not docked and a flush, square,
/// bare one when it is; New first in the header with no + at the foot; a landing with a title, a search field and an empty
/// state. Source text and one computed function, no window. What the running drawer draws is the harness's to measure.
/// </summary>
public sealed class DrawerPresentationGuardTests
{
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static readonly string Windows = Path.GetDirectoryName(SourcePath("src", "Noto.Windows", "App.xaml.cs"))!;
    private static readonly string Ui = Path.GetDirectoryName(Path.GetDirectoryName(SourcePath("src", "Noto.UI", "Tokens", "Tokens.xaml")))!;
    private static readonly XDocument MainXaml = XDocument.Load(Path.Join(Windows, "MainWindow.xaml"));
    private static readonly XDocument Tokens = XDocument.Load(Path.Join(Ui, "Tokens", "Tokens.xaml"));
    private static readonly string Main = File.ReadAllText(Path.Join(Windows, "MainWindow.xaml.cs"));

    // ---------------------------------------------------------------- (a) the card's shape, from one function

    [Fact]
    public void Docked_is_flush_square_and_bare_and_floating_is_inset_rounded_with_a_rim_and_a_shadow()
    {
        double inset = Number("DrawerFloatInset");
        double radius = Number("RadiusDrawerFloating");

        DrawerShape docked = DrawerShape.For(docked: true, inset, radius);
        Assert.Equal(new DrawerShape(0, 0, Rim: false, Shadow: false), docked);
        Assert.Equal(DrawerShape.Flush, docked);

        DrawerShape floating = DrawerShape.For(docked: false, inset, radius);
        Assert.Equal(new DrawerShape(inset, radius, Rim: true, Shadow: true), floating);
        Assert.Equal(12, inset);
        Assert.Equal(12, radius);

        // The inset is room for the shadow: the window's own edge does not cut it.
        Assert.True(inset >= Number("ElevationFloatingBlur") + Number("ElevationFloatingOffsetY"));
    }

    [Fact]
    public void The_card_is_shaped_in_one_place_from_the_one_function_and_nothing_else_decides_it()
    {
        string all = string.Join('\n', Directory.EnumerateFiles(Windows, "MainWindow*.cs").Select(File.ReadAllText));

        Assert.Equal(1, Regex.Count(all, @"DrawerShape\.For\("));
        Assert.Equal(1, Regex.Count(all, @"WorkspaceContent\.Margin = "));
        Assert.Equal(1, Regex.Count(all, @"DrawerShadowHost\.Margin = "));
        Assert.Equal(1, Regex.Count(all, @"DrawerEdge\.BorderThickness = "));
        Assert.Equal(1, Regex.Count(all, @"DrawerEdge\.CornerRadius = "));
        Assert.Equal(1, Regex.Count(all, @"Motion\.ClipToCorners\("));
        Assert.Equal(1, Regex.Count(all, @"_shadow\.Apply\("));

        // The decision is Dock's stored state and nothing else, set from one method, so no other condition picks the look.
        Assert.Equal(1, Regex.Count(all, @"_flush = "));
        Assert.Equal(1, Regex.Count(all, @"DrawerShape\.For\(_flush,"));
        string shape = Body(Main, "ApplyShape");
        Assert.Contains("DrawerShape.For(_flush, ((Thickness)tokens[\"DrawerFloatInset\"]).Left, ((CornerRadius)tokens[\"RadiusDrawerFloating\"]).TopLeft);", shape, StringComparison.Ordinal);
        Assert.Contains("shape.Rim ? (Thickness)tokens[\"BorderThicknessSubtle\"] : new Thickness(0)", shape, StringComparison.Ordinal);
        Assert.Contains("_shadow.Apply(shape.Shadow, shape.Radius);", shape, StringComparison.Ordinal);

        // It never moves or resizes the window: the inset is inside it (the rectangle, the strip and the slide are the dock's).
        Assert.DoesNotMatch(@"AppWindow|MoveAndResize|SetWindowPos|DockGeometry|Redock", shape);
    }

    [Fact]
    public void The_shadow_is_beside_the_clipped_card_slides_with_it_and_is_never_drawn_in_high_contrast()
    {
        XElement root = Named("WorkspaceRoot");
        XElement host = Named("DrawerShadowHost");
        XElement card = Named("WorkspaceContent");

        // Siblings in the sliding root, the shadow first (under the card), neither inside the other: the card's clip
        // (ContentMotion.ClipToCorners, on the card's own visual) cannot cut the shadow.
        Assert.Same(root, host.Parent);
        Assert.Same(root, card.Parent);
        Assert.True(host.NodesBeforeSelf().Count() < card.NodesBeforeSelf().Count());
        Assert.DoesNotContain(card.Descendants(), e => e == host);

        string shadow = File.ReadAllText(Path.Join(Windows, "DrawerShadow.cs"));
        Assert.True(shadow.IndexOf("AccessibilitySettings().HighContrast", StringComparison.Ordinal) is { } hc and >= 0 && hc < shadow.IndexOf("CreateDropShadow", StringComparison.Ordinal));
        Assert.Contains("_shadow.Mask = _caster.GetAlphaMask();", shadow, StringComparison.Ordinal);

        // Dark and Light draw a translucent ring and shadow; high contrast the user's WindowText and no shadow colour of its own.
        string colours = File.ReadAllText(Path.Join(Ui, "Themes", "Colors.xaml"));
        Assert.Matches(@"x:Key=""BorderRimColor"">#[0-9A-F]{2}FFFFFF</Color>", colours);
        Assert.Matches(@"x:Key=""BorderRimColor"">#[0-9A-F]{2}000000</Color>", colours);
        Assert.Matches("x:Key=\"BorderRimColor\" ResourceKey=\"SystemColorWindowTextColor\"", colours);
        Assert.Matches("x:Key=\"ElevationShadowColor\" ResourceKey=\"SystemColorWindowColor\"", colours);
        foreach (Match rim in Regex.Matches(colours, @"x:Key=""(?:BorderRim|ElevationShadow)Color"">#([0-9A-F]{2})"))
        {
            int alpha = int.Parse(rim.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            Assert.InRange(alpha, 0x10, 0x80);
        }
    }

    // ---------------------------------------------------------------- (b) New first in the header, no + at the foot

    [Fact]
    public void The_header_has_New_first_then_Search_Settings_Pin_and_Dock_and_there_is_no_plus_at_the_foot()
    {
        XElement header = Named("WorkspaceHeader");
        Assert.Equal(
            ["NewItemButton", "SearchButton", "SettingsButton", "PinToggle", "DockToggle"],
            header.Descendants().Where(e => e.Name.LocalName is "Button" or "ToggleButton").Select(e => (string)e.Attribute(X + "Name")!));

        XElement create = Named("NewItemButton");
        Assert.Equal("{StaticResource IconButtonStyle}", (string?)create.Attribute("Style"));
        Assert.Equal("&#xE70F;".Length > 0 ? "" : string.Empty, (string?)create.Descendants(Xaml + "FontIcon").First().Attribute("Glyph"));
        Assert.Equal("New folder (Ctrl+N)", (string?)create.Attribute("ToolTipService.ToolTip"));
        Assert.Equal("New folder", (string?)create.Attribute("AutomationProperties.Name"));
        Assert.Equal("Control+N", (string?)create.Attribute("AutomationProperties.AcceleratorKey"));
        Assert.Equal("OnNewItemClick", (string?)create.Attribute("Click"));

        // The surface decides what it makes and says so: a folder on the list, a note in a folder (the shortcut is the same).
        string refresh = Body(Main, "RefreshNewItem");
        Assert.Contains("stack ? \"New note (Ctrl+N)\" : \"New folder (Ctrl+N)\"", refresh, StringComparison.Ordinal);
        Assert.Contains("stack ? \"New note\" : \"New folder\"", refresh, StringComparison.Ordinal);
        Assert.Contains("PaneRoot.RegisterPropertyChangedCallback(UIElement.VisibilityProperty", Main, StringComparison.Ordinal);
        Assert.Contains("NoteRoot.RegisterPropertyChangedCallback(UIElement.VisibilityProperty", Main, StringComparison.Ordinal);
        Assert.Matches(@"<KeyboardAccelerator Key=""N"" Modifiers=""Control"" Invoked=""OnCreateAccelerator"" />", File.ReadAllText(Path.Join(Windows, "MainWindow.xaml")));
        Assert.Matches(@"<KeyboardAccelerator Key=""N"" Modifiers=""Control"" Invoked=""OnCreateNoteAccelerator"" />", File.ReadAllText(Path.Join(Windows, "MainWindow.xaml")));

        // No + button anywhere in the drawer (Add, U+E710), and the foot of the folder list is the Recycle Bin alone.
        Assert.DoesNotContain(MainXaml.Descendants(Xaml + "FontIcon"), g => (string?)g.Attribute("Glyph") == "");
        Assert.DoesNotContain(MainXaml.Descendants(), e => (string?)e.Attribute(X + "Name") is "NewFolderButton" or "NewNoteButton");
        XElement bin = Named("RecycleBinButton");
        Assert.Equal("5", (string?)bin.Attribute("Grid.Row"));
        Assert.Equal(["RecycleBinButton"], Named("PaneRoot").Elements(Xaml + "Button").Where(b => (string?)b.Attribute("Grid.Row") == "5").Select(b => (string)b.Attribute(X + "Name")!));
        Assert.DoesNotContain(Named("NoteRoot").Descendants(Xaml + "Button"), b => (string?)b.Attribute(X + "Name") is "NewNoteButton");
    }

    // ---------------------------------------------------------------- (c) the landing

    [Fact]
    public void The_landing_has_a_large_title_a_search_field_under_it_and_an_empty_state()
    {
        // The title: Folders, 22 on a 28 line, semibold, by tokens, in place of the small grey application name.
        XElement title = Named("LandingTitle");
        Assert.Equal("Folders", (string?)title.Attribute("Text"));
        Assert.Equal("{StaticResource LandingTitleStyle}", (string?)title.Attribute("Style"));
        Assert.Equal("0", (string?)title.Attribute("Grid.Row"));
        Assert.Equal(22, Number("FontSizeTitle"));
        Assert.Equal(28, Number("LineHeightTitle"));
        XDocument panes = XDocument.Load(Path.Join(Ui, "Styles", "FolderPane.xaml"));
        XElement style = panes.Descendants(Xaml + "Style").Single(s => (string?)s.Attribute(X + "Key") == "LandingTitleStyle");
        Assert.Equal("{StaticResource FontSizeTitle}", Setter(style, "FontSize"));
        Assert.Equal("{StaticResource LineHeightTitle}", Setter(style, "LineHeight"));
        Assert.Equal("{StaticResource FontWeightEmphasis}", Setter(style, "FontWeight"));
        Assert.DoesNotContain(Named("WorkspaceHeader").Descendants(Xaml + "TextBlock"), t => (string?)t.Attribute("Text") == "Noto");
        Assert.Equal("Noto", (string?)Named("WorkspaceHeader").Attribute("AutomationProperties.Name"));

        // The search field: always there, directly under the title, a magnifier and the word Search, as tall as a control and as
        // round, opening the Search surface (whose own box takes the typing) as Ctrl+F does.
        XElement search = Named("LandingSearchButton");
        Assert.Equal("1", (string?)search.Attribute("Grid.Row"));
        Assert.Equal("OnSearchClick", (string?)search.Attribute("Click"));
        Assert.Equal("{StaticResource SearchFieldButtonStyle}", (string?)search.Attribute("Style"));
        Assert.Equal("", (string?)search.Descendants(Xaml + "FontIcon").Single().Attribute("Glyph"));
        Assert.Equal("Search", (string?)search.Descendants(Xaml + "TextBlock").Single().Attribute("Text"));
        XElement field = panes.Descendants(Xaml + "Style").Single(s => (string?)s.Attribute(X + "Key") == "SearchFieldButtonStyle");
        Assert.Equal("{StaticResource SecondaryButtonStyle}", (string?)field.Attribute("BasedOn"));
        XDocument buttons = XDocument.Load(Path.Join(Ui, "Styles", "Buttons.xaml"));
        XElement secondary = buttons.Descendants(Xaml + "Style").Single(s => (string?)s.Attribute(X + "Key") == "SecondaryButtonStyle");
        Assert.Equal("{StaticResource ControlHeightCompact}", Setter(secondary, "MinHeight"));
        Assert.Equal("{StaticResource RadiusControl}", Setter(secondary, "CornerRadius"));
        Assert.Equal(32, Number("ControlHeightCompact"));
        Assert.Matches(@"OnSearchClick\(object sender, RoutedEventArgs e\) => OpenSearch\(\);", Main);

        // The empty state: centred, a muted semibold title and one primary action. No New note: a note goes in a folder, and
        // with none the app says "Make a folder first" (NewNoteFromShortcut), so offering one here would be a dead end.
        XElement empty = Named("EmptyState");
        Assert.Equal("4", (string?)empty.Attribute("Grid.Row"));
        Assert.Equal("Center", (string?)empty.Attribute("HorizontalAlignment"));
        Assert.Equal("Center", (string?)empty.Attribute("VerticalAlignment"));
        Assert.Equal("Collapsed", (string?)empty.Attribute("Visibility"));
        Assert.Equal("No folders yet", (string?)Named("EmptyStateTitle").Attribute("Text"));
        Assert.Equal("{StaticResource EmptyStateTitleStyle}", (string?)Named("EmptyStateTitle").Attribute("Style"));
        XElement action = Assert.Single(empty.Descendants(Xaml + "Button"));
        Assert.Equal("EmptyNewFolderButton", (string?)action.Attribute(X + "Name"));
        Assert.Equal("{StaticResource PrimaryButtonStyle}", (string?)action.Attribute("Style"));
        Assert.Equal("New folder", (string?)action.Attribute("Content"));
        XElement emptyTitle = panes.Descendants(Xaml + "Style").Single(s => (string?)s.Attribute(X + "Key") == "EmptyStateTitleStyle");
        Assert.Equal("{StaticResource FontWeightEmphasis}", Setter(emptyTitle, "FontWeight"));
        Assert.Equal("{ThemeResource TextSecondaryBrush}", Setter(emptyTitle, "Foreground"));
        string shortcut = File.ReadAllText(Path.Join(Windows, "MainWindow.NewNoteShortcut.cs"));
        Assert.Contains("Make a folder first: a note goes in a folder.", shortcut, StringComparison.Ordinal);

        // Shown when there are no folders and the name box is closed; the box opens on New, Ctrl+N or the empty action.
        Assert.Contains("EmptyState.Visibility = IsEmpty && !open ? Visibility.Visible : Visibility.Collapsed;", Body(Main, "UpdateCreateRow"), StringComparison.Ordinal);
        Assert.Equal("Collapsed", (string?)Named("CreateRow").Attribute("Visibility"));
        Assert.Equal("OnNewFolderClick", (string?)action.Attribute("Click"));

        // Order on the landing: title, search, the name box, the notices, the list (with the empty state over it), the foot.
        Assert.Equal(
            ["LandingTitle", "LandingSearchButton", "CreateRow", "FolderList", "EmptyState", "RecycleBinButton"],
            Named("PaneRoot").Elements().Select(e => (string?)e.Attribute(X + "Name")).OfType<string>().Where(n => n is not "RenameEditor"));
    }

    // ---------------------------------------------------------------- helpers

    private static XElement Named(string name) => MainXaml.Descendants().Single(e => (string?)e.Attribute(X + "Name") == name);

    private static double Number(string key)
    {
        XElement token = Tokens.Root!.Elements().Single(e => (string?)e.Attribute(X + "Key") == key);
        string text = token.Value;
        return double.Parse(text.Split(',')[0], CultureInfo.InvariantCulture);
    }

    private static string Setter(XElement style, string property) =>
        (string)style.Elements(Xaml + "Setter").Single(s => (string?)s.Attribute("Property") == property).Attribute("Value")!;

    private static string Body(string source, string method)
    {
        Match declaration = Regex.Match(source, $@"\n    (private|internal|public)( static)? [\w?<>,()\s]+ {method}\(");
        Assert.True(declaration.Success, $"Not found: {method}");
        int open = source.IndexOf('{', declaration.Index);
        int depth = 0;

        for (int i = open; i < source.Length; i++)
        {
            depth += source[i] == '{' ? 1 : source[i] == '}' ? -1 : 0;

            if (depth == 0)
            {
                return source[open..(i + 1)];
            }
        }

        throw new InvalidOperationException($"Unbalanced body for {method}");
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
