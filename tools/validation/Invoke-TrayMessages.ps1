#Requires -Version 7.4
<#
.SYNOPSIS
  #16 slice 7: Noto's handling of the notification-area icon's messages (ADR-014), without reaching the icon.

.DESCRIPTION
  For a desktop where the icon cannot be reached, because another application replaces the taskbar and Invoke-Tray.ps1
  is INVALID. The harness posts to Noto's hidden "Noto tray" window the callback message Explorer would send
  (WM_APP + 1, packed as NOTIFYICON_VERSION_4: the anchor point in wParam, the event and the icon's id 1 in lParam).

  What it proves: what Noto does with those messages. What it does NOT prove: that the icon is there, that Windows shows
  it, or that Explorer delivers a click, a key or TaskbarCreated to Noto. It does not replace Invoke-Tray.ps1.

  To the tray window: PostMessage only, never SendMessage, and nothing is ever broadcast. (The open menu's rows are read
  from the menu's own window with MN_GETHMENU, which needs an answer: SendMessageTimeout.) Rows are chosen by real access
  keys, sent only while Noto owns the foreground and its menu is open. The desktop, the taskbar and the tray are never
  clicked.

  Foreground: Windows gives no foreground right to a message another process posted, so where Noto ends up in front is
  recorded in each check's detail and never judged. There are therefore no negative controls (the summary reads 0/0).
  A menu needs the foreground for its keys: the cases that open one leave Noto the last process to receive input (the
  shortcut, or keys in its editor), which lets it ask. If Windows still refuses, the case is INVALID, not a failure.

    1  the menu while Noto is shown in front: Show disabled, New note from clipboard, Settings and Quit enabled, none
       checked, the retired rows absent; Escape closes it and changes nothing
    2  the menu while hidden: Show enabled, the rest the same; Noto stays hidden; Escape changes nothing
    3  menu Show while hidden -> shown and docked
    4  menu Settings... while hidden -> the "Noto Settings" window opens, the drawer stays hidden
    5  the select message while hidden -> shown and docked, as a launch
    6  two select messages while hidden -> shown once, and still shown
    7  TaskbarCreated, posted to the tray window only -> the icon is added again once; the shown Noto is unchanged
    8  the notification-area switch turned off in Settings -> the icon is deleted, the tray window stays, and the
       shortcut still hides and shows Noto
    9  menu Quit with unsaved text -> saved; exit code 0; the process, tray window, mutex and pipe are gone
    10 menu Quit whose save fails, Noto minimized -> stays open and is shown with its text and notice; Quit again
       discards and exits with code 0

  Not here: Hide and Keep Noto open left the menu on 2026-12-15 (TrayCommand.Hide and KeepOpen are retired and ignored),
  so no message can ask for them; cases 1 and 2 check that they are absent. Saving before a hide, a hide whose save fails
  and the header's pin are Invoke-ShowHide.ps1's and Invoke-Drawer.ps1's.

.EXAMPLE
  pwsh -NoProfile -File tools/validation/Invoke-TrayMessages.ps1 -NotoExe <path>\Noto.exe
#>
param([Parameter(Mandatory)] [string] $NotoExe)
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'NotoValidation.psm1') -Force
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
if (-not ('NotoVal.Instance' -as [type])) { Add-Type -Path (Join-Path $PSScriptRoot 'helpers/single-instance.cs') }
$NotoExe = (Resolve-Path $NotoExe).Path

if (-not ('NotoVal.TrayMessages' -as [type])) {
    Add-Type -TypeDefinition @'
using System; using System.Runtime.InteropServices; using System.Text;
namespace NotoVal {
public static class TrayMessages {
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern uint RegisterWindowMessage(string s);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, IntPtr l, uint flags, uint ms, out IntPtr result);
    [DllImport("user32.dll")] static extern uint GetMenuState(IntPtr m, uint id, uint flags);
    public static string ClassOf(IntPtr h) { var s = new StringBuilder(256); GetClassName(h, s, 256); return s.ToString(); }
    /// The open menu's rows by command id (TrayCommand), as Invoke-Tray.ps1 reads them: E enabled, D disabled, C checked, - absent.
    public static string MenuRows(IntPtr menuWindow) {
        IntPtr h;
        if (SendMessageTimeout(menuWindow, 0x01E1, IntPtr.Zero, IntPtr.Zero, 2, 2000, out h) == IntPtr.Zero || h == IntPtr.Zero) return "no-menu";   // MN_GETHMENU
        string[] names = { "Show", "Hide", "KeepOpen", "Quit", "StartWithWindows", "Settings", "NoteFromClipboard" }; uint[] order = { 1, 7, 6, 4, 2, 3, 5 }; var sb = new StringBuilder();
        foreach (uint id in order) {
            uint s = GetMenuState(h, id, 0);
            string v = s == 0xFFFFFFFF ? "-" : (((s & 3) != 0) ? "D" : "E") + (((s & 8) != 0) ? "C" : "");
            sb.Append(names[id - 1]).Append('=').Append(v).Append(' ');
        }
        return sb.ToString().TrimEnd();
    }
}
}
'@
}

$run = New-ValidationRun 'tray-messages' -NotoExe $NotoExe
Write-Host "run $($run.Id)  exe $NotoExe"

$AE = [System.Windows.Automation.AutomationElement]
$Scope = [System.Windows.Automation.TreeScope]
$FolderId = '01J0000000000000000000F008'
$NoteId = '01J0000000000000000000N008'
$Original = 'original note text'
$OtherRows = 'NoteFromClipboard=E Settings=E Quit=E Hide=- KeepOpen=- StartWithWindows=-'

# src/Noto.Platform.Windows/TrayIcon.cs and NativeMethods.cs
$CallbackMessage = 0x8001   # WM_APP + 1
$IconId = 1
$NIN_SELECT = 0x0400
$WM_CONTEXTMENU = 0x007B
$TaskbarCreated = [NotoVal.TrayMessages]::RegisterWindowMessage('TaskbarCreated')

$script:noto = $null
$script:stale = $true   # the next case needs a Noto of its own

# ---------------------------------------------------------------- helpers

function Fg { [NotoVal.Win32]::GetForegroundWindow() }
function FgPid { $p = 0; [void][NotoVal.Win32]::GetWindowThreadProcessId((Fg), [ref]$p); [int]$p }
function Ev { Get-WindowEvidence $noto }
function Show-State($e) { "visible=$($e.WsVisible) minimized=$($e.Minimized) cloaked=$($e.Cloaked) frame=$($e.Frame); foreground (evidence only)=$($e.IsForeground) (pid $($e.ForegroundPid)) focus=$($e.KeyboardFocus)" }
function Is-Shown($e) { $e.WsVisible -and -not $e.Minimized -and $e.Cloaked -eq 0 -and (Test-DockedAt $e 'Right') }
function Until([scriptblock] $Condition, [int] $Seconds = 5) {
    $deadline = (Get-Date).AddSeconds($Seconds)
    while ((Get-Date) -lt $deadline) { if (& $Condition) { return $true }; Start-Sleep -Milliseconds 50 }
    [bool](& $Condition)
}
function Trace-Mark { @($log.Lines($noto.Pid)).Count }
function Trace-Since([int] $Mark) { @($log.Lines($noto.Pid) | Select-Object -Skip $Mark) -join ' | ' }
function Alive { [bool](Get-Process -Id $noto.Pid -ErrorAction SilentlyContinue) }

function Tray-Window($Noto) { [NotoVal.Win32]::TopWindows([uint32]$Noto.Pid) | Where-Object { [NotoVal.Win32]::Text($_) -eq 'Noto tray' } | Select-Object -First 1 }
function Post-Tray([uint32] $Message, [IntPtr] $W = [IntPtr]::Zero, [IntPtr] $L = [IntPtr]::Zero) {
    if (-not [NotoVal.Win32]::PostMessage($noto.Tray, $Message, $W, $L)) { throw 'Noto''s tray window did not take a posted message' }
}
function Post-Callback([int] $IconEvent) {
    <# What Explorer sends for a version 4 icon: the anchor in wParam (x low, y high), the event low and the icon's id high in lParam. #>
    $e = Ev
    $x = [int](($e.WorkLeft + $e.WorkRight) / 2); $y = [int]($e.WorkBottom - 40)
    $w = [int64]($x -band 0xFFFF) -bor ([int64]($y -band 0xFFFF) -shl 16)
    Post-Tray $CallbackMessage ([IntPtr]$w) ([IntPtr]([int64]$IconEvent -bor ([int64]$IconId -shl 16)))
}

function Menu-Window {
    <# Noto's own open popup menu, never another application's; $null when there is none. #>
    [NotoVal.Win32]::TopWindows([uint32]$noto.Pid) | Where-Object { [NotoVal.Win32]::IsWindowVisible($_) -and [NotoVal.TrayMessages]::ClassOf($_) -eq '#32768' } | Select-Object -First 1
}
function Cancel-Menu {
    <# Ends an open menu without a key: WM_CANCELMODE posted to its owner, the tray window. #>
    if (-not (Menu-Window)) { return }
    Post-Tray 0x001F
    if (-not (Until { -not (Menu-Window) } 3)) { throw 'Noto''s menu did not close on WM_CANCELMODE' }
}
function Open-Menu {
    <# Asks for the menu and returns its rows, with Noto in front so keys reach it. Throws INVALID when Windows refused Noto the foreground. #>
    if (Menu-Window) { throw 'Noto''s menu was already open' }
    Post-Callback $WM_CONTEXTMENU
    $owned = $false; $deadline = (Get-Date).AddSeconds(3)
    while ((Get-Date) -lt $deadline) {
        $front = (FgPid) -eq $noto.Pid; $owned = $owned -or $front
        if ($front -and (Menu-Window)) { return [NotoVal.TrayMessages]::MenuRows((Menu-Window)) }
        Start-Sleep -Milliseconds 30
    }
    $why = "in front: pid $(FgPid) '$([NotoVal.Win32]::Text((Fg)))'"
    if (Menu-Window) { Cancel-Menu; throw "INVALID: the menu opened, but Windows did not give Noto the foreground its keys need ($why)" }
    if (-not $owned) { throw "INVALID: no menu was seen, and Noto never had the foreground a popup menu needs ($why)" }
    throw "the menu did not open ($why)"
}
function Send-MenuKey([int] $Key) {
    if ((FgPid) -ne $noto.Pid -or -not (Menu-Window)) { throw 'refusing keys: Noto''s menu is not open in front' }
    [NotoVal.Win32]::Keys(@([NotoVal.Win32]::Vk($Key, $false), [NotoVal.Win32]::Vk($Key, $true)))
    if (-not (Until { -not (Menu-Window) } 3)) { throw "Noto's menu did not close on key 0x$('{0:X2}' -f $Key)" }
}
function Choose([char] $Letter) { Send-MenuKey ([int]$Letter) }   # the rows' access keys: S, C, E, Q

function Noto-Front {
    if ((Fg) -eq $noto.Hwnd) { return }
    $null = Set-ForegroundByKeyboard $target
    Send-ActivationChord -AllowedForeground $target.Hwnd
    if (-not (Until { (Fg) -eq $noto.Hwnd })) { throw 'the shortcut did not bring Noto forward' }
}
function Hide-Noto {
    <# By the shortcut, so Noto is the last process to have received input. #>
    Noto-Front; Send-ActivationChord -AllowedForeground $noto.Hwnd
    if (-not (Until { -not (Ev).WsVisible })) { throw 'the shortcut did not hide Noto' }
}

function Element([string] $Id) {
    <# Under the drawer's window, else under the Settings window when it is open. #>
    $cond = [System.Windows.Automation.PropertyCondition]::new($AE::AutomationIdProperty, $Id)
    $found = $AE::FromHandle($noto.Hwnd).FindFirst($Scope::Descendants, $cond)
    if (-not $found) { $s = Get-NotoSettingsHwnd $noto; if ($s -ne [IntPtr]::Zero) { $found = $AE::FromHandle($s).FindFirst($Scope::Descendants, $cond) } }
    $found
}
function Find-ById([string] $Id, [int] $Seconds = 8) {
    $deadline = (Get-Date).AddSeconds($Seconds)
    while ((Get-Date) -lt $deadline) { $found = Element $Id; if ($found) { return $found }; Start-Sleep -Milliseconds 100 }
    throw "no element '$Id' within ${Seconds}s"
}
function First-Item([string] $ListId) {
    $list = Find-ById $ListId; $deadline = (Get-Date).AddSeconds(8)
    $cond = [System.Windows.Automation.PropertyCondition]::new($AE::ControlTypeProperty, [System.Windows.Automation.ControlType]::ListItem)
    while ((Get-Date) -lt $deadline) { $i = $list.FindFirst($Scope::Descendants, $cond); if ($i) { return $i }; Start-Sleep -Milliseconds 100 }
    throw "list '$ListId' has no item"
}
function Select-AndFocus($Item) { $Item.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select(); $Item.SetFocus(); Start-Sleep -Milliseconds 300 }
function Send-ToNoto([int[]] $Mods, [int] $Key) {
    if ((Fg) -ne $noto.Hwnd) { throw 'refusing keys: Noto is not the foreground window' }
    [NotoVal.Win32]::Keys(@(@($Mods | ForEach-Object { [NotoVal.Win32]::Vk($_, $false) }) + @([NotoVal.Win32]::Vk($Key, $false), [NotoVal.Win32]::Vk($Key, $true)) + @($Mods | ForEach-Object { [NotoVal.Win32]::Vk($_, $true) })))
    Start-Sleep -Milliseconds 700
}
function Open-Editor {
    <# From the folder list, as a fresh start shows it. #>
    Noto-Front
    Select-AndFocus (First-Item 'FolderList'); Send-ToNoto @(0x11) 0x28
    Select-AndFocus (First-Item 'NoteList'); Send-ToNoto @() 0x0D
    $null = Find-ById 'NoteEditor'
}
function Editor-Value { (Find-ById 'NoteEditor').GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern) }
function Notice { try { (Find-ById 'NoteNoticeText' 2).Current.Name } catch { '' } }
function Close-Settings {
    $h = Get-NotoSettingsHwnd $noto
    if ($h -eq [IntPtr]::Zero) { return }
    [void][NotoVal.Win32]::PostMessage($h, 0x0010, [IntPtr]::Zero, [IntPtr]::Zero)
    if (-not (Until { (Get-NotoSettingsHwnd $noto) -eq [IntPtr]::Zero })) { throw 'closing did not remove the Settings window' }
}

function Row([string] $Column) { Get-NotoScalar $run -Exe $NotoExe -DataRoot $data -Sql "SELECT $Column FROM Notes WHERE Id = `$n" -Parameters @{ '$n' = $NoteId } }
function Bin-Note { $null = Invoke-NotoSql $run -Exe $NotoExe -DataRoot $data -Sql "UPDATE Notes SET DeletedAt = `$t WHERE Id = `$n" -Parameters @{ '$t' = [DateTimeOffset]::UtcNow.ToString('O'); '$n' = $NoteId } }
function Restore-Note { $null = Invoke-NotoSql $run -Exe $NotoExe -DataRoot $data -Sql "UPDATE Notes SET DeletedAt = NULL, Content = `$c WHERE Id = `$n" -Parameters @{ '$c' = $Original; '$n' = $NoteId } }

function Start-Fresh([bool] $HideOnDeactivation) {
    if ($script:noto) { $null = Stop-Noto $script:noto }
    Set-NotoSetting $run -Exe $NotoExe -DataRoot $data -Key 'workspace.hide-on-deactivation' -Value "$HideOnDeactivation"
    Set-NotoSetting $run -Exe $NotoExe -DataRoot $data -Key 'activation.tray-icon.enabled' -Value 'True'
    $script:noto = Start-Noto $run -Exe $NotoExe -DataRoot $data
    $script:noto | Add-Member -NotePropertyName Tray -NotePropertyValue (Tray-Window $script:noto) -Force
    if (-not $script:noto.Tray) { throw 'Noto has no "Noto tray" window' }
    $script:stale = $false
}

function Invoke-Case {
    <#
      One case. A throw is recorded and the run goes on: INVALID when the method could not do its part (a refused key or
      click, the foreground), otherwise a failure. After either, or with -Fresh, the next Noto is a new one.
    #>
    param([string] $Name, [scriptblock] $Steps, [switch] $Fresh, [bool] $HideOnDeactivation = $true)
    $failed = @($run.Results | Where-Object { -not $_.Pass }).Count; $invalid = $run.Invalid.Count
    try {
        if ($Fresh -or $script:stale -or -not (Alive)) { Start-Fresh $HideOnDeactivation }
        & $Steps
    }
    catch {
        $why = "$($_.Exception.Message) (line $($_.InvocationInfo.ScriptLineNumber))"
        if ($why -match '^(INVALID: |refusing |the target |the foreground |typed token )') { Add-Invalid $run "$Name - $($why -replace '^INVALID: ', '')" }
        else { Add-Result $run "$Name - the case ran to its end" $false $why }
    }
    finally {
        try { if ($script:noto -and (Alive)) { Cancel-Menu; Close-Settings } } catch { $script:stale = $true }
        if (@($run.Results | Where-Object { -not $_.Pass }).Count -ne $failed -or $run.Invalid.Count -ne $invalid) { $script:stale = $true }
    }
}

function Test-Dismiss([string] $Case, [string] $Expected, [bool] $Shown) {
    <# The menu's rows, then Escape: the same window state, no command, no request that acted, the tray window not left in front. #>
    $before = Ev; $m = Trace-Mark
    $rows = Open-Menu; $open = Ev
    Add-Result $run "$Case the menu's rows and their state" ($rows -eq $Expected) "$rows (expected $Expected)"
    Add-Result $run "$Case ... opening it leaves Noto $(if ($Shown) { 'shown' } else { 'hidden' })" ($open.WsVisible -eq $Shown) (Show-State $open)
    Send-MenuKey 0x1B; Start-Sleep -Milliseconds 700
    $after = Ev; $t = Trace-Since $m
    $same = $after.WsVisible -eq $before.WsVisible -and $after.Minimized -eq $before.Minimized -and $after.Outer -eq $before.Outer
    Add-Result $run "$Case Escape closes the menu and changes nothing" ($same -and (Alive) -and (Fg) -ne $noto.Tray -and (Get-NotoSettingsHwnd $noto) -eq [IntPtr]::Zero -and $t -notmatch 'Noto\.Tray command=|pinned=|request=\w+ action=(?!None)') "$(Show-State $after); trace: $t"
}

# ---------------------------------------------------------------- run

$log = [NotoVal.DebugLog]::new()
try {
    $code = Invoke-IsolatedRun $run -Title '#16 slice 7: the tray''s messages (not the icon, not Explorer''s delivery)' -Body {
        Assert-ChordFree $run
        if (@(Get-Process -Name Noto -ErrorAction SilentlyContinue).Count) { throw 'a Noto process is already running; close it and rerun' }
        $script:data = Join-Path $run.Root 'root'; New-Item -ItemType Directory $data | Out-Null
        $first = Start-Noto $run -Exe $NotoExe -DataRoot $data
        if (-not (Stop-Noto $first)) { throw 'the seeding start did not exit cleanly' }
        $now = [DateTimeOffset]::UtcNow.ToString('O')
        $null = Invoke-NotoSql $run -Exe $NotoExe -DataRoot $data -Sql "INSERT INTO Folders (Id, Name, SortOrder, CreatedAt, UpdatedAt) VALUES (`$f, 'Validation', 1, `$t, `$t)" -Parameters @{ '$f' = $FolderId; '$t' = $now }
        $null = Invoke-NotoSql $run -Exe $NotoExe -DataRoot $data -Sql "INSERT INTO Notes (Id, FolderId, Content, SortOrder, CreatedAt, UpdatedAt) VALUES (`$n, `$f, `$c, 1, `$t, `$t)" -Parameters @{ '$n' = $NoteId; '$f' = $FolderId; '$c' = $Original; '$t' = $now }
        $script:target = Start-TargetApp $run
        $pipeName = [NotoVal.Instance]::PipeName($data)

        Invoke-Case '1  menu while shown' {
            Noto-Front
            Test-Dismiss '1  shown in front:' "Show=D $OtherRows" $true
        }

        Invoke-Case '2  menu while hidden' {
            Hide-Noto
            Test-Dismiss '2  hidden:' "Show=E $OtherRows" $false
        }

        Invoke-Case '3  menu Show' {
            Hide-Noto
            $m = Trace-Mark; $null = Open-Menu; Choose 'S'
            $null = Until { Is-Shown (Ev) }; Start-Sleep -Milliseconds 700
            $e = Ev; $t = Trace-Since $m
            Add-Result $run '3  menu Show while hidden -> shown and docked, by a launch' ((Is-Shown $e) -and $t -match 'Noto\.Tray command=Show' -and $t -match 'request=Launch action=Show') "$(Show-State $e); trace: $t"
        }

        Invoke-Case '4  menu Settings...' {
            Hide-Noto
            $m = Trace-Mark; $null = Open-Menu; Choose 'E'   # S&ettings...
            $open = Until { (Get-NotoSettingsHwnd $noto) -ne [IntPtr]::Zero }; Start-Sleep -Milliseconds 700
            $e = Ev; $t = Trace-Since $m
            Add-Result $run '4  menu Settings... while hidden -> "Noto Settings" opens, the drawer stays hidden' ($open -and -not $e.WsVisible -and $t -match 'Noto\.Tray command=Settings' -and $t -notmatch 'request=Launch') "settings open=$open; $(Show-State $e); trace: $t"
            Close-Settings; Start-Sleep -Milliseconds 500
            Add-Result $run '4  ... and stays hidden once Settings is closed' (-not (Ev).WsVisible) (Show-State (Ev))
        }

        Invoke-Case '5  select' {
            Hide-Noto; $null = Set-ForegroundByKeyboard $target
            $m = Trace-Mark; Post-Callback $NIN_SELECT
            $null = Until { Is-Shown (Ev) }; Start-Sleep -Milliseconds 700
            $e = Ev; $t = Trace-Since $m
            Add-Result $run '5  the select message while hidden -> shown and docked, by a launch' ((Is-Shown $e) -and $t -match 'request=Launch action=Show' -and $t -match 'Noto\.Tray invoked action=Show') "$(Show-State $e); trace: $t"
        }

        Invoke-Case '6  double select' {
            Hide-Noto; $null = Set-ForegroundByKeyboard $target
            $m = Trace-Mark; Post-Callback $NIN_SELECT; Post-Callback $NIN_SELECT
            $null = Until { @([regex]::Matches((Trace-Since $m), 'Noto\.Tray invoked')).Count -ge 2 }; Start-Sleep -Milliseconds 700
            $e = Ev; $t = Trace-Since $m
            $actions = @([regex]::Matches($t, 'Noto\.Tray invoked action=(\w+)') | ForEach-Object { $_.Groups[1].Value })
            # The second finds Noto in front (None), or shown behind when Windows refused it the foreground (Focus).
            Add-Result $run '6  two select messages while hidden -> the first shows Noto, the second does not show or hide it' ((Is-Shown $e) -and $actions.Count -eq 2 -and $actions[0] -eq 'Show' -and $actions[1] -in 'None', 'Focus') "actions=$($actions -join ','); $(Show-State $e); trace: $t"
        }

        Invoke-Case '7  TaskbarCreated' {
            Noto-Front
            $before = Ev; $m = Trace-Mark
            Post-Tray $TaskbarCreated
            $null = Until { (Trace-Since $m) -match 'Noto\.Tray readded' }; Start-Sleep -Milliseconds 700
            $e = Ev; $t = Trace-Since $m
            Add-Result $run '7  TaskbarCreated posted to the tray window -> Noto adds its icon again, once' (@([regex]::Matches($t, 'Noto\.Tray readded')).Count -eq 1) "whether Windows took it is recorded, not judged; trace: $t"
            Add-Result $run '7  ... Noto is still shown where it was, by the same process, with no request' ((Alive) -and (Is-Shown $e) -and $e.Outer -eq $before.Outer -and $t -notmatch 'request=') "$(Show-State $e)"
        }

        Invoke-Case '8  icon switched off' {
            Noto-Front
            $m = Trace-Mark
            (Find-ById 'SettingsButton').GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
            $page = (Find-ById 'SettingsNav').FindFirst($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::NameProperty, 'Sidebar'))
            if (-not $page) { throw 'Settings has no Sidebar page' }
            $page.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
            $toggle = (Find-ById 'NotificationIconSetting').GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern)
            if ($toggle.Current.ToggleState -ne 'On') { throw 'the notification-area switch was not on by default' }
            $toggle.Toggle(); $script:stale = $true   # whatever follows, the next case starts with the icon on
            $null = Until { (Trace-Since $m) -match 'Noto\.Tray icon shown=' }
            $state = $toggle.Current.ToggleState; $t = Trace-Since $m
            Close-Settings
            Add-Result $run '8  the switch turned off -> Noto deletes the icon; the tray window stays' ($state -eq 'Off' -and $t -match 'Noto\.Tray icon shown=False added=False' -and [NotoVal.Win32]::IsWindow($noto.Tray) -and (Alive)) "switch=$state; trace: $t"
            Hide-Noto; $null = Set-ForegroundByKeyboard $target
            Send-ActivationChord -AllowedForeground $target.Hwnd
            $shown = Until { Is-Shown (Ev) }
            Add-Result $run '8  ... the shortcut still hides and shows Noto' $shown (Show-State (Ev))
        }

        Invoke-Case '9  menu Quit' -Fresh {
            $proc = Get-Process -Id $noto.Pid; $null = $proc.Handle   # opened now, so ExitCode is readable after the exit
            $held = [NotoVal.Instance]::MutexExists($pipeName) -and [NotoVal.Instance]::PipeExists($pipeName)
            Open-Editor
            $text = "saved by quit $([guid]::NewGuid().ToString('N').Substring(0, 6))"
            $script:stale = $true
            (Editor-Value).SetValue($text)
            $null = Open-Menu
            $unsaved = (Row 'Content') -ne $text   # autosave writes after a second without a change
            Choose 'Q'
            $exited = $proc.WaitForExit(10000); $code = if ($exited) { $proc.ExitCode } else { 'still running' }
            $mutex = [NotoVal.Instance]::MutexExists($pipeName); $pipe = [NotoVal.Instance]::PipeExists($pipeName); $tray = [NotoVal.Win32]::IsWindow($noto.Tray)
            Add-Result $run '9  menu Quit -> exit code 0; the process, tray window, mutex and pipe are gone' ($held -and $exited -and $code -eq 0 -and -not $tray -and -not $mutex -and -not $pipe) "exit=$code tray window=$tray mutex=$mutex pipe=$pipe (both held before: $held); trace: $(Trace-Since 0)"
            Add-Result $run '9  ... the edited text is in the database' ((Row 'Content') -eq $text) "unsaved when Quit was chosen=$unsaved"
            if (-not $unsaved) { Add-Invalid $run '9  autosave wrote the text before Quit was chosen, so nothing shows that Quit saves it' }
        }

        try {
            Invoke-Case '10 menu Quit, save fails' -Fresh -HideOnDeactivation $false {
                $proc = Get-Process -Id $noto.Pid; $null = $proc.Handle
                Open-Editor
                $kept = Row 'Content'; $text = "cannot be saved by quit $([guid]::NewGuid().ToString('N').Substring(0, 6))"
                $script:stale = $true
                Bin-Note; (Editor-Value).SetValue($text)
                if (-not (Invoke-Minimize $noto)) { throw 'Noto did not minimize' }
                $m = Trace-Mark; $null = Open-Menu; Choose 'Q'
                $shown = Until { (Alive) -and (Is-Shown (Ev)) }; Start-Sleep -Milliseconds 700
                $t = Trace-Since $m; $alive = Alive
                $notice = if ($alive) { Notice } else { '' }; $value = if ($alive) { (Editor-Value).Current.Value } else { '' }
                Add-Result $run '10 menu Quit whose save fails -> Noto stays open and is shown again, with its notice' ($alive -and $shown -and $notice -match 'Close the window again' -and $t -match 'Noto\.Tray quit-cancelled' -and $t -notmatch 'shutting-down') "alive=$alive notice='$notice'; $(Show-State (Ev)); trace: $t"
                Add-Result $run '10 ... the text is still in the editor' ($value -eq $text) "editor='$value'"
                $null = Open-Menu; Choose 'Q'
                $exited = $proc.WaitForExit(10000); $code = if ($exited) { $proc.ExitCode } else { 'still running' }
                Add-Result $run '10 Quit again with the same text -> discards it and exits with code 0' ($exited -and $code -eq 0 -and (Row 'Content') -eq $kept) "exit=$code row unchanged=$((Row 'Content') -eq $kept)"
            }
        }
        finally { Restore-Note }
    }
}
finally {
    @($log.All()) | Set-Content (Join-Path $run.Root 'trace.txt')
    $log.Dispose()
}
exit $code
