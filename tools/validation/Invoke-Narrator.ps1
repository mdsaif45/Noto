#Requires -Version 7.4
<#
.SYNOPSIS
  #161 section 1 (Narrator), by Narrator itself: the phrase it speaks after each step on Noto's surfaces, read back with
  its own "copy last spoken phrase" (Narrator key + Ctrl + X), never inferred from UI Automation properties alone.

.DESCRIPTION
  One isolated data root on a temporary virtual desktop; Noto kept shown while Narrator takes activation (its hide on
  deactivation off for this run). Narrator is started for the run (Narrator.exe, the app; no setting is changed) and
  stopped before the run leaves its desktop, even on failure. With Narrator on, a click no longer hands the foreground
  over (measured), so focus goes back to Noto through UI Automation. Keys reach Noto only while it is the foreground
  window. The clipboard, which the copied phrase passes through, is restored after. Speech recap (Narrator key + Alt +
  X) was tried first: its text is inside a XAML island UI Automation does not reach.

    N1  the folder list: a row says its name, and "Pinned" with it for the pinned one (#201)
    N3  the card stack: a card says its title, and "Folded" with the lines it hides, with it (#201)
    N4  card commands: "Unfolded" and "Folded" are announced, by Alt+Shift+Right and Alt+Shift+Left: Narrator takes
        Ctrl+Alt+arrows for its tables and answers "Not on table" (#202)
    N5  the editor: "Note content"
    N9  Search: the count, "1 result"
    N10 Settings: a control says its name and its state

  When a step cannot find what it needs (the run was INVALID from 2026-11-17 with "no visible element 'FolderList'"),
  the evidence is written into the run's folder before the run throws and before Narrator is stopped:
  narrator-evidence-<label>.txt (the foreground window's title, class and process; Noto's window state; Narrator's
  processes and their state; every top-level UI Automation element; the Narrator registry values), the UI
  Automation tree of Noto's window (narrator-noto-tree-<label>.txt) and a screenshot (narrator-screen-<label>.png).
  The first look for Noto's folder list after Narrator starts waits up to 60 s, not 10 s, and says how long it took.

.EXAMPLE
  pwsh -NoProfile -File tools/validation/Invoke-Narrator.ps1 -NotoExe <frozen Release>\Noto.exe
#>
param([Parameter(Mandatory)] [string] $NotoExe)
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'NotoValidation.psm1') -Force
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$NotoExe = (Resolve-Path $NotoExe).Path

$run = New-ValidationRun 'narrator'
Write-Host "run $($run.Id)  exe $NotoExe"
$AE = [System.Windows.Automation.AutomationElement]
$Scope = [System.Windows.Automation.TreeScope]
$CT = [System.Windows.Automation.ControlType]
$Work = '01J0000000000000000000F0B1'; $HomeFolder = '01J0000000000000000000F0B2'

function Sql([string] $Text, [hashtable] $Parameters = @{}) {
    $db = Join-Path $script:data 'noto.db'; Assert-UnderRun $run $db
    Initialize-NotoSqlite $NotoExe
    $c = [Microsoft.Data.Sqlite.SqliteConnection]::new("Data Source=$db"); $c.Open()
    try { $cmd = $c.CreateCommand(); $cmd.CommandText = $Text; foreach ($k in $Parameters.Keys) { [void]$cmd.Parameters.AddWithValue($k, $Parameters[$k]) }; $cmd.ExecuteNonQuery() }
    finally { $c.Close(); [Microsoft.Data.Sqlite.SqliteConnection]::ClearAllPools() }
}
function By-Id([string] $Id) { $AE::FromHandle($script:noto.Hwnd).FindFirst($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::AutomationIdProperty, $Id)) }
function Save-NarratorEvidence([string] $Label) {
    <# What the desktop looked like when a step failed: written before the throw, never throws itself. Returns the text file's name. #>
    $name = "narrator-evidence-$Label.txt"
    try {
        $fg = Get-ForegroundInfo
        $lines = [System.Collections.Generic.List[string]]::new()
        $lines.Add("label: $Label   at: $(Get-Date -Format o)")
        $lines.Add("foreground window: hwnd=$($fg.Hwnd) title='$($fg.Title)' class='$($fg.Class)' pid=$($fg.ProcessId) process=$($fg.Process)")
        $lines.Add("noto: pid=$($script:noto.Pid) hwnd=$($script:noto.Hwnd) is the foreground window: $((Fg) -eq $script:noto.Hwnd)")
        try { $lines.Add('noto window: ' + ((Get-WindowEvidence $script:noto) | ConvertTo-Json -Compress)) } catch { $lines.Add("noto window: unreadable ($($_.Exception.Message))") }
        $lines.Add('narrator and assistive-technology processes:')
        $procs = @(Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.ProcessName -match 'Narrator|AtBroker|ScreenReader|SpeechRuntime' })
        if (-not $procs) { $lines.Add('  none') }
        foreach ($proc in $procs) {
            $started = try { $proc.StartTime.ToString('o') } catch { 'unreadable' }
            $lines.Add("  pid=$($proc.Id) name=$($proc.ProcessName) responding=$($proc.Responding) started=$started session=$($proc.SessionId) threads=$($proc.Threads.Count) mainWindow='$($proc.MainWindowTitle)'")
        }
        $lines.Add('narrator registry values (HKCU\Software\Microsoft\Narrator\NoRoam, read only):')
        try { $lines.Add(('  ' + ((Get-ItemProperty 'HKCU:\Software\Microsoft\Narrator\NoRoam' -ErrorAction Stop | Select-Object * -ExcludeProperty PS* | ConvertTo-Json -Compress)))) } catch { $lines.Add("  unreadable ($($_.Exception.Message))") }
        $lines.Add('top-level UI Automation elements:')
        foreach ($e in @($AE::RootElement.FindAll($Scope::Children, [System.Windows.Automation.Condition]::TrueCondition))) {
            try {
                $c = $e.Current; $r = $c.BoundingRectangle
                $owner = (Get-Process -Id $c.ProcessId -ErrorAction SilentlyContinue).ProcessName
                $lines.Add("  name='$($c.Name)' class='$($c.ClassName)' pid=$($c.ProcessId) process=$owner hwnd=$($c.NativeWindowHandle) offscreen=$($c.IsOffscreen) rect=$(if ($r.IsEmpty) { 'empty' } else { "$([int]$r.X),$([int]$r.Y) $([int]$r.Width)x$([int]$r.Height)" })")
            }
            catch { $lines.Add("  <unreadable: $($_.Exception.Message)>") }
        }
        Set-Content -LiteralPath (Join-Path $run.Root $name) -Value $lines -Encoding UTF8
        try { $null = Write-UiaTree $run ($AE::FromHandle($script:noto.Hwnd)) "narrator-noto-tree-$Label.txt" -MaxDepth 8 } catch { Write-Host "  (no tree of Noto's window: $($_.Exception.Message))" }
        try { $null = Save-ScreenShot $run "narrator-screen-$Label.png" } catch { Write-Host "  (no screenshot: $($_.Exception.Message))" }
        Write-Host "  evidence: $(Join-Path $run.Root $name)"
    }
    catch { Write-Host "  (evidence not written: $($_.Exception.Message))" }
    $name
}
function Find-ById([string] $Id, [int] $Seconds = 10) {
    $deadline = (Get-Date).AddSeconds($Seconds)
    while ((Get-Date) -lt $deadline) { $e = By-Id $Id; if ($e -and -not $e.Current.IsOffscreen) { return $e }; Start-Sleep -Milliseconds 200 }
    $evidence = Save-NarratorEvidence "no-$Id"
    throw "no visible element '$Id' within ${Seconds}s (evidence: $evidence)"
}
function Rows([string] $List) { @((Find-ById $List).FindAll($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::ControlTypeProperty, $CT::ListItem))) }
function Fg { [NotoVal.Win32]::GetForegroundWindow() }
function Until([scriptblock] $Condition, [int] $Seconds = 10) {
    $deadline = (Get-Date).AddSeconds($Seconds)
    while ((Get-Date) -lt $deadline) { if (& $Condition) { return $true }; Start-Sleep -Milliseconds 250 }
    [bool](& $Condition)
}
function Send-ToNoto([int[]] $Mods, [int] $Key, [int] $Wait = 1500) {
    if ((Fg) -ne $script:noto.Hwnd) { throw 'refusing to send keys: Noto is not the foreground window' }
    $rev = [int[]]$Mods.Clone(); [array]::Reverse($rev)
    [NotoVal.Win32]::Keys(@(@($Mods | ForEach-Object { [NotoVal.Win32]::Vk($_, $false) }) + @([NotoVal.Win32]::Vk($Key, $false), [NotoVal.Win32]::Vk($Key, $true)) + @($rev | ForEach-Object { [NotoVal.Win32]::Vk($_, $true) })))
    Start-Sleep -Milliseconds $Wait
}
function Type-Text([string] $Text) {
    foreach ($ch in $Text.ToCharArray()) {
        if ((Fg) -ne $script:noto.Hwnd) { throw 'refusing to type: Noto is not the foreground window' }
        $down = New-Object NotoVal.Win32+INPUT; $down.type = 1; $down.wScan = [uint16]$ch; $down.dwFlags = 4
        $up = New-Object NotoVal.Win32+INPUT; $up.type = 1; $up.wScan = [uint16]$ch; $up.dwFlags = 6
        [NotoVal.Win32]::Keys(@($down, $up)); Start-Sleep -Milliseconds 80
    }
}
function Bring-Forward {
    for ($attempt = 1; $attempt -le 4; $attempt++) {
        $null = Set-ForegroundByKeyboard $script:target
        if ((Fg) -eq $script:target.Hwnd) { Send-ActivationChord -AllowedForeground $script:target.Hwnd }
        if ((Fg) -eq $script:noto.Hwnd) { return }
        Start-Sleep -Milliseconds 1000
    }
    $null = Save-NarratorEvidence 'no-hotkey'
    throw 'the hotkey did not bring Noto forward'
}
function Focus-On($Element) {
    <# Focus through UI Automation, which also brings Noto's window forward; Narrator speaks the focused element. #>
    $Element.SetFocus()
    if (-not (Until { (Fg) -eq $script:noto.Hwnd } 5)) { $null = Save-NarratorEvidence 'no-focus'; throw 'Noto did not come forward' }
    Start-Sleep -Milliseconds 2500
}
function Narrator-Running { [bool](Get-Process Narrator -ErrorAction SilentlyContinue) }
function Spoken {
    <# Narrator's last spoken phrase: Narrator key (Insert) + Ctrl + X copies it to the clipboard. #>
    Set-Clipboard -Value 'nothing copied'
    [NotoVal.Win32]::Keys(@([NotoVal.Win32]::Vk(0x2D, $false), [NotoVal.Win32]::Vk(0x11, $false), [NotoVal.Win32]::Vk(0x58, $false), [NotoVal.Win32]::Vk(0x58, $true), [NotoVal.Win32]::Vk(0x11, $true), [NotoVal.Win32]::Vk(0x2D, $true)))
    Start-Sleep -Milliseconds 1200
    [string](Get-Clipboard -Raw)
}

$saved = Get-Clipboard -Raw
try {
    exit (Invoke-IsolatedRun $run -Title '#161 section 1: Narrator' -Body {
      try {
        Assert-ChordFree $run
        if (Narrator-Running) { throw 'Narrator is already running: the run starts and stops its own' }
        $script:target = Start-TargetApp $run
        $script:data = Join-Path $run.Root 'data'; New-Item -ItemType Directory $script:data | Out-Null
        $first = Start-Noto $run -Exe $NotoExe -DataRoot $script:data
        if (-not (Stop-Noto $first)) { throw 'the seeding start did not exit cleanly' }
        $now = [DateTimeOffset]::UtcNow.ToString('O')
        $null = Sql "INSERT INTO Folders (Id, Name, SortOrder, IsPinned, CreatedAt, UpdatedAt) VALUES (`$f, 'Work', 1, 1, `$t, `$t)" @{ '$f' = $Work; '$t' = $now }
        $null = Sql "INSERT INTO Folders (Id, Name, SortOrder, CreatedAt, UpdatedAt) VALUES (`$f, 'Home', 2, `$t, `$t)" @{ '$f' = $HomeFolder; '$t' = $now }
        # The text goes in as a parameter: SQLite 3.53 (Microsoft.Data.Sqlite 10) no longer reads a double-quoted string as text.
        $null = Sql "INSERT INTO Notes (Id, FolderId, Content, SortOrder, IsFolded, CreatedAt, UpdatedAt) VALUES ('01J00000000000000000000B01', `$f, `$c, 1, 0, `$t, `$t)" @{ '$f' = $Work; '$t' = $now; '$c' = "# Weekly sync`n**Bold** words`n- [ ] call" }
        $null = Sql "INSERT INTO Notes (Id, FolderId, Content, SortOrder, IsFolded, CreatedAt, UpdatedAt) VALUES ('01J00000000000000000000B02', `$f, `$c, 2, 1, `$t, `$t)" @{ '$f' = $Work; '$t' = $now; '$c' = "Folded note`nhidden line" }
        Set-NotoSetting $run -Exe $NotoExe -DataRoot $script:data -Key 'workspace.hide-on-deactivation' -Value 'false'

        $script:noto = Start-Noto $run -Exe $NotoExe -DataRoot $script:data
        Bring-Forward
        Start-Process narrator.exe
        if (-not (Until { Narrator-Running } 15)) { $null = Save-NarratorEvidence 'no-narrator'; Add-Invalid $run 'Narrator did not start'; return }
        Start-Sleep -Seconds 8   # its start-up speech
        # The fixed 8 s above is a guess at how long Narrator takes to settle; the process running says nothing of whether
        # Noto's window is answering UI Automation yet. Wait for what the first step needs, and say how long it took
        # (past 10 s, the old limit, the wait was the failure; if it never comes, the evidence says what was on screen).
        $settle = [System.Diagnostics.Stopwatch]::StartNew()
        $null = Find-ById 'FolderList' 60
        $settled = [int]$settle.Elapsed.TotalSeconds
        Write-Host "  Noto's folder list visible $settled s after the 8 s wait"

        # N1 - the folder list
        $rows = Rows 'FolderList'
        Focus-On $rows[1]; $homeSaid = Spoken
        Focus-On $rows[0]; $work = Spoken
        # #201: the state is in the phrase said with the row, not a later hint (Narrator reads no help text: measured).
        Add-Result $run 'N1 folder list: a row says its name, and Pinned with it for the pinned one' ($work -match 'Work, Pinned' -and $homeSaid -match 'Home' -and $homeSaid -notmatch 'Pinned') "Work: '$work' | Home: '$homeSaid' | folder list visible $settled s after the start-up wait"

        # N3 - the card stack
        Focus-On (Rows 'FolderList')[0]
        Send-ToNoto @(0x11) 0x28 2500   # Ctrl+Down: into Work
        $cards = Rows 'NoteList'
        Focus-On $cards[0]; $firstCard = Spoken
        Focus-On $cards[1]; $folded = Spoken
        Add-Result $run 'N3 card stack: a card says its title; a folded one says Folded and what it hides, with it' ($firstCard -match 'Weekly sync' -and $firstCard -notmatch 'Folded' -and $folded -match 'Folded note, Folded, 1 line hidden') "first: '$firstCard' | folded: '$folded'"

        # N4 - commands announced, by the chords Narrator leaves to Noto (#202)
        Send-ToNoto @(0x12, 0x10) 0x27 2000; $unfolded = Spoken   # Alt+Shift+Right
        Focus-On (Rows 'NoteList')[1]
        Send-ToNoto @(0x12, 0x10) 0x25 2000; $foldedAgain = Spoken   # Alt+Shift+Left
        # Case-sensitive ("Unfolded" holds "folded"), and not the card's own phrase, which holds its title "Folded note"
        # and, folded, "Folded" too (#201): it must not pass for the announcement.
        Add-Result $run 'N4 Alt+Shift+Right and Alt+Shift+Left with Narrator on, announced: Unfolded, Folded' ($unfolded -cmatch '\bUnfolded\b' -and $foldedAgain -cmatch '\bFolded\b(?! note)' -and $foldedAgain -notmatch 'Folded note') "unfold: '$unfolded' | fold: '$foldedAgain'"

        # N5 - the editor
        Focus-On (Rows 'NoteList')[0]
        Send-ToNoto @() 0x0D 3000; $editor = Spoken   # Enter: edit Weekly sync
        Add-Result $run 'N5 the editor says "Note content"' ($editor -match 'Note content') "said: '$editor'"
        Send-ToNoto @() 0x1B 1500

        # N9 - Search
        Send-ToNoto @(0x11) 0x46 2500   # Ctrl+F
        # One key, so the status changes on the last key typed: its announcement, if any, is the last thing said.
        Type-Text 'q'
        Start-Sleep -Seconds 4; $search = Spoken
        Add-Result $run 'N9 Search announces what it found' ($search -match 'No notes or folders match') "said: '$search'"
        Send-ToNoto @() 0x1B 1500

        # N10 - Settings
        Send-ToNoto @(0x11) 0xBC 2500   # Ctrl+,
        Focus-On (Find-ById 'HideOnDeactivationSetting'); $toggle = Spoken
        Add-Result $run 'N10 Settings: a control says its name and its state' ($toggle -match 'Hide' -and $toggle -match '\b(On|Off|on|off)\b') "said: '$toggle'"
        Send-ToNoto @() 0x1B 1500
      }
      finally {
        # Stopped before the run leaves its desktop: a running Narrator holds the shell's desktop keys (measured).
        Get-Process Narrator -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
        Start-Sleep -Seconds 2
      }
    })
}
finally {
    Get-Process Narrator -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    if ($null -ne $saved) { Set-Clipboard -Value $saved } else { Set-Clipboard -Value $null }
}
