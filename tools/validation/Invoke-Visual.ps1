#Requires -Version 7.4
<#
.SYNOPSIS
  Visual acceptance, Light and Dark (the visual refresh): every surface captured for review, and what can be measured,
  measured: the top edge, the folder rows, the selected state, the cards' rhythm, the type hierarchy, the edited card's
  edge and the Settings controls' right edge.

.DESCRIPTION
  A fresh isolated data root seeded with two folders of realistic notes: a pinned folder and note, an image-rich note
  whose pictures this script draws, and a binned note and folder for the Recycle Bin. For each theme, Noto is started,
  brought forward with the activation hotkey, and every surface is captured with PrintWindow (what the compositor
  draws). Keys reach Noto only while it is verifiably the foreground window. High contrast is the user's own palette
  and a system setting this script never changes: its guards are DesignSystemGuardTests'.

  For each theme (Light is 1-6, Dark 7-12), then 13:
     1  the top 8 pixel rows inside the floating card's rim are the workspace's own surface, not a light strip
     2  folder rows are one height; the selected row has the accent pill and a fill off the sidebar, the other neither
     3  note cards: one gap between each, every card the same width and left edge
     4  type: the surface title is the heading size, a step above the body
     5  the edited card takes the accent on its edge
     6  Settings: every control in every group ends at the same right edge
    13  every surface captured in both themes: folders, stack, editor, image-rich note, search, settings, recycle bin
    15  per theme: a coloured card (F7, #150) is tinted off an uncoloured card's fill, and its help text names the colour
    17  per theme: Settings' Note colour style set to Bar (#191), live: the coloured card's fill is an uncoloured card's,
        its leading edge keeps the colour's marker, and its help text still names the colour; back to Background, it is
        tinted again
    18  per theme: Settings' Line height set to Relaxed (#234), live, makes a multi-line card taller, and Normal gives back
        the height it had with nothing stored (the look before the setting); the same for Paragraph spacing
    16  per theme: a #rrggbb code (F14, #155) shows a swatch of its colour, and UI Automation reads the card's text as
        written, with no object character for the swatch
    25  per theme: a Blue card being edited has the same background pixel as the Blue card read (tolerance 3), and that
        pixel is not an uncoloured card's: the editor is the card's colour, not a card-coloured box inside its tint
    26  per theme: Settings' Note colour style set to Fill (2026-12-02), live: the Blue card's fill pixel is the Blue
        fill (Light #DAEAFF, Dark #1F3452; tolerance 3), it keeps no marker, its text reads on it at 4.5:1, and the
        card being edited is the same fill; back to Background, it is tinted again
    24  per theme: the editor's right-click menu (#327, the framework's text menu) is drawn in that theme, sampled
        with the same popup-fill helper as 14
    19  per theme: Settings' New note colour set to Blue (#245), Ctrl+N makes a blue note; Show colour chips off hides
        that note's #ff0000 chip live, its text read as written; on again, the chip is back; both settings put back
    23  per theme: hovering the card bar's Colour button on a Blue card (#324) draws a small shade of the card's tint (the
        text colour at 8 %), not the flat grey hover fill: read at the button's corner against the tint beside it
    14  per theme: a folder's context menu and a Settings drop-down list are drawn in that theme (F2: the window's
        content is pinned Dark under a see-through window, and the chosen theme is set on the drawer below it)
    20  a theme file (#269, ADR-023): docs/themes/example.nototheme ("Harbour") seeded into the isolated data root's
        themes folder and chosen in the setting draws the drawer in its light background, on the very brushes Colors.xaml
        declares (trace shared=True); Settings' Theme row shows Harbour; choosing Default there applies it live
        (trace applied=Default), stores an empty setting, and gives Noto's own surface back
    21  Noto's own colours as recorded at start-up (trace `Noto.Theme own ...`: the window, card and text of Light and
        of Dark) are Colors.xaml's, whatever Windows' app mode is: Light's card FFFFFF, Dark's 241F2D. A read of the
        dictionaries in the application's theme would record the app mode's colours in both (#269, ADR-023 section 6)
    22  per theme: the scroll bar is the design system's own, thin and in the page's right margin (#328, #335): on the note
        stack (a folder of many cards) AND on Settings (scrolled, so it needs a bar), the thumb, idle, is the custom thumb
        colour (the overlay at its idle opacity over what is behind it), at most 6 DIP wide (4 at rest) and not the
        framework's; it is right of every card and control; on the stack, with another window in front the thumb is gone,
        and back in front it returns

.EXAMPLE
  pwsh -NoProfile -File tools/validation/Invoke-Visual.ps1 -NotoExe <path>\Noto.exe
#>
param([Parameter(Mandatory)] [string] $NotoExe, [int] $Tolerance = 12)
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

$run = New-ValidationRun 'visual'
Write-Host "run $($run.Id)  exe $NotoExe"

$AE = [System.Windows.Automation.AutomationElement]
$Scope = [System.Windows.Automation.TreeScope]
$CT = [System.Windows.Automation.ControlType]
$TP = [System.Windows.Automation.TextPattern]
$Work = '01J0000000000000000000F051'; $HomeFolder = '01J0000000000000000000F052'; $OldFolder = '01J0000000000000000000F053'
$ManyFolder = '01J0000000000000000000F054'   # 22 (#328): forty cards, so the stack scrolls and its scroll bar is on screen
# ULIDs: Crockford base32, no I, L, O or U.
$Harbour = '01J00000000000000000000P01'; $Hills = '01J00000000000000000000P02'
$Notes = @(
    @('01J00000000000000000000V01', $Work, "## Weekly sync`n`n**Attendees:** Priya, Tom, me`n`n- [ ] Tom: fix the *startup* crash`n- [x] book the room`n`nSee [the RFC](https://example.com/rfc) and ``release.md``.", 1, $null),
    @('01J00000000000000000000V02', $Work, "Project plan`nBrand red: #E81123.`n`nMilestones, owners and the release date. https://example.com/plan", 0, $null),
    @('01J00000000000000000000V04', $Work, "Trip photos`n![The harbour at dusk](attachments/$Harbour.png)`nThe harbour at dusk, from the hill path.`n![The hills](attachments/$Hills.png)", 0, $null),
    @('01J00000000000000000000V06', $Work, "Reading list`n- Piranesi`n- The Dispossessed`n`n- Middlemarch", 0, $null),
    @('01J00000000000000000000V03', $HomeFolder, "# Groceries`n- [ ] milk`n- [x] bread`n- [ ] **coffee**", 0, $null),
    @('01J00000000000000000000V05', $HomeFolder, "Draft agenda`n`nAn older draft, moved to the bin.", 0, 'binned')
)

function Sql($Data, [string] $Text, [hashtable] $Parameters = @{}) {
    $db = Join-Path $Data 'noto.db'; Assert-UnderRun $run $db
    Initialize-NotoSqlite $NotoExe
    $c = [Microsoft.Data.Sqlite.SqliteConnection]::new("Data Source=$db"); $c.Open()
    try { $cmd = $c.CreateCommand(); $cmd.CommandText = $Text; foreach ($k in $Parameters.Keys) { [void]$cmd.Parameters.AddWithValue($k, $Parameters[$k]) }; [void]$cmd.ExecuteNonQuery() }
    finally { $c.Close(); [Microsoft.Data.Sqlite.SqliteConnection]::ClearAllPools() }
}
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
# The Settings controls this script uses, and their pages (#386): only the selected page is in the tree.
$VisualPageOf = @{ ThemeSetting = 'Appearance'; ThemeFileSetting = 'Appearance'; NoteColorStyleSetting = 'Appearance'; NewNoteColorSetting = 'Appearance'; ColorChipsSetting = 'Appearance'; LineHeightSetting = 'Appearance'; ParagraphSpacingSetting = 'Appearance'; SideSetting = 'Sidebar' }
function Select-SettingsPage([string] $Page) {
    <# Chosen through UI Automation, the page list's items being named for their page. #>
    $nav = By-Id 'SettingsNav'
    if ($nav) {
        $item = $nav.FindFirst($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::NameProperty, $Page))
        if ($item) { $item.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select(); Start-Sleep -Milliseconds 400 }
    }
}
function Find-ById([string] $Id, [int] $Seconds = 10) {
    <#
      Visible, or brought into view: a Settings control that is there but scrolled out of view (each new Settings row
      pushes the middle sections further down) is scrolled to by the page's own scroll pattern, in steps from the top,
      as Invoke-Settings' Show-Id does. Never by focus.
    #>
    $deadline = (Get-Date).AddSeconds($Seconds)
    while ((Get-Date) -lt $deadline) {
        $e = By-Id $Id
        if ($e -and -not $e.Current.IsOffscreen) { return $e }
        if (-not $e -and $VisualPageOf.ContainsKey($Id)) { Select-SettingsPage $VisualPageOf[$Id] }
        $scroll = if ($e) { By-Id 'SettingsScroll' }
        if ($scroll) {
            foreach ($percent in 0, 10, 20, 30, 40, 50, 60, 70, 80, 90, 100) {
                $scroll.GetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern).SetScrollPercent(-1, $percent)
                Start-Sleep -Milliseconds 300
                $e = By-Id $Id
                if ($e -and -not $e.Current.IsOffscreen) { return $e }
            }
        }
        Start-Sleep -Milliseconds 200
    }
    throw "no visible element '$Id' within ${Seconds}s"
}
function Items($List) { @($List.FindAll($Scope::Children, [System.Windows.Automation.PropertyCondition]::new($AE::ControlTypeProperty, $CT::ListItem)) | Where-Object { -not $_.Current.IsOffscreen }) }
function Enter-Folder([string] $Title) {
    <# Selects the folder row titled $Title (by its selection pattern, never by position: which folder is selected carries over from the case before), focuses it and enters its stack (Ctrl+Down). #>
    $row = @(Items (Find-ById 'FolderList') | Where-Object { (Get-RowTitle $_.Current.Name) -eq $Title })[0]
    if (-not $row) { throw "no folder row '$Title'" }
    $row.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select(); Start-Sleep -Milliseconds 400
    $row.SetFocus(); Start-Sleep -Milliseconds 300
    Send-ToNoto @(0x11) 0x28 1200
}
function Send-ToNoto([int[]] $Mods, [int] $Key, [int] $Wait = 600) {
    $front = [NotoVal.Win32]::GetForegroundWindow()
    if ($front -ne $script:noto.Hwnd -and $front -ne (Settings-Hwnd)) { throw 'refusing to send keys: neither the drawer nor the Settings window is the foreground window' }
    $rev = [int[]]$Mods.Clone(); [array]::Reverse($rev)
    [NotoVal.Win32]::Keys(@(@($Mods | ForEach-Object { [NotoVal.Win32]::Vk($_, $false) }) + @([NotoVal.Win32]::Vk($Key, $false), [NotoVal.Win32]::Vk($Key, $true)) + @($rev | ForEach-Object { [NotoVal.Win32]::Vk($_, $true) })))
    Start-Sleep -Milliseconds $Wait
}
function Type-Text([string] $Text) {
    foreach ($ch in $Text.ToCharArray()) {
        if ([NotoVal.Win32]::GetForegroundWindow() -ne $script:noto.Hwnd) { throw 'refusing to type: Noto is not the foreground window' }
        $down = New-Object NotoVal.Win32+INPUT; $down.type = 1; $down.wScan = [uint16]$ch; $down.dwFlags = 4
        $up = New-Object NotoVal.Win32+INPUT; $up.type = 1; $up.wScan = [uint16]$ch; $up.dwFlags = 6
        [NotoVal.Win32]::Keys(@($down, $up)); Start-Sleep -Milliseconds 40
    }
    Start-Sleep -Milliseconds 500
}
function Bring-Forward {
    $null = Set-ForegroundByKeyboard $script:target
    Send-ActivationChord -AllowedForeground $script:target.Hwnd
    if ([NotoVal.Win32]::GetForegroundWindow() -ne $script:noto.Hwnd) { throw 'the hotkey did not bring Noto forward' }
}
function Capture-Window([IntPtr] $Hwnd = [IntPtr]::Zero) {
    if ($Hwnd -eq [IntPtr]::Zero) { $Hwnd = $script:noto.Hwnd }
    $r = New-Object NotoVal.Capture+RECT; [void][NotoVal.Capture]::GetWindowRect($Hwnd, [ref]$r)
    $bmp = New-Object System.Drawing.Bitmap ($r.R - $r.L), ($r.B - $r.T)
    $g = [System.Drawing.Graphics]::FromImage($bmp); $dc = $g.GetHdc()
    try { [void][NotoVal.Capture]::PrintWindow($Hwnd, $dc, 2) } finally { $g.ReleaseHdc($dc); $g.Dispose() }
    [pscustomobject]@{ Bitmap = $bmp; Left = $r.L; Top = $r.T }
}
function Shot([string] $Name, [IntPtr] $Hwnd = [IntPtr]::Zero) {
    $c = Capture-Window $Hwnd
    try { $c.Bitmap.Save((Join-Path $run.Root "$Name.png"), [System.Drawing.Imaging.ImageFormat]::Png) } finally { $c.Bitmap.Dispose() }
    "$Name.png"
}
function Top-Edge {
    <#
      The largest channel difference between any pixel of the 8 rows below the card's top and the surface under the
      header's buttons, across the middle of the window. Not docked, the drawer is a card inside the window (D10):
      DrawerFloatInset (8 DIP) of see-through room comes first, then the card's own 1 DIP rim, both left out. The
      surface is read 44 DIP into the card, in the header's bottom padding (8 of padding, 32 of buttons, 8 of padding).
    #>
    $c = Capture-Window; $bmp = $c.Bitmap
    try {
        $dpi = [NotoVal.Capture]::GetDpiForWindow($script:noto.Hwnd) / 96.0
        $card = [int][Math]::Round(8 * $dpi); $first = $card + [int][Math]::Ceiling($dpi); $below = $card + [int][Math]::Round(44 * $dpi)
        $worst = 0
        for ($x = [int]($bmp.Width * 0.2); $x -lt [int]($bmp.Width * 0.8); $x += 4) {
            $surface = $bmp.GetPixel($x, $below)
            for ($y = $first; $y -lt $first + 8; $y++) {
                $p = $bmp.GetPixel($x, $y)
                $worst = [Math]::Max($worst, [Math]::Max([Math]::Abs($p.R - $surface.R), [Math]::Max([Math]::Abs($p.G - $surface.G), [Math]::Abs($p.B - $surface.B))))
            }
        }
        $s = $bmp.GetPixel([int]($bmp.Width / 2), $below); $t = $bmp.GetPixel([int]($bmp.Width / 2), $first + 1)
        [pscustomobject]@{ Worst = $worst; Surface = '#{0:X2}{1:X2}{2:X2}' -f $s.R, $s.G, $s.B; Top = '#{0:X2}{1:X2}{2:X2}' -f $t.R, $t.G, $t.B }
    }
    finally { $bmp.Dispose() }
}
function Accent([System.Drawing.Color] $p) { ([Math]::Max($p.R, [Math]::Max($p.G, $p.B)) - [Math]::Min($p.R, [Math]::Min($p.G, $p.B))) -ge 60 }
function Region-Stats($Rect, [int] $Band = 0) {
    <#
      Inside a screen rectangle (or only its left $Band pixels): how many pixels are a saturated colour (the accent;
      Noto's own surfaces and text are grey), and the most common grey fill.
    #>
    if ([double]::IsInfinity($Rect.X)) { return $null }   # not on screen: the check fails, the run goes on
    $c = Capture-Window; $bmp = $c.Bitmap
    try {
        $x0 = [Math]::Max(0, [int]$Rect.X - $c.Left); $y0 = [Math]::Max(0, [int]$Rect.Y - $c.Top)
        $x1 = [Math]::Min($bmp.Width, [int]($Rect.X + $Rect.Width) - $c.Left); $y1 = [Math]::Min($bmp.Height, [int]($Rect.Y + $Rect.Height) - $c.Top)
        if ($Band -gt 0) { $x1 = [Math]::Min($x1, $x0 + $Band) }
        $accent = 0; $fills = @{}
        for ($y = $y0; $y -lt $y1; $y++) {
            for ($x = $x0; $x -lt $x1; $x++) {
                $p = $bmp.GetPixel($x, $y)
                if (Accent $p) { $accent++ } else { $fills[$p.ToArgb()] = 1 + [int]$fills[$p.ToArgb()] }
            }
        }
        $fill = [System.Drawing.Color]::FromArgb(($fills.GetEnumerator() | Sort-Object Value -Descending | Select-Object -First 1).Key)
        [pscustomobject]@{ Accent = $accent; Fill = $fill }
    }
    finally { $bmp.Dispose() }
}
function Edge-Share($Rect, [System.Drawing.Color] $Want, [int] $Tolerance = 24) {
    <# The share of the pixels along a rectangle's top edge (the two rows at it, clear of its round corners) that are within $Tolerance of a colour. #>
    $c = Capture-Window; $bmp = $c.Bitmap
    try {
        $x0 = [int]$Rect.X - $c.Left + 40; $x1 = [int]($Rect.X + $Rect.Width) - $c.Left - 40; $y = [int]$Rect.Y - $c.Top
        $hit = 0; $all = 0
        for ($x = $x0; $x -lt $x1; $x += 2) { $all++; if ((Distance $bmp.GetPixel($x, $y) $Want) -le $Tolerance -or (Distance $bmp.GetPixel($x, $y + 1) $Want) -le $Tolerance) { $hit++ } }
        if ($all -eq 0) { 0 } else { $hit / $all }
    }
    finally { $bmp.Dispose() }
}
function Switch-Track($Element) {
    <#
      An "on" switch's track as drawn (its accent pixels inside the element): whether its rounded ends are both whole
      (at the track's top row, the two ends are inset alike: a clipped end is square) and how far its right end stands
      from the element's right edge. Switches are in the Settings window (#386), so that window is the one captured.
    #>
    $c = Capture-Window (Settings-Hwnd); $bmp = $c.Bitmap
    try {
        $r = $Element.Current.BoundingRectangle
        $x0 = [int]$r.X - $c.Left; $x1 = [int]($r.X + $r.Width) - $c.Left; $y0 = [int]$r.Y - $c.Top; $y1 = [int]($r.Y + $r.Height) - $c.Top
        $rows = @(for ($y = $y0; $y -lt $y1; $y++) {
                $xs = @(for ($x = $x0; $x -lt $x1; $x++) { if (Accent $bmp.GetPixel($x, $y)) { $x } })
                if ($xs.Count -ge 6) { [pscustomobject]@{ Y = $y; Min = $xs[0]; Max = $xs[-1] } }
            })
        if ($rows.Count -eq 0) { return $null }
        $left = ($rows | Measure-Object Min -Minimum).Minimum; $right = ($rows | Measure-Object Max -Maximum).Maximum
        [pscustomobject]@{ Width = $right - $left + 1; TopLeftInset = $rows[0].Min - $left; TopRightInset = $right - $rows[0].Max; FromEdge = $x1 - 1 - $right }
    }
    finally { $bmp.Dispose() }
}
function Screen-Pixel([int] $X, [int] $Y) {
    $b = New-Object System.Drawing.Bitmap 1, 1
    try { $g = [System.Drawing.Graphics]::FromImage($b); try { $g.CopyFromScreen($X, $Y, 0, 0, $b.Size) } finally { $g.Dispose() }; $b.GetPixel(0, 0) } finally { $b.Dispose() }
}
function Popup-Fill([string] $ClassName, [switch] $Right) {
    <# The fill of the last open popup item of that class, read off the screen: a popup is not in the window's capture. #>
    $items = @($AE::RootElement.FindAll($Scope::Descendants, [System.Windows.Automation.AndCondition]::new([System.Windows.Automation.PropertyCondition]::new($AE::ClassNameProperty, $ClassName), [System.Windows.Automation.PropertyCondition]::new($AE::ProcessIdProperty, $script:noto.Pid))) | Where-Object { -not $_.Current.IsOffscreen })
    if (-not $items.Count) { return $null }
    # The most common of the items' own pixels: one item can be laid out but not drawn (a text menu's own overflow).
    $pixels = @($items | ForEach-Object { $_.Current.BoundingRectangle } | Where-Object { -not [double]::IsInfinity($_.X) -and $_.Width -gt 0 } | ForEach-Object {
            Screen-Pixel ([int]$(if ($Right) { $_.Right - 6 } else { $_.Left + 4 })) ([int]($_.Top + $_.Height / 2)) })
    ($pixels | Group-Object { $_.ToArgb() } | Sort-Object Count -Descending | Select-Object -First 1).Group[0]
}
function Screen-Shot([string] $Name) {
    <# The drawer and the 400 px left of it as the screen shows them, popups included. #>
    $r = $AE::FromHandle($script:noto.Hwnd).Current.BoundingRectangle; $left = [Math]::Max(0, [int]$r.X - 400)
    $b = New-Object System.Drawing.Bitmap ([int]($r.X + $r.Width) - $left), ([int]$r.Height)
    try { $g = [System.Drawing.Graphics]::FromImage($b); try { $g.CopyFromScreen($left, [int]$r.Y, 0, 0, $b.Size) } finally { $g.Dispose() }; $b.Save((Join-Path $run.Root "$Name.png"), [System.Drawing.Imaging.ImageFormat]::Png) } finally { $b.Dispose() }
    "$Name.png"
}
function Colour-Count($Rect, [System.Drawing.Color] $Want, [int] $Tolerance = 24) {
    <# How many pixels inside a screen rectangle are within $Tolerance of a colour (a swatch, F14). #>
    $c = Capture-Window; $bmp = $c.Bitmap
    try {
        $x0 = [Math]::Max(0, [int]$Rect.X - $c.Left); $y0 = [Math]::Max(0, [int]$Rect.Y - $c.Top)
        $x1 = [Math]::Min($bmp.Width, [int]($Rect.X + $Rect.Width) - $c.Left); $y1 = [Math]::Min($bmp.Height, [int]($Rect.Y + $Rect.Height) - $c.Top)
        $n = 0
        for ($y = $y0; $y -lt $y1; $y++) { for ($x = $x0; $x -lt $x1; $x++) { if ((Distance $bmp.GetPixel($x, $y) $Want) -le $Tolerance) { $n++ } } }
        $n
    }
    finally { $bmp.Dispose() }
}
function Bar-Strip($List, [double] $Scale, [IntPtr] $Hwnd = [IntPtr]::Zero) {
    <#
      A scroll bar thumb as drawn (22, #328, #335), in the right 7 DIP of a viewer's rectangle, which reaches into the page's
      margin: on each of twelve rows the pixels there that differ from the page's surface (the innermost column, the gap
      beside the thumb) are the thumb's; the outermost column is the drawer's own rim; the row with the most is taken. Returns the fill, how many columns, their
      left-most and right-most x (screen), the width in DIP, the middle column's colour and every sampled pixel.
    #>
    $r = $List.Current.BoundingRectangle
    $c = Capture-Window $Hwnd; $bmp = $c.Bitmap
    try {
        $right = [int]($r.X + $r.Width) - $c.Left; $best = $null
        foreach ($i in 1..12) {
            $y = [int]($r.Y + $r.Height * $i / 13) - $c.Top
            if ($y -lt 0 -or $y -ge $bmp.Height) { continue }
            $fill = $bmp.GetPixel($right - [int](7 * $Scale), $y)
            $xs = @(for ($x = $right - [int](7 * $Scale) + 1; $x -lt $right - 1; $x++) { if ((Distance $bmp.GetPixel($x, $y) $fill) -ge 20) { $x } })
            $cols = @($xs | ForEach-Object { $bmp.GetPixel($_, $y) })
            if (-not $best -or $cols.Count -gt $best.Columns) {
                $best = [pscustomobject]@{ Fill = $fill; Columns = $cols.Count; WidthDip = $cols.Count / $Scale; Row = $y + $c.Top
                    Left = $(if ($xs.Count) { $xs[0] + $c.Left }); Right = $(if ($xs.Count) { $xs[-1] + $c.Left })
                    Colour = $(if ($cols.Count) { $cols[[int][Math]::Floor($cols.Count / 2)] })
                    Pixels = ($cols | ForEach-Object { '#{0:X2}{1:X2}{2:X2}' -f $_.R, $_.G, $_.B }) -join ' ' }
            }
        }
        $best
    }
    finally { $bmp.Dispose() }
}
function Hex($Colour) { if ($Colour) { '#{0:X2}{1:X2}{2:X2}' -f $Colour.R, $Colour.G, $Colour.B } else { 'none' } }
function Blend([System.Drawing.Color] $Fill, [int] $Over, [double] $Alpha) {
    [System.Drawing.Color]::FromArgb(255, [int]($Fill.R * (1 - $Alpha) + $Over * $Alpha), [int]($Fill.G * (1 - $Alpha) + $Over * $Alpha), [int]($Fill.B * (1 - $Alpha) + $Over * $Alpha))
}
function Bar-Check([string] $Where, [string] $Theme, $Strip, [double] $ContentRight) {
    <#
      22: one surface's idle thumb. Its colour is the design system's (#1C1723 in Light, #F4F1F7 in Dark, at alpha 0x80, at the
      idle opacity 0.5, over the fill: within 14 of that) and not the framework's (ControlStrongFill: black 45% in Light, white
      55% in Dark: at least 20 away); it is at most 6 DIP wide (4 at rest); and it is right of every card or control.
    #>
    $custom = if ($Strip) { Blend $Strip.Fill $(if ($Theme -eq 'Light') { 0x1A } else { 0xF2 }) (0.5 * 0x80 / 255.0) }
    $framework = if ($Strip) { if ($Theme -eq 'Light') { Blend $Strip.Fill 0 (0x72 / 255.0) } else { Blend $Strip.Fill 255 (0x8B / 255.0) } }
    $ok = [bool]($Strip -and $Strip.Columns -gt 0 -and $Strip.WidthDip -le 6 -and $Strip.Colour -and (Distance $Strip.Colour $custom) -le 14 -and (Distance $Strip.Colour $framework) -ge 20)
    Add-Result $run "22 ${Theme}: ${Where}: the scroll bar thumb, idle, is the custom thumb colour and at most 6 DIP wide" $ok "columns=$($Strip.Columns) middle colour=$(Hex $Strip.Colour) expected=$(Hex $custom) framework=$(Hex $framework) fill=$(Hex $Strip.Fill) pixels=[$($Strip.Pixels)]"
    Add-Result $run "22 ${Theme}: ${Where}: the thumb is in the right margin, over no card or control" ([bool]($Strip -and $Strip.Columns -gt 0 -and $ContentRight -gt 0 -and $Strip.Left -ge $ContentRight)) "thumb x=$($Strip.Left)..$($Strip.Right) content ends at $ContentRight"
}
function Hide-Check([string] $Where, [string] $Theme, $List, $Before, [double] $Scale) {
    <#
      22 (#335): the bars follow the window's activation. Another window of this run takes the foreground: the thumb is gone.
      Noto is then brought forward again and the thumb is back. Noto stays shown behind it: the run turns hiding off.
    #>
    $null = Set-ForegroundByKeyboard $script:target
    Start-Sleep -Milliseconds 800
    $shown = [NotoVal.Win32]::IsWindowVisible($script:noto.Hwnd)
    $away = Bar-Strip $List $Scale
    Bring-Forward
    Start-Sleep -Milliseconds 800
    $back = Bar-Strip $List $Scale
    Add-Result $run "22 ${Theme}: ${Where}: with another window in front the thumb is gone; back in front it returns" ([bool]($shown -and $Before.Columns -gt 0 -and $away -and $away.Columns -eq 0 -and $back.Columns -gt 0)) "Noto still shown=$shown; columns before=$($Before.Columns) away=$($away.Columns) back=$($back.Columns)"
}
function In-Theme([string] $Theme, $Pixel) { if (-not $Pixel) { return $false }; $l = ($Pixel.R + $Pixel.G + $Pixel.B) / 3; if ($Theme -eq 'Light') { $l -gt 180 } else { $l -lt 90 } }
function Distance([System.Drawing.Color] $a, [System.Drawing.Color] $b) { [Math]::Max([Math]::Abs($a.R - $b.R), [Math]::Max([Math]::Abs($a.G - $b.G), [Math]::Abs($a.B - $b.B))) }
function Font-Size($Element) {
    try { [double]$Element.GetCurrentPattern($TP::Pattern).DocumentRange.GetAttributeValue($TP::FontSizeAttribute) } catch { $null }
}
function New-Photo([string] $Path, [System.Drawing.Color] $From, [System.Drawing.Color] $To) {
    Assert-UnderRun $run $Path
    $bmp = New-Object System.Drawing.Bitmap 800, 450
    try {
        $g = [System.Drawing.Graphics]::FromImage($bmp)
        try {
            $brush = New-Object System.Drawing.Drawing2D.LinearGradientBrush ([System.Drawing.Rectangle]::new(0, 0, 800, 450)), $From, $To, 60
            $g.FillRectangle($brush, 0, 0, 800, 450); $brush.Dispose()
        }
        finally { $g.Dispose() }
        $bmp.Save($Path, [System.Drawing.Imaging.ImageFormat]::Png)
    }
    finally { $bmp.Dispose() }
}

$script:log = [NotoVal.DebugLog]::new()
try {
exit (Invoke-IsolatedRun $run -Title 'Visual acceptance' -Body {
    Assert-ChordFree $run
    $script:target = Start-TargetApp $run
    $script:data = Join-Path $run.Root 'data'; New-Item -ItemType Directory $script:data | Out-Null
    $first = Start-Noto $run -Exe $NotoExe -DataRoot $script:data
    if (-not (Stop-Noto $first)) { throw 'the seeding start did not exit cleanly' }
    $pictures = Join-Path $script:data 'attachments'; New-Item -ItemType Directory $pictures -Force | Out-Null
    New-Photo (Join-Path $pictures "$Harbour.png") ([System.Drawing.Color]::FromArgb(255, 32, 72, 120)) ([System.Drawing.Color]::FromArgb(255, 236, 160, 96))
    New-Photo (Join-Path $pictures "$Hills.png") ([System.Drawing.Color]::FromArgb(255, 70, 120, 60)) ([System.Drawing.Color]::FromArgb(255, 200, 220, 170))

    $now = [DateTimeOffset]::UtcNow.ToString('O')
    $order = 0
    foreach ($folder in @(@($Work, 'Work', 1, $null), @($HomeFolder, 'Home', 0, $null), @($ManyFolder, 'Many cards', 0, $null), @($OldFolder, 'Old projects', 0, $now))) {
        $order++
        Sql $script:data "INSERT INTO Folders (Id, Name, SortOrder, IsPinned, CreatedAt, UpdatedAt, DeletedAt) VALUES (`$f, `$n, `$s, `$p, `$t, `$t, `$d)" @{ '$f' = $folder[0]; '$n' = $folder[1]; '$s' = $order; '$p' = $folder[2]; '$t' = $now; '$d' = [object]$folder[3] ?? [DBNull]::Value }
    }
    foreach ($note in $Notes) {
        $order++
        $deleted = if ($note[4]) { $now } else { [DBNull]::Value }
        Sql $script:data "INSERT INTO Notes (Id, FolderId, Content, SortOrder, IsPinned, CreatedAt, UpdatedAt, DeletedAt) VALUES (`$n, `$f, `$c, `$s, `$p, `$t, `$t, `$d)" @{ '$n' = $note[0]; '$f' = $note[1]; '$c' = $note[2]; '$s' = $order; '$p' = $note[3]; '$t' = $now; '$d' = $deleted }
    }
    # 22 (#328): forty short cards in their own folder: the stack overflows, so its scroll bar is on screen.
    foreach ($n in 1..40) {
        $order++
        Sql $script:data "INSERT INTO Notes (Id, FolderId, Content, SortOrder, IsPinned, CreatedAt, UpdatedAt, DeletedAt) VALUES (`$n, `$f, `$c, `$s, 0, `$t, `$t, NULL)" @{ '$n' = ('01J00000000000000000000M{0:D2}' -f $n); '$f' = $ManyFolder; '$c' = ("Card {0:D2}`n`nA short card, one of forty, so the stack scrolls." -f $n); '$s' = $order; '$t' = $now }
    }
    # F7 (#150): one card coloured Blue (note3), for case 15.
    Sql $script:data "UPDATE Notes SET ColorKey = 'note3' WHERE Id = '01J00000000000000000000V02'"
    # F6 (#149): one card folded, so the stack's captures show its "3 more lines".
    Sql $script:data "UPDATE Notes SET IsFolded = 1 WHERE Id = '01J00000000000000000000V06'"

    $shots = @()
    $base = 0
    foreach ($theme in 'Light', 'Dark') {
        $t = $theme.ToLower()
        Set-NotoSetting $run -Exe $NotoExe -DataRoot $script:data -Key 'appearance.theme' -Value $theme
        # 22 (#335) needs Noto left shown behind another window: hiding on deactivation off (as Invoke-ShowHide.ps1 does for its toggle cases).
        Set-NotoSetting $run -Exe $NotoExe -DataRoot $script:data -Key 'workspace.hide-on-deactivation' -Value 'False'
        $script:noto = Start-Noto $run -Exe $NotoExe -DataRoot $script:data
        Bring-Forward
        $scale = [NotoVal.Capture]::GetDpiForWindow($script:noto.Hwnd) / 96.0

        # 1 - the top edge
        $folders = Items (Find-ById 'FolderList')
        $folders[0].GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select(); Start-Sleep -Milliseconds 400
        $edge = Top-Edge
        Add-Result $run "$($base + 1)  ${theme}: the top 8 pixel rows inside the card's rim are the workspace's own surface" ($edge.Worst -le $Tolerance) "worst channel difference=$($edge.Worst) (tolerance $Tolerance) top=$($edge.Top) surface=$($edge.Surface)"

        # 2 - folder rows and the selected state (selected by the list, not focused, so no focus ring)
        $heights = @($folders | ForEach-Object { [int]$_.Current.BoundingRectangle.Height })
        # The pill is the text colour (SelectionIndicator, Colors.xaml), in the row's first 8 DIP, where nothing else is drawn.
        $pill = if ($theme -eq 'Light') { [System.Drawing.Color]::FromArgb(255, 0x1C, 0x17, 0x23) } else { [System.Drawing.Color]::FromArgb(255, 0xF4, 0xF1, 0xF7) }
        $pillPixels = @($folders[0], $folders[1] | ForEach-Object { $r = $_.Current.BoundingRectangle; Colour-Count ([System.Windows.Rect]::new($r.X, $r.Y, [int](8 * $scale), $r.Height)) $pill })
        $fillSelected = (Region-Stats $folders[0].Current.BoundingRectangle).Fill; $fillOther = (Region-Stats $folders[1].Current.BoundingRectangle).Fill
        $sameHeight = ($heights | Sort-Object -Unique).Count -eq 1
        Add-Result $run "$($base + 2)  ${theme}: folder rows one height; the selected row has the pill and a fill, the other neither" ($sameHeight -and $pillPixels[0] -ge 10 -and $pillPixels[1] -eq 0 -and (Distance $fillSelected $fillOther) -ge 8) "heights=$($heights -join ',') pill px selected=$($pillPixels[0]) other=$($pillPixels[1]) fills=$($fillSelected.Name)/$($fillOther.Name)"
        $shots += Shot "$t-folders"

        # 14 - a folder's context menu, opened by Shift+F10 on the first folder row
        $folders[0].SetFocus(); Start-Sleep -Milliseconds 300
        Send-ToNoto @(0x10) 0x79 700
        $menuFill = Popup-Fill 'MenuFlyoutItem'
        Send-ToNoto @() 0x1B 500
        Add-Result $run "14 ${theme}: a folder's context menu is drawn in $theme" (In-Theme $theme $menuFill) "fill=$(if ($menuFill) { $menuFill.Name } else { 'no menu' })"

        # the Recycle Bin, from the folder list
        (Find-ById 'RecycleBinButton').GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep -Milliseconds 1200
        $null = Find-ById 'RecycleBinRoot'
        $shots += Shot "$t-recycle-bin"
        Send-ToNoto @() 0x1B 1000

        # 22 - #328, #335: the scroll bar is the design system's own, thin, in the page's right margin and hidden with the
        # window: in a folder of forty cards, and on Settings' longest page, in its own window. Left alone for a few seconds,
        # its thumb is a thin line right of every card and control, in Noto's colour and not the framework's.
        Enter-Folder 'Many cards'
        $list = Find-ById 'NoteList'; $manyCards = @(Items $list)
        Start-Sleep -Seconds 4
        $strip = Bar-Strip $list $scale
        $card = $manyCards[0].Current.BoundingRectangle
        Bar-Check "the note stack ($($manyCards.Count) visible cards)" $theme $strip ($card.X + $card.Width)
        Hide-Check 'the note stack' $theme $list $strip $scale

        Send-ToNoto @(0x11) 0xBC 1400
        $null = Find-ById 'ThemeSetting'   # Appearance: the longest page
        $settingsScroll = By-Id 'SettingsScroll'
        $settingsPattern = $settingsScroll.GetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern)
        $settingsPattern.SetScrollPercent(-1, 30); Start-Sleep -Seconds 4
        $setting = (Find-ById 'NoteFontSetting').Current.BoundingRectangle
        Bar-Check "Settings (scrollable: $($settingsPattern.Current.VerticallyScrollable))" $theme (Bar-Strip $settingsScroll $scale (Settings-Hwnd)) ($setting.X + $setting.Width)
        Send-ToNoto @() 0x1B 900
        Bring-Forward
        (Find-ById 'BackButton').GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep -Milliseconds 700

        # 3 - note cards
        Enter-Folder 'Work'   # the folder that holds the seeded 'Project plan' and 'Weekly sync' (cases 15 to 18), not whichever is first or still selected
        $cards = Items (Find-ById 'NoteList')
        $rects = @($cards | ForEach-Object { $_.Current.BoundingRectangle })
        $gaps = @(for ($i = 1; $i -lt $rects.Count; $i++) { [int]($rects[$i].Y - ($rects[$i - 1].Y + $rects[$i - 1].Height)) })
        $expected = [Math]::Round(8 * $scale)
        $lefts = @($rects | ForEach-Object { [int]$_.X } | Sort-Object -Unique); $widths = @($rects | ForEach-Object { [int]$_.Width } | Sort-Object -Unique)
        Add-Result $run "$($base + 3)  ${theme}: one gap between cards; every card the same width and left edge" ($gaps.Count -ge 1 -and @($gaps | Where-Object { [Math]::Abs($_ - $expected) -gt 1 }).Count -eq 0 -and $lefts.Count -eq 1 -and $widths.Count -eq 1) "cards=$($rects.Count) gaps=$($gaps -join ',') (expected $expected) lefts=$($lefts -join ',') widths=$($widths -join ',')"
        $shots += Shot "$t-stack"

        # 16 - F14 (#155): a #rrggbb code shows a swatch of its colour; the text read out is the code alone
        $plan = Items (Find-ById 'NoteList') | Where-Object { (Get-RowTitle $_.Current.Name) -eq 'Project plan' } | Select-Object -First 1
        $red = if ($plan) { Colour-Count $plan.Current.BoundingRectangle ([System.Drawing.Color]::FromArgb(255, 0xE8, 0x11, 0x23)) } else { 0 }
        $textNode = if ($plan) { $plan.FindFirst($Scope::Subtree, [System.Windows.Automation.PropertyCondition]::new($AE::IsTextPatternAvailableProperty, $true)) }
        $read = if ($textNode) { $textNode.GetCurrentPattern($TP::Pattern).DocumentRange.GetText(-1) } else { '' }
        Add-Result $run "16 ${theme}: #E81123 shows a red swatch; the card's text is read as written, with nothing for the swatch" ($red -ge 25 -and $read -match '#E81123' -and $read -notmatch [char]0xFFFC) "red px=$red read='$($read -replace "`r?`n", ' | ')'"

        # 15 - F7 (#150): a coloured card is tinted, off an uncoloured card's fill, and names its colour
        $cards = Items (Find-ById 'NoteList')
        $blue = $cards | Where-Object { (Get-RowTitle $_.Current.Name) -eq 'Project plan' } | Select-Object -First 1
        $plain = $cards | Where-Object { (Get-RowTitle $_.Current.Name) -ne 'Project plan' } | Select-Object -First 1
        $fb = if ($blue) { (Region-Stats $blue.Current.BoundingRectangle).Fill }; $fp = if ($plain) { (Region-Stats $plain.Current.BoundingRectangle).Fill }
        Add-Result $run "15 ${theme}: a coloured card (Blue) is tinted off an uncoloured card, and its help text names the colour" ($fb -and $fp -and (Distance $fb $fp) -ge 6 -and $blue.Current.HelpText -match 'Blue') "blue fill=$(if ($fb) { $fb.Name }) plain fill=$(if ($fp) { $fp.Name }) help='$(if ($blue) { $blue.Current.HelpText })'"

        # 17 - #191: the Bar style, chosen in Settings and applied live, drops the tint and keeps the marker
        function Style-Cards {
            $all = Items (Find-ById 'NoteList')
            $b = $all | Where-Object { (Get-RowTitle $_.Current.Name) -eq 'Project plan' } | Select-Object -First 1
            # An unselected uncoloured card: a selected card has its own fill and the accent on its edge.
            $p = $all | Where-Object { (Get-RowTitle $_.Current.Name) -ne 'Project plan' -and -not $_.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Current.IsSelected } | Select-Object -First 1
            [pscustomobject]@{ Blue = $b; Plain = $p }
        }
        function Set-Choice([string] $Id, [string] $Name) {
            <# Chooses $Name in the Settings drop-down $Id, then goes back to the stack. #>
            Send-ToNoto @(0x11) 0xBC 1400   # Ctrl+,
            $box = Find-ById $Id
            $box.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand(); Start-Sleep -Milliseconds 500
            $item = $AE::RootElement.FindFirst($Scope::Descendants, [System.Windows.Automation.AndCondition]::new([System.Windows.Automation.PropertyCondition]::new($AE::NameProperty, $Name), [System.Windows.Automation.PropertyCondition]::new($AE::ControlTypeProperty, $CT::ListItem), [System.Windows.Automation.PropertyCondition]::new($AE::ProcessIdProperty, $script:noto.Pid)))
            if (-not $item) { throw "no '$Name' in $Id" }
            $item.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select(); Start-Sleep -Milliseconds 300
            try { $box.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Collapse() } catch { }
            Start-Sleep -Milliseconds 400
            Send-ToNoto @() 0x1B 900   # back to the stack
        }
        function Set-ColourStyle([string] $Name) { Set-Choice 'NoteColorStyleSetting' $Name }
        function Stored-Style { Get-NotoScalar $run -Exe $NotoExe -DataRoot $script:data -Sql 'SELECT Value FROM Settings WHERE Key = $k' -Parameters @{ '$k' = 'appearance.note-color-style' } }
        $band = [int](12 * $scale)   # the marker sits 4 to 8 DIP in from the card's leading edge
        Set-ColourStyle 'Bar'
        $s = Style-Cards
        $barBlue = if ($s.Blue) { Region-Stats $s.Blue.Current.BoundingRectangle }; $barPlain = if ($s.Plain) { Region-Stats $s.Plain.Current.BoundingRectangle }
        $marker = if ($s.Blue) { (Region-Stats $s.Blue.Current.BoundingRectangle $band).Accent } else { 0 }
        $help = if ($s.Blue) { $s.Blue.Current.HelpText } else { '' }
        $storedBar = Stored-Style
        Set-ColourStyle 'Background'
        $s = Style-Cards
        $backBlue = if ($s.Blue) { (Region-Stats $s.Blue.Current.BoundingRectangle).Fill }; $backPlain = if ($s.Plain) { (Region-Stats $s.Plain.Current.BoundingRectangle).Fill }
        $barSame = $barBlue -and $barPlain -and (Distance $barBlue.Fill $barPlain.Fill) -le 2
        $tintedAgain = $backBlue -and $backPlain -and (Distance $backBlue $backPlain) -ge 6
        Add-Result $run "17 ${theme}: in the Bar style a coloured card has an uncoloured card's fill and keeps its marker; Background tints it again" ($barSame -and $marker -ge 20 -and $help -match 'Blue' -and $tintedAgain -and $storedBar -eq 'Bar' -and (Stored-Style) -eq 'Background') "bar: blue fill=$(if ($barBlue) { $barBlue.Fill.Name }) plain fill=$(if ($barPlain) { $barPlain.Fill.Name }) marker px=$marker help='$help' stored=$storedBar; background: blue fill=$(if ($backBlue) { $backBlue.Name }) plain fill=$(if ($backPlain) { $backPlain.Name })"

        # 18 - #234: Relaxed line height, chosen in Settings and applied live, makes a multi-line card taller; Normal
        # gives back the height it had with nothing stored (the look before the setting); Relaxed paragraph spacing too
        function Sync-Height {
            Start-Sleep -Milliseconds 400
            $card = Items (Find-ById 'NoteList') | Where-Object { (Get-RowTitle $_.Current.Name) -eq 'Weekly sync' } | Select-Object -First 1
            if ($card) { [int]$card.Current.BoundingRectangle.Height } else { 0 }
        }
        function Stored([string] $Key) { Get-NotoScalar $run -Exe $NotoExe -DataRoot $script:data -Sql 'SELECT Value FROM Settings WHERE Key = $k' -Parameters @{ '$k' = $Key } }
        $today = Sync-Height
        Set-Choice 'LineHeightSetting' 'Relaxed'; $relaxed = Sync-Height; $storedRelaxed = Stored 'appearance.line-height'
        Set-Choice 'LineHeightSetting' 'Normal'; $normal = Sync-Height
        Set-Choice 'ParagraphSpacingSetting' 'Relaxed'; $spaced = Sync-Height; $storedSpaced = Stored 'appearance.paragraph-spacing'
        Set-Choice 'ParagraphSpacingSetting' 'Normal'; $unspaced = Sync-Height
        Add-Result $run "18 ${theme}: Relaxed line height and Relaxed paragraph spacing each make a multi-line card taller, live; Normal gives back today's height" ($today -gt 0 -and $relaxed -gt $today + 4 -and [Math]::Abs($normal - $today) -le 1 -and $spaced -gt $today + 4 -and [Math]::Abs($unspaced - $today) -le 1 -and $storedRelaxed -eq 'Relaxed' -and $storedSpaced -eq 'Relaxed' -and (Stored 'appearance.line-height') -eq 'Normal' -and (Stored 'appearance.paragraph-spacing') -eq 'Normal') "today=$today line relaxed=$relaxed normal=$normal; paragraphs relaxed=$spaced normal=$unspaced; stored=$storedRelaxed/$storedSpaced"

        # 19 - #245: New note colour Blue makes Ctrl+N's note blue; Show colour chips off hides its #ff0000 chip, live,
        # the text unchanged; on again, the chip is back. Both settings are put back, and the note binned after the run.
        $chipNote = 'Blue by default #ff0000'
        $pure = [System.Drawing.Color]::FromArgb(255, 255, 0, 0)
        function Chip-Card {
            $c = @((Find-ById 'NoteList').FindAll($Scope::Children, [System.Windows.Automation.PropertyCondition]::new($AE::ControlTypeProperty, $CT::ListItem)) | Where-Object { (Get-RowTitle $_.Current.Name) -eq $chipNote })[0]
            if ($c) { try { $c.GetCurrentPattern([System.Windows.Automation.ScrollItemPattern]::Pattern).ScrollIntoView(); Start-Sleep -Milliseconds 500 } catch { } }
            $c
        }
        function Chip-Red { $c = Chip-Card; if ($c) { Colour-Count $c.Current.BoundingRectangle $pure } else { -1 } }
        function Toggle-Chips {
            Send-ToNoto @(0x11) 0xBC 1400   # Ctrl+,
            (Find-ById 'ColorChipsSetting').GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Toggle(); Start-Sleep -Milliseconds 400
            Send-ToNoto @() 0x1B 900   # back to the stack
        }
        function Stored-Setting([string] $Key) { Get-NotoScalar $run -Exe $NotoExe -DataRoot $script:data -Sql 'SELECT Value FROM Settings WHERE Key = $k' -Parameters @{ '$k' = $Key } }
        Set-Choice 'NewNoteColorSetting' 'Blue'
        Send-ToNoto @(0x11) 0x4E 1200   # Ctrl+N
        Type-Text $chipNote
        Send-ToNoto @() 0x1B 900   # leave the editor, saving
        $madeKey = Get-NotoScalar $run -Exe $NotoExe -DataRoot $script:data -Sql 'SELECT ColorKey FROM Notes WHERE Content = $c AND DeletedAt IS NULL' -Parameters @{ '$c' = $chipNote }
        $chipCard = Chip-Card
        $madeHelp = if ($chipCard) { $chipCard.Current.HelpText } else { '' }
        $redOn = Chip-Red
        Toggle-Chips
        $redOff = Chip-Red
        $chipCard = Chip-Card
        $chipText = if ($chipCard) { $chipCard.FindFirst($Scope::Subtree, [System.Windows.Automation.PropertyCondition]::new($AE::IsTextPatternAvailableProperty, $true)) }
        $readOff = if ($chipText) { $chipText.GetCurrentPattern($TP::Pattern).DocumentRange.GetText(-1) } else { '' }
        $chipsOff = Stored-Setting 'appearance.color-chips'
        Toggle-Chips
        $redBack = Chip-Red
        Set-Choice 'NewNoteColorSetting' 'None'
        $colourBack = Stored-Setting 'appearance.new-note-color'
        Add-Result $run "19 ${theme}: New note colour Blue makes Ctrl+N's note blue; Show colour chips off hides its #ff0000 chip live, the text unchanged, and on shows it again" ($madeKey -eq 'note3' -and $madeHelp -match 'Blue' -and $redOn -ge 25 -and $redOff -eq 0 -and $readOff -match '#ff0000' -and $chipsOff -eq 'False' -and $redBack -ge 25 -and $colourBack -eq '') "stored colour=$madeKey help='$madeHelp' red px on=$redOn off=$redOff again=$redBack read off='$($readOff -replace "`r?`n", ' | ')' chips stored off=$chipsOff; new note colour put back='$colourBack'"
        $cards = Items (Find-ById 'NoteList')

        # 25 - the editor is the card's colour: a Blue card being edited has the read card's background pixel (the tint over
        # the card's fill, NoteSurface), where the editor used to draw a plain card-coloured box inside the tint
        function Edit-Fill {
            <# The dominant fill of the Blue card while it is edited: the card is focused, Enter edits it, Escape leaves. #>
            $card = Items (Find-ById 'NoteList') | Where-Object { (Get-RowTitle $_.Current.Name) -eq 'Project plan' } | Select-Object -First 1
            if (-not $card) { return $null }
            $card.SetFocus(); Start-Sleep -Milliseconds 300
            Send-ToNoto @() 0x0D 1200
            $edited = Items (Find-ById 'NoteList') | Where-Object { (Get-RowTitle $_.Current.Name) -eq 'Project plan' } | Select-Object -First 1
            $fill = if ($edited) { (Region-Stats $edited.Current.BoundingRectangle).Fill }
            Send-ToNoto @() 0x1B 900
            $fill
        }
        $cards = Items (Find-ById 'NoteList')
        $readBlue = $cards | Where-Object { (Get-RowTitle $_.Current.Name) -eq 'Project plan' } | Select-Object -First 1
        $readPlain = $cards | Where-Object { (Get-RowTitle $_.Current.Name) -ne 'Project plan' } | Select-Object -First 1
        $readFill = if ($readBlue) { (Region-Stats $readBlue.Current.BoundingRectangle).Fill }; $plainFill = if ($readPlain) { (Region-Stats $readPlain.Current.BoundingRectangle).Fill }
        $editFill = Edit-Fill
        Add-Result $run "25 ${theme}: a Blue card being edited has the same background pixel as the Blue card read (tolerance 3), and it is a coloured one" ($readFill -and $editFill -and $plainFill -and (Distance $readFill $editFill) -le 3 -and (Distance $readFill $plainFill) -ge 6) "read fill=$(if ($readFill) { $readFill.Name }) edited fill=$(if ($editFill) { $editFill.Name }) uncoloured card fill=$(if ($plainFill) { $plainFill.Name })"

        # 26 - the Fill style: the colour is the whole card, in both read and edit, with readable text and no marker
        function Text-Contrast($Rect, [System.Drawing.Color] $Back) {
            <# The best WCAG contrast of any pixel inside a screen rectangle against the fill: the text's own colour, as drawn. #>
            function Lum([System.Drawing.Color] $c) {
                $l = foreach ($v in $c.R, $c.G, $c.B) { $x = $v / 255.0; if ($x -le 0.04045) { $x / 12.92 } else { [Math]::Pow(($x + 0.055) / 1.055, 2.4) } }
                0.2126 * $l[0] + 0.7152 * $l[1] + 0.0722 * $l[2]
            }
            $c = Capture-Window; $bmp = $c.Bitmap
            try {
                $x0 = [Math]::Max(0, [int]$Rect.X - $c.Left); $y0 = [Math]::Max(0, [int]$Rect.Y - $c.Top)
                $x1 = [Math]::Min($bmp.Width, [int]($Rect.X + $Rect.Width) - $c.Left); $y1 = [Math]::Min($bmp.Height, [int]($Rect.Y + $Rect.Height) - $c.Top)
                $lb = Lum $Back; $best = 1.0
                for ($y = $y0; $y -lt $y1; $y += 2) {
                    for ($x = $x0; $x -lt $x1; $x += 2) {
                        $lp = Lum $bmp.GetPixel($x, $y)
                        $ratio = ([Math]::Max($lp, $lb) + 0.05) / ([Math]::Min($lp, $lb) + 0.05)
                        if ($ratio -gt $best) { $best = $ratio }
                    }
                }
                $best
            }
            finally { $bmp.Dispose() }
        }
        $wantFill = if ($theme -eq 'Light') { [System.Drawing.Color]::FromArgb(255, 0xDA, 0xEA, 0xFF) } else { [System.Drawing.Color]::FromArgb(255, 0x1F, 0x34, 0x52) }
        Set-ColourStyle 'Fill'
        $s = Style-Cards
        $fillCard = if ($s.Blue) { Region-Stats $s.Blue.Current.BoundingRectangle }
        # A selected card's accent edge is one pixel wide; the marker is three, so more than the card's height and its two ends is a marker.
        $fillMarker = if ($s.Blue) { (Region-Stats $s.Blue.Current.BoundingRectangle $band).Accent } else { -1 }
        $fillText = if ($s.Blue -and $fillCard) { Text-Contrast $s.Blue.Current.BoundingRectangle $fillCard.Fill } else { 0 }
        $fillEdit = Edit-Fill
        $storedFill = Stored-Style
        Set-ColourStyle 'Background'
        $s = Style-Cards
        $backAgain = if ($s.Blue -and $s.Plain) { (Distance (Region-Stats $s.Blue.Current.BoundingRectangle).Fill (Region-Stats $s.Plain.Current.BoundingRectangle).Fill) } else { 0 }
        Add-Result $run "26 ${theme}: in the Fill style the Blue card's fill pixel is the Blue fill (tolerance 3), also while it is edited, with no marker and its text at 4.5:1 or more; Background tints it again" ($fillCard -and (Distance $fillCard.Fill $wantFill) -le 3 -and $fillEdit -and (Distance $fillEdit $wantFill) -le 3 -and $fillMarker -ge 0 -and $fillMarker -le $s.Blue.Current.BoundingRectangle.Height + 2 * $band -and $fillText -ge 4.5 -and $storedFill -eq 'Fill' -and $backAgain -ge 6 -and (Stored-Style) -eq 'Background') "fill=$(if ($fillCard) { $fillCard.Fill.Name }) want=$($wantFill.Name) edited fill=$(if ($fillEdit) { $fillEdit.Name }) marker px=$fillMarker text contrast=$([Math]::Round($fillText, 2)) stored=$storedFill; background again: blue vs plain distance=$backAgain"
        # 23 - #324: the card bar's Colour button, hovered on a Blue card, is a shade of the card's tint (the text colour
        # at 8 %), not the flat grey the interaction hover fill is. The rest colour is read just left of the button (the
        # card's tint, in the same row), the hover colour at the button's top-left corner, inside its rounded corner.
        function Window-Pixel([int] $X, [int] $Y) {
            $c = Capture-Window
            try { $c.Bitmap.GetPixel($X - $c.Left, $Y - $c.Top) } finally { $c.Bitmap.Dispose() }
        }
        $blueCard = $cards | Where-Object { (Get-RowTitle $_.Current.Name) -eq 'Project plan' } | Select-Object -First 1
        if ($blueCard) { try { $blueCard.GetCurrentPattern([System.Windows.Automation.ScrollItemPattern]::Pattern).ScrollIntoView(); Start-Sleep -Milliseconds 400 } catch { }; $blueCard.SetFocus(); Start-Sleep -Milliseconds 300; Send-ToNoto @() 0x0D 1200 }
        $colourButton = Find-ById 'CardColorButton'
        $b = $colourButton.Current.BoundingRectangle
        $cx = [int]($b.X + $b.Width / 2); $cy = [int]($b.Y + $b.Height / 2)
        # Real, relative moves: the pointer set in place (SetCursorPos) is no movement to WinUI, and nothing hovers.
        [void][NotoVal.Win32]::SetCursorPos($cx - 6, $cy)
        foreach ($i in 1..6) { [NotoVal.Win32]::mouse_event(1, 1, 0, 0, [IntPtr]::Zero); Start-Sleep -Milliseconds 40 }
        Start-Sleep -Milliseconds 500
        $hovered = Window-Pixel ([int]($b.X + 5 * $scale)) ([int]($b.Y + 5 * $scale))
        $rest = Window-Pixel ([int]($b.X - 6 * $scale)) ([int]($b.Y + 5 * $scale))
        $flat = if ($theme -eq 'Light') { [System.Drawing.Color]::FromArgb(255, 0xE9, 0xE5, 0xEE) } else { [System.Drawing.Color]::FromArgb(255, 0x40, 0x3C, 0x48) }
        $step = (Distance $hovered $rest)
        $shifted = if ($theme -eq 'Light') { ($hovered.R + $hovered.G + $hovered.B) -lt ($rest.R + $rest.G + $rest.B) } else { ($hovered.R + $hovered.G + $hovered.B) -gt ($rest.R + $rest.G + $rest.B) }
        $keepsHue = ($rest.B - $rest.R) -ge 20 -and ($hovered.B - $hovered.R) -ge 0.6 * ($rest.B - $rest.R)
        Add-Result $run "23 ${theme}: a hovered card-bar button on a Blue card is a small shade of the card's tint, not the flat grey hover fill" ($blueCard -and $step -ge 6 -and $step -le 30 -and $shifted -and $keepsHue -and (Distance $hovered $flat) -ge 12) "rest=#$('{0:X2}{1:X2}{2:X2}' -f $rest.R, $rest.G, $rest.B) hovered=#$('{0:X2}{1:X2}{2:X2}' -f $hovered.R, $hovered.G, $hovered.B) step=$step (6 to 30) flat grey=#$('{0:X2}{1:X2}{2:X2}' -f $flat.R, $flat.G, $flat.B) distance to it=$(Distance $hovered $flat)"
        Send-ToNoto @() 0x1B 900   # leave the editor, saving
        $cards = Items (Find-ById 'NoteList')

        # 4 - type hierarchy
        $title = Font-Size (Find-ById 'NoteFolderTitle'); $count = Font-Size (Find-ById 'NoteCountText')
        Add-Result $run "$($base + 4)  ${theme}: the surface title is the heading size, and the count under it the secondary size" ($title -eq 20 -and $count -eq 13) "title=$title count=$count"

        # 5 - the edited card's edge: BorderCardSelected (Colors.xaml), a quiet grey stronger than a resting card's hairline
        $cards[0].SetFocus(); Start-Sleep -Milliseconds 300
        Send-ToNoto @() 0x0D 1200
        $edited = @(Items (Find-ById 'NoteList'))[0].Current.BoundingRectangle
        $wantEdge = if ($theme -eq 'Light') { [System.Drawing.Color]::FromArgb(255, 0x84, 0x82, 0x88) } else { [System.Drawing.Color]::FromArgb(255, 0x80, 0x7B, 0x86) }
        $share = Edge-Share $edited $wantEdge
        Add-Result $run "$($base + 5)  ${theme}: the edited card takes the stronger edge" ($share -ge 0.8) ("share of the top edge in that colour={0:P0}" -f $share)
        $shots += Shot "$t-editor"

        # 24 - #327: the editor's own right-click menu (the framework's text menu, opened by Shift+F10 in the edited text)
        # is drawn in the chosen theme, not the pinned-Dark window content's
        Send-ToNoto @(0x10) 0x79 800
        $editorMenuFill = Popup-Fill 'AppBarButton'
        $shots += Screen-Shot "$t-editor-menu"
        Send-ToNoto @() 0x1B 500
        Add-Result $run "24 ${theme}: the editor's right-click menu is drawn in $theme" (In-Theme $theme $editorMenuFill) "fill=$(if ($editorMenuFill) { $editorMenuFill.Name } else { 'no menu' })"
        Send-ToNoto @() 0x1B 900

        # the image-rich note, scrolled into view
        $photos = @((Find-ById 'NoteList').FindAll($Scope::Children, [System.Windows.Automation.PropertyCondition]::new($AE::ControlTypeProperty, $CT::ListItem)) | Where-Object { (Get-RowTitle $_.Current.Name) -eq 'Trip photos' })[0]
        try { $photos.GetCurrentPattern([System.Windows.Automation.ScrollItemPattern]::Pattern).ScrollIntoView() } catch { }
        Start-Sleep -Milliseconds 1200
        $shots += Shot "$t-images"

        # 6 - Settings: one right edge
        Send-ToNoto @(0x11) 0xBC 1400
        $settings = Find-ById 'SettingsRoot'
        # #386: the controls are on seven pages and only the selected page is in the tree: each page is chosen in turn and measured.
        $rights = @(); $tracks = @(); $listFill = $null
        foreach ($page in 'General', 'Sidebar', 'Appearance', 'Editor', 'Shortcuts', 'Data', 'About') {
            Select-SettingsPage $page
            $controls = @($settings.FindAll($Scope::Descendants, [System.Windows.Automation.OrCondition]::new(
                        [System.Windows.Automation.PropertyCondition]::new($AE::ControlTypeProperty, $CT::Button),
                        [System.Windows.Automation.PropertyCondition]::new($AE::ControlTypeProperty, $CT::ComboBox))) |
                    Where-Object { -not $_.Current.IsOffscreen -and $_.Current.BoundingRectangle.Width -gt 0 -and $_.Current.ClassName -ne 'RepeatButton' -and $_.Current.AutomationId -notlike '*HotkeyRecorder' })   # not the scroll bar's own parts, nor a shortcut's keys, which stand before its switch
            # Every setting is a row with its control at the end. A
            # switch's box has WinUI's 12 for its words after its track (SettingSwitchMargin): its track is what ends there.
            $rights += @($controls | ForEach-Object { [int]($_.Current.BoundingRectangle.Right - $(if ($_.Current.ClassName -eq 'ToggleSwitch') { 12 * $scale } else { 0 })) })
            if ($page -eq 'Sidebar') {
                $side = Find-ById 'SideSetting'
                $side.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand(); Start-Sleep -Milliseconds 600
                $listFill = Popup-Fill 'ComboBoxItem' -Right
                try { $side.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Collapse() } catch { }
                Start-Sleep -Milliseconds 400
            }
            # ... and, as drawn, an "on" switch is whole (both rounded ends) and its track ends at that edge: the element's
            # box alone measured flush while the template clipped the track's end (the visual refresh's review).
            $on = @($controls | Where-Object { try { $_.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Current.ToggleState -eq 'On' } catch { $false } })
            $tracks += @($on | ForEach-Object { Switch-Track $_ })
        }
        $spread = if ($rights.Count) { ($rights | Measure-Object -Maximum).Maximum - ($rights | Measure-Object -Minimum).Minimum } else { -1 }
        $whole = $tracks.Count -ge 1 -and @($tracks | Where-Object { $null -eq $_ -or [Math]::Abs($_.TopLeftInset - $_.TopRightInset) -gt 1 -or [Math]::Abs($_.FromEdge - 12 * $scale) -gt 2 }).Count -eq 0
        $drawn = ($tracks | ForEach-Object { if ($_) { "w$($_.Width) ends $($_.TopLeftInset)/$($_.TopRightInset) edge+$($_.FromEdge) (12 of it the switch own)" } else { 'none' } }) -join '; '
        Add-Result $run "$($base + 6)  ${theme}: every Settings control ends at the same right edge; a switch is drawn whole, flush with it" ($rights.Count -ge 6 -and $spread -le 1 -and $whole) "controls=$($rights.Count) right edges=$(($rights | Sort-Object -Unique) -join ',') spread=$spread; on switches: $drawn"
        Select-SettingsPage 'General'
        $shots += Shot "$t-settings" (Settings-Hwnd)
        Add-Result $run "14 ${theme}: a Settings drop-down list is drawn in $theme" (In-Theme $theme $listFill) "fill=$(if ($listFill) { $listFill.Name } else { 'no list' })"
        Send-ToNoto @() 0x1B 900

        Send-ToNoto @(0x11) 0x46 900
        Type-Text 'sync'
        Start-Sleep -Milliseconds 600
        $shots += Shot "$t-search"
        Send-ToNoto @() 0x1B 900
        if (-not (Stop-Noto $script:noto)) { throw 'Noto did not exit cleanly' }
        # Case 18's note, binned, so the next theme starts from the same cards.
        Sql $script:data "UPDATE Notes SET DeletedAt = `$t, UpdatedAt = `$t WHERE Content = `$c AND DeletedAt IS NULL" @{ '$t' = [DateTimeOffset]::UtcNow.ToString('O'); '$c' = $chipNote }
        $base += 6
    }

    Add-Result $run '13 every surface captured in both themes (for review)' ($shots.Count -eq 16) ($shots -join ' ')

    # 20 - #269: a theme file. Seeded the way the harness seeds settings: copied into this run's data root only.
    $themes = Join-Path $script:data 'themes'; Assert-UnderRun $run $themes
    New-Item -ItemType Directory $themes -Force | Out-Null
    Copy-Item (Join-Path $PSScriptRoot '..' '..' 'docs' 'themes' 'example.nototheme') (Join-Path $themes 'Harbour.nototheme')
    Set-NotoSetting $run -Exe $NotoExe -DataRoot $script:data -Key 'appearance.theme' -Value 'Light'
    Set-NotoSetting $run -Exe $NotoExe -DataRoot $script:data -Key 'appearance.theme-file' -Value 'Harbour.nototheme'
    $script:noto = Start-Noto $run -Exe $NotoExe -DataRoot $script:data
    Bring-Forward
    function Theme-Trace { @($script:log.Lines($script:noto.Pid)) -join ' | ' }
    function Wait-Theme([string] $Pattern) {
        $deadline = (Get-Date).AddSeconds(5)
        while ((Get-Date) -lt $deadline) { if ((Theme-Trace) -match $Pattern) { return $true }; Start-Sleep -Milliseconds 100 }
        $false
    }
    function Stored-ThemeFile { [string](Get-NotoScalar $run -Exe $NotoExe -DataRoot $script:data -Sql 'SELECT Value FROM Settings WHERE Key = $k' -Parameters @{ '$k' = 'appearance.theme-file' }) }
    $harbourBackground = [System.Drawing.Color]::FromArgb(255, 0xEE, 0xF2, 0xF5)   # example.nototheme, light.background
    $ownBackground = [System.Drawing.Color]::FromArgb(255, 0xF5, 0xF3, 0xF7)       # Colors.xaml, Light SurfaceSidebarColor
    $applied = Wait-Theme 'Noto\.Theme applied=Harbour warnings=0 fallbacks=0 shared=True'
    $themed = [System.Drawing.ColorTranslator]::FromHtml((Top-Edge).Surface)
    Send-ToNoto @(0x11) 0xBC 1400   # Ctrl+,
    $box = Find-ById 'ThemeFileSetting'
    $selection = $box.GetCurrentPattern([System.Windows.Automation.SelectionPattern]::Pattern).Current.GetSelection()
    $shown = if ($selection.Count) { $selection[0].Current.Name } else { '' }
    Send-ToNoto @() 0x1B 900
    Set-Choice 'ThemeFileSetting' 'Default'
    $restored = Wait-Theme 'Noto\.Theme applied=Default warnings=0 fallbacks=0'
    Start-Sleep -Milliseconds 400
    $own = [System.Drawing.ColorTranslator]::FromHtml((Top-Edge).Surface)
    $stored = Stored-ThemeFile
    Add-Result $run '20 a theme file draws the drawer in its colours on the shared brushes; Settings shows it; Default restores Noto''s own, live and stored' ($applied -and (Distance $themed $harbourBackground) -le 3 -and $shown -eq 'Harbour' -and $restored -and $stored -eq '' -and (Distance $own $ownBackground) -le 3) "themed surface=$($themed.Name) (want EEF2F5) row='$shown' default surface=$($own.Name) (want F3F3F3) stored='$stored'; trace: $(@($script:log.Lines($script:noto.Pid) | Where-Object { $_ -match 'Noto\.Theme' }) -join ' | ')"
    # 21 - #269: Noto's own colours, recorded before any theme, from the same start as case 20. Windows' app mode on the
    # machine may be Light or Dark; the values must be Light's in Light and Dark's in Dark either way.
    $ownWanted = 'light.background=#f5f3f7 light.card=#ffffff light.text=#1c1723 dark.background=#17131d dark.card=#241f2d dark.text=#f4f1f7'
    $ownLine = @($script:log.Lines($script:noto.Pid) | Where-Object { $_ -match 'Noto\.Theme own ' }) | Select-Object -First 1
    $ownGot = if ($ownLine) { ($ownLine -replace '^.*Noto\.Theme own ', '').Trim() } else { '' }
    Add-Result $run '21 Noto''s own colours are recorded as Colors.xaml''s, Light''s in Light and Dark''s in Dark, whatever Windows'' app mode is' ($ownGot -ieq $ownWanted) "recorded: $ownGot; want: $ownWanted"
    if (-not (Stop-Noto $script:noto)) { throw 'Noto did not exit cleanly' }
}) }
finally {
    $script:log.Dispose()
}
