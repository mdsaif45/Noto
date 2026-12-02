using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace Noto.Windows.Tests;

/// <summary>
/// #326 in the source: the card being edited is at most 10 lines of the note's own text, its text beyond that is reached
/// by the caret, nothing scrolls inside a note, and the card's bar expands and collapses it. The arithmetic is
/// <c>NoteTextTests</c>'; what a real card does is Invoke-NoteStack.ps1's case 60 to show.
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
        Assert.Matches(@"_expanded = false;\s*_canExpand = false;\s*ApplyHeight\(\);\s*_text = Normalize\(markdown\);", Body(Host, "Load"));
    }

    [Fact]
    public void The_stack_no_longer_caps_the_editor_to_its_own_height()
    {
        Assert.DoesNotContain("EditingHeight", Window, StringComparison.Ordinal);
        Assert.DoesNotContain(".MaxHeight", Window, StringComparison.Ordinal);
        Assert.DoesNotContain("NoteList.SizeChanged", Window, StringComparison.Ordinal);
    }

    [Fact]
    public void A_note_has_no_scroll_bar_the_caret_and_the_wheel_move_its_text_and_the_wheel_then_chains_to_the_page()
    {
        // No bar and no scrolling of the user's own on the editor's scroller: from the style (no flash of a bar), and on
        // the scroller itself once its template is up.
        XDocument styles = XDocument.Load(Path.Join(Path.GetDirectoryName(Windows)!, "Noto.UI", "Styles", "FolderPane.xaml"));
        XElement style = styles.Descendants().Single(e => (string?)e.Attribute(X + "Key") == "NoteEditorStyle");
        Assert.Equal("Hidden", (string?)style.Elements().Single(e => (string?)e.Attribute("Property") == "ScrollViewer.VerticalScrollBarVisibility").Attribute("Value"));
        Assert.Equal("Disabled", (string?)style.Elements().Single(e => (string?)e.Attribute("Property") == "ScrollViewer.VerticalScrollMode").Attribute("Value"));

        Assert.Matches(@"_scroller = scroller;\s*HideOwnScrolling\(scroller\);", Body(Host, "FollowScrollOf"));
        string hide = Body(Height, "HideOwnScrolling");
        Assert.Contains("scroller.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;", hide, StringComparison.Ordinal);
        Assert.Contains("scroller.VerticalScrollMode = ScrollMode.Disabled;", hide, StringComparison.Ordinal);

        // The wheel over the editing card scrolls the note's own text while it can scroll that way (the decision is
        // NoteText.WheelTarget, in Core), by lines of the text and handled, so the page does not also move; at the note's
        // top or bottom, or with nothing to scroll, it is the page's: left unhandled it reaches the stack, and handled by
        // anything it is passed on. Never stops at a note it cannot scroll, never nested.
        Assert.Contains("NoteEditor.AddHandler(PointerWheelChangedEvent, new PointerEventHandler(OnPointerWheel), handledEventsToo: true);", Host, StringComparison.Ordinal);
        string wheel = Body(Height, "OnPointerWheel");
        Assert.Contains("NoteText.WheelTarget(NoteText.CanScroll(scroller.VerticalOffset, scroller.ScrollableHeight, delta), scroller.ScrollableHeight > 0) == WheelScrollTarget.Editor", wheel, StringComparison.Ordinal);
        Assert.Matches(@"ScrollNoteTo\(scroller, scroller\.VerticalOffset - \(delta / WheelNotch \* WheelLines \* line\)\);\s*e\.Handled = true;\s*return;", wheel);
        Assert.Contains("if (e.Handled && PageScroller() is { } page)", wheel, StringComparison.Ordinal);
        Assert.Contains("page.ChangeView(null, Math.Max(0, page.VerticalOffset - (delta * WheelStep)), null, disableAnimation: true)", wheel, StringComparison.Ordinal);
        Assert.DoesNotContain("if (!e.Handled ||", wheel, StringComparison.Ordinal);   // the PR's first version: every wheel went to the page

        // The caret moves the text: after a selection change, an edit and a caret placed, in the editor's own scroller.
        Assert.Matches(@"OnSelectionForToolbar\(\);\s*QueueCaretVisible\(\);", Host);
        Assert.Matches(@"QueueTaskMarks\(\);\s*QueueCaretVisible\(\);", Body(Host, "Commit"));
        Assert.Contains("QueueCaretVisible();", Body(Host, "PlaceCaret"), StringComparison.Ordinal);
        Assert.Contains("KeepCaretVisible();", Body(Host, "PlaceCaretAt"), StringComparison.Ordinal);

        string keep = Body(Height, "KeepCaretVisible");
        Assert.Contains("double target = caret.Top < offset ? caret.Top : caret.Bottom > offset + scroller.ViewportHeight ? caret.Bottom - scroller.ViewportHeight : offset;", keep, StringComparison.Ordinal);
        Assert.Contains("ScrollNoteTo(scroller, target);", keep, StringComparison.Ordinal);
        string move = Body(Height, "ScrollNoteTo");
        Assert.Contains("scroller.ChangeView(null, Math.Clamp(offset, 0, scroller.ScrollableHeight), null, disableAnimation: true)", move, StringComparison.Ordinal);
    }

    [Fact]
    public void The_card_bar_has_a_button_that_expands_and_collapses_hidden_not_disabled_and_named_for_what_it_does()
    {
        XElement bar = Named("CardBar");
        XElement button = Named("CardExpandButton");
        Assert.Contains(button, bar.Elements());

        Assert.Equal("{x:Bind ExpandVisibility, Mode=OneWay}", (string?)button.Attribute("Visibility"));
        Assert.Null(button.Attribute("IsEnabled"));
        Assert.Equal("{x:Bind ExpandName, Mode=OneWay}", (string?)button.Attribute("AutomationProperties.Name"));
        Assert.Equal("{x:Bind ExpandName, Mode=OneWay}", (string?)button.Attribute("ToolTipService.ToolTip"));
        Assert.Equal("OnExpandCardClick", (string?)button.Attribute("Click"));
        Assert.Equal("{x:Bind ExpandGlyph, Mode=OneWay}", (string?)button.Descendants().Single(e => e.Name.LocalName == "FontIcon").Attribute("Glyph"));

        // No chord: shortcuts.md has no free natural one for it.
        Assert.Null(button.Attribute("AutomationProperties.AcceleratorKey"));
        Assert.DoesNotContain(button.Descendants(), e => e.Name.LocalName == "KeyboardAccelerator");

        Assert.Contains("public Visibility ExpandVisibility => CanExpand ? Visibility.Visible : Visibility.Collapsed;", Card, StringComparison.Ordinal);
        Assert.Contains("public string ExpandName => IsExpanded ? $\"Show {NoteText.CollapsedLines} lines\" : \"Show full note\";", Card, StringComparison.Ordinal);
        Assert.Contains("public string ExpandGlyph => IsExpanded ? \"\\uE73F\" : \"\\uE740\";", Card, StringComparison.Ordinal);
    }

    [Fact]
    public void The_expanded_state_is_the_editing_sessions_never_stored_and_the_card_keeps_it_for_its_editor()
    {
        // Leaving editing resets it; nothing in the use cases or the stored note knows it.
        Assert.Matches(@"if \(!value\)\s*\{\s*IsExpanded = false;\s*CanExpand = false;\s*\}", Card);
        string[] stored = [Path.Join(Path.GetDirectoryName(Windows)!, "Noto.UseCases"), Path.Join(Path.GetDirectoryName(Windows)!, "Noto.Core"), Path.Join(Path.GetDirectoryName(Windows)!, "Noto.Infrastructure")];
        Assert.DoesNotMatch(@"IsExpanded|CanExpand", string.Join('\n', stored.SelectMany(d => Directory.EnumerateFiles(d, "*.cs", SearchOption.AllDirectories)).Select(File.ReadAllText)));

        // The card's state is set on its editor when the editor is made, before the editor's changes are listened to.
        Assert.Matches(@"host\.Expanded = card\.IsExpanded;\s*host\.ExpansionChanged -= OnEditorExpansionChanged;\s*host\.ExpansionChanged \+= OnEditorExpansionChanged;", Body(Window, "AttachEditor"));
        Assert.Contains("host.ExpansionChanged -= OnEditorExpansionChanged;", Body(Window, "OnEditorHostUnloaded"), StringComparison.Ordinal);

        string changed = Body(Window, "OnEditorExpansionChanged");
        Assert.Contains("card.IsExpanded = host.Expanded;", changed, StringComparison.Ordinal);
        Assert.Contains("card.CanExpand = host.CanExpand;", changed, StringComparison.Ordinal);

        // The button toggles the editor and gives it its focus back; collapsing shows the card in the stack again.
        string click = Body(Window, "OnExpandCardClick");
        Assert.Matches(@"host\.Expanded = !host\.Expanded;\s*host\.TakeFocus\(\);", click);
        Assert.Contains("NoteList.ScrollIntoView(card)", click, StringComparison.Ordinal);
    }

    [Fact]
    public void Whether_there_is_more_to_show_is_read_after_layout_and_a_note_that_became_short_is_collapsed()
    {
        Assert.Matches(@"UpdateExpansion\(\);\s*NoteEditor\.LayoutUpdated -= PlaceTaskMarks;", Body(Host, "PlaceTaskMarks"));

        string update = Body(Height, "UpdateExpansion");
        Assert.Contains("NoteText.Overflows(scroller.ExtentHeight, collapsed, _lineHeight)", update, StringComparison.Ordinal);
        Assert.Matches(@"if \(!overflows && _expanded\)\s*\{\s*_expanded = false;\s*ApplyHeight\(\);", update);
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
