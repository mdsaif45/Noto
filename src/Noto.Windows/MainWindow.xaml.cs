using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Noto.Core.Activation;
using Noto.Core.Automation;
using Noto.Core.Commands;
using Noto.Core.Folders;
using Noto.Core.Images;
using Noto.Core.Markdown;
using Noto.Core.Notes;
using Noto.Core.Ordering;
using Noto.Core.Storage;
using Noto.Core.Workspace;
using Noto.Platform.Windows;
using Noto.UseCases.Commands;
using Noto.UseCases.Folders;
using Noto.UseCases.Notes;
using Noto.UseCases.Workspace;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;
using Windows.UI.Core;
using Windows.UI.ViewManagement;
using DispatcherQueueTimer = Microsoft.UI.Dispatching.DispatcherQueueTimer;

namespace Noto;

/// <summary>
/// The M2-1 Folder Pane.
/// </summary>
/// <remarks>
/// <para>
/// Receives <b>use cases</b>, never repositories or a database. The
/// composition root in <see cref="App"/> owns the concrete Infrastructure
/// types; this class cannot reach SQLite even by accident, which is the
/// boundary ADR-009 requires expressed as a constructor signature.
/// </para>
/// <para>
/// <b>Every mutation re-queries.</b> After a successful command the pane asks
/// the database again rather than editing its own list. ADR-010 is explicit
/// that "events are not the persistence mechanism. The database is." — and the
/// engine makes that concrete: O2 decides where a folder sits, so a create or
/// a rename can move a row and only the query knows where.
/// </para>
/// <para>
/// No MVVM framework, no DI container, no state library. One collection, one
/// selected id and a small state enum are the whole model. Code-behind is the
/// deliberate choice for a single pane; introducing MVVM because this file is
/// growing would be adopting an architecture to solve a file-length problem.
/// </para>
/// </remarks>
public sealed partial class MainWindow : Window
{
    private readonly ListFoldersQuery _listFolders;
    private readonly NoteStackSession _stack;
    private readonly CommandDispatcher _commands;

    /// <summary>
    /// The selected folder, by id.
    /// </summary>
    /// <remarks>
    /// Never an index. Folder names are not unique (Case G) and O2 can move a
    /// row when it is renamed, so an index goes stale across the re-query that
    /// every mutation performs.
    /// </remarks>
    private string? _selectedId;

    private PaneState _state = PaneState.Loading;

    /// <summary>The row being renamed, or <see langword="null"/>.</summary>
    private string? _renamingId;

    /// <summary>
    /// The folder whose notes are shown, or <see langword="null"/> when the
    /// folder list is the active surface.
    /// </summary>
    /// <remarks>
    /// Doubles as the "which surface is active" flag. A separate boolean could
    /// disagree with it; one field cannot.
    /// </remarks>
    private FolderId? _openFolderId;

    /// <summary>The selected card, by id. Never an index.</summary>
    private string? _selectedNoteId;

    private NoteState _noteState = NoteState.Loading;

    /// <summary>The editing card's editor while it is realised; the text itself is the stack's.</summary>
    private NoteEditorHost? _editor;

    // #337: the stack's own motion, and the switch of the editing card in flight (its phases, traced when its editor is in).
    private readonly CardMotion _cardMotion;
    private CardSwitch? _switch;
    private TimeSpan _lastSave;
    private TimeSpan _lastUnload;

    /// <summary>Where the caret goes once the editing card's editor is realised; <see langword="null"/> when placed.</summary>
    private CaretPlacement? _pendingCaret;

    /// <summary>
    /// The note and the exact text whose save failed when the window was last
    /// asked to close, or <see langword="null"/>.
    /// </summary>
    /// <remarks>
    /// The text itself rather than a flag: it cannot be left stale. It applies
    /// only while that note is being edited with exactly that text — an edit,
    /// another card or leaving editing makes it inert without anything having
    /// to clear it.
    /// </remarks>
    private (string NoteId, string Text)? _failedCloseSave;

    /// <summary>Writes unsaved text while the user types (parity B19, P2.1): armed by each change, see <see cref="ArmAutosave"/>.</summary>
    private readonly DispatcherQueueTimer _autosave;

    /// <summary>When the editing card's text last became unsaved (a <see cref="Stopwatch"/> timestamp); 0 when it is saved.</summary>
    private long _unsavedSince;

    /// <summary>When one click last entered a folder (an <see cref="Environment.TickCount64"/>), see <see cref="OnNoteListTapped"/>.</summary>
    private long _enteredByClickAt;

    /// <summary>The click that last began editing a card, see <see cref="OnNoteListPointerPressed"/>; <see langword="null"/> once used.</summary>
    private CardClick? _cardClick;

    /// <summary>When a double-click last folded or unfolded a card (an <see cref="Environment.TickCount64"/>), see <see cref="OnNoteListTapped"/>.</summary>
    private long _foldedByClickAt;

    /// <summary>Windows' own settings, read live: the double-click time.</summary>
    private readonly UISettings _system = new();

    public MainWindow(
        ListFoldersQuery listFolders,
        NoteStackSession stack,
        CommandDispatcher commands)
    {
        // Queries are read directly; every mutation is dispatched (ADR-010, #21). The note stack does both for notes.
        _listFolders = listFolders ?? throw new ArgumentNullException(nameof(listFolders));
        _stack = stack ?? throw new ArgumentNullException(nameof(stack));
        _commands = commands ?? throw new ArgumentNullException(nameof(commands));
        _automation = new AutomationOrder(DoAutomation);

        InitializeComponent();

        // Each row's states for assistive technology go on its container (OnRowContainerContentChanging).
        FolderList.ContainerContentChanging += OnRowContainerContentChanging;
        NoteList.ContainerContentChanging += OnRowContainerContentChanging;

        // A double-click on a card folds or unfolds it (B12, #190). Handled events too: the second press lands in the
        // editor the first click opened, which handles it.
        NoteList.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler(OnNoteListPointerPressed), handledEventsToo: true);

        // A press outside the card being edited leaves editing (#325).
        AttachClickOutside();

        // Files dropped on a folder or the stack are imported (F9, #152).
        AttachDropTargets();

        AppWindow.Closing += OnAppWindowClosing;

        _autosave = DispatcherQueue.CreateTimer();
        _autosave.IsRepeating = false;
        _autosave.Tick += OnAutosaveTick;

        // A card's links open through the same checks as the editor's (ADR-019 §2).
        MarkdownReadView.OpenLink = QueueOpenLink;

        // A card's swatch copies its colour (#257), said on the stack's status line.
        MarkdownReadView.CopyColor = CopyColor;

        // F2: the window is see-through, so the drawer can slide in with its own background (TransparentBackdrop).
        SystemBackdrop = new TransparentBackdrop();

        // Slice 1.3, F2: the drawer's motion; the coordinator runs its slide, the navigation below a surface's.
        // What slides is the root, as wide as the window, with the card and its shadow in it; the card is what is clipped.
        Motion = new ContentMotion(WorkspaceRoot, WorkspaceContent);
        _cardMotion = new CardMotion(NoteList, Motion);
        _shadow = new DrawerShadow(DrawerShadowHost, DrawerShadowCaster, DrawerShadowColour);

        // New in the header follows the surface that is showing (RefreshNewItem): a folder on the folder list, a note in a folder.
        _ = PaneRoot.RegisterPropertyChangedCallback(UIElement.VisibilityProperty, (_, _) => RefreshNewItem());
        _ = NoteRoot.RegisterPropertyChangedCallback(UIElement.VisibilityProperty, (_, _) => RefreshNewItem());

        // Ctrl+, opens Settings from every surface (Slice 1), wherever focus is. On the root, as Ctrl+W is. Added
        // here because XAML cannot name the comma key (VK_OEM_COMMA has no VirtualKey member).
        var openSettings = new KeyboardAccelerator { Key = (VirtualKey)0xBC, Modifiers = VirtualKeyModifiers.Control };
        openSettings.Invoked += OnSettingsAccelerator;
        WorkspaceRoot.KeyboardAccelerators.Add(openSettings);

        // Ctrl+= (Ctrl++) and Ctrl+- make the note text larger and smaller (F13, G41, G42), on the number row or the
        // keypad, from every surface; the editor hands them on as it does Ctrl+, (NoteEditorHost).
        foreach ((VirtualKey key, VirtualKeyModifiers modifiers, int direction) in new[]
        {
            ((VirtualKey)0xBB, VirtualKeyModifiers.Control, 1),
            ((VirtualKey)0xBB, VirtualKeyModifiers.Control | VirtualKeyModifiers.Shift, 1),
            (VirtualKey.Add, VirtualKeyModifiers.Control, 1),
            ((VirtualKey)0xBD, VirtualKeyModifiers.Control, -1),
            (VirtualKey.Subtract, VirtualKeyModifiers.Control, -1),
        })
        {
            var size = new KeyboardAccelerator { Key = key, Modifiers = modifiers };
            size.Invoked += (_, args) =>
            {
                args.Handled = true;
                StepNoteSizeBy(direction);
            };
            WorkspaceRoot.KeyboardAccelerators.Add(size);
        }

        // Ctrl+F opens Search (G45, ADR-018) from every surface the same way; the editor hands it on (NoteEditorHost).
        var openSearch = new KeyboardAccelerator { Key = VirtualKey.F, Modifiers = VirtualKeyModifiers.Control };
        openSearch.Invoked += OnSearchAccelerator;
        WorkspaceRoot.KeyboardAccelerators.Add(openSearch);

        Activated += (_, e) =>
        {
            // The scroll bars are hidden while this window is not the active one and come back when it is (#335).
            ScrollBars.SetWindowActive(e.WindowActivationState != WindowActivationState.Deactivated);

            if (e.WindowActivationState == WindowActivationState.Deactivated)
            {
                // The picture preview does not stay open over a drawer the user has left (#268).
                ClosePreview();
            }
        };

        // Loading is a real state with a real transition, entered before any
        // query runs and left only when one finishes.
        //
        // The first query hangs off the root's Loaded event rather than
        // running here: the constructor executes before App calls Activate(),
        // so work started from it finishes before the window is ever shown.
        //
        // It is NOT usually visible, and that is correct rather than a defect.
        // Measured: 7.1ms to read 5003 folders — less than half a 16ms frame,
        // so the pane reaches Loaded before a frame carrying "Loading…" could
        // be presented. The state exists for the case that is slow (a large
        // database on a cold or contended disk) and for Retry, where the query
        // is re-run against a store that has already failed once. Making it
        // reliably visible would mean delaying the query on purpose, which
        // would be a worse product for a nicer screenshot.
        EnterLoading();

        PaneRoot.Loaded += OnPaneFirstLoaded;
    }

    /// <summary>
    /// Runs the first query, once the pane has actually been laid out.
    /// </summary>
    private void OnPaneFirstLoaded(object sender, RoutedEventArgs e)
    {
        // One-shot: this is the initial load, not a re-entry point.
        PaneRoot.Loaded -= OnPaneFirstLoaded;

        Refresh();
        OpenLastFolderAtStart();
        OpenWelcomeAtStart();
        RunAutomationAtStart();
    }

    /// <summary>
    /// The pane's state.
    /// </summary>
    /// <remarks>
    /// Scoped to this pane — deliberately not a global workspace state. Empty
    /// is a display variant of Loaded rather than a sibling: it allows exactly
    /// the same interactions and differs only in what is on screen, so making
    /// it a separate state would duplicate every transition.
    /// </remarks>
    private enum PaneState
    {
        Loading,
        Loaded,
        Error,
        Mutating,
    }

    /// <summary>
    /// The note stack's state.
    /// </summary>
    /// <remarks>
    /// Separate from <see cref="PaneState"/> because the two surfaces are
    /// never active at once and share no transitions. Editing a card is the
    /// stack's own state (<see cref="NoteStackSession.Editing"/>), not a member here.
    /// </remarks>
    private enum NoteState
    {
        Loading,
        Loaded,
        Error,
    }

    public ObservableCollection<FolderListItem> Folders { get; } = [];

    /// <summary>The open folder's cards, in O2 order.</summary>
    public ObservableCollection<NoteCard> Notes { get; } = [];

    /// <summary>Whether the list is showing the empty variant of Loaded.</summary>
    private bool IsEmpty => _state == PaneState.Loaded && Folders.Count == 0;

    /// <summary>
    /// Puts the pane into <see cref="PaneState.Loading"/> and paints it.
    /// </summary>
    private void EnterLoading()
    {
        _state = PaneState.Loading;
        ApplyState();
    }

    /// <summary>
    /// Recovery from <see cref="PaneState.Error"/>.
    /// </summary>
    /// <remarks>
    /// Error disables the list, the input and Create, so without this the pane
    /// is a dead end and the only way out is restarting the application. The
    /// contract requires Error -> Retry -> Loading.
    /// </remarks>
    private void OnRetryClick(object sender, RoutedEventArgs e)
    {
        EnterLoading();

        // Queued rather than called directly so the state change is applied
        // and handed back to the framework before the read begins, matching
        // the initial load. Whether a frame carrying it is actually presented
        // depends on how long the read takes.
        _ = DispatcherQueue.TryEnqueueGuarded(Refresh);
    }

    /// <summary>
    /// The read path — executes Q3 and replaces the displayed list.
    /// </summary>
    /// <remarks>
    /// Rebuilt wholesale rather than diffed. The query already returns folders
    /// in the order the contract requires (O2 — pinned first, then SortOrder,
    /// then Id), so replacing the collection keeps the view agreeing with the
    /// database by construction. Diffing would reimplement that ordering in a
    /// second place.
    /// </remarks>
    private void Refresh()
    {
        long started = Stopwatch.GetTimestamp();

        try
        {
            IReadOnlyList<Folder> folders = _listFolders.Execute();
            IReadOnlyDictionary<FolderId, int> counts = _listFolders.NoteCounts();

            Folders.Clear();
            foreach (Folder folder in folders)
            {
                Folders.Add(new FolderListItem(folder.Id.Value, folder.Name, folder.IsPinned, counts.GetValueOrDefault(folder.Id)) { NoteSort = folder.NoteSort });
            }

            _state = PaneState.Loaded;

            // A successful read answers whatever the last failure said, so the
            // notice must not outlive it — otherwise a recovered Retry still
            // shows "could not read the folders" above a working list. A
            // restore that rolled back at this start is not such a failure:
            // it is said once more, after the first load (ADR-020 §3).
            HideNotice();
            if (_restoreNotice is { } restored)
            {
                _restoreNotice = null;
                ShowNotice(restored);
            }

            // Selection survives the re-query only if the folder still exists.
            // A folder deleted elsewhere leaves a stale id that must not keep
            // a phantom row selected.
            RestoreSelection();
            ApplyState();
            TraceShown("Noto.Folders shown", $"folders={Folders.Count}", started);
        }
        catch (StorageException ex)
        {
            // The infrastructure channel. §6 keeps it separate from business
            // failure precisely so the two can be told apart here.
            _state = PaneState.Error;
            ApplyState();
            ShowNotice(FailureNotice.Could("read the folders", ex));
        }
    }

    /// <summary>
    /// Re-applies the selected id to the rebuilt list.
    /// </summary>
    private void RestoreSelection()
    {
        if (_selectedId is null)
        {
            FolderList.SelectedIndex = -1;
            return;
        }

        FolderListItem? match = Folders.FirstOrDefault(f => f.Id == _selectedId);

        if (match is null)
        {
            // The selected folder is gone — deleted outside this pane. Drop the
            // selection rather than silently selecting a neighbour, which would
            // be indistinguishable from the user having chosen it.
            _selectedId = null;
            FolderList.SelectedIndex = -1;
            return;
        }

        FolderList.SelectedItem = match;
    }

    /// <summary>
    /// Enables and disables the pane's controls for the current state.
    /// </summary>
    /// <remarks>
    /// Mutating keeps the list <i>visible</i> and merely disables input. A
    /// local SQLite write is sub-millisecond, and swapping the content for a
    /// spinner at that duration is a flicker rather than feedback.
    /// </remarks>
    private void ApplyState()
    {
        bool interactive = _state is PaneState.Loaded;

        FolderNameInput.IsEnabled = interactive;
        CreateButton.IsEnabled = interactive;
        EmptyNewFolderButton.IsEnabled = interactive;
        RefreshNewItem();
        UpdateCreateRow();
        FolderList.IsEnabled = interactive;

        // Retry is the ONLY control offered in Error, and it is offered
        // nowhere else: there is nothing to retry from a state that loaded.
        RetryButton.Visibility = _state == PaneState.Error
            ? Visibility.Visible
            : Visibility.Collapsed;
        RetryButton.IsEnabled = _state == PaneState.Error;

        // Guidance describes the LIST. It is independent of any notice, so a
        // failed mutation no longer erases the fact that the list is empty.
        switch (_state)
        {
            case PaneState.Loading:
                ShowGuidance("Loading…");
                break;

            case PaneState.Error:
                ShowGuidance("The folder list could not be loaded.");
                break;

            default:
                // An empty list says so in the empty state (D10), not in a line of guidance.
                HideGuidance();
                break;
        }
    }

    // ---------------------------------------------------------------- create

    private void OnCreateFolderClick(object sender, RoutedEventArgs e) => SubmitCreate();

    /// <summary>Whether the name box was asked for: by New in the header, Ctrl+N, the menu or the empty state (F5, #148; D10).</summary>
    private bool _creating;

    /// <summary>
    /// The name box is on the landing only when it was asked for or while it holds a name (D10): the list and the
    /// search field start at the top otherwise. The empty state is shown when there are no folders, and gives way to the
    /// box while it is open.
    /// </summary>
    private void UpdateCreateRow()
    {
        bool open = _creating || FolderNameInput.Text.Length > 0;
        CreateRow.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        EmptyState.Visibility = IsEmpty && !open ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnNewFolderClick(object sender, RoutedEventArgs e)
    {
        if (_state == PaneState.Loaded)
        {
            FocusInput();
        }
    }

    /// <summary>
    /// New in the header (D10): what the surface showing makes, as Ctrl+N does there. The folder list opens the name
    /// box; a folder makes a note at the configured placement and edits it (B1, B5). Search, the Recycle Bin and the
    /// welcome show neither, and the button is off there (<see cref="RefreshNewItem"/>).
    /// </summary>
    private void OnNewItemClick(object sender, RoutedEventArgs e)
    {
        if (NoteRoot.Visibility == Visibility.Visible)
        {
            CreateNoteInOpenFolder();
        }
        else if (PaneRoot.Visibility == Visibility.Visible)
        {
            OnNewFolderClick(sender, e);
        }
    }

    /// <summary>The note stack's menu (New note, New note from clipboard) is the stack's alone: the folder list has none.</summary>
    private void OnNewItemContextRequested(UIElement sender, ContextRequestedEventArgs args)
    {
        if (NoteRoot.Visibility != Visibility.Visible)
        {
            args.Handled = true;
        }
    }

    /// <summary>
    /// Shows the header's New button for the surface that is showing: its tooltip, accessible name and help text say
    /// what it makes, and it is on only when that can be made now. Called whenever a surface or a state changes.
    /// </summary>
    private void RefreshNewItem()
    {
        bool stack = NoteRoot.Visibility == Visibility.Visible;
        bool list = PaneRoot.Visibility == Visibility.Visible;

        NewItemButton.IsEnabled = stack ? _noteState == NoteState.Loaded : list && _state == PaneState.Loaded;
        ToolTipService.SetToolTip(NewItemButton, stack ? "New note (Ctrl+N)" : "New folder (Ctrl+N)");
        AutomationProperties.SetName(NewItemButton, stack ? "New note" : "New folder");
        AutomationProperties.SetHelpText(NewItemButton, stack ? "Right-click, or press Shift+F10, for New note from clipboard." : string.Empty);
    }

    /// <summary>
    /// Focus leaving an empty name box closes it, unless it went to the box's own Create button. Checked once focus
    /// has landed, since the element losing it cannot yet tell where it goes.
    /// </summary>
    private void OnCreateInputLostFocus(object sender, RoutedEventArgs e) =>
        _ = DispatcherQueue.TryEnqueueGuarded(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
        {
            object? focused = FocusManager.GetFocusedElement(Content.XamlRoot);

            if (_creating && FolderNameInput.Text.Length == 0 && !ReferenceEquals(focused, FolderNameInput) && !ReferenceEquals(focused, CreateButton))
            {
                _creating = false;
                UpdateCreateRow();
            }
        });

    /// <summary>
    /// Enter submits from the name box, so creating never requires the mouse.
    /// </summary>
    private void OnCreateInputKeyDown(object sender, KeyRoutedEventArgs e)
    {
        switch (e.Key)
        {
            case VirtualKey.Enter:
                e.Handled = true;
                SubmitCreate();
                break;

            case VirtualKey.Escape:
                e.Handled = true;
                FolderNameInput.Text = string.Empty;
                _creating = false;
                UpdateCreateRow();
                HideNotice();
                MoveFocusToList();
                break;

            default:
                break;
        }
    }

    /// <summary>
    /// The write path — CreateFolder, then re-query and select the new folder.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The new folder is selected by the <see cref="FolderId"/> the handler
    /// returns, not by matching on name. Names are not unique (Case G), so
    /// after creating a second "Work" a name match could select the wrong row.
    /// </para>
    /// <para>
    /// No duplicate-name handling: duplicates are legal, and
    /// <c>CreateFolder</c> cannot return <c>DuplicateName</c>. The input is
    /// also passed verbatim — the engine stores folder names untrimmed, and
    /// trimming here would make the pane disagree with what was persisted.
    /// </para>
    /// </remarks>
    private void SubmitCreate()
    {
        if (_state != PaneState.Loaded)
        {
            return;
        }

        _state = PaneState.Mutating;
        ApplyState();

        try
        {
            CommandResult<FolderId> result =
                _commands.Dispatch(new CreateFolder(FolderNameInput.Text));

            if (!result.IsSuccess)
            {
                // The BUSINESS failure channel — returned, not thrown, because
                // "that name is empty" is an expected outcome (§6). The typed
                // text is preserved so the user can correct it.
                _state = PaneState.Loaded;
                ApplyState();
                ShowNotice(Describe(result.Failure!));
                FocusInput();
                return;
            }

            string created = result.Value.Value;

            _state = PaneState.Loaded;
            FolderNameInput.Text = string.Empty;
            _creating = false;
            _selectedId = created;

            Refresh();
            FocusRow(created);
        }
        catch (StorageException ex)
        {
            _state = PaneState.Loaded;
            ApplyState();
            ShowNotice(FailureNotice.Could("create the folder", ex));
            FocusInput();
        }
    }

    // ---------------------------------------------------------------- rename

    /// <summary>
    /// Starts an inline rename of the focused row (parity C13).
    /// </summary>
    /// <remarks>
    /// F2 rather than double-click: parity C4 reserves double-click for
    /// entering a folder (<c>OnFolderListDoubleTapped</c>).
    /// </remarks>
    private void BeginRename()
    {
        if (_state != PaneState.Loaded)
        {
            return;
        }

        // Selection normally follows arrow-key focus, but a row can hold focus
        // without being selected (a programmatic or assistive-technology focus
        // change). Renaming the focused row is what the user asked for in that
        // case; falling back keeps F2 from doing nothing at all.
        FolderListItem? item = FolderList.SelectedItem as FolderListItem
            ?? (FocusManager.GetFocusedElement(Content.XamlRoot) as ListViewItem)?.Content as FolderListItem;

        if (item is null)
        {
            return;
        }

        _renamingId = item.Id;
        RenameEditor.Text = item.Name;
        RenameEditor.Visibility = Visibility.Visible;
        HideNotice();

        // The whole name is selected so that typing replaces it, which is what
        // a rename usually is; the caret is still placeable for an edit.
        _ = RenameEditor.Focus(FocusState.Programmatic);
        RenameEditor.SelectAll();
    }

    private void OnRenameEditorKeyDown(object sender, KeyRoutedEventArgs e)
    {
        switch (e.Key)
        {
            case VirtualKey.Enter:
                e.Handled = true;
                CommitRename();
                break;

            case VirtualKey.Escape:
                e.Handled = true;
                CancelRename();
                break;

            default:
                break;
        }
    }

    /// <summary>
    /// Focus loss cancels rather than commits.
    /// </summary>
    /// <remarks>
    /// C13 documents Esc-cancel and an explicit commit; it says nothing about
    /// blur. Committing on blur would persist a value the user may have walked
    /// away from, and a silent write is the more destructive reading of an
    /// underspecified case.
    /// </remarks>
    private void OnRenameEditorLostFocus(object sender, RoutedEventArgs e)
    {
        if (_renamingId is not null)
        {
            CancelRename();
        }
    }

    private void CancelRename()
    {
        string? id = _renamingId;

        _renamingId = null;
        RenameEditor.Visibility = Visibility.Collapsed;
        HideNotice();

        if (id is not null)
        {
            FocusRow(id);
        }
    }

    private void CommitRename()
    {
        if (_renamingId is not { } id)
        {
            return;
        }

        string name = RenameEditor.Text;

        _state = PaneState.Mutating;
        ApplyState();

        try
        {
            CommandResult result = _commands.Dispatch(new RenameFolder(FolderId.From(id), name));

            if (!result.IsSuccess)
            {
                _state = PaneState.Loaded;
                ApplyState();

                CommandFailureReason reason = result.Failure!.Reason;

                if (reason is CommandFailureReason.NotFound or CommandFailureReason.InvalidState)
                {
                    // The folder is gone or binned: the editor is editing
                    // something that no longer exists, so close it and let the
                    // re-query reconcile the list.
                    _renamingId = null;
                    RenameEditor.Visibility = Visibility.Collapsed;
                    Refresh();
                    ShowNotice(Describe(result.Failure!));
                    return;
                }

                // InvalidInput: the editor stays open with the typed text so
                // the user can fix it rather than retype it.
                ShowNotice(Describe(result.Failure!));
                _ = RenameEditor.Focus(FocusState.Programmatic);
                return;
            }

            _renamingId = null;
            RenameEditor.Visibility = Visibility.Collapsed;
            _state = PaneState.Loaded;

            // Selection is kept by id: a rename can change the row's position
            // under O2, so the index it had is meaningless afterwards.
            _selectedId = id;
            Refresh();
            FocusRow(id);
        }
        catch (StorageException ex)
        {
            _state = PaneState.Loaded;
            ApplyState();
            ShowNotice(FailureNotice.Could("rename the folder", ex));
            _ = RenameEditor.Focus(FocusState.Programmatic);
        }
    }

    // ----------------------------------------------------------- note stack

    /// <summary>
    /// Enters a folder and shows its note stack (parity C1, C4).
    /// </summary>
    /// <remarks>
    /// Selection normally follows arrow-key focus, but a row can hold focus
    /// without being selected, so the focused row is the fallback — the same
    /// rule <see cref="BeginRename"/> uses, for the same reason.
    /// </remarks>
    private void EnterSelectedFolder()
    {
        if (_state != PaneState.Loaded)
        {
            return;
        }

        FolderListItem? item = FolderList.SelectedItem as FolderListItem
            ?? (FocusManager.GetFocusedElement(Content.XamlRoot) as ListViewItem)?.Content as FolderListItem;

        if (item is null)
        {
            return;
        }

        // The id is captured now: the list is rebuilt on return, and an index
        // or a name would not survive that. Names are not unique (Case G).
        _openFolderId = FolderId.From(item.Id);
        _stack.Open(_openFolderId.Value, item.NoteSort);
        ForgetUndo();

        // Every route into a folder comes through here, so each is recorded as the folder last opened (#193).
        FolderOpened?.Invoke(_openFolderId.Value, [.. Folders.Select(f => FolderId.From(f.Id))]);

        // A folder is entered fresh: no card is selected or edited.
        _selectedNoteId = null;

        NoteFolderTitle.Text = item.Name;

        PaneRoot.Visibility = Visibility.Collapsed;
        NoteRoot.Visibility = Visibility.Visible;
        Motion.EnterSurface(NoteRoot, forward: true);

        EnterNoteLoading();

        // Queued for the same reason as the folder list's first load: the
        // Loading state is applied and handed back to the framework before
        // the read begins.
        _ = DispatcherQueue.TryEnqueueGuarded(RefreshNotes);

        // Collapsing the folder list took keyboard focus with it, and the
        // framework handed it to the first focusable element left, a header
        // button, where Escape does nothing (measured with UI Automation).
        // Focus is moved onto this surface instead, as LeaveFolder moves it
        // back: low priority, after the read and the layout pass that realises
        // the rows, for the reason FocusRow gives.
        _ = DispatcherQueue.TryEnqueueGuarded(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, MoveFocusToNotes);
    }

    /// <summary>
    /// Returns to the folder list (parity C5, A12 mode 1), saving the card being edited first. A failed save keeps
    /// the stack, the card and its text, and says why.
    /// </summary>
    private void LeaveFolder()
    {
        if (!TryEndEdit())
        {
            return;
        }

        string? folderId = _openFolderId?.Value;

        ForgetUndo();
        _openFolderId = null;
        _selectedNoteId = null;
        _stack.Close();
        Notes.Clear();
        HideNoteNotice();
        HideNoteGuidance();

        NoteRoot.Visibility = Visibility.Collapsed;
        PaneRoot.Visibility = Visibility.Visible;
        Motion.EnterSurface(PaneRoot, forward: false);

        // Notes were created, moved or deleted inside: the rows' counts are read again (#147). The same rows, in the
        // same order, so the selection and focus below still apply.
        Refresh();

        // The folder list was left intact, so its selection is still correct;
        // focus has to be put back explicitly.
        if (folderId is not null)
        {
            _selectedId = folderId;
            RestoreSelection();
            FocusRow(folderId);
        }
        else
        {
            MoveFocusToList();
        }
    }

    private void EnterNoteLoading()
    {
        _noteState = NoteState.Loading;
        ApplyNoteState();
    }

    /// <summary>
    /// The stack's read path — executes Q2 for the open folder and rebuilds the cards.
    /// </summary>
    /// <remarks>
    /// Rebuilt wholesale rather than diffed: the query already returns O2 order (pinned, SortOrder, Id), so the
    /// stack agrees with the database by construction. The card being edited is rebuilt editing, and its unsaved
    /// text is the stack's, not its editor's: a rebuilt editor loads it back.
    /// </remarks>
    private void RefreshNotes()
    {
        if (_openFolderId is null)
        {
            return;
        }

        long started = Stopwatch.GetTimestamp();

        try
        {
            IReadOnlyList<Note> notes = _stack.Read();
            double readMs = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            ShowCards(notes);
            _noteState = NoteState.Loaded;

            // A successful read answers whatever the last failure said.
            HideNoteNotice();
            RestoreNoteSelection();
            ApplyNoteState();
            TraceShown("Noto.Stack shown", string.Create(CultureInfo.InvariantCulture, $"notes={notes.Count} read-ms={readMs:F2}"), started);
        }
        catch (StorageException ex)
        {
            _noteState = NoteState.Error;
            ApplyNoteState();
            ShowNoteNotice(FailureNotice.Could("read the notes", ex));
        }
    }

    /// <summary>
    /// Traces <paramref name="what"/> once the next frame is drawn: how long the user waited from <paramref name="started"/>
    /// to seeing it. Timing and counts only, never content (the validation channel, like the editor's "rendered").
    /// </summary>
    private static void TraceShown(string what, string counts, long started)
    {
        EventHandler<object>? rendered = null;
        rendered = (_, _) =>
        {
            Microsoft.UI.Xaml.Media.CompositionTarget.Rendering -= rendered;
            Trace.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{what} {counts} ms={Stopwatch.GetElapsedTime(started).TotalMilliseconds:F2}"));
        };
        Microsoft.UI.Xaml.Media.CompositionTarget.Rendering += rendered;
    }

    /// <summary>Replaces the cards with <paramref name="notes"/>, the editing one marked.</summary>
    private void ShowCards(IReadOnlyList<Note> notes)
    {
        // The full-length view belongs to the editing session, so it outlives the cards being made again (#326).
        string? editing = _stack.Editing is { } current ? current.Value : null;
        bool expanded = Notes.Any(card => card.IsEditing && card.IsExpanded && card.Id == editing);
        Notes.Clear();
        foreach (Note note in notes)
        {
            Notes.Add(new NoteCard(note, note.Id.Value == editing) { IsExpanded = expanded && note.Id.Value == editing });
        }
    }

    /// <summary>
    /// Re-applies the selected note id to the rebuilt stack.
    /// </summary>
    private void RestoreNoteSelection()
    {
        if (_selectedNoteId is null)
        {
            NoteList.SelectedIndex = -1;
            return;
        }

        NoteCard? match = Notes.FirstOrDefault(n => n.Id == _selectedNoteId);

        if (match is null)
        {
            // The note is gone. Drop the selection rather than sliding to a
            // neighbour, which would be indistinguishable from a choice the
            // user made.
            _selectedNoteId = null;
            NoteList.SelectedIndex = -1;
            return;
        }

        NoteList.SelectedItem = match;
    }

    private void ApplyNoteState()
    {
        bool interactive = _noteState == NoteState.Loaded;

        NoteList.IsEnabled = interactive;
        RefreshNewItem();
        NoteListMenuButton.IsEnabled = interactive;

        NoteRetryButton.Visibility = _noteState == NoteState.Error
            ? Visibility.Visible
            : Visibility.Collapsed;
        NoteRetryButton.IsEnabled = _noteState == NoteState.Error;

        NoteCountText.Text = interactive ? NoteCount(Notes.Count) : string.Empty;

        switch (_noteState)
        {
            case NoteState.Loading:
                ShowNoteGuidance("Loading…");
                break;

            case NoteState.Error:
                ShowNoteGuidance("The notes could not be loaded.");
                break;

            default:
                if (Notes.Count == 0)
                {
                    ShowNoteGuidance("This folder has no notes yet. Press Ctrl+N or select New note to write one.");
                }
                else
                {
                    HideNoteGuidance();
                }

                break;
        }
    }

    /// <summary>The list bar's count (C19).</summary>
    private static string NoteCount(int count) => count == 1 ? "1 note" : $"{count.ToString(CultureInfo.CurrentCulture)} notes";

    private void OnBackClick(object sender, RoutedEventArgs e) => LeaveFolder();

    /// <summary>
    /// Recovery from a failed note read. Error disables the list, so without
    /// this the surface would be a dead end.
    /// </summary>
    private void OnNoteRetryClick(object sender, RoutedEventArgs e)
    {
        EnterNoteLoading();
        _ = DispatcherQueue.TryEnqueueGuarded(RefreshNotes);
    }

    /// <summary>
    /// Ctrl+N — a new note at the configured placement, edited (parity B1, B5).
    /// </summary>
    /// <remarks>
    /// An accelerator on the stack's root, so it works wherever focus is in it, the editor included, and in an empty
    /// folder, which has no card to take focus (#69).
    /// </remarks>
    private void OnCreateNoteAccelerator(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        CreateNoteInOpenFolder();
    }

    private void OnNewNoteClick(object sender, RoutedEventArgs e) => CreateNoteInOpenFolder();

    /// <summary>
    /// Enter and F2 edit the focused card (ADR-016 §5).
    /// </summary>
    /// <remarks>
    /// PreviewKeyDown, because a ListView consumes Enter as item activation before a KeyDown handler sees it. Only
    /// from a card itself: keys typed in the editor tunnel through here too, and Enter there is a new line.
    /// </remarks>
    private void OnNoteListPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        // Ctrl+Alt+Shift+Up/Down move the current card within its pin group (G17, G18). First, so that neither
        // Ctrl+Alt+Up/Down (edit the previous or next card, in the editor) nor the list's arrows take the chord.
        if (e.Key is VirtualKey.Up or VirtualKey.Down && IsControlDown() && IsAltDown() && IsShiftDown())
        {
            e.Handled = true;

            if (CurrentCard() is { } current)
            {
                ReorderCard(current, e.Key == VirtualKey.Up ? RepositionDirection.Up : RepositionDirection.Down);
            }

            return;
        }

        // Ctrl+1 to Ctrl+6 colour the card, Ctrl+0 clears its colour (G23, G24). Here, on the way down, as folding is,
        // so a card and its editor behave the same.
        if (IsControlDown() && !IsAltDown() && !IsShiftDown() && TryColorKey(e.Key, out string? colorKey))
        {
            e.Handled = true;

            if (CurrentCard() is { } colored)
            {
                ColorCard(colored, colorKey);
            }

            return;
        }

        // Ctrl+Alt+Left folds, Ctrl+Alt+Right unfolds (G19, G20); with Shift, every card (G21, G22). Alt+Shift+Left and
        // Alt+Shift+Right fold and unfold one card too (#202): Narrator takes every Ctrl+Alt+arrow for its tables, and
        // has no Alt+Shift command. Here, on the way down, so a card and its editor behave the same and the TextBox never
        // takes the arrows.
        if (e.Key is VirtualKey.Left or VirtualKey.Right && IsAltDown() && (IsControlDown() || IsShiftDown()))
        {
            e.Handled = true;
            bool fold = e.Key == VirtualKey.Left;

            if (IsControlDown() && IsShiftDown())
            {
                FoldAll(fold);
            }
            else if (CurrentCard() is { } id)
            {
                FoldCard(id, fold);
            }

            return;
        }

        // Space on a card with pictures previews its first (D35, G44, #268); Left and Right then move through the rest.
        // On a card without, Space stays the list's own: it selects the card focus is on, which focus has already
        // selected (single selection), so nothing changes. Only from a card itself: in the editor Space is typed, or
        // previews only on a picture (NoteEditorHost).
        if (e.Key == VirtualKey.Space && !IsControlDown() && !IsAltDown() && !IsShiftDown()
            && e.OriginalSource is ListViewItem { Content: NoteCard pictured }
            && NotePictures.Of(MarkdownDocument.Parse(pictured.Content, pictured.Mode)) is { } pictures)
        {
            e.Handled = true;
            OpenPreview(pictures);
            return;
        }

        if (e.Key is VirtualKey.Enter or VirtualKey.F2 && e.OriginalSource is ListViewItem { Content: NoteCard card })
        {
            e.Handled = true;
            EditCard(card.Id, CaretPlacement.End);
        }
    }

    /// <summary>
    /// A click on a card edits it (ADR-016 §6): a note is edited in place, not opened, so single-click opening (J7)
    /// concerns folders only. A click inside the editor is the editor's.
    /// </summary>
    private void OnNoteListTapped(object sender, TappedRoutedEventArgs e)
    {
        // The second click of a double click that entered this folder (J7): the folder row it was aimed at is gone, so
        // the framework raises it as a tap on the stack, on whatever card is under the pointer by then (measured).
        if (Environment.TickCount64 - _enteredByClickAt <= _system.DoubleClickTime)
        {
            e.Handled = true;
            return;
        }

        // The second click of a double-click that folded or unfolded a card (B12, #190): it must not edit it again.
        if (Environment.TickCount64 - _foldedByClickAt <= _system.DoubleClickTime)
        {
            e.Handled = true;
            return;
        }

        if ((e.OriginalSource as FrameworkElement)?.DataContext is NoteCard { IsEditing: false } card)
        {
            e.Handled = true;
            bool wasFolded = card.IsFolded;
            EditCard(card.Id, CaretPlacement.End);

            // Perhaps the first click of a double-click: OnNoteListPointerPressed decides on the second press.
            _cardClick = _stack.Editing is { } editing && editing.Value == card.Id
                ? new CardClick(card.Id, wasFolded, Environment.TickCount64, e.GetPosition(NoteList))
                : null;
        }
    }

    /// <summary>
    /// A double-click on a card that is not being edited folds it, or unfolds a folded one (B12, #190), and leaves it not
    /// editing, as the card bar's Fold and the "+ N lines" pill do.
    /// </summary>
    /// <remarks>
    /// The first click has already edited the card (<see cref="OnNoteListTapped"/>: one click edits, ADR-016 §6), so the
    /// second press lands in its editor. Decided here, on that press, not on a double tap: the click's element was
    /// replaced, and on its release the editor would toggle a checklist box under the pointer. The fold saves and leaves
    /// editing (nothing was typed between the clicks), so the card is never left half entered. A double-click in a card
    /// that was already being edited began no <see cref="_cardClick"/>, so it stays the editor's: it selects a word.
    /// </remarks>
    private void OnNoteListPointerPressed(object sender, PointerRoutedEventArgs e)
    {
        PointerPoint point = e.GetCurrentPoint(NoteList);

        if (_cardClick is not { } first || !point.Properties.IsLeftButtonPressed)
        {
            return;
        }

        _cardClick = null;
        long now = Environment.TickCount64;

        if (_stack.Editing is not { } editing || editing.Value != first.Id
            || !DoubleClick.IsSecond(first.At, first.Position.X, first.Position.Y, now, point.Position.X, point.Position.Y, _system.DoubleClickTime))
        {
            return;
        }

        e.Handled = true;
        _foldedByClickAt = now;

        if (TryEndEdit())
        {
            FoldCard(first.Id, folded: !first.WasFolded);
        }
    }

    /// <summary>A click that began editing a card: which card, whether it was folded, and when and where (in the list).</summary>
    private readonly record struct CardClick(string Id, bool WasFolded, long At, Windows.Foundation.Point Position);

    private void OnNoteSelectionChanged(object sender, SelectionChangedEventArgs e) =>
        _selectedNoteId = (NoteList.SelectedItem as NoteCard)?.Id;

    private void ShowNoteNotice(string message)
    {
        NoteNoticeText.Text = message;
        NoteNoticeText.Visibility = Visibility.Visible;
    }

    private void HideNoteNotice()
    {
        NoteNoticeText.Text = string.Empty;
        NoteNoticeText.Visibility = Visibility.Collapsed;
    }

    private void ShowNoteGuidance(string message)
    {
        NoteGuidanceText.Text = message;
        NoteGuidanceText.Visibility = Visibility.Visible;
    }

    private void HideNoteGuidance()
    {
        NoteGuidanceText.Text = string.Empty;
        NoteGuidanceText.Visibility = Visibility.Collapsed;
    }

    /// <summary>
    /// Puts keyboard focus on the note surface: the list when it has notes to
    /// focus, its Back button when it has none, so Escape and the keyboard
    /// keep working on it.
    /// </summary>
    private void MoveFocusToNotes()
    {
        Control destination = _noteState == NoteState.Loaded && Notes.Count > 0 ? NoteList : BackButton;

        _ = destination.Focus(FocusState.Programmatic);
    }

    /// <summary>
    /// Puts keyboard focus on a card, so focus always has a destination.
    /// </summary>
    /// <remarks>
    /// The same shape as <see cref="FocusRow"/>, and deferred for the same
    /// reason: a virtualised ListView realises a container only for a row that
    /// is in view, and an unrealised row cannot take focus.
    /// </remarks>
    private void FocusNoteRow(string id)
    {
        NoteCard? item = Notes.FirstOrDefault(n => n.Id == id);

        if (item is null)
        {
            MoveFocusToNotes();
            return;
        }

        NoteList.SelectedItem = item;
        NoteList.ScrollIntoView(item);

        _ = NoteList.DispatcherQueue.TryEnqueueGuarded(
            Microsoft.UI.Dispatching.DispatcherQueuePriority.Low,
            () =>
            {
                if (NoteList.ContainerFromItem(item) is ListViewItem container)
                {
                    _ = container.Focus(FocusState.Programmatic);
                }
                else
                {
                    _ = NoteList.Focus(FocusState.Programmatic);
                }
            });
    }

    // ------------------------------------------------------- editing a card

    /// <summary>
    /// Edits a card, the caret at <paramref name="caret"/> (ADR-016 §2). The card being edited is left first, saving;
    /// a failed save keeps it editing, with its text and a notice, and nothing else changes.
    /// </summary>
    private void EditCard(string id, CaretPlacement caret)
    {
        if (_noteState != NoteState.Loaded)
        {
            return;
        }

        if (_stack.Editing?.Value == id)
        {
            StartEditor(id, caret);
            return;
        }

        long started = Stopwatch.GetTimestamp();
        int from = _stack.Editing is { } leaving ? PositionOf(leaving.Value) : 0;

        if (!TryEndEdit())
        {
            return;
        }

        CommandResult result = _stack.BeginEdit(NoteId.From(id));

        if (!result.IsSuccess)
        {
            ShowNoteNotice(DescribeNote(result.Failure!));
            return;
        }

        HideNoteNotice();

        if (from == 0)
        {
            SetEditing(id, true);
            StartEditor(id, caret);
            return;
        }

        // A switch (#337): the card left is read again, at once and animated; the new card's editor, its heaviest part,
        // is made on the next tick, so the click is painted first. The stack already edits the new card, so a click or key
        // in between acts on it; the old editor is gone, and nothing reads it back.
        _editor = null;
        _pendingCaretAt = null;   // Search sets it for this switch, after this returns
        _switch = new CardSwitch(from, PositionOf(id), id, started, _lastSave, _lastUnload);
        _ = DispatcherQueue.TryEnqueueGuarded(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () => FinishSwitch(id, caret));
    }

    /// <summary>The second half of a switch: the new card's editor, unless another click has moved on from it.</summary>
    private void FinishSwitch(string id, CaretPlacement caret)
    {
        if (_stack.Editing is not { } current || current.Value != id || Notes.FirstOrDefault(n => n.Id == id) is not { IsEditing: false })
        {
            _switch = null;
            return;
        }

        // A search result opened over a card being edited: its caret goes to the match, which StartEditor would forget. Taken
        // before the editor is made, which would use it up.
        int? at = _pendingCaretAt;
        long loading = Stopwatch.GetTimestamp();
        SetEditing(id, true);
        StartEditor(id, caret);

        if (at is { } match)
        {
            if (_editor is { Note: { } ready } host && ready.Value == id)
            {
                host.PlaceCaretAt(match);
            }
            else
            {
                _pendingCaretAt = match;
            }
        }

        if (_switch is { } s && s.ToId == id)
        {
            _switch = s with { Load = Stopwatch.GetElapsedTime(loading), LoadedAt = Stopwatch.GetTimestamp() };

            // The editor may already have its text (loaded while it was made): nothing else will trace it then.
            if (_editor is { Note: { } shown } && shown.Value == id)
            {
                TraceSwitch(id);
            }
        }
    }

    /// <summary>A card's place in the stack, from 1; 0 when it is not there.</summary>
    private int PositionOf(string id)
    {
        for (int i = 0; i < Notes.Count; i++)
        {
            if (Notes[i].Id == id)
            {
                return i + 1;
            }
        }

        return 0;
    }

    /// <summary>One switch of the editing card in flight: where from and to (positions, never ids in the trace), and its phases so far.</summary>
    private sealed record CardSwitch(int From, int To, string ToId, long Started, TimeSpan Save, TimeSpan Unload)
    {
        public TimeSpan Load { get; init; }

        public long LoadedAt { get; init; }
    }

    /// <summary>The switch's one trace line, once the new editor has its text: the phases in ms, for the performance run (#337).</summary>
    private void TraceSwitch(string id)
    {
        if (_switch is not { LoadedAt: > 0 } s || s.ToId != id)
        {
            return;
        }

        _switch = null;
        Trace.WriteLine(MotionPlan.CardSwitchLine(
            s.From, s.To, s.Save.TotalMilliseconds, s.Unload.TotalMilliseconds, s.Load.TotalMilliseconds,
            Stopwatch.GetElapsedTime(s.LoadedAt).TotalMilliseconds, Stopwatch.GetElapsedTime(s.Started).TotalMilliseconds));
    }

    /// <summary>
    /// Leaves editing, saving first (ADR-016 §2). Returns whether no card is being edited now: a failed save keeps the
    /// card editing with its text, and the notice says why.
    /// </summary>
    private bool TryEndEdit()
    {
        if (_stack.Editing is not { } editing)
        {
            return true;
        }

        long saving = Stopwatch.GetTimestamp();

        if (!TrySaveCard())
        {
            return false;
        }

        _lastSave = Stopwatch.GetElapsedTime(saving);

        // Saved: the stored text is the baseline. The card keeps its container and focus, and shows it. Its read view
        // stays built while it is edited and shows the stored text, so unchanged text is not drawn again (#337).
        long leaving = Stopwatch.GetTimestamp();
        string stored = _stack.Baseline;
        _ = _stack.EndEdit();

        if (Notes.FirstOrDefault(n => n.Id == editing.Value) is { } card)
        {
            card.Content = stored;

            // Editing unfolded the note when it began; a card left before its editor was made is told only now (#337).
            if (card.IsFolded)
            {
                ShowFolded(card, folded: false);
            }
        }

        SetEditing(editing.Value, false);
        _lastUnload = Stopwatch.GetElapsedTime(leaving);
        return true;
    }

    /// <summary>
    /// Stores the editing card's unsaved text; it keeps editing. Returns whether it may now be left.
    /// </summary>
    /// <param name="noticeSuffix">Appended to the failure notice, if any.</param>
    private bool TrySaveCard(string noticeSuffix = "")
    {
        _editor?.ReadBack();

        if (!_stack.IsDirty)
        {
            StopAutosave();
            return true;
        }

        long started = Stopwatch.GetTimestamp();

        // This attempt is the write any pending autosave was waiting for. If it fails, the bound starts again from
        // now: a note that cannot be saved is retried at the normal pace, not on every key, and no timer replaces
        // this failure's notice (a failed close's "close again" offer included).
        _autosave.Stop();
        _unsavedSince = started;

        try
        {
            CommandResult result = _stack.Save();

            if (result.IsSuccess)
            {
                StopAutosave();

                // #11: the save is written (the handler returns after the database commits). The performance
                // harness times saves from this line; validation channel only, never the log, never content. The
                // number is invariant: a regional decimal comma would be misread as a shorter save.
                Trace.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Noto.Save completed ms={Stopwatch.GetElapsedTime(started).TotalMilliseconds:F2}"));

                // A successful save answers whatever the last failure said.
                HideNoteNotice();
                return true;
            }

            // NotFound or InvalidState: the note was removed or binned while
            // it was being edited, so saving cannot succeed however often it is tried.
            ShowNoteNotice(DescribeNote(result.Failure!) + noticeSuffix);
            return false;
        }
        catch (StorageException ex)
        {
            ShowNoteNotice(FailureNotice.Could("save the note", ex) + noticeSuffix);
            return false;
        }
    }

    /// <summary>
    /// Marks <paramref name="id"/>'s card editing or not, in place: x:Load adds or removes its editor and bar. Starting
    /// to edit first makes the card match the session: <see cref="NoteStackSession.BeginEdit"/> unfolded the note, in the
    /// store and in the session, and the card is told here, the one place a card starts editing (#323), so it never shows
    /// its "+ N lines" pill or its fold chevron beside the editor, and reads its whole text once left.
    /// </summary>
    private void SetEditing(string id, bool editing)
    {
        if (Notes.FirstOrDefault(n => n.Id == id) is { } card)
        {
            // The cards below move to their new place and the card's content fades in (#337); nothing changes if
            // the card already is as asked.
            bool changes = card.IsEditing != editing;

            if (changes)
            {
                _cardMotion.Capture();
            }

            if (editing && card.IsFolded)
            {
                ShowFolded(card, folded: false);
            }

            card.IsEditing = editing;

            if (changes)
            {
                _cardMotion.FadeIn(card);
            }
        }
    }

    /// <summary>
    /// Shows a card folded or unfolded, in place (it keeps its container and focus), and its row's state with it, so the
    /// name Narrator reads follows (#201).
    /// </summary>
    private void ShowFolded(NoteCard card, bool folded)
    {
        card.IsFolded = folded;

        if (NoteList.ContainerFromItem(card) is ListViewItem container)
        {
            Accessible.SetRowState(container, card.HelpText);
        }
    }

    /// <summary>Shows the editor on <paramref name="id"/>'s card, scrolled into view, and focuses it.</summary>
    private void StartEditor(string id, CaretPlacement caret)
    {
        if (Notes.FirstOrDefault(n => n.Id == id) is not { } card)
        {
            return;
        }

        _pendingCaret = caret;
        _pendingCaretAt = null;
        NoteList.SelectedItem = card;
        NoteList.ScrollIntoView(card);

        // Already loaded (a card edited again before its editor went away): place the caret now. Otherwise the
        // editor's Loaded does it, once x:Load has realised it.
        if (_editor is { } host && host.Note?.Value == id)
        {
            host.PlaceCaret(caret);
            _pendingCaret = null;
        }
    }

    /// <summary>The editing card's editor was realised (x:Load).</summary>
    private void OnEditorHostLoaded(object sender, RoutedEventArgs e) => AttachEditor(sender as NoteEditorHost);

    /// <summary>
    /// A recycled container can be realised with its previous card's data and given the editing card's only after it
    /// has loaded, and no second Loaded follows (measured: Ctrl+Alt+Down onto a long card far down the stack left an
    /// empty editor). So a loaded editor also attaches when its card arrives.
    /// </summary>
    private void OnEditorHostDataContextChanged(FrameworkElement sender, DataContextChangedEventArgs args)
    {
        if (sender is NoteEditorHost { IsLoaded: true } host)
        {
            AttachEditor(host);
        }
    }

    /// <summary>
    /// Loads the stack's text for the editing card into its editor, once: the text survives the card's container
    /// being recycled. Takes focus if editing was just asked for.
    /// </summary>
    private void AttachEditor(NoteEditorHost? host)
    {
        // Not this card's editor, or it already shows this card.
        if (host is null || host.DataContext is not NoteCard card || _stack.Editing is not { } editing || editing.Value != card.Id
            || (host.Note is { } shown && shown.Value == card.Id))
        {
            return;
        }

        // The editor is the card's colour, as the card is (NoteSurface): set before the note is loaded and styled.
        host.ShowColor(card.ColorKey, _noteColorStyle);
        _editor = host;
        host.Images = Images;
        host.Load(NoteId.From(card.Id), _stack.Draft, card.Mode);

        // The card keeps the editing session's full-length view across its editor being made again (a recycled
        // container), as the stack keeps its text (#326). Set before the editor's changes are listened to.
        host.Expanded = card.IsExpanded;
        host.ExpansionChanged -= OnEditorExpansionChanged;
        host.ExpansionChanged += OnEditorExpansionChanged;
        host.ContentChanged -= OnEditorContentChanged;
        host.LeaveRequested -= OnEditorLeaveRequested;
        host.LinkOpenRequested -= OnEditorLinkOpenRequested;
        host.ImageNotice -= OnEditorImageNotice;
        host.PictureRequested -= OnEditorPictureRequested;
        host.ContentChanged += OnEditorContentChanged;
        host.LeaveRequested += OnEditorLeaveRequested;
        host.LinkOpenRequested += OnEditorLinkOpenRequested;
        host.ImageNotice += OnEditorImageNotice;
        host.PictureRequested += OnEditorPictureRequested;

        if (_pendingCaret is { } caret)
        {
            _pendingCaret = null;
            host.PlaceCaret(caret);
        }

        if (_pendingCaretAt is { } at)
        {
            _pendingCaretAt = null;
            host.PlaceCaretAt(at);
        }

        // A new note from the clipboard (F18): its paste, once its editor shows it.
        if (_pendingPaste == card.Id)
        {
            _pendingPaste = null;
            host.PasteClipboard();
        }

        TraceSwitch(card.Id);
    }

    /// <summary>
    /// The editor's note became longer or shorter than 10 lines, or was expanded or collapsed (#326): the card's bar
    /// follows, so its button shows only on a note with something more to show, and says what a press does.
    /// </summary>
    private void OnEditorExpansionChanged(object? sender, EventArgs e)
    {
        if (sender is NoteEditorHost { Note: { } note } host && Notes.FirstOrDefault(n => n.Id == note.Value) is { } card)
        {
            card.IsExpanded = host.Expanded;
            card.CanExpand = host.CanExpand;
        }
    }

    /// <summary>
    /// The card bar's expand / collapse button (#326): the note at full length, or its 10 lines. The editor keeps focus
    /// and its caret, and a collapsed card is shown again in the stack.
    /// </summary>
    private void OnExpandCardClick(object sender, RoutedEventArgs e)
    {
        if (_editor is not { } host)
        {
            return;
        }

        host.Expanded = !host.Expanded;
        host.TakeFocus();

        if (!host.Expanded && host.Note is { } note && Notes.FirstOrDefault(n => n.Id == note.Value) is { } card)
        {
            _ = DispatcherQueue.TryEnqueueGuarded(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () => NoteList.ScrollIntoView(card));
        }
    }

    private void OnEditorHostUnloaded(object sender, RoutedEventArgs e)
    {
        if (sender is NoteEditorHost host)
        {
            host.ExpansionChanged -= OnEditorExpansionChanged;
            host.ContentChanged -= OnEditorContentChanged;
            host.LeaveRequested -= OnEditorLeaveRequested;
            host.LinkOpenRequested -= OnEditorLinkOpenRequested;
            host.ImageNotice -= OnEditorImageNotice;
            host.PictureRequested -= OnEditorPictureRequested;

            if (_editor == host)
            {
                _editor = null;
            }
        }
    }

    // ponytail: the whole source is copied into the stack on every change, so text survives a recycled container;
    // P2's editor model replaces the copy with its own document.
    private void OnEditorContentChanged(object? sender, EventArgs e)
    {
        if (sender is NoteEditorHost { Note: { } note } host)
        {
            _stack.UpdateDraft(note, host.Markdown);
            ArmAutosave();
        }
    }

    /// <summary>
    /// Schedules the write of unsaved text (parity B19, P2.1): after <see cref="Autosave.Quiet"/> without a change, and
    /// by <see cref="Autosave.Longest"/> after the text first became unsaved however steadily the user types. Text
    /// typed back to what is stored needs no write.
    /// </summary>
    private void ArmAutosave()
    {
        if (!_stack.IsDirty)
        {
            StopAutosave();
            return;
        }

        if (_unsavedSince == 0)
        {
            _unsavedSince = Stopwatch.GetTimestamp();
        }

        _autosave.Stop();
        _autosave.Interval = Autosave.Delay(Stopwatch.GetElapsedTime(_unsavedSince));
        _autosave.Start();
    }

    /// <summary>
    /// The write the timer scheduled: the same save as leaving a card, so a failure keeps the text and the notice says
    /// why. The card keeps editing either way.
    /// </summary>
    private void OnAutosaveTick(DispatcherQueueTimer sender, object args) => _ = TrySaveCard();

    /// <summary>Nothing is unsaved: no write is due.</summary>
    private void StopAutosave()
    {
        _autosave.Stop();
        _unsavedSince = 0;
    }

    /// <summary>The card's Format menu opens: it takes Noto's theme as every popup does (#327).</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "A XAML event handler is an instance method.")]
    private void OnFormatMenuOpening(object sender, object e)
    {
        if (sender is FlyoutBase menu)
        {
            _ = menu.Themed();
        }
    }

    /// <summary>A menu declared in XAML takes the scroll bar's style when it opens (a short window scrolls it), as ScrollBars.Watch does for one made in code.</summary>
    private void OnMenuOpened(object sender, object e) => ScrollBars.ApplyToOpenPopups(WorkspaceContent);

    /// <summary>
    /// The card's Format menu: the same commands as the editor's keys, run on its selection, then the editor has focus
    /// again so typing goes on where it was.
    /// </summary>
    private void OnFormatClick(object sender, RoutedEventArgs e)
    {
        if (sender is MenuFlyoutItem { Tag: string name } && _editor is { } editor && Enum.TryParse(name, out EditorCommand command))
        {
            _ = editor.Run(command);
            editor.TakeFocus();
        }
    }

    /// <summary>
    /// Escape follows the stored behaviour; Ctrl+Alt+Up/Down, or Alt+Shift+Up/Down with Narrator on (#202), edit the
    /// previous or next card (G11, G12).
    /// </summary>
    private void OnEditorLeaveRequested(object? sender, EditorLeave leave)
    {
        if (_stack.Editing is not { } editing)
        {
            return;
        }

        switch (leave)
        {
            case EditorLeave.Escape:
                _ = OnEscape(WorkspaceSurface.Editor);
                break;

            case EditorLeave.Next or EditorLeave.Previous:
                if (_stack.Neighbour(editing, leave == EditorLeave.Next ? 1 : -1) is { } next)
                {
                    EditCard(next.Value, leave == EditorLeave.Next ? CaretPlacement.Start : CaretPlacement.End);
                }

                break;
        }
    }

    /// <summary>Leaves editing for the focused card (Escape's "leave" step): it saves first and keeps the card.</summary>
    private void LeaveEditor()
    {
        string? editing = _stack.Editing is { } current ? current.Value : null;
        long started = Stopwatch.GetTimestamp();
        int chars = _stack.Draft.Length;

        if (editing is not null && TryEndEdit())
        {
            // A sorted folder places the note it left (#242): its title or modified time may have changed. Here, not on
            // each save, so a card never moves while it is typed in, and not on every way out of editing, so a card
            // never moves under a click or Ctrl+Alt+Up/Down on the way to another; the next read places it then.
            if (!_stack.IsManual)
            {
                RefreshNotes();
            }

            FocusNoteRow(editing);
            TraceShown("Noto.Editor left", string.Create(CultureInfo.InvariantCulture, $"chars={chars}"), started);
        }
    }

    /// <summary>
    /// Saves the card being edited before the window closes — Alt+F4, the taskbar's Close, the tray's Quit, or the
    /// session ending (ADR-014): every close arrives here.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The explicit save that leaving a card performs, at one more point: the window closing. Text typed since the last
    /// autosave (P2.1) is written here at once rather than waiting for the timer.
    /// </para>
    /// <para>
    /// The first close with unsaved text gets exactly one save attempt. If it fails, the close is cancelled, the text
    /// stays, and the notice says so. Closing again with the same text makes no further attempt: it discards and
    /// closes, the choice the notice offered, so a save that can never succeed — the note was removed — cannot trap
    /// the user. Text edited after the failure is a new unsaved state, and its close gets the normal single attempt.
    /// </para>
    /// <para>
    /// The session ending is handled before this (ADR-014): Windows' query saves through <see cref="SaveBeforeHide"/>,
    /// and the close that follows finds nothing unsaved. A kill or a crash (#10) loses only what autosave had not yet
    /// written: at most <see cref="Autosave.Longest"/> of typing.
    /// </para>
    /// </remarks>
    private void OnAppWindowClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        _editor?.ReadBack();

        if (!_stack.IsDirty || _stack.Editing is not { } editing)
        {
            return;
        }

        bool closingAgain = _failedCloseSave is { } failed
            && failed.NoteId == editing.Value
            && string.Equals(failed.Text, _stack.Draft, StringComparison.Ordinal);

        // The explicit discard: no second save attempt.
        if (closingAgain || TrySaveCard(CloseAgainToDiscard))
        {
            return;
        }

        _failedCloseSave = (editing.Value, _stack.Draft);
        args.Cancel = true;
    }

    /// <summary>
    /// Saves unsaved text before the workspace is hidden (#16 slice 5).
    /// </summary>
    /// <remarks>
    /// The same explicit save as leaving a card, run once per hide. A failure returns <see langword="false"/> so the
    /// window stays shown, with the text kept and the notice saying why — nothing is hidden that has not been kept.
    /// The card keeps editing: hiding is not leaving.
    /// </remarks>
    /// <returns>Whether the window may be hidden.</returns>
    internal bool SaveBeforeHide() => TrySaveCard();

    private const string CloseAgainToDiscard = " Close the window again to discard the changes and exit.";

    /// <summary>
    /// What Escape does (#16 slice 6; parity A12). Set by the composition root
    /// from the stored setting, at launch and whenever it changes; the default
    /// is SideNotes'.
    /// </summary>
    public EscapeBehavior Escape { get; set; } = EscapeBehavior.LeaveFolderOrHide;

    /// <summary>
    /// Whether one click opens a folder (parity J7, C4); a card is edited with one click either way (ADR-016 §6). Set by the
    /// composition root from the stored setting, at launch and whenever it
    /// changes. Pointer only: the keyboard paths are the same either way.
    /// </summary>
    public bool SingleClickOpen { get; set; }

    /// <summary>
    /// Whether Ctrl+Enter hides Noto (#255; parity A11, G13). Set by the composition root from the stored setting, at
    /// launch and whenever it changes. Off, Ctrl+Enter does what it did before the setting existed.
    /// </summary>
    internal bool CtrlEnterHides { get; set; }

    /// <summary>The workspace content's motion (Slice 1.3): the drawer's enter and exit, and a surface entering.</summary>
    internal ContentMotion Motion { get; }

    /// <summary>The whole drawer: what carries the user's theme (App.ApplyTheme) and slides (F2).</summary>
    internal FrameworkElement Drawer => WorkspaceContent;

    /// <summary>The note text's family, with the design system's after it so a missing font falls back (D51).</summary>
    private Microsoft.UI.Xaml.Media.FontFamily? _noteFont;

    /// <summary>The note text's size, in DIPs.</summary>
    private double _noteSize = NoteText.DefaultSize;

    /// <summary>
    /// Steps the stored note size up or down (G41, G42): the new size, or <see langword="null"/> when it was not kept.
    /// Set by the application, which owns the store; the change comes back through <see cref="ApplyNoteText"/>.
    /// </summary>
    internal Func<int, double?>? StepNoteSize { get; set; }

    /// <summary>
    /// Shows every note card in a family and a size (F13, #154): set on each card's container, which the read view and
    /// the editor inherit and scale their headings from. A chosen family is followed by the design system's, so a
    /// family no longer installed falls back without breaking the layout (D51).
    /// </summary>
    internal void ApplyNoteText(string font, double size)
    {
        var body = (Microsoft.UI.Xaml.Media.FontFamily)Application.Current.Resources["FontFamilyBody"];
        _noteFont = font.Length == 0 ? body : new Microsoft.UI.Xaml.Media.FontFamily($"{font}, {body.Source}");
        _noteSize = size;

        for (int i = 0; i < NoteList.Items.Count; i++)
        {
            if (NoteList.ContainerFromIndex(i) is ListViewItem container)
            {
                ApplyNoteText(container);
            }
        }

        Trace.WriteLine($"Noto.Settings note-text size={size.ToString(CultureInfo.InvariantCulture)} default-font={font.Length == 0}");
    }

    private void ApplyNoteText(Control container)
    {
        if (_noteFont is not null)
        {
            container.FontFamily = _noteFont;
        }

        container.FontSize = _noteSize;
    }

    /// <summary>How a coloured card shows its colour (#191): Background until the stored style is applied.</summary>
    private NoteColorStyle _noteColorStyle;

    /// <summary>
    /// Shows every coloured card in a style (#191): Background tints it and marks its edge, Bar marks its edge only, Fill
    /// fills the whole card with its colour. A
    /// state on each realised card's container, so the list is not rebuilt; a card realised later takes it as it is
    /// (<see cref="OnRowContainerContentChanging"/>). Its colour's name, in its help text, is the same in both.
    /// </summary>
    internal void ApplyNoteColorStyle(NoteColorStyle style)
    {
        _noteColorStyle = style;

        for (int i = 0; i < NoteList.Items.Count; i++)
        {
            if (NoteList.ContainerFromIndex(i) is ListViewItem container)
            {
                VisualStateManager.GoToState(container, NotePalette.StateOf(style), useTransitions: false);
            }
        }

        // The editor on the card being edited is that card's colour in the new style, as the card is.
        if (_editor is { Note: { } editing } && Notes.FirstOrDefault(n => n.Id == editing.Value) is { } editingCard)
        {
            _editor.ShowColor(editingCard.ColorKey, style);
        }

        Trace.WriteLine($"Noto.Settings note-color-style={style}");
    }

    private void StepNoteSizeBy(int direction)
    {
        if (StepNoteSize?.Invoke(direction) is double size)
        {
            Announce(string.Create(CultureInfo.CurrentCulture, $"Text size {size}"));
        }
    }

    /// <summary>The side the drawer is docked to; <see langword="null"/> until it is docked to one.</summary>
    private DockEdge? _shapedFor;

    /// <summary>Dock is on (the stored setting): the drawer holds its screen edge and is flush. Set by <see cref="SetDock"/>.</summary>
    private bool _flush;

    /// <summary>The card's shape as last drawn, so a repeat of it is not drawn again.</summary>
    private DrawerShape? _shaped;

    private readonly DrawerShadow _shadow;

    /// <summary>Dock was switched, so the card's inset changed: the placement puts the resize grip on the card again.</summary>
    internal event EventHandler? DrawerShapeChanged;

    /// <summary>The room between the window and the card, in DIPs: the resize grip sits on the card, not outside it.</summary>
    internal double DrawerInset => _shaped?.Inset ?? 0;

    /// <summary>
    /// Tells the drawer which side it is docked to (F2, #145): the Dock button's glyph, then the card's shape. Called
    /// from the window's placement, every time its size or place changes.
    /// </summary>
    internal void ShapeDrawer(DockEdge edge)
    {
        _shapedFor = edge;
        // DockLeft where the drawer is on the left, DockRight on the right: both are in Segoe Fluent Icons and Segoe MDL2 Assets.
        DockGlyph.Glyph = edge == DockEdge.Right ? "\uE90D" : "\uE90C";
        ApplyShape();
    }

    /// <summary>
    /// Draws the card as <see cref="DrawerShape"/> says (D10, 2026-12-16), the one place that does: floating, inset from
    /// the window on every side with four rounded corners, a rim and a shadow; docked (Dock on), flush with the
    /// window, square, bare. The inset is a margin on the card and on its shadow's host, inside the window, so the
    /// window's rectangle, the reserved strip and the slide are not touched. On the card itself, so all of it slides
    /// with it. Switching Dock draws it at once.
    /// </summary>
    private void ApplyShape()
    {
        if (_shapedFor is null)
        {
            return;
        }

        ResourceDictionary tokens = Application.Current.Resources;
        DrawerShape shape = DrawerShape.For(_flush, ((Thickness)tokens["DrawerFloatInset"]).Left, ((CornerRadius)tokens["RadiusDrawerFloating"]).TopLeft);

        if (_shaped == shape)
        {
            return;
        }

        _shaped = shape;
        var inset = new Thickness(shape.Inset);
        DrawerShadowHost.Margin = inset;
        WorkspaceContent.Margin = inset;
        DrawerEdge.BorderThickness = shape.Rim ? (Thickness)tokens["BorderThicknessSubtle"] : new Thickness(0);
        DrawerEdge.CornerRadius = new CornerRadius(shape.Radius);
        Motion.ClipToCorners(shape.Radius);
        _shadow.Apply(shape.Shadow, shape.Radius);
        Trace.WriteLine($"Noto.Drawer shape flush={_flush} inset={shape.Inset.ToString(CultureInfo.InvariantCulture)} radius={shape.Radius.ToString(CultureInfo.InvariantCulture)} shadow={shape.Shadow}");
    }

    /// <summary>
    /// The user asked for Settings: the header button, or <c>Ctrl+,</c> from any surface, the editor included. Settings is
    /// a window of its own (#386, ADR-007): the application opens it, or focuses it when it is open. The drawer keeps
    /// its surface, its focus and its editor text untouched.
    /// </summary>
    internal event EventHandler? SettingsRequested;

    private void OnSettingsClick(object sender, RoutedEventArgs e) => SettingsRequested?.Invoke(this, EventArgs.Empty);

    private void OnSettingsAccelerator(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        SettingsRequested?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>The header's search button opens Search, as Ctrl+F does (F5, #148).</summary>
    private void OnSearchClick(object sender, RoutedEventArgs e) => OpenSearch();

    private void OnSearchAccelerator(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        OpenSearch();
    }

    /// <summary>
    /// The user asked to put the workspace away — <c>Ctrl+W</c>, or Escape
    /// where its behaviour hides. The window never hides itself: the
    /// composition root hands this to the coordinator, which saves first.
    /// </summary>
    public event EventHandler? DismissRequested;

    /// <summary>The header's pin toggle changed (parity A9). Session-only: nothing is stored.</summary>
    public event EventHandler<bool>? PinChanged;

    /// <summary>
    /// <c>Ctrl+W</c> hides the workspace from any surface (parity A10, G7).
    /// </summary>
    private void OnDismissAccelerator(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        DismissRequested?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Ctrl+Enter hides Noto from any surface when the setting is on (#255; parity A11, G13), through the one dismissal
    /// Ctrl+W takes, which saves the note being edited first.
    /// </summary>
    /// <remarks>
    /// <b>The root's PreviewKeyDown, and not an accelerator.</b> It runs on the way down, before any control: the stack
    /// takes Enter on a card to edit it, a list or a button acts on Enter in its own KeyDown, and the edit control keeps
    /// what it consumes from the root's accelerators, so an accelerator would hide from some surfaces and not others.
    /// The few that own Ctrl+Enter keep it: the editor on a link (ADR-019 §2), Search with a result selected (#197), and
    /// the folder name boxes, where Enter commits. The Settings window, a window of its own (#386), is not under this root. Exactly Ctrl: Ctrl+Alt is AltGr.
    /// </remarks>
    private void OnWorkspacePreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (!CtrlEnterHides || e.Key != VirtualKey.Enter || !IsControlDown() || IsAltDown() || IsShiftDown())
        {
            return;
        }

        bool owned = _editor?.KeepsCtrlEnter() == true
            || SearchSurface?.KeepsCtrlEnter == true
            || ReferenceEquals(e.OriginalSource, FolderNameInput)
            || ReferenceEquals(e.OriginalSource, RenameEditor);

        if (!owned)
        {
            e.Handled = true;
            DismissRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>
    /// One press of Escape on <paramref name="surface"/>, as the stored
    /// behaviour resolves it. An inline input has already cancelled itself
    /// and handled the key before this runs. Returns whether the press did
    /// something: "nothing" leaves the key unhandled.
    /// </summary>
    private bool OnEscape(WorkspaceSurface surface)
    {
        switch (WorkspaceEscape.Resolve(Escape, surface))
        {
            case EscapeAction.LeaveEditor:
                LeaveEditor();
                return true;

            case EscapeAction.LeaveFolder:
                LeaveFolder();
                return true;

            case EscapeAction.Hide:
                DismissRequested?.Invoke(this, EventArgs.Empty);
                return true;

            case EscapeAction.LeaveRecycleBin:
                CloseRecycleBin();
                return true;

            case EscapeAction.LeaveSearch:
                CloseSearch();
                return true;

            default:
                return false;
        }
    }

    /// <summary>Escape on the folder list — the top level.</summary>
    private void OnPaneRootKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Escape)
        {
            e.Handled = OnEscape(WorkspaceSurface.FolderList);
        }
    }

    /// <summary>
    /// Pin keeps the workspace open while another application has the
    /// keyboard (parity A9) — losing activation no longer hides it. For this
    /// session only; every launch starts unpinned.
    /// </summary>
    private void OnPinToggled(object sender, RoutedEventArgs e) =>
        PinChanged?.Invoke(this, PinToggle.IsChecked == true);

    /// <summary>
    /// Sets the pin from outside the header — the global Keep Noto open shortcut (#198; the tray item that did it
    /// left the menu, 2026-12-15). Through the toggle itself, so the change takes the one pin
    /// path (<see cref="PinChanged"/>) and the header always shows it. Never
    /// called at launch: every launch starts unpinned.
    /// </summary>
    internal void SetPinned(bool pinned) => PinToggle.IsChecked = pinned;

    /// <summary>The Dock toggle was changed by the user (#203): the new state, to be stored.</summary>
    public event EventHandler<bool>? DockChanged;

    private bool _settingDock;

    private void OnDockToggled(object sender, RoutedEventArgs e)
    {
        if (!_settingDock)
        {
            DockChanged?.Invoke(this, DockToggle.IsChecked == true);
        }
    }

    /// <summary>
    /// Shows the stored Dock setting (#203), at launch and whenever it changes. Never raises <see cref="DockChanged"/>,
    /// so showing a value cannot write it back.
    /// </summary>
    internal void SetDock(bool on)
    {
        _settingDock = true;

        try
        {
            DockToggle.IsChecked = on;
        }
        finally
        {
            _settingDock = false;
        }

        // Docked is flush, undocked floats (D10): drawn now, not at the next restart or the next move.
        _flush = on;
        ApplyShape();
        DrawerShapeChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// <c>Ctrl+D</c> toggles Keep Noto open from any surface (#146; inside Noto only: the global keep-open shortcut, #198,
    /// is a separate, rebindable chord, off by default, that takes the same <see cref="SetPinned"/>). Through the
    /// toggle, as the tray is, so it takes the one pin path; the new state is announced, as nothing else on screen moves.
    /// </summary>
    private void OnKeepOpenAccelerator(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        bool pinned = PinToggle.IsChecked != true;
        SetPinned(pinned);
        Announce(pinned ? "Keep Noto open on" : "Keep Noto open off", PinToggle);
    }

    /// <summary>
    /// The new-note placement setting (B5, J8), set by the composition root from the stored value and again whenever
    /// Settings changes it (#188). Every way of making a note (Ctrl+N, the + button, the card menu, the new-note and
    /// clipboard shortcuts, the tray) reaches <see cref="CreateNoteInOpenFolder"/>, so all of them follow it.
    /// </summary>
    public NewNotePlacement NewNotePlacement { get; set; }

    /// <summary>The mode a new note starts in (#195, D28): set by the composition root, and again when Settings changes it.</summary>
    internal NoteMode NewNoteMode { get; set; }

    /// <summary>The colour setting a new note starts with: Random, none or a palette key (#245, #341, J24). Set by the composition root, and again when Settings changes it.</summary>
    internal string NewNoteColor { get; set; } = NewNoteColour.Random;

    /// <summary>
    /// Creates a note at the configured placement beside the selected card and edits it (parity B1, B5). The card
    /// being edited is saved first; a failed save creates nothing. A link's note holds its text (#192).
    /// </summary>
    private void CreateNoteInOpenFolder(string content = "")
    {
        if (_noteState != NoteState.Loaded || _openFolderId is null || !TryEndEdit())
        {
            return;
        }

        NoteId? selected = _selectedNoteId is { } id ? NoteId.From(id) : null;

        try
        {
            CommandResult<NoteId> result = _stack.Create(NewNotePlacement, selected, content, NewNoteMode, NewNoteColor);

            if (!result.IsSuccess)
            {
                // CreateNote fails when the FOLDER is missing or binned, so the folder wording applies.
                ShowNoteNotice(Describe(result.Failure!));
                return;
            }

            string created = result.Value.Value;

            _selectedNoteId = created;
            ShowCards(_stack.Notes);
            ApplyNoteState();
            StartEditor(created, CaretPlacement.Start);
            Announce("Note created");
        }
        catch (StorageException ex)
        {
            ShowNoteNotice(FailureNotice.Could("create the note", ex));
        }
    }

    /// <summary>
    /// Moves a card's note to the recycle bin (parity B7) and focuses the next card, else the previous.
    /// </summary>
    /// <remarks>
    /// No confirmation (ADR-016 §7): the delete is recoverable, a soft delete into the recycle bin, so a blocking
    /// prompt would cost time and buy nothing. A note deleted while being edited takes its unsaved text with it.
    /// </remarks>
    private void DeleteCard(string id)
    {
        if (_noteState != NoteState.Loaded)
        {
            return;
        }

        NoteId note = NoteId.From(id);
        NoteId? next = _stack.AfterRemoval(note);

        try
        {
            CommandResult result = _stack.Delete(note);

            if (!result.IsSuccess)
            {
                ShowNoteNotice(DescribeNote(result.Failure!));
                return;
            }

            _selectedNoteId = next?.Value;
            ShowCards(_stack.Notes);
            HideNoteNotice();
            ApplyNoteState();
            Announce("Note moved to the Recycle Bin");

            if (next is { } target)
            {
                FocusNoteRow(target.Value);
            }
            else
            {
                MoveFocusToNotes();
            }
        }
        catch (StorageException ex)
        {
            ShowNoteNotice(FailureNotice.Could("delete the note", ex));
        }
    }

    /// <summary>The card the keyboard is on: the one being edited, else the focused or selected one.</summary>
    private string? CurrentCard() =>
        _stack.Editing?.Value
        ?? ((FocusManager.GetFocusedElement(Content.XamlRoot) as ListViewItem)?.Content as NoteCard)?.Id
        ?? _selectedNoteId;

    private void OnDeleteCardClick(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is NoteCard card)
        {
            DeleteCard(card.Id);
        }
    }

    /// <summary>
    /// A card's context menu (ADR-016 §6, §8): right-click, Shift+F10 or the Menu key. Every action in it is also a
    /// key, and every key's action is in it.
    /// </summary>
    private void OnNoteListContextRequested(UIElement sender, ContextRequestedEventArgs args)
    {
        if (ItemOf<NoteCard>(args.OriginalSource) is not { } card
            || NoteList.ContainerFromItem(card) is not ListViewItem container)
        {
            return;
        }

        args.Handled = true;
        NoteList.SelectedItem = card;

        var menu = new MenuFlyout().Themed();
        ScrollBars.Watch(menu);
        menu.Items.Add(MenuItem("Edit", "Enter", () => EditCard(card.Id, CaretPlacement.End)));
        menu.Items.Add(MenuItem("New note", "Ctrl+N", () => CreateNoteInOpenFolder()));
        menu.Items.Add(MenuItem("Duplicate", "Ctrl+Shift+D", () => DuplicateCard(card.Id)));

        var move = new MenuFlyoutSubItem { Text = "Move to" };
        foreach (MenuFlyoutItemBase item in MoveDestinations(card.Id))
        {
            move.Items.Add(item);
        }

        menu.Items.Add(move);
        menu.Items.Add(card.IsPinned
            ? MenuItem("Unpin", "Alt+P", () => PinCard(card.Id, pinned: false))
            : MenuItem("Pin", "Alt+P", () => PinCard(card.Id, pinned: true)));
        menu.Items.Add(card.IsFolded
            ? MenuItem("Unfold", "Ctrl+Alt+Right or Alt+Shift+Right", () => FoldCard(card.Id, folded: false))
            : MenuItem("Fold", "Ctrl+Alt+Left or Alt+Shift+Left", () => FoldCard(card.Id, folded: true)));

        var colour = new MenuFlyoutSubItem { Text = "Colour" };
        foreach (MenuFlyoutItemBase item in ColorItems(card))
        {
            colour.Items.Add(item);
        }

        menu.Items.Add(colour);

        var mode = new MenuFlyoutSubItem { Text = "Mode" };
        foreach (MenuFlyoutItemBase item in ModeItems(card))
        {
            mode.Items.Add(item);
        }

        menu.Items.Add(mode);
        // Move up and Move down run the chords' own command: Narrator takes Ctrl+Alt+Shift+arrows, so the menu is the
        // keyboard path for a Narrator user (#273).
        menu.Items.Add(MenuItem("Move up", "Ctrl+Alt+Shift+Up", () => ReorderCard(card.Id, RepositionDirection.Up), _stack.CanReorder(NoteId.From(card.Id), RepositionDirection.Up)));
        menu.Items.Add(MenuItem("Move down", "Ctrl+Alt+Shift+Down", () => ReorderCard(card.Id, RepositionDirection.Down), _stack.CanReorder(NoteId.From(card.Id), RepositionDirection.Down)));
        menu.Items.Add(MenuItem("Move to top", string.Empty, () => ReorderCard(card.Id, RepositionDirection.Top), _stack.CanReorder(NoteId.From(card.Id), RepositionDirection.Top)));
        menu.Items.Add(MenuItem("Move to bottom", string.Empty, () => ReorderCard(card.Id, RepositionDirection.Bottom), _stack.CanReorder(NoteId.From(card.Id), RepositionDirection.Bottom)));
        menu.Items.Add(new MenuFlyoutSeparator());
        menu.Items.Add(MenuItem("Export as Markdown…", string.Empty, () => ExportFromMenu(new Infrastructure.Portability.ExportScope.Note(card.Id), fromStack: true), Portability is { Busy: false }));
        menu.Items.Add(MenuItem("Print…", "Ctrl+P", () => QueuePrint(card.Id), _printer is not { Busy: true }));
        menu.Items.Add(MenuItem("Save as picture…", string.Empty, () => SaveCardPicture(card.Id)));
        menu.Items.Add(MenuItem("Copy as picture", string.Empty, () => CopyCardPicture(card.Id)));
        menu.Items.Add(new MenuFlyoutSeparator());
        menu.Items.Add(MenuItem("Move to the Recycle Bin", "Ctrl+Alt+Backspace", () => DeleteCard(card.Id)));

        ShowMenu(menu, container, args);
    }

    /// <summary>Ctrl+Shift+D (B22, #232): duplicates the current card, from the card or its editor.</summary>
    private void OnDuplicateAccelerator(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;

        if (_noteState == NoteState.Loaded && CurrentCard() is { } id)
        {
            DuplicateCard(id);
        }
    }

    /// <summary>
    /// Duplicates a card's note directly below it (B22, #232). The card being edited is saved and left first; a failed
    /// save copies nothing. The copy is not edited: focus goes to its card, and the copy is announced.
    /// </summary>
    private void DuplicateCard(string id)
    {
        if (_noteState != NoteState.Loaded || !TryEndEdit())
        {
            return;
        }

        try
        {
            CommandResult<NoteId> result = _stack.Duplicate(NoteId.From(id));

            if (!result.IsSuccess)
            {
                ShowNoteNotice(DescribeNote(result.Failure!));
                return;
            }

            string copy = result.Value.Value;
            _selectedNoteId = copy;
            ShowCards(_stack.Notes);
            HideNoteNotice();
            ApplyNoteState();
            Announce("Duplicated");
            FocusNoteRow(copy);
        }
        catch (StorageException ex)
        {
            ShowNoteNotice(FailureNotice.Could("duplicate the note", ex));
        }
    }

    /// <summary>The folders notes were most recently moved to (B11), set by the composition root.</summary>
    internal Func<IReadOnlyList<FolderId>>? RecentMoveFolders { get; set; }

    /// <summary>
    /// Ctrl+Shift+M (G16): the current card's move menu, at the card, from the card or its editor.
    /// </summary>
    private void OnMoveAccelerator(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;

        if (_noteState != NoteState.Loaded
            || CurrentCard() is not { } id
            || Notes.FirstOrDefault(n => n.Id == id) is not { } card
            || NoteList.ContainerFromItem(card) is not ListViewItem container)
        {
            return;
        }

        var menu = new MenuFlyout().Themed();
        ScrollBars.Watch(menu);
        foreach (MenuFlyoutItemBase item in MoveDestinations(id))
        {
            menu.Items.Add(item);
        }

        menu.ShowAt(container);
    }

    /// <summary>
    /// Where a card can move (workspace-management.md §3): the recent folders first, then every other folder in
    /// folder-list order, then New folder… (#189). Never the card's own folder: moving there is not a move.
    /// </summary>
    private List<MenuFlyoutItemBase> MoveDestinations(string id)
    {
        var items = new List<MenuFlyoutItemBase>();
        IReadOnlyList<Folder> folders;

        try
        {
            folders = _listFolders.Execute();
        }
        catch (StorageException ex)
        {
            ShowNoteNotice(FailureNotice.Could("read the folders", ex));
            return items;
        }

        IReadOnlyList<Folder> recent = RecentFolders.Shown(RecentMoveFolders?.Invoke() ?? [], folders, _openFolderId);
        foreach (Folder folder in recent)
        {
            items.Add(MenuItem(folder.Name, string.Empty, () => MoveCard(id, folder.Id, folder.Name)));
        }

        var all = new MenuFlyoutSubItem { Text = "All folders" };
        foreach (Folder folder in folders.Where(f => f.Id != _openFolderId))
        {
            all.Items.Add(MenuItem(folder.Name, string.Empty, () => MoveCard(id, folder.Id, folder.Name)));
        }

        if (recent.Count > 0)
        {
            items.Add(new MenuFlyoutSeparator());
        }

        items.Add(all.Items.Count > 0 ? all : MenuItem("No other folders", string.Empty, static () => { }, enabled: false));

        // Asked once the menu has closed, so the menu's own return of focus to the card cannot take it from the name box.
        items.Add(new MenuFlyoutSeparator());
        items.Add(MenuItem("New folder…", string.Empty, () => _ = DispatcherQueue.TryEnqueueGuarded(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () => AskMoveToNewFolder(id))));
        return items;
    }

    /// <summary>
    /// Move to › New folder… (B11, #189): a name box at the card, focused. Enter (or Move) creates the folder through
    /// the folder pane's own command, so its rules and its words are the pane's (<see cref="Describe"/>): a refused
    /// name keeps the box open with what was typed. Escape, or clicking away, closes it and creates nothing.
    /// </summary>
    /// <remarks>
    /// The card being edited is saved before the folder is made, so a failed save creates nothing. Once the folder
    /// exists, the move is an ordinary one (<see cref="MoveCard"/>): if it fails, which only a note or a store gone from
    /// under it can cause, the folder stays (empty, visible, harmless) and the move's own notice says why. Taking the
    /// folder back would be a second write that can fail the same way.
    /// </remarks>
    private void AskMoveToNewFolder(string id)
    {
        if (_noteState != NoteState.Loaded
            || Notes.FirstOrDefault(n => n.Id == id) is not { } card
            || NoteList.ContainerFromItem(card) is not ListViewItem container)
        {
            return;
        }

        ResourceDictionary resources = Microsoft.UI.Xaml.Application.Current.Resources;
        var name = new TextBox { PlaceholderText = "New folder name", Style = (Style)resources["FolderNameInputStyle"], MinWidth = 220 };
        AutomationProperties.SetName(name, "New folder name");
        AutomationProperties.SetAutomationId(name, "MoveNewFolderName");
        var refusal = new TextBlock { Style = (Style)resources["FolderPaneNoticeStyle"], TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };
        AutomationProperties.SetAutomationId(refusal, "MoveNewFolderNotice");
        AutomationProperties.SetLiveSetting(refusal, AutomationLiveSetting.Assertive);
        Accessible.SetAnnounces(refusal, true);
        var move = new Button { Content = "Move", Style = (Style)resources["SecondaryButtonStyle"], HorizontalAlignment = HorizontalAlignment.Right };
        AutomationProperties.SetName(move, "Create folder and move the note");
        var body = new StackPanel { Spacing = (double)resources["SpaceS"] };
        body.Children.Add(name);
        body.Children.Add(refusal);
        body.Children.Add(move);

        var flyout = new Flyout { Content = body }.Themed();

        void Refuse(string message)
        {
            refusal.Text = message;
            refusal.Visibility = Visibility.Visible;
            _ = name.Focus(FocusState.Programmatic);
        }

        void Submit()
        {
            if (_noteState != NoteState.Loaded || (_stack.Editing is { } editing && editing.Value == id && !TryEndEdit()))
            {
                flyout.Hide();
                return;
            }

            CommandResult<FolderId> created;
            try
            {
                created = _commands.Dispatch(new CreateFolder(name.Text));
            }
            catch (StorageException ex)
            {
                Refuse(FailureNotice.Could("create the folder", ex));
                return;
            }

            if (!created.IsSuccess)
            {
                Refuse(Describe(created.Failure!));
                return;
            }

            flyout.Hide();
            MoveCard(id, created.Value, FolderName.Normalise(name.Text)!);
        }

        name.KeyDown += (_, e) =>
        {
            if (e.Key == VirtualKey.Enter)
            {
                e.Handled = true;
                Submit();
            }
        };
        move.Click += (_, _) => Submit();
        flyout.Opened += (_, _) => _ = name.Focus(FocusState.Programmatic);
        flyout.Closed += (_, _) =>
        {
            if (Notes.Any(n => n.Id == id))
            {
                FocusNoteRow(id);
            }
        };
        flyout.ShowAt(container);
    }

    /// <summary>
    /// Moves a card's note to <paramref name="target"/>, named <paramref name="name"/> (B11). The card being edited is
    /// saved first; a failed save moves nothing. The card leaves the stack and focus goes to the next card, else the
    /// previous.
    /// </summary>
    private void MoveCard(string id, FolderId target, string name)
    {
        if (_noteState != NoteState.Loaded || (_stack.Editing?.Value == id && !TryEndEdit()))
        {
            return;
        }

        NoteId note = NoteId.From(id);
        NoteId? next = _stack.AfterRemoval(note);

        try
        {
            CommandResult result = _stack.Move(note, target);

            if (!result.IsSuccess)
            {
                ShowNoteNotice(DescribeMove(result.Failure!));
                return;
            }

            _selectedNoteId = next?.Value;
            ShowCards(_stack.Notes);
            HideNoteNotice();
            ApplyNoteState();
            Announce($"Moved to {name}");

            if (next is { } focus)
            {
                FocusNoteRow(focus.Value);
            }
            else
            {
                MoveFocusToNotes();
            }
        }
        catch (StorageException ex)
        {
            ShowNoteNotice(FailureNotice.Could("move the note", ex));
        }
    }

    /// <summary>A refused move, in words: the note or the destination is gone or binned.</summary>
    private static string DescribeMove(CommandFailure failure) => failure.Reason switch
    {
        CommandFailureReason.NotFound => "That note or folder no longer exists.",
        CommandFailureReason.InvalidState => "That note or folder is in the Recycle Bin.",
        _ => "The note could not be moved.",
    };

    /// <summary>
    /// A folder's context menu: right-click, Shift+F10 or the Menu key. Its actions are the folder list's keys.
    /// </summary>
    private void OnFolderListContextRequested(UIElement sender, ContextRequestedEventArgs args)
    {
        if (_state != PaneState.Loaded
            || ItemOf<FolderListItem>(args.OriginalSource) is not { } folder
            || FolderList.ContainerFromItem(folder) is not ListViewItem container)
        {
            return;
        }

        args.Handled = true;
        FolderList.SelectedItem = folder;

        var menu = new MenuFlyout().Themed();
        ScrollBars.Watch(menu);
        menu.Items.Add(MenuItem("Open", "Ctrl+Down", EnterSelectedFolder));
        menu.Items.Add(MenuItem("Rename", "F2", BeginRename));
        menu.Items.Add(MenuItem("Copy link", string.Empty, () => CopyFolderLink(folder.Id)));
        menu.Items.Add(MenuItem("Duplicate", string.Empty, () => DuplicateFolder(folder.Id)));
        menu.Items.Add(new MenuFlyoutSeparator());
        menu.Items.Add(MenuItem("New folder", "Ctrl+N", FocusInput));
        menu.Items.Add(new MenuFlyoutSeparator());
        menu.Items.Add(folder.IsPinned
            ? MenuItem("Unpin", "Alt+P", () => PinFolder(folder.Id, pinned: false))
            : MenuItem("Pin", "Alt+P", () => PinFolder(folder.Id, pinned: true)));
        IReadOnlyList<Folder> folders = Execute(_listFolders.Execute);
        // The same one-place move as the chords, for a Narrator user who cannot press them (#273).
        menu.Items.Add(MenuItem("Move up", "Ctrl+Alt+Shift+Up", () => MoveFolder(folder.Id, RepositionDirection.Up), FolderReposition.For(folders, FolderId.From(folder.Id), RepositionDirection.Up).Moves));
        menu.Items.Add(MenuItem("Move down", "Ctrl+Alt+Shift+Down", () => MoveFolder(folder.Id, RepositionDirection.Down), FolderReposition.For(folders, FolderId.From(folder.Id), RepositionDirection.Down).Moves));
        menu.Items.Add(MenuItem("Move to top", string.Empty, () => MoveFolder(folder.Id, RepositionDirection.Top), FolderReposition.For(folders, FolderId.From(folder.Id), RepositionDirection.Top).Moves));
        menu.Items.Add(MenuItem("Move to bottom", string.Empty, () => MoveFolder(folder.Id, RepositionDirection.Bottom), FolderReposition.For(folders, FolderId.From(folder.Id), RepositionDirection.Bottom).Moves));
        menu.Items.Add(new MenuFlyoutSeparator());
        menu.Items.Add(MenuItem("Export as Markdown…", string.Empty, () => ExportFromMenu(new Infrastructure.Portability.ExportScope.Folder(folder.Id), fromStack: false), Portability is { Busy: false }));
        menu.Items.Add(new MenuFlyoutSeparator());
        menu.Items.Add(MenuItem("Delete", "Delete", () => ConfirmDeleteFolder(folder.Id)));
        ShowMenu(menu, container, args);
    }

    /// <summary>
    /// The row a context request is for. Shift+F10 and the Menu key come from the row's container, whose item is its
    /// Content (measured: its DataContext was not the item, and no menu opened); a right-click comes from an element
    /// inside the row's template, whose DataContext is the item.
    /// </summary>
    private static T? ItemOf<T>(object source)
        where T : class =>
        source is ListViewItem { Content: T item } ? item : (source as FrameworkElement)?.DataContext as T;

    // Each card row's name-follower, so a recycled row stops following the card it showed (#201).
    private readonly ConditionalWeakTable<SelectorItem, CardNamer> _rowNames = [];

    /// <summary>
    /// Names a card's row by its title and state, and keeps it so while the row shows that card (#201). A row takes its
    /// name from its item's <c>ToString</c> only once, when it is made, so a fold, a pin, a colour or new text on a shown
    /// card left the old name (measured, <c>Invoke-NoteStack</c> case 23). The row follows the card's own changes
    /// instead; a recycled row lets go. Folder rows are made again on every change, so their name is never stale.
    /// </summary>
    private void NameRow(SelectorItem row, NoteCard? card)
    {
        if (_rowNames.TryGetValue(row, out CardNamer? previous))
        {
            previous.Card.PropertyChanged -= previous.Handler;
            _ = _rowNames.Remove(row);
        }

        if (card is null)
        {
            row.ClearValue(AutomationProperties.NameProperty);
            return;
        }

        void Rename(object? sender, PropertyChangedEventArgs e) => AutomationProperties.SetName(row, card.ToString());

        AutomationProperties.SetName(row, card.ToString());
        card.PropertyChanged += Rename;
        _rowNames.Add(row, new CardNamer(card, Rename));
    }

    private sealed record CardNamer(NoteCard Card, PropertyChangedEventHandler Handler);

    /// <summary>
    /// Gives a realised or recycled row its states for assistive technology. The row UI Automation reports is the
    /// container, not the template inside it (measured: help text on the template never reached the focused row), so
    /// "Pinned" and "Folded" are set on the container.
    /// </summary>
    private void OnRowContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        string help = args.Item switch
        {
            NoteCard card => card.HelpText,
            FolderListItem folder => folder.HelpText,
            _ => string.Empty,
        };

        Accessible.SetRowState(args.ItemContainer, help);
        NameRow(args.ItemContainer, args.InRecycleQueue ? null : args.Item as NoteCard);

        // A recycled container takes this card's colour, or none (F7, #150), the note text's family and size (F13),
        // and the colour style (#191).
        if (args.Item is NoteCard colored)
        {
            VisualStateManager.GoToState(args.ItemContainer, NotePalette.StateOf(colored.ColorKey), useTransitions: false);
            ApplyNoteText(args.ItemContainer);
            VisualStateManager.GoToState(args.ItemContainer, NotePalette.StateOf(_noteColorStyle), useTransitions: false);
        }
    }

    /// <summary>At the pointer for a right-click; at the row (or button) for Shift+F10 or the Menu key.</summary>
    private static void ShowMenu(MenuFlyout menu, FrameworkElement container, ContextRequestedEventArgs args)
    {
        if (args.TryGetPosition(container, out Windows.Foundation.Point point))
        {
            menu.ShowAt(container, point);
        }
        else
        {
            menu.ShowAt(container);
        }
    }

    private static MenuFlyoutItem MenuItem(string text, string keys, Action action, bool enabled = true)
    {
        var item = new MenuFlyoutItem { Text = text, KeyboardAcceleratorTextOverride = keys, IsEnabled = enabled };
        item.Click += (_, _) => action();
        return item;
    }

    /// <summary>
    /// Announces a command's result to assistive technology (ADR-016 §8) without putting text on screen: a
    /// notification from the stack, read once.
    /// </summary>
    private void Announce(string message, UIElement? source = null) =>
        FrameworkElementAutomationPeer.FromElement(source ?? NoteList)?.RaiseNotificationEvent(
            AutomationNotificationKind.ActionCompleted,
            AutomationNotificationProcessing.ImportantMostRecent,
            message,
            "NotoStack");

    private static bool IsControlDown() =>
        InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control)
            .HasFlag(CoreVirtualKeyStates.Down);

    private static bool IsShiftDown() =>
        InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Shift)
            .HasFlag(CoreVirtualKeyStates.Down);

    /// <summary>
    /// Alt+P (G26, #274): toggles the pin of the current card, from the card or its editor, through
    /// <see cref="PinCard"/>, as the card menu's Pin and Unpin do.
    /// </summary>
    /// <remarks>
    /// Always handled, so that with nothing to pin it neither beeps nor opens the window's menu mode. The accelerator's
    /// modifier is exactly Alt: Ctrl+Alt+P (AltGr) and Alt+Shift+P do not match it.
    /// </remarks>
    private void OnPinCardAccelerator(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;

        if (_noteState == NoteState.Loaded && CurrentCard() is { } id && Notes.FirstOrDefault(n => n.Id == id) is { } card)
        {
            PinCard(id, pinned: !card.IsPinned);
        }
    }

    /// <summary>
    /// Pins or unpins a card's note (B14). It re-sorts into or out of the pinned group and keeps focus there; the card
    /// being edited keeps editing with its unsaved text.
    /// </summary>
    private void PinCard(string id, bool pinned)
    {
        if (_noteState != NoteState.Loaded)
        {
            return;
        }

        try
        {
            CommandResult result = _stack.SetPinned(NoteId.From(id), pinned);

            if (!result.IsSuccess)
            {
                ShowNoteNotice(DescribeNote(result.Failure!));
                return;
            }

            _selectedNoteId = id;
            ShowCards(_stack.Notes);
            HideNoteNotice();
            ApplyNoteState();
            Announce(pinned ? "Pinned" : "Unpinned");

            if (_stack.Editing?.Value == id)
            {
                StartEditor(id, CaretPlacement.End);
            }
            else
            {
                FocusNoteRow(id);
            }
        }
        catch (StorageException ex)
        {
            ShowNoteNotice(FailureNotice.Could("pin the note", ex));
        }
    }

    /// <summary>
    /// The palette as menu items (F7, #150): no colour and the six, each with its key, the card's own checked. The
    /// card's menu and its bar list the same items.
    /// </summary>
    private List<MenuFlyoutItemBase> ColorItems(NoteCard card)
    {
        var items = new List<MenuFlyoutItemBase>();

        void Add(string text, string keys, string? key)
        {
            var item = new RadioMenuFlyoutItem
            {
                Text = text,
                KeyboardAcceleratorTextOverride = keys,
                GroupName = "NoteColour",
                IsChecked = card.ColorKey == key,
            };
            item.Click += (_, _) => ColorCard(card.Id, key);
            items.Add(item);
        }

        Add("No colour", "Ctrl+0", null);

        for (int i = 0; i < NotePalette.Colors.Count; i++)
        {
            Add(NotePalette.Colors[i].Name, $"Ctrl+{i + 1}", NotePalette.Colors[i].Key);
        }

        return items;
    }

    /// <summary>The three modes as menu items (#195; D27, D28), the card's own checked.</summary>
    private List<MenuFlyoutItemBase> ModeItems(NoteCard card)
    {
        var items = new List<MenuFlyoutItemBase>();

        foreach (NoteMode mode in Enum.GetValues<NoteMode>())
        {
            var item = new RadioMenuFlyoutItem
            {
                Text = NoteCard.NameOf(mode),
                GroupName = "NoteMode",
                IsChecked = card.Mode == mode,
            };
            item.Click += (_, _) => ModeCard(card.Id, mode);
            items.Add(item);
        }

        return items;
    }

    /// <summary>
    /// Sets how a card's text is read (#195), in place: it keeps its container, its focus and, if it is being edited,
    /// its text and caret, which the editor reads in the new mode at once. The text is never changed. Said aloud.
    /// </summary>
    private void ModeCard(string id, NoteMode mode)
    {
        if (_noteState != NoteState.Loaded)
        {
            return;
        }

        try
        {
            CommandResult result = _stack.SetMode(NoteId.From(id), mode);

            if (!result.IsSuccess)
            {
                ShowNoteNotice(DescribeNote(result.Failure!));
                return;
            }

            if (Notes.FirstOrDefault(n => n.Id == id) is { } card)
            {
                card.Mode = mode;

                if (NoteList.ContainerFromItem(card) is ListViewItem container)
                {
                    Accessible.SetRowState(container, card.HelpText);
                }
            }

            if (_editor is { Note: { } shown } editor && shown.Value == id)
            {
                editor.SetMode(mode);
            }

            Announce($"Mode: {NoteCard.NameOf(mode)}");
        }
        catch (StorageException ex)
        {
            ShowNoteNotice(FailureNotice.Could("change the note's mode", ex));
        }
    }

    /// <summary>
    /// The list bar's menu (B13, B18, #190): Fold all and Unfold all, the same commands as Ctrl+Alt+Shift+Left and Right,
    /// and Sort by (#242, C10), the folder's own order checked. Built when opened, so an item that would change no card
    /// is disabled.
    /// </summary>
    private void OnNoteListMenuClick(object sender, RoutedEventArgs e)
    {
        var menu = new MenuFlyout { Placement = Microsoft.UI.Xaml.Controls.Primitives.FlyoutPlacementMode.TopEdgeAlignedRight }.Themed();
        ScrollBars.Watch(menu);
        menu.Items.Add(MenuItem("Fold all", "Ctrl+Alt+Shift+Left", () => FoldAll(folded: true), _stack.CanFoldAll(folded: true)));
        menu.Items.Add(MenuItem("Unfold all", "Ctrl+Alt+Shift+Right", () => FoldAll(folded: false), _stack.CanFoldAll(folded: false)));
        menu.Items.Add(new MenuFlyoutSeparator());

        var sortBy = new MenuFlyoutSubItem { Text = "Sort by" };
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

        menu.Items.Add(sortBy);
        menu.ShowAt((FrameworkElement)sender);
    }

    /// <summary>
    /// Orders the open folder's notes by <paramref name="sort"/> (#242), kept on the folder; Manual shows the user's own
    /// order again. Focus stays on the current card, and the card being edited keeps editing with its text.
    /// </summary>
    private void SortNotes(NoteSort sort)
    {
        if (_noteState != NoteState.Loaded || _openFolderId is not { } folder)
        {
            return;
        }

        string? current = CurrentCard();

        try
        {
            CommandResult result = _stack.SetSort(sort);

            if (!result.IsSuccess)
            {
                ShowNoteNotice(Describe(result.Failure!));
                return;
            }

            // The folder's row carries its sort into the next visit, before the folder list is read again.
            if (Folders.FirstOrDefault(f => f.Id == folder.Value) is { } row)
            {
                row.NoteSort = sort;
            }

            HideNoteNotice();
            ShowCards(_stack.Notes);
            ApplyNoteState();
            Announce(sort == NoteSort.Manual ? "Manual order" : $"Sorted by {NoteSorts.NameOf(sort).ToLowerInvariant()}");

            if (current is not null && _stack.Editing?.Value == current)
            {
                StartEditor(current, CaretPlacement.End);
            }
            else if (current is not null)
            {
                FocusNoteRow(current);
            }
        }
        catch (StorageException ex)
        {
            ShowNoteNotice(FailureNotice.Could("sort the notes", ex));
        }
    }

    /// <summary>The card bar's Colour button: the palette, above the button.</summary>
    /// <summary>A folded card's "+ N lines" (F6, #149) unfolds it.</summary>
    private void OnUnfoldPillClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: NoteCard card })
        {
            FoldCard(card.Id, folded: false);
        }
    }

    /// <summary>The card bar's Fold (F6, #149): as Ctrl+Alt+Left in the editor, it saves, folds and leaves editing.</summary>
    private void OnFoldCardClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: NoteCard card })
        {
            FoldCard(card.Id, folded: true);
        }
    }

    private void OnCardColorClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: NoteCard card } button)
        {
            var menu = new MenuFlyout { Placement = Microsoft.UI.Xaml.Controls.Primitives.FlyoutPlacementMode.TopEdgeAlignedRight }.Themed();
            ScrollBars.Watch(menu);

            foreach (MenuFlyoutItemBase item in ColorItems(card))
            {
                menu.Items.Add(item);
            }

            menu.ShowAt(button);
        }
    }

    /// <summary>Ctrl+0 to Ctrl+6, on the number row or the keypad: no colour, or <c>note1</c> to <c>note6</c>.</summary>
    private static bool TryColorKey(VirtualKey key, out string? colorKey)
    {
        int digit = key switch
        {
            >= VirtualKey.Number0 and <= VirtualKey.Number6 => key - VirtualKey.Number0,
            >= VirtualKey.NumberPad0 and <= VirtualKey.NumberPad6 => key - VirtualKey.NumberPad0,
            _ => -1,
        };

        colorKey = digit > 0 ? NoteColor.Keys[digit - 1] : null;
        return digit >= 0;
    }

    /// <summary>
    /// Colours a card, or clears its colour (B15, G23, G24), in place: it keeps its container, its focus and, if it is
    /// being edited, its text. Said aloud, so the change is never only a colour.
    /// </summary>
    private void ColorCard(string id, string? colorKey)
    {
        if (_noteState != NoteState.Loaded)
        {
            return;
        }

        try
        {
            CommandResult result = _stack.SetColor(NoteId.From(id), colorKey);

            if (!result.IsSuccess)
            {
                ShowNoteNotice(DescribeNote(result.Failure!));
                return;
            }

            if (Notes.FirstOrDefault(n => n.Id == id) is { } card)
            {
                card.ColorKey = colorKey;

                if (NoteList.ContainerFromItem(card) is ListViewItem container)
                {
                    VisualStateManager.GoToState(container, NotePalette.StateOf(colorKey), useTransitions: false);
                    Accessible.SetRowState(container, card.HelpText);
                }

                // Its editor, if it is the card being edited, is the new colour too.
                if (_editor is { Note: { } editing } && editing.Value == id)
                {
                    _editor.ShowColor(colorKey, _noteColorStyle);
                }
            }

            Announce(NotePalette.NameOf(colorKey) is { } name ? $"Colour: {name}" : "No colour");
        }
        catch (StorageException ex)
        {
            ShowNoteNotice(FailureNotice.Could("colour the note", ex));
        }
    }

    /// <summary>
    /// Folds or unfolds a card (B12), in place: it keeps its container and focus. Folding the card being edited saves
    /// and leaves editing first; a failed save folds nothing.
    /// </summary>
    private void FoldCard(string id, bool folded)
    {
        if (_noteState != NoteState.Loaded || (folded && _stack.Editing?.Value == id && !TryEndEdit()))
        {
            return;
        }

        try
        {
            CommandResult result = _stack.SetFolded(NoteId.From(id), folded);

            if (!result.IsSuccess)
            {
                ShowNoteNotice(DescribeNote(result.Failure!));
                return;
            }

            if (Notes.FirstOrDefault(n => n.Id == id) is { } card)
            {
                ShowFolded(card, folded);
            }

            Announce(folded ? "Folded" : "Unfolded");
            FocusNoteRow(id);
        }
        catch (StorageException ex)
        {
            ShowNoteNotice(FailureNotice.Could("fold the note", ex));
        }
    }

    /// <summary>
    /// Folds or unfolds every card in the folder (B13) in one command. Folding all saves and leaves editing first;
    /// focus stays on the current card.
    /// </summary>
    private void FoldAll(bool folded)
    {
        if (_noteState != NoteState.Loaded || (folded && !TryEndEdit()))
        {
            return;
        }

        string? current = CurrentCard();

        try
        {
            CommandResult result = _stack.SetAllFolded(folded);

            if (!result.IsSuccess)
            {
                ShowNoteNotice(Describe(result.Failure!));
                return;
            }

            ShowCards(_stack.Notes);
            ApplyNoteState();
            Announce(folded ? "All notes folded" : "All notes unfolded");

            if (current is not null && _stack.Editing?.Value == current)
            {
                StartEditor(current, CaretPlacement.End);
            }
            else if (current is not null)
            {
                FocusNoteRow(current);
            }
        }
        catch (StorageException ex)
        {
            ShowNoteNotice(FailureNotice.Could("fold the notes", ex));
        }
    }

    /// <summary>
    /// Moves a card up, down, to the top or bottom of its pin group (B8, B9). At that edge already, nothing is written.
    /// The card keeps focus at its new place; the card being edited keeps editing, with its caret.
    /// </summary>
    private void ReorderCard(string id, RepositionDirection direction)
    {
        // A sorted folder places its own notes (#242): the keys are refused with the reason, not silently.
        if (_noteState == NoteState.Loaded && !_stack.IsManual)
        {
            ShowNoteNotice(NoteSorts.ManualOnly(_stack.Sort));
            return;
        }

        if (_noteState != NoteState.Loaded || !_stack.CanReorder(NoteId.From(id), direction))
        {
            return;
        }

        try
        {
            CommandResult result = _stack.Reorder(NoteId.From(id), direction);

            if (!result.IsSuccess)
            {
                ShowNoteNotice(DescribeNote(result.Failure!));
                return;
            }

            _selectedNoteId = id;
            ShowCards(_stack.Notes);
            ApplyNoteState();
            Announce(Moved(direction));

            if (_stack.Editing?.Value == id)
            {
                StartEditor(id, CaretPlacement.End);
            }
            else
            {
                FocusNoteRow(id);
            }
        }
        catch (StorageException ex)
        {
            ShowNoteNotice(FailureNotice.Could("move the note", ex));
        }
    }

    // ----------------------------------------------------------- drag and drop (B4)

    /// <summary>The card or folder being dragged, by id; <see langword="null"/> when no drag is under way.</summary>
    private string? _dragging;

    /// <summary>
    /// A card's drag begins (B10): one card, on a loaded stack. The list's own reorder draws the drag, the insertion point
    /// and Escape to cancel; the drop is decided when it completes.
    /// </summary>
    private void OnNoteDragStarting(object sender, DragItemsStartingEventArgs e)
    {
        if (_noteState != NoteState.Loaded || e.Items.Count != 1 || e.Items[0] is not NoteCard card)
        {
            e.Cancel = true;
            return;
        }

        // A sorted folder places its own notes (#242): no drag begins, and the notice says why and what to choose.
        if (!_stack.IsManual)
        {
            e.Cancel = true;
            ShowNoteNotice(NoteSorts.ManualOnly(_stack.Sort));
            return;
        }

        _dragging = card.Id;
    }

    /// <summary>
    /// A card's drop (workspace-management.md, "B4 precisely"): the landing index goes to the session's rule, which
    /// refuses the other pin group, writes nothing for no move, and otherwise reorders. The visual order is never
    /// trusted: the stack is rebuilt from the session whatever happened, so a refusal snaps back.
    /// </summary>
    private void OnNoteDragCompleted(ListViewBase sender, DragItemsCompletedEventArgs args)
    {
        string? id = _dragging;
        _dragging = null;

        if (id is null || Notes.FirstOrDefault(n => n.Id == id) is not { } dropped)
        {
            return;
        }

        int landedAt = args.DropResult == DataPackageOperation.None ? -1 : Notes.IndexOf(dropped);
        string before = string.Join('|', _stack.Notes.Select(n => n.Id.Value));

        try
        {
            CommandResult result = landedAt < 0 ? CommandResult.Success() : _stack.Drop(NoteId.From(id), landedAt);

            _selectedNoteId = id;
            ShowCards(_stack.Notes);
            ApplyNoteState();

            if (!result.IsSuccess)
            {
                if (result.Failure!.Reason == CommandFailureReason.InvalidInput)
                {
                    Announce("Not moved: pin it to move it among the pinned notes, or unpin it to move it below them");
                }
                else
                {
                    ShowNoteNotice(DescribeNote(result.Failure));
                }
            }
            else if (before != string.Join('|', _stack.Notes.Select(n => n.Id.Value)))
            {
                Announce("Moved");
            }

            if (_stack.Editing?.Value == id)
            {
                StartEditor(id, CaretPlacement.End);
            }
            else
            {
                FocusNoteRow(id);
            }
        }
        catch (StorageException ex)
        {
            ShowCards(_stack.Notes);
            ShowNoteNotice(FailureNotice.Could("move the note", ex));
        }
    }

    /// <summary>A folder's drag begins (C9): one folder, on a loaded list, not while one is being renamed.</summary>
    private void OnFolderDragStarting(object sender, DragItemsStartingEventArgs e)
    {
        if (_state != PaneState.Loaded || _renamingId is not null || e.Items.Count != 1 || e.Items[0] is not FolderListItem folder)
        {
            e.Cancel = true;
            return;
        }

        _dragging = folder.Id;
    }

    /// <summary>
    /// A folder's drop: the same rule over the folder list as it was before the drop, then <c>ReorderFolder</c>. The list
    /// is re-read whatever happened.
    /// </summary>
    private void OnFolderDragCompleted(ListViewBase sender, DragItemsCompletedEventArgs args)
    {
        string? id = _dragging;
        _dragging = null;

        if (id is null || Folders.FirstOrDefault(f => f.Id == id) is not { } dropped)
        {
            return;
        }

        int landedAt = args.DropResult == DataPackageOperation.None ? -1 : Folders.IndexOf(dropped);

        try
        {
            RepositionDrop<FolderId> drop = landedAt < 0
                ? new RepositionDrop<FolderId>(true, new RepositionTarget<FolderId>(false, null))
                : FolderReposition.Drop(_listFolders.Execute(), FolderId.From(id), landedAt);

            if (!drop.Allowed)
            {
                Announce("Not moved: pin it to move it among the pinned folders, or unpin it to move it below them", FolderList);
            }
            else if (drop.Target.Moves)
            {
                CommandResult result = _commands.Dispatch(new ReorderFolder(FolderId.From(id), drop.Target.After));

                if (!result.IsSuccess)
                {
                    Refresh();
                    ShowNotice(Describe(result.Failure!));
                    return;
                }

                Announce("Moved", FolderList);
            }

            _selectedId = id;
            Refresh();
            FocusRow(id);
        }
        catch (StorageException ex)
        {
            Refresh();
            ShowNotice(FailureNotice.Could("move the folder", ex));
        }
    }

    /// <summary>Moves a folder up, down, to the top or bottom of its pin group (C9): re-read, focus follows it.</summary>
    private void MoveFolder(string id, RepositionDirection direction)
    {
        if (_state != PaneState.Loaded)
        {
            return;
        }

        try
        {
            RepositionTarget<FolderId> target = FolderReposition.For(_listFolders.Execute(), FolderId.From(id), direction);

            if (!target.Moves)
            {
                return;
            }

            CommandResult result = _commands.Dispatch(new ReorderFolder(FolderId.From(id), target.After));

            if (!result.IsSuccess)
            {
                Refresh();
                ShowNotice(Describe(result.Failure!));
                return;
            }

            _selectedId = id;
            Refresh();
            FocusRow(id);
            Announce(Moved(direction), FolderList);
        }
        catch (StorageException ex)
        {
            ShowNotice(FailureNotice.Could("move the folder", ex));
        }
    }

    private static string Moved(RepositionDirection direction) => direction switch
    {
        RepositionDirection.Up => "Moved up",
        RepositionDirection.Down => "Moved down",
        RepositionDirection.Top => "Moved to top",
        _ => "Moved to bottom",
    };

    /// <summary>A read for a menu: on a storage failure the menu still opens, its moves disabled.</summary>
    private static IReadOnlyList<Folder> Execute(Func<IReadOnlyList<Folder>> read)
    {
        try
        {
            return read();
        }
        catch (StorageException)
        {
            return [];
        }
    }

    // ----------------------------------------------------------- deleting folders, the Recycle Bin (B5)

    /// <summary>The Recycle Bin's session (Phase B5), set once by the composition root.</summary>
    internal RecycleBin? Bin { get; set; }

    /// <summary>The Recycle Bin surface while it is open; <see langword="null"/> otherwise.</summary>
    private RecycleBinPage? RecycleBinSurface { get; set; }

    // What had focus on the folder list when the bin was opened: where leaving it returns.
    private Control? _binReturnFocus;

    /// <summary>
    /// Asks before moving a folder and its notes to the Recycle Bin (C11; ADR-016 §7): a flyout at the row, Cancel
    /// focused. Cancelling writes nothing. No card can be unsaved here: the folder list is reached only by leaving the
    /// stack, which saves first.
    /// </summary>
    private void ConfirmDeleteFolder(string id)
    {
        if (_state != PaneState.Loaded || Bin is null
            || Folders.FirstOrDefault(f => f.Id == id) is not { } folder
            || FolderList.ContainerFromItem(folder) is not ListViewItem container)
        {
            return;
        }

        int notes;
        try
        {
            notes = Bin.NotesIn(FolderId.From(id));
        }
        catch (StorageException ex)
        {
            ShowNotice(FailureNotice.Could("read the folder", ex));
            return;
        }

        ResourceDictionary resources = Microsoft.UI.Xaml.Application.Current.Resources;
        var cancel = new Button { Content = "Cancel", Style = (Style)resources["SecondaryButtonStyle"] };
        var delete = new Button { Content = "Delete", Style = (Style)resources["SecondaryButtonStyle"] };
        AutomationProperties.SetName(cancel, "Cancel");
        AutomationProperties.SetName(delete, "Delete folder");
        var message = new TextBlock
        {
            Text = $"Delete \u201C{folder.Name}\u201D and its {(notes == 1 ? "1 note" : $"{notes} notes")}? They go to the Recycle Bin.",
            TextWrapping = TextWrapping.Wrap,
        };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = (double)resources["SpaceS"], HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(delete);
        buttons.Children.Add(cancel);
        var body = new StackPanel { Spacing = (double)resources["SpaceS"] };
        body.Children.Add(message);
        body.Children.Add(buttons);

        var flyout = new Flyout { Content = body }.Themed();
        cancel.Click += (_, _) => flyout.Hide();
        delete.Click += (_, _) =>
        {
            flyout.Hide();
            DeleteFolder(id);
        };
        flyout.Opened += (_, _) => _ = cancel.Focus(FocusState.Programmatic);
        flyout.Closed += (_, _) =>
        {
            if (Folders.Any(f => f.Id == id))
            {
                FocusRow(id);
            }
        };
        flyout.ShowAt(container);
    }

    /// <summary>
    /// Moves a folder and its active notes to the Recycle Bin (C11): soft, one timestamp, nothing destroyed. Focus goes
    /// to the next folder, else the previous, else the new-folder box.
    /// </summary>
    private void DeleteFolder(string id)
    {
        if (_state != PaneState.Loaded || Bin is null)
        {
            return;
        }

        string? next = Removal.Next(Folders, new FolderKey(id), static f => new FolderKey(f.Id))?.Id;

        try
        {
            CommandResult result = Bin.DeleteFolder(FolderId.From(id));

            if (!result.IsSuccess)
            {
                Refresh();
                ShowNotice(Describe(result.Failure!));
                return;
            }

            _selectedId = next;
            Refresh();
            Announce("Folder moved to the Recycle Bin", FolderList);

            if (next is not null)
            {
                FocusRow(next);
            }
            else
            {
                MoveFocusToList();
            }
        }
        catch (StorageException ex)
        {
            ShowNotice(FailureNotice.Could("delete the folder", ex));
        }
    }

    /// <summary>A folder id as the removal rule's key.</summary>
    private readonly record struct FolderKey(string Id);

    private void OnRecycleBinClick(object sender, RoutedEventArgs e) => OpenRecycleBin();

    /// <summary>
    /// Opens the Recycle Bin (Phase B5) from the folder list: built now, beside the surfaces, released when left, as
    /// Settings is. No card is being edited: the folder list is showing.
    /// </summary>
    internal void OpenRecycleBin()
    {
        if (Bin is null || RecycleBinSurface is not null || PaneRoot.Visibility != Visibility.Visible)
        {
            return;
        }

        _binReturnFocus = Content?.XamlRoot is { } root ? FocusManager.GetFocusedElement(root) as Control : null;

        var page = new RecycleBinPage();
        Grid.SetRow(page, Grid.GetRow(PaneRoot));
        page.KeyDown += OnRecycleBinKeyDown;
        page.BackRequested += OnRecycleBinBackRequested;
        ((Panel)PaneRoot.Parent).Children.Add(page);
        RecycleBinSurface = page;

        page.Show(Bin);
        PaneRoot.Visibility = Visibility.Collapsed;
        page.Visibility = Visibility.Visible;
        Motion.EnterSurface(page, forward: true);

        _ = DispatcherQueue.TryEnqueueGuarded(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, page.FocusFirst);
    }

    /// <summary>Leaves the Recycle Bin for the folder list, re-read (a restore may have brought folders back).</summary>
    private void CloseRecycleBin()
    {
        if (RecycleBinSurface is not { } page)
        {
            return;
        }

        PaneRoot.Visibility = Visibility.Visible;
        page.Visibility = Visibility.Collapsed;
        Motion.EnterSurface(PaneRoot, forward: false);

        ((Panel)page.Parent).Children.Remove(page);
        page.KeyDown -= OnRecycleBinKeyDown;
        page.BackRequested -= OnRecycleBinBackRequested;
        RecycleBinSurface = null;

        Refresh();
        Control restore = _binReturnFocus is { IsLoaded: true, Visibility: Visibility.Visible } previous ? previous : RecycleBinButton;
        _binReturnFocus = null;
        _ = DispatcherQueue.TryEnqueueGuarded(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () => restore.Focus(FocusState.Programmatic));
    }

    private void OnRecycleBinBackRequested(object? sender, EventArgs e) => CloseRecycleBin();

    /// <summary>Escape in the Recycle Bin follows the stored behaviour: by default it goes back to the folder list.</summary>
    private void OnRecycleBinKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Escape)
        {
            e.Handled = OnEscape(WorkspaceSurface.RecycleBin);
        }
    }

    /// <summary>
    /// Alt+P (G26, #274): toggles the pin of the focused folder, through <see cref="PinFolder"/>, as the folder menu does.
    /// Handled always, so that with no folder it is silent; not while a name box has focus, where it is no folder's.
    /// </summary>
    private void OnPinFolderAccelerator(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        object? focused = FocusManager.GetFocusedElement(Content.XamlRoot);

        FolderListItem? folder = focused is TextBox ? null : (focused as ListViewItem)?.Content as FolderListItem ?? FolderList.SelectedItem as FolderListItem;

        if (folder is not null)
        {
            PinFolder(folder.Id, pinned: !folder.IsPinned);
        }
    }

    /// <summary>Pins or unpins a folder (C8): the list is re-read (O2) and focus follows the folder.</summary>
    private void PinFolder(string id, bool pinned)
    {
        if (_state != PaneState.Loaded)
        {
            return;
        }

        try
        {
            CommandResult result = pinned
                ? _commands.Dispatch(new PinFolder(FolderId.From(id)))
                : _commands.Dispatch(new UnpinFolder(FolderId.From(id)));

            if (!result.IsSuccess)
            {
                Refresh();
                ShowNotice(Describe(result.Failure!));
                return;
            }

            _selectedId = id;
            Refresh();
            FocusRow(id);
            Announce(pinned ? "Pinned" : "Unpinned", FolderList);
        }
        catch (StorageException ex)
        {
            ShowNotice(FailureNotice.Could("pin the folder", ex));
        }
    }

    /// <summary>
    /// Duplicates a folder with its active notes (C12, #232): "&lt;name&gt; copy", right after it. The list is re-read
    /// and focus goes to the copy, which is announced.
    /// </summary>
    private void DuplicateFolder(string id)
    {
        if (_state != PaneState.Loaded)
        {
            return;
        }

        try
        {
            CommandResult<FolderId> result = _commands.Dispatch(new DuplicateFolder(FolderId.From(id)));

            if (!result.IsSuccess)
            {
                Refresh();
                ShowNotice(Describe(result.Failure!));
                return;
            }

            string copy = result.Value.Value;
            _selectedId = copy;
            Refresh();
            FocusRow(copy);
            Announce("Duplicated", FolderList);
        }
        catch (StorageException ex)
        {
            ShowNotice(FailureNotice.Could("duplicate the folder", ex));
        }
    }

    private static bool IsAltDown() =>
        InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Menu)
            .HasFlag(CoreVirtualKeyStates.Down);

    // ------------------------------------------------------- selection/keys

    private void OnFolderSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        _selectedId = (FolderList.SelectedItem as FolderListItem)?.Id;

        // A selection change while renaming means the user moved on; the
        // editor is editing a row that is no longer the subject.
        if (_renamingId is not null && _renamingId != _selectedId)
        {
            CancelRename();
        }
    }

    /// <summary>
    /// The list's keyboard contract.
    /// </summary>
    /// <remarks>
    /// Enter is deliberately NOT handled. Activating a row means entering the
    /// folder (parity C4), which needs a note list to enter; binding Enter to
    /// "select" now would have to be un-bound when C4 lands.
    /// </remarks>
    private void OnFolderListKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.F2)
        {
            e.Handled = true;
            BeginRename();
            return;
        }

        // Delete asks to move the folder and its notes to the Recycle Bin (C11), after a confirmation.
        if (e.Key == VirtualKey.Delete && (FolderList.SelectedItem as FolderListItem ?? (FocusManager.GetFocusedElement(Content.XamlRoot) as ListViewItem)?.Content as FolderListItem) is { } folder)
        {
            e.Handled = true;
            ConfirmDeleteFolder(folder.Id);
            return;
        }

        // Ctrl+Down is NOT handled here: a ListView consumes arrow keys for
        // its own navigation before KeyDown bubbles to this handler, so the
        // chord never arrives. It is a KeyboardAccelerator instead, which is
        // evaluated ahead of control navigation — the mechanism Ctrl+N
        // already uses. Verified: plain Down does not reach this handler.
    }

    /// <summary>
    /// Ctrl+Down — enter the selected folder (parity C4).
    /// </summary>
    /// <remarks>
    /// <b>PreviewKeyDown, and neither KeyDown nor a KeyboardAccelerator.</b>
    /// A ListView claims the arrow keys for its own navigation and marks them
    /// handled, which happens before KeyDown bubbles to a parent handler and
    /// before accelerators are evaluated — both were tried and neither fired,
    /// while Ctrl+N on the same accelerator collection fires normally, so the
    /// key is what differs rather than the wiring. Preview runs on the way
    /// down, ahead of the control.
    /// </remarks>
    private void OnFolderListPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        // Ctrl+Alt+Shift+Up/Down move the focused folder within its pin group (C9). Ahead of Ctrl+Down, which enters.
        if (e.Key is VirtualKey.Up or VirtualKey.Down && IsControlDown() && IsAltDown() && IsShiftDown())
        {
            e.Handled = true;

            if ((FolderList.SelectedItem as FolderListItem ?? (FocusManager.GetFocusedElement(Content.XamlRoot) as ListViewItem)?.Content as FolderListItem) is { } folder)
            {
                MoveFolder(folder.Id, e.Key == VirtualKey.Up ? RepositionDirection.Up : RepositionDirection.Down);
            }

            return;
        }

        if (e.Key != VirtualKey.Down)
        {
            return;
        }

        CoreVirtualKeyStates control = InputKeyboardSource
            .GetKeyStateForCurrentThread(VirtualKey.Control);

        if (control.HasFlag(CoreVirtualKeyStates.Down))
        {
            e.Handled = true;
            EnterSelectedFolder();
        }
    }

    /// <summary>
    /// Double-click enters a folder (parity C4).
    /// </summary>
    /// <remarks>
    /// Double-click and not single-click: C4 documents single-click opening
    /// as an optional setting, and no settings system exists (#9).
    /// </remarks>
    private void OnFolderListDoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        e.Handled = true;

        // With single-click opening, the first click has already entered the folder, and the second lands on the note
        // list that replaced it: acting on it would open a note nobody chose. There it is a tap, which OnNoteListTapped
        // refuses.
        if (!SingleClickOpen)
        {
            EnterSelectedFolder();
        }
    }

    /// <summary>One click on a folder enters it, when single-click opening is on (parity J7, C4).</summary>
    private void OnFolderListTapped(object sender, TappedRoutedEventArgs e)
    {
        if (SingleClickOpen && IsOnRow<FolderListItem>(e))
        {
            e.Handled = true;
            _enteredByClickAt = Environment.TickCount64;
            EnterSelectedFolder();
        }
    }

    /// <summary>
    /// Whether a click landed on a row, not on the list's empty space: a click there must not open whatever happens
    /// to be selected.
    /// </summary>
    private static bool IsOnRow<TItem>(TappedRoutedEventArgs e) => (e.OriginalSource as FrameworkElement)?.DataContext is TItem;

    /// <summary>
    /// Escape on a card or the stack's controls (parity C5, A12): by default it leaves the folder. In the editor,
    /// Escape is the editor's (<see cref="OnEditorLeaveRequested"/>). Ctrl+Alt+Backspace moves the current card's note
    /// to the recycle bin (B7), from the card or its editor.
    /// </summary>
    private void OnNoteRootKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Escape)
        {
            e.Handled = OnEscape(WorkspaceSurface.NoteList);
            return;
        }

        if (e.Key == VirtualKey.Back && IsControlDown() && IsAltDown() && CurrentCard() is { } card)
        {
            e.Handled = true;
            DeleteCard(card);
        }
    }

    /// <summary>
    /// Ctrl+N — create, scoped to this pane (parity C2).
    /// </summary>
    /// <remarks>
    /// An accelerator on the pane's root, not a global hotkey: the global
    /// activation surface is a separate M2 concern, and principle 7 requires
    /// each one to be independently disableable.
    /// </remarks>
    private void OnCreateAccelerator(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;

        if (_state == PaneState.Loaded)
        {
            FocusInput();
        }
    }

    // ------------------------------------------------------------ presentation

    /// <summary>
    /// Turns a <see cref="CommandFailure"/> into something a user can read.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b><c>DuplicateName</c> is deliberately absent.</b> Folder names are not
    /// unique (Case G): neither <c>CreateFolder</c> nor <c>RenameFolder</c>
    /// checks for collisions, and contract §11 rows 12 and 13 do not list the
    /// reason. Mapping it would advertise an error state that cannot occur and
    /// would describe a supported outcome as a failure.
    /// </para>
    /// <para>
    /// The failure's own <c>Message</c> is not shown verbatim. It is written
    /// for diagnostics and names ids; that is safe but not useful to a user.
    /// </para>
    /// </remarks>
    private static string Describe(CommandFailure failure) => failure.Reason switch
    {
        CommandFailureReason.InvalidInput => "A folder name cannot be empty.",
        CommandFailureReason.NotFound => "That folder no longer exists.",
        CommandFailureReason.InvalidState => "That folder is in the Recycle Bin.",
        _ => "The folder could not be saved.",
    };

    /// <summary>
    /// Turns a note <see cref="CommandFailure"/> into something a user can read.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A sibling of <see cref="Describe"/> rather than a parameterised or
    /// generic version of it. The two differ only in a noun, but the surfaces
    /// they serve fail for different reasons, and a shared mapper that takes an
    /// entity name reads as infrastructure for a problem that is four strings
    /// wide.
    /// </para>
    /// <para>
    /// <b>Not used by note <i>creation</i>.</b> <c>CreateNote</c> fails when
    /// the FOLDER is missing or binned — "no folder", "folder cannot receive a
    /// note" — so that path keeps <see cref="Describe"/> and its folder
    /// wording, which is what the failure is actually about.
    /// </para>
    /// <para>
    /// <c>InvalidInput</c> is unreachable for the note commands M2-3 wires:
    /// <c>UpdateNoteContent</c> rejects only a null content, which the editor
    /// cannot produce, and empty content is legal. It is mapped anyway so the
    /// switch stays total rather than falling to a message about saving.
    /// </para>
    /// </remarks>
    private static string DescribeNote(CommandFailure failure) => failure.Reason switch
    {
        CommandFailureReason.InvalidInput => "That note could not be read.",
        CommandFailureReason.NotFound => "That note no longer exists.",
        CommandFailureReason.InvalidState => "That note is in the Recycle Bin.",
        _ => "The note could not be saved.",
    };

    /// <summary>
    /// Reports a failure. Carries no automation name of its own, so the text
    /// IS the accessible name and the live region announces it.
    /// </summary>
    private void ShowNotice(string message)
    {
        NoticeText.Text = message;
        NoticeText.Visibility = Visibility.Visible;
    }

    private void HideNotice()
    {
        NoticeText.Text = string.Empty;
        NoticeText.Visibility = Visibility.Collapsed;
    }

    /// <summary>
    /// Describes the list itself — loading, empty, unreadable.
    /// </summary>
    /// <remarks>
    /// A separate line from the notice because both can be true at once: an
    /// empty list and a failed create are two facts the user needs, and
    /// sharing one line meant the second destroyed the first.
    /// </remarks>
    private void ShowGuidance(string message)
    {
        GuidanceText.Text = message;
        GuidanceText.Visibility = Visibility.Visible;
    }

    private void HideGuidance()
    {
        GuidanceText.Text = string.Empty;
        GuidanceText.Visibility = Visibility.Collapsed;
    }

    private void FocusInput()
    {
        _creating = true;
        UpdateCreateRow();
        _ = FolderNameInput.Focus(FocusState.Programmatic);
        FolderNameInput.SelectAll();
    }

    private void MoveFocusToList()
    {
        // The list when there is one; when there is not, the name box if it is open, else the empty state's New
        // folder (D10): only the target differs, so it is chosen rather than branched around.
        Control destination = Folders.Count > 0 ? FolderList : _creating ? FolderNameInput : EmptyNewFolderButton;

        _ = destination.Focus(FocusState.Programmatic);
    }

    /// <summary>
    /// Puts keyboard focus on a row, so focus always has a destination.
    /// </summary>
    /// <remarks>
    /// <b>Deferred to the dispatcher on purpose.</b> A row created by the
    /// re-query has no container yet at the moment the command returns — the
    /// ListView realises it during the next layout pass — so calling this
    /// synchronously finds no container and focus silently stays where it was.
    /// Observed with UI Automation: after creating a folder, focus remained on
    /// the name box instead of the new row.
    /// </remarks>
    private void FocusRow(string id)
    {
        FolderListItem? item = Folders.FirstOrDefault(f => f.Id == id);

        if (item is null)
        {
            // The row is gone: fall back to the nearest usable control rather
            // than leaving focus nowhere.
            MoveFocusToList();
            return;
        }

        FolderList.SelectedItem = item;

        // Scroll first: a virtualised ListView only realises a container for a
        // row that is in view, and an unrealised row cannot take focus.
        FolderList.ScrollIntoView(item);

        // Low priority so this runs after the layout pass that realises the
        // container, rather than in the same tick as the command that created
        // it.
        _ = FolderList.DispatcherQueue.TryEnqueueGuarded(
            Microsoft.UI.Dispatching.DispatcherQueuePriority.Low,
            () =>
            {
                if (FolderList.ContainerFromItem(item) is ListViewItem container)
                {
                    _ = container.Focus(FocusState.Programmatic);
                }
                else
                {
                    // Still unrealised: the list itself is the nearest
                    // deterministic destination, so focus is never lost.
                    _ = FolderList.Focus(FocusState.Programmatic);
                }
            });
    }
}
