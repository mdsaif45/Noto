using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Noto.Core.Folders;
using Noto.Core.Notes;
using Noto.Platform.Windows;
using Noto.UI.Controls;
using Noto.UseCases.Workspace;
using Windows.ApplicationModel.DataTransfer;
using DispatcherQueuePriority = Microsoft.UI.Dispatching.DispatcherQueuePriority;

namespace Noto;

/// <summary>
/// Search (ADR-018): a field on the folder list and in a folder, what it found in the place of the list under it, and opening,
/// copying or launching a result. There is no search surface to go to and come back from: the field never moves, and the list
/// is there until something is typed.
/// </summary>
public sealed partial class MainWindow
{
    private Control? _searchReturnFocus;

    /// <summary>What had the keyboard before the folder list's field took it (<see cref="OnFolderSearchGettingFocus"/>).</summary>
    private Control? _beforeFolderSearch;

    /// <summary>Where an opened search result's caret goes once its editor attaches: the first match.</summary>
    private int? _pendingCaretAt;

    /// <summary>Search, set once by the composition root.</summary>
    internal SearchWorkspaceQuery? Search { get; set; }

    /// <summary>
    /// What search finds, while search is open: a field has the keyboard or something typed in it, or is open in a folder;
    /// <see langword="null"/> otherwise.
    /// </summary>
    private SearchResultsView? SearchSurface { get; set; }

    /// <summary>Whether results are shown in the place of the folders or the notes.</summary>
    private bool ShowsResults => SearchSurface?.IsShowing == true;

    /// <summary>
    /// Opens Search (G45, Ctrl+F) where the user is: the keyboard goes to the folder list's field or, in a folder, to the one
    /// this shows under its header, also from the editor. Already open: the keyboard goes back to it.
    /// </summary>
    internal void OpenSearch()
    {
        if (Search is null || RecycleBinSurface is not null || WelcomeSurface is not null)
        {
            return;
        }

        if (SearchSurface is null)
        {
            // With the folders beside the notes there is one field, over the folders.
            bool inFolder = NoteRoot.Visibility == Visibility.Visible && !IsSideBySide;

            // With no folder there is nothing to search, and no field.
            if (!inFolder && Folders.Count == 0)
            {
                return;
            }

            // What was typed is written before Search reads the notes (ADR-018 §3). A failed save keeps the text and says
            // why; Search still opens, and the card is still editing.
            _ = TrySaveCard();

            Control? focused = Content?.XamlRoot is { } root ? FocusManager.GetFocusedElement(root) as Control : null;
            BeginSearch(inFolder ? NoteSearchField : FolderSearchField, focused);
        }

        // After layout: a field shown this frame cannot take the keyboard until it has been measured.
        _ = DispatcherQueue.TryEnqueueGuarded(DispatcherQueuePriority.Low, () => SearchSurface?.FocusBox());
    }

    /// <summary>
    /// The global search shortcut (F21, #159; parity E2, G3): Noto is shown by the app, and Search opens as Ctrl+F opens
    /// it, from wherever Noto was. The Recycle Bin is left first; the welcome tour is left alone.
    /// </summary>
    internal void OpenSearchFromShortcut()
    {
        if (WelcomeSurface is not null)
        {
            return;
        }

        if (RecycleBinSurface is not null)
        {
            CloseRecycleBin();
        }

        // After the surfaces left have given their focus back, so Search's box has the keyboard last.
        _ = DispatcherQueue.TryEnqueueGuarded(DispatcherQueuePriority.Low, OpenSearch);
    }

    /// <summary>
    /// Starts searching with <paramref name="field"/>: what it finds is made now, beside the list it takes the place of while
    /// something is typed, and let go when Search is closed.
    /// </summary>
    private void BeginSearch(SearchField field, Control? returnFocus)
    {
        if (Search is null)
        {
            return;
        }

        bool inFolder = field == NoteSearchField;
        FolderId? scope = inFolder ? _openFolderId : null;
        string? scopeName = scope is { } folder ? Folders.FirstOrDefault(f => f.Id == folder.Value)?.Name : null;

        // Beside the folders, what is found takes the notes' place and the folders stay.
        FrameworkElement list = inFolder || IsSideBySide ? NoteList : FolderCard;

        var page = new SearchResultsView(Search, field, scope, scopeName);
        Grid.SetRow(page, Grid.GetRow(list));
        page.ShowingChanged += OnSearchShowingChanged;
        page.OpenRequested += OnSearchOpenRequested;
        page.CopyRequested += OnSearchCopyRequested;
        page.LaunchRequested += OnSearchLaunchRequested;
        page.FolderRequested += OnSearchFolderRequested;

        // Right after the list, so Tab goes from the field to the results and then to what is under them.
        UIElementCollection beside = ((Panel)list.Parent).Children;
        beside.Insert(beside.IndexOf(list) + 1, page);
        SearchSurface = page;
        _searchReturnFocus = returnFocus is SearchField ? null : returnFocus;

        NoteSearchField.Visibility = inFolder ? Visibility.Visible : Visibility.Collapsed;
        ShowListOrResults();
        page.Run();
        Trace.WriteLine("Noto.Search opened");
    }

    /// <summary>
    /// Leaves Search: the field is emptied (in a folder, put away) and the list is back, with focus where it was, unless a
    /// result takes it or the keyboard is somewhere else already.
    /// </summary>
    private void CloseSearch(bool restoreFocus = true)
    {
        if (SearchSurface is not { } page)
        {
            return;
        }

        // More's "Close search" too: what had the keyboard when the menu opened may be the field that goes away.
        object? focused = Content?.XamlRoot is { } root ? FocusManager.GetFocusedElement(root) : null;
        bool hadKeyboard = focused is null or MenuFlyoutItem || IsInSearch(focused);
        Control list = page.SearchBox == NoteSearchField ? NoteList : FolderList;

        page.Release();
        ((Panel)page.Parent).Children.Remove(page);
        page.ShowingChanged -= OnSearchShowingChanged;
        page.OpenRequested -= OnSearchOpenRequested;
        page.CopyRequested -= OnSearchCopyRequested;
        page.LaunchRequested -= OnSearchLaunchRequested;
        page.FolderRequested -= OnSearchFolderRequested;
        SearchSurface = null;

        NoteSearchField.Visibility = Visibility.Collapsed;
        ShowListOrResults();

        Control restore = _searchReturnFocus is { IsLoaded: true, Visibility: Visibility.Visible } previous ? previous : list;
        _searchReturnFocus = null;

        if (restoreFocus && hadKeyboard)
        {
            _ = DispatcherQueue.TryEnqueueGuarded(DispatcherQueuePriority.Low, () => restore.Focus(FocusState.Programmatic));
        }

        Trace.WriteLine("Noto.Search closed");
    }

    private void OnSearchShowingChanged(object? sender, EventArgs e) => ShowListOrResults();

    /// <summary>Shows the folders and the notes, or the results in their place (<see cref="ShowsResults"/>).</summary>
    private void ShowListOrResults()
    {
        UpdateCreateRow();
        RefreshHeaders();
        RefreshNoteFoot();
    }

    /// <summary>Whether <paramref name="source"/> is the search field in use or in what it found.</summary>
    private static bool IsInSearch(object? source)
    {
        for (var node = source as DependencyObject; node is not null; node = VisualTreeHelper.GetParent(node))
        {
            if (node is SearchField or SearchResultsView)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The folder list's field is always there, so it is also reached by Tab or a click: what had the keyboard gets it back.</summary>
    private void OnFolderSearchGettingFocus(UIElement sender, GettingFocusEventArgs args) => _beforeFolderSearch = args.OldFocusedElement as Control;

    private void OnFolderSearchGotFocus(object sender, RoutedEventArgs e)
    {
        if (SearchSurface is null)
        {
            BeginSearch(FolderSearchField, _beforeFolderSearch);
        }
    }

    /// <summary>
    /// Text in the folder list's field with Search closed: put there without the keyboard (dictation, assistive technology), or
    /// typed after Search was closed under it. Never for no text: closing Search empties the field, and is told so here after.
    /// </summary>
    private void OnFolderSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        if (SearchSurface is null && FolderSearchField.Text.Length > 0)
        {
            BeginSearch(FolderSearchField, returnFocus: null);
        }
    }

    /// <summary>
    /// The keyboard left the folder list's field with nothing typed: Search is closed, as if it had only been passed by. Checked
    /// once focus has landed, since the element losing it cannot yet tell where it goes.
    /// </summary>
    private void OnFolderSearchLostFocus(object sender, RoutedEventArgs e) =>
        _ = DispatcherQueue.TryEnqueueGuarded(DispatcherQueuePriority.Low, () =>
        {
            if (SearchSurface?.SearchBox == FolderSearchField
                && FolderSearchField.Text.Length == 0
                && Content?.XamlRoot is { } root
                && FocusManager.GetFocusedElement(root) is { } focused
                && !IsInSearch(focused))
            {
                CloseSearch(restoreFocus: false);
            }
        });

    /// <summary>The header's search button opens Search in the folder, as Ctrl+F does (F5, #148), and closes it when it is open.</summary>
    private void OnSearchClick(object sender, RoutedEventArgs e) => ToggleSearch();

    /// <summary>Opens Search, or closes it: the header's button and More's item, which say which it is.</summary>
    private void ToggleSearch()
    {
        if (SearchSurface is null)
        {
            OpenSearch();
        }
        else
        {
            CloseSearch();
        }

        // The button flips itself; it shows whether Search is open.
        RefreshHeaders();
    }

    private void OnSearchOpenRequested(object? sender, SearchResultItem item)
    {
        if (item.Note is { } note)
        {
            OpenFromSearch(note.FolderId, note.Id, note.Caret);
        }
        else if (item.Folder is { } folder)
        {
            OpenFromSearch(folder.Id, null, 0);
        }
    }

    /// <summary>Ctrl+Click on a note (#197; parity E5, G49): its folder is entered, Search closed, no note opened.</summary>
    private void OnSearchFolderRequested(object? sender, FolderId folder) => OpenFromSearch(folder, null, 0);

    /// <summary>
    /// Opens a result (ADR-018 §3): enters its folder (leaving the open one, saving first), then edits the note with
    /// the caret at its first match. A failed save keeps the stack, the card and its text, and says why.
    /// </summary>
    private void OpenFromSearch(FolderId folder, NoteId? note, int caret)
    {
        CloseSearch(restoreFocus: false);

        if (_openFolderId != folder)
        {
            if (_openFolderId is not null && !LeaveForAnotherFolder())
            {
                return;
            }

            _selectedId = folder.Value;
            RestoreSelection();
            if (FolderList.SelectedItem is not FolderListItem selected || selected.Id != folder.Value)
            {
                return;
            }

            // Queues the stack's read and its focus; the edit below is queued after both.
            EnterSelectedFolder();
        }
        else if (note is null)
        {
            MoveFocusToNotes();
        }

        if (note is { } id)
        {
            _ = DispatcherQueue.TryEnqueueGuarded(DispatcherQueuePriority.Low, () => EditFromSearch(id, caret));
        }
    }

    private void EditFromSearch(NoteId note, int caret)
    {
        EditCard(note.Value, CaretPlacement.Start);
        if (_stack.Editing != note)
        {
            return;
        }

        if (_editor is { } host && host.Note == note)
        {
            host.PlaceCaretAt(caret);
        }
        else
        {
            _pendingCaretAt = caret;
        }
    }

    /// <summary>
    /// Quick copy (E3): the text goes to the clipboard, Search closes and Noto hides, so the app the user came from
    /// has focus and a paste lands there (D36). A clipboard another app holds open copies nothing, and says so.
    /// </summary>
    private void OnSearchCopyRequested(object? sender, string text)
    {
        try
        {
            var package = new DataPackage();
            package.SetText(text);
            Clipboard.SetContent(package);
        }
        catch (COMException)
        {
            SearchSurface?.ShowNotice("Nothing was copied: another app is using the clipboard. Try again.");
            return;
        }

        CloseSearch();

        // Queued behind CloseSearch's focus restore, at the same priority: that focus lands while Noto is still in
        // front. Run after the hide, focusing the hidden window activates it again, and Noto came back (measured: about
        // one Ctrl+C in two).
        _ = DispatcherQueue.TryEnqueueGuarded(DispatcherQueuePriority.Low, () => DismissRequested?.Invoke(this, EventArgs.Empty));
    }

    /// <summary>
    /// Ctrl+R (#197; parity D37, E4, G48): the note's first link is opened as the editor opens one (ADR-019 §2), then
    /// Search closes and Noto hides, as quick copy does (E3): what was launched is in front, not the drawer. All three
    /// are queued at one priority, in order: focus comes back, then the launch runs while Noto is still in front (so
    /// Windows lets the app it opens come forward), then the hide. A file or folder that is gone says so in Search;
    /// one that asks first keeps Noto shown, so the question is seen.
    /// </summary>
    private void OnSearchLaunchRequested(object? sender, string destination)
    {
        LinkCheck check = ShellLaunch.Inspect(destination);
        if (!check.Exists)
        {
            SearchSurface?.ShowNotice("That file or folder is no longer there.");
            return;
        }

        CloseSearch();
        _ = DispatcherQueue.TryEnqueueGuarded(DispatcherQueuePriority.Low, () => OpenLink(destination));
        if (!check.AsksFirst)
        {
            _ = DispatcherQueue.TryEnqueueGuarded(DispatcherQueuePriority.Low, () => DismissRequested?.Invoke(this, EventArgs.Empty));
        }
    }
}
