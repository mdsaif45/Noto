#Requires -Version 7.4
<#
.SYNOPSIS
  Slice 1.3 and F2 motion: the whole drawer sliding in from its edge and back out, a hide reversed by a show, a surface
  entering in its direction, reduced motion, the window never moving, and the desktop, not an empty frame, wherever
  the sliding drawer has not yet covered.

.DESCRIPTION
  One isolated data root seeded with a folder. Noto, the target app and every helper are started by the shell, on a
  temporary virtual desktop; the real data folders are checked unchanged. Chords reach Noto only while one of this
  run's windows is in front, and every foreground claim is bracketed by negative controls. Evidence: Noto's
  Noto.Motion trace lines (start, done, reversed, skipped; never content), the window's own geometry sampled through
  each transition, and its visibility.

  Windows' "Animation effects" setting is READ, never changed: the run proves whichever path the machine is on (the
  other is covered by the unit tests), and says which.

    1  show: the drawer enters (start, then done after about its 167 ms) or, with animation effects off, is shown at
       once (skipped); the window's frame is docked and identical at every sample through the transition
    2  hide: the drawer leaves first, over its 83 ms, and the window is hidden only when it has (start, done
       hidden=True, then not visible); off, hidden at once with no exit
    3  a show during the hide reverses it: the window is never hidden, it is in front, and the stale completion hides
       nothing (animations on only)
    4  surfaces: entering a folder slides in going forward, Escape back going back; Escape is pressed only once the
       note list holds keyboard focus (where Escape goes back), otherwise the run is INVALID, not failed
    5  the hide's two saves (animations on): unsaved text is saved before the exit starts, text typed during the exit
       is saved by a second save when it completes, and a Ctrl+W during the exit starts no second hide; one exit, one
       completion, no write after the window is hidden. Off: hidden at once by the one save, no exit, no completion
    6  a failed second save (animations on): the note is in the recycle bin, text typed during the exit cannot be
       saved, so the content comes back, the window stays shown and in front with the editor's notice and the text,
       and the editor still types; with the note restored, the next hide completes (never stuck Hiding) and saves.
       Off: the failed save keeps the window shown at once, with no exit and no completion to wait for
    7  F2, in Light and in Dark: four screen points, each sampled as fast as the screen can be read through a show and
       a hide. The drawer is a floating card inside its window (D10, #393): DrawerFloatInset of see-through room, then
       a 1 px rim and the card, with a soft shadow around it. So:
         the window's outermost column and its top rows are ONLY ever the desktop, at rest too: a white or black fill
           (an empty frame), a window outline or a light top strip shows there first, and nothing of the drawer may;
         the card's far side and its top rows are the desktop first, then the drawer once it has slid in; the drawer
           first, then the desktop once it has slid out. Between the two only the card's own edge may pass (its shadow,
           the desktop darkened by no more than ElevationShadow's alpha, and its rim), for at most three frames.
       Noto is restarted for each theme. Animations on only
    8  F2, in Light and in Dark: a start, read at the same four points from just before it until 4 s after: the same
       rules, and Noto traces "presented reason=drawn". A start that showed its window before drawing it (black, with a
       frame line, for about half a second: the owner's recording, 2026-11-10) breaks them. Animations on only
    9  #337: switching the editing card (animations on only): Noto traces the cards' motion, a move of the cards below
       (start kind=card-move) and a fade of the card's content (start kind=card-fade), and their durations are within the
       tokens' values (the move at most 167 ms, the fade at most 83 ms, neither zero)
    The database is read in this process, read-only, every few milliseconds through a hide (Noto's database is in WAL
    mode, so the reader never blocks Noto's write).

.EXAMPLE
  pwsh -NoProfile -File tools/validation/Invoke-Motion.ps1 -NotoExe <frozen Release>\Noto.exe
#>
param([Parameter(Mandatory)] [string] $NotoExe)
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'NotoValidation.psm1') -Force
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
if (-not ('NotoVal.Instance' -as [type])) { Add-Type -Path (Join-Path $PSScriptRoot 'helpers/single-instance.cs') }
Add-Type -AssemblyName System.Drawing
if (-not ('NotoVal.Spi' -as [type])) {
    Add-Type -Namespace NotoVal -Name Spi -MemberDefinition '[System.Runtime.InteropServices.DllImport("user32.dll")] public static extern bool SystemParametersInfo(uint action, uint param, ref bool value, uint ini);'
}
$NotoExe = (Resolve-Path $NotoExe).Path

$run = New-ValidationRun 'motion'
Write-Host "run $($run.Id)  exe $NotoExe"
$AE = [System.Windows.Automation.AutomationElement]
$Scope = [System.Windows.Automation.TreeScope]
$FolderId = '01J0000000000000000000F0M1'
$NoteId = '01J0000000000000000000N0M1'
$Original = 'Motion validation note'

function Fg { [NotoVal.Win32]::GetForegroundWindow() }
function Ev { Get-WindowEvidence $noto }
function Trace-Mark { @($log.Lines($noto.Pid)).Count }
function Trace-Lines([int] $Mark) { @($log.Lines($noto.Pid) | Select-Object -Skip $Mark) }
function Trace-Since([int] $Mark) { (Trace-Lines $Mark) -join ' | ' }
function Until([scriptblock] $Condition, [int] $Seconds = 5) {
    $deadline = (Get-Date).AddSeconds($Seconds)
    while ((Get-Date) -lt $deadline) { if (& $Condition) { return $true }; Start-Sleep -Milliseconds 20 }
    [bool](& $Condition)
}
function Stamp([string] $Line) { if ($Line -match '^(\d\d:\d\d:\d\d\.\d\d\d) ') { [TimeSpan]::ParseExact($Matches[1], 'hh\:mm\:ss\.fff', $null) } }
function First([int] $Mark, [string] $Pattern) { Trace-Lines $Mark | Where-Object { $_ -match $Pattern } | Select-Object -First 1 }
function Animations-On { $on = $false; [void][NotoVal.Spi]::SystemParametersInfo(0x1042, 0, [ref]$on, 0); $on }   # SPI_GETCLIENTAREAANIMATION
function Chord-Now([IntPtr] $Allowed) {
    <# Ctrl+Alt+Win+Space with no wait after it, only while the intended window is in front. #>
    if ((Fg) -ne $Allowed) { throw 'refusing to send the chord: the foreground window is not the intended one' }
    $down = @($VK.CTRL, $VK.ALT, $VK.LWIN) | ForEach-Object { [NotoVal.Win32]::Vk($_, $false) }
    $up = @($VK.LWIN, $VK.ALT, $VK.CTRL) | ForEach-Object { [NotoVal.Win32]::Vk($_, $true) }
    [NotoVal.Win32]::Keys(@($down) + @([NotoVal.Win32]::Vk($VK.SPACE, $false), [NotoVal.Win32]::Vk($VK.SPACE, $true)) + @($up))
}
function Press([int[]] $Mods, [int] $Key) {
    <# The inputs for one key with its modifiers, to be sent in one batch with others (Batch-Now). #>
    $rev = [int[]]$Mods.Clone(); [array]::Reverse($rev)
    @(@($Mods | ForEach-Object { [NotoVal.Win32]::Vk($_, $false) }) + @([NotoVal.Win32]::Vk($Key, $false), [NotoVal.Win32]::Vk($Key, $true)) + @($rev | ForEach-Object { [NotoVal.Win32]::Vk($_, $true) }))
}
function Batch-Now([object[]] $Inputs) {
    <# Keys sent as one batch, so the ones after the chord arrive while the content leaves; only while Noto is in front. #>
    if ((Fg) -ne $noto.Hwnd) { throw 'refusing keys: Noto is not the foreground window' }
    [NotoVal.Win32]::Keys(@($Inputs))
}
function Open-NoteReader {
    <# A read-only connection to this run's database, kept open so a hide can be sampled every few milliseconds. #>
    Initialize-NotoSqlite $NotoExe
    $c = [Microsoft.Data.Sqlite.SqliteConnection]::new("Data Source=$(Join-Path $data 'noto.db');Mode=ReadOnly"); $c.Open(); $c
}
function Note-Row($Conn) {
    $cmd = $Conn.CreateCommand(); $cmd.CommandText = 'SELECT Content, UpdatedAt FROM Notes WHERE Id = $n'; [void]$cmd.Parameters.AddWithValue('$n', $NoteId)
    $r = $cmd.ExecuteReader(); try { if ($r.Read()) { [pscustomobject]@{ Content = $r.GetString(0); UpdatedAt = $r.GetString(1) } } } finally { $r.Dispose(); $cmd.Dispose() }
}
function Watch-Note($Conn, [int] $Mark, [string] $EndPattern) {
    <# Every distinct (content, updated) state of the note from now until 300 ms after Noto traces $EndPattern (at most 4 s), in order. #>
    $states = [System.Collections.Generic.List[object]]::new(); $sw = [Diagnostics.Stopwatch]::StartNew(); $end = -1
    while ($sw.ElapsedMilliseconds -lt 4000) {
        $row = Note-Row $Conn
        if ($states.Count -eq 0 -or $states[$states.Count - 1].Content -ne $row.Content -or $states[$states.Count - 1].UpdatedAt -ne $row.UpdatedAt) { $states.Add($row) }
        if ($end -lt 0 -and (First $Mark $EndPattern)) { $end = $sw.ElapsedMilliseconds }
        if ($end -ge 0 -and $sw.ElapsedMilliseconds -gt $end + 300) { break }
        Start-Sleep -Milliseconds 5
    }
    , $states.ToArray()
}
function Writes($Before, [object[]] $States) {
    <# The writes after $Before, in order: each new UpdatedAt is one save that reached the database. #>
    $seen = @{}; @($States | Where-Object { $_.UpdatedAt -ne $Before.UpdatedAt -and -not $seen.ContainsKey($_.UpdatedAt) } | ForEach-Object { $seen[$_.UpdatedAt] = 1; $_ })
}
function Bin-Note([bool] $Binned) {
    $at = if ($Binned) { [DateTimeOffset]::UtcNow.ToString('O') } else { [DBNull]::Value }
    $null = Invoke-NotoSql $run -Exe $NotoExe -DataRoot $data -Sql "UPDATE Notes SET DeletedAt = `$t WHERE Id = `$n" -Parameters @{ '$t' = $at; '$n' = $NoteId }
}
function By-Id([string] $Id) { $AE::FromHandle($noto.Hwnd).FindFirst($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::AutomationIdProperty, $Id)) }
function First-Item([string] $ListId) { (By-Id $ListId).FindFirst($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::ControlTypeProperty, [System.Windows.Automation.ControlType]::ListItem)) }
function Editor-Text { $e = By-Id 'NoteEditor'; if ($e -and -not $e.Current.IsOffscreen) { $e.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).Current.Value } }
function Notice { $e = By-Id 'NoteNoticeText'; if ($e -and -not $e.Current.IsOffscreen) { $e.Current.Name } else { '' } }
function Count([int] $Mark, [string] $Pattern) { @(Trace-Lines $Mark | Where-Object { $_ -match $Pattern }).Count }
function Show-Noto([string] $Label) {
    <# From the target app in front, the chord brings Noto forward. #>
    $null = Set-ForegroundByKeyboard $target
    Ctrl "$Label before" $noto.Hwnd
    Chord-Now $target.Hwnd
    if (-not (Until { (Fg) -eq $noto.Hwnd })) { throw "$Label - the chord did not bring Noto forward" }
    Ctrl "$Label after" $target.Hwnd
    Start-Sleep -Milliseconds 400
}
function Ctrl([string] $Label, [IntPtr] $Away) {
    $neg = Test-NegativeControl $run $Away
    $run.Controls.Add([pscustomobject]@{ Label = $Label; Refused = $neg.Refused; Detail = $neg.Detail })
    if (-not $neg.Refused) { Add-Invalid $run "$Label negative control was granted the foreground: $($neg.Detail)" }
}
function Screen-Pixel([int] $X, [int] $Y) {
    $b = New-Object System.Drawing.Bitmap 1, 1
    try { $g = [System.Drawing.Graphics]::FromImage($b); try { $g.CopyFromScreen($X, $Y, 0, 0, $b.Size) } finally { $g.Dispose() }; $b.GetPixel(0, 0) } finally { $b.Dispose() }
}
function Distance([System.Drawing.Color] $a, [System.Drawing.Color] $b) { [Math]::Max([Math]::Abs($a.R - $b.R), [Math]::Max([Math]::Abs($a.G - $b.G), [Math]::Abs($a.B - $b.B))) }
function Sample-Column([int] $X, [int] $Y, [int] $Ms) {
    <# The screen pixel at (X, Y), read as fast as the screen can be read, for $Ms milliseconds. #>
    $sw = [Diagnostics.Stopwatch]::StartNew(); $out = [System.Collections.Generic.List[System.Drawing.Color]]::new()
    while ($sw.ElapsedMilliseconds -lt $Ms) { $out.Add((Screen-Pixel $X $Y)) }
    , $out.ToArray()
}
function To-Segment([System.Drawing.Color] $P, [double[]] $A, [double[]] $B) {
    <# How far a colour is from the blends of two others: the largest channel difference from the nearest of them. #>
    $c = [double[]]@($P.R, $P.G, $P.B); $dot = 0.0; $len = 0.0
    foreach ($i in 0..2) { $d = $B[$i] - $A[$i]; $dot += ($c[$i] - $A[$i]) * $d; $len += $d * $d }
    $t = if ($len -gt 0) { [Math]::Min(1.0, [Math]::Max(0.0, $dot / $len)) } else { 0.0 }
    (0..2 | ForEach-Object { [Math]::Abs($c[$_] - $A[$_] - $t * ($B[$_] - $A[$_])) } | Measure-Object -Maximum).Maximum
}
function Test-CardEdge([System.Drawing.Color] $P, [System.Drawing.Color] $Behind, $Card, [int] $Tolerance) {
    <#
      The card's own edge passing: its shadow over the desktop (the desktop darkened by at most the theme's shadow alpha),
      its rim, or a pixel the moving rim only half covers (a blend of the rim with what is on either side of it).
    #>
    $rim = [double[]]@($Card.Rim.R, $Card.Rim.G, $Card.Rim.B)
    if ((To-Segment $P $rim ([double[]]@($Card.Surface.R, $Card.Surface.G, $Card.Surface.B))) -le $Tolerance) { return $true }
    $full = [double[]]@($Behind.R, $Behind.G, $Behind.B)
    $dark = [double[]]@($full | ForEach-Object { $_ * (1 - $Card.ShadowAlpha) })
    if ((To-Segment $P $full $dark) -le $Tolerance) { return $true }
    foreach ($step in 0..4) {
        $under = [double[]]@($full | ForEach-Object { $_ * (1 - $Card.ShadowAlpha * $step / 4) })
        if ((To-Segment $P $under $rim) -le $Tolerance) { return $true }
    }
    $false
}
function Classify([System.Drawing.Color[]] $Samples, [System.Drawing.Color] $Behind, $Card, [double] $Ms, [int] $Tolerance = 8) {
    <#
      B: the desktop behind; S: the card's surface; E: the card's edge (Test-CardEdge); X: anything else. $Card is null for
      a point outside the card, where only B is not X. Runs collapsed, the X samples left out of them: "BBXES" -> "BES".
      One X is a sample straddling a frame; an empty frame lasts a frame and is several. EdgeMs: how long E was seen.
    #>
    $known = @{}
    $letters = @($Samples | ForEach-Object {
            $px = $_
            if (-not $known.ContainsKey($px.Name)) {
                $known[$px.Name] = if ((Distance $px $Behind) -le $Tolerance) { 'B' } elseif (-not $Card) { 'X' } elseif ((Distance $px $Card.Surface) -le $Tolerance) { 'S' } elseif (Test-CardEdge $px $Behind $Card $Tolerance) { 'E' } else { 'X' }
            }
            $known[$px.Name]
        })
    $odd = @(for ($i = 0; $i -lt $Samples.Count; $i++) { if ($letters[$i] -eq 'X') { $Samples[$i].Name } })
    $edge = @($letters | Where-Object { $_ -eq 'E' }).Count
    [pscustomobject]@{ Runs = ((($letters | Where-Object { $_ -ne 'X' }) -join '') -replace '(.)\1+', '$1'); Others = $odd.Count; Odd = ((@($odd) | Select-Object -Unique) -join ','); Count = $Samples.Count; EdgeMs = [Math]::Round($edge * $Ms / [Math]::Max(1, $Samples.Count), 1) }
}
$MaxEdgeMs = 50   # three frames at 60 Hz: the shadow, rim and first pixels are 10 px of the slide's last, slowest part (about 20 ms)
function Judge($C, [string] $Kind, [string] $Way) {
    <# The one rule for a point: outside the card the desktop alone; on it, the desktop, then the card's edge, then the card ("in"), or back ("out"; the card may be gone by the first sample). #>
    $pattern = if ($Kind -eq 'window') { '^B$' } elseif ($Way -eq 'in') { '^B[ES]*S$' } else { '^[SE]*B$' }
    $C.Runs -cmatch $pattern -and $C.Others -le 1 -and $C.EdgeMs -le $MaxEdgeMs
}
function Read-CardTokens([string] $Theme) {
    <# The floating card's own numbers, from the token files that ship beside the exe under test, so the points follow the build. #>
    $ui = Join-Path (Split-Path $NotoExe) 'Noto.UI'
    $find = { param($file, $name) ([xml](Get-Content -LiteralPath (Join-Path $ui $file) -Raw)).SelectNodes("//*[@*[local-name()='Key']='$name']") }
    $inset = @(& $find 'Tokens/Tokens.xaml' 'DrawerFloatInset')
    $shadow = @(& $find 'Themes/Colors.xaml' 'ElevationShadowColor' | Where-Object { $_.ParentNode.GetAttribute('Key', 'http://schemas.microsoft.com/winfx/2006/xaml') -eq $Theme })
    if ($inset.Count -ne 1 -or $shadow.Count -ne 1 -or $shadow[0].InnerText -notmatch '^#([0-9A-Fa-f]{2})[0-9A-Fa-f]{6}$') { throw "the floating card's tokens could not be read from $ui ($Theme)" }
    [pscustomobject]@{ InsetDip = [double]$inset[0].InnerText; ShadowAlpha = [Convert]::ToInt32($Matches[1], 16) / 255.0 }
}
function Card-Points($E, $Tokens) {
    <#
      Where the screen is read. Rows are candidates: each point is read on the row where the desktop behind differs most from
      the drawer, so the two can be told apart whatever the wallpaper. The empty part of the folder list for the columns.
    #>
    $display = $run.Machine.Displays | Where-Object { $E.FrameLeft -ge $_.Left -and $E.FrameLeft -lt $_.Left + $_.Width } | Select-Object -First 1
    $inset = [int][Math]::Round($Tokens.InsetDip * $display.Dpi / 96)
    $mid = [int](($E.FrameTop + $E.FrameBottom) / 2); $rows = @(-5..5 | ForEach-Object { $mid + 24 * $_ })
    [pscustomobject]@{
        # The card's surface and its rim, read at rest: the last inside the card's left edge, the other on it.
        SurfaceAt = @(($E.FrameLeft + $inset + 4), $mid); RimAt = @(($E.FrameLeft + $inset), $mid)
        Points = @(
            @{ Name = 'far side'; Kind = 'card'; X = $E.FrameLeft + $inset + 4; Rows = $rows },
            # A window frame would draw its outline here, and a resizable window's top sizing border a light strip on the
            # top rows (measured on the first F2 build, #145: FFFFFF and D1D4D5 in rows 1 to 3). Both are now outside the
            # card, and outside its shadow too (the inset is at least the blur plus the offset), so nothing is drawn there.
            @{ Name = 'outermost column'; Kind = 'window'; X = $E.FrameLeft; Rows = $rows },
            @{ Name = 'window top rows'; Kind = 'window'; X = $E.FrameLeft + $inset + 20; Rows = @($E.FrameTop, ($E.FrameTop + 1), ($E.FrameTop + 2)) },
            # The card's first rows under its rim, half way along: clear of the rounded corners.
            @{ Name = 'card top rows'; Kind = 'card'; X = [int](($E.FrameLeft + $E.FrameRight) / 2); Rows = @(($E.FrameTop + $inset + 1), ($E.FrameTop + $inset + 2)) })
    }
}
function Frames([int] $Count, [int] $EveryMs) { 1..$Count | ForEach-Object { $e = Ev; "$($e.WsVisible)|$($e.Frame)"; Start-Sleep -Milliseconds $EveryMs } }
function Send-ToNoto([int[]] $Mods, [int] $Key) {
    if ((Fg) -ne $noto.Hwnd) { throw 'refusing keys: Noto is not the foreground window' }
    $rev = [int[]]$Mods.Clone(); [array]::Reverse($rev)
    [NotoVal.Win32]::Keys(@(@($Mods | ForEach-Object { [NotoVal.Win32]::Vk($_, $false) }) + @([NotoVal.Win32]::Vk($Key, $false), [NotoVal.Win32]::Vk($Key, $true)) + @($rev | ForEach-Object { [NotoVal.Win32]::Vk($_, $true) })))
    Start-Sleep -Milliseconds 600
}

$log = [NotoVal.DebugLog]::new()
try {
    $code = Invoke-IsolatedRun $run -Title 'Slice 1.3: motion' -Body {
        Assert-ChordFree $run
        if (@(Get-Process -Name Noto -ErrorAction SilentlyContinue).Count) { throw 'a Noto process is already running; close it and rerun' }
        $animations = Animations-On
        Write-Host "  Windows animation effects: $(if ($animations) { 'on' } else { 'off' }) (read, not changed)"

        $data = Join-Path $run.Root 'data'; New-Item -ItemType Directory $data | Out-Null
        $first = Start-Noto $run -Exe $NotoExe -DataRoot $data
        if (-not (Stop-Noto $first)) { throw 'the seeding start did not exit cleanly' }
        $now = [DateTimeOffset]::UtcNow.ToString('O')
        $null = Invoke-NotoSql $run -Exe $NotoExe -DataRoot $data -Sql "INSERT INTO Folders (Id, Name, SortOrder, CreatedAt, UpdatedAt) VALUES (`$f, 'Validation', 1, `$t, `$t)" -Parameters @{ '$f' = $FolderId; '$t' = $now }
        # One note: case 4 needs a note list that can hold focus, cases 5 and 6 an editor and a row to watch.
        $null = Invoke-NotoSql $run -Exe $NotoExe -DataRoot $data -Sql "INSERT INTO Notes (Id, FolderId, Content, SortOrder, CreatedAt, UpdatedAt) VALUES (`$n, `$f, `$c, 1, `$t, `$t)" -Parameters @{ '$n' = $NoteId; '$f' = $FolderId; '$c' = $Original; '$t' = $now }
        $script:target = Start-TargetApp $run
        $script:noto = Start-Noto $run -Exe $NotoExe -DataRoot $data

        # Hidden first, so case 1 is a real show from hidden.
        $null = Set-ForegroundByKeyboard $target
        if (-not (Until { -not (Ev).WsVisible })) { throw 'Noto did not hide on losing activation' }

        # 1 - show
        $null = Set-ForegroundByKeyboard $target
        Ctrl '1 show before' $noto.Hwnd
        $m = Trace-Mark
        Chord-Now $target.Hwnd
        $frames = @(Frames 12 30)
        if (-not (Until { (Fg) -eq $noto.Hwnd })) { throw '1 - the chord did not bring Noto forward' }
        Ctrl '1 show after' $target.Hwnd
        $null = Until { (Trace-Since $m) -match 'done kind=enter|skipped kind=enter' } 3
        $visible = @($frames | Where-Object { $_ -like 'True|*' })
        $still = @($visible | Select-Object -Unique).Count -eq 1 -and (Test-DockedAt (Ev) 'Right')
        if ($animations) {
            $start = Stamp (First $m 'Noto\.Motion start kind=enter ms=167'); $done = Stamp (First $m 'Noto\.Motion done kind=enter')
            $took = if ($start -and $done) { ($done - $start).TotalMilliseconds } else { -1 }
            Add-Result $run '1  show: the drawer enters (start ms=167, then done)' ($took -ge 100 -and $took -le 2000) "took=$took ms; trace: $(Trace-Since $m)"
        }
        else {
            Add-Result $run '1  show, animation effects off: shown at once, no enter' ((Trace-Since $m) -match 'skipped kind=enter reason=animations-off' -and (Trace-Since $m) -notmatch 'start kind=enter') "trace: $(Trace-Since $m)"
        }
        Add-Result $run '1  the window never moves: docked, one frame rectangle at every visible sample' ($visible.Count -gt 0 -and $still) "samples=$($frames -join ' ; ')"

        # 2 - hide
        $m = Trace-Mark
        Chord-Now $noto.Hwnd
        Start-Sleep -Milliseconds 40
        $duringVisible = (Ev).WsVisible
        if ($animations) {
            # Noto hides the window and then traces "done", so the trace is read once that line has arrived, never at
            # the moment the window disappears (measured: read then, the line could still be missing).
            $done = Until { First $m 'done kind=exit step=HideNow hidden=True' } 3
            $hidden = -not (Ev).WsVisible
            $lines = Trace-Lines $m
            $startAt = [array]::IndexOf($lines, (First $m 'start kind=exit ms=83')); $doneAt = [array]::IndexOf($lines, (First $m 'done kind=exit step=HideNow hidden=True'))
            Add-Result $run '2  hide: the drawer leaves first, the window is hidden only when it has' ($duringVisible -and $done -and $hidden -and $startAt -ge 0 -and $doneAt -gt $startAt) "visible 40 ms in=$duringVisible start@$startAt done@$doneAt; trace: $(Trace-Since $m)"
        }
        else {
            $hidden = Until { -not (Ev).WsVisible } 3
            Add-Result $run '2  hide, animation effects off: hidden at once, no exit' ($hidden -and (Trace-Since $m) -notmatch 'start kind=exit') "trace: $(Trace-Since $m)"
        }

        # 3 - reversal
        if ($animations) {
            $null = Set-ForegroundByKeyboard $target
            Ctrl '3 before' $noto.Hwnd
            Chord-Now $target.Hwnd
            if (-not (Until { (Fg) -eq $noto.Hwnd })) { throw '3 - the chord did not bring Noto forward' }
            Start-Sleep -Milliseconds 600
            $m = Trace-Mark
            Chord-Now $noto.Hwnd            # hide: the content starts leaving
            Start-Sleep -Milliseconds 50
            Chord-Now $noto.Hwnd            # show, while it leaves
            $neverHidden = -not ((Frames 15 30) -like 'False|*')
            Add-Result $run '3  a show during the hide reverses it: never hidden, in front, the late completion hides nothing' ($neverHidden -and (Fg) -eq $noto.Hwnd -and (Trace-Since $m) -match 'Noto\.Motion reversed' -and (Trace-Since $m) -notmatch 'hidden=True') "trace: $(Trace-Since $m)"
            Ctrl '3 after' $target.Hwnd
        }

        # 4 - surfaces
        if ((Fg) -ne $noto.Hwnd) {
            $null = Set-ForegroundByKeyboard $target; Chord-Now $target.Hwnd
            if (-not (Until { (Fg) -eq $noto.Hwnd })) { throw '4 - the chord did not bring Noto forward' }
        }
        $list = $AE::FromHandle($noto.Hwnd).FindFirst($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::AutomationIdProperty, 'FolderList'))
        $row = $list.FindFirst($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::ControlTypeProperty, [System.Windows.Automation.ControlType]::ListItem))
        $row.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select(); $row.SetFocus(); Start-Sleep -Milliseconds 300
        $m = Trace-Mark; Send-ToNoto @($VK.CTRL) 0x28
        # Escape goes back from the note list. Entering a folder by Ctrl+Down leaves keyboard focus on the header (a
        # separate, pre-existing behaviour, the same before Slice 1), where Escape does nothing; so focus is put on the
        # note list's first row first, and the case is INVALID, not failed, if it is not there.
        $noteRow = if (Until { $l = By-Id 'NoteList'; $l -and -not $l.Current.IsOffscreen } 3) { First-Item 'NoteList' }
        if ($noteRow) { $noteRow.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select(); $noteRow.SetFocus(); Start-Sleep -Milliseconds 300 }
        $focused = $AE::FocusedElement
        if (-not ($noteRow -and [System.Windows.Automation.Automation]::Compare($focused, $noteRow))) {
            Add-Invalid $run "4  the note list does not hold keyboard focus before Escape: focus=$($focused.Current.ControlType.ProgrammaticName)|$($focused.Current.AutomationId)|$($focused.Current.Name)"
        }
        else {
            Send-ToNoto @() 0x1B
            $back = Until { $l = By-Id 'FolderList'; $l -and -not $l.Current.IsOffscreen } 3
            $expected = if ($animations) { 'start kind=surface forward=True[\s\S]*start kind=surface forward=False' } else { '^(?![\s\S]*start kind=surface)' }
            Add-Result $run '4  surfaces: forward into a folder, back out of it' ($back -and (Trace-Since $m) -match $expected) "back=$back; trace: $(Trace-Since $m)"
        }

        # 5 - the hide's two saves
        $row = First-Item 'FolderList'
        $row.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select(); $row.SetFocus(); Start-Sleep -Milliseconds 300
        Send-ToNoto @($VK.CTRL) 0x28
        $null = Until { $l = By-Id 'NoteList'; $l -and -not $l.Current.IsOffscreen } 3
        $noteRow = First-Item 'NoteList'
        $noteRow.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select(); $noteRow.SetFocus(); Start-Sleep -Milliseconds 300
        Send-ToNoto @() 0x0D
        if (-not (Until { $null -ne (Editor-Text) })) { throw '5 - the note did not open' }
        $text = "unsaved $([guid]::NewGuid().ToString('N').Substring(0, 6))"
        $editor = By-Id 'NoteEditor'
        $editor.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($text); $editor.SetFocus(); Start-Sleep -Milliseconds 300
        Send-ToNoto @($VK.CTRL) 0x23   # Ctrl+End: the caret after the text
        $reader = Open-NoteReader
        try {
            $before = Note-Row $reader   # the editor's text is unsaved: the row still holds the seeded note
            $m = Trace-Mark
            if ($animations -and (Animations-On)) {
                # The chord, then x, y, z and Ctrl+W, in one batch: all of it arrives while the content leaves.
                Batch-Now (@(Press @($VK.CTRL, $VK.ALT, $VK.LWIN) $VK.SPACE) + @(Press @() 0x58) + @(Press @() 0x59) + @(Press @() 0x5A) + @(Press @($VK.CTRL) 0x57))
                $states = Watch-Note $reader $m 'done kind=exit'
                $hidden = -not (Ev).WsVisible
                $writes = Writes $before $states
                $written = @($writes | ForEach-Object { $_.Content })
                $dismissAt = Stamp (First $m 'request=Dismiss action=None'); $doneAt = Stamp (First $m 'done kind=exit')
                Add-Result $run '5  exactly two saves: the unsaved text before the exit, the text typed during it when it completes' ($before.Content -eq $Original -and $writes.Count -eq 2 -and $written[0] -eq $text -and $written[1] -eq "${text}xyz" -and $hidden) "before=[$($before.Content)] writes=$($writes.Count) [$($written -join ' -> ')] hidden=$hidden; trace: $(Trace-Since $m)"
                Add-Result $run '5  input stays live through the exit: the typed text reached the editor and the database' ($written.Count -gt 0 -and $written[-1] -eq "${text}xyz") "last=[$(if ($written.Count) { $written[-1] })]"
                Add-Result $run '5  one exit, one completion; a Ctrl+W during the exit starts no second hide' ((Count $m 'start kind=exit') -eq 1 -and (Count $m 'done kind=exit step=HideNow hidden=True') -eq 1 -and $dismissAt -and $doneAt -and $dismissAt -le $doneAt -and (Count $m 'Noto\.Motion reversed') -eq 0) "dismiss=$dismissAt done=$doneAt; trace: $(Trace-Since $m)"
                $last = Note-Row $reader; Start-Sleep -Milliseconds 1500; $later = Note-Row $reader
                Add-Result $run '5  no write after the window is hidden (no third save)' ($later.Content -eq $last.Content -and $later.UpdatedAt -eq $last.UpdatedAt -and (Count $m 'start kind=exit') -eq 1) "updated=$($last.UpdatedAt) -> $($later.UpdatedAt)"
            }
            else {
                Chord-Now $noto.Hwnd
                $states = Watch-Note $reader $m 'request=Toggle action=Hide'
                $hidden = Until { -not (Ev).WsVisible } 3
                Start-Sleep -Milliseconds 1000
                $writes = Writes $before (@($states) + @(Note-Row $reader))
                Add-Result $run '5  off: hidden at once by exactly one save; no exit, no completion to wait for' ($hidden -and $before.Content -eq $Original -and $writes.Count -eq 1 -and $writes[0].Content -eq $text -and (Count $m 'start kind=exit') -eq 0 -and (Count $m 'done kind=exit') -eq 0) "writes=$($writes.Count); trace: $(Trace-Since $m)"
            }

            # 6 - a failed second save
            Show-Noto '6'
            Bin-Note $true
            try {
                if ($animations -and (Animations-On)) {
                    $shownText = Editor-Text
                    $before = Note-Row $reader
                    $m = Trace-Mark
                    Batch-Now (@(Press @($VK.CTRL, $VK.ALT, $VK.LWIN) $VK.SPACE) + @(Press @() 0x51))   # the chord, then q while the content leaves
                    $states = Watch-Note $reader $m 'done kind=exit'
                    $null = Until { (Trace-Since $m) -match 'done kind=enter' } 3
                    $e = Ev
                    $writes = Writes $before $states
                    Add-Result $run '6  the second save fails: the content comes back, the window stays shown and in front, with the notice and the text' ((First $m 'done kind=exit step=Restore hidden=False') -and $e.WsVisible -and (Fg) -eq $noto.Hwnd -and (Notice) -match 'recycle bin' -and (Editor-Text) -eq "${shownText}q" -and $writes.Count -eq 0 -and $before.Content -eq $shownText) "writes=$($writes.Count) editor=[$(Editor-Text)] notice='$(Notice)' visible=$($e.WsVisible); trace: $(Trace-Since $m)"
                    Send-ToNoto @() 0x57
                    Add-Result $run '6  the editor still types after the restore' ((Editor-Text) -eq "${shownText}qw") "editor=[$(Editor-Text)]"
                    Bin-Note $false
                    $before = Note-Row $reader
                    $m = Trace-Mark
                    Chord-Now $noto.Hwnd
                    $states = Watch-Note $reader $m 'done kind=exit'
                    $writes = Writes $before $states
                    Add-Result $run '6  never stuck Hiding: with the note restored, the next hide completes, with exactly one save of the text' ((First $m 'done kind=exit step=HideNow hidden=True') -and -not (Ev).WsVisible -and $writes.Count -eq 1 -and $writes[0].Content -eq "${shownText}qw" -and (Count $m 'start kind=exit') -eq 1) "writes=$($writes.Count) [$(@($writes | ForEach-Object { $_.Content }) -join ' -> ')]; trace: $(Trace-Since $m)"
                }
                else {
                    $failing = "unsaved $([guid]::NewGuid().ToString('N').Substring(0, 6))"
                    $editor = By-Id 'NoteEditor'
                    $editor.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($failing); $editor.SetFocus(); Start-Sleep -Milliseconds 300
                    $m = Trace-Mark
                    Chord-Now $noto.Hwnd
                    Start-Sleep -Milliseconds 1000
                    Add-Result $run '6  off: a failed save keeps the window shown at once, with no exit and no completion' ((Ev).WsVisible -and (Notice) -match 'recycle bin' -and (Count $m 'start kind=exit') -eq 0 -and (Count $m 'done kind=exit') -eq 0) "notice='$(Notice)'; trace: $(Trace-Since $m)"
                    Bin-Note $false
                    $m = Trace-Mark
                    Chord-Now $noto.Hwnd
                    Add-Result $run '6  off: with the note restored, the next hide is at once and saves' ((Until { -not (Ev).WsVisible } 3) -and (Until { (Note-Row $reader).Content -eq $failing } 3) -and (Count $m 'start kind=exit') -eq 0) "trace: $(Trace-Since $m)"
                }
            }
            finally { Bin-Note $false }
        }
        finally { $reader.Close(); $reader.Dispose(); [Microsoft.Data.Sqlite.SqliteConnection]::ClearAllPools() }

        Add-Result $run 'teardown: Noto exited cleanly' (Stop-Noto $noto) ''

        # 7 - F2: the desktop, never an empty frame or an outline, wherever the sliding drawer has not yet covered
        if ($animations -and (Animations-On)) {
            foreach ($theme in 'Light', 'Dark') {
                Set-NotoSetting $run -Exe $NotoExe -DataRoot $data -Key 'appearance.theme' -Value $theme
                $script:noto = Start-Noto $run -Exe $NotoExe -DataRoot $data
                Show-Noto "7 $theme ready"
                $e = Ev
                $tokens = Read-CardTokens $theme
                $layout = Card-Points $e $tokens
                foreach ($column in $layout.Points) {
                    $x = $column.X
                    if ((Fg) -ne $noto.Hwnd) { Show-Noto "7 $theme $($column.Name) ready" }
                    $card = [pscustomobject]@{ Surface = (Screen-Pixel $layout.SurfaceAt[0] $layout.SurfaceAt[1]); Rim = (Screen-Pixel $layout.RimAt[0] $layout.RimAt[1]); ShadowAlpha = $tokens.ShadowAlpha }
                    $atRest = @{}
                    foreach ($r in $column.Rows) { $atRest[$r] = Screen-Pixel $x $r }
                    Chord-Now $noto.Hwnd
                    if (-not (Until { -not (Ev).WsVisible })) { throw "7 $theme - the chord did not hide Noto" }
                    $null = Set-ForegroundByKeyboard $target
                    Start-Sleep -Milliseconds 300
                    $y = $column.Rows | Sort-Object { -(Distance (Screen-Pixel $x $_) $card.Surface) } | Select-Object -First 1
                    $behind = Screen-Pixel $x $y; $rest = $atRest[$y]
                    if ((Distance $behind $card.Surface) -le 16) { Add-Invalid $run "7 ${theme} $($column.Name): the desktop behind is the drawer's own colour ($($behind.Name) vs $($card.Surface.Name)); nothing to tell apart"; continue }
                    $wanted = if ($column.Kind -eq 'card') { $card.Surface } else { $behind }
                    Add-Result $run "7  ${theme}, $($column.Name): at rest, $(if ($column.Kind -eq 'card') { 'the card' } else { 'the desktop: nothing is drawn outside the card' })" ((Distance $rest $wanted) -le 8) "rest=$($rest.Name) expected=$($wanted.Name) at $x,$y"
                    $of = if ($column.Kind -eq 'card') { $card } else { $null }
                    Ctrl "7 $theme $($column.Name) show before" $noto.Hwnd
                    Chord-Now $target.Hwnd
                    $in = Classify (Sample-Column $x $y 400) $behind $of 400
                    if (-not (Until { (Fg) -eq $noto.Hwnd })) { throw "7 $theme - the chord did not bring Noto forward" }
                    Ctrl "7 $theme $($column.Name) show after" $target.Hwnd
                    Start-Sleep -Milliseconds 300
                    Chord-Now $noto.Hwnd
                    $out = Classify (Sample-Column $x $y 300) $behind $of 300
                    $null = Until { -not (Ev).WsVisible } 2
                    if ($in.Count -lt 10 -or $out.Count -lt 10) { Add-Invalid $run "7 ${theme} $($column.Name): the screen could not be read fast enough (in=$($in.Count) out=$($out.Count) samples)"; continue }
                    $means = if ($column.Kind -eq 'card') { @('the desktop, then the drawer', 'the drawer, then the desktop') } else { @('only ever the desktop', 'only ever the desktop') }
                    Add-Result $run "7  ${theme}, $($column.Name): sliding in, $($means[0]); never an empty frame or an outline" (Judge $in $column.Kind 'in') "runs=$($in.Runs) edge=$($in.EdgeMs) ms other=$($in.Others)/$($in.Count) [$($in.Odd)] behind=$($behind.Name) drawer=$($card.Surface.Name) rim=$($card.Rim.Name) at $x,$y"
                    Add-Result $run "7  ${theme}, $($column.Name): sliding out, $($means[1])" (Judge $out $column.Kind 'out') "runs=$($out.Runs) edge=$($out.EdgeMs) ms other=$($out.Others)/$($out.Count) [$($out.Odd)]"
                }
                if (-not (Stop-Noto $script:noto)) { Add-Result $run "7  ${theme}: Noto exited cleanly" $false '' }
            }
        }
        else {
            Write-Host '  7 skipped: Windows animation effects are off (read, not changed); with them off the drawer appears at once'
        }

        # 8 - F2: a start shows the desktop, then the drawer sliding in; never a window not yet drawn
        if ($animations -and (Animations-On)) {
            $layout8 = Card-Points $e $tokens
            # One row for each point, its middle one; the inset is the same in both themes.
            $points8 = @($layout8.Points | ForEach-Object { @{ Name = $_.Name; Kind = $_.Kind; X = $_.X; Y = $_.Rows[[int][Math]::Floor($_.Rows.Count / 2)] } })
            foreach ($theme in 'Light', 'Dark') {
                Set-NotoSetting $run -Exe $NotoExe -DataRoot $data -Key 'appearance.theme' -Value $theme
                $tokens8 = Read-CardTokens $theme
                $behind8 = @{}; foreach ($pt in $points8) { $behind8[$pt.Name] = Screen-Pixel $pt.X $pt.Y }
                # The screen read on another thread from just before the start until well after it: the start itself
                # blocks while it waits for the process.
                $job = Start-ThreadJob -ScriptBlock {
                    $Points = $using:points8; $Ms = 4000
                    Add-Type -AssemblyName System.Drawing
                    $seen = @{}; foreach ($pt in $Points) { $seen[$pt.Name] = [System.Collections.Generic.List[System.Drawing.Color]]::new() }
                    $b = New-Object System.Drawing.Bitmap 1, 1; $g = [System.Drawing.Graphics]::FromImage($b)
                    $sw = [Diagnostics.Stopwatch]::StartNew()
                    while ($sw.ElapsedMilliseconds -lt $Ms) { foreach ($pt in $Points) { $g.CopyFromScreen([int]$pt.X, [int]$pt.Y, 0, 0, [System.Drawing.Size]::new(1, 1)); $seen[[string]$pt.Name].Add($b.GetPixel(0, 0)) } }
                    $g.Dispose(); $b.Dispose()
                    $seen
                }
                Start-Sleep -Milliseconds 150
                $script:noto = Start-Noto $run -Exe $NotoExe -DataRoot $data
                $seen8 = Receive-Job $job -Wait -AutoRemoveJob
                $card8 = [pscustomobject]@{ Surface = (Screen-Pixel $layout8.SurfaceAt[0] $layout8.SurfaceAt[1]); Rim = (Screen-Pixel $layout8.RimAt[0] $layout8.RimAt[1]); ShadowAlpha = $tokens8.ShadowAlpha }
                foreach ($pt in $points8) {
                    $samples = [System.Drawing.Color[]]@($seen8[$pt.Name])
                    if ((Distance $behind8[$pt.Name] $card8.Surface) -le 16) { Add-Invalid $run "8 ${theme} $($pt.Name): the desktop behind is the drawer's own colour ($($behind8[$pt.Name].Name) vs $($card8.Surface.Name))"; continue }
                    if ($samples.Count -lt 20) { Add-Invalid $run "8 ${theme} $($pt.Name): the screen could not be read fast enough ($($samples.Count) samples)"; continue }
                    $c8 = Classify $samples $behind8[$pt.Name] $(if ($pt.Kind -eq 'card') { $card8 } else { $null }) 4000
                    # Desktop until the drawer slides in, then the drawer: no black or white undrawn window, no frame line.
                    Add-Result $run "8  ${theme}, $($pt.Name): a start shows $(if ($pt.Kind -eq 'card') { 'the desktop, then the drawer' } else { 'only ever the desktop there' }); never a window not yet drawn" (Judge $c8 $pt.Kind 'in') "runs=$($c8.Runs) edge=$($c8.EdgeMs) ms other=$($c8.Others)/$($c8.Count) [$($c8.Odd)] behind=$($behind8[$pt.Name].Name) drawer=$($card8.Surface.Name) rim=$($card8.Rim.Name) at $($pt.X),$($pt.Y)"
                }
                Add-Result $run "8  ${theme}: the start was presented once drawn" ([bool](@($log.Lines($noto.Pid)) -match 'Noto\.Workspace presented reason=drawn')) "trace: $((@($log.Lines($noto.Pid)) -match 'presented') -join ' | ')"
                if (-not (Stop-Noto $script:noto)) { Add-Result $run "8  ${theme}: Noto exited cleanly" $false '' }
            }
        }

        # 9 - #337: the cards move and fade when the editing card changes, over the tokens' durations
        if ($animations -and (Animations-On)) {
            $null = Invoke-NotoSql $run -Exe $NotoExe -DataRoot $data -Sql "INSERT INTO Notes (Id, FolderId, Content, SortOrder, CreatedAt, UpdatedAt) VALUES (`$n, `$f, 'Second note', 2, `$t, `$t)" -Parameters @{ '$n' = '01J0000000000000000000N0M2'; '$f' = $FolderId; '$t' = $now }
            $null = Invoke-NotoSql $run -Exe $NotoExe -DataRoot $data -Sql "INSERT INTO Notes (Id, FolderId, Content, SortOrder, CreatedAt, UpdatedAt) VALUES (`$n, `$f, 'Third note', 3, `$t, `$t)" -Parameters @{ '$n' = '01J0000000000000000000N0M3'; '$f' = $FolderId; '$t' = $now }
            $script:noto = Start-Noto $run -Exe $NotoExe -DataRoot $data
            Show-Noto '9 ready'
            $row = First-Item 'FolderList'
            $row.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select(); $row.SetFocus(); Start-Sleep -Milliseconds 300
            Send-ToNoto @($VK.CTRL) 0x28
            $null = Until { $l = By-Id 'NoteList'; $l -and -not $l.Current.IsOffscreen } 3
            $noteRow = First-Item 'NoteList'
            $noteRow.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select(); $noteRow.SetFocus(); Start-Sleep -Milliseconds 300
            Send-ToNoto @() 0x0D
            if (-not (Until { $null -ne (Editor-Text) })) { throw '9 - the note did not open' }
            $m = Trace-Mark
            Send-ToNoto @($VK.CTRL, $VK.ALT) 0x28   # Ctrl+Alt+Down: the next card edits, the first is left
            $null = Until { (Trace-Since $m) -match 'Noto\.Card switch ' } 3
            $moveMs = if ((First $m 'Noto\.Motion start kind=card-move') -match 'ms=(\d+)') { [int]$Matches[1] } else { -1 }
            $fadeMs = if ((First $m 'Noto\.Motion start kind=card-fade') -match 'ms=(\d+)') { [int]$Matches[1] } else { -1 }
            Add-Result $run '9  switching the editing card: the cards below move over at most 167 ms and the card fades in over at most 83 ms (both traced, neither zero)' ($moveMs -gt 0 -and $moveMs -le 167 -and $fadeMs -gt 0 -and $fadeMs -le 83) "move=$moveMs ms fade=$fadeMs ms; trace: $(Trace-Since $m)"
            if (-not (Stop-Noto $script:noto)) { Add-Result $run '9  Noto exited cleanly' $false '' }
        }
    }
}
finally {
    @($log.All()) | Set-Content (Join-Path $run.Root 'trace.txt')
    $log.Dispose()
}
exit $code
