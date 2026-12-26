namespace Noto.Core.Activation;

/// <summary>
/// The chords Noto answers inside its own window, which a global shortcut must never take (#272).
/// </summary>
/// <remarks>
/// <para>
/// A global shortcut is registered system-wide, so one recorded as <c>Ctrl+B</c> would take bold from the editor and
/// every other app's <c>Ctrl+B</c> too. Settings' recorders refuse these by name, as they refuse Noto's other global
/// shortcuts. The list follows <c>docs/product/shortcuts.md</c>, which follows the code; a guard test fails when the
/// editor's own chord table, the window's accelerators or a letter or digit key any page handles in code has a chord this
/// list lacks, so the two cannot drift apart.
/// </para>
/// <para>
/// Only chords the global grammar can express are listed (<see cref="HotkeyChord"/>: letters, digits, F-keys, Space).
/// Arrows, Backspace, punctuation and Esc can never be recorded, so there is nothing to refuse. A chord with the
/// Win key is never in the list: global shortcuts carry it, and Noto's window chords never do.
/// </para>
/// </remarks>
public static class InAppChords
{
    private static readonly (string Chord, string Command)[] Table =
    [
        // Every surface.
        ("Ctrl+W", "hide Noto"),
        ("Ctrl+D", "keep Noto open"),
        ("Ctrl+F", "search"),

        // Folder list and note stack.
        ("Ctrl+N", "new note"),
        ("Ctrl+Shift+O", "previous folder"),
        ("Ctrl+Shift+M", "move note"),
        ("Ctrl+Shift+D", "duplicate note"),
        ("Ctrl+P", "print"),
        ("Alt+P", "pin note"),
        ("Ctrl+0", "clear note colour"),
        ("Ctrl+1", "note colour"),
        ("Ctrl+2", "note colour"),
        ("Ctrl+3", "note colour"),
        ("Ctrl+4", "note colour"),
        ("Ctrl+5", "note colour"),
        ("Ctrl+6", "note colour"),

        // Search's own keys (SearchResultsView.OnBoxPreviewKeyDown, OnListPreviewKeyDown). Ctrl+C is the edit control's, below.
        ("Ctrl+R", "open a search result's first link"),
        ("Ctrl+Shift+C", "copy a search result without its first line"),

        // The editor's own table (NoteEditorHost.Chord) and the edit control's.
        ("Ctrl+Z", "undo"),
        ("Ctrl+Y", "redo"),
        ("Ctrl+Shift+Z", "redo"),
        ("Ctrl+B", "bold"),
        ("Ctrl+I", "italic"),
        ("Ctrl+U", "underline"),
        ("Ctrl+Shift+E", "strikethrough"),
        ("Ctrl+E", "code"),
        ("Ctrl+K", "link"),
        ("Ctrl+Shift+H", "heading"),
        ("Ctrl+L", "bulleted list"),
        ("Ctrl+Shift+L", "numbered list"),
        ("Ctrl+T", "checklist"),
        ("Ctrl+Shift+T", "clear checked tasks"),
        ("Ctrl+Shift+P", "insert picture"),
        ("Ctrl+Shift+R", "show or hide markup"),
        ("Ctrl+C", "copy"),
        ("Ctrl+X", "cut"),
        ("Ctrl+V", "paste"),
        ("Ctrl+Shift+V", "paste as plain text"),
        ("Ctrl+A", "select all"),
    ];

    private static readonly Dictionary<HotkeyChord, string> ByChord = Table.ToDictionary(e => HotkeyChord.Parse(e.Chord), e => e.Command);

    /// <summary>Every chord on the list, with the command it belongs to.</summary>
    public static IReadOnlyDictionary<HotkeyChord, string> All => ByChord;

    /// <summary>The command <paramref name="chord"/> already belongs to inside Noto's window; <see langword="null"/> if it is free.</summary>
    public static string? CommandFor(HotkeyChord chord) => ByChord.GetValueOrDefault(chord);
}
