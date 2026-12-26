using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace Noto.Windows.Tests;

/// <summary>
/// #327 in the source: every popup Noto opens takes Noto's theme, in one place (<c>PopupTheme.Themed</c>), because the
/// window's content is pinned Dark and the framework's text menu was drawn in that theme over a Light card. What the
/// menu is drawn as is Invoke-Visual.ps1's case 24.
/// </summary>
public sealed partial class PopupThemeGuardTests
{
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly string Windows = Path.GetDirectoryName(SourcePath("src", "Noto.Windows", "PopupTheme.cs"))!;

    // A flyout made in code. A MenuFlyoutItem, a sub-item or a separator is not one: the boundary after the name says so.
    [GeneratedRegex(@"new\s+(MenuFlyout|Flyout|TextCommandBarFlyout|CommandBarFlyout)\b")]
    private static partial Regex FlyoutCreation();

    [Fact]
    public void Every_flyout_made_in_code_goes_through_Themed()
    {
        var made = new List<string>();
        var plain = new List<string>();

        foreach (string path in Directory.EnumerateFiles(Windows, "*.cs"))
        {
            string source = File.ReadAllText(path);

            foreach (Match creation in FlyoutCreation().Matches(source))
            {
                int end = source.IndexOf(';', creation.Index);
                string statement = source[creation.Index..(end + 1)];
                string where = $"{Path.GetFileName(path)}: {statement.ReplaceLineEndings(" ")}";

                made.Add(where);
                if (!statement.Contains(".Themed()", StringComparison.Ordinal))
                {
                    plain.Add(where);
                }
            }
        }

        // The audit: 7 in MainWindow.xaml.cs, AskFolder, FolderHistory, the header's More, the Recycle Bin's two and the editor's two text menus.
        Assert.Equal(13, made.Count);
        Assert.Empty(plain);
    }

    [Fact]
    public void A_flyout_declared_in_xaml_themes_itself_when_it_opens()
    {
        string code = string.Concat(Directory.EnumerateFiles(Windows, "*.cs").Select(File.ReadAllText));
        var declared = new List<XElement>();

        foreach (string path in Directory.EnumerateFiles(Windows, "*.xaml"))
        {
            declared.AddRange(XDocument.Load(path).Descendants().Where(e => e.Name.Namespace == Xaml && e.Name.LocalName is "MenuFlyout" or "Flyout" or "TextCommandBarFlyout" or "CommandBarFlyout"));
        }

        Assert.Equal(2, declared.Count);   // the card's Format menu and the New note button's menu

        foreach (XElement flyout in declared)
        {
            string handler = (string?)flyout.Attribute("Opening") ?? throw new Xunit.Sdk.XunitException("A flyout in XAML needs an Opening handler that calls Themed().");
            Match method = Regex.Match(code, @"void\s+" + handler + @"\(");

            Assert.True(method.Success, handler);
            Assert.Contains(".Themed()", code.Substring(method.Index, Math.Min(300, code.Length - method.Index)), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void The_editors_context_and_selection_menus_are_themed()
    {
        string images = File.ReadAllText(Path.Join(Windows, "NoteEditorHost.Images.cs"));

        Assert.Contains("NoteEditor.ContextFlyout = (NoteEditor.ContextFlyout ?? new TextCommandBarFlyout()).Themed();", images, StringComparison.Ordinal);
        Assert.Contains("NoteEditor.SelectionFlyout = (NoteEditor.SelectionFlyout ?? new TextCommandBarFlyout()).Themed();", images, StringComparison.Ordinal);
    }

    [Fact]
    public void The_helper_gives_an_opened_flyout_presenter_the_theme_of_its_target_and_leaves_other_popups_alone()
    {
        string helper = File.ReadAllText(Path.Join(Windows, "PopupTheme.cs"));

        Assert.Contains("flyout.Opened -= OnOpened;", helper, StringComparison.Ordinal);
        Assert.Contains("flyout.Opened += OnOpened;", helper, StringComparison.Ordinal);
        Assert.Contains("ElementTheme theme = target.ActualTheme;", helper, StringComparison.Ordinal);
        Assert.Contains("VisualTreeHelper.GetOpenPopupsForXamlRoot(root)", helper, StringComparison.Ordinal);
        Assert.Contains("element is FlyoutPresenter or MenuFlyoutPresenter or CommandBar", helper, StringComparison.Ordinal);
        Assert.Contains("child.RequestedTheme = theme;", helper, StringComparison.Ordinal);

        // The text menu's acrylic follows the window content, pinned Dark, so it is taken away and the menu is opaque.
        Assert.Contains("bar.SystemBackdrop = null;", helper, StringComparison.Ordinal);
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        string[] behind = XDocument.Load(SourcePath("src", "Noto.UI", "Themes", "Colors.xaml")).Descendants()
            .Where(e => (string?)e.Attribute(x + "Key") == "CommandBarFlyoutBackground").Select(e => (string?)e.Attribute("ResourceKey") ?? string.Empty).ToArray();
        Assert.Equal(["SurfaceFloatingBrush", "SurfaceFloatingBrush", "SurfaceFloatingBrush"], behind);

        // Never the note's colour: a menu is neutral over a coloured card.
        Assert.DoesNotContain("NotePalette", helper, StringComparison.Ordinal);

        // The format bar is a Popup in the editor's tree: it follows the tree, and an explicit theme would freeze it.
        Assert.DoesNotContain("RequestedTheme", File.ReadAllText(Path.Join(Windows, "NoteEditorHost.xaml")), StringComparison.Ordinal);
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
