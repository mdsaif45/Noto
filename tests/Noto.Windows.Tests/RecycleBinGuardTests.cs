using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace Noto.Windows.Tests;

/// <summary>
/// The Recycle Bin surface and folder deletion (Phase B5), checked in source as the other wiring guards are. What they
/// do at run time is Invoke-NoteStack.ps1's; the rules are RecycleBin's and P1.1's, tested against real SQLite.
/// </summary>
public sealed class RecycleBinGuardTests
{
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static readonly string Windows = Path.GetDirectoryName(SourcePath("src", "Noto.Windows", "App.xaml.cs"))!;
    private static readonly string Main = Code(Path.Join(Windows, "MainWindow.xaml.cs"));
    private static readonly string Page = Code(Path.Join(Windows, "RecycleBinPage.xaml.cs"));
    private static readonly XDocument PageXaml = XDocument.Load(Path.Join(Windows, "RecycleBinPage.xaml"));
    private static readonly XDocument MainXaml = XDocument.Load(Path.Join(Windows, "MainWindow.xaml"));

    [Fact]
    public void The_bin_is_built_only_while_open_from_the_folder_list_and_released_when_left()
    {
        string open = Body(Main, "OpenRecycleBin");
        Assert.Contains("PaneRoot.Visibility != Visibility.Visible", open, StringComparison.Ordinal);
        Assert.Equal(1, Regex.Count(Main, @"new RecycleBinPage\(\)"));
        Assert.DoesNotContain(MainXaml.Descendants(), e => e.Name.LocalName == "RecycleBinPage");

        string close = Body(Main, "CloseRecycleBin");
        Assert.Matches(@"\(\(Panel\)page\.Parent\)\.Children\.Remove\(page\);\s*page\.KeyDown -= OnRecycleBinKeyDown;\s*page\.BackRequested -= OnRecycleBinBackRequested;\s*RecycleBinSurface = null;", close);
        Assert.Equal(2, Regex.Count(Main, @"RecycleBinSurface = "));
    }

    [Fact]
    public void Escape_in_the_bin_follows_the_stored_behaviour_and_the_welcome_opens_over_it()
    {
        Assert.Contains("e.Handled = OnEscape(WorkspaceSurface.RecycleBin);", Body(Main, "OnRecycleBinKeyDown"), StringComparison.Ordinal);
        Assert.Matches(@"case EscapeAction\.LeaveRecycleBin:\s*CloseRecycleBin\(\);\s*return true;", Main);
        Assert.Matches(@"UIElement from = RecycleBinSurface is \{ \} bin \? bin\s*: SearchSurface is", Body(Code(Path.Join(Windows, "MainWindow.Welcome.cs")), "OpenWelcome"));
    }

    [Fact]
    public void A_folder_is_deleted_only_after_its_confirmation_and_cancel_writes_nothing()
    {
        string confirm = Body(Main, "ConfirmDeleteFolder");

        // Only the Delete button's click deletes; Cancel only closes; Cancel has focus when it opens.
        Assert.Matches(@"cancel\.Click \+= \(_, _\) => flyout\.Hide\(\);", confirm);
        Assert.Matches(@"delete\.Click \+= \(_, _\) =>\s*\{\s*flyout\.Hide\(\);\s*DeleteFolder\(id\);\s*\};", confirm);
        Assert.Contains("flyout.Opened += (_, _) => _ = cancel.Focus(FocusState.Programmatic);", confirm, StringComparison.Ordinal);
        Assert.Equal(1, Regex.Count(Main, @"\bDeleteFolder\(id\);"));
        Assert.Contains("Bin.DeleteFolder(FolderId.From(id))", Body(Main, "DeleteFolder"), StringComparison.Ordinal);

        // From the folder list only, never from the stack (where a card may hold unsaved text).
        Assert.Contains("_state != PaneState.Loaded", confirm, StringComparison.Ordinal);
        Assert.DoesNotContain("ConfirmDeleteFolder", Body(Main, "OnNoteListContextRequested"), StringComparison.Ordinal);
    }

    [Fact]
    public void What_cannot_be_undone_asks_first_with_cancel_as_the_default()
    {
        string confirm = Body(Page, "Confirm");
        Assert.Contains("DefaultButton = ContentDialogButton.Close,", confirm, StringComparison.Ordinal);
        Assert.Contains("CloseButtonText = \"Cancel\",", confirm, StringComparison.Ordinal);
        Assert.Contains("return await dialog.ShowAsync() == ContentDialogResult.Primary;", confirm, StringComparison.Ordinal);

        Assert.Matches(@"if \(await Confirm\([^\n]*\)\)\s*\{\s*Act\(item, \(\) => _bin\.Purge\(item\.Entry\)", Body(Page, "ConfirmPurge"));
        Assert.Matches(@"if \(!await Confirm\([^\n]*\)\)\s*\{\s*return;\s*\}", Body(Page, "ConfirmEmpty"));
        Assert.Equal(1, Regex.Count(Page, @"_bin\.Purge\("));
        Assert.Equal(1, Regex.Count(Page, @"_bin\.Empty\("));

        // Restore never asks.
        Assert.DoesNotContain("Confirm(", Body(Page, "Restore"), StringComparison.Ordinal);
    }

    [Fact]
    public void Restore_is_offered_only_where_the_engine_allows_it()
    {
        Assert.Contains("if (item.Entry.CanRestore)", Body(Page, "OnListContextRequested"), StringComparison.Ordinal);
        Assert.Contains("e.Key == VirtualKey.Enter && item.Entry.CanRestore", Body(Page, "OnListPreviewKeyDown"), StringComparison.Ordinal);
        Assert.Contains("BinRestoreButton.IsEnabled = Selected is { Entry.CanRestore: true };", Page, StringComparison.Ordinal);
    }

    [Fact]
    public void Every_bin_control_is_named_and_each_entry_carries_its_state_on_its_container()
    {
        Assert.Equal("RecycleBinRoot", (string?)PageXaml.Root!.Attribute("AutomationProperties.AutomationId"));
        foreach (string name in new[] { "BinBackButton", "RecycleBinList", "BinRestoreButton", "BinPurgeButton", "EmptyBinButton" })
        {
            XElement element = PageXaml.Descendants().Single(e => (string?)e.Attribute(X + "Name") == name);
            Assert.False(string.IsNullOrEmpty((string?)element.Attribute("AutomationProperties.Name")), name);
        }

        Assert.Contains("Accessible.SetRowState(args.ItemContainer, item.Detail);", Page, StringComparison.Ordinal);
        Assert.Equal("Error", (string?)PageXaml.Descendants().Single(e => (string?)e.Attribute(X + "Name") == "BinNoticeText").Attribute("Severity"));
        Assert.Equal("Recycle Bin", (string?)MainXaml.Descendants().Single(e => (string?)e.Attribute(X + "Name") == "RecycleBinButton").Attribute("AutomationProperties.Name"));
    }

    [Fact]
    public void The_bins_actions_are_there_for_the_entry_selected_and_what_does_not_fit_goes_to_More()
    {
        XElement bar = PageXaml.Descendants().Single(e => (string?)e.Attribute(X + "Name") == "BinActions");
        Assert.Equal(XName.Get("ActionBar", "using:Noto.UI.Controls"), bar.Name);
        Assert.Equal("Collapsed", (string?)bar.Attribute("Visibility"));
        Assert.Equal(
            [("BinRestoreButton", "2"), ("BinPurgeButton", null)],
            bar.Elements().Select(b => ((string)b.Attribute(X + "Name")!, (string?)b.Attribute(XName.Get("ActionBar.Priority", "using:Noto.UI.Controls")))));
        Assert.Contains("BinActions.MoreMenu.Themed()", Page, StringComparison.Ordinal);

        // With a selection only; opening the bin and finishing an action select nothing, so a second press acts on nothing.
        Assert.Contains("BinActions.Visibility = Selected is not null ? Visibility.Visible : Visibility.Collapsed;", Page, StringComparison.Ordinal);
        Assert.Contains("FocusEntry(Entries.Count > 0 ? Entries[0].Id : null, select: false);", Page, StringComparison.Ordinal);
        Assert.Matches(@"HideNotice\(\);\s*Reload\(next\);\s*Announce\(done\);", Page);
        Assert.Contains("private void Reload(string? focus, bool select = false)", Page, StringComparison.Ordinal);
    }

    [Fact]
    public void Emptying_the_bin_is_in_the_header_or_its_More_and_only_with_something_in_it()
    {
        XElement header = PageXaml.Descendants(XName.Get("SurfaceHeader", "using:Noto.UI.Controls")).Single();
        XElement actions = header.Elements().Single(e => (string?)e.Attribute(X + "Name") == "BinHeaderActions");
        Assert.Equal(
            [("EmptyBinButton", "OnEmptyClick", null), ("BinMoreButton", "OnBinMoreClick", "Collapsed")],
            actions.Elements().Select(b => ((string)b.Attribute(X + "Name")!, (string?)b.Attribute("Click"), (string?)b.Attribute("Visibility"))));

        XElement compact = PageXaml.Descendants().Single(e => e.Name.LocalName == "VisualState" && (string?)e.Attribute(X + "Name") == "Compact");
        Assert.Equal(
            ["EmptyBinButton.Visibility=Collapsed", "BinMoreButton.Visibility=Visible"],
            compact.Descendants().Where(e => e.Name.LocalName == "Setter").Select(s => $"{(string?)s.Attribute("Target")}={(string?)s.Attribute("Value")}"));
        Assert.Contains("Item(\"Empty the Recycle Bin\", string.Empty, ConfirmEmpty)", Page, StringComparison.Ordinal);
        Assert.Contains("BinHeaderActions.Visibility = BinCard.Visibility = any ? Visibility.Visible : Visibility.Collapsed;", Page, StringComparison.Ordinal);
    }

    [Fact]
    public void Restore_and_Delete_permanently_carry_their_keys_in_the_tooltip_and_as_accelerator_keys()
    {
        // shortcuts.md rule 5: Enter and Delete act on the focused entry (OnListPreviewKeyDown); the names stay for the harness.
        XElement restore = PageXaml.Descendants().Single(e => (string?)e.Attribute(X + "Name") == "BinRestoreButton");
        XElement purge = PageXaml.Descendants().Single(e => (string?)e.Attribute(X + "Name") == "BinPurgeButton");

        Assert.Equal("Restore (Enter)", (string?)restore.Attribute("ToolTipService.ToolTip"));
        Assert.Equal("Enter", (string?)restore.Attribute("AutomationProperties.AcceleratorKey"));
        Assert.Equal("Restore", (string?)restore.Attribute("AutomationProperties.Name"));
        Assert.Equal("Delete permanently (Delete)", (string?)purge.Attribute("ToolTipService.ToolTip"));
        Assert.Equal("Delete", (string?)purge.Attribute("AutomationProperties.AcceleratorKey"));
        Assert.Equal("Delete permanently", (string?)purge.Attribute("AutomationProperties.Name"));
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
