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
    private static readonly string Main = File.ReadAllText(Path.Join(Windows, "MainWindow.xaml.cs")) + '\n' + File.ReadAllText(Path.Join(Windows, "MainWindow.Header.cs"));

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
        Assert.Equal(8, inset);
        Assert.Equal(20, radius);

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
    public void Each_header_is_one_row_with_only_what_is_used_all_the_time_and_More_last()
    {
        // The redesign's phase 3 (ADR-007, amended): no row of the application's own over the surface's; what is not needed all the
        // time is in More.
        static IEnumerable<string> Buttons(string header) =>
            Named(header).Descendants().Where(e => e.Name.LocalName is "Button" or "ToggleButton").Select(e => (string)e.Attribute(X + "Name")!);

        Assert.Equal(["NewFolderButton", "FoldersKeepOpenToggle", "FoldersMoreButton"], Buttons("FoldersHeader"));
        Assert.Equal(["BackButton", "RecentFoldersButton", "SearchButton", "KeepOpenToggle", "NotesMoreButton"], Buttons("NotesHeader"));
        Assert.Equal("PaneRoot", (string?)Named("FoldersHeader").Parent!.Attribute(X + "Name"));
        Assert.Equal("NoteRoot", (string?)Named("NotesHeader").Parent!.Attribute(X + "Name"));
        Assert.DoesNotContain(MainXaml.Descendants(), e => (string?)e.Attribute(X + "Name") == "WorkspaceHeader");

        // In the narrowest drawer what has no room is in More, which is built from the same test.
        string headers = Body(Main, "RefreshHeaders");
        Assert.Contains("SearchButton.Visibility = When(wide && Notes.Count > 0);", headers, StringComparison.Ordinal);
        Assert.Contains("NewFolderButton.Visibility = LandingSearchButton.Visibility", headers, StringComparison.Ordinal);
        Assert.Contains("KeepOpenToggle.Visibility = When(_pinned && wide);", headers, StringComparison.Ordinal);
        Assert.Contains("if (inFolder && IsNarrow && Notes.Count > 0)", Body(Main, "OnMoreClick"), StringComparison.Ordinal);
        Assert.Contains("RefreshHeaders();", Body(Main, "SetPinned"), StringComparison.Ordinal);
        Assert.Contains("private void OnDrawerLayoutChanged(object? sender, EventArgs e) => RefreshHeaders();", Main, StringComparison.Ordinal);
        Assert.Equal("OnDrawerLayoutChanged", (string?)Named("DrawerLayout").Attribute("LayoutChanged"));

        // + makes a folder on the list; New note, with the sunrise disc, makes a note, on both surfaces. Ctrl+N is each one's own.
        XElement create = Named("NewFolderButton");
        Assert.Equal("{StaticResource IconAdd}", (string?)create.Descendants(Xaml + "FontIcon").Single().Attribute("Glyph"));
        Assert.Equal("New folder (Ctrl+N)", (string?)create.Attribute("ToolTipService.ToolTip"));
        Assert.Equal("New folder", (string?)create.Attribute("AutomationProperties.Name"));
        Assert.Equal("Control+N", (string?)create.Attribute("AutomationProperties.AcceleratorKey"));
        Assert.Equal("OnNewFolderClick", (string?)create.Attribute("Click"));
        Assert.Equal("Control+N", (string?)Named("NewNoteButton").Attribute("AutomationProperties.AcceleratorKey"));
        Assert.Null(Named("FoldersNewNoteButton").Attribute("AutomationProperties.AcceleratorKey")); // Ctrl+N is a folder there
        foreach (string name in new[] { "NewNoteButton", "FoldersNewNoteButton", "EmptyNewNoteButton" })
        {
            Assert.Equal("New note", (string?)Named(name).Attribute("Content"));
        }

        Assert.Matches(@"<KeyboardAccelerator Key=""N"" Modifiers=""Control"" Invoked=""OnCreateAccelerator"" />", File.ReadAllText(Path.Join(Windows, "MainWindow.xaml")));
        Assert.Matches(@"<KeyboardAccelerator Key=""N"" Modifiers=""Control"" Invoked=""OnCreateNoteAccelerator"" />", File.ReadAllText(Path.Join(Windows, "MainWindow.xaml")));
    }

    [Fact]
    public void The_folders_are_one_card_of_rows_with_a_tile_a_count_and_a_line_between_them()
    {
        XElement card = Named("FolderCard");
        Assert.Equal(XName.Get("Card", "using:Noto.UI.Controls"), card.Name);
        Assert.Equal(["RenameEditor", "FolderList", "CreateRow"], card.Elements().Single().Elements().Select(e => (string?)e.Attribute(X + "Name")).OfType<string>());

        XElement row = Named("FolderList").Descendants(Xaml + "DataTemplate").Single();
        Assert.Contains(row.Descendants(Xaml + "Border"), b => (string?)b.Attribute("Visibility") == "{x:Bind DividerVisibility}");
        Assert.Contains(row.Descendants(Xaml + "Border"), b => (string?)b.Attribute("Width") == "{StaticResource TileSize}");
        string item = File.ReadAllText(Path.Join(Windows, "FolderListItem.cs"));
        Assert.Contains("public string CountText => MainWindow.NoteCount(NoteCount);", item, StringComparison.Ordinal);
        Assert.Contains("public Visibility DividerVisibility => IsFirst ? Visibility.Collapsed : Visibility.Visible;", item, StringComparison.Ordinal);
        Assert.Contains("IsFirst = Folders.Count == 0", Body(Main, "Refresh"), StringComparison.Ordinal);

        // The box that renames a folder is on that folder's row, wherever the list has scrolled to.
        Assert.Contains("PlaceRenameEditor();", Body(Main, "BeginRename"), StringComparison.Ordinal);
        Assert.Contains("FolderList.LayoutUpdated += OnFolderListLayoutUpdated;", Main, StringComparison.Ordinal);
    }

    [Fact]
    public void An_empty_folder_says_what_to_do_and_has_its_button()
    {
        XElement empty = Named("EmptyNotes");
        Assert.Equal(XName.Get("EmptyState", "using:Noto.UI.Controls"), empty.Name);
        Assert.Equal("No notes yet", (string?)empty.Attribute("Title"));
        XElement action = Assert.Single(empty.Descendants(Xaml + "Button"));
        Assert.Equal(("EmptyNewNoteButton", "OnNewNoteClick"), ((string?)action.Attribute(X + "Name"), (string?)action.Attribute("Click")));
        Assert.DoesNotContain("This folder has no notes yet", Main, StringComparison.Ordinal);
    }

    // ---------------------------------------------------------------- (c) the landing

    [Fact]
    public void The_landing_has_a_large_title_a_search_field_under_it_and_an_empty_state()
    {
        // The title: Folders, 26 on a 34 line, bold, by tokens, in place of the small grey application name.
        XElement title = Named("LandingTitle");
        Assert.Equal("Folders", (string?)title.Attribute("Text"));
        Assert.Equal("{StaticResource LandingTitleStyle}", (string?)title.Attribute("Style"));
        Assert.Equal("0", (string?)title.Parent!.Attribute("Grid.Row"));
        Assert.Equal(26, Number("FontSizeTitle"));
        Assert.Equal(34, Number("LineHeightTitle"));
        XDocument panes = XDocument.Load(Path.Join(Ui, "Styles", "FolderPane.xaml"));
        Assert.Equal("{StaticResource FontSizeTitle}", DesignSystemGuardTests.EffectiveSetter("LandingTitleStyle", "FontSize"));
        Assert.Equal("{StaticResource LineHeightTitle}", DesignSystemGuardTests.EffectiveSetter("LandingTitleStyle", "LineHeight"));
        Assert.Equal("{StaticResource FontWeightTitle}", DesignSystemGuardTests.EffectiveSetter("LandingTitleStyle", "FontWeight"));
        Assert.DoesNotContain(MainXaml.Descendants(Xaml + "TextBlock"), t => (string?)t.Attribute("Text") == "Noto" && !t.Ancestors(Xaml + "DataTemplate").Any()); // a shared picture of a note names it

        // The search field: there with a folder to search in, directly under the title, a magnifier, its words and its key, as tall as a control and as
        // round, opening the Search surface (whose own box takes the typing) as Ctrl+F does.
        XElement search = Named("LandingSearchButton");
        Assert.Equal("1", (string?)search.Attribute("Grid.Row"));
        Assert.Equal("OnSearchClick", (string?)search.Attribute("Click"));
        Assert.Equal("{StaticResource SearchFieldButtonStyle}", (string?)search.Attribute("Style"));
        Assert.Equal("{StaticResource IconSearch}", (string?)search.Descendants(Xaml + "FontIcon").Single().Attribute("Glyph"));
        Assert.Equal(["Search notes", "Ctrl F"], search.Descendants(Xaml + "TextBlock").Select(t => (string?)t.Attribute("Text")));
        Assert.Equal("Search notes and folders", (string?)search.Attribute("AutomationProperties.Name"));
        XElement field = panes.Descendants(Xaml + "Style").Single(s => (string?)s.Attribute(X + "Key") == "SearchFieldButtonStyle");
        Assert.Equal("{StaticResource SecondaryButtonStyle}", (string?)field.Attribute("BasedOn"));
        XDocument buttons = XDocument.Load(Path.Join(Ui, "Styles", "Buttons.xaml"));
        XElement secondary = buttons.Descendants(Xaml + "Style").Single(s => (string?)s.Attribute(X + "Key") == "SecondaryButtonStyle");
        Assert.Equal("{StaticResource ControlHeight}", Setter(secondary, "MinHeight"));
        Assert.Equal("{StaticResource RadiusControl}", Setter(secondary, "CornerRadius"));
        Assert.Equal(40, Number("ControlHeight"));
        Assert.Equal("{StaticResource FontWeightRegular}", Setter(field, "FontWeight")); // it reads as a field, not as a button
        Assert.Matches(@"OnSearchClick\(object sender, RoutedEventArgs e\) => OpenSearch\(\);", Main);

        // The empty state: the shared one, which centres itself, with what is missing, what to do and one action, the New button. No New note: a note goes in a folder, and
        // with none the app says "Make a folder first" (NewNoteFromShortcut), so offering one here would be a dead end.
        XElement empty = Named("EmptyState");
        Assert.Equal((string?)Named("FolderCard").Attribute("Grid.Row"), (string?)empty.Attribute("Grid.Row"));
        Assert.Equal(XName.Get("EmptyState", "using:Noto.UI.Controls"), empty.Name);
        Assert.Equal("Collapsed", (string?)empty.Attribute("Visibility"));
        Assert.Equal("No folders yet", (string?)empty.Attribute("Title"));
        Assert.Equal("A folder keeps the notes for one thing together.", (string?)empty.Attribute("Description"));
        XElement action = Assert.Single(empty.Descendants(Xaml + "Button"));
        Assert.Equal("EmptyNewFolderButton", (string?)action.Attribute(X + "Name"));
        Assert.Equal("{StaticResource NewButtonStyle}", (string?)action.Attribute("Style"));
        Assert.Equal("New folder", (string?)action.Attribute("Content"));
        string shortcut = File.ReadAllText(Path.Join(Windows, "MainWindow.NewNoteShortcut.cs"));
        Assert.Contains("Make a folder first: a note goes in a folder.", shortcut, StringComparison.Ordinal);

        // Shown when there are no folders and the name box is closed; the box opens on New, Ctrl+N or the empty action.
        Assert.Contains("EmptyState.Visibility = IsEmpty && !open ? Visibility.Visible : Visibility.Collapsed;", Body(Main, "UpdateCreateRow"), StringComparison.Ordinal);
        Assert.Equal("Collapsed", (string?)Named("CreateRow").Attribute("Visibility"));
        Assert.Equal("OnNewFolderClick", (string?)action.Attribute("Click"));

        // Order on the landing: the header, search, the notices, the folders (with the empty state in their place), the foot.
        Assert.Equal(
            ["FoldersHeader", "LandingSearchButton", "FolderCard", "EmptyState"],
            Named("PaneRoot").Elements().Select(e => (string?)e.Attribute(X + "Name")).OfType<string>());
        Assert.Equal(["RecycleBinButton", "FoldersNewNoteButton"], Named("PaneRoot").Elements().Last().Elements(Xaml + "Button").Select(e => (string?)e.Attribute(X + "Name")));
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
