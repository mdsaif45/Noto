using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Input;
using Noto.Core.Folders;
using Noto.Core.Links;
using Noto.Core.Search;
using Noto.Core.Storage;
using Noto.UI.Controls;
using Noto.UseCases.Workspace;
using Windows.System;
using Windows.UI.Core;

namespace Noto;

/// <summary>One result as Search shows it: a folder, or a note with its snippet and folder.</summary>
public sealed class SearchResultItem
{
    /// <summary>Required by the XAML type activator (see <see cref="FolderListItem"/>).</summary>
    public SearchResultItem()
    {
    }

    internal SearchResultItem(FolderHit folder, bool isFirst)
    {
        IsFirst = isFirst;
        Folder = folder;
        Title = folder.Name;
        TitleMatches = folder.NameMatches;
        Where = Place = "Folder";
    }

    internal SearchResultItem(NoteHit note, bool isFirst)
    {
        IsFirst = isFirst;
        Note = note;
        Title = note.Title.Length > 0 ? note.Title : NoteCard.UntitledLabel;
        TitleMatches = note.Title.Length > 0 ? note.TitleMatches : [];
        Snippet = note.Snippet;
        SnippetMatches = note.SnippetMatches;
        Where = note.FolderName.Length > 0 ? $"In {note.FolderName}" : "Note";
        Place = note.FolderName.Length > 0 ? note.FolderName : "Note";
    }

    internal FolderHit? Folder { get; }

    internal NoteHit? Note { get; }

    public string Title { get; } = string.Empty;

    public string Snippet { get; } = string.Empty;

    /// <summary>Where it is, in words: read with the row.</summary>
    public string Where { get; } = string.Empty;

    /// <summary>Where it is, beside the row's folder icon.</summary>
    public string Place { get; } = string.Empty;

    /// <summary>Whether it is the first row of its card, which has no line above it.</summary>
    internal bool IsFirst { get; }

    public Visibility DividerVisibility => IsFirst ? Visibility.Collapsed : Visibility.Visible;

    public Visibility SnippetVisibility => Snippet.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

    internal IReadOnlyList<Core.Search.TextRange> TitleMatches { get; } = [];

    internal IReadOnlyList<Core.Search.TextRange> SnippetMatches { get; } = [];

    /// <summary>What assistive technology reads for the result: its title, its snippet and where it is.</summary>
    public override string ToString() => string.Join(", ", new[] { Title, Snippet, Where }.Where(s => s.Length > 0));
}

/// <summary>
/// What a search found (ADR-018 §3, amended): results as you type in the search field it is given, which keeps the keyboard;
/// a result is opened or copied by the window that hosts it. Folders first, then notes; matches highlighted. It is shown only
/// while there is something to search for.
/// </summary>
public sealed partial class SearchResultsView : UserControl
{
    private readonly SearchWorkspaceQuery _search;
    private readonly FolderId? _scope;

    /// <summary>
    /// Searches <paramref name="search"/> for what is typed in <paramref name="field"/>, until <see cref="Release"/>. In a
    /// folder it can be narrowed to that folder (E9); it starts across all of them, as SideNotes does.
    /// </summary>
    internal SearchResultsView(SearchWorkspaceQuery search, SearchField field, FolderId? folder, string? folderName)
    {
        InitializeComponent();
        ResultList.ContainerContentChanging += OnContainerContentChanging;
        Visibility = Visibility.Collapsed;
        _search = search;
        _scope = folder;
        SearchBox = field;
        ScopeToggle.Visibility = folder is null ? Visibility.Collapsed : Visibility.Visible;
        AutomationProperties.SetName(ScopeToggle, $"This folder only, {folderName}");
        field.TextChanged += OnQueryChanged;
        field.PreviewKeyDown += OnBoxPreviewKeyDown;
    }

    /// <summary>The search field typed in: the folder list's, or the open folder's.</summary>
    internal SearchField SearchBox { get; }

    /// <summary>Whether there is something to search for, so that this is shown and the list is not.</summary>
    internal bool IsShowing { get; private set; }

    /// <summary><see cref="IsShowing"/> changed.</summary>
    internal event EventHandler? ShowingChanged;

    /// <summary>The results of the text in the box.</summary>
    public ObservableCollection<SearchResultItem> Results { get; } = [];

    /// <summary>The user asked to open a result.</summary>
    internal event EventHandler<SearchResultItem>? OpenRequested;

    /// <summary>The user asked to copy a note's text (E3): the text to copy.</summary>
    internal event EventHandler<string>? CopyRequested;

    /// <summary>The user asked to launch a note's first link (#197; parity E4, G48): its destination, allowed.</summary>
    internal event EventHandler<string>? LaunchRequested;

    /// <summary>The user asked to open the folder a note lives in, not the note (#197; parity E5, G49).</summary>
    internal event EventHandler<FolderId>? FolderRequested;

    /// <summary>Lets go of the field, emptied: it outlives this.</summary>
    internal void Release()
    {
        SearchBox.TextChanged -= OnQueryChanged;
        SearchBox.PreviewKeyDown -= OnBoxPreviewKeyDown;
        SearchBox.Text = string.Empty;
    }

    /// <summary>Keyboard focus in the box, its text selected, so typing replaces it.</summary>
    internal void FocusBox()
    {
        _ = SearchBox.Focus(FocusState.Programmatic);
        SearchBox.SelectAll();
    }

    /// <summary>A <c>noto://search</c> link's query (#192, E6), in the box as if typed: the results follow.</summary>
    internal void ShowQuery(string query) => SearchBox.Text = query;

    /// <summary>Says why something did not happen, in the status line, announced.</summary>
    internal void ShowNotice(string message) => SearchStatus.Text = message;

    private SearchResultItem? Selected => ResultList.SelectedItem as SearchResultItem;

    /// <summary>
    /// Whether Ctrl+Enter is Search's own: with a result selected it opens it, a note's folder (#197), so the window's
    /// Ctrl+Enter to hide (#255) leaves it alone.
    /// </summary>
    internal bool KeepsCtrlEnter => Selected is not null;

    private void OnQueryChanged(object sender, TextChangedEventArgs e) => Run();

    /// <summary>The scope changes the results; the keyboard goes back to the box, where typing searches.</summary>
    private void OnScopeChanged(object sender, RoutedEventArgs e)
    {
        Run();
        _ = SearchBox.Focus(FocusState.Programmatic);
    }

    private void OnResultClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is SearchResultItem item)
        {
            Open(item);
        }
    }

    /// <summary>
    /// Opens a result. With Ctrl held, a note's folder is entered instead (#197; parity E5, G49): Ctrl+Click, and
    /// Ctrl+Enter for the keyboard. A folder result is itself the folder.
    /// </summary>
    private void Open(SearchResultItem item)
    {
        if (IsDown(VirtualKey.Control) && item.Note is { } note)
        {
            FolderRequested?.Invoke(this, note.FolderId);
            return;
        }

        OpenRequested?.Invoke(this, item);
    }

    /// <summary>The box keeps the keyboard (ADR-018 §3): Up and Down choose, Enter opens, Ctrl+C copies, Ctrl+R launches.</summary>
    private void OnBoxPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        switch (e.Key)
        {
            case VirtualKey.Down:
                e.Handled = Move(+1);
                return;
            case VirtualKey.Up:
                e.Handled = Move(-1);
                return;
            case VirtualKey.Enter when Selected is { } item:
                e.Handled = true;
                Open(item);
                return;
        }

        // Ctrl+C copies the text selected in the box when there is some, as in any text box; otherwise the result.
        bool copied = e.Key == VirtualKey.C && (IsDown(VirtualKey.Shift) || SearchBox.SelectionLength == 0) && TryCopy();
        e.Handled = copied || (e.Key == VirtualKey.R && TryLaunch());
    }

    private void OnListPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter && Selected is { } item)
        {
            e.Handled = true;
            Open(item);
            return;
        }

        e.Handled = (e.Key == VirtualKey.C && TryCopy()) || (e.Key == VirtualKey.R && TryLaunch());
    }

    /// <summary>Ctrl+C copies the selected note's text, Ctrl+Shift+C without its title line (E3).</summary>
    private bool TryCopy()
    {
        if (!IsDown(VirtualKey.Control) || IsDown(VirtualKey.Menu) || Selected?.Note is not { } note)
        {
            return false;
        }

        CopyRequested?.Invoke(this, IsDown(VirtualKey.Shift) ? SearchText.WithoutTitle(note.Content) : note.Content);
        return true;
    }

    /// <summary>
    /// Ctrl+R launches the selected note's first link the allow-list opens (#197; parity D37, E4, G48), as the editor
    /// finds links. A note without one launches nothing and says so.
    /// </summary>
    private bool TryLaunch()
    {
        if (!IsDown(VirtualKey.Control) || IsDown(VirtualKey.Menu) || IsDown(VirtualKey.Shift) || Selected?.Note is not { } note)
        {
            return false;
        }

        if (LinkTarget.FirstOpenable(note.Content) is { } destination)
        {
            LaunchRequested?.Invoke(this, destination);
        }
        else
        {
            ShowNotice("This note has no link to open.");
        }

        return true;
    }

    /// <summary>Moves the selection, announcing the result reached: focus stays in the box, so nothing else would.</summary>
    private bool Move(int by)
    {
        if (Results.Count == 0)
        {
            return false;
        }

        int index = Math.Clamp(ResultList.SelectedIndex + by, 0, Results.Count - 1);
        ResultList.SelectedIndex = index;
        ResultList.ScrollIntoView(Results[index]);
        FrameworkElementAutomationPeer.FromElement(SearchBox)?.RaiseNotificationEvent(
            AutomationNotificationKind.ActionCompleted,
            AutomationNotificationProcessing.ImportantMostRecent,
            Results[index].ToString(),
            "NotoSearchSelection");
        return true;
    }

    /// <summary>
    /// Searches for the text in the box; results replace the last ones, the first selected. With nothing to search for there
    /// are none, and the list is back.
    /// </summary>
    internal void Run()
    {
        long started = Stopwatch.GetTimestamp();
        SearchResults results;

        try
        {
            results = _search.Execute(SearchBox.Text, ScopeToggle.IsChecked == true ? _scope : null);
        }
        catch (StorageException)
        {
            Results.Clear();
            ResultCard.Visibility = Visibility.Collapsed;
            SetShowing(true);
            SearchStatus.Text = "Search isn't available: the notes could not be read. Your text is kept.";
            return;
        }

        Results.Clear();
        foreach (FolderHit folder in results.Folders)
        {
            Results.Add(new SearchResultItem(folder, isFirst: Results.Count == 0));
        }

        foreach (NoteHit note in results.Notes)
        {
            Results.Add(new SearchResultItem(note, isFirst: Results.Count == 0));
        }

        ResultList.SelectedIndex = Results.Count > 0 ? 0 : -1;
        ResultCard.Visibility = Results.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        SetShowing(!results.Query.IsEmpty);
        SearchStatus.Text = results.Query.IsEmpty ? string.Empty
            : results.IsEmpty ? "No notes or folders match."
            : Results.Count == 1 ? "1 result"
            : string.Create(CultureInfo.InvariantCulture, $"{Results.Count} results");

        // Validation channel only, never the log, and never the query: what was searched for is the user's.
        Trace.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Noto.Search results={Results.Count} ms={Stopwatch.GetElapsedTime(started).TotalMilliseconds:F2}"));
    }

    private void SetShowing(bool showing)
    {
        if (IsShowing == showing)
        {
            return;
        }

        IsShowing = showing;
        Visibility = showing ? Visibility.Visible : Visibility.Collapsed;
        ShowingChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>A realised result: its matches highlighted and its name for assistive technology.</summary>
    private static void OnContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        if (args.Item is not SearchResultItem item || args.ItemContainer.ContentTemplateRoot is not Grid { Children: [.., StackPanel { Children: [TextBlock title, TextBlock snippet, ..] }] })
        {
            return;
        }

        Highlight(title, item.TitleMatches);
        Highlight(snippet, item.SnippetMatches);
        AutomationProperties.SetName(args.ItemContainer, item.ToString());
    }

    private static void Highlight(TextBlock text, IReadOnlyList<Core.Search.TextRange> matches)
    {
        if (text.TextHighlighters is not [TextHighlighter highlighter, ..])
        {
            return;
        }

        highlighter.Ranges.Clear();
        foreach (Core.Search.TextRange match in matches)
        {
            highlighter.Ranges.Add(new Microsoft.UI.Xaml.Documents.TextRange { StartIndex = match.Start, Length = match.Length });
        }
    }

    private static bool IsDown(VirtualKey key) =>
        Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(CoreVirtualKeyStates.Down);
}
