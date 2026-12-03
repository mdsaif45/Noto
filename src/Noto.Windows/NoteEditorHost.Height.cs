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
/// full length when expanded. Beyond 10 lines the note scrolls inside its card (#340): the wheel moves it, as do touch, pen
/// and the caret; its scroll bar is hidden. At the end of the note the wheel goes on to the page.
/// </summary>
public sealed partial class NoteEditorHost
{
    /// <summary>What a wheel notch moves the page when the note cannot move (see <see cref="OnPointerWheel"/>): about three lines.</summary>
    private const double WheelStep = 48.0 / 120.0;

    private bool _expanded;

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

    /// <summary><see cref="Expanded"/> changed. The button is always there, so nothing else about it changes.</summary>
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

    /// <summary>A line of the note text, from the same settings the text is styled with (<see cref="NoteSpacing.EffectiveLine"/>).</summary>
    private double MeasureLineHeight() =>
        NoteSpacing.EffectiveLine(_mode == NoteMode.Code ? new FontFamily(CodeFont) : FontFamily, FontSize);

    /// <summary>
    /// The note's own scroller: no scroll bar, but it scrolls (#340). Its mode stays Enabled, because a scroller that is
    /// Disabled does not take <see cref="ScrollViewer.ChangeView"/>, which the wheel and the caret move it with. Set on the
    /// scroller itself as well as by the style, once its template is up.
    /// </summary>
    private static void ConfigureScroller(ScrollViewer scroller)
    {
        scroller.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;
        scroller.VerticalScrollMode = ScrollMode.Enabled;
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
    /// only this way), and, expanded, asks the page to show it. Done here as well as by RichEdit's own caret following.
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
            _ = scroller.ChangeView(null, Math.Max(0, target), null, disableAnimation: true);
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
    /// The wheel over the note scrolls the note when it can move that way, about three lines a notch, and the page when it
    /// cannot (it fits its card, or is at that end), so the wheel never stops at a note (#340). Either way the event is
    /// marked handled, so the framework scrolls nothing a second time. Seen on the scroller's content, below the scroller
    /// itself in the bubbling order (<see cref="WheelSurface"/>), so it runs before the scroller's own wheel handling, which
    /// a handled event does not get. A horizontal wheel and Ctrl+wheel are left alone.
    /// </summary>
    private void OnPointerWheel(object sender, PointerRoutedEventArgs e)
    {
        PointerPointProperties properties = e.GetCurrentPoint(NoteEditor).Properties;
        if (e.Handled || properties.IsHorizontalMouseWheel || e.KeyModifiers.HasFlag(Windows.System.VirtualKeyModifiers.Control))
        {
            return;
        }

        if (_scroller is { } scroller
            && NoteText.WheelTarget(scroller.VerticalOffset, scroller.ScrollableHeight, properties.MouseWheelDelta, _lineHeight) is { } target)
        {
            _ = scroller.ChangeView(null, target, null, disableAnimation: true);
            e.Handled = true;
        }
        else if (PageScroller() is { } page)
        {
            _ = page.ChangeView(null, Math.Max(0, page.VerticalOffset - (properties.MouseWheelDelta * WheelStep)), null, disableAnimation: true);
            e.Handled = true;
        }
    }

    /// <summary>
    /// The element the wheel is taken on: the editor's scroll content presenter, inside the scroller, found after the
    /// scroller's template is applied; the scroller itself if it has none (the wheel is then seen after the scroller's own
    /// handling, which is why it is not the first choice).
    /// </summary>
    private static UIElement WheelSurface(ScrollViewer scroller)
    {
        _ = scroller.ApplyTemplate();
        return (UIElement?)Find(scroller) ?? scroller;

        static ScrollContentPresenter? Find(DependencyObject parent)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(parent, i);
                if (child is ScrollContentPresenter presenter)
                {
                    return presenter;
                }

                if (Find(child) is { } found)
                {
                    return found;
                }
            }

            return null;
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
