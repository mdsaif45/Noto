using Microsoft.UI.Dispatching;
using Microsoft.UI.Input;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Noto.Core.Notes;
using Noto.Core.Workspace;

namespace Noto;

/// <summary>
/// The editing card's height (#326, ADR-016 §2): at most 10 lines of the note's own font and spacing, or the note at its
/// full length when expanded. Beyond 10 lines the editor's own scroller is moved by the caret only: it has no bar and no
/// user scrolling, and a wheel, touch or pen over the note moves the page.
/// </summary>
public sealed partial class NoteEditorHost
{
    /// <summary>What a wheel notch moves the page when the editor hands it on (see <see cref="OnPointerWheel"/>): about three lines.</summary>
    private const double WheelStep = 48.0 / 120.0;

    private bool _expanded;
    private bool _canExpand;

    /// <summary>One line of the note text as the editor lays it out now (<see cref="NoteText.EffectiveLineHeight"/>); 0 until measured.</summary>
    private double _lineHeight;

    private bool _caretQueued;

    /// <summary>
    /// Whether the note is shown at its full length (the card grows with it) rather than in 10 lines. The editing
    /// session's, never stored: <see cref="Load"/> starts a note collapsed, and the card, which outlives its editor
    /// when its container is recycled, sets it again.
    /// </summary>
    internal bool Expanded
    {
        get => _expanded;
        set
        {
            if (_expanded == value)
            {
                return;
            }

            _expanded = value;
            ApplyHeight();
            ExpansionChanged?.Invoke(this, EventArgs.Empty);
            QueueCaretVisible();
        }
    }

    /// <summary>Whether the note is longer than 10 lines, so there is something to expand (or, when expanded, to collapse).</summary>
    internal bool CanExpand => _canExpand;

    /// <summary><see cref="Expanded"/> or <see cref="CanExpand"/> changed.</summary>
    internal event EventHandler? ExpansionChanged;

    /// <summary>
    /// The editor's cap: the 10 lines of the note text now, or none when expanded. Set again when the text's size, font,
    /// line height or paragraph spacing change, and measured after layout whether the note overflows it.
    /// </summary>
    private void ApplyHeight()
    {
        _lineHeight = MeasureLineHeight();
        MaxHeight = NoteText.EditHeight(NoteText.CollapsedLines, _lineHeight, _expanded);
        QueueTaskMarks();
    }

    /// <summary>
    /// A line of the note text, from the same settings the text is styled with (<see cref="NoteSpacing"/>, the size and
    /// family). Normal keeps the font's own line height, which only the font can say: a probe measures it.
    /// </summary>
    private double MeasureLineHeight()
    {
        double own = 0;
        if (NoteSpacing.LineMultiple <= 0)
        {
            var probe = new TextBlock { Text = "Ag", FontFamily = _mode == NoteMode.Code ? new FontFamily(CodeFont) : FontFamily, FontSize = FontSize };
            probe.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
            own = probe.DesiredSize.Height;
        }

        return NoteText.EffectiveLineHeight(NoteSpacing.LineHeight, NoteSpacing.Paragraphs, FontSize, own);
    }

    /// <summary>
    /// Whether the note is longer than its 10 lines, read after layout from RichEdit's own extent: the button shows only
    /// then. A note that has become short while expanded is collapsed, so the state never outlives its button.
    /// </summary>
    private void UpdateExpansion()
    {
        // Not laid out yet: no answer, and no change.
        if (_scroller is not { ViewportHeight: > 0, ExtentHeight: > 0 } scroller || Note is null)
        {
            return;
        }

        double collapsed = NoteText.EditHeight(NoteText.CollapsedLines, _lineHeight, expanded: false);
        bool overflows = NoteText.Overflows(scroller.ExtentHeight, collapsed, _lineHeight);

        if (!overflows && _expanded)
        {
            _expanded = false;
            ApplyHeight();
            _canExpand = false;
            ExpansionChanged?.Invoke(this, EventArgs.Empty);
            return;
        }

        if (overflows != _canExpand)
        {
            _canExpand = overflows;
            ExpansionChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>
    /// The note has no scroll bar and no scrolling of its own under the user's hand (#326): the page is the only thing
    /// that scrolls. The scroller is still moved by the caret, here (<see cref="KeepCaretVisible"/>).
    /// </summary>
    private static void HideOwnScrolling(ScrollViewer scroller)
    {
        scroller.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;
        scroller.VerticalScrollMode = ScrollMode.Disabled;
    }

    /// <summary>Brings the caret into view once the layout that follows has settled: it moves nothing the user can see move.</summary>
    private void QueueCaretVisible()
    {
        if (_caretQueued)
        {
            return;
        }

        _caretQueued = true;
        if (!DispatcherQueue.TryEnqueueGuarded(DispatcherQueuePriority.Low, () =>
            {
                _caretQueued = false;
                KeepCaretVisible();
            }))
        {
            _caretQueued = false;
        }
    }

    /// <summary>
    /// Scrolls the note inside its card so the caret's line is in view (collapsed: the text beyond 10 lines is reached
    /// only this way), and, expanded, asks the page to show it. Done here as well as by RichEdit's own caret following,
    /// which a scroller with no scrolling of its own may not do. A scroll mode that is off is turned on for the move and
    /// off again when the queue is idle.
    /// </summary>
    private void KeepCaretVisible()
    {
        if (Note is null || _applying || _scroller is not { ViewportHeight: > 0 } scroller)
        {
            return;
        }

        int active = Math.Clamp(_selection.Active, 0, _text.Length);
        NoteEditor.Document.GetRange(active, active).GetRect(PointOptions.ClientCoordinates, out Windows.Foundation.Rect caret, out _);
        if (caret.Height <= 0)
        {
            return;
        }

        // RichEdit's client coordinates are the document's (ScrolledBy).
        double offset = scroller.VerticalOffset;
        double target = caret.Top < offset ? caret.Top : caret.Bottom > offset + scroller.ViewportHeight ? caret.Bottom - scroller.ViewportHeight : offset;

        if (Math.Abs(target - offset) >= 0.5)
        {
            scroller.VerticalScrollMode = ScrollMode.Enabled;
            _ = scroller.ChangeView(null, Math.Max(0, target), null, disableAnimation: true);
            _ = DispatcherQueue.TryEnqueueGuarded(DispatcherQueuePriority.Low, () => HideOwnScrolling(scroller));
        }
        else if (_expanded)
        {
            // Nothing scrolls inside the card now: the page follows the caret instead.
            NoteEditor.StartBringIntoView(new BringIntoViewOptions
            {
                TargetRect = new Windows.Foundation.Rect(caret.X, caret.Y - offset, Math.Max(1, caret.Width), Math.Max(1, caret.Height)),
            });
        }
    }

    /// <summary>
    /// The wheel over the note scrolls the page, never the note (#326). With the editor's scroller not scrolling for the
    /// user, the event is not handled and reaches the stack on its own; if something handled it anyway it is passed on
    /// here, so the wheel never stops at a note.
    /// </summary>
    private void OnPointerWheel(object sender, PointerRoutedEventArgs e)
    {
        if (!e.Handled || PageScroller() is not { } page)
        {
            return;
        }

        PointerPointProperties properties = e.GetCurrentPoint(NoteEditor).Properties;
        if (properties.IsHorizontalMouseWheel)
        {
            return;
        }

        _ = page.ChangeView(null, Math.Max(0, page.VerticalOffset - (properties.MouseWheelDelta * WheelStep)), null, disableAnimation: true);
    }

    /// <summary>The nearest scroller above the note: the stack's.</summary>
    private ScrollViewer? PageScroller()
    {
        for (DependencyObject? parent = VisualTreeHelper.GetParent(this); parent is not null; parent = VisualTreeHelper.GetParent(parent))
        {
            if (parent is ScrollViewer page)
            {
                return page;
            }
        }

        return null;
    }
}
