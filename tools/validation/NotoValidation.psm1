#Requires -Version 7.4
# Noto runtime-validation harness: foreground-correct, isolated, self-cleaning.
# See README.md for why each rule exists. Nothing here touches a real Noto data root.

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

if (-not ('NotoVal.Win32' -as [type])) {
    Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace NotoVal
{
    public static class Win32
    {
        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] public struct GUITHREADINFO { public int cbSize; public uint flags; public IntPtr hwndActive, hwndFocus, hwndCapture, hwndMenuOwner, hwndMoveSize, hwndCaret; public RECT rcCaret; }
        [StructLayout(LayoutKind.Explicit, Size = 40)]
        public struct INPUT { [FieldOffset(0)] public uint type; [FieldOffset(8)] public ushort wVk; [FieldOffset(10)] public ushort wScan; [FieldOffset(12)] public uint dwFlags; [FieldOffset(16)] public uint time; [FieldOffset(24)] public IntPtr extra; }
        [StructLayout(LayoutKind.Sequential)] public struct MONITORINFO { public int cbSize; public RECT rcMonitor, rcWork; public uint dwFlags; }
        public delegate bool EnumProc(IntPtr h, IntPtr l);

        [DllImport("user32.dll")] public static extern IntPtr MonitorFromWindow(IntPtr h, uint flags);
        [DllImport("user32.dll")] public static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFO mi);
        [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int index);

        [DllImport("user32.dll")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr c);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] public static extern bool GetGUIThreadInfo(uint tid, ref GUITHREADINFO g);
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr h, uint flags);
        [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(POINT p);
        [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] public static extern uint SendInput(uint n, INPUT[] inputs, int size);
        [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, IntPtr extra);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "FindWindowW")] static extern IntPtr FindFirstWindow(string cls, string title);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "FindWindowExW")] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
        [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
        [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr h);
        // The taskbar is the shell's own: another application can own a window of the same class (a taskbar replacement
        // does, to see the tray's messages) and be found first, so Shell_TrayWnd is the one of the shell window's process.
        public static IntPtr FindWindow(string cls, string title)
        {
            if (cls != "Shell_TrayWnd") return FindFirstWindow(cls, title);
            uint shell; GetWindowThreadProcessId(GetShellWindow(), out shell);
            for (IntPtr h = FindWindowEx(IntPtr.Zero, IntPtr.Zero, cls, title); h != IntPtr.Zero; h = FindWindowEx(IntPtr.Zero, h, cls, title))
            {
                uint owner; GetWindowThreadProcessId(h, out owner);
                if (owner == shell && shell != 0) return h;
            }
            return IntPtr.Zero;
        }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc p, IntPtr l);
        [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll", SetLastError = true)] public static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int attr, out RECT r, int size);
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int v, int size);
        public delegate bool MonitorEnumProc(IntPtr m, IntPtr dc, ref RECT r, IntPtr l);
        [DllImport("user32.dll")] public static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonitorEnumProc p, IntPtr l);
        [DllImport("shcore.dll")] public static extern int GetDpiForMonitor(IntPtr m, int type, out uint x, out uint y);

        // Each attached display as { left, top, right, bottom, effective DPI (96 = 100%), 1 if primary }. Read-only.
        public static int[][] Monitors()
        {
            var list = new List<int[]>();
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr m, IntPtr dc, ref RECT r, IntPtr l) =>
            {
                var mi = new MONITORINFO(); mi.cbSize = Marshal.SizeOf(typeof(MONITORINFO)); GetMonitorInfo(m, ref mi);
                uint dx = 96, dy = 96;
                try { if (GetDpiForMonitor(m, 0, out dx, out dy) != 0) dx = 96; } catch { dx = 96; }
                list.Add(new int[] { r.Left, r.Top, r.Right, r.Bottom, (int)dx, (mi.dwFlags & 1) != 0 ? 1 : 0 });
                return true;
            }, IntPtr.Zero);
            return list.ToArray();
        }

        public static string Text(IntPtr h) { var sb = new StringBuilder(256); GetWindowText(h, sb, 256); return sb.ToString(); }
        public static IntPtr[] TopWindows(uint pid)
        {
            var list = new List<IntPtr>();
            EnumWindows((h, l) => { uint p; GetWindowThreadProcessId(h, out p); if (p == pid) list.Add(h); return true; }, IntPtr.Zero);
            return list.ToArray();
        }
        public static void Keys(INPUT[] inputs) { SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(INPUT))); }
        // The dedicated navigation keys (Page Up/Down, End, Home, the arrows, Insert, Delete) are extended keys, as a real
        // keyboard sends them. Without the flag Windows takes them for the numeric keypad's, and with NumLock on it
        // releases Shift around them: Shift+Left moved without selecting, Ctrl+Alt+Shift+Left arrived as Ctrl+Alt+Left
        // (measured, 2026-11-04).
        public static INPUT Vk(ushort vk, bool up) { var i = new INPUT(); i.type = 1; i.wVk = vk; i.dwFlags = (up ? 2u : 0u) | (((vk >= 0x21 && vk <= 0x28) || vk == 0x2D || vk == 0x2E) ? 1u : 0u); return i; }
        public static INPUT Uni(char c, bool up) { var i = new INPUT(); i.type = 1; i.wScan = c; i.dwFlags = 4u | (up ? 2u : 0u); return i; }
    }

    // Launching through the running shell: the desktop view's IShellFolderViewDual.Application.ShellExecute
    // runs inside explorer, so the new process is explorer's child, not this harness's.
    public static class ShellLaunch
    {
        [ComImport, Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39")] class ShellWindowsClass { }
        [ComImport, Guid("85CB6900-4D95-11CF-960C-0080C7F4EE85"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
        interface IShellWindows
        {
            int Count { get; }
            [return: MarshalAs(UnmanagedType.IDispatch)] object Item(object index);
            [return: MarshalAs(UnmanagedType.IUnknown)] object _NewEnum();
            void Register([MarshalAs(UnmanagedType.IDispatch)] object pid, int hwnd, int swClass, out int cookie);
            void RegisterPending(int threadId, ref object loc, ref object locRoot, int swClass, out int cookie);
            void Revoke(int cookie);
            void OnNavigate(int cookie, ref object loc);
            void OnActivated(int cookie, bool active);
            [return: MarshalAs(UnmanagedType.IDispatch)] object FindWindowSW(ref object loc, ref object locRoot, int swClass, out int hwnd, int options);
        }
        [ComImport, Guid("6D5140C1-7436-11CE-8034-00AA006009FA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IServiceProvider { [return: MarshalAs(UnmanagedType.IUnknown)] object QueryService(ref Guid service, ref Guid riid); }
        [ComImport, Guid("000214E2-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellBrowser
        {
            void GetWindow(); void ContextSensitiveHelp(); void InsertMenusSB(); void SetMenuSB(); void RemoveMenusSB();
            void SetStatusTextSB(); void EnableModelessSB(); void TranslateAcceleratorSB(); void BrowseObject();
            void GetViewStateStream(); void GetControlWindow(); void SendControlMsg();
            [return: MarshalAs(UnmanagedType.Interface)] IShellView QueryActiveShellView();
        }
        [ComImport, Guid("000214E3-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IShellView
        {
            void GetWindow(); void ContextSensitiveHelp(); void TranslateAccelerator(); void EnableModeless(); void UIActivate();
            void Refresh(); void CreateViewWindow(); void DestroyViewWindow(); void GetCurrentInfo(); void AddPropertySheetPages();
            void SaveViewState(); void SelectItem();
            [return: MarshalAs(UnmanagedType.IDispatch)] object GetItemObject(uint item, ref Guid riid);
        }
        public static object DesktopViewDispatch()
        {
            var sw = (IShellWindows)new ShellWindowsClass();
            object loc = 0; object root = Type.Missing; int hwnd;
            object disp = sw.FindWindowSW(ref loc, ref root, 8, out hwnd, 1);
            var sp = (IServiceProvider)disp;
            Guid sid = new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837");
            Guid iid = typeof(IShellBrowser).GUID;
            var browser = (IShellBrowser)sp.QueryService(ref sid, ref iid);
            Guid idisp = new Guid("00020400-0000-0000-C000-000000000046");
            return browser.QueryActiveShellView().GetItemObject(0, ref idisp);
        }
    }
}
'@
}
[void][NotoVal.Win32]::SetThreadDpiAwarenessContext([IntPtr](-4))

$script:Helpers = Join-Path $PSScriptRoot 'helpers'
$script:VdKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\VirtualDesktops'
$script:Base = Join-Path ([IO.Path]::GetTempPath()) 'noto-validation'
$VK = @{ CTRL = 0x11; ALT = 0x12; SHIFT = 0x10; LWIN = 0x5B; SPACE = 0x20; D = 0x44; LEFT = 0x25; RIGHT = 0x27; F4 = 0x73 }

# ------------------------------------------------------------------ run context

if (-not ('NotoVal.DialogList' -as [type])) {
    Add-Type -Namespace NotoVal -Name DialogList -MemberDefinition '[DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);'
}

function Get-NotoProductVersion {
    param([string] $Exe)
    if (-not $Exe) { return $null }
    try { (Get-Item -LiteralPath $Exe -ErrorAction Stop).VersionInfo.ProductVersion } catch { $null }
}

function Get-MachineInfo {
    <#
      What a run ran on, for results.json: the displays (count, bounds, DPI), the Windows build and the Noto exe's
      product version. Read-only, and never fails a run: a part that cannot be read is left empty.
    #>
    param([string] $NotoExe)
    $displays = try { @([NotoVal.Win32]::Monitors() | ForEach-Object { [pscustomobject]@{ Left = $_[0]; Top = $_[1]; Width = $_[2] - $_[0]; Height = $_[3] - $_[1]; Dpi = $_[4]; ScalePercent = [int][math]::Round($_[4] * 100 / 96); Primary = [bool]$_[5] } }) } catch { @() }
    $build = try {
        $v = [Environment]::OSVersion.Version
        $cv = Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion' -ErrorAction Stop
        "$($v.Major).$($v.Minor).$($v.Build).$($cv.UBR)"
    } catch { [Environment]::OSVersion.VersionString }
    [pscustomobject]@{ DisplayCount = $displays.Count; Displays = $displays; WindowsBuild = $build; NotoExe = $NotoExe; NotoVersion = (Get-NotoProductVersion $NotoExe) }
}

function New-ValidationRun {
    <# -NotoExe records the exe's product version in results.json from the start; without it Start-Noto records it on its first call. #>
    param([Parameter(Mandatory)] [string] $Name, [string] $NotoExe)
    $id = '{0}-{1:yyyyMMdd-HHmmss}-{2}' -f $Name, (Get-Date), ([guid]::NewGuid().ToString('N').Substring(0, 6))
    $root = Join-Path $script:Base $id
    New-Item -ItemType Directory $root -Force | Out-Null
    [pscustomobject]@{ Id = $id; Root = $root; Started = [System.Collections.Generic.List[object]]::new(); Seen = [System.Collections.Generic.HashSet[int]]::new(); Results = [System.Collections.Generic.List[object]]::new(); Invalid = [System.Collections.Generic.List[string]]::new(); Controls = [System.Collections.Generic.List[object]]::new(); Desktop = $null; Machine = (Get-MachineInfo $NotoExe) }
}

function Assert-UnderRun {
    param($Run, [string] $Path)
    $full = [IO.Path]::GetFullPath($Path)
    if (-not $full.StartsWith($Run.Root + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) {
        throw "refusing to touch '$full': outside this run's isolated root $($Run.Root)"
    }
}

function Add-Result {
    param($Run, [string] $Case, [bool] $Pass, [string] $Detail, $Evidence = $null)
    $Run.Results.Add([pscustomobject]@{ Case = $Case; Pass = $Pass; Detail = $Detail; Evidence = $Evidence })
    Write-Host ('  [{0}] {1,-62} {2}' -f ($(if ($Pass) { 'PASS' } else { 'FAIL' })), $Case, $Detail)
}

function Add-Invalid {
    <# A precondition of the method itself failed: the run proves nothing, whatever its checks say. #>
    param($Run, [string] $Why)
    $Run.Invalid.Add($Why)
    Write-Host "  [INVALID] $Why"
}

function Complete-ValidationRun {
    <# Writes results.json under the run root, prints the verdict and returns the exit code: 0 pass, 1 fail, 2 invalid. #>
    param($Run, [string] $Title)
    $failed = @($Run.Results | Where-Object { -not $_.Pass })
    $verdict = if ($Run.Invalid.Count) { 'INVALID' } elseif ($failed.Count) { "$($failed.Count) FAILED" } else { 'ALL PASS' }
    $machine = if ($Run.PSObject.Properties['Machine']) { $Run.Machine } else { $null }
    [pscustomobject]@{ Run = $Run.Id; Title = $Title; Machine = $machine; Verdict = $verdict; Invalid = @($Run.Invalid); Controls = @($Run.Controls); Results = @($Run.Results) } |
        ConvertTo-Json -Depth 6 | Set-Content (Join-Path $Run.Root 'results.json')
    Write-Host "=== $Title"
    $refused = @($Run.Controls | Where-Object Refused).Count
    Write-Host "  $($Run.Results.Count) checks, $($failed.Count) failed, $($Run.Invalid.Count) invalid; negative controls refused $refused/$($Run.Controls.Count) -> $verdict"
    Write-Host "  evidence: $(Join-Path $Run.Root 'results.json')"
    if ($Run.Invalid.Count) { 2 } elseif ($failed.Count) { 1 } else { 0 }
}

function Get-ValidationSummary {
    <#
      A run's results.json as one object: Run, Title, Verdict, Checks, Failed, Invalid, ControlsRefused, ControlsTotal,
      Machine, Evidence (the file) and FailureLines (a Markdown bullet for each failed check and invalid reason).
      With -Markdown, a Markdown table instead (a header once, then a row for each path piped in). -Path may also be a
      run root holding results.json. Returns $null for a path with no readable results.json.
    #>
    [CmdletBinding()]
    param([Parameter(Mandatory, ValueFromPipeline)] [string] $Path, [switch] $Markdown)
    begin { $first = $true }
    process {
        $file = if (Test-Path -LiteralPath $Path -PathType Container) { Join-Path $Path 'results.json' } else { $Path }
        $j = try { Get-Content -LiteralPath $file -Raw -ErrorAction Stop | ConvertFrom-Json } catch { $null }
        if (-not $j) { return }
        $prop = { param($o, $n) if ($o -and $o.PSObject.Properties[$n]) { $o.$n } }
        $results = @(& $prop $j 'Results')
        $controls = @(& $prop $j 'Controls')
        $invalid = @(& $prop $j 'Invalid')
        $failed = @($results | Where-Object { -not $_.Pass })
        $cut = { param($t) $t = "$t" -replace '\s+', ' '; if ($t.Length -gt 200) { $t.Substring(0, 200) + '...' } else { $t } }
        $summary = [pscustomobject]@{
            Run = & $prop $j 'Run'; Title = & $prop $j 'Title'; Verdict = & $prop $j 'Verdict'
            Checks = $results.Count; Failed = $failed.Count; Invalid = $invalid.Count
            ControlsRefused = @($controls | Where-Object Refused).Count; ControlsTotal = $controls.Count
            Machine = & $prop $j 'Machine'; Evidence = $file
            FailureLines = @(@($invalid | ForEach-Object { '- INVALID: ' + (& $cut $_) }) + @($failed | ForEach-Object { '- FAIL `' + $_.Case + '`: ' + (& $cut $_.Detail) }))
        }
        if (-not $Markdown) { return $summary }
        if ($first) { '| Run | Verdict | Checks | Failed | Invalid | Controls refused | Evidence |'; '|---|---|---:|---:|---:|---:|---|'; $first = $false }
        '| {0} | {1} | {2} | {3} | {4} | {5}/{6} | {7} |' -f $summary.Run, $summary.Verdict, $summary.Checks, $summary.Failed, $summary.Invalid, $summary.ControlsRefused, $summary.ControlsTotal, ($file -replace '\|', '\|')
    }
}

# ------------------------------------------------------------------ processes

# A started process is identified by pid AND start time, so a pid Windows has since reused for an unrelated
# process is never mistaken for one of ours, and never stopped.
function Add-Started {
    param($Run, [int] $ProcessId, [Nullable[long]] $StartTicks)
    $Run.Started.Add([pscustomobject]@{ Pid = $ProcessId; Start = $StartTicks })
}

function Test-StartedAlive {
    param($Entry)
    $p = Get-Process -Id $Entry.Pid -ErrorAction SilentlyContinue
    if (-not $p -or $null -eq $Entry.Start) { return $false }
    try { $p.StartTime.ToUniversalTime().Ticks -eq $Entry.Start } catch { $false }
}

function Get-ShellPid {
    $tray = [NotoVal.Win32]::FindWindow('Shell_TrayWnd', [NullString]::Value)
    $p = 0; [void][NotoVal.Win32]::GetWindowThreadProcessId($tray, [ref]$p); [int]$p
}

function Set-ShellForeground {
    <#
      The shell put in front by a real click, for a desktop that cannot be clicked: another application may cover it with
      a layer of its own, and take over folder windows too (a desktop and file manager replacement does both). The
      shell's own Run dialog is opened and an empty part of it clicked: it belongs to the shell's process, so what the
      shell launches next may take the foreground, as from the desktop. Nothing is typed into it. Refused unless the
      point is that dialog. Closed by Stop-RunProcesses, never confirmed.
    #>
    param([Parameter(Mandatory)] $Run)
    $h = Get-ShellRunDialog
    if ($h -and $Run.PSObject.Properties['ShellDialog'] -and $h -eq $Run.ShellDialog) {
        # The run's own, from before: it may be on another virtual desktop, so it is opened again on this one.
        [void][NotoVal.Win32]::PostMessage($h, 0x0010, [IntPtr]::Zero, [IntPtr]::Zero)
        $deadline = (Get-Date).AddSeconds(3); while ((Get-ShellRunDialog) -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 100 }
        $h = Get-ShellRunDialog
    }
    if (-not $h) {
        [NotoVal.ShellLaunch]::DesktopViewDispatch().Application.FileRun()
        $deadline = (Get-Date).AddSeconds(8)
        while (-not $h -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 200; $h = Get-ShellRunDialog }
        if (-not $h) { throw 'could not make the shell the foreground: its Run dialog did not open' }
        $Run | Add-Member -NotePropertyName ShellDialog -NotePropertyValue $h -Force
        Start-Sleep -Milliseconds 400
    }
    [void][NotoVal.Win32]::SetWindowPos($h, [IntPtr](-1), 0, 0, 0, 0, 0x13); [void][NotoVal.Win32]::SetWindowPos($h, [IntPtr](-2), 0, 0, 0, 0, 0x13)
    $r = New-Object NotoVal.Win32+RECT; [void][NotoVal.Win32]::GetWindowRect($h, [ref]$r)
    $pt = New-Object NotoVal.Win32+POINT; $pt.X = $r.Left + 24; $pt.Y = $r.Bottom - 24   # left of the buttons
    if ([NotoVal.Win32]::GetAncestor([NotoVal.Win32]::WindowFromPoint($pt), 2) -ne $h) { throw "could not make the shell the foreground: its dialog is covered at ($($pt.X),$($pt.Y))" }
    [void][NotoVal.Win32]::SetCursorPos($pt.X, $pt.Y); Start-Sleep -Milliseconds 150
    [NotoVal.Win32]::mouse_event(2, 0, 0, 0, [IntPtr]::Zero); [NotoVal.Win32]::mouse_event(4, 0, 0, 0, [IntPtr]::Zero)
    Start-Sleep -Milliseconds 400
    if ([NotoVal.Win32]::GetForegroundWindow() -ne $h) { throw 'could not make the shell the foreground with a click on its own dialog' }
}

function Get-ShellRunDialog {
    <# The shell's visible Run dialog, or nothing: a dialog of the shell's process titled as FileRun titles it. #>
    [NotoVal.Win32]::TopWindows([uint32](Get-ShellPid)) | Where-Object { [NotoVal.Win32]::IsWindowVisible($_) -and [NotoVal.Win32]::Text($_) -eq 'Run' } | Select-Object -First 1
}
function Test-NewProcess {
    <#
      Whether a process is one this run has not seen: a pid the run has seen counts only for a process that started
      before $Since, the moment the launch or wait began. Windows reuses an exited process's pid, so a pid alone
      cannot say a process is the one seen before. (helpers/single-instance.cs IsNew is the same rule.)
    #>
    param([Parameter(Mandatory)] [System.Collections.Generic.HashSet[int]] $Seen, [Parameter(Mandatory)] [int] $ProcessId, [Nullable[datetime]] $StartTime, [Parameter(Mandatory)] [datetime] $Since)
    (-not $Seen.Contains($ProcessId)) -or ($null -ne $StartTime -and $StartTime -ge $Since)
}

function Start-ViaShell {
    <# Starts a process from inside the running shell and returns it once seen. The marker must be unique to this start. #>
    param($Run, [Parameter(Mandatory)] [string] $File, [string] $Arguments = '', [Parameter(Mandatory)] [string] $Marker, [int] $Show = 1, [int] $TimeoutSeconds = 30)
    $view = [NotoVal.ShellLaunch]::DesktopViewDispatch()
    $since = Get-Date
    $view.Application.ShellExecute($File, $Arguments, $Run.Root, 'open', $Show)
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        $p = Get-CimInstance Win32_Process | Where-Object { $_.CommandLine -and $_.CommandLine.Contains($Marker) -and (Test-NewProcess $Run.Seen ([int]$_.ProcessId) $_.CreationDate $since) } | Select-Object -First 1
        if ($p) {
            $shell = Get-ShellPid
            if ([int]$p.ParentProcessId -ne $shell) { Stop-Process -Id $p.ProcessId -Force; throw "process $($p.ProcessId) was not started by the shell (parent $($p.ParentProcessId), shell $shell)" }
            $start = try { (Get-Process -Id $p.ProcessId -ErrorAction Stop).StartTime.ToUniversalTime().Ticks } catch { $null }
            [void]$Run.Seen.Add([int]$p.ProcessId); Add-Started $Run ([int]$p.ProcessId) $start
            return [pscustomobject]@{ Pid = [int]$p.ProcessId; Parent = [int]$p.ParentProcessId }
        }
        Start-Sleep -Milliseconds 250
    }
    throw "no process with marker '$Marker' appeared within ${TimeoutSeconds}s"
}

function Start-ShortLived {
    <#
      A helper that may finish before it can be seen in the process list. It writes "pid=<n> parent=<n> start=<ticks>" as its
      first line and its result after; the parent is checked against the shell here. Returns the result lines.
    #>
    param($Run, [Parameter(Mandatory)] [string] $Script, [Parameter(Mandatory)] [string] $Out, [string] $Arguments = '')
    $view = [NotoVal.ShellLaunch]::DesktopViewDispatch()
    $view.Application.ShellExecute('pwsh.exe', "-NoProfile -WindowStyle Hidden -File `"$(Join-Path $script:Helpers $Script)`" -Out `"$Out`" $Arguments", $Run.Root, 'open', 0)
    $deadline = (Get-Date).AddSeconds(30)
    while ((Get-Date) -lt $deadline -and -not ((Get-Content $Out -ErrorAction SilentlyContinue) -match '^done$')) { Start-Sleep -Milliseconds 200 }
    $lines = @(Get-Content $Out -ErrorAction SilentlyContinue)
    if (-not ($lines -match '^done$')) { throw "helper $Script did not finish within 30s" }
    if ($lines[0] -notmatch '^pid=(\d+) parent=(\d+) start=(\d+)$') { throw "helper $Script did not report its pid" }
    $procId = [int]$Matches[1]; $parent = [int]$Matches[2]; $start = [long]$Matches[3]
    if ($parent -ne (Get-ShellPid)) { throw "helper $Script pid $procId was not started by the shell (parent $parent)" }
    # Identified by pid AND start time: over a long run Windows reuses an exited helper's pid for a later one.
    if (@($Run.Started | Where-Object { $_.Pid -eq $procId -and $_.Start -eq $start }).Count) { throw "helper $Script reported a process already seen in this run: $procId" }
    [void]$Run.Seen.Add($procId); Add-Started $Run $procId $start
    @($lines[1..($lines.Count - 2)])
}

function Start-Noto {
    <#
      Starts Noto on an isolated data root and waits for its window. A data root with no database is a new workspace,
      which opens with the welcome (ADR-021): it is skipped here, by its own Skip button through UI Automation (no keys).
      Skipping it makes the workspace's first folder (#415), so Noto is then closed, that folder and its place in the
      history are taken out of the database, and Noto is started again: a run starts on an empty folder list, and seeds its
      own. -KeepWelcome does none of this (Invoke-Welcome.ps1). A new workspace that does not open with the welcome is a
      failure of the rule, and stops the run.
    #>
    param($Run, [Parameter(Mandatory)] [string] $Exe, [Parameter(Mandatory)] [string] $DataRoot, [switch] $KeepWelcome)
    Assert-UnderRun $Run $DataRoot
    if ($Run.PSObject.Properties['Machine'] -and -not $Run.Machine.NotoVersion) { $Run.Machine.NotoExe = $Exe; $Run.Machine.NotoVersion = Get-NotoProductVersion $Exe }
    $fresh = -not (Test-Path (Join-Path $DataRoot 'noto.db'))
    $p = Start-ViaShell $Run -File $Exe -Arguments "--data-root=`"$DataRoot`"" -Marker "--data-root=`"$DataRoot`""
    $deadline = (Get-Date).AddSeconds(30); $h = [IntPtr]::Zero
    while ((Get-Date) -lt $deadline -and $h -eq [IntPtr]::Zero) {
        Start-Sleep -Milliseconds 250
        $h = [NotoVal.Win32]::TopWindows([uint32]$p.Pid) | Where-Object { [NotoVal.Win32]::Text($_) -eq 'Noto' -and [NotoVal.Win32]::IsWindowVisible($_) } | Select-Object -First 1
        if (-not $h) { $h = [IntPtr]::Zero }
        if (-not (Get-Process -Id $p.Pid -ErrorAction SilentlyContinue)) { throw "Noto $($p.Pid) exited during start-up" }
    }
    if ($h -eq [IntPtr]::Zero) { throw "Noto $($p.Pid) showed no window" }
    Start-Sleep -Seconds 2   # docking completes after the first frame
    $noto = [pscustomobject]@{ Pid = $p.Pid; Hwnd = $h; Parent = $p.Parent; DataRoot = $DataRoot }
    if (-not $fresh -or $KeepWelcome) { return $noto }
    Skip-NotoWelcome $h
    if (-not (Stop-Noto $noto)) { throw 'the start that skipped the welcome did not exit cleanly' }
    $null = Invoke-NotoSql $Run -Exe $Exe -DataRoot $DataRoot -Sql "DELETE FROM Folders; DELETE FROM Settings WHERE Key = 'workspace.recent-folders'"
    Start-Noto $Run -Exe $Exe -DataRoot $DataRoot
}

function Skip-NotoWelcome {
    <# Presses the welcome's Skip through UI Automation and waits until the welcome is gone. #>
    param([Parameter(Mandatory)] [IntPtr] $Hwnd)
    Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
    $AE = [System.Windows.Automation.AutomationElement]
    $byId = { param($id) $AE::FromHandle($Hwnd).FindFirst([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::AutomationIdProperty, $id)) }
    $deadline = (Get-Date).AddSeconds(15); $skip = $null
    while ((Get-Date) -lt $deadline -and -not $skip) { $skip = & $byId 'WelcomeSkipButton'; if (-not $skip) { Start-Sleep -Milliseconds 200 } }
    if (-not $skip) { throw 'a new workspace did not open with its welcome (ADR-021)' }
    $skip.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
    $deadline = (Get-Date).AddSeconds(10)
    while ((Get-Date) -lt $deadline -and (& $byId 'WelcomeRoot')) { Start-Sleep -Milliseconds 200 }
    if (& $byId 'WelcomeRoot') { throw 'the welcome did not close when skipped' }
    Start-Sleep -Milliseconds 500   # focus returns to the folder list on the next dispatcher pass
}

function Stop-Noto {
    <# WM_CLOSE works whether the window is visible or minimized. Returns $true for a clean exit. #>
    param($Noto)
    $proc = Get-Process -Id $Noto.Pid -ErrorAction SilentlyContinue
    if (-not $proc) { return $true }
    [void][NotoVal.Win32]::PostMessage($Noto.Hwnd, 0x0010, [IntPtr]::Zero, [IntPtr]::Zero)
    if ($proc.WaitForExit(10000)) { return $true }
    Stop-Process -Id $Noto.Pid -Force; return $false
}

function Stop-RunProcesses {
    <# Stops every process this run started that is still the same process, then reports whether none is left. #>
    param($Run)
    if ($Run.PSObject.Properties['ShellDialog'] -and (Get-ShellRunDialog) -eq $Run.ShellDialog) { [void][NotoVal.Win32]::PostMessage($Run.ShellDialog, 0x0010, [IntPtr]::Zero, [IntPtr]::Zero) }   # Set-ShellForeground's
    foreach ($entry in $Run.Started) { if (Test-StartedAlive $entry) { Stop-Process -Id $entry.Pid -Force -ErrorAction SilentlyContinue } }
    Start-Sleep -Milliseconds 500
    @($Run.Started | Where-Object { Test-StartedAlive $_ }).Count -eq 0
}

# ------------------------------------------------------------------ settings in an isolated database

function Initialize-NotoSqlite {
    param([Parameter(Mandatory)] [string] $Exe)
    if ('Microsoft.Data.Sqlite.SqliteConnection' -as [type]) { return }
    $dir = Split-Path $Exe
    foreach ($a in 'SQLitePCLRaw.core.dll', 'SQLitePCLRaw.provider.e_sqlite3.dll', 'SQLitePCLRaw.batteries_v2.dll', 'Microsoft.Data.Sqlite.dll') { Add-Type -Path (Join-Path $dir $a) }
    $env:PATH = "$dir;$env:PATH"   # e_sqlite3.dll
    [SQLitePCL.Batteries_V2]::Init()
}

function Set-NotoSetting {
    param($Run, [Parameter(Mandatory)] [string] $Exe, [Parameter(Mandatory)] [string] $DataRoot, [Parameter(Mandatory)] [string] $Key, [Parameter(Mandatory)] [string] $Value)
    $db = Join-Path $DataRoot 'noto.db'; Assert-UnderRun $Run $db
    if (-not (Test-Path $db)) { throw "no database at ${db}: start and close Noto on this root first" }
    Initialize-NotoSqlite $Exe
    $c = [Microsoft.Data.Sqlite.SqliteConnection]::new("Data Source=$db"); $c.Open()
    try { $cmd = $c.CreateCommand(); $cmd.CommandText = 'INSERT INTO Settings (Key, Value) VALUES ($k, $v) ON CONFLICT (Key) DO UPDATE SET Value = excluded.Value'; [void]$cmd.Parameters.AddWithValue('$k', $Key); [void]$cmd.Parameters.AddWithValue('$v', $Value); [void]$cmd.ExecuteNonQuery() }
    finally { $c.Close(); [Microsoft.Data.Sqlite.SqliteConnection]::ClearAllPools() }
}

function Get-NotoSettings {
    param($Run, [Parameter(Mandatory)] [string] $Exe, [Parameter(Mandatory)] [string] $DataRoot)
    $db = Join-Path $DataRoot 'noto.db'; Assert-UnderRun $Run $db
    if (-not (Test-Path $db)) { return '{}' }
    Initialize-NotoSqlite $Exe
    $c = [Microsoft.Data.Sqlite.SqliteConnection]::new("Data Source=$db;Mode=ReadOnly"); $c.Open()
    try { $cmd = $c.CreateCommand(); $cmd.CommandText = 'SELECT Key, Value FROM Settings ORDER BY Key'; $r = $cmd.ExecuteReader(); $m = [ordered]@{}; while ($r.Read()) { $m[$r.GetString(0)] = $r.GetString(1) }; ($m | ConvertTo-Json -Compress) }
    finally { $c.Close(); [Microsoft.Data.Sqlite.SqliteConnection]::ClearAllPools() }
}

function Invoke-NotoSql {
    <# Runs one statement against this run's isolated database and returns the rows affected. Noto must not be mid-write. #>
    param($Run, [Parameter(Mandatory)] [string] $Exe, [Parameter(Mandatory)] [string] $DataRoot, [Parameter(Mandatory)] [string] $Sql, [hashtable] $Parameters = @{})
    $db = Join-Path $DataRoot 'noto.db'; Assert-UnderRun $Run $db
    if (-not (Test-Path $db)) { throw "no database at ${db}: start and close Noto on this root first" }
    Initialize-NotoSqlite $Exe
    $c = [Microsoft.Data.Sqlite.SqliteConnection]::new("Data Source=$db"); $c.Open()
    try { $cmd = $c.CreateCommand(); $cmd.CommandText = $Sql; foreach ($k in $Parameters.Keys) { [void]$cmd.Parameters.AddWithValue($k, $Parameters[$k]) }; $cmd.ExecuteNonQuery() }
    finally { $c.Close(); [Microsoft.Data.Sqlite.SqliteConnection]::ClearAllPools() }
}

function Get-NotoScalar {
    <# Reads one value from this run's isolated database, read-only. #>
    param($Run, [Parameter(Mandatory)] [string] $Exe, [Parameter(Mandatory)] [string] $DataRoot, [Parameter(Mandatory)] [string] $Sql, [hashtable] $Parameters = @{})
    $db = Join-Path $DataRoot 'noto.db'; Assert-UnderRun $Run $db
    Initialize-NotoSqlite $Exe
    $c = [Microsoft.Data.Sqlite.SqliteConnection]::new("Data Source=$db;Mode=ReadOnly"); $c.Open()
    try { $cmd = $c.CreateCommand(); $cmd.CommandText = $Sql; foreach ($k in $Parameters.Keys) { [void]$cmd.Parameters.AddWithValue($k, $Parameters[$k]) }; $cmd.ExecuteScalar() }
    finally { $c.Close(); [Microsoft.Data.Sqlite.SqliteConnection]::ClearAllPools() }
}

# ------------------------------------------------------------------ rows

function Get-RowTitle {
    <# A folder row's or note card's title, from its UI Automation name: the name is the title, then its state when it
       has one ("Work, Pinned", "Weekly sync, Folded, 3 lines hidden, Blue, Code"; #201, ADR-016 §8). The words are
       Noto.Core's RowState ones and NotePalette's colours. Only trailing state words are cut, so a title with a comma
       survives; a title that itself ends in ", Pinned" (or another state word) would not, so test data avoids that. #>
    param([AllowNull()] [AllowEmptyString()] [string] $Name)
    if (-not $Name) { return $Name }
    $Name -creplace '(, (Pinned|Folded|\d+ lines? hidden|Yellow|Green|Blue|Purple|Pink|Grey|Code|Plain text))+$', ''
}

# ------------------------------------------------------------------ evidence

function Get-WindowEvidence {
    param([Parameter(Mandatory)] $Noto)
    $h = $Noto.Hwnd
    $r = New-Object NotoVal.Win32+RECT; [void][NotoVal.Win32]::GetWindowRect($h, [ref]$r)
    $f = New-Object NotoVal.Win32+RECT; [void][NotoVal.Win32]::DwmGetWindowAttribute($h, 9, [ref]$f, 16)
    $cloak = 0; [void][NotoVal.Win32]::DwmGetWindowAttribute($h, 14, [ref]$cloak, 4)
    $fg = [NotoVal.Win32]::GetForegroundWindow(); $fgPid = 0; $tid = [NotoVal.Win32]::GetWindowThreadProcessId($fg, [ref]$fgPid)
    $g = New-Object NotoVal.Win32+GUITHREADINFO; $g.cbSize = [Runtime.InteropServices.Marshal]::SizeOf($g); [void][NotoVal.Win32]::GetGUIThreadInfo($tid, [ref]$g)
    $mi = New-Object NotoVal.Win32+MONITORINFO; $mi.cbSize = [Runtime.InteropServices.Marshal]::SizeOf($mi)
    [void][NotoVal.Win32]::GetMonitorInfo([NotoVal.Win32]::MonitorFromWindow($h, 2), [ref]$mi)
    $focusRoot = if ($g.hwndFocus -ne [IntPtr]::Zero) { [NotoVal.Win32]::GetAncestor($g.hwndFocus, 2) } else { [IntPtr]::Zero }
    [pscustomobject]@{
        WsVisible = (([NotoVal.Win32]::GetWindowLong($h, -16) -band 0x10000000) -ne 0); Minimized = [NotoVal.Win32]::IsIconic($h); Cloaked = $cloak
        Outer = "($($r.Left),$($r.Top))-($($r.Right),$($r.Bottom))"; Frame = "($($f.Left),$($f.Top))-($($f.Right),$($f.Bottom))"
        FrameLeft = $f.Left; FrameRight = $f.Right; FrameTop = $f.Top; FrameBottom = $f.Bottom
        Work = "($($mi.rcWork.Left),$($mi.rcWork.Top))-($($mi.rcWork.Right),$($mi.rcWork.Bottom))"; WorkLeft = $mi.rcWork.Left; WorkRight = $mi.rcWork.Right; WorkTop = $mi.rcWork.Top; WorkBottom = $mi.rcWork.Bottom
        ForegroundPid = [int]$fgPid; IsForeground = ($fg -eq $h); KeyboardFocus = ($focusRoot -eq $h)
        FocusRootPid = $(if ($focusRoot -ne [IntPtr]::Zero) { $p2 = 0; [void][NotoVal.Win32]::GetWindowThreadProcessId($focusRoot, [ref]$p2); [int]$p2 } else { 0 })
    }
}

function Get-NotoSettingsHwnd {
    <#
      The Settings window (#386), found by its own title, "Noto Settings", among the process's visible top-level
      windows. The drawer is found by the exact title "Noto" (Start-Noto), which this never equals, so neither is taken
      for the other. Zero when Settings is not open. Its evidence (foreground, focus, geometry) is Get-WindowEvidence's,
      given an object with this as its Hwnd: [pscustomobject]@{ Hwnd = (Get-NotoSettingsHwnd $Noto) }. UI Automation
      elements of Settings are found under this window, not under the drawer's.
    #>
    param([Parameter(Mandatory)] $Noto)
    $h = [NotoVal.Win32]::TopWindows([uint32]$Noto.Pid) | Where-Object { [NotoVal.Win32]::Text($_) -eq 'Noto Settings' -and [NotoVal.Win32]::IsWindowVisible($_) } | Select-Object -First 1
    if ($h) { $h } else { [IntPtr]::Zero }
}

function Open-NotoMore {
    <#
      Opens the More menu of the surface that is showing (the redesign, phase 3): Keep Noto open, Dock, Settings, and in a
      folder its folding and order. UI Automation alone, no key or click. Returns the menu's items. It opens the menu a second
      time if something else on the desktop closed it.
    #>
    param([Parameter(Mandatory)] $Noto)
    $ae = [System.Windows.Automation.AutomationElement]; $scope = [System.Windows.Automation.TreeScope]
    $owned = [System.Windows.Automation.PropertyCondition]::new($ae::ProcessIdProperty, [int]$Noto.Pid)
    $isItem = [System.Windows.Automation.PropertyCondition]::new($ae::ControlTypeProperty, [System.Windows.Automation.ControlType]::MenuItem)
    foreach ($try in 1..2) {
        $more = $null; $deadline = (Get-Date).AddSeconds(5)
        while (-not $more -and (Get-Date) -lt $deadline) {
            $more = foreach ($id in 'FoldersMoreButton', 'NotesMoreButton') {
                $e = $ae::FromHandle($Noto.Hwnd).FindFirst($scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($ae::AutomationIdProperty, $id))
                if ($e -and -not $e.Current.IsOffscreen) { $e; break }
            }
            if (-not $more) { Start-Sleep -Milliseconds 100 }
        }
        if (-not $more) { throw 'no surface with a More button is showing' }
        $more.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
        foreach ($i in 1..20) {
            Start-Sleep -Milliseconds 100
            $items = @(foreach ($window in $ae::RootElement.FindAll($scope::Children, $owned)) { $window.FindAll($scope::Descendants, $isItem) })
            if ($items) { return $items }
        }
    }
    throw 'More did not open'
}

function Get-NotoMoreItem {
    <# One item of More by its name, More being opened for it. #>
    param([Parameter(Mandatory)] $Noto, [Parameter(Mandatory)] [string] $Name)
    $item = Open-NotoMore $Noto | Where-Object { $_.Current.Name -eq $Name } | Select-Object -First 1
    if (-not $item) { throw "More has no '$Name'" }
    $item
}

function Invoke-NotoMore {
    <# Presses an item of More, as a user does; one with a tick is toggled. #>
    param([Parameter(Mandatory)] $Noto, [Parameter(Mandatory)] [string] $Name)
    $item = Get-NotoMoreItem $Noto $Name
    $pattern = $null
    if ($item.TryGetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern, [ref]$pattern)) { $pattern.Toggle() }
    else { $item.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() }
}

function Get-NotoKeepOpen {
    <# 'On' or 'Off': whether the eye that shows Keep Noto open is in the header showing (from 320 wide; under that, only More's tick says it). #>
    param([Parameter(Mandatory)] $Noto)
    $ae = [System.Windows.Automation.AutomationElement]
    foreach ($id in 'FoldersKeepOpenToggle', 'KeepOpenToggle') {
        $e = $ae::FromHandle($Noto.Hwnd).FindFirst([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.PropertyCondition]::new($ae::AutomationIdProperty, $id))
        if ($e -and -not $e.Current.IsOffscreen) { return 'On' }
    }
    'Off'
}

function Invoke-Minimize {
    <# What the taskbar's Minimize does: WM_SYSCOMMAND SC_MINIMIZE. No foreground rights involved. #>
    param([Parameter(Mandatory)] $Noto)
    [void][NotoVal.Win32]::SendMessage($Noto.Hwnd, 0x0112, [IntPtr]0xF020, [IntPtr]::Zero)
    Start-Sleep -Milliseconds 800
    [NotoVal.Win32]::IsIconic($Noto.Hwnd)
}

function Test-DockedAt {
    <# The visible frame is flush with the work area's edge and spans its height. #>
    param($Evidence, [ValidateSet('Left', 'Right')] [string] $Edge)
    $flush = if ($Edge -eq 'Left') { $Evidence.FrameLeft -eq $Evidence.WorkLeft } else { $Evidence.FrameRight -eq $Evidence.WorkRight }
    $flush -and $Evidence.FrameTop -eq $Evidence.WorkTop -and $Evidence.FrameBottom -eq $Evidence.WorkBottom
}

function Assert-ChordFree {
    <# The chord must be free before a run: a running Noto or any other holder would decide every hotkey check. #>
    param($Run)
    if (-not (Test-ChordFree)) { throw 'Ctrl+Alt+Win+Space is already registered by another process (a running Noto?); close it and rerun' }
}

function Test-ChordFree {
    # Ctrl+Alt+Win+Space, MOD_NOREPEAT: can this process register it right now?
    $ok = [NotoVal.Win32]::RegisterHotKey([IntPtr]::Zero, 0x5650, 0x2 -bor 0x1 -bor 0x8 -bor 0x4000, 0x20)
    if ($ok) { [void][NotoVal.Win32]::UnregisterHotKey([IntPtr]::Zero, 0x5650) }
    $ok
}

# ------------------------------------------------------------------ the foreground target and keyboard input

function Start-TargetApp {
    param($Run, [ValidatePattern('^[a-z0-9-]+$')] [string] $Name = 'target')
    $title = "Noto validation $Name $($Run.Id)"; $status = Join-Path $Run.Root "$Name-status.txt"
    $null = Start-ViaShell $Run -File 'pwsh.exe' -Arguments "-NoProfile -WindowStyle Hidden -File `"$(Join-Path $script:Helpers 'target-app.ps1')`" -Title `"$title`" -Status `"$status`"" -Marker $title
    $deadline = (Get-Date).AddSeconds(30); $h = [IntPtr]::Zero
    while ((Get-Date) -lt $deadline -and $h -eq [IntPtr]::Zero) { Start-Sleep -Milliseconds 250; $h = [NotoVal.Win32]::FindWindow([NullString]::Value, $title) }
    if ($h -eq [IntPtr]::Zero) { throw 'the target app showed no window' }
    $p = 0; [void][NotoVal.Win32]::GetWindowThreadProcessId($h, [ref]$p)
    [pscustomobject]@{ Hwnd = $h; Pid = [int]$p; Status = $status }
}

function Set-ForegroundByKeyboard {
    <#
      A real click into the target's text box, then real keystrokes typed into it - but only once the target is
      verifiably the foreground window, so no keystroke can reach anything else. Returns the token that landed.
    #>
    param([Parameter(Mandatory)] $Target)
    $r = New-Object NotoVal.Win32+RECT; [void][NotoVal.Win32]::GetWindowRect($Target.Hwnd, [ref]$r)
    [void][NotoVal.Win32]::SetWindowPos($Target.Hwnd, [IntPtr](-1), 0, 0, 0, 0, 0x13); [void][NotoVal.Win32]::SetWindowPos($Target.Hwnd, [IntPtr](-2), 0, 0, 0, 0, 0x13)
    Start-Sleep -Milliseconds 200
    $x = [int](($r.Left + $r.Right) / 2); $y = [int]($r.Top + 80)
    $pt = New-Object NotoVal.Win32+POINT; $pt.X = $x; $pt.Y = $y
    $top = [NotoVal.Win32]::GetAncestor([NotoVal.Win32]::WindowFromPoint($pt), 2)
    if ($top -ne $Target.Hwnd) { throw "refusing to click at ($x,$y): it is not the target window (in front there: '$([NotoVal.Win32]::Text($top))', hwnd $([int64]$top))" }
    [void][NotoVal.Win32]::SetCursorPos($x, $y); Start-Sleep -Milliseconds 150
    [NotoVal.Win32]::mouse_event(2, 0, 0, 0, [IntPtr]::Zero); [NotoVal.Win32]::mouse_event(4, 0, 0, 0, [IntPtr]::Zero)
    Start-Sleep -Milliseconds 500
    if ([NotoVal.Win32]::GetForegroundWindow() -ne $Target.Hwnd) { throw 'the target did not become the foreground window after the click; no keystroke sent' }
    $token = 'k' + [guid]::NewGuid().ToString('N').Substring(0, 6)
    foreach ($c in $token.ToCharArray()) {
        if ([NotoVal.Win32]::GetForegroundWindow() -ne $Target.Hwnd) { throw 'the foreground changed while typing; stopped' }
        [NotoVal.Win32]::Keys(@([NotoVal.Win32]::Uni($c, $false), [NotoVal.Win32]::Uni($c, $true)))
    }
    Start-Sleep -Milliseconds 500
    if (-not ((Get-Content $Target.Status -Raw -ErrorAction SilentlyContinue) -match $token)) { throw "typed token '$token' did not reach the target's text box" }
    $token
}

function Send-ActivationChord {
    <# Ctrl+Alt+Win+Space. Sent only while one of this run's windows is in front, so an unregistered chord cannot type into another app. #>
    param([Parameter(Mandatory)] [IntPtr[]] $AllowedForeground, [switch] $NoWait)
    if ($AllowedForeground -notcontains [NotoVal.Win32]::GetForegroundWindow()) { throw 'refusing to send the chord: the foreground window is not one of this run''s' }
    $down = @($VK.CTRL, $VK.ALT, $VK.LWIN) | ForEach-Object { [NotoVal.Win32]::Vk($_, $false) }
    $up = @($VK.LWIN, $VK.ALT, $VK.CTRL) | ForEach-Object { [NotoVal.Win32]::Vk($_, $true) }
    [NotoVal.Win32]::Keys(@($down) + @([NotoVal.Win32]::Vk($VK.SPACE, $false), [NotoVal.Win32]::Vk($VK.SPACE, $true)) + @($up))
    # -NoWait: a timing starts at the key press, so the caller waits for the outcome itself (Invoke-Performance).
    if (-not $NoWait) { Start-Sleep -Milliseconds 1000 }
}

function Start-ProbeHost {
    <#
      The process every negative-control probe is started from (helpers/probe-host.ps1). The shell starts it once,
      before the run touches the desktop, so no probe is started by the shell at the moment of a control: a process
      the shell starts then can inherit a foreground right the shell has just used.
    #>
    param($Run)
    $dir = Join-Path $Run.Root 'probe-host'; New-Item -ItemType Directory $dir -Force | Out-Null
    $ready = Join-Path $dir 'host.ready'
    $view = [NotoVal.ShellLaunch]::DesktopViewDispatch()
    $view.Application.ShellExecute('pwsh.exe', "-NoProfile -WindowStyle Hidden -File `"$(Join-Path $script:Helpers 'probe-host.ps1')`" -Dir `"$dir`" -Probe `"$(Join-Path $script:Helpers 'foreground-probe.ps1')`"", $Run.Root, 'open', 0)
    $deadline = (Get-Date).AddSeconds(30)
    while ((Get-Date) -lt $deadline -and -not (Test-Path -LiteralPath $ready)) { Start-Sleep -Milliseconds 100 }
    if (-not (Test-Path -LiteralPath $ready)) { throw 'the probe host did not start within 30s' }
    if ((Get-Content -LiteralPath $ready -Raw) -notmatch 'pid=(\d+) parent=(\d+) start=(\d+) session=(\d+)') { throw 'the probe host did not report its pid' }
    $hostPid = [int]$Matches[1]; $parent = [int]$Matches[2]; $start = [long]$Matches[3]
    if ($parent -ne (Get-ShellPid)) { throw "the probe host $hostPid was not started by the shell (parent $parent)" }
    [void]$Run.Seen.Add($hostPid); Add-Started $Run $hostPid $start
    $Run | Add-Member -NotePropertyName ProbeHost -NotePropertyValue ([pscustomobject]@{ Pid = $hostPid; Dir = $dir; Parent = $parent }) -Force
}

function Stop-ProbeHost {
    param($Run)
    if ($Run.PSObject.Properties['ProbeHost'] -and $Run.ProbeHost) { Set-Content -LiteralPath (Join-Path $Run.ProbeHost.Dir 'host.stop') -Value 'stop' }
}

function Invoke-HostProbe {
    <# Asks the probe host for one probe (or, with -Self, for its own attempt) and returns the result lines. #>
    param($Run, [Parameter(Mandatory)] [IntPtr] $Hwnd, [Parameter(Mandatory)] [string] $Out, [switch] $Self)
    if (-not ($Run.PSObject.Properties['ProbeHost'] -and $Run.ProbeHost)) { throw 'no probe host: negative controls run inside Invoke-IsolatedRun' }
    $id = [guid]::NewGuid().ToString('N').Substring(0, 8)
    $tmp = Join-Path $Run.ProbeHost.Dir "$id.tmp"
    Set-Content -LiteralPath $tmp -Value (@{ Kind = $(if ($Self) { 'self' } else { 'probe' }); Hwnd = [int64]$Hwnd; Out = $Out } | ConvertTo-Json -Compress)
    Move-Item -LiteralPath $tmp -Destination (Join-Path $Run.ProbeHost.Dir "$id.req")
    $deadline = (Get-Date).AddSeconds(30)
    while ((Get-Date) -lt $deadline -and -not ((Get-Content -LiteralPath $Out -ErrorAction SilentlyContinue) -match '^done$')) { Start-Sleep -Milliseconds 100 }
    $lines = @(Get-Content -LiteralPath $Out -ErrorAction SilentlyContinue)
    if (-not ($lines -match '^done$')) { throw "the probe host's probe did not finish within 30s" }
    if ($lines[0] -notmatch '^pid=(\d+) parent=(\d+) start=(\d+)$') { throw 'the probe did not report its pid' }
    $procId = [int]$Matches[1]; $parent = [int]$Matches[2]; $start = [long]$Matches[3]
    if ($Self) { if ($procId -ne $Run.ProbeHost.Pid) { throw "the host's own attempt came from pid $procId" } }
    else {
        if ($parent -ne $Run.ProbeHost.Pid) { throw "probe $procId was not started by the probe host (parent $parent)" }
        # A probe is identified by pid AND start time: over a long run Windows reuses a probe's pid for a later one.
        if (@($Run.Started | Where-Object { $_.Pid -eq $procId -and $_.Start -eq $start }).Count) { throw "a probe reported a process already seen in this run: $procId" }
        [void]$Run.Seen.Add($procId); Add-Started $Run $procId $start
    }
    @($lines[1..($lines.Count - 2)])
}

function Test-NegativeControl {
    <#
      An unrelated process, started by the run's probe host and never given input, asks for the foreground for $Hwnd.
      Windows must refuse. If it does not, foreground rights are not controlled here and the run is invalid.
      -Via Shell starts the probe from the shell instead, and -Via HostSelf has the host ask itself: both only for
      validating the method, never in a scenario.
    #>
    param($Run, [Parameter(Mandatory)] [IntPtr] $Hwnd, [ValidateSet('Host', 'Shell', 'HostSelf')] [string] $Via = 'Host')
    $out = Join-Path $Run.Root ("negative-{0}.txt" -f [guid]::NewGuid().ToString('N').Substring(0, 6))
    $before = [NotoVal.Win32]::GetForegroundWindow()
    $line = $(switch ($Via) {
        'Host' { Invoke-HostProbe $Run -Hwnd $Hwnd -Out $out }
        'HostSelf' { Invoke-HostProbe $Run -Hwnd $Hwnd -Out $out -Self }
        'Shell' { Start-ShortLived $Run -Script 'foreground-probe.ps1' -Out $out -Arguments "-Hwnd $([int64]$Hwnd)" }
    }) -join ' '
    $after = [NotoVal.Win32]::GetForegroundWindow()
    # Whose window was in front decides which of Windows' exceptions could have applied, so a grant says it.
    $owner = 0; [void][NotoVal.Win32]::GetWindowThreadProcessId($before, [ref]$owner)
    $name = (Get-Process -Id $owner -ErrorAction SilentlyContinue).ProcessName
    [pscustomobject]@{ Refused = ($line -match 'sfw=False') -and ($after -eq $before); Detail = "$line; foreground unchanged=$($after -eq $before); in front before: $name($owner) '$([NotoVal.Win32]::Text($before))'" }
}

function Assert-ForegroundLocked {
    <#
      Runs the negative control against whichever of the two windows is NOT in front, and marks the run invalid
      if Windows grants it. Called immediately before and after every foreground claim, so each claim is
      bracketed by evidence that foreground rights were controlled at that moment.
    #>
    param($Run, [Parameter(Mandatory)] [IntPtr] $A, [Parameter(Mandatory)] [IntPtr] $B, [Parameter(Mandatory)] [string] $Label)
    $away = if ([NotoVal.Win32]::GetForegroundWindow() -eq $A) { $B } else { $A }
    $neg = Test-NegativeControl $Run $away
    $Run.Controls.Add([pscustomobject]@{ Label = $Label; Refused = $neg.Refused; Detail = $neg.Detail })
    if (-not $neg.Refused) { Add-Invalid $Run "$Label negative control was granted the foreground: $($neg.Detail)" }
    $neg
}

function Start-HotkeyHolder {
    <# Another process holding Ctrl+Alt+Win+Space until told to stop. Returns the files it reports through. #>
    param($Run)
    $ready = Join-Path $Run.Root 'holder-ready.txt'; $stop = Join-Path $Run.Root 'holder.stop'
    $null = Start-ViaShell $Run -File 'pwsh.exe' -Arguments "-NoProfile -WindowStyle Hidden -File `"$(Join-Path $script:Helpers 'hotkey-holder.ps1')`" -ReadyFile `"$ready`" -StopFile `"$stop`"" -Marker $ready -Show 0
    $deadline = (Get-Date).AddSeconds(30); while ((Get-Date) -lt $deadline -and -not (Test-Path $ready)) { Start-Sleep -Milliseconds 200 }
    [pscustomobject]@{ Ready = $ready; Stop = $stop }
}

function Stop-HotkeyHolder {
    param($Holder)
    Set-Content $Holder.Stop 'stop'
    $deadline = (Get-Date).AddSeconds(15)
    while ((Get-Date) -lt $deadline -and -not ((Get-Content $Holder.Ready -ErrorAction SilentlyContinue) -match '^hits=')) { Start-Sleep -Milliseconds 200 }
    (Get-Content $Holder.Ready -ErrorAction SilentlyContinue) -join ' '
}

# ------------------------------------------------------------------ virtual desktop

function Get-DesktopState {
    $v = Get-ItemProperty $script:VdKey
    $ids = [byte[]]$v.VirtualDesktopIDs; $list = for ($i = 0; $i -lt $ids.Length; $i += 16) { [guid]::new([byte[]]$ids[$i..($i + 15)]) }
    [pscustomobject]@{ Current = [guid]::new([byte[]]$v.CurrentVirtualDesktop); All = @($list) }
}

function Send-ShellChord {
    <#
      Win+Ctrl+D / Left / Right / F4: the shell's own virtual-desktop hotkeys. Windows consumes them before any
      application sees the key, so they cannot type into whatever is in front; nothing else is accepted here.
    #>
    param($Run, [int[]] $Mods, [int] $Key)
    if ((Compare-Object $Mods @($VK.LWIN, $VK.CTRL) -SyncWindow 0) -or @($VK.D, $VK.LEFT, $VK.RIGHT, $VK.F4) -notcontains $Key) { throw "not a virtual-desktop hotkey: $Mods + $Key" }
    $rev = [int[]]$Mods.Clone(); [array]::Reverse($rev)
    [NotoVal.Win32]::Keys(@(@($Mods | ForEach-Object { [NotoVal.Win32]::Vk($_, $false) }) + @([NotoVal.Win32]::Vk($Key, $false), [NotoVal.Win32]::Vk($Key, $true)) + @($rev | ForEach-Object { [NotoVal.Win32]::Vk($_, $true) })))
    Start-Sleep -Milliseconds 1200
}

function Enter-TempDesktop {
    <#
      Every test runs on a fresh virtual desktop, so no click or keystroke can reach the developer's own windows.
      The shell sometimes ignores the first Win+Ctrl+D (seen right after an unlock): up to 3 retries, 2 s apart. Each
      round looks first, so a desktop that arrived late is taken, never doubled.
    #>
    param($Run)
    $Run.Desktop = Get-DesktopState
    $now = $Run.Desktop
    for ($attempt = 0; $attempt -le 3; $attempt++) {
        if ($attempt) { Write-Host "  no temporary virtual desktop yet; retry $attempt of 3"; Start-Sleep -Seconds 2 }
        $now = Get-DesktopState
        if ($now.Current -ne $Run.Desktop.Current) { break }
        Send-ShellChord $Run @($VK.LWIN, $VK.CTRL) $VK.D
        $now = Get-DesktopState
        if ($now.Current -ne $Run.Desktop.Current) { break }
    }
    if ($now.Current -eq $Run.Desktop.Current) { throw 'no temporary virtual desktop was created (3 retries)' }
    $Run.Desktop | Add-Member -NotePropertyName Temp -NotePropertyValue $now.Current -Force
}

function Step-ToDesktop($Run, [guid] $Target) {
    for ($i = 0; $i -lt 8 -and (Get-DesktopState).Current -ne $Target; $i++) {
        $s = Get-DesktopState
        if ([array]::IndexOf($s.All, $Target) -gt [array]::IndexOf($s.All, $s.Current)) { Send-ShellChord $Run @($VK.LWIN, $VK.CTRL) $VK.RIGHT } else { Send-ShellChord $Run @($VK.LWIN, $VK.CTRL) $VK.LEFT }
    }
}

function Exit-TempDesktop {
    param($Run)
    if (-not $Run.Desktop -or -not ($Run.Desktop.PSObject.Properties.Name -contains 'Temp')) { return $true }
    if ((Get-DesktopState).All -contains $Run.Desktop.Temp) {
        Step-ToDesktop $Run $Run.Desktop.Temp
        if ((Get-DesktopState).Current -eq $Run.Desktop.Temp) { Send-ShellChord $Run @($VK.LWIN, $VK.CTRL) $VK.F4 }
    }
    Step-ToDesktop $Run $Run.Desktop.Current
    $s = Get-DesktopState
    ($s.Current -eq $Run.Desktop.Current) -and ($s.All.Count -eq $Run.Desktop.All.Count)
}

# ------------------------------------------------------------------ real data must never change

function Get-RealDataFingerprint {
    <#
      Hashes the default Noto data folder in this process's view and in a shell-launched process's view -
      on this machine they can be different folders (package redirection). Read-only.
    #>
    param($Run)
    $mine = Join-Path $env:LOCALAPPDATA 'Noto'
    $here = if (Test-Path $mine) { (Get-ChildItem $mine -Recurse -File | Sort-Object FullName | ForEach-Object { "$($_.FullName.Substring($mine.Length))|$($_.Length)|$((Get-FileHash $_.FullName).Hash)" }) -join ';' } else { 'absent' }
    $out = Join-Path $Run.Root ("realdata-{0}.txt" -f [guid]::NewGuid().ToString('N').Substring(0, 6))
    $shell = (Start-ShortLived $Run -Script 'realdata-probe.ps1' -Out $out) -join ';'
    [pscustomobject]@{ HarnessView = $here; ShellView = $shell }
}

# ------------------------------------------------------------------ the run envelope

function Invoke-IsolatedRun {
    <#
      Runs $Body on a temporary virtual desktop, then - whatever happened - stops every process the run started,
      restores the original desktop and checks the real data folders are byte-for-byte unchanged.
    #>
    param([Parameter(Mandatory)] $Run, [Parameter(Mandatory)] [scriptblock] $Body, [Parameter(Mandatory)] [string] $Title)
    $before = Get-RealDataFingerprint $Run
    $clean = $false; $restored = $false
    try { Start-ProbeHost $Run; Enter-TempDesktop $Run; $null = & $Body }
    catch { Add-Invalid $Run "aborted: $($_.Exception.Message) (line $($_.InvocationInfo.ScriptLineNumber))" }
    finally { Stop-ProbeHost $Run; $clean = Stop-RunProcesses $Run; $restored = Exit-TempDesktop $Run }
    Add-Result $Run 'hygiene: every process this run started has exited' $clean "$($Run.Started.Count) started"
    $d = Get-DesktopState
    Add-Result $Run 'hygiene: original virtual desktop current, temporary one removed' $restored "current=$($d.Current) count=$($d.All.Count)"
    $after = Get-RealDataFingerprint $Run
    $null = Stop-RunProcesses $Run
    Add-Result $Run 'hygiene: real data unchanged (harness view)' ($before.HarnessView -eq $after.HarnessView) $after.HarnessView
    Add-Result $Run 'hygiene: real data unchanged (shell view)' (($before.ShellView -eq $after.ShellView) -and [bool]$after.ShellView) $after.ShellView
    Complete-ValidationRun $Run $Title
}

# ------------------------------------------------------------------ dialogs and evidence

if (-not ('NotoVal.DialogText' -as [type])) {
    Add-Type -TypeDefinition @'
using System; using System.Runtime.InteropServices;
namespace NotoVal {
    // The file dialog Windows hosts for Noto, in a process of its own whose controls offer UI Automation no patterns:
    // its name box is given its text, and its button its click, by the controls' own messages.
    public static class DialogText {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr h, uint m, IntPtr w, string l);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
        public static void Set(IntPtr edit, string text) { SendMessage(edit, 0x000C, IntPtr.Zero, text); }          // WM_SETTEXT
        // Posted, never sent: a sent click runs the dialog's Save inside the sender's call, where its own COM call is
        // refused ("an outgoing call cannot be made ... dispatching an input-synchronous call", measured).
        public static void Click(IntPtr button) { PostMessage(button, 0x00F5, IntPtr.Zero, IntPtr.Zero); }           // BM_CLICK
    }
}
'@
}

function Find-OwnedDialog {
    <#
      The visible file dialog whose root owner is this window, from the window list itself: UI Automation puts an owned
      dialog under its owner rather than under the desktop when it can, so the desktop's children do not always have it.
    #>
    param([Parameter(Mandatory)] [IntPtr] $OwnerHwnd)
    $h = [IntPtr]::Zero
    while (($h = [NotoVal.DialogList]::FindWindowEx([IntPtr]::Zero, $h, '#32770', [NullString]::Value)) -ne [IntPtr]::Zero) {
        if ([NotoVal.Win32]::IsWindowVisible($h) -and [NotoVal.Win32]::GetAncestor($h, 3) -eq $OwnerHwnd) { return [System.Windows.Automation.AutomationElement]::FromHandle($h) }
    }
}
function Answer-Dialog {
    <#
      (This module runs under Set-StrictMode -Version Latest, where an empty @(...)[0] throws "Index was outside the bounds of
      the array": every first-match lookup below is Select-Object -First 1, which is $null when nothing matches.)
      A Windows file dialog: the path given to its name box and its own default button clicked, by the controls'
      messages. No keys. Found by ownership (-OwnerHwnd: its root owner is Noto's window, as for the dialogs Noto opens)
      or, for one the print system opens (Save Print Output As), by its exact title (-Title). Returns the dialog's name.
      -Context is a scriptblock whose text is added to the failure message when no dialog appears.
    #>
    param(
        [Parameter(Mandatory)] [string] $Path, [int] $Seconds = 15,
        [IntPtr] $OwnerHwnd = [IntPtr]::Zero, [string] $Title = '', [int] $NotoPid = 0, [scriptblock] $Context = $null)
    if ($OwnerHwnd -eq [IntPtr]::Zero -and -not $Title) { throw 'Answer-Dialog needs -OwnerHwnd or -Title to know which dialog is meant' }
    Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
    $AE = [System.Windows.Automation.AutomationElement]
    $Scope = [System.Windows.Automation.TreeScope]
    $CT = [System.Windows.Automation.ControlType]
    $deadline = (Get-Date).AddSeconds($Seconds); $dialog = $null
    while (-not $dialog -and (Get-Date) -lt $deadline) {
        # Windows hosts the picker in a process of its own (measured): the dialog is Noto's by ownership, its root owner
        # being Noto's window, never by being any dialog on screen.
        $found = @($AE::RootElement.FindAll($Scope::Children, [System.Windows.Automation.PropertyCondition]::new($AE::ClassNameProperty, '#32770')))
        $dialog = if ($Title) { $found | Where-Object { $_.Current.Name -eq $Title } | Select-Object -First 1 }
                  else { Find-OwnedDialog $OwnerHwnd }
        if (-not $dialog) { Start-Sleep -Milliseconds 200 }
    }
    if (-not $dialog) {
        $seen = @($AE::RootElement.FindAll($Scope::Children, [System.Windows.Automation.Condition]::TrueCondition) | ForEach-Object { "$($_.Current.Name)[$($_.Current.ClassName)/pid $($_.Current.ProcessId)]" }) -join '; '
        $extra = if ($Context) { try { & $Context } catch { "context failed: $($_.Exception.Message)" } } else { '' }
        $which = if ($Title) { "titled '$Title'" } else { "owned by Noto (pid $NotoPid)" }
        throw "no file dialog $which opened ($extra; windows: $seen)"
    }
    # The name box: inside the dialog's file name host (Save, Open), or the folder box (Select Folder). Never the
    # address bar, which has the same id; another process's controls report as panes, so by id and value pattern.
    $host_ = $dialog.FindFirst($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::AutomationIdProperty, 'FileNameControlHost'))
    $scope_ = if ($host_) { $host_ } else { $dialog }
    $box = $scope_.FindAll($Scope::Descendants, [System.Windows.Automation.Condition]::TrueCondition) |
            Where-Object { $_.Current.AutomationId -in '1001', '1148', '1152' -and $_.Current.Name -notlike 'Address*' } | Select-Object -First 1
    if (-not $box) {
        $edits = @($dialog.FindAll($Scope::Descendants, [System.Windows.Automation.Condition]::TrueCondition) | Where-Object { $_.Current.AutomationId -match 'FileName|^1[0-9]{3}$|^1$' -or $_.Current.Name -match 'File name|Folder' } | ForEach-Object { "$($_.Current.ControlType.ProgrammaticName)/'$($_.Current.AutomationId)'/'$($_.Current.Name)'" }) -join '; '
        throw "the dialog '$($dialog.Current.Name)' has no name box (edits: $edits)"
    }
    [NotoVal.DialogText]::Set([IntPtr]$box.Current.NativeWindowHandle, $Path); Start-Sleep -Milliseconds 300

    # The dialog's own default button: id 1, named for what it does. A file in the list can have id 1 too, so never by id alone.
    $button = $dialog.FindAll($Scope::Descendants, [System.Windows.Automation.PropertyCondition]::new($AE::AutomationIdProperty, '1')) |
            Where-Object { $_.Current.ControlType -in $CT::Button, $CT::Pane -and $_.Current.Name -in 'Save', 'Open', 'Select Folder' } | Select-Object -First 1
    if (-not $button) { throw "the dialog '$($dialog.Current.Name)' has no Save, Open or Select Folder button" }
    $name = $dialog.Current.Name
    [NotoVal.DialogText]::Click([IntPtr]$button.Current.NativeWindowHandle)
    $name
}

function Get-ForegroundInfo {
    <# The foreground window as the desktop sees it: handle, title, class, owning process. Never throws. #>
    Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
    $h = [NotoVal.Win32]::GetForegroundWindow(); $p = 0; [void][NotoVal.Win32]::GetWindowThreadProcessId($h, [ref]$p)
    $class = try { [System.Windows.Automation.AutomationElement]::FromHandle($h).Current.ClassName } catch { '?' }
    [pscustomobject]@{ Hwnd = [int64]$h; Title = [NotoVal.Win32]::Text($h); Class = $class; ProcessId = [int]$p; Process = (Get-Process -Id $p -ErrorAction SilentlyContinue).ProcessName }
}

function Write-UiaTree {
    <#
      Dumps the raw UI Automation tree below $Root (an element) into $Name under the run: one line per element with its
      control type, name, automation id, class, supported patterns, bounding rectangle, enabled and offscreen state,
      process and window handle. -Header lines go first. Bounded in depth and size; an element that cannot be read is
      shown as such, never fatal. Returns the file's path.
    #>
    param([Parameter(Mandatory)] $Run, [Parameter(Mandatory)] $Root, [Parameter(Mandatory)] [string] $Name, [string[]] $Header = @(), [int] $MaxDepth = 14, [int] $MaxNodes = 4000)
    Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
    $path = Join-Path $Run.Root $Name; Assert-UnderRun $Run $path
    $walker = [System.Windows.Automation.TreeWalker]::RawViewWalker
    $lines = [System.Collections.Generic.List[string]]::new()
    foreach ($h in $Header) { $lines.Add($h) }
    $visit = $null
    $visit = {
        param($e, [int] $depth)
        if ($lines.Count -ge $MaxNodes) { return }
        try {
            $c = $e.Current
            $patterns = try { (@($e.GetSupportedPatterns()) | ForEach-Object { $_.ProgrammaticName -replace 'Identifiers\.Pattern$|Pattern$', '' }) -join ',' } catch { '?' }
            $r = $c.BoundingRectangle
            $rect = if ($r.IsEmpty) { 'empty' } else { "$([int]$r.X),$([int]$r.Y) $([int]$r.Width)x$([int]$r.Height)" }
            $label = ($c.Name -replace '\s+', ' ').Trim()
            $lines.Add(('{0}{1} name=''{2}'' id=''{3}'' class=''{4}'' patterns=[{5}] rect={6} enabled={7} offscreen={8} pid={9} hwnd={10}' -f ('  ' * $depth), ($c.ControlType.ProgrammaticName -replace '^ControlType\.', ''), $label, $c.AutomationId, $c.ClassName, $patterns, $rect, $c.IsEnabled, $c.IsOffscreen, $c.ProcessId, $c.NativeWindowHandle))
        }
        catch { $lines.Add(('{0}<unreadable: {1}>' -f ('  ' * $depth), $_.Exception.Message)); return }
        if ($depth -ge $MaxDepth) { return }
        for ($child = $walker.GetFirstChild($e); $child; $child = $walker.GetNextSibling($child)) { & $visit $child ($depth + 1) }
    }
    & $visit $Root 0
    if ($lines.Count -ge $MaxNodes) { $lines.Add("<stopped at $MaxNodes lines>") }
    Set-Content -LiteralPath $path -Value $lines -Encoding UTF8
    $path
}

function Save-ScreenShot {
    <# The screen (or, with -Rect, the rectangle: a UI Automation bounding rectangle) as it is now, as a PNG under the run. #>
    param([Parameter(Mandatory)] $Run, [Parameter(Mandatory)] [string] $Name, $Rect = $null)
    Add-Type -AssemblyName System.Drawing, System.Windows.Forms
    $path = Join-Path $Run.Root $Name; Assert-UnderRun $Run $path
    $b = if ($Rect -and -not $Rect.IsEmpty) { [System.Drawing.Rectangle]::new([int]$Rect.X, [int]$Rect.Y, [Math]::Max(1, [int]$Rect.Width), [Math]::Max(1, [int]$Rect.Height)) } else { [System.Windows.Forms.SystemInformation]::VirtualScreen }
    $bmp = [System.Drawing.Bitmap]::new($b.Width, $b.Height); $g = [System.Drawing.Graphics]::FromImage($bmp)
    try { $g.CopyFromScreen($b.Location, [System.Drawing.Point]::Empty, $b.Size); $bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Png) }
    finally { $g.Dispose(); $bmp.Dispose() }
    $path
}

Export-ModuleMember -Function * -Variable VK
