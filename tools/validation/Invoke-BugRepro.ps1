#Requires -Version 7.4
<#
.SYNOPSIS
  Tries to reproduce bugs claimed from reading the code, in the running Noto. Each check states the CORRECT behaviour:
  FAIL = the bug was reproduced, PASS = it was not, INVALID = the scenario's preconditions were not reached (it says
  nothing about the bug).

.DESCRIPTION
  Every case has a data root of its own, a copy of one seeded here (the welcome done, folders Alpha, Beta and Work,
  hiding on deactivation and automatic backups off), except notes-ui-5, which needs a new workspace. A case that throws is
  recorded INVALID, its Noto is stopped and the next case runs. No case starts after 6.5 minutes.

    DS-1       two requests waiting together (the owner's UI thread is held while both are handed over, which is a busy
               Noto): --new-note --folder Alpha, then a) --new-note --folder Beta, b) --folders. Each note is in its folder.
               c) --folders, then the new-note shortcut before the first note is made: both notes are in Alpha
    notes-ui-4 Settings open, Dark, a theme file (docs/themes/example.nototheme) chosen: the caption is the page's colour
    notes-ui-5 the welcome skipped on an empty workspace: focus is on the empty state's New folder button
    WIN-5      Settings maximised, closed, opened again: the size it had before, not maximised
    WIN-6      Settings opened while the drawer is hidden, then a wide drawer shown and Settings clicked: not covered
    WIN-7      the Open Bar always shown, Settings minimised and the drawer hidden: the bar is there
    WIN-10     Dock on and off 20 times beside a maximised window: the drawer is back at the edge each time
    DS-3       an export's folder picker (from the drawer) confirmed while Settings backs up: Noto goes on running
    DS-2       the editor's text set while a restore writes its safety backup: the text is in the restored workspace or
               in that backup
    DS-5       a restore confirmed while the database is locked and the open note is unsaved: no restore stays armed, and
               work done after that is still there after the next close and start

  Input is UI Automation; the only keys are the show and hide chord, the new-note chord (DS-1) and one Shift+F10 (DS-3), the only clicks are on the
  run's target app and Settings' title bar, all fenced. DS-2 and DS-3 write -PictureMegabytes of generated pictures and delete
  them. WIN-10 changes the desktop's work area: as in Invoke-Dock.ps1 it is recorded first, checked at the end, and
  given back if it was not. A Noto that crashes in DS-3 leaves its small noto-backup-* folder in %TEMP%.

.EXAMPLE
  pwsh -NoProfile -File tools/validation/Invoke-BugRepro.ps1 -NotoExe <frozen Release>\Noto.exe -Only DS-1,WIN-5
#>
param([Parameter(Mandatory)] [string] $NotoExe, [string[]] $Only = @(), [ValidateRange(100, 2000)] [int] $PictureMegabytes = 800)
$ErrorActionPreference = 'Stop'
$Known = 'DS-1', 'DS-2', 'DS-3', 'DS-5', 'notes-ui-4', 'notes-ui-5', 'WIN-5', 'WIN-6', 'WIN-7', 'WIN-10'
$Only = @($Only -split ',' | ForEach-Object { $_.Trim() } | Where-Object { $_ })   # -File passes "a,b" as one string
foreach ($id in $Only) { if ($Known -notcontains $id) { throw "unknown case '$id' (known: $($Known -join ', '))" } }

Import-Module (Join-Path $PSScriptRoot 'NotoValidation.psm1') -Force
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
if (-not ('NotoVal.Instance' -as [type])) { Add-Type -Path (Join-Path $PSScriptRoot 'helpers/single-instance.cs') }
if (-not ('NotoVal.WorkArea' -as [type])) {
    # The parts of Invoke-Dock.ps1's NotoVal.Dock this script needs.
    Add-Type -TypeDefinition @'
using System; using System.Collections.Generic; using System.Runtime.InteropServices;
namespace NotoVal {
    public static class WorkArea {
        [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] struct MONITORINFO { public int cbSize; public RECT rcMonitor, rcWork; public uint dwFlags; }
        [StructLayout(LayoutKind.Sequential)] struct APPBARDATA { public int cbSize; public IntPtr hWnd; public uint uCallbackMessage; public uint uEdge; public RECT rc; public IntPtr lParam; }
        delegate bool MonitorEnumProc(IntPtr m, IntPtr dc, ref RECT r, IntPtr l);
        [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonitorEnumProc p, IntPtr l);
        [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFO mi);
        [DllImport("user32.dll", SetLastError = true)] static extern bool SystemParametersInfo(uint action, uint param, ref RECT rect, uint flags);
        [DllImport("shell32.dll")] static extern UIntPtr SHAppBarMessage(uint msg, ref APPBARDATA data);
        public static string[] All() {
            var list = new List<string>();
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr m, IntPtr dc, ref RECT r, IntPtr l) => {
                var mi = new MONITORINFO(); mi.cbSize = Marshal.SizeOf(typeof(MONITORINFO)); GetMonitorInfo(m, ref mi);
                list.Add(mi.rcWork.L + "," + mi.rcWork.T + "," + mi.rcWork.R + "," + mi.rcWork.B); return true;
            }, IntPtr.Zero);
            return list.ToArray();
        }
        public static void RemoveBar(IntPtr h) { var d = new APPBARDATA(); d.cbSize = Marshal.SizeOf(typeof(APPBARDATA)); d.hWnd = h; SHAppBarMessage(1, ref d); }   // ABM_REMOVE
        public static bool Set(string area) {   // SPI_SETWORKAREA, SPIF_SENDCHANGE: nothing written to the profile
            string[] v = area.Split(',');
            var r = new RECT { L = int.Parse(v[0]), T = int.Parse(v[1]), R = int.Parse(v[2]), B = int.Parse(v[3]) };
            return SystemParametersInfo(0x002F, 0, ref r, 0x0002);
        }
    }
}
'@
}

# First, before anything is started: what the desktop must be given back.
$whole = [string[]][NotoVal.WorkArea]::All()
$NotoExe = (Resolve-Path $NotoExe).Path
$run = New-ValidationRun 'bugrepro' -NotoExe $NotoExe
Write-Host "run $($run.Id)  exe $NotoExe"

$AE = [System.Windows.Automation.AutomationElement]
$Scope = [System.Windows.Automation.TreeScope]
$CT = [System.Windows.Automation.ControlType]
$Invoke = [System.Windows.Automation.InvokePattern]::Pattern
$Value = [System.Windows.Automation.ValuePattern]::Pattern
$SelectionItem = [System.Windows.Automation.SelectionItemPattern]::Pattern
$noto = $null; $target = $null; $data = ''; $out = ''
$bars = [System.Collections.Generic.List[IntPtr]]::new()   # the Noto windows that docked, for Restore-WorkArea

# ---------------------------------------------------------------- helpers

function Fg { [NotoVal.Win32]::GetForegroundWindow() }
function Until([scriptblock] $Condition, [double] $Seconds = 5, [int] $StepMs = 100) {
    $sw = [Diagnostics.Stopwatch]::StartNew()
    while ($sw.Elapsed.TotalSeconds -lt $Seconds) { if (& $Condition) { return $true }; Start-Sleep -Milliseconds $StepMs }
    [bool](& $Condition)
}
function Trace-Text { @($log.Lines($noto.Pid)) -join ' | ' }
function Trace-Like([string] $Pattern) { @($log.Lines($noto.Pid) | Where-Object { $_ -match $Pattern }) -join ' | ' }
function Alive { [bool](Get-Process -Id $noto.Pid -ErrorAction SilentlyContinue) }
function Settings-Hwnd { Get-NotoSettingsHwnd $noto }
function Settings-Ev { Get-WindowEvidence ([pscustomobject]@{ Hwnd = (Settings-Hwnd) }) }
function Prop([string] $Name) { [System.Windows.Automation.PropertyCondition]::new($AE::AutomationIdProperty, $Name) }
function Named([string] $Name) { [System.Windows.Automation.PropertyCondition]::new($AE::NameProperty, $Name) }
function By-Id([string] $Id) {
    <# Under the drawer's window, else under the Settings window when it is open. #>
    $e = $AE::FromHandle($noto.Hwnd).FindFirst($Scope::Descendants, (Prop $Id))
    if (-not $e) { $s = Settings-Hwnd; if ($s -ne [IntPtr]::Zero) { $e = $AE::FromHandle($s).FindFirst($Scope::Descendants, (Prop $Id)) } }
    $e
}
function Visible-Id([string] $Id) { $e = By-Id $Id; [bool]($e -and -not $e.Current.IsOffscreen) }
function Find-ById([string] $Id, [int] $Seconds = 10) {
    # There but out of view on a Settings page taller than the window: scrolled to, a step each time.
    $script:percent = 0
    $seen = Until {
        if (Visible-Id $Id) { return $true }
        if ((By-Id $Id) -and ($scroll = By-Id 'SettingsScroll')) { $p = $scroll.GetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern); if ($p.Current.VerticallyScrollable) { $p.SetScrollPercent(-1, $script:percent); $script:percent = ($script:percent + 20) % 120; Start-Sleep -Milliseconds 200 } }
        Visible-Id $Id
    } $Seconds
    if (-not $seen) { throw "no visible element '$Id' within ${Seconds}s" }
    By-Id $Id
}
function Text-Of([string] $Id) { try { $e = By-Id $Id; if ($e) { $e.Current.Name } else { '' } } catch { '<unreadable>' } }
function Press([string] $Id) { (Find-ById $Id).GetCurrentPattern($Invoke).Invoke() }
function Scalar([string] $Sql, [hashtable] $Parameters = @{}, [string] $Root = $data) { Get-NotoScalar $run -Exe $NotoExe -DataRoot $Root -Sql $Sql -Parameters $Parameters }
function Setting([string] $Key, [string] $To) { Set-NotoSetting $run -Exe $NotoExe -DataRoot $data -Key $Key -Value $To }
function Notes-With([string] $Text, [string] $Root = $data) { [int](Scalar 'SELECT COUNT(*) FROM Notes WHERE Content = $c AND DeletedAt IS NULL' @{ '$c' = $Text } $Root) }
function Folder-Of([string] $Text) {
    $f = Scalar 'SELECT group_concat(COALESCE(f.Name, ''<none>''), ''+'') FROM Notes n LEFT JOIN Folders f ON f.Id = n.FolderId WHERE n.Content = $c' @{ '$c' = $Text }
    if ($null -eq $f -or $f -is [DBNull]) { '<no such note>' } else { [string]$f }
}

function Begin-Noto { $script:noto = Start-Noto $run -Exe $NotoExe -DataRoot $data }
function Launch([string[]] $Extra) {
    <# Noto through the shell with $Extra on the command line; its handle is already open (Invoke-Automation.ps1). #>
    Assert-UnderRun $run $data
    $line = (@("--data-root=`"$data`"") + @($Extra | ForEach-Object { '"' + ($_ -replace '"', '\"') + '"' })) -join ' '
    $view = [NotoVal.ShellLaunch]::DesktopViewDispatch()
    $since = Get-Date
    $view.Application.ShellExecute($NotoExe, $line, $run.Root, 'open', 1)
    $p = [NotoVal.Instance]::WaitNew('Noto', $run.Seen, 1, 30000, $since)
    if ($p.Count -ne 1) { throw 'the launched Noto never appeared' }
    $proc = $p[0]
    if ([NotoVal.Instance]::ParentOf($proc) -ne (Get-ShellPid)) { $proc.Kill(); throw "Noto $($proc.Id) was not started by the shell" }
    Add-Started $run $proc.Id $proc.StartTime.ToUniversalTime().Ticks
    $proc
}
function Main-Window([int] $ProcessId) { [NotoVal.Win32]::TopWindows([uint32]$ProcessId) | Where-Object { [NotoVal.Win32]::Text($_) -eq 'Noto' -and [NotoVal.Win32]::IsWindowVisible($_) } | Select-Object -First 1 }
function Begin-Editing([string] $Text) {
    <# Noto started with --new-note: the note is made in Work and is being edited, with no key sent. Returns the editor's value pattern. #>
    $proc = Launch @('--new-note', $Text, '--folder', 'Work')
    if (-not (Until { $proc.HasExited -or (Main-Window $proc.Id) } 30) -or $proc.HasExited) { throw 'Noto showed no window' }
    $script:noto = [pscustomobject]@{ Pid = $proc.Id; Hwnd = (Main-Window $proc.Id); DataRoot = $data }
    Start-Sleep -Seconds 2   # docking completes after the first frame
    $pattern = (Find-ById 'NoteEditor').GetCurrentPattern($Value)
    if (-not (Until { $pattern.Current.Value -eq $Text }) -or (Notes-With $Text) -ne 1) { throw "the new note is not open in the editor (it holds '$($pattern.Current.Value)')" }
    $pattern
}
function Find-Restarted([int] $OldPid, [int] $Seconds) {
    <# The Noto a restore started: the same data root, a new process, with its window. $null when there is none in time. #>
    $deadline = (Get-Date).AddSeconds($Seconds)
    while ((Get-Date) -lt $deadline) {
        $p = Get-CimInstance Win32_Process -Filter "Name='Noto.exe'" | Where-Object { $_.ProcessId -ne $OldPid -and $_.CommandLine -like "*$data*" } | Select-Object -First 1
        $h = if ($p) { Main-Window $p.ProcessId }
        if ($h) {
            [void]$run.Seen.Add([int]$p.ProcessId)
            Add-Started $run $p.ProcessId ((Get-Process -Id $p.ProcessId).StartTime.ToUniversalTime().Ticks)
            Start-Sleep -Seconds 2
            return [pscustomobject]@{ Pid = [int]$p.ProcessId; Hwnd = $h; DataRoot = $data }
        }
        Start-Sleep -Milliseconds 250
    }
    $null
}
function Stop-CaseNoto {
    <# Asked first, so a docked one gives its strip back; then any Noto left whose command line names this run's folder. #>
    if ($noto) { $null = Stop-Noto $noto }
    Get-CimInstance Win32_Process -Filter "Name='Noto.exe'" | Where-Object { $_.CommandLine -and $_.CommandLine.Contains($run.Root) } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
    $script:noto = $null
}

function Bring-Forward {
    <# A click into the target app, then the chord: a hidden drawer is shown, a shown one comes in front. #>
    foreach ($attempt in 1..3) {
        $null = Set-ForegroundByKeyboard $target
        Send-ActivationChord -AllowedForeground $target.Hwnd
        if (Until { (Fg) -eq $noto.Hwnd } 2) { return }
    }
    throw 'the chord did not bring Noto forward'
}
function Hide-Drawer {
    Bring-Forward
    Send-ActivationChord -AllowedForeground $noto.Hwnd
    if (-not (Until { -not (Get-WindowEvidence $noto).WsVisible })) { throw 'the chord did not hide the drawer' }
}
function Open-Settings([string] $Page = '') {
    Press 'SettingsButton'
    if (-not (Until { (Settings-Hwnd) -ne [IntPtr]::Zero } 10)) { throw 'Settings did not open' }
    $nav = Find-ById 'SettingsNav'
    if ($Page) {
        $item = $nav.FindFirst($Scope::Descendants, (Named $Page))
        if (-not $item) { throw "no Settings page named '$Page'" }
        $item.GetCurrentPattern($SelectionItem).Select()
    }
    Start-Sleep -Milliseconds 700
}
function Close-Settings {
    <# Its title bar's close. #>
    [void][NotoVal.Win32]::PostMessage((Settings-Hwnd), 0x0010, [IntPtr]::Zero, [IntPtr]::Zero)
    if (-not (Until { (Settings-Hwnd) -eq [IntPtr]::Zero })) { throw 'Settings did not close' }
}
function Root-At([int] $X, [int] $Y) {
    $pt = New-Object NotoVal.Win32+POINT; $pt.X = $X; $pt.Y = $Y
    [NotoVal.Win32]::GetAncestor([NotoVal.Win32]::WindowFromPoint($pt), 2)
}
function Scale { [NotoVal.Win32]::GetDpiForWindow($noto.Hwnd) / 96.0 }
function Click-Settings {
    <# Settings put in front as a user does: a click on an uncovered, empty part of its title bar. Refused anywhere else. #>
    $h = Settings-Hwnd; $e = Settings-Ev
    [void][NotoVal.Win32]::SetWindowPos($h, [IntPtr](-1), 0, 0, 0, 0, 0x13); [void][NotoVal.Win32]::SetWindowPos($h, [IntPtr](-2), 0, 0, 0, 0, 0x13)
    Start-Sleep -Milliseconds 200
    $y = [int]($e.FrameTop + 14 * (Scale))
    $x = 25, 35, 45, 55, 65 | ForEach-Object { [int]($e.FrameLeft + ($e.FrameRight - $e.FrameLeft) * $_ / 100) } | Where-Object { (Root-At $_ $y) -eq $h } | Select-Object -First 1
    if (-not $x) { throw 'refusing to click: Settings'' title bar is covered' }
    [void][NotoVal.Win32]::SetCursorPos($x, $y); Start-Sleep -Milliseconds 150
    if ((Root-At $x $y) -ne $h) { throw 'refusing to click: the point is not Settings' }
    [NotoVal.Win32]::mouse_event(2, 0, 0, 0, [IntPtr]::Zero); [NotoVal.Win32]::mouse_event(4, 0, 0, 0, [IntPtr]::Zero)
    if (-not (Until { (Fg) -eq $h } 3)) { throw 'the click did not bring Settings in front' }
    Start-Sleep -Milliseconds 400
}

function Dialogs-Seen {
    <# What is in front and every file-dialog window, by class, process and root owner: never a title, which may be another application's. #>
    $front = Fg; $class = $AE::FromHandle($front).Current
    $h = [IntPtr]::Zero
    $all = while (($h = [NotoVal.DialogList]::FindWindowEx([IntPtr]::Zero, $h, '#32770', [NullString]::Value)) -ne [IntPtr]::Zero) { "$h visible=$([NotoVal.Win32]::IsWindowVisible($h)) root owner=$([NotoVal.Win32]::GetAncestor($h, 3))" }
    "drawer=$($noto.Hwnd) settings=$(Settings-Hwnd); front=$front class=$($class.ClassName) process=$((Get-Process -Id $class.ProcessId -ErrorAction SilentlyContinue).ProcessName); dialogs=[$($all -join ', ')]"
}
function Dialog-Of([IntPtr] $Owner) {
    <# The file dialog whose root owner is this window (Windows hosts it in another process). #>
    Find-OwnedDialog $Owner
}
function Answer-Picker([string] $Path) {
    <# A picker belongs to Settings when that was in front, else to the drawer (App.OwnerWindow): whichever has one. #>
    $script:owner = [IntPtr]::Zero
    $null = Until { foreach ($h in (Settings-Hwnd), $noto.Hwnd) { if ($h -ne [IntPtr]::Zero -and (Dialog-Of $h)) { $script:owner = $h } }; $script:owner -ne [IntPtr]::Zero } 15
    if ($script:owner -eq [IntPtr]::Zero) { throw "no file dialog of Noto's opened ($(Dialogs-Seen))" }
    $null = Answer-Dialog $Path -OwnerHwnd $script:owner -NotoPid $noto.Pid
}
function Make-Backup([string] $File) {
    <# Settings' own Back up, with the Data page open. #>
    Press 'BackupButton'; Answer-Picker $File
    if (-not (Until { (Text-Of 'DataStatusText') -like 'Backed up*' -and (Test-Path $File) } 30)) { throw "the backup to restore was not made (status '$(Text-Of 'DataStatusText')')" }
}
function Ask-Restore([string] $File) {
    <# Restore, up to its question. Returns the button that confirms it. #>
    Press 'RestoreButton'; Answer-Picker $File
    $script:confirm = $null
    $button = [System.Windows.Automation.AndCondition]::new((Named 'Restore and restart'), [System.Windows.Automation.PropertyCondition]::new($AE::ControlTypeProperty, $CT::Button))
    $null = Until { $script:confirm = $AE::FromHandle((Settings-Hwnd)).FindFirst($Scope::Descendants, $button); [bool]$script:confirm } 30
    if (-not $script:confirm) { throw 'Restore did not ask' }
    Start-Sleep -Milliseconds 500
    $script:confirm.GetCurrentPattern($Invoke)
}
function Add-Pictures {
    <# Generated files under names Noto would give (ImageReference: a ULID and .png), 8 MB each. #>
    $free = ([System.IO.DriveInfo]::new([IO.Path]::GetPathRoot($run.Root))).AvailableFreeSpace
    if ($free -lt 4MB * $PictureMegabytes) { throw "not enough free disk space for the pictures ($([int]($free / 1MB)) MB)" }
    $dir = Join-Path $data 'attachments'; Assert-UnderRun $run $dir; New-Item -ItemType Directory $dir -Force | Out-Null
    $bytes = [byte[]]::new(8MB); [System.Random]::new(1).NextBytes($bytes)
    [byte[]] $sig = 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A; [Array]::Copy($sig, $bytes, 8)
    foreach ($i in 1..[int][math]::Ceiling($PictureMegabytes / 8)) { [System.IO.File]::WriteAllBytes((Join-Path $dir ('01J0000000P{0:D15}.png' -f $i)), $bytes) }
}

function Areas { [NotoVal.WorkArea]::All() -join ' ; ' }
function Is-Whole { (Areas) -eq ($whole -join ' ; ') }
function Restore-WorkArea {
    <# Only when Windows did not give the space back by itself and Noto is gone (Invoke-Dock.ps1). #>
    foreach ($h in $bars) { [NotoVal.WorkArea]::RemoveBar($h) }
    if (Until { Is-Whole } 3) { return 'whole after ABM_REMOVE' }
    $now = [string[]][NotoVal.WorkArea]::All()
    for ($i = 0; $i -lt $whole.Count; $i++) { if ($i -ge $now.Count -or $now[$i] -ne $whole[$i]) { [void][NotoVal.WorkArea]::Set($whole[$i]) } }
    if (Until { Is-Whole } 3) { return 'whole after SPI_SETWORKAREA' }
    "STILL NOT WHOLE: $(Areas), was $($whole -join ' ; '). Sign out and in to give the space back"
}

function Pixel([int] $X, [int] $Y) {
    <# The screen at a point that must be Settings'. #>
    if ((Root-At $X $Y) -ne (Settings-Hwnd)) { throw "($X,$Y) is not Settings: something covers it" }
    $b = [System.Drawing.Bitmap]::new(1, 1)
    try { $g = [System.Drawing.Graphics]::FromImage($b); try { $g.CopyFromScreen($X, $Y, 0, 0, $b.Size) } finally { $g.Dispose() }; $b.GetPixel(0, 0) } finally { $b.Dispose() }
}
function Distance($A, $B) { [Math]::Max([Math]::Abs($A.R - $B.R), [Math]::Max([Math]::Abs($A.G - $B.G), [Math]::Abs($A.B - $B.B))) }
function Settings-Colours {
    <# The caption, between its title and its buttons, and the page, in its 8 DIP of padding left of the page list. #>
    $e = Settings-Ev; $s = Scale
    [pscustomobject]@{
        Caption = Pixel ([int](($e.FrameLeft + $e.FrameRight) / 2)) ([int]($e.FrameTop + 12 * $s))
        Page = Pixel ([int]($e.FrameLeft + 5 * $s)) ([int](($e.FrameTop + $e.FrameBottom) / 2))
    }
}
function Colours-Text($C) { "caption=$($C.Caption.Name) page=$($C.Page.Name)" }

$clock = [Diagnostics.Stopwatch]::StartNew()
function Case([string] $Id, [scriptblock] $Body, [string] $Form = '', [switch] $NewWorkspace, [switch] $Heavy) {
    <# One case on its own data root. Whatever happens in it, its Noto is stopped and the next case runs. #>
    if ($Only.Count -and $Only -notcontains $Id) { return }
    if ($clock.Elapsed.TotalSeconds -gt 390) { Add-Invalid $run "$Id$Form not run: the time for this run is used up"; return }
    $root = Join-Path $run.Root "$Id$Form"; Assert-UnderRun $run $root
    $script:data = Join-Path $root 'data'; $script:out = Join-Path $root 'out'; $script:noto = $null
    $at = $clock.Elapsed.TotalSeconds
    try {
        New-Item -ItemType Directory $out -Force | Out-Null
        if ($NewWorkspace) { New-Item -ItemType Directory $data | Out-Null } else { Copy-Item -LiteralPath $template -Destination $data -Recurse }
        & $Body
    }
    catch { Add-Invalid $run "$Id$Form not judged: $($_.Exception.Message) (line $($_.InvocationInfo.ScriptLineNumber))" }
    finally {
        try { Stop-CaseNoto } catch { Write-Host "  stopping Noto after $Id${Form}: $($_.Exception.Message)" }
        if ($Heavy) {
            $null = Until { Remove-Item -LiteralPath $root -Recurse -Force -ErrorAction SilentlyContinue; -not (Test-Path -LiteralPath $root) } 5 500
            if (Test-Path -LiteralPath $root) { Write-Host "  not all of $root could be deleted" }
        }
        Write-Host ('  {0}{1}: {2:F0} s' -f $Id, $Form, ($clock.Elapsed.TotalSeconds - $at))
    }
}

# ---------------------------------------------------------------- cases

function Two-Requests([string] $Label, [string[]] $Second, [int] $Notes) {
    <# Both launches are accepted by the owner's pipe thread while its UI thread is held, so both wait together. #>
    Begin-Noto
    $first = "AAA $([guid]::NewGuid().ToString('N').Substring(0, 6))"
    $owner = 0; $thread = [int][NotoVal.Win32]::GetWindowThreadProcessId($noto.Hwnd, [ref]$owner)
    [NotoVal.Instance]::SuspendThreadId($thread)
    try {
        $codes = foreach ($extra in @(@('--new-note', $first, '--folder', 'Alpha'), $Second)) {
            $p = Launch $extra
            if (-not $p.WaitForExit(15000)) { throw 'a second launch did not hand its request over' }
            $p.ExitCode
        }
    }
    finally { [NotoVal.Instance]::ResumeThreadId($thread) }
    if (@($codes | Where-Object { $_ -ne 0 }).Count) { throw "a second launch was not handed over (exit codes $($codes -join ','))" }
    if (-not (Until { @($log.Lines($noto.Pid) | Where-Object { $_ -match 'Noto\.Automation run verb=' }).Count -ge 2 } 10)) { throw "the two requests were not both run: $(Trace-Like 'Automation')" }
    Start-Sleep -Milliseconds 1500
    $in = Folder-Of $first
    $ok = $in -eq 'Alpha'; $detail = "first note, for Alpha, is in: $in"
    if ($Notes -eq 2) { $other = Folder-Of $Second[1]; $ok = $ok -and $other -eq 'Beta'; $detail += "; second note, for Beta, is in: $other" }
    Add-Result $run $Label $ok "$detail; trace: $(Trace-Like 'Automation')"
}

function Shortcut-Between {
    <# As Two-Requests, with the new-note chord pressed while both wait: two notes are then to be made before --folders may leave. #>
    $free = [NotoVal.Win32]::RegisterHotKey([IntPtr]::Zero, 0x5652, 0x400E, 0x4E)
    if (-not $free) { throw 'Ctrl+Shift+Win+N is already held on this machine' }
    [void][NotoVal.Win32]::UnregisterHotKey([IntPtr]::Zero, 0x5652)
    Setting 'activation.new-note.enabled' 'True'
    Begin-Noto
    if (-not (Until { (Trace-Like 'Noto\.Hotkey .*registered.*action=NewNote') } 5)) { throw "the new-note shortcut was not registered: $(Trace-Like 'Hotkey')" }
    $first = "AAA $([guid]::NewGuid().ToString('N').Substring(0, 6))"
    $owner = 0; $thread = [int][NotoVal.Win32]::GetWindowThreadProcessId($noto.Hwnd, [ref]$owner)
    $null = Set-ForegroundByKeyboard $target
    [NotoVal.Instance]::SuspendThreadId($thread)
    try {
        $codes = foreach ($extra in @(@('--new-note', $first, '--folder', 'Alpha'), @('--folders'))) {
            $p = Launch $extra
            if (-not $p.WaitForExit(15000)) { throw 'a second launch did not hand its request over' }
            $p.ExitCode
        }
        if ((Fg) -ne $target.Hwnd) { throw 'refusing to send the new-note chord: the target app is not in front' }
        $mods = 0x11, 0x10, 0x5B
        [NotoVal.Win32]::Keys(@($mods | ForEach-Object { [NotoVal.Win32]::Vk($_, $false) }) + @([NotoVal.Win32]::Vk(0x4E, $false), [NotoVal.Win32]::Vk(0x4E, $true)) + @(0x5B, 0x10, 0x11 | ForEach-Object { [NotoVal.Win32]::Vk($_, $true) }))
        Start-Sleep -Milliseconds 300
    }
    finally { [NotoVal.Instance]::ResumeThreadId($thread) }
    if (@($codes | Where-Object { $_ -ne 0 }).Count) { throw "a second launch was not handed over (exit codes $($codes -join ','))" }
    $order = 'Noto\.Automation run verb=|Noto\.Hotkey pressed action=NewNote'
    if (-not (Until { @($log.Lines($noto.Pid) | Where-Object { $_ -match $order }).Count -ge 3 } 10)) { throw "the two requests and the shortcut were not all run: $(Trace-Like $order)" }
    Start-Sleep -Milliseconds 1500
    $lines = @($log.Lines($noto.Pid) | Where-Object { $_ -match $order })
    if ($lines[-1] -notmatch 'verb=ShowFolders') { throw "the shortcut came after --folders was done, so nothing was tested: $($lines -join ' | ')" }
    $in = Folder-Of $first
    $alpha = [int](Scalar 'SELECT COUNT(*) FROM Notes n JOIN Folders f ON f.Id = n.FolderId WHERE f.Name = ''Alpha'' AND n.DeletedAt IS NULL')
    $all = [int](Scalar 'SELECT COUNT(*) FROM Notes WHERE DeletedAt IS NULL')
    Add-Result $run 'DS-1c --new-note, --folders and the new-note shortcut waiting together: both notes are made in Alpha' ($in -eq 'Alpha' -and $alpha -eq 2 -and $all -eq 2) "the link's note is in: $in; notes in Alpha=$alpha, in all=$all; trace: $($lines -join ' | ')"
}

$log = [NotoVal.DebugLog]::new()
$code = 1
try {
    $code = Invoke-IsolatedRun $run -Title 'Claimed bugs (FAIL = reproduced)' -Body {
        try {
            Assert-ChordFree $run
            if (@(Get-Process -Name Noto -ErrorAction SilentlyContinue).Count) { throw 'a Noto process is already running; close it and rerun' }

            $script:template = Join-Path $run.Root 'template'; New-Item -ItemType Directory $template | Out-Null
            $script:data = $template
            Begin-Noto
            if (-not (Stop-Noto $noto)) { throw 'the seeding start did not exit cleanly' }
            $script:noto = $null
            $now = [DateTimeOffset]::UtcNow.ToString('O'); $n = 0
            foreach ($name in 'Alpha', 'Beta', 'Work') {
                $n++
                $null = Invoke-NotoSql $run -Exe $NotoExe -DataRoot $data -Sql 'INSERT INTO Folders (Id, Name, SortOrder, CreatedAt, UpdatedAt) VALUES ($i, $n, $s, $t, $t)' -Parameters @{ '$i' = "01J0000000000000000000F00$n"; '$n' = $name; '$s' = [double]$n; '$t' = $now }
            }
            Setting 'workspace.hide-on-deactivation' 'False'
            Setting 'backup.automatic' 'False'         # would keep the Data work busy at a time of its own

            $script:target = Start-TargetApp $run
            # Left of any drawer, the wide one of WIN-6 included: Set-ForegroundByKeyboard clicks its middle.
            $v = $whole[0] -split ','; $primary = $run.Machine.Displays | Where-Object Primary | Select-Object -First 1
            $left = if ($primary) { $primary.Left } else { [int]$v[0] }; $top = if ($primary) { $primary.Top } else { [int]$v[1] }
            [void][NotoVal.Win32]::SetWindowPos($target.Hwnd, [IntPtr]::Zero, $left + 40, $top + 80, 0, 0, 0x15)   # no size, no z-order, no activate

            Case 'DS-1' -Form 'a' {
                Two-Requests 'DS-1a two --new-note requests waiting together: each note is in the folder it named' @('--new-note', "BBB $([guid]::NewGuid().ToString('N').Substring(0, 6))", '--folder', 'Beta') 2
            }
            Case 'DS-1' -Form 'b' {
                Two-Requests 'DS-1b --new-note then --folders waiting together: the note is made, in the folder it named' @('--folders') 1
            }
            Case 'DS-1' -Form 'c' { Shortcut-Between }

            Case 'notes-ui-4' {
                $themes = Join-Path $data 'themes'; New-Item -ItemType Directory $themes -Force | Out-Null
                Copy-Item (Join-Path $PSScriptRoot '..' '..' 'docs' 'themes' 'example.nototheme') (Join-Path $themes 'Harbour.nototheme')
                Setting 'appearance.theme' 'Dark'      # Dark: Harbour's background is further from Noto's own than in Light
                Begin-Noto
                Open-Settings 'Appearance'
                Click-Settings
                $before = Settings-Colours
                if ((Distance $before.Caption $before.Page) -gt 2) { throw "the caption is not the page's colour even before the theme changes ($(Colours-Text $before)); nothing to compare" }
                $box = Find-ById 'ThemeFileSetting'
                $expand = $box.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern)
                $expand.Expand(); Start-Sleep -Milliseconds 400
                $isItem = [System.Windows.Automation.PropertyCondition]::new($AE::ControlTypeProperty, $CT::ListItem)
                $item = $box.FindFirst($Scope::Descendants, [System.Windows.Automation.AndCondition]::new((Named 'Harbour'), $isItem))
                if (-not $item) { $item = $AE::RootElement.FindFirst($Scope::Descendants, [System.Windows.Automation.AndCondition]::new((Named 'Harbour'), $isItem, [System.Windows.Automation.PropertyCondition]::new($AE::ProcessIdProperty, $noto.Pid))) }
                if (-not $item) { throw 'the theme file is not in the Theme list' }
                $item.GetCurrentPattern($SelectionItem).Select(); Start-Sleep -Milliseconds 300
                try { $expand.Collapse() } catch { }
                Start-Sleep -Milliseconds 700          # the list's popup has gone from over the page
                if (-not (Until { (Distance (Settings-Colours).Page $before.Page) -ge 5 } 5)) { throw "the page did not take the theme's colour ($(Colours-Text (Settings-Colours)), before $(Colours-Text $before))" }
                Start-Sleep -Milliseconds 1000
                $after = Settings-Colours
                $null = Save-ScreenShot $run 'notes-ui-4.png' ($AE::FromHandle((Settings-Hwnd)).Current.BoundingRectangle)
                Close-Settings; Open-Settings; Click-Settings
                $again = Settings-Colours              # opened again, the caption is set afresh: shows the reading can see it
                $same = (Distance $after.Caption $after.Page) -le 2
                $detail = "before $(Colours-Text $before); theme chosen $(Colours-Text $after); closed and opened again $(Colours-Text $again)"
                if (-not $same -and (Distance $again.Caption $again.Page) -gt 2) { throw "the caption does not follow the page even when Settings is opened again: $detail" }
                Add-Result $run 'notes-ui-4 a theme file chosen in Settings: the title bar takes the page''s colour' $same $detail
            }

            Case 'notes-ui-5' -NewWorkspace {
                $script:noto = Start-Noto $run -Exe $NotoExe -DataRoot $data -KeepWelcome
                $null = Find-ById 'WelcomeSkipButton'
                if ((Fg) -ne $noto.Hwnd) { Bring-Forward }
                Skip-NotoWelcome $noto.Hwnd
                Start-Sleep -Milliseconds 700
                $null = Find-ById 'EmptyNewFolderButton'
                if ((Fg) -ne $noto.Hwnd) { throw 'Noto is not in front, so its focus cannot be read' }
                $f = $AE::FocusedElement.Current
                Add-Result $run 'notes-ui-5 the welcome skipped on an empty workspace: focus is on the New folder button' ($f.ProcessId -eq $noto.Pid -and $f.AutomationId -eq 'EmptyNewFolderButton') "focused: $($f.ControlType.ProgrammaticName) id='$($f.AutomationId)' name='$($f.Name)' offscreen=$($f.IsOffscreen) pid=$($f.ProcessId) (Noto $($noto.Pid)); name box shown=$(Visible-Id 'FolderNameInput')"
            }

            Case 'WIN-5' {
                Begin-Noto
                Open-Settings
                $was = Settings-Ev; $h = Settings-Hwnd
                [void][NotoVal.Win32]::SendMessage($h, 0x0112, [IntPtr]0xF030, [IntPtr]::Zero)   # SC_MAXIMIZE, as the title bar's button
                $zoomed = { ([NotoVal.Win32]::GetWindowLong((Settings-Hwnd), -16) -band 0x01000000) -ne 0 }   # WS_MAXIMIZE
                if (-not (Until $zoomed 3)) { throw 'Settings did not maximise' }
                Start-Sleep -Milliseconds 500
                $max = Settings-Ev
                Close-Settings
                Start-Sleep -Milliseconds 500
                Open-Settings
                $now = Settings-Ev; $still = & $zoomed
                $dw = [Math]::Abs(($now.FrameRight - $now.FrameLeft) - ($was.FrameRight - $was.FrameLeft)); $dh = [Math]::Abs(($now.FrameBottom - $now.FrameTop) - ($was.FrameBottom - $was.FrameTop))
                Add-Result $run 'WIN-5 Settings maximised, closed, opened again: not maximised, the size it had before' (-not $still -and $dw -le 2 -and $dh -le 2) "first $($was.Frame); maximised $($max.Frame); opened again $($now.Frame) maximised=$still"
            }

            Case 'WIN-6' {
                Setting 'workspace.width' '900'        # Noto clamps it to half the work area
                Begin-Noto
                Bring-Forward
                $button = (Find-ById 'SettingsButton').GetCurrentPattern($Invoke)
                Hide-Drawer
                # The tray's Settings... opens it while the drawer is hidden. The tray is out of reach here; the header button's
                # own command, held from before the hide, is the same call.
                try { $button.Invoke() } catch { Write-Host "  WIN-6: the hidden drawer's button: $($_.Exception.Message)" }
                $how = 'opened by Noto while the drawer was hidden'
                if (-not (Until { (Settings-Hwnd) -ne [IntPtr]::Zero } 5)) {
                    # Then opened beside the drawer and moved, by the harness, to where Noto places it with the drawer hidden: centred.
                    $how = 'opened beside the drawer, then centred by the harness with the drawer hidden'
                    Bring-Forward; Open-Settings; Hide-Drawer
                    $e = Settings-Ev
                    $x = [int](($e.WorkLeft + $e.WorkRight - ($e.FrameRight - $e.FrameLeft)) / 2)
                    [void][NotoVal.Win32]::SetWindowPos((Settings-Hwnd), [IntPtr]::Zero, $x, $e.FrameTop, 0, 0, 0x15)
                }
                Start-Sleep -Milliseconds 800
                $placed = Settings-Ev
                $overlap = {
                    $s = Settings-Ev; $d = Get-WindowEvidence $noto
                    [pscustomobject]@{ L = [Math]::Max($s.FrameLeft, $d.FrameLeft); R = [Math]::Min($s.FrameRight, $d.FrameRight); T = [Math]::Max($s.FrameTop, $d.FrameTop); B = [Math]::Min($s.FrameBottom, $d.FrameBottom); Text = "Settings $($s.Frame) drawer $($d.Frame)" }
                }
                Bring-Forward
                Start-Sleep -Milliseconds 500
                $d = Get-WindowEvidence $noto
                if (-not $d.WsVisible) { throw 'the drawer is not shown' }
                if ($placed.FrameRight -le $d.FrameLeft + 20) { throw "the drawer is not wide enough to reach Settings (Settings $($placed.Frame), drawer $($d.Frame))" }
                Click-Settings
                $o = & $overlap
                $covered = $false
                if ($o.R - $o.L -gt 20 -and $o.B - $o.T -gt 20) { $covered = (Root-At ([int](($o.L + $o.R) / 2)) ([int](($o.T + $o.B) / 2))) -ne (Settings-Hwnd) }
                $null = Save-ScreenShot $run 'WIN-6.png'
                Add-Result $run 'WIN-6 the drawer shown after Settings, then Settings clicked: the drawer does not cover it' (-not $covered) "Settings $how at $($placed.Frame); now $($o.Text); overlap $([Math]::Max(0, $o.R - $o.L)) px wide, Settings in front=$((Fg) -eq (Settings-Hwnd)); trace: $(Trace-Like 'Noto\.Settings')"
            }

            Case 'WIN-7' {
                Setting 'activation.open-bar.mode' 'AlwaysShown'
                Begin-Noto
                $bar = { [bool]([NotoVal.Win32]::TopWindows([uint32]$noto.Pid) | Where-Object { [NotoVal.Win32]::Text($_) -eq 'Noto Open Bar' -and [NotoVal.Win32]::IsWindowVisible($_) }) }
                Open-Settings
                if (-not (Invoke-Minimize ([pscustomobject]@{ Hwnd = (Settings-Hwnd) }))) { throw 'Settings did not minimise' }
                Hide-Drawer
                if (-not [NotoVal.Win32]::IsIconic((Settings-Hwnd))) { throw 'Settings did not stay minimised' }
                $shown = Until $bar 3
                $trace = Trace-Like 'Noto\.OpenBar'
                Close-Settings
                $control = Until $bar 3                # with Settings closed the bar must come, or it says nothing about minimising
                if (-not $control) { throw "the Open Bar did not appear even with Settings closed: $trace" }
                Add-Result $run 'WIN-7 Settings minimised and the drawer hidden: the Open Bar is there' $shown "bar with Settings minimised=$shown, after Settings was closed=$control; trace: $trace"
            }

            Case 'WIN-10' {
                if (-not (Is-Whole)) { throw "the work area is not as it was at the start: $(Areas)" }
                Begin-Noto
                $bars.Add($noto.Hwnd)
                [void][NotoVal.Win32]::SendMessage($target.Hwnd, 0x0112, [IntPtr]0xF030, [IntPtr]::Zero)     # SC_MAXIMIZE
                try {
                    $dock = (Find-ById 'DockToggle').GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern)
                    if ($dock.Current.ToggleState -ne [System.Windows.Automation.ToggleState]::Off) { throw 'Dock is not off at the start' }
                    $first = Get-WindowEvidence $noto; $wrong = @()
                    foreach ($i in 1..20) {
                        $dock.Toggle()
                        if (-not (Until { -not (Is-Whole) } 5 50)) { throw "Dock on ($i) took no strip" }
                        Start-Sleep -Milliseconds 200
                        $dock.Toggle()
                        $back = Until { Is-Whole } 5 50
                        Start-Sleep -Milliseconds 1000
                        $e = Get-WindowEvidence $noto
                        if (-not $back -or $e.FrameRight -ne $first.FrameRight -or $e.FrameLeft -ne $first.FrameLeft) { $wrong += "$i`: frame $($e.Frame) work $($e.Work) whole=$back" }
                    }
                    Add-Result $run 'WIN-10 Dock on and off 20 times: 1 s after each off the drawer is at the screen''s edge' ($wrong.Count -eq 0) "expected $($first.Frame); wrong $($wrong.Count)/20 [$($wrong -join ' | ')]"
                }
                finally { [void][NotoVal.Win32]::SendMessage($target.Hwnd, 0x0112, [IntPtr]0xF120, [IntPtr]::Zero) }   # SC_RESTORE
            }

            Case 'DS-3' -Heavy {
                Add-Pictures
                Begin-Noto
                $proc = Get-Process -Id $noto.Pid; $null = $proc.Handle   # held, so the exit code can be read
                Open-Settings 'Data'
                Bring-Forward
                $row = (Find-ById 'FolderList').FindAll($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::ControlTypeProperty, $CT::ListItem)) | Where-Object { (Get-RowTitle $_.Current.Name) -eq 'Work' } | Select-Object -First 1
                if (-not $row) { throw 'no folder row named Work' }
                $row.SetFocus(); Start-Sleep -Milliseconds 300
                if ((Fg) -ne $noto.Hwnd) { throw 'refusing keys: Noto is not the foreground window' }
                [NotoVal.Win32]::Keys(@([NotoVal.Win32]::Vk(0x10, $false), [NotoVal.Win32]::Vk(0x79, $false), [NotoVal.Win32]::Vk(0x79, $true), [NotoVal.Win32]::Vk(0x10, $true)))   # Shift+F10
                Start-Sleep -Milliseconds 900
                $export = Named 'Export as Markdown…'
                $item = $AE::FromHandle($noto.Hwnd).FindFirst($Scope::Descendants, $export)
                if (-not $item) { $item = $AE::RootElement.FindFirst($Scope::Descendants, [System.Windows.Automation.AndCondition]::new($export, [System.Windows.Automation.PropertyCondition]::new($AE::ProcessIdProperty, $noto.Pid))) }
                if (-not $item) { throw 'the folder''s menu has no Export as Markdown' }
                $item.GetCurrentPattern($Invoke).Invoke()
                # The export's picker is filled in now and confirmed later by one posted click: Answer-Dialog does both at
                # once, and looking its controls up during the backup would take too much of it.
                if (-not (Until { [bool](Dialog-Of $noto.Hwnd) } 15)) { throw "the export's folder picker did not open for the drawer ($(Dialogs-Seen))" }
                Start-Sleep -Milliseconds 700
                $dialog = Dialog-Of $noto.Hwnd; $dialogHwnd = [IntPtr]$dialog.Current.NativeWindowHandle
                $all = @($dialog.FindAll($Scope::Descendants, [System.Windows.Automation.Condition]::TrueCondition))
                $box = $all | Where-Object { $_.Current.AutomationId -in '1001', '1148', '1152' -and $_.Current.Name -notlike 'Address*' } | Select-Object -First 1
                $ok = $all | Where-Object { $_.Current.AutomationId -eq '1' -and $_.Current.Name -eq 'Select Folder' } | Select-Object -First 1
                if (-not $box -or -not $ok) { throw 'the export''s picker has no name box or no Select Folder button' }
                [NotoVal.DialogText]::Set([IntPtr]$box.Current.NativeWindowHandle, $out)
                $okHwnd = [IntPtr]$ok.Current.NativeWindowHandle

                Click-Settings
                $file = Join-Path $out 'while-exporting.notobackup'; $partial = "$file.partial"
                Press 'BackupButton'
                if (-not (Until { [bool](Dialog-Of (Settings-Hwnd)) } 15)) { throw 'Settings'' own save dialog did not open beside the export''s picker' }
                $null = Answer-Dialog $file -OwnerHwnd (Settings-Hwnd) -NotoPid $noto.Pid
                if (-not (Until { [IO.File]::Exists($partial) } 20 5)) { throw 'the backup was not seen being written' }
                [NotoVal.DialogText]::Click($okHwnd)
                # Reached when the picker has closed, so the export has been asked for, at least 300 ms before the backup ended.
                $sw = [Diagnostics.Stopwatch]::StartNew(); $closed = -1; $during = -1
                while ($sw.ElapsedMilliseconds -lt 15000 -and -not $proc.HasExited) {
                    if ($closed -lt 0 -and -not [NotoVal.Win32]::IsWindow($dialogHwnd)) { $closed = $sw.ElapsedMilliseconds }
                    if ([IO.File]::Exists($partial)) { $during = $sw.ElapsedMilliseconds } elseif ($closed -ge 0 -and $sw.ElapsedMilliseconds -gt $closed + 2000) { break }
                    Start-Sleep -Milliseconds 10
                }
                $timing = "picker closed at $closed ms, backup still writing at $during ms after Select Folder (-1: not seen)"
                if ($proc.HasExited) {
                    $failures = Join-Path $data 'failures.txt'
                    Add-Result $run 'DS-3 an export confirmed while Settings backs up: Noto goes on running' $false "Noto ended with exit code $($proc.ExitCode) (0x$('{0:X8}' -f $proc.ExitCode)); $timing; failure record: $(if (Test-Path $failures) { (Get-Content $failures) -join ' / ' } else { 'none' })"
                }
                elseif ($closed -lt 0 -or $during -lt $closed + 300) { throw "the export was not confirmed during the backup ($timing); try a larger -PictureMegabytes" }
                else { Add-Result $run 'DS-3 an export confirmed while Settings backs up: Noto goes on running' $true "$timing; status='$(Text-Of 'StatusText')' notice='$(Text-Of 'NoticeText')'" }
            }

            Case 'DS-2' -Heavy {
                $editor = Begin-Editing 'the note as backed up'
                Open-Settings 'Data'
                $backup = Join-Path $out 'small.notobackup'
                Make-Backup $backup
                Add-Pictures                           # after the backup to restore, which stays small
                $confirm = Ask-Restore $backup
                $late = "LATE $([guid]::NewGuid().ToString('N'))"; $old = $noto.Pid; $backups = Join-Path $data 'backups'
                $writing = { [IO.Directory]::Exists($backups) -and [IO.Directory]::GetFiles($backups, 'before-restore-*.partial').Count -gt 0 }
                $confirm.Invoke()
                # The archive is opened once the database has been copied into it, so text from here on is after the copy.
                if (-not (Until $writing 20 5)) { throw 'the safety backup was not seen being written' }
                $editor.SetValue($late)
                $held = $editor.Current.Value -eq $late; $during = [bool](& $writing)
                if (-not $held -or -not $during) { throw "the text did not reach the editor while the safety backup was written (in the editor=$held, still writing=$during); try a larger -PictureMegabytes" }
                $new = Find-Restarted $old 40
                if (-not $new) { throw 'Noto did not start again after the restore' }
                $saves = @($log.Lines($old) | Where-Object { $_ -match 'Noto\.Save completed' }).Count; $trace = @($log.Lines($old) | Where-Object { $_ -match 'Noto\.Portability' }) -join ' | '
                $script:noto = $new
                $restored = Notes-With $late
                $safety = Get-ChildItem $backups -Filter 'before-restore-*.notobackup' | Sort-Object LastWriteTime | Select-Object -Last 1
                if (-not $safety -or (Notes-With 'the note as backed up') -ne 1) { throw "the restore did not finish as expected (safety backup=$([bool]$safety))" }
                $copy = Join-Path $out 'safety'; New-Item -ItemType Directory $copy | Out-Null
                $zip = [System.IO.Compression.ZipFile]::OpenRead($safety.FullName)
                try { [System.IO.Compression.ZipFileExtensions]::ExtractToFile($zip.GetEntry('noto.db'), (Join-Path $copy 'noto.db')) } finally { $zip.Dispose() }
                $kept = Notes-With $late $copy
                Add-Result $run 'DS-2 text entered while the safety backup is written is in the restored workspace or in that backup' ($restored + $kept -gt 0) "in the restored workspace=$restored, in $($safety.Name)=$kept; saves by the old Noto=$saves; trace: $trace"
            }

            Case 'DS-5' {
                $editor = Begin-Editing 'the note as backed up'
                Open-Settings 'Data'
                $backup = Join-Path $out 'small.notobackup'
                Make-Backup $backup
                $confirm = Ask-Restore $backup
                $marker = Join-Path $data 'restore-pending.json'; $old = $noto.Pid
                Initialize-NotoSqlite $NotoExe
                $db = Join-Path $data 'noto.db'; Assert-UnderRun $run $db
                $lock = [Microsoft.Data.Sqlite.SqliteConnection]::new("Data Source=$db;Pooling=False"); $lock.Open()
                $sql = { param($text) $cmd = $lock.CreateCommand(); $cmd.CommandText = $text; [void]$cmd.ExecuteNonQuery(); $cmd.Dispose() }
                $locked = $false
                try {
                    & $sql 'BEGIN IMMEDIATE'; $locked = $true
                    $editor.SetValue('cannot be saved yet')
                    try { $confirm.Invoke() } catch { Write-Host "  DS-5: confirming: $($_.Exception.Message)" }   # the UI thread waits 5 s for the lock
                    # Three outcomes: the close is cancelled, Noto closes all the same, or the restore did not go ahead at all.
                    $null = Until { -not (Alive) -or (Trace-Text) -match 'quit-cancelled|Noto\.Instance shutting-down' } 40 250
                    $trace = Trace-Like 'Portability|quit-cancelled|shutting-down'
                    if (-not (Alive) -or $trace -match 'shutting-down') { throw "Noto closed although its note could not be saved, so no restart was cancelled: $trace" }
                    if ((Notes-With 'cannot be saved yet') -ne 0) { throw 'the note was saved in spite of the lock' }
                    $cancelled = $trace -match 'quit-cancelled'; $armed = Test-Path $marker
                    if ($armed -and -not $cancelled) { throw "the restore is armed but the restart was not seen cancelled within 40 s: $trace" }
                }
                finally { if ($locked) { try { & $sql 'ROLLBACK' } catch { } }; $lock.Dispose() }
                $notice = Text-Of 'NoteNoticeText'
                Add-Result $run 'DS-5 the open note cannot be saved and the restart is cancelled: no restore stays armed' (-not $armed) "restart cancelled=$cancelled restore-pending.json=$armed notice='$notice'; trace: $trace"

                $newer = "NEWER $([guid]::NewGuid().ToString('N'))"
                $editor.SetValue($newer)
                if (-not (Until { (Notes-With $newer) -eq 1 } 15 250)) { throw "the work after the lock was not saved (notice '$(Text-Of 'NoteNoticeText')')" }
                $clean = Stop-Noto $noto
                $again = Find-Restarted $old 10; $byItself = [bool]$again
                if ($again) { $script:noto = $again } else { Begin-Noto }
                $left = Notes-With $newer
                Add-Result $run 'DS-5 work done after the cancelled restart is still there after the next close and start' ($left -eq 1) "notes with the newer text=$left, with the backup's=$(Notes-With 'the note as backed up'); clean close=$clean, Noto started itself again=$byItself, status='$(Text-Of 'StatusText')'"
            }
        }
        finally {
            try { Stop-CaseNoto } catch { Write-Host "  stopping Noto: $($_.Exception.Message)" }
            $null = Stop-RunProcesses $run
            $back = Until { Is-Whole } 60
            $how = if ($back) { '' } else { "not whole after 60 s ($(Areas)); $(Restore-WorkArea)" }
            Add-Result $run 'hygiene: every display''s work area is as it was before the run' $back "before=$($whole -join ' ; ') after=$(Areas) $how"
        }
    }
}
finally {
    # For a run that ended outside its body: nothing left reserved, and never reported as a pass.
    if (-not (Until { Is-Whole } 10)) {
        $null = Stop-RunProcesses $run
        Write-Host "  [FAIL] the work area was not whole at the end: $(Restore-WorkArea)"
        if ($code -eq 0) { $code = 1 }
    }
    @($log.All()) | Set-Content (Join-Path $run.Root 'trace.txt')
    $log.Dispose()
}
exit $code
