using System.Text.RegularExpressions;
using System.Xml.Linq;
using Noto.UI.Layout;
using Xunit;

namespace Noto.Windows.Tests;

/// <summary>
/// Folders beside notes in a wide drawer (ADR-016, amended for the redesign's phase 7): the same two surfaces, only placed, by
/// one method; what is typed is never made again. What it looks like and does on screen is Invoke-Wide.ps1's.
/// </summary>
public sealed class WidePaneGuardTests
{
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly string Windows = Path.GetDirectoryName(SourcePath("src", "Noto.Windows", "App.xaml.cs"))!;
    private static readonly string Ui = Path.GetDirectoryName(Path.GetDirectoryName(SourcePath("src", "Noto.UI", "Tokens", "Tokens.xaml")))!;
    private static readonly XDocument MainXaml = XDocument.Load(Path.Join(Windows, "MainWindow.xaml"));
    private static readonly XDocument Tokens = XDocument.Load(Path.Join(Ui, "Tokens", "Tokens.xaml"));
    private static readonly string Panes = Code(Path.Join(Windows, "MainWindow.Panes.cs"));
    private static readonly string Main = Code(Path.Join(Windows, "MainWindow.xaml.cs"));

    [Fact]
    public void One_method_places_the_surfaces_and_no_other_shows_or_hides_them()
    {
        var elsewhere = Directory.EnumerateFiles(Windows, "MainWindow*.cs")
            .Where(f => Path.GetFileName(f) != "MainWindow.Panes.cs")
            .Where(f => Regex.IsMatch(Code(f), @"\b(PaneRoot|NoteRoot)\.Visibility\s*=[^=]"))
            .Select(Path.GetFileName)
            .ToList();
        Assert.True(elsewhere.Count == 0, "A surface is shown or hidden outside ArrangePanes: " + string.Join(", ", elsewhere));

        string arrange = Body(Panes, "ArrangePanes");
        Assert.Contains("bool beside = _wide && (folder || bin);", arrange, StringComparison.Ordinal);
        Assert.Contains("PaneRoot.Visibility = When(!covered && (beside || !(folder || bin)));", arrange, StringComparison.Ordinal);
        Assert.Contains("NoteRoot.Visibility = When(!covered && folder && !bin);", arrange, StringComparison.Ordinal);
        Assert.Contains("DrawerLayout.PaneWidth", arrange, StringComparison.Ordinal);
    }

    [Fact]
    public void The_two_surfaces_are_siblings_in_two_columns_so_none_is_moved_or_made_again()
    {
        XElement pane = Named("PaneRoot");
        XElement notes = Named("NoteRoot");
        Assert.Same(pane.Parent, notes.Parent);
        Assert.Equal(["PaneColumn", null], pane.Parent!.Element(Xaml + "Grid.ColumnDefinitions")!.Elements().Select(c => (string?)c.Attribute(X + "Name")));
        Assert.Equal("2", (string?)pane.Attribute("Grid.ColumnSpan"));
        Assert.Equal("2", (string?)notes.Attribute("Grid.ColumnSpan"));

        // Crossing the boundary closes no editor and ends no edit: the text, the caret and the undo are the same control's.
        Assert.DoesNotMatch(@"TryEndEdit|TrySaveCard|LeaveEditor|SetEditing|Children\.(Add|Remove)", Body(Panes, "OnDrawerLayoutChanged"));
        Assert.DoesNotMatch(@"TryEndEdit|Children\.(Add|Remove)", Body(Panes, "ArrangePanes"));
    }

    [Fact]
    public void Side_by_side_the_chosen_folder_is_opened_with_the_keyboard_left_in_the_folders()
    {
        Assert.Contains("FollowSelection();", Body(Main, "OnFolderSelectionChanged"), StringComparison.Ordinal);

        string follow = Body(Panes, "FollowSelection");
        Assert.Contains("!IsSideBySide || _dragging is not null", follow, StringComparison.Ordinal);
        Assert.Contains("EnterFolder(takeFocus: false);", follow, StringComparison.Ordinal);

        // Escape, Back and All folders go to the folder in the pane, which stays open; elsewhere they leave it.
        Assert.Matches(@"if \(IsSideBySide && folderId is not null\)\s*\{\s*FocusRow\(folderId\);\s*return;\s*\}\s*_ = CloseOpenFolder\(\);", Body(Main, "LeaveFolder"));
        Assert.StartsWith("{\n        if (!TryEndEdit())\n        {\n            return false;", Body(Main, "CloseOpenFolder").ReplaceLineEndings("\n"), StringComparison.Ordinal);

        // The open folder is deleted with what was typed in it saved first.
        string delete = Body(Main, "DeleteFolder");
        Assert.True(delete.IndexOf("!CloseOpenFolder()", StringComparison.Ordinal) is > 0 and var closed && closed < delete.IndexOf("Bin.DeleteFolder(", StringComparison.Ordinal));
    }

    [Fact]
    public void The_pane_is_the_Settings_windows_pane_and_its_open_row_is_a_card_with_a_stronger_name()
    {
        Assert.Equal(LayoutRules.Pane.ToString(System.Globalization.CultureInfo.InvariantCulture), Token("SettingsPaneWidth"));
        Assert.Equal("{ThemeResource SurfacePaneBrush}", (string?)Named("PaneFill").Attribute("Background"));
        Assert.Equal("Collapsed", (string?)Named("PaneFill").Attribute("Visibility"));
        Assert.Equal('-' + Token("PanePadding"), Token("PaneBleed"));

        XElement style = XDocument.Load(Path.Join(Ui, "Styles", "FolderRow.xaml")).Descendants(Xaml + "Style").Single(s => (string?)s.Attribute(X + "Key") == "FolderPaneRowStyle");
        foreach (string state in new[] { "Selected", "PointerOverSelected", "PressedSelected" })
        {
            var set = style.Descendants(Xaml + "VisualState").Single(s => (string?)s.Attribute(X + "Name") == state).Descendants(Xaml + "Setter")
                .ToDictionary(s => (string)s.Attribute("Target")!, s => (string?)s.Attribute("Value"));
            Assert.Equal("{ThemeResource SurfaceCardSelectedBrush}", set["Root.Background"]);
            Assert.Equal("{StaticResource FontWeightEmphasis}", set["Content.FontWeight"]);
        }

        Assert.Contains(style.Descendants(Xaml + "Border"), b => (string?)b.Attribute(X + "Name") == "FocusRing");

        // The rename box starts where the name does: the row's padding, its icon and the gap, less the box's own padding of 10.
        Assert.Equal("26,0,0,0", Token("PaneRowEditorInset"));
        Assert.Contains("IsSideBySide ? \"PaneRowEditorInset\" : \"RowEditorInset\"", Body(Main, "PlaceRenameEditor"), StringComparison.Ordinal);
    }

    private static XElement Named(string name) => MainXaml.Descendants().Single(e => (string?)e.Attribute(X + "Name") == name);

    private static string Token(string key) => Tokens.Root!.Elements().Single(e => (string?)e.Attribute(X + "Key") == key).Value;

    private static string Code(string path) => Regex.Replace(File.ReadAllText(path), @"^\s*//.*$", string.Empty, RegexOptions.Multiline);

    private static string Body(string source, string method)
    {
        Match declaration = Regex.Match(source, $@"(private|internal|public)(?: static)? [\w<>?,\[\]. ]+? {method}\(");
        Assert.True(declaration.Success, $"Not found: {method}");
        int open = source.IndexOf('{', declaration.Index);
        int depth = 0;

        for (int i = open; i < source.Length; i++)
        {
            depth += source[i] switch { '{' => 1, '}' => -1, _ => 0 };
            if (depth == 0)
            {
                return source[open..(i + 1)];
            }
        }

        throw new InvalidOperationException($"Unclosed: {method}");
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
