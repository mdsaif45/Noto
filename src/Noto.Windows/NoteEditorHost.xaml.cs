using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.UI;
using Microsoft.UI.Input;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Noto.Core.Editing;
using Noto.Core.Images;
using Noto.Core.Links;
using Noto.Core.Markdown;
using Noto.Core.Notes;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage.Streams;
using Windows.System;
using Windows.UI.Core;

namespace Noto;

/// <summary>Why the editor asks to be left (ADR-016 §5).</summary>
internal enum EditorLeave
{
    /// <summary>Escape: the stored Escape behaviour decides.</summary>
    Escape,

    /// <summary>Ctrl+Alt+Down, or Alt+Shift+Down (#202): edit the next card (G12).</summary>
    Next,

    /// <summary>Ctrl+Alt+Up, or Alt+Shift+Up (#202): edit the previous card (G11).</summary>
    Previous,
}

/// <summary>Where the caret goes when editing starts.</summary>
internal enum CaretPlacement
{
    Start,
    End,
}

/// <summary>A formatting command: one per key in the editor's chord map and per item in the card's format menu.</summary>
internal enum EditorCommand
{
    Bold,
    Italic,
    Underline,
    Highlight,
    Strikethrough,
    Code,
    Link,
    ClearFormatting,
    Heading,
    Bullets,
    Numbers,
    Tasks,
    TaskDone,
    ClearCheckedTasks,
    CodeBlock,
    Indent,
    Outdent,
    Separator,
    Picture,
    Undo,
    Redo,
    ShowMarkup,
}

/// <summary>
/// The editor host (ADR-016 §3, ADR-017): the one place a note's text is edited. Nothing else references its inner
/// control. The markdown source is the truth: the control shows it with its markup hidden, every change is read back
/// from it as a <see cref="TextEdit"/>, and every command is a Core transform applied to it. The host decides no
/// formatting rule.
/// </summary>
public sealed partial class NoteEditorHost : UserControl
{
    private readonly EditHistory _history = new();

    /// <summary>The source as the control holds it, LF line breaks (ADR-017 §1). Always the control's text.</summary>
    private string _text = string.Empty;

    private MarkdownDocument _document = MarkdownDocument.Parse(string.Empty);

    /// <summary>The selection as last seen, before any change being read back.</summary>
    private TextSelection _selection;

    /// <summary>The selection when the change being read back started.</summary>
    private TextSelection _selectionBefore;

    /// <summary>Noto is changing the document itself: what it raises is not the user's edit.</summary>
    private bool _applying;

    /// <summary>The user changed the text and TextChanged has not been handled yet.</summary>
    private bool _changed;

    /// <summary>The text when an IME composition started; <see langword="null"/> when none is open (ADR-017 §4).</summary>
    private string? _composingFrom;

    private TextSelection _composingSelection;

    private bool _showMarkup;

    /// <summary>How the note is read (#195): only Markdown is styled; Code and plain text are the text as typed.</summary>
    private NoteMode _mode;

    public NoteEditorHost()
    {
        InitializeComponent();

        // Ctrl+, opens Settings, Ctrl+F opens Search and Ctrl+= / Ctrl+- size the note text from the editor too. The edit control marks both handled in its
        // own KeyDown, so no ancestor's accelerator ever sees them: its accelerator pass runs first, so the chord is
        // handed to the window root's accelerators from there.
        NoteEditor.ProcessKeyboardAccelerators += (_, args) =>
        {
            if (HandedOn(args.Key, args.Modifiers) && XamlRoot?.Content is UIElement root)
            {
                root.TryInvokeKeyboardAccelerator(args);
            }
        };


        // RichEdit's undo records Noto's restyles (spike finding 8): Noto owns undo.
        NoteEditor.Document.UndoLimit = 0;
        NoteEditor.ValueSource = () => _text;
        // UI Automation's SetValue makes only the change, as typing does: replacing the whole document unstyled the note,
        // and on a ~100 KB note reopened after one, the next large replace failed WinUI fast (measured: 0xC000027B).
        NoteEditor.ValueSink = value =>
        {
            string now = Normalize(value);
            if (TextDiff.Between(_text, now, TextSelection.Caret(now.Length)) is { } edit)
            {
                Apply(edit, record: true);
            }
        };

        NoteEditor.TextChanging += (_, e) =>
        {
            if (!_applying && e.IsContentChanging && !_changed)
            {
                _changed = true;
                _selectionBefore = _selection;
            }
        };
        NoteEditor.TextChanged += (_, _) => OnUserChanged();
        NoteEditor.SelectionChanged += (_, _) =>
        {
            if (!_applying)
            {
                _selection = CurrentSelection();
                OnSelectionForToolbar();
                QueueCaretVisible();
            }
        };
        NoteEditor.Paste += OnPaste;
        NoteEditor.TextCompositionStarted += (_, _) =>
        {
            _composingFrom = _text;
            _composingSelection = _selection;
        };
        NoteEditor.TextCompositionEnded += (_, _) => OnCompositionEnded();
        ContentChanged += (_, _) => ShowPlaceholder();
        NoteEditor.PaletteChanged += (_, _) => RestyleAll();
        ActualThemeChanged += (_, _) => RestyleAll();

        // The note text's family and size come from the card (F13, #154): restyled when they change.
        _ = RegisterPropertyChangedCallback(FontSizeProperty, (_, _) => RestyleAll());
        _ = RegisterPropertyChangedCallback(FontFamilyProperty, (_, _) => RestyleAll());

        // Its line height and paragraph spacing (#234): restyled when they change, while it is loaded. A note loaded
        // later is styled with them as they are then.
        Loaded += (_, _) =>
        {
            NoteSpacing.Changed -= OnSpacingChanged;
            NoteSpacing.Changed += OnSpacingChanged;
            ThemeColors.Changed -= OnThemeColorsChanged;
            ThemeColors.Changed += OnThemeColorsChanged;
        };
        Unloaded += (_, _) => NoteSpacing.Changed -= OnSpacingChanged;
        Unloaded += (_, _) => ThemeColors.Changed -= OnThemeColorsChanged;
        NoteEditor.PreviewKeyDown += OnPreviewKeyDown;
        NoteEditor.SizeChanged += (_, _) => QueueTaskMarks();
        NoteEditor.Loaded += (_, _) => FollowScrollOf(NoteEditor);
        EditorRoot.SizeChanged += (_, e) => EditorRoot.Clip = new RectangleGeometry { Rect = new Windows.Foundation.Rect(0, 0, e.NewSize.Width, e.NewSize.Height) };
        NoteEditor.AddHandler(PointerReleasedEvent, new PointerEventHandler(OnPointerReleased), handledEventsToo: true);
        NoteEditor.AddHandler(PointerWheelChangedEvent, new PointerEventHandler(OnPointerWheel), handledEventsToo: true);
        NoteEditor.AddHandler(DoubleTappedEvent, new DoubleTappedEventHandler(OnDoubleTapped), handledEventsToo: true);
        NoteEditor.AddHandler(DragEnterEvent, new DragEventHandler(OnDragOver), handledEventsToo: true);
        NoteEditor.AddHandler(DragOverEvent, new DragEventHandler(OnDragOver), handledEventsToo: true);
        NoteEditor.AddHandler(DropEvent, new DragEventHandler(OnDrop), handledEventsToo: true);
        AttachToolbar();
        AttachPictureCopy();
        InitSurface();

        // Caret keys stay in the editor. RichEdit moves the caret on them but, unlike the TextBox it replaced, leaves
        // some unhandled (measured: Ctrl+End), and an unhandled one reaches the stack's ListView, which moves its
        // selection and so edits another card. This runs after RichEdit's own handling, so the caret has moved.
        NoteEditor.KeyDown += (_, e) =>
        {
            if (e.Key is VirtualKey.Left or VirtualKey.Right or VirtualKey.Up or VirtualKey.Down
                or VirtualKey.Home or VirtualKey.End or VirtualKey.PageUp or VirtualKey.PageDown)
            {
                e.Handled = true;
            }
        };
    }

    /// <summary>The note shown; <see langword="null"/> before <see cref="Load"/>.</summary>
    internal NoteId? Note { get; private set; }

    /// <summary>The note's markdown source as edited now (ADR-004: markdown is the truth), with LF line breaks.</summary>
    internal string Markdown => _text;

    /// <summary>The source changed.</summary>
    internal event EventHandler? ContentChanged;

    /// <summary>The user asked to leave the editor.</summary>
    internal event EventHandler<EditorLeave>? LeaveRequested;

    /// <summary>The user asked to open the link at the caret or the pointer (Ctrl+Enter, Ctrl+Click): its destination.</summary>
    internal event EventHandler<string>? LinkOpenRequested;

    /// <summary>The user asked to preview the picture under the selection (Space, #268): the note's pictures, that one shown.</summary>
    internal event EventHandler<NotePictures>? PictureRequested;

    /// <summary>
    /// Whether Ctrl+Enter is the editor's: it has focus and its caret is on a link, which Ctrl+Enter opens (ADR-019 §2).
    /// Asked by the window before its Ctrl+Enter hides Noto (#255), so a link still opens.
    /// </summary>
    internal bool KeepsCtrlEnter()
    {
        if (NoteEditor.FocusState == FocusState.Unfocused)
        {
            return false;
        }

        Flush();
        return LinkTarget.At(_document, _selection.Active) is not null;
    }

    /// <summary>
    /// Shows <paramref name="markdown"/> as <paramref name="note"/>'s source, read in <paramref name="mode"/> (#195), with
    /// nothing to undo.
    /// </summary>
    internal void Load(NoteId note, string markdown, NoteMode mode)
    {
        Note = note;
        _history.Clear();
        UseMode(mode);

        // Each editing session starts at 10 lines (#326); the card's own state is set again after this (AttachEditor).
        _expanded = false;
        _canExpand = false;
        ApplyHeight();
        _text = Normalize(markdown);
        _document = MarkdownDocument.Parse(_text, _mode);
        ShowPlaceholder();
        _ = ApplySurface();

        long started = Stopwatch.GetTimestamp();
        Set(() => NoteEditor.Document.SetText(TextSetOptions.FormatRtf, MarkdownStyling.Rtf(_document, Palette())));
        Trace.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Noto.Editor loaded chars={_text.Length} spans={_document.Spans.Count} ms={Stopwatch.GetElapsedTime(started).TotalMilliseconds:F2}"));
        _imagesFrom = started;
        QueueTaskMarks();

        // What the user waits for: the first frame drawn after the note was set, RichEdit's layout included. Timing only,
        // on the validation channel, never content.
        EventHandler<object>? rendered = null;
        rendered = (_, _) =>
        {
            Microsoft.UI.Xaml.Media.CompositionTarget.Rendering -= rendered;
            Trace.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Noto.Editor rendered chars={_text.Length} ms={Stopwatch.GetElapsedTime(started).TotalMilliseconds:F2}"));
        };
        Microsoft.UI.Xaml.Media.CompositionTarget.Rendering += rendered;
    }

    /// <summary>
    /// Reads the note being edited in <paramref name="mode"/> from now on (#195): the same text, the caret and undo kept,
    /// the whole note styled again for the mode.
    /// </summary>
    internal void SetMode(NoteMode mode)
    {
        if (mode == _mode)
        {
            return;
        }

        Flush();
        UseMode(mode);
        _document = MarkdownDocument.Parse(_text, _mode);
        HideToolbar();
        RestyleAll();
        ShowPlaceholder();
    }

    /// <summary>
    /// An empty note shows its mode's hint (#256; parity B26), in the theme's secondary text colour (the text controls'
    /// placeholder brushes, Colors.xaml), and only while it holds nothing: RichEditBox draws it outside the document, so
    /// it is never saved, copied, searched, counted or undone back, and the Value pattern reads the source. A screen
    /// reader hears it as the editor's help text, never as its value. Set only when it changes, not on every key.
    /// </summary>
    private void ShowPlaceholder()
    {
        string hint = _text.Length == 0 ? NoteModes.Placeholder(_mode) : string.Empty;
        if (NoteEditor.PlaceholderText != hint)
        {
            NoteEditor.PlaceholderText = hint;
            AutomationProperties.SetHelpText(NoteEditor, hint);
        }
    }

    /// <summary>
    /// Code is spell checked no more (D45): a misspelt identifier is not a mistake. Markdown and plain text are prose,
    /// and keep it. The font comes from <see cref="Palette"/>.
    /// </summary>
    private void UseMode(NoteMode mode)
    {
        _mode = mode;
        NoteEditor.IsSpellCheckEnabled = mode != NoteMode.Code;
    }

    /// <summary>Takes keyboard focus with the caret at <paramref name="placement"/>.</summary>
    internal void PlaceCaret(CaretPlacement placement)
    {
        _ = NoteEditor.Focus(FocusState.Programmatic);
        int at = placement == CaretPlacement.Start ? 0 : _text.Length;
        Set(() =>
        {
            NoteEditor.Document.Selection.SetRange(at, at);
            NoteEditor.Document.Selection.ScrollIntoView(PointOptions.None);
        });
        _selection = TextSelection.Caret(at);

        // A scroller with no scrolling of its own may not follow ScrollIntoView: the caret is kept in view here too (#326).
        QueueCaretVisible();
    }

    /// <summary>
    /// Takes keyboard focus with the caret at <paramref name="offset"/> in the source: where a search found the note
    /// (ADR-018 §3). The stack scrolls the caret into view once the editor has laid out its text.
    /// </summary>
    internal void PlaceCaretAt(int offset)
    {
        _ = NoteEditor.Focus(FocusState.Programmatic);
        int at = Math.Clamp(offset, 0, _text.Length);
        Set(() => NoteEditor.Document.Selection.SetRange(at, at));
        _selection = TextSelection.Caret(at);

        _ = DispatcherQueue.TryEnqueueGuarded(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
        {
            // Inside the card first (a long note scrolls there), then the card's caret into the stack's view. RichEdit's
            // client coordinates start inside the border and padding (as TaskMarks and the click mapping say). The caret is
            // brought into view by the host first (#326): ScrolledBy below must be where the note is scrolled to.
            KeepCaretVisible();
            NoteEditor.Document.Selection.ScrollIntoView(PointOptions.None);
            NoteEditor.Document.Selection.GetRect(PointOptions.ClientCoordinates, out Windows.Foundation.Rect caret, out _);
            NoteEditor.StartBringIntoView(new BringIntoViewOptions
            {
                TargetRect = new Windows.Foundation.Rect(
                    caret.X + NoteEditor.BorderThickness.Left + NoteEditor.Padding.Left,
                    caret.Y - ScrolledBy + NoteEditor.BorderThickness.Top + NoteEditor.Padding.Top,
                    Math.Max(1, caret.Width),
                    Math.Max(1, caret.Height)),
                VerticalAlignmentRatio = 0.3,
            });
        });
    }

    /// <summary>
    /// Delivers a keystroke TextChanged has not reported yet, so a save reads every key typed (measured: a key and
    /// Escape in one input batch left without the key).
    /// </summary>
    internal void ReadBack() => Flush();

    /// <summary>Gives the text keyboard focus without moving the caret.</summary>
    internal void TakeFocus() => _ = NoteEditor.Focus(FocusState.Programmatic);

    /// <summary>Runs <paramref name="command"/>; <see langword="false"/> when it does not apply here.</summary>
    internal bool Run(EditorCommand command)
    {
        Flush();

        switch (command)
        {
            case EditorCommand.Undo:
                return Replay(_history.Undo());
            case EditorCommand.Redo:
                return Replay(_history.Redo());
            case EditorCommand.ShowMarkup:
                _showMarkup = !_showMarkup;
                RestyleAll();
                return true;
            case EditorCommand.Picture:
                PickPicture();
                return true;
        }

        // Code and plain text have no formatting (#195): a command would only type Markdown into them.
        if (_mode != NoteMode.Markdown)
        {
            return false;
        }

        Func<string, TextSelection, TextEdit?> transform = command switch
        {
            EditorCommand.Bold => MarkdownCommands.ToggleStrong,
            EditorCommand.Italic => MarkdownCommands.ToggleEmphasis,
            EditorCommand.Underline => MarkdownCommands.ToggleUnderline,
            EditorCommand.Highlight => MarkdownCommands.ToggleHighlight,
            EditorCommand.Strikethrough => MarkdownCommands.ToggleStrikethrough,
            EditorCommand.Code => MarkdownCommands.ToggleCode,
            EditorCommand.Link => MarkdownCommands.InsertLink,
            EditorCommand.ClearFormatting => MarkdownCommands.ClearFormatting,
            EditorCommand.Heading => MarkdownCommands.CycleHeading,
            EditorCommand.Bullets => MarkdownCommands.ToggleBullets,
            EditorCommand.Numbers => MarkdownCommands.ToggleNumbers,
            EditorCommand.Tasks => MarkdownCommands.ToggleTasks,
            EditorCommand.TaskDone => (text, selection) => MarkdownCommands.ToggleTaskDone(text, selection, MovesCheckedTasks),
            EditorCommand.ClearCheckedTasks => MarkdownCommands.ClearCheckedTasks,
            EditorCommand.CodeBlock => MarkdownCommands.WrapInCodeBlock,
            EditorCommand.Indent => MarkdownCommands.IndentListItems,
            EditorCommand.Outdent => MarkdownCommands.OutdentListItems,
            EditorCommand.Separator => (text, selection) => MarkdownCommands.InsertSeparator(text, selection),
            _ => throw new ArgumentOutOfRangeException(nameof(command)),
        };

        if (transform(_text, _selection) is not { } edit)
        {
            return false;
        }

        Apply(edit, record: true);
        _ = NoteEditor.Focus(FocusState.Programmatic);
        return true;
    }

    private bool Replay(TextEdit? edit)
    {
        if (edit is not { } step)
        {
            return false;
        }

        Apply(step, record: false);
        return true;
    }

    /// <summary>
    /// Makes <paramref name="edit"/> in the control: the text replaced, then the selection, then the changed region
    /// restyled. Recorded as one undo step unless it is undo or redo itself.
    /// </summary>
    private void Apply(TextEdit edit, bool record)
    {
        string before = _text;

        // A large edit (a paste over the note, its undo) is never made in place: the whole note is set again, styled,
        // in Commit. In place, RichEdit's range replace of ~100 KB took 6.5 s, the UI frozen (measured 2026-11-05).
        bool whole = edit.Length >= WholeNote || edit.Replacement.Length >= WholeNote;
        if (!whole)
        {
            Set(() =>
            {
                NoteEditor.Document.GetRange(edit.Start, edit.Start + edit.Length).SetText(TextSetOptions.None, edit.Replacement);
                NoteEditor.Document.Selection.SetRange(edit.After.Start, edit.After.End);
            });
        }

        if (record)
        {
            _history.Record(before, edit, EditKind.Other, _selection);
        }

        _selection = edit.After;
        Commit(edit.ApplyTo(before), whole);
    }

    /// <summary>
    /// Reads back a change TextChanged has not delivered yet, and the caret: RichEdit raises TextChanged after the
    /// keystroke, so a command run at once would otherwise see the text and caret from before the last key (measured:
    /// Enter right after typing continued the list one character early).
    /// </summary>
    private void Flush()
    {
        OnUserChanged();
        _selection = CurrentSelection();
    }

    /// <summary>The user changed the text: read it back as an edit, record it, restyle what it touched.</summary>
    private void OnUserChanged()
    {
        if (_applying || !_changed)
        {
            return;
        }

        _changed = false;
        NoteEditor.Document.GetText(TextGetOptions.UseLf, out string now);

        if (string.Equals(now, _text, StringComparison.Ordinal))
        {
            return;
        }

        _selection = CurrentSelection();

        // Mid-composition the text is the IME's, not yet the user's: no undo step and no restyle until it ends.
        if (_composingFrom is not null)
        {
            _text = now;
            _document = MarkdownDocument.Parse(now, _mode);
            ContentChanged?.Invoke(this, EventArgs.Empty);
            return;
        }

        if (TextDiff.Between(_text, now, _selection) is { } edit)
        {
            EditKind kind = edit.Length == 0 && edit.Replacement.Length == 1 ? EditKind.Typing
                : edit.Replacement.Length == 0 && edit.Length == 1 ? EditKind.Deletion
                : EditKind.Other;
            _history.Record(_text, edit, kind, _selectionBefore);
        }

        Commit(now);
    }

    private void OnCompositionEnded()
    {
        if (_composingFrom is not { } from)
        {
            return;
        }

        _composingFrom = null;
        NoteEditor.Document.GetText(TextGetOptions.UseLf, out string now);
        _selection = CurrentSelection();

        if (TextDiff.Between(from, now, _selection) is { } edit)
        {
            _history.Record(from, edit, EditKind.Other, _composingSelection);
        }

        MarkdownDocument was = MarkdownDocument.Parse(from, _mode);
        _text = now;
        _document = MarkdownDocument.Parse(now, _mode);
        Restyle(MarkdownDocument.ChangedRegion(was, _document));
        ContentChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// The text is now <paramref name="now"/>: parse it, restyle only what changed, tell the stack. With
    /// <paramref name="whole"/> the control does not hold <paramref name="now"/> yet: the whole note is set.
    /// </summary>
    private void Commit(string now, bool whole = false)
    {
        long started = Stopwatch.GetTimestamp();
        MarkdownDocument was = _document;
        _text = now;
        _document = MarkdownDocument.Parse(now, _mode);
        (int start, int length) region = MarkdownDocument.ChangedRegion(was, _document);
        if (whole)
        {
            SetWhole(_selection);
        }
        else
        {
            Restyle(region);
        }

        QueueTaskMarks();
        QueueCaretVisible();
        Trace.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Noto.Editor change chars={_text.Length} restyled={region.length} whole={whole || region.length >= WholeNote} ms={Stopwatch.GetElapsedTime(started).TotalMilliseconds:F2}"));
        ContentChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// The size, in characters, from which a change is made or restyled by setting the whole note again, styled in one
    /// call as loading does, instead of in place. Measured on a 98,866-character note (2,242 spans): loading it takes
    /// 190–220 ms, while restyling all of it span by span took 7.3 s and replacing it in place 6.5 s. Restyling stays
    /// cheaper below this size (2 K characters restyle in about 150 ms at the measured rate).
    /// </summary>
    private const int WholeNote = 2_048;

    /// <summary>Restyles <paramref name="region"/>, or the whole note when the region is large (<see cref="WholeNote"/>).</summary>
    private void Restyle((int Start, int Length) region)
    {
        if (region.Length >= WholeNote)
        {
            SetWhole(_selection);
            return;
        }

        Set(() => MarkdownStyling.Restyle(NoteEditor.Document, _document, region.Start, region.Start + region.Length, Palette()));
    }

    /// <summary>Sets the whole note, styled in one call (as <see cref="Load"/> does), then <paramref name="keep"/> as the selection.</summary>
    private void SetWhole(TextSelection keep) =>
        Set(() =>
        {
            NoteEditor.Document.SetText(TextSetOptions.FormatRtf, MarkdownStyling.Rtf(_document, Palette()));
            NoteEditor.Document.Selection.SetRange(keep.Start, keep.End);
        });

    /// <summary>
    /// A theme file's colours were set on the brushes (#269, ADR-023 §6): the RTF palette is a snapshot of them, so the
    /// editor restyles, the same path a Light/Dark switch takes.
    /// </summary>
    private void OnThemeColorsChanged(object? sender, EventArgs e) => RestyleAll();

    private void OnSpacingChanged(object? sender, EventArgs e) => RestyleAll();

    /// <summary>A theme switch, Show markup, or the note text's look (F13, #234): the whole note again, the selection kept.</summary>
    private void RestyleAll()
    {
        if (Note is null)
        {
            return;
        }

        // The surface first: hidden markup is drawn in it (NoteEditorHost.Surface), and a theme switch changes it.
        ApplySurface();
        // The note text's size, family, spacing and mode all arrive here, and the 10 lines of the editing card are lines
        // of that text (#326).
        ApplyHeight();
        _selection = CurrentSelection();
        Restyle((0, _text.Length));
        QueueTaskMarks();
    }

    // RichEdit's own scroller: a note longer than 10 lines scrolls in it, moved by the caret alone (#326, NoteEditorHost.Height.cs).
    private ScrollViewer? _scroller;

    /// <summary>
    /// How far the note has scrolled inside its card. RichEdit's client coordinates are the document's (measured: a line's
    /// rectangle is the same at every scroll offset), so a point on the card adds this and a rectangle shown on it
    /// subtracts it.
    /// </summary>
    private double ScrolledBy => _scroller?.VerticalOffset ?? 0;

    /// <summary>Finds RichEdit's own scroller, once its template is up, and has the overlays follow it.</summary>
    private void FollowScrollOf(DependencyObject parent)
    {
        if (_scroller is not null)
        {
            return;
        }

        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(parent, i);
            if (child is ScrollViewer scroller)
            {
                _scroller = scroller;
                HideOwnScrolling(scroller);
                QueueTaskMarks();
                QueueCaretVisible();
                scroller.ViewChanged += (_, e) =>
                {
                    FollowScroll();

                    // Scrolled past the band whose checkboxes are placed: the ones now near the view are placed.
                    if (!e.IsIntermediate && !_marksQueued && (ScrolledBy < _marksBand.Top || ScrolledBy + NoteEditor.ActualHeight > _marksBand.Bottom))
                    {
                        PlaceTaskMarks(null, EventArgs.Empty);
                    }
                };
                return;
            }

            FollowScrollOf(child);
            if (_scroller is not null)
            {
                return;
            }
        }
    }

    /// <summary>Moves the checkboxes and pictures, placed in the document's coordinates, with the text as it scrolls.</summary>
    private void FollowScroll()
    {
        double shift = -ScrolledBy;
        TaskMarksShift.Y = shift;
        ImageMarksShift.Y = shift;
    }

    // The part of the note, in its own coordinates, whose checkboxes are placed (PlaceTaskMarks).
    private (double Top, double Bottom) _marksBand = (double.NegativeInfinity, double.PositiveInfinity);

    /// <summary>The most tasks drawn as checkboxes; a note with more keeps its boxes as text (still clickable).</summary>
    private const int TaskMarkLimit = 300;

    private bool _marksQueued;

    /// <summary>Places the checkboxes once the layout that follows this change is done: positions are layout's.</summary>
    private void QueueTaskMarks()
    {
        if (_marksQueued)
        {
            return;
        }

        _marksQueued = true;
        NoteEditor.LayoutUpdated += PlaceTaskMarks;
    }

    /// <summary>
    /// A checkbox over each task's marker and box, from RichEdit's own character rectangles, so it sits exactly where
    /// the (invisible) source characters are. Checked or not is the parse's answer. With markup shown there are none:
    /// the source shows.
    /// </summary>
    private void PlaceTaskMarks(object? sender, object e)
    {
        // The layout is done: whether the note is longer than 10 lines is now known (#326).
        UpdateExpansion();

        NoteEditor.LayoutUpdated -= PlaceTaskMarks;
        _marksQueued = false;

        FollowScroll();
        TaskMarks.Children.Clear();
        PlaceImages();

        if (_showMarkup)
        {
            return;
        }

        PlaceShortcuts();

        var tasks = _document.Blocks.Where(b => b.Kind == MarkdownBlockKind.TaskItem).Take(TaskMarkLimit + 1).ToList();
        if (tasks.Count > TaskMarkLimit)
        {
            return;
        }

        // RichEdit measures from inside the control's border and padding (measured: 13 and 9 px off without them).
        var toMarks = NoteEditor.TransformToVisual(EditorRoot);
        double left = NoteEditor.BorderThickness.Left + NoteEditor.Padding.Left;
        double top = NoteEditor.BorderThickness.Top + NoteEditor.Padding.Top;

        // Only the tasks near the view: the view, and one view's height above and below it. Placing every task of a note
        // on every keystroke cost about 0.25 ms a task: 51 ms a key in a note of 160 tasks, against 21 ms in one of
        // none (the performance and stability slice). A note no taller than its card is all in view.
        double view = NoteEditor.ActualHeight;
        _marksBand = view > 0 ? (ScrolledBy - view, ScrolledBy + (2 * view)) : (double.NegativeInfinity, double.PositiveInfinity);
        int from = view > 0 ? NoteEditor.Document.GetRangeFromPoint(new Windows.Foundation.Point(0, Math.Max(0, _marksBand.Top)), PointOptions.ClientCoordinates).StartPosition : 0;
        int to = view > 0 ? NoteEditor.Document.GetRangeFromPoint(new Windows.Foundation.Point(NoteEditor.ActualWidth, _marksBand.Bottom), PointOptions.ClientCoordinates).EndPosition : _text.Length;

        double after = NoteSpacing.SpaceAfter(FontSize);

        foreach (MarkdownBlock task in tasks.Where(t => t.End >= from && t.Start <= to))
        {
            MarkdownSpan marker = task.Spans.First(s => s.Kind == MarkdownSpanKind.ListMarker);
            MarkdownSpan box = task.Spans.First(s => s.Kind == MarkdownSpanKind.TaskBox);
            NoteEditor.Document.GetRange(marker.Start, box.End).GetRect(PointOptions.ClientCoordinates, out Windows.Foundation.Rect rect, out _);

            if (rect.Height <= 0)
            {
                continue;
            }

            // Sized and centred on the line's text, not the paragraph spacing below it (#234).
            rect.Height = TextHeight(rect, task.End, after);
            double size = Math.Round(rect.Height * 0.8);
            var mark = new FontIcon
            {
                Glyph = ((char)(task.IsChecked ? 0xE73A : 0xE739)).ToString(), // Segoe Fluent Icons: CheckboxComposite, Checkbox
                FontSize = size,
                Foreground = NoteEditor.TaskBrush ?? NoteEditor.Foreground,
            };
            Windows.Foundation.Point at = toMarks.TransformPoint(new Windows.Foundation.Point(rect.X + left, rect.Y + top));
            Canvas.SetLeft(mark, at.X);
            Canvas.SetTop(mark, at.Y + ((rect.Height - size) / 2));
            TaskMarks.Children.Add(mark);
        }
    }

    /// <summary>
    /// The height of the line <paramref name="rect"/> (RichEdit's, of characters on one line) is on, without the
    /// paragraph spacing <paramref name="after"/> below it (#234): a paragraph's last line's rectangle takes that space in
    /// (measured for images), so a mark centred on the whole of it would sit low. <paramref name="paragraphEnd"/> is
    /// where the paragraph's text ends. With no spacing there is nothing to look up.
    /// </summary>
    private double TextHeight(Windows.Foundation.Rect rect, int paragraphEnd, double after)
    {
        if (after <= 0 || paragraphEnd <= 0)
        {
            return rect.Height;
        }

        NoteEditor.Document.GetRange(paragraphEnd - 1, paragraphEnd).GetRect(PointOptions.ClientCoordinates, out Windows.Foundation.Rect last, out _);
        return Math.Abs(last.Bottom - rect.Bottom) < 0.5 ? Math.Max(0, rect.Height - after) : rect.Height;
    }

    /// <summary>Changes the document as Noto, never read back as a user edit.</summary>
    private void Set(Action change)
    {
        bool outer = _applying;
        _applying = true;

        try
        {
            change();
        }
        finally
        {
            _applying = outer;
        }
    }

    /// <summary>Whether Ctrl+V puts code in a fenced code block (the setting <c>editor.paste-code-block</c>, D39, #187); set by the app.</summary>
    internal static bool PastesCodeBlock { get; set; }

    /// <summary>
    /// Whether checking a task moves it to the bottom of its list, and unchecking moves it back (the setting
    /// <c>editor.checked-tasks-to-bottom</c>, D23, #244); set by the app. Ctrl+., the Format menu and a click on a box
    /// all follow it.
    /// </summary>
    internal static bool MovesCheckedTasks { get; set; }

    /// <summary>Pastes the clipboard as Ctrl+V does (F18, #157: a new note from the clipboard is a new note and this paste).</summary>
    internal void PasteClipboard() => PasteAsync(formatted: true);

    /// <summary>RichEdit never pastes itself: Ctrl+V and the context menu's Paste are a formatted paste.</summary>
    private void OnPaste(object sender, TextControlPasteEventArgs e)
    {
        e.Handled = true;
        PasteAsync(formatted: true);
    }

    /// <summary>
    /// Pastes the clipboard through the same edit path: one undo step. Formatted (Ctrl+V), HTML from a browser or an
    /// office app arrives as Markdown (HtmlToMarkdown); otherwise, and always for Ctrl+Shift+V, as plain text.
    /// </summary>
    private async void PasteAsync(bool formatted, DataPackageView? from = null)
    {
        // Code and plain text take the clipboard's text as it is (#195): no HTML turned into Markdown, no links or pictures.
        bool asMarkdown = _mode == NoteMode.Markdown;
        formatted &= asMarkdown;
        string? html = null;
        string? plain = null;
        IReadOnlyList<string> paths = [];
        RandomAccessStreamReference? picture = null;

        try
        {
            // The clipboard, or what a drop carried (#31): text dragged from another app is pasted where it lands.
            DataPackageView clipboard = from ?? Clipboard.GetContent();

            // Files and folders copied in Explorer become links to them (D34): each item's own full path.
            if (asMarkdown && clipboard.Contains(StandardDataFormats.StorageItems))
            {
                paths = [.. (await clipboard.GetStorageItemsAsync()).Select(i => i.Path).Where(Path.IsPathFullyQualified)];
            }

            if (formatted && clipboard.Contains(StandardDataFormats.Html))
            {
                string markdown = HtmlToMarkdown.Convert(HtmlFormatHelper.GetStaticFragment(await clipboard.GetHtmlFormatAsync()));
                html = markdown.Length > 0 ? markdown : null;
            }

            if (clipboard.Contains(StandardDataFormats.Text))
            {
                plain = Normalize(await clipboard.GetTextAsync());
            }

            // A picture alone (a screenshot, an image copied from a browser or an editor); with text, the text wins.
            if (asMarkdown && paths.Count == 0 && plain is null && html is null && clipboard.Contains(StandardDataFormats.Bitmap))
            {
                picture = await clipboard.GetBitmapAsync();
            }
        }
        catch (COMException)
        {
            // Another app holds the clipboard open: the paste does nothing, as in any other Windows editor.
            return;
        }

        if (picture is not null)
        {
            await AddPicture(picture);
            return;
        }

        // Read after the clipboard: a keystroke during the wait has moved the text and the caret.
        Flush();
        TextSelection at = _selection;

        // In order: copied files, images kept and shown, the rest as links; a web address over a selection links it
        // (D53), whatever HTML came with it; code in a fenced block when Settings asks (D39, #187), unless the HTML
        // brought one of its own (an editor's copy carries HTML without one); then formatted HTML as Markdown, or the
        // plain text, exactly as it was copied: nothing adds spaces around it (D41).
        if (paths.Count > 0)
        {
            AddFiles(paths);
            return;
        }

        TextEdit? edit = plain is not null && asMarkdown ? MarkdownCommands.LinkSelection(_text, at, plain) : null;

        if (edit is null && formatted && PastesCodeBlock && plain is not null)
        {
            edit = PastedCode.Fence(_text, at, plain, html);
        }

        if (edit is null && (html ?? plain) is { } pasted)
        {
            edit = new TextEdit(at.Start, at.Length, pasted, TextSelection.Caret(at.Start + pasted.Length));
        }

        if (edit is { } paste)
        {
            Apply(paste, record: true);
        }
    }

    /// <summary>
    /// The editor's own keys, before the control: leaving (ADR-016 §5), undo and redo, the formatting chords
    /// (implementation plan §10), Enter in a list, a soft break that stays a plain line break, and Tab, which moves
    /// focus (the P1 accessibility contract) unless it nests a list item.
    /// </summary>
    private void OnPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        bool ctrl = IsDown(VirtualKey.Control);
        bool shift = IsDown(VirtualKey.Shift);
        bool alt = IsDown(VirtualKey.Menu);

        // Alt+Shift+Up/Down leave too (#202): Narrator takes every Ctrl+Alt+arrow for its tables, and has no Alt+Shift
        // command. Ctrl+Alt+Shift+Up/Down never get here: the stack takes them first, to move the card (G17, G18).
        EditorLeave? leave = e.Key switch
        {
            VirtualKey.Escape => EditorLeave.Escape,
            VirtualKey.Up when alt && (ctrl || shift) => EditorLeave.Previous,
            VirtualKey.Down when alt && (ctrl || shift) => EditorLeave.Next,
            _ => null,
        };

        if (leave is { } request)
        {
            e.Handled = true;
            LeaveRequested?.Invoke(this, request);
            return;
        }

        // Space previews a picture (D35, G44, #268), but only on one: the picture selected alone, as Ctrl+C copies it, or
        // the caret inside its hidden markup (NotePictures.At). Anywhere else, with any modifier, or while an IME is
        // composing, Space is typed as always: typing is never taken.
        if (e.Key == VirtualKey.Space && !ctrl && !alt && !shift && _composingFrom is null)
        {
            Flush();
            if (NotePictures.At(_document, _selection.Start, _selection.End) is { } pictures)
            {
                e.Handled = true;
                PictureRequested?.Invoke(this, pictures);
            }

            return;
        }

        // Alt+Up/Down move the selected lines (G38, G39); with Ctrl or Shift they leave for another card (above).
        if (alt && !ctrl && e.Key is VirtualKey.Up or VirtualKey.Down)
        {
            e.Handled = true;
            Flush();
            Func<string, TextSelection, TextEdit?> move = e.Key == VirtualKey.Up ? MarkdownCommands.MoveLinesUp : MarkdownCommands.MoveLinesDown;
            if (move(_text, _selection) is { } moved)
            {
                Apply(moved, record: true);
            }

            return;
        }

        if (ctrl && shift && !alt && e.Key == VirtualKey.V)
        {
            e.Handled = true;
            PasteAsync(formatted: false);
            return;
        }

        // Ctrl+Alt is AltGr on many layouts: it types characters, so it is never a formatting chord.
        if (ctrl && !alt && Chord(e.Key, shift) is { } command)
        {
            e.Handled = true;
            _ = Run(command);
            return;
        }

        // Ctrl+Enter opens the link at the caret (ADR-019 §2): the keyboard's way to what Ctrl+Click does.
        if (e.Key == VirtualKey.Enter && ctrl && !alt && !shift)
        {
            Flush();
            if (LinkTarget.At(_document, _selection.Active) is { } destination)
            {
                e.Handled = true;
                LinkOpenRequested?.Invoke(this, destination);
            }

            return;
        }

        if (e.Key == VirtualKey.Enter && !ctrl && !alt)
        {
            Flush();
            // Only Markdown has lists to continue (#195); in Code and plain text Enter is a line break, RichEdit's own.
            TextEdit? edit = shift || _mode != NoteMode.Markdown ? null : MarkdownCommands.ContinueList(_text, _selection);
            edit ??= shift ? new TextEdit(_selection.Start, _selection.Length, "\n", TextSelection.Caret(_selection.Start + 1)) : null;

            if (edit is { } enter)
            {
                e.Handled = true;
                Apply(enter, record: true);
            }

            return;
        }

        if (e.Key == VirtualKey.Tab && !ctrl && !alt)
        {
            // In a list Tab nests and Shift+Tab un-nests (G36, G37); anywhere else it moves focus.
            // In Code, Tab types an indent (#195) and Shift+Tab still moves focus back: the keyboard's way out, with Escape.
            // Plain text has no lists, so Tab moves focus there.
            e.Handled = true;
            Flush();
            Func<string, TextSelection, TextEdit?> shiftItems = shift ? MarkdownCommands.OutdentListItems : MarkdownCommands.IndentListItems;
            if (_mode != NoteMode.Markdown)
            {
                shiftItems = _mode == NoteMode.Code && !shift ? NoteModes.IndentCode : static (_, _) => null;
            }

            if (shiftItems(_text, _selection) is { } indented)
            {
                Apply(indented, record: true);
                return;
            }

            _ = FocusManager.TryMoveFocus(shift ? FocusNavigationDirection.Previous : FocusNavigationDirection.Next, new FindNextElementOptions { SearchRoot = XamlRoot?.Content });
        }
    }

    /// <summary>
    /// A click on a task's box checks or unchecks that task, as the box invites. Hit-tested by character, so a click
    /// on the task's text only places the caret; a drag that selects is never a click.
    /// </summary>
    private void OnPointerReleased(object sender, PointerRoutedEventArgs e)
    {
        // The selection the pointer made is complete: the toolbar shows on it (F8, #151).
        _selecting = false;
        if (e.GetCurrentPoint(NoteEditor).Properties.PointerUpdateKind != Microsoft.UI.Input.PointerUpdateKind.LeftButtonReleased)
        {
            return;
        }

        Flush();
        if (!_selection.IsCaret)
        {
            ShowToolbar();
            return;
        }

        // RichEdit's client coordinates start inside the control's border and padding, and are the document's.
        var point = e.GetCurrentPoint(NoteEditor).Position;
        point = new Windows.Foundation.Point(
            point.X - NoteEditor.BorderThickness.Left - NoteEditor.Padding.Left,
            point.Y - NoteEditor.BorderThickness.Top - NoteEditor.Padding.Top + ScrolledBy);
        int at = NoteEditor.Document.GetRangeFromPoint(point, PointOptions.ClientCoordinates).StartPosition;

        // Ctrl+Click on a link opens it (ADR-019 §2); a plain click only places the caret.
        if (IsDown(VirtualKey.Control) && LinkTarget.At(_document, at) is { } destination)
        {
            LinkOpenRequested?.Invoke(this, destination);
            return;
        }

        MarkdownBlock? task = _document.Blocks.FirstOrDefault(b => b.Kind == MarkdownBlockKind.TaskItem && b.Start <= at && at <= b.End);

        // The drawn checkbox covers the marker and the box: a click anywhere on it is a caret inside or at either end.
        if (task is null)
        {
            return;
        }

        MarkdownSpan box = task.Spans.First(s => s.Kind == MarkdownSpanKind.TaskBox);
        int from = task.Spans.Where(s => s.Kind == MarkdownSpanKind.ListMarker).Select(s => s.Start).DefaultIfEmpty(box.Start).First();

        if (at >= from && at <= box.End && MarkdownCommands.ToggleTaskAt(_text, box.Start, _selection, MovesCheckedTasks) is { } toggled)
        {
            Apply(toggled, record: true);
        }
    }

    /// <summary>
    /// The editor's chord map (implementation plan §10; Ctrl+E and Ctrl+K for code and link). Ctrl+] and Ctrl+[ (G36,
    /// G37, #194) are the keys with the US layout's brackets, VK_OEM_6 and VK_OEM_4, as Ctrl+. is VK_OEM_PERIOD; where a
    /// layout types its brackets with AltGr, that is Ctrl+Alt and never a chord here. They shift list items as Tab and
    /// Shift+Tab do and are no-ops elsewhere: indented plain text would be a code block to Markdown. Ctrl+Shift+P is
    /// insert picture (G35, D29), which the parity doc gives the chord over pin note (G26). Ctrl+\ is clear formatting
    /// (D21, #235), as in Google Docs: the US layout's backslash key, VK_OEM_5. Ctrl+Space, other editors' choice, is
    /// left to the CJK input methods, which turn on and off with it (implementation plan §10.3).
    /// </summary>
    private static EditorCommand? Chord(VirtualKey key, bool shift) => (key, shift) switch
    {
        (VirtualKey.Z, false) => EditorCommand.Undo,
        (VirtualKey.Y, false) or (VirtualKey.Z, true) => EditorCommand.Redo,
        (VirtualKey.B, false) => EditorCommand.Bold,
        (VirtualKey.I, false) => EditorCommand.Italic,
        (VirtualKey.U, false) => EditorCommand.Underline,
        (VirtualKey.E, true) => EditorCommand.Strikethrough,
        (VirtualKey.E, false) => EditorCommand.Code,
        (VirtualKey.K, false) => EditorCommand.Link,
        ((VirtualKey)0xDC, false) => EditorCommand.ClearFormatting,
        (VirtualKey.H, true) => EditorCommand.Heading,
        (VirtualKey.L, false) => EditorCommand.Bullets,
        (VirtualKey.L, true) => EditorCommand.Numbers,
        (VirtualKey.T, false) => EditorCommand.Tasks,
        (VirtualKey.T, true) => EditorCommand.ClearCheckedTasks,
        ((VirtualKey)0xBE, false) => EditorCommand.TaskDone,
        ((VirtualKey)0xDD, false) => EditorCommand.Indent,
        ((VirtualKey)0xDB, false) => EditorCommand.Outdent,
        (VirtualKey.P, true) => EditorCommand.Picture,
        (VirtualKey.R, true) => EditorCommand.ShowMarkup,
        _ => null,
    };

    private TextSelection CurrentSelection()
    {
        ITextSelection selection = NoteEditor.Document.Selection;
        int start = selection.StartPosition;
        int end = Math.Min(selection.EndPosition, _text.Length);
        start = Math.Min(start, end);
        return selection.Options.HasFlag(SelectionOptions.StartActive) ? new TextSelection(end, start) : new TextSelection(start, end);
    }

    /// <summary>The theme's colours and the design system's type, for this host's theme now.</summary>
    private EditorPalette Palette() => new(
        Text: ColorOf(NoteEditor.Foreground),
        Markup: ColorOf(NoteEditor.MarkupBrush),
        Link: ColorOf(NoteEditor.LinkBrush),
        Quote: ColorOf(NoteEditor.QuoteBrush),
        CodeSurface: ColorOf(NoteEditor.CodeSurfaceBrush),
        Surface: ColorOf(NoteEditor.Background),
        Mark: ColorOf(NoteEditor.MarkBrush),
        MarkText: ColorOf(NoteEditor.MarkTextBrush),
        BodyFont: _mode == NoteMode.Code ? CodeFont : FontFamily.Source.Split(',')[0].Trim(),
        CodeFont: CodeFont,
        BodySize: FontSize,
        Heading1Size: Scaled("FontSizeHeading"),
        Heading2Size: Scaled("FontSizeHeading2"),
        Heading3Size: Scaled("FontSizeHeading3"),
        ShowMarkup: _showMarkup,
        LineHeight: NoteSpacing.LineMultiple,
        SpaceAfter: NoteSpacing.SpaceAfter(FontSize),
        SpacesHeadings: NoteSpacing.SpacesHeadings);

    private static Windows.UI.Color ColorOf(Brush? brush) => brush is SolidColorBrush solid ? solid.Color : Colors.Transparent;

    /// <summary>
    /// A heading step at this host's size (F13, #154): the design system's heading over its body size, so a larger note
    /// text keeps its headings a step above it.
    /// </summary>
    private double Scaled(string heading) =>
        Math.Round(FontSize * (double)Application.Current.Resources[heading] / (double)Application.Current.Resources["FontSizeBody"]);

    /// <summary>
    /// The window's chords the edit control would keep: Ctrl+, (Settings), Ctrl+F (Search), and the text size's Ctrl+=,
    /// Ctrl++ (Ctrl+Shift+=) and Ctrl+-, on the number row or the keypad (F13, G41, G42).
    /// </summary>
    private static bool HandedOn(VirtualKey key, VirtualKeyModifiers modifiers) =>
        (modifiers == VirtualKeyModifiers.Control && key is (VirtualKey)0xBC or VirtualKey.F or (VirtualKey)0xBB or (VirtualKey)0xBD or VirtualKey.Add or VirtualKey.Subtract)
        || (modifiers == (VirtualKeyModifiers.Control | VirtualKeyModifiers.Shift) && key == (VirtualKey)0xBB);

    /// <summary>
    /// Code's font (#195; code spans and blocks too): RTF and TOM name one font, so not the token's list but its first
    /// family that is there, Cascadia Mono, which Windows 11 ships, else Consolas, which every Windows since Vista has.
    /// </summary>
    // ponytail: the shipped file is the test, so a Cascadia Mono installed per user reads as absent and gets Consolas,
    // still monospace; read the font collection if that ever matters.
    private static readonly string CodeFont =
        File.Exists(Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "CascadiaMono.ttf")) ? "Cascadia Mono" : "Consolas";

    /// <summary>CRLF and lone CR become LF: one character per break, as the control stores them (ADR-017 §1).</summary>
    private static string Normalize(string text) => text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');

    private static bool IsDown(VirtualKey key) =>
        InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(CoreVirtualKeyStates.Down);
}
