using Microsoft.UI.Xaml;
using Noto.Core.Commands;
using Noto.Core.Notes;
using Noto.Core.Storage;

namespace Noto;

/// <summary>
/// Undo after a note goes to the Recycle Bin (ADR-016 §7): offered at the foot of the notes for a few seconds, in the New
/// note button's place. The note is in the bin whether or not it is taken.
/// </summary>
public sealed partial class MainWindow
{
    // The note the toast offers to bring back; none while it is not shown.
    private NoteId? _deletedNote;

    private void OfferUndo(NoteId note)
    {
        _deletedNote = note;
        NoteToast.Open();
    }

    private void OnNoteToastOpenChanged(object? sender, EventArgs e)
    {
        if (!NoteToast.IsOpen)
        {
            _deletedNote = null;
        }

        RefreshHeaders();
    }

    /// <summary>The note is back where it was, selected and focused. A card being edited is saved first, as before any other change to the stack.</summary>
    private void OnUndoDeleteClick(object sender, RoutedEventArgs e)
    {
        if (_deletedNote is not { } note || !TryEndEdit())
        {
            return;
        }

        try
        {
            CommandResult result = _stack.Undelete(note);
            NoteToast.Close();

            if (!result.IsSuccess)
            {
                ShowNoteNotice(DescribeNote(result.Failure!));
                MoveFocusToNotes();
                return;
            }

            CloseSearch(restoreFocus: false);
            _selectedNoteId = note.Value;
            ShowCards(_stack.Notes);
            HideNoteNotice();
            ApplyNoteState();
            Announce("Note restored");
            FocusNoteRow(note.Value);
        }
        catch (StorageException ex)
        {
            ShowNoteNotice(FailureNotice.Could("restore the note", ex));
        }
    }
}
