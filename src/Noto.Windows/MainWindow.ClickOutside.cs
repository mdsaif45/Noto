using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace Noto;

/// <summary>
/// A press in the drawer, outside the card being edited, saves and leaves editing (#325, ADR-016 section 2): the card
/// shows its read view, as it does for Escape, and a click on the empty stack, the header or the bottom bar is the way
/// the user expects to put a note down.
/// </summary>
public sealed partial class MainWindow
{
    /// <summary>
    /// On the root, handled events too: a button or the editor handles its own press, and a press must still count. The
    /// press, not the release (a tap): the click's own command (New note, Back) runs after it and may start another card.
    /// </summary>
    private void AttachClickOutside() =>
        WorkspaceRoot.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler(OnWorkspacePointerPressed), handledEventsToo: true);

    /// <summary>A left press (or a touch or pen contact) outside the editing card, inside the drawer, leaves editing.</summary>
    /// <remarks>
    /// <para>
    /// Mouse, touch and pen alike: a contact is a left press here. A touch that starts a pan can only start it on a card
    /// or the scroll bar (the empty space below the cards exists only when the stack is shorter than its view), and both
    /// are left alone.
    /// </para>
    /// <para>
    /// Only a press the drawer's own tree sees counts. A flyout or menu (the card's Format and Colour menus, its context
    /// menu, the editor's text menu) lives in its own popup tree, so a press in one never reaches this and a press that
    /// dismisses one is its own. Search results, the Recycle Bin and the welcome tour hide the stack, and the picture
    /// preview covers it: the card stays editing under them (<see cref="OpenSearch"/>).
    /// </para>
    /// </remarks>
    private void OnWorkspacePointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (_stack.Editing is not { } editing
            || NoteRoot.Visibility != Visibility.Visible
            || NoteList.Visibility != Visibility.Visible
            || PreviewSurface.Visibility == Visibility.Visible
            || !e.GetCurrentPoint(WorkspaceRoot).Properties.IsLeftButtonPressed
            || !IsOutsideCards(e.OriginalSource))
        {
            return;
        }

        // The existing leave: a failed save keeps the card editing, and the notice says why. Not LeaveEditor: it would
        // place the card in a sorted folder (#242) while the click is still going on, and the cards would move under the
        // pointer. The next read places it, as it does after a click on another card.
        if (!TryEndEdit())
        {
            return;
        }

        // The editor that held focus is gone. A button pressed takes focus itself, a moment later; a press on anything
        // that takes none (the title, a gap) leaves nothing focused, so the card's row takes it, as after Escape.
        string id = editing.Value;
        _ = DispatcherQueue.TryEnqueueGuarded(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
        {
            if (Content?.XamlRoot is { } root && FocusManager.GetFocusedElement(root) is FrameworkElement { IsLoaded: true })
            {
                return;
            }

            if (Notes.FirstOrDefault(n => n.Id == id) is { } card && NoteList.ContainerFromItem(card) is ListViewItem row)
            {
                _ = row.Focus(FocusState.Programmatic);
            }
        });
    }

    /// <summary>
    /// Whether a press landed in the drawer and on no card or scroll bar. A card is left to its own click: the editing
    /// card's press is the editor's, its bar's and its pill's, and another card's click edits that card (saving this
    /// one first), which a collapse on the press would only move under the pointer. The scroll bar scrolls.
    /// </summary>
    private bool IsOutsideCards(object? source)
    {
        for (var node = source as DependencyObject; node is not null; node = VisualTreeHelper.GetParent(node))
        {
            if (node is ScrollBar or ListViewItem { Content: NoteCard })
            {
                return false;
            }

            if (ReferenceEquals(node, WorkspaceRoot))
            {
                return true;
            }
        }

        return false;
    }
}
