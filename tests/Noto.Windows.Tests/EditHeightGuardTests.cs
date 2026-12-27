using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace Noto.Windows.Tests;

/// <summary>
/// #326 and #340 in the source: the card being edited is at most 10 lines of the note's own text, a longer note scrolls
/// inside its card by the wheel, touch, pen and the caret, it opens at its top, and the card's bar always has the button that
/// expands and collapses it. The arithmetic is <c>NoteTextTests</c>'; what a real card does is Invoke-NoteStack.ps1's
/// cases 60 and 62 to show.
/// </summary>
public sealed class EditHeightGuardTests
{
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";
    private static readonly string Windows = Path.GetDirectoryName(SourcePath("src", "Noto.Windows", "App.xaml.cs"))!;
    private static readonly string Host = Code(Path.Join(Windows, "NoteEditorHost.xaml.cs"));
    private static readonly string Height = Code(Path.Join(Windows, "NoteEditorHost.Height.cs"));
    private static readonly string Window = Code(Path.Join(Windows, "MainWindow.xaml.cs"));
    private static readonly string Card = Code(Path.Join(Windows, "NoteCard.cs"));
    private static readonly XDocument Template = XDocument.Load(Path.Join(Windows, "MainWindow.xaml"));

    [Fact]
    public void The_editor_is_capped_at_ten_lines_of_the_note_text_and_uncapped_only_when_expanded()
    {
        Assert.Contains("MaxHeight = NoteText.EditHeight(NoteText.CollapsedLines, _lineHeight, _expanded);", Body(Height, "ApplyHeight"), StringComparison.Ordinal);

        // A line is what the text is styled with: the size, the family, and the two spacing presets (#234), and the font's
        // own height only for Normal, measured from the same family and size.
        // The one measure (NoteSpacing.EffectiveLine) is the read view's too (#339): a card reads and edits in one pitch.
        Assert.Contains("NoteSpacing.EffectiveLine(_mode == NoteMode.Code ? new FontFamily(CodeFont) : FontFamily, FontSize)", Height, StringComparison.Ordinal);
        string measure = Body(File.ReadAllText(Path.Join(Windows, "NoteSpacing.cs")), "EffectiveLine");
        Assert.Contains("NoteText.EffectiveLineHeight(LineHeight, Paragraphs, size, own)", measure, StringComparison.Ordinal);
        Assert.Contains("if (LineMultiple <= 0)", measure, StringComparison.Ordinal);
        Assert.Contains("FontFamily = family, FontSize = size", measure, StringComparison.Ordinal);

        // Every way the text's look changes (size, family, spacing, theme, mode) restyles all, which sets the height again;
        // a note starts collapsed.
        Assert.Matches(@"ApplyHeight\(\);\s*_selection = CurrentSelection\(\);\s*Restyle\(\(0, _text\.Length\)\);", Body(Host, "RestyleAll"));
        Assert.Matches(@"_expanded = false;\s*ApplyHeight\(\);\s*_text = Normalize\(markdown\);", Body(Host, "Load"));
    }

    [Fact]
    public void The_stack_no_longer_caps_the_editor_to_its_own_height()
    {
        Assert.DoesNotContain("EditingHeight", Window, StringComparison.Ordinal);
        Assert.DoesNotContain(".MaxHeight", Window, StringComparison.Ordinal);
        Assert.DoesNotContain("NoteList.SizeChanged", Window, StringComparison.Ordinal);
    }

    [Fact]
    public void A_note_scrolls_inside_its_card_its_scroller_is_enabled_with_no_bar_and_the_host_moves_it_by_the_wheel()
    {
        // The scroller stays Enabled (a Disabled one does not take ChangeView) with its bar hidden: from the style (no
        // flash of a bar), and on the scroller itself once its template is up.
        XDocument styles = XDocument.Load(Path.Join(Path.GetDirectoryName(Windows)!, "Noto.UI", "Styles", "FolderPane.xaml"));
        XElement style = styles.Descendants().Single(e => (string?)e.Attribute(X + "Key") == "NoteEditorStyle");
        Assert.Equal("Hidden", (string?)style.Elements().Single(e => (string?)e.Attribute("Property") == "ScrollViewer.VerticalScrollBarVisibility").Attribute("Value"));
        Assert.Equal("Enabled", (string?)style.Elements().Single(e => (string?)e.Attribute("Property") == "ScrollViewer.VerticalScrollMode").Attribute("Value"));

        Assert.Matches(@"_scroller = scroller;\s*ConfigureScroller\(scroller\);", Body(Host, "FollowScrollOf"));
        string configure = Body(Height, "ConfigureScroller");
        Assert.Contains("scroller.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;", configure, StringComparison.Ordinal);
        Assert.Contains("scroller.VerticalScrollMode = ScrollMode.Enabled;", configure, StringComparison.Ordinal);
        Assert.DoesNotContain("ScrollMode.Disabled", Height + Host, StringComparison.Ordinal);
        Assert.DoesNotContain("HideOwnScrolling", Height + Host, StringComparison.Ordinal);

        // The wheel is taken below the scroller (its scroll content presenter), so it runs before the scroller's own wheel
        // handling, and is handled there: the note moves about three lines a notch, or the page when the note cannot move.
        Assert.Contains("WheelSurface(scroller).AddHandler(PointerWheelChangedEvent, new PointerEventHandler(OnPointerWheel), handledEventsToo: false);", Body(Host, "FollowScrollOf"), StringComparison.Ordinal);
        Assert.DoesNotContain("NoteEditor.AddHandler(PointerWheelChangedEvent", Host, StringComparison.Ordinal);
        string surface = Body(Height, "WheelSurface");
        Assert.Contains("scroller.ApplyTemplate()", surface, StringComparison.Ordinal);
        Assert.Contains("ScrollContentPresenter", surface, StringComparison.Ordinal);

        string wheel = Body(Height, "OnPointerWheel");
        Assert.Contains("NoteText.WheelTarget(scroller.VerticalOffset, scroller.ScrollableHeight, properties.MouseWheelDelta, _lineHeight)", wheel, StringComparison.Ordinal);
        Assert.Contains("scroller.ChangeView(null, target, null, disableAnimation: true)", wheel, StringComparison.Ordinal);
        Assert.Contains("page.ChangeView(null, Math.Max(0, page.VerticalOffset - (properties.MouseWheelDelta * WheelStep)), null, disableAnimation: true)", wheel, StringComparison.Ordinal);
        Assert.Equal(2, Regex.Count(wheel, @"e\.Handled = true;"));
        Assert.Contains("properties.IsHorizontalMouseWheel", wheel, StringComparison.Ordinal);

        // The caret moves the text: after a selection change, an edit and a caret placed, in the editor's own scroller.
        Assert.Matches(@"OnSelectionForToolbar\(\);\s*QueueCaretVisible\(\);", Host);
        Assert.Matches(@"QueueTaskMarks\(\);\s*QueueCaretVisible\(\);", Body(Host, "Commit"));
        Assert.Contains("QueueCaretVisible();", Body(Host, "PlaceCaret"), StringComparison.Ordinal);
        Assert.Contains("KeepCaretVisible();", Body(Host, "PlaceCaretAt"), StringComparison.Ordinal);

        string keep = Body(Height, "KeepCaretVisible");
        Assert.Contains("double target = caret.Top < offset ? caret.Top : caret.Bottom > offset + scroller.ViewportHeight ? caret.Bottom - scroller.ViewportHeight : offset;", keep, StringComparison.Ordinal);
        Assert.Contains("scroller.ChangeView(null, Math.Max(0, target), null, disableAnimation: true)", keep, StringComparison.Ordinal);
        Assert.DoesNotContain("VerticalScrollMode", keep, StringComparison.Ordinal);
    }

    [Fact]
    public void A_card_opened_by_a_click_Enter_F2_or_the_menu_shows_the_note_from_its_top_the_caret_at_its_start()
    {
        Assert.Contains("EditCard(card.Id, CaretPlacement.Start);", Body(Window, "OnNoteListTapped"), StringComparison.Ordinal);
        Assert.DoesNotContain("CaretPlacement.End", Body(Window, "OnNoteListTapped"), StringComparison.Ordinal);
        Assert.Contains("EditCard(card.Id, CaretPlacement.Start);", Body(Window, "OnNoteListPreviewKeyDown"), StringComparison.Ordinal);
        Assert.Contains("MenuItem(\"Edit\", \"Enter\", () => EditCard(card.Id, CaretPlacement.Start))", Window, StringComparison.Ordinal);
        Assert.DoesNotContain("EditCard(card.Id, CaretPlacement.End)", Window, StringComparison.Ordinal);

        // Ctrl+Alt+Up and Down keep their direction: onto the next card at its start, onto the previous at its end.
        Assert.Contains("EditCard(next.Value, leave == EditorLeave.Next ? CaretPlacement.Start : CaretPlacement.End);", Window, StringComparison.Ordinal);

        // Start is offset 0, scrolled into view, and the host's own caret following brings the note to its top.
        string place = Body(Host, "PlaceCaret");
        Assert.Contains("int at = placement == CaretPlacement.Start ? 0 : _text.Length;", place, StringComparison.Ordinal);
        Assert.Contains("NoteEditor.Document.Selection.ScrollIntoView(PointOptions.None);", place, StringComparison.Ordinal);
    }

    [Fact]
    public void The_card_bar_always_has_a_button_that_expands_and_collapses_enabled_and_named_for_what_it_does()
    {
        XElement bar = Named("CardBar");
        XElement button = Named("CardExpandButton");
        Assert.Contains(button, bar.Descendants());

        // Always there, never disabled, whatever the note's length (#340): no visibility and no enabled binding.
        Assert.Null(button.Attribute("Visibility"));
        Assert.Null(button.Attribute("IsEnabled"));
        Assert.Equal("{x:Bind ExpandName, Mode=OneWay}", (string?)button.Attribute("AutomationProperties.Name"));
        Assert.Equal("{x:Bind ExpandName, Mode=OneWay}", (string?)button.Attribute("ToolTipService.ToolTip"));
        Assert.Equal("OnExpandCardClick", (string?)button.Attribute("Click"));
        Assert.Equal("{x:Bind ExpandGlyph, Mode=OneWay}", (string?)button.Descendants().Single(e => e.Name.LocalName == "FontIcon").Attribute("Glyph"));

        // No chord: shortcuts.md has no free natural one for it.
        Assert.Null(button.Attribute("AutomationProperties.AcceleratorKey"));
        Assert.DoesNotContain(button.Descendants(), e => e.Name.LocalName == "KeyboardAccelerator");

        Assert.DoesNotContain("ExpandVisibility", Card + File.ReadAllText(Path.Join(Windows, "MainWindow.xaml")), StringComparison.Ordinal);
        Assert.Contains("public string ExpandName => IsExpanded ? $\"Show {NoteText.CollapsedLines} lines\" : \"Show full note\";", Card, StringComparison.Ordinal);
        Assert.Contains("public string ExpandGlyph => IsExpanded ? Icons.Collapse : Icons.Expand;", Card, StringComparison.Ordinal);
    }

    [Fact]
    public void The_expanded_state_is_the_editing_sessions_never_stored_and_the_card_keeps_it_for_its_editor()
    {
        // Leaving editing resets it; nothing in the use cases or the stored note knows it.
        Assert.Matches(@"if \(!value\)\s*\{\s*IsExpanded = false;\s*\}", Card);
        string[] stored = [Path.Join(Path.GetDirectoryName(Windows)!, "Noto.UseCases"), Path.Join(Path.GetDirectoryName(Windows)!, "Noto.Core"), Path.Join(Path.GetDirectoryName(Windows)!, "Noto.Infrastructure")];
        Assert.DoesNotMatch(@"IsExpanded|CanExpand", string.Join('\n', stored.SelectMany(d => Directory.EnumerateFiles(d, "*.cs", SearchOption.AllDirectories)).Select(File.ReadAllText)));

        // The card's state is set on its editor when the editor is made, before the editor's changes are listened to.
        Assert.Matches(@"host\.Expanded = card\.IsExpanded;\s*host\.ExpansionChanged -= OnEditorExpansionChanged;\s*host\.ExpansionChanged \+= OnEditorExpansionChanged;", Body(Window, "AttachEditor"));
        Assert.Contains("host.ExpansionChanged -= OnEditorExpansionChanged;", Body(Window, "OnEditorHostUnloaded"), StringComparison.Ordinal);

        Assert.Contains("card.IsExpanded = host.Expanded;", Body(Window, "OnEditorExpansionChanged"), StringComparison.Ordinal);

        // The button toggles the editor and gives it its focus back; collapsing shows the card in the stack again.
        string click = Body(Window, "OnExpandCardClick");
        Assert.Matches(@"host\.Expanded = !host\.Expanded;\s*host\.TakeFocus\(\);", click);
        Assert.Contains("NoteList.ScrollIntoView(card)", click, StringComparison.Ordinal);
    }

    [Fact]
    public void Nothing_decides_whether_a_note_is_long_enough_to_expand()
    {
        // The button is always there (#340): no measure after layout, no short-note collapse, no flag for the bar.
        string everything = Host + Height + Window + Card;
        Assert.DoesNotContain("UpdateExpansion", everything, StringComparison.Ordinal);
        Assert.DoesNotContain("Overflows", everything, StringComparison.Ordinal);
        Assert.DoesNotContain("CanExpand", everything, StringComparison.Ordinal);
        Assert.DoesNotContain("_canExpand", everything, StringComparison.Ordinal);
    }

    private static XElement Named(string name) => Template.Descendants().Single(e => (string?)e.Attribute(X + "Name") == name);

    private static string Code(string path) => Regex.Replace(File.ReadAllText(path), @"^\s*//.*$", string.Empty, RegexOptions.Multiline);

    private static string Body(string source, string method)
    {
        var declaration = Regex.Match(source, $@"(private|internal)(?: static)? [\w<>?,\[\] ]+? {method}\(");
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
