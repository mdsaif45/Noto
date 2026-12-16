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
/// full length when expanded. Beyond 10 lines the note scrolls inside its card with no bar: by the caret, and by the mouse
/// wheel (<see cref="OnPointerWheel"/>) while it can scroll that way, then the wheel moves the page; touch and pen move the page.
/// </summary>
public sealed partial class NoteEditorHost
{
    /// <summary>
    /// Lines a wheel notch scrolls (Windows' default for "lines to scroll at a time"; the user's own setting is not read).
    /// The note scrolls in lines of the text, the page by the same notch in DIPs.
    /// </summary>
    private const int WheelLines = 3;

    /// <summary>A wheel notch's delta (WHEEL_DELTA).</summary>
    private const double WheelNotch = 120;

    /// <summary>What a wheel notch moves the page when the editor hands it on (see <see cref="OnPointerWheel"/>): about three lines.</summary>
    private const double WheelStep = 48.0 / WheelNotch;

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
    /// The note's scroller has no bar (#326: the page's is the only one) and takes no scrolling of its own under the
    /// user's hand: touch and pen pans go on to the page, and the wheel is decided by <see cref="OnPointerWheel"/>, so the
    /// framework's scroller never scrolls on its own what the host also moves. It is moved by the caret
    /// (<see cref="KeepCaretVisible"/>) and the wheel (<see cref="ScrollNoteTo"/>).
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
            ScrollNoteTo(scroller, target);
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

    /// <summary>Moves the note inside its card, with no animation. A scroll mode that is off is turned on for the move and off again when the queue is idle.</summary>
    private void ScrollNoteTo(ScrollViewer scroller, double offset)
    {
        scroller.VerticalScrollMode = ScrollMode.Enabled;
        _ = scroller.ChangeView(null, Math.Clamp(offset, 0, scroller.ScrollableHeight), null, disableAnimation: true);
        _ = DispatcherQueue.TryEnqueueGuarded(DispatcherQueuePriority.Low, () => HideOwnScrolling(scroller));
    }

    /// <summary>
    /// The wheel over the card being edited (#326): the note scrolls, bar-less, while it can scroll the way the wheel
    /// turned; at its top or bottom, or when it fits its 10 lines or is expanded (nothing to scroll), the page does
    /// (<see cref="NoteText.WheelTarget"/>). The PR's first version disabled the editor's scroller and passed every wheel
    /// to the page, so the note's own text could not be scrolled with the mouse. The scroller stays disabled: the
    /// framework's wheel handling is not relied on (whether it would chain at the ends, or double the host's move), so
    /// exactly one thing scrolls per notch.
    /// </summary>
    private void OnPointerWheel(object sender, PointerRoutedEventArgs e)
    {
        PointerPointProperties properties = e.GetCurrentPoint(NoteEditor).Properties;
        int delta = properties.MouseWheelDelta;
        if (properties.IsHorizontalMouseWheel || delta == 0 || e.KeyModifiers.HasFlag(Windows.System.VirtualKeyModifiers.Control))
        {
            return;
        }

        if (_scroller is { } scroller
            && NoteText.WheelTarget(NoteText.CanScroll(scroller.VerticalOffset, scroller.ScrollableHeight, delta), scroller.ScrollableHeight > 0) == WheelScrollTarget.Editor)
        {
            double line = _lineHeight > 0 ? _lineHeight : WheelStep * WheelNotch / WheelLines;
            ScrollNoteTo(scroller, scroller.VerticalOffset - (delta / WheelNotch * WheelLines * line));
            e.Handled = true;
            return;
        }

        // The page: unhandled it reaches the stack on its own; if something handled it anyway it is passed on here.
        if (e.Handled && PageScroller() is { } page)
        {
            _ = page.ChangeView(null, Math.Max(0, page.VerticalOffset - (delta * WheelStep)), null, disableAnimation: true);
        }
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
