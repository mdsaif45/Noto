#Requires -Version 7.4
<#
.SYNOPSIS
  Slice 1 settings: the Settings window (#386), driven through the real UI, with each change's live effect, persistence
  across a restart, the corrupt-value fallback and the keyboard-only path.

.DESCRIPTION
  One isolated data root seeded with a folder holding one note. Noto, the target app and every helper are started
  by the shell; the run happens on a temporary virtual desktop and the real data folders are checked unchanged.
  Settings are changed through UI Automation (Toggle, Selection) or real keys, and keys and clicks reach Noto only
  while it verifiably owns the foreground and the point. Every foreground claim is bracketed by negative controls; a
  grant makes the run INVALID. Evidence: UI Automation state, the window's own geometry, the settings rows in the
  isolated database, Noto's trace (Noto.Settings / Noto.Workspace / Noto.Hotkey / Noto.Login lines, never values a
  user typed), and a screenshot per theme for the visual review.

    1  entry: Ctrl+, from the folder list opens Settings in its own window, titled "Noto Settings" (the drawer's
       title is exactly "Noto"), focus on its page list, the drawer untouched; Escape closes the window, focus
       where it was; the header button opens it, a second open focuses the one window, and the title bar's close
       closes it; from the note list and from the editor the drawer is as it was, the editor's unsaved text intact
       (Ctrl+, from inside the editor's text opens it once, and the editor's typing, selection and Ctrl+W are
       unchanged); through each entry, twice, UI Automation has one SettingsRoot named Settings in the Settings
       window, each page holding its own controls once and none of another page's, and after each close none of it,
       the held element offscreen, the next open the same window again (it is hidden by its close, never rebuilt); the page list names the seven pages, and the last
       page is shown when it is opened again
    2  keyboard only, page by page: on each of the seven pages Tab visits every control in visual order and the next
       Tab returns to the page list; Down in the list moves to the next page and stays in it; Space toggles; Alt+Down,
       Down, Enter changes a ComboBox; Escape closes the window
    3  theme: Dark, Light, then System, each applied at once (the framework's ActualTheme), stored by name;
       a screenshot of each
    4  side: Left re-docks the shown drawer at once (flush with the work area's left edge), Right back
    5  Escape key: in the Settings window Escape closes it in every mode and never touches the drawer; on the drawer's
       folder list the stored behaviour applies (Do nothing, Hide Noto, Go back only); the default restored
    6  hide when I click elsewhere: off -> activating another app leaves Noto shown; on -> it hides
    7  single click: on -> one click enters a folder and one opens a note, and a double click opens no note it was
       not aimed at; off -> one click only selects, a double click enters
    8  shortcut: off -> the chord is released (this process can register it); on -> held again; with another process
       holding it, turning it on is refused with an announced message and the stored choice kept
    9  Start with Windows reflects Windows' own registration (read-only). With -RealRegistry, the one approved round
       trip: on writes exactly "<this exe>" --login, off removes it; Run and StartupApproved restored and compared
    10 data folder: Open in Explorer opens an Explorer window on the isolated data root (closed again)
    11 restart: every changed setting survives a restart and is in effect from the first frame
    12 corrupt rows: an unreadable theme and click setting read as their defaults and are left as they were
    13 the isolated database holds no setting key Noto does not declare
    14 rebinding (Slice 1.2b): the current chord works; the recorder starts and suspends it (a press is ignored, the
       page stays); a new chord registers, the old is released, and it is stored; the new chord shows Noto; a chord
       another process legitimately holds reaches the recorder all the same (observed below every application's
       shortcuts while recording), is refused, announced, nothing changes, the recorder is idle again and the current
       chord still works; a different, free chord then records and registers while the other process still holds
       its own; the show and hide chord pressed with Settings in front is ignored while recording and the drawer stays
       shown (the F17 case); Escape, losing activation and closing the Settings window cancel and give the chord back; every recording
       installs the keyboard observation once and removes it once; a restart keeps the new binding; the default is
       restored through the recorder
    15 layout (#144, D16): no setting reaches under the scroll bar (every setting is its own card, 4 DIP short of the
       viewer's edge, and its control ends inside the card's border and padding, 21 DIP short of it); each drop-down's
       open list lines up with its field, never shifted or past the screen edge; a screenshot of each open list
    16 the note text (F13, #154): Settings stores a size (18) and a font (Georgia); a card's text is shown in them, as
       UI Automation reads it; Ctrl+= on the note list stores and shows the next size (20); Ctrl+- in the editor, which
       hands it on, the one before (18), in Georgia; then both are set back
    17 the new-note shortcut (F17, #156): off by default and its chord free; turned on, Ctrl+Shift+Win+N is
       registered and stored; pressed from another app with Noto on the folder list, Noto comes in front with a new
       note in the folder and its editor focused; pressed again while editing, another; recorded as
       Ctrl+Shift+Win+J it registers, N is released, J is stored and makes a note; recording the show and hide chord
       is refused by name; turned off, J is released
    18 the note-from-clipboard shortcut (F18, #157): off by default; turned on, Ctrl+Shift+Win+V is registered; with
       text on the clipboard, pressed from another app: Noto in front with a new note holding exactly that text,
       edited; with a picture alone on the clipboard: a new note holding it, kept in the attachments; turned off, the
       chord is released (the clipboard restored after)
    19 the search shortcut (F21, #159): off by default; turned on, Ctrl+Shift+Win+F is registered; pressed from
       another app with Noto on the folder list: Noto in front with Search open and its box focused; pressed with
       Settings open: Search opens in the drawer and the Settings window stays open; turned off, the chord is released
    20 where a new note goes (#188, B5, J8): At the bottom by default; At the top is stored and applied at once; in the
       folder, Ctrl+N makes a note that is first in the folder (stored order and the note list's first card, edited);
       then At the bottom again
    21 the change-side and keep-open shortcuts (#198): both off by default; turned on, Ctrl+Shift+Win+S and K are
    22 open the last folder at start (#193): off by default, a restart starts on the folder list though a folder was
       open; on, a restart opens straight into the folder last opened (stored as the history's first); with that
       folder gone from the history (an id no folder has), a restart starts on the folder list; set back off
       registered; from another app with Noto hidden: K pins and S moves it to the left edge (stored), and Noto stays
       hidden and the other app in front; shown again, it is docked left and pinned; from another app with Noto shown
       behind it: S re-docks it right at once, K unpins it, neither takes the foreground or hides it; pressed with
       Settings open and in front: Side shows the new edge, the Settings window stays in front; turned off, both chords are released
    23 Hot Side (#185, A4): both edge reveals off by default and no pointer hook; Hot Side turned on installs the hook
       at once and is stored; with Noto hidden, the real pointer (absolute moves, which reach low-level hooks as
       SetCursorPos does not) brought to the docked edge's middle and left resting shows Noto, docked (whether it
       also took the foreground is recorded, not asserted); turned off, the hook is removed at once and the same rest
       leaves Noto hidden. The pointer is never clicked, and only moved on the display Noto docks to
    24 Open Bar (#185 part 2, A3): Off by default with no bar window, its drop switch on; Always shown creates the bar
       at once (stored), hidden while Noto is shown; with Noto hidden it is shown at the docked edge of the work area,
       narrow and only part of the edge's height (found by its title among Noto's own windows); with Settings still open
       and the drawer hidden (D6) the bar is not shown until Settings closes; one real click on it
       (only once the window under the pointer is the bar) shows Noto docked, through a launch, and the bar goes;
       Off destroys the window at once and none appears with Noto hidden. Whether the click's show took the
       foreground is recorded, not asserted
    25 ask which folder (#243, B6, J9): off by default; turned on (with the new-note shortcut), the shortcut pressed
       from another app brings Noto in front with the folder chooser focused, every folder listed, the recently opened
       first and the count said; typing "ask" leaves the one folder it matches; Enter makes the note there, edited;
       pressed again, Escape closes the chooser and makes nothing, Noto still shown and in front; both set back off
    26 Ctrl+Enter hides Noto (#255, A11, G13): off by default, and off Ctrl+Enter on a card does what it always did
       (edits it; Noto stays shown); turned on, it is stored, Ctrl+Enter on a card hides Noto through the one dismissal,
       and Ctrl+Enter in a note, the caret on plain text after typing, hides Noto with the typed text saved; in the
       Settings window Ctrl+Enter hides nothing; set back off
    27 a chord Noto uses in its own window is refused (#272): recording Ctrl+B for show and hide is refused by name
       ("Ctrl+B is Noto's bold shortcut"), the stored binding is unchanged
    29 Help: About Noto (#315): the version shown equals the frozen Noto.exe's product version; Copy version leaves
       "Noto <version>, Windows <build>" on the clipboard and says so; Open logs folder says "There are no logs yet."
       and creates nothing while the logs folder is absent, then opens an Explorer window on it once it is there
    30 a new note gets a random colour (#341, J24): New note colour reads Random on a fresh install with nothing
       stored; in a fresh folder, 8 notes made with Ctrl+N each store a ColorKey from note1 to note6, at least 3
       colours appear and no two notes in a row share one; chosen None (stored as the empty string), 3 more notes
       store no ColorKey (NULL); Random chosen again is stored by name

.EXAMPLE
  pwsh -NoProfile -File tools/validation/Invoke-Settings.ps1 -NotoExe <frozen Release>\Noto.exe
  pwsh -NoProfile -File tools/validation/Invoke-InShell.ps1 -NotoExe <path>\Noto.exe Invoke-Settings -RealRegistry
#>
param([Parameter(Mandatory)] [string] $NotoExe, [switch] $RealRegistry, [string[]] $Only = @())
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'NotoValidation.psm1') -Force
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing
if (-not ('NotoVal.Instance' -as [type])) { Add-Type -Path (Join-Path $PSScriptRoot 'helpers/single-instance.cs') }
if (-not ('NotoVal.Pointer' -as [type])) {
    Add-Type -Namespace NotoVal -Name Pointer -MemberDefinition @'
[DllImport("user32.dll")] public static extern int GetSystemMetrics(int index);
[StructLayout(LayoutKind.Sequential)] public struct XY { public int X; public int Y; }
[DllImport("user32.dll")] public static extern bool GetCursorPos(out XY point);
[DllImport("user32.dll")] public static extern short GetAsyncKeyState(int key);
'@
}
if (-not ('NotoVal.Dpi' -as [type])) { Add-Type -Namespace NotoVal -Name Dpi -MemberDefinition '[DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr hwnd);' }
$NotoExe = (Resolve-Path $NotoExe).Path

$run = New-ValidationRun 'settings'
Write-Host "run $($run.Id)  exe $NotoExe"

$AE = [System.Windows.Automation.AutomationElement]
$Scope = [System.Windows.Automation.TreeScope]
$FolderId = '01J0000000000000000000F0S1'
$NoteId = '01J0000000000000000000N0S1'
$AskFolderId = '01J0000000000000000000F0S2'
$ColourFolderId = '01J0000000000000000000F0S3'
$ColourNoteId = '01J0000000000000000000N0S3'
$RunPath = 'Software\Microsoft\Windows\CurrentVersion\Run'
$ApprovedPath = 'Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run'
$Declared = @('activation.hotkey.enabled', 'activation.hotkey.binding', 'workspace.edge', 'workspace.width', 'workspace.escape', 'workspace.hide-on-deactivation', 'workspace.single-click-open', 'workspace.open-last-folder', 'workspace.recent-folders', 'appearance.theme', 'appearance.note-font', 'appearance.note-size', 'appearance.new-note-color', 'appearance.color-chips', 'appearance.line-height', 'appearance.paragraph-spacing', 'editor.format-toolbar', 'editor.format-toolbar-placement', 'editor.file-links', 'editor.color-copy-format', 'importing.picture', 'importing.text-file', 'importing.recycle-files', 'editor.paste-code-block', 'editor.checked-tasks-to-bottom', 'backup.automatic', 'backup.frequency', 'backup.folder', 'onboarding.welcome', 'activation.new-note.enabled', 'activation.new-note.binding', 'activation.clipboard-note.enabled', 'activation.clipboard-note.binding', 'activation.search.enabled', 'activation.search.binding', 'activation.change-side.enabled', 'activation.change-side.binding', 'activation.keep-open.enabled', 'activation.keep-open.binding', 'notes.new-placement', 'activation.hot-side.enabled', 'activation.drag-reveal.enabled', 'exporting.picture-background', 'exporting.picture-margins', 'exporting.picture-shape', 'exporting.picture-footer', 'notes.ask-folder', 'activation.open-bar.mode', 'activation.open-bar-drop.enabled', 'activation.tray-icon.enabled', 'workspace.ctrl-enter-hides', 'workspace.dock', 'appearance.theme-file', 'appearance.note-color-style', 'notes.new-mode', 'notes.recent-move-folders')

# ---------------------------------------------------------------- helpers

function Want([string] $Id) { $Only.Count -eq 0 -or $Only -contains $Id }
function Fg { [NotoVal.Win32]::GetForegroundWindow() }
function Ev { Get-WindowEvidence $noto }
function Trace-Mark { @($log.Lines($noto.Pid)).Count }
function Trace-Since([int] $Mark) { @($log.Lines($noto.Pid) | Select-Object -Skip $Mark) -join ' | ' }
function Wait-Trace([int] $Mark, [string] $Pattern, [int] $Seconds = 5) {
    $deadline = (Get-Date).AddSeconds($Seconds)
    while ((Get-Date) -lt $deadline) { if ((Trace-Since $Mark) -match $Pattern) { return $true }; Start-Sleep -Milliseconds 100 }
    $false
}
function Until([scriptblock] $Condition, [int] $Seconds = 5) {
    $deadline = (Get-Date).AddSeconds($Seconds)
    while ((Get-Date) -lt $deadline) { if (& $Condition) { return $true }; Start-Sleep -Milliseconds 100 }
    [bool](& $Condition)
}
function Settings-Hwnd {
    <# The Settings window (#386), found by its own title, "Noto Settings", never the drawer's exact "Noto". Zero when it is not open. #>
    $h = [NotoVal.Win32]::TopWindows([uint32]$noto.Pid) | Where-Object { [NotoVal.Win32]::Text($_) -eq 'Noto Settings' -and [NotoVal.Win32]::IsWindowVisible($_) } | Select-Object -First 1
    if ($h) { $h } else { [IntPtr]::Zero }
}
function Find-In([IntPtr] $Hwnd, [string] $Id) { $AE::FromHandle($Hwnd).FindFirst($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::AutomationIdProperty, $Id)) }
function Element([string] $Id) {
    <# Under the drawer's window, else under the Settings window when it is open: every id is in one of them. #>
    $e = Find-In $noto.Hwnd $Id
    if (-not $e) { $s = Settings-Hwnd; if ($s -ne [IntPtr]::Zero) { $e = Find-In $s $Id } }
    $e
}
function Visible-Id([string] $Id) { $e = Element $Id; [bool]($e -and -not $e.Current.IsOffscreen) }
function Show-Id([string] $Id) {
    <#
      The page is taller than the window since the Data rows (ADR-020), and each new row pushes the middle sections
      further down: a control that is there but scrolled out of view is brought into it, as a person would scroll, by
      the page's own scroll pattern in steps from the top (never by focus). Whether it is in view at the end.
    #>
    if ($PageOf.ContainsKey($Id) -and -not (Element $Id)) { Select-Page $PageOf[$Id] }
    if (Visible-Id $Id) { return $true }
    $scroll = Element 'SettingsScroll'
    if (-not ((Element $Id) -and $scroll)) { return $false }
    foreach ($percent in 0, 10, 20, 30, 40, 50, 60, 70, 80, 90, 100) {
        $scroll.GetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern).SetScrollPercent(-1, $percent)
        if (Until { Visible-Id $Id } 1) { return $true }
    }
    $false
}
function Find-ById([string] $Id, [int] $Seconds = 10) {
    # Only the selected page is in the tree: a control on another page is brought up by selecting its page first.
    if ($PageOf.ContainsKey($Id) -and -not (Element $Id)) { $null = Show-Id $Id }
    if (-not (Until { Visible-Id $Id } $Seconds) -and -not (Show-Id $Id)) { throw "no visible element '$Id' within ${Seconds}s" }
    # Seen as visible, then a moment later not found: the page's automation tree can be rebuilt under a lookup right
    # after Settings opens (seen after case 22's restarts). One short wait for it to come back, never a silent null.
    $e = Element $Id
    if (-not $e -and (Until { Visible-Id $Id } 3)) { $e = Element $Id }
    if (-not $e) { throw "'$Id' was visible, then gone" }
    $e
}
function Items([string] $ListId) {
    @((Find-ById $ListId).FindAll($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::ControlTypeProperty, [System.Windows.Automation.ControlType]::ListItem)))
}
function Count-In($Under, [string] $Id) { @($Under.FindAll($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::AutomationIdProperty, $Id))).Count }
$SettingsControls = @('ThemeFileSetting', 'InstallThemeButton', 'LaunchAtLoginSetting', 'HideOnDeactivationSetting', 'SingleClickSetting', 'OpenLastFolderSetting', 'NewNotePlacementSetting', 'NewNoteModeSetting', 'AskFolderSetting', 'SideSetting', 'EscapeSetting', 'HotSideSetting', 'DragRevealSetting', 'OpenBarSetting', 'OpenBarDropSetting', 'NotificationIconSetting', 'ThemeSetting', 'NoteColorStyleSetting', 'NewNoteColorSetting', 'ColorChipsSetting', 'NoteFontSetting', 'NoteSizeSetting', 'LineHeightSetting', 'ParagraphSpacingSetting', 'FormatToolbarSetting', 'FileLinksSetting', 'ColorCopyFormatSetting', 'PasteCodeBlockSetting', 'CheckedTasksToBottomSetting', 'PictureDropSetting', 'TextFileDropSetting', 'RecycleImportedFilesSetting', 'HotkeyEnabledSetting', 'NewNoteHotkeySetting', 'ClipboardNoteHotkeySetting', 'SearchHotkeySetting', 'ChangeSideHotkeySetting', 'KeepOpenHotkeySetting', 'CtrlEnterHidesSetting', 'RevealDataFolderButton', 'PictureBackgroundSetting', 'PictureMarginsSetting', 'PictureShapeSetting', 'PictureFooterSetting', 'BackupFolderButton', 'CopyVersionButton', 'OpenLogsButton')
# The seven pages (#386, D1) and the controls on each, in visual order. Only the selected page's panel is in UI Automation's tree.
$PageControls = [ordered]@{
    General = @('LaunchAtLoginSetting', 'OpenStartupAppsButton', 'HideOnDeactivationSetting', 'SingleClickSetting', 'OpenLastFolderSetting', 'NewNotePlacementSetting', 'NewNoteModeSetting', 'AskFolderSetting')
    Sidebar = @('SideSetting', 'EscapeSetting', 'HotSideSetting', 'DragRevealSetting', 'OpenBarSetting', 'OpenBarDropSetting', 'NotificationIconSetting')
    Appearance = @('ThemeSetting', 'ThemeFileSetting', 'InstallThemeButton', 'RevealThemeButton', 'RemoveThemeButton', 'NoteColorStyleSetting', 'NewNoteColorSetting', 'ColorChipsSetting', 'NoteFontSetting', 'NoteSizeSetting', 'LineHeightSetting', 'ParagraphSpacingSetting')
    Editor = @('FormatToolbarSetting', 'FileLinksSetting', 'ColorCopyFormatSetting', 'PasteCodeBlockSetting', 'CheckedTasksToBottomSetting', 'PictureDropSetting', 'TextFileDropSetting', 'RecycleImportedFilesSetting')
    Shortcuts = @('HotkeyRecorder', 'HotkeyEnabledSetting', 'NewNoteHotkeyRecorder', 'NewNoteHotkeySetting', 'ClipboardNoteHotkeyRecorder', 'ClipboardNoteHotkeySetting', 'SearchHotkeyRecorder', 'SearchHotkeySetting', 'ChangeSideHotkeyRecorder', 'ChangeSideHotkeySetting', 'KeepOpenHotkeyRecorder', 'KeepOpenHotkeySetting', 'CtrlEnterHidesSetting')
    Data = @('RevealDataFolderButton', 'BackupButton', 'AutomaticBackupSetting', 'BackupFrequencySetting', 'DefaultBackupFolderButton', 'BackupFolderButton', 'RestoreButton', 'ExportButton', 'ImportButton', 'DataCancelButton', 'PictureBackgroundSetting', 'PictureMarginsSetting', 'PictureShapeSetting', 'PictureFooterSetting')
    About = @('ShowWelcomeButton', 'CopyVersionButton', 'OpenLogsButton')
}
$PageOf = @{}
foreach ($page in $PageControls.Keys) { foreach ($id in $PageControls[$page]) { $PageOf[$id] = $page } }
foreach ($id in 'HotkeyMessage', 'HotkeyRecorderStatus', 'NewNoteHotkeyRecorderStatus') { $PageOf[$id] = 'Shortcuts' }
foreach ($id in 'AboutVersionText', 'AboutStatusText') { $PageOf[$id] = 'About' }
function Select-Page([string] $Page) {
    <# Chooses a page in the Settings window's list through UI Automation (its items are named for their page): no key or click involved. #>
    $nav = Element 'SettingsNav'
    if (-not $nav) { throw 'Settings is not open' }
    $item = $nav.FindFirst($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::NameProperty, $Page))
    if (-not $item) { throw "no Settings page named '$Page'" }
    $item.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select(); Start-Sleep -Milliseconds 400
}
function Focus-Key {
    <# The focused element's id; a page-list entry or a segment (Mode) has none of its own, so it is named for its list. #>
    $f = $AE::FocusedElement
    if ($f.Current.AutomationId) { $f.Current.AutomationId } elseif ($f.Current.ControlType -eq [System.Windows.Automation.ControlType]::ListItem -and [System.Windows.Automation.TreeWalker]::ControlViewWalker.GetParent($f).Current.AutomationId -in 'SettingsNav', 'ThemeSetting') { [System.Windows.Automation.TreeWalker]::ControlViewWalker.GetParent($f).Current.AutomationId } else { '' }
}
function Focus-Setting([string] $Id) {
    <# The keyboard on a setting: on its chosen segment, for the one shown whole. #>
    $e = Find-ById $Id
    if ($Id -eq 'ThemeSetting') { $e = $e.GetCurrentPattern([System.Windows.Automation.SelectionPattern]::Pattern).Current.GetSelection()[0] }
    $e.SetFocus(); Start-Sleep -Milliseconds 200
}
function Settings-Wrong {
    <# What is wrong with the open page as UI Automation has it: one SettingsRoot named Settings, each control exactly once in the window and inside it. Empty when nothing. #>
    $hwnd = Settings-Hwnd
    if ($hwnd -eq [IntPtr]::Zero) { return 'no Settings window' }
    $window = $AE::FromHandle($hwnd)
    $roots = Count-In $window 'SettingsRoot'
    if ($roots -ne 1) { return "SettingsRoot x$roots" }
    $root = Element 'SettingsRoot'
    if ($root.Current.Name -ne 'Settings') { return "SettingsRoot named '$($root.Current.Name)'" }
    if ((Count-In $AE::FromHandle($noto.Hwnd) 'SettingsRoot') -ne 0) { return 'a SettingsRoot is left in the drawer' }
    # Each page, chosen in turn, holds its own controls exactly once and none of another page's.
    $wrong = @()
    foreach ($page in $PageControls.Keys) {
        Select-Page $page
        foreach ($id in $SettingsControls) {
            $expected = if ($PageOf[$id] -eq $page) { 1 } else { 0 }
            if ((Count-In $window $id) -ne $expected -or (Count-In $root $id) -ne $expected) { $wrong += "$id not $expected on $page" }
        }
    }
    $wrong -join ', '
}
function Settings-Focusable {
    <# Every control on the open page a keyboard can reach, by id, as UI Automation reports it: what the Tab sequence must name. #>
    $condition = [System.Windows.Automation.PropertyCondition]::new($AE::IsKeyboardFocusableProperty, $true)
    # A segment is named for its choice: the track itself never has the keyboard.
    @((Element 'SettingsRoot').FindAll($Scope::Descendants, $condition) | ForEach-Object { if ($_.Current.AutomationId) { $_.Current.AutomationId } else { [System.Windows.Automation.TreeWalker]::ControlViewWalker.GetParent($_).Current.AutomationId } } | Where-Object { $_ } | Sort-Object -Unique)
}
function Explorer-Windows([string] $Uri, [switch] $Close) {
    <# The Explorer windows on $Uri, counted (and closed) by a child process, never through this process's COM (helpers/explorer-windows.ps1). #>
    $out = & pwsh -NoProfile -File (Join-Path $PSScriptRoot 'helpers/explorer-windows.ps1') -Uri $Uri @(if ($Close) { '-Close' })
    if ($LASTEXITCODE -ne 0) { throw "explorer-windows.ps1 failed: $out" }
    [int]@($out)[-1]
}
function Settings-Left { @(@('SettingsRoot') + $SettingsControls | Where-Object { Element $_ }) -join ', ' }
function Focused { $f = $AE::FocusedElement; "$($f.Current.ControlType.ProgrammaticName)|id=$($f.Current.AutomationId)|name=$($f.Current.Name)" }
function Focused-Id { $AE::FocusedElement.Current.AutomationId }
function Is-On([string] $Id) { (Find-ById $Id).GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Current.ToggleState -eq 'On' }
function Is-Enabled([string] $Id) { (Find-ById $Id).Current.IsEnabled }
function Toggle([string] $Id) { (Find-ById $Id).GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Toggle(); Start-Sleep -Milliseconds 400 }
function Set-Toggle([string] $Id, [bool] $On) { if ((Is-On $Id) -ne $On) { Toggle $Id }; if ((Is-On $Id) -ne $On) { throw "$Id did not turn $(if ($On) { 'on' } else { 'off' })" } }
function Combo-Value([string] $Id) {
    $selection = (Find-ById $Id).GetCurrentPattern([System.Windows.Automation.SelectionPattern]::Pattern).Current.GetSelection()
    if ($selection.Count) { $selection[0].Current.Name } else { '' }
}
function Choose([string] $Id, [string] $Name) {
    <#
      Through UI Automation: expand, select the item by its name, collapse. No key or click involved. Only a list item
      counts, since a switch's state and a choice can have the same word. A choice shown whole (Mode) has nothing to expand.
    #>
    $box = Find-ById $Id
    $patterns = @($box.GetSupportedPatterns() | ForEach-Object { $_.ProgrammaticName })
    $opens = $patterns -contains 'ExpandCollapsePatternIdentifiers.Pattern'
    $isItem = [System.Windows.Automation.PropertyCondition]::new($AE::ControlTypeProperty, [System.Windows.Automation.ControlType]::ListItem)
    if ($opens) { $box.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand(); Start-Sleep -Milliseconds 400 }
    $item = $box.FindFirst($Scope::Descendants, [System.Windows.Automation.AndCondition]::new([System.Windows.Automation.PropertyCondition]::new($AE::NameProperty, $Name), $isItem))
    if (-not $item) { $item = $AE::RootElement.FindFirst($Scope::Descendants, [System.Windows.Automation.AndCondition]::new($isItem, [System.Windows.Automation.PropertyCondition]::new($AE::NameProperty, $Name), [System.Windows.Automation.PropertyCondition]::new($AE::ProcessIdProperty, $noto.Pid))) }
    if (-not $item) { throw "no item '$Name' in $Id" }
    $item.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select(); Start-Sleep -Milliseconds 300
    try { $box.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Collapse() } catch { }
    Start-Sleep -Milliseconds 400
    if ((Combo-Value $Id) -ne $Name) { throw "$Id did not change to '$Name' (it reads '$(Combo-Value $Id)')" }
}
function Text-Of($Element) {
    <# The family and size UI Automation reports for an element's text: a card's read view, or the editor. #>
    $t = $Element.FindFirst($Scope::Subtree, [System.Windows.Automation.PropertyCondition]::new($AE::IsTextPatternAvailableProperty, $true))
    if (-not $t) { return [pscustomobject]@{ Size = $null; Family = '(no text)' } }
    $range = $t.GetCurrentPattern([System.Windows.Automation.TextPattern]::Pattern).DocumentRange
    [pscustomobject]@{ Size = $range.GetAttributeValue([System.Windows.Automation.TextPattern]::FontSizeAttribute); Family = [string]$range.GetAttributeValue([System.Windows.Automation.TextPattern]::FontNameAttribute) }
}
function Stored([string] $Key) { Get-NotoScalar $run -Exe $NotoExe -DataRoot $data -Sql 'SELECT Value FROM Settings WHERE Key = $k' -Parameters @{ '$k' = $Key } }
function Send-ToNoto([int[]] $Mods, [int] $Key) {
    if ((Fg) -ne $noto.Hwnd -and (Fg) -ne (Settings-Hwnd)) { throw 'refusing keys: neither the drawer nor the Settings window is the foreground window' }
    $rev = [int[]]$Mods.Clone(); [array]::Reverse($rev)
    [NotoVal.Win32]::Keys(@(@($Mods | ForEach-Object { [NotoVal.Win32]::Vk($_, $false) }) + @([NotoVal.Win32]::Vk($Key, $false), [NotoVal.Win32]::Vk($Key, $true)) + @($rev | ForEach-Object { [NotoVal.Win32]::Vk($_, $true) })))
    Start-Sleep -Milliseconds 600
}
function Ctrl([string] $Label, [IntPtr] $Away) {
    $neg = Test-NegativeControl $run $Away
    $run.Controls.Add([pscustomobject]@{ Label = $Label; Refused = $neg.Refused; Detail = $neg.Detail })
    if (-not $neg.Refused) { Add-Invalid $run "$Label negative control was granted the foreground: $($neg.Detail)" }
}
function Noto-Front([string] $Label) {
    <# The real path: a click into the target app, then the activation chord, which brings a shown Noto forward or shows a hidden one. #>
    if ((Fg) -eq $noto.Hwnd) { return }
    $null = Set-ForegroundByKeyboard $target
    Ctrl "$Label before" $noto.Hwnd
    Send-ActivationChord -AllowedForeground $target.Hwnd
    if (-not (Until { (Fg) -eq $noto.Hwnd } 5)) { throw "$Label - the chord did not bring Noto forward" }
    Ctrl "$Label after" $target.Hwnd
}
function Click-At([int] $X, [int] $Y, [switch] $Double) {
    <# A real click, only where the root window under the point is Noto. #>
    $pt = New-Object NotoVal.Win32+POINT; $pt.X = $X; $pt.Y = $Y
    if ([NotoVal.Win32]::GetAncestor([NotoVal.Win32]::WindowFromPoint($pt), 2) -ne $noto.Hwnd) { throw "refusing to click at ($X,$Y): it is not Noto" }
    [void][NotoVal.Win32]::SetCursorPos($X, $Y); Start-Sleep -Milliseconds 150
    [NotoVal.Win32]::mouse_event(2, 0, 0, 0, [IntPtr]::Zero); [NotoVal.Win32]::mouse_event(4, 0, 0, 0, [IntPtr]::Zero)
    if ($Double) { Start-Sleep -Milliseconds 60; [NotoVal.Win32]::mouse_event(2, 0, 0, 0, [IntPtr]::Zero); [NotoVal.Win32]::mouse_event(4, 0, 0, 0, [IntPtr]::Zero) }
    Start-Sleep -Milliseconds 900
}
function Centre($Element) { $r = $Element.Current.BoundingRectangle; @([int]($r.X + $r.Width / 2), [int]($r.Y + $r.Height / 2)) }
function Open-Settings-ByKeys { Send-ToNoto @(0x11) 0xBC; $null = Find-ById 'SettingsRoot'; $null = Until { (Fg) -eq (Settings-Hwnd) } 5 }
function Close-Settings {
    <# What the title bar's close button does: WM_CLOSE to the Settings window. The drawer is not asked for anything, and the application goes on. #>
    $h = Settings-Hwnd
    if ($h -ne [IntPtr]::Zero) { [void][NotoVal.Win32]::PostMessage($h, 0x0010, [IntPtr]::Zero, [IntPtr]::Zero) }
    if (-not (Until { (Settings-Hwnd) -eq [IntPtr]::Zero })) { throw 'closing did not remove the Settings window' }
    # Activation goes back to the drawer where it is shown: recorded by the cases that care, not required here.
    $null = Until { (Fg) -eq $noto.Hwnd } 3
}
function To-FolderList {
    if ((Settings-Hwnd) -ne [IntPtr]::Zero) { Close-Settings }
    # One look can miss both: the drawer's automation tree is rebuilt for a moment after a pop-up over it closes (seen after case 25's chooser).
    if (-not (Until { (Visible-Id 'BackButton') -or (Visible-Id 'FolderList') })) {
        $seen = @('NoteList', 'NoteEditor', 'AskFolderBox', 'SearchBox' | Where-Object { Visible-Id $_ }) -join ','
        throw "neither the folder list nor Back is visible (visible: '$seen'; focus: $(Focused); drawer shown: $((Ev).WsVisible))"
    }
    if (Visible-Id 'BackButton') { (Find-ById 'BackButton').GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep -Milliseconds 500 }
    $null = Find-ById 'FolderList'
}
function Open-Settings-ByButton { Invoke-NotoMore $noto 'Settings'; $null = Find-ById 'SettingsRoot'; $null = Until { (Fg) -eq (Settings-Hwnd) } 5 }
function Windows-AppTheme {
    $v = Get-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize' -Name AppsUseLightTheme -ErrorAction SilentlyContinue
    if ($null -eq $v -or $v.AppsUseLightTheme -ne 0) { 'Light' } else { 'Dark' }
}
function High-Contrast { $f = (Get-ItemProperty 'HKCU:\Control Panel\Accessibility\HighContrast' -Name Flags -ErrorAction SilentlyContinue).Flags; [bool]($f -and ([int]$f -band 1)) }
function Screenshot([string] $Name, [IntPtr] $Hwnd = [IntPtr]::Zero) {
    if ($Hwnd -eq [IntPtr]::Zero) { $Hwnd = $noto.Hwnd }
    $r = New-Object NotoVal.Win32+RECT; [void][NotoVal.Win32]::GetWindowRect($Hwnd, [ref]$r)
    $bmp = [System.Drawing.Bitmap]::new([Math]::Max(1, $r.Right - $r.Left), [Math]::Max(1, $r.Bottom - $r.Top))
    try { $g = [System.Drawing.Graphics]::FromImage($bmp); $g.CopyFromScreen($r.Left, $r.Top, 0, 0, $bmp.Size); $g.Dispose(); $path = Join-Path $run.Root "$Name.png"; $bmp.Save($path); $path } finally { $bmp.Dispose() }
}
function Registry-Snapshot([string] $Path) {
    $k = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey($Path, $false)
    if (-not $k) { return [ordered]@{ '<key>' = 'absent' } }
    try {
        $m = [ordered]@{}
        foreach ($v in ($k.GetValueNames() | Sort-Object)) { $d = $k.GetValue($v, $null, 'DoNotExpandEnvironmentNames'); $m[$v] = "$($k.GetValueKind($v))|$(if ($d -is [byte[]]) { [Convert]::ToHexString($d) } else { "$d" })" }
        $m
    } finally { $k.Dispose() }
}
function Same($A, $B) { (($A.GetEnumerator() | ForEach-Object { "$($_.Key)=$($_.Value)" }) -join "`n") -eq (($B.GetEnumerator() | ForEach-Object { "$($_.Key)=$($_.Value)" }) -join "`n") }
function Login-Expected {
    <# What Windows has for this exe, read as Noto reads it (LoginRegistration): On, Off or WindowsDisabled. #>
    $run1 = Registry-Snapshot $RunPath
    if (-not $run1.Contains('Noto') -or $run1['Noto'] -ne "String|`"$NotoExe`" --login") { return 'Off' }
    $approved = Registry-Snapshot $ApprovedPath
    if (-not $approved.Contains('Noto')) { return 'On' }
    if ($approved['Noto'] -match '^Binary\|02[0-9A-F]{22}$') { return 'On' }
    'WindowsDisabled'
}
# Rebinding (case 14): chords sent and probed by virtual key, Ctrl+Alt+Win held (MOD_CONTROL|MOD_ALT|MOD_WIN).
$VkSpace = 0x20; $VkNew = 0x78; $VkHeld = 0x79; $VkFree = 0x7A   # Space (the default), F9 (the new chord), F10 (held by another process), F11 (free, recorded after a refusal)
# Parameters here are $Key, never $Vk: PowerShell names are case-insensitive, and a $Vk parameter hides the module's
# $VK key table inside the function (measured: case 14's chord went out as a bare Space, no Ctrl, Alt or Win).
function Chord-Free([uint32] $Key) {
    <# Can this process register Ctrl+Alt+Win+<Key> right now: true means nothing holds it, Noto included. #>
    $ok = [NotoVal.Win32]::RegisterHotKey([IntPtr]::Zero, 0x5651, 0x400B, $Key)
    if ($ok) { [void][NotoVal.Win32]::UnregisterHotKey([IntPtr]::Zero, 0x5651) }
    $ok
}
function Send-Chord([IntPtr] $Allowed, [int] $Key) {
    <# Ctrl+Alt+Win+<Key>, only while the window it is meant for is in front, and only when the modifiers really are Ctrl, Alt and Win. #>
    if ((Fg) -ne $Allowed) { throw 'refusing to send a chord: the foreground window is not the intended one' }
    $down = @($VK.CTRL, $VK.ALT, $VK.LWIN) | ForEach-Object { [NotoVal.Win32]::Vk($_, $false) }
    $up = @($VK.LWIN, $VK.ALT, $VK.CTRL) | ForEach-Object { [NotoVal.Win32]::Vk($_, $true) }
    if ((@($down | ForEach-Object { $_.wVk }) -join ',') -ne '17,18,91' -or (@($up | ForEach-Object { $_.wVk }) -join ',') -ne '91,18,17') { throw "refusing to send a chord: its modifiers are not Ctrl, Alt and Win ($(@($down | ForEach-Object { $_.wVk }) -join ','))" }
    [NotoVal.Win32]::Keys(@($down) + @([NotoVal.Win32]::Vk($Key, $false), [NotoVal.Win32]::Vk($Key, $true)) + @($up))
    Start-Sleep -Milliseconds 1000
}
function Shown-By([int] $Key, [string] $Label) {
    <# From the target app in front, the chord brings Noto in front: the chord works. #>
    $null = Set-ForegroundByKeyboard $target
    Ctrl "$Label before" $noto.Hwnd
    Send-Chord $target.Hwnd $Key
    $ok = Until { (Fg) -eq $noto.Hwnd } 5
    if ($ok) { Ctrl "$Label after" $target.Hwnd }
    $ok
}
# The new-note shortcut (case 17): Ctrl+Shift+Win held (MOD_CONTROL|MOD_SHIFT|MOD_WIN).
$VkN = 0x4E; $VkJ = 0x4A; $VkV = 0x56; $VkF = 0x46; $VkS = 0x53; $VkK = 0x4B
function Note-Chord-Free([uint32] $Key) {
    <# Can this process register Ctrl+Shift+Win+<Key> right now: true means nothing holds it, Noto included. #>
    $ok = [NotoVal.Win32]::RegisterHotKey([IntPtr]::Zero, 0x5652, 0x400E, $Key)
    if ($ok) { [void][NotoVal.Win32]::UnregisterHotKey([IntPtr]::Zero, 0x5652) }
    $ok
}
function Send-NoteChord([IntPtr] $Allowed, [int] $Key) {
    <# Ctrl+Shift+Win+<Key>, only while the window it is meant for is in front. #>
    if ((Fg) -ne $Allowed) { throw 'refusing to send a chord: the foreground window is not the intended one' }
    $down = @($VK.CTRL, $VK.SHIFT, $VK.LWIN) | ForEach-Object { [NotoVal.Win32]::Vk($_, $false) }
    $up = @($VK.LWIN, $VK.SHIFT, $VK.CTRL) | ForEach-Object { [NotoVal.Win32]::Vk($_, $true) }
    [NotoVal.Win32]::Keys(@($down) + @([NotoVal.Win32]::Vk($Key, $false), [NotoVal.Win32]::Vk($Key, $true)) + @($up))
    Start-Sleep -Milliseconds 1500
}
function Note-Count { [int](Get-NotoScalar $run -Exe $NotoExe -DataRoot $data -Sql 'SELECT COUNT(*) FROM Notes WHERE DeletedAt IS NULL' -Parameters @{}) }
function New-Note-By([int] $Key, [string] $Label) {
    <# From the target app in front, the chord brings Noto in front with a new note's editor focused. #>
    $null = Set-ForegroundByKeyboard $target
    Ctrl "$Label before" $noto.Hwnd
    Send-NoteChord $target.Hwnd $Key
    Until { (Fg) -eq $noto.Hwnd -and (Focused-Id) -eq 'NoteEditor' } 5
}
function Note-Recorder-Status { $e = Element 'NewNoteHotkeyRecorderStatus'; if ($e -and -not $e.Current.IsOffscreen) { $e.Current.Name } else { '' } }
function Recorder-Status { $e = Element 'HotkeyRecorderStatus'; if ($e -and -not $e.Current.IsOffscreen) { $e.Current.Name } else { '' } }
function Recorder-Start {
    # The recorder is the Settings window's (#386): it listens only while that window is in front.
    if ((Fg) -ne (Settings-Hwnd)) { Noto-Front 'recorder'; Open-Settings-ByButton }
    $null = Show-Id 'NewNoteHotkeySetting'; (Find-ById 'HotkeyRecorder').SetFocus(); Start-Sleep -Milliseconds 200
    Send-ToNoto @() 0x20   # Space selects the recorder
    if (-not (Until { (Recorder-Status) -match '^Recording' })) { throw "the recorder did not start: '$(Recorder-Status)'" }
}
function Start-ChordHolder([uint32] $Key) {
    <# Another process legitimately holding Ctrl+Alt+Win+<Key> (helpers/hotkey-holder.ps1). #>
    $ready = Join-Path $run.Root "holder-$Key-ready.txt"; $stop = Join-Path $run.Root "holder-$Key.stop"
    $null = Start-ViaShell $run -File 'pwsh.exe' -Arguments "-NoProfile -WindowStyle Hidden -File `"$(Join-Path $PSScriptRoot 'helpers/hotkey-holder.ps1')`" -ReadyFile `"$ready`" -StopFile `"$stop`" -VirtualKey $Key" -Marker $ready -Show 0
    if (-not (Until { Test-Path $ready } 30)) { throw 'the chord holder did not start' }
    if ((Get-Content $ready -Raw) -notmatch 'held=True') { throw "the chord holder could not take the chord: $(Get-Content $ready -Raw)" }
    [pscustomobject]@{ Ready = $ready; Stop = $stop }
}

# Case 23 (#185): the real pointer, moved and never clicked, only on the display Noto docks to.
function Docked-Display {
    $mi = New-Object NotoVal.Win32+MONITORINFO; $mi.cbSize = [Runtime.InteropServices.Marshal]::SizeOf($mi)
    [void][NotoVal.Win32]::GetMonitorInfo([NotoVal.Win32]::MonitorFromWindow($noto.Hwnd, 2), [ref]$mi)
    $mi
}
function Pointer-To([int] $X, [int] $Y) {
    <# An absolute move over the virtual desktop (MOVE | VIRTUALDESK | ABSOLUTE): real input, which a low-level hook sees. #>
    $m = Docked-Display
    if ($X -lt $m.rcMonitor.Left -or $X -ge $m.rcMonitor.Right -or $Y -lt $m.rcMonitor.Top -or $Y -ge $m.rcMonitor.Bottom) { throw "refusing to move the pointer to ($X,$Y): not on Noto's display" }
    if (([NotoVal.Pointer]::GetAsyncKeyState(0x01) -band 0x8000) -or ([NotoVal.Pointer]::GetAsyncKeyState(0x02) -band 0x8000)) { throw 'refusing to move the pointer: a button is held' }
    $vx = [NotoVal.Pointer]::GetSystemMetrics(76); $vy = [NotoVal.Pointer]::GetSystemMetrics(77)
    $vw = [NotoVal.Pointer]::GetSystemMetrics(78); $vh = [NotoVal.Pointer]::GetSystemMetrics(79)
    $nx = [uint32][math]::Ceiling(($X - $vx) * 65536.0 / $vw); $ny = [uint32][math]::Ceiling(($Y - $vy) * 65536.0 / $vh)
    [NotoVal.Win32]::mouse_event(0xC001, $nx, $ny, 0, [IntPtr]::Zero)
    Start-Sleep -Milliseconds 100
    $at = New-Object NotoVal.Pointer+XY; [void][NotoVal.Pointer]::GetCursorPos([ref]$at); $at
}
function Rest-AtEdge {
    <# From well inside the display to its docked (right) edge, half way down the work area, then left resting. #>
    $m = Docked-Display
    $y = [int](($m.rcWork.Top + $m.rcWork.Bottom) / 2)
    $null = Pointer-To ($m.rcMonitor.Right - 300) $y
    $at = Pointer-To ($m.rcMonitor.Right - 1) $y
    Start-Sleep -Milliseconds 1200                                       # the dwell is 300 ms; the show and its motion follow
    $at
}
function Pointer-Away { $m = Docked-Display; $null = Pointer-To ([int](($m.rcMonitor.Left + $m.rcMonitor.Right) / 2)) ([int](($m.rcWork.Top + $m.rcWork.Bottom) / 2)) }

# Case 24 (#185 part 2): the Open Bar, found by its title among Noto's own top-level windows.
function Open-Bar { [NotoVal.Win32]::TopWindows([uint32]$noto.Pid) | Where-Object { [NotoVal.Win32]::Text($_) -eq 'Noto Open Bar' } | Select-Object -First 1 }
function Bar-Rect([IntPtr] $Bar) { $r = New-Object NotoVal.Win32+RECT; [void][NotoVal.Win32]::GetWindowRect($Bar, [ref]$r); $r }
function Click-Bar([IntPtr] $Bar) {
    <# One real click at the bar's centre, only while the window under that point, with the pointer on it, is the bar. #>
    $r = Bar-Rect $Bar
    $pt = New-Object NotoVal.Win32+POINT; $pt.X = [int](($r.Left + $r.Right) / 2); $pt.Y = [int](($r.Top + $r.Bottom) / 2)
    if ([NotoVal.Win32]::WindowFromPoint($pt) -ne $Bar) { throw "refusing to click at ($($pt.X),$($pt.Y)): it is not the Open Bar" }
    [void][NotoVal.Win32]::SetCursorPos($pt.X, $pt.Y); Start-Sleep -Milliseconds 150
    $at = New-Object NotoVal.Pointer+XY; [void][NotoVal.Pointer]::GetCursorPos([ref]$at)
    if ($at.X -ne $pt.X -or $at.Y -ne $pt.Y -or [NotoVal.Win32]::WindowFromPoint($pt) -ne $Bar) { throw "refusing to click: the pointer is at ($($at.X),$($at.Y)), not over the Open Bar" }
    [NotoVal.Win32]::mouse_event(2, 0, 0, 0, [IntPtr]::Zero); [NotoVal.Win32]::mouse_event(4, 0, 0, 0, [IntPtr]::Zero)
    $pt
}
# Case 25 (#243): the folder chooser is a flyout, searched from the desktop, since a popup need not sit under Noto's window.
function Mine-ById([string] $Id, [int] $Seconds = 5) {
    $deadline = (Get-Date).AddSeconds($Seconds)
    do {
        $e = @($AE::RootElement.FindAll($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::AutomationIdProperty, $Id)) | Where-Object { $_.Current.ProcessId -eq $script:noto.Pid -and -not $_.Current.IsOffscreen }) | Select-Object -First 1
        if ($e) { return $e }
        Start-Sleep -Milliseconds 200
    } while ((Get-Date) -lt $deadline)
    $null
}
function Chooser-Names {
    $list = Mine-ById 'AskFolderList'
    if (-not $list) { return @() }
    @($list.FindAll($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::ControlTypeProperty, [System.Windows.Automation.ControlType]::ListItem)) | ForEach-Object { Get-RowTitle $_.Current.Name })
}
function Chooser-Status { $e = Mine-ById 'AskFolderStatus'; if ($e) { $e.Current.Name } else { '' } }

function Restart-Noto {
    if (-not (Stop-Noto $script:noto)) { throw 'Noto did not exit cleanly before a restart' }
    $script:noto = Start-Noto $run -Exe $NotoExe -DataRoot $data
}

# ---------------------------------------------------------------- run

$log = [NotoVal.DebugLog]::new()
try {
    $code = Invoke-IsolatedRun $run -Title 'Slice 1: the settings surface' -Body {
        Assert-ChordFree $run
        if (@(Get-Process -Name Noto -ErrorAction SilentlyContinue).Count) { throw 'a Noto process is already running; close it and rerun' }
        if (High-Contrast) { Add-Invalid $run 'high contrast is on: the theme cases measure Light and Dark, which high contrast overrides'; return }

        $script:data = Join-Path $run.Root 'data'; New-Item -ItemType Directory $data | Out-Null
        $first = Start-Noto $run -Exe $NotoExe -DataRoot $data
        if (-not (Stop-Noto $first)) { throw 'the seeding start did not exit cleanly' }
        $now = [DateTimeOffset]::UtcNow.ToString('O')
        $null = Invoke-NotoSql $run -Exe $NotoExe -DataRoot $data -Sql "INSERT INTO Folders (Id, Name, SortOrder, CreatedAt, UpdatedAt) VALUES (`$f, 'Validation', 1, `$t, `$t)" -Parameters @{ '$f' = $FolderId; '$t' = $now }
        $null = Invoke-NotoSql $run -Exe $NotoExe -DataRoot $data -Sql "INSERT INTO Notes (Id, FolderId, Content, SortOrder, CreatedAt, UpdatedAt) VALUES (`$n, `$f, 'Settings validation note', 1, `$t, `$t)" -Parameters @{ '$n' = $NoteId; '$f' = $FolderId; '$t' = $now }
        $script:target = Start-TargetApp $run
        $script:noto = Start-Noto $run -Exe $NotoExe -DataRoot $data
        Noto-Front 'start'

        # ------------------------------------------------ 15 layout: the scroll bar's room, the drop-down lists
        if (Want 15) {
            To-FolderList; Open-Settings-ByButton; Start-Sleep -Milliseconds 400
            $scale = [NotoVal.Dpi]::GetDpiForWindow((Settings-Hwnd)) / 96.0
            $scroll = (Find-ById 'SettingsScroll').Current.BoundingRectangle
            # A group's card ends SettingsScrollInset (16) before the viewer's right edge, and its controls SettingRowPadding
            # (18) inside that: so no control's right edge passes the viewer's right edge less 34 DIP (1px rounding allowed).
            # A switch's box has WinUI's 12 for its words after its track (SettingSwitchMargin): its track is what ends there.
            $limit = $scroll.Right - (16 + 18) * $scale + 1
            # Each page in turn (#386): only the selected page is in the tree.
            $over = @(foreach ($page in $PageControls.Keys) {
                Select-Page $page
                $scroll = (Find-ById 'SettingsScroll').Current.BoundingRectangle
                $limit = $scroll.Right - (16 + 18) * $scale + 1
                foreach ($id in $PageControls[$page]) { $e = Element $id; if ($e -and -not $e.Current.IsOffscreen -and $e.Current.BoundingRectangle.Right -gt $limit + $(if ($e.Current.ClassName -eq 'ToggleSwitch') { 12 * $scale } else { 0 })) { "$page/$id right=$($e.Current.BoundingRectangle.Right)" } }
            })
            Add-Result $run '15 no setting reaches under the scroll bar, on any page: every control ends 34 DIP before the viewer edge (inset 16, row padding 18)' ($over.Count -eq 0) "viewer right=$($scroll.Right) limit=$limit scale=$scale over: $($over -join '; ')"
            foreach ($id in 'SideSetting', 'EscapeSetting', 'NoteColorStyleSetting') {
                $box = Find-ById $id; $field = $box.Current.BoundingRectangle
                $box.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand(); Start-Sleep -Milliseconds 500
                $items = @($AE::RootElement.FindAll($Scope::Descendants, [System.Windows.Automation.AndCondition]::new([System.Windows.Automation.PropertyCondition]::new($AE::ControlTypeProperty, [System.Windows.Automation.ControlType]::ListItem), [System.Windows.Automation.PropertyCondition]::new($AE::ProcessIdProperty, $noto.Pid))) | Where-Object { -not $_.Current.IsOffscreen -and $_.Current.BoundingRectangle.Top -ge $field.Top - 400 * $scale -and $_.Current.ClassName -eq 'ComboBoxItem' })
                $shot = Screenshot "15-open-$id" (Settings-Hwnd)
                $left = ($items | ForEach-Object { $_.Current.BoundingRectangle.Left } | Measure-Object -Minimum).Minimum
                $right = ($items | ForEach-Object { $_.Current.BoundingRectangle.Right } | Measure-Object -Maximum).Maximum
                try { $box.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Collapse() } catch { }
                Start-Sleep -Milliseconds 400
                # The list lines up with its field: its items neither start left of the field nor end right of it.
                $aligned = $items.Count -gt 0 -and $left -ge $field.Left - 1 -and $right -le $field.Right + 1
                Add-Result $run "15 $id's open list lines up with its field" $aligned "field=$($field.Left)..$($field.Right) items=$left..$right count=$($items.Count) scale=$scale shot=$shot"
            }
            Close-Settings
        }

        # ------------------------------------------------ 16 the note text's font and size (F13, #154)
        if (Want 16) {
            To-FolderList; Open-Settings-ByButton
            $shownAtFirst = Combo-Value 'NoteFontSetting'   # a new data root: the default font, shown as Default
            Choose 'NoteSizeSetting' '18'
            Choose 'NoteFontSetting' 'Georgia'
            $stored = "$(Stored 'appearance.note-size')|$(Stored 'appearance.note-font')"
            Close-Settings
            $row = (Items 'FolderList')[0]; $row.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select(); $row.SetFocus(); Start-Sleep -Milliseconds 300
            Send-ToNoto @(0x11) 0x28   # Ctrl+Down: into the folder, where the seeded note's card is
            $card = (Items 'NoteList')[0]
            $chosen = Text-Of $card
            $card.SetFocus(); Start-Sleep -Milliseconds 300
            Send-ToNoto @(0x11) 0xBB   # Ctrl+=: one step up, on the note list
            $up = Text-Of (Items 'NoteList')[0]; $upStored = Stored 'appearance.note-size'
            (Items 'NoteList')[0].SetFocus(); Start-Sleep -Milliseconds 300
            Send-ToNoto @() 0x0D       # Enter: edit the card
            $editor = Find-ById 'NoteEditor'; $editor.SetFocus(); Start-Sleep -Milliseconds 300
            Send-ToNoto @(0x11) 0xBD   # Ctrl+-: one step down, in the editor, which hands it on
            $down = Text-Of (Find-ById 'NoteEditor'); $downStored = Stored 'appearance.note-size'
            Send-ToNoto @() 0x1B
            Add-Result $run '16 Settings stores the font and size; the card shows them; Ctrl+= on the list and Ctrl+- in the editor step them' ($stored -eq '18|Georgia' -and [double]$chosen.Size -eq 18 -and $chosen.Family -match 'Georgia' -and $upStored -eq '20' -and [double]$up.Size -eq 20 -and $downStored -eq '18' -and [double]$down.Size * 4 / 3 -eq 18 -and $down.Family -match 'Georgia') "stored=$stored card=$($chosen.Size)/$($chosen.Family) after Ctrl+= stored=$upStored card=$($up.Size) after Ctrl+- in the editor stored=$downStored editor=$($down.Size) pt/$($down.Family)"
            To-FolderList; Open-Settings-ByButton
            Choose 'NoteSizeSetting' '14'
            Choose 'NoteFontSetting' 'Default'
            $storedDefault = Stored 'appearance.note-font'
            Close-Settings
            Add-Result $run '16 Settings shows Default for a new data root, and Default can be chosen again' ($shownAtFirst -eq 'Default' -and [string]::IsNullOrEmpty($storedDefault)) "shown at first='$shownAtFirst' stored after choosing Default='$storedDefault'"
        }

        # ------------------------------------------------ 17 the new-note shortcut (F17, #156)
        if (Want 17) {
            if (-not (Note-Chord-Free $VkN) -or -not (Note-Chord-Free $VkJ)) { Add-Invalid $run '17 Ctrl+Shift+Win+N or J is already held on this machine'; return }
            Noto-Front '17'
            To-FolderList; Open-Settings-ByButton
            $offByDefault = -not (Is-On 'NewNoteHotkeySetting') -and (Is-Enabled 'NewNoteHotkeyRecorder')
            # Off, its keys change all the same: tried and let go, stored, and nothing held until it is on.
            $null = Show-Id 'ClipboardNoteHotkeySetting'
            foreach ($key in $VkJ, $VkN) {
                (Find-ById 'NewNoteHotkeyRecorder').SetFocus(); Start-Sleep -Milliseconds 200
                Send-ToNoto @() 0x20
                if (-not (Until { (Note-Recorder-Status) -match '^Recording' })) { throw "the new-note recorder did not start while off: '$(Note-Recorder-Status)'" }
                $m = Trace-Mark; $letter = [char] $key
                Send-ToNoto @($VK.CTRL, $VK.SHIFT, $VK.LWIN) $key
                $stored = Wait-Trace $m "Noto\.Hotkey rebind outcome=StoredOff .*to=Ctrl\+Shift\+Win\+$letter registered=False action=NewNote"
                Add-Result $run "17 turned off, its keys change to Ctrl+Shift+Win+$letter`: stored, said, and not held" ($stored -and (Stored 'activation.new-note.binding') -eq "Ctrl+Shift+Win+$letter" -and (Note-Chord-Free $key) -and (Note-Recorder-Status) -match "now Ctrl\+Shift\+Win\+$letter\. Turn it on") "status='$(Note-Recorder-Status)'; trace: $(Trace-Since $m)"
            }
            $m = Trace-Mark; Set-Toggle 'NewNoteHotkeySetting' $true
            $on = (Wait-Trace $m 'Noto\.Hotkey enabled=True registered=True action=NewNote') -and -not (Note-Chord-Free $VkN) -and (Stored 'activation.new-note.enabled') -eq 'true'
            Add-Result $run '17 off by default; turned on, Ctrl+Shift+Win+N is registered and stored' ($offByDefault -and $on) "off by default=$offByDefault trace: $(Trace-Since $m)"
            Close-Settings

            $before = Note-Count
            $made = New-Note-By $VkN '17 list'
            $inFolder = Visible-Id 'BackButton'
            Add-Result $run '17 from another app, on the folder list: Noto in front, a new note in the folder, its editor focused' ($made -and $inFolder -and (Note-Count) -eq $before + 1) "front and editing=$made in the folder=$inFolder notes=$before->$(Note-Count) focus=$(Focused-Id)"
            $made = New-Note-By $VkN '17 editing'
            Add-Result $run '17 pressed again while editing: another new note, edited' ($made -and (Note-Count) -eq $before + 2) "front and editing=$made notes=$(Note-Count)"

            Noto-Front '17 rebind'
            To-FolderList; Open-Settings-ByButton
            $null = Show-Id 'ClipboardNoteHotkeySetting'; (Find-ById 'NewNoteHotkeyRecorder').SetFocus(); Start-Sleep -Milliseconds 200
            Send-ToNoto @() 0x20
            if (-not (Until { (Note-Recorder-Status) -match '^Recording' })) { throw "the new-note recorder did not start: '$(Note-Recorder-Status)'" }
            $m = Trace-Mark
            Send-ToNoto @($VK.CTRL, $VK.SHIFT, $VK.LWIN) $VkJ
            $rebound = Wait-Trace $m 'Noto\.Hotkey rebind outcome=Rebound .*to=Ctrl\+Shift\+Win\+J registered=True action=NewNote'
            Add-Result $run '17 recorded as Ctrl+Shift+Win+J: registered, N released, J stored and shown' ($rebound -and (Stored 'activation.new-note.binding') -eq 'Ctrl+Shift+Win+J' -and -not (Note-Chord-Free $VkJ) -and (Note-Chord-Free $VkN) -and (Note-Recorder-Status) -match 'now Ctrl\+Shift\+Win\+J') "status='$(Note-Recorder-Status)'; trace: $(Trace-Since $m)"

            $null = Show-Id 'ClipboardNoteHotkeySetting'; (Find-ById 'NewNoteHotkeyRecorder').SetFocus(); Start-Sleep -Milliseconds 200
            Send-ToNoto @() 0x20
            if (-not (Until { (Note-Recorder-Status) -match '^Recording' })) { throw "the new-note recorder did not start again: '$(Note-Recorder-Status)'" }
            $m = Trace-Mark
            Send-ActivationChord -AllowedForeground (Settings-Hwnd)   # Settings is a window of its own (#386), and in front while recording
            $refused = Wait-Trace $m 'Noto\.Hotkey rebind outcome=Refused refusal=Noto .*action=NewNote'
            Add-Result $run '17 recording the show and hide chord is refused by name; J is kept' ($refused -and (Note-Recorder-Status) -match "already Noto's shortcut to show and hide" -and (Stored 'activation.new-note.binding') -eq 'Ctrl+Shift+Win+J' -and (Visible-Id 'SettingsRoot')) "status='$(Note-Recorder-Status)'; trace: $(Trace-Since $m)"
            Close-Settings

            $before = Note-Count
            $made = New-Note-By $VkJ '17 J'
            Add-Result $run '17 Ctrl+Shift+Win+J makes a note' ($made -and (Note-Count) -eq $before + 1) "front and editing=$made notes=$before->$(Note-Count)"

            Noto-Front '17 off'
            To-FolderList; Open-Settings-ByButton
            $m = Trace-Mark; Set-Toggle 'NewNoteHotkeySetting' $false
            Add-Result $run '17 turned off, the chord is released' ((Wait-Trace $m 'Noto\.Hotkey enabled=False registered=False action=NewNote') -and (Note-Chord-Free $VkJ) -and (Stored 'activation.new-note.enabled') -eq 'false') "trace: $(Trace-Since $m)"
            Close-Settings
        }

        # ------------------------------------------------ 18 the note-from-clipboard shortcut (F18, #157)
        if (Want 18) {
            if (-not (Note-Chord-Free $VkV)) { Add-Invalid $run '18 Ctrl+Shift+Win+V is already held on this machine'; return }
            $saved = Get-Clipboard -Raw
            try {
                Noto-Front '18'
                To-FolderList; Open-Settings-ByButton
                $offByDefault = -not (Is-On 'ClipboardNoteHotkeySetting') -and (Is-Enabled 'ClipboardNoteHotkeyRecorder')
                $m = Trace-Mark; Set-Toggle 'ClipboardNoteHotkeySetting' $true
                $on = (Wait-Trace $m 'Noto\.Hotkey enabled=True registered=True action=NoteFromClipboard') -and -not (Note-Chord-Free $VkV)
                Add-Result $run '18 off by default; turned on, Ctrl+Shift+Win+V is registered' ($offByDefault -and $on) "off by default=$offByDefault trace: $(Trace-Since $m)"
                Close-Settings

                $text = "Clipboard note $($run.Id)"
                Set-Clipboard -Value $text
                $before = Note-Count
                $made = New-Note-By $VkV '18 text'
                $value = ''; $deadline = (Get-Date).AddSeconds(5)
                while ((Get-Date) -lt $deadline -and $value -ne $text) { $e = Element 'NoteEditor'; $value = if ($e) { $e.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).Current.Value } else { '' }; Start-Sleep -Milliseconds 200 }
                Add-Result $run '18 with text on the clipboard: Noto in front, a new note holding exactly that text, edited' ($made -and $value -eq $text -and (Note-Count) -eq $before + 1) "front and editing=$made value='$value' notes=$before->$(Note-Count)"
                Send-ToNoto @() 0x1B
                Start-Sleep -Milliseconds 800

                $attachments = Join-Path $data 'attachments'
                $pictures = @(Get-ChildItem $attachments -File -ErrorAction SilentlyContinue).Count
                & powershell.exe -STA -NoProfile -ExecutionPolicy Bypass -Command 'Add-Type -AssemblyName System.Windows.Forms, System.Drawing; $b = New-Object System.Drawing.Bitmap 40, 20; $g = [System.Drawing.Graphics]::FromImage($b); $g.Clear([System.Drawing.Color]::Red); $g.Dispose(); [System.Windows.Forms.Clipboard]::SetImage($b)'
                $made = New-Note-By $VkV '18 picture'
                $value = ''; $deadline = (Get-Date).AddSeconds(5)
                while ((Get-Date) -lt $deadline -and $value -notmatch '^!\[') { $e = Element 'NoteEditor'; $value = if ($e) { $e.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).Current.Value } else { '' }; Start-Sleep -Milliseconds 200 }
                $kept = @(Get-ChildItem $attachments -File -ErrorAction SilentlyContinue).Count
                Add-Result $run '18 with a picture alone on the clipboard: a new note holding it, kept in the attachments' ($made -and $value -match '^!\[[^\]]*\]\(attachments/[0-9A-Z]+\.png\)$' -and $kept -eq $pictures + 1) "front and editing=$made value='$value' pictures=$pictures->$kept"
                Send-ToNoto @() 0x1B

                Noto-Front '18 off'
                To-FolderList; Open-Settings-ByButton
                $m = Trace-Mark; Set-Toggle 'ClipboardNoteHotkeySetting' $false
                Add-Result $run '18 turned off, the chord is released' ((Wait-Trace $m 'Noto\.Hotkey enabled=False registered=False action=NoteFromClipboard') -and (Note-Chord-Free $VkV)) "trace: $(Trace-Since $m)"
                Close-Settings
            }
            finally { if ($null -ne $saved) { Set-Clipboard -Value $saved } else { Set-Clipboard -Value $null } }
        }

        # ------------------------------------------------ 19 the search shortcut (F21, #159)
        if (Want 19) {
            if (-not (Note-Chord-Free $VkF)) { Add-Invalid $run '19 Ctrl+Shift+Win+F is already held on this machine'; return }
            Noto-Front '19'
            To-FolderList; Open-Settings-ByButton
            $offByDefault = -not (Is-On 'SearchHotkeySetting') -and (Is-Enabled 'SearchHotkeyRecorder')
            $m = Trace-Mark; Set-Toggle 'SearchHotkeySetting' $true
            $on = (Wait-Trace $m 'Noto\.Hotkey enabled=True registered=True action=Search') -and -not (Note-Chord-Free $VkF)
            Add-Result $run '19 off by default; turned on, Ctrl+Shift+Win+F is registered' ($offByDefault -and $on) "off by default=$offByDefault trace: $(Trace-Since $m)"
            Close-Settings

            $null = Set-ForegroundByKeyboard $target
            Ctrl '19 list before' $noto.Hwnd
            Send-NoteChord $target.Hwnd $VkF
            $open = Until { (Fg) -eq $noto.Hwnd -and (Focused-Id) -eq 'SearchBox' } 5
            Add-Result $run '19 from another app, on the folder list: Noto in front, Search open, its box focused' $open "front=$((Fg) -eq $noto.Hwnd) focus=$(Focused-Id)"
            Send-ToNoto @() 0x1B
            $null = Until { (Visible-Id 'FolderList') -and (Focused-Id) -ne 'SearchBox' }

            Open-Settings-ByButton
            $null = Set-ForegroundByKeyboard $target
            Ctrl '19 settings before' $noto.Hwnd
            Send-NoteChord $target.Hwnd $VkF
            $open = Until { (Fg) -eq $noto.Hwnd -and (Visible-Id 'SettingsRoot') -and (Focused-Id) -eq 'SearchBox' } 5
            Add-Result $run '19 pressed with Settings open: Search opens in the drawer and the Settings window stays open (#386)' $open "front=$((Fg) -eq $noto.Hwnd) settings=$(Visible-Id 'SettingsRoot') focus=$(Focused-Id)"
            Send-ToNoto @() 0x1B
            $null = Until { (Focused-Id) -ne 'SearchBox' }
            Close-Settings

            Noto-Front '19 off'
            To-FolderList; Open-Settings-ByButton
            $m = Trace-Mark; Set-Toggle 'SearchHotkeySetting' $false
            Add-Result $run '19 turned off, the chord is released' ((Wait-Trace $m 'Noto\.Hotkey enabled=False registered=False action=Search') -and (Note-Chord-Free $VkF)) "trace: $(Trace-Since $m)"
            Close-Settings
        }

        # ------------------------------------------------ 20 where a new note goes (#188)
        if (Want 20) {
            Noto-Front '20'
            To-FolderList; Open-Settings-ByButton
            $shownAtFirst = Combo-Value 'NewNotePlacementSetting'
            $m = Trace-Mark; Choose 'NewNotePlacementSetting' 'At the top'
            $applied = (Wait-Trace $m 'Noto\.Settings applied key=notes\.new-placement') -and (Stored 'notes.new-placement') -eq 'Top'
            Add-Result $run '20 At the bottom by default; At the top is stored and applied at once' ($shownAtFirst -eq 'At the bottom' -and $applied) "shown at first='$shownAtFirst' stored=$(Stored 'notes.new-placement') trace: $(Trace-Since $m)"
            Close-Settings

            $row = (Items 'FolderList')[0]; $row.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select(); $row.SetFocus(); Start-Sleep -Milliseconds 300
            Send-ToNoto @(0x11) 0x28   # Ctrl+Down: into the folder, which holds at least the seeded note
            $null = Find-ById 'NoteList'
            $before = Note-Count
            Send-ToNoto @(0x11) 0x4E   # Ctrl+N
            $editing = Until { (Focused-Id) -eq 'NoteEditor' }
            # The newest note (ULIDs sort by time) is the folder's first in stored order (pinned first, O2) and the list's first card.
            $newest = Get-NotoScalar $run -Exe $NotoExe -DataRoot $data -Sql 'SELECT Id FROM Notes WHERE FolderId = $f AND DeletedAt IS NULL ORDER BY Id DESC LIMIT 1' -Parameters @{ '$f' = $FolderId }
            $first = Get-NotoScalar $run -Exe $NotoExe -DataRoot $data -Sql 'SELECT Id FROM Notes WHERE FolderId = $f AND DeletedAt IS NULL ORDER BY IsPinned DESC, SortOrder LIMIT 1' -Parameters @{ '$f' = $FolderId }
            $cards = Items 'NoteList'
            $firstCardEditing = $cards.Count -gt 1 -and (Count-In $cards[0] 'NoteEditor') -eq 1
            Add-Result $run '20 with At the top, Ctrl+N in the folder makes a note that is first, edited' ($editing -and (Note-Count) -eq $before + 1 -and $before -ge 1 -and $newest -eq $first -and $firstCardEditing) "editing=$editing notes=$before->$(Note-Count) newest=$newest first=$first cards=$($cards.Count) first card editing=$firstCardEditing"
            Send-ToNoto @() 0x1B

            To-FolderList; Open-Settings-ByButton
            Choose 'NewNotePlacementSetting' 'At the bottom'
            Add-Result $run '20 At the bottom chosen again is stored' ((Stored 'notes.new-placement') -eq 'Bottom') ''
            Close-Settings
        }
        # ------------------------------------------------ 21 the change-side and keep-open shortcuts (#198)
        if (Want 21) {
            if (-not (Note-Chord-Free $VkS) -or -not (Note-Chord-Free $VkK)) { Add-Invalid $run '21 Ctrl+Shift+Win+S or K is already held on this machine'; return }
            Noto-Front '21'
            To-FolderList; Open-Settings-ByButton
            $offByDefault = -not (Is-On 'ChangeSideHotkeySetting') -and (Is-Enabled 'ChangeSideHotkeyRecorder') -and -not (Is-On 'KeepOpenHotkeySetting') -and (Is-Enabled 'KeepOpenHotkeyRecorder')
            $m = Trace-Mark; Set-Toggle 'ChangeSideHotkeySetting' $true; Set-Toggle 'KeepOpenHotkeySetting' $true
            $on = (Wait-Trace $m 'Noto\.Hotkey enabled=True registered=True action=ChangeSide') -and (Wait-Trace $m 'Noto\.Hotkey enabled=True registered=True action=KeepOpen') -and -not (Note-Chord-Free $VkS) -and -not (Note-Chord-Free $VkK)
            Add-Result $run '21 off by default; turned on, Ctrl+Shift+Win+S and K are registered' ($offByDefault -and $on) "off by default=$offByDefault trace: $(Trace-Since $m)"
            Close-Settings

            # Hidden: another app in front hides Noto (hide when I click elsewhere is on by default).
            $null = Set-ForegroundByKeyboard $target
            $hidden = Until { -not (Ev).WsVisible }
            Ctrl '21 hidden before' $noto.Hwnd
            $m = Trace-Mark
            Send-NoteChord $target.Hwnd $VkK
            Send-NoteChord $target.Hwnd $VkS
            $applied = (Wait-Trace $m 'Noto\.Workspace pinned=True') -and (Wait-Trace $m 'Noto\.Workspace edge=Left redocked=False') -and (Stored 'workspace.edge') -eq 'Left'
            $stayed = -not (Ev).WsVisible -and (Fg) -eq $target.Hwnd
            Add-Result $run '21 from another app, Noto hidden: K pins, S moves it left and stores it, Noto stays hidden' ($hidden -and $applied -and $stayed) "hidden=$hidden stayed hidden=$(-not (Ev).WsVisible) target front=$((Fg) -eq $target.Hwnd) stored=$(Stored 'workspace.edge') trace: $(Trace-Since $m)"
            Noto-Front '21 show'
            $shown = (Until { Test-DockedAt (Ev) 'Left' }) -and ((Get-NotoKeepOpen $noto) -eq 'On')
            Add-Result $run '21 shown again: docked at the left edge, Keep Noto open on' $shown "frame=$((Ev).Frame) work=$((Ev).Work) pinned=$(Get-NotoKeepOpen $noto)"

            # Shown behind another app: pinned, so it stays shown when the other app comes in front.
            $null = Set-ForegroundByKeyboard $target
            Ctrl '21 behind before' $noto.Hwnd
            $m = Trace-Mark
            Send-NoteChord $target.Hwnd $VkS
            $right = (Until { Test-DockedAt (Ev) 'Right' }) -and (Wait-Trace $m 'Noto\.Workspace edge=Right redocked=True') -and (Stored 'workspace.edge') -eq 'Right'
            Send-NoteChord $target.Hwnd $VkK
            $unpinned = Wait-Trace $m 'Noto\.Workspace pinned=False'
            $stayed = (Ev).WsVisible -and (Fg) -eq $target.Hwnd
            Add-Result $run '21 from another app, Noto shown behind it: S re-docks it right at once, K unpins it, the other app stays in front' ($right -and $unpinned -and $stayed) "right=$right unpinned=$unpinned shown=$((Ev).WsVisible) target front=$((Fg) -eq $target.Hwnd) trace: $(Trace-Since $m)"

            # In front, with Settings open: Side follows the shortcut.
            Noto-Front '21 settings'
            To-FolderList; Open-Settings-ByButton
            Send-NoteChord (Settings-Hwnd) $VkS
            $shows = (Until { (Combo-Value 'SideSetting') -eq 'Left' -and (Test-DockedAt (Ev) 'Left') }) -and (Fg) -eq (Settings-Hwnd) -and (Visible-Id 'SettingsRoot')
            Send-NoteChord (Settings-Hwnd) $VkS
            $back = (Until { (Combo-Value 'SideSetting') -eq 'Right' -and (Test-DockedAt (Ev) 'Right') }) -and (Stored 'workspace.edge') -eq 'Right'
            Add-Result $run '21 pressed with Settings open and in front: Side shows each new edge, the Settings window stays in front and open' ($shows -and $back) "left shown=$shows right shown=$back side=$(Combo-Value 'SideSetting') settings in front=$((Fg) -eq (Settings-Hwnd))"

            $m = Trace-Mark; Set-Toggle 'ChangeSideHotkeySetting' $false; Set-Toggle 'KeepOpenHotkeySetting' $false
            Add-Result $run '21 turned off, both chords are released' ((Wait-Trace $m 'Noto\.Hotkey enabled=False registered=False action=ChangeSide') -and (Wait-Trace $m 'Noto\.Hotkey enabled=False registered=False action=KeepOpen') -and (Note-Chord-Free $VkS) -and (Note-Chord-Free $VkK)) "trace: $(Trace-Since $m)"
            Close-Settings
        }


        # ------------------------------------------------ 22 open the last folder at start (#193)
        if (Want 22) {
            Noto-Front '22'
            To-FolderList
            $row = (Items 'FolderList')[0]; $row.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select(); $row.SetFocus(); Start-Sleep -Milliseconds 300
            Send-ToNoto @(0x11) 0x28   # Ctrl+Down: the folder is opened, and recorded
            $entered = Until { Visible-Id 'BackButton' }
            Open-Settings-ByButton
            $default = -not (Is-On 'OpenLastFolderSetting')
            Close-Settings
            Restart-Noto
            $listed = (Until { Visible-Id 'FolderList' } 10) -and -not (Visible-Id 'BackButton')
            Add-Result $run '22 off by default: a restart starts on the folder list though a folder was open' ($entered -and $default -and $listed -and (Stored 'workspace.recent-folders') -eq $FolderId) "entered=$entered default=$default listed=$listed recent=$(Stored 'workspace.recent-folders')"

            Open-Settings-ByButton
            Set-Toggle 'OpenLastFolderSetting' $true
            Close-Settings
            Restart-Noto
            $opened = Until { Visible-Id 'BackButton' } 10
            $title = if ($opened) { (Find-ById 'NoteFolderTitle').Current.Name } else { '' }
            Add-Result $run '22 on: a restart opens straight into the folder last opened' ($opened -and $title -eq 'Validation' -and (Stored 'workspace.open-last-folder') -eq 'True') "opened=$opened title=$title stored=$(Stored 'workspace.open-last-folder')"

            if (-not (Stop-Noto $script:noto)) { throw 'Noto did not exit cleanly' }
            Set-NotoSetting $run -Exe $NotoExe -DataRoot $data -Key 'workspace.recent-folders' -Value '01J0000000000000000000F0Z9'
            $script:noto = Start-Noto $run -Exe $NotoExe -DataRoot $data
            $listed = (Until { Visible-Id 'FolderList' } 10) -and -not (Until { Visible-Id 'BackButton' } 2)
            Add-Result $run '22 on, with the last folder no longer there: a restart starts on the folder list' $listed "recent=$(Stored 'workspace.recent-folders')"

            Open-Settings-ByButton
            Set-Toggle 'OpenLastFolderSetting' $false
            Close-Settings
            # The restarts above leave the new Noto behind the target app: the cases after this one type into it.
            Noto-Front '22 end'
        }

        # ------------------------------------------------ 23 Hot Side (#185, A4): the real pointer at the docked edge
        if (Want 23) {
            Noto-Front '23'
            To-FolderList; Open-Settings-ByButton
            $display = Docked-Display
            if ($display.rcWork.Right -ne $display.rcMonitor.Right) { Add-Invalid $run '23 the taskbar is on the docked (right) edge of this display'; return }
            $offByDefault = -not (Is-On 'HotSideSetting') -and -not (Is-On 'DragRevealSetting') -and -not ((Trace-Since 0) -match 'Noto\.Edge hook installed=True')
            $mark = Trace-Mark; Set-Toggle 'HotSideSetting' $true
            $on = (Wait-Trace $mark 'Noto\.Edge hook installed=True') -and (Wait-Trace $mark 'Noto\.Edge configured hotSide=True drag=False side=Right') -and (Stored 'activation.hot-side.enabled') -eq 'True'
            Add-Result $run '23 both edge reveals off by default with no hook; Hot Side on installs the hook at once and is stored' ($offByDefault -and $on) "off by default=$offByDefault trace: $(Trace-Since $mark)"
            Close-Settings

            # Hidden: another app in front hides Noto (hide when I click elsewhere is on by default).
            Pointer-Away
            $null = Set-ForegroundByKeyboard $target
            $hidden = Until { -not (Ev).WsVisible }
            $mark = Trace-Mark
            $at = Rest-AtEdge
            $shown = Until { (Ev).WsVisible -and (Test-DockedAt (Ev) 'Right') } 3
            $revealed = (Wait-Trace $mark 'Noto\.Edge gesture=Rest outcome=Reveal') -and (Wait-Trace $mark 'Noto\.Workspace request=Launch action=Show')
            Add-Result $run '23 on, Noto hidden: the pointer resting at the docked edge shows Noto, docked' ($hidden -and $shown -and $revealed) "hidden=$hidden pointer=($($at.X),$($at.Y)) edge=$($display.rcMonitor.Right) shown=$((Ev).WsVisible) foreground=$((Fg) -eq $noto.Hwnd) trace: $(Trace-Since $mark)"

            # Off: put away again (brought forward first, so the other app's activation hides it), then the same rest.
            Pointer-Away
            Noto-Front '23 off'
            To-FolderList; Open-Settings-ByButton
            $mark = Trace-Mark; Set-Toggle 'HotSideSetting' $false
            $removed = (Wait-Trace $mark 'Noto\.Edge hook removed') -and (Stored 'activation.hot-side.enabled') -eq 'False'
            Close-Settings
            $null = Set-ForegroundByKeyboard $target
            $hidden = Until { -not (Ev).WsVisible }
            $mark = Trace-Mark
            $at = Rest-AtEdge
            Start-Sleep -Milliseconds 800
            $stayed = -not (Ev).WsVisible -and -not ((Trace-Since $mark) -match 'Noto\.Edge gesture')
            Add-Result $run '23 off: the hook is removed at once, and the pointer resting at the edge leaves Noto hidden' ($removed -and $hidden -and $stayed) "removed=$removed hidden=$hidden pointer=($($at.X),$($at.Y)) shown=$((Ev).WsVisible) trace: $(Trace-Since $mark)"
            Pointer-Away
            Noto-Front '23 end'
        }

        # ------------------------------------------------ 24 Open Bar (#185 part 2, A3): a real click on the handle
        if (Want 24) {
            Noto-Front '24'
            if (-not (Test-DockedAt (Ev) 'Right')) { Add-Invalid $run '24 Noto is not docked right, the side this case measures'; return }
            To-FolderList; Open-Settings-ByButton
            $display = Docked-Display
            $offByDefault = (Combo-Value 'OpenBarSetting') -eq 'Off' -and (Is-On 'OpenBarDropSetting') -and -not (Open-Bar)
            $mark = Trace-Mark; Choose 'OpenBarSetting' 'Always shown'
            $on = (Wait-Trace $mark 'Noto\.OpenBar created') -and (Wait-Trace $mark 'Noto\.OpenBar configured mode=AlwaysShown drops=True side=Right notoHidden=False') -and (Stored 'activation.open-bar.mode') -eq 'AlwaysShown'
            $bar = Open-Bar
            $hiddenWhileShown = $bar -and -not [NotoVal.Win32]::IsWindowVisible($bar)
            Add-Result $run '24 Off by default with no bar window; Always shown creates it at once, stored, hidden while Noto is shown' ($offByDefault -and $on -and $hiddenWhileShown) "off by default=$offByDefault bar=$bar hiddenWhileShown=$hiddenWhileShown trace: $(Trace-Since $mark)"
            if ($bar) {
                # D6 (#386): an open Settings window counts as Noto shown, so with the drawer hidden the bar waits, and comes when Settings closes.
                Pointer-Away
                $null = Set-ForegroundByKeyboard $target
                $drawerHidden = Until { -not (Ev).WsVisible }
                Start-Sleep -Milliseconds 600
                $waits = -not [NotoVal.Win32]::IsWindowVisible($bar) -and (Settings-Hwnd) -ne [IntPtr]::Zero
                Close-Settings
                $comes = Until { [NotoVal.Win32]::IsWindowVisible($bar) } 3
                Add-Result $run '24 with the drawer hidden and Settings still open the bar is not shown; it is shown once Settings closes' ($drawerHidden -and $waits -and $comes) "drawer hidden=$drawerHidden bar waits=$waits bar after close=$comes"
                Noto-Front '24 back'
                To-FolderList; Open-Settings-ByButton
            }
            Close-Settings
            if (-not $bar) { return }

            # Hidden: another app in front hides Noto (hide when I click elsewhere is on by default), and the bar appears.
            Pointer-Away
            $null = Set-ForegroundByKeyboard $target
            $hidden = Until { -not (Ev).WsVisible }
            $shown = Until { [NotoVal.Win32]::IsWindowVisible($bar) } 3
            $r = Bar-Rect $bar
            $scale = [NotoVal.Dpi]::GetDpiForWindow($noto.Hwnd) / 96.0
            $narrow = ($r.Right - $r.Left) -ge 1 -and ($r.Right - $r.Left) -le [math]::Ceiling(8 * $scale)
            $part = $r.Top -gt $display.rcWork.Top -and $r.Bottom -lt $display.rcWork.Bottom -and ($r.Bottom - $r.Top) -lt ($display.rcWork.Bottom - $display.rcWork.Top) / 2
            $atEdge = $r.Right -eq $display.rcWork.Right
            Add-Result $run '24 Noto hidden: the bar is shown at the docked edge, narrow and only part of its height' ($hidden -and $shown -and $atEdge -and $narrow -and $part) "hidden=$hidden shown=$shown bar=($($r.Left),$($r.Top))-($($r.Right),$($r.Bottom)) work=($($display.rcWork.Left),$($display.rcWork.Top))-($($display.rcWork.Right),$($display.rcWork.Bottom)) scale=$scale"

            # One real click on it, fenced: only once the window under the pointer is the bar.
            $mark = Trace-Mark
            $at = Click-Bar $bar
            $opened = Until { (Ev).WsVisible -and (Test-DockedAt (Ev) 'Right') } 3
            $launched = (Wait-Trace $mark 'Noto\.OpenBar open files=0') -and (Wait-Trace $mark 'Noto\.Workspace request=Launch action=Show')
            $gone = Until { -not [NotoVal.Win32]::IsWindowVisible($bar) } 3
            Add-Result $run '24 a real click on the bar shows Noto, docked, through a launch, and the bar goes while Noto is shown' ($opened -and $launched -and $gone) "click=($($at.X),$($at.Y)) shown=$((Ev).WsVisible) foreground=$((Fg) -eq $noto.Hwnd) barVisible=$([NotoVal.Win32]::IsWindowVisible($bar)) trace: $(Trace-Since $mark)"
            Pointer-Away

            # Off: no window at all, and none with Noto hidden.
            Noto-Front '24 off'
            To-FolderList; Open-Settings-ByButton
            $mark = Trace-Mark; Choose 'OpenBarSetting' 'Off'
            $removed = (Wait-Trace $mark 'Noto\.OpenBar removed') -and (Stored 'activation.open-bar.mode') -eq 'Off' -and -not [NotoVal.Win32]::IsWindow($bar)
            Close-Settings
            $null = Set-ForegroundByKeyboard $target
            $hidden = Until { -not (Ev).WsVisible }
            Start-Sleep -Milliseconds 500
            $none = -not (Open-Bar) -and -not ((Trace-Since $mark) -match 'Noto\.OpenBar created')
            Add-Result $run '24 Off: the bar window is destroyed at once, and none appears while Noto is hidden' ($removed -and $hidden -and $none) "removed=$removed hidden=$hidden none=$none trace: $(Trace-Since $mark)"
            Noto-Front '24 end'
        }

        # ------------------------------------------------ 25 ask which folder (#243, B6, J9)
        if (Want 25) {
            # The new-note shortcut's chord as case 17 left it: J when it ran (rebound, then turned off), else the default N.
            $askKey = if ((Stored 'activation.new-note.binding') -eq 'Ctrl+Shift+Win+J') { $VkJ } else { $VkN }
            if (-not (Note-Chord-Free $askKey)) { Add-Invalid $run '25 the new-note chord is already held on this machine'; return }
            # A second folder to choose, written while Noto is stopped, as case 22 writes its setting.
            if (-not (Stop-Noto $script:noto)) { throw 'Noto did not exit cleanly' }
            $null = Invoke-NotoSql $run -Exe $NotoExe -DataRoot $data -Sql "INSERT INTO Folders (Id, Name, SortOrder, CreatedAt, UpdatedAt) VALUES (`$f, 'Ask target', 2, `$t, `$t)" -Parameters @{ '$f' = $AskFolderId; '$t' = [DateTimeOffset]::UtcNow.ToString('O') }
            $script:noto = Start-Noto $run -Exe $NotoExe -DataRoot $data
            Noto-Front '25'
            To-FolderList; Open-Settings-ByButton
            $offByDefault = -not (Is-On 'AskFolderSetting')
            Set-Toggle 'AskFolderSetting' $true
            $m = Trace-Mark; Set-Toggle 'NewNoteHotkeySetting' $true
            $on = (Stored 'notes.ask-folder') -eq 'True' -and (Wait-Trace $m 'Noto\.Hotkey enabled=True registered=True action=NewNote')
            Add-Result $run '25 off by default; turned on, it is stored' ($offByDefault -and $on) "off by default=$offByDefault stored=$(Stored 'notes.ask-folder') trace: $(Trace-Since $m)"
            Close-Settings

            # From another app: the chooser, focused, every folder listed, the recently opened first, the count said.
            $null = Set-ForegroundByKeyboard $target
            Ctrl '25 chooser before' $noto.Hwnd
            $folders = [int](Get-NotoScalar $run -Exe $NotoExe -DataRoot $data -Sql 'SELECT COUNT(*) FROM Folders WHERE DeletedAt IS NULL' -Parameters @{})
            $recentId = "$(Stored 'workspace.recent-folders')".Split(',')[0]
            $recent = if ($recentId) { [string](Get-NotoScalar $run -Exe $NotoExe -DataRoot $data -Sql 'SELECT Name FROM Folders WHERE Id = $f AND DeletedAt IS NULL' -Parameters @{ '$f' = $recentId }) } else { '' }
            $m = Trace-Mark
            Send-NoteChord $target.Hwnd $askKey
            $asked = (Until { (Fg) -eq $noto.Hwnd -and (Focused-Id) -eq 'AskFolderBox' } 5) -and (Wait-Trace $m 'Noto\.AskFolder shown folders=')
            $listed = @(Chooser-Names)
            $box = Mine-ById 'AskFolderBox'; $boxName = if ($box) { $box.Current.Name } else { '' }
            $first = -not $recent -or $listed[0] -eq $recent
            Add-Result $run '25 the new-note shortcut from another app: Noto in front with the chooser focused, every folder listed, the recent first, the count said' ($asked -and $boxName -eq 'Folder for the new note' -and $listed.Count -eq $folders -and $listed -contains 'Validation' -and $listed -contains 'Ask target' -and $first -and (Chooser-Status) -eq "$folders folders") "asked=$asked box='$boxName' listed=$($listed -join '|') folders=$folders recent='$recent' status='$(Chooser-Status)' focus=$(Focused) trace: $(Trace-Since $m)"

            # Typing filters by name, case aside; Enter makes the note in that folder, edited, through the shortcut's path.
            Send-ToNoto @() 0x41; Send-ToNoto @() 0x53; Send-ToNoto @() 0x4B   # a, s, k
            $filtered = @(Chooser-Names)
            $status = Chooser-Status
            $inTarget = [int](Get-NotoScalar $run -Exe $NotoExe -DataRoot $data -Sql 'SELECT COUNT(*) FROM Notes WHERE FolderId = $f AND DeletedAt IS NULL' -Parameters @{ '$f' = $AskFolderId })
            $before = Note-Count
            $m = Trace-Mark
            Send-ToNoto @() 0x0D
            $made = Until { (Focused-Id) -eq 'NoteEditor' } 5
            $title = if (Visible-Id 'NoteFolderTitle') { (Element 'NoteFolderTitle').Current.Name } else { '' }
            $after = [int](Get-NotoScalar $run -Exe $NotoExe -DataRoot $data -Sql 'SELECT COUNT(*) FROM Notes WHERE FolderId = $f AND DeletedAt IS NULL' -Parameters @{ '$f' = $AskFolderId })
            Add-Result $run '25 typing "ask" leaves Ask target (1 folder); Enter makes the note there, its editor focused' (($filtered -join '|') -eq 'Ask target' -and $status -eq '1 folder' -and $made -and $title -eq 'Ask target' -and $after -eq $inTarget + 1 -and (Note-Count) -eq $before + 1 -and (Wait-Trace $m 'Noto\.AskFolder outcome=Chosen')) "filtered=$($filtered -join '|') status='$status' editing=$made title='$title' in Ask target=$inTarget->$after notes=$before->$(Note-Count) trace: $(Trace-Since $m)"

            # Escape makes nothing, and Noto stays shown and in front.
            $null = Set-ForegroundByKeyboard $target
            Ctrl '25 escape before' $noto.Hwnd
            Start-Sleep -Milliseconds 500
            $before = Note-Count
            $m = Trace-Mark
            Send-NoteChord $target.Hwnd $askKey
            $asked = Until { (Fg) -eq $noto.Hwnd -and (Focused-Id) -eq 'AskFolderBox' } 5
            Send-ToNoto @() 0x1B
            $closed = Until { -not (Mine-ById 'AskFolderBox' 1) } 3
            Start-Sleep -Milliseconds 800
            Add-Result $run '25 Escape closes the chooser and makes no note; Noto stays shown and in front' ($asked -and $closed -and (Note-Count) -eq $before -and (Ev).WsVisible -and (Fg) -eq $noto.Hwnd -and (Wait-Trace $m 'Noto\.AskFolder outcome=Cancelled')) "asked=$asked closed=$closed notes=$before->$(Note-Count) shown=$((Ev).WsVisible) front=$((Fg) -eq $noto.Hwnd) trace: $(Trace-Since $m)"

            Noto-Front '25 end'
            To-FolderList; Open-Settings-ByButton
            Set-Toggle 'AskFolderSetting' $false
            Set-Toggle 'NewNoteHotkeySetting' $false
            Close-Settings
        }

        # ------------------------------------------------ 26 Ctrl+Enter hides Noto (#255, A11, G13)
        if (Want 26) {
            Noto-Front '26'
            To-FolderList; Open-Settings-ByButton
            $offByDefault = -not (Is-On 'CtrlEnterHidesSetting')
            Close-Settings
            function To-Card {
                <# Into the folder by Ctrl+Down, focus on its first card, nothing being edited. #>
                To-FolderList
                $row = (Items 'FolderList')[0]; $row.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select(); $row.SetFocus(); Start-Sleep -Milliseconds 200
                Send-ToNoto @(0x11) 0x28
                $card = (Items 'NoteList')[0]; $card.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select(); $card.SetFocus(); Start-Sleep -Milliseconds 300
            }

            # Off: Ctrl+Enter on a card edits it, as Enter does; Noto stays shown and nothing is dismissed.
            To-Card
            $m = Trace-Mark; Send-ToNoto @(0x11) 0x0D
            $edits = Until { (Focused-Id) -eq 'NoteEditor' }
            $stayed = (Ev).WsVisible -and (Trace-Since $m) -notmatch 'request=Dismiss'
            Add-Result $run '26 off by default; off, Ctrl+Enter on a card edits it as before and Noto stays shown' ($offByDefault -and $edits -and $stayed) "off by default=$offByDefault edits=$edits focus=$(Focused) trace: $(Trace-Since $m)"
            if ($edits) { Send-ToNoto @() 0x1B }   # Escape leaves the editor

            # On: stored, and Ctrl+Enter on a card hides Noto through the dismissal Ctrl+W takes.
            To-FolderList; Open-Settings-ByButton
            Set-Toggle 'CtrlEnterHidesSetting' $true
            $stored = (Stored 'workspace.ctrl-enter-hides') -eq 'True'
            # In the Settings window (#386) Ctrl+Enter is not the drawer's: it hides nothing.
            $m = Trace-Mark; Send-ToNoto @(0x11) 0x0D
            Add-Result $run '26 on: Ctrl+Enter in the Settings window hides nothing' ((Ev).WsVisible -and (Trace-Since $m) -notmatch 'request=Dismiss') "trace: $(Trace-Since $m)"
            Close-Settings
            To-Card
            $onCard = (Focused) -match 'ListItem'
            $m = Trace-Mark; Send-ToNoto @(0x11) 0x0D
            $hid = Until { -not (Ev).WsVisible }
            Add-Result $run '26 on (stored): Ctrl+Enter on a card hides Noto' ($stored -and $onCard -and $hid -and (Trace-Since $m) -match 'Noto\.Workspace request=Dismiss action=Hide') "stored=$stored onCard=$onCard hid=$hid trace: $(Trace-Since $m)"
            Noto-Front '26 after the card'

            # In a note: typed keys, the caret at the end on plain text, then Ctrl+Enter hides with the text saved.
            To-Card
            Send-ToNoto @() 0x0D       # Enter: edit the card
            $editor = Find-ById 'NoteEditor'; $null = Until { (Focused-Id) -eq 'NoteEditor' }
            $before = $editor.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).Current.Value
            Send-ToNoto @(0x11) 0x23; Send-ToNoto @() 0x20; Send-ToNoto @() 0x51; Send-ToNoto @() 0x5A   # Ctrl+End, then " qz"
            $typed = (Find-ById 'NoteEditor').GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).Current.Value
            $m = Trace-Mark; Send-ToNoto @(0x11) 0x0D
            $hid = Until { -not (Ev).WsVisible }
            # The first card is the one edited, which an earlier case's new note may be rather than $NoteId: the typed text is looked for in the stored notes.
            $saved = [int](Get-NotoScalar $run -Exe $NotoExe -DataRoot $data -Sql 'SELECT COUNT(*) FROM Notes WHERE Content = $c AND DeletedAt IS NULL' -Parameters @{ '$c' = "$before qz" })
            $ok = $typed -eq "$before qz" -and $hid -and $saved -eq 1 -and (Trace-Since $m) -match 'Noto\.Workspace request=Dismiss action=Hide'
            Add-Result $run '26 on: Ctrl+Enter in a note on plain text hides Noto, the typed text saved' $ok "typed=[$typed] hid=$hid stored copies=$saved trace: $(Trace-Since $m)"

            # Set back off.
            Noto-Front '26 end'
            To-FolderList; Open-Settings-ByButton
            Set-Toggle 'CtrlEnterHidesSetting' $false
            Close-Settings
        }

        # ------------------------------------------------ 27 a window chord is refused (#272)
        if (Want 27) {
            Noto-Front '27'
            Open-Settings-ByButton
            $before = Stored 'activation.hotkey.binding'
            $m = Trace-Mark; Recorder-Start
            Send-ToNoto @($VK.CTRL) 0x42   # Ctrl+B
            $refused = Wait-Trace $m 'Noto\.Hotkey rebind outcome=Refused refusal=Noto .*to=Ctrl\+B .*action=ShowHide'
            Add-Result $run "27 recording Ctrl+B for show and hide is refused by name; the stored binding stays $before" ($refused -and (Recorder-Status) -match "Ctrl\+B is Noto's bold shortcut" -and (Stored 'activation.hotkey.binding') -eq $before) "status='$(Recorder-Status)' stored=$(Stored 'activation.hotkey.binding') trace: $(Trace-Since $m)"
            Close-Settings
        }

        # ------------------------------------------------ 29 Help: About Noto (#315)
        if (Want 29) {
            Noto-Front '29'
            To-FolderList; Open-Settings-ByButton
            $product = (Get-Item $NotoExe).VersionInfo.ProductVersion
            $null = Show-Id 'OpenLogsButton'
            $shown = (Element 'AboutVersionText').Current.Name
            # A release's number alone; a test build's (given no version, so 1.0.0) with the first seven of its commit.
            $number, $commit = $product -split '\+', 2
            $brief = if ($number -eq '1.0.0' -and $commit) { "$number ($($commit.Substring(0, 7)))" } else { $number }
            Add-Result $run '29 About Noto shows the short version of the frozen Noto.exe product version, with no path' ($shown -eq "Version $brief" -and $shown.Contains('\') -eq $false -and $shown.Contains('/') -eq $false) "shown='$shown' product='$product'"

            $saved = Get-Clipboard -Raw
            try {
                Set-Clipboard -Value 'before'
                $null = Show-Id 'CopyVersionButton'
                (Find-ById 'CopyVersionButton').GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
                $want = "Noto $product, Windows $([Environment]::OSVersion.Version.ToString(3))"
                $copied = Until { (Get-Clipboard -Raw) -eq $want } 10
                $said = Until { (Element 'AboutStatusText').Current.Name -eq 'Copied the version.' } 5
                Add-Result $run '29 Copy version leaves Noto <version>, Windows <build> on the clipboard and says it was copied' ($copied -and $said) "clipboard='$(Get-Clipboard -Raw)' wanted='$want'"
            }
            finally { if ($null -ne $saved) { Set-Clipboard -Value $saved } else { Set-Clipboard -Value $null } }

            # Before anything has been logged there is no logs folder, and the button makes none.
            $logs = Join-Path $data 'logs'
            if (-not (Test-Path $logs)) {
                $null = Show-Id 'OpenLogsButton'
                (Find-ById 'OpenLogsButton').GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
                $notice = Until { (Visible-Id 'SettingsNoticeText') -and (Element 'SettingsNoticeText').Current.Name -eq 'There are no logs yet.' } 5
                Add-Result $run '29 Open logs folder with no logs folder says so and creates nothing' ($notice -and -not (Test-Path $logs)) "notice=$notice exists=$(Test-Path $logs)"
                New-Item -ItemType Directory -Path $logs | Out-Null   # the harness makes it, standing in for the log's first write
            }

            $uri = ([Uri]::new($logs)).AbsoluteUri.TrimEnd('/')
            $existing = Explorer-Windows $uri
            $null = Show-Id 'OpenLogsButton'
            (Find-ById 'OpenLogsButton').GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
            $opened = Until { (Explorer-Windows $uri) -gt $existing } 15
            Add-Result $run '29 Open logs folder opens an Explorer window on the logs folder' $opened "uri=$uri"
            $null = Explorer-Windows $uri -Close
            Start-Sleep -Milliseconds 800
            Noto-Front '29 back'
            Close-Settings
        }

        # ------------------------------------------------ 30 a new note gets a random colour (#341)
        if (Want 30) {
            # A fresh folder holding one uncoloured note, written while Noto is stopped, as case 25 writes its own.
            if (-not (Stop-Noto $script:noto)) { throw 'Noto did not exit cleanly' }
            $stamp = [DateTimeOffset]::UtcNow.ToString('O')
            $null = Invoke-NotoSql $run -Exe $NotoExe -DataRoot $data -Sql "INSERT INTO Folders (Id, Name, SortOrder, CreatedAt, UpdatedAt) VALUES (`$f, 'Colour trial', 9, `$t, `$t)" -Parameters @{ '$f' = $ColourFolderId; '$t' = $stamp }
            $null = Invoke-NotoSql $run -Exe $NotoExe -DataRoot $data -Sql "INSERT INTO Notes (Id, FolderId, Content, SortOrder, CreatedAt, UpdatedAt) VALUES (`$n, `$f, 'Colour trial note', 1, `$t, `$t)" -Parameters @{ '$n' = $ColourNoteId; '$f' = $ColourFolderId; '$t' = $stamp }
            $script:noto = Start-Noto $run -Exe $NotoExe -DataRoot $data
            Noto-Front '30'

            function Trial-Colours { [string](Get-NotoScalar $run -Exe $NotoExe -DataRoot $data -Sql "SELECT GROUP_CONCAT(IFNULL(ColorKey, 'NULL'), ',') FROM (SELECT ColorKey FROM Notes WHERE FolderId = `$f AND DeletedAt IS NULL AND Id <> `$s ORDER BY CreatedAt, Id)" -Parameters @{ '$f' = $ColourFolderId; '$s' = $ColourNoteId }) }
            function Make-TrialNotes([int] $Count) {
                To-FolderList
                $row = @(Items 'FolderList' | Where-Object { $_.Current.Name -like 'Colour trial*' })[0]
                $row.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select(); $row.SetFocus(); Start-Sleep -Milliseconds 300
                Send-ToNoto @(0x11) 0x28   # Ctrl+Down: into the folder
                $null = Find-ById 'NoteList'
                for ($i = 0; $i -lt $Count; $i++) {
                    Send-ToNoto @(0x11) 0x4E   # Ctrl+N
                    if (-not (Until { (Focused-Id) -eq 'NoteEditor' })) { throw "Ctrl+N made no editing note (note $($i + 1))" }
                    Send-ToNoto @() 0x1B   # leave the editor; the note stays
                    $null = Until { (Focused-Id) -ne 'NoteEditor' }
                    Start-Sleep -Milliseconds 1100   # a later creation time for each
                }
            }

            To-FolderList; Open-Settings-ByButton
            $shownAtFirst = Combo-Value 'NewNoteColorSetting'
            $storedAtFirst = Stored 'appearance.new-note-color'
            Close-Settings
            Add-Result $run '30 New note colour reads Random with nothing stored' ($shownAtFirst -eq 'Random' -and $null -eq $storedAtFirst) "shown='$shownAtFirst' stored='$storedAtFirst'"

            Make-TrialNotes 8
            $keys = @((Trial-Colours) -split ',')
            $allPalette = $keys.Count -eq 8 -and @($keys | Where-Object { $_ -notmatch '^note[1-6]$' }).Count -eq 0
            $distinct = @($keys | Sort-Object -Unique).Count
            $repeats = @(0..6 | Where-Object { $keys[$_] -eq $keys[$_ + 1] }).Count
            Add-Result $run '30 Random: 8 new notes each store a colour from note1 to note6, at least 3 colours, no two in a row the same' ($allPalette -and $distinct -ge 3 -and $repeats -eq 0) "colours=$($keys -join ',') distinct=$distinct repeats=$repeats"

            To-FolderList; Open-Settings-ByButton
            Choose 'NewNoteColorSetting' 'None'
            $noneStored = Stored 'appearance.new-note-color'
            Close-Settings
            Make-TrialNotes 3
            $after = @((Trial-Colours) -split ',')
            $nulls = @($after | Select-Object -Skip 8)
            Add-Result $run '30 None (stored as the empty string): 3 new notes store no colour (NULL)' ($noneStored -eq '' -and $after.Count -eq 11 -and $nulls.Count -eq 3 -and @($nulls | Where-Object { $_ -ne 'NULL' }).Count -eq 0) "stored='$noneStored' colours=$($after -join ',')"

            To-FolderList; Open-Settings-ByButton
            Add-Result $run '30 None is shown when Settings is opened again' ((Combo-Value 'NewNoteColorSetting') -eq 'None') "shown='$(Combo-Value 'NewNoteColorSetting')'"
            Choose 'NewNoteColorSetting' 'Random'
            Add-Result $run '30 Random chosen again is stored by name' ((Stored 'appearance.new-note-color') -eq 'random') "stored='$(Stored 'appearance.new-note-color')'"
            Close-Settings
        }

        # ------------------------------------------------ 1 entry, back, focus restored
        # ------------------------------------------------ 1 entry: its own window, the drawer untouched (#386)
        if (Want 1) {
            To-FolderList
            $row = (Items 'FolderList')[0]; $row.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select(); $row.SetFocus(); Start-Sleep -Milliseconds 300
            $before = Focused
            $m = Trace-Mark; Open-Settings-ByKeys
            $win = Settings-Hwnd
            $inside = Until { (Focus-Key) -eq 'SettingsNav' }
            $title = if ($win -ne [IntPtr]::Zero) { [NotoVal.Win32]::Text($win) } else { '' }
            Add-Result $run '1  Ctrl+, on the folder list opens Settings in its own window ("Noto Settings", not the drawer''s "Noto"), focus on its page list, the drawer untouched' ($win -ne [IntPtr]::Zero -and $win -ne $noto.Hwnd -and $title -eq 'Noto Settings' -and (Visible-Id 'SettingsRoot') -and (Visible-Id 'FolderList') -and $inside -and (Trace-Since $m) -match 'Noto\.Settings opened') "title='$title' focus=$(Focused); trace: $(Trace-Since $m)"
            Send-ToNoto @() 0x1B
            $closed = Until { (Settings-Hwnd) -eq [IntPtr]::Zero }
            $restored = Until { (Fg) -eq $noto.Hwnd -and (Focused) -eq $before }
            Add-Result $run '1  Escape closes the window (never the application); the drawer is as it was, focus on what had it' ($closed -and (Visible-Id 'FolderList') -and (Ev).WsVisible -and $restored -and (Trace-Since $m) -match 'Noto\.Settings closed') "before=$before after=$(Focused) front=$((Fg) -eq $noto.Hwnd)"

            Open-Settings-ByButton
            Add-Result $run '1  the header Settings button opens it' ((Visible-Id 'SettingsRoot') -and (Visible-Id 'FolderList')) ''
            $m = Trace-Mark; Open-Settings-ByButton; Open-Settings-ByKeys
            Add-Result $run '1  opening it again focuses the one window: no second window, no second "opened"' (@([NotoVal.Win32]::TopWindows([uint32]$noto.Pid) | Where-Object { [NotoVal.Win32]::Text($_) -eq 'Noto Settings' }).Count -eq 1 -and (Trace-Since $m) -notmatch 'Noto\.Settings opened') "trace: $(Trace-Since $m)"
            Close-Settings
            Add-Result $run '1  closing it by its title bar leaves the drawer shown on the folder list' ((Visible-Id 'FolderList') -and (Ev).WsVisible -and -not (Visible-Id 'SettingsRoot')) ''

            # The page itself is the element UI Automation and a screen reader find (measured: an id on its inner grid
            # never reached the tree). The window is made once (D3) and its close hides it: the same window every time, none of it in the tree while hidden.
            $previous = $null
            foreach ($entry in 'Ctrl+,', 'header', 'Ctrl+,', 'header') {
                if ($entry -eq 'header') { Open-Settings-ByButton } else { Open-Settings-ByKeys }
                $root = Element 'SettingsRoot'
                $wrong = Settings-Wrong
                $win = Settings-Hwnd
                $fresh = $null -eq $previous -or (Settings-Hwnd) -eq $previous   # the same window each time
                Select-Page 'General'
                Add-Result $run "1  $entry opens one SettingsRoot named Settings in the Settings window, each control once on its own page, always the same window (kept, not rebuilt)" (-not $wrong -and $fresh) "wrong=[$wrong] fresh=$fresh"
                Close-Settings
                $gone = Until { -not (Settings-Left) }
                Add-Result $run '1  closing hides the window: no control of it is in UI Automation''s tree (the window stays in the process list, hidden), the held element offscreen' ($gone -and $root.Current.IsOffscreen -and (Visible-Id 'FolderList')) "left=[$(Settings-Left)]"
                $previous = $win
            }

            # The page list: seven pages, a real selection, one level-2 title each, the last page kept for the session.
            Open-Settings-ByButton
            $nav = Find-ById 'SettingsNav'
            $names = @($nav.FindAll($Scope::Children, [System.Windows.Automation.PropertyCondition]::new($AE::ControlTypeProperty, [System.Windows.Automation.ControlType]::ListItem)) | ForEach-Object { $_.Current.Name })
            Add-Result $run '1  the page list names the seven pages in order' (($names -join ',') -eq (@($PageControls.Keys) -join ',')) "pages=$($names -join ',')"
            Select-Page 'Shortcuts'
            Close-Settings
            Open-Settings-ByButton
            $selected = @((Find-ById 'SettingsNav').GetCurrentPattern([System.Windows.Automation.SelectionPattern]::Pattern).Current.GetSelection())
            Add-Result $run '1  the last page is the one shown when it is opened again, in the same session' ($selected.Count -eq 1 -and $selected[0].Current.Name -eq 'Shortcuts') "selected=$($selected | ForEach-Object { $_.Current.Name })"
            Select-Page 'General'
            Close-Settings

            $row = (Items 'FolderList')[0]; $row.SetFocus(); Start-Sleep -Milliseconds 200
            Send-ToNoto @(0x11) 0x28   # Ctrl+Down: enter the folder
            $null = Find-ById 'NoteList'
            Open-Settings-ByKeys; Send-ToNoto @() 0x1B
            Add-Result $run '1  from the note list, Settings opens beside it and Escape closes it: the note list is still showing' ((Until { (Settings-Hwnd) -eq [IntPtr]::Zero }) -and (Visible-Id 'NoteList')) ''

            $note = (Items 'NoteList')[0]; $note.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select(); $note.SetFocus(); Start-Sleep -Milliseconds 200
            Send-ToNoto @() 0x0D       # Enter: open the note
            $editor = Find-ById 'NoteEditor'
            $text = "unsaved $([guid]::NewGuid().ToString('N').Substring(0, 6))"
            $editor.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($text); $editor.SetFocus(); Start-Sleep -Milliseconds 300
            # Inside the TextBox, which consumes Ctrl+, itself (measured): the editor hands it to the root's accelerator.
            $inEditor = (Focused-Id) -eq 'NoteEditor'
            $m = Trace-Mark; Send-ToNoto @(0x11) 0xBC
            $shown = Until { Visible-Id 'SettingsRoot' }
            $opens = ([regex]::Matches((Trace-Since $m), 'Noto\.Settings opened')).Count
            $wrong = Settings-Wrong
            Add-Result $run '1  Ctrl+, with focus in the editor opens Settings once; the editor and its unsaved text are untouched in the drawer' ($inEditor -and $shown -and $opens -eq 1 -and -not $wrong -and (Visible-Id 'NoteEditor')) "inEditor=$inEditor opens=$opens wrong=[$wrong]; trace: $(Trace-Since $m)"
            Close-Settings
            $kept = (Find-ById 'NoteEditor').GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).Current.Value
            Add-Result $run '1  after Settings closes, the editor has the text intact' ($kept -eq $text) "intact=$($kept -eq $text)"
            (Find-ById 'NoteEditor').SetFocus(); Start-Sleep -Milliseconds 300

            # The editor's own keys are its own: typing, a Shift selection replaced by typing, Backspace.
            Send-ToNoto @(0x11) 0x23; Send-ToNoto @() 0x41; Send-ToNoto @() 0x42; Send-ToNoto @(0x10) 0x25; Send-ToNoto @() 0x43; Send-ToNoto @() 0x08
            $typed = (Find-ById 'NoteEditor').GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).Current.Value
            Add-Result $run '1  typing, selecting and deleting in the editor are unchanged' ($typed -eq "${text}a" -and -not (Visible-Id 'SettingsRoot')) "value=[$typed]"

            # Ctrl+W from the editor still hides Noto, by the root's accelerator.
            $m = Trace-Mark; Send-ToNoto @(0x11) 0x57
            $hid = Until { -not (Ev).WsVisible }
            Add-Result $run '1  Ctrl+W with focus in the editor still hides Noto' ($hid -and (Trace-Since $m) -match 'Noto\.Workspace request=Dismiss action=Hide' -and (Trace-Since $m) -notmatch 'Noto\.Settings opened') "trace: $(Trace-Since $m)"
            Noto-Front '1 after Ctrl+W'
            To-FolderList   # leaving the editor saves the text
        }

        # ------------------------------------------------ 2 keyboard only, page by page
        if (Want 2) {
            Noto-Front '2'
            To-FolderList; (Items 'FolderList')[0].SetFocus(); Start-Sleep -Milliseconds 200
            Open-Settings-ByKeys
            $null = Until { (Focused-Id) -ne '' -or (Focus-Key) -ne '' }
            $login = Login-Expected
            # The Tab sequence of each page, in visual order, from the page list: the controls that can take the keyboard
            # (a shortcut's keys, on or off, before its switch), and back to the list. Start with Windows' row is
            # its switch, or the button to Startup apps where Windows has turned it off.
            $order = @{}
            foreach ($page in $PageControls.Keys) {
                $order[$page] = @($PageControls[$page] | Where-Object {
                    $_ -notin 'RevealThemeButton', 'RemoveThemeButton', 'DefaultBackupFolderButton', 'DataCancelButton' -and
                    -not ($_ -eq 'LaunchAtLoginSetting' -and $login -eq 'WindowsDisabled') -and -not ($_ -eq 'OpenStartupAppsButton' -and $login -ne 'WindowsDisabled')
                })
            }
            foreach ($page in $PageControls.Keys) {
                Select-Page $page
                $expected = @($order[$page])
                # The sequence must name every keyboard-reachable control on the page, so a control added to it without being
                # added here fails by name instead of as a sequence that merely ends early.
                $reachable = Settings-Focusable | Where-Object { $_ -ne 'SettingsNav' -and $PageOf.ContainsKey($_) }
                $unnamed = @($reachable | Where-Object { $_ -notin $expected }); $absent = @($expected | Where-Object { $_ -notin $reachable })
                Add-Result $run "2  the $page page's Tab sequence names every keyboard-reachable control on it" ($unnamed.Count -eq 0 -and $absent.Count -eq 0) "not in the sequence=[$($unnamed -join ',')] not reachable=[$($absent -join ',')]"
                Focus-Setting $expected[0]
                $seen = @(Focus-Key)
                for ($i = 1; $i -lt $expected.Count; $i++) { Send-ToNoto @() 0x09; $seen += Focus-Key }
                Send-ToNoto @() 0x09
                $around = Focus-Key
                Add-Result $run "2  ${page}: Tab visits every control in visual order, and the next Tab goes back to the page list" (($seen -join ',') -eq ($expected -join ',') -and $around -eq 'SettingsNav') "seen=$($seen -join ','); expected=$($expected -join ','); after the last=$around"
            }

            # The page list by the arrow keys: Down moves to the next page and keeps the keyboard in the list.
            Select-Page 'General'
            $nav = (Find-ById 'SettingsNav').FindFirst($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::NameProperty, 'General')); $nav.SetFocus(); Start-Sleep -Milliseconds 200
            Send-ToNoto @() 0x28
            $page = (@((Find-ById 'SettingsNav').GetCurrentPattern([System.Windows.Automation.SelectionPattern]::Pattern).Current.GetSelection()))[0].Current.Name
            Add-Result $run '2  Down in the page list moves to the next page, and the keyboard stays in the list' ($page -eq 'Sidebar' -and (Focus-Key) -eq 'SettingsNav') "page=$page focus=$(Focus-Key)"

            (Find-ById 'HideOnDeactivationSetting').SetFocus(); Start-Sleep -Milliseconds 200
            $was = Is-On 'HideOnDeactivationSetting'
            $m = Trace-Mark; Send-ToNoto @() 0x20
            $flipped = (Is-On 'HideOnDeactivationSetting') -ne $was
            Add-Result $run '2  Space toggles the focused switch, stored and applied' ($flipped -and (Stored 'workspace.hide-on-deactivation') -eq "$(-not $was)" -and (Wait-Trace $m 'Noto\.Settings applied key=workspace\.hide-on-deactivation')) "stored=$(Stored 'workspace.hide-on-deactivation'); trace: $(Trace-Since $m)"
            Send-ToNoto @() 0x20   # back

            Focus-Setting 'ThemeSetting'
            $m = Trace-Mark
            Send-ToNoto @() 0x25; Send-ToNoto @() 0x25   # Left, Left: Windows, Dark, Light
            Add-Result $run '2  Left in Mode chooses the segment before, and the theme changes with it' ((Combo-Value 'ThemeSetting') -eq 'Light' -and (Stored 'appearance.theme') -eq 'Light' -and (Wait-Trace $m 'theme=Light actual=Light')) "value=$(Combo-Value 'ThemeSetting'); trace: $(Trace-Since $m)"
            Choose 'ThemeSetting' 'Use Windows setting'
            (Find-ById 'HideOnDeactivationSetting').SetFocus(); Start-Sleep -Milliseconds 200
            Send-ToNoto @() 0x1B
            Add-Result $run '2  Escape closes the window by keyboard' ((Until { (Settings-Hwnd) -eq [IntPtr]::Zero }) -and (Visible-Id 'FolderList')) ''
        }

        # ------------------------------------------------ 3 theme
        if (Want 3) {
            Noto-Front '3'
            Open-Settings-ByButton
            foreach ($t in @(@{ Name = 'Dark'; Item = 'Dark'; Actual = 'Dark' }, @{ Name = 'Light'; Item = 'Light'; Actual = 'Light' }, @{ Name = 'System'; Item = 'Use Windows setting'; Actual = (Windows-AppTheme) })) {
                $m = Trace-Mark; Choose 'ThemeSetting' $t.Item
                $applied = Wait-Trace $m "Noto\.Settings theme=$($t.Name) actual=$($t.Actual)"
                $shot = Screenshot "theme-$($t.Name)"
                $shotSettings = Screenshot "theme-$($t.Name)-settings" (Settings-Hwnd)
                Add-Result $run "3  theme $($t.Name): applied at once (ActualTheme $($t.Actual)), stored by name" ($applied -and (Stored 'appearance.theme') -eq $t.Name) "stored=$(Stored 'appearance.theme') screenshot=$shot settings window=$shotSettings; trace: $(Trace-Since $m)"
            }
        }

        # ------------------------------------------------ 4 side
        if (Want 4) {
            Noto-Front '4'
            if (-not (Visible-Id 'SettingsRoot')) { Open-Settings-ByButton }
            $m = Trace-Mark; Choose 'SideSetting' 'Left'
            $left = Until { Test-DockedAt (Ev) 'Left' }
            Add-Result $run '4  Left re-docks the shown drawer at once' ($left -and (Stored 'workspace.edge') -eq 'Left' -and (Wait-Trace $m 'Noto\.Workspace edge=Left redocked=True')) "frame=$((Ev).Frame) work=$((Ev).Work); trace: $(Trace-Since $m)"
            $m = Trace-Mark; Choose 'SideSetting' 'Right'
            Add-Result $run '4  Right re-docks it back' ((Until { Test-DockedAt (Ev) 'Right' }) -and (Stored 'workspace.edge') -eq 'Right') "frame=$((Ev).Frame); trace: $(Trace-Since $m)"
        }

        # ------------------------------------------------ 5 Escape key
        if (Want 5) {
            # The stored Escape behaviour is the drawer's (#386, ADR-007): Escape in the Settings window closes it in every
            # mode and never touches the drawer; on the drawer's folder list the stored behaviour applies as before.
            function Escape-Evidence {
                $focused = $AE::FocusedElement
                "settings open=$((Settings-Hwnd) -ne [IntPtr]::Zero) drawer shown=$((Ev).WsVisible) focus=$(if ($focused) { "$($focused.Current.AutomationId) $($focused.Current.ClassName) $($focused.Current.Name)" })"
            }
            Noto-Front '5'
            if (-not (Visible-Id 'SettingsRoot')) { Open-Settings-ByButton }
            Choose 'EscapeSetting' 'Do nothing'
            (Find-ById 'HotkeyEnabledSetting').SetFocus(); Start-Sleep -Milliseconds 200
            Send-ToNoto @() 0x1B
            Add-Result $run '5  Do nothing: Escape still closes the Settings window, and the drawer stays shown' ((Until { (Settings-Hwnd) -eq [IntPtr]::Zero }) -and (Ev).WsVisible -and (Stored 'workspace.escape') -eq 'None') (Escape-Evidence)
            Noto-Front '5 drawer'
            To-FolderList; (Items 'FolderList')[0].SetFocus(); Start-Sleep -Milliseconds 200
            Send-ToNoto @() 0x1B
            Add-Result $run '5  Do nothing: Escape on the drawer''s folder list does nothing' ((Ev).WsVisible -and (Visible-Id 'FolderList')) ''

            Open-Settings-ByButton; Choose 'EscapeSetting' 'Hide Noto'
            (Find-ById 'HotkeyEnabledSetting').SetFocus(); Start-Sleep -Milliseconds 200
            Send-ToNoto @() 0x1B
            Add-Result $run '5  Hide Noto: Escape in the Settings window closes only it; the drawer is not hidden' ((Until { (Settings-Hwnd) -eq [IntPtr]::Zero }) -and (Ev).WsVisible) (Escape-Evidence)
            Noto-Front '5 drawer'
            To-FolderList; (Items 'FolderList')[0].SetFocus(); Start-Sleep -Milliseconds 200
            Send-ToNoto @() 0x1B
            Add-Result $run '5  Hide Noto: Escape on the drawer hides the workspace' (Until { -not (Ev).WsVisible }) ''
            Noto-Front '5 re-show'

            Open-Settings-ByButton; Choose 'EscapeSetting' 'Go back only'
            Close-Settings
            Noto-Front '5 drawer'
            To-FolderList; (Items 'FolderList')[0].SetFocus(); Start-Sleep -Milliseconds 200
            Send-ToNoto @() 0x1B
            Add-Result $run '5  Go back only: Escape at the drawer''s folder list does nothing' ((Ev).WsVisible -and (Visible-Id 'FolderList')) ''

            Open-Settings-ByButton; Choose 'EscapeSetting' 'Go back, then hide'
            Add-Result $run '5  the default is restored' ((Stored 'workspace.escape') -eq 'LeaveFolderOrHide') ''
            Close-Settings
        }

        # ------------------------------------------------ 6 hide when I click elsewhere
        if (Want 6) {
            Noto-Front '6'
            if (-not (Visible-Id 'SettingsRoot')) { Open-Settings-ByButton }
            Set-Toggle 'HideOnDeactivationSetting' $false
            $null = Set-ForegroundByKeyboard $target
            Start-Sleep -Milliseconds 800
            Add-Result $run '6  off: activating another app leaves Noto shown' ((Ev).WsVisible -and (Stored 'workspace.hide-on-deactivation') -eq 'False') "$((Ev).WsVisible)"
            Noto-Front '6 front'
            Set-Toggle 'HideOnDeactivationSetting' $true
            $null = Set-ForegroundByKeyboard $target
            Add-Result $run '6  on: activating another app hides Noto' ((Until { -not (Ev).WsVisible }) -and (Stored 'workspace.hide-on-deactivation') -eq 'True') ''
            Noto-Front '6 re-show'
        }

        # ------------------------------------------------ 7 single click
        if (Want 7) {
            Noto-Front '7'
            if (-not (Visible-Id 'SettingsRoot')) { Open-Settings-ByButton }
            Set-Toggle 'SingleClickSetting' $true
            Close-Settings
            $xy = Centre (Items 'FolderList')[0]; Click-At $xy[0] $xy[1]
            $entered = Until { Visible-Id 'NoteList' }
            $xy = Centre (Items 'NoteList')[0]; Click-At $xy[0] $xy[1]
            $opened = Until { Visible-Id 'NoteEditor' }
            # On is the default since #415: nothing is stored until the user chooses.
            Add-Result $run '7  on, the default: one click enters a folder; one click on a card edits it (as with the setting off)' ($entered -and $opened -and (Stored 'workspace.single-click-open') -ne 'False') "entered=$entered opened=$opened"
            To-FolderList
            $xy = Centre (Items 'FolderList')[0]; Click-At $xy[0] $xy[1] -Double
            $entered = Until { Visible-Id 'NoteList' }; $editing = Visible-Id 'NoteEditor'
            Add-Result $run '7  on: a double click enters the folder and opens no note it was not aimed at' ($entered -and -not $editing) "entered=$entered editing=$editing"

            To-FolderList; Open-Settings-ByButton; Set-Toggle 'SingleClickSetting' $false; Close-Settings
            $xy = Centre (Items 'FolderList')[0]; Click-At $xy[0] $xy[1]
            $stayed = -not (Until { Visible-Id 'NoteList' } 1)
            Click-At $xy[0] $xy[1] -Double
            Add-Result $run '7  off: one click only selects, a double click enters' ($stayed -and (Until { Visible-Id 'NoteList' }) -and (Stored 'workspace.single-click-open') -eq 'False') "stayed=$stayed"
            To-FolderList
        }

        # ------------------------------------------------ 8 shortcut
        if (Want 8) {
            Noto-Front '8'
            Open-Settings-ByButton
            $m = Trace-Mark; Set-Toggle 'HotkeyEnabledSetting' $false
            Add-Result $run '8  off: the chord is released' ((Wait-Trace $m 'Noto\.Hotkey enabled=False registered=False') -and (Test-ChordFree) -and (Stored 'activation.hotkey.enabled') -eq 'False') "trace: $(Trace-Since $m)"
            $m = Trace-Mark; Set-Toggle 'HotkeyEnabledSetting' $true
            Add-Result $run '8  on: the chord is held again' ((Wait-Trace $m 'Noto\.Hotkey enabled=True registered=True') -and -not (Test-ChordFree) -and -not (Visible-Id 'HotkeyMessage')) "trace: $(Trace-Since $m)"

            Set-Toggle 'HotkeyEnabledSetting' $false
            $holder = Start-HotkeyHolder $run
            try {
                $m = Trace-Mark; Set-Toggle 'HotkeyEnabledSetting' $true
                $message = if (Until { Show-Id 'HotkeyMessage' }) { (Element 'HotkeyMessage').Current.Name } else { '' }
                Add-Result $run '8  held by another process: refused, announced, the choice kept' ((Wait-Trace $m 'Noto\.Hotkey enabled=True registered=False') -and $message -match 'in use by another app' -and (Stored 'activation.hotkey.enabled') -eq 'True') "message='$message'; trace: $(Trace-Since $m)"
            }
            finally { $null = Stop-HotkeyHolder $holder }
            $m = Trace-Mark; Set-Toggle 'HotkeyEnabledSetting' $false; Set-Toggle 'HotkeyEnabledSetting' $true
            Add-Result $run '8  freed: off and on registers it, the message gone' ((Wait-Trace $m 'Noto\.Hotkey enabled=True registered=True') -and -not (Visible-Id 'HotkeyMessage')) "trace: $(Trace-Since $m)"
        }

        # ------------------------------------------------ 9 Start with Windows
        if (Want 9) {
            Noto-Front '9'
            if (-not (Visible-Id 'SettingsRoot')) { Open-Settings-ByButton }
            $expected = Login-Expected
            Add-Result $run '9  Start with Windows shows Windows'' own registration' ((Is-On 'LaunchAtLoginSetting') -eq ($expected -eq 'On') -and (Is-Enabled 'LaunchAtLoginSetting') -eq ($expected -ne 'WindowsDisabled')) "windows=$expected on=$(Is-On 'LaunchAtLoginSetting') enabled=$(Is-Enabled 'LaunchAtLoginSetting')"

            if ($RealRegistry) {
                $runBefore = Registry-Snapshot $RunPath; $approvedBefore = Registry-Snapshot $ApprovedPath
                if ($runBefore.Contains('Noto')) { throw 'a Run\Noto value already exists; refusing to touch it' }
                try {
                    $m = Trace-Mark; Set-Toggle 'LaunchAtLoginSetting' $true
                    $written = Wait-Trace $m 'Noto\.Login before=Off after=On source=settings' 10
                    $value = (Registry-Snapshot $RunPath)['Noto']
                    if ($written -and -not $value) { Add-Invalid $run '9  Noto wrote Run\Noto but this process cannot see it: HKCU is virtualized here (run through Invoke-InShell)' }
                    Add-Result $run '9  on writes exactly "<this exe>" --login' ($written -and $value -eq "String|`"$NotoExe`" --login") "value=$value; trace: $(Trace-Since $m)"
                    $m = Trace-Mark; Set-Toggle 'LaunchAtLoginSetting' $false
                    Add-Result $run '9  off removes it' ((Wait-Trace $m 'Noto\.Login before=On after=Off source=settings' 10) -and -not (Registry-Snapshot $RunPath).Contains('Noto')) "trace: $(Trace-Since $m)"
                    Add-Result $run '9  Startup apps byte-identical throughout (Noto never writes it)' (Same $approvedBefore (Registry-Snapshot $ApprovedPath)) ''
                }
                finally {
                    $k = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey($RunPath, $true)
                    try { if (-not $runBefore.Contains('Noto')) { $k.DeleteValue('Noto', $false) } } finally { $k.Dispose() }
                    Add-Result $run '9  restored: Run and StartupApproved identical to the snapshot' ((Same $runBefore (Registry-Snapshot $RunPath)) -and (Same $approvedBefore (Registry-Snapshot $ApprovedPath))) ''
                }
            }
        }

        # ------------------------------------------------ 10 data folder
        if (Want 10) {
            Noto-Front '10'
            if (-not (Visible-Id 'SettingsRoot')) { Open-Settings-ByButton }
            $uri = ([Uri]::new($data)).AbsoluteUri.TrimEnd('/')
            $existing = Explorer-Windows $uri
            (Find-ById 'RevealDataFolderButton').GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
            $opened = Until { (Explorer-Windows $uri) -gt $existing } 15
            Add-Result $run '10 Open in Explorer opens the isolated data root' $opened "uri=$uri"
            $null = Explorer-Windows $uri -Close
            Start-Sleep -Milliseconds 800
            # Explorer was automated from another process, so this one can still launch through the shell (case 11 restarts).
            $launch = try { [bool][NotoVal.ShellLaunch]::DesktopViewDispatch() } catch { $false }
            Add-Result $run '10 the shell launch path still works after Explorer was automated' $launch ''
            Noto-Front '10 back'
        }

        # ------------------------------------------------ 11 restart
        if (Want 11) {
            Noto-Front '11'
            if (-not (Visible-Id 'SettingsRoot')) { Open-Settings-ByButton }
            Choose 'ThemeSetting' 'Dark'; Choose 'SideSetting' 'Left'; Choose 'EscapeSetting' 'Go back only'
            Set-Toggle 'SingleClickSetting' $true; Set-Toggle 'HideOnDeactivationSetting' $false; Set-Toggle 'HotkeyEnabledSetting' $false
            Restart-Noto
            $mark = 0
            $docked = Until { Test-DockedAt (Ev) 'Left' }
            $themed = (Trace-Since $mark) -match 'Noto\.Settings theme=Dark actual=Dark'
            $free = Test-ChordFree
            Add-Result $run '11 after a restart: docked Left, Dark from the first frame, the chord not held' ($docked -and $themed -and $free) "frame=$((Ev).Frame) trace: $(Trace-Since $mark)"
            # Read through UI Automation, which needs no foreground: the chord is off, so it cannot bring Noto forward.
            Open-Settings-ByButton
            Add-Result $run '11 Settings shows every stored value' ((Combo-Value 'ThemeSetting') -eq 'Dark' -and (Combo-Value 'SideSetting') -eq 'Left' -and (Combo-Value 'EscapeSetting') -eq 'Go back only' -and (Is-On 'SingleClickSetting') -and -not (Is-On 'HideOnDeactivationSetting') -and -not (Is-On 'HotkeyEnabledSetting')) ''
            Choose 'ThemeSetting' 'Use Windows setting'; Choose 'SideSetting' 'Right'; Choose 'EscapeSetting' 'Go back, then hide'
            Set-Toggle 'SingleClickSetting' $false; Set-Toggle 'HideOnDeactivationSetting' $true; Set-Toggle 'HotkeyEnabledSetting' $true
        }

        # ------------------------------------------------ 12 corrupt rows
        if (Want 12) {
            if (-not (Stop-Noto $script:noto)) { throw 'Noto did not exit cleanly' }
            Set-NotoSetting $run -Exe $NotoExe -DataRoot $data -Key 'appearance.theme' -Value 'Purple'
            Set-NotoSetting $run -Exe $NotoExe -DataRoot $data -Key 'workspace.single-click-open' -Value 'perhaps'
            $script:noto = Start-Noto $run -Exe $NotoExe -DataRoot $data
            $themed = Until { (Trace-Since 0) -match 'Noto\.Settings theme=System' }
            Noto-Front '12'
            Open-Settings-ByKeys
            Add-Result $run '12 unreadable rows read as their defaults and are left as they were' ($themed -and (Combo-Value 'ThemeSetting') -eq 'Use Windows setting' -and (Is-On 'SingleClickSetting') -and (Stored 'appearance.theme') -eq 'Purple' -and (Stored 'workspace.single-click-open') -eq 'perhaps') "theme=$(Combo-Value 'ThemeSetting') stored=$(Stored 'appearance.theme')"
            Choose 'ThemeSetting' 'Light'; Choose 'ThemeSetting' 'Use Windows setting'
            Set-Toggle 'SingleClickSetting' $false
            Add-Result $run '12 choosing a value replaces the unreadable row' ((Stored 'appearance.theme') -eq 'System' -and (Stored 'workspace.single-click-open') -eq 'False') ''
        }

        # ------------------------------------------------ 14 rebinding
        if (Want 14) {
            if (-not (Chord-Free $VkNew) -or -not (Chord-Free $VkHeld) -or -not (Chord-Free $VkFree)) { Add-Invalid $run '14 Ctrl+Alt+Win+F9, F10 or F11 is already held on this machine'; return }
            Noto-Front '14'
            $observed = Trace-Mark   # every recording below installs the keyboard observation once and removes it once
            Add-Result $run '14 the current chord works' ((Shown-By $VkSpace '14 current') -and -not (Chord-Free $VkSpace)) ''

            Open-Settings-ByButton
            $m = Trace-Mark; Recorder-Start
            # The press goes while the Settings window is in front: it is Noto in front (#386), so the chord is ignored and the drawer is not hidden (F17).
            Send-ActivationChord -AllowedForeground (Settings-Hwnd)
            $ignored = (Wait-Trace $m 'Noto\.Hotkey pressed ignored=recording') -and (Ev).WsVisible -and (Fg) -eq (Settings-Hwnd) -and (Recorder-Status) -match '^Recording'
            Add-Result $run '14 recording suspends the current chord: a press with Settings in front is ignored, the drawer stays shown, Settings stays' ($ignored -and (Trace-Since $m) -match 'Noto\.Hotkey suspended=True') "status='$(Recorder-Status)'; trace: $(Trace-Since $m)"

            Send-ToNoto @($VK.CTRL, $VK.ALT, $VK.LWIN) $VkNew
            $rebound = Wait-Trace $m 'Noto\.Hotkey rebind outcome=Rebound .*to=Ctrl\+Alt\+Win\+F9 registered=True'
            Add-Result $run '14 a new chord registers, the old is released, the new is stored and shown' ($rebound -and (Stored 'activation.hotkey.binding') -eq 'Ctrl+Alt+Win+F9' -and -not (Chord-Free $VkNew) -and (Chord-Free $VkSpace) -and (Recorder-Status) -match 'now Ctrl\+Alt\+Win\+F9' -and (Trace-Since $m) -match 'suspended=False') "status='$(Recorder-Status)'; trace: $(Trace-Since $m)"
            Add-Result $run '14 the new chord shows Noto' (Shown-By $VkNew '14 new') ''

            $holder = Start-ChordHolder $VkHeld
            try {
                $m = Trace-Mark; Recorder-Start
                Send-ToNoto @($VK.CTRL, $VK.ALT, $VK.LWIN) $VkHeld
                $refused = Wait-Trace $m 'Noto\.Hotkey rebind outcome=Refused refusal=Conflict .*registered=True'
                # The evidence is Noto's own: its rebind trace and its recorder, never the other process's press.
                Add-Result $run '14 a chord another process holds is refused and announced; nothing changes' ($refused -and (Recorder-Status) -match 'in use by another app' -and (Stored 'activation.hotkey.binding') -eq 'Ctrl+Alt+Win+F9' -and -not (Chord-Free $VkNew) -and -not (Chord-Free $VkHeld)) "status='$(Recorder-Status)'; trace: $(Trace-Since $m)"
                Add-Result $run '14 after the refusal the recorder is idle again' ((Recorder-Status) -notmatch '^Recording' -and (Trace-Since $m) -match 'suspended=False' -and (Trace-Since $m) -match 'recorder-keys removed') "status='$(Recorder-Status)'"
                Add-Result $run '14 after the refusal the current chord still works' (Shown-By $VkNew '14 after refusal') ''

                # The adversarial order: refused, then a different, free chord, while the other process still holds its own.
                Noto-Front '14 free'
                $m = Trace-Mark; Recorder-Start
                Send-ToNoto @($VK.CTRL, $VK.ALT, $VK.LWIN) $VkFree
                $rebound = Wait-Trace $m 'Noto\.Hotkey rebind outcome=Rebound .*to=Ctrl\+Alt\+Win\+F11 registered=True'
                Add-Result $run '14 after a refusal, a free chord records and registers; the old is released' ($rebound -and (Stored 'activation.hotkey.binding') -eq 'Ctrl+Alt+Win+F11' -and -not (Chord-Free $VkFree) -and (Chord-Free $VkNew) -and (Recorder-Status) -match 'now Ctrl\+Alt\+Win\+F11') "status='$(Recorder-Status)'; trace: $(Trace-Since $m)"
                Add-Result $run '14 the free chord shows Noto' (Shown-By $VkFree '14 free') ''
            }
            finally { $null = Stop-HotkeyHolder $holder }

            Noto-Front '14 cancel'
            $m = Trace-Mark; Recorder-Start
            Send-ToNoto @() 0x1B
            Add-Result $run '14 Escape cancels and gives the chord back' ((Recorder-Status) -match '^Cancelled' -and (Wait-Trace $m 'suspended=False') -and (Trace-Since $m) -match 'recorder-keys removed' -and (Shown-By $VkFree '14 after Escape')) "trace: $(Trace-Since $m)"

            Noto-Front '14 focus'
            $m = Trace-Mark; Recorder-Start
            $null = Set-ForegroundByKeyboard $target
            Add-Result $run '14 losing activation cancels and gives the chord back' ((Wait-Trace $m 'suspended=False') -and (Trace-Since $m) -match 'recorder-keys removed' -and (Shown-By $VkFree '14 after focus loss')) "trace: $(Trace-Since $m)"

            Noto-Front '14 close'
            $m = Trace-Mark; Recorder-Start
            Close-Settings
            Add-Result $run '14 closing the Settings window while recording cancels and gives the chord back' ((Wait-Trace $m 'Noto\.Settings closed') -and (Wait-Trace $m 'suspended=False') -and (Trace-Since $m) -match 'recorder-keys removed' -and (Shown-By $VkFree '14 after close')) "trace: $(Trace-Since $m)"

            # Six recordings in this process: each installed the observation once and removed it once, none left behind.
            $lines = @($log.Lines($noto.Pid) | Select-Object -Skip $observed)
            $installed = @($lines -match 'recorder-keys installed=True').Count; $removed = @($lines -match 'recorder-keys removed').Count
            Add-Result $run '14 every recording installed the keyboard observation once and removed it once' ($installed -eq 6 -and $removed -eq 6 -and @($lines -match 'recorder-keys installed=False').Count -eq 0 -and ($lines -match 'recorder-keys')[-1] -match 'removed') "installed=$installed removed=$removed"

            Restart-Noto
            Add-Result $run '14 a restart keeps the new binding' ((Stored 'activation.hotkey.binding') -eq 'Ctrl+Alt+Win+F11' -and -not (Chord-Free $VkFree) -and (Shown-By $VkFree '14 after restart')) ''

            $m = Trace-Mark; Recorder-Start
            Send-ToNoto @($VK.CTRL, $VK.ALT, $VK.LWIN) $VkSpace
            Add-Result $run '14 the default is restored through the recorder' ((Wait-Trace $m 'outcome=Rebound .*to=Ctrl\+Alt\+Win\+SPACE registered=True') -and -not (Chord-Free $VkSpace) -and (Chord-Free $VkFree) -and (Trace-Since $m) -match 'recorder-keys removed') "trace: $(Trace-Since $m)"
        }

        # ------------------------------------------------ 13 integrity
        $keys = @((Get-NotoSettings $run -Exe $NotoExe -DataRoot $data | ConvertFrom-Json -AsHashtable).Keys | Where-Object { $_ -notlike 'workspace.width::*' })
        Add-Result $run '13 the isolated database holds only declared setting keys' (@($keys | Where-Object { $_ -notin $Declared }).Count -eq 0) "keys=$($keys -join ',')"
        Add-Result $run 'teardown: Noto exited cleanly' (Stop-Noto $script:noto) ''
    }
}
finally {
    @($log.All()) | Set-Content (Join-Path $run.Root 'trace.txt')
    $log.Dispose()
}
exit $code
