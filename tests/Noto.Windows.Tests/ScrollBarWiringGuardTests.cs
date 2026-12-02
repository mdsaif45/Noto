using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace Noto.Windows.Tests;

/// <summary>
/// The scroll bar reaches every scrolled surface by key, not by implicit style (#328). The owner still saw the
/// framework's bar on the note stack and Settings with only the implicit style, so each surface's root says
/// <c>ScrollBars.Themed</c> and the behaviour sets <c>NotoScrollBarStyle</c> on every bar under it. Checked in the
/// source as the other wiring guards are: this project must not reference <c>Noto.Windows</c>. That the bars then look
/// right is <c>Invoke-Visual.ps1</c> case 22's (the note stack and Settings).
/// </summary>
public sealed class ScrollBarWiringGuardTests
{
    private static readonly string Windows = Path.GetDirectoryName(SourcePath("src", "Noto.Windows", "App.xaml.cs"))!;
    private static readonly string Behaviour = File.ReadAllText(Path.Join(Windows, "ScrollBars.cs"));

    // What scrolls: a scroll viewer, and the lists whose template has one.
    private static readonly string[] Scrollers = ["ScrollViewer", "ListView", "GridView", "ListBox", "TreeView"];

    private static IEnumerable<string> Sources(string pattern) =>
        Directory.EnumerateFiles(Windows, pattern)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal));

    private static bool IsThemed(XElement element) =>
        element.Attributes().Any(a => a.Name.LocalName == "ScrollBars.Themed" && a.Value == "True");

    [Fact]
    public void The_behaviour_sets_the_design_systems_keyed_style_on_every_bar_and_only_when_it_differs()
    {
        string style = Regex.Match(File.ReadAllText(SourcePath("src", "Noto.UI", "Styles", "ScrollBar.xaml")), @"<Style x:Key=""(\w+)"" TargetType=""ScrollBar""").Groups[1].Value;
        Assert.Equal("NotoScrollBarStyle", style);
        Assert.Contains($"internal const string StyleKey = \"{style}\";", Behaviour, StringComparison.Ordinal);

        // Looked up in the application's resources by that key, set as a local value on a ScrollBar, only when it is not
        // already the style (idempotent), for every bar in the subtree.
        Assert.Contains("Application.Current.Resources.TryGetValue(StyleKey", Behaviour, StringComparison.Ordinal);
        Assert.Matches(@"if \(node is ScrollBar bar\)\s*\{\s*if \(!ReferenceEquals\(bar\.Style, style\)\)\s*\{\s*bar\.Style = style;", Behaviour);
        Assert.Contains("VisualTreeHelper.GetChildrenCount(node)", Behaviour, StringComparison.Ordinal);
        Assert.Contains("DependencyProperty.RegisterAttached(\"Themed\"", Behaviour, StringComparison.Ordinal);
    }

    [Fact]
    public void The_behaviour_looks_again_until_a_scrollers_template_has_made_its_bar()
    {
        // A ListView's or ScrollViewer's bars come from its template, applied by a layout pass: the root is walked when it
        // loads (or at once if it already has), and on its layout passes until a bar is found, with a cap.
        Assert.Contains("root.Loaded += OnRootLoaded;", Behaviour, StringComparison.Ordinal);
        Assert.Contains("if (root.IsLoaded)", Behaviour, StringComparison.Ordinal);
        Assert.Contains("root.LayoutUpdated += OnLayout;", Behaviour, StringComparison.Ordinal);
        Assert.Contains("if (Apply(root) > 0 || ++passes >= MaxPasses)", Behaviour, StringComparison.Ordinal);
        Assert.Contains("root.LayoutUpdated -= OnLayout;", Behaviour, StringComparison.Ordinal);

        // Pop-ups: a menu's presenter and a combo box's list are made after the event, so they are looked at again.
        Assert.Contains("VisualTreeHelper.GetOpenPopupsForXamlRoot(root)", Behaviour, StringComparison.Ordinal);
        Assert.Contains("DropDownOpened += OnDropDownOpened", Behaviour, StringComparison.Ordinal);
        Assert.Contains("menu.Opened +=", Behaviour, StringComparison.Ordinal);
        Assert.Contains("DispatcherQueuePriority.Low", Behaviour, StringComparison.Ordinal);
    }

    [Fact]
    public void Every_scroll_viewer_and_list_in_a_view_is_under_a_root_that_takes_the_behaviour()
    {
        // A source scan: no ScrollViewer or list of any view may be added without the behaviour, on it or on an ancestor.
        var views = Sources("*.xaml").Where(f => !f.EndsWith("App.xaml", StringComparison.OrdinalIgnoreCase)).ToList();
        var scrollers = views
            .SelectMany(f => XDocument.Load(f).Descendants().Where(e => Scrollers.Contains(e.Name.LocalName)).Select(e => (File: Path.GetFileName(f), Element: e)))
            .ToList();

        // The ones this guard was written for: the stack, the folder list, Settings, Search, the Recycle Bin, Welcome.
        string[] expected = ["MainWindow.xaml", "SearchPage.xaml", "RecycleBinPage.xaml", "SettingsPage.xaml", "WelcomePage.xaml"];
        Assert.All(expected, f => Assert.Contains(scrollers, s => s.File == f));
        Assert.Equal(2, scrollers.Count(s => s.File == "MainWindow.xaml" && s.Element.Name.LocalName == "ListView"));

        var uncovered = scrollers.Where(s => !s.Element.AncestorsAndSelf().Any(IsThemed))
            .Select(s => $"{s.File}: {s.Element.Name.LocalName} {(string?)s.Element.Attribute(XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml"))}".TrimEnd())
            .ToList();
        Assert.True(uncovered.Count == 0, "No ScrollBars.Themed on or above: " + string.Join(", ", uncovered));
    }

    [Fact]
    public void The_editors_own_scroller_and_every_menu_that_can_scroll_take_the_behaviour_too()
    {
        // The editor host's root: its RichEditBox's ScrollViewer is made when the card starts editing, which is after the
        // stack's walk has stopped (its bar is hidden by the editing card's height rule; the style is the same either way).
        XDocument host = XDocument.Load(Path.Join(Windows, "NoteEditorHost.xaml"));
        Assert.True(IsThemed(host.Descendants().Single(e => (string?)e.Attribute(XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml")) == "EditorRoot")));

        // A menu made in code is watched where it is made; one declared in XAML says what to do when it opens.
        foreach (string file in Sources("*.cs"))
        {
            string code = Regex.Replace(File.ReadAllText(file), @"^\s*//.*$", string.Empty, RegexOptions.Multiline);
            int made = Regex.Count(code, @"var menu = new MenuFlyout\b");
            int watched = Regex.Count(code, @"ScrollBars\.Watch\(menu\);");
            Assert.True(made == watched, $"{Path.GetFileName(file)}: {made} menus made in code, {watched} watched");
        }

        foreach (string file in Sources("*.xaml"))
        {
            Assert.All(XDocument.Load(file).Descendants().Where(e => e.Name.LocalName == "MenuFlyout"),
                menu => Assert.Equal("OnMenuOpened", (string?)menu.Attribute("Opened")));
        }

        Assert.Contains("ScrollBars.ApplyToOpenPopups(", File.ReadAllText(Path.Join(Windows, "MainWindow.xaml.cs")), StringComparison.Ordinal);
    }

    [Fact]
    public void Settings_keeps_its_gutter_because_its_controls_end_at_the_viewers_edge()
    {
        // The widened bar (12 px and its inset) would cover a toggle or a combo box at the right edge of a Settings row, so
        // the scroll area is padded by the strip. Lists and the stack overlay the bar on a row's or a card's own padding.
        // Moving the bar by key does not change this; DesignSystemGuardTests holds the size.
        XDocument settings = XDocument.Load(Path.Join(Windows, "SettingsPage.xaml"));
        XElement scroll = settings.Descendants().Single(e => e.Name.LocalName == "ScrollViewer");
        Assert.Equal("{StaticResource ScrollBarGutter}", (string?)scroll.Attribute("Padding"));
        Assert.True(IsThemed(scroll));
    }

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
