using System.ComponentModel;
using Microsoft.UI.Xaml;
using Noto.Core.Notes;
using Noto.Core.Workspace;
using Noto.UI.Controls;

namespace Noto;

/// <summary>
/// One card in the note stack (ADR-016 §2): what it shows and whether it is the card being edited.
/// </summary>
/// <remarks>
/// <para>
/// UI-owned, as <see cref="FolderListItem"/> is: the XAML compiler generates a setter for every member of a type
/// named in <c>x:DataType</c>, and the domain <see cref="Note"/> is immutable. Presentation references the domain,
/// never the reverse (ADR-009). Nothing here is stored on the note but state the domain owns.
/// </para>
/// <para>
/// Notifies changes because a card is not rebuilt when it starts or stops editing, or when its text is saved: its
/// container, and the keyboard focus in it, stay where they are.
/// </para>
/// </remarks>
public sealed class NoteCard : INotifyPropertyChanged
{
    /// <summary>What a note with no title is called: a card that showed nothing would be invisible and silent.</summary>
    public const string UntitledLabel = "Untitled note";

    /// <summary>
    /// What a note with nothing in it is called (#256; parity B26): its card, quiet in the secondary colour (the read
    /// view), and its row's name. Not <see cref="UntitledLabel"/>, which is for a note that holds something but no title.
    /// </summary>
    public const string EmptyLabel = "Empty note";

    private string _content = string.Empty;
    private bool _isEditing;
    private bool _isFolded;
    private string? _colorKey;
    private NoteMode _mode;
    private bool _isExpanded;

    /// <summary>Required by the XAML type activator (see <see cref="FolderListItem"/>).</summary>
    public NoteCard()
    {
    }

    public NoteCard(Note note, bool isEditing)
    {
        ArgumentNullException.ThrowIfNull(note);

        Id = note.Id.Value;
        IsPinned = note.IsPinned;
        _isFolded = note.IsFolded;
        _colorKey = note.ColorKey;
        _mode = note.Mode;
        _content = note.Content;
        _isEditing = isEditing;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>The note's id. The stack addresses cards by it, never by index or title (B16: titles repeat).</summary>
    public string Id { get; set; } = string.Empty;

    public bool IsPinned { get; set; }

    /// <summary>Whether the card shows its title only (B12). Changed in place, so the card keeps its container and focus.</summary>
    public bool IsFolded
    {
        get => _isFolded;
        set
        {
            _isFolded = value;
            Changed(nameof(IsFolded));
            Changed(nameof(ReadText));
            Changed(nameof(HelpText));
            Changed(nameof(FoldedMarkerVisibility));
            Changed(nameof(HiddenLinesText));
            Changed(nameof(UnfoldName));
            Changed(nameof(UnfoldPillVisibility));
        }
    }

    /// <summary>The note's palette key (F7, #150), or <see langword="null"/>; its paint is the card's (NotePalette).</summary>
    public string? ColorKey
    {
        get => _colorKey;
        set
        {
            _colorKey = value;
            Changed(nameof(ColorKey));
            Changed(nameof(ColorState));
            Changed(nameof(ColorName));
            Changed(nameof(HelpText));
        }
    }

    /// <summary>The colour as the bar's Colour button shows it: the palette's state, <c>Note1</c> to <c>Note6</c> or <c>NoColor</c>.</summary>
    public string ColorState => NotePalette.StateOf(ColorKey);

    /// <summary>The colour in words, for the same button's help text: never only a colour.</summary>
    public string ColorName => NotePalette.NameOf(ColorKey) ?? "No colour";

    /// <summary>
    /// How the note's text is read (#195): Markdown, Code or plain text. Changed in place, as a colour is, so the card
    /// keeps its container and focus; its title, read view and help text follow.
    /// </summary>
    public NoteMode Mode
    {
        get => _mode;
        set
        {
            _mode = value;
            Changed(nameof(Mode));
            Changed(nameof(DisplayTitle));
            Changed(nameof(ReadText));
            Changed(nameof(HelpText));
            Changed(nameof(FormatVisibility));
        }
    }

    /// <summary>The Format button is for Markdown: a Code or plain text note has nothing to format (#195).</summary>
    public Visibility FormatVisibility => Mode == NoteMode.Markdown ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>
    /// A chevron on a folded card that hides nothing (one line): folded is visible at a glance, not only in its help text. A
    /// card that hides lines says how many, with a chevron of its own.
    /// </summary>
    public Visibility FoldedMarkerVisibility => IsFolded && HiddenLines == 0 ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Pinned cards sort first (O2); the marker makes that grouping visible.</summary>
    public Visibility PinnedMarkerVisibility => IsPinned ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>The note's markdown source, as stored.</summary>
    public string Content
    {
        get => _content;
        set
        {
            _content = value;
            Changed(nameof(Content));
            Changed(nameof(DisplayTitle));
            Changed(nameof(ReadText));
            Changed(nameof(HelpText));
            Changed(nameof(FoldedMarkerVisibility));
            Changed(nameof(HiddenLinesText));
            Changed(nameof(UnfoldName));
            Changed(nameof(UnfoldPillVisibility));
        }
    }

    /// <summary>The lines a folded card hides (F6, #149); counted only while folded, so typing never counts them.</summary>
    public int HiddenLines => IsFolded ? NoteTitle.LinesBelow(Content) : 0;

    /// <summary>A folded card's "3 more lines": how much is hidden, at a glance.</summary>
    public string HiddenLinesText => HiddenLines switch
    {
        0 => string.Empty,
        1 => "1 more line",
        int hidden => $"{hidden} more lines",
    };

    /// <summary>The pill's name for assistive technology: what pressing it does, and what it shows.</summary>
    public string UnfoldName => HiddenLines > 0 ? $"Unfold, {Lines(HiddenLines)} hidden" : "Unfold";

    /// <summary>The pill shows on a folded card that hides something; a one-line note folded hides nothing.</summary>
    public Visibility UnfoldPillVisibility => HiddenLines > 0 ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Whether this is the one card being edited: it holds the editor and its bar, and hides its read view.</summary>
    public bool IsEditing
    {
        get => _isEditing;
        set
        {
            _isEditing = value;
            Changed(nameof(IsEditing));
            Changed(nameof(ReadVisibility));

            // The full-length view belongs to the editing session (#326): a card that is left shows its read view, and
            // the next time it is edited it starts at 10 lines again.
            if (!value)
            {
                IsExpanded = false;
            }
        }
    }

    /// <summary>
    /// Whether the card being edited shows its note at full length rather than 10 lines (#326). The editing session's,
    /// never stored; the card keeps it across its editor being made again (a recycled container), and the editor
    /// reports it as the button changes it.
    /// </summary>
    public bool IsExpanded
    {
        get => _isExpanded;
        set
        {
            if (_isExpanded == value)
            {
                return;
            }

            _isExpanded = value;
            Changed(nameof(IsExpanded));
            Changed(nameof(ExpandGlyph));
            Changed(nameof(ExpandName));
        }
    }

    /// <summary>Segoe Fluent Icons: FullScreen (expand), BackToWindow (collapse).</summary>
    public string ExpandGlyph => IsExpanded ? Icons.Collapse : Icons.Expand;

    /// <summary>The button's tooltip and accessible name: what pressing it does now.</summary>
    public string ExpandName => IsExpanded ? $"Show {NoteText.CollapsedLines} lines" : "Show full note";

    /// <summary>
    /// The read view shows while the card is not being edited. It stays built while the card is edited, only hidden:
    /// the stored text does not change meanwhile, so leaving editing shows it without drawing it again (#337).
    /// </summary>
    public Visibility ReadVisibility => IsEditing ? Visibility.Collapsed : Visibility.Visible;

    /// <summary>
    /// The title (B16), computed by the domain as the note's mode reads it (#195); <see cref="EmptyLabel"/> for a note
    /// with nothing in it (#256), or <see cref="UntitledLabel"/>.
    /// </summary>
    public string DisplayTitle =>
        string.IsNullOrWhiteSpace(Content) ? EmptyLabel : NoteTitle.From(Content, Mode) is { Length: > 0 } title ? title : UntitledLabel;

    /// <summary>
    /// The read view (ADR-016 §3): the whole source, or only the title when folded. P2 replaces this with the
    /// rendered note; the seam is this one property. Empty for a note with nothing in it, which the read view shows as
    /// <see cref="EmptyLabel"/> in the secondary colour (#256).
    /// </summary>
    public string ReadText => string.IsNullOrWhiteSpace(Content) ? string.Empty : IsFolded ? DisplayTitle : Content;

    /// <summary>
    /// The card's states, for assistive technology (ADR-016 §8): in its help text, item status and full description,
    /// and after its title in its name (#201). A colour is named here too, so it is never only a colour (F7, #150), and
    /// so is a mode that is not Markdown (#195), so a note that shows its markup is never mistaken for one that lost its
    /// formatting.
    /// </summary>
    public string HelpText =>
        RowState.Of(IsPinned, IsFolded, HiddenLines, NotePalette.NameOf(ColorKey), Mode == NoteMode.Markdown ? string.Empty : NameOf(Mode));

    /// <summary>
    /// The card's name: its title, then its states ("Weekly sync, Folded, 3 lines hidden"; #201). <b>Accessibility:</b>
    /// the card's container has no name of its own and announces its item's <see cref="object.ToString"/>, read each
    /// time it is asked, so a fold, colour or mode changed in place is in the name at once. Narrator reads a list
    /// item's name and position, not its help text.
    /// </summary>
    public override string ToString() => RowState.Name(DisplayTitle, HelpText);

    /// <summary>A mode as the card's menu, Settings and the help text name it (#195).</summary>
    public static string NameOf(NoteMode mode) => mode switch
    {
        NoteMode.Code => "Code",
        NoteMode.PlainText => "Plain text",
        _ => "Markdown",
    };

    private static string Lines(int count) => count == 1 ? "1 line" : $"{count} lines";

    private void Changed(string property) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
}
