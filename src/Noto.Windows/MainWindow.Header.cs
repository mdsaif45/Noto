using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Noto.Core.Folders;
using Noto.Platform.Windows;
using Noto.UI.Controls;
using Noto.UI.Layout;

namespace Noto;

/// <summary>
/// The drawer's one-row headers and their More menu (the redesign, phase 3; ADR-007, amended), Keep Noto open and Dock,
/// which are in that menu, and what the drawer's own width changes (<see cref="AdaptiveHost"/>).
/// </summary>
public sealed partial class MainWindow
{
    // Keep Noto open is on. For this session only: every launch starts with it off.
    private bool _pinned;

    /// <summary>Keep Noto open changed (parity A9). Session-only: nothing is stored.</summary>
    public event EventHandler<bool>? PinChanged;

    /// <summary>Dock was chosen by the user in More (#203): the new state, to be stored.</summary>
    public event EventHandler<bool>? DockChanged;

    /// <summary>The drawer is too narrow for all of its header's buttons: what does not fit is in More.</summary>
    private bool IsNarrow => DrawerLayout.LayoutClass == LayoutClass.Compact;

    /// <summary>The More button of the surface that is showing.</summary>
    private Button MoreButton => NoteRoot.Visibility == Visibility.Visible ? NotesMoreButton : FoldersMoreButton;

    /// <summary>
    /// Keeps the workspace open while another application has the keyboard (parity A9), or lets it hide again: the one path,
    /// for More, the eye, <c>Ctrl+D</c> and the global Keep Noto open shortcut (#198). Never called at launch: every launch
    /// starts with it off.
    /// </summary>
    internal void SetPinned(bool pinned)
    {
        if (_pinned == pinned)
        {
            return;
        }

        _pinned = pinned;
        RefreshHeaders();
        PinChanged?.Invoke(this, pinned);
    }

    /// <summary>The eye is there only while Noto stays open, so a click on it turns that off; the keyboard goes to More beside it.</summary>
    private void OnKeepOpenToggleClick(object sender, RoutedEventArgs e)
    {
        SetPinned(false);
        _ = MoreButton.Focus(FocusState.Programmatic);
        Announce("Keep Noto open off", MoreButton);
    }

    /// <summary>
    /// <c>Ctrl+D</c> toggles Keep Noto open from any surface (#146; inside Noto only: the global keep-open shortcut, #198,
    /// is a separate, rebindable chord, off by default, that takes the same <see cref="SetPinned"/>). The new state is
    /// announced, as little else on screen moves.
    /// </summary>
    private void OnKeepOpenAccelerator(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        SetPinned(!_pinned);
        Announce(_pinned ? "Keep Noto open on" : "Keep Noto open off", FocusManager.GetFocusedElement(Content.XamlRoot) as UIElement ?? MoreButton);
    }

    /// <summary>
    /// Shows the stored Dock setting (#203), at launch and whenever it changes. Never raises <see cref="DockChanged"/>,
    /// so showing a value cannot write it back.
    /// </summary>
    internal void SetDock(bool on)
    {
        // Docked is flush, undocked floats (D10): drawn now, not at the next restart or the next move. More's tick reads it.
        _flush = on;
        ApplyShape();
        DrawerShapeChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>The drawer's width class changed: a window has no visual states, so its two surfaces are told here.</summary>
    private void OnDrawerLayoutChanged(object? sender, EventArgs e) => RefreshHeaders();

    /// <summary>
    /// Shows in each header what fits and can be used now. Called when the width class, Keep Noto open, the folders or the
    /// notes change.
    /// </summary>
    private void RefreshHeaders()
    {
        static Visibility When(bool shown) => shown ? Visibility.Visible : Visibility.Collapsed;

        bool wide = !IsNarrow;
        FoldersKeepOpenToggle.Visibility = KeepOpenToggle.Visibility = When(_pinned && wide);
        FoldersKeepOpenToggle.IsChecked = KeepOpenToggle.IsChecked = _pinned;
        RecycleBinLabel.Visibility = When(wide);

        NewFolderButton.IsEnabled = _state == PaneState.Loaded;
        FoldersNewNoteButton.IsEnabled = _state == PaneState.Loaded;

        // With no folders there is nothing to search or to write in, and New folder is the button under the message.
        NewFolderButton.Visibility = FolderSearchField.Visibility = FoldersNewNoteButton.Visibility = When(Folders.Count > 0);

        // What a search found is in the notes' place (MainWindow.Search.cs).
        bool empty = _noteState == NoteState.Loaded && Notes.Count == 0;
        NoteList.Visibility = When(!ShowsResults);
        EmptyNotes.Visibility = When(empty && !ShowsResults);
        NewNoteButton.Visibility = When(Notes.Count > 0);
        SearchButton.Visibility = When(wide && Notes.Count > 0);
        SearchButton.IsChecked = SearchSurface is not null;
        NewNoteButton.IsEnabled = _noteState == NoteState.Loaded;
    }

    /// <summary>
    /// The list ends above the New note button while a card is edited, so the button never covers the text being typed or
    /// the card's bar; at rest it floats over the list, whose last card can be scrolled clear of it. Search results end above
    /// it too: they are rows of one card, which it would cut.
    /// </summary>
    private void RefreshNoteFoot() =>
        NoteFootRoom.Visibility = ShowsResults || Notes.Any(static card => card.IsEditing) ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>
    /// More, on either surface: what is not needed all the time, each with its key. Built when opened, so it says what is
    /// on, and an item that would change nothing is disabled.
    /// </summary>
    private void OnMoreClick(object sender, RoutedEventArgs e)
    {
        var menu = new MenuFlyout { Placement = FlyoutPlacementMode.BottomEdgeAlignedRight }.Themed();
        ScrollBars.Watch(menu);
        bool inFolder = NoteRoot.Visibility == Visibility.Visible;

        // The folder list has its search field; a narrow header has no room for the stack's button. An empty folder has neither:
        // there is nothing in it to find (Ctrl+F still searches every note).
        if (inFolder && IsNarrow && Notes.Count > 0)
        {
            menu.Items.Add(WithIcon(SearchSurface is null ? MenuItem("Search", "Ctrl+F", ToggleSearch) : MenuItem("Close search", string.Empty, ToggleSearch), Icons.Search));
            menu.Items.Add(new MenuFlyoutSeparator());
        }

        menu.Items.Add(Toggle("Keep Noto open", "Ctrl+D", Icons.KeepOpen, _pinned, () => SetPinned(!_pinned), "Noto stays in sight while you use another window."));

        // They act on the notes, so not while results are in their place.
        if (inFolder && !ShowsResults)
        {
            menu.Items.Add(new MenuFlyoutSeparator());
            menu.Items.Add(WithIcon(MenuItem("Fold all", "Ctrl+Alt+Shift+Left", () => FoldAll(folded: true), _stack.CanFoldAll(folded: true)), Icons.ChevronUp));
            menu.Items.Add(WithIcon(MenuItem("Unfold all", "Ctrl+Alt+Shift+Right", () => FoldAll(folded: false), _stack.CanFoldAll(folded: false)), Icons.ChevronDown));
            menu.Items.Add(SortByMenu());
        }

        menu.Items.Add(new MenuFlyoutSeparator());
        menu.Items.Add(Toggle(
            "Dock to the edge",
            string.Empty,
            _shapedFor == DockEdge.Left ? Icons.DockLeft : Icons.DockRight,
            _flush,
            () => DockChanged?.Invoke(this, !_flush),
            "Other windows resize to sit beside Noto instead of going under it."));
        menu.Items.Add(WithIcon(MenuItem("Settings", "Ctrl+,", () => SettingsRequested?.Invoke(this, EventArgs.Empty)), Icons.Settings));
        menu.ShowAt((FrameworkElement)sender);
    }

    /// <summary>Sort by (#242, C10): the open folder's own order, ticked.</summary>
    private MenuFlyoutSubItem SortByMenu()
    {
        var sortBy = new MenuFlyoutSubItem { Text = "Sort by", Icon = new FontIcon { Glyph = Icons.Sort }, IsEnabled = _noteState == NoteState.Loaded };

        foreach (NoteSort sort in Enum.GetValues<NoteSort>())
        {
            var item = new RadioMenuFlyoutItem
            {
                Text = NoteSorts.NameOf(sort),
                GroupName = "NoteSort",
                IsChecked = _stack.Sort == sort,
            };
            item.Click += (_, _) => SortNotes(sort);
            sortBy.Items.Add(item);
        }

        return sortBy;
    }

    private static MenuFlyoutItem WithIcon(MenuFlyoutItem item, string glyph)
    {
        item.Icon = new FontIcon { Glyph = glyph };
        return item;
    }

    /// <summary>An item that is on or off, ticked when on; <paramref name="help"/> says what it does, as its tooltip too.</summary>
    private static ToggleMenuFlyoutItem Toggle(string text, string keys, string glyph, bool on, Action action, string help)
    {
        var item = new ToggleMenuFlyoutItem { Text = text, KeyboardAcceleratorTextOverride = keys, IsChecked = on, Icon = new FontIcon { Glyph = glyph } };
        AutomationProperties.SetHelpText(item, help);
        ToolTipService.SetToolTip(item, help);
        item.Click += (_, _) => action();
        return item;
    }
}
