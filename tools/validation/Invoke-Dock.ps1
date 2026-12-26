#Requires -Version 7.4
<#
.SYNOPSIS
  Dock mode (#203, #385; ADR-007 §4, "Dock mode"): Noto reserving its screen edge as an application desktop toolbar, and
  the work area given back exactly, however Noto stops holding it.

.DESCRIPTION
  One isolated data root, Dark, with no folder. Noto, the target app and every helper are started by the shell, on a
  temporary virtual desktop; the real data folders are checked unchanged. Dock is switched by Dock to the edge in
  More, through UI Automation. The chord reaches Noto only while one of this run's windows is in front, and every foreground
  claim is bracketed by negative controls.

  THE WORK AREA IS THE WHOLE DESKTOP'S, not the temporary virtual desktop's: while Noto is docked, the user's own
  maximised windows are narrower too, and widen again after. So every display's work area is recorded before anything
  starts; whatever happens, the run ends by stopping Noto and waiting up to 60 s for it to be whole. If it is not, that
  is a FAILED check, and the space is then taken back by the documented calls (Restore-WorkArea). Every "whole again" is
  every display's work area, exactly as recorded.

    1  off by default: the work area is untouched, the drawer floats over a maximised window, and the window's four
       corners are not the drawer
    2  the toggle docks: the work area is smaller by exactly the drawer's width, on its edge only; the window keeps its
       width and is flush with the edge, the work area's full height; the setting is stored; the four corners are the
       drawer's own surface (square, no inset); a window maximised now sits beside Noto, not under it
    3  docked, a click in another app does not hide Noto and the strip is kept; the chord brings Noto forward, and the
       chord again hides it: the strip goes back while it is hidden; the chord shows it: the same strip, the same place
    4  the side changed while docked (Settings, Sidebar, Side): the old edge's strip goes back and the same width is
       held on the other edge; and back
    5  the toggle undocks: whole again, the drawer where it was, floating at once (corners not the drawer), and a window
       maximised now takes the whole work area
    6  ten times on and off: the same strip every time, whole every time, nothing leaked
    7  closed while docked: a clean exit, and whole again
    8  a start with Dock stored docks by itself: the toggle on, the same strip, the same place
    9  killed while docked (nothing in the process can catch it): whole again within 60 s, by Windows alone
    10 a start after the kill still docks (the setting was kept); undocked and closed, it is whole

  Not covered: two displays with Noto on the second, a display disconnected while docked, mixed DPI, an auto-hiding
  taskbar, a full-screen application, the tray's Quit (the same ReleaseResources path as 7). ADR-007 lists them.

.EXAMPLE
  pwsh -NoProfile -File tools/validation/Invoke-Dock.ps1 -NotoExe <frozen Release>\Noto.exe
#>
param([Parameter(Mandatory)] [string] $NotoExe)
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'NotoValidation.psm1') -Force
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing
if (-not ('NotoVal.Instance' -as [type])) { Add-Type -Path (Join-Path $PSScriptRoot 'helpers/single-instance.cs') }
if (-not ('NotoVal.Dock' -as [type])) {
    Add-Type -TypeDefinition @'
using System; using System.Collections.Generic; using System.Runtime.InteropServices;
namespace NotoVal {
    public static class Dock {
        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] struct MONITORINFO { public int cbSize; public RECT rcMonitor, rcWork; public uint dwFlags; }
        [StructLayout(LayoutKind.Sequential)] struct APPBARDATA { public int cbSize; public IntPtr hWnd; public uint uCallbackMessage; public uint uEdge; public RECT rc; public IntPtr lParam; }
        delegate bool MonitorEnumProc(IntPtr m, IntPtr dc, ref RECT r, IntPtr l);
        [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonitorEnumProc p, IntPtr l);
        [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFO mi);
        [DllImport("user32.dll", SetLastError = true)] static extern bool SystemParametersInfo(uint action, uint param, ref RECT rect, uint flags);
        [DllImport("shell32.dll")] static extern UIntPtr SHAppBarMessage(uint msg, ref APPBARDATA data);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h, ref POINT p);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
        static string Text(RECT r) { return r.L + "," + r.T + "," + r.R + "," + r.B; }

        // Every display's work area, "left,top,right,bottom" each, in Windows' order of the displays.
        public static string[] WorkAreas()
        {
            var list = new List<string>();
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr m, IntPtr dc, ref RECT r, IntPtr l) =>
            {
                var mi = new MONITORINFO(); mi.cbSize = Marshal.SizeOf(typeof(MONITORINFO)); GetMonitorInfo(m, ref mi);
                list.Add(Text(mi.rcWork)); return true;
            }, IntPtr.Zero);
            return list.ToArray();
        }

        // A window's client area on the screen: for a maximised framed window its sides and bottom are the work area's.
        public static RECT Client(IntPtr h)
        {
            RECT c; GetClientRect(h, out c); var p = new POINT(); ClientToScreen(h, ref p);
            return new RECT { L = p.X, T = p.Y, R = p.X + c.R, B = p.Y + c.B };
        }

        public static void RemoveBar(IntPtr h) { var d = new APPBARDATA(); d.cbSize = Marshal.SizeOf(typeof(APPBARDATA)); d.hWnd = h; SHAppBarMessage(1, ref d); }   // ABM_REMOVE

        // SPI_SETWORKAREA for the display holding the rectangle, telling every window (SPIF_SENDCHANGE), nothing written to the profile.
        public static bool SetWorkArea(string area)
        {
            string[] v = area.Split(',');
            var r = new RECT { L = int.Parse(v[0]), T = int.Parse(v[1]), R = int.Parse(v[2]), B = int.Parse(v[3]) };
            return SystemParametersInfo(0x002F, 0, ref r, 0x0002);
        }
    }
}
'@
}

# First, before anything is created or started: what the desktop must be given back.
$whole = [string[]][NotoVal.Dock]::WorkAreas()
$NotoExe = (Resolve-Path $NotoExe).Path

$run = New-ValidationRun 'dock' -NotoExe $NotoExe
Write-Host "run $($run.Id)  exe $NotoExe"
Write-Host "  work areas before: $($whole -join ' ; ')"
$whole | Set-Content (Join-Path $run.Root 'work-areas-before.txt')
$AE = [System.Windows.Automation.AutomationElement]
$Scope = [System.Windows.Automation.TreeScope]
$noto = $null
$bars = [System.Collections.Generic.List[IntPtr]]::new()   # every Noto window this run had, for Restore-WorkArea

function Fg { [NotoVal.Win32]::GetForegroundWindow() }
function Ev { Get-WindowEvidence $noto }
function Trace-Mark { @($log.Lines($noto.Pid)).Count }
function Trace-Since([int] $Mark) { @($log.Lines($noto.Pid) | Select-Object -Skip $Mark) -join ' | ' }
function Until([scriptblock] $Condition, [double] $Seconds = 5) {
    $sw = [Diagnostics.Stopwatch]::StartNew()
    while ($sw.Elapsed.TotalSeconds -lt $Seconds) { if (& $Condition) { return $true }; Start-Sleep -Milliseconds 50 }
    [bool](& $Condition)
}
function Areas { [NotoVal.Dock]::WorkAreas() -join ' ; ' }
function Is-Whole { (Areas) -eq ($whole -join ' ; ') }
function Wait-Whole([int] $Seconds) {
    <# Milliseconds until every display's work area is as recorded, -1 if it is not within the time. #>
    $sw = [Diagnostics.Stopwatch]::StartNew()
    if (Until { Is-Whole } $Seconds) { [int]$sw.ElapsedMilliseconds } else { -1 }
}
function Restore-WorkArea {
    <#
      Only after a failed check: Windows was given its 60 s and Noto is gone. ABM_REMOVE for each window this run's Noto
      had, then, for a display still not whole, SPI_SETWORKAREA with the rectangle recorded before the run. Both are
      Windows' documented calls; the explorer is never restarted.
    #>
    foreach ($h in $bars) { [NotoVal.Dock]::RemoveBar($h) }
    if ((Wait-Whole 3) -ge 0) { return 'whole after ABM_REMOVE' }
    $now = [string[]][NotoVal.Dock]::WorkAreas()
    for ($i = 0; $i -lt $whole.Count; $i++) { if ($i -ge $now.Count -or $now[$i] -ne $whole[$i]) { [void][NotoVal.Dock]::SetWorkArea($whole[$i]) } }
    if ((Wait-Whole 3) -ge 0) { return 'whole after SPI_SETWORKAREA' }
    "STILL NOT WHOLE: $(Areas), was $($whole -join ' ; '). Sign out and in to give the space back"
}
function Find-In([IntPtr] $Hwnd, [string] $Id) { $AE::FromHandle($Hwnd).FindFirst($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::AutomationIdProperty, $Id)) }
function Find-ById([IntPtr] $Hwnd, [string] $Id) {
    if (-not (Until { $e = Find-In $Hwnd $Id; $e -and -not $e.Current.IsOffscreen } 10)) { throw "no visible element '$Id'" }
    Find-In $Hwnd $Id
}
function Is-DockOn {
    <# The tick in More, which is then closed again with Escape, sent only while Noto is in front. #>
    $on = (Get-NotoMoreItem $noto 'Dock to the edge').GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Current.ToggleState -eq [System.Windows.Automation.ToggleState]::On
    if ((Fg) -ne $noto.Hwnd) { throw 'Noto is not in front, so More cannot be closed with a key' }
    [NotoVal.Win32]::Keys(@([NotoVal.Win32]::Vk(0x1B, $false), [NotoVal.Win32]::Vk(0x1B, $true))); Start-Sleep -Milliseconds 400
    $on
}
function Set-Dock([bool] $On) {
    <# More's item, as a user's press changes it. It must stand the other way first, so every call is a real change. #>
    $p = (Get-NotoMoreItem $noto 'Dock to the edge').GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern)
    if (($p.Current.ToggleState -eq [System.Windows.Automation.ToggleState]::On) -eq $On) { throw "Dock is already $(if ($On) { 'on' } else { 'off' })" }
    $p.Toggle()
}
function Stored-Dock { Get-NotoScalar $run -Exe $NotoExe -DataRoot $data -Sql "SELECT Value FROM Settings WHERE Key = 'workspace.dock'" }
function Ctrl([string] $Label, [IntPtr] $Away) {
    $neg = Test-NegativeControl $run $Away
    $run.Controls.Add([pscustomobject]@{ Label = $Label; Refused = $neg.Refused; Detail = $neg.Detail })
    if (-not $neg.Refused) { Add-Invalid $run "$Label negative control was granted the foreground: $($neg.Detail)" }
}
function Noto-Front([string] $Label) {
    <# The real path: a click into the target app, then the chord, which shows a hidden Noto or brings a shown one forward. #>
    if ((Fg) -eq $noto.Hwnd) { return }
    $null = Set-ForegroundByKeyboard $target
    Ctrl "$Label before" $noto.Hwnd
    Send-ActivationChord -AllowedForeground $target.Hwnd
    if (-not (Until { (Fg) -eq $noto.Hwnd })) { throw "$Label - the chord did not bring Noto forward" }
    Ctrl "$Label after" $target.Hwnd
}
function Begin-Noto {
    $script:noto = Start-Noto $run -Exe $NotoExe -DataRoot $data
    $bars.Add($noto.Hwnd)
}
function Rect-Text($R) { "$($R.L),$($R.T),$($R.R),$($R.B)" }

# What the desktop must look like with Noto holding $Edge: $script:home_ (Noto's display's whole work area, as numbers) and
# $script:width (the drawer's width in pixels) are measured once, in case 1, before Dock is ever on.
function Areas-Docked([string] $Edge) {
    $mine = "$($home_.L),$($home_.T),$($home_.R),$($home_.B)"
    $left = if ($Edge -eq 'Left') { "$($home_.L + $width),$($home_.T),$($home_.R),$($home_.B)" } else { "$($home_.L),$($home_.T),$($home_.R - $width),$($home_.B)" }
    @($whole | ForEach-Object { if ($_ -eq $mine) { $left } else { $_ } }) -join ' ; '
}
function Placed([string] $Edge) {
    <# The visible frame: the drawer's width, flush with the display's own edge of the WHOLE work area, its full height. #>
    $e = Ev
    $l = if ($Edge -eq 'Left') { $home_.L } else { $home_.R - $width }
    $e.WsVisible -and -not $e.Minimized -and $e.FrameLeft -eq $l -and $e.FrameRight -eq $l + $width -and $e.FrameTop -eq $home_.T -and $e.FrameBottom -eq $home_.B
}
function Docked([string] $Edge, [double] $Seconds = 5) { Until { (Areas) -eq (Areas-Docked $Edge) -and (Placed $Edge) } $Seconds }
function State { $e = Ev; "work=$(Areas) frame=$($e.Frame) visible=$($e.WsVisible) width=$width" }

function Screen-Pixel([int] $X, [int] $Y) {
    $b = New-Object System.Drawing.Bitmap 1, 1
    try { $g = [System.Drawing.Graphics]::FromImage($b); try { $g.CopyFromScreen($X, $Y, 0, 0, $b.Size) } finally { $g.Dispose() }; $b.GetPixel(0, 0) } finally { $b.Dispose() }
}
function Distance([System.Drawing.Color] $a, [System.Drawing.Color] $b) { [Math]::Max([Math]::Abs($a.R - $b.R), [Math]::Max([Math]::Abs($a.G - $b.G), [Math]::Abs($a.B - $b.B))) }
function Corner-Pixels {
    <# The screen at the window's four corners, whether the window is shown or not. #>
    $e = Ev
    @(@($e.FrameLeft, $e.FrameTop), @(($e.FrameRight - 1), $e.FrameTop), @($e.FrameLeft, ($e.FrameBottom - 1)), @(($e.FrameRight - 1), ($e.FrameBottom - 1)) | ForEach-Object { Screen-Pixel $_[0] $_[1] })
}
function Corners {
    <# The window's four corner pixels, and the drawer's surface, read well inside its left side half way down (floating or not: the inset, 8, is less). #>
    $e = Ev; $dpi = ($run.Machine.Displays | Where-Object { $e.FrameLeft -ge $_.Left -and $e.FrameLeft -lt $_.Left + $_.Width } | Select-Object -First 1).Dpi
    [pscustomobject]@{
        Surface = Screen-Pixel ($e.FrameLeft + [int](14 * $dpi / 96)) ([int](($e.FrameTop + $e.FrameBottom) / 2))
        At = @(Corner-Pixels)
    }
}
function Corner-Text($C) { "corners=$(($C.At | ForEach-Object { $_.Name }) -join ',') drawer=$($C.Surface.Name)" }
function Corners-Drawer($C) { @($C.At | Where-Object { (Distance $_ $C.Surface) -gt 8 }).Count -eq 0 }
function Corners-Clear($C) { @($C.At | Where-Object { (Distance $_ $C.Surface) -le 16 }).Count -eq 0 }
function Maximize-Target {
    <# Maximised afresh, so what it fills is what Windows gives a window maximised now. Only this run's own window. #>
    [void][NotoVal.Dock]::ShowWindow($target.Hwnd, 9); Start-Sleep -Milliseconds 300   # SW_RESTORE
    [void][NotoVal.Dock]::ShowWindow($target.Hwnd, 3); Start-Sleep -Milliseconds 700   # SW_MAXIMIZE
}
function Target-Fills([int] $Left, [int] $Right) { $c = [NotoVal.Dock]::Client($target.Hwnd); $c.L -eq $Left -and $c.R -eq $Right -and $c.B -eq $home_.B }
function Choose-Side([IntPtr] $Settings, [string] $Name) {
    <# Settings > Sidebar > Side, through UI Automation: expand, select the item by its name, collapse. No key or click. #>
    $box = Find-ById $Settings 'SideSetting'
    $box.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand(); Start-Sleep -Milliseconds 400
    $named = [System.Windows.Automation.PropertyCondition]::new($AE::NameProperty, $Name)
    $item = $box.FindFirst($Scope::Descendants, $named)
    if (-not $item) { $item = $AE::RootElement.FindFirst($Scope::Descendants, [System.Windows.Automation.AndCondition]::new($named, [System.Windows.Automation.PropertyCondition]::new($AE::ProcessIdProperty, $noto.Pid))) }
    if (-not $item) { throw "no item '$Name' in SideSetting" }
    $item.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select(); Start-Sleep -Milliseconds 300
    try { $box.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Collapse() } catch { }
}

$log = [NotoVal.DebugLog]::new()
$code = 1
try {
    $code = Invoke-IsolatedRun $run -Title 'Dock mode (#203, #385)' -Body {
        try {
            Assert-ChordFree $run
            if (@(Get-Process -Name Noto -ErrorAction SilentlyContinue).Count) { throw 'a Noto process is already running; close it and rerun' }
            # A strip some other process was still giving back when it was recorded would make the record wrong.
            if (-not (Is-Whole)) { throw "the work area changed by itself before Noto started: $($whole -join ' ; ') -> $(Areas)" }

            $data = Join-Path $run.Root 'data'; New-Item -ItemType Directory $data | Out-Null
            Begin-Noto
            if (-not (Stop-Noto $noto)) { throw 'the seeding start did not exit cleanly' }
            # Dark, over a maximised light window: the drawer's surface and what is behind it can be told apart.
            Set-NotoSetting $run -Exe $NotoExe -DataRoot $data -Key 'appearance.theme' -Value 'Dark'
            $script:target = Start-TargetApp $run
            Begin-Noto
            $null = Set-ForegroundByKeyboard $target                  # floating, Noto hides when another app is clicked
            if (-not (Until { -not (Ev).WsVisible })) { throw 'the floating Noto did not hide on losing activation' }
            Maximize-Target
            $behind = @(Corner-Pixels)
            Noto-Front '1'
            Start-Sleep -Milliseconds 500                             # the slide (167 ms) has ended

            # 1 - off by default, floating
            $e = Ev
            $script:home_ = [pscustomobject]@{ L = $e.WorkLeft; T = $e.WorkTop; R = $e.WorkRight; B = $e.WorkBottom }
            $script:width = $e.FrameRight - $e.FrameLeft
            Add-Result $run '1  off by default: the drawer at the right edge, every work area untouched' (-not (Is-DockOn) -and (Is-Whole) -and (Test-DockedAt $e 'Right') -and (Placed 'Right')) (State)
            Add-Result $run '1  floating, a maximised window goes under it, over the whole work area' (Target-Fills $home_.L $home_.R) "target=$(Rect-Text ([NotoVal.Dock]::Client($target.Hwnd)))"
            $floating = Corners
            if (@($behind | Where-Object { (Distance $_ $floating.Surface) -le 16 }).Count) { Add-Invalid $run "1  what is behind a corner is the drawer's own colour ($(($behind | ForEach-Object { $_.Name }) -join ',') vs $($floating.Surface.Name)); nothing to tell apart" }
            Add-Result $run '1  floating, the window''s four corners are not the drawer' (Corners-Clear $floating) (Corner-Text $floating)

            # 2 - docked
            $m = Trace-Mark
            Set-Dock $true
            $docked = Docked 'Right'
            Add-Result $run '2  docked: the work area is smaller by exactly the drawer''s width, on its edge only' ((Areas) -eq (Areas-Docked 'Right')) "$(State) expected=$(Areas-Docked 'Right'); trace: $(Trace-Since $m)"
            Add-Result $run '2  the window is flush with the edge, its width kept, the work area''s full height' ($docked -and (Placed 'Right')) (State)
            Add-Result $run '2  the toggle is on and the setting stored' ((Is-DockOn) -and (Until { (Stored-Dock) -eq 'True' })) "stored=$(Stored-Dock)"
            Start-Sleep -Milliseconds 500
            $square = Corners
            Add-Result $run '2  docked, the four corners are the drawer''s own surface (square, no inset)' ((Corners-Drawer $square) -and (Distance $square.Surface $floating.Surface) -le 8) "$(Corner-Text $square); floating drawer=$($floating.Surface.Name)"
            $null = Set-ForegroundByKeyboard $target
            Maximize-Target
            Add-Result $run '2  a window maximised now sits beside Noto, not under it' (Until { Target-Fills $home_.L ($home_.R - $width) } 3) "target=$(Rect-Text ([NotoVal.Dock]::Client($target.Hwnd))) $(State)"

            # 3 - losing activation, and the chord
            Start-Sleep -Milliseconds 1000                            # a hide, if one was coming, has come
            Add-Result $run '3  docked, a click in another app does not hide Noto; the strip is kept' ((Fg) -eq $target.Hwnd -and (Docked 'Right' 0)) "target in front=$((Fg) -eq $target.Hwnd) $(State)"
            Noto-Front '3 forward'                                    # throws unless Noto comes in front
            Add-Result $run '3  the chord from another app brings the docked Noto forward, in place' (Docked 'Right' 1) (State)
            $m = Trace-Mark
            Send-ActivationChord -AllowedForeground $noto.Hwnd
            $hidden = Until { -not (Ev).WsVisible }
            $ms = Wait-Whole 5
            Add-Result $run '3  the chord hides the docked Noto and the strip goes back while it is hidden' ($hidden -and $ms -ge 0 -and -not (Ev).WsVisible) "hidden=$hidden whole in $ms ms $(State); trace: $(Trace-Since $m)"
            $m = Trace-Mark
            Noto-Front '3 show'
            Add-Result $run '3  the chord shows it again: the same strip, the same place, still docked' ((Docked 'Right') -and (Is-DockOn)) "$(State); trace: $(Trace-Since $m)"

            # 4 - the side, while docked
            Invoke-NotoMore $noto 'Settings'
            if (-not (Until { (Get-NotoSettingsHwnd $noto) -ne [IntPtr]::Zero } 10)) { throw '4 - Settings did not open' }
            $settings = Get-NotoSettingsHwnd $noto
            $page = (Find-ById $settings 'SettingsNav').FindFirst($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::NameProperty, 'Sidebar'))
            if (-not $page) { throw '4 - no Settings page named Sidebar' }
            $page.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
            $m = Trace-Mark
            Choose-Side $settings 'Left'
            Add-Result $run '4  Side: Left while docked: the right strip goes back, the same width is held on the left' (Docked 'Left') "$(State) expected=$(Areas-Docked 'Left'); trace: $(Trace-Since $m)"
            $m = Trace-Mark
            Choose-Side $settings 'Right'
            Add-Result $run '4  ... and back to the right' (Docked 'Right') "$(State); trace: $(Trace-Since $m)"
            [void][NotoVal.Win32]::PostMessage($settings, 0x0010, [IntPtr]::Zero, [IntPtr]::Zero)   # its title bar's close
            if (-not (Until { (Get-NotoSettingsHwnd $noto) -eq [IntPtr]::Zero })) { throw '4 - Settings did not close' }

            # 5 - undocked, by the toggle of the Noto in front
            Noto-Front '5'
            $m = Trace-Mark
            Set-Dock $false
            $ms = Wait-Whole 5
            Add-Result $run '5  undocked: the work area is exactly as it was, the drawer in its place' ($ms -ge 0 -and (Until { Placed 'Right' }) -and (Until { (Stored-Dock) -eq 'False' })) "whole in $ms ms stored=$(Stored-Dock) $(State); trace: $(Trace-Since $m)"
            Maximize-Target                                           # may take activation, which hides a floating Noto
            Add-Result $run '5  a window maximised now takes the whole work area again' (Until { Target-Fills $home_.L $home_.R } 3) "target=$(Rect-Text ([NotoVal.Dock]::Client($target.Hwnd)))"
            Noto-Front '5 corners'
            Start-Sleep -Milliseconds 500
            $again = Corners
            Add-Result $run '5  floating again: the four corners are not the drawer' ((Corners-Clear $again) -and (Distance $again.Surface $floating.Surface) -le 8) (Corner-Text $again)

            # 6 - ten times
            $wrong = [System.Collections.Generic.List[string]]::new()
            foreach ($i in 1..10) {
                Set-Dock $true; if (-not (Docked 'Right')) { $wrong.Add("$i on: $(State)") }
                Set-Dock $false; if ((Wait-Whole 5) -lt 0 -or -not (Placed 'Right')) { $wrong.Add("$i off: $(State)") }
            }
            Start-Sleep -Milliseconds 1000                            # a late re-reservation would show now
            Add-Result $run '6  ten times on and off: the same strip every time, whole every time, nothing leaked' ($wrong.Count -eq 0 -and (Is-Whole)) "wrong=[$($wrong -join ' | ')] $(State)"

            # 7 - closed while docked
            Set-Dock $true
            if (-not (Docked 'Right')) { throw "7 - Noto did not dock: $(State)" }
            $clean = Stop-Noto $noto
            $ms = Wait-Whole 60
            Add-Result $run '7  closed while docked: a clean exit, the work area whole again' ($clean -and $ms -ge 0) "clean=$clean whole $ms ms after the exit, work=$(Areas)"

            # 8 - a start with Dock stored
            Begin-Noto
            $docked = Docked 'Right'; $where = State
            Noto-Front '8 front'   # to read the tick in More
            Add-Result $run '8  a start with Dock stored docks by itself: the toggle on, the same strip, the same place' ($docked -and (Is-DockOn)) $where

            # 9 - killed while docked. This run's own process, by pid and start time.
            $entry = $run.Started | Where-Object { $_.Pid -eq $noto.Pid } | Select-Object -Last 1
            if (-not (Test-StartedAlive $entry)) { throw '9 - Noto is not running' }
            if ((Areas) -ne (Areas-Docked 'Right')) { throw "9 - Noto holds no strip to lose: $(State)" }
            Stop-Process -Id $noto.Pid -Force
            $gone = Until { -not (Test-StartedAlive $entry) } 10
            $ms = Wait-Whole 60
            Add-Result $run '9  killed while docked: Windows gives the space back within 60 s' ($gone -and $ms -ge 0) "gone=$gone whole $ms ms after the kill, work=$(Areas)"
            if ($ms -lt 0) { throw '9 - the work area was not given back; stopped before docking again' }

            # 10 - after the kill
            Begin-Noto
            $docked = Docked 'Right'; $where = State
            Noto-Front '10 front'   # to read the tick in More
            Add-Result $run '10 a start after the kill still docks: the setting was kept' ($docked -and (Is-DockOn)) $where
            Set-Dock $false
            $ms = Wait-Whole 5
            Add-Result $run '10 undocked again: whole' ($ms -ge 0 -and (Until { Placed 'Right' })) "whole in $ms ms $(State)"
            Add-Result $run '10 closed undocked: a clean exit, still whole' ((Stop-Noto $noto) -and (Is-Whole)) "work=$(Areas)"
        }
        finally {
            # Whatever happened above: Noto stopped (asked first, so it can give the strip back), then the desktop checked.
            $left = @($run.Started | Where-Object { (Test-StartedAlive $_) -and $noto -and $_.Pid -eq $noto.Pid })
            if ($left.Count) { [void](Stop-Noto $noto) }
            $null = Stop-RunProcesses $run                            # a Noto whose start failed half way, too
            $ms = Wait-Whole 60
            $how = if ($ms -ge 0) { "whole in $ms ms" } else { "not whole after 60 s ($(Areas)); $(Restore-WorkArea)" }
            Add-Result $run 'hygiene: every display''s work area is as it was before the run' ($ms -ge 0) "before=$($whole -join ' ; ') after=$(Areas) $how"
        }
    }
}
finally {
    # The last word, for a run that ended before or outside its body: nothing left reserved, and never reported as a pass.
    if ((Wait-Whole 60) -lt 0) {
        $null = Stop-RunProcesses $run
        Write-Host "  [FAIL] the work area was not whole at the end: $(Restore-WorkArea)"
        if ($code -eq 0) { $code = 1 }
    }
    @($log.All()) | Set-Content (Join-Path $run.Root 'trace.txt')
    $log.Dispose()
}
exit $code
