#Requires -Version 7.4
<#
.SYNOPSIS
  The markdown editor (ADR-017): rendered cards, hidden markup, typing, formatting keys and menu, undo and redo, lists,
  paste, saving, switching and reopening, Light and Dark, and what opening and typing cost on realistic notes.

.DESCRIPTION
  A fresh isolated data root seeded with one folder of realistic notes, plus four long realistic notes (5, 20, 50 and
  100 KB). Keys reach Noto only while it is verifiably the foreground window (the activation hotkey arranges that).
  Text is set through UI Automation's Value pattern, which the editor answers with its markdown source, or typed as
  real key input. The clipboard is used for case 9 and restored afterwards.

     1  the stack shows each card rendered: no markdown markup in its read view, headings and checkboxes drawn
     2  Enter edits a card: one editor named "Note content", Text and Value patterns, its Value the stored source
     3  in the editor, markup is hidden and formatting shown: '**' hidden, its text bold, a heading larger
     4  typing at the end of the note adds exactly the typed text
     5  Ctrl+Shift+Left then Ctrl+B makes the word bold: '**word**' in the source, the markers hidden
     6  Ctrl+Z undoes the bold, Ctrl+Y redoes it
     7  Enter in a list item continues the list; Enter on an empty item ends it
     8  the Format button opens one menu with every command and its key; Checklist makes the line a task
     9  Ctrl+V pastes plain text, the clipboard's own line breaks kept as LF
    10  a second without typing writes the note; Escape leaves and the card shows it rendered
    11  closing Noto and opening it again: the same source in the database and in the editor
    12  Dark: the same, rendered and edited, after a restart in the Dark theme (screenshots of both themes in the run)
    13  cost: for 5, 20, 50 and 100 KB realistic notes, Noto's own load and keystroke traces (Noto.Editor loaded / change)
    14  Tab in a list item nests it, Shift+Tab un-nests it
    15  Alt+Down and Alt+Up move the caret's line
    16  a click on a task's checkbox checks or unchecks it; a click on its text does not
    17  Ctrl+V pastes a browser's HTML as Markdown; Ctrl+Shift+V pastes the same clipboard as plain text
    18  switching to the next note: Noto's own first-frame trace
    19  in the 100 KB note, Ctrl+End and Ctrl+Home: from the key to the caret being there
    20  a key typed and Escape in the same input batch: the leave's save holds the key
    22  F19 (#158): Ctrl+Shift+T removes every checked task, the rest kept; Ctrl+Z brings them all back in one step,
        Ctrl+Y removes them again; the Format menu's Clear checked tasks does the same
    21  F8 (#151), in Dark: a selection shows the formatting toolbar, focus staying in the text; its Highlight writes
        ::text:: and the editor draws the highlight's colour; a caret hides it; the card draws the highlight too; with
        the toolbar turned off in Settings, a selection shows none
    23  #194: Ctrl+] nests a list item and Ctrl+[ un-nests it, as Tab and Shift+Tab do, one undo step; on a plain line
        they change nothing; the Format menu's Insert separator puts a --- line at the caret, a blank line above it, one
        undo step. (Ctrl+Shift+P's picture picker is covered by ImageGuardTests only: a real picker can't be driven.)
    24  D39/D41 (#187): with Settings' "Paste code as a code block" turned on (stored), Ctrl+V of plain-text code and of
        an editor's HTML copy (no <pre>) each make a fenced code block on lines of their own; Ctrl+Shift+V pastes the
        same clipboard plain; a web address pasted over a selection still links it (D53). Turned off (stored), Ctrl+V
        of the same code inserts exactly the clipboard's text: no fence, no spaces added. The clipboard is restored.
    25  #195 (D27, D45), in Dark: the card's menu shows Mode with Markdown checked; Code from it is stored and named in
        the help text; in the editor '**bold**' and '# heading' stay raw (not hidden, not bold, no larger) in the code
        font, and Tab types four spaces; the card reads the text raw, titled by its raw first line; after a restart the
        note is still Code; Markdown from the menu renders it again
    26  #235 (D21): typed bold, italic, strikethrough, underline, highlight, code and a link, all selected, Ctrl+\ clears
        them to their text (the link's target gone), one undo step; with only 'bold' selected, the Format menu's Clear
        formatting clears that span alone. (Save picture as is covered by ImageGuardTests only: a real picker can't be
        driven.)

    27  D23 (#244): with Settings' "Move checked tasks to the bottom" turned on (stored, applied live), Ctrl+. on the
        first of three tasks checks it and moves it below the other two, the selection still on its text; one Ctrl+Z
        brings the list back as it was. The setting is turned off again (stored) for the cases after it

    28  #248 (B21, G25, I6): Ctrl+P in the editor opens Windows' print dialog (a new top-level window, found by UI
        Automation) while Noto stays shown, held open (Noto.Workspace held=True); Escape, sent only while the dialog is
        the foreground window, cancels it: the task completes, the hold is let go, Noto is still shown, focus is back in
        the editor and the note is unchanged on screen and in the database. Printing a page is a manual check.
    28b opt-in, -PrintPdf (#248, PR #262): the note printed to "Microsoft Print to PDF" (if that printer exists): the
        printer chosen and read back, Print pressed, "Save Print Output As" answered with a path under the run, the
        file starts with %PDF, Noto.Print completed with Submitted, no job left queued, Noto still shown. Controls not
        found: INVALID, with the tree dumped

  Two opt-in switches, off by default, for learning what Windows' print dialog offers (#248, PR #262):

    -ProbePrintUi  case 28, once the dialog is open, writes the dialog's UI Automation tree (control type, name,
                   automation id, class, patterns, bounding rectangle, state) and two screenshots (the dialog, the
                   screen) into the run's folder as print-ui-tree.txt, print-ui-dialog.png and print-ui-screen.png,
                   then cancels as before. It adds no result of its own: case 28's verdict is what it was.
    -PrintPdf      after case 28, a case 28b: only if a printer named "Microsoft Print to PDF" exists, Ctrl+P again,
                   that printer chosen in the dialog's printer list and read back as chosen, Print pressed, the "Save
                   Print Output As" dialog answered with a path under the run (Answer-Dialog, by its title), and the
                   file checked to start with %PDF; no job of that printer is left queued. The controls are found by
                   the names in Find-PrintPdfControls: if they are not found, or the choice cannot be read back, the
                   run is INVALID (never a failure) with the tree dumped as print-ui-28b-tree.txt, and nothing is
                   printed. Nothing is ever printed to any other printer.

    29  D25, J6: Settings > Appearance > Formatting toolbar offers Above the selection, Below the selection and Off (stored
        as Above, Below, Off). With the default, a selection shows the bar above it; with Below, the bar's top is under
        the selection's bottom; with Off, no bar. Each is checked by the bar's and the selection's rectangles, where the
        window has room on the chosen side (otherwise the bar is on the other side, as documented). Case 21 also turns
        it Off in Settings and reads the stored name.

.EXAMPLE
  pwsh -NoProfile -File tools/validation/Invoke-Editor.ps1 -NotoExe <path>\Noto.exe
  pwsh -NoProfile -File tools/validation/Invoke-Editor.ps1 -NotoExe <path>\Noto.exe -ProbePrintUi -PrintPdf
#>
param([Parameter(Mandatory)] [string] $NotoExe, [switch] $ProbePrintUi, [switch] $PrintPdf)
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'NotoValidation.psm1') -Force
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
if (-not ('NotoVal.Instance' -as [type])) { Add-Type -Path (Join-Path $PSScriptRoot 'helpers/single-instance.cs') }
Add-Type -AssemblyName System.Drawing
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

$run = New-ValidationRun 'editor'
Write-Host "run $($run.Id)  exe $NotoExe"

$AE = [System.Windows.Automation.AutomationElement]
$Scope = [System.Windows.Automation.TreeScope]
$CT = [System.Windows.Automation.ControlType]
$TP = [System.Windows.Automation.TextPattern]
$FolderId = '01J0000000000000000000F018'
$Meeting = '01J00000000000000000000E01'; $Groceries = '01J00000000000000000000E02'; $Plain = '01J00000000000000000000E03'
# Case 25's note, by a name no case reuses: PowerShell's names ignore case, and an earlier case's $plain is a flag.
$CodeModeNoteId = $Plain
$MeetingText = "## Weekly sync`n`n**Attendees:** Priya, Tom, me`n`n- [ ] Tom: fix the *startup* crash`n- [x] book the room`n`nSee [the RFC](https://example.com/rfc) and ``release.md``."
$Seed = [ordered]@{
    $Meeting   = $MeetingText
    $Groceries = "# Groceries`n- [ ] milk`n- [x] bread`n- [ ] **coffee**"
    $Plain     = 'A plain note with no markup at all.'
}
$Chunk = $MeetingText + "`n`nPlain paragraph text that goes on for a while, the way a long note reads, with a **bold** phrase and a [link](https://example.com) now and then.`n`n- [ ] another task`n1. a numbered step`n> a quote`n`n"
$Sizes = [ordered]@{ '5 KB' = 5000; '20 KB' = 20000; '50 KB' = 50000; '100 KB' = 100000 }
$i = 0
foreach ($size in $Sizes.Keys) { $i++; $Seed['01J00000000000000000000P{0:D2}' -f $i] = "Long note $size`n`n" + ($Chunk * [Math]::Ceiling($Sizes[$size] / $Chunk.Length)) }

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
function Stored([string] $Id) { [string](Sql $script:data 'SELECT Content FROM Notes WHERE Id = $n' @{ '$n' = $Id } -Scalar) }
function Stored-Setting([string] $Key) { [string](Sql $script:data 'SELECT Value FROM Settings WHERE Key = $k' @{ '$k' = $Key } -Scalar) }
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
function Select-EditorPage {
    <# Every setting this script changes is on the Settings window's Editor page (#386), and only the selected page is in the tree: chosen through UI Automation, the list's items being named for their page. #>
    $nav = By-Id 'SettingsNav'
    if ($nav) {
        $item = $nav.FindFirst($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::NameProperty, 'Editor'))
        if ($item) { $item.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select(); Start-Sleep -Milliseconds 400 }
    }
}
function Find-ById([string] $Id, [int] $Seconds = 10) {
    $deadline = (Get-Date).AddSeconds($Seconds)
    while ((Get-Date) -lt $deadline) { $e = By-Id $Id; if ($e -and -not $e.Current.IsOffscreen) { return $e }; if (-not $e) { Select-EditorPage }; Start-Sleep -Milliseconds 200 }
    # A Settings control that is there but scrolled out of view is brought into it by the page's own scroll pattern, in
    # steps from the top, as a person would scroll (never by focus): each new row pushes the lower sections down.
    $scroll = By-Id 'SettingsScroll'
    if ((By-Id $Id) -and $scroll) {
        foreach ($percent in 0, 10, 20, 30, 40, 50, 60, 70, 80, 90, 100) {
            $scroll.GetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern).SetScrollPercent(-1, $percent); Start-Sleep -Milliseconds 300
            $e = By-Id $Id; if ($e -and -not $e.Current.IsOffscreen) { return $e }
        }
    }
    throw "no visible element '$Id' within ${Seconds}s"
}
function Editor { Find-ById 'NoteEditor' }
function Editor-Value { (Editor).GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).Current.Value }
function Set-EditorText([string] $Text) { (Editor).GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($Text); Start-Sleep -Milliseconds 300 }
function Cards { @((Find-ById 'NoteList').FindAll($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::ControlTypeProperty, $CT::ListItem))) }
function Card([string] $Name) { Cards | Where-Object { (Get-RowTitle $_.Current.Name) -eq $Name } | Select-Object -First 1 }
function Send-ToNoto([int[]] $Mods, [int] $Key, [int] $Wait = 500) {
    $front = [NotoVal.Win32]::GetForegroundWindow()
    if ($front -ne $script:noto.Hwnd -and $front -ne (Settings-Hwnd)) { throw 'refusing to send keys: neither the drawer nor the Settings window is the foreground window' }
    $rev = [int[]]$Mods.Clone(); [array]::Reverse($rev)
    [NotoVal.Win32]::Keys(@(@($Mods | ForEach-Object { [NotoVal.Win32]::Vk($_, $false) }) + @([NotoVal.Win32]::Vk($Key, $false), [NotoVal.Win32]::Vk($Key, $true)) + @($rev | ForEach-Object { [NotoVal.Win32]::Vk($_, $true) })))
    Start-Sleep -Milliseconds $Wait
}
function Type-Text([string] $Text) {
    <# Real key input, one Unicode character at a time (KEYEVENTF_UNICODE), only while Noto is in front. #>
    foreach ($ch in $Text.ToCharArray()) {
        if ([NotoVal.Win32]::GetForegroundWindow() -ne $script:noto.Hwnd) { throw 'refusing to type: Noto is not the foreground window' }
        $down = New-Object NotoVal.Win32+INPUT; $down.type = 1; $down.wScan = [uint16]$ch; $down.dwFlags = 4
        $up = New-Object NotoVal.Win32+INPUT; $up.type = 1; $up.wScan = [uint16]$ch; $up.dwFlags = 6
        [NotoVal.Win32]::Keys(@($down, $up)); Start-Sleep -Milliseconds 40
    }
    Start-Sleep -Milliseconds 300
}
function Bring-Forward {
    $null = Set-ForegroundByKeyboard $script:target
    Send-ActivationChord -AllowedForeground $script:target.Hwnd
    if ([NotoVal.Win32]::GetForegroundWindow() -ne $script:noto.Hwnd) { throw 'the hotkey did not bring Noto forward' }
}
function Enter-Folder {
    $folder = (Find-ById 'FolderList').FindFirst($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::ControlTypeProperty, $CT::ListItem))
    $folder.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select(); $folder.SetFocus(); Start-Sleep -Milliseconds 300
    Send-ToNoto @(0x11) 0x28 800
    $null = Find-ById 'BackButton'
}
function Edit-Card([string] $Name) {
    $card = Card $Name
    if (-not $card) { throw "no card '$Name' is realised" }
    $card.SetFocus(); Start-Sleep -Milliseconds 300
    Send-ToNoto @() 0x0D 900
}
function Read-Text($Card) {
    <# What a card's read view renders: the RichTextBlock's text, as UI Automation reads it. #>
    $views = @($Card.FindAll($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::ClassNameProperty, 'RichTextBlock')))
    if ($views.Count -eq 0) { return $null }
    $views[0].GetCurrentPattern($TP::Pattern).DocumentRange.GetText(-1)
}
function Range-Of([string] $Needle) {
    <# The editor's Text pattern range holding $Needle, or $null. #>
    (Editor).GetCurrentPattern($TP::Pattern).DocumentRange.FindText($Needle, $false, $false)
}
function Click-At([int] $X, [int] $Y) {
    <# A real left click, only while Noto is in front and only where the window under the point is Noto. #>
    if ([NotoVal.Win32]::GetForegroundWindow() -ne $script:noto.Hwnd) { throw 'refusing to click: Noto is not the foreground window' }
    $pt = New-Object NotoVal.Win32+POINT; $pt.X = $X; $pt.Y = $Y
    if ([NotoVal.Win32]::GetAncestor([NotoVal.Win32]::WindowFromPoint($pt), 2) -ne $script:noto.Hwnd) { throw "refusing to click at ($X,$Y): it is not Noto" }
    [void][NotoVal.Win32]::SetCursorPos($X, $Y); Start-Sleep -Milliseconds 150
    [NotoVal.Win32]::mouse_event(2, 0, 0, 0, [IntPtr]::Zero); Start-Sleep -Milliseconds 60
    [NotoVal.Win32]::mouse_event(4, 0, 0, 0, [IntPtr]::Zero); Start-Sleep -Milliseconds 600
}
function Centre-Of($Range) { $r = @($Range.GetBoundingRectangles())[0]; @([int]($r.X + $r.Width / 2), [int]($r.Y + $r.Height / 2)) }
function Set-HtmlClipboard([string] $Html, [string] $Text) {
    <# CF_HTML and plain text on the clipboard together, as a browser puts them: Windows PowerShell, which is STA. #>
    $script = @'
param($html, $text)
Add-Type -AssemblyName System.Windows.Forms
$before = '<html><body><!--StartFragment-->'
$doc = $before + $html + '<!--EndFragment--></body></html>'
$header = "Version:0.9`r`nStartHTML:{0:D10}`r`nEndHTML:{1:D10}`r`nStartFragment:{2:D10}`r`nEndFragment:{3:D10}`r`n"
$startHtml = ($header -f 0, 0, 0, 0).Length
$startFragment = $startHtml + $before.Length
$cf = ($header -f $startHtml, ($startHtml + $doc.Length), $startFragment, ($startFragment + $html.Length)) + $doc
$data = New-Object System.Windows.Forms.DataObject
$data.SetData([System.Windows.Forms.DataFormats]::Html, $cf)
$data.SetData([System.Windows.Forms.DataFormats]::UnicodeText, $text)
[System.Windows.Forms.Clipboard]::SetDataObject($data, $true)
'@
    $file = Join-Path $run.Root 'clipboard.ps1'; Set-Content $file $script
    & powershell.exe -STA -NoProfile -ExecutionPolicy Bypass -File $file $Html $Text
}
function Caret-At-End {
    $tp = (Editor).GetCurrentPattern($TP::Pattern)
    $sel = @($tp.GetSelection())[0]
    $sel.CompareEndpoints([System.Windows.Automation.Text.TextPatternRangeEndpoint]::End, $tp.DocumentRange, [System.Windows.Automation.Text.TextPatternRangeEndpoint]::End) -ge -1
}
function Caret-At-Start {
    $tp = (Editor).GetCurrentPattern($TP::Pattern)
    $sel = @($tp.GetSelection())[0]
    $sel.CompareEndpoints([System.Windows.Automation.Text.TextPatternRangeEndpoint]::Start, $tp.DocumentRange, [System.Windows.Automation.Text.TextPatternRangeEndpoint]::Start) -le 0
}
function Shot([string] $Name) {
    $r = New-Object NotoVal.Capture+RECT; [void][NotoVal.Capture]::GetWindowRect($script:noto.Hwnd, [ref]$r)
    $bmp = [System.Drawing.Bitmap]::new([Math]::Max(1, $r.R - $r.L), [Math]::Max(1, $r.B - $r.T))
    $g = [System.Drawing.Graphics]::FromImage($bmp); $dc = $g.GetHdc()
    try { [void][NotoVal.Capture]::PrintWindow($script:noto.Hwnd, $dc, 2) } finally { $g.ReleaseHdc($dc); $g.Dispose() }
    $bmp.Save((Join-Path $run.Root "$Name.png"), [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
    "$Name.png"
}
function Choose-Combo([string] $Id, [string] $Name) {
    <# A Settings drop-down, by UI Automation: expand, select the item by its name, collapse. No key or click. #>
    $box = Find-ById $Id
    $box.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand(); Start-Sleep -Milliseconds 400
    $item = $AE::RootElement.FindFirst($Scope::Descendants, [System.Windows.Automation.AndCondition]::new([System.Windows.Automation.PropertyCondition]::new($AE::NameProperty, $Name), [System.Windows.Automation.PropertyCondition]::new($AE::ProcessIdProperty, $script:noto.Pid)))
    if (-not $item) { throw "no item '$Name' in $Id" }
    $item.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select(); Start-Sleep -Milliseconds 300
    try { $box.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Collapse() } catch { }
    Start-Sleep -Milliseconds 500
}
function Visible-Id([string] $Id) { $e = By-Id $Id; [bool]($e -and -not $e.Current.IsOffscreen) }
function Mark-Pixels($Element, [System.Drawing.Color] $Want, [int] $Tolerance = 24) {
    <# How many pixels of $Element's box, captured from the window, are the highlight's colour. #>
    $w = New-Object NotoVal.Capture+RECT; [void][NotoVal.Capture]::GetWindowRect($script:noto.Hwnd, [ref]$w)
    $bmp = [System.Drawing.Bitmap]::new([Math]::Max(1, $w.R - $w.L), [Math]::Max(1, $w.B - $w.T))
    $g = [System.Drawing.Graphics]::FromImage($bmp); $dc = $g.GetHdc()
    try { [void][NotoVal.Capture]::PrintWindow($script:noto.Hwnd, $dc, 2) } finally { $g.ReleaseHdc($dc); $g.Dispose() }
    $r = $Element.Current.BoundingRectangle; $n = 0
    for ($y = [int]$r.Top - $w.T; $y -lt [int]$r.Bottom - $w.T; $y += 2) {
        for ($x = [int]$r.Left - $w.L; $x -lt [int]$r.Right - $w.L; $x += 2) {
            if ($x -lt 0 -or $y -lt 0 -or $x -ge $bmp.Width -or $y -ge $bmp.Height) { continue }
            $p = $bmp.GetPixel($x, $y)
            if ([Math]::Abs($p.R - $Want.R) -le $Tolerance -and [Math]::Abs($p.G - $Want.G) -le $Tolerance -and [Math]::Abs($p.B - $Want.B) -le $Tolerance) { $n++ }
        }
    }
    $bmp.Dispose(); $n
}
function Menu-Item([string] $Name) {
    <# A menu item of Noto's open menu, by name. #>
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
function Card-Mode([string] $Card, [string] $Mode) {
    <# The card's menu (Shift+F10), Mode, then $Mode: a radio item, so Invoke when offered, else Toggle. Returns which of
       the three was checked before the choice. #>
    (Card $Card).SetFocus(); Start-Sleep -Milliseconds 300
    Send-ToNoto @(0x10) 0x79 900
    (Menu-Item 'Mode').GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand(); Start-Sleep -Milliseconds 600
    $checked = @('Markdown', 'Code', 'Plain text' | Where-Object { (Menu-Item $_).GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Current.ToggleState -eq 'On' })
    $e = Menu-Item $Mode
    if (@($e.GetSupportedPatterns() | ForEach-Object { $_.ProgrammaticName }) -contains 'InvokePatternIdentifiers.Pattern') { $e.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() }
    else { $e.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Toggle() }
    Start-Sleep -Milliseconds 900
    $checked -join ','
}
function Stored-Mode([string] $Id) { [string](Sql $script:data 'SELECT Mode FROM Notes WHERE Id = $n' @{ '$n' = $Id } -Scalar) }
function Traces([string] $Pattern) { @($script:log.Lines($script:noto.Pid) | Where-Object { $_ -match $Pattern }) }
function Ms([string] $Line) { if ($Line -match 'ms=([0-9.]+)') { [double]$Matches[1] } else { $null } }
# --- the print dialog: probe and Print to PDF (opt-in, see the header) ---
$PdfPrinter = 'Microsoft Print to PDF'
$PdfSaveTitle = 'Save Print Output As'
function Open-PrintDialog {
    <# Ctrl+P in the editor, and the new top-level window it brings (as case 28 finds it: named Print, else the first new one). #>
    $tops = @($AE::RootElement.FindAll($Scope::Children, [System.Windows.Automation.Condition]::TrueCondition) | ForEach-Object { $_.Current.NativeWindowHandle })
    Send-ToNoto @(0x11) 0x50 0
    $dialog = $null; $new = @(); $deadline = (Get-Date).AddSeconds(15)
    while (-not $dialog -and (Get-Date) -lt $deadline) {
        Start-Sleep -Milliseconds 300
        $new = @($AE::RootElement.FindAll($Scope::Children, [System.Windows.Automation.Condition]::TrueCondition) | Where-Object { $_.Current.NativeWindowHandle -notin $tops -and $_.Current.NativeWindowHandle -ne $script:noto.Hwnd.ToInt32() })
        $dialog = @($new | Where-Object { $_.Current.Name -match 'Print' }) + @($new) | Select-Object -First 1
    }
    [pscustomobject]@{ Dialog = $dialog; New = $new }
}
function Cancel-PrintDialog($Dialog) {
    <# Escape, only reaching the dialog: never sent unless the foreground window is it, or is in its process (as case 28). #>
    $dialogPid = $Dialog.Current.ProcessId
    $fg = [NotoVal.Win32]::GetForegroundWindow(); $fgPid = 0; [void][NotoVal.Win32]::GetWindowThreadProcessId($fg, [ref]$fgPid)
    if ($fg -ne [IntPtr]$Dialog.Current.NativeWindowHandle -and ($fgPid -ne $dialogPid -or $fgPid -eq $script:noto.Pid)) { throw "refusing to send Escape: the foreground window is not the print dialog (fg pid $fgPid)" }
    [NotoVal.Win32]::Keys(@([NotoVal.Win32]::Vk(0x1B, $false), [NotoVal.Win32]::Vk(0x1B, $true)))
}
function Save-PrintUiProbe($Dialog, $Windows, [string] $Name) {
    <# The dialog's UI Automation tree and two screenshots, in the run's folder. Returns the file names. #>
    $header = @("print dialog probe '$Name' (Noto pid $($script:noto.Pid))",
        "dialog: name='$($Dialog.Current.Name)' class='$($Dialog.Current.ClassName)' pid=$($Dialog.Current.ProcessId) hwnd=$($Dialog.Current.NativeWindowHandle)",
        "new top-level windows since before Ctrl+P:") +
        @($Windows | ForEach-Object { "  name='$($_.Current.Name)' class='$($_.Current.ClassName)' pid=$($_.Current.ProcessId) hwnd=$($_.Current.NativeWindowHandle)" }) +
        @("foreground: $(Get-ForegroundInfo | ConvertTo-Json -Compress)", 'tree:')
    $tree = Write-UiaTree $run $Dialog "$Name-tree.txt" -Header $header
    $shot = Save-ScreenShot $run "$Name-dialog.png" $Dialog.Current.BoundingRectangle
    $screen = Save-ScreenShot $run "$Name-screen.png"
    Write-Host "  [probe] $tree | $shot | $screen"
    "$Name-tree.txt, $Name-dialog.png, $Name-screen.png"
}
function Find-PrintPdfControls($Dialog) {
    <#
      The controls case 28b uses, by the names it expects. These names are a HYPOTHESIS until -ProbePrintUi has shown
      the dialog's real tree: a printer list (a ComboBox named like "Printer") whose item is named for the printer,
      and a Print button. Anything not found is $null and 28b is INVALID with the tree dumped.
    #>
    $combo = @($Dialog.FindAll($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::ControlTypeProperty, $CT::ComboBox)) | Where-Object { $_.Current.Name -match 'Printer' })[0]
    $print = @($Dialog.FindAll($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::ControlTypeProperty, $CT::Button)) | Where-Object { $_.Current.Name -eq 'Print' })[0]
    [pscustomobject]@{ Combo = $combo; Print = $print }
}
function Chosen-Printer($Combo) {
    <# What the printer list says is chosen: its selection's name, its value, or its own name. #>
    $names = @()
    try { $names += @($Combo.GetCurrentPattern([System.Windows.Automation.SelectionPattern]::Pattern).Current.GetSelection() | ForEach-Object { $_.Current.Name }) } catch { }
    try { $names += $Combo.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).Current.Value } catch { }
    $names += $Combo.Current.Name
    $names -join ' | '
}
function Select-PdfPrinter($Dialog, $Combo) {
    <# Opens the printer list and picks the item named for the PDF printer. Returns whether it is chosen or its item was found. #>
    if ((Chosen-Printer $Combo) -match [regex]::Escape($PdfPrinter)) { return $true }
    try { $Combo.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand() } catch { }
    $item = $null; $deadline = (Get-Date).AddSeconds(5)
    while (-not $item -and (Get-Date) -lt $deadline) {
        Start-Sleep -Milliseconds 300
        # The open list may be a popup of its own, in the dialog's process: looked for beside the dialog and below it.
        $pool = @($Dialog.FindAll($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::NameProperty, $PdfPrinter))) +
            @($AE::RootElement.FindAll($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::NameProperty, $PdfPrinter)) | Where-Object { $_.Current.ProcessId -eq $Dialog.Current.ProcessId })
        $item = @($pool | Where-Object { $_.Current.ControlType -eq $CT::ListItem })[0]
    }
    if (-not $item) { return $false }
    try { $item.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select() }
    catch { try { $item.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() } catch { return $false } }
    Start-Sleep -Milliseconds 800
    try { $Combo.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Collapse() } catch { }
    $true
}
function Pdf-Jobs { @(Get-CimInstance Win32_PrintJob -ErrorAction SilentlyContinue | Where-Object { $_.Name -like "$PdfPrinter,*" }) }
function Close-PdfSaveDialog {
    <# A "Save Print Output As" dialog still open is closed (WM_CLOSE to that window only). #>
    foreach ($d in @($AE::RootElement.FindAll($Scope::Children, [System.Windows.Automation.PropertyCondition]::new($AE::NameProperty, $PdfSaveTitle)))) { [void][NotoVal.Win32]::PostMessage([IntPtr]$d.Current.NativeWindowHandle, 0x10, [IntPtr]::Zero, [IntPtr]::Zero) }
}
function Wait-PrintUiClosed($Dialog, [int] $Seconds = 20) {
    <#
      After Close-PdfSaveDialog (which only posts WM_CLOSE): wait until the save dialog and the print dialog are gone.
      Bring-Forward clicks the harness's target window, and refuses to when anything is drawn over it: the print dialog
      is a window of its own, centred on the screen, still closing for a moment after the save dialog is. If the print
      dialog outlasts the save dialog by 6 s it is cancelled (Escape, only while it is in front, as case 28 does).
    #>
    $deadline = (Get-Date).AddSeconds($Seconds); $closedAt = $null; $escaped = $false
    while ((Get-Date) -lt $deadline) {
        $save = @($AE::RootElement.FindAll($Scope::Children, [System.Windows.Automation.PropertyCondition]::new($AE::NameProperty, $PdfSaveTitle))).Count
        $alive = $false; if ($Dialog) { try { $null = $Dialog.Current.Name; $alive = $true } catch { } }
        if (-not $save -and -not $alive) { Start-Sleep -Milliseconds 500; return $true }
        if (-not $save -and -not $closedAt) { $closedAt = Get-Date }
        if (-not $save -and -not $escaped -and ((Get-Date) - $closedAt).TotalSeconds -gt 6) { $escaped = $true; try { Cancel-PrintDialog $Dialog } catch { Write-Host "  28b: $($_.Exception.Message)" } }
        Start-Sleep -Milliseconds 300
    }
    $false
}
function Start-Fresh([string] $Theme) {
    Set-NotoSetting $run -Exe $NotoExe -DataRoot $script:data -Key 'appearance.theme' -Value $Theme
    $script:noto = Start-Noto $run -Exe $NotoExe -DataRoot $script:data
    Bring-Forward
    Enter-Folder
}

$script:log = [NotoVal.DebugLog]::new()
try {
exit (Invoke-IsolatedRun $run -Title 'The markdown editor (ADR-017)' -Body {
    Assert-ChordFree $run
    $script:target = Start-TargetApp $run
    $script:data = Join-Path $run.Root 'data'; New-Item -ItemType Directory $script:data | Out-Null
    $first = Start-Noto $run -Exe $NotoExe -DataRoot $script:data
    if (-not (Stop-Noto $first)) { throw 'the seeding start did not exit cleanly' }
    $now = [DateTimeOffset]::UtcNow.ToString('O')
    $null = Sql $script:data "INSERT INTO Folders (Id, Name, SortOrder, CreatedAt, UpdatedAt) VALUES (`$f, 'Editor', 1, `$t, `$t)" @{ '$f' = $FolderId; '$t' = $now }
    $order = 0
    foreach ($id in $Seed.Keys) {
        $order++
        $null = Sql $script:data "INSERT INTO Notes (Id, FolderId, Content, SortOrder, CreatedAt, UpdatedAt) VALUES (`$n, `$f, `$c, `$s, `$t, `$t)" @{ '$n' = $id; '$f' = $FolderId; '$c' = $Seed[$id]; '$s' = $order; '$t' = $now }
    }

    Start-Fresh 'Light'

    # 1 - rendered cards
    $meetingRead = Read-Text (Card 'Weekly sync')
    $groceryRead = Read-Text (Card 'Groceries')
    Add-Result $run '1  cards are rendered: no markup in a read view; checkboxes drawn' ($meetingRead -and $meetingRead -notmatch '\*\*|\]\(|##' -and $meetingRead -match 'Attendees:' -and $groceryRead -match '☐' -and $groceryRead -match '☑' -and $groceryRead -notmatch '\[ \]') "meeting='$($meetingRead -replace "`r|`n", ' ')' groceries='$($groceryRead -replace "`r|`n", ' ')'"
    $lightStack = Shot 'light-stack'

    # 2 - the editor
    Edit-Card 'Weekly sync'
    $editor = Editor
    $patterns = ($editor.GetSupportedPatterns() | ForEach-Object { $_.ProgrammaticName }) -join ','
    Add-Result $run '2  Enter edits: one editor "Note content" with Text and Value patterns, holding the stored source' ($editor.Current.Name -eq 'Note content' -and $patterns -match 'TextPattern' -and $patterns -match 'ValuePattern' -and (Editor-Value) -eq $MeetingText) "name=$($editor.Current.Name) patterns=$patterns"
    $lightEdit = Shot 'light-editing'

    # 3 - hidden markup, shown formatting
    $marks = Range-Of '**'
    $inner = Range-Of 'Attendees:'
    $hidden = if ($marks) { $marks.GetAttributeValue($TP::IsHiddenAttribute) } else { 'no range' }
    $weight = if ($inner) { $inner.GetAttributeValue($TP::FontWeightAttribute) } else { 0 }
    $headingSize = (Range-Of 'Weekly sync').GetAttributeValue($TP::FontSizeAttribute)
    $bodySize = (Range-Of 'Priya').GetAttributeValue($TP::FontSizeAttribute)
    Add-Result $run '3  markup hidden, its text bold, the heading larger than body text' ($hidden -eq $true -and [int]$weight -ge 600 -and [double]$headingSize -gt [double]$bodySize) "hidden=$hidden weight=$weight heading=$headingSize body=$bodySize"

    # 4 - typing
    Send-ToNoto @(0x11) 0x23 300
    Type-Text ' great'
    Add-Result $run '4  typing at the end adds exactly the typed text' ((Editor-Value) -eq "$MeetingText great") "tail='$((Editor-Value).Substring([Math]::Max(0, (Editor-Value).Length - 20)))'"

    # 5 - Ctrl+B on the word just typed
    Send-ToNoto @(0x11, 0x10) 0x25 300
    Send-ToNoto @(0x11) 0x42
    $boldTail = (Editor-Value).EndsWith('**great**')
    $markerHidden = (Range-Of '**great**')
    Add-Result $run '5  Ctrl+B bolds the selected word: the source holds **great**' $boldTail "tail='$((Editor-Value).Substring([Math]::Max(0, (Editor-Value).Length - 20)))'"

    # 6 - undo, redo
    Send-ToNoto @(0x11) 0x5A
    $undone = (Editor-Value) -eq "$MeetingText great"
    Send-ToNoto @(0x11) 0x59
    $redone = (Editor-Value).EndsWith('**great**')
    Add-Result $run '6  Ctrl+Z undoes the bold, Ctrl+Y redoes it' ($undone -and $redone) "undone=$undone redone=$redone"

    # 7 - lists continue and end
    Send-ToNoto @(0x11) 0x23 300
    Send-ToNoto @() 0x0D 300
    Type-Text '- milk'
    Send-ToNoto @() 0x0D 400
    $continued = (Editor-Value).EndsWith("- milk`n- ")
    Send-ToNoto @() 0x0D 400
    $ended = (Editor-Value).EndsWith("- milk`n")
    Add-Result $run '7  Enter continues a list; Enter on an empty item ends it' ($continued -and $ended) "continued=$continued ended=$ended"

    # 8 - the Format menu
    Type-Text 'call the dentist'
    (Find-ById 'CardFormatButton').GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep -Milliseconds 700
    $items = @($AE::RootElement.FindAll($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::ControlTypeProperty, $CT::MenuItem)) | Where-Object { $_.Current.ProcessId -eq $script:noto.Pid } | ForEach-Object { $_.Current.Name })
    $expected = 'Bold', 'Italic', 'Underline', 'Highlight', 'Strikethrough', 'Code', 'Link', 'Heading', 'Bulleted list', 'Numbered list', 'Checklist', 'Check or uncheck', 'Clear checked tasks', 'Code block', 'Show or hide markup'
    $checklist = @($AE::RootElement.FindAll($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::NameProperty, 'Checklist')) | Where-Object { $_.Current.ProcessId -eq $script:noto.Pid })[0]
    $checklist.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep -Milliseconds 700
    Add-Result $run '8  one Format menu with every command; Checklist makes the line a task; focus back in the editor' ((@($expected | Where-Object { $items -notcontains $_ }).Count -eq 0) -and (Editor-Value).EndsWith('- [ ] call the dentist') -and $AE::FocusedElement.Current.AutomationId -eq 'NoteEditor') "items=$($items -join '|') tail='$((Editor-Value).Substring([Math]::Max(0, (Editor-Value).Length - 25)))' focus=$($AE::FocusedElement.Current.AutomationId)"

    # 9 - paste plain text, the clipboard restored after
    $saved = Get-Clipboard -Raw
    try {
        Set-Clipboard -Value "pasted line one`r`npasted line two"
        Send-ToNoto @(0x11) 0x23 300
        Send-ToNoto @(0x11) 0x56 700
        Add-Result $run '9  Ctrl+V pastes plain text with LF line breaks' ((Editor-Value).EndsWith("pasted line one`npasted line two")) "tail='$(((Editor-Value).Substring([Math]::Max(0, (Editor-Value).Length - 32))) -replace "`n", '\n')'"
    }
    finally { if ($null -ne $saved) { Set-Clipboard -Value $saved } else { Set-Clipboard -Value $null } }

    # 10 - autosave, leave, rendered
    $value = Editor-Value
    Start-Sleep -Milliseconds 1700
    $saved10 = (Stored $Meeting) -eq $value
    Send-ToNoto @() 0x1B 900
    $read = Read-Text (Card 'Weekly sync')
    Add-Result $run '10 a second without typing writes the note; Escape leaves; the card renders it' ($saved10 -and $read -match 'great' -and $read -notmatch '\*\*great\*\*') "saved=$saved10"

    # 11 - close and reopen
    if (-not (Stop-Noto $script:noto)) { throw 'Noto did not exit cleanly' }
    $afterClose = Stored $Meeting
    Start-Fresh 'Dark'
    Edit-Card 'Weekly sync'
    Add-Result $run '11 closed and opened again: the same source in the database and in the editor' ($afterClose -eq $value -and (Editor-Value) -eq $value) "db=$($afterClose -eq $value) editor=$((Editor-Value) -eq $value)"

    # 12 - Dark
    $darkEdit = Shot 'dark-editing'
    Send-ToNoto @() 0x1B 900
    $darkStack = Shot 'dark-stack'
    $darkRead = Read-Text (Card 'Groceries')
    Add-Result $run '12 Dark: cards rendered and the editor styled the same way (see the screenshots)' ($darkRead -match '☐' -and $darkRead -notmatch '\[ \]') "screenshots: $lightStack $lightEdit $darkStack $darkEdit"

    # 14 - Tab nests a list item, Shift+Tab un-nests it (the Groceries note, in Dark)
    Edit-Card 'Groceries'
    (Range-Of 'milk').Select(); Start-Sleep -Milliseconds 300
    Send-ToNoto @() 0x09
    $nested = (Editor-Value).Contains("`n  - [ ] milk")
    Send-ToNoto @(0x10) 0x09
    Add-Result $run '14 Tab nests a list item, Shift+Tab un-nests it' ($nested -and (Editor-Value).Contains("`n- [ ] milk`n")) "nested=$nested value='$((Editor-Value) -replace "`n", '\n')'"

    # 15 - Alt+Down, Alt+Up
    (Range-Of 'milk').Select(); Start-Sleep -Milliseconds 300
    Send-ToNoto @(0x12) 0x28
    $down = (Editor-Value).Contains("- [x] bread`n- [ ] milk")
    Send-ToNoto @(0x12) 0x26
    Add-Result $run '15 Alt+Down and Alt+Up move the caret''s line' ($down -and (Editor-Value).Contains("- [ ] milk`n- [x] bread")) "down=$down value='$((Editor-Value) -replace "`n", '\n')'"

    # 16 - a click on a task's checkbox toggles it; a click on its text does not
    $box = Centre-Of (Range-Of '[x]')
    Click-At $box[0] $box[1]
    $unchecked = (Editor-Value).Contains("- [ ] bread")
    $boxRange = Range-Of '[ ] bread'
    [void]$boxRange.MoveEndpointByUnit([System.Windows.Automation.Text.TextPatternRangeEndpoint]::End, [System.Windows.Automation.Text.TextUnit]::Character, -6)
    $box = Centre-Of $boxRange
    Click-At $box[0] $box[1]
    $rechecked = (Editor-Value).Contains("- [x] bread")
    $text = Centre-Of (Range-Of 'bread')
    Click-At $text[0] $text[1]
    $untouched = (Editor-Value).Contains("- [x] bread")
    $checkShot = Shot 'dark-checkboxes'
    Add-Result $run '16 a click on a checkbox toggles its task; a click on its text does not' ($unchecked -and $rechecked -and $untouched) "unchecked=$unchecked rechecked=$rechecked text-click-untouched=$untouched screenshot: $checkShot"

    # 17 - formatted paste, and plain paste of the same clipboard; the clipboard restored after
    $savedClip = Get-Clipboard -Raw
    try {
        Set-HtmlClipboard "<b>bold</b> and <a href='https://example.com/x'>a link</a>" 'bold and a link'
        Send-ToNoto @(0x11) 0x23 300
        Send-ToNoto @() 0x0D 300
        Send-ToNoto @(0x11) 0x56 900
        $formatted = (Editor-Value).EndsWith('**bold** and [a link](https://example.com/x)')
        Send-ToNoto @() 0x0D 300
        Send-ToNoto @(0x11, 0x10) 0x56 900
        # Enter after a task continues the list: both pastes land in a new task item.
        $plain = (Editor-Value).EndsWith("`n- [ ] bold and a link")
        Add-Result $run '17 Ctrl+V pastes HTML as Markdown; Ctrl+Shift+V pastes it as plain text' ($formatted -and $plain) "formatted=$formatted plain=$plain tail='$(((Editor-Value).Substring([Math]::Max(0, (Editor-Value).Length - 70))) -replace "`n", '\n')'"
    }
    finally { if ($null -ne $savedClip) { Set-Clipboard -Value $savedClip } else { Set-Clipboard -Value $null } }

    # 18 - switching to the next note
    $mark = @(Traces 'Noto\.Editor').Count
    Send-ToNoto @(0x11, 0x12) 0x28 1200
    $switched = @(Traces 'Noto\.Editor' | Select-Object -Skip $mark | Where-Object { $_ -match 'Noto\.Editor rendered' })[-1]
    Add-Result $run '18 switching to the next note: first frame recorded' ($null -ne $switched -and (Editor-Value) -eq 'A plain note with no markup at all.') "first frame: $(Ms $switched) ms"
    Send-ToNoto @(0x11, 0x12) 0x26 1200
    Send-ToNoto @() 0x1B 900

    # 20 - a keystroke the editor has not yet reported, then Escape at once: one SendInput, read before autosave could
    Edit-Card 'Groceries'
    Send-ToNoto @(0x11) 0x23 300
    if ([NotoVal.Win32]::GetForegroundWindow() -ne $script:noto.Hwnd) { throw 'refusing to send keys: Noto is not the foreground window' }
    [NotoVal.Win32]::Keys(@([NotoVal.Win32]::Vk(0x5A, $false), [NotoVal.Win32]::Vk(0x5A, $true), [NotoVal.Win32]::Vk(0x1B, $false), [NotoVal.Win32]::Vk(0x1B, $true)))
    Start-Sleep -Milliseconds 400
    $kept = Stored $Groceries
    Add-Result $run '20 a key typed and Escape at once: the save on leaving holds the key' ($kept.EndsWith('z')) "stored tail='$(($kept.Substring([Math]::Max(0, $kept.Length - 25))) -replace "`n", '
')'"

    # 21 - F8 (#151): the formatting toolbar and the highlight, in Dark
    $mark = [System.Drawing.Color]::FromArgb(0x5A, 0x4B, 0x00)
    Edit-Card 'A plain note with no markup at all.'
    $before = Mark-Pixels (Editor) $mark
    (Range-Of 'no markup').Select(); Start-Sleep -Milliseconds 600
    $shown = Visible-Id 'ToolbarHighlight'; $kept = $AE::FocusedElement.Current.AutomationId
    (Find-ById 'ToolbarHighlight').GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep -Milliseconds 700
    $value = Editor-Value; $focus = $AE::FocusedElement.Current.AutomationId
    $shot = Shot 'toolbar-dark'
    Send-ToNoto @() 0x23 500   # End: a caret, the highlight no longer under the selection
    $hidden = -not (Visible-Id 'ToolbarHighlight'); $after = Mark-Pixels (Editor) $mark
    Add-Result $run '21 a selection shows the toolbar, focus kept; Highlight writes ::text:: and draws it; a caret hides the toolbar' ($shown -and $kept -eq 'NoteEditor' -and $value -eq 'A plain note with ::no markup:: at all.' -and $before -eq 0 -and $after -gt 20 -and $focus -eq 'NoteEditor' -and $hidden) "shown=$shown focus=$kept/$focus value='$value' mark px=$before->$after hidden=$hidden $shot"
    Send-ToNoto @() 0x1B 900
    $card = Card 'A plain note with ::no markup:: at all.'
    $drawn = if ($card) { Mark-Pixels $card $mark } else { -1 }
    Send-ToNoto @(0x11) 0xBC 1200   # Ctrl+, : Settings
    Choose-Combo 'FormatToolbarSetting' 'Off'
    $stored = Stored-Setting 'editor.format-toolbar-placement'
    Send-ToNoto @() 0x1B 1200
    Edit-Card 'A plain note with ::no markup:: at all.'
    (Range-Of 'plain').Select(); Start-Sleep -Milliseconds 600
    $none = -not (Visible-Id 'ToolbarHighlight')
    Add-Result $run '21 the card draws the highlight; turned off in Settings (stored), a selection shows no toolbar' ($drawn -gt 20 -and $stored -eq 'Off' -and $none) "card mark px=$drawn stored=$stored no toolbar=$none"
    Set-EditorText 'A plain note with no markup at all.'   # as the cases after this one expect it
    Send-ToNoto @() 0x1B 900

    # 22 - F19 (#158): clear checked tasks, one undo step
    Edit-Card 'A plain note with no markup at all.'
    $tasks = "Errands`n- [x] post`n- [ ] bank`n- [x] shop`nthen home"
    Set-EditorText $tasks
    Send-ToNoto @(0x11, 0x10) 0x54 600   # Ctrl+Shift+T
    $cleared = Editor-Value
    Send-ToNoto @(0x11) 0x5A 600         # Ctrl+Z: one step
    $undone = Editor-Value
    Send-ToNoto @(0x11) 0x59 600         # Ctrl+Y
    $redone = Editor-Value
    Send-ToNoto @(0x11) 0x5A 600
    (Find-ById 'CardFormatButton').GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep -Milliseconds 700
    @($AE::RootElement.FindAll($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::NameProperty, 'Clear checked tasks')) | Where-Object { $_.Current.ProcessId -eq $script:noto.Pid })[0].GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep -Milliseconds 700
    $byMenu = Editor-Value
    Add-Result $run '22 Ctrl+Shift+T removes every checked task, the rest kept; one undo brings them back; the menu does the same' ($cleared -eq "Errands`n- [ ] bank`nthen home" -and $undone -eq $tasks -and $redone -eq $cleared -and $byMenu -eq $cleared -and $AE::FocusedElement.Current.AutomationId -eq 'NoteEditor') "cleared='$($cleared -replace "`n", ' | ')' undone same=$($undone -eq $tasks) redone same=$($redone -eq $cleared) menu same=$($byMenu -eq $cleared)"
    Set-EditorText 'A plain note with no markup at all.'   # as the cases after this one expect it
    Send-ToNoto @() 0x1B 900

    # 23 - #194 (G36, G37, D16): Ctrl+] / Ctrl+[ (VK_OEM_6 / VK_OEM_4) and the Format menu's Insert separator
    Edit-Card 'A plain note with no markup at all.'
    $list = "Packing`n- socks`n- shoes"
    Set-EditorText $list
    (Range-Of 'shoes').Select(); Start-Sleep -Milliseconds 300
    Send-ToNoto @(0x11) 0xDD 600   # Ctrl+]
    $indented = Editor-Value
    Send-ToNoto @(0x11) 0xDB 600   # Ctrl+[
    $outdented = Editor-Value
    Send-ToNoto @(0x11) 0xDD 600
    Send-ToNoto @(0x11) 0x5A 600   # Ctrl+Z: the indent was one step
    $undone = Editor-Value
    (Range-Of 'Packing').Select(); Start-Sleep -Milliseconds 300
    Send-ToNoto @(0x11) 0xDD 600   # Ctrl+] on a plain line: nothing
    $plain = Editor-Value
    Send-ToNoto @(0x11) 0x23 300   # Ctrl+End
    (Find-ById 'CardFormatButton').GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep -Milliseconds 700
    @($AE::RootElement.FindAll($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::NameProperty, 'Insert separator')) | Where-Object { $_.Current.ProcessId -eq $script:noto.Pid })[0].GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep -Milliseconds 700
    $separated = Editor-Value
    Send-ToNoto @(0x11) 0x5A 600   # Ctrl+Z: the separator was one step
    $unseparated = Editor-Value
    Add-Result $run '23 Ctrl+] nests and Ctrl+[ un-nests a list item, one undo step, nothing on a plain line; Insert separator adds a --- line, one undo step' ($indented -eq "Packing`n- socks`n  - shoes" -and $outdented -eq $list -and $undone -eq $list -and $plain -eq $list -and $separated -eq "$list`n`n---`n" -and $unseparated -eq $list -and $AE::FocusedElement.Current.AutomationId -eq 'NoteEditor') "indented='$($indented -replace "`n", '
')' outdented same=$($outdented -eq $list) undone same=$($undone -eq $list) plain same=$($plain -eq $list) separated='$($separated -replace "`n", '
')' undone same=$($unseparated -eq $list)"
    Set-EditorText 'A plain note with no markup at all.'   # as the cases after this one expect it
    Send-ToNoto @() 0x1B 900

    # 24 - D39/D41 (#187): code pasted as a code block when Settings asks; otherwise exactly the clipboard's text
    $f = '```'
    $code = "cd src`r`ndotnet build -c Release`r`ngit status"
    $codeLf = "cd src`ndotnet build -c Release`ngit status"
    $savedClip = Get-Clipboard -Raw
    try {
        Send-ToNoto @(0x11) 0xBC 1200   # Ctrl+, : Settings
        (Find-ById 'PasteCodeBlockSetting').GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Toggle(); Start-Sleep -Milliseconds 500
        $on = Stored-Setting 'editor.paste-code-block'
        Send-ToNoto @() 0x1B 1200
        Edit-Card 'A plain note with no markup at all.'
        Set-EditorText 'Code:'
        Send-ToNoto @(0x11) 0x23 300
        Set-Clipboard -Value $code; Start-Sleep -Milliseconds 300
        Send-ToNoto @(0x11) 0x56 900
        $fenced = Editor-Value
        # An editor's copy (VS Code's): HTML with no <pre>, its lines in divs, and the code as plain text.
        Set-HtmlClipboard "<div style='white-space: pre;'><div><span style='color: #569cd6;'>const</span> x = 1;</div><div>console.log(x);</div></div>" "const x = 1;`r`nconsole.log(x);"
        Send-ToNoto @(0x11) 0x56 900
        $fromEditor = Editor-Value
        Send-ToNoto @(0x11, 0x10) 0x56 900   # Ctrl+Shift+V: plain, never fenced
        $plainKey = Editor-Value
        # A web address over a selection is still its link (D53), the setting on.
        Set-EditorText 'read the spec today'
        (Range-Of 'spec').Select(); Start-Sleep -Milliseconds 300
        Set-Clipboard -Value 'https://example.com/spec'; Start-Sleep -Milliseconds 300
        Send-ToNoto @(0x11) 0x56 900
        $linked = Editor-Value
        $wantFenced = "Code:`n$f`n$codeLf`n$f`n"
        $wantEditor = "$wantFenced$f`nconst x = 1;`nconsole.log(x);`n$f`n"
        Add-Result $run '24 on (stored): Ctrl+V of code makes a code block, an editor''s HTML copy too; Ctrl+Shift+V plain; a link over a selection still links' ($on -eq 'true' -and $fenced -eq $wantFenced -and $fromEditor -eq $wantEditor -and $plainKey -eq "${wantEditor}const x = 1;`nconsole.log(x);" -and $linked -eq 'read the [spec](https://example.com/spec) today') "stored=$on fenced=$($fenced -eq $wantFenced) editor=$($fromEditor -eq $wantEditor) plain=$($plainKey -eq "${wantEditor}const x = 1;`nconsole.log(x);") linked='$linked' value='$($plainKey -replace "`n", '\n')'"
        Set-EditorText 'A plain note with no markup at all.'
        Send-ToNoto @() 0x1B 900

        Send-ToNoto @(0x11) 0xBC 1200
        (Find-ById 'PasteCodeBlockSetting').GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Toggle(); Start-Sleep -Milliseconds 500
        $off = Stored-Setting 'editor.paste-code-block'
        Send-ToNoto @() 0x1B 1200
        Edit-Card 'A plain note with no markup at all.'
        Set-EditorText 'Code:'
        Send-ToNoto @(0x11) 0x23 300
        Set-Clipboard -Value $code; Start-Sleep -Milliseconds 300
        Send-ToNoto @(0x11) 0x56 900
        $asIs = Editor-Value
        Add-Result $run '24 off (stored): Ctrl+V of code pastes exactly the clipboard''s text, no fence and no spaces added' ($off -eq 'false' -and $asIs -eq "Code:$codeLf") "stored=$off value='$($asIs -replace "`n", '\n')'"
    }
    finally { if ($null -ne $savedClip) { Set-Clipboard -Value $savedClip } else { Set-Clipboard -Value $null } }
    Set-EditorText 'A plain note with no markup at all.'   # as the cases after this one expect it
    Send-ToNoto @() 0x1B 900

    # 25 - #195 (D27, D45): Code mode, chosen from the card's menu. The text shows exactly as typed: '**' not hidden,
    # 'bold' not bold, '# heading' no larger than the rest, all in the code font; Tab types four spaces; the card reads
    # it raw and is titled by its raw first line; and the mode survives a restart. Then Markdown again renders it.
    $before23 = Card-Mode 'A plain note with no markup at all.' 'Code'
    $storedCode = Stored-Mode $CodeModeNoteId
    $helpCode = (Card 'A plain note with no markup at all.').Current.HelpText
    Edit-Card 'A plain note with no markup at all.'
    $raw = "# heading`n**bold** and _it_ text"
    Set-EditorText $raw
    $stars = Range-Of '**'
    $hidden23 = if ($stars) { $stars.GetAttributeValue($TP::IsHiddenAttribute) } else { 'no range' }
    $weight23 = (Range-Of 'bold').GetAttributeValue($TP::FontWeightAttribute)
    $headSize = (Range-Of 'heading').GetAttributeValue($TP::FontSizeAttribute)
    $textSize = (Range-Of 'text').GetAttributeValue($TP::FontSizeAttribute)
    $font23 = [string](Range-Of 'heading').GetAttributeValue($TP::FontNameAttribute)
    Send-ToNoto @(0x11) 0x23 600   # Ctrl+End
    Send-ToNoto @() 0x09 600       # Tab
    $tabbed = (Editor-Value) -eq "$raw    " -and $AE::FocusedElement.Current.AutomationId -eq 'NoteEditor'
    Set-EditorText $raw
    Start-Sleep -Milliseconds 1700
    Send-ToNoto @() 0x1B 900
    $read23 = Read-Text (Card '# heading')
    $shot23 = Shot 'code-mode'
    if (-not (Stop-Noto $script:noto)) { throw 'Noto did not exit cleanly' }
    Start-Fresh 'Dark'
    $card23 = Card '# heading'
    $kept23 = (Stored-Mode $CodeModeNoteId) -eq 'Code' -and $card23 -and $card23.Current.HelpText -match 'Code' -and (Read-Text $card23) -match '\*\*bold\*\*'
    Edit-Card '# heading'
    $reopened = (Editor-Value) -eq $raw -and (Range-Of '**').GetAttributeValue($TP::IsHiddenAttribute) -eq $false
    Send-ToNoto @() 0x1B 900
    $beforeBack = Card-Mode '# heading' 'Markdown'
    $rendered23 = Read-Text (Card 'heading')
    Add-Result $run '25 Code from the menu: markup raw, not hidden, bold or larger, in the code font; Tab types 4 spaces; kept across a restart; Markdown renders it again' ($before23 -eq 'Markdown' -and $storedCode -eq 'Code' -and $helpCode -match 'Code' -and $hidden23 -eq $false -and [int]$weight23 -lt 600 -and [double]$headSize -eq [double]$textSize -and $font23 -match 'Cascadia Mono|Consolas' -and $tabbed -and $read23 -match '# heading' -and $read23 -match '\*\*bold\*\*' -and $kept23 -and $reopened -and $beforeBack -eq 'Code' -and (Stored-Mode $CodeModeNoteId) -eq 'Markdown' -and $rendered23 -notmatch '\*\*|#') "checked=$before23 stored=$storedCode help='$helpCode' hidden=$hidden23 weight=$weight23 size=$headSize/$textSize font='$font23' tab=$tabbed read='$($read23 -replace "`r|`n", ' | ')' restart=$kept23 reopened=$reopened back-checked=$beforeBack rendered='$($rendered23 -replace "`r|`n", ' | ')' $shot23"
    Edit-Card 'heading'
    Set-EditorText 'A plain note with no markup at all.'   # as the cases after this one expect it
    Send-ToNoto @() 0x1B 900

    # 26 - #235 (D21): Ctrl+\ (VK_OEM_5) and the Format menu's Clear formatting, one undo step
    Edit-Card 'A plain note with no markup at all.'
    $formatted = 'Plan: **bold** *it* ~~old~~ ==under== ::mark:: `code` [link](https://example.com) end'
    Set-EditorText 'Plan: '
    Send-ToNoto @(0x11) 0x23 300   # Ctrl+End
    Type-Text $formatted.Substring(6)
    $typed = Editor-Value
    Send-ToNoto @(0x11) 0x41 300   # Ctrl+A
    Send-ToNoto @(0x11) 0xDC 600   # Ctrl+\ (VK_OEM_5)
    $plainAgain = Editor-Value
    Send-ToNoto @(0x11) 0x5A 600   # Ctrl+Z: the clear was one step
    $restored = Editor-Value
    (Range-Of 'bold').Select(); Start-Sleep -Milliseconds 300
    (Find-ById 'CardFormatButton').GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep -Milliseconds 700
    @($AE::RootElement.FindAll($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::NameProperty, 'Clear formatting')) | Where-Object { $_.Current.ProcessId -eq $script:noto.Pid })[0].GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep -Milliseconds 700
    $boldCleared = Editor-Value
    Add-Result $run '26 Ctrl+\ clears every mark in the selection to its text, a link to its text, one undo step; the menu''s Clear formatting clears only the selected span' ($typed -eq $formatted -and $plainAgain -eq 'Plan: bold it old under mark code link end' -and $restored -eq $formatted -and $boldCleared -eq ($formatted -replace '\*\*bold\*\*', 'bold') -and $AE::FocusedElement.Current.AutomationId -eq 'NoteEditor') "typed same=$($typed -eq $formatted) cleared='$plainAgain' undone same=$($restored -eq $formatted) menu='$boldCleared'"
    Set-EditorText 'A plain note with no markup at all.'   # as the cases after this one expect it
    Send-ToNoto @() 0x1B 900

    # 27 - D23 (#244): Move checked tasks to the bottom, turned on in Settings: Ctrl+. checks the first task and moves it
    # last, the selection with it; one Ctrl+Z undoes the check and the move together
    Send-ToNoto @(0x11) 0xBC 1200   # Ctrl+, : Settings
    (Find-ById 'CheckedTasksToBottomSetting').GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Toggle(); Start-Sleep -Milliseconds 500
    $bottomOn = Stored-Setting 'editor.checked-tasks-to-bottom'
    Send-ToNoto @() 0x1B 1200
    Edit-Card 'A plain note with no markup at all.'
    $three = "Today`n- [ ] alpha`n- [ ] beta`n- [ ] gamma"
    Set-EditorText $three
    (Range-Of 'alpha').Select(); Start-Sleep -Milliseconds 300
    Send-ToNoto @(0x11) 0xBE 600   # Ctrl+. (VK_OEM_PERIOD): check or uncheck
    $moved26 = Editor-Value
    $selected26 = @((Editor).GetCurrentPattern($TP::Pattern).GetSelection())[0].GetText(-1)
    Send-ToNoto @(0x11) 0x5A 600   # Ctrl+Z: one step
    $restored26 = Editor-Value
    Set-EditorText 'A plain note with no markup at all.'   # as the cases after this one expect it
    Send-ToNoto @() 0x1B 900
    Send-ToNoto @(0x11) 0xBC 1200
    (Find-ById 'CheckedTasksToBottomSetting').GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Toggle(); Start-Sleep -Milliseconds 500
    $bottomOff = Stored-Setting 'editor.checked-tasks-to-bottom'
    Send-ToNoto @() 0x1B 1200
    $want26 = "Today`n- [ ] beta`n- [ ] gamma`n- [x] alpha"
    Add-Result $run '27 Move checked tasks to the bottom on (stored): Ctrl+. on the first of three tasks moves it last, selection with it; one Ctrl+Z restores the list' ($bottomOn -eq 'true' -and $moved26 -eq $want26 -and $selected26 -eq 'alpha' -and $restored26 -eq $three -and $bottomOff -eq 'false') "stored=$bottomOn moved='$($moved26 -replace "`n", ' | ')' selected='$selected26' restored same=$($restored26 -eq $three) off=$bottomOff"

    # 28 - #248 (B21, G25, I6): Ctrl+P opens Windows' print dialog with Noto still shown; Escape cancels it
    Edit-Card 'Groceries'
    $before28 = Editor-Value
    $stored28 = Stored $Groceries
    $mark28 = @(Traces 'Noto\.(Print|Workspace held)').Count
    $tops = @($AE::RootElement.FindAll($Scope::Children, [System.Windows.Automation.Condition]::TrueCondition) | ForEach-Object { $_.Current.NativeWindowHandle })
    Send-ToNoto @(0x11) 0x50 0   # Ctrl+P
    $dialog = $null; $deadline = (Get-Date).AddSeconds(15)
    while (-not $dialog -and (Get-Date) -lt $deadline) {
        Start-Sleep -Milliseconds 300
        $new = @($AE::RootElement.FindAll($Scope::Children, [System.Windows.Automation.Condition]::TrueCondition) | Where-Object { $_.Current.NativeWindowHandle -notin $tops -and $_.Current.NativeWindowHandle -ne $script:noto.Hwnd.ToInt32() })
        $dialog = @($new | Where-Object { $_.Current.Name -match 'Print' }) + @($new) | Select-Object -First 1
    }
    Start-Sleep -Milliseconds 2000   # long enough for a deactivation hide, were the drawer not held
    $during28 = Get-WindowEvidence $script:noto
    $dialogPid = if ($dialog) { $dialog.Current.ProcessId } else { 0 }
    $dialogText = if ($dialog) { "name='$($dialog.Current.Name)' class='$($dialog.Current.ClassName)' pid=$dialogPid noto-pid=$($script:noto.Pid)" } else { 'no dialog' }
    $shot28 = Shot 'print-dialog'
    if ($dialog -and $ProbePrintUi) { $null = Save-PrintUiProbe $dialog $new 'print-ui' }   # evidence only: no result of its own
    if ($dialog) {
        # Escape only reaches the dialog: never sent unless the foreground window is it, or is in its process.
        $fg = [NotoVal.Win32]::GetForegroundWindow(); $fgPid = 0; [void][NotoVal.Win32]::GetWindowThreadProcessId($fg, [ref]$fgPid)
        if ($fg -ne [IntPtr]$dialog.Current.NativeWindowHandle -and ($fgPid -ne $dialogPid -or $fgPid -eq $script:noto.Pid)) { throw "refusing to send Escape: the foreground window is not the print dialog (fg pid $fgPid)" }
        [NotoVal.Win32]::Keys(@([NotoVal.Win32]::Vk(0x1B, $false), [NotoVal.Win32]::Vk(0x1B, $true)))
    }
    $deadline = (Get-Date).AddSeconds(10); $done28 = $null
    while (-not $done28 -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 300; $done28 = @(Traces 'Noto\.Print completed')[-1] }
    Start-Sleep -Milliseconds 1200
    $traces28 = @(Traces 'Noto\.(Print|Workspace held)' | Select-Object -Skip $mark28)
    $after28 = Get-WindowEvidence $script:noto
    $focus28 = $AE::FocusedElement.Current.AutomationId
    $shown28 = { param($e) $e.WsVisible -and -not $e.Minimized -and $e.Cloaked -eq 0 }
    $held28 = ($traces28 -match 'held=True').Count -ge 1 -and ($traces28 -match 'held=False').Count -ge 1
    $value28 = Editor-Value
    Add-Result $run '28 Ctrl+P opens Windows'' print dialog with Noto shown and held; Escape cancels it: Noto still shown, focus in the note, the note unchanged' ($null -ne $dialog -and ($traces28 -match 'Noto\.Print shown=True').Count -ge 1 -and (& $shown28 $during28) -and $done28 -match 'completion=(Canceled|Abandoned)' -and $held28 -and (& $shown28 $after28) -and $focus28 -eq 'NoteEditor' -and $value28 -eq $before28 -and (Stored $Groceries) -eq $stored28) "dialog: $dialogText; during: visible=$($during28.WsVisible) cloaked=$($during28.Cloaked) foreground-pid=$($during28.ForegroundPid); after: visible=$($after28.WsVisible) cloaked=$($after28.Cloaked) foreground=$($after28.IsForeground) focus=$focus28; unchanged: editor=$($value28 -eq $before28) stored=$((Stored $Groceries) -eq $stored28); traces: $($traces28 -replace '^.*(Noto\.)', '$1' -join ' | ') $shot28"
    if ([NotoVal.Win32]::GetForegroundWindow() -ne $script:noto.Hwnd) { Bring-Forward }
    Send-ToNoto @() 0x1B 900

    # 29 - D25, J6: the formatting toolbar above, below or off
    $window29 = $AE::FromHandle($script:noto.Hwnd).Current.BoundingRectangle
    $seen29 = [ordered]@{}
    foreach ($choice in 'Above the selection', 'Below the selection', 'Off') {
        Send-ToNoto @(0x11) 0xBC 1200   # Ctrl+, : Settings
        Choose-Combo 'FormatToolbarSetting' $choice
        $seen29[$choice] = Stored-Setting 'editor.format-toolbar-placement'
        Send-ToNoto @() 0x1B 1200
        Edit-Card 'A plain note with no markup at all.'
        $range29 = Range-Of 'no markup'; $range29.Select(); Start-Sleep -Milliseconds 700
        $sel = @($range29.GetBoundingRectangles())[0]
        $bar = By-Id 'ToolbarHighlight'
        $seen29["$choice bar"] = if ($bar -and -not $bar.Current.IsOffscreen) { $r = $bar.Current.BoundingRectangle; "top=$([int]$r.Top) bottom=$([int]$r.Bottom) sel top=$([int]$sel.Y) bottom=$([int]($sel.Y + $sel.Height))" } else { 'none' }
        $seen29["$choice shot"] = Shot ("toolbar-" + (($choice -split ' ')[0]).ToLowerInvariant())
        $seen29["$choice sel"] = $sel; $seen29["$choice rect"] = if ($bar -and -not $bar.Current.IsOffscreen) { $bar.Current.BoundingRectangle } else { $null }
        Send-ToNoto @() 0x1B 900
    }
    # Room on a side: the bar's height and the gap fit between the selection and the window's edge.
    $above29 = $seen29['Above the selection rect']; $below29 = $seen29['Below the selection rect']
    $sel29 = $seen29['Above the selection sel']
    $roomAbove29 = $null -ne $above29 -and ($sel29.Y - $window29.Top) -ge ($above29.Height + 4)
    $roomBelow29 = $null -ne $below29 -and ($window29.Bottom - ($sel29.Y + $sel29.Height)) -ge ($below29.Height + 4)
    $aboveOk = $null -ne $above29 -and $(if ($roomAbove29) { $above29.Bottom -le $sel29.Y + 1 } else { $above29.Top -ge $sel29.Y + $sel29.Height - 1 })
    $belowOk = $null -ne $below29 -and $(if ($roomBelow29) { $below29.Top -ge $sel29.Y + $sel29.Height - 1 } else { $below29.Bottom -le $sel29.Y + 1 })
    $offOk = $null -eq $seen29['Off rect']
    Add-Result $run '29 Formatting toolbar placement: Above (default) puts the bar above the selection, Below puts its top under the selection''s bottom, Off shows none; stored as Above, Below, Off' ($seen29['Above the selection'] -eq 'Above' -and $seen29['Below the selection'] -eq 'Below' -and $seen29['Off'] -eq 'Off' -and $aboveOk -and $belowOk -and $offOk) "stored=$($seen29['Above the selection'])/$($seen29['Below the selection'])/$($seen29['Off']) above: $($seen29['Above the selection bar']) room=$roomAbove29; below: $($seen29['Below the selection bar']) room=$roomBelow29; off: $($seen29['Off bar'])"
    Set-EditorText 'A plain note with no markup at all.'   # as the cases after this one expect it
    Send-ToNoto @() 0x1B 900
    # 28b - opt-in (-PrintPdf): the note printed to "Microsoft Print to PDF", the file written under the run
    if ($PrintPdf) {
        $pdfOut = Join-Path $run.Root 'printed-note.pdf'; Assert-UnderRun $run $pdfOut
        if (-not (Get-CimInstance Win32_Printer -Filter "Name='$PdfPrinter'" -ErrorAction SilentlyContinue)) {
            Add-Invalid $run "28b -PrintPdf: no printer named '$PdfPrinter' on this machine; nothing was printed"
        }
        else {
            $jobsBefore = @(Pdf-Jobs | ForEach-Object { $_.JobId })
            try {
                Edit-Card 'Groceries'
                $mark28b = @(Traces 'Noto\.Print').Count
                $open = Open-PrintDialog
                if (-not $open.Dialog) { Add-Invalid $run '28b -PrintPdf: the print dialog did not open'; throw 'no print dialog' }
                $controls = Find-PrintPdfControls $open.Dialog
                $problem = $null
                if (-not $controls.Combo) { $problem = "no ComboBox named like 'Printer'" }
                elseif (-not $controls.Print) { $problem = "no Button named 'Print'" }
                elseif (-not (Select-PdfPrinter $open.Dialog $controls.Combo)) { $problem = "no item named '$PdfPrinter' in the printer list" }
                else {
                    # Never print anywhere else: the choice is read back, and Print is pressed only if it says the PDF printer.
                    $chosen = Chosen-Printer $controls.Combo
                    if ($chosen -notmatch [regex]::Escape($PdfPrinter)) { $problem = "the printer list says '$chosen', not '$PdfPrinter'" }
                }
                if ($problem) {
                    $files = Save-PrintUiProbe $open.Dialog $open.New 'print-ui-28b'
                    Add-Invalid $run "28b -PrintPdf: the print dialog's controls were not found as expected ($problem); nothing was printed; tree and screenshots: $files"
                    Cancel-PrintDialog $open.Dialog
                }
                else {
                    $controls.Print.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
                    $answered = $null; $answerError = ''
                    try { $answered = Answer-Dialog $pdfOut -Seconds 30 -Title $PdfSaveTitle -Context { 'after Print' } } catch { $answerError = $_.Exception.Message }
                    $deadline = (Get-Date).AddSeconds(45); $header = ''; $completed = $null
                    while ((Get-Date) -lt $deadline -and -not ($completed -and $header)) {
                        Start-Sleep -Milliseconds 500
                        $completed = @(Traces 'Noto\.Print completed' | Select-Object -Skip $mark28b)[-1]
                        if (Test-Path $pdfOut) { try { $fs = [System.IO.File]::Open($pdfOut, 'Open', 'Read', 'ReadWrite'); try { $b4 = [byte[]]::new(4); [void]$fs.Read($b4, 0, 4); $header = [System.Text.Encoding]::ASCII.GetString($b4) } finally { $fs.Dispose() } } catch { } }
                    }
                    Start-Sleep -Milliseconds 1500
                    $deadline = (Get-Date).AddSeconds(20)
                    while ((Get-Date) -lt $deadline -and @(Pdf-Jobs | Where-Object { $_.JobId -notin $jobsBefore }).Count) { Start-Sleep -Milliseconds 500 }
                    $left = @(Pdf-Jobs | Where-Object { $_.JobId -notin $jobsBefore })
                    $after28b = Get-WindowEvidence $script:noto
                    $size28b = if (Test-Path $pdfOut) { (Get-Item $pdfOut).Length } else { 0 }
                    Add-Result $run '28b Print to PDF: the note is written under the run as a PDF, no job left queued, Noto still shown' ($answered -eq $PdfSaveTitle -and $header -eq '%PDF' -and $size28b -gt 0 -and $completed -match 'completion=Submitted' -and $left.Count -eq 0 -and $after28b.WsVisible -and -not $after28b.Minimized -and $after28b.Cloaked -eq 0) "printer='$chosen' save dialog='$answered' $answerError file=$size28b bytes header='$header' completed='$completed' jobs left=$($left.Count) shown=$($after28b.WsVisible)"
                }
            }
            catch { Write-Host "  28b stopped: $($_.Exception.Message)" }
            finally {
                # Whatever happened: no save dialog left open, and no job of ours left in the printer's queue.
                Close-PdfSaveDialog
                if (-not (Wait-PrintUiClosed $(if ($open) { $open.Dialog } else { $null }))) { Write-Host '  28b: a print window is still open after 20 s' }
                foreach ($job in @(Pdf-Jobs | Where-Object { $_.JobId -notin $jobsBefore })) {
                    Write-Host "  28b: removing a queued job of '$PdfPrinter': $($job.Name)"
                    Get-PrintJob -PrinterName $PdfPrinter -ErrorAction SilentlyContinue | Where-Object { $_.Id -eq $job.JobId } | Remove-PrintJob -ErrorAction SilentlyContinue
                }
            }
            if ([NotoVal.Win32]::GetForegroundWindow() -ne $script:noto.Hwnd) { Bring-Forward }
            Send-ToNoto @() 0x1B 900
        }
    }

    # 13 - cost on realistic notes
    # The long notes follow the three short ones; Ctrl+Alt+Down (G12) edits the next card, scrolling it into view, so
    # a card far down the virtualised stack is reached the way a user reaches it.
    Edit-Card 'A plain note with no markup at all.'
    foreach ($size in $Sizes.Keys) {
        $mark = @(Traces 'Noto\.Editor').Count
        Send-ToNoto @(0x11, 0x12) 0x28 300
        # A long card takes a moment to scroll into view and realise its editor: wait for Noto's own load trace.
        $deadline = (Get-Date).AddSeconds(15); $load = $null
        while (-not $load -and (Get-Date) -lt $deadline) { $load = @(Traces 'Noto\.Editor' | Select-Object -Skip $mark | Where-Object { $_ -match 'Noto\.Editor loaded' })[-1]; if (-not $load) { Start-Sleep -Milliseconds 200 } }
        Start-Sleep -Milliseconds 500
        if (-not $load) { $null = Shot "no-load-$($size -replace ' ', '')"; Write-Host "focus=$($AE::FocusedElement.Current.AutomationId)|$($AE::FocusedElement.Current.ControlType.ProgrammaticName)|$($AE::FocusedElement.Current.Name)" }
        $rendered = @(Traces 'Noto\.Editor' | Select-Object -Skip $mark | Where-Object { $_ -match 'Noto\.Editor rendered' })[-1]
        Send-ToNoto @(0x11) 0x24 300
        Start-Sleep -Milliseconds 1000
        # One key at a time, each waited for: Noto's own trace of the work it does per keystroke (read back, parse,
        # restyle what changed).
        $changes = @()
        foreach ($ch in 'abcde'.ToCharArray()) {
            $before = @(Traces 'Noto\.Editor change').Count
            Type-Text $ch
            $deadline = (Get-Date).AddSeconds(5)
            while (@(Traces 'Noto\.Editor change').Count -le $before -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 10 }
            $line = @(Traces 'Noto\.Editor change')[-1]
            $changes += Ms $line
        }
        $title = (Editor-Value).Split("`n")[0]
        Add-Result $run "13 $size realistic note: load and keystroke cost recorded" ($null -ne $load -and $title -eq "abcdeLong note $size") "chars=$((Editor-Value).Length) load: $($load -replace '^.*Noto\.Editor ', '') | first frame: $(Ms $rendered) ms | per keystroke ms: $($changes -join ', ') | title='$title'"

        if ($size -eq '100 KB') {
            # 19 - the far end of a long note and back: from the key to the caret being there
            $clock = [System.Diagnostics.Stopwatch]::StartNew()
            Send-ToNoto @(0x11) 0x23 0
            while (-not (Caret-At-End) -and $clock.ElapsedMilliseconds -lt 10000) { Start-Sleep -Milliseconds 10 }
            $toEnd = $clock.ElapsedMilliseconds
            $clock.Restart()
            Send-ToNoto @(0x11) 0x24 0
            while (-not (Caret-At-Start) -and $clock.ElapsedMilliseconds -lt 10000) { Start-Sleep -Milliseconds 10 }
            $toStart = $clock.ElapsedMilliseconds
            # What one poll costs on its own, the caret already there: the harness's share of each number above.
            $clock.Restart(); $null = Caret-At-Start; $poll = $clock.ElapsedMilliseconds
            Add-Result $run '19 100 KB note: Ctrl+End and Ctrl+Home reach the far end' ($toEnd -lt 10000 -and $toStart -lt 10000) "Ctrl+End $toEnd ms, Ctrl+Home $toStart ms; one UI Automation poll alone $poll ms"
        }
    }
}) }
finally {
    $script:log.Dispose()
    Set-Content (Join-Path $run.Root 'trace.txt') ($script:log.All())
}
