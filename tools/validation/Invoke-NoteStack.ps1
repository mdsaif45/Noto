#Requires -Version 7.4
<#
.SYNOPSIS
  The note stack (ADR-016): cards edited in place, one at a time, saved before every way out; keys, menus, focus.

.DESCRIPTION
  A fresh isolated data root seeded with one folder of 43 notes: Alpha, Beta and Gamma first, then 40 more, so the
  stack scrolls and its containers are recycled. Keys reach Noto only while it is verifiably the foreground window
  (the activation hotkey arranges that). Nothing is typed into the editor: its text is set through UI Automation, as
  Invoke-EditorSaveOnClose does. A failed save is the existing supported one: the note is binned underneath the
  editor, so UpdateNoteContent refuses (InvalidState).

     1  entering the folder: cards, no editor, focus on a card; folder and card names are the names shown
     2  Enter on a card: one editor, named "Note content", focused, holding exactly the card's text
     3  Escape: saved exactly, editing left, the card focused under its new title
     4  Down from a card: the next card focused, nothing edits
     5  choosing another card while editing (focus it, Enter): the first saved, the second edits, one editor
     6  Ctrl+Alt+Up back to it: its saved text, not the text read before the save
     7  Ctrl+N in the editor: the card saved exactly, one new note, editing, focused, one editor
     8  scrolling the stack to the end and back while editing: the text intact, and written by autosave (P2.1) while the
        card is still editing
     9  a failed save (the note binned before the typing): autosave fails without being asked, the card stays editing
        with its text, a notice, no navigation; Escape fails the same way; the editor usable; once it can, it saves
    10  Tab and Shift+Tab: out of the editor and back, the text intact
    11  Ctrl+Alt+Backspace in the editor: binned; focus stays in the stack
    12  Shift+F10 on a card: the card menu, with the four moves under Reorder; Escape closes it
    13  Ctrl+, from the editor opens the Settings window (#386) beside it, the editor untouched; Escape closes the window: the editor has its unsaved text and the focus
    14  Ctrl+W while editing: saved, hidden; shown again: still editing that card
    15  Back while editing: saved; the folder list, focus on the folder
    16  the folder list still works: Shift+F10 (Open, Rename, New folder, Pin, Reorder, Duplicate, Copy link,
        Export as Markdown, Delete); Ctrl+N focuses the name box
    17  the header's New button (#393) is named for its surface, "New folder" on the folder list, where Shift+F10 on it
        opens no menu, and "New note" in a folder; Back is named
    18  closing while editing: saved, a clean exit
    19  Ctrl+Shift+M on a card: All folders (no recent yet) then New folder…, never the card's own; choosing one
        moves it, focus stays
    20  the card menu's Move to: the recent folder first; choosing it moves the card
    21  Ctrl+Shift+M from the editor with unsaved text: saved first, then moved
    22  the card menu's Pin: the card goes first, stored, help text "Pinned", focus on it; Unpin returns it
    23  Ctrl+Alt+Left folds the focused card, Ctrl+Alt+Right unfolds it: stored, help text, title kept, focus kept; its
        name says "Folded" after its title, then not (#201)
    24  the card menu's Fold and Unfold
    25  Ctrl+Alt+Left in the editor with unsaved text: saved, folded, editing left, the card focused
    26  Enter on a folded card: it unfolds (stored) and edits
    27  Ctrl+Alt+Shift+Left folds every card, focus kept; Ctrl+Alt+Shift+Right unfolds every card
    28  pin a folded card: still folded, first; unpin: still folded
    29  far down the scrolled stack, Ctrl+Alt+Left folds the focused card and focus stays on it
    30  back on the folder list, the folder's row says its current note count, changed by the moves (#147); the folder
        menu's Pin and Unpin: the folder goes first with help text "Pinned", focus follows it
    31  Ctrl+Alt+Shift+Up on a focused card: it moves above the one before, stored, focus stays on it, nothing edits
    32  Ctrl+Alt+Shift+Down in the editor: moved down one, still editing with its text (written by autosave), focus in it
    33  the card menu's Move to top and Move to bottom
    34  the pin boundary: the first unpinned card does not rise above a pinned one; nothing is written
    35  at an edge, the menu's move is disabled
    36  Ctrl+Alt+Shift+Down on a folder moves it, focus follows; the folder menu's Move to top; Ctrl+Down still enters
    37  dragging a card above another: it lands there, stored, selected and focused
    38  dropping a card where it was: nothing is written
    39  dragging an unpinned card above a pinned one: refused, nothing written, the stack snaps back
    40  dragging the card being edited: it moves and keeps editing with its text (written by autosave)
    41  dragging far down the scrolled stack
    42  dragging a folder above another, then back
    43  one click on a card still edits it (drag enabled)
    44  holding Ctrl on the stack and on the folder list shows no automatic key-tip tooltip (B6, F1)
    45  from a folder row, Tab reaches the Recycle Bin button and Shift+Tab returns
    46  F7 (#150): Ctrl+3 colours a card Blue; the card's menu lists No colour and the six and colours it Pink; Ctrl+0
        clears; each is named in the card's help text. The card bar's Colour button colours the card being edited
        Green and Ctrl+0 clears it in the editor, which keeps editing with its text
    47  F6 (#149): the card bar's Fold saves, folds and leaves the card being edited; its "3 more lines" (named
        "Unfold, 3 lines hidden"; help text "Folded, 3 lines hidden") unfolds it, focus on the card. A folded one-line
        note shows no pill
    48  #189: Ctrl+Shift+M ends with New folder…; choosing it focuses a named name box; Enter on an empty name is
        refused in the pane's words and creates nothing; Escape creates nothing; a name and Enter create the folder,
        move the card into it (the card leaves the stack, focus stays on a card), and the folder's row says "1 note"
    49  #202, the chords Narrator leaves to Noto: Alt+Shift+Left folds the focused card and Alt+Shift+Right unfolds it,
        focus kept, nothing else folded; Alt+Shift+Left in the editor saves, folds and leaves editing; in the editor
        Alt+Shift+Down edits the next card and Alt+Shift+Up returns, its text kept
    50  #190: the list bar's More menu (named) folds every card, then unfolds every card, each item disabled when it would
        change nothing. #339: a double-click on a card that is not being edited does not fold it (it edits it, once,
        unfolded); a double-click inside the editor of a card already being edited stays the editor's: it neither folds
        nor leaves editing
    51  #187 (B3, D43): Shift+F10 on the + button: New note and New note from clipboard, the second disabled with
        change nothing; a double-click on a card that is not being edited (its title) folds it and leaves it not
        editing, focus on it; a second double-click unfolds it; a double-click inside the editor of a card already being
        edited stays the editor's: it neither folds nor leaves editing
    51  #187 (B3, D43): Shift+F10 on the header's New button, in a folder: New note and New note from clipboard, the second disabled with
        nothing on the clipboard; with text on it, choosing it makes one new note holding that text, editing, stored on
        Escape. The clipboard is set with Set-Clipboard and the user's text restored afterwards
    52  #193: entering Elsewhere, then Ctrl+Shift+O three times: Stack, Elsewhere, Stack (the history stored, most
        recent first); Shift+F10 on Back lists only Elsewhere and choosing it enters it; the chevron, named "Recent
        folders", lists only Stack; Ctrl+Shift+O from the editor with unsaved text saves it first, then switches
    53  #232: the card menu's Duplicate puts a copy with the same text directly below the card, not pinned, nothing
        editing, focus on a card of that name; Ctrl+Shift+D copies the focused card again; back on the folder list,
        the folder menu's Duplicate makes "Stack copy" right after Stack, holding the same notes in the same order
    54  #242 (C10): with one card pinned, the More menu's Sort by (Manual, Name, Date created, Date modified; Manual
        checked) › Name: the cards are in title order, culture-aware and case-insensitive, the pinned one first, and the
        folder stores Name; no note's SortOrder changes. Ctrl+Alt+Shift+Up is refused with "Sorted by name: choose
        Manual to arrange notes yourself" and writes nothing; the card menu's Move to top is disabled. Sort by › Manual:
        the cards are in the order they were before, stored Manual
    55  #273: Shift+F10 on the second card, Choose 'Move up': it is first in the store; Move up is disabled on the first card
    56  #256 (B26): Ctrl+N makes a note whose editor has the Markdown placeholder as its help text and an empty value;
        text set in it takes the help text away, emptied it comes back; left empty, the card's row is named "Empty
        note" and the note is stored empty, the placeholder never in it
    57  #274 (G26): Alt+P on a focused card pins it and again unpins it, with no menu opened; in the card's editor it pins
        and unpins with the unsaved text kept and the card still editing; on the folder list it pins and unpins the
        focused folder
    59  #325: a real left click on the stack's gutter beside the list, on the list bar's count and on the folder's title, while
        a card is edited with new text, saves that text (store) and leaves editing: no editor, the card shows its read
        view under its new title. A click on the card bar's empty gap, in the card's row beside the bar, leaves the card
        editing with its text
    58  #323: a card folded, then edited by a click: while its editor is shown it has no "3 more lines" and its state no
        longer says "Folded", and the note is stored unfolded; after Escape the card reads unfolded (no pill, no "Folded")

    60  #326, #340: a 40-line note being edited has an editor about 10 lines tall (within a line), shows line 1 and not
        line 40, has its caret line in view at the end of the text, and its card has no scroll bar element; the mouse wheel
        over the editor moves the note (line 1 leaves the view, line 4 or a later one appears) and not the stack, and at the
        end of the note moves the stack; typing at the last line keeps the caret in view; the card bar's Show full note
        makes the editor taller (the button becomes Show 10 lines) and Show 10 lines returns it with the caret in view; the
        button is on a short note's editing card too (present, enabled, whatever the length), and is Show full note again
        when a one-line note is edited again
    61  #337: switching the editing card A -> B and back, five times, in the 43-card folder: Noto's "Noto.Card switch" trace
        line has a total of at most 120 ms (median of the five), B's editor is focused with one editor in the stack, and A
        reads (its card shows no editor); the trace line carries no note text
    62  #339: the card model. A 40-line note's card, not being edited, is about 5 lines tall (within a line: its height
        exceeds a one-line card's by about 4 line pitches, the pitch measured in its editor); one click opens it with an
        editor about 10 lines tall, showing the note from its first line (line 1 at the editor's top, line 40 out of view)
        with the caret at the start (#340), and so does Enter; a double-click on it does not fold it (not folded, one editor, no "Folded" in its
        help text); leaving it (Escape) returns the card to its 5-line height; a note with two pictures shows one: its
        card is no taller than the 5-line card (both pictures would be taller than 5 lines)

  Autosave (P2.1) writes typed text after a second without a change. Every "saves first" case leaves the card within
  that second of setting its text, so the save it checks is the leave's own, not autosave's.

  Command announcements are UI Automation notification events, which the managed UI Automation client this harness
  uses cannot subscribe to: NOT RUN here, listened for in the release candidate's Narrator pass.

.EXAMPLE
  pwsh -NoProfile -File tools/validation/Invoke-NoteStack.ps1 -NotoExe <path>\Noto.exe
#>
param([Parameter(Mandatory)] [string] $NotoExe)
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'NotoValidation.psm1') -Force
if (-not ('NotoVal.DebugLog' -as [type])) { Add-Type -Path (Join-Path $PSScriptRoot 'helpers/single-instance.cs') }   # case 61 reads Noto's trace
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$NotoExe = (Resolve-Path $NotoExe).Path

$run = New-ValidationRun 'note-stack'
Write-Host "run $($run.Id)  exe $NotoExe"

$AE = [System.Windows.Automation.AutomationElement]
$Scope = [System.Windows.Automation.TreeScope]
$CT = [System.Windows.Automation.ControlType]
$FolderId = '01J0000000000000000000F016'
$Elsewhere = '01J0000000000000000000F017'
$A = '01J00000000000000000000N01'; $B = '01J00000000000000000000N02'; $C = '01J00000000000000000000N03'
$Seed = [ordered]@{ $A = 'Alpha'; $B = 'Beta'; $C = 'Gamma' }
foreach ($n in 4..43) { $Seed['01J0000000000000000000N{0:D3}' -f $n] = "Filler $n" }

function Sql($Data, [string] $Text, [hashtable] $Parameters = @{}, [switch] $Scalar) {
    $db = Join-Path $Data 'noto.db'; Assert-UnderRun $run $db
    Initialize-NotoSqlite $NotoExe
    $c = [Microsoft.Data.Sqlite.SqliteConnection]::new("Data Source=$db"); $c.Open()
    try {
        $cmd = $c.CreateCommand(); $cmd.CommandText = $Text
        foreach ($k in $Parameters.Keys) { [void]$cmd.Parameters.AddWithValue($k, $Parameters[$k]) }
        if ($Scalar) { $cmd.ExecuteScalar() } else { $cmd.ExecuteNonQuery() }
    }
    finally { $c.Close(); [Microsoft.Data.Sqlite.SqliteConnection]::ClearAllPools() }
}
function ActiveCount { [int](Sql $script:data 'SELECT COUNT(*) FROM Notes WHERE FolderId = $f AND DeletedAt IS NULL' @{ '$f' = $FolderId } -Scalar) }
function Stored([string] $Id) { [string](Sql $script:data 'SELECT Content FROM Notes WHERE Id = $n' @{ '$n' = $Id } -Scalar) }

function Settings-Hwnd {
    <# The Settings window (#386), by its own title, "Noto Settings": never the drawer's exact "Noto". Zero when it is not open. #>
    $h = [NotoVal.Win32]::TopWindows([uint32]$script:noto.Pid) | Where-Object { [NotoVal.Win32]::Text($_) -eq 'Noto Settings' -and [NotoVal.Win32]::IsWindowVisible($_) } | Select-Object -First 1
    if ($h) { $h } else { [IntPtr]::Zero }
}
function By-Id([string] $Id) {
    <# Under the drawer's window, else under the Settings window when it is open. #>
    $cond = [System.Windows.Automation.PropertyCondition]::new($AE::AutomationIdProperty, $Id)
    $e = $AE::FromHandle($script:noto.Hwnd).FindFirst($Scope::Descendants, $cond)
    if (-not $e) { $s = Settings-Hwnd; if ($s -ne [IntPtr]::Zero) { $e = $AE::FromHandle($s).FindFirst($Scope::Descendants, $cond) } }
    $e
}
function Visible-Id([string] $Id) { $e = By-Id $Id; [bool]($e -and -not $e.Current.IsOffscreen) }
function Find-ById([string] $Id, [int] $Seconds = 10) {
    $deadline = (Get-Date).AddSeconds($Seconds)
    while ((Get-Date) -lt $deadline) { $e = By-Id $Id; if ($e -and -not $e.Current.IsOffscreen) { return $e }; Start-Sleep -Milliseconds 200 }
    throw "no visible element '$Id' within ${Seconds}s"
}
function Editors {
    @($AE::FromHandle($script:noto.Hwnd).FindAll($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::AutomationIdProperty, 'NoteEditor')))
}
function Editor-Value { $e = Editors | Select-Object -First 1; if ($e) { $e.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).Current.Value } else { $null } }
function Set-EditorText([string] $Text) {
    $e = Editors | Select-Object -First 1
    if (-not $e) { throw 'no editor to set text in' }
    $e.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($Text)
    Start-Sleep -Milliseconds 300
}
# Autosave (P2.1) writes after a second without a change: the row is given that, plus margin, to hold the text.
function Stored-Becomes([string] $Id, [string] $Text) {
    $deadline = (Get-Date).AddSeconds(4)
    while ((Get-Date) -lt $deadline) { if ((Stored $Id) -eq $Text) { return $true }; Start-Sleep -Milliseconds 200 }
    $false
}
function Cards { @((Find-ById 'NoteList').FindAll($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::ControlTypeProperty, $CT::ListItem))) }
function Card([string] $Name) { Cards | Where-Object { (Get-RowTitle $_.Current.Name) -eq $Name } | Select-Object -First 1 }
function Focused { $f = $AE::FocusedElement; "$($f.Current.ControlType.ProgrammaticName)|id=$($f.Current.AutomationId)|name=$($f.Current.Name)" }
function Title { (Find-ById 'NoteFolderTitle').Current.Name }
function Notice { $e = By-Id 'NoteNoticeText'; if ($e -and -not $e.Current.IsOffscreen) { $e.Current.Name } else { '' } }
function Send-ToNoto([int[]] $Mods, [int] $Key) {
    $front = [NotoVal.Win32]::GetForegroundWindow()
    if ($front -ne $script:noto.Hwnd -and $front -ne (Settings-Hwnd)) { throw 'refusing to send keys: neither the drawer nor the Settings window is the foreground window' }
    $rev = [int[]]$Mods.Clone(); [array]::Reverse($rev)
    [NotoVal.Win32]::Keys(@(@($Mods | ForEach-Object { [NotoVal.Win32]::Vk($_, $false) }) + @([NotoVal.Win32]::Vk($Key, $false), [NotoVal.Win32]::Vk($Key, $true)) + @($rev | ForEach-Object { [NotoVal.Win32]::Vk($_, $true) })))
    Start-Sleep -Milliseconds 900
}
function Menu-Items {
    $cond = [System.Windows.Automation.PropertyCondition]::new($AE::ControlTypeProperty, $CT::MenuItem)
    @($AE::RootElement.FindAll($Scope::Descendants, $cond) | Where-Object { $_.Current.ProcessId -eq $script:noto.Pid } | ForEach-Object { $_.Current.Name })
}
function FolderOf([string] $Id) { [string](Sql $script:data 'SELECT FolderId FROM Notes WHERE Id = $n' @{ '$n' = $Id } -Scalar) }
function Menu-Item([string] $Name) {
    $cond = [System.Windows.Automation.AndCondition]::new(
        [System.Windows.Automation.PropertyCondition]::new($AE::ControlTypeProperty, $CT::MenuItem),
        [System.Windows.Automation.PropertyCondition]::new($AE::NameProperty, $Name))
    $deadline = (Get-Date).AddSeconds(5)
    while ((Get-Date) -lt $deadline) {
        $e = @($AE::RootElement.FindAll($Scope::Descendants, $cond) | Where-Object { $_.Current.ProcessId -eq $script:noto.Pid }) | Select-Object -First 1
        if ($e) { return $e }
        Start-Sleep -Milliseconds 200
    }
    throw "no menu item '$Name'"
}
function Expand([string] $Name) { (Menu-Item $Name).GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand(); Start-Sleep -Milliseconds 600 }
function Choose([string] $Name) { (Menu-Item $Name).GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep -Milliseconds 900 }
function Close-Menu {
    <# Escape closes an open sub-menu first, then the menu under it. Sent only while a menu is open: with none, Escape hides Noto. #>
    for ($i = 0; $i -lt 3 -and @(Menu-Items).Count -gt 0; $i++) { Send-ToNoto @() 0x1B; Start-Sleep -Milliseconds 300 }
}
function Pick([string] $Name) {
    <# A menu item that may be a radio item (the colours, F7): Invoke when it is offered, otherwise Toggle, which is what a
       radio menu item offers; either way its Click runs, as a press does. #>
    $e = Menu-Item $Name
    $patterns = @($e.GetSupportedPatterns() | ForEach-Object { $_.ProgrammaticName })
    if ($patterns -contains 'InvokePatternIdentifiers.Pattern') { $e.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() }
    else { $e.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Toggle() }
    Start-Sleep -Milliseconds 900
}
function ColourOf([string] $Id) { [string](Sql $script:data 'SELECT ColorKey FROM Notes WHERE Id = $n' @{ '$n' = $Id } -Scalar) }
function Flag([string] $Id, [string] $Column) { [int](Sql $script:data "SELECT $Column FROM Notes WHERE Id = `$n" @{ '$n' = $Id } -Scalar) }
function IdOf([string] $Content) { [string](Sql $script:data 'SELECT Id FROM Notes WHERE Content = $c AND DeletedAt IS NULL' @{ '$c' = $Content } -Scalar) }
function Focused-Name { Get-RowTitle $AE::FocusedElement.Current.Name }
function Focused-Help { $AE::FocusedElement.Current.HelpText }
function Card-Help([string] $Name) { $c = Card $Name; if ($c) { $c.Current.HelpText } else { '(no card)' } }
function Order { @(Sql-Rows 'SELECT Content FROM Notes WHERE FolderId = $f AND DeletedAt IS NULL ORDER BY IsPinned DESC, SortOrder, Id' @{ '$f' = $FolderId }) }
function Sql-Rows([string] $Text, [hashtable] $Parameters) {
    $db = Join-Path $script:data 'noto.db'; Assert-UnderRun $run $db
    Initialize-NotoSqlite $NotoExe
    $c = [Microsoft.Data.Sqlite.SqliteConnection]::new("Data Source=$db"); $c.Open()
    try {
        $cmd = $c.CreateCommand(); $cmd.CommandText = $Text
        foreach ($k in $Parameters.Keys) { [void]$cmd.Parameters.AddWithValue($k, $Parameters[$k]) }
        $r = $cmd.ExecuteReader(); $out = [System.Collections.Generic.List[string]]::new()
        while ($r.Read()) { $out.Add($r.GetString(0)) }
        $r.Close(); $out
    }
    finally { $c.Close(); [Microsoft.Data.Sqlite.SqliteConnection]::ClearAllPools() }
}
function Above([string] $First, [string] $Second) { $o = Order; $o.IndexOf($First) -ge 0 -and $o.IndexOf($First) + 1 -eq $o.IndexOf($Second) }
function Menu-Enabled([string] $Name) { (Menu-Item $Name).Current.IsEnabled }
function Folder-Rows { @((Find-ById 'FolderList').FindAll($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::ControlTypeProperty, $CT::ListItem)) | ForEach-Object { Get-RowTitle $_.Current.Name }) }
function Fence([int] $X, [int] $Y) {
    $pt = New-Object NotoVal.Win32+POINT; $pt.X = $X; $pt.Y = $Y
    if ([NotoVal.Win32]::GetAncestor([NotoVal.Win32]::WindowFromPoint($pt), 2) -ne $script:noto.Hwnd) { throw "refusing pointer input at ($X,$Y): it is not Noto" }
}
function Move-Pointer([int] $X, [int] $Y) {
    <# A real pointer move (MOUSEEVENTF_MOVE | ABSOLUTE | VIRTUALDESK): input the drag loop sees, unlike SetCursorPos. #>
    Add-Type -AssemblyName System.Windows.Forms
    $v = [System.Windows.Forms.SystemInformation]::VirtualScreen
    $nx = [uint32][Math]::Round(($X - $v.Left) * 65535.0 / ($v.Width - 1)); $ny = [uint32][Math]::Round(($Y - $v.Top) * 65535.0 / ($v.Height - 1))
    [NotoVal.Win32]::mouse_event(0x0001 -bor 0x8000 -bor 0x4000, $nx, $ny, 0, [IntPtr]::Zero)
}
function Drag-To([int] $FromX, [int] $FromY, [int] $ToX, [int] $ToY) {
    <# A real mouse drag, only while Noto is in front and only where the window under each end is Noto. #>
    if ([NotoVal.Win32]::GetForegroundWindow() -ne $script:noto.Hwnd) { throw 'refusing to drag: Noto is not the foreground window' }
    Fence $FromX $FromY; Fence $ToX $ToY
    Move-Pointer $FromX $FromY; Start-Sleep -Milliseconds 200
    [NotoVal.Win32]::mouse_event(2, 0, 0, 0, [IntPtr]::Zero); Start-Sleep -Milliseconds 250
    for ($i = 1; $i -le 20; $i++) {
        Move-Pointer ([int]($FromX + ($ToX - $FromX) * $i / 20)) ([int]($FromY + ($ToY - $FromY) * $i / 20)); Start-Sleep -Milliseconds 50
    }
    Start-Sleep -Milliseconds 500
    [NotoVal.Win32]::mouse_event(4, 0, 0, 0, [IntPtr]::Zero); Start-Sleep -Milliseconds 1200
}
function Double-Click([int] $X, [int] $Y) {
    <# A real double-click (two left clicks well inside the double-click time), only while Noto is in front and there. #>
    if ([NotoVal.Win32]::GetForegroundWindow() -ne $script:noto.Hwnd) { throw 'refusing to click: Noto is not the foreground window' }
    Fence $X $Y
    [void][NotoVal.Win32]::SetCursorPos($X, $Y); Start-Sleep -Milliseconds 150
    [NotoVal.Win32]::mouse_event(2, 0, 0, 0, [IntPtr]::Zero); Start-Sleep -Milliseconds 40; [NotoVal.Win32]::mouse_event(4, 0, 0, 0, [IntPtr]::Zero)
    Start-Sleep -Milliseconds 90
    [NotoVal.Win32]::mouse_event(2, 0, 0, 0, [IntPtr]::Zero); Start-Sleep -Milliseconds 40; [NotoVal.Win32]::mouse_event(4, 0, 0, 0, [IntPtr]::Zero)
    Start-Sleep -Milliseconds 900
}
function Click-At([int] $X, [int] $Y) {
    <# A real single left click, only while Noto is in front and there. #>
    if ([NotoVal.Win32]::GetForegroundWindow() -ne $script:noto.Hwnd) { throw 'refusing to click: Noto is not the foreground window' }
    Fence $X $Y
    [void][NotoVal.Win32]::SetCursorPos($X, $Y); Start-Sleep -Milliseconds 150
    [NotoVal.Win32]::mouse_event(2, 0, 0, 0, [IntPtr]::Zero); Start-Sleep -Milliseconds 40; [NotoVal.Win32]::mouse_event(4, 0, 0, 0, [IntPtr]::Zero)
    Start-Sleep -Milliseconds 900
}
function Centre($Element) { $r = $Element.Current.BoundingRectangle; @([int]($r.X + $r.Width / 2), [int]($r.Y + $r.Height / 2)) }
function Grip($Element) { $r = $Element.Current.BoundingRectangle; @([int]($r.X + 6), [int]($r.Y + $r.Height / 2)) }
function UpperEdge($Element) { $r = $Element.Current.BoundingRectangle; @([int]($r.X + $r.Width / 2), [int]($r.Y + 3)) }
function Orders { (Sql-Rows 'SELECT Id || ''='' || SortOrder FROM Notes WHERE FolderId = $f AND DeletedAt IS NULL ORDER BY Id' @{ '$f' = $FolderId }) -join '|' }
function Tooltips { @($AE::RootElement.FindAll($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::ControlTypeProperty, $CT::ToolTip)) | Where-Object { $_.Current.ProcessId -eq $script:noto.Pid -and -not $_.Current.IsOffscreen } | ForEach-Object { $_.Current.Name }) }
function Hold-Control-Tooltips {
    if ([NotoVal.Win32]::GetForegroundWindow() -ne $script:noto.Hwnd) { throw 'refusing to send keys: Noto is not the foreground window' }
    [NotoVal.Win32]::Keys(@([NotoVal.Win32]::Vk(0x11, $false))); Start-Sleep -Milliseconds 1500
    $seen = Tooltips
    [NotoVal.Win32]::Keys(@([NotoVal.Win32]::Vk(0x11, $true))); Start-Sleep -Milliseconds 300
    $seen
}
function Bring-Forward {
    $null = Set-ForegroundByKeyboard $script:target
    Send-ActivationChord -AllowedForeground $script:target.Hwnd
    if ([NotoVal.Win32]::GetForegroundWindow() -ne $script:noto.Hwnd) { throw 'the hotkey did not bring Noto forward' }
}
function Enter-Folder {
    $folder = Find-ById 'FolderList' | ForEach-Object { $_.FindFirst($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::ControlTypeProperty, $CT::ListItem)) }
    $folder.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select(); $folder.SetFocus(); Start-Sleep -Milliseconds 300
    Send-ToNoto @(0x11) 0x28
    $null = Find-ById 'BackButton'
    Start-Sleep -Milliseconds 600
}
function Mine-ById([string] $Id) {
    <# A flyout's content: searched from the desktop, as the menus are, since a popup need not sit under Noto's window. #>
    $deadline = (Get-Date).AddSeconds(5)
    while ((Get-Date) -lt $deadline) {
        $e = @($AE::RootElement.FindAll($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::AutomationIdProperty, $Id)) | Where-Object { $_.Current.ProcessId -eq $script:noto.Pid -and -not $_.Current.IsOffscreen }) | Select-Object -First 1
        if ($e) { return $e }
        Start-Sleep -Milliseconds 200
    }
    $null
}
function Folders-Named([string] $Name) { [int](Sql $script:data 'SELECT COUNT(*) FROM Folders WHERE Name = $n AND DeletedAt IS NULL' @{ '$n' = $Name } -Scalar) }
function Edit-Card([string] $Name) {
    $card = Card $Name
    if (-not $card) { throw "no card '$Name' is realised" }
    $card.SetFocus(); Start-Sleep -Milliseconds 300
    Send-ToNoto @() 0x0D
}

exit (Invoke-IsolatedRun $run -Title 'The note stack (ADR-016)' -Body {
    Assert-ChordFree $run
    $script:target = Start-TargetApp $run
    $script:data = Join-Path $run.Root 'data'; New-Item -ItemType Directory $script:data | Out-Null
    $first = Start-Noto $run -Exe $NotoExe -DataRoot $script:data
    if (-not (Stop-Noto $first)) { throw 'the seeding start did not exit cleanly' }
    $now = [DateTimeOffset]::UtcNow.ToString('O')
    $null = Sql $script:data "INSERT INTO Folders (Id, Name, SortOrder, CreatedAt, UpdatedAt) VALUES (`$f, 'Stack', 1, `$t, `$t)" @{ '$f' = $FolderId; '$t' = $now }
    $null = Sql $script:data "INSERT INTO Folders (Id, Name, SortOrder, CreatedAt, UpdatedAt) VALUES (`$f, 'Elsewhere', 2, `$t, `$t)" @{ '$f' = $Elsewhere; '$t' = $now }
    $i = 0
    foreach ($id in $Seed.Keys) {
        $i++
        $null = Sql $script:data "INSERT INTO Notes (Id, FolderId, Content, SortOrder, CreatedAt, UpdatedAt) VALUES (`$n, `$f, `$c, `$s, `$t, `$t)" @{ '$n' = $id; '$f' = $FolderId; '$c' = $Seed[$id]; '$s' = $i; '$t' = $now }
    }

    $script:noto = Start-Noto $run -Exe $NotoExe -DataRoot $script:data
    Bring-Forward

    $countAtStart = ActiveCount
    # 1 - enter the folder
    $folderName = Get-RowTitle (Find-ById 'FolderList').FindFirst($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::ControlTypeProperty, $CT::ListItem)).Current.Name
    Enter-Folder
    $names = @(Cards | Select-Object -First 3 | ForEach-Object { Get-RowTitle $_.Current.Name }) -join ','
    Add-Result $run '1  cards, no editor, focus on a card; folder and card names as shown' ($folderName -eq 'Stack' -and $names -eq 'Alpha,Beta,Gamma' -and (Editors).Count -eq 0 -and (Focused) -match 'ListItem') "folder=$folderName first=$names realised=$((Cards).Count) editors=$((Editors).Count) focus=$(Focused)"

    # 2 - Enter edits the focused card
    Edit-Card 'Alpha'
    $editor = Editors | Select-Object -First 1
    Add-Result $run '2  Enter edits: one editor named "Note content", focused, holding the text' ((Editors).Count -eq 1 -and $editor.Current.Name -eq 'Note content' -and (Focused) -match 'id=NoteEditor' -and (Editor-Value) -eq 'Alpha') "editors=$((Editors).Count) name=$($editor.Current.Name) focus=$(Focused) value=$(Editor-Value)"

    # 3 - Escape saves exactly and leaves editing; the card stays focused under its new title
    Set-EditorText 'Alpha · edited ✓'
    Send-ToNoto @() 0x1B
    Add-Result $run '3  Escape saves exactly, leaves editing, the card focused' ((Stored $A) -eq 'Alpha · edited ✓' -and (Editors).Count -eq 0 -and (Focused) -match 'ListItem\|.*name=Alpha · edited ✓') "db=$(Stored $A) editors=$((Editors).Count) focus=$(Focused)"

    # 4 - Down moves focus, nothing edits
    Send-ToNoto @() 0x28
    Add-Result $run '4  Down focuses the next card and edits nothing' ((Focused) -match 'name=Beta' -and (Editors).Count -eq 0) "focus=$(Focused)"

    # 5 - choosing another card while editing saves the first
    Send-ToNoto @() 0x0D
    Set-EditorText 'Beta chosen away'
    Edit-Card 'Gamma'
    Add-Result $run '5  choosing another card saves the first; it edits; one editor' ((Stored $B) -eq 'Beta chosen away' -and (Editors).Count -eq 1 -and (Editor-Value) -eq 'Gamma' -and (Focused) -match 'id=NoteEditor') "db=$(Stored $B) editors=$((Editors).Count) value=$(Editor-Value) focus=$(Focused)"

    # 6 - back to it: its saved text, not the read before the save
    Send-ToNoto @(0x11, 0x12) 0x26
    Add-Result $run '6  Ctrl+Alt+Up returns to it with its saved text, not stale text' ((Editor-Value) -eq 'Beta chosen away' -and (Editors).Count -eq 1 -and (Focused) -match 'id=NoteEditor') "value=$(Editor-Value) focus=$(Focused)"

    # 7 - Ctrl+N in the editor saves exactly, then edits one new note
    Set-EditorText 'Beta before new · exact'
    $before = ActiveCount
    Send-ToNoto @(0x11) 0x4E
    $selected = (Find-ById 'NoteList').GetCurrentPattern([System.Windows.Automation.SelectionPattern]::Pattern).Current.GetSelection() | ForEach-Object { Get-RowTitle $_.Current.Name }
    Add-Result $run '7  Ctrl+N saves the card exactly, then edits one new note' ((Stored $B) -eq 'Beta before new · exact' -and (ActiveCount) -eq $before + 1 -and (Editors).Count -eq 1 -and (Editor-Value) -eq '' -and (Focused) -match 'id=NoteEditor' -and $selected -eq 'Empty note') "db=$(Stored $B) notes=$before->$(ActiveCount) value='$(Editor-Value)' selected=$selected focus=$(Focused)"
    Send-ToNoto @() 0x1B

    # 8 - scroll away and back while editing
    $list = Find-ById 'NoteList'
    $list.GetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern).SetScrollPercent(-1, 0); Start-Sleep -Milliseconds 500
    Edit-Card 'Alpha · edited ✓'
    Set-EditorText 'Alpha draft while scrolling'
    $scroll = $list.GetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern)
    $scroll.SetScrollPercent(-1, 100); Start-Sleep -Milliseconds 800
    $farEditors = (Editors | Where-Object { -not $_.Current.IsOffscreen }).Count
    $scroll.SetScrollPercent(-1, 0); Start-Sleep -Milliseconds 800
    $written = Stored-Becomes $A 'Alpha draft while scrolling'
    Add-Result $run '8  scrolling away and back keeps the text, and autosave writes it while the card is still editing' ((Editor-Value) -eq 'Alpha draft while scrolling' -and $written -and (Editors).Count -eq 1) "value=$(Editor-Value) db=$(Stored $A) editors=$((Editors).Count) visibleAtEnd=$farEditors focus=$(Focused)"
    $inStack = (Focused) -match 'id=NoteEditor|ListItem|id=NoteList'
    Add-Result $run '8  focus stays in the stack after scrolling' $inStack "focus=$(Focused)"
    (Editors | Select-Object -First 1).SetFocus(); Start-Sleep -Milliseconds 300
    Send-ToNoto @() 0x1B
    Add-Result $run '8  ... then Escape leaves with the scrolled draft stored' ((Stored $A) -eq 'Alpha draft while scrolling' -and (Editors).Count -eq 0) "db=$(Stored $A) editors=$((Editors).Count)"

    # 9 - a failed save: the note binned underneath the editor before the typing, so autosave meets it first
    Edit-Card 'Gamma'
    $null = Sql $script:data 'UPDATE Notes SET DeletedAt = $t WHERE Id = $n' @{ '$t' = [DateTimeOffset]::UtcNow.ToString('O'); '$n' = $C }
    Set-EditorText 'Gamma unsaved'
    Start-Sleep -Milliseconds 1700
    $notice = Notice
    Add-Result $run '9  autosave meets a failed save unasked: still editing, text kept, a notice, nothing written' ((Editors).Count -eq 1 -and (Editor-Value) -eq 'Gamma unsaved' -and $notice -ne '' -and (Stored $C) -eq 'Gamma' -and (Focused) -match 'id=NoteEditor') "notice=$notice value=$(Editor-Value) db=$(Stored $C) focus=$(Focused)"
    Send-ToNoto @() 0x1B
    $notice = Notice
    Add-Result $run '9  Escape fails the same way: still editing, text kept, a notice, no navigation' ((Editors).Count -eq 1 -and (Editor-Value) -eq 'Gamma unsaved' -and $notice -ne '' -and (Visible-Id 'BackButton') -and -not (Visible-Id 'FolderList') -and (Focused) -match 'id=NoteEditor') "notice=$notice value=$(Editor-Value) focus=$(Focused)"
    Set-EditorText 'Gamma unsaved, still typing'
    Add-Result $run '9  ... the editor stays usable' ((Editor-Value) -eq 'Gamma unsaved, still typing') "value=$(Editor-Value)"
    $null = Sql $script:data 'UPDATE Notes SET DeletedAt = NULL WHERE Id = $n' @{ '$n' = $C }
    Send-ToNoto @() 0x1B
    Add-Result $run '9  ... and once it can, Escape saves it and the notice goes' ((Stored $C) -eq 'Gamma unsaved, still typing' -and (Editors).Count -eq 0 -and (Notice) -eq '') "db=$(Stored $C) notice=$(Notice)"

    # 10 - Tab out of the editor and Shift+Tab back
    Edit-Card 'Gamma unsaved, still typing'
    Set-EditorText 'Gamma tabbed'
    Send-ToNoto @() 0x09
    $out = Focused
    Send-ToNoto @(0x10) 0x09
    Add-Result $run '10 Tab leaves the editor, Shift+Tab returns, text intact' ($out -notmatch 'id=NoteEditor' -and (Focused) -match 'id=NoteEditor' -and (Editor-Value) -eq 'Gamma tabbed') "tab=$out back=$(Focused) value=$(Editor-Value)"

    # 11 - Ctrl+Alt+Backspace in the editor
    $before = ActiveCount
    Send-ToNoto @(0x11, 0x12) 0x08
    Add-Result $run '11 Ctrl+Alt+Backspace bins the note; focus stays in the stack' ((ActiveCount) -eq $before - 1 -and (Editors).Count -eq 0 -and (Focused) -match 'ListItem|id=NoteList') "notes=$before->$(ActiveCount) focus=$(Focused)"

    # 12 - Shift+F10 on a card
    (Cards)[0].SetFocus(); Start-Sleep -Milliseconds 300
    Send-ToNoto @(0x10) 0x79
    $menu = Menu-Items
    Send-ToNoto @() 0x1B
    Add-Result $run '12 Shift+F10 opens the card menu; Escape closes it' (($menu -join ',') -eq 'Edit,New note,Duplicate,Pin,Fold,Colour,Mode,Move to,Reorder,Copy as picture,Save as picture…,Export as Markdown…,Print…,Move to the Recycle Bin' -and (Menu-Items).Count -eq 0 -and (Focused) -match 'ListItem') "menu=$($menu -join ',') after=$((Menu-Items).Count) focus=$(Focused)"

    # 13 - Settings and back while editing
    Send-ToNoto @() 0x0D
    Set-EditorText 'Unsaved across settings'
    Send-ToNoto @(0x11) 0xBC
    $settings = Visible-Id 'SettingsRoot'
    $stayed = (Editors).Count -eq 1 -and (Editor-Value) -eq 'Unsaved across settings'   # #386: the drawer is untouched while Settings is open
    Send-ToNoto @() 0x1B
    $closed = $false; $deadline = (Get-Date).AddSeconds(5); while ((Get-Date) -lt $deadline -and -not $closed) { $closed = (Settings-Hwnd) -eq [IntPtr]::Zero; Start-Sleep -Milliseconds 100 }
    $deadline = (Get-Date).AddSeconds(3); while ((Get-Date) -lt $deadline -and [NotoVal.Win32]::GetForegroundWindow() -ne $script:noto.Hwnd) { Start-Sleep -Milliseconds 100 }
    Add-Result $run '13 Ctrl+, from the editor opens the Settings window beside it, the editor untouched; Escape closes the window, and the editor has its text and the focus' ($settings -and $stayed -and $closed -and (Editor-Value) -eq 'Unsaved across settings' -and (Focused) -match 'id=NoteEditor') "settings=$settings untouched=$stayed closed=$closed value=$(Editor-Value) focus=$(Focused)"

    # 14 - Ctrl+W saves and hides; shown again, still editing
    $editing = (Get-RowTitle (Cards)[0].Current.Name)
    Send-ToNoto @(0x11) 0x57
    Start-Sleep -Milliseconds 800
    $hidden = -not [NotoVal.Win32]::IsWindowVisible($script:noto.Hwnd)
    $saved = (Stored $A) -eq 'Unsaved across settings'
    Bring-Forward
    Add-Result $run '14 Ctrl+W saves and hides; shown again, still editing it' ($hidden -and $saved -and (Editors).Count -eq 1 -and (Editor-Value) -eq 'Unsaved across settings') "card=$editing hidden=$hidden db=$(Stored $A) editors=$((Editors).Count) focus=$(Focused)"

    # 15 - Back while editing saves, then the folder list
    Set-EditorText 'Saved by Back'
    (Find-ById 'BackButton').GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep -Milliseconds 800
    Add-Result $run '15 Back saves, then the folder list with focus on the folder' ((Stored $A) -eq 'Saved by Back' -and (Visible-Id 'FolderList') -and (Focused) -match 'ListItem\|.*name=Stack') "db=$(Stored $A) focus=$(Focused)"

    # 16 - the folder list still works
    Send-ToNoto @(0x10) 0x79
    $menu = Menu-Items
    Send-ToNoto @() 0x1B
    Send-ToNoto @(0x11) 0x4E
    Add-Result $run '16 folder menu (Open, Rename, Copy link, New folder); Ctrl+N focuses the name box' (($menu -join ',') -eq 'Open,Rename,New folder,Pin,Reorder,Duplicate,Copy link,Export as Markdown…,Delete' -and (Focused) -match 'id=FolderNameInput') "menu=$($menu -join ',') focus=$(Focused)"

    # 17 - named actions: on the list + makes a folder and New note a note; in a folder New note and Back
    $onList = (Find-ById 'NewFolderButton').Current.Name; $noteOnList = (Find-ById 'FoldersNewNoteButton').Current.Name
    Add-Result $run '17 on the folder list + is named New folder, and New note is New note' ($onList -eq 'New folder' -and $noteOnList -eq 'New note') "+=$onList note=$noteOnList"
    Enter-Folder
    $new = Find-ById 'NewNoteButton'; $back = Find-ById 'BackButton'
    Add-Result $run '17 New note and Back are named' ($new.Current.Name -eq 'New note' -and $back.Current.Name -eq 'Back to folders') "new=$($new.Current.Name) back=$($back.Current.Name)"

    # 19 - Ctrl+Shift+M on a card: no recent yet, All folders without the card's own; choose one
    $card = Card 'Filler 4'
    $card.SetFocus(); Start-Sleep -Milliseconds 300
    $before = ActiveCount
    Send-ToNoto @(0x11, 0x10) 0x4D
    $top = Menu-Items
    Expand 'All folders'
    $all = @(Menu-Items | Where-Object { $_ -notin $top })
    Choose 'Elsewhere'
    $id4 = [string](Sql $script:data "SELECT Id FROM Notes WHERE Content = 'Filler 4'" -Scalar)
    Add-Result $run '19 Ctrl+Shift+M: All folders without its own; choosing one moves it; focus stays' (($top -join ',') -eq 'All folders,New folder…' -and ($all -join ',') -eq 'Elsewhere' -and (FolderOf $id4) -eq $Elsewhere -and (ActiveCount) -eq $before - 1 -and -not (Card 'Filler 4') -and (Focused) -match 'ListItem') "top=$($top -join ',') all=$($all -join ',') folder=$(FolderOf $id4) notes=$before->$(ActiveCount) focus=$(Focused)"

    # 20 - the card menu's Move to: the recent folder first
    $card = Card 'Filler 5'
    $card.SetFocus(); Start-Sleep -Milliseconds 300
    Send-ToNoto @(0x10) 0x79
    Expand 'Move to'
    $sub = @(Menu-Items | Where-Object { $_ -notin 'Edit', 'New note', 'Duplicate', 'Move to', 'Move to the Recycle Bin' })
    Choose 'Elsewhere'
    $id5 = [string](Sql $script:data "SELECT Id FROM Notes WHERE Content = 'Filler 5'" -Scalar)
    Add-Result $run '20 the card menu''s Move to lists the recent folder first; choosing it moves the card' ($sub[0] -eq 'Elsewhere' -and (FolderOf $id5) -eq $Elsewhere -and -not (Card 'Filler 5')) "sub=$($sub -join ',') folder=$(FolderOf $id5) focus=$(Focused)"

    # 21 - Ctrl+Shift+M from the editor with unsaved text: saved first, then moved
    Edit-Card 'Filler 6'
    Set-EditorText 'Filler 6, typed then moved'
    Send-ToNoto @(0x11, 0x10) 0x4D
    Choose 'Elsewhere'
    $id6 = [string](Sql $script:data "SELECT Id FROM Notes WHERE Content = 'Filler 6, typed then moved'" -Scalar)
    Add-Result $run '21 Ctrl+Shift+M from the editor saves the text, then moves the card' ($id6 -ne '' -and (FolderOf $id6) -eq $Elsewhere -and (Editors).Count -eq 0 -and (Focused) -match 'ListItem') "id=$id6 folder=$(FolderOf $id6) editors=$((Editors).Count) focus=$(Focused)"

    # 22 - Pin and Unpin from the card menu
    $id7 = IdOf 'Filler 7'
    (Card 'Filler 7').SetFocus(); Start-Sleep -Milliseconds 300
    Send-ToNoto @(0x10) 0x79
    Choose 'Pin'
    $first = (Get-RowTitle (Cards)[0].Current.Name)
    Add-Result $run '22 Pin from the menu: first, stored, help text Pinned, focus on it' ($first -eq 'Filler 7' -and (Flag $id7 'IsPinned') -eq 1 -and (Card-Help 'Filler 7') -match 'Pinned' -and (Focused-Name) -eq 'Filler 7') "first=$first pinned=$(Flag $id7 'IsPinned') help=$(Card-Help 'Filler 7') focus=$(Focused)"
    Send-ToNoto @(0x10) 0x79
    $menu = Menu-Items
    Choose 'Unpin'
    $first = (Get-RowTitle (Cards)[0].Current.Name)
    Add-Result $run '22 ... the menu then offers Unpin, which returns it to its place' (($menu -contains 'Unpin') -and -not ($menu -contains 'Pin') -and $first -ne 'Filler 7' -and (Flag $id7 'IsPinned') -eq 0 -and (Focused-Name) -eq 'Filler 7') "menu=$($menu -join ',') first=$first focus=$(Focused)"

    # 23 - Ctrl+Alt+Left / Right on the focused card
    Send-ToNoto @(0x11, 0x12) 0x25
    $folded = (Flag $id7 'IsFolded') -eq 1; $help = Focused-Help; $name = Focused-Name
    $said = $AE::FocusedElement.Current.Name   # #201: the state in the name itself, which is all Narrator reads
    Send-ToNoto @(0x11, 0x12) 0x27
    $saidAfter = $AE::FocusedElement.Current.Name
    Add-Result $run '23 Ctrl+Alt+Left folds, Ctrl+Alt+Right unfolds: stored, help text, title and focus kept; the name says Folded, then not' ($folded -and $help -match 'Folded' -and $name -eq 'Filler 7' -and $said -ceq 'Filler 7, Folded' -and $saidAfter -ceq 'Filler 7' -and (Flag $id7 'IsFolded') -eq 0 -and (Focused-Name) -eq 'Filler 7' -and (Focused-Help) -notmatch 'Folded') "folded=$folded help=$help name='$said' then '$saidAfter' unfolded=$((Flag $id7 'IsFolded') -eq 0) focus=$(Focused)"

    # 24 - Fold and Unfold from the menu
    Send-ToNoto @(0x10) 0x79
    Choose 'Fold'
    $viaMenu = (Flag $id7 'IsFolded') -eq 1
    Send-ToNoto @(0x10) 0x79
    $menu = Menu-Items
    Choose 'Unfold'
    Add-Result $run '24 Fold and Unfold from the card menu' ($viaMenu -and ($menu -contains 'Unfold') -and (Flag $id7 'IsFolded') -eq 0 -and (Focused-Name) -eq 'Filler 7') "folded=$viaMenu menu=$($menu -join ',') focus=$(Focused)"

    # 25 - fold from the editor with unsaved text
    Edit-Card 'Filler 7'
    Set-EditorText 'Filler 7 typed then folded'
    Send-ToNoto @(0x11, 0x12) 0x25
    Add-Result $run '25 Ctrl+Alt+Left in the editor saves, folds, leaves editing, the card focused' ((Stored $id7) -eq 'Filler 7 typed then folded' -and (Flag $id7 'IsFolded') -eq 1 -and (Editors).Count -eq 0 -and (Focused-Name) -eq 'Filler 7 typed then folded') "db=$(Stored $id7) folded=$(Flag $id7 'IsFolded') editors=$((Editors).Count) focus=$(Focused)"

    # 26 - editing a folded card unfolds it
    Send-ToNoto @() 0x0D
    Add-Result $run '26 Enter on a folded card unfolds it (stored) and edits its whole text' ((Flag $id7 'IsFolded') -eq 0 -and (Editors).Count -eq 1 -and (Editor-Value) -eq 'Filler 7 typed then folded') "folded=$(Flag $id7 'IsFolded') value=$(Editor-Value)"
    Send-ToNoto @() 0x1B

    # 27 - fold all and unfold all
    $total = ActiveCount
    Send-ToNoto @(0x11, 0x12, 0x10) 0x25
    $foldedAll = [int](Sql $script:data 'SELECT COUNT(*) FROM Notes WHERE FolderId = $f AND DeletedAt IS NULL AND IsFolded = 1' @{ '$f' = $FolderId } -Scalar)
    $keptFocus = Focused-Name
    Send-ToNoto @(0x11, 0x12, 0x10) 0x27
    $stillFolded = [int](Sql $script:data 'SELECT COUNT(*) FROM Notes WHERE FolderId = $f AND DeletedAt IS NULL AND IsFolded = 1' @{ '$f' = $FolderId } -Scalar)
    $elsewhereFolded = [int](Sql $script:data 'SELECT COUNT(*) FROM Notes WHERE FolderId = $f AND IsFolded = 1' @{ '$f' = $Elsewhere } -Scalar)
    Add-Result $run '27 Ctrl+Alt+Shift+Left folds every card here (not elsewhere), focus kept; Right unfolds all' ($foldedAll -eq $total -and $keptFocus -eq 'Filler 7 typed then folded' -and $stillFolded -eq 0 -and $elsewhereFolded -eq 0) "folded=$foldedAll/$total focus=$keptFocus after=$stillFolded elsewhere=$elsewhereFolded"

    # 28 - pin a folded card, then unpin
    Send-ToNoto @(0x11, 0x12) 0x25
    Send-ToNoto @(0x10) 0x79
    Choose 'Pin'
    $first = (Get-RowTitle (Cards)[0].Current.Name)
    $both = (Flag $id7 'IsPinned') -eq 1 -and (Flag $id7 'IsFolded') -eq 1
    Send-ToNoto @(0x10) 0x79
    Choose 'Unpin'
    Add-Result $run '28 a folded card pinned stays folded and first; unpinned, still folded' ($both -and $first -eq 'Filler 7 typed then folded' -and (Flag $id7 'IsPinned') -eq 0 -and (Flag $id7 'IsFolded') -eq 1 -and (Card-Help 'Filler 7 typed then folded') -match 'Folded') "first=$first both=$both pinned=$(Flag $id7 'IsPinned') folded=$(Flag $id7 'IsFolded') focus=$(Focused)"
    Send-ToNoto @(0x11, 0x12) 0x27

    # 29 - far down the scrolled stack
    $list = Find-ById 'NoteList'
    $list.GetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern).SetScrollPercent(-1, 100); Start-Sleep -Milliseconds 800
    $last = Cards | Where-Object { $_.Current.Name -like 'Filler *' } | Select-Object -Last 1
    $lastName = Get-RowTitle $last.Current.Name
    $last.SetFocus(); Start-Sleep -Milliseconds 300
    Send-ToNoto @(0x11, 0x12) 0x25
    $idLast = IdOf $lastName
    Add-Result $run '29 far down the scrolled stack, the focused card folds, keeps focus, and its container says Folded' ($idLast -ne '' -and (Flag $idLast 'IsFolded') -eq 1 -and (Focused-Name) -eq $lastName -and (Focused-Help) -match 'Folded') "card=$lastName folded=$(Flag $idLast 'IsFolded') help=$(Focused-Help) focus=$(Focused)"
    Send-ToNoto @(0x11, 0x12) 0x27
    $list.GetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern).SetScrollPercent(-1, 0); Start-Sleep -Milliseconds 500

    # 30 - the folder menu's Pin and Unpin
    (Find-ById 'BackButton').GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep -Milliseconds 800
    # The folder rows' note counts (#147) are read again on the way back: cases 19-21 moved notes out of Stack, so its
    # count has changed since the folder list was first shown.
    $rows = @((Find-ById 'FolderList').FindAll($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::ControlTypeProperty, $CT::ListItem)))
    $count = ActiveCount; $help = ($rows | Where-Object { (Get-RowTitle $_.Current.Name) -eq 'Stack' }).Current.HelpText
    Add-Result $run '30 back on the folder list, Stack says its current note count, changed since the start' ($count -ne $countAtStart -and $help -eq $(if ($count -eq 1) { '1 note' } else { "$count notes" })) "help='$help' active now=$count at start=$countAtStart"
    $rows = @((Find-ById 'FolderList').FindAll($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::ControlTypeProperty, $CT::ListItem)))
    ($rows | Where-Object { (Get-RowTitle $_.Current.Name) -eq 'Elsewhere' }).SetFocus(); Start-Sleep -Milliseconds 300
    Send-ToNoto @(0x10) 0x79
    Choose 'Pin'
    $firstFolder = @((Find-ById 'FolderList').FindAll($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::ControlTypeProperty, $CT::ListItem)))[0].Current.Name | ForEach-Object { Get-RowTitle $_ }
    $pinnedHelp = Focused-Help; $pinnedFocus = Focused-Name
    Send-ToNoto @(0x10) 0x79
    Choose 'Unpin'
    $firstAfter = @((Find-ById 'FolderList').FindAll($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::ControlTypeProperty, $CT::ListItem)))[0].Current.Name | ForEach-Object { Get-RowTitle $_ }
    Add-Result $run '30 folder Pin: first, help text Pinned, focus follows; Unpin returns it' ($firstFolder -eq 'Elsewhere' -and $pinnedHelp -match 'Pinned' -and $pinnedFocus -eq 'Elsewhere' -and $firstAfter -eq 'Stack' -and (Focused-Name) -eq 'Elsewhere') "first=$firstFolder help=$pinnedHelp focus=$pinnedFocus after=$firstAfter now=$(Focused)"
    Enter-Folder

    # 31 - Ctrl+Alt+Shift+Up on a focused card
    $wasAbove = Above 'Filler 8' 'Filler 9'
    (Card 'Filler 9').SetFocus(); Start-Sleep -Milliseconds 300
    Send-ToNoto @(0x11, 0x12, 0x10) 0x26
    Add-Result $run '31 Ctrl+Alt+Shift+Up moves the card above the one before; focus stays; nothing edits' ($wasAbove -and (Above 'Filler 9' 'Filler 8') -and (Focused-Name) -eq 'Filler 9' -and (Editors).Count -eq 0) "before=$wasAbove now=$(Above 'Filler 9' 'Filler 8') focus=$(Focused) editors=$((Editors).Count)"

    # 32 - Ctrl+Alt+Shift+Down in the editor keeps editing and the text; autosave writes it, so the order is read by it
    $id10 = IdOf 'Filler 10'
    Edit-Card 'Filler 10'
    Set-EditorText 'Filler 10 unsaved while moving'
    Send-ToNoto @(0x11, 0x12, 0x10) 0x28
    $written = Stored-Becomes $id10 'Filler 10 unsaved while moving'
    Add-Result $run '32 Ctrl+Alt+Shift+Down in the editor: moved down, still editing, text kept and written by autosave, focus in it' ((Above 'Filler 11' 'Filler 10 unsaved while moving') -and $written -and (Editors).Count -eq 1 -and (Editor-Value) -eq 'Filler 10 unsaved while moving' -and (Focused) -match 'id=NoteEditor') "moved=$(Above 'Filler 11' 'Filler 10 unsaved while moving') value=$(Editor-Value) db=$(Stored $id10) focus=$(Focused)"
    Send-ToNoto @() 0x1B

    # 33 - Move to top and Move to bottom from the card menu
    (Card 'Filler 12').SetFocus(); Start-Sleep -Milliseconds 300
    Send-ToNoto @(0x10) 0x79
    Expand 'Reorder'
    Choose 'Move to top'
    $top = (Order)[0]; $focusTop = Focused-Name
    Send-ToNoto @(0x10) 0x79
    Expand 'Reorder'
    Choose 'Move to bottom'
    $bottom = (Order)[-1]
    Add-Result $run '33 Move to top, then Move to bottom, from the card menu; focus follows' ($top -eq 'Filler 12' -and $focusTop -eq 'Filler 12' -and $bottom -eq 'Filler 12' -and (Focused-Name) -eq 'Filler 12') "top=$top bottom=$bottom focus=$(Focused)"

    # 34 - the pin boundary
    $firstName = (Get-RowTitle (Cards)[0].Current.Name)
    (Card $firstName).SetFocus(); Start-Sleep -Milliseconds 300
    Send-ToNoto @(0x10) 0x79
    Choose 'Pin'
    $nextName = (Get-RowTitle (Cards)[1].Current.Name)
    (Card $nextName).SetFocus(); Start-Sleep -Milliseconds 300
    $before = (Order) -join '|'
    Send-ToNoto @(0x11, 0x12, 0x10) 0x26
    Add-Result $run '34 the first unpinned card does not rise above a pinned one; nothing is written' (((Order) -join '|') -eq $before -and (Focused-Name) -eq $nextName) "pinned=$firstName unpinned=$nextName unchanged=$(((Order) -join '|') -eq $before) focus=$(Focused)"
    (Card $firstName).SetFocus(); Start-Sleep -Milliseconds 300
    Send-ToNoto @(0x10) 0x79
    Choose 'Unpin'

    # 35 - at an edge the menu's move is disabled
    (Cards)[0].SetFocus(); Start-Sleep -Milliseconds 300
    Send-ToNoto @(0x10) 0x79
    Expand 'Reorder'
    $topEnabled = Menu-Enabled 'Move to top'; $bottomEnabled = Menu-Enabled 'Move to bottom'
    Close-Menu
    Add-Result $run '35 on the first card, Move to top is disabled and Move to bottom is not' (-not $topEnabled -and $bottomEnabled) "top=$topEnabled bottom=$bottomEnabled"

    # 36 - folders: Ctrl+Alt+Shift+Down, the menu's Move to top, and Ctrl+Down still enters
    (Find-ById 'BackButton').GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep -Milliseconds 800
    $start = (Folder-Rows) -join ','
    Send-ToNoto @(0x11, 0x12, 0x10) 0x28
    $afterKey = (Folder-Rows) -join ','; $keyFocus = Focused-Name
    Send-ToNoto @(0x10) 0x79
    Expand 'Reorder'
    Choose 'Move to top'
    $afterMenu = (Folder-Rows) -join ','
    Send-ToNoto @(0x11) 0x28
    $entered = Visible-Id 'BackButton'
    Add-Result $run '36 a folder moves by key and by menu, focus follows; Ctrl+Down still enters' ($start -eq 'Stack,Elsewhere' -and $afterKey -eq 'Elsewhere,Stack' -and $keyFocus -eq 'Stack' -and $afterMenu -eq 'Stack,Elsewhere' -and $entered) "start=$start key=$afterKey focus=$keyFocus menu=$afterMenu entered=$entered"

    # 37 - drag a card above another
    $o = Order
    $mover = $o[3]; $target = $o[1]
    $from = Grip (Card $mover); $to = UpperEdge (Card $target)
    Drag-To $from[0] $from[1] $to[0] $to[1]
    $after = Order
    Add-Result $run '37 dragging a card above another lands it there, stored, focused' ($after[1] -eq $mover -and $after[2] -eq $target -and (Focused-Name) -eq $mover) "mover=$mover target=$target order=$(($after | Select-Object -First 5) -join ',') focus=$(Focused)"

    # 38 - dropping where it was writes nothing
    $before = Orders
    $c = Card $after[2]; $g = Grip $c
    Drag-To $g[0] $g[1] ($g[0] + 30) ($g[1] + 2)
    Add-Result $run '38 dropping a card where it was writes nothing' ((Orders) -eq $before) "unchanged=$((Orders) -eq $before) focus=$(Focused)"

    # 39 - an unpinned card above a pinned one is refused
    $o = Order
    (Card $o[0]).SetFocus(); Start-Sleep -Milliseconds 300
    Send-ToNoto @(0x10) 0x79
    Choose 'Pin'
    $before = Orders; $beforeOrder = (Order) -join '|'
    $from = Grip (Card $o[3]); $to = UpperEdge (Card $o[0])
    Drag-To $from[0] $from[1] $to[0] $to[1]
    $snapped = (Cards | Select-Object -First 4 | ForEach-Object { Get-RowTitle $_.Current.Name }) -join '|'
    Add-Result $run '39 an unpinned card dragged above a pinned one is refused: nothing written, the stack snaps back' ((Orders) -eq $before -and ((Order) -join '|') -eq $beforeOrder -and $snapped -eq (((Order) | Select-Object -First 4) -join '|')) "unchanged=$((Orders) -eq $before) shown=$snapped focus=$(Focused)"
    (Card $o[0]).SetFocus(); Start-Sleep -Milliseconds 300
    Send-ToNoto @(0x10) 0x79
    Choose 'Unpin'

    # 40 - drag the card being edited
    $o = Order
    $editingName = $o[4]
    $editId = IdOf $editingName
    Edit-Card $editingName
    Set-EditorText "$editingName, unsaved while dragged"
    $card = Cards | Where-Object { (Get-RowTitle $_.Current.Name) -eq $editingName } | Select-Object -First 1
    $from = Grip $card; $to = UpperEdge (Card $o[2])
    Drag-To $from[0] $from[1] $to[0] $to[1]
    $written = Stored-Becomes $editId "$editingName, unsaved while dragged"
    $after = Order
    Add-Result $run '40 the card being edited moves and keeps editing with its text, written by autosave' ($after[2] -eq "$editingName, unsaved while dragged" -and $written -and (Editors).Count -eq 1 -and (Editor-Value) -eq "$editingName, unsaved while dragged") "order=$(($after | Select-Object -First 5) -join ',') editors=$((Editors).Count) value=$(Editor-Value) db=$(Stored $editId)"
    Send-ToNoto @() 0x1B

    # 41 - far down the scrolled stack
    $list = Find-ById 'NoteList'
    $list.GetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern).SetScrollPercent(-1, 100); Start-Sleep -Milliseconds 800
    $o = @(Order | Where-Object { $_ -like 'Filler *' })
    $mover = $o[-1]; $target = $o[-3]
    $from = Grip (Card $mover); $to = UpperEdge (Card $target)
    Drag-To $from[0] $from[1] $to[0] $to[1]
    $after = @(Order | Where-Object { $_ -like 'Filler *' })
    Add-Result $run '41 far down the scrolled stack, a dragged card lands where dropped' ($after[-3] -eq $mover -and $after[-2] -eq $target) "mover=$mover target=$target tail=$(($after | Select-Object -Last 4) -join ',') focus=$(Focused)"
    $list.GetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern).SetScrollPercent(-1, 0); Start-Sleep -Milliseconds 500

    # 43 - one click on a card still edits it
    $c = (Cards)[2]; $name = Get-RowTitle $c.Current.Name; $xy = Centre $c
    Fence $xy[0] $xy[1]
    [void][NotoVal.Win32]::SetCursorPos($xy[0], $xy[1]); Start-Sleep -Milliseconds 150
    [NotoVal.Win32]::mouse_event(2, 0, 0, 0, [IntPtr]::Zero); [NotoVal.Win32]::mouse_event(4, 0, 0, 0, [IntPtr]::Zero); Start-Sleep -Milliseconds 900
    Add-Result $run '43 one click on a card still edits it' ((Editors).Count -eq 1 -and (Editor-Value) -eq $name -and (Focused) -match 'id=NoteEditor') "card=$name editors=$((Editors).Count) value=$(Editor-Value)"
    Send-ToNoto @() 0x1B

    # 42 - a folder dragged above another, then back
    (Find-ById 'BackButton').GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep -Milliseconds 800
    $rows = @((Find-ById 'FolderList').FindAll($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::ControlTypeProperty, $CT::ListItem)))
    $start = (Folder-Rows) -join ','
    $from = Grip ($rows | Where-Object { (Get-RowTitle $_.Current.Name) -eq 'Elsewhere' }); $to = UpperEdge ($rows | Where-Object { (Get-RowTitle $_.Current.Name) -eq 'Stack' })
    Drag-To $from[0] $from[1] $to[0] $to[1]
    $moved = (Folder-Rows) -join ','; $movedFocus = Focused-Name
    $rows = @((Find-ById 'FolderList').FindAll($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::ControlTypeProperty, $CT::ListItem)))
    $from = Grip ($rows | Where-Object { (Get-RowTitle $_.Current.Name) -eq 'Stack' }); $to = UpperEdge ($rows | Where-Object { (Get-RowTitle $_.Current.Name) -eq 'Elsewhere' })
    Drag-To $from[0] $from[1] $to[0] $to[1]
    Add-Result $run '42 a folder dragged above another lands there, focused; and back' ($start -eq 'Stack,Elsewhere' -and $moved -eq 'Elsewhere,Stack' -and $movedFocus -eq 'Elsewhere' -and ((Folder-Rows) -join ',') -eq 'Stack,Elsewhere') "start=$start moved=$moved focus=$movedFocus back=$((Folder-Rows) -join ',')"
    Enter-Folder

    # 44 - no automatic key-tip tooltip while Ctrl is held
    (Cards)[0].SetFocus(); Start-Sleep -Milliseconds 300
    $onStack = @(Hold-Control-Tooltips)
    (Find-ById 'BackButton').GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep -Milliseconds 800
    $onFolders = @(Hold-Control-Tooltips)
    Add-Result $run '44 holding Ctrl shows no automatic key-tip tooltip on the stack or the folder list' (($onStack | Where-Object { $_ -match 'Ctrl' }).Count -eq 0 -and ($onFolders | Where-Object { $_ -match 'Ctrl' }).Count -eq 0) "stack=$($onStack -join ',') folders=$($onFolders -join ',')"

    # 45 - Tab from a folder row reaches the Recycle Bin button; Shift+Tab returns
    $row = @((Find-ById 'FolderList').FindAll($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::ControlTypeProperty, $CT::ListItem)))[0]
    $row.SetFocus(); Start-Sleep -Milliseconds 300
    Send-ToNoto @() 0x09
    $tabbed = Focused
    Send-ToNoto @(0x10) 0x09
    Add-Result $run '45 Tab from a folder row reaches the Recycle Bin button; Shift+Tab returns to the row' ($tabbed -match 'id=RecycleBinButton' -and (Focused) -match 'ListItem') "tab=$tabbed back=$(Focused)"
    Enter-Folder

    # 46 - F7 (#150): a note's colour from the keys, the card's menu and its bar; named in the card's help text
    $firstId = [string](Sql $script:data 'SELECT Id FROM Notes WHERE FolderId = $f AND DeletedAt IS NULL ORDER BY IsPinned DESC, SortOrder, Id LIMIT 1' @{ '$f' = $FolderId } -Scalar)
    $first = (Cards)[0]; $firstName = Get-RowTitle $first.Current.Name
    $first.SetFocus(); Start-Sleep -Milliseconds 300
    Send-ToNoto @(0x11) 0x33   # Ctrl+3
    $byKey = ColourOf $firstId; $helpKey = Card-Help $firstName
    (Card $firstName).SetFocus(); Start-Sleep -Milliseconds 300
    Send-ToNoto @(0x10) 0x79
    Expand 'Colour'
    $palette = @(Menu-Items | Where-Object { $_ -in 'No colour', 'Yellow', 'Green', 'Blue', 'Purple', 'Pink', 'Grey' })
    Pick 'Pink'
    $byMenu = ColourOf $firstId; $helpMenu = Card-Help $firstName
    (Card $firstName).SetFocus(); Start-Sleep -Milliseconds 300
    Send-ToNoto @(0x11) 0x30   # Ctrl+0
    $cleared = ColourOf $firstId; $helpCleared = Card-Help $firstName
    Add-Result $run '46 colour: Ctrl+3 is Blue, the menu lists no colour and the six, Pink from it, Ctrl+0 clears; each named in the help text' ($byKey -eq 'note3' -and $helpKey -match 'Blue' -and ($palette -join ',') -eq 'No colour,Yellow,Green,Blue,Purple,Pink,Grey' -and $byMenu -eq 'note5' -and $helpMenu -match 'Pink' -and $cleared -eq '' -and $helpCleared -notmatch 'Pink|Blue') "key=$byKey help='$helpKey' menu=$($palette -join ',') chosen=$byMenu help='$helpMenu' cleared='$cleared' help='$helpCleared'"
    Edit-Card 'Saved by Back'
    (Find-ById 'CardColorButton').GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep -Milliseconds 600
    Pick 'Green'
    $byBar = ColourOf $A; $editing = (Editors).Count -eq 1 -and (Editor-Value) -eq 'Saved by Back'
    (Editors | Select-Object -First 1).SetFocus(); Start-Sleep -Milliseconds 300
    Send-ToNoto @(0x11) 0x30   # Ctrl+0, in the editor
    $clearedInEditor = ColourOf $A; $stillEditing = (Editors).Count -eq 1 -and (Editor-Value) -eq 'Saved by Back'
    Add-Result $run '46 colour from the card bar (Green) and Ctrl+0 in the editor; the card keeps editing with its text' ($byBar -eq 'note2' -and $editing -and $clearedInEditor -eq '' -and $stillEditing) "bar=$byBar editing=$editing cleared='$clearedInEditor' still editing=$stillEditing"
    Send-ToNoto @() 0x1B

    # 47 - F6 (#149): the card bar's Fold; a folded card's "3 more lines" unfolds it; a one-line note has no pill
    Edit-Card 'Saved by Back'
    Set-EditorText "Saved by Back`rmilk`r`reggs`rbread"
    (Find-ById 'CardFoldButton').GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep -Milliseconds 900
    $foldedByBar = (Flag $A 'IsFolded') -eq 1; $savedText = (Stored $A) -match 'bread'; $left = (Editors).Count -eq 0
    $help = Card-Help 'Saved by Back'
    $pill = (Card 'Saved by Back').FindFirst($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::AutomationIdProperty, 'UnfoldPill'))
    $pillName = if ($pill) { $pill.Current.Name } else { '' }
    if ($pill) { $pill.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep -Milliseconds 900 }
    Add-Result $run '47 the bar folds the card being edited (saved, left); its pill, named for what it hides, unfolds it, focus on the card' ($foldedByBar -and $savedText -and $left -and $help -match 'Folded, 3 lines hidden' -and $pillName -eq 'Unfold, 3 lines hidden' -and (Flag $A 'IsFolded') -eq 0 -and (Card-Help 'Saved by Back') -notmatch 'Folded' -and (Focused-Name) -eq 'Saved by Back') "bar folded=$foldedByBar saved=$savedText left=$left help='$help' pill='$pillName' unfolded=$((Flag $A 'IsFolded') -eq 0) focus=$(Focused)"
    $one = Stored $B   # one line: its title, as renamed by the cases above
    (Card $one).SetFocus(); Start-Sleep -Milliseconds 300
    Send-ToNoto @(0x11, 0x12) 0x25   # Ctrl+Alt+Left
    $onePill = (Card $one).FindFirst($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::AutomationIdProperty, 'UnfoldPill'))
    $oneHelp = Card-Help $one; $oneFolded = (Flag $B 'IsFolded') -eq 1
    Send-ToNoto @(0x11, 0x12) 0x27   # Ctrl+Alt+Right
    Add-Result $run '47 a folded one-line note hides nothing: no pill, help text "Folded"' ($oneFolded -and (-not $onePill -or $onePill.Current.IsOffscreen) -and $oneHelp -eq 'Folded' -and (Flag $B 'IsFolded') -eq 0) "card='$one' folded=$oneFolded pill=$([bool]$onePill) help='$oneHelp' unfolded=$((Flag $B 'IsFolded') -eq 0)"

    # 48 - #189: Move to › New folder…, a name, Enter
    $mover = (Cards | Where-Object { $_.Current.Name -like 'Filler *' } | Select-Object -First 1).Current.Name | ForEach-Object { Get-RowTitle $_ }
    $moverId = IdOf $mover
    $folderCount = [int](Sql $script:data 'SELECT COUNT(*) FROM Folders WHERE DeletedAt IS NULL' -Scalar)
    (Card $mover).SetFocus(); Start-Sleep -Milliseconds 300
    Send-ToNoto @(0x11, 0x10) 0x4D   # Ctrl+Shift+M
    $top = @(Menu-Items)
    Choose 'New folder…'
    $box = Mine-ById 'MoveNewFolderName'
    $boxName = if ($box) { $box.Current.Name } else { '' }
    $boxFocused = (Focused) -match 'id=MoveNewFolderName'
    Send-ToNoto @() 0x0D   # Enter on an empty name
    $refusal = (Mine-ById 'MoveNewFolderNotice')
    $refused = if ($refusal) { $refusal.Current.Name } else { '' }
    $emptyCreatedNone = ([int](Sql $script:data 'SELECT COUNT(*) FROM Folders WHERE DeletedAt IS NULL' -Scalar)) -eq $folderCount
    $box.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue('Cancelled folder'); Start-Sleep -Milliseconds 300
    Send-ToNoto @() 0x1B   # Escape
    $cancelled = (Folders-Named 'Cancelled folder') -eq 0 -and -not (Mine-ById 'MoveNewFolderName') -and (FolderOf $moverId) -eq $FolderId
    (Card $mover).SetFocus(); Start-Sleep -Milliseconds 300
    Send-ToNoto @(0x11, 0x10) 0x4D
    Choose 'New folder…'
    $box = Mine-ById 'MoveNewFolderName'
    $box.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue('Made by Move to'); Start-Sleep -Milliseconds 300
    $before = ActiveCount
    Send-ToNoto @() 0x0D
    $made = [string](Sql $script:data 'SELECT Id FROM Folders WHERE Name = $n AND DeletedAt IS NULL' @{ '$n' = 'Made by Move to' } -Scalar)
    $inside = [int](Sql $script:data 'SELECT COUNT(*) FROM Notes WHERE FolderId = $f AND DeletedAt IS NULL' @{ '$f' = $made } -Scalar)
    $left = -not (Card $mover) -and (ActiveCount) -eq $before - 1; $focusAfter = Focused
    (Find-ById 'BackButton').GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep -Milliseconds 800
    $row = @((Find-ById 'FolderList').FindAll($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::ControlTypeProperty, $CT::ListItem))) | Where-Object { (Get-RowTitle $_.Current.Name) -eq 'Made by Move to' }
    $rowHelp = if ($row) { $row.Current.HelpText } else { '(no row)' }
    Add-Result $run '48 Move to › New folder…: a named box; empty refused, Escape creates nothing; a name and Enter make the folder with the card, which left the stack' ($top[-1] -eq 'New folder…' -and $boxName -eq 'New folder name' -and $boxFocused -and $refused -eq 'A folder name cannot be empty.' -and $emptyCreatedNone -and $cancelled -and $made -ne '' -and (Folders-Named 'Made by Move to') -eq 1 -and (FolderOf $moverId) -eq $made -and $inside -eq 1 -and $left -and $focusAfter -match 'ListItem' -and $rowHelp -eq '1 note') "top=$($top -join ',') box='$boxName' focused=$boxFocused refused='$refused' empty created none=$emptyCreatedNone cancelled=$cancelled made=$made inside=$inside left=$left focus=$focusAfter row='$rowHelp'"
    Enter-Folder

    # 49 - #202: Alt+Shift+arrows, which Narrator leaves alone, fold, unfold and edit the previous or next card
    $card = Stored $B   # one line, as case 47 left it
    (Card $card).SetFocus(); Start-Sleep -Milliseconds 300
    Send-ToNoto @(0x12, 0x10) 0x25   # Alt+Shift+Left
    $folded = (Flag $B 'IsFolded') -eq 1; $help = Focused-Help; $name = Focused-Name
    $others = [int](Sql $script:data 'SELECT COUNT(*) FROM Notes WHERE FolderId = $f AND DeletedAt IS NULL AND IsFolded = 1 AND Id <> $n' @{ '$f' = $FolderId; '$n' = $B } -Scalar)
    Send-ToNoto @(0x12, 0x10) 0x27   # Alt+Shift+Right
    Add-Result $run '49 Alt+Shift+Left folds the focused card (only it), Alt+Shift+Right unfolds it, focus kept' ($folded -and $help -match 'Folded' -and $name -eq $card -and $others -eq 0 -and (Flag $B 'IsFolded') -eq 0 -and (Focused-Name) -eq $card) "folded=$folded help=$help others=$others unfolded=$((Flag $B 'IsFolded') -eq 0) focus=$(Focused)"
    Edit-Card $card
    $typed = "$card folded by Alt+Shift"
    Set-EditorText $typed
    Send-ToNoto @(0x12, 0x10) 0x25   # Alt+Shift+Left, in the editor
    Add-Result $run '49 Alt+Shift+Left in the editor saves, folds, leaves editing, the card focused' ((Stored $B) -eq $typed -and (Flag $B 'IsFolded') -eq 1 -and (Editors).Count -eq 0 -and (Focused-Name) -eq $typed) "db=$(Stored $B) folded=$(Flag $B 'IsFolded') editors=$((Editors).Count) focus=$(Focused)"
    Send-ToNoto @(0x12, 0x10) 0x27   # Alt+Shift+Right
    $o = @(Order); $i = $o.IndexOf($typed); $next = if ($i -ge 0 -and $i + 1 -lt $o.Count) { $o[$i + 1] } else { $null }
    Edit-Card $typed
    Send-ToNoto @(0x12, 0x10) 0x28   # Alt+Shift+Down
    $wentNext = (Editors).Count -eq 1 -and ((Editor-Value) -replace "`r`n?", "`n") -eq ("$next" -replace "`r`n?", "`n"); $nextSaid = Editor-Value
    Send-ToNoto @(0x12, 0x10) 0x26   # Alt+Shift+Up
    Add-Result $run '49 in the editor Alt+Shift+Down edits the next card, Alt+Shift+Up returns to it with its text' ($null -ne $next -and $wentNext -and (Editors).Count -eq 1 -and (Editor-Value) -eq $typed -and (Focused) -match 'id=NoteEditor') "next='$next' got='$nextSaid' back=$(Editor-Value) focus=$(Focused)"
    Send-ToNoto @() 0x1B

    # 50 - #190: More folds all and unfolds all; #339: a double-click does not fold a card
    $menuButton = Find-ById 'NotesMoreButton'
    $menuName = $menuButton.Current.Name
    $total = ActiveCount
    $menuButton.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep -Milliseconds 600
    Choose 'Fold all'
    $foldedAll = [int](Sql $script:data 'SELECT COUNT(*) FROM Notes WHERE FolderId = $f AND DeletedAt IS NULL AND IsFolded = 1' @{ '$f' = $FolderId } -Scalar)
    $menuButton.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep -Milliseconds 600
    $foldOffered = Menu-Enabled 'Fold all'; $unfoldOffered = Menu-Enabled 'Unfold all'
    Choose 'Unfold all'
    $leftFolded = [int](Sql $script:data 'SELECT COUNT(*) FROM Notes WHERE FolderId = $f AND DeletedAt IS NULL AND IsFolded = 1' @{ '$f' = $FolderId } -Scalar)
    $menuButton.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep -Milliseconds 600
    $unfoldAgain = Menu-Enabled 'Unfold all'
    Send-ToNoto @() 0x1B   # closes the menu
    Add-Result $run '50 the header''s More menu folds every card, then unfolds every card; each disabled when it would change nothing' ($menuName -eq 'More' -and $foldedAll -eq $total -and -not $foldOffered -and $unfoldOffered -and $leftFolded -eq 0 -and -not $unfoldAgain) "name=$menuName folded=$foldedAll/$total offered fold=$foldOffered unfold=$unfoldOffered after=$leftFolded unfold again=$unfoldAgain"

    # A one-line card, so its centre is its title. #339: a note card has no double-click of its own, so a double-click edits it
    # (its first click does), once, and folds nothing.
    $c = Cards | Where-Object { $_.Current.Name -like 'Filler *' -and -not $_.Current.IsOffscreen } | Select-Object -First 1
    $name = Get-RowTitle $c.Current.Name; $id = IdOf $name; $xy = Centre $c
    Double-Click $xy[0] $xy[1]
    Start-Sleep -Milliseconds 600
    Add-Result $run '50 a double-click on a card does not fold it: it is edited once, unfolded, and stays editing' ((Flag $id 'IsFolded') -eq 0 -and (Editors).Count -eq 1 -and (Editor-Value) -eq $name -and (Card-Help $name) -notmatch 'Folded') "card=$name folded=$(Flag $id 'IsFolded') editors=$((Editors).Count) value=$(Editor-Value) help='$(Card-Help $name)'"
    Send-ToNoto @() 0x1B

    # In a card already being edited (past the double-click time), a double-click is the editor's.
    Edit-Card $name
    Start-Sleep -Milliseconds 800
    $xy = Centre (Editors | Select-Object -First 1)
    Double-Click $xy[0] $xy[1]
    Add-Result $run '50 a double-click inside the editor of a card being edited neither folds it nor leaves editing' ((Flag $id 'IsFolded') -eq 0 -and (Editors).Count -eq 1 -and (Editor-Value) -eq $name) "folded=$(Flag $id 'IsFolded') editors=$((Editors).Count) value=$(Editor-Value)"
    Send-ToNoto @() 0x1B

    # 51 - #187 (B3, D43): the New note button's menu; New note from clipboard is the tray's path, so a new note holding the text
    $savedClip = Get-Clipboard -Raw
    try {
        $clipText = 'From the clipboard · 48'
        # Emptied with Win32's EmptyClipboard: PowerShell 7's Set-Clipboard -Value $null leaves an empty text on it,
        # which is something Ctrl+V would paste (measured, case 51).
        if (-not ('NotoVal.ClipboardEmpty' -as [type])) {
            Add-Type -Namespace NotoVal -Name ClipboardEmpty -MemberDefinition '[DllImport("user32.dll")] public static extern bool OpenClipboard(IntPtr owner); [DllImport("user32.dll")] public static extern bool EmptyClipboard(); [DllImport("user32.dll")] public static extern bool CloseClipboard();'
        }
        if ([NotoVal.ClipboardEmpty]::OpenClipboard([IntPtr]::Zero)) { [void][NotoVal.ClipboardEmpty]::EmptyClipboard(); [void][NotoVal.ClipboardEmpty]::CloseClipboard() }
        Start-Sleep -Milliseconds 500
        $plus = Find-ById 'NewNoteButton'
        $plus.SetFocus(); Start-Sleep -Milliseconds 300
        Send-ToNoto @(0x10) 0x79
        $plusMenu = Menu-Items
        $offeredEmpty = Menu-Enabled 'New note from clipboard'
        Send-ToNoto @() 0x1B
        Set-Clipboard -Value $clipText; Start-Sleep -Milliseconds 500
        $plus.SetFocus(); Start-Sleep -Milliseconds 300
        Send-ToNoto @(0x10) 0x79
        $offered = Menu-Enabled 'New note from clipboard'
        $before = ActiveCount
        Choose 'New note from clipboard'
        $deadline = (Get-Date).AddSeconds(4)
        while ((Editor-Value) -ne $clipText -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 200 }
        $value = Editor-Value; $editors = (Editors).Count; $focus = Focused; $count = ActiveCount
        Send-ToNoto @() 0x1B
        $stored = IdOf $clipText
        Add-Result $run '51 the New note button''s menu: New note, and New note from clipboard (off when empty); it makes one note holding the text, editing, stored' (($plusMenu -join ',') -eq 'New note,New note from clipboard' -and -not $offeredEmpty -and $offered -and $count -eq $before + 1 -and $editors -eq 1 -and $value -eq $clipText -and $focus -match 'id=NoteEditor' -and $stored -ne '') "menu=$($plusMenu -join ',') empty-offered=$offeredEmpty offered=$offered notes=$before->$count editors=$editors value='$value' focus=$focus stored=$stored"
    }
    finally { if ($null -ne $savedClip) { Set-Clipboard -Value $savedClip } else { Set-Clipboard -Value $null } }

    # 52 - #193: Ctrl+Shift+O toggles between the last two folders; Back's menu and the folder's name list both, the open one ticked
    (Find-ById 'BackButton').GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep -Milliseconds 800
    $other = @((Find-ById 'FolderList').FindAll($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::ControlTypeProperty, $CT::ListItem))) | Where-Object { (Get-RowTitle $_.Current.Name) -eq 'Elsewhere' }
    $other.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select(); $other.SetFocus(); Start-Sleep -Milliseconds 300
    Send-ToNoto @(0x11) 0x28   # Ctrl+Down: Elsewhere, so the history is Elsewhere, Stack
    $opened = Title
    $titles = @(foreach ($i in 1..3) { Send-ToNoto @(0x11, 0x10) 0x4F; Title })   # Ctrl+Shift+O, three times
    $recent = [string](Sql $script:data "SELECT Value FROM Settings WHERE Key = 'workspace.recent-folders'" @{} -Scalar)
    Add-Result $run '52 Ctrl+Shift+O switches to the folder open before, and back, like Alt+Tab; the history is stored' ($opened -eq 'Elsewhere' -and ($titles -join ',') -eq 'Stack,Elsewhere,Stack' -and $recent -eq "$FolderId,$Elsewhere") "opened=$opened titles=$($titles -join ',') stored=$recent"
    (Find-ById 'BackButton').SetFocus(); Start-Sleep -Milliseconds 300
    Send-ToNoto @(0x10) 0x79   # Shift+F10 on Back
    $menu = @(Menu-Items)
    Choose 'Elsewhere'
    $chosen = Title
    (Find-ById 'RecentFoldersButton').GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep -Milliseconds 600
    $chevron = @(Menu-Items)
    $chevronName = (Find-ById 'RecentFoldersButton').Current.Name
    Choose 'Stack'
    Add-Result $run '52 Back''s menu (Shift+F10) and the folder''s name list the open folder, the other one and All folders; choosing one enters it' (($menu -join ',') -eq 'Stack,Elsewhere,All folders' -and $chosen -eq 'Elsewhere' -and ($chevron -join ',') -eq 'Elsewhere,Stack,All folders' -and $chevronName -eq 'Elsewhere, recent folders' -and (Title) -eq 'Stack') "menu=$($menu -join ',') chosen=$chosen chevron=$($chevron -join ',') name=$chevronName now=$(Title)"
    Edit-Card 'Saved by Back'
    Set-EditorText 'Saved by switching'
    Send-ToNoto @(0x11, 0x10) 0x4F   # Ctrl+Shift+O in the editor, within autosave's second
    Add-Result $run '52 Ctrl+Shift+O from the editor saves the card first, then switches' ((Stored $A) -eq 'Saved by switching' -and (Title) -eq 'Elsewhere' -and (Editors).Count -eq 0) "db=$(Stored $A) now=$(Title) editors=$((Editors).Count)"
    Send-ToNoto @(0x11, 0x10) 0x4F
    Edit-Card 'Saved by switching'
    Set-EditorText 'Saved by Back'
    Send-ToNoto @() 0x1B

    # 53 - #232: Duplicate from the card menu and Ctrl+Shift+D; Duplicate from the folder menu
    $c = Cards | Where-Object { (Get-RowTitle $_.Current.Name) -like 'Filler *' -and -not $_.Current.IsOffscreen } | Select-Object -First 1
    $name = Get-RowTitle $c.Current.Name; $id = IdOf $name; $before = ActiveCount
    $c.SetFocus(); Start-Sleep -Milliseconds 300
    Send-ToNoto @(0x10) 0x79   # Shift+F10
    Choose 'Duplicate'
    $copyId = [string](Sql $script:data 'SELECT Id FROM Notes WHERE Content = $c AND Id <> $n AND DeletedAt IS NULL' @{ '$c' = $name; '$n' = $id } -Scalar)
    $ids = @(Sql-Rows 'SELECT Id FROM Notes WHERE FolderId = $f AND DeletedAt IS NULL ORDER BY IsPinned DESC, SortOrder, Id' @{ '$f' = $FolderId })
    $below = $copyId -ne '' -and $ids.IndexOf($id) -ge 0 -and $ids.IndexOf($id) + 1 -eq $ids.IndexOf($copyId)
    $focus = Focused-Name; $editors = (Editors).Count
    Add-Result $run '53 the card menu''s Duplicate: a copy with the same text directly below, not pinned, nothing editing, focus on it' ($below -and (ActiveCount) -eq $before + 1 -and (Stored $copyId) -eq $name -and (Flag $copyId 'IsPinned') -eq 0 -and $editors -eq 0 -and $focus -eq $name) "card=$name copy=$copyId below=$below notes=$before->$(ActiveCount) editors=$editors focus=$focus"
    # Another application may hold this chord for the whole desktop; its press would then act there and never reach Noto.
    $free = [NotoVal.Win32]::RegisterHotKey([IntPtr]::Zero, 0x5653, 0x4006, 0x44)
    if (-not $free) { Add-Invalid $run '53 Ctrl+Shift+D is held by another application on this machine: not pressed' }
    else {
        [void][NotoVal.Win32]::UnregisterHotKey([IntPtr]::Zero, 0x5653)
        Send-ToNoto @(0x11, 0x10) 0x44   # Ctrl+Shift+D
        $same = [int](Sql $script:data 'SELECT COUNT(*) FROM Notes WHERE Content = $c AND DeletedAt IS NULL' @{ '$c' = $name } -Scalar)
        Add-Result $run '53 Ctrl+Shift+D copies the focused card again' ($same -eq 3 -and (ActiveCount) -eq $before + 2 -and (Editors).Count -eq 0) "copies=$same notes=$(ActiveCount) editors=$((Editors).Count)"
    }
    (Find-ById 'BackButton').GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep -Milliseconds 800
    $row = @((Find-ById 'FolderList').FindAll($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::ControlTypeProperty, $CT::ListItem))) | Where-Object { (Get-RowTitle $_.Current.Name) -eq 'Stack' } | Select-Object -First 1
    $row.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select(); $row.SetFocus(); Start-Sleep -Milliseconds 300
    Send-ToNoto @(0x10) 0x79   # Shift+F10
    Choose 'Duplicate'
    $made = [string](Sql $script:data 'SELECT Id FROM Folders WHERE Name = $n AND DeletedAt IS NULL' @{ '$n' = 'Stack copy' } -Scalar)
    $contents = 'SELECT Content FROM Notes WHERE FolderId = $f AND DeletedAt IS NULL ORDER BY IsPinned DESC, SortOrder, Id'
    $originalNotes = @(Sql-Rows $contents @{ '$f' = $FolderId }) -join '|'
    $copiedNotes = if ($made) { @(Sql-Rows $contents @{ '$f' = $made }) -join '|' } else { '' }
    $rows = Folder-Rows
    Add-Result $run '53 the folder menu''s Duplicate: "Stack copy" right after Stack, the same notes in the same order, focus on it' ($made -ne '' -and (Folders-Named 'Stack copy') -eq 1 -and $copiedNotes -eq $originalNotes -and $rows.IndexOf('Stack copy') -eq $rows.IndexOf('Stack') + 1 -and (Focused-Name) -eq 'Stack copy') "made=$made rows=$($rows -join ',') same notes=$($copiedNotes -eq $originalNotes) count=$(@(Sql-Rows $contents @{ '$f' = $made }).Count) focus=$(Focused-Name)"
    Enter-Folder
    # 54 - #242 (C10): Sort by Name, the pinned first; moves refused with the reason; Manual restores the order
    (Card 'Saved by Back').SetFocus(); Start-Sleep -Milliseconds 300
    Send-ToNoto @(0x10) 0x79
    Choose 'Pin'
    $manual = @(Cards | Select-Object -First 10 | ForEach-Object { Get-RowTitle $_.Current.Name })
    $ordersBefore = Orders
    $menuButton = Find-ById 'NotesMoreButton'
    $menuButton.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep -Milliseconds 600
    Expand 'Sort by'
    $sortItems = @(Menu-Items | Where-Object { $_ -in 'Manual', 'Name', 'Date created', 'Date modified' })
    $manualChecked = (Menu-Item 'Manual').GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Current.ToggleState -eq 'On'
    Pick 'Name'
    $shown = @(Cards | Select-Object -First 10 | ForEach-Object { [pscustomobject]@{ Title = Get-RowTitle $_.Current.Name; Pinned = $_.Current.HelpText -match '\bPinned\b' } })
    $pinnedTitles = @($shown | Where-Object Pinned | ForEach-Object Title)
    $rest = [string[]]@($shown | Where-Object { -not $_.Pinned } | ForEach-Object Title)
    # A note with no title has no name to sort by: after the named ones, in their manual order (NoteSorts.Apply).
    $untitled = @('Untitled note', 'Empty note')
    $named = [string[]]@($rest | Where-Object { $_ -notin $untitled }); [Array]::Sort($named, [StringComparer]::CurrentCultureIgnoreCase)
    $expected = [string[]]@(@($named) + @($rest | Where-Object { $_ -in $untitled }))
    $pinnedFirst = ($shown | Select-Object -First $pinnedTitles.Count | Where-Object { -not $_.Pinned }).Count -eq 0
    $storedSort = [string](Sql $script:data 'SELECT NoteSort FROM Folders WHERE Id = $f' @{ '$f' = $FolderId } -Scalar)
    Add-Result $run '54 Sort by › Name: the cards in title order, the pinned one first; stored on the folder; no note written' (($sortItems -join ',') -eq 'Manual,Name,Date created,Date modified' -and $manualChecked -and ($pinnedTitles -contains 'Saved by Back') -and $pinnedFirst -and ($rest -join '|') -eq ($expected -join '|') -and $storedSort -eq 'Name' -and (Orders) -eq $ordersBefore) "items=$($sortItems -join ',') manual checked=$manualChecked shown=$(($shown | ForEach-Object Title) -join '|') pinned first=$pinnedFirst stored=$storedSort orders kept=$((Orders) -eq $ordersBefore)"

    (Card 'Saved by Back').SetFocus(); Start-Sleep -Milliseconds 300
    Send-ToNoto @(0x11, 0x12, 0x10) 0x26   # Ctrl+Alt+Shift+Up
    $refused = Notice
    Send-ToNoto @(0x10) 0x79
    Expand 'Reorder'
    $topOffered = Menu-Enabled 'Move to top'
    Close-Menu
    Add-Result $run '54 sorted, Ctrl+Alt+Shift+Up is refused with the reason and writes nothing; Move to top is disabled' ($refused -eq 'Sorted by name: choose Manual to arrange notes yourself' -and (Orders) -eq $ordersBefore -and -not $topOffered) "notice='$refused' orders kept=$((Orders) -eq $ordersBefore) top offered=$topOffered"

    $menuButton.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep -Milliseconds 600
    Expand 'Sort by'
    Pick 'Manual'
    $back = @(Cards | Select-Object -First 10 | ForEach-Object { Get-RowTitle $_.Current.Name })
    $storedSort = [string](Sql $script:data 'SELECT NoteSort FROM Folders WHERE Id = $f' @{ '$f' = $FolderId } -Scalar)
    Add-Result $run '54 Sort by › Manual: the cards in the order they were before; stored Manual' (($back -join '|') -eq ($manual -join '|') -and $storedSort -eq 'Manual' -and (Orders) -eq $ordersBefore -and (Notice) -eq '') "before=$($manual -join '|') after=$($back -join '|') stored=$storedSort notice='$(Notice)'"
    (Card 'Saved by Back').SetFocus(); Start-Sleep -Milliseconds 300
    Send-ToNoto @(0x10) 0x79
    Choose 'Unpin'
    # 56 - #256 (B26): an empty note's placeholder is the editor's help text, never its value, and only while empty
    (Card 'Saved by Back').SetFocus(); Start-Sleep -Milliseconds 300
    $emptyBefore = [int](Sql $script:data 'SELECT COUNT(*) FROM Notes WHERE FolderId = $f AND DeletedAt IS NULL AND Content = ''''' @{ '$f' = $FolderId } -Scalar)
    Send-ToNoto @(0x11) 0x4E   # Ctrl+N
    $hint = (Editors | Select-Object -First 1).Current.HelpText; $value = Editor-Value
    Set-EditorText 'x'
    $typedHint = (Editors | Select-Object -First 1).Current.HelpText
    Set-EditorText ''
    $backHint = (Editors | Select-Object -First 1).Current.HelpText; $emptied = Editor-Value
    Send-ToNoto @() 0x1B
    $row = $AE::FocusedElement.Current.Name
    $emptyAfter = [int](Sql $script:data 'SELECT COUNT(*) FROM Notes WHERE FolderId = $f AND DeletedAt IS NULL AND Content = ''''' @{ '$f' = $FolderId } -Scalar)
    $leaked = [int](Sql $script:data 'SELECT COUNT(*) FROM Notes WHERE Content LIKE ''%Write something%''' @{} -Scalar)
    $markdownHint = 'Write something… # for a heading, - for a list'
    Add-Result $run '56 a new note''s placeholder is its editor''s help text, not its value; text takes it away, emptying brings it back; left empty, its row is "Empty note"' ($hint -eq $markdownHint -and $value -eq '' -and $typedHint -eq '' -and $backHint -eq $markdownHint -and $emptied -eq '' -and $row -like 'Empty note*' -and $emptyAfter -eq $emptyBefore + 1 -and $leaked -eq 0) "help='$hint' value='$value' typed help='$typedHint' emptied help='$backHint' value='$emptied' row='$row' empty notes=$emptyBefore->$emptyAfter leaked=$leaked"

    # 55 - #273: Move up from the card menu, for a Narrator user who cannot press Ctrl+Alt+Shift+Up
    $order55 = Order
    (Cards)[1].SetFocus(); Start-Sleep -Milliseconds 300
    Send-ToNoto @(0x10) 0x79
    Expand 'Reorder'
    Choose 'Move up'
    $after55 = Order
    (Cards)[0].SetFocus(); Start-Sleep -Milliseconds 300
    Send-ToNoto @(0x10) 0x79
    Expand 'Reorder'
    $upEnabled = Menu-Enabled 'Move up'
    Close-Menu
    Add-Result $run '55 Move up on the second card puts it first in the store; Move up is disabled on the first card' ($after55[0] -eq $order55[1] -and $after55[1] -eq $order55[0] -and -not $upEnabled) "before=$($order55[0..1] -join '|') after=$($after55[0..1] -join '|') up enabled on first=$upEnabled"

    # 57 - #274 (G26): Alt+P pins and unpins a card, from its editor with the unsaved text kept, and a folder
    $card57 = Card 'Saved by Back'
    $card57.SetFocus(); Start-Sleep -Milliseconds 300
    Send-ToNoto @(0x12) 0x50   # Alt+P
    $pinned = Flag $A 'IsPinned'
    $menuOpen = (Menu-Items).Count
    Send-ToNoto @(0x12) 0x50
    Add-Result $run '57 Alt+P on a focused card pins it (store), again unpins; no menu mode' ($pinned -eq 1 -and (Flag $A 'IsPinned') -eq 0 -and $menuOpen -eq 0) "pinned=$pinned then=$(Flag $A 'IsPinned') menu items=$menuOpen"
    Edit-Card 'Saved by Back'
    Set-EditorText 'Typed, not yet saved'
    Send-ToNoto @(0x12) 0x50
    $heldText = Editor-Value
    Add-Result $run '57 Alt+P in the card''s editor pins it and the editor keeps the unsaved text and keeps editing' ((Flag $A 'IsPinned') -eq 1 -and $heldText -eq 'Typed, not yet saved' -and (Editors).Count -eq 1) "pinned=$(Flag $A 'IsPinned') editor=$heldText editors=$((Editors).Count)"
    Send-ToNoto @(0x12) 0x50
    Set-EditorText 'Saved by Back'
    Send-ToNoto @() 0x1B
    Add-Result $run '57 Alt+P in the editor again unpins it' ((Flag $A 'IsPinned') -eq 0) "pinned=$(Flag $A 'IsPinned')"
    (Find-ById 'BackButton').GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep -Milliseconds 800
    $stackRow = @((Find-ById 'FolderList').FindAll($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::ControlTypeProperty, $CT::ListItem))) | Where-Object { (Get-RowTitle $_.Current.Name) -eq 'Stack' } | Select-Object -First 1
    $stackRow.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select(); $stackRow.SetFocus(); Start-Sleep -Milliseconds 300
    Send-ToNoto @(0x12) 0x50
    $folderPinned = [int](Sql $script:data 'SELECT IsPinned FROM Folders WHERE Id = $f' @{ '$f' = $FolderId } -Scalar)
    Send-ToNoto @(0x12) 0x50
    $folderUnpinned = [int](Sql $script:data 'SELECT IsPinned FROM Folders WHERE Id = $f' @{ '$f' = $FolderId } -Scalar)
    Add-Result $run '57 Alt+P on the folder list pins the focused folder (store), again unpins' ($folderPinned -eq 1 -and $folderUnpinned -eq 0) "pinned=$folderPinned then=$folderUnpinned"
    Enter-Folder

    # 60 - #326: the card being edited is 10 lines tall with no scroll bar inside it; the caret keeps its line in view;
    # the mouse wheel over it scrolls the note, then the stack at the note's end; Show full note / Show 10 lines
    $TP60 = [System.Windows.Automation.TextPattern]
    $lines60 = (1..40 | ForEach-Object { 'L{0:D2}' -f $_ }) -join "`n"
    function Editor60 { Editors | Select-Object -First 1 }
    function Line60([string] $Needle) {
        $range = (Editor60).GetCurrentPattern($TP60::Pattern).DocumentRange.FindText($Needle, $false, $false)
        # RichEdit may refuse the rectangle of a line scrolled out of view (0x8000FFFF, seen 2026-12-26): that line is not in view.
        if ($range) { try { @($range.GetBoundingRectangles()) | Select-Object -First 1 } catch { $null } }
    }
    function InView60($Rect) {
        $e = (Editor60).Current.BoundingRectangle
        [bool]($Rect -and $Rect.Y -ge $e.Y - 1 -and $Rect.Y + $Rect.Height -le $e.Y + $e.Height + 1)
    }
    Edit-Card 'Saved by Back'
    Set-EditorText $lines60
    Start-Sleep -Milliseconds 1200
    $endInView = InView60 (Line60 'L40')   # the caret is at the end of the text just set: its line is shown
    Send-ToNoto @(0x11) 0x24               # Ctrl+Home
    $top60 = Line60 'L01'; $second60 = Line60 'L02'
    $pitch60 = if ($top60 -and $second60) { $second60.Y - $top60.Y } else { 0 }
    $height60 = (Editor60).Current.BoundingRectangle.Height
    $tenLines = $pitch60 -gt 0 -and [Math]::Abs($height60 - 10 * $pitch60) -le $pitch60
    $topInView = InView60 $top60
    $lastHidden = -not (InView60 (Line60 'L40'))
    $walker60 = [System.Windows.Automation.TreeWalker]::ControlViewWalker
    $item60 = Editor60
    while ($item60 -and $item60.Current.ControlType.ProgrammaticName -ne $CT::ListItem.ProgrammaticName) { $item60 = $walker60.GetParent($item60) }
    $bars60 = if ($item60) { @($item60.FindAll($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::ControlTypeProperty, $CT::ScrollBar))).Count } else { -1 }
    Add-Result $run '60 a 40-line note being edited: the editor is about 10 lines tall (within a line), shows line 1 and not line 40, its caret line is in view at the end of the text, and the card has no scroll bar element' ($endInView -and $tenLines -and $topInView -and $lastHidden -and $bars60 -eq 0) "line pitch=$([int]$pitch60) editor height=$([int]$height60) caret line in view at end=$endInView top in view=$topInView last hidden=$lastHidden scroll bars in the card=$bars60"

    # the wheel over the note moves the note (#340): from the top, one notch (three lines) takes line 1 out of the view and
    # brings line 4, or a later one, in, and the stack does not move
    $list60 = (Find-ById 'NoteList').GetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern)
    $editorBox = (Editor60).Current.BoundingRectangle
    $over = @([int]($editorBox.X + $editorBox.Width / 2), [int]($editorBox.Y + $editorBox.Height / 2))
    $listTop = $list60.Current.VerticalScrollPercent
    $firstBefore = InView60 (Line60 'L01')
    Fence $over[0] $over[1]
    [void][NotoVal.Win32]::SetCursorPos($over[0], $over[1]); Start-Sleep -Milliseconds 200
    [NotoVal.Win32]::mouse_event(0x0800, 0, 0, [uint32]([uint32]::MaxValue - 119), [IntPtr]::Zero); Start-Sleep -Milliseconds 800
    $firstGone = -not (InView60 (Line60 'L01'))
    $laterShown = @(4..14 | Where-Object { InView60 (Line60 ('L{0:D2}' -f $_)) }).Count -gt 0
    $listTopAfter = $list60.Current.VerticalScrollPercent
    Add-Result $run '60 the mouse wheel over the editor moves the note (line 1 leaves the view, line 4 or a later one appears) and not the stack' ($firstBefore -and $firstGone -and $laterShown -and $listTopAfter -eq $listTop) "line 1 in view before=$firstBefore gone after=$firstGone a later line shown=$laterShown stack scroll=$([Math]::Round($listTop, 2))->$([Math]::Round($listTopAfter, 2))"

    # at the end of the note the wheel is the stack's: with the note scrolled to its end, the last line is as far
    # above the card's bar before and after. One notch: three take the whole card out of view, and its lines with it.
    Send-ToNoto @(0x11) 0x23   # Ctrl+End
    Start-Sleep -Milliseconds 400
    $last60 = Line60 'L40'
    $offsetBefore = $last60.Y - (Find-ById 'CardColorButton').Current.BoundingRectangle.Y
    $listBefore = $list60.Current.VerticalScrollPercent
    Fence $over[0] $over[1]
    [void][NotoVal.Win32]::SetCursorPos($over[0], $over[1]); Start-Sleep -Milliseconds 200
    [NotoVal.Win32]::mouse_event(0x0800, 0, 0, [uint32]([uint32]::MaxValue - 119), [IntPtr]::Zero); Start-Sleep -Milliseconds 850
    $listAfter = $list60.Current.VerticalScrollPercent
    $lastAfter = Line60 'L40'
    $noteKept = $last60 -and $lastAfter -and [Math]::Abs(($lastAfter.Y - (Find-ById 'CardColorButton').Current.BoundingRectangle.Y) - $offsetBefore) -le 1
    Add-Result $run '60 the mouse wheel over the editor at the end of the note scrolls the stack, and the note keeps its lines' ($listAfter -ne $listBefore -and $noteKept) "stack scroll=$([Math]::Round($listBefore, 2))->$([Math]::Round($listAfter, 2)) note kept its lines=$noteKept"

    # typing at the last line keeps the caret visible
    Send-ToNoto @(0x11) 0x23   # Ctrl+End
    Send-ToNoto @(0x10) 0x58   # Shift+X
    $typed = InView60 (Line60 'L40X')
    Add-Result $run '60 typing at the last line of the 10-line card keeps the caret in view' ($typed -and (Editor-Value) -eq ($lines60 + 'X')) "last line in view=$typed value ends X=$((Editor-Value).EndsWith('L40X'))"

    # Show full note: the editor is as tall as the note; the button is renamed; Show 10 lines returns it
    $show = Find-ById 'CardExpandButton'
    $nameBefore = $show.Current.Name
    $show.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep -Milliseconds 1200
    $tall60 = (Editor60).Current.BoundingRectangle.Height
    $nameAfter = (Find-ById 'CardExpandButton').Current.Name
    Add-Result $run '60 Show full note makes the editor taller than 10 lines and the button becomes Show 10 lines' ($nameBefore -eq 'Show full note' -and $nameAfter -eq 'Show 10 lines' -and $tall60 -gt $height60 + $pitch60) "names=$nameBefore->$nameAfter editor height=$([int]$height60)->$([int]$tall60)"
    (Find-ById 'CardExpandButton').GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep -Milliseconds 1200
    $back60 = (Editor60).Current.BoundingRectangle.Height
    $nameBack = (Find-ById 'CardExpandButton').Current.Name
    Add-Result $run '60 Show 10 lines returns the editor to 10 lines, the button to Show full note, and keeps the caret in view' ([Math]::Abs($back60 - $height60) -le 1 -and $nameBack -eq 'Show full note' -and (InView60 (Line60 'L40X'))) "editor height=$([int]$back60) button=$nameBack caret line in view=$(InView60 (Line60 'L40X'))"

    # the button is on a short note's editing card too (#340), enabled, and the expanded state does not outlive the session:
    # expanded now, the note shortened, the button is still there and still says Show 10 lines; edited again it says Show full note
    $show = Find-ById 'CardExpandButton'
    $show.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep -Milliseconds 1000
    Set-EditorText 'Saved by Back'
    Start-Sleep -Milliseconds 1200
    $shortButton = By-Id 'CardExpandButton'
    $shortThere = [bool]($shortButton -and -not $shortButton.Current.IsOffscreen -and $shortButton.Current.IsEnabled)
    $shortName = if ($shortButton) { $shortButton.Current.Name } else { '' }
    Add-Result $run '60 a short note''s editing card has the expand button, present and enabled' ($shortThere -and $shortName -eq 'Show 10 lines') "present and enabled=$shortThere name=$shortName"
    Send-ToNoto @() 0x1B
    Start-Sleep -Milliseconds 800
    Edit-Card 'Saved by Back'
    Start-Sleep -Milliseconds 800
    $freshButton = By-Id 'CardExpandButton'
    $freshThere = [bool]($freshButton -and -not $freshButton.Current.IsOffscreen -and $freshButton.Current.IsEnabled -and $freshButton.Current.Name -eq 'Show full note')
    Send-ToNoto @() 0x1B
    Add-Result $run '60 the card of a one-line note, edited again, has the expand button, collapsed (Show full note)' $freshThere "present, enabled and Show full note=$freshThere"

    # 59 - #325: a press in the drawer outside the card being edited saves it and shows its read view; one in the card does not
    # The stack holds 43 cards, so it has no empty space below them: the places outside the cards are the gutter between the
    # list and the drawer's edge (the pane's padding), the count under the folder's name and the space beside it. The
    # folder's name itself is a button (its folders).
    Edit-Card 'Saved by Back'
    # The bar is a panel, which UI Automation does not list: its blank is between Fold and Delete, which stands at the other end.
    $foldRect = (Find-ById 'CardFoldButton').Current.BoundingRectangle; $deleteRect = (Find-ById 'CardDeleteButton').Current.BoundingRectangle
    $listRect = (Find-ById 'NoteList').Current.BoundingRectangle
    $gap = @([int](($foldRect.Right + $deleteRect.X) / 2), [int]($foldRect.Y + $foldRect.Height / 2))
    Set-EditorText 'Saved by Click 1'
    Click-At $gap[0] $gap[1]
    $inside = (Editors).Count -eq 1 -and (Editor-Value) -eq 'Saved by Click 1'   # (stored or not is the autosave's, a moment after typing)
    Add-Result $run '59 a click on the blank of the card''s bar leaves the card editing with its text' $inside "editors=$((Editors).Count) editor='$(Editor-Value)' db='$(Stored $A)'"
    $targets = [ordered]@{
        'the gutter beside the list' = @([int]($listRect.X + 6), [int]($listRect.Y + $listRect.Height / 2))
        'the count under the folder''s name' = (Centre (Find-ById 'NoteCountText'))
        'the header beside the folder''s name' = @([int]((Find-ById 'SearchButton').Current.BoundingRectangle.X - 12), (Centre (Find-ById 'NoteFolderTitle'))[1])
    }
    $title = 'Saved by Back'   # the card's title while its stored text is still this
    $n = 1
    foreach ($place in $targets.Keys) {
        $n++
        $text = "Saved by Click $n"
        if ((Editors).Count -eq 0) { Edit-Card $title }
        Set-EditorText $text
        $under = $AE::FromPoint([System.Windows.Point]::new($targets[$place][0], $targets[$place][1])).Current
        Click-At $targets[$place][0] $targets[$place][1]
        $title = $text
        Add-Result $run "59 a click on $place saves the card being edited and shows its read view" ((Editors).Count -eq 0 -and (Stored $A) -eq $text -and [bool](Card $text)) "editors=$((Editors).Count) db='$(Stored $A)' read card=$([bool](Card $text)) under the pointer=$($under.ClassName) $($under.Name)"
    }
    Edit-Card $title
    Set-EditorText 'Saved by Back'
    Send-ToNoto @() 0x1B

    # 58 - #323: a folded card that starts editing is unfolded in its view too: no pill, no folded name, stored unfolded
    Edit-Card 'Saved by Back'
    Set-EditorText "Saved by Back`rmilk`r`reggs`rbread"
    Send-ToNoto @(0x11, 0x12) 0x25   # Ctrl+Alt+Left: saves, folds, leaves editing
    $foldedFirst = (Flag $A 'IsFolded') -eq 1 -and (Editors).Count -eq 0 -and (Card-Help 'Saved by Back') -match 'Folded, 3 lines hidden'
    $foldedPill = (Card 'Saved by Back').FindFirst($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::AutomationIdProperty, 'UnfoldPill'))
    $hadPill = [bool]($foldedPill -and -not $foldedPill.Current.IsOffscreen)
    # On the title: a click on the blank between a folded card's title and its pill does nothing until #339.
    $r58 = (Card 'Saved by Back').Current.BoundingRectangle; $xy = @([int]($r58.X + 40), [int]($r58.Y + 20))
    Fence $xy[0] $xy[1]
    [void][NotoVal.Win32]::SetCursorPos($xy[0], $xy[1]); Start-Sleep -Milliseconds 150
    [NotoVal.Win32]::mouse_event(2, 0, 0, 0, [IntPtr]::Zero); [NotoVal.Win32]::mouse_event(4, 0, 0, 0, [IntPtr]::Zero); Start-Sleep -Milliseconds 900
    $editPill = (Card 'Saved by Back').FindFirst($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::AutomationIdProperty, 'UnfoldPill'))
    $pillWhileEditing = [bool]($editPill -and -not $editPill.Current.IsOffscreen)
    $helpWhileEditing = Card-Help 'Saved by Back'
    Add-Result $run '58 a folded card that a click edits shows no "more lines" and no "Folded" in its state, and is stored unfolded' ($foldedFirst -and $hadPill -and (Editors).Count -eq 1 -and -not $pillWhileEditing -and $helpWhileEditing -notmatch 'Folded' -and (Flag $A 'IsFolded') -eq 0) "folded first=$foldedFirst pill when folded=$hadPill editors=$((Editors).Count) pill while editing=$pillWhileEditing help='$helpWhileEditing' stored folded=$(Flag $A 'IsFolded')"
    Send-ToNoto @() 0x1B
    $afterPill = (Card 'Saved by Back').FindFirst($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::AutomationIdProperty, 'UnfoldPill'))
    $helpAfter = Card-Help 'Saved by Back'
    Add-Result $run '58 after Escape the card reads unfolded: no pill, no "Folded" in its state, stored unfolded, its text kept' ((Editors).Count -eq 0 -and -not ($afterPill -and -not $afterPill.Current.IsOffscreen) -and $helpAfter -notmatch 'Folded' -and (Flag $A 'IsFolded') -eq 0 -and (Stored $A) -match 'bread') "editors=$((Editors).Count) pill=$([bool]($afterPill -and -not $afterPill.Current.IsOffscreen)) help='$helpAfter' stored folded=$(Flag $A 'IsFolded') db has text=$((Stored $A) -match 'bread')"
    Edit-Card 'Saved by Back'
    Set-EditorText 'Saved by Back'
    Send-ToNoto @() 0x1B

    # 61 - #337: switching the editing card is quick: Noto.Card switch total <= 120 ms (median of 5), the new editor focused,
    # the old card reading
    $log61 = [NotoVal.DebugLog]::new()
    try {
        Edit-Card 'Saved by Back'
        $before61 = (@($log61.Lines($script:noto.Pid)) | Where-Object { $_ -match 'Noto\.Card switch ' }).Count
        foreach ($step in 1..5) {
            # Ctrl+Alt+Down to the next card, Ctrl+Alt+Up back: the editing card changes each time
            Send-ToNoto @(0x11, 0x12) $(if ($step % 2) { 0x28 } else { 0x26 })
        }
        Start-Sleep -Milliseconds 600
        $lines61 = @(@($log61.Lines($script:noto.Pid)) | Where-Object { $_ -match 'Noto\.Card switch ' } | Select-Object -Skip $before61)
        $totals61 = @($lines61 | ForEach-Object { if ($_ -match 'total=(\d+)') { [int]$Matches[1] } } | Sort-Object)
        $median61 = if ($totals61.Count) { $totals61[[int][Math]::Floor($totals61.Count / 2)] } else { -1 }
        $focused61 = $AE::FocusedElement.Current.AutomationId -eq 'NoteEditor'
        $oneEditor61 = (Editors).Count -eq 1
        $aReads61 = [bool](Card 'Saved by Back') -and -not ((Card 'Saved by Back').FindFirst($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::AutomationIdProperty, 'NoteEditor')))
        $clean61 = -not (@($lines61) -match 'Alpha|Beta|Gamma|Filler|Saved by')
        Add-Result $run '61 switching the editing card five times: Noto.Card switch total is at most 120 ms (median), the new editor is focused, one editor, the old card reads, the trace has no note text' ($totals61.Count -ge 5 -and $median61 -ge 0 -and $median61 -le 120 -and $focused61 -and $oneEditor61 -and $aReads61 -and $clean61) "totals=$($totals61 -join ',') median=$median61 focused editor=$focused61 one editor=$oneEditor61 old card reads=$aReads61 trace without text=$clean61; $($lines61 | Select-Object -First 2 | ForEach-Object { $_ })"
        Send-ToNoto @() 0x1B
    }
    finally { $log61.Dispose() }

    # 62 - #339: the card model. Not being edited a card is at most 5 lines, editing 10; one click edits, a double-click folds
    # nothing, leaving returns to 5; a note with two pictures shows one (its card is no taller than the 5-line cap).
    # Heights are compared with a one-line card's, which has the same chrome: the difference is lines, not pixels.
    $lines62 = (1..40 | ForEach-Object { 'L{0:D2}' -f $_ }) -join "`n"
    function Height62($Card) { if ($Card) { $Card.Current.BoundingRectangle.Height } else { -1 } }
    function Click62($Card) {
        $at = Centre $Card
        Fence $at[0] $at[1]
        [void][NotoVal.Win32]::SetCursorPos($at[0], $at[1]); Start-Sleep -Milliseconds 150
        [NotoVal.Win32]::mouse_event(2, 0, 0, 0, [IntPtr]::Zero); [NotoVal.Win32]::mouse_event(4, 0, 0, 0, [IntPtr]::Zero); Start-Sleep -Milliseconds 900
    }
    Edit-Card 'Saved by Back'
    Set-EditorText $lines62
    Start-Sleep -Milliseconds 1200
    Send-ToNoto @(0x11) 0x24   # Ctrl+Home
    $top62 = Line60 'L01'; $second62 = Line60 'L02'
    $pitch62 = if ($top62 -and $second62) { $second62.Y - $top62.Y } else { 0 }
    Send-ToNoto @() 0x1B       # saves, leaves: the card reads
    Start-Sleep -Milliseconds 1000
    $one62 = Cards | Where-Object { $_.Current.Name -like 'Filler *' -and -not $_.Current.IsOffscreen } | Select-Object -First 1
    $oneHeight62 = Height62 $one62
    $tall62 = Card 'L01'
    $inactive62 = Height62 $tall62
    $fiveLines = $pitch62 -gt 0 -and $oneHeight62 -gt 0 -and [Math]::Abs(($inactive62 - $oneHeight62) - 4 * $pitch62) -le $pitch62
    Add-Result $run '62 a 40-line note''s card, not being edited, is about 5 lines tall (a one-line card plus 4 line pitches, within a line)' $fiveLines "pitch=$([int]$pitch62) one-line card=$([int]$oneHeight62) 40-line card=$([int]$inactive62) extra=$([int]($inactive62 - $oneHeight62)) expected=$([int](4 * $pitch62))"

    Click62 (Card 'L01')
    $editorHeight62 = if (Editors) { (Editor60).Current.BoundingRectangle.Height } else { -1 }
    Add-Result $run '62 one click on the card opens it for editing, the editor about 10 lines tall (within a line)' ((Editors).Count -eq 1 -and $pitch62 -gt 0 -and [Math]::Abs($editorHeight62 - 10 * $pitch62) -le $pitch62) "editors=$((Editors).Count) editor height=$([int]$editorHeight62) 10 lines=$([int](10 * $pitch62))"

    # #340: the note opens at its top, whatever it was left at: line 1 at the editor's top, line 40 out of the view, the caret at 0
    function Top62 {
        $first = Line60 'L01'
        $range = (Editor60).GetCurrentPattern($TP60::Pattern)
        $caret = $range.GetSelection() | Select-Object -First 1
        $atStart = [bool]($caret -and $caret.CompareEndpoints([System.Windows.Automation.Text.TextPatternRangeEndpoint]::Start, $range.DocumentRange, [System.Windows.Automation.Text.TextPatternRangeEndpoint]::Start) -eq 0)
        $atTop = [bool]($first -and [Math]::Abs($first.Y - (Editor60).Current.BoundingRectangle.Y) -le [Math]::Max($pitch62, 1))
        [pscustomobject]@{ Ok = ($atTop -and $atStart -and -not (InView60 (Line60 'L40'))); AtTop = $atTop; AtStart = $atStart }
    }
    $clickTop = Top62
    Add-Result $run '62 a click on a 40-line note opens it at its first line: line 1 at the editor''s top, line 40 out of view, the caret at the start' $clickTop.Ok "line 1 at the top=$($clickTop.AtTop) caret at 0=$($clickTop.AtStart)"
    Send-ToNoto @(0x11) 0x23   # Ctrl+End, so the note is left scrolled to its end
    Send-ToNoto @() 0x1B
    Start-Sleep -Milliseconds 800
    Edit-Card 'L01'            # Enter
    Start-Sleep -Milliseconds 900
    $enterTop = Top62
    Add-Result $run '62 Enter on the card opens it at its first line with the caret at the start, though the note was left at its end' $enterTop.Ok "line 1 at the top=$($enterTop.AtTop) caret at 0=$($enterTop.AtStart)"
    Send-ToNoto @() 0x1B
    Start-Sleep -Milliseconds 800

    $id62 = [string](Sql $script:data "SELECT Id FROM Notes WHERE Content LIKE 'L01%' AND DeletedAt IS NULL" @{} -Scalar)
    $at = Centre (Card 'L01')
    Double-Click $at[0] $at[1]
    Start-Sleep -Milliseconds 800
    Add-Result $run '62 a double-click on the card does not fold it: not folded, one editor, no "Folded" in its help text' ($id62 -ne '' -and (Flag $id62 'IsFolded') -eq 0 -and (Editors).Count -eq 1 -and (Card-Help 'L01') -notmatch 'Folded') "folded=$(Flag $id62 'IsFolded') editors=$((Editors).Count) help='$(Card-Help 'L01')'"

    Send-ToNoto @() 0x1B
    Start-Sleep -Milliseconds 1000
    $again62 = Height62 (Card 'L01')
    Add-Result $run '62 leaving the card (Escape) returns it to its 5-line height' ((Editors).Count -eq 0 -and [Math]::Abs($again62 - $inactive62) -le 1) "editors=$((Editors).Count) height=$([int]$inactive62)->$([int]$again62)"

    # Two tall pictures: both would be about 320 DIPs, far more than the 5-line cap (about 100 DIPs). Written as the note's own
    # text, drawn from the data root's attachments; the card shows the first, cut at the cap.
    Add-Type -AssemblyName System.Drawing
    $attachments62 = Join-Path $script:data 'attachments'; New-Item -ItemType Directory -Force $attachments62 | Out-Null
    $pics62 = '01J00000000000000000000P01', '01J00000000000000000000P02'
    foreach ($p in $pics62) {
        $file = Join-Path $attachments62 "$p.png"
        Assert-UnderRun $run $file
        $bmp = New-Object System.Drawing.Bitmap 160, 320
        try {
            $g = [System.Drawing.Graphics]::FromImage($bmp)
            try { $g.Clear([System.Drawing.Color]::FromArgb(255, 255, 0, 0)) } finally { $g.Dispose() }
            $bmp.Save($file, [System.Drawing.Imaging.ImageFormat]::Png)
        }
        finally { $bmp.Dispose() }
    }
    Send-ToNoto @(0x11) 0x4E   # Ctrl+N
    Start-Sleep -Milliseconds 600
    Set-EditorText ("Pair`n![first]($('attachments/' + $pics62[0] + '.png'))`n![second]($('attachments/' + $pics62[1] + '.png'))")
    Start-Sleep -Milliseconds 1200
    Send-ToNoto @() 0x1B
    Start-Sleep -Milliseconds 2000   # the pictures decode and draw
    $pair62 = Height62 (Card 'Pair')
    Add-Result $run '62 a note with two pictures shows one: its card is no taller than the 5-line card, and taller than a one-line card' ($pair62 -gt 0 -and $pair62 -le $inactive62 + 1 -and $pair62 -gt $oneHeight62 + $pitch62) "pair card=$([int]$pair62) 5-line card=$([int]$inactive62) one-line card=$([int]$oneHeight62)"

    # the 40-line note becomes the one-line "Saved by Back" again, which case 18 edits
    Edit-Card 'L01'
    Set-EditorText 'Saved by Back'
    Start-Sleep -Milliseconds 1200
    Send-ToNoto @() 0x1B

    # 18 - closing while editing saves, then exits cleanly
    Edit-Card 'Saved by Back'
    Set-EditorText 'Saved by close'
    $clean = Stop-Noto $script:noto
    Add-Result $run '18 closing while editing saves, then a clean exit' ($clean -and (Stored $A) -eq 'Saved by close') "clean=$clean db=$(Stored $A)"

    Write-Host '  [NOT RUN] command announcements: UI Automation notification events are not observable from this client'
})
