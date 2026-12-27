using Noto.Core.Commands;
using Noto.Core.Folders;
using Noto.Core.Notes;
using Noto.Core.Ordering;
using Noto.UseCases.Commands;
using Noto.UseCases.Folders;
using Noto.UseCases.Notes;

namespace Noto.UseCases.Workspace;

/// <summary>
/// The note stack's session (ADR-016): the open folder's notes, the one card being edited, and its unsaved text.
/// </summary>
/// <remarks>
/// <para>
/// Plain and framework-free, so the rules that protect what the user typed are tested without a window: one card is
/// edited at a time; leaving it, editing another, creating or leaving the folder saves first; a save that fails keeps
/// the card editing with its text. The window owns only what is visual: cards, focus, notices.
/// </para>
/// <para>
/// Reads go through the query and every write through the dispatcher (ADR-010). A storage failure is thrown, as from
/// the handlers, for the window to report; a business failure is returned.
/// </para>
/// </remarks>
public sealed class NoteStackSession(ListNotesInFolderQuery list, CommandDispatcher commands, Func<int>? random = null)
{
    private readonly Func<int> _random = random ?? (() => System.Random.Shared.Next());

    private readonly ListNotesInFolderQuery _list = list ?? throw new ArgumentNullException(nameof(list));
    private readonly CommandDispatcher _commands = commands ?? throw new ArgumentNullException(nameof(commands));

    /// <summary>The folder whose notes are stacked; <see langword="null"/> when none is open.</summary>
    public FolderId? Folder { get; private set; }

    private List<Note> _notes = [];

    /// <summary>
    /// The open folder's notes as last read, in display order (O2, or the folder's <see cref="Sort"/>), with every save
    /// since applied. A save never moves a card: a sorted folder places an edited note when it is next read (#242).
    /// </summary>
    public IReadOnlyList<Note> Notes => _notes;

    /// <summary>How the open folder orders its notes (#242); <see cref="NoteSort.Manual"/> when none is open.</summary>
    public NoteSort Sort { get; private set; }

    /// <summary>Whether the user's own order is shown, so notes may be moved by hand (#242).</summary>
    public bool IsManual => Sort == NoteSort.Manual;

    /// <summary>The card being edited; <see langword="null"/> when none is.</summary>
    public NoteId? Editing { get; private set; }

    /// <summary>The editing card's text as the user has it now.</summary>
    public string Draft { get; private set; } = string.Empty;

    /// <summary>The editing card's text as stored.</summary>
    public string Baseline { get; private set; } = string.Empty;

    /// <summary>
    /// Whether the editing card holds text that is not stored. Typing and undoing it is clean; with no card editing,
    /// both texts are empty.
    /// </summary>
    public bool IsDirty => !string.Equals(Draft, Baseline, StringComparison.Ordinal);

    /// <summary>
    /// Opens <paramref name="folder"/>, ordered by its stored <paramref name="sort"/> (#242): nothing is edited until a
    /// card is chosen.
    /// </summary>
    public void Open(FolderId folder, NoteSort sort = NoteSort.Manual)
    {
        Folder = folder;
        Sort = sort;
        _notes = [];
        StopEditing();
    }

    /// <summary>Closes the folder. The caller has saved or discarded first (<see cref="EndEdit"/>).</summary>
    public void Close()
    {
        Folder = null;
        Sort = NoteSort.Manual;
        _notes = [];
        StopEditing();
    }

    /// <summary>Reads the open folder's notes. An editing card that is no longer there stops editing.</summary>
    public IReadOnlyList<Note> Read()
    {
        _notes = Folder is { } folder ? [.. NoteSorts.Apply(_list.Execute(folder), Sort)] : [];

        if (Editing is { } editing && IndexOf(editing) < 0)
        {
            StopEditing();
        }

        return Notes;
    }

    /// <summary>The editor's text changed. Text for a card that is no longer the editing one is ignored.</summary>
    public void UpdateDraft(NoteId note, string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        if (Editing == note)
        {
            Draft = text;
        }
    }

    /// <summary>Stores the draft if it differs from what is stored. The card keeps editing either way.</summary>
    public CommandResult Save()
    {
        if (!IsDirty || Editing is not { } editing)
        {
            return CommandResult.Success();
        }

        string text = Draft;
        CommandResult result = _commands.Dispatch(new UpdateNoteContent(editing, text));

        if (result.IsSuccess)
        {
            // What is stored now: editing this card again starts from it, not from the read before the save.
            Baseline = text;
            int index = IndexOf(editing);
            _notes[index] = _notes[index] with { Content = text };
        }

        return result;
    }

    /// <summary>
    /// Edits <paramref name="note"/>, saving the card being edited first; a failed save keeps that card. A folded card
    /// is unfolded first, and the unfold is stored (ADR-016 §2); a failed unfold edits nothing.
    /// </summary>
    public CommandResult BeginEdit(NoteId note)
    {
        if (Editing == note)
        {
            return CommandResult.Success();
        }

        int index = IndexOf(note);

        if (index < 0)
        {
            return CommandResult.Failed(CommandFailure.NotFound($"No note '{note}' in the open folder."));
        }

        CommandResult left = EndEdit();

        if (!left.IsSuccess)
        {
            return left;
        }

        if (Notes[index].IsFolded)
        {
            CommandResult unfolded = _commands.Dispatch(new UnfoldNote(note));

            if (!unfolded.IsSuccess)
            {
                return unfolded;
            }

            _notes[index] = _notes[index] with { IsFolded = false };
        }

        Editing = note;
        Baseline = Notes[index].Content;
        Draft = Baseline;
        return CommandResult.Success();
    }

    /// <summary>Stops editing, saving first; a failed save keeps the card editing with its text.</summary>
    public CommandResult EndEdit()
    {
        CommandResult saved = Save();

        if (saved.IsSuccess)
        {
            StopEditing();
        }

        return saved;
    }

    /// <summary>Stops editing without saving: for a note that is gone, or a close the user chose to discard.</summary>
    public void DiscardEdit() => StopEditing();

    /// <summary>
    /// Creates a note at <paramref name="placement"/> beside <paramref name="selected"/> (B5), in <paramref name="mode"/>
    /// (#195, D28) and the colour <paramref name="colorSetting"/> gives (#245, #341, J24: Random, none or a palette key,
    /// see <see cref="NewNoteColour"/>), and edits it, saving the card being edited first. Random avoids the colour of the
    /// folder's newest note, so two notes in a row differ. Empty, unless a <c>noto://</c> link gave it
    /// <paramref name="content"/> (#192).
    /// </summary>
    public CommandResult<NoteId> Create(NewNotePlacement placement, NoteId? selected, string content = "", NoteMode mode = NoteMode.Markdown, string colorSetting = NewNoteColour.None)
    {
        if (Folder is not { } folder)
        {
            return CommandResult.Failed<NoteId>(CommandFailure.InvalidState("No folder is open."));
        }

        CommandResult left = EndEdit();

        if (!left.IsSuccess)
        {
            return CommandResult.Failed<NoteId>(left.Failure!);
        }

        string? previous = _notes.MaxBy(note => note.CreatedAt)?.ColorKey;
        string? colorKey = NewNoteColour.Pick(colorSetting, previous, _random());

        CommandResult<NoteId> created = _commands.Dispatch(new CreateNote(folder, content, placement, selected, mode, colorKey));

        if (created.IsSuccess)
        {
            Read();
            _ = BeginEdit(created.Value);
        }

        return created;
    }

    /// <summary>
    /// Duplicates <paramref name="note"/> below it (B22, #232), saving and leaving the card being edited first, so the
    /// copy holds what the user sees; a failed save copies nothing. Nothing edits afterwards: the copy is a card.
    /// </summary>
    public CommandResult<NoteId> Duplicate(NoteId note)
    {
        CommandResult left = EndEdit();

        if (!left.IsSuccess)
        {
            return CommandResult.Failed<NoteId>(left.Failure!);
        }

        CommandResult<NoteId> copied = _commands.Dispatch(new DuplicateNote(note));

        if (copied.IsSuccess)
        {
            Read();
        }

        return copied;
    }

    /// <summary>
    /// Moves <paramref name="note"/> to the recycle bin (B7). If it was being edited, its unsaved text goes with it,
    /// unsaved: the read that follows no longer finds it (<see cref="Read"/>).
    /// </summary>
    public CommandResult Delete(NoteId note)
    {
        CommandResult result = _commands.Dispatch(new DeleteNote(note));

        if (result.IsSuccess)
        {
            Read();
        }

        return result;
    }

    /// <summary>Takes a delete back (ADR-016 §7): the note comes out of the recycle bin to where it was.</summary>
    public CommandResult Undelete(NoteId note)
    {
        CommandResult result = _commands.Dispatch(new RestoreNote(note));

        if (result.IsSuccess)
        {
            Read();
        }

        return result;
    }

    /// <summary>
    /// Moves <paramref name="note"/> to <paramref name="target"/> (B11), saving it first if it is the card being
    /// edited; a failed save moves nothing. A move to the open folder is not a move: nothing is written.
    /// </summary>
    public CommandResult Move(NoteId note, FolderId target)
    {
        if (target == Folder)
        {
            return CommandResult.Success();
        }

        if (Editing == note)
        {
            CommandResult left = EndEdit();

            if (!left.IsSuccess)
            {
                return left;
            }
        }

        CommandResult result = _commands.Dispatch(new MoveNoteToFolder(note, target));

        if (result.IsSuccess)
        {
            Read();
        }

        return result;
    }

    /// <summary>
    /// Pins or unpins <paramref name="note"/> (B14). O2 re-sorts it into or out of the pinned group without touching
    /// its SortOrder; the card being edited, pinned or not, keeps editing with its unsaved text.
    /// </summary>
    public CommandResult SetPinned(NoteId note, bool pinned)
    {
        CommandResult result = pinned
            ? _commands.Dispatch(new PinNote(note))
            : _commands.Dispatch(new UnpinNote(note));

        if (result.IsSuccess)
        {
            Read();
        }

        return result;
    }

    /// <summary>
    /// Folds or unfolds <paramref name="note"/> (B12). Folding the card being edited saves and leaves editing first; a
    /// failed save folds nothing. The order does not change, so the session's copy is updated in place.
    /// </summary>
    public CommandResult SetFolded(NoteId note, bool folded)
    {
        if (folded && Editing == note)
        {
            CommandResult left = EndEdit();

            if (!left.IsSuccess)
            {
                return left;
            }
        }

        CommandResult result = folded
            ? _commands.Dispatch(new FoldNote(note))
            : _commands.Dispatch(new UnfoldNote(note));

        int index = IndexOf(note);

        if (result.IsSuccess && index >= 0)
        {
            _notes[index] = _notes[index] with { IsFolded = folded };
        }

        return result;
    }

    /// <summary>
    /// Sets or clears a card's colour (B15, G23, G24): one of <see cref="NoteColor.Keys"/>, or <see langword="null"/>
    /// for none. The card being edited keeps editing, with its text: a colour touches nothing it is writing.
    /// </summary>
    public CommandResult SetColor(NoteId note, string? colorKey)
    {
        CommandResult result = _commands.Dispatch(new SetNoteColor(note, colorKey));
        int index = IndexOf(note);

        if (result.IsSuccess && index >= 0)
        {
            _notes[index] = _notes[index] with { ColorKey = colorKey };
        }

        return result;
    }

    /// <summary>
    /// Sets how a card's text is read (#195): Markdown, Code or plain text. The card being edited keeps editing, with
    /// its text: a mode never changes the text.
    /// </summary>
    public CommandResult SetMode(NoteId note, NoteMode mode)
    {
        CommandResult result = _commands.Dispatch(new SetNoteMode(note, mode));
        int index = IndexOf(note);

        if (result.IsSuccess && index >= 0)
        {
            _notes[index] = _notes[index] with { Mode = mode };
        }

        return result;
    }

    /// <summary>
    /// Folds or unfolds every card in the open folder (B13), in one command. Folding all leaves editing first, saving,
    /// because the card being edited folds too; unfolding all keeps it editing.
    /// </summary>
    public CommandResult SetAllFolded(bool folded)
    {
        if (Folder is not { } folder)
        {
            return CommandResult.Failed(CommandFailure.InvalidState("No folder is open."));
        }

        if (folded)
        {
            CommandResult left = EndEdit();

            if (!left.IsSuccess)
            {
                return left;
            }
        }

        CommandResult<int> result = _commands.Dispatch(new FoldNotesInFolder(folder, folded));

        if (!result.IsSuccess)
        {
            return CommandResult.Failed(result.Failure!);
        }

        Read();
        return CommandResult.Success();
    }

    /// <summary>
    /// Orders the open folder's notes by <paramref name="sort"/> (#242), stored on the folder, and reads them again. No
    /// note is written: Manual shows the user's order as they left it. The card being edited keeps editing with its text.
    /// </summary>
    public CommandResult SetSort(NoteSort sort)
    {
        if (Folder is not { } folder)
        {
            return CommandResult.Failed(CommandFailure.InvalidState("No folder is open."));
        }

        CommandResult result = _commands.Dispatch(new SetFolderNoteSort(folder, sort));

        if (result.IsSuccess)
        {
            Sort = sort;
            Read();
        }

        return result;
    }

    /// <summary>
    /// Moves <paramref name="note"/> up, down, to the top or bottom of its pin group (B8, B9), through the engine's one
    /// order. At that edge already, nothing is written. The card being edited keeps editing with its text. Refused
    /// (InvalidState) in a sorted folder, writing nothing: the sort, not the user, places its notes (#242).
    /// </summary>
    public CommandResult Reorder(NoteId note, RepositionDirection direction)
    {
        if (!IsManual)
        {
            return CommandResult.Failed(CommandFailure.InvalidState(NoteSorts.ManualOnly(Sort)));
        }

        RepositionTarget<NoteId> target = Target(note, direction);

        if (!target.Moves)
        {
            return CommandResult.Success();
        }

        CommandResult result = _commands.Dispatch(new ReorderNote(note, target.After));

        if (result.IsSuccess)
        {
            Read();
        }

        return result;
    }

    /// <summary>
    /// A card was dropped at <paramref name="landedAt"/>, its index in the stack after the drop (B10). A drop into the
    /// other pin group is refused (InvalidInput) and writes nothing; a drop where it was writes nothing; any other is
    /// B3's reorder. The card being edited keeps editing with its text. Refused (InvalidState) in a sorted folder, as
    /// <see cref="Reorder"/> is (#242).
    /// </summary>
    public CommandResult Drop(NoteId note, int landedAt)
    {
        if (!IsManual)
        {
            return CommandResult.Failed(CommandFailure.InvalidState(NoteSorts.ManualOnly(Sort)));
        }

        RepositionDrop<NoteId> drop = Reposition.Drop(Notes, note, landedAt, n => n.Id, n => n.IsPinned, n => n.SortOrder);

        if (!drop.Allowed)
        {
            return CommandResult.Failed(CommandFailure.InvalidInput("A note can move only within its own pinned or unpinned group."));
        }

        if (!drop.Target.Moves)
        {
            return CommandResult.Success();
        }

        CommandResult result = _commands.Dispatch(new ReorderNote(note, drop.Target.After));

        if (result.IsSuccess)
        {
            Read();
        }

        return result;
    }

    /// <summary>
    /// Whether moving <paramref name="note"/> in <paramref name="direction"/> would move it at all: never in a sorted
    /// folder (#242).
    /// </summary>
    public bool CanReorder(NoteId note, RepositionDirection direction) => IsManual && Target(note, direction).Moves;

    /// <summary>
    /// Whether folding (or unfolding) every card would change one (B13, #190): the list's menu disables an item that
    /// would do nothing. The card being edited is never folded (editing unfolds), so it is one fold all would fold.
    /// </summary>
    public bool CanFoldAll(bool folded) => Notes.Any(n => n.IsFolded != folded);

    private RepositionTarget<NoteId> Target(NoteId note, RepositionDirection direction) =>
        Reposition.Of(Notes, note, direction, n => n.Id, n => n.IsPinned, n => n.SortOrder);

    /// <summary>The card <paramref name="step"/> places from <paramref name="note"/>; <see langword="null"/> past either end.</summary>
    public NoteId? Neighbour(NoteId note, int step)
    {
        int index = IndexOf(note);
        int target = index + step;

        return index >= 0 && target >= 0 && target < Notes.Count ? Notes[target].Id : null;
    }

    /// <summary>Where focus goes when <paramref name="note"/> leaves the stack: the next card, else the previous.</summary>
    public NoteId? AfterRemoval(NoteId note) => Neighbour(note, 1) ?? Neighbour(note, -1);

    private int IndexOf(NoteId note)
    {
        for (int i = 0; i < Notes.Count; i++)
        {
            if (Notes[i].Id == note)
            {
                return i;
            }
        }

        return -1;
    }

    private void StopEditing()
    {
        Editing = null;
        Draft = string.Empty;
        Baseline = string.Empty;
    }
}
