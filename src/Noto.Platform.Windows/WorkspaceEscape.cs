using Noto.Core.Workspace;

namespace Noto.Platform.Windows;

/// <summary>Which workspace surface has the keyboard.</summary>
public enum WorkspaceSurface
{
    /// <summary>The folder list — the top level.</summary>
    FolderList,

    /// <summary>The notes of an entered folder.</summary>
    NoteList,

    /// <summary>The note editor.</summary>
    Editor,

    /// <summary>The Recycle Bin (Phase B5), opened from the folder list.</summary>
    RecycleBin,

    /// <summary>Search (ADR-018), opened from the folder list, a note list or the editor.</summary>
    Search,
}

/// <summary>What one press of Escape does.</summary>
public enum EscapeAction
{
    /// <summary>Nothing.</summary>
    None,

    /// <summary>Leave the editor for the note list, saving unsaved text first.</summary>
    LeaveEditor,

    /// <summary>Leave the folder for the folder list.</summary>
    LeaveFolder,

    /// <summary>Hide the workspace, through the coordinator, saving unsaved text first.</summary>
    Hide,

    /// <summary>Leave the Recycle Bin for the folder list it was opened from.</summary>
    LeaveRecycleBin,

    /// <summary>Leave Search for the surface it was opened from.</summary>
    LeaveSearch,
}

/// <summary>
/// Escape's four behaviours (#16 slice 6; parity A12, G8, G51), as a pure
/// function so every mode is tested without a window.
/// </summary>
/// <remarks>
/// <para>
/// "Leave" means one level back: the editor returns to its note list, a note
/// list returns to the folder list. Noto's editor is a level SideNotes does
/// not have, so leaving it is the same kind of step as leaving a folder.
/// </para>
/// <para>
/// An inline input — renaming or naming a folder — cancels itself on Escape
/// before any of this is consulted, in every mode.
/// </para>
/// <para>
/// The Recycle Bin (Phase B5) is a level above the folder list: the two "leave" modes leave it, Hide hides, None does
/// nothing; so is Search (ADR-018). Settings is not a surface of the drawer since #386 (ADR-007, "The Settings window"):
/// Escape in its own window closes it, and this table does not apply.
/// </para>
/// <code>
///                       editor        note list     folder list
///   LeaveFolderOrHide   leave editor  leave folder  hide         (default)
///   LeaveFolder         leave editor  leave folder  nothing
///   Hide                hide          hide          hide
///   None                nothing       nothing       nothing
/// </code>
/// </remarks>
public static class WorkspaceEscape
{
    /// <summary>What Escape does on <paramref name="surface"/> under <paramref name="behavior"/>.</summary>
    public static EscapeAction Resolve(EscapeBehavior behavior, WorkspaceSurface surface) => behavior switch
    {
        EscapeBehavior.Hide => EscapeAction.Hide,
        EscapeBehavior.None => EscapeAction.None,
        EscapeBehavior.LeaveFolder or EscapeBehavior.LeaveFolderOrHide => surface switch
        {
            WorkspaceSurface.RecycleBin => EscapeAction.LeaveRecycleBin,
            WorkspaceSurface.Search => EscapeAction.LeaveSearch,
            WorkspaceSurface.Editor => EscapeAction.LeaveEditor,
            WorkspaceSurface.NoteList => EscapeAction.LeaveFolder,
            WorkspaceSurface.FolderList when behavior == EscapeBehavior.LeaveFolderOrHide => EscapeAction.Hide,
            _ => EscapeAction.None,
        },
        _ => EscapeAction.None,
    };
}
