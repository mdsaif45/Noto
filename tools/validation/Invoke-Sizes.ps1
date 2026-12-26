#Requires -Version 7.4
<#
.SYNOPSIS
  The size matrix (docs/architecture/responsive-ui-plan.md, section 6): the drawer at 240, 360 and 600, each surface
  captured, and every enabled control fully inside it or in a More menu.

.DESCRIPTION
  A fresh isolated data root with four folders and five notes. Noto is started once per width and driven through UI
  Automation alone: no key, no pointer, and nothing is taken from the person at the computer. About a minute.

  A control's own rectangle is what Windows reports of it, already cut to what can be seen. So a button is compared with
  itself in the widest drawer: narrower there means cut off, and absent means it has to be in More. Fields that are as wide
  as the drawer by design are left out of the width comparison.

  The parts by themselves, at four sizes and in both themes, are tools/Noto.Gallery's (--capture).

.PARAMETER Known
  Controls known to be cut off until the phase that lays their surface out, as 'surface width name'. Each is still
  reported, and one that is no longer cut off fails, so the list only shrinks.

.EXAMPLE
  pwsh -NoProfile -File tools/validation/Invoke-Sizes.ps1 -NotoExe <path>\Noto.exe
#>
param(
    [Parameter(Mandatory)] [string] $NotoExe,
    [ValidateSet('Light', 'Dark')] [string] $Theme = 'Light',
    [string[]] $Known = @()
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
$run = New-ValidationRun 'sizes' -NotoExe $NotoExe
[void] $run.Seen.Add($PID)
Write-Host "run $($run.Id)  exe $NotoExe"

$AE = [System.Windows.Automation.AutomationElement]
$Scope = [System.Windows.Automation.TreeScope]
$CT = [System.Windows.Automation.ControlType]
$Widths = 600, 360, 240
$Fields = 'SearchBox', 'NoteEditor'
# Narrower on purpose: a folder's name is cut with an ellipsis, and the bin's button is its icon alone.
$Shrinks = 'RecentFoldersButton', 'RecycleBinButton'
# The same command under another name in More.
$InMoreAs = @{ 'Empty bin' = 'Empty the Recycle Bin'; 'Search' = 'Close search' }
$cache = [System.Windows.Automation.CacheRequest]::new()
foreach ($property in $AE::NameProperty, $AE::AutomationIdProperty, $AE::ControlTypeProperty, $AE::BoundingRectangleProperty, $AE::IsOffscreenProperty, $AE::IsEnabledProperty) { $cache.Add($property) }

function Find-ById([IntPtr] $Hwnd, [string] $Id, [int] $Tries = 30) {
    for ($i = 0; $i -lt $Tries; $i++) {
        $found = $AE::FromHandle($Hwnd).FindFirst($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::AutomationIdProperty, $Id))
        if ($found) { return $found }
        Start-Sleep -Milliseconds 100
    }
}

function Invoke-ById([IntPtr] $Hwnd, [string] $Id) {
    $element = Find-ById $Hwnd $Id
    if (-not $element) { throw "no $Id" }
    $element.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
    Start-Sleep -Milliseconds 600
}

# In a folder: its header's Search, or More's where the header has no room for it.
function Open-NoteSearch([IntPtr] $Hwnd) {
    $button = Find-ById $Hwnd 'SearchButton' 1
    if ($button -and -not $button.Current.IsOffscreen) { $button.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Toggle() }
    else {
        Invoke-ById $Hwnd 'NotesMoreButton'
        $named = [System.Windows.Automation.AndCondition]::new(
            [System.Windows.Automation.PropertyCondition]::new($AE::ProcessIdProperty, $script:noto.Pid),
            [System.Windows.Automation.PropertyCondition]::new($AE::ControlTypeProperty, $CT::MenuItem),
            [System.Windows.Automation.PropertyCondition]::new($AE::NameProperty, 'Search'))
        $AE::RootElement.FindFirst($Scope::Descendants, $named).GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
    }
    Start-Sleep -Milliseconds 600
}

function Set-Search([IntPtr] $Hwnd, [string] $Text) {
    (Find-ById $Hwnd 'SearchBox').GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($Text)
    Start-Sleep -Milliseconds 600
}

function Save-Window([IntPtr] $Hwnd, [string] $Path) {
    $r = New-Object NotoVal.Capture+RECT
    [void] [NotoVal.Capture]::GetWindowRect($Hwnd, [ref] $r)
    $bitmap = [System.Drawing.Bitmap]::new($r.R - $r.L, $r.B - $r.T)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $dc = $graphics.GetHdc()
    [void] [NotoVal.Capture]::PrintWindow($Hwnd, $dc, 2)
    $graphics.ReleaseHdc($dc); $graphics.Dispose()
    $bitmap.Save($Path); $bitmap.Dispose()
}

# Every enabled button and field that is shown, by its id (its name when it has none), with its rectangle.
function Get-Controls([IntPtr] $Hwnd) {
    $use = $cache.Activate()
    try { $all = $AE::FromHandle($Hwnd).FindAll($Scope::Descendants, [System.Windows.Automation.Condition]::TrueCondition) } finally { $use.Dispose() }
    $controls = [ordered]@{}
    foreach ($element in $all) {
        $c = $element.Cached
        if ($c.ControlType -notin $CT::Button, $CT::Edit, $CT::ComboBox, $CT::CheckBox -or -not $c.IsEnabled -or $c.IsOffscreen) { continue }
        if ($c.BoundingRectangle.IsEmpty -or $c.BoundingRectangle.Width -le 0) { continue }
        $key = if ($c.AutomationId) { $c.AutomationId } else { $c.Name }
        if ($key) { $controls[$key] = @{ Name = $c.Name; Rect = $c.BoundingRectangle } }
    }
    $controls
}

# What the surface's More menus list (its header's and its action bar's), each opened through UI Automation.
function Get-MoreNames([IntPtr] $Hwnd) {
    foreach ($id in 'ActionBarMore', 'FoldersMoreButton', 'NotesMoreButton', 'BinMoreButton') {
        $more = Find-ById $Hwnd $id 1
        if ($more -and -not $more.Current.IsOffscreen) { Get-MenuNames $more }
    }
}

function Get-MenuNames($more) {
    $owned = [System.Windows.Automation.PropertyCondition]::new($AE::ProcessIdProperty, $script:noto.Pid)
    $isItem = [System.Windows.Automation.PropertyCondition]::new($AE::ControlTypeProperty, $CT::MenuItem)
    # Waited for, not slept for; opened a second time if something else on the desktop closed it.
    for ($try = 0; $try -lt 2; $try++) {
        $more.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
        for ($i = 0; $i -lt 20; $i++) {
            Start-Sleep -Milliseconds 100
            $items = foreach ($window in $AE::RootElement.FindAll($Scope::Children, $owned)) { $window.FindAll($Scope::Descendants, $isItem) | ForEach-Object { $_.Current.Name } }
            if ($items) { return @($items | Select-Object -Unique) }
        }
    }
    @()
}

$seen = @{}
$cut = [System.Collections.Generic.List[string]]::new()

function Test-Surface([IntPtr] $Hwnd, [string] $Surface, [int] $Width) {
    Save-Window $Hwnd (Join-Path $run.Root "$Surface-$Width.png")
    $now = Get-Controls $Hwnd
    if ($Width -eq $Widths[0]) { $seen[$Surface] = $now }
    $wide = $seen[$Surface]
    $root = $AE::FromHandle($Hwnd).Current.BoundingRectangle
    $missing = @($wide.Keys | Where-Object { -not $now.Contains($_) })
    $listed = @(if ($missing) { Get-MoreNames $Hwnd })
    $problems = @(
        foreach ($key in $now.Keys) {
            $rect = $now[$key].Rect
            $natural = if ($wide.Contains($key)) { $wide[$key].Rect.Width } else { $rect.Width }
            if ($rect.Left -lt $root.Left -1 -or $rect.Right -gt $root.Right + 1) { "$key is outside the drawer" }
            elseif ($key -notin $Fields -and $key -notin $Shrinks -and $rect.Width -lt $natural - 1) { "$key is cut to $([int] $rect.Width) of $([int] $natural)" }
        }
        foreach ($key in $missing) { $name = $wide[$key].Name; if ($name -notin $listed -and $InMoreAs[$name] -notin $listed) { "$key is not shown and not in More" } }
    )
    $unexpected = @($problems | Where-Object { "$Surface $Width $(($_ -split ' ')[0])" -notin $Known })
    foreach ($problem in $problems) { $cut.Add("$Surface $Width $(($problem -split ' ')[0])") }
    Add-Result $run "$Surface at $Width`: every enabled control is inside the drawer or in More" (-not $unexpected -and $now.Count -gt 0) "controls=$($now.Count) more=[$($listed -join ', ')] $($problems -join '; ')"
}

$data = Join-Path $run.Root 'data'
New-Item -ItemType Directory $data | Out-Null
try {
    $noto = Start-Noto $run -Exe $NotoExe -DataRoot $data
    [void] (Stop-Noto $noto)

    $now = [DateTimeOffset]::UtcNow.ToString('O')
    $work = '01J0000000000000000000F061'
    $order = 0
    foreach ($folder in @($work, 'Work', $null), @('01J0000000000000000000F062', 'Home and weekend errands list', $null), @('01J0000000000000000000F063', 'Reading', $null), @('01J0000000000000000000F064', 'Old projects', $now)) {
        $order++
        $deleted = if ($folder[2]) { $folder[2] } else { [DBNull]::Value }
        $null = Invoke-NotoSql $run -Exe $NotoExe -DataRoot $data -Sql 'INSERT INTO Folders (Id, Name, SortOrder, CreatedAt, UpdatedAt, DeletedAt) VALUES ($i, $n, $s, $t, $t, $d)' -Parameters @{ '$i' = $folder[0]; '$n' = $folder[1]; '$s' = $order; '$t' = $now; '$d' = $deleted }
    }
    foreach ($text in "## Weekly sync`n`n**Attendees:** Priya, Tom, me`n- [ ] Tom: fix the *startup* crash", 'Meeting notes with a fairly long first line that has to wrap or be cut in a narrow drawer', "Quick thought`nShort.") {
        $order++
        $null = Invoke-NotoSql $run -Exe $NotoExe -DataRoot $data -Sql 'INSERT INTO Notes (Id, FolderId, Content, SortOrder, CreatedAt, UpdatedAt) VALUES ($i, $f, $c, $s, $t, $t)' -Parameters @{ '$i' = "01J00000000000000000000X0$order"; '$f' = $work; '$c' = $text; '$s' = $order; '$t' = $now }
    }
    $settings = @{ 'workspace.open-last-folder' = 'true'; 'workspace.hide-on-deactivation' = 'false'; 'appearance.new-note-color' = 'none'; 'appearance.theme' = $Theme }
    foreach ($key in $settings.Keys) { Set-NotoSetting $run -Exe $NotoExe -DataRoot $data -Key $key -Value $settings[$key] }

    foreach ($width in $Widths) {
        Set-NotoSetting $run -Exe $NotoExe -DataRoot $data -Key 'workspace.width' -Value "$width"
        Set-NotoSetting $run -Exe $NotoExe -DataRoot $data -Key 'workspace.recent-folders' -Value $work
        $script:noto = Start-Noto $run -Exe $NotoExe -DataRoot $data
        $hwnd = $noto.Hwnd
        Test-Surface $hwnd 'notes' $width
        Open-NoteSearch $hwnd
        Set-Search $hwnd 'the'
        Test-Surface $hwnd 'notesearch' $width
        # New note closes Search: the note is edited in the list.
        Invoke-ById $hwnd 'NewNoteButton'
        Start-Sleep -Milliseconds 400
        Test-Surface $hwnd 'editing' $width
        Invoke-ById $hwnd 'BackButton'
        Test-Surface $hwnd 'folders' $width
        Set-Search $hwnd 'the'
        Test-Surface $hwnd 'search' $width
        Invoke-ById $hwnd 'RecycleBinButton'
        Test-Surface $hwnd 'bin' $width
        # Its actions are for the entry selected.
        $entry = (Find-ById $hwnd 'RecycleBinList').FindFirst($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::ControlTypeProperty, $CT::ListItem))
        $entry.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
        Start-Sleep -Milliseconds 400
        Test-Surface $hwnd 'binselected' $width
        [void] (Stop-Noto $noto)
    }

    $stale = @($Known | Where-Object { $_ -notin $cut })
    Add-Result $run 'nothing listed as known is mended already' (-not $stale) "stale=[$($stale -join ', ')]"
}
finally {
    [void] (Stop-RunProcesses $run)
}

exit (Complete-ValidationRun $run 'Sizes')
