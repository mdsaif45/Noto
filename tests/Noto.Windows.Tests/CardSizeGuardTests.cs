using System.Text.RegularExpressions;
using Xunit;

namespace Noto.Windows.Tests;

/// <summary>
/// The card model (#339, ADR-016 §2) in the source: a card that is not being edited shows at most 5 lines, one cap for
/// every block with nothing about pictures in it; one click edits it at 10 lines (#326); the mini view is entered by
/// buttons. The arithmetic is <c>NoteTextTests</c>'; the removal of the double click is <c>NoteStackGuardTests</c>'; what a
/// real card measures is Invoke-NoteStack.ps1's case 62 to show.
/// </summary>
public sealed class CardSizeGuardTests
{
    private static readonly string Windows = Path.GetDirectoryName(SourcePath("src", "Noto.Windows", "App.xaml.cs"))!;
    private static readonly string Root = Path.GetDirectoryName(Path.GetDirectoryName(Windows))!;
    private static readonly string ReadView = Code(Path.Join(Windows, "MarkdownReadView.cs"));
    private static readonly string Docs = Path.Join(Root, "docs");

    [Fact]
    public void The_read_view_is_capped_at_five_lines_of_the_note_text_and_not_when_it_is_printed()
    {
        Assert.Matches(
            @"private void ApplyCap\(\) =>\s*MaxHeight = _paper is null && IsCard\s*\? NoteText\.ReadHeight\(NoteText\.ReadLines, NoteSpacing\.EffectiveLine\(.*, FontSize\)\)\s*: double\.PositiveInfinity;",
            ReadView);

        // Set on every render, so a change of text, size, family, spacing or mode sets it again.
        Assert.Matches(@"_pictures\.Clear\(\);\s*ApplyCap\(\);", Body(ReadView, "Render"));
        Assert.Equal(3, Regex.Count(ReadView, @"\bApplyCap\(\)")); // its definition, Render, and IsCard changing
    }

    [Fact]
    public void Under_the_cap_the_note_is_measured_whole_and_cut_not_measured_short()
    {
        // A RichTextBlock given a finite height drops what does not fit by whole lines: a picture taller than what is left
        // would vanish. Measured as tall as it is, arranged so, and clipped to the card's height.
        string measure = Body(ReadView, "MeasureOverride");
        Assert.Contains("if (double.IsInfinity(MaxHeight))", measure, StringComparison.Ordinal);
        Assert.Contains("_view.Measure(new Windows.Foundation.Size(availableSize.Width, double.PositiveInfinity));", measure, StringComparison.Ordinal);
        Assert.Contains("Math.Min(_view.DesiredSize.Height, MaxHeight)", measure, StringComparison.Ordinal);

        string arrange = Body(ReadView, "ArrangeOverride");
        Assert.Contains("Math.Max(finalSize.Height, _view.DesiredSize.Height)", arrange, StringComparison.Ordinal);
        Assert.Contains("_clip.Rect = new Windows.Foundation.Rect(0, 0, finalSize.Width, finalSize.Height);", arrange, StringComparison.Ordinal);
        Assert.Contains("Clip = _clip;", arrange, StringComparison.Ordinal);
    }

    [Fact]
    public void Nothing_in_the_read_view_asks_what_a_block_is_to_size_a_card_and_a_picture_gets_the_same_cap()
    {
        // The one thing added is a title's own height, so a large first line does not cut the fifth through its letters (#375).
        Assert.Contains("MaxHeight += TitleRoom(document);", Body(ReadView, "Render"), StringComparison.Ordinal);
        Assert.DoesNotContain("Image", Body(ReadView, "TitleRoom"), StringComparison.Ordinal);

        // The cap is named in one place, ApplyCap. Rendering a block, a picture included, never reads it, never counts
        // pictures to show one, and never sizes the card.
        Assert.Single(Regex.Matches(ReadView, "ReadHeight"));
        Assert.Single(Regex.Matches(ReadView, "ReadLines"));
        Assert.Single(Regex.Matches(ReadView, @"(?<!Image)MaxHeight\s*=[^=]"));

        foreach (string special in new[] { "FirstPicture", "first picture", "images == 1", "images > 1", "pictures == 1", "OnlyOne" })
        {
            Assert.DoesNotContain(special, ReadView, StringComparison.Ordinal);
        }

        // A picture's width follows the card's (room); its height is its own limit, and the card's cap cuts what is left.
        string picture = Body(ReadView, "Picture");
        Assert.Contains("ImageSize.Fit(size.Width, size.Height, room, ImageMaxHeight)", picture, StringComparison.Ordinal);
        Assert.DoesNotContain("MaxHeight = ", picture, StringComparison.Ordinal);

        // The card's template sets no height of its own on the read view: the cap is the view's, in code, from the text.
        string template = File.ReadAllText(Path.Join(Windows, "MainWindow.xaml"));
        Assert.Matches(@"<local:MarkdownReadView[^>]*x:Name=""CardReadView""(?![^>]*(MaxHeight|Height=))[^>]*/>", template);

        // Only the card's view is capped: the template says so, and a note saved as a picture (#254) is laid out whole.
        Assert.Matches(@"<local:MarkdownReadView\s+x:Name=""CardReadView""\s+IsCard=""True""", template);
        Assert.Single(Regex.Matches(template, @"IsCard=""True"""));
        Assert.Contains("public bool IsCard", ReadView, StringComparison.Ordinal);
        Assert.Contains("new PropertyMetadata(false, (d, _) => ((MarkdownReadView)d).ApplyCap())", ReadView, StringComparison.Ordinal);
    }

    [Fact]
    public void The_docs_state_the_card_model_and_that_the_double_click_is_replaced_by_the_button()
    {
        string adr = File.ReadAllText(Path.Join(Docs, "decisions", "ADR-016-card-stack-workspace.md"));
        Assert.Contains("| Inactive | read view, at most 5 lines", adr, StringComparison.Ordinal);
        Assert.Contains("| Editing | the editor host, at most 10 lines", adr, StringComparison.Ordinal);
        Assert.Contains("| Expanded |", adr, StringComparison.Ordinal);
        Assert.Contains("| Mini |", adr, StringComparison.Ordinal);
        Assert.Contains("Amended 2026-12-02 (#339)", adr, StringComparison.Ordinal);

        string shortcuts = File.ReadAllText(Path.Join(Docs, "product", "shortcuts.md"));
        Assert.Contains("### Pointer on a card", shortcuts, StringComparison.Ordinal);
        Assert.Contains("No double-click on a note card (#339)", shortcuts, StringComparison.Ordinal);

        string parity = File.ReadAllText(Path.Join(Docs, "product", "sidenotes-parity.md"));
        Assert.Contains("replaced by the card bar's Fold button", parity, StringComparison.Ordinal);

        string changelog = File.ReadAllText(Path.Join(Root, "CHANGELOG.md"));
        Assert.DoesNotContain("a double-click on a note that isn't being\n  edited folds or unfolds it", changelog.Replace("\r\n", "\n", StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.Contains("(#339)", changelog, StringComparison.Ordinal);
    }

    [Fact]
    public void The_harness_checks_the_card_sizes_and_no_case_double_clicks_a_card_to_fold_it()
    {
        string stack = File.ReadAllText(Path.Join(Root, "tools", "validation", "Invoke-NoteStack.ps1"));
        Assert.Contains("62 ", stack, StringComparison.Ordinal);
        Assert.DoesNotContain("a double-click on a card''s title folds it", stack, StringComparison.Ordinal);
    }

    private static string Code(string path) => Regex.Replace(File.ReadAllText(path), @"^\s*//.*$|^\s*///.*$", string.Empty, RegexOptions.Multiline);

    private static string Body(string source, string method)
    {
        var declaration = Regex.Match(source, $@"(private|internal|protected override)(?: static)? [\w<>?,\[\]. ]+? {method}\(");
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

        throw new FileNotFoundException($"Could not find {relative} above {AppContext.BaseDirectory}.");
    }
}
