#Requires -Version 7.4
<#
.SYNOPSIS
  The welcome (ADR-021) on a running build: shown only for a new workspace, walked by keyboard alone, finished,
  skipped, put away with Escape, opened again from Settings > About, and never shown again once it has ended; kept
  owed across a start that crashed; never shown for an existing workspace; captured in Light and Dark.

.DESCRIPTION
  Each case starts Noto on a data root of its own under the run's directory, so "new workspace" is literal. Keys reach
  Noto only while it is verifiably the foreground window, brought there by the activation hotkey; buttons are pressed
  by keys, except Skip in case 7, pressed through UI Automation as a pointer would. Where the welcome stands is read
  from the database itself (onboarding.welcome). High contrast is a system setting this script never changes: its
  guards are DesignSystemGuardTests' and WelcomeGuardTests'.

     1  a new workspace opens with the welcome: Step 1 of 4, its title and lines, focus on Next, no Back; owed (Due)
     2  keyboard only: Enter walks steps 2, 3 and 4, each with its title and progress; the last action is Get started
     3  Shift+Tab then Enter on Back goes back; on step 1 Back is gone and focus is on Next again
     4  Tab goes round the page's buttons in reading order, Skip then Next (no Back on step 1), and nothing behind the page
     5  the last step offers Start Noto with Windows, off, as Windows has it (never switched here: Invoke-Settings case 9
        is the registration's own check); Get started closes the welcome into the workspace's first folder, Notes, open and
        empty, focus on its New note button (#415); recorded Completed
     6  a completed welcome is not shown at the next start; one real click opens the folder, with nothing in Settings changed
     7  Settings > About > Show tour shows the drawer and opens the tour there at step 1, Settings stays open; Escape ends it,
        and makes no second folder
     8  Skip (a second new workspace) closes it, the folder made; recorded Skipped; two more starts never show it, and make none
     9  Escape (a third new workspace) closes it into the first folder; recorded Skipped
    10  a start killed with the welcome open (a fourth new workspace): the next start shows it again, still owed
    11  an existing workspace from a Noto without the welcome (no row) never shows it, and is given no folder: with one, and empty
    12  Light and Dark: every step captured for review; the column and its actions fit inside the floating card
    13  every start in the run ended cleanly (no crash)

.EXAMPLE
  pwsh -NoProfile -File tools/validation/Invoke-Welcome.ps1 -NotoExe <path>\Noto.exe
#>
param([Parameter(Mandatory)] [string] $NotoExe)
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'NotoValidation.psm1') -Force
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
Add-Type -AssemblyName System.Drawing
if (-not ('NotoVal.Instance' -as [type])) { Add-Type -Path (Join-Path $PSScriptRoot 'helpers/single-instance.cs') }
if (-not ('NotoVal.Capture' -as [type])) {
    Add-Type -TypeDefinition @'
using System; using System.Runtime.InteropServices;
namespace NotoVal {
    public static class Capture {
        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        // PW_RENDERFULLCONTENT (2): the composited content, which is what a WinUI window draws.
        [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint flags);
        [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr h);
    }
}
'@
}
$NotoExe = (Resolve-Path $NotoExe).Path

$run = New-ValidationRun 'welcome'
Write-Host "run $($run.Id)  exe $NotoExe"

$AE = [System.Windows.Automation.AutomationElement]
$Scope = [System.Windows.Automation.TreeScope]
$Invoke = [System.Windows.Automation.InvokePattern]::Pattern
$VK_TAB = 0x09; $VK_ENTER = 0x0D; $VK_ESC = 0x1B; $VK_SHIFT = 0x10; $VK_CTRL = 0x11; $VK_COMMA = 0xBC
$Titles = 'Welcome to Noto', 'Organize', 'Write', 'Your data'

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
function Find-ById([string] $Id, [int] $Seconds = 10) {
    $deadline = (Get-Date).AddSeconds($Seconds)
    while ((Get-Date) -lt $deadline) { $e = By-Id $Id; if ($e -and -not $e.Current.IsOffscreen) { return $e }; Start-Sleep -Milliseconds 200 }
    throw "no visible element '$Id' within ${Seconds}s"
}
function Shown([string] $Id) { $e = By-Id $Id; [bool]($e -and -not $e.Current.IsOffscreen) }
function Gone([string] $Id, [int] $Seconds = 5) {
    $deadline = (Get-Date).AddSeconds($Seconds)
    while ((Get-Date) -lt $deadline) { if (-not (Shown $Id)) { return $true }; Start-Sleep -Milliseconds 200 }
    $false
}
function Text-Of([string] $Id) { $e = By-Id $Id; if ($e) { $e.Current.Name } else { '' } }
function Focused { $f = $AE::FocusedElement; if ($f) { $f.Current.AutomationId } else { '' } }
function Send-ToNoto([int[]] $Mods, [int] $Key, [int] $Wait = 700) {
    $front = [NotoVal.Win32]::GetForegroundWindow()
    if ($front -ne $script:noto.Hwnd -and $front -ne (Settings-Hwnd)) { throw 'refusing to send keys: neither the drawer nor the Settings window is the foreground window' }
    $rev = [int[]]$Mods.Clone(); [array]::Reverse($rev)
    [NotoVal.Win32]::Keys(@(@($Mods | ForEach-Object { [NotoVal.Win32]::Vk($_, $false) }) + @([NotoVal.Win32]::Vk($Key, $false), [NotoVal.Win32]::Vk($Key, $true)) + @($rev | ForEach-Object { [NotoVal.Win32]::Vk($_, $true) })))
    Start-Sleep -Milliseconds $Wait
}
function Bring-Forward {
    for ($attempt = 1; $attempt -le 4; $attempt++) {
        $null = Set-ForegroundByKeyboard $script:target
        if ([NotoVal.Win32]::GetForegroundWindow() -eq $script:target.Hwnd) { Send-ActivationChord -AllowedForeground $script:target.Hwnd }
        if ([NotoVal.Win32]::GetForegroundWindow() -eq $script:noto.Hwnd) { Start-Sleep -Milliseconds 600; return }
        Start-Sleep -Milliseconds 1000
    }
    throw 'the hotkey did not bring Noto forward'
}
function Step { [pscustomobject]@{ Progress = Text-Of 'WelcomeProgressText'; Title = Text-Of 'WelcomeTitle'; Next = Text-Of 'WelcomeNextButton'; Back = Shown 'WelcomeBackButton'; Lines = Lines-Read } }
function Lines-Read {
    <# The step's lines as a screen reader finds them: the page's text that is not its progress, title, summary or a button's label. #>
    $known = @((Text-Of 'WelcomeProgressText'), (Text-Of 'WelcomeTitle'), (Text-Of 'WelcomeSummary'), 'Skip', 'Back', 'Next', 'Get started')
    @((By-Id 'WelcomeRoot').FindAll($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::ControlTypeProperty, [System.Windows.Automation.ControlType]::Text)) | Where-Object { -not $_.Current.IsOffscreen -and $_.Current.Name -notin $known }).Count
}
function State([string] $Data) { [string](Get-NotoScalar $run -Exe $NotoExe -DataRoot $Data -Sql "SELECT Value FROM Settings WHERE Key = 'onboarding.welcome'") }
function Click-At([int] $X, [int] $Y) {
    <# A real click, only where the root window under the point is Noto. #>
    $pt = New-Object NotoVal.Win32+POINT; $pt.X = $X; $pt.Y = $Y
    if ([NotoVal.Win32]::GetAncestor([NotoVal.Win32]::WindowFromPoint($pt), 2) -ne $script:noto.Hwnd) { throw "refusing to click at ($X,$Y): it is not Noto" }
    [void][NotoVal.Win32]::SetCursorPos($X, $Y); Start-Sleep -Milliseconds 150
    [NotoVal.Win32]::mouse_event(2, 0, 0, 0, [IntPtr]::Zero); [NotoVal.Win32]::mouse_event(4, 0, 0, 0, [IntPtr]::Zero)
}
function Folders-In([string] $Data) { [string](Get-NotoScalar $run -Exe $NotoExe -DataRoot $Data -Sql "SELECT group_concat(Name, ',') FROM Folders") }
function In-FirstFolder { (Gone 'WelcomeRoot') -and (Shown 'EmptyNewNoteButton') -and -not (Shown 'FolderNameInput') -and (Focused) -eq 'EmptyNewNoteButton' }
function New-Root([string] $Name) { $d = Join-Path $run.Root $Name; New-Item -ItemType Directory $d | Out-Null; $d }
function Start-On([string] $Data, [switch] $Keep) { $script:noto = Start-Noto $run -Exe $NotoExe -DataRoot $Data -KeepWelcome:$Keep; $script:noto }
function Stop-Clean { if (Stop-Noto $script:noto) { $script:clean++ } else { $script:unclean++ } }
function Shot([string] $Name, [IntPtr] $Hwnd = [IntPtr]::Zero) {
    if ($Hwnd -eq [IntPtr]::Zero) { $Hwnd = $script:noto.Hwnd }
    $r = New-Object NotoVal.Capture+RECT; [void][NotoVal.Capture]::GetWindowRect($Hwnd, [ref]$r)
    $bmp = New-Object System.Drawing.Bitmap ($r.R - $r.L), ($r.B - $r.T)
    $g = [System.Drawing.Graphics]::FromImage($bmp); $dc = $g.GetHdc()
    try { [void][NotoVal.Capture]::PrintWindow($Hwnd, $dc, 2) } finally { $g.ReleaseHdc($dc); $g.Dispose() }
    try { $bmp.Save((Join-Path $run.Root "$Name.png"), [System.Drawing.Imaging.ImageFormat]::Png) } finally { $bmp.Dispose() }
    "$Name.png"
}
function Fits {
    <#
      The parts of the welcome on screen that are not wholly inside the drawer's card: none, or their ids. Not docked,
      the card floats DrawerFloatInset (8 DIP) inside the window on every side (D10); outside it a part would be cut.
    #>
    $r = New-Object NotoVal.Capture+RECT; [void][NotoVal.Capture]::GetWindowRect($script:noto.Hwnd, [ref]$r)
    $inset = [int][Math]::Round(8 * [NotoVal.Capture]::GetDpiForWindow($script:noto.Hwnd) / 96.0)
    $r.L += $inset; $r.T += $inset; $r.R -= $inset; $r.B -= $inset
    $out = foreach ($id in 'WelcomeProgressText', 'WelcomeTitle', 'WelcomeSummary', 'WelcomeLines', 'WelcomeSkipButton', 'WelcomeBackButton', 'WelcomeNextButton') {
        $e = By-Id $id
        if (-not $e -or $e.Current.IsOffscreen) { continue }
        $b = $e.Current.BoundingRectangle
        if ($b.Width -le 0 -or $b.X -lt $r.L -or ($b.X + $b.Width) -gt $r.R -or $b.Y -lt $r.T -or ($b.Y + $b.Height) -gt $r.B) { "$id[$([int]$b.X),$([int]$b.Y) $([int]$b.Width)x$([int]$b.Height) in $($r.L),$($r.T)-$($r.R),$($r.B)]" }
    }
    if ($out) { $out -join ' ' } else { 'ok' }
}

$script:log = [NotoVal.DebugLog]::new()
$script:clean = 0; $script:unclean = 0
try {
exit (Invoke-IsolatedRun $run -Title 'Welcome (ADR-021)' -Body {
    Assert-ChordFree $run
    $script:target = Start-TargetApp $run

    # 1 - a new workspace
    $a = New-Root 'a'
    $null = Start-On $a -Keep
    Bring-Forward
    $s = Step; $focus = Focused
    Add-Result $run '1  a new workspace opens with the welcome: Step 1 of 4, its title and lines, focus on Next, no Back; owed' ((Shown 'WelcomeRoot') -and $s.Progress -eq 'Step 1 of 4' -and $s.Title -eq $Titles[0] -and $s.Next -eq 'Next' -and -not $s.Back -and $s.Lines -eq 3 -and $focus -eq 'WelcomeNextButton' -and (State $a) -eq 'Due' -and -not (Shown 'FolderList')) "progress='$($s.Progress)' title='$($s.Title)' lines=$($s.Lines) next='$($s.Next)' back=$($s.Back) focus='$focus' state='$(State $a)'"

    # 2 - Enter walks the steps
    $walk = @(for ($i = 1; $i -le 3; $i++) { Send-ToNoto @() $VK_ENTER; Step })
    $ok = $true
    for ($i = 0; $i -lt 3; $i++) { $ok = $ok -and $walk[$i].Progress -eq "Step $($i + 2) of 4" -and $walk[$i].Title -eq $Titles[$i + 1] -and $walk[$i].Back }
    Add-Result $run '2  keyboard only: Enter walks steps 2, 3 and 4; the last action is Get started' ($ok -and $walk[2].Next -eq 'Get started' -and $walk[1].Next -eq 'Next' -and (Focused) -eq 'WelcomeNextButton') (($walk | ForEach-Object { "$($_.Progress) '$($_.Title)' [$($_.Next)]" }) -join ' | ')

    # 3 - Back by keyboard, to the first step
    Send-ToNoto @($VK_SHIFT) $VK_TAB   # Skip is between Next and Back
    Send-ToNoto @($VK_SHIFT) $VK_TAB
    $onBack = Focused
    $back = @(for ($i = 1; $i -le 3; $i++) { Send-ToNoto @() $VK_ENTER; Step })
    $focus = Focused
    Add-Result $run '3  Shift+Tab, Enter on Back goes back; on step 1 Back is gone and focus is on Next' ($onBack -eq 'WelcomeBackButton' -and ((($back | ForEach-Object Title) -join '|') -eq (($Titles[2], $Titles[1], $Titles[0]) -join '|')) -and -not $back[2].Back -and $focus -eq 'WelcomeNextButton') "on '$onBack'; $(($back | ForEach-Object { $_.Progress }) -join ' > ') back=$($back[2].Back) focus='$focus'"

    # 4 - Tab order. The page is all there is since #375 (no header over it), so Tab goes round it; cases 7 to 9 leave it by key and by Skip.
    $order = @(for ($i = 1; $i -le 8; $i++) { Send-ToNoto @() $VK_TAB 400; Focused })
    $inside = 'WelcomeSkipButton', 'WelcomeBackButton', 'WelcomeNextButton'
    $outside = @($order | Where-Object { $_ -notin $inside })
    $skipAt = [array]::IndexOf($order, 'WelcomeSkipButton'); $nextAt = [array]::IndexOf($order, 'WelcomeNextButton')
    Add-Result $run '4  Tab goes round the page in reading order, Skip then Next, and reaches nothing behind it' ($outside.Count -eq 0 -and $skipAt -ge 0 -and $nextAt -gt $skipAt -and 'WelcomeBackButton' -notin $order) "tab: $($order -join ' > ')"
    # Back to Next, from wherever Tab left focus.
    (Find-ById 'WelcomeNextButton').SetFocus(); Start-Sleep -Milliseconds 300

    # 5 - Get started
    foreach ($i in 1..3) { Send-ToNoto @() $VK_ENTER }
    $last = Step
    $switch = Find-ById 'WelcomeStartupSwitch'
    $on = $switch.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Current.ToggleState
    Add-Result $run '5  the last step offers Start Noto with Windows: in sight, named, off' (-not $switch.Current.IsOffscreen -and $switch.Current.IsEnabled -and $switch.Current.Name -eq 'Start Noto with Windows' -and $on -eq 'Off') "state=$on enabled=$($switch.Current.IsEnabled) offscreen=$($switch.Current.IsOffscreen)"
    Send-ToNoto @() $VK_ENTER 1500
    $in = In-FirstFolder; $focus = Focused
    $null = Shot 'after-get-started'
    Add-Result $run '5  Get started closes it into the first folder, Notes, focus on New note; recorded Completed' ($last.Next -eq 'Get started' -and $in -and (Folders-In $a) -eq 'Notes' -and (State $a) -eq 'Completed') "last='$($last.Next)' focus='$focus' folders='$(Folders-In $a)' state='$(State $a)'"
    Stop-Clean

    # 6 - not again
    $null = Start-On $a -Keep
    Bring-Forward
    Add-Result $run '6  a completed welcome is not shown at the next start' (-not (Shown 'WelcomeRoot') -and (State $a) -eq 'Completed') "welcome=$(Shown 'WelcomeRoot') state='$(State $a)'"
    $row = (Find-ById 'FolderList').FindFirst($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::ControlTypeProperty, [System.Windows.Automation.ControlType]::ListItem)).Current.BoundingRectangle
    Click-At ([int]($row.X + $row.Width / 2)) ([int]($row.Y + $row.Height / 2))
    $deadline = (Get-Date).AddSeconds(5); while ((Get-Date) -lt $deadline -and -not (Shown 'EmptyNewNoteButton')) { Start-Sleep -Milliseconds 150 }
    Add-Result $run '6  one click opens the folder, nothing in Settings changed' ((Shown 'EmptyNewNoteButton') -and -not (Shown 'FolderList')) "opened=$(Shown 'EmptyNewNoteButton')"

    # 7 - from Settings > About, the tour opens in the drawer and Settings stays open (#386, ADR-021)
    Send-ToNoto @($VK_CTRL) $VK_COMMA 1400
    $null = Find-ById 'SettingsRoot'
    # About is the last page: chosen through UI Automation, its items being named for their page.
    $about = (Find-ById 'SettingsNav').FindFirst($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::NameProperty, 'About'))
    $about.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select(); Start-Sleep -Milliseconds 600
    $shotSettings = Shot 'settings-about' (Settings-Hwnd)
    (Find-ById 'ShowWelcomeButton').SetFocus(); Start-Sleep -Milliseconds 300
    Send-ToNoto @() $VK_ENTER 1500
    $s = Step; $focusIn = Focused
    $front = [NotoVal.Win32]::GetForegroundWindow() -eq $script:noto.Hwnd
    $settingsOpen = Shown 'SettingsRoot'
    Send-ToNoto @() $VK_ESC 1200
    $focusBack = Focused
    Add-Result $run '7  Settings > About > Show tour shows the drawer and opens the tour there at step 1, Settings stays open; Escape ends the tour, Settings is still open, and there is no second folder' ((Folders-In $a) -eq 'Notes' -and $s.Progress -eq 'Step 1 of 4' -and $s.Title -eq $Titles[0] -and $focusIn -eq 'WelcomeNextButton' -and $front -and $settingsOpen -and (Gone 'WelcomeRoot') -and (Shown 'SettingsRoot') -and (Settings-Hwnd) -ne [IntPtr]::Zero) "opened at '$($s.Progress)' focus '$focusIn' drawer in front=$front settings open then=$settingsOpen; after Escape settings=$(Shown 'SettingsRoot') focus '$focusBack'"
    # The Settings window is closed by its title bar's close (WM_CLOSE), as a person would.
    $h = Settings-Hwnd; if ($h -ne [IntPtr]::Zero) { [void][NotoVal.Win32]::PostMessage($h, 0x0010, [IntPtr]::Zero, [IntPtr]::Zero); Start-Sleep -Milliseconds 900 }
    Stop-Clean

    # 8 - Skip, pressed as a pointer would
    $b = New-Root 'b'
    $null = Start-On $b -Keep
    (Find-ById 'WelcomeSkipButton').GetCurrentPattern($Invoke).Invoke(); Start-Sleep -Milliseconds 1000
    $closed = Gone 'WelcomeRoot'; $state = State $b; $made = Folders-In $b
    Stop-Clean
    $again = @(foreach ($i in 1..2) { $null = Start-On $b -Keep; Start-Sleep -Milliseconds 800; Shown 'WelcomeRoot'; Stop-Clean })
    Add-Result $run '8  Skip closes it, the first folder made; recorded Skipped; two more starts never show it or make another' ($made -eq 'Notes' -and (Folders-In $b) -eq 'Notes' -and $closed -and $state -eq 'Skipped' -and @($again | Where-Object { $_ }).Count -eq 0) "closed=$closed state='$state' later starts showed=$($again -join ',')"

    # 9 - Escape
    $c = New-Root 'c'
    $null = Start-On $c -Keep
    Bring-Forward
    Send-ToNoto @() $VK_ESC 1500
    Add-Result $run '9  Escape closes it into the first folder, focus on New note; recorded Skipped' ((In-FirstFolder) -and (Folders-In $c) -eq 'Notes' -and (State $c) -eq 'Skipped') "state='$(State $c)' focus='$(Focused)' folders='$(Folders-In $c)'"
    Stop-Clean

    # 10 - killed with the welcome open
    $d = New-Root 'd'
    $null = Start-On $d -Keep
    $null = Find-ById 'WelcomeRoot'
    Stop-Process -Id $script:noto.Pid -Force; Start-Sleep -Milliseconds 800
    $null = Start-On $d -Keep
    $shown = [bool](Find-ById 'WelcomeRoot'); $s = Step
    Add-Result $run '10 a start killed with the welcome open: the next start shows it again, still owed' ($shown -and $s.Progress -eq 'Step 1 of 4' -and (State $d) -eq 'Due') "shown=$shown at '$($s.Progress)' state='$(State $d)'"
    Stop-Clean

    # 11 - existing workspaces from a Noto without the welcome
    $results = foreach ($withFolder in $true, $false) {
        $e = New-Root ("e-$withFolder")
        $null = Start-On $e; Stop-Clean   # created (its welcome skipped by Start-Noto), then made a pre-welcome workspace
        $null = Invoke-NotoSql $run -Exe $NotoExe -DataRoot $e -Sql "DELETE FROM Settings WHERE Key = 'onboarding.welcome'"
        if ($withFolder) {
            $now = [DateTimeOffset]::UtcNow.ToString('O')
            $null = Invoke-NotoSql $run -Exe $NotoExe -DataRoot $e -Sql 'INSERT INTO Folders (Id, Name, SortOrder, CreatedAt, UpdatedAt) VALUES ($i, ''Mine'', 1, $t, $t)' -Parameters @{ '$i' = '01J0000000000000000000F0A1'; '$t' = $now }
        }
        $null = Start-On $e -Keep; Start-Sleep -Milliseconds 1000
        $seen = Shown 'WelcomeRoot'; $row = State $e
        Stop-Clean
        $kept = (Folders-In $e) -eq $(if ($withFolder) { 'Mine' } else { '' })
        "folder=$withFolder kept=$kept welcome=$seen row='$row'"
    }
    Add-Result $run '11 an existing workspace without the welcome row never shows it and is given no folder: with one, and empty' (@($results | Where-Object { $_ -notlike '*kept=True welcome=False row=''''' }).Count -eq 0) ($results -join ' | ')

    # 12 - Light and Dark, every step
    $shots = @(); $fits = @()
    foreach ($theme in 'Light', 'Dark') {
        Set-NotoSetting $run -Exe $NotoExe -DataRoot $d -Key 'appearance.theme' -Value $theme
        $null = Start-On $d -Keep
        Bring-Forward
        for ($i = 0; $i -lt 4; $i++) {
            if ($i -gt 0) { Send-ToNoto @() $VK_ENTER 900 }
            $shots += Shot "$($theme.ToLower())-step$($i + 1)"
            $fits += Fits
        }
        Stop-Clean   # a clean close with the welcome open: still owed, so the next theme's start shows it again
    }
    Add-Result $run '12 Light and Dark: every step captured for review; the column and its actions fit inside the floating card' ($shots.Count -eq 8 -and @($fits | Where-Object { $_ -ne 'ok' }).Count -eq 0 -and (State $d) -eq 'Due') "$($shots -join ' ') $shotSettings; fits=$($fits -join ',')"

    # 13 - clean ends
    Add-Result $run '13 every start in the run ended cleanly (no crash)' ($script:unclean -eq 0 -and $script:clean -ge 12) "clean=$($script:clean) unclean=$($script:unclean) (one start in case 10 was killed on purpose)"
}) }
finally {
    $script:log.Dispose()
    Set-Content (Join-Path $run.Root 'trace.txt') ($script:log.All())
}
