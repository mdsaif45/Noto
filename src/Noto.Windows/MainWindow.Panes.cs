using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Noto.Core.Folders;
using Noto.Core.Storage;
using Noto.Platform.Windows;
using Noto.UI.Controls;
using Noto.UI.Layout;
using DispatcherQueuePriority = Microsoft.UI.Dispatching.DispatcherQueuePriority;

namespace Noto;

/// <summary>
/// Where the drawer's surfaces are (ADR-016, amended for the redesign's phase 7): one at a time, or, when the drawer is
/// <see cref="LayoutClass.Wide"/>, the folders in a pane at the left and the open folder's notes beside them. The surfaces are
/// the same two either way and are only placed, so what is being typed, its caret and its undo are untouched when the drawer
/// is made wider or narrower.
/// </summary>
/// <remarks>
/// Side by side, the folder chosen in the pane is the open one: there is no Back, moving through the folders opens each, and
/// one is always open while there is any. With no folder there are no notes to show, so the folders have the whole drawer.
/// </remarks>
public sealed partial class MainWindow
{
    private bool _wide;
    private DataTemplate? _folderCardRow;
    private Style? _folderCardRowStyle;

    /// <summary>Whether the folders are beside the notes (or beside the Recycle Bin, which takes the notes' place).</summary>
    private bool IsSideBySide { get; set; }

    /// <summary>
    /// Puts every surface in its place: the one path that shows, hides or places them, called whenever the drawer's class
    /// changes or a surface is opened or closed.
    /// </summary>
    private void ArrangePanes()
    {
        static Visibility When(bool shown) => shown ? Visibility.Visible : Visibility.Collapsed;

        static void Place(FrameworkElement surface, bool beside)
        {
            Grid.SetColumn(surface, beside ? 1 : 0);
            Grid.SetColumnSpan(surface, beside ? 1 : 2);
        }

        bool covered = WelcomeSurface is not null;
        bool folder = _openFolderId is not null;
        bool bin = RecycleBinSurface is not null;
        bool beside = _wide && (folder || bin);

        PaneColumn.Width = new GridLength(beside ? DrawerLayout.PaneWidth : 0);
        Grid.SetColumnSpan(PaneRoot, beside ? 1 : 2);
        Place(NoteRoot, beside);
        PaneRoot.Visibility = When(!covered && (beside || !(folder || bin)));
        NoteRoot.Visibility = When(!covered && folder && !bin);

        if (RecycleBinSurface is { } page)
        {
            Place(page, beside);
            page.Visibility = When(!covered);
        }

        if (beside != IsSideBySide)
        {
            IsSideBySide = beside;
            DressFolders();
        }

        RefreshHeaders();
    }

    /// <summary>
    /// The folders as a card of their own, or as the rows of a pane: an icon, the name, and how many notes, with the open
    /// one a card on the pane, as the Settings window's pages are.
    /// </summary>
    private void DressFolders()
    {
        _folderCardRow ??= FolderList.ItemTemplate;
        _folderCardRowStyle ??= FolderList.ItemContainerStyle;

        ResourceDictionary app = Application.Current.Resources;
        Visibility alone = IsSideBySide ? Visibility.Collapsed : Visibility.Visible;

        FolderList.ItemContainerStyle = IsSideBySide ? (Style)app["FolderPaneRowStyle"] : _folderCardRowStyle;
        FolderList.ItemTemplate = IsSideBySide ? (DataTemplate)WorkspaceContent.Resources["FolderPaneRow"] : _folderCardRow;
        FolderCard.IsPlain = IsSideBySide;
        PaneFill.Visibility = IsSideBySide ? Visibility.Visible : Visibility.Collapsed;
        LandingTitle.Style = (Style)app[IsSideBySide ? "SurfaceTitleStyle" : "LandingTitleStyle"];
        CreateTile.Visibility = alone;

        // The folders are in sight: there is nothing to go back to, and the open folder's name needs no list of others.
        BackButton.Visibility = alone;
        NotesHeader.ColumnSpacing = IsSideBySide ? 0 : (double)app["SpaceXS"];
        RecentFoldersChevron.Visibility = alone;
        RecentFoldersButton.IsHitTestVisible = RecentFoldersButton.IsTabStop = !IsSideBySide;

        FolderSearchField.PlaceholderText = IsSideBySide ? "Search" : "Search notes";
        FolderSearchField.Hint = IsSideBySide ? string.Empty : "Ctrl F";
    }

    /// <summary>
    /// The drawer was made wider or narrower. Within a class only the pane's width can change. Across Wide the surfaces are
    /// placed anew: what was searched for is searched again where the results now go, the folders are read again, since they
    /// were out of sight while notes were made and moved, and the keyboard stays with what the user was in.
    /// </summary>
    private void OnDrawerLayoutChanged(object? sender, EventArgs e)
    {
        bool wide = DrawerLayout.LayoutClass == LayoutClass.Wide;
        if (wide == _wide)
        {
            ArrangePanes();
            return;
        }

        _wide = wide;

        object? focused = Content?.XamlRoot is { } root ? FocusManager.GetFocusedElement(root) : null;
        bool searching = IsInSearch(focused);
        bool inFolders = IsWithin(PaneRoot, focused);
        string sought = SearchSurface?.SearchBox.Text ?? string.Empty;

        CloseSearch(restoreFocus: false);

        if (_renamingId is not null)
        {
            CancelRename();
        }

        ArrangePanes();

        if (wide && _state == PaneState.Loaded)
        {
            Refresh();
        }

        if (sought.Length > 0)
        {
            SearchField field = !wide && _openFolderId is not null ? NoteSearchField : FolderSearchField;
            BeginSearch(field, returnFocus: null);
            field.Text = sought;

            if (searching)
            {
                _ = DispatcherQueue.TryEnqueueGuarded(DispatcherQueuePriority.Low, () => SearchSurface?.FocusBox());
            }
        }
        else if (inFolders && PaneRoot.Visibility != Visibility.Visible && NoteRoot.Visibility == Visibility.Visible)
        {
            _ = DispatcherQueue.TryEnqueueGuarded(DispatcherQueuePriority.Low, MoveFocusToNotes);
        }
    }

    /// <summary>
    /// After the folders are read, in a wide drawer: the open folder is the one selected, under its name as it is now; when
    /// there is none open, one is opened: the one selected, else the one last opened, else the first.
    /// </summary>
    private void SettlePanes()
    {
        if (!_wide || _state != PaneState.Loaded)
        {
            return;
        }

        if (_openFolderId is { } open && Folders.FirstOrDefault(f => f.Id == open.Value) is { } shown)
        {
            NameOpenFolder(shown);
            _selectedId = shown.Id;
            RestoreSelection();
        }
        else if (_openFolderId is null && RecycleBinSurface is null && Folders.Count > 0)
        {
            string? last = OtherRecentFolders() is [var recent, ..] ? recent.Id.Value : null;
            _selectedId = (Folders.FirstOrDefault(f => f.Id == _selectedId) ?? Folders.FirstOrDefault(f => f.Id == last) ?? Folders[0]).Id;
            RestoreSelection();
            EnterFolder(takeFocus: false);
        }

        ArrangePanes();
    }

    /// <summary>
    /// Side by side, the folder selected in the pane is opened, with the keyboard left on it. Once the list has settled:
    /// reading the folders again, or dragging one, takes the selection away and puts it back, and a key held down passes
    /// folders nobody stopped on.
    /// </summary>
    private void FollowSelection() =>
        _ = DispatcherQueue.TryEnqueueGuarded(DispatcherQueuePriority.Low, () =>
        {
            if (!IsSideBySide || _dragging is not null || _state != PaneState.Loaded)
            {
                return;
            }

            if (FolderList.SelectedItem is not FolderListItem chosen)
            {
                // Ctrl+click takes the selection off: a folder is open, so it is still the one chosen.
                SettlePanes();
                return;
            }

            // The Recycle Bin is left for a folder the user went to, not for the list being read again under it.
            bool byUser = Content?.XamlRoot is { } root && IsWithin(FolderList, FocusManager.GetFocusedElement(root));
            if (_openFolderId?.Value != chosen.Id && (RecycleBinSurface is null || byUser))
            {
                EnterFolder(takeFocus: false);
            }
        });

    /// <summary>A click on the folder already open: its notes are back, if search results or the Recycle Bin have their place.</summary>
    private void ShowOpenFolder()
    {
        if (RecycleBinSurface is not null)
        {
            CloseRecycleBin(restoreFocus: false);
        }

        CloseSearch(restoreFocus: false);
    }

    /// <summary>
    /// Leaves the open folder for another: with the folders beside it, no surface is gone back to; otherwise as Back does.
    /// Saves the card being edited first.
    /// </summary>
    /// <returns>Whether no folder is open: false when the card could not be saved, which its notice says.</returns>
    private bool LeaveForAnotherFolder()
    {
        if (!IsSideBySide)
        {
            LeaveFolder();
        }
        else if (!CloseOpenFolder())
        {
            // The pane says which folder is open, and it still is.
            SettlePanes();
        }

        return _openFolderId is null;
    }

    /// <summary>How many notes each folder has, read again: with the folders in sight, a note made, moved or deleted changes a count there.</summary>
    private void RefreshCounts()
    {
        if (!IsSideBySide)
        {
            return;
        }

        try
        {
            IReadOnlyDictionary<FolderId, int> counts = _listFolders.NoteCounts();
            foreach (FolderListItem folder in Folders)
            {
                folder.NoteCount = counts.GetValueOrDefault(FolderId.From(folder.Id));

                // What a screen reader hears is on the row's container (OnRowContainerContentChanging), which is not made again.
                if (FolderList.ContainerFromItem(folder) is ListViewItem row)
                {
                    Accessible.SetRowState(row, folder.HelpText);
                }
            }
        }
        catch (StorageException ex)
        {
            // A count that is behind until the next read is not worth a notice over the notes.
            Trace.WriteLine($"Noto.Folders counts not read: {ex.GetType().Name}");
        }
    }

    /// <summary>Whether <paramref name="element"/> is <paramref name="surface"/> or in it.</summary>
    private static bool IsWithin(DependencyObject surface, object? element)
    {
        for (var node = element as DependencyObject; node is not null; node = VisualTreeHelper.GetParent(node))
        {
            if (ReferenceEquals(node, surface))
            {
                return true;
            }
        }

        return false;
    }
}
