# Runtime validation harness

Scripts that drive the real `Noto.exe` on a real desktop and check what only
a running app can show: which window is in front, which one has keyboard
focus, and where the window sits on screen. They complement the unit and
runtime tests. They do not replace them.

## Why the method matters

Windows lets a process call `SetForegroundWindow` only in certain cases. A
script that launches Noto as its own child, or that has just injected input,
often holds that right itself. Noto then "comes to the front" whether or not
its own code earned it. An earlier slice 4 campaign was contaminated this
way. This harness rules it out:

| Rule | How |
|---|---|
| Noto is not the harness's child | Every process starts through the running shell (desktop view `ShellExecute`), so its parent is `explorer.exe`. The parent is checked on every start. |
| The foreground comes from real input to another app | The target app is brought forward by a real click, then real typing. The typed token must appear in that app's text box. |
| Negative control | Immediately before and after every hotkey press, an unrelated process that has received no input calls `SetForegroundWindow` for whichever window is not in front. Windows must refuse it. If Windows grants it even once, the run is **INVALID**: exit code 2, whatever the checks say. Each press is bracketed because a refusal is not guaranteed (see *Known limitations*). The probe is started by the run's probe host, which the shell starts once before the run touches the desktop, never by the shell at the moment of the control; each control records the probe's parent and whose window was in front. |
| The harness needs no foreground rights | The harness never calls `SetForegroundWindow`. |
| Injection is fenced | Typing happens only while the target owns the foreground. It stops the moment the foreground changes. The activation chord is sent only while one of the run's own windows is in front. Clicks are refused unless the window under the point is the target. The only other keys sent are the shell's Win+Ctrl virtual-desktop hotkeys, which Windows consumes before any app sees them. |
| Isolated data | Every run gets a new root, `%TEMP%\noto-validation\<run>`. Noto always starts with `--data-root=` under it. Settings are written only to databases under it, and that path is asserted before every write. |
| Real data untouched | Before and after each run, the harness hashes the default `%LOCALAPPDATA%\Noto` folder in two views: its own, and a shell-started process's. On this machine those are different folders, because of package redirection. Any difference fails the run. |
| Fresh processes | Each Noto start must have a new pid, never seen earlier in the run, and must have been started by the shell. |
| Own virtual desktop | Each run works on a temporary virtual desktop. Afterwards it switches back to the original desktop and removes the temporary one. |
| Cleanup | Every process the run started is stopped, and the run checks that none are left. |

## Evidence kept per check

`Get-WindowEvidence` records each of these separately. A minimized or cloaked
window still reports `IsWindowVisible` = true, and a minimized window can be
the foreground window.

- `WsVisible`: the `WS_VISIBLE` style.
- `Minimized`: `IsIconic`.
- `Cloaked`: `DWMWA_CLOAKED`.
- `IsForeground`: the foreground window is Noto's main window.
- `KeyboardFocus`: the foreground thread's focus window has Noto's main window as its root.
- `Outer` and `Frame`: the window rectangle and the DWM visible frame, against the monitor's work area.

## Scripts

| Script | What it checks |
|---|---|
| `Invoke-HarnessSelfTest.ps1` | The method itself, with no Noto build. It checks shell launch and parent, fresh pids, the keyboard-established foreground (the typed token reaches only the intended window), that the negative control is refused, a positive control (real input *can* move the foreground), cleanup, desktop restore, and that real data is unchanged. Run it first. |
| `Invoke-CtrlNEmptyFolder.ps1 -NotoExe <exe>` | Ctrl+N on the note stack (#69, ADR-016 §5): in an empty folder it creates one note, editing, with focus in its editor; inside the editor it saves and creates exactly one more; with a card focused it creates exactly one more; on the folder list it still focuses the folder name box. |
| `Invoke-RecycleBin.ps1 -NotoExe <exe>` | Phase B5: deleting folders and the Recycle Bin, on its own seed (Work with two notes, Home, Empty). Delete on a folder asks first with Cancel focused; Escape and Cancel write nothing. A failed save keeps the stack, so no delete can follow unsaved text. The menu's Delete bins a folder and its notes under one timestamp, leaves the others untouched, keeps I7 and focuses the next folder. The bin lists entries with their state as help text. A note whose folder is binned offers Restore to only. Enter on a note it cannot restore in place writes nothing. Enter restores a folder with its notes. Delete permanently and Empty ask first: Escape or Cancel writes nothing, confirming purges. The empty state shows. Escape returns focus to the Recycle Bin button. The bin's controls are named. |
| `Invoke-NoteStack.ps1 -NotoExe <exe>` | The note stack (ADR-016), on 43 notes so the stack scrolls. Cards with no editor and focus on a card; Enter edits (one editor, named, focused, its exact text). Every way out of editing saves first: Escape, choosing another card, Ctrl+Alt+Up/Down, Ctrl+N, Ctrl+W, Back and closing; returning to a card shows its saved text, never a stale one. Scrolling to the end and back while editing keeps the unsaved text and saves nothing. A failed save (the note binned underneath) keeps the card editing with its text and a notice, the editor usable and no navigation, then saves once it can. Tab and Shift+Tab, Ctrl+Alt+Backspace, both context menus, Ctrl+, and back, Ctrl+N on the folder list, and the names of the editor, cards, folder, New note and Back. Moving (Phase B1): Ctrl+Shift+M on a card offers All folders without the card's own and moves it; the card menu's Move to lists the recent folder first; Ctrl+Shift+M from the editor saves the text first. Pin and fold (Phase B2): Pin and Unpin from the card and folder menus (first, stored, help text Pinned, focus follows); Ctrl+Alt+Left/Right fold and unfold the focused card or the editing one (saved first), with Shift every card, the card's name saying "Folded" after its title while folded (#201); editing a folded card unfolds it; pin and fold together; folding far down the scrolled stack keeps focus. Reorder (Phase B3): Ctrl+Alt+Shift+Up/Down on a card and from its editor (still editing, unsaved text kept), the menu's Move to top and Move to bottom, the pin boundary held with nothing written, edge moves disabled in the menu, and folders by key and menu with Ctrl+Down still entering. Drag and drop (Phase B4), with real pointer input (absolute mouse moves, fenced to Noto's window): a card dragged above another lands there and is focused; a drop where it was writes nothing; an unpinned card dragged above a pinned one is refused, nothing written, the stack snaps back; the card being edited moves and keeps its unsaved text; a drag far down the scrolled stack; a folder dragged above another and back; one click still edits a card. Keyboard and accessibility (Phase B6): holding Ctrl shows no automatic key-tip tooltip on either list (the pre-B6 build fails this, the negative control); Tab from a folder row reaches the Recycle Bin button and back; far down the scrolled stack, the focused recycled card's container carries its Folded help text. Case 47 (F6, #149): the card bar's Fold saves, folds and leaves the card being edited; its "+ 3 lines" pill, named "Unfold, 3 lines hidden", unfolds it with focus on the card; a folded one-line note shows no pill. Case 49 (#202): Alt+Shift+Left/Right fold and unfold a card and the one being edited, and Alt+Shift+Up/Down in the editor edit the previous and next card, the chords Narrator leaves to Noto. Announcements are not observable from the managed UI Automation client (NOT RUN). Case 50 (#190): the list bar's *More* menu folds and unfolds every card, and a double-click on a card that is not being edited folds it, while one inside the editor stays the editor's. Case 51 (#187): the + button's menu makes a note from the clipboard. Case 52 (#193): Ctrl+Shift+O switches between the last two folders, and Back's menu and chevron list the recent ones. Case 53 (#232): Duplicate on a card, Ctrl+Shift+D, and Duplicate on a folder. Case 54 (#242): *Sort by* in the *More* menu orders the cards by name, refuses a manual move and gives Manual back the order the user made. The editor's text is set through UI Automation. |
| `Invoke-MinimizedActivation.ps1 -NotoExe <exe> [-Edge Right,Left] [-Trials 3] [-Control]` | Docked on each edge, then minimized, then the hotkey. Noto must be restored, uncloaked, the foreground window, hold keyboard focus, and sit at exactly its docked rectangle. `-Control` runs a build that is expected *not* to restore, which shows the checks can fail. |
| `Invoke-Slice4Foreground.ps1 -NotoExe <exe> [-Trials 3]` | The #16 slice 4 cases: another app in front, already in front (since slice 5: the chord hides it), focus taken away, hotkey disabled, chord held by another process, malformed stored binding. It also checks that the chord is held while Noto runs and freed when it exits, and that no settings row changes. |
| `Invoke-ShowHide.ps1 -NotoExe <exe>` | #16 slice 5, the show/hide toggle: hide and show, the docked rectangle, foreground and keyboard focus after show, restore from minimized and from hidden-while-minimized, saving unsaved text before hiding (and staying shown when that fails), a tight burst of chords, a chord during a resize drag, during shutdown and during startup, a chord from another virtual desktop (hidden: shown on the current desktop; shown: Windows switches back), the taskbar button, and Alt+Tab through the real switcher (run last, because an injected Alt press can unlock the foreground). Closing is `Invoke-EditorSaveOnClose.ps1`. |
| `Invoke-Drawer.ps1 -NotoExe <exe>` | #16 slice 6, the drawer (ADR-007 §4, *The drawer*). Topmost while shown, checked by the window's style and by `WindowFromPoint` over a maximized window and over borderless full-screen windows. Putting it away: `Ctrl+W` on each surface; Escape in each of its four behaviours on each surface, and in an inline input; losing activation to another application (a click, the desktop, a virtual-desktop switch, a newly launched application in 5 rounds, Alt+Tab), with the setting on, off, and pinned. Never hidden in the foreground: a hidden Noto that is the foreground window or holds keyboard focus fails wherever it is checked, including 7 Alt+Tab rounds whose landing Windows decides. A refused foreign foreground request at a hidden or minimized Noto must leave it so (6 rounds); a click on a minimized Noto's taskbar button, an activation that lands, restores it (3 rounds). Taskbar clicks and injected Alt release the foreground lock, so those scenarios run after every bracketed claim. Every hide saves first; a failed save keeps Noto shown. Noto's own context menu is not a deactivation, and neither is an inner-edge drag or a minimize. The pin works by keyboard and is never stored. Noto's `Noto.Workspace` diagnostics are read from the debug-output channel. Virtual desktops run last, because the injected Win+Ctrl chords can unlock the foreground. |
| `Invoke-SingleInstance.ps1 -NotoExe <exe>` | A17, single instance (ADR-013). A second launch is caught the instant it appears and watched to the end: exit code, every window it showed, any message box. Noto's own `Noto.Instance` diagnostics are read from the debug-output channel. The key, mutex and pipe are probed by name, from the harness's own computation of the key. Covers: one owner; a handoff that brings the owner forward (hidden, minimized, behind another app, on another desktop) and never hides it; no database access by the second launch; malformed, oversized, wrong-version and unknown-kind requests rejected; clients the pipe's ACL must refuse; a launch during startup; five launches at once; a launch during shutdown, which waits then takes over (the owner's UI thread is frozen the instant shutdown begins); a killed owner; an unreachable owner, which gives up after about 5 s; pipe squatting; and a foreign pipe server refused by Noto's own client. Launches model the user: a real click on the desktop first, so the shell is in front. |
| `Invoke-SingleInstanceElevated.ps1 -NotoExe <exe>` | A17 scenario 23, the elevated launch. **Needs one UAC approval** from the person at the machine. Only `helpers/elevated-launch.ps1` runs elevated. With no owner, the elevated Noto must be refused (message box, exit 3, never owns). With a normal owner, it must hand off (exit 0). A declined prompt makes the run INVALID. |
| `Invoke-Automation.ps1 -NotoExe <exe>` | #192, the `noto://` link and the command line (ADR-022). Noto is started by the shell with the switches and with a bare `noto://` argument, as Windows passes a link; the scheme itself is never registered, and the current user's `noto` key is checked unchanged. A first start (`--new-folder`, then a bare link) does its request once the folder list has loaded; a second start hands it off over the activation pipe (exit 0, no window, traced `kind=Uri`) and the owner does it: a note with its exact text in a folder named by name, a decoded two-line link's note, a folder, a minimized owner restored with a folder open, the folder list, a folder by its id, Search with a query in its box, and script-like text stored as text. An unknown verb, an unknown parameter and a switch with no value are each a plain launch (`kind=Activate`), the refusal traced by its reason, and nothing is written. Run on a frozen Release build. |
| `Invoke-Tray.ps1 -NotoExe <exe> [-ExplorerRestart]` | #16 slice 7, the tray and the application's lifetime (ADR-014). Settings... (Slice 1) shows a hidden Noto with Settings open. Exactly one icon, by its window and id and in the overflow, and one visible Noto window. Selecting the icon (a click, Enter, Space) while hidden, minimized or behind another app is a launch: shown, restored or brought forward, in front and focused. Opening the overflow over a shown, unpinned Noto hides it first (measured), and the click then shows it: the icon never hides Noto. A double click shows it once. The menu's rows in each state, read from the menu itself; dismissing it by Escape or a click elsewhere leaves nothing changed and no Noto window in front. Show, Hide (saving first; a failed save keeps Noto shown), Keep Noto open (the header follows; a relaunch starts unpinned) and Quit (icon, mutex and pipe gone; unsaved text saved; a failed save keeps Noto open and shows it; Quit again discards). `TaskbarCreated` re-adds the icon and changes nothing else. The session's end through Restart Manager: clean, unsaved text saved, a failed save refused; one shutdown and one release each time. A second launch while hidden; a relaunch after Quit; a click on the icon the moment it appears. `-ExplorerRestart` adds a real Explorer restart, run last. |
| `Invoke-Motion.ps1 -NotoExe <exe>` | Slice 1.3 and F2 (#145), motion. Reads Windows' animation effects setting (never changes it) and proves that path: the drawer enters over 167 ms (start, then done) or is shown at once; the window's frame is docked and identical at every sample through the transition; on hide the drawer leaves first, over 83 ms, and the window is hidden only when it has (or at once, with effects off); a show during the hide reverses it and nothing is hidden; a surface enters forward and back. Case 7, in Light and Dark (Noto restarted for each): three screen points, the drawer's far side, its outermost column and its top rows (where a framed window drew an outline and a light top strip, #145), each read as fast as the screen allows through a show and a hide, are only ever the desktop behind or the drawer's own colours, in that order and back; a white or black fill (an empty frame) or a frame line drawn before the drawer arrives fails it, and a read too slow to tell (under 10 samples) is INVALID. Case 8, in Light and Dark: a start, read on the screen from just before it to 4 s after, shows only the desktop, then the drawer sliding in (Noto traces `presented reason=drawn`); a window shown before it is drawn (black, with a frame line) fails it. Run on a frozen Release build. |
| `Invoke-Visual.ps1 -NotoExe <exe>` | Visual acceptance, Light and Dark: the top edge, folder rows and the selected state, the cards' rhythm, the type hierarchy, the edited card's edge, the Settings controls' right edge, and every surface captured for review. Case 14 (F2): in each theme, a folder's context menu and a Settings drop-down list are drawn in that theme, read off the screen, since the window's content is pinned Dark and the chosen theme is set on the drawer below it. Cases 15-18, per theme: a coloured card is tinted off an uncoloured one (F7), a `#rrggbb` code shows a swatch and UI Automation reads the text as written (F14), *Note colour style* Bar keeps the edge marker without the tint (#191), and *Line height* and *Paragraph spacing* Relaxed make a card taller and Normal gives back the old height (#234). Run on a frozen Release build. |
| `Invoke-CrashLoop.ps1 -NotoExe <exe> [-DebugExe <Debug exe>]` | F16 (#10), crash-loop detection. With the data root's `failures.txt` seeded with three failures, each five seconds after a start, in the last few minutes: a start asks (a Windows message box, read and answered through UI Automation's raw view and `BM_CLICK`, never a key or a pointer) and shows no workspace; No ends it and the record stays; Yes clears the record and the workspace is shown; a `--login` start shows nothing at all and ends, logging `CrashLoopStopped` with `login:true`. With `-DebugExe`, a fault injected soon after a start is recorded as one line, a few seconds after it. Run on frozen builds. |
| `Invoke-ShellDrops.ps1 -NotoExe <exe>` | #31, drag and drop from Windows' own sources: real mouse drags that start on an Explorer window of the run's own (one file; two selected, one result), a desktop icon of the run's (not run when the desktop's icons are hidden), and Edge started as a guest with a profile of the run's, deleted after (a picture from a page becomes a picture note; a selected word dropped into the note being edited is added). Each drag is refused unless the window under each end is the source and Noto. Noto traces the formats each drag offers (`Noto.Drop enter formats=`). Run on a frozen Release build. |
| `Invoke-Narrator.ps1 -NotoExe <exe>` | #161 §1, by Narrator itself: Narrator started for the run and stopped before the run leaves its desktop; after each step its last spoken phrase is copied (Narrator key + Ctrl + X) and checked: N1 folder rows, "Pinned" said with the row, N3 cards, "Folded" and the lines it hides said with the card (#201), N4 fold announcements by Alt+Shift+Left/Right (Narrator takes Ctrl+Alt+arrows, #202), N5 the editor, N9 Search's result line, N10 a setting. With Narrator on, focus goes back to Noto through UI Automation (a click no longer hands the foreground over). The clipboard is restored. Run on a frozen Release build. |
| `Invoke-DockSpike.ps1` | #153 spike: an application desktop toolbar of the spike's own (`helpers/appbar-spike.ps1`), docked to the right edge, ends four ways (`ABM_REMOVE`, killed, FailFast, exit without removing); passes when the work area is whole again within 60 s, and checks it is as before the run. Not Noto. |
| `Invoke-DropImport.ps1 -NotoExe <exe>` | F9 (#152), drop to import. Real OLE file drags (`helpers/drop-files.ps1`, a file list as Explorer gives): a Markdown file with a picture beside it, a text file, a picture and a `.docx` on a folder's stack become three notes first in it, in order, the picture's titled by its name; one result, the `.docx` named on the notice line, Undo offered, two pictures kept, every dropped file's bytes and time unchanged. Undo moves the three to the Recycle Bin and says so. A `.docx` alone imports nothing and says why. A file dropped on another folder's row becomes a note there. With *Move imported files to the Windows Recycle Bin* off (the default) the dropped file stays where it was; turned on, a file the harness made goes to Windows' Recycle Bin and the notice says so, and that one item is then removed from the bin, no other (#267). Explorer, the desktop and a browser as the source are the owner's check (#31). Run on a frozen Release build. |
| `Invoke-AutoBackup.ps1 -NotoExe <exe>` | F15 (#15), automatic backups. With eight older automatic backups, a backup taken before a restore and one the user saved in the data root's `backups`, a start writes a new automatic backup within its first check (30 s), a whole Noto backup (its manifest and database inside); the seven newest automatic backups remain and the other two files are untouched. A second start the same day writes none; with *Back up automatically* off, a start writes none. At every 15 minutes and a newest backup 20 minutes old, a start writes one and keeps the older (#199). With a backup folder chosen, the backup goes there and the data root's `backups` gets none (#233). About 3 minutes. Run on a frozen Release build. |
| `Invoke-Settings.ps1 -NotoExe <exe> [-RealRegistry] [-Only 1,2,...]` | Slice 1, the settings surface. Ctrl+, from every surface, the header button and Back; Escape returns to the surface it was opened from with focus restored, and the editor's unsaved text intact. Keyboard only: Tab visits every control in visual order, Space toggles, Alt+Down/Down/Enter changes a ComboBox. Each setting changed through the UI with its live effect: the theme (the framework's ActualTheme, a screenshot each), the side (re-docked at once), Escape's four behaviours, hiding on deactivation, single-click opening (real clicks, a double click opens nothing it was not aimed at), the shortcut on and off (the chord released and held; held by another process: refused and announced, the choice kept), Start with Windows read from Windows (a write round trip only with `-RealRegistry`, snapshotted and restored), and the data folder opened in Explorer. Rebinding (case 14): the recorder suspends the current chord, a new chord registers before the old is released and works, a chord another process holds (a separate holder process) is refused with the old chord still working, Escape and losing activation give the chord back, and a restart keeps the new binding. A restart keeps every value in effect from the first frame; unreadable rows read as defaults and are left alone; the database holds no undeclared key. Layout (case 15, #144): no setting reaches under the scroll bar, and each drop-down's open list lines up with its field. The note text (case 16, #154): a font and size chosen in Settings are stored and shown on a card, as UI Automation reads them; Ctrl+= on the note list and Ctrl+- in the editor step the size, stored and shown. The three optional global shortcuts (cases 17-19: new note, note from the clipboard and Search, #156-#159): off by default, registered when turned on, and from another app each brings Noto in front doing its job; recording the show and hide chord for another action is refused by name. Where a new note goes (case 20, #188), the change-side and keep-open shortcuts (case 21, #198) and opening the last folder at start (case 22, #193). Hot Side (case 23, #185): off by default with no pointer hook; on, the hook is installed at once and the real pointer resting at the docked edge (absolute moves, never a click, only on Noto's display) shows a hidden Noto; off, the hook is removed and the same rest leaves it hidden. The Open Bar (case 24, #185 part 2): off by default with no bar window; Always shown creates it, hidden while Noto is shown and at the docked edge (narrow, part of the edge's height) while Noto is hidden; one real click on it, only while the pointer is over it, shows Noto docked; Off destroys it. Ask which folder (case 25, #243): the new-note shortcut first shows a chooser, recent folders first, filtered by typing, and Enter makes the note there while Escape makes none. Ctrl+Enter hides Noto (case 26, #255): off by default and Ctrl+Enter on a card edits it as before; on, Ctrl+Enter on a card hides Noto, and in a note on plain text hides it with the typed text saved. Run on a frozen Release build. |
| `Invoke-LoginStart.ps1 -NotoExe <exe> [-RealRegistry]` | Run at login (#94, ADR-015). Three `--login` starts, each watched from before it begins by a desktop-wide window-show hook and a foreground sampler: no window of Noto may be shown, uncloaked or in front at any moment, and the data root and the tray icon must be its own. The first hotkey after a login start shows the workspace docked, in front and focused with its folders loaded; a restore after minimizing re-docks; a tray click and a plain second launch (after a real desktop click) show it as a launch. `--login` while an owner runs, shown or hidden, exits without a handoff and leaves the owner untouched. The tray's Start Noto with Windows row is read from the menu itself and must match Windows' registration. Quit of a login start never shown exits cleanly. `-RealRegistry` adds the one approved round trip on the real `Run\Noto` value: the prior `Run` and `StartupApproved` state is snapshotted first and restored in `finally`, and `StartupApproved` must stay byte-identical. It runs through `Invoke-InShell.ps1`, and first proves its registry is the real hive: a scratch value it writes must be seen by a process the shell starts, or the run is INVALID before anything is touched. Each readback and the restore are also checked in that real view. |
| `Invoke-Performance.ps1 -NotoExe <exe> [-Runs 5] [-IdleSeconds 60] [-NoteCount 1000] [-SaveRuns N]` | The performance baseline (#11), timed from outside the process, on a store of `-NoteCount` notes in 20 folders. **Cold:** the run's first start, from a copy of the build made with unbuffered I/O (`robocopy /J`), so none of Noto's files are cached: a first start after an install or update, antivirus scan included. **Warm starts:** process creation to the window visible, the folder list populated, the hotkey registered (`Noto.Hotkey registered`) and the tray icon added (`Noto.Tray added`). **`--login` starts:** to the hotkey registered and the tray added, never a window; in all but the last, the chord is pressed the moment the hotkey is registered and timed to the window shown (first chord served: the hotkey responding). The hotkey from hidden to shown and in front. Idle CPU, working set and private bytes, hidden and shown. A short and a ~100 KB note: opened from the list (editor present, text loaded) and saved by the hotkey hide: timed to Noto's `Noto.Save completed` trace (written once the save has returned from the database; its `ms=` is the save's own duration), with the row in the database checked as well. `-SaveRuns N` measures N saves of each note. Writes `performance.json`; the recorded baseline and the budgets are in `docs/architecture/quality-gates.md`. Takes about 5 minutes. Needs a build with `--login` (#94): without it the login stage fails. Uses no negative controls, so its summary reads `refused 0/0`. |
| `Invoke-Campaign.ps1 -NotoExe <exe> [-Only names] [-From name] [-Until HH:mm] [-ExpectSha <sha>] [-DryRun] [-ResultsRoot dir]` | Runs the harnesses above one after another on one build, unattended (see *Running the whole campaign*). Not a harness: it checks nothing of Noto itself. |
| `Invoke-EditorSaveOnClose.ps1 -NotoExe <exe>` | Unsaved editor text when the window closes: saved and exits; a clean editor exits untouched; a failed save cancels the close and keeps the text and notice; a second close with the same text discards and exits; text edited after a failure is a new first attempt; closing from the note or folder list is unaffected. The editor text is set through UI Automation, so nothing is typed into the editor. |
| `Invoke-Baseline.ps1 -NotoExe <exe> [-Repeat 5] [-Notes 10000] [-Only 1,5] [-Sizes 50,100]` | The v0.1 release baseline (performance and stability slice). Two deterministic data roots: S (5 folders, 50 notes) and L (`-Notes` notes in 100 folders, a 500-card folder, notes of 5 to 250 KB, a note of 20 real pictures, a Recycle Bin, pinned and folded notes). Times are Noto's own traces (`Noto.Folders shown`, `Noto.Stack shown`, `Noto.Editor rendered/change/left`, `Noto.Search results`, `Noto.Editor images drawn`, `Noto.Save completed`) and the latency from the key to them: cold and warm start, the hotkey, folders of 500 and ~100 cards, scrolling 500 cards, the editor at each size (open, type, format, save, paste over all, leave), search on 10,000 notes per keystroke, pictures opened, pasted. Resources after each stage. Writes `baseline.json`; the budgets are in `docs/architecture/quality-gates.md`. Shared helpers: `helpers/bench.ps1`. |
| `Invoke-Stability.ps1 -NotoExe <exe> [-Cycles 20] [-Toggles 100] [-Switches 60] [-Kills 5]` | The v0.1 stability campaign: open/close, open-edit-save-close (every edit in the database), hide/show, note and folder switching across 5 KB to 250 KB notes, search while typing, pictures, and Noto killed while editing then started again (database intact, autosaved text kept). After every step the window must answer within 2 s (a hang fails the run); resources sampled throughout; the Application log's crash events for Noto counted. Writes `stability.json`. |
| `Invoke-Install.ps1 -Setup <old Setup.exe> -Upgrade <new Setup.exe>` | The installer (ADR-008), for real. Run through `Invoke-InShell.ps1 Invoke-Install -Arguments "..."`: Setup writes the Apps entry to the user's hive. Two installers from `tools/packaging/New-Release.ps1`, started by the shell, silent, into the run's folder (`--installto`); Noto is started by the harness on an isolated data root (a silent Setup starts nothing). Clean install (the folder, version, Apps entry, Start menu shortcut and its identity; an ordinary start writes nothing to Velopack's log), notes added, the later installer while Noto runs (Noto ended, new version, notes intact and shown), `Run\Noto` for the installed copy, then uninstall as Settings › Apps runs it (folder, entry, shortcut and `Run\Noto` gone; data root and notes kept), and no unused Windows App SDK library carried. INVALID if a Noto.App entry, shortcut, default install folder or `Run\Noto` exists before. `Run`, `StartupApproved`, the Apps entry and the shortcut are restored in `finally`. |
| `Invoke-Welcome.ps1 -NotoExe <exe>` | The welcome (ADR-021), each case on a data root of its own. A new workspace opens with it (Step 1 of 4, focus on Next, no Back, owed in the database); Enter walks the four steps by keyboard alone; Shift+Tab and Enter go back; Tab leaves it and returns (no trap); Get started ends it on the folder list (Completed) and it is not shown again; Settings > Help > Show tour reopens it and Escape returns to Settings; Skip and Escape end it (Skipped) for good; a start killed with it open shows it again; an existing workspace from a Noto without the welcome never shows it; every step captured in Light and Dark and checked to fit the window. **Every other run:** `Start-Noto` on a new data root presses the welcome's Skip through UI Automation (no keys), and stops the run if a new data root does not show it; `-KeepWelcome` keeps it. |
| `Invoke-Editor.ps1 -NotoExe <exe>` | The markdown editor (ADR-017), 27 cases on a folder of realistic notes and four long ones (5 to 100 KB). Cards render without markup; Enter edits one editor named "Note content"; markup hidden and formatting shown; typing adds exactly what was typed; bold on a selection, undo and redo; lists continue and end, Tab and Ctrl+] nest; Alt+Up/Down move a line; a task's checkbox toggles by click; paste as plain text, as Markdown from a browser's HTML, and as a fenced block when *Paste code as a code block* is on (#187); autosave after a second; Ctrl+Shift+T clears checked tasks in one undo step (F19); the formatting toolbar (F8); the Code mode (#195); Ctrl+\ clears formatting (#235); a checked task moves to the bottom when that setting is on (#244). Light and Dark, and Noto's own load and keystroke costs per note size. Run on a frozen Release build. |
| `Invoke-Images.ps1 -NotoExe <exe>` | Pictures (ADR-019), 18 cases, the pictures drawn by the script in pure red so screenshots find them. Drawn below their line on cards and in the editor, fitted and never enlarged, a missing or unreadable file said; not in the accessibility tree, the caption is; a pasted, copied or dropped picture kept and written on its own line, one undo; files no note refers to swept after a week; Copy picture (D32); a dropped text file as a shortcut or as its text (#196); Space on a card previews its pictures, Right moves on, Escape closes with focus back, and Space in the editor on plain text types a space (#268). Clipboard restored. |
| `Invoke-Links.ps1 -NotoExe <exe>` | Links (ADR-019 §1-§3), 10 cases. A card's link opens on a click, the editor's on Ctrl+Enter and Ctrl+Click (a plain click only places the caret); a link to a program asks first with Cancel the default; a gone target and a refused scheme (`javascript:`) say so and open nothing; bare addresses are links; a web address pasted over a selection links it; copied files and folders paste as links; a double-click on a file shortcut opens it once through the same checks (#196). No web address is opened and no browser started. |
| `Invoke-Search.ps1 -NotoExe <exe>` | Search (ADR-018), 13 cases, on a seeded workspace and an Archive of 3,000 notes. Ctrl+F from every surface, results as you type with the count announced, Down and Enter open a note with the caret at its match, a folder offered first, scope narrowed to a folder, the empty and no-result states, an apostrophe and FTS5 syntax as plain text, Ctrl+C and Ctrl+Shift+C copy and hide Noto, the cost of each keystroke, Light and Dark; Ctrl+R on a note without a link launches nothing and Ctrl+Click enters its folder (#197). No link is launched. |
| `Invoke-Portability.ps1 -NotoExe <exe> [-Notes 2000] [-Folders 20] [-Pictures 150]` | Backup, restore, export and import (ADR-020), 14 cases, through Windows' own file dialogs, on 2,000 notes and 150 one-megabyte pictures. A backup's manifest counts the workspace; an export is every note as Markdown, byte for byte; an import adds beside what is there; a damaged, newer or foreign file is refused with nothing changed; Restore asks first with Cancel focused, replaces everything and restarts, backing up what was there; a backup cancelled leaves no file; a folder exports from its menu; a missing picture is said on export and on import; a restore interrupted at start rolls back. Timings recorded. |
| `Invoke-ExitCycles.ps1 -NotoExe <exe> [-Cycles 20] [-ExitBudgetMs 3000] [-TypeChars 60]` | Noto exits, every time (R17): start, show, edit a card, type, format, close, repeated, half the cycles closing while still editing and half with a debug-output reader attached. Passes when every exit ends within the budget with code 0; a close over budget writes a full dump. |

## Prerequisites

- Windows 10 or 11 with virtual desktops, in an interactive, unlocked session.
  A lock screen, a minimized RDP window or a UAC prompt blocks input.
- PowerShell 7.4 or later, with `pwsh.exe` on `PATH`, because the shell starts
  it by name. The settings helpers load `Microsoft.Data.Sqlite` (net8.0) from
  the Noto build output.
- The .NET SDK in `global.json` (9.0.205, or a later one: it rolls forward to the
  latest major installed), to produce `Noto.exe`.
- Nothing may hold Ctrl+Alt+Win+Space. Close any running Noto first. The runs
  check this and refuse to start otherwise.
- Hands off mouse and keyboard while a run is in progress (about 1–3 minutes;
  the performance baseline about 5).
  The run switches to a temporary virtual desktop and back.

## Running from a clean checkout

```
dotnet build Noto.sln -c Release
pwsh -NoProfile -File tools/validation/Invoke-HarnessSelfTest.ps1
pwsh -NoProfile -File tools/validation/Invoke-MinimizedActivation.ps1 -NotoExe src/Noto.Windows/bin/Release/net9.0-windows10.0.19041.0/win-x64/Noto.exe
pwsh -NoProfile -File tools/validation/Invoke-Slice4Foreground.ps1 -NotoExe src/Noto.Windows/bin/Release/net9.0-windows10.0.19041.0/win-x64/Noto.exe
```

To compare two builds, for example a fix against `main`, copy each build's
output folder somewhere else and pass each `Noto.exe` in turn. Add `-Control`
for the build that is expected *not* to restore.

Exit codes:

- `0`: all checks pass.
- `1`: a check failed.
- `2`: invalid. A control failed or the run aborted, so it proves nothing.

Each run writes `results.json` to its run root under `%TEMP%`. It includes
every negative-control result, and a `Machine` block written at the run's start: the number of displays, each one's
bounds and DPI, the Windows build and the Noto exe's product version (recorded when the run is created or, for
a harness that gives no exe to `New-ValidationRun`, at its first `Start-Noto`). `Get-ValidationSummary` (in the
module) turns one into an object or a Markdown table row. Nothing is written into the repository.

## Running the whole campaign

`Invoke-Campaign.ps1` runs the harnesses in a fixed order, one at a time: `selftest` (`Invoke-HarnessSelfTest`),
`showpath`, `features`, `sweep`, then `performance` last. `-Only` takes harness names (`Settings` or
`Invoke-Settings`) or group names, `-From` starts at a harness, `-Until 06:30` stops it starting another at that time
(a harness already running finishes), and `-DryRun` prints the plan and every preflight verdict and runs nothing: it
never starts Noto or a harness, sends no input and does not touch the desktop.

```
pwsh -NoProfile -File tools/validation/Invoke-Campaign.ps1 -NotoExe <exe> -ExpectSha <commit> -DryRun
pwsh -NoProfile -File tools/validation/Invoke-Campaign.ps1 -NotoExe <exe> -ExpectSha <commit> -Until 06:30
```

- **Preflight**, once before it starts and again before every harness: no ChatGPT, Codex or CUA process, no Noto, no
  Narrator, no running Codex sandbox service, the session unlocked, no other harness running, the exe present and,
  with `-ExpectSha`, its product version carrying that commit; the timing harnesses (Motion, ExitCycles, Stability,
  Baseline, Performance) also need AC power. It refuses to start if the preflight fails for what it would run (exit
  3). It never stops anyone's process or service: close them yourself. A harness whose preflight fails later is
  recorded NOT RUN.
- **INVALID** (exit 2) is discarded and run once more, as above; the summary keeps the first attempt's reasons. A
  harness that outlives its timeout (a ceiling per harness, `-TimeoutMinutes` overrides) is killed with its process
  tree, recorded TIMEOUT and not rerun; a script that died before judging anything is recorded ERROR.
- **Cleanup**: a killed harness cannot run its own `finally`, so the campaign stops every process whose command line
  names a run folder the harness created (Noto, the target apps, the probe host) and any Noto started from the exe,
  and steps the virtual desktop back to the one it was on. It does the same check after every harness and notes what
  it had to clean up.
- **Resume**: `campaign-state.json` in `-ResultsRoot` (default `%TEMP%\noto-campaign`) records each result against
  the exe's path, product version and file hashes and `-ExpectSha`. A rerun on the same build skips what passed;
  `-NoResume` runs everything.
- **Output**: a table on the console and `campaign-<stamp>.md` (harness, verdict, exit, seconds, checks, failed,
  invalid, controls refused, tries, evidence path, then the failed checks and notes), re-written after each harness,
  and one log per attempt. Exit 0 all passed, 1 a failure, timeout or error, 2 an INVALID the rerun did not clear, 3
  refused to start, 4 stopped early (`-Until` or a failed preflight) with nothing worse.

Not run by it: `Invoke-Install` (needs two installers), `Invoke-SingleInstanceElevated` (needs a UAC approval),
`Invoke-DockSpike` (not Noto), and `-RealRegistry` runs (they go through `Invoke-InShell.ps1`).

## Hiding on deactivation (#16 slice 6)

Noto now hides when activation moves to another application, by default. The
harnesses that validate other contracts need a Noto left shown behind another
window — the toggle's background case, the Alt+Tab walk, a launch that brings a
background owner forward, the two closes of #86 — so `Invoke-ShowHide.ps1`,
`Invoke-SingleInstance.ps1` and `Invoke-EditorSaveOnClose.ps1` turn
`workspace.hide-on-deactivation` off in their isolated roots, as do
`Invoke-Automation.ps1`, `Invoke-Narrator.ps1`, `Invoke-Performance.ps1`,
`Invoke-ShellDrops.ps1` and some cases of `Invoke-Tray.ps1`. The default, on,
is validated by `Invoke-Drawer.ps1`; `Invoke-MinimizedActivation.ps1` and
`Invoke-Slice4Foreground.ps1` run with it on.

## Known limitations

- **The negative control is not always refused.** A shell-started probe that
  had received no input was sometimes granted `SetForegroundWindow`.
  - *Seen first:* the probe targeted a window that had never been activated,
    such as one shown with `SW_SHOWNOACTIVATE`, and it was the first probe of
    its run. After one real activation, probes at those windows were refused.
  - *Seen since (2026-10-05):* the self-test's probes were granted right after
    a session unlock, although both of its windows had been activated. In two
    of three Slice 4 runs on `6917692`, the first probe, aimed at the
    just-launched Noto, was granted. Both kinds of run were valid when
    repeated.
  - *Cause:* not established. The earlier "never-activated window" explanation
    does not cover the later cases.
  - *Seen 2026-10-12:* three grants in four campaigns, each right after the
    shell itself had activated Noto or launched something, to a probe the shell
    had just started. In an A/B on the same sequences, a shell-started probe was
    granted once in 56 trials (after the shell activated Noto) and a probe the
    run's probe host started was granted in none of 55; the host itself was
    refused all 57 times it asked. The rates are too low for that difference to
    be significant. Probes have come from the probe host since, so the shell is
    no longer in a probe's ancestry; a grant is still INVALID.
  - *What it means for results:* any grant makes the run INVALID, and an
    INVALID run proves nothing. Only runs in which every control was refused
    count, so a run that fails this way is repeated, never averaged in.
- **A launched window does not always take the foreground itself.** With the
  foreground lock enforced, a shell-started GUI process whose console is hidden
  from the start (`SW_HIDE`) was never brought in front. Started normally, the
  new console's host window (Windows Terminal, another process) takes the
  foreground for a moment, which is the route the drawer's scenario 18 uses. It
  records each launch's foreground chain on a background thread.
- **The tray icon starts in the overflow** on Windows 11. The harness opens it with a real click on the taskbar's
  "Show hidden icons" button and finds Noto's icon by UI Automation; no setting is changed to put the icon on the
  taskbar. A shown, right-docked Noto is topmost and can cover the overflow, so while Noto is shown the icon is
  reached by UI Automation focus and a real key to the shell. A real logoff, shutdown or restart cannot be driven
  from inside the session: Restart Manager, the route an installer uses, stands in for it. `-ExplorerRestart`
  ends and restarts the user's shell; it runs last, and only when asked for.
- **A real sign-in cannot be driven from inside a session.** `Invoke-LoginStart.ps1` starts Noto from the shell
  with `--login`, as Explorer starts a `Run` entry, and validates the registration itself only with
  `-RealRegistry`, which touches the user's real `Run` key once and restores it. Windows' Startup apps setting
  (`StartupApproved`) is never written, so the turned-off-in-Windows state is validated on a scratch key by
  `LoginStartupTests`, not on the real one.
- **A packaged host virtualizes the registry.** A terminal, editor or agent installed as an MSIX package gives the
  processes it starts a private copy of HKCU writes: there, a harness's write or "restore" never reaches the user's
  hive, and a value it once deleted stays hidden from it even after Noto writes it for real. `Invoke-InShell.ps1`
  runs a harness in a process the shell starts, as Noto itself is started, and `-RealRegistry` refuses any other.
- Only the displays attached during the run are tested. To test a
  multi-display layout, the displays must be connected.
- Keyboard focus is read from `GetGUIThreadInfo`, which names the window that
  receives keystrokes. The harness does not type into Noto to confirm it:
  editor typing tests are out of scope.

## Files

- `Invoke-HarnessSelfTest.ps1`: the smoke test of the method.
- `Test-ProcessIdentity.ps1`: the regression check, with no desktop, that a reused pid is a new process: one the run has seen counts only if it started before the launch or wait.
- `Invoke-Campaign.ps1`: the campaign runner (see *Running the whole campaign*).
- `Invoke-InShell.ps1`: runs a validation script in a process the shell starts, so it sees the user's real registry. `-Arguments` passes a harness's own parameters (`Invoke-Install`).
- `NotoValidation.psm1`: the shared module (interop, shell launch, guarded input, evidence, data isolation, desktop, cleanup, run summaries). `Enter-TempDesktop` retries its Win+Ctrl+D up to 3 times, 2 s apart, before the run is INVALID.
- `helpers/target-app.ps1`: the other app, a window with a text box that reports what is typed into it.
- `helpers/foreground-probe.ps1`: the negative control; it records its parent and the windows in front before and after.
- `helpers/probe-host.ps1`: the run's probe host, which starts every negative-control probe.
- `helpers/hotkey-holder.ps1`: another process holding Ctrl+Alt+Win+Space.
- `helpers/fullscreen-app.ps1`: a borderless full-screen window, optionally itself topmost (Invoke-Drawer.ps1).
- `helpers/single-instance.cs`: the single-instance probes, shared by both A17 scripts (key, mutex, pipe, raw requests, restricted clients, debug-output reader, squatter).
- `helpers/elevated-launch.ps1`: the only script that runs elevated, through UAC, for scenario 23.
- `helpers/realdata-probe.ps1`: fingerprints the real data folder from a shell-started process (names, sizes and hashes only).
- `helpers/registry-probe.ps1`: lists one HKCU key as a shell-started process sees it (read-only).
- `helpers/explorer-windows.ps1`: counts, and with `-Close` closes, the Explorer windows showing a folder, in a process of its own.
- `helpers/recycle-bin.ps1`: counts, and with `-Remove` removes, the one Recycle Bin item the harness itself recycled (`Invoke-DropImport.ps1`, #267).
- `helpers/drop-files.ps1`, `helpers/appbar-spike.ps1` and `helpers/bench.ps1`: the OLE file drag, the dock spike's toolbar window and the timing code shared by `Invoke-Baseline.ps1` and `Invoke-Stability.ps1`.
