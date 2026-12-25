#Requires -Version 7.4
<#
.SYNOPSIS
  Images (ADR-019 §4): kept beside the notes, written as ![name](attachments/<ULID>.<type>), drawn below their line in
  the editor and in the cards, sized to fit and never enlarged; pasted, dropped and copied in; a missing or unreadable
  file says so; files no note refers to are swept after a week.

.DESCRIPTION
  A fresh isolated data root with one folder of seeded notes and image files drawn by this script in pure red, so the
  pictures are found in screenshots by colour (cards.png, editor.png and pasted.png are kept in the run). The clipboard
  is used for cases 9-11, 16, 19 and 21 and restored. A file drop (case 12) is a real OLE drag (helpers/drop-files.ps1): the button is
  pressed on a small window of the helper's own, shown over Noto without taking the foreground, and released over the
  editor's line. Both points are checked to be Noto's window first, and Noto is checked to be still in front after.
  Keys reach Noto only while it is verifiably the foreground window.

     1  at start, an unreferenced file older than a week is swept; a newer one, and an old referenced one, are kept
     2  a card draws its image below its caption: red, full width, at most 160 tall, cut to the 5-line cap, never taller than 2:1
     3  a card says when an image's file is missing or unreadable
     4  the editor draws the image below its line, in space it reserves: the next line starts below the picture
     5  a tall image is drawn at most 320 tall, its shape kept
     6  a small image is never enlarged
     7  the editor says when an image's file is missing or unreadable
     8  the picture is not in the accessibility tree; the caption, the source, is
     9  a pasted picture is kept as PNG and written on its own line; one undo removes it
    10  a clipboard with text and a picture pastes the text
    11  a copied image file is kept as a copy and shown; a copied text file is linked, on a line of its own (#196)
    12  an image file dropped on the editor is kept and written where it was dropped
    13  a picture removed and older than a week is swept at the next start
    14  cost: a note with five 1200x800 images, Noto's own load, first-frame and images-drawn traces
    15  a note taller than the stack scrolls inside its card: scrolled to the end, its picture is drawn below its line
        and inside the card; back at the top, nothing of it is drawn over the text (it follows the scroll, clipped)
    16  D32 (#187): Shift+F10 on a picture's line offers Copy picture, which puts the picture itself (400x200) and its
        file on the clipboard; a line without one does not offer it; Ctrl+C with the picture's line alone selected
        copies the picture and its source text. Read back by Windows PowerShell's Get-Clipboard -Format Image
    17  a text file dropped on the editor (#196, J30): by default a shortcut on a line of its own, its type and size drawn
        below its name (Standard); with Settings' "When you drop a text file into a note" set to "Insert its text"
        (stored), its text where it was dropped; one undo each
    18  #268 (D35, G44): Space on a focused card with two pictures opens the preview (AutomationId PicturePreview, named
        for the first picture's caption, focus in it) saying "Picture 1 of 2"; Right says "Picture 2 of 2"; Escape closes
        it and focus is back on the card; Noto.Preview traces say where, never what. In the card's editor, Space with the
        caret on plain text types a space: the stored text gains it, and no preview opens
    19  #254 (I4): Shift+F10 on the Red card offers Copy as picture, which puts a picture of the note on the clipboard (its
        red picture drawn in it, so pictures are decoded before rendering) and says "Picture copied."; read back by
        Windows PowerShell's Get-Clipboard -Format Image. Save as picture… is offered beside it
    20  #254 (I4), PR #263: Save as picture… on the Red card's menu opens Windows' Save dialog (owned by Noto's window,
        answered through Answer-Dialog in NotoValidation.psm1: path to the name box, the button clicked by message, no
        keys) with a path under the run; then: the PNG is there and starts with the PNG signature, is the size Copy as
        picture's was in case 19, holds the red picture's pixels, its length is what Noto.Picture saved traced, no
        .partial file is left, the status says "Saved <name>.", and the drawer is still shown. Negative controls: the
        same checks refuse a white PNG and a file that is not a PNG
    21  #302: Copy as picture of an empty note puts a blank picture on the clipboard: every sampled pixel is the corner's
        colour, so the card's "Empty note" label is not drawn in it (the text is the same on paper, which the harness
        cannot reach; PrintGuardTests holds that)

.EXAMPLE
  pwsh -NoProfile -File tools/validation/Invoke-Images.ps1 -NotoExe <path>\Noto.exe
#>
param([Parameter(Mandatory)] [string] $NotoExe)
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'NotoValidation.psm1') -Force
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
Add-Type -AssemblyName System.Drawing
if (-not ('NotoVal.Instance' -as [type])) { Add-Type -Path (Join-Path $PSScriptRoot 'helpers/single-instance.cs') }
if (-not ('NotoVal.ImageCapture' -as [type])) {
    Add-Type -TypeDefinition @'
using System; using System.Runtime.InteropServices;
namespace NotoVal {
    public static class ImageCapture {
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

$run = New-ValidationRun 'images'
Write-Host "run $($run.Id)  exe $NotoExe"

$AE = [System.Windows.Automation.AutomationElement]
$Scope = [System.Windows.Automation.TreeScope]
$CT = [System.Windows.Automation.ControlType]
$TP = [System.Windows.Automation.TextPattern]
$FolderId = '01J0000000000000000000F061'
# ULIDs: Crockford base32, no I, L, O or U.
$Red = '01J00000000000000000000A01'; $Tall = '01J00000000000000000000A02'; $Small = '01J00000000000000000000A03'
$Gone = '01J00000000000000000000A04'; $Broken = '01J00000000000000000000A05'
$OldLoose = '01J00000000000000000000A06'; $NewLoose = '01J00000000000000000000A07'
$Five = 1..5 | ForEach-Object { "01J00000000000000000000B0$_" }
# The note pasted and dropped into is the stack's first card: dragged over near the stack's edge, the stack scrolls
# (measured: 19 px during case 12 when it was the last card), and the drop would land a line off.
$Notes = [ordered]@{
    '01J00000000000000000000N67' = "Paste here`nfirst line`ndrop here`nlast line"
    '01J00000000000000000000N61' = "Red`n![red square](attachments/$Red.png)`nafter the picture"
    '01J00000000000000000000N62' = "Tall`n![tall](attachments/$Tall.png)"
    '01J00000000000000000000N63' = "Small`n![dot](attachments/$Small.png)"
    '01J00000000000000000000N64' = "Gone`n![gone](attachments/$Gone.png)"
    '01J00000000000000000000N65' = "Broken`n![broken](attachments/$Broken.png)"
    '01J00000000000000000000N66' = "Five`n" + (($Five | ForEach-Object { "![photo](attachments/$_.png)" }) -join "`n")
    '01J00000000000000000000N69' = "Pair`n![first red](attachments/$Red.png)`n![second dot](attachments/$Small.png)"
    '01J00000000000000000000N68' = "Scrolled`n" + ((1..300 | ForEach-Object { "line $_ of a note taller than the stack" }) -join "`n") + "`n![far red square](attachments/$Red.png)`nafter the far picture`n- [ ] far task"
}

function Sql($Data, [string] $Text, [hashtable] $Parameters = @{}, [switch] $Scalar) {
    $db = Join-Path $Data 'noto.db'; Assert-UnderRun $run $db
    Initialize-NotoSqlite $NotoExe
    $c = [Microsoft.Data.Sqlite.SqliteConnection]::new("Data Source=$db"); $c.Open()
    try {
        $cmd = $c.CreateCommand(); $cmd.CommandText = $Text
        foreach ($k in $Parameters.Keys) { [void]$cmd.Parameters.AddWithValue($k, $Parameters[$k]) }
        if ($Scalar) { $cmd.ExecuteScalar() } else { $cmd.ExecuteNonQuery() }
    }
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
function Select-EditorPage {
    <# Every setting this script changes is on the Settings window's Editor page (#386), and only the selected page is in the tree: chosen through UI Automation, the list's items being named for their page. #>
    $nav = By-Id 'SettingsNav'
    if ($nav) {
        $item = $nav.FindFirst($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::NameProperty, 'Editor'))
        if ($item) { $item.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select(); Start-Sleep -Milliseconds 400 }
    }
}
function Find-ById([string] $Id, [int] $Seconds = 10) {
    $deadline = (Get-Date).AddSeconds($Seconds)
    while ((Get-Date) -lt $deadline) { $e = By-Id $Id; if ($e -and -not $e.Current.IsOffscreen) { return $e }; if (-not $e) { Select-EditorPage }; Start-Sleep -Milliseconds 200 }
    # A Settings control that is there but scrolled out of view is brought into it by the page's own scroll pattern, in
    # steps from the top, as a person would scroll (never by focus): each new row pushes the lower sections down.
    $scroll = By-Id 'SettingsScroll'
    if ((By-Id $Id) -and $scroll) {
        foreach ($percent in 0, 10, 20, 30, 40, 50, 60, 70, 80, 90, 100) {
            $scroll.GetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern).SetScrollPercent(-1, $percent); Start-Sleep -Milliseconds 300
            $e = By-Id $Id; if ($e -and -not $e.Current.IsOffscreen) { return $e }
        }
    }
    throw "no visible element '$Id' within ${Seconds}s"
}
function Editor { Find-ById 'NoteEditor' }
function Editor-Value { (Editor).GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).Current.Value }
function Range-Of([string] $Needle) { (Editor).GetCurrentPattern($TP::Pattern).DocumentRange.FindText($Needle, $false, $false) }
function Notice { $n = By-Id 'NoteNoticeText'; if ($n -and -not $n.Current.IsOffscreen) { $n.Current.Name } else { '' } }
function Send-ToNoto([int[]] $Mods, [int] $Key, [int] $Wait = 500) {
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
        if ([NotoVal.Win32]::GetForegroundWindow() -eq $script:noto.Hwnd) { return }
        Start-Sleep -Milliseconds 1000
    }
    throw 'the hotkey did not bring Noto forward'
}
function Traces([string] $Pattern) { @($script:log.Lines($script:noto.Pid) | Where-Object { $_ -match $Pattern }) }
function Ms([string] $Line) { if ($Line -match 'ms=([0-9.]+)') { [double]$Matches[1] } else { $null } }

function New-RedPng([string] $Path, [int] $Width, [int] $Height) {
    Assert-UnderRun $run $Path
    $bmp = New-Object System.Drawing.Bitmap $Width, $Height
    try {
        $g = [System.Drawing.Graphics]::FromImage($bmp)
        try { $g.Clear([System.Drawing.Color]::FromArgb(255, 255, 0, 0)) } finally { $g.Dispose() }
        $bmp.Save($Path, [System.Drawing.Imaging.ImageFormat]::Png)
    }
    finally { $bmp.Dispose() }
}
function Attachment([string] $Name) { Join-Path $script:data "attachments\$Name.png" }
function Attachments { @(Get-ChildItem (Join-Path $script:data 'attachments') -File | ForEach-Object Name) }
function Png-Size([string] $Path) {
    $bytes = [System.IO.File]::ReadAllBytes($Path)
    $signature = [BitConverter]::ToString($bytes, 0, 8) -eq '89-50-4E-47-0D-0A-1A-0A'
    $img = [System.Drawing.Image]::FromFile($Path); try { "$signature $($img.Width)x$($img.Height)" } finally { $img.Dispose() }
}

function Inspect-Png([string] $Path) {
    <# The PNG signature, its size and its red pixels (sampled every 2 px, as case 19's clipboard read), from the file's own bytes. Never throws: a file that is not a picture says so. #>
    $bytes = [System.IO.File]::ReadAllBytes($Path)
    $signature = $bytes.Length -ge 8 -and [BitConverter]::ToString($bytes, 0, 8) -eq '89-50-4E-47-0D-0A-1A-0A'
    $stream = [System.IO.MemoryStream]::new($bytes)
    try {
        $bmp = [System.Drawing.Bitmap]::new($stream)
        try {
            $red = 0
            for ($y = 0; $y -lt $bmp.Height; $y += 2) { for ($x = 0; $x -lt $bmp.Width; $x += 2) { $c = $bmp.GetPixel($x, $y); if ($c.R -gt 220 -and $c.G -lt 40 -and $c.B -lt 40) { $red++ } } }
            [pscustomobject]@{ Length = $bytes.Length; Signature = $signature; Size = "$($bmp.Width)x$($bmp.Height)"; Red = $red }
        }
        finally { $bmp.Dispose() }
    }
    catch { [pscustomobject]@{ Length = $bytes.Length; Signature = $signature; Size = 'unreadable'; Red = 0 } }
    finally { $stream.Dispose() }
}

function Scale { [NotoVal.ImageCapture]::GetDpiForWindow($script:noto.Hwnd) / 96.0 }
function Red-Box($Element) {
    <# The red pixels inside the element's on-screen rectangle, from a capture of Noto's own window: their bounding box in screen pixels. #>
    $w = New-Object NotoVal.ImageCapture+RECT; [void][NotoVal.ImageCapture]::GetWindowRect($script:noto.Hwnd, [ref]$w)
    $bmp = New-Object System.Drawing.Bitmap ($w.R - $w.L), ($w.B - $w.T)
    $g = [System.Drawing.Graphics]::FromImage($bmp); $dc = $g.GetHdc()
    try { [void][NotoVal.ImageCapture]::PrintWindow($script:noto.Hwnd, $dc, 2) } finally { $g.ReleaseHdc($dc); $g.Dispose() }
    try {
        $r = $Element.Current.BoundingRectangle
        $x0 = [Math]::Max(0, [int]$r.X - $w.L); $y0 = [Math]::Max(0, [int]$r.Y - $w.T)
        $x1 = [Math]::Min($bmp.Width, [int]($r.X + $r.Width) - $w.L); $y1 = [Math]::Min($bmp.Height, [int]($r.Y + $r.Height) - $w.T)
        $minX = [int]::MaxValue; $minY = [int]::MaxValue; $maxX = -1; $maxY = -1
        $data = $bmp.LockBits([System.Drawing.Rectangle]::new(0, 0, $bmp.Width, $bmp.Height), 'ReadOnly', 'Format32bppArgb')
        try {
            $stride = $data.Stride; $buffer = [byte[]]::new($stride * $bmp.Height)
            [System.Runtime.InteropServices.Marshal]::Copy($data.Scan0, $buffer, 0, $buffer.Length)
        }
        finally { $bmp.UnlockBits($data) }
        for ($y = $y0; $y -lt $y1; $y++) {
            $row = $y * $stride
            for ($x = $x0; $x -lt $x1; $x++) {
                $i = $row + 4 * $x
                if ($buffer[$i + 2] -gt 220 -and $buffer[$i + 1] -lt 40 -and $buffer[$i] -lt 40) {
                    if ($x -lt $minX) { $minX = $x }; if ($x -gt $maxX) { $maxX = $x }
                    if ($y -lt $minY) { $minY = $y }; if ($y -gt $maxY) { $maxY = $y }
                }
            }
        }
        if ($maxX -lt 0) { return $null }
        [pscustomobject]@{ X = $minX + $w.L; Y = $minY + $w.T; W = $maxX - $minX + 1; H = $maxY - $minY + 1 }
    }
    finally { $bmp.Dispose() }
}
function Click-At([int] $X, [int] $Y) {
    <# A real left click, only while Noto is in front and only where the window under the point is Noto (as Invoke-Editor.ps1). #>
    if ([NotoVal.Win32]::GetForegroundWindow() -ne $script:noto.Hwnd) { throw 'refusing to click: Noto is not the foreground window' }
    $pt = New-Object NotoVal.Win32+POINT; $pt.X = $X; $pt.Y = $Y
    if ([NotoVal.Win32]::GetAncestor([NotoVal.Win32]::WindowFromPoint($pt), 2) -ne $script:noto.Hwnd) { throw "refusing to click at ($X,$Y): it is not Noto" }
    [void][NotoVal.Win32]::SetCursorPos($X, $Y); Start-Sleep -Milliseconds 150
    [NotoVal.Win32]::mouse_event(2, 0, 0, 0, [IntPtr]::Zero); Start-Sleep -Milliseconds 60
    [NotoVal.Win32]::mouse_event(4, 0, 0, 0, [IntPtr]::Zero); Start-Sleep -Milliseconds 600
}
function Centre-Of($Range) { $r = @($Range.GetBoundingRectangles())[0]; @([int]($r.X + $r.Width / 2), [int]($r.Y + $r.Height / 2)) }
function Shot([string] $Name) {
    <# Noto's window as drawn, saved in the run for review. #>
    $w = New-Object NotoVal.ImageCapture+RECT; [void][NotoVal.ImageCapture]::GetWindowRect($script:noto.Hwnd, [ref]$w)
    $bmp = New-Object System.Drawing.Bitmap ($w.R - $w.L), ($w.B - $w.T)
    $g = [System.Drawing.Graphics]::FromImage($bmp); $dc = $g.GetHdc()
    try { [void][NotoVal.ImageCapture]::PrintWindow($script:noto.Hwnd, $dc, 2) } finally { $g.ReleaseHdc($dc); $g.Dispose() }
    try { $bmp.Save((Join-Path $run.Root "$Name.png"), [System.Drawing.Imaging.ImageFormat]::Png) } finally { $bmp.Dispose() }
}
function Box-Text($Box) { if ($Box) { "$($Box.W)x$($Box.H)@($($Box.X),$($Box.Y))" } else { 'none' } }
function Raw-Find($Root, [string] $Name) {
    <# Searches the raw view (what Narrator skips is still there): whether an element named $Name is below $Root. #>
    $walker = [System.Windows.Automation.TreeWalker]::RawViewWalker
    $stack = [System.Collections.Generic.Stack[object]]::new(); $stack.Push($Root)
    while ($stack.Count -gt 0) {
        $e = $stack.Pop()
        if ($e.Current.Name -eq $Name) { return $e }
        for ($c = $walker.GetFirstChild($e); $c; $c = $walker.GetNextSibling($c)) { $stack.Push($c) }
    }
    $null
}

function Card([string] $Title) {
    # A virtualised list realises only the cards near the view: scrolled down, then from the top, until the card is there.
    $list = Find-ById 'NoteList'; $card = $null
    foreach ($pass in 0..30) {
        $items = $list.FindAll($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::ControlTypeProperty, $CT::ListItem))
        $card = @($items | Where-Object { (Get-RowTitle $_.Current.Name) -eq $Title })[0]
        if ($card) { break }
        try { $sp = $list.GetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern); if ($pass -eq 15) { $sp.SetScrollPercent(-1, 0) } else { $sp.Scroll('NoAmount', 'LargeIncrement') } } catch { }
        Start-Sleep -Milliseconds 200
    }
    if (-not $card) { throw "no card '$Title' (cards: $(@($items | ForEach-Object { $_.Current.Name }) -join ' | '))" }
    try { $card.GetCurrentPattern([System.Windows.Automation.ScrollItemPattern]::Pattern).ScrollIntoView() } catch { }
    Start-Sleep -Milliseconds 700
    $card
}
function Edit-Note([string] $Title, [switch] $TenLines) {
    $card = Card $Title
    $card.SetFocus(); Start-Sleep -Milliseconds 300
    Send-ToNoto @() 0x0D 1500
    $null = Editor
    # A note is edited at 10 lines (#326), and RichEdit gives no rectangle for text below them: these checks measure text
    # and pictures anywhere in the note, so a longer one is shown at full length.
    $more = By-Id 'CardExpandButton'
    if ($more -and -not $more.Current.IsOffscreen -and -not $TenLines) { $more.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep -Milliseconds 800 }
}
function Leave-Editor { Send-ToNoto @() 0x1B 900 }
function Caret-End { Send-ToNoto @(0x11) 0x23 300 }

function Invoke-Sta([string] $Name, [string] $Body, [string[]] $Arguments) {
    <# Clipboard and OLE drag and drop are STA's: a Windows PowerShell script under the run. #>
    $file = Join-Path $run.Root "$Name.ps1"; Assert-UnderRun $run $file
    Set-Content $file $Body
    & powershell.exe -STA -NoProfile -ExecutionPolicy Bypass -File $file @Arguments

    # A clipboard just set by another process has not settled for the others yet: Noto, asked to paste in the same
    # instant, read the state from before the change (measured, with paste traces: no file, no text, no picture). A
    # person cannot change applications and paste that fast; the harness waits as long as one would.
    if ($Name -like 'set-*') { Start-Sleep -Milliseconds 500 }
}
$SetImage = 'Add-Type -AssemblyName System.Windows.Forms, System.Drawing; $b = New-Object System.Drawing.Bitmap ([int]$args[0]), ([int]$args[1]); $g = [System.Drawing.Graphics]::FromImage($b); $g.Clear([System.Drawing.Color]::Red); $g.Dispose(); $d = New-Object System.Windows.Forms.DataObject; $d.SetImage($b); if ($args.Count -gt 2) { $d.SetText($args[2]) }; [System.Windows.Forms.Clipboard]::SetDataObject($d, $true, 10, 100); if (-not [System.Windows.Forms.Clipboard]::ContainsImage()) { throw "the clipboard did not take the picture" }'
$SetFiles = 'Add-Type -AssemblyName System.Windows.Forms; $c = New-Object System.Collections.Specialized.StringCollection; foreach ($p in $args) { [void]$c.Add($p) }; $d = New-Object System.Windows.Forms.DataObject; $d.SetFileDropList($c); [System.Windows.Forms.Clipboard]::SetDataObject($d, $true, 10, 100); if (-not [System.Windows.Forms.Clipboard]::ContainsFileDropList()) { throw "the clipboard did not take the files" }'

$script:log = [NotoVal.DebugLog]::new()
try {
exit (Invoke-IsolatedRun $run -Title 'Images (ADR-019)' -Body {
    Assert-ChordFree $run
    $script:target = Start-TargetApp $run
    $script:data = Join-Path $run.Root 'data'; New-Item -ItemType Directory $script:data | Out-Null

    $first = Start-Noto $run -Exe $NotoExe -DataRoot $script:data
    if (-not (Stop-Noto $first)) { throw 'the seeding start did not exit cleanly' }
    $folderOfImages = Join-Path $script:data 'attachments'; New-Item -ItemType Directory $folderOfImages -Force | Out-Null
    New-RedPng (Attachment $Red) 400 200
    New-RedPng (Attachment $Tall) 600 1500
    New-RedPng (Attachment $Small) 40 20
    Set-Content (Attachment $Broken) 'not a picture at all'
    New-RedPng (Attachment $OldLoose) 10 10
    New-RedPng (Attachment $NewLoose) 10 10
    foreach ($id in $Five) { New-RedPng (Attachment $id) 1200 800 }
    $week = (Get-Date).AddDays(-8)
    (Get-Item (Attachment $OldLoose)).LastWriteTime = $week
    (Get-Item (Attachment $Red)).LastWriteTime = $week

    $now = [DateTimeOffset]::UtcNow.ToString('O')
    $null = Sql $script:data "INSERT INTO Folders (Id, Name, SortOrder, CreatedAt, UpdatedAt) VALUES (`$f, 'Pictures', 1, `$t, `$t)" @{ '$f' = $FolderId; '$t' = $now }
    $order = 1
    foreach ($id in $Notes.Keys) {
        $null = Sql $script:data "INSERT INTO Notes (Id, FolderId, Content, SortOrder, CreatedAt, UpdatedAt) VALUES (`$n, `$f, `$c, `$o, `$t, `$t)" @{ '$n' = $id; '$f' = $FolderId; '$c' = $Notes[$id]; '$o' = $order++; '$t' = $now }
    }

    $script:noto = Start-Noto $run -Exe $NotoExe -DataRoot $script:data
    Bring-Forward
    $folder = (Find-ById 'FolderList').FindFirst($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::ControlTypeProperty, $CT::ListItem))
    $folder.SetFocus(); Start-Sleep -Milliseconds 300
    Send-ToNoto @(0x11) 0x28 1500
    $s = Scale

    # 1 - the sweep at start
    $deadline = (Get-Date).AddSeconds(5)
    while ((Test-Path (Attachment $OldLoose)) -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 200 }
    $swept = -not (Test-Path (Attachment $OldLoose)); $keptNew = Test-Path (Attachment $NewLoose); $keptReferenced = Test-Path (Attachment $Red)
    Add-Result $run '1  at start, an old unreferenced file is swept; a new one and an old referenced one are kept' ($swept -and $keptNew -and $keptReferenced) "swept=$swept keptNew=$keptNew keptReferenced=$keptReferenced"

    # 2 - a card draws its image
    $box = Red-Box (Card 'Red')
    # a card shows at most 5 lines, so the picture is cut to what is left under its caption: full width, never taller than 2:1
    $cardOk = $box -and $box.W -ge 200 * $s -and $box.H -ge 8 -and $box.H -le [Math]::Ceiling(160 * $s) + 1 -and $box.W / $box.H -ge 1.94
    Shot 'cards'
    Add-Result $run '2  a card draws its image below its caption: full width, at most 160 tall, cut to the 5-line cap, never taller than 2:1' $cardOk "box=$(Box-Text $box) scale=$s"

    # 3 - a card's notices
    $missingCard = Raw-Find (Card 'Gone') 'Image not found'
    $brokenCard = Raw-Find (Card 'Broken') "This image can't be shown"
    Add-Result $run '3  a card says when an image''s file is missing or unreadable' ($null -ne $missingCard -and $null -ne $brokenCard) "missing=$($null -ne $missingCard) unreadable=$($null -ne $brokenCard)"

    # 4 - the editor draws it below its line, in reserved space
    Edit-Note 'Red'
    Start-Sleep -Milliseconds 800
    $box = Red-Box (Editor)
    $caption = @((Range-Of 'red square').GetBoundingRectangles())[0]
    $after = @((Range-Of 'after the picture').GetBoundingRectangles())[0]
    # The caption's rectangle, as RichEdit reports it, takes in the space reserved below its text: the picture is in
    # that space, after the text.
    $belowCaption = $box -and $box.Y -gt $caption.Y -and $box.Y -ge $caption.Y + $caption.Height - $box.H - [Math]::Ceiling(12 * $s) - 1 -and $box.Y + $box.H -le $caption.Y + $caption.Height
    $textBelow = $box -and $after.Y -ge $box.Y + $box.H - 1
    $shape = $box -and [Math]::Abs($box.W / $box.H - 2) -lt 0.04 -and $box.W -le [Math]::Ceiling(400 * $s) + 1
    Shot 'editor'
    Add-Result $run '4  the editor draws the image below its line; the next line starts below the picture' ($belowCaption -and $textBelow -and $shape) "box=$(Box-Text $box) caption.bottom=$([int]($caption.Y + $caption.Height)) next.top=$([int]$after.Y)"
    Leave-Editor

    # 5 - tall
    Edit-Note 'Tall'
    Start-Sleep -Milliseconds 800
    $box = Red-Box (Editor)
    Add-Result $run '5  a tall image is drawn at most 320 tall, its shape kept' ($box -and $box.H -le [Math]::Ceiling(320 * $s) + 1 -and $box.H -ge [Math]::Floor(320 * $s) - 2 -and [Math]::Abs($box.W / $box.H - 0.4) -lt 0.02) "box=$(Box-Text $box)"
    Leave-Editor

    # 15 - a note taller than the stack: the picture follows the card's own scroll, clipped to the card
    Edit-Note 'Scrolled' -TenLines   # what it checks is the scrolling inside the card
    Caret-End; Start-Sleep -Milliseconds 1200
    $editorRect = (Editor).Current.BoundingRectangle
    $box = Red-Box (Editor)
    $far = @((Range-Of 'far red square').GetBoundingRectangles())[0]
    $next = @((Range-Of 'after the far picture').GetBoundingRectangles())[0]
    $inCard = $box -and $box.Y -ge $editorRect.Y - 1 -and $box.Y + $box.H -le $editorRect.Y + $editorRect.Height + 1
    $placed = $box -and $far -and $next -and $box.Y -gt $far.Y -and $next.Y -ge $box.Y + $box.H - 1
    $capped = $editorRect.Height -lt (Find-ById 'NoteList').Current.BoundingRectangle.Height
    Shot 'scrolled-end'
    # the far task: a click on its drawn checkbox, scrolled in the card, checks it; a click on its text does not
    $boxRange = Range-Of '[ ] far task'
    [void]$boxRange.MoveEndpointByUnit([System.Windows.Automation.Text.TextPatternRangeEndpoint]::End, [System.Windows.Automation.Text.TextUnit]::Character, -9)
    $box = Centre-Of $boxRange; Click-At $box[0] $box[1]
    $checked = (Editor-Value).EndsWith('- [x] far task')
    $text = Centre-Of (Range-Of 'far task'); Click-At $text[0] $text[1]
    $kept = (Editor-Value).EndsWith('- [x] far task')
    Send-ToNoto @(0x11) 0x24 300; Start-Sleep -Milliseconds 1200
    $atTop = Red-Box (Editor)
    Shot 'scrolled-top'
    Add-Result $run '15 a note taller than the stack scrolls in its card: its picture follows, clipped; its far checkbox toggles on click' ($capped -and $inCard -and $placed -and $null -eq $atTop -and $checked -and $kept) "capped=$capped editor=$([int]$editorRect.Y)+$([int]$editorRect.Height) box=$(Box-Text $box) far.top=$(if ($far) { [int]$far.Y }) next.top=$(if ($next) { [int]$next.Y }) at-top=$(Box-Text $atTop) task: checked=$checked text-click-kept=$kept"
    Leave-Editor

    # 6 - small
    Edit-Note 'Small'
    Start-Sleep -Milliseconds 800
    $box = Red-Box (Editor)
    Add-Result $run '6  a small image is never enlarged' ($box -and [Math]::Abs($box.W - 40 * $s) -le 2 -and [Math]::Abs($box.H - 20 * $s) -le 2) "box=$(Box-Text $box) expected=$(40 * $s)x$(20 * $s)"
    Leave-Editor

    # 7 - the editor's notices
    Edit-Note 'Gone'
    Start-Sleep -Milliseconds 600
    $missing = Raw-Find $AE::FromHandle($script:noto.Hwnd) 'Image not found'
    Leave-Editor
    Edit-Note 'Broken'
    Start-Sleep -Milliseconds 800
    $broken = Raw-Find $AE::FromHandle($script:noto.Hwnd) "This image can't be shown"
    Leave-Editor
    Add-Result $run '7  the editor says when an image''s file is missing or unreadable' ($null -ne $missing -and $null -ne $broken) "missing=$($null -ne $missing) unreadable=$($null -ne $broken)"

    # 8 - accessibility: the source is read, the picture is not in the control view
    Edit-Note 'Red'
    $value = Editor-Value
    $host_ = [System.Windows.Automation.TreeWalker]::ControlViewWalker.GetParent((Editor))
    $images = $host_.FindAll($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::ControlTypeProperty, $CT::Image))
    Add-Result $run '8  the picture is not in the accessibility tree; the caption, the source, is' ($value -eq $Notes['01J00000000000000000000N61'] -and $images.Count -eq 0) "value ok=$($value -eq $Notes['01J00000000000000000000N61']) images in control view=$($images.Count)"
    Leave-Editor

    $savedClip = Get-Clipboard -Raw
    try {
        # 9 - a pasted picture
        Edit-Note 'Paste here'
        Caret-End
        $before = Attachments
        Invoke-Sta 'set-image' $SetImage @('120', '60')
        Send-ToNoto @(0x11) 0x56 2000
        $added = @(Attachments | Where-Object { $before -notcontains $_ })
        $lines = (Editor-Value).Split("`n")
        $written = $added.Count -eq 1 -and $lines[-1] -eq "![Pasted image](attachments/$($added[0]))" -and $lines[-2] -eq 'last line'
        $png = if ($added.Count -eq 1) { Png-Size (Join-Path $folderOfImages $added[0]) } else { '' }
        Send-ToNoto @(0x11) 0x5A 900
        $undone = (Editor-Value) -eq $Notes['01J00000000000000000000N67']
        $script:pasted = if ($added.Count -eq 1) { $added[0] } else { $null }
        Add-Result $run '9  a pasted picture is kept as PNG on its own line; one undo removes it' ($written -and $png -eq 'True 120x60' -and $undone) "added=$($added -join ',') tail='$($lines[-1])' png='$png' undone=$undone"

        # 10 - text and a picture: the text
        $before = Attachments
        Invoke-Sta 'set-image-text' $SetImage @('30', '30', 'plain words')
        Send-ToNoto @(0x11) 0x56 1500
        $added = @(Attachments | Where-Object { $before -notcontains $_ })
        $pastedValue = Editor-Value
        $textPasted = $pastedValue.EndsWith('last lineplain words')
        Send-ToNoto @(0x11) 0x5A 900
        Add-Result $run '10 a clipboard with text and a picture pastes the text' ($textPasted -and $added.Count -eq 0) "text=$textPasted new files=$($added.Count) tail='$(($pastedValue.Split("`n"))[-2..-1] -join ' | ')'"

        # 11 - copied files
        $photo = Join-Path $run.Root 'holiday.png'; New-RedPng $photo 80 40
        $paper = Join-Path $run.Root 'paper.txt'; Set-Content $paper 'a document'
        $before = Attachments
        Invoke-Sta 'set-files' $SetFiles @($photo, $paper)
        Send-ToNoto @(0x11) 0x56 2000
        $added = @(Attachments | Where-Object { $before -notcontains $_ })
        $lines = (Editor-Value).Split("`n")
        $same = $added.Count -eq 1 -and (Get-FileHash (Join-Path $folderOfImages $added[0])).Hash -eq (Get-FileHash $photo).Hash
        $copied = $same -and ($lines[-1] -eq "![holiday.png](attachments/$($added[0]))") -and ($lines[-2] -eq "[paper.txt]($(([Uri]$paper).AbsoluteUri))") -and ($lines[-3] -eq 'last line')
        Shot 'pasted'
        Add-Result $run '11 a copied image file is kept as a copy and shown; a copied text file is linked' $copied "added=$($added -join ',') same=$same tail='$($lines[-3..-1] -join ' | ')'"
        Send-ToNoto @(0x11) 0x5A 600
        Send-ToNoto @(0x11) 0x5A 900
    }
    finally { if ($null -ne $savedClip) { Set-Clipboard -Value $savedClip } else { Set-Clipboard -Value $null } }

    # 12 - a dropped file, where it was dropped
    $drop = Join-Path $run.Root 'dropped.png'; New-RedPng $drop 60 30
    $target = @((Range-Of 'drop here').GetBoundingRectangles())[0]
    $x = [int]($target.X + $target.Width - 2); $y = [int]($target.Y + $target.Height / 2)
    # The drag starts a little below the note's last line, on the helper's own window shown over Noto.
    $last = @((Range-Of 'last line').GetBoundingRectangles())[0]
    $fromX = [int]($last.X + 30); $fromY = [int]($last.Y + $last.Height + 40)
    if ([NotoVal.Win32]::GetForegroundWindow() -ne $script:noto.Hwnd) { throw 'refusing to drop: Noto is not the foreground window' }
    foreach ($point in @(@($x, $y), @($fromX, $fromY))) {
        $pt = New-Object NotoVal.Win32+POINT; $pt.X = $point[0]; $pt.Y = $point[1]
        if ([NotoVal.Win32]::GetAncestor([NotoVal.Win32]::WindowFromPoint($pt), 2) -ne $script:noto.Hwnd) { throw "refusing to drag at ($($point[0]),$($point[1])): it is not Noto" }
    }
    $before = Attachments
    $effect = & powershell.exe -STA -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'helpers/drop-files.ps1') "$fromX" "$fromY" "$x" "$y" $drop
    Start-Sleep -Milliseconds 1500
    if ([NotoVal.Win32]::GetForegroundWindow() -ne $script:noto.Hwnd) { throw 'the drag took the foreground from Noto' }
    $added = @(Attachments | Where-Object { $before -notcontains $_ })
    $lines = (Editor-Value).Split("`n")
    $at = [Array]::IndexOf($lines, "![dropped.png](attachments/$($added | Select-Object -First 1))")
    Add-Result $run '12 an image file dropped on the editor is kept and written where it was dropped' ($added.Count -eq 1 -and $at -eq 3 -and $lines[2] -eq 'drop here') "$effect at=($x,$y) editor=$((Editor).Current.BoundingRectangle) added=$($added -join ',') lines='$($lines -join ' | ')'"
    Send-ToNoto @(0x11) 0x5A 900
    Leave-Editor

    # 14 - cost of a note with five images
    $mark = (Traces 'Noto\.Editor').Count
    Edit-Note 'Five'
    $deadline = (Get-Date).AddSeconds(10)
    $drawn = $null
    while (-not $drawn -and (Get-Date) -lt $deadline) { $drawn = @(Traces 'Noto\.Editor' | Select-Object -Skip $mark | Where-Object { $_ -match 'images drawn' })[-1]; if (-not $drawn) { Start-Sleep -Milliseconds 200 } }
    $since = @(Traces 'Noto\.Editor' | Select-Object -Skip $mark)
    $loaded = Ms (@($since | Where-Object { $_ -match 'Noto\.Editor loaded' })[-1])
    $rendered = Ms (@($since | Where-Object { $_ -match 'Noto\.Editor rendered' })[-1])
    $all = Ms $drawn
    Add-Result $run '14 five 1200x800 images: first frame under 100 ms, all drawn under 1000 ms' ($null -ne $all -and $drawn -match 'count=5' -and $rendered -lt 100 -and $all -lt 1000) "loaded=$loaded ms rendered=$rendered ms drawn='$drawn'"
    Leave-Editor

    # 16 - D32 (#187): Copy picture from the editor's menu, and Ctrl+C on the picture's line alone
    $savedClip = Get-Clipboard -Raw
    try {
        function Offered([string] $Name) {
            $cond = [System.Windows.Automation.PropertyCondition]::new($AE::NameProperty, $Name)
            $deadline = (Get-Date).AddSeconds(3)
            while ((Get-Date) -lt $deadline) {
                $e = @($AE::RootElement.FindAll($Scope::Descendants, $cond) | Where-Object { $_.Current.ProcessId -eq $script:noto.Pid -and -not $_.Current.IsOffscreen }) | Select-Object -First 1
                if ($e) { return $e }
                Start-Sleep -Milliseconds 200
            }
            $null
        }
        $GetClip = '$i = Get-Clipboard -Format Image; $f = @(Get-Clipboard -Format FileDropList); $t = Get-Clipboard -Format Text -Raw; "image=$(if ($i) { "$($i.Width)x$($i.Height)" } else { "none" })"; "files=$(@($f | ForEach-Object FullName) -join ",")"; "text=$t"'

        Edit-Note 'Red'
        Send-ToNoto @(0x11) 0x23 300       # Ctrl+End: the caret on the line after the picture, by keyboard
        Send-ToNoto @(0x10) 0x79 900
        $notOffered = $null -eq (Offered 'Copy picture')
        Send-ToNoto @() 0x1B 600

        Set-Clipboard -Value 'before case 16'; Start-Sleep -Milliseconds 500
        $caption = Centre-Of (Range-Of 'red square'); Click-At $caption[0] $caption[1]
        Send-ToNoto @(0x10) 0x79 900
        $item = Offered 'Copy picture'
        if ($item) { $item.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep -Milliseconds 1200 }
        $menuCopy = @(Invoke-Sta 'get-clipboard-menu' $GetClip @())
        $menuOk = $menuCopy -contains 'image=400x200'

        Set-Clipboard -Value 'before case 16'; Start-Sleep -Milliseconds 500
        Click-At $caption[0] $caption[1]
        Send-ToNoto @() 0x24 300           # Home
        Send-ToNoto @(0x10) 0x23 300       # Shift+End: the picture's line alone
        Send-ToNoto @(0x11) 0x43 1200      # Ctrl+C
        $keyCopy = @(Invoke-Sta 'get-clipboard-key' $GetClip @())
        $keyOk = $keyCopy -contains 'image=400x200' -and $keyCopy -contains "text=![red square](attachments/$Red.png)"
        $unchanged = (Editor-Value) -eq $Notes['01J00000000000000000000N61']
        Add-Result $run '16 Copy picture on a picture''s line (not elsewhere) copies the picture; Ctrl+C on its line alone copies the picture and its source' ($notOffered -and $null -ne $item -and $menuOk -and $keyOk -and $unchanged) "elsewhere-not-offered=$notOffered offered=$($null -ne $item) menu='$($menuCopy -join ' | ')' key='$($keyCopy -join ' | ')' text unchanged=$unchanged"
        Leave-Editor
    }
    finally { if ($null -ne $savedClip) { Set-Clipboard -Value $savedClip } else { Set-Clipboard -Value $null } }

    # 17 - a text file dropped on the editor, with each "When you drop a text file into a note" choice (#196)
    $txt = Join-Path $run.Root 'notes.txt'; [System.IO.File]::WriteAllText($txt, "first dropped line`nsecond dropped line")   # 38 bytes
    function Drop-Onto([string] $Needle, [string] $File) {
        # As case 12: dropped at the end of the line holding $Needle, the drag starting below the note's last line.
        $target = @((Range-Of $Needle).GetBoundingRectangles())[0]
        $x = [int]($target.X + $target.Width - 2); $y = [int]($target.Y + $target.Height / 2)
        $last = @((Range-Of 'last line').GetBoundingRectangles())[0]
        $fromX = [int]($last.X + 30); $fromY = [int]($last.Y + $last.Height + 40)
        if ([NotoVal.Win32]::GetForegroundWindow() -ne $script:noto.Hwnd) { throw 'refusing to drop: Noto is not the foreground window' }
        foreach ($point in @(@($x, $y), @($fromX, $fromY))) {
            $pt = New-Object NotoVal.Win32+POINT; $pt.X = $point[0]; $pt.Y = $point[1]
            if ([NotoVal.Win32]::GetAncestor([NotoVal.Win32]::WindowFromPoint($pt), 2) -ne $script:noto.Hwnd) { throw "refusing to drag at ($($point[0]),$($point[1])): it is not Noto" }
        }
        $effect = & powershell.exe -STA -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'helpers/drop-files.ps1') "$fromX" "$fromY" "$x" "$y" $File
        Start-Sleep -Milliseconds 1500
        if ([NotoVal.Win32]::GetForegroundWindow() -ne $script:noto.Hwnd) { throw 'the drag took the foreground from Noto' }
        "$effect at=($x,$y)"
    }
    function Raw-Like($Root, [string] $Pattern) {
        <# As Raw-Find, by pattern: the drawn details are out of the control view. #>
        $walker = [System.Windows.Automation.TreeWalker]::RawViewWalker
        $stack = [System.Collections.Generic.Stack[object]]::new(); $stack.Push($Root)
        while ($stack.Count -gt 0) {
            $e = $stack.Pop()
            if ($e.Current.Name -match $Pattern) { return $e }
            for ($c = $walker.GetFirstChild($e); $c; $c = $walker.GetNextSibling($c)) { $stack.Push($c) }
        }
        $null
    }
    $original = $Notes['01J00000000000000000000N67']
    Edit-Note 'Paste here'
    $effect = Drop-Onto 'drop here' $txt
    Start-Sleep -Milliseconds 800
    $lines = (Editor-Value).Split("`n")
    $link = "[notes.txt]($(([Uri]$txt).AbsoluteUri))"
    $linked = $lines.Count -eq 5 -and $lines[2] -eq 'drop here' -and $lines[3] -eq $link -and $lines[4] -eq 'last line'
    $details = Raw-Like $AE::FromHandle($script:noto.Hwnd) ' · 38 bytes$'
    Shot 'shortcut'
    Send-ToNoto @(0x11) 0x5A 900
    $undoneLink = (Editor-Value) -eq $original
    Leave-Editor

    Send-ToNoto @(0x11) 0xBC 1200   # Ctrl+, : Settings
    $choice = Find-ById 'TextFileDropSetting'
    $choice.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand(); Start-Sleep -Milliseconds 600
    $item = $AE::RootElement.FindFirst($Scope::Descendants, [System.Windows.Automation.AndCondition]::new(
        [System.Windows.Automation.PropertyCondition]::new($AE::NameProperty, 'Insert its text'),
        [System.Windows.Automation.PropertyCondition]::new($AE::ProcessIdProperty, $script:noto.Pid)))
    if (-not $item) { throw 'no "Insert its text" choice in the open list' }
    $item.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select(); Start-Sleep -Milliseconds 500
    try { $choice.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Collapse() } catch { }
    Start-Sleep -Milliseconds 300
    $stored = [string](Sql $script:data 'SELECT Value FROM Settings WHERE Key = $k' @{ '$k' = 'importing.text-file' } -Scalar)
    Send-ToNoto @() 0x1B 1200   # Escape: back to the note list

    Edit-Note 'Paste here'
    $effect += ' | ' + (Drop-Onto 'drop here' $txt)
    Start-Sleep -Milliseconds 800
    $inserted = Editor-Value
    $asText = $inserted -eq "Paste here`nfirst line`ndrop herefirst dropped line`nsecond dropped line`nlast line"
    Send-ToNoto @(0x11) 0x5A 900
    $undoneText = (Editor-Value) -eq $original
    Leave-Editor
    Add-Result $run '17 a dropped text file is a shortcut by default, drawn with its type and size; set to insert its text, its text; one undo each' ($linked -and $null -ne $details -and $undoneLink -and $stored -eq 'InsertText' -and $asText -and $undoneText) "$effect linked=$linked details='$(if ($details) { $details.Current.Name })' undone=$undoneLink stored=$stored inserted='$($inserted -replace "`n", ' | ')' undone=$undoneText"

    # 18 - #268 (D35, G44): Space on a card with two pictures previews the first; Right moves to the second; Escape
    #      closes, focus back on the card; in the editor, Space with the caret on plain text types a space, no preview
    $pairId = '01J00000000000000000000N69'
    function Showing { $p = By-Id 'PicturePreview'; if ($p -and -not $p.Current.IsOffscreen) { $p } else { $null } }
    function Focused-Row { $f = $AE::FocusedElement; if ($f -and $f.Current.ControlType -eq $CT::ListItem) { Get-RowTitle $f.Current.Name } else { "$($f.Current.ControlType.ProgrammaticName)|$($f.Current.AutomationId)" } }
    $mark = (Traces 'Noto\.Preview').Count
    $pair = Card 'Pair'
    $pair.SetFocus(); Start-Sleep -Milliseconds 300
    Send-ToNoto @() 0x20 1200          # Space
    $preview = Showing
    $first = if ($preview) { (Find-ById 'PicturePreviewStatus').Current.Name } else { '' }
    $named = if ($preview) { $preview.Current.Name } else { '' }
    $focusIn = $preview -and $AE::FocusedElement.Current.AutomationId -eq 'PicturePreview'
    Shot 'preview'
    Send-ToNoto @() 0x27 900           # Right
    $second = if (Showing) { (Find-ById 'PicturePreviewStatus').Current.Name } else { '' }
    Send-ToNoto @() 0x1B 900           # Escape
    $closed = $null -eq (Showing)
    $back = Focused-Row
    $traced = @(Traces 'Noto\.Preview' | Select-Object -Skip $mark | ForEach-Object { ($_ -split 'Noto\.Preview ')[-1] })

    $original = $Notes[$pairId]
    Edit-Note 'Pair'
    Send-ToNoto @(0x11) 0x24 300       # Ctrl+Home: the caret before "Pair", on plain text
    Send-ToNoto @() 0x20 900           # Space
    $noPreview = $null -eq (Showing)
    $typed = (Editor-Value) -eq " $original"
    Leave-Editor
    $stored = [string](Sql $script:data 'SELECT Content FROM Notes WHERE Id = $n' @{ '$n' = $pairId } -Scalar)
    $ok = $null -ne $preview -and $first -eq 'Picture 1 of 2' -and $named -eq 'first red' -and $focusIn -and $second -eq 'Picture 2 of 2' -and $closed -and $back -eq 'Pair' `
        -and ($traced -join ' | ') -eq 'shown index=1 count=2 | shown index=2 count=2 | closed' -and $noPreview -and $typed -and $stored -eq " $original"
    Add-Result $run '18 Space previews a card''s pictures (1 of 2, Right 2 of 2), Escape closes with focus back on the card; Space on plain text in the editor types' $ok "opened=$($null -ne $preview) first='$first' name='$named' focus-in=$focusIn second='$second' closed=$closed back='$back' traces='$($traced -join ' | ')' editor: no-preview=$noPreview typed=$typed stored-gained-space=$($stored -eq " $original")"
    # 19 - #254 (I4): Copy as picture from the card's menu
    $savedClip = Get-Clipboard -Raw
    try {
        # The picture's size, and whether its red picture is in it (sampled every 2 px): pictures decoded before rendering.
        $GetPicture = 'Add-Type -AssemblyName System.Drawing; $i = Get-Clipboard -Format Image; if (-not $i) { "image=none"; return }; $b = New-Object System.Drawing.Bitmap $i; $red = 0; for ($y = 0; $y -lt $b.Height; $y += 2) { for ($x = 0; $x -lt $b.Width; $x += 2) { $c = $b.GetPixel($x, $y); if ($c.R -gt 220 -and $c.G -lt 40 -and $c.B -lt 40) { $red++ } } }; "image=$($b.Width)x$($b.Height)"; "red=$red"'
        Set-Clipboard -Value 'before case 19'; Start-Sleep -Milliseconds 500
        $card = Card 'Red'
        $card.SetFocus(); Start-Sleep -Milliseconds 300
        $mark = @(Traces 'Noto\.Picture').Count
        Send-ToNoto @(0x10) 0x79 900       # Shift+F10: the card's menu
        $saveOffered = $null -ne (Offered 'Save as picture…')
        $item = Offered 'Copy as picture'
        if ($item) { $item.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() } else { Send-ToNoto @() 0x1B 600 }
        $deadline = (Get-Date).AddSeconds(8)
        while ((Get-Date) -lt $deadline -and -not @(Traces 'Noto\.Picture' | Select-Object -Skip $mark | Where-Object { $_ -match 'Noto\.Picture (copied|failed)' }).Count) { Start-Sleep -Milliseconds 200 }
        Start-Sleep -Milliseconds 500
        $copied = @(Invoke-Sta 'get-clipboard-picture' $GetPicture @())
        $status = By-Id 'NoteStatusText'; $said = if ($status -and -not $status.Current.IsOffscreen) { $status.Current.Name } else { '' }
        $since = @(Traces 'Noto\.Picture' | Select-Object -Skip $mark)
        $rendered = @($since | Where-Object { $_ -match 'Noto\.Picture rendered' })
        $size = [string]@($copied | Where-Object { $_ -like 'image=*' })[0]
        $redPixels = [int](@($copied | Where-Object { $_ -match '^red=(\d+)$' } | ForEach-Object { $Matches[1] })[0])
        $copiedSize19 = $size -replace '^image=', ''   # case 20's picture is this size
        Shot 'picture-copied'
        Add-Result $run '19 Copy as picture from the card menu puts the note on the clipboard as a picture, its own picture drawn, and says so' ($saveOffered -and $null -ne $item -and $size -match '^image=[1-9]' -and $redPixels -gt 0 -and $said -eq 'Picture copied.' -and $rendered.Count -eq 1) "save offered=$saveOffered copy offered=$($null -ne $item) clipboard='$($copied -join ' | ')' status='$said' trace='$($since -join ' | ')'"
    }
    finally { if ($null -ne $savedClip) { Set-Clipboard -Value $savedClip } else { Set-Clipboard -Value $null } }

    # 20 - #254 (I4), PR #263: Save as picture… from the card's menu, through Windows' Save dialog
    # The checks first meet two files that must not pass: a white PNG and a text file. If either passes, the case proves nothing.
    $white = Join-Path $run.Root 'control-white.png'; Assert-UnderRun $run $white
    $bmp = New-Object System.Drawing.Bitmap 40, 20
    try { $g = [System.Drawing.Graphics]::FromImage($bmp); try { $g.Clear([System.Drawing.Color]::White) } finally { $g.Dispose() }; $bmp.Save($white, [System.Drawing.Imaging.ImageFormat]::Png) } finally { $bmp.Dispose() }
    $notPng = Join-Path $run.Root 'control-text.png'; Assert-UnderRun $run $notPng; Set-Content $notPng 'not a picture at all'
    $whiteCheck = Inspect-Png $white; $textCheck = Inspect-Png $notPng
    $refusedWhite = $whiteCheck.Signature -and $whiteCheck.Red -eq 0
    $refusedText = -not $textCheck.Signature -and $textCheck.Size -eq 'unreadable'
    $run.Controls.Add([pscustomobject]@{ Label = 'case 20: a white PNG has no red'; Refused = $refusedWhite; Detail = "signature=$($whiteCheck.Signature) red=$($whiteCheck.Red)" })
    $run.Controls.Add([pscustomobject]@{ Label = 'case 20: a text file is no PNG'; Refused = $refusedText; Detail = "signature=$($textCheck.Signature) size=$($textCheck.Size)" })
    if (-not ($refusedWhite -and $refusedText)) { Add-Invalid $run "case 20's picture checks pass a file they must refuse (white: $refusedWhite, text: $refusedText)" }

    $saved20 = Join-Path $run.Root 'saved-picture.png'; Assert-UnderRun $run $saved20
    $card = Card 'Red'
    $card.SetFocus(); Start-Sleep -Milliseconds 300
    $mark = @(Traces 'Noto\.Picture').Count
    Send-ToNoto @(0x10) 0x79 900       # Shift+F10: the card's menu
    $item = Offered 'Save as picture…'
    if ($item) { $item.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() } else { Send-ToNoto @() 0x1B 600 }
    $answered = ''
    if ($item) {
        # The picture is rendered first, then the dialog opens: allow for both.
        $answered = Answer-Dialog $saved20 -Seconds 30 -OwnerHwnd $script:noto.Hwnd -NotoPid $script:noto.Pid -Context { "traces='$(@(Traces 'Noto\.Picture') -join ' | ')'" }
    }
    $deadline = (Get-Date).AddSeconds(15)
    while ((Get-Date) -lt $deadline -and -not @(Traces 'Noto\.Picture' | Select-Object -Skip $mark | Where-Object { $_ -match 'Noto\.Picture (saved|save failed|failed)' }).Count) { Start-Sleep -Milliseconds 200 }
    Start-Sleep -Milliseconds 800
    $since20 = @(Traces 'Noto\.Picture' | Select-Object -Skip $mark)
    $savedTrace = @($since20 | Where-Object { $_ -match 'Noto\.Picture saved bytes=\d+' })
    $tracedBytes = if ($savedTrace.Count -eq 1 -and $savedTrace[0] -match 'saved bytes=(\d+)') { [int]$Matches[1] } else { -1 }
    $exists = Test-Path $saved20
    $png = if ($exists) { Inspect-Png $saved20 } else { [pscustomobject]@{ Length = 0; Signature = $false; Size = 'none'; Red = 0 } }
    $partials = @(Get-ChildItem $run.Root -Filter '*.partial' -Recurse -Force -ErrorAction SilentlyContinue)
    $status = By-Id 'NoteStatusText'; $said = if ($status -and -not $status.Current.IsOffscreen) { $status.Current.Name } else { '' }
    $evidence = Get-WindowEvidence $script:noto
    $stillShown = $evidence.WsVisible -and -not $evidence.Minimized -and $evidence.Cloaked -eq 0
    Shot 'picture-saved'
    $sameSize = [bool]$copiedSize19 -and $png.Size -eq $copiedSize19
    Add-Result $run '20 Save as picture… from the card menu writes a PNG of the note, the size Copy as picture made, its red picture in it, no .partial left, drawer still shown' ($null -ne $item -and [bool]$answered -and $exists -and $png.Signature -and $sameSize -and $png.Red -gt 0 -and $tracedBytes -eq $png.Length -and $partials.Count -eq 0 -and $said -eq 'Saved saved-picture.png.' -and $stillShown) "offered=$($null -ne $item) dialog='$answered' exists=$exists signature=$($png.Signature) size=$($png.Size) (case 19: $copiedSize19) red=$($png.Red) bytes=$($png.Length) traced=$tracedBytes partial=$($partials.Count) status='$said' shown=$stillShown traces='$($since20 -join ' | ')'"

    if (-not (Stop-Noto $script:noto)) { throw 'Noto did not exit cleanly' }

    # An empty note for case 21, written while Noto is stopped, so no earlier case sees it.
    $emptyId = '01J00000000000000000000N6A'
    $null = Sql $script:data "INSERT INTO Notes (Id, FolderId, Content, SortOrder, CreatedAt, UpdatedAt) VALUES (`$n, `$f, '', 99, `$t, `$t)" @{ '$n' = $emptyId; '$f' = $FolderId; '$t' = [DateTimeOffset]::UtcNow.ToString('O') }

    # 13 - the picture pasted and undone in case 9 is no note's: aged a week, the next start sweeps it
    if ($script:pasted) { (Get-Item (Join-Path $folderOfImages $script:pasted)).LastWriteTime = $week }
    $script:noto = Start-Noto $run -Exe $NotoExe -DataRoot $script:data
    $deadline = (Get-Date).AddSeconds(5)
    while ($script:pasted -and (Test-Path (Join-Path $folderOfImages $script:pasted)) -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 200 }
    $gone = $script:pasted -and -not (Test-Path (Join-Path $folderOfImages $script:pasted))
    $stillReferenced = (Test-Path (Attachment $Red)) -and (Test-Path (Attachment $Tall))
    Add-Result $run '13 a picture removed and older than a week is swept at the next start; referenced ones stay' ($gone -and $stillReferenced) "pasted=$($script:pasted) gone=$gone referenced kept=$stillReferenced"

    # 21 - #302: Copy as picture of an empty note is blank: the card's "Empty note" label is not drawn in it
    $savedClip = Get-Clipboard -Raw
    try {
        Bring-Forward
        $folder = (Find-ById 'FolderList').FindFirst($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::ControlTypeProperty, $CT::ListItem))
        $folder.SetFocus(); Start-Sleep -Milliseconds 300
        Send-ToNoto @(0x11) 0x28 1500
        # Every sampled pixel (each 2 px) against the corner's: a blank picture has none that differ.
        $GetBlank = 'Add-Type -AssemblyName System.Drawing; $i = Get-Clipboard -Format Image; if (-not $i) { "image=none"; return }; $b = New-Object System.Drawing.Bitmap $i; $k = $b.GetPixel(0, 0); $d = 0; for ($y = 0; $y -lt $b.Height; $y += 2) { for ($x = 0; $x -lt $b.Width; $x += 2) { $c = $b.GetPixel($x, $y); if ([Math]::Abs($c.R - $k.R) + [Math]::Abs($c.G - $k.G) + [Math]::Abs($c.B - $k.B) -gt 24) { $d++ } } }; "image=$($b.Width)x$($b.Height)"; "differing=$d"'
        Set-Clipboard -Value 'before case 21'; Start-Sleep -Milliseconds 500
        $card = Card 'Empty note'
        $card.SetFocus(); Start-Sleep -Milliseconds 300
        $mark = @(Traces 'Noto\.Picture').Count
        Send-ToNoto @(0x10) 0x79 900       # Shift+F10: the card's menu
        $item = Offered 'Copy as picture'
        if ($item) { $item.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() } else { Send-ToNoto @() 0x1B 600 }
        $deadline = (Get-Date).AddSeconds(8)
        while ((Get-Date) -lt $deadline -and -not @(Traces 'Noto\.Picture' | Select-Object -Skip $mark | Where-Object { $_ -match 'Noto\.Picture (copied|failed)' }).Count) { Start-Sleep -Milliseconds 200 }
        Start-Sleep -Milliseconds 500
        $blank = @(Invoke-Sta 'get-clipboard-blank' $GetBlank @())
        $since = @(Traces 'Noto\.Picture' | Select-Object -Skip $mark)
        $size = [string]@($blank | Where-Object { $_ -like 'image=*' })[0]
        $differing = [int](@($blank | Where-Object { $_ -match '^differing=(\d+)$' } | ForEach-Object { $Matches[1] })[0])
        Shot 'picture-copied-empty'
        Add-Result $run '21 Copy as picture of an empty note puts a blank picture on the clipboard: no pixel unlike the corner, so no "Empty note" label' ($null -ne $item -and $size -match '^image=[1-9]' -and $differing -eq 0) "copy offered=$($null -ne $item) clipboard='$($blank -join ' | ')' trace='$($since -join ' | ')'"
    }
    finally { if ($null -ne $savedClip) { Set-Clipboard -Value $savedClip } else { Set-Clipboard -Value $null } }

    if (-not (Stop-Noto $script:noto)) { throw 'Noto did not exit cleanly' }
}) }
finally {
    $script:log.Dispose()
    Set-Content (Join-Path $run.Root 'trace.txt') ($script:log.All())
}
