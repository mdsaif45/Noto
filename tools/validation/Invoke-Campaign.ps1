#Requires -Version 7.4
<#
.SYNOPSIS
  Runs the runtime harnesses one after another on one Noto build, unattended, and writes one summary.

.DESCRIPTION
  The campaign of a release candidate (see the v0.2.0 precedent), as a tool. Harnesses run one at a time, each as
  `pwsh -NoProfile -File Invoke-<Name>.ps1 -NotoExe <exe>`, in a fixed order:

    selftest     HarnessSelfTest (B0: the method itself, no Noto)
    showpath     ShowHide, Drawer, MinimizedActivation, Slice4Foreground, SingleInstance, Tray, Motion
    features     Settings, NoteStack, Editor, EditorSaveOnClose, Images, Links, Search, RecycleBin, Welcome,
                 CtrlNEmptyFolder, Automation, DropImport, Visual, AutoBackup, Portability
    sweep        ShellDrops, CrashLoop, LoginStart, Narrator, ExitCycles, Stability
    performance  Baseline, Performance (last: nothing else may have run on the machine just before a measurement)

  Not in the list, on purpose: Invoke-Install (needs two installers), Invoke-SingleInstanceElevated (needs a UAC
  approval from a person), Invoke-DockSpike (not Noto), and the -RealRegistry runs (they go through Invoke-InShell).

  Before each harness, and once before the campaign starts, a preflight must pass: no ChatGPT, Codex or CUA process,
  no Noto, no Narrator, no Codex sandbox service running, the session not locked and the shell present, no other
  validation harness running, the exe present and, with -ExpectSha, its product version carrying that commit. The
  timing harnesses (Motion, ExitCycles, Stability, Baseline, Performance) also need AC power. The campaign refuses to
  start unless the preflight passes for what it is going to run. A harness whose preflight fails later is recorded
  NOT RUN (a rerun does it).

  A harness that ends INVALID (exit 2: a control failed or the run aborted, so it proves nothing) is discarded and run
  once more, as README.md says; the summary keeps the first attempt's reasons. A TIMEOUT or an ERROR (a script that
  died before it could judge anything) is not rerun. A harness that outlives its timeout has its process tree killed.
  A killed harness cannot run its own finally block, so the campaign does what Stop-RunProcesses and Exit-TempDesktop
  would have done: it stops every process whose command line names a run folder the harness created (Noto, the
  target apps, the probe host and holders all carry it), stops any Noto started from this exe, and steps the virtual
  desktop back to the one it was on. The same cleanup runs after every harness, and a harness that left something
  behind is noted in the summary.

  -Until HH:mm stops the campaign from starting another harness at or after that time (tomorrow's, if it has already
  passed today); a harness already running is let finish. Every harness not started is listed NOT RUN.

  A resume file (campaign-state.json in -ResultsRoot) records each harness's result for this exe, its file hashes and
  -ExpectSha. A rerun on the same build skips the harnesses that passed; any other result is run again. A different
  build ignores the file. -NoResume ignores it too.

  Writes campaign-<stamp>.md (re-written after every harness), one log per harness attempt and the resume file under
  -ResultsRoot, and prints the same table. Exit code: 0 every harness passed, 1 a failure, timeout or error, 2 an
  INVALID that the rerun did not clear, 3 refused to start (arguments or preflight), 4 stopped early, nothing worse.

  -DryRun prints the plan and each preflight verdict and runs nothing: it never starts Noto or a harness, never sends
  input and never changes the desktop. It only reads the process list, the services, the battery, the monitors, the
  registry, the exe and the resume file. Exit 0 if a real run would start, 3 if it would be refused.

.EXAMPLE
  pwsh -NoProfile -File tools/validation/Invoke-Campaign.ps1 -NotoExe D:\rc\lib\app\Noto.exe -ExpectSha a1b2c3d -DryRun
  pwsh -NoProfile -File tools/validation/Invoke-Campaign.ps1 -NotoExe D:\rc\lib\app\Noto.exe -Until 06:30
  pwsh -NoProfile -File tools/validation/Invoke-Campaign.ps1 -NotoExe D:\rc\lib\app\Noto.exe -Only showpath,Settings
#>
param(
    [Parameter(Mandatory)] [string] $NotoExe,
    [string[]] $Only = @(),
    [string] $From,
    [ValidatePattern('^([01]\d|2[0-3]):[0-5]\d$')] [string] $Until,
    [ValidatePattern('^[0-9a-fA-F]{7,40}$')] [string] $ExpectSha,
    [switch] $DryRun,
    [string] $ResultsRoot = (Join-Path ([IO.Path]::GetTempPath()) 'noto-campaign'),
    [ValidateRange(0, 600)] [int] $TimeoutMinutes = 0,
    [switch] $NoResume
)
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'NotoValidation.psm1') -Force

# Group, harness, timeout in minutes (a ceiling, not an estimate), flags: T = needs AC power, N = takes no -NotoExe.
$catalogText = @'
selftest    HarnessSelfTest           10  N
showpath    ShowHide                  30  -
showpath    Drawer                    30  -
showpath    MinimizedActivation       15  -
showpath    Slice4Foreground          20  -
showpath    SingleInstance            30  -
showpath    Tray                      30  -
showpath    Motion                    20  T
features    Settings                  30  -
features    NoteStack                 45  -
features    Editor                    30  -
features    EditorSaveOnClose         15  -
features    Images                    20  -
features    Links                     15  -
features    Search                    20  -
features    RecycleBin                15  -
features    Welcome                   15  -
features    CtrlNEmptyFolder          10  -
features    Automation                20  -
features    DropImport                20  -
features    Visual                    20  -
features    AutoBackup                15  -
features    Portability               30  -
features    Dock                      15  -
features    TrayMessages              15  -
features    BugRepro                  20  -
sweep       ShellDrops                20  -
sweep       CrashLoop                 15  -
sweep       LoginStart                20  -
sweep       Narrator                  15  -
sweep       ExitCycles                30  T
sweep       Stability                 60  T
performance Baseline                  60  T
performance Performance               20  T
'@
$catalog = @($catalogText -split "`r?`n" | Where-Object { $_.Trim() } | ForEach-Object {
        $f = $_.Trim() -split '\s+'
        [pscustomobject]@{ Group = $f[0]; Name = $f[1]; Minutes = [int]$f[2]; Timed = ($f[3] -eq 'T'); TakesExe = ($f[3] -ne 'N') }
    })

# ------------------------------------------------------------------ preflight (read-only)

function Get-Preflight {
    param([string] $Exe, [string] $ExpectSha)
    $checks = [System.Collections.Generic.List[object]]::new()
    $add = { param($name, $ok, $detail, $timedOnly = $false) $checks.Add([pscustomobject]@{ Check = $name; Ok = [bool]$ok; Detail = "$detail"; TimedOnly = $timedOnly }) }

    $exeOk = Test-Path -LiteralPath $Exe -PathType Leaf
    $version = Get-NotoProductVersion $Exe
    & $add 'Noto exe present' $exeOk "$Exe (product version: $(if ($version) { $version } else { 'none' }))"
    if ($ExpectSha) {
        $token = if ($version -match '\+([0-9a-fA-F]{7,40})') { $Matches[1] } else { '' }
        $has = $version -and (($version.IndexOf($ExpectSha, [StringComparison]::OrdinalIgnoreCase) -ge 0) -or ($token -and ($ExpectSha.StartsWith($token, [StringComparison]::OrdinalIgnoreCase) -or $token.StartsWith($ExpectSha, [StringComparison]::OrdinalIgnoreCase))))
        & $add "exe carries commit $ExpectSha" $has "product version: $version"
    }

    $procs = @(Get-Process)
    $named = { param($rx) @($procs | Where-Object { $_.ProcessName -match $rx } | ForEach-Object { "$($_.ProcessName)($($_.Id))" }) }
    $hit = & $named '^(chatgpt|codex|cua)'
    & $add 'no ChatGPT, Codex or CUA process' ($hit.Count -eq 0) ($hit -join ', ')
    $svc = @(Get-Service -ErrorAction SilentlyContinue | Where-Object { $_.Name -match '^codex' -and $_.Status -ne 'Stopped' } | ForEach-Object { "$($_.Name) $($_.Status)" })
    & $add 'Codex sandbox service not running' ($svc.Count -eq 0) ($svc -join ', ')
    $hit = & $named '^Noto$'
    & $add 'no Noto process' ($hit.Count -eq 0) ($hit -join ', ')
    $hit = & $named '^Narrator$'
    & $add 'no Narrator process' ($hit.Count -eq 0) ($hit -join ', ')
    $locked = [bool](Get-Process LogonUI -ErrorAction SilentlyContinue)
    $shellPid = Get-ShellPid
    & $add 'session unlocked, shell present' ((-not $locked) -and $shellPid -gt 0) "LogonUI running: $locked; shell pid: $shellPid"

    # Another campaign or harness (this one's own ancestors excepted, as a wrapper may carry our name) shares the desktop.
    $cim = @(Get-CimInstance Win32_Process)
    $mine = [System.Collections.Generic.HashSet[int]]::new(); $id = $PID
    while ($id -and $mine.Add($id)) { $parent = $cim | Where-Object { [int]$_.ProcessId -eq $id } | Select-Object -First 1; $id = if ($parent) { [int]$parent.ParentProcessId } else { 0 } }
    $other = @($cim | Where-Object { $_.Name -match '^(pwsh|powershell)\.exe$' -and $_.CommandLine -match 'Invoke-[A-Za-z]+\.ps1' -and -not $mine.Contains([int]$_.ProcessId) } | ForEach-Object { "pid $($_.ProcessId)" })
    & $add 'no other validation harness or campaign running' ($other.Count -eq 0) ($other -join ', ')

    # No battery (a desktop) counts as AC. 1 discharging, 4 low, 5 critical and 10 undefined are not.
    $battery = @(Get-CimInstance Win32_Battery -ErrorAction SilentlyContinue)
    $onBattery = @($battery | Where-Object { $_.BatteryStatus -notin 2, 3, 6, 7, 8, 9, 11 })
    & $add 'AC power (timing harnesses)' ($onBattery.Count -eq 0) $(if ($battery.Count) { "battery status $($battery.BatteryStatus -join ',')" } else { 'no battery' }) $true
    $checks
}

function Get-Blockers {
    param($Checks, [bool] $Timed)
    @($Checks | Where-Object { -not $_.Ok -and ($Timed -or -not $_.TimedOnly) } | ForEach-Object { "$($_.Check): $($_.Detail)" })
}

# ------------------------------------------------------------------ cleanup after a harness

function Stop-Orphans {
    <# Stops what a harness left running (or what its killed process could not stop): see the help above. #>
    param([string[]] $RunIds, [string] $Exe, [bool] $Narrator)
    $RunIds = @($RunIds | Where-Object { $_ })   # an empty id would match every command line
    $killed = [System.Collections.Generic.List[string]]::new()
    foreach ($p in @(Get-CimInstance Win32_Process)) {
        if ([int]$p.ProcessId -eq $PID) { continue }
        $cl = "$($p.CommandLine)"
        $byRun = $RunIds.Count -and @($RunIds | Where-Object { $cl.IndexOf($_, [StringComparison]::OrdinalIgnoreCase) -ge 0 }).Count
        $byExe = $p.ExecutablePath -and ($p.ExecutablePath -ieq $Exe)
        $byNarrator = $Narrator -and ($p.Name -ieq 'Narrator.exe')
        if ($byRun -or $byExe -or $byNarrator) {
            Stop-Process -Id $p.ProcessId -Force -ErrorAction SilentlyContinue
            $killed.Add("$($p.Name)($($p.ProcessId))")
        }
    }
    $killed
}

function Restore-Desktop {
    <# What Exit-TempDesktop does for a run that was killed before it could: back to the desktop it began on. #>
    param($Before)
    if (-not $Before) { return '' }
    try {
        $now = Get-DesktopState
        if ($now.Current -eq $Before.Current -and $now.All.Count -eq $Before.All.Count) { return '' }
        foreach ($temp in @($now.All | Where-Object { $Before.All -notcontains $_ })) {
            [void](Exit-TempDesktop ([pscustomobject]@{ Desktop = [pscustomobject]@{ Current = $Before.Current; All = $Before.All; Temp = $temp } }))
        }
        $now = Get-DesktopState
        if ($now.Current -eq $Before.Current -and $now.All.Count -eq $Before.All.Count) { 'virtual desktop restored by the campaign' } else { 'VIRTUAL DESKTOP NOT RESTORED' }
    }
    catch { "virtual desktop restore failed: $($_.Exception.Message)" }
}

# ------------------------------------------------------------------ one harness

function Invoke-Harness {
    param($H, [string] $Exe, [string] $Log, [int] $Minutes)
    $script = Join-Path $PSScriptRoot "Invoke-$($H.Name).ps1"
    $argLine = "-NoProfile -File `"$script`"" + $(if ($H.TakesExe) { " -NotoExe `"$Exe`"" } else { '' })
    $base = & (Get-Module NotoValidation) { $script:Base }
    $dirsBefore = @(Get-ChildItem -LiteralPath $base -Directory -ErrorAction SilentlyContinue | ForEach-Object Name)
    $desktopBefore = try { Get-DesktopState } catch { $null }
    $pwsh = (Get-Process -Id $PID).Path
    $timedOut = $false; $killed = @(); $restore = ''; $newRuns = @()
    $sw = [Diagnostics.Stopwatch]::StartNew()
    $p = Start-Process -FilePath $pwsh -ArgumentList $argLine -PassThru -NoNewWindow -RedirectStandardOutput $Log -RedirectStandardError "$Log.err"
    $null = $p.Handle   # without it ExitCode can read empty once the process is gone
    try { $timedOut = -not $p.WaitForExit($Minutes * 60000) }
    finally {
        # On a timeout, and if this script is itself interrupted: nothing the harness had in its finally block runs now.
        if (-not $p.HasExited) { & taskkill.exe /T /F /PID $p.Id *> $null; [void]$p.WaitForExit(10000) }
        $newRuns = @(Get-ChildItem -LiteralPath $base -Directory -ErrorAction SilentlyContinue | Where-Object { $dirsBefore -notcontains $_.Name } | ForEach-Object Name)
        $killed = @(Stop-Orphans -RunIds $newRuns -Exe $Exe -Narrator ($H.Name -eq 'Narrator'))
        $restore = Restore-Desktop $desktopBefore
    }
    $sw.Stop()
    $exit = if ($timedOut) { -1 } else { $p.ExitCode }
    $lines = @(Get-Content -LiteralPath $Log -ErrorAction SilentlyContinue) + @(Get-Content -LiteralPath "$Log.err" -ErrorAction SilentlyContinue)
    $evidence = (@($lines -match '^\s*evidence: ') | Select-Object -Last 1) -replace '^\s*evidence:\s*', ''
    if (-not $evidence -and $newRuns.Count) { $evidence = Join-Path $base $newRuns[-1] }
    $sum = if ($evidence) { Get-ValidationSummary $evidence } else { $null }
    $verdict = if ($timedOut) { 'TIMEOUT' } elseif ($exit -eq 0) { 'PASS' } elseif ($exit -eq 1 -and $sum) { 'FAIL' } elseif ($exit -eq 2) { 'INVALID' } else { 'ERROR' }
    $notes = [System.Collections.Generic.List[string]]::new()
    if ($timedOut) { $notes.Add("killed after $Minutes min") }
    if ($verdict -eq 'ERROR') { $notes.Add("exit $exit with no verdict; last output: " + ((@($lines | ForEach-Object { ($_ -replace '\x1b\[[0-9;]*m', '').Trim() } | Where-Object { $_ }) | Select-Object -Last 1) -replace '\s+', ' ')) }
    if ($killed.Count) { $notes.Add('left running, stopped by the campaign: ' + ($killed -join ', ')) }
    if ($restore) { $notes.Add($restore) }
    [pscustomobject]@{
        Harness = $H.Name; Group = $H.Group; Verdict = $verdict; Exit = $exit; Seconds = [int][math]::Round($sw.Elapsed.TotalSeconds)
        Checks = $(if ($sum) { $sum.Checks } else { '?' }); Failed = $(if ($sum) { $sum.Failed } else { '?' }); Invalid = $(if ($sum) { $sum.Invalid } else { '?' })
        Controls = $(if ($sum) { "$($sum.ControlsRefused)/$($sum.ControlsTotal)" } else { '?' })
        Tries = 1; Evidence = $evidence; Log = $Log; Notes = @($notes); FailureLines = @(if ($sum) { $sum.FailureLines })
        Source = 'this run'; Finished = (Get-Date).ToString('s')
    }
}

# ------------------------------------------------------------------ summary

function Get-Cell { param($Value) ("$Value" -replace '\s+', ' ') -replace '\|', '\|' }

function Write-Summary {
    param($Rows, [string] $Path, $Header)
    $count = { param($v) @($Rows | Where-Object Verdict -eq $v).Count }
    $md = [System.Collections.Generic.List[string]]::new()
    $md.Add('# Noto validation campaign'); $md.Add('')
    foreach ($l in $Header) { $md.Add("- $l") }
    $md.Add("- Result: $(& $count 'PASS') pass, $(& $count 'FAIL') fail, $(& $count 'INVALID') invalid, $(& $count 'TIMEOUT') timeout, $(& $count 'ERROR') error, $(& $count 'NOT RUN') not run (of $($Rows.Count))")
    $md.Add('')
    $md.Add('| Harness | Verdict | Exit | Seconds | Checks | Failed | Invalid | Controls refused | Tries | Evidence |')
    $md.Add('|---|---|---:|---:|---:|---:|---:|---:|---:|---|')
    foreach ($r in $Rows) {
        $verdict = $r.Verdict + $(if ($r.Source -ne 'this run') { " ($($r.Source))" } elseif ($r.Verdict -eq 'PASS' -and $r.Tries -gt 1) { ' (after rerun)' } else { '' })
        $md.Add("| $(Get-Cell $r.Harness) | $(Get-Cell $verdict) | $($r.Exit) | $($r.Seconds) | $($r.Checks) | $($r.Failed) | $($r.Invalid) | $($r.Controls) | $($r.Tries) | $(Get-Cell $r.Evidence) |")
    }
    $detail = @($Rows | Where-Object { $_.Verdict -ne 'PASS' -or @($_.Notes | Where-Object { $_ }).Count })
    if ($detail.Count) {
        $md.Add(''); $md.Add('## Not passing, and notes'); $md.Add('')
        foreach ($r in $detail) {
            $md.Add("### $($r.Harness): $($r.Verdict)")
            foreach ($n in @($r.Notes | Where-Object { $_ })) { $md.Add("- $n") }
            foreach ($l in @($r.FailureLines | Where-Object { $_ })) { $md.Add($l) }
            if ($r.Log) { $md.Add("- log: $($r.Log)") }
            $md.Add('')
        }
    }
    Set-Content -LiteralPath $Path -Value $md
}

# ------------------------------------------------------------------ plan

function Stop-Refused { param([string] $Why); Write-Host "refused: $Why"; exit 3 }

$exePath = if (Test-Path -LiteralPath $NotoExe) { (Resolve-Path -LiteralPath $NotoExe).Path } else { $NotoExe }
$plan = $catalog
if ($Only.Count) {
    $want = @($Only | ForEach-Object { $_ -split ',' } | ForEach-Object { ($_.Trim() -replace '^Invoke-', '') -replace '\.ps1$', '' } | Where-Object { $_ })
    foreach ($w in $want) { if (-not @($catalog | Where-Object { $_.Name -eq $w -or $_.Group -eq $w }).Count) { Stop-Refused "-Only names no harness or group: $w" } }
    $plan = @($catalog | Where-Object { $want -contains $_.Name -or $want -contains $_.Group })
}
if ($From) {
    $start = $From -replace '^Invoke-', '' -replace '\.ps1$', ''
    $at = -1; for ($i = 0; $i -lt $plan.Count; $i++) { if ($plan[$i].Name -eq $start) { $at = $i; break } }
    if ($at -lt 0) { Stop-Refused "-From names no harness in the plan: $From" }
    $plan = @($plan | Select-Object -Skip $at)
}
foreach ($h in $plan) { if (-not (Test-Path -LiteralPath (Join-Path $PSScriptRoot "Invoke-$($h.Name).ps1"))) { Stop-Refused "no script Invoke-$($h.Name).ps1" } }

$deadline = $null
if ($Until) {
    $t = [datetime]::ParseExact($Until, 'HH:mm', [cultureinfo]::InvariantCulture)
    $deadline = Get-Date -Hour $t.Hour -Minute $t.Minute -Second 0 -Millisecond 0
    if ($deadline -le (Get-Date)) { $deadline = $deadline.AddDays(1) }
}

# The build's identity, for the resume file: the exe, its library if it has one, the product version, the commit asked for.
$identity = [ordered]@{ ExePath = $exePath; ProductVersion = "$(Get-NotoProductVersion $exePath)"; ExeSha256 = ''; DllSha256 = ''; ExpectSha = "$ExpectSha" }
if (Test-Path -LiteralPath $exePath -PathType Leaf) {
    $identity.ExeSha256 = (Get-FileHash -LiteralPath $exePath -Algorithm SHA256).Hash
    $dll = [IO.Path]::ChangeExtension($exePath, '.dll')
    if (Test-Path -LiteralPath $dll) { $identity.DllSha256 = (Get-FileHash -LiteralPath $dll -Algorithm SHA256).Hash }
}
$stateFile = Join-Path $ResultsRoot 'campaign-state.json'
$prior = @{}; $stateNote = 'no resume file'
if (-not $NoResume -and (Test-Path -LiteralPath $stateFile)) {
    try {
        $state = Get-Content -LiteralPath $stateFile -Raw | ConvertFrom-Json -AsHashtable
        if (@($identity.Keys | Where-Object { "$($state.Identity[$_])" -ne "$($identity[$_])" }).Count -eq 0) { $prior = $state.Harnesses; $stateNote = "resume file: $($prior.Count) earlier result(s) for this build" }
        else { $stateNote = 'resume file is for another build: ignored, and replaced when the campaign saves' }
    }
    catch { $stateNote = "resume file unreadable, ignored: $($_.Exception.Message)" }
}
if ($NoResume) { $stateNote = '-NoResume: any resume file ignored' }
$resumed = { param($h) $prior.ContainsKey($h.Name) -and $prior[$h.Name].Verdict -eq 'PASS' }

# ------------------------------------------------------------------ show the plan and the preflight

$checks = @(Get-Preflight $exePath $ExpectSha)
$toRun = @($plan | Where-Object { -not (& $resumed $_) })
$startBlockers = Get-Blockers $checks (@($toRun | Where-Object Timed).Count -gt 0)

$machine = Get-MachineInfo $exePath
$displayText = ($machine.Displays | ForEach-Object { "$($_.Width)x$($_.Height) at $($_.ScalePercent)%$(if ($_.Primary) { ' primary' })" }) -join '; '
Write-Host "campaign on $exePath"
Write-Host "  Windows $($machine.WindowsBuild); $($machine.DisplayCount) display(s): $displayText"
Write-Host "  product version: $($machine.NotoVersion)"
Write-Host "  $stateNote$(if ($deadline) { "; stops starting harnesses at $($deadline.ToString('s'))" })"
Write-Host ''
Write-Host 'Preflight:'
foreach ($c in $checks) { Write-Host ('  [{0}] {1}{2}' -f $(if ($c.Ok) { 'ok' } else { 'BLOCKED' }), $c.Check, $(if ($c.Detail) { "  ($($c.Detail))" } else { '' })) }
Write-Host ''
Write-Host 'Plan:'
$n = 0
foreach ($h in $plan) {
    $n++
    $action = if (& $resumed $h) { 'skip: passed on this build before' } else { 'run' }
    $ready = if ($action -ne 'run') { '' } elseif ((Get-Blockers $checks $h.Timed).Count) { 'blocked now' } else { 'ready' }
    Write-Host ('  {0,2}. {1,-22} {2,-11} {3,3} min{4}  {5} {6}' -f $n, $h.Name, $h.Group, $(if ($TimeoutMinutes) { $TimeoutMinutes } else { $h.Minutes }), $(if ($h.Timed) { '  AC' } else { '    ' }), $action, $ready)
}
Write-Host ''
if ($startBlockers.Count) {
    Write-Host 'A real run would be refused:'; $startBlockers | ForEach-Object { Write-Host "  - $_" }
    if ($DryRun) { Write-Host 'dry run: nothing was run'; exit 3 }
    Stop-Refused 'the preflight did not pass (close what is listed, or use -Only for harnesses that need less)'
}
if ($DryRun) { Write-Host 'dry run: the preflight passes; nothing was run'; exit 0 }
if (-not $toRun.Count) { Write-Host 'every harness in the plan already passed on this build (use -NoResume to run them again)' }

# ------------------------------------------------------------------ the campaign

New-Item -ItemType Directory -Force -Path $ResultsRoot | Out-Null
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$summaryPath = Join-Path $ResultsRoot "campaign-$stamp.md"
$logDir = Join-Path $ResultsRoot "logs-$stamp"; New-Item -ItemType Directory -Force -Path $logDir | Out-Null
$began = Get-Date
$header = @(
    "Build: ``$exePath``, product version $($machine.NotoVersion)$(if ($ExpectSha) { ", expected commit $ExpectSha" })"
    "Machine: Windows $($machine.WindowsBuild); $($machine.DisplayCount) display(s): $displayText"
    "Started $($began.ToString('s'))$(if ($deadline) { ", no new harness at or after $($deadline.ToString('s'))" })"
)
$rows = [System.Collections.Generic.List[object]]::new()
$saved = @{}; foreach ($k in $prior.Keys) { $saved[$k] = $prior[$k] }

function Save-State {
    [ordered]@{ Identity = $identity; Harnesses = $saved } | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $stateFile
}

foreach ($h in $plan) {
    $minutes = if ($TimeoutMinutes) { $TimeoutMinutes } else { $h.Minutes }
    if (& $resumed $h) {
        $r = $prior[$h.Name]
        $fin = if ($r.Finished -is [datetime]) { $r.Finished.ToString('s') } else { "$($r.Finished)" }   # ConvertFrom-Json turns the stamp into a date
        $rows.Add([pscustomobject]@{ Harness = $h.Name; Group = $h.Group; Verdict = 'PASS'; Exit = $r.Exit; Seconds = $r.Seconds; Checks = $r.Checks; Failed = $r.Failed; Invalid = $r.Invalid; Controls = $r.Controls; Tries = $r.Tries; Evidence = $r.Evidence; Log = ''; Notes = @(); FailureLines = @(); Source = "earlier run $fin"; Finished = $fin })
        Write-Host ("[{0}] {1,-22} PASS  skipped: passed on this build at {2}" -f (Get-Date -Format 'HH:mm:ss'), $h.Name, $fin)
        continue
    }
    $result = $null; $firstInvalid = $null
    for ($try = 1; $try -le 2; $try++) {
        $why = if ($deadline -and (Get-Date) -ge $deadline) { "not started: past -Until $($deadline.ToString('HH:mm'))" } else { '' }
        if (-not $why) {
            $blockers = Get-Blockers (Get-Preflight $exePath $ExpectSha) $h.Timed
            if ($blockers.Count) { $why = 'preflight: ' + ($blockers -join '; ') }
        }
        if ($why) {
            if ($firstInvalid) { $result = $firstInvalid; $result.Notes += "rerun $why" }
            else { $result = [pscustomobject]@{ Harness = $h.Name; Group = $h.Group; Verdict = 'NOT RUN'; Exit = ''; Seconds = 0; Checks = ''; Failed = ''; Invalid = ''; Controls = ''; Tries = 0; Evidence = ''; Log = ''; Notes = @($why); FailureLines = @(); Source = 'this run'; Finished = (Get-Date).ToString('s') } }
            break
        }
        Write-Host ("[{0}] {1,-22} running (try {2}, ceiling {3} min) ..." -f (Get-Date -Format 'HH:mm:ss'), $h.Name, $try, $minutes)
        $result = Invoke-Harness $h $exePath (Join-Path $logDir ("Invoke-$($h.Name)" + $(if ($try -gt 1) { ".try$try" } else { '' }) + '.log')) $minutes
        $result.Tries = $try
        if ($result.Verdict -ne 'INVALID' -or $try -eq 2) { break }
        Write-Host ("[{0}] {1,-22} INVALID: discarded, one rerun" -f (Get-Date -Format 'HH:mm:ss'), $h.Name)
        $firstInvalid = $result
    }
    if ($result.Tries -eq 2 -and $firstInvalid) { $result.Notes = @("first attempt INVALID, evidence $($firstInvalid.Evidence)") + @($firstInvalid.FailureLines | Where-Object { $_ } | ForEach-Object { 'first attempt: ' + ($_ -replace '^- ', '') }) + @($result.Notes) }
    $rows.Add($result)
    Write-Host ("[{0}] {1,-22} {2}  exit={3} {4}s checks={5} failed={6} invalid={7} controls={8}" -f (Get-Date -Format 'HH:mm:ss'), $h.Name, $result.Verdict, $result.Exit, $result.Seconds, $result.Checks, $result.Failed, $result.Invalid, $result.Controls)
    foreach ($n in @($result.Notes | Where-Object { $_ })) { Write-Host "    $n" }
    if ($result.Verdict -ne 'NOT RUN') { $saved[$h.Name] = $result; Save-State }
    Write-Summary $rows $summaryPath ($header + "Updated $((Get-Date).ToString('s'))")
}

Write-Summary $rows $summaryPath ($header + "Finished $((Get-Date).ToString('s')), $([int]((Get-Date) - $began).TotalMinutes) min")
Write-Host ''
$rows | Format-Table Harness, Verdict, Exit, Seconds, Checks, Failed, Invalid, Controls, Tries -AutoSize | Out-Host
Write-Host "summary: $summaryPath"
$bad = @($rows | Where-Object { $_.Verdict -in 'FAIL', 'TIMEOUT', 'ERROR' }).Count
$inv = @($rows | Where-Object Verdict -eq 'INVALID').Count
$skipped = @($rows | Where-Object Verdict -eq 'NOT RUN').Count
exit $(if ($bad) { 1 } elseif ($inv) { 2 } elseif ($skipped) { 4 } else { 0 })
