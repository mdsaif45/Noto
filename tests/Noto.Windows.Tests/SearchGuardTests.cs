using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace Noto.Windows.Tests;

/// <summary>
/// Search's wiring (ADR-018 §3), checked in source as the other surfaces' are. What it does at run time is
/// Invoke-Search.ps1's; what a query means is Core's and Infrastructure's, tested against real SQLite.
/// </summary>
public sealed class SearchGuardTests
{
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static readonly string Windows = Path.GetDirectoryName(SourcePath("src", "Noto.Windows", "App.xaml.cs"))!;
    private static readonly string Main = Code(Path.Join(Windows, "MainWindow.xaml.cs"));
    private static readonly string Search = Code(Path.Join(Windows, "MainWindow.Search.cs"));
    private static readonly string Header = Code(Path.Join(Windows, "MainWindow.Header.cs"));
    private static readonly string Page = Code(Path.Join(Windows, "SearchResultsView.xaml.cs"));
    private static readonly XDocument PageXaml = XDocument.Load(Path.Join(Windows, "SearchResultsView.xaml"));
    private static readonly XDocument MainXaml = XDocument.Load(Path.Join(Windows, "MainWindow.xaml"));

    [Fact]
    public void What_is_found_is_built_only_while_Search_is_open_and_released_when_left()
    {
        Assert.Equal(1, Regex.Count(Search + Main, @"new SearchResultsView\("));
        Assert.DoesNotContain(MainXaml.Descendants(), e => e.Name.LocalName == "SearchResultsView");
        Assert.Matches(
            @"page\.Release\(\);\s*\(\(Panel\)page\.Parent\)\.Children\.Remove\(page\);\s*page\.ShowingChanged -= OnSearchShowingChanged;\s*page\.OpenRequested -= OnSearchOpenRequested;\s*page\.CopyRequested -= OnSearchCopyRequested;\s*page\.LaunchRequested -= OnSearchLaunchRequested;\s*page\.FolderRequested -= OnSearchFolderRequested;\s*SearchSurface = null;",
            Body(Search, "CloseSearch"));
        Assert.Equal(2, Regex.Count(Search, @"SearchSurface = "));

        // The field outlives it: emptied, and no longer listened to.
        Assert.Matches(@"SearchBox\.TextChanged -= OnQueryChanged;\s*SearchBox\.PreviewKeyDown -= OnBoxPreviewKeyDown;\s*SearchBox\.Text = string\.Empty;", Body(Page, "Release"));
    }

    [Fact]
    public void Results_take_the_place_of_the_list_only_while_something_is_typed()
    {
        // One field, one place (ADR-018 §3, amended): the results are in the list's own row, right after it, and no surface is
        // left or entered. The list is gone exactly while they are shown.
        string begin = Body(Search, "BeginSearch");
        Assert.Contains("Grid.SetRow(page, Grid.GetRow(list));", begin, StringComparison.Ordinal);
        Assert.Contains("beside.Insert(beside.IndexOf(list) + 1, page);", begin, StringComparison.Ordinal);
        Assert.DoesNotContain("Motion.", Search, StringComparison.Ordinal);
        Assert.DoesNotContain("PaneRoot.Visibility =", Search, StringComparison.Ordinal);

        // Closing empties the field, whose own event comes later: it must not open Search again.
        Assert.Contains("if (SearchSurface is null && FolderSearchField.Text.Length > 0)", Body(Search, "OnFolderSearchTextChanged"), StringComparison.Ordinal);

        Assert.Contains("SetShowing(!results.Query.IsEmpty);", Body(Page, "Run"), StringComparison.Ordinal);
        Assert.Contains("private bool ShowsResults => SearchSurface?.IsShowing == true;", Search, StringComparison.Ordinal);
        Assert.Contains("NoteList.Visibility = When(!ShowsResults);", Header, StringComparison.Ordinal);
        Assert.Contains("FolderCard.Visibility = (Folders.Count > 0 || open) && (!ShowsResults || IsSideBySide) ?", Body(Main, "UpdateCreateRow"), StringComparison.Ordinal);
        string show = Body(Search, "ShowListOrResults");
        Assert.All(["UpdateCreateRow();", "RefreshHeaders();", "RefreshNoteFoot();"], call => Assert.Contains(call, show, StringComparison.Ordinal));
    }

    [Fact]
    public void No_key_acts_on_a_card_that_results_cover_and_what_needs_the_list_closes_Search_first()
    {
        // Ctrl+Alt+Backspace, Ctrl+Shift+M or Ctrl+P in the field must not delete, move or print the card behind it.
        Assert.Matches(@"return ShowsResults \|\| IsInSearch\(focused\)\s*\? null", Body(Main, "CurrentCard"));
        Assert.Contains("if (inFolder && !ShowsResults)", Body(Header, "OnMoreClick"), StringComparison.Ordinal);

        foreach (string method in new[] { "EnterFolder", "LeaveFolder", "CreateNoteInOpenFolder", "OpenRecycleBin", "FocusInput" })
        {
            Assert.Contains("CloseSearch(restoreFocus: false);", Body(Main, method), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Ctrl_F_opens_Search_from_the_root_and_the_editor_hands_it_on()
    {
        Assert.Matches(@"new KeyboardAccelerator \{ Key = VirtualKey\.F, Modifiers = VirtualKeyModifiers\.Control \};\s*openSearch\.Invoked \+= OnSearchAccelerator;\s*WorkspaceRoot\.KeyboardAccelerators\.Add\(openSearch\);", Main);
        Assert.Matches(@"args\.Handled = true;\s*OpenSearch\(\);", Body(Main, "OnSearchAccelerator"));
        Assert.Contains("modifiers == VirtualKeyModifiers.Control && key is (VirtualKey)0xBC or VirtualKey.F or", Code(Path.Join(Windows, "NoteEditorHost.xaml.cs")), StringComparison.Ordinal);
    }

    [Fact]
    public void The_Search_boxs_help_text_names_every_key_in_shortcuts_mds_Search_table()
    {
        // shortcuts.md is the map; a chord added to its Search table must reach a screen reader's help text too (G47).
        // Ctrl+Click is a mouse gesture, so it is not a key to announce.
        string doc = File.ReadAllText(SourcePath("docs", "product", "shortcuts.md"));
        int start = doc.IndexOf("### Search\n", StringComparison.Ordinal);
        Assert.True(start >= 0, "shortcuts.md has no Search section.");
        int end = doc.IndexOf("\n###", start + 4, StringComparison.Ordinal);
        string table = doc[start..end];

        var keys = Regex.Matches(table, @"^\| ([^|]+) \|", RegexOptions.Multiline)
            .SelectMany(m => Regex.Matches(m.Groups[1].Value, "`([^`]+)`").Select(s => s.Groups[1].Value))
            .Where(k => !k.EndsWith("Click", StringComparison.Ordinal))
            .Select(k => k.Replace("Ctrl+", "Control+", StringComparison.Ordinal).Replace("Esc", "Escape", StringComparison.Ordinal))
            .ToList();
        Assert.True(keys.Count >= 8, "The Search table was not read: " + string.Join(", ", keys));

        string help = MainXaml.Descendants().Single(e => (string?)e.Attribute(X + "Key") == "SearchKeysHelp").Value;
        Assert.All(["FolderSearchField", "NoteSearchField"], name => Assert.Equal("{StaticResource SearchKeysHelp}", (string?)MainXaml.Descendants().Single(e => (string?)e.Attribute(X + "Name") == name).Attribute("AutomationProperties.HelpText")));
        var missing = keys.Where(k => !help.Contains(k, StringComparison.Ordinal)).ToList();
        Assert.True(missing.Count == 0, "The search field's HelpText lacks: " + string.Join(", ", missing));
        Assert.Contains("Control+Shift+C copies it without its first line", help, StringComparison.Ordinal);
    }

    [Fact]
    public void Opening_Search_saves_first_and_never_covers_the_bin_or_the_welcome()
    {
        string open = Body(Search, "OpenSearch");
        Assert.Contains("if (Search is null || RecycleBinSurface is not null || WelcomeSurface is not null)", open, StringComparison.Ordinal);
        Assert.True(open.IndexOf("_ = TrySaveCard();", StringComparison.Ordinal) is var save and >= 0 && save < open.IndexOf("BeginSearch(", StringComparison.Ordinal));
    }

    [Fact]
    public void Escape_in_Search_follows_the_stored_behaviour_and_the_welcome_opens_over_it()
    {
        // Search is on the folder list or in the folder, whose own handler asks for it while it is open.
        Assert.Contains("OnEscape(SearchSurface is null ? WorkspaceSurface.FolderList : WorkspaceSurface.Search);", Body(Main, "OnPaneRootKeyDown"), StringComparison.Ordinal);
        Assert.Contains("OnEscape(SearchSurface is null ? WorkspaceSurface.NoteList : WorkspaceSurface.Search);", Body(Main, "OnNoteRootKeyDown"), StringComparison.Ordinal);
        Assert.Matches(@"case EscapeAction\.LeaveSearch:\s*CloseSearch\(\);\s*return true;", Main);
        Assert.DoesNotContain("SearchSurface", Body(Code(Path.Join(Windows, "MainWindow.Welcome.cs")), "OpenWelcome"), StringComparison.Ordinal);
    }

    [Fact]
    public void A_result_opens_after_a_save_and_its_caret_lands_on_the_match()
    {
        string open = Body(Search, "OpenFromSearch");
        Assert.StartsWith("{\n        CloseSearch(restoreFocus: false);", open.ReplaceLineEndings("\n"), StringComparison.Ordinal);

        // A failed save on leaving keeps the stack, the card and its text: nothing else happens.
        Assert.Matches(@"if \(_openFolderId is not null && !LeaveForAnotherFolder\(\)\)\s*\{\s*return;\s*\}", open);

        // The edit is queued after the folder's read and focus, which EnterSelectedFolder queues first.
        Assert.True(open.IndexOf("EnterSelectedFolder();", StringComparison.Ordinal) < open.IndexOf("() => EditFromSearch(id, caret)", StringComparison.Ordinal));

        Assert.Matches(@"if \(_pendingCaretAt is \{ \} at\)\s*\{\s*_pendingCaretAt = null;\s*host\.PlaceCaretAt\(at\);", Body(Main, "AttachEditor"));
        Assert.Contains("_pendingCaretAt = null;", Body(Main, "StartEditor"), StringComparison.Ordinal);
    }

    [Fact]
    public void Quick_copy_hides_only_after_the_clipboard_took_the_text()
    {
        string copy = Body(Search, "OnSearchCopyRequested");
        Assert.Matches(@"catch \(COMException\)\s*\{\s*SearchSurface\?\.ShowNotice\([^;]+\);\s*return;\s*\}\s*CloseSearch\(\);\s*(//[^\n]*\s*)*_ = DispatcherQueue\.TryEnqueueGuarded\(DispatcherQueuePriority\.Low, \(\) => DismissRequested\?\.Invoke\(this, EventArgs\.Empty\)\);", copy);
        // The hide is queued at the focus restore's own priority, so it runs after it: never a focus on a hidden window.
        Assert.Contains("_ = DispatcherQueue.TryEnqueueGuarded(DispatcherQueuePriority.Low, () => restore.Focus(FocusState.Programmatic));", Body(Search, "CloseSearch"), StringComparison.Ordinal);
    }

    [Fact]
    public void The_box_keeps_the_keyboard_and_Ctrl_C_copies_its_own_selection_first()
    {
        string keys = Body(Page, "OnBoxPreviewKeyDown");
        Assert.Contains("case VirtualKey.Down:", keys, StringComparison.Ordinal);
        Assert.Contains("case VirtualKey.Up:", keys, StringComparison.Ordinal);
        Assert.Contains("case VirtualKey.Enter when Selected is { } item:", keys, StringComparison.Ordinal);
        Assert.Contains("e.Key == VirtualKey.C && (IsDown(VirtualKey.Shift) || SearchBox.SelectionLength == 0) && TryCopy()", keys, StringComparison.Ordinal);
        Assert.Contains("IsDown(VirtualKey.Shift) ? SearchText.WithoutTitle(note.Content) : note.Content", Body(Page, "TryCopy"), StringComparison.Ordinal);
    }

    [Fact]
    public void Ctrl_R_launches_the_first_allowed_link_through_the_editors_path_then_hides()
    {
        // #197 (D37, E4, G48): the box and the list both take Ctrl+R; Core picks the link by ADR-019's allow-list.
        Assert.Contains("e.Handled = copied || (e.Key == VirtualKey.R && TryLaunch());", Body(Page, "OnBoxPreviewKeyDown"), StringComparison.Ordinal);
        Assert.Contains("|| (e.Key == VirtualKey.R && TryLaunch());", Body(Page, "OnListPreviewKeyDown"), StringComparison.Ordinal);
        string launch = Body(Page, "TryLaunch");
        Assert.Contains("if (!IsDown(VirtualKey.Control) || IsDown(VirtualKey.Menu) || IsDown(VirtualKey.Shift) || Selected?.Note is not { } note)", launch, StringComparison.Ordinal);
        Assert.Matches(@"if \(LinkTarget\.FirstOpenable\(note\.Content\) is \{ \} destination\)\s*\{\s*LaunchRequested\?\.Invoke\(this, destination\);\s*\}\s*else\s*\{\s*ShowNotice\(""[^""]+""\);\s*\}", launch);
        Assert.Contains("page.LaunchRequested += OnSearchLaunchRequested;", Body(Search, "BeginSearch"), StringComparison.Ordinal);

        // Opened only through OpenLink, which checks again and asks first where it must; a gone target stays in Search.
        // The launch runs after the focus restore and before the hide, all at one priority; one that asks never hides.
        string opened = Body(Search, "OnSearchLaunchRequested");
        Assert.DoesNotContain("Process", opened, StringComparison.Ordinal);
        Assert.Matches(@"LinkCheck check = ShellLaunch\.Inspect\(destination\);\s*if \(!check\.Exists\)\s*\{\s*SearchSurface\?\.ShowNotice\([^;]+\);\s*return;\s*\}\s*CloseSearch\(\);\s*_ = DispatcherQueue\.TryEnqueueGuarded\(DispatcherQueuePriority\.Low, \(\) => OpenLink\(destination\)\);\s*if \(!check\.AsksFirst\)\s*\{\s*_ = DispatcherQueue\.TryEnqueueGuarded\(DispatcherQueuePriority\.Low, \(\) => DismissRequested\?\.Invoke\(this, EventArgs\.Empty\)\);\s*\}", opened);
    }

    [Fact]
    public void Ctrl_Click_or_Ctrl_Enter_on_a_note_enters_its_folder_and_a_plain_click_still_opens_it()
    {
        // #197 (E5, G49): every way of opening a result goes through Open, which reads Ctrl.
        Assert.Contains("Open(item);", Body(Page, "OnResultClick"), StringComparison.Ordinal);
        Assert.Contains("Open(item);", Body(Page, "OnBoxPreviewKeyDown"), StringComparison.Ordinal);
        Assert.Contains("Open(item);", Body(Page, "OnListPreviewKeyDown"), StringComparison.Ordinal);
        Assert.Equal(1, Regex.Count(Page, @"OpenRequested\?\.Invoke"));
        Assert.Matches(@"if \(IsDown\(VirtualKey\.Control\) && item\.Note is \{ \} note\)\s*\{\s*FolderRequested\?\.Invoke\(this, note\.FolderId\);\s*return;\s*\}\s*OpenRequested\?\.Invoke\(this, item\);", Body(Page, "Open"));

        Assert.Contains("page.FolderRequested += OnSearchFolderRequested;", Body(Search, "BeginSearch"), StringComparison.Ordinal);
        Assert.Contains("private void OnSearchFolderRequested(object? sender, FolderId folder) => OpenFromSearch(folder, null, 0);", Search, StringComparison.Ordinal);
    }

    [Fact]
    public void What_was_searched_for_is_never_traced()
    {
        string run = Body(Page, "Run");
        Assert.DoesNotMatch(@"Trace\.WriteLine\([^;]*(SearchBox|Text|Query)", run);
        Assert.Contains("_search.Execute(SearchBox.Text, ScopeToggle.IsChecked == true ? _scope : null)", run, StringComparison.Ordinal);
    }

    [Fact]
    public void Matches_use_the_search_tokens_and_the_status_is_announced()
    {
        var highlighters = PageXaml.Descendants().Where(e => e.Name.LocalName == "TextHighlighter").ToList();
        Assert.Equal(2, highlighters.Count);
        Assert.All(highlighters, h =>
        {
            Assert.Equal("{ThemeResource SearchMatchBrush}", (string?)h.Attribute("Background"));
            Assert.Equal("{ThemeResource SearchMatchTextBrush}", (string?)h.Attribute("Foreground"));
        });

        XElement status = PageXaml.Descendants().Single(e => (string?)e.Attribute(X + "Name") == "SearchStatus");
        Assert.Equal("Polite", (string?)status.Attribute("AutomationProperties.LiveSetting"));

        // In all three themes; High Contrast in the user's own colours.
        string colors = File.ReadAllText(SourcePath("src", "Noto.UI", "Themes", "Colors.xaml"));
        Assert.Equal(3, Regex.Count(colors, @"x:Key=""SearchMatchBrush"""));
        Assert.Equal(3, Regex.Count(colors, @"x:Key=""SearchMatchTextBrush"""));
        Assert.Contains(@"<SolidColorBrush x:Key=""SearchMatchBrush"" Color=""{ThemeResource SystemColorHighlightColor}"" />", colors, StringComparison.Ordinal);
    }

    private static string Code(string path) => Regex.Replace(File.ReadAllText(path), @"^\s*//.*$", string.Empty, RegexOptions.Multiline);

    private static string Body(string source, string method)
    {
        var declaration = Regex.Match(source, $@"(private|internal|public)(?: static)?(?: async)? [\w<>?,\[\] ]+? {method}\(");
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
