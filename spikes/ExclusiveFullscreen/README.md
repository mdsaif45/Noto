# ExclusiveFullscreen spike

A tiny test application that takes **real exclusive full-screen** so the owner can
check how Noto behaves over it. It supports issue
[#186](https://github.com/mdsaif45/Noto/issues/186) and the validation procedure in
[ADR-007](../../docs/decisions/ADR-007-window-presentation.md) (section "Over an
exclusive full-screen application", rows 2 to 4). Throwaway; not in `Noto.sln`, not
referenced by `src/`.

## What it does

- Mode: **DXGI exclusive**, not the legacy fallback. A flip-model swap chain
  (`DXGI_SWAP_EFFECT_FLIP_DISCARD`, 2 buffers, `ALLOW_MODE_SWITCH`) is created with
  `D3D11CreateDeviceAndSwapChain` on a popup window the size of the primary display,
  then `IDXGISwapChain::SetFullscreenState(TRUE)`.
- It clears the back buffer to a slowly changing colour (one cycle per 20 s) and
  presents with vsync, so a frozen picture means the app is stuck, not idle.
- All D3D11/DXGI calls are raw vtable calls through `P/Invoke`. No NuGet packages.
- Escape, closing the window, or `--seconds N` leaves and exits.
- It never tries to re-enter exclusive mode. If Windows takes it out, it keeps running
  windowed and says so in the log. It does not fight, so what you see is what Windows did.

It logs to the console and to `%TEMP%\noto-exclusive-fullscreen.log` (overwritten each run),
one line each time one of these changes:

```
  dxgiFullscreen=TRUE|false   IDXGISwapChain::GetFullscreenState (what the app believes)
  shell=<name>                SHQueryUserNotificationState (what the shell reports)
  foreground=<process>        which process owns the foreground window
  WM_ACTIVATEAPP / WM_SIZE / WM_DISPLAYCHANGE / Present result (0x087A0001 = occluded)
```

`shell=` is the probe ADR-007 asks for in row 2 (it is the value #287's check will read).

## Honest limits

- First run, 2026-12-01 (#287): the first `Present` after the mode change returned
  `DXGI_ERROR_INVALID_CALL` and the application exited at once; it now resizes the
  buffers (`ResizeBuffers`) and stays in exclusive. With Windows' fullscreen
  optimizations at their default the shell reported `RUNNING_D3D_FULL_SCREEN`. If
  `SetFullscreenState` fails the log says so with the HRESULT, and the exit code is 2.
  `tools/validation/Invoke-ShowHide.ps1 -ExclusiveApp` (case 22) drives it.
- Windows 10/11 "fullscreen optimizations" can turn this app's exclusive request into a
  borderless flip-model window that the compositor still shows other windows over. Then
  `dxgiFullscreen` still says TRUE (the app is told it is exclusive) but the shell may
  say something else. That is the point of ADR-007 rows 2 and 3, so run it both ways
  (below). A true exclusive run needs optimizations turned off for the exe.
- No `ResizeTarget`/`ResizeBuffers` handling: the buffer is the desktop size, so no mode
  switch is needed. If the primary display changes resolution while it runs, exit.
- Primary display only. Other monitors are untouched.

## Build

```
dotnet build spikes/ExclusiveFullscreen/ExclusiveFullscreen.csproj -c Release
```

Output: `spikes/ExclusiveFullscreen/bin/Release/net9.0-windows/win-x64/Noto.Spike.ExclusiveFullscreen.exe`
(framework-dependent, needs the .NET 9 desktop runtime).

## Run

Run it from a terminal so you can read the log lines afterwards. Always give it an
automatic way out the first time:

```
Noto.Spike.ExclusiveFullscreen.exe --seconds 60
```

Escape leaves at any time. Closing the terminal does not.

## Procedure (maps to ADR-007 rows 2 to 4)

Noto must be running and its hotkey registered, as in a normal `tools/validation` run.

```
  A  optimizations ON (default)
     1. start the spike with --seconds 60, wait for the colour fill
     2. note shell= in the log (row 2 value)
     3. press Noto's hotkey
     4. look: is Noto on screen over the colour? did the fill stay up?
     5. read the log: dxgiFullscreen, shell, foreground, WM_ACTIVATEAPP lines

  B  optimizations OFF (true exclusive)
     exe Properties > Compatibility > "Disable fullscreen optimizations" > OK
     repeat steps 1 to 5

  C  after the spike exits (Escape or timeout)
     press the hotkey -> Noto shows normally (row 4: the check does not stick)
```

Noto's own log is in `%LOCALAPPDATA%\Noto\logs\noto-*.log`. Before #287 there is no
line written for a dropped summon, so look for whatever show/activation lines appear
at the time of the keypress. After #287, note whether a trace line for the dropped
request appears and, because the decision is "no notice", that nothing is drawn.

## What to observe, and the result table

Copy this into the dated evidence line under A8, or fill it in here.

```
  run date / Windows build / GPU + driver / display: ____________________
```

| Run | Check | Expect before #287 | Expect after #287 | Result (PASS / FAIL) | Notes |
| --- | ----- | ------------------ | ----------------- | -------------------- | ----- |
| A | `shell=` value while running (optimizations ON) | recorded, either way | recorded, either way |  | value: |
| A | Hotkey: Noto appears over the fill? | record: yes or no | record: yes, or hotkey ignored by the check if shell says D3D full-screen |  |  |
| A | App leaves exclusive (`dxgiFullscreen=false`, or `LOST activation`)? | record | record |  |  |
| B | `shell=` value while running (optimizations OFF) | `RUNNING_D3D_FULL_SCREEN` | `RUNNING_D3D_FULL_SCREEN` |  | value: |
| B | Hotkey: Noto appears over the fill? | no (cannot be seen) | no |  |  |
| B | App leaves exclusive after the hotkey? | yes (confirms the limit); log shows `dxgiFullscreen=false` / `LOST activation` | no: fill stays up, no flash, no foreground change |  |  |
| B | Trace line for the request in Noto's log? | none expected | per #287 (a dropped request) |  | line: |
| C | After the spike exits, hotkey shows Noto normally | yes | yes |  |  |
| all | Escape and `--seconds` both exit cleanly, desktop restored | yes | yes |  |  |

Row A decides ADR-007's open risk: if `shell=RUNNING_D3D_FULL_SCREEN` appears while
Noto **can** be seen over the fill, #287's check must also require a non-borderless
window, or the decision is reopened.
