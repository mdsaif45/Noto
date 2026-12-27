using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace Noto.Windows.Tests;

/// <summary>
/// F6 (#149) in the source: a folded card says how much it hides and unfolds in one click; the card being edited folds
/// from its bar. What a real card does is Invoke-NoteStack.ps1's case 47 to show.
/// </summary>
public sealed class FoldPillGuardTests
{
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";
    private static readonly string Window = File.ReadAllText(SourcePath("src", "Noto.Windows", "MainWindow.xaml.cs"));
    private static readonly XDocument Template = XDocument.Load(SourcePath("src", "Noto.Windows", "MainWindow.xaml"));
    private static readonly string Card = File.ReadAllText(SourcePath("src", "Noto.Windows", "NoteCard.cs"));

    [Fact]
    public void A_folded_card_shows_its_hidden_lines_on_a_pill_that_unfolds_it()
    {
        XElement pill = Named("UnfoldPill");

        Assert.Equal("{x:Bind UnfoldPillVisibility, Mode=OneWay}", (string?)pill.Attribute("Visibility"));
        Assert.Equal("{x:Bind HiddenLinesText, Mode=OneWay}", (string?)pill.Descendants().Single(e => e.Name.LocalName == "TextBlock").Attribute("Text"));
        Assert.Matches(@"1 => ""1 more line"",\s*int hidden => \$""\{hidden\} more lines"",", Card);
        Assert.Equal("{x:Bind UnfoldName, Mode=OneWay}", (string?)pill.Attribute("AutomationProperties.Name"));
        Assert.Equal("OnUnfoldPillClick", (string?)pill.Attribute("Click"));
        Assert.Equal("Unfold (Ctrl+Alt+Right or Alt+Shift+Right)", (string?)pill.Attribute("ToolTipService.ToolTip"));
        Assert.Equal("Control+Alt+Right or Alt+Shift+Right", (string?)pill.Attribute("AutomationProperties.AcceleratorKey"));
        Assert.Contains("FoldCard(card.Id, folded: false);", Handler("OnUnfoldPillClick"), StringComparison.Ordinal);

        // Counted by the domain's title rule, and only while folded: typing in an unfolded note never counts lines.
        Assert.Contains("public int HiddenLines => IsFolded ? NoteTitle.LinesBelow(Content) : 0;", Card, StringComparison.Ordinal);
        Assert.Contains("RowState.Of(IsPinned, IsFolded, HiddenLines,", Card, StringComparison.Ordinal);
    }

    [Fact]
    public void The_card_being_edited_folds_from_its_bar_through_the_keys_own_path()
    {
        XElement fold = Named("CardFoldButton");

        Assert.Equal("Fold", (string?)fold.Attribute("AutomationProperties.Name"));
        Assert.Equal("OnFoldCardClick", (string?)fold.Attribute("Click"));

        // Both keys are named (#202): Narrator takes Ctrl+Alt+Left, and Alt+Shift+Left is the one that works with it on.
        Assert.Equal("Fold (Ctrl+Alt+Left or Alt+Shift+Left)", (string?)fold.Attribute("ToolTipService.ToolTip"));
        Assert.Equal("Control+Alt+Left or Alt+Shift+Left", (string?)fold.Attribute("AutomationProperties.AcceleratorKey"));
        Assert.Contains("FoldCard(card.Id, folded: true);", Handler("OnFoldCardClick"), StringComparison.Ordinal);
    }

    [Fact]
    public void A_card_that_starts_editing_is_unfolded_in_its_view_through_the_one_place_it_starts()
    {
        // #323: BeginEdit unfolds the note in the store and the session; the card's own view model is told in
        // SetEditing, so the pill and the chevron (bound to IsFolded) are gone before the editor shows.
        string editing = Handler("SetEditing");
        Assert.Matches(@"if \(editing && card\.IsFolded\)\s*\{\s*ShowFolded\(card, folded: false\);\s*\}\s*card\.IsEditing = editing;", editing);

        // The row's state follows with it, as Fold's does: both go through the one helper.
        Assert.Matches(@"card\.IsFolded = folded;\s*if \(NoteList\.ContainerFromItem\(card\) is ListViewItem container\)\s*\{\s*Accessible\.SetRowState\(container, card\.HelpText\);", Handler("ShowFolded"));
        Assert.Contains("ShowFolded(card, folded);", Handler("FoldCard"), StringComparison.Ordinal);

        // Every way a card starts editing is one of two: EditCard (BeginEdit, then SetEditing), or a rebuild of the
        // cards from the session (new note, move, drop, pin), which carries the session's fold.
        Assert.Single(Regex.Matches(Window, @"_stack\.BeginEdit\("));
        Assert.Matches(@"_stack\.BeginEdit\(NoteId\.From\(id\)\);[\s\S]*?SetEditing\(id, true\);\s*StartEditor\(id, caret\);", Handler("EditCard"));
        // A switch makes the new card's editor on the next tick (#337), through the same SetEditing.
        Assert.Matches(@"SetEditing\(id, true\);\s*StartEditor\(id, caret\);", Handler("FinishSwitch"));
        Assert.Equal(2, Regex.Count(Window, @"SetEditing\([^)]*true\)"));
        Assert.Matches(@"string\? editing = _stack\.Editing is \{ \} current \? current\.Value : null;[\s\S]*?new NoteCard\(note, note\.Id\.Value == editing\)", Handler("ShowCards"));

        // The pill and the chevron show for a folded card only: IsFolded drives both, so one change hides both.
        // The chevron is the marker of a folded card with nothing below its title; one that hides lines says how many instead.
        Assert.Contains("public Visibility FoldedMarkerVisibility => IsFolded && HiddenLines == 0 ? Visibility.Visible : Visibility.Collapsed;", Card, StringComparison.Ordinal);
        Assert.Contains("public int HiddenLines => IsFolded ?", Card, StringComparison.Ordinal);
        Assert.Matches(@"Changed\(nameof\(FoldedMarkerVisibility\)\);", Card);
        Assert.Matches(@"Changed\(nameof\(UnfoldPillVisibility\)\);", Card);
    }

    private static XElement Named(string name) => Template.Descendants().Single(e => (string?)e.Attribute(X + "Name") == name);

    private static string Handler(string name)
    {
        int start = Window.IndexOf($"private void {name}(", StringComparison.Ordinal);
        Assert.True(start >= 0, $"Not found: {name}");
        return Window[start..Window.IndexOf("\n    }\n", start, StringComparison.Ordinal)];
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
