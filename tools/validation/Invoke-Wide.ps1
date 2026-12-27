#Requires -Version 7.4
<#
.SYNOPSIS
  Folders beside notes (ADR-016, amended for the redesign's phase 7): a wide drawer shows both, choosing a folder opens it,
  Escape and Enter go between the two, and dragging the drawer narrower and wider keeps what is being typed.

.DESCRIPTION
  A fresh isolated data root with four folders and a few notes, the drawer 640 wide. Keys and the pointer reach Noto only
  while it is verifiably the foreground window. About a minute.

     1  it opens with the folders and the last opened folder's notes side by side; no Back, no second search field or New note
     2  Down in the folders opens each one, and the keyboard stays in the folders
     3  Enter goes to the open folder's notes; Escape goes back to it in the folders, both still shown
     4  a new note changes its folder's count beside it at once
     5  typing in the folders' search field shows results where the notes are, the folders staying; Escape brings the notes back
     6  dragged narrower while a note is edited: one surface, the editor with its text, its caret and the keyboard
     7  Back is there again, and dragged wider the folders come back beside the same edited text; undo still undoes it
     8  the Recycle Bin takes the notes' place, the folders staying; a click on the open folder brings the notes back
     9  deleting the open folder opens the next one
    10  renaming the open folder renames it over its notes
    11  a deleted note: Undo stands in New note's place, puts the note back where it was with the keyboard on it, and goes
    12  not taken, Undo goes by itself and the note stays in the bin

.EXAMPLE
  pwsh -NoProfile -File tools/validation/Invoke-Wide.ps1 -NotoExe <path>\Noto.exe
#>
param(
    [Parameter(Mandatory)] [string] $NotoExe,
    [ValidateSet('Light', 'Dark')] [string] $Theme = 'Light'
)
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'NotoValidation.psm1') -Force
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing
if (-not ('NotoVal.Capture' -as [type])) {
    Add-Type -TypeDefinition @'
using System; using System.Runtime.InteropServices;
namespace NotoVal {
    public static class Capture {
        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        // PW_RENDERFULLCONTENT (2): the composited content, which is what a WinUI window draws.
        [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint flags);
    }
}
'@
}
$NotoExe = (Resolve-Path $NotoExe).Path

$run = New-ValidationRun 'wide' -NotoExe $NotoExe
Write-Host "run $($run.Id)  exe $NotoExe"

$AE = [System.Windows.Automation.AutomationElement]
$Scope = [System.Windows.Automation.TreeScope]
$CT = [System.Windows.Automation.ControlType]
$Value = [System.Windows.Automation.ValuePattern]
$Selection = [System.Windows.Automation.SelectionItemPattern]
$Enter = 0x0D; $Escape = 0x1B; $Down = 0x28; $Delete = 0x2E; $F2 = 0x71; $Ctrl = 0x11; $Alt = 0x12; $Backspace = 0x08

function By-Id([string] $Id) { $AE::FromHandle($script:noto.Hwnd).FindFirst($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::AutomationIdProperty, $Id)) }
function Is-Shown([string] $Id) { $e = By-Id $Id; [bool]($e -and -not $e.Current.IsOffscreen) }
function Find-ById([string] $Id) {
    for ($i = 0; $i -lt 50; $i++) { $e = By-Id $Id; if ($e -and -not $e.Current.IsOffscreen) { return $e }; Start-Sleep -Milliseconds 100 }
    throw "no visible element '$Id'"
}
function Rows([string] $List) { @((Find-ById $List).FindAll($Scope::Children, [System.Windows.Automation.PropertyCondition]::new($AE::ControlTypeProperty, $CT::ListItem))) }
function Open-Name { (Find-ById 'NoteFolderTitle').Current.Name }
function Chosen { @(Rows 'FolderList' | Where-Object { $_.GetCurrentPattern($Selection::Pattern).Current.IsSelected } | ForEach-Object { $_.Current.Name })[0] }
function Text { (Find-ById 'NoteEditor').GetCurrentPattern($Value::Pattern).Current.Value }
function Is-Within([string] $Id) {
    $surface = By-Id $Id
    for ($e = $AE::FocusedElement; $e; $e = [System.Windows.Automation.TreeWalker]::RawViewWalker.GetParent($e)) { if ($e -eq $surface) { return $true } }
    $false
}
function Beside { (Is-Shown 'FolderList') -and (Is-Shown 'NoteCountText') }
function Assert-Front { if ([NotoVal.Win32]::GetForegroundWindow() -ne $script:noto.Hwnd) { throw 'refusing to send input: Noto is not the foreground window' } }
function Press([int] $Key, [int[]] $Mods = @(), [int] $Wait = 450) {
    Assert-Front
    $rev = [int[]]$Mods.Clone(); [array]::Reverse($rev)
    [NotoVal.Win32]::Keys(@(@($Mods | ForEach-Object { [NotoVal.Win32]::Vk($_, $false) }) + @([NotoVal.Win32]::Vk($Key, $false), [NotoVal.Win32]::Vk($Key, $true)) + @($rev | ForEach-Object { [NotoVal.Win32]::Vk($_, $true) })))
    Start-Sleep -Milliseconds $Wait
}
function Type-Text([string] $Text) {
    foreach ($ch in $Text.ToCharArray()) { Assert-Front; [NotoVal.Win32]::Keys(@([NotoVal.Win32]::Uni($ch, $false), [NotoVal.Win32]::Uni($ch, $true))); Start-Sleep -Milliseconds 30 }
    Start-Sleep -Milliseconds 400
}
function Assert-Noto([int] $X, [int] $Y) {
    $pt = New-Object NotoVal.Win32+POINT; $pt.X = $X; $pt.Y = $Y
    if ([NotoVal.Win32]::GetAncestor([NotoVal.Win32]::WindowFromPoint($pt), 2) -ne $script:noto.Hwnd) { throw "refusing to click at ($X,$Y): it is not Noto" }
}
function Click($Element) {
    Assert-Front
    $r = $Element.Current.BoundingRectangle; $x = [int]($r.Left + $r.Width / 2); $y = [int]($r.Top + $r.Height / 2)
    Assert-Noto $x $y
    [void][NotoVal.Win32]::SetCursorPos($x, $y); Start-Sleep -Milliseconds 120
    [NotoVal.Win32]::mouse_event(2, 0, 0, 0, [IntPtr]::Zero); Start-Sleep -Milliseconds 50; [NotoVal.Win32]::mouse_event(4, 0, 0, 0, [IntPtr]::Zero)
    Start-Sleep -Milliseconds 700
}
function Drag-Edge([int] $By) {
    <# The drawer's inner edge by $By DIP: wider is positive. It is at the right of the screen, so its left edge moves. #>
    Assert-Front
    $r = New-Object NotoVal.Capture+RECT; [void][NotoVal.Capture]::GetWindowRect($script:noto.Hwnd, [ref] $r)
    $scale = [NotoVal.Win32]::GetDpiForWindow($script:noto.Hwnd) / 96.0
    $x = $r.L + [int](11 * $scale); $y = [int](($r.T + $r.B) / 2)
    Assert-Noto $x $y
    [void][NotoVal.Win32]::SetCursorPos($x, $y); Start-Sleep -Milliseconds 200
    [NotoVal.Win32]::mouse_event(2, 0, 0, 0, [IntPtr]::Zero); Start-Sleep -Milliseconds 200
    foreach ($step in 1..10) { [void][NotoVal.Win32]::SetCursorPos($x - [int]($By * $scale * $step / 10), $y); Start-Sleep -Milliseconds 40 }
    [NotoVal.Win32]::mouse_event(4, 0, 0, 0, [IntPtr]::Zero); Start-Sleep -Milliseconds 900
}
function Shot([string] $Name) {
    $r = New-Object NotoVal.Capture+RECT; [void][NotoVal.Capture]::GetWindowRect($script:noto.Hwnd, [ref]$r)
    $bmp = New-Object System.Drawing.Bitmap ($r.R - $r.L), ($r.B - $r.T)
    $g = [System.Drawing.Graphics]::FromImage($bmp); $dc = $g.GetHdc()
    try { [void][NotoVal.Capture]::PrintWindow($script:noto.Hwnd, $dc, 2) } finally { $g.ReleaseHdc($dc); $g.Dispose() }
    $bmp.Save((Join-Path $run.Root "$Name.png")); $bmp.Dispose()
}

exit (Invoke-IsolatedRun $run -Title 'Wide' -Body {
    Assert-ChordFree $run
    $target = Start-TargetApp $run
    $data = Join-Path $run.Root 'data'; New-Item -ItemType Directory $data | Out-Null
    $first = Start-Noto $run -Exe $NotoExe -DataRoot $data
    if (-not (Stop-Noto $first)) { throw 'the seeding start did not exit cleanly' }

    $now = [DateTimeOffset]::UtcNow.ToString('O')
    $ids = @{ Work = '01J0000000000000000000F071'; Errands = '01J0000000000000000000F072'; Reading = '01J0000000000000000000F073'; Empty = '01J0000000000000000000F074' }
    $order = 0
    foreach ($name in 'Work', 'Errands', 'Reading', 'Empty') {
        $order++
        $shown = if ($name -eq 'Errands') { 'Home and weekend errands list' } else { $name }
        $null = Invoke-NotoSql $run -Exe $NotoExe -DataRoot $data -Sql 'INSERT INTO Folders (Id, Name, SortOrder, IsPinned, CreatedAt, UpdatedAt) VALUES ($i, $n, $s, $p, $t, $t)' -Parameters @{ '$i' = $ids[$name]; '$n' = $shown; '$s' = $order; '$p' = [int]($name -eq 'Work'); '$t' = $now }
    }
    $notes = @(
        @('Work', "## Weekly sync`n`n**Attendees:** Priya, Tom, me`n- [ ] Tom: fix the startup crash`n- [x] Book the room"), @('Work', "Project plan`nMilestones, owners and the release date."),
        @('Work', "Meeting notes with a fairly long first line that wraps in a narrow drawer`nBody text."), @('Errands', "Groceries`nMilk and bread."), @('Reading', "Reading list`n- Piranesi"))
    foreach ($note in $notes) {
        $order++
        $null = Invoke-NotoSql $run -Exe $NotoExe -DataRoot $data -Sql 'INSERT INTO Notes (Id, FolderId, Content, SortOrder, CreatedAt, UpdatedAt) VALUES ($i, $f, $c, $s, $t, $t)' -Parameters @{ '$i' = "01J00000000000000000000Y0$order"; '$f' = $ids[$note[0]]; '$c' = $note[1]; '$s' = $order; '$t' = $now }
    }
    $settings = @{ 'workspace.width' = '640'; 'workspace.recent-folders' = $ids.Work; 'workspace.hide-on-deactivation' = 'false'; 'appearance.new-note-color' = 'none'; 'appearance.theme' = $Theme }
    foreach ($key in $settings.Keys) { Set-NotoSetting $run -Exe $NotoExe -DataRoot $data -Key $key -Value $settings[$key] }

    $script:noto = Start-Noto $run -Exe $NotoExe -DataRoot $data
    $null = Set-ForegroundByKeyboard $target
    Send-ActivationChord -AllowedForeground $target.Hwnd
    Assert-Front

    # 1 - both, from the start
    $extra = @('BackButton', 'SearchButton', 'FoldersNewNoteButton', 'FoldersMoreButton' | Where-Object { Is-Shown $_ })
    Add-Result $run '1  the folders and the last opened one''s notes are side by side, with one of each button' ((Beside) -and (Open-Name) -eq 'Work' -and (Chosen) -like 'Work*' -and -not $extra) "open=$(Open-Name) chosen=$(Chosen) extra=[$($extra -join ',')]"
    Shot '1-wide'

    # 2 - moving through the folders opens them
    (Rows 'FolderList')[0].SetFocus(); Start-Sleep -Milliseconds 300
    $opened = foreach ($i in 1..3) { Press $Down; "$(Open-Name):$(@(Rows 'NoteList').Count * [int](Is-Shown 'NoteList')):$(Is-Within 'FolderList')" }
    Add-Result $run '2  Down opens each folder, the keyboard staying in the folders' (($opened -join ' ') -eq 'Home and weekend errands list:1:True Reading:1:True Empty:0:True') ($opened -join ' ')
    Shot '2-empty'

    # 3 - Enter and Escape
    foreach ($i in 1..3) { Press 0x26 }
    Press $Enter
    $entered = (Is-Within 'NoteList') -and (Open-Name) -eq 'Work'
    Press $Escape
    Add-Result $run '3  Enter goes to the notes and Escape back to the folder, both shown' ($entered -and (Is-Within 'FolderList') -and (Beside) -and [NotoVal.Win32]::IsWindowVisible($noto.Hwnd)) "entered=$entered back=$(Is-Within 'FolderList')"

    # 4 - a count
    $before = (Rows 'FolderList')[0].Current.HelpText
    (Find-ById 'NewNoteButton').GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep -Milliseconds 800
    Type-Text 'First words'
    $after = (Rows 'FolderList')[0].Current.HelpText
    Add-Result $run '4  a new note is counted beside it at once' ($before -match '3 notes' -and $after -match '4 notes') "before='$before' after='$after'"

    # 5 - search
    Press 0x46 @($Ctrl) 700
    Type-Text 'milk'
    $found = (Is-Shown 'ResultList') -and (Is-Shown 'FolderList') -and -not (Is-Shown 'NoteList')
    $left = if (Is-Shown 'ResultList') { (By-Id 'ResultList').Current.BoundingRectangle.Left -gt (By-Id 'FolderList').Current.BoundingRectangle.Right - 1 } else { $false }
    Shot '5-search'
    Press $Escape
    Add-Result $run '5  results take the notes'' place, the folders stay; Escape brings the notes back' ($found -and $left -and (Is-Shown 'NoteList') -and -not (Is-Shown 'ResultList')) "found=$found right=$left notes=$(Is-Shown 'NoteList')"

    # 6 - narrower while editing
    if (-not (Is-Shown 'NoteEditor')) { @(Rows 'NoteList' | Where-Object { $_.Current.Name -like 'First words*' })[0].SetFocus(); Press $Enter }
    Press 0x23 @($Ctrl); Type-Text ' and more'
    Drag-Edge -280
    $narrow = -not (Is-Shown 'FolderList') -and (Is-Shown 'BackButton')
    Type-Text '!'
    $typed = Text
    Add-Result $run '6  made narrower while editing: the notes alone, and typing goes on where it was' ($narrow -and $typed -eq 'First words and more!' -and (Is-Within 'NoteEditor')) "alone=$narrow text='$typed' keyboard=$(Is-Within 'NoteEditor')"
    Shot '6-narrow'

    # 7 - wider again
    Drag-Edge 280
    $wide = (Beside) -and -not (Is-Shown 'BackButton')
    Press 0x5A @($Ctrl)
    $undone = Text
    Add-Result $run '7  made wider again: the folders beside the same text, and undo still undoes it' ($wide -and (Is-Within 'NoteEditor') -and $undone -ne $typed -and $undone.StartsWith('First words')) "beside=$wide undone='$undone' keyboard=$(Is-Within 'NoteEditor')"
    Shot '7-wide-editing'

    # 8 - the Recycle Bin
    Click (Find-ById 'RecycleBinButton')
    $bin = (Is-Shown 'BinBackButton') -and (Is-Shown 'FolderList') -and -not (Is-Shown 'NoteCountText')
    Shot '8-bin'
    Click (Rows 'FolderList')[0]
    Add-Result $run '8  the Recycle Bin takes the notes'' place; a click on the open folder brings them back' ($bin -and (Beside) -and -not (Is-Shown 'BinBackButton') -and (Open-Name) -eq 'Work') "bin=$bin beside=$(Beside) open=$(Open-Name)"

    # 9 - deleting the open folder
    Click (Rows 'FolderList')[2]
    $chosen = Open-Name
    Press $Delete @() 800
    if ($AE::FocusedElement.Current.Name -eq 'Cancel') { Press 0x09; Press $Enter @() 900 }
    Add-Result $run '9  deleting the open folder opens the next one' ($chosen -eq 'Reading' -and (Open-Name) -eq 'Empty' -and (Chosen) -like 'Empty*' -and @(Rows 'FolderList').Count -eq 3) "was=$chosen open=$(Open-Name) folders=$(@(Rows 'FolderList').Count)"

    # 10 - renaming it
    (Rows 'FolderList')[2].SetFocus(); Start-Sleep -Milliseconds 200
    Press $F2
    Shot '10-rename'
    Press 0x41 @($Ctrl); Type-Text 'Later'; Press $Enter
    Add-Result $run '10 renaming the open folder renames it over its notes' ((Open-Name) -eq 'Later' -and (Chosen) -like 'Later*') "open=$(Open-Name) chosen=$(Chosen)"

    # 11, 12 - Undo after a delete (ADR-016 §7)
    function Cards { @(Rows 'NoteList' | ForEach-Object { $_.Current.Name }) }
    Click (Rows 'FolderList')[0]
    $before = Cards
    (Rows 'NoteList')[1].SetFocus(); Start-Sleep -Milliseconds 200
    Press $Backspace @($Ctrl, $Alt) 700
    $offered = (Is-Shown 'ToastAction') -and -not (Is-Shown 'NewNoteButton') -and @(Cards).Count -eq $before.Count - 1
    Shot '11-undo'
    if ($offered) { Click (Find-ById 'ToastAction') }
    $after = Cards
    $focused = $AE::FocusedElement.Current.Name
    Add-Result $run '11 Undo stands in New note''s place, and puts the note back where it was with the keyboard on it' ($offered -and ($after -join '|') -eq ($before -join '|') -and $focused -eq $before[1] -and -not (Is-Shown 'ToastAction') -and (Is-Shown 'NewNoteButton')) "offered=$offered same order=$(($after -join '|') -eq ($before -join '|')) keyboard='$focused'"

    Press $Backspace @($Ctrl, $Alt) 700
    $offered = Is-Shown 'ToastAction'
    # The pointer still rests where Undo was, so the message came up under it; then it leaves. Two stays (Toast.Stay) at the most.
    $r = (Find-ById 'NoteFolderTitle').Current.BoundingRectangle; [void][NotoVal.Win32]::SetCursorPos([int]$r.Left, [int]$r.Top)
    for ($i = 0; $i -lt 34 -and (Is-Shown 'ToastAction'); $i++) { Start-Sleep -Milliseconds 500 }
    Add-Result $run '12 not taken, Undo goes by itself, New note is back and the note stays deleted' ($offered -and -not (Is-Shown 'ToastAction') -and (Is-Shown 'NewNoteButton') -and @(Cards).Count -eq $before.Count - 1) "offered=$offered gone=$(-not (Is-Shown 'ToastAction')) notes=$(@(Cards).Count) of $($before.Count)"

    Add-Result $run 'Noto exits cleanly' (Stop-Noto $noto) ''
})
