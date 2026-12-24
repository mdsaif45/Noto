# Settings in its own window: plan

**Status:** Accepted 2026-12-15: the owner accepted every recommendation in section 8 (D1 to D8). Built as one slice (S1 to S5); built, not runtime-validated. The ADR amendments are in ADR-007 ("The Settings window"), ADR-011, ADR-014 and ADR-021. Section 10 lists where the build differs from this plan.
**Date:** 2026-12-15
**Issue:** [#386](https://github.com/mdsaif45/Noto/issues/386).
**Amends (when accepted):** ADR-007 (the drawer, Escape, deactivation), ADR-014 (tray), ADR-011 (surface headings), ADR-021 (Welcome).
**Method:** a read-only review of `SettingsPage`, `MainWindow`, `App`, the window and presence code, every entry point, the guard
tests, the validation scripts and the docs, set beside a hands-on study of LedgeNotes' Settings window. Nothing was built or
run. Items marked *unverified* need a measurement before they are relied on.

---

## 1. What the owner asked for

Move Settings out of the drawer into a separate, normal window, as LedgeNotes does.

LedgeNotes (observed by hand): a separate 776 x 579 window titled "LedgeNotes Settings" with the app icon and the usual
buttons; a left list of eight pages, each an icon and a label, the selected one a filled accent pill; one scrolling page on the
right with a large title and grouped cards (label and grey description on the left, the control on the right); every change
applies at once, with no Save button; Ctrl+, opens it from the panel and the main window; the tray and the panel's menu open
it; closing it keeps it in the window list.

```
 Today (Noto)                         Target
 ┌────────────┐                       ┌────────────┐   ┌──────────────────────────┐
 │ drawer     │                       │ drawer     │   │ Noto Settings        _ □ x│
 │ ┌────────┐ │  Settings is a        │ (stays as  │   ├─────────┬────────────────┤
 │ │Settings│ │  surface INSIDE it,   │  it was)   │   │ General │ Page title     │
 │ │ one    │ │  one long scroll,     │            │   │ Sidebar │ ┌────────────┐ │
 │ │ scroll │ │  Back button          │            │   │ Appear. │ │ row  [ctl] │ │
 │ └────────┘ │                       │            │   │ Editor  │ │ row  [ctl] │ │
 └────────────┘                       └────────────┘   │ ...     │ └────────────┘ │
                                                       └─────────┴────────────────┘
```

---

## 2. Where Noto stands

- **One window.** `MainWindow` is the only `Window` in the product. `App` holds one `_window`, one coordinator, one docked
  subclass, and one `Closed` handler that ends the process (`ReleaseResources`, then `TerminateProcess`). A Settings window
  would be the first second window. Nothing creates, themes, centres or tracks a normal window today.
- **Settings is the drawer's fourth surface.** `SettingsPage` is one `UserControl` (about 1,400 lines of XAML, about 70
  settings in eight sections: General, Sidebar, Appearance, Importing, Shortcuts, Data, Export pictures, Help), built in code
  by `MainWindow.OpenSettings`, added beside the other surfaces, and removed on close so it costs nothing while closed.
- **The page itself is reusable.** It has a parameterless constructor and gets everything from one `SettingsContext` record
  plus three events (`Imported`, `WelcomeRequested`, `BackRequested`). It uses only app-level styles and its own `XamlRoot`.
  Writes already go through `WorkspacePreferences` and apply live through `App.OnSettingChanged`.
- **The coupling is in the glue**, not the page: surface switching and the "where to go back to" state, Escape and Back,
  focus return, the theme applied only to the drawer element, the shortcut recorder's rules, the file pickers owned by the
  drawer's window handle, the Welcome tour opened over Settings, and the import refresh.
- **Open PR #385** (Dock mode, header Dock toggle, trimmed tray menu) edits the same spots: `SettingsPage`, `SettingsContext`,
  `MainWindow.xaml`, the tray block and `OnSettingChanged` in `App.xaml.cs`, and amends ADR-007, ADR-011, ADR-014 and ADR-015.

---

## 3. Design

### 3.1 The window

- A new `SettingsWindow` (a WinUI `Window`) created by `App`, not by `MainWindow`. One instance at a time: opening it again
  focuses it.
- **Normal window chrome**, with a title bar, the Noto icon, the title "Noto Settings", minimise and close. Not frameless, no
  transparent backdrop, no docking, none of the drawer's frame code (`TransparentBackdrop`, `DockedWindow`, the dock chrome).
- **Size and place:** about 760 x 600 DIP by default, resizable with a sensible minimum (about 640 x 480), centred on the part
  of the display the drawer does not cover (the dock area, see the Dock plan), on the display Noto is on. Whether to remember
  the size is decision D5.
- **Theme:** follows the Theme setting (System, Light, Dark) and High Contrast, applied by `App.ApplyTheme` to the Settings
  root as well, and updated on `ColorValuesChanged`. The drawer's pinned-Dark trick (F2) is for its see-through window and does
  not apply here.
- **Lifetime:** created lazily on the first open and kept (decision D3, changed after the first build: the plan recommended destroying it on
  close, and the owner saw it rebuilt on every open). Closing it hides it; opening shows it again, re-placed and re-themed.
  Closing it never ends the app: only the main window's `Closed` does. `ReleaseResources` really closes it on shutdown, session
  end, restart and Quit. A hidden window does not count as Noto shown (D6).

### 3.2 Navigation and pages

Left list of pages, one page shown on the right, as in LedgeNotes. Noto's eight sections regroup into seven pages, with the
existing named controls and `Write(p => ...)` handlers unchanged (each page is a section panel; the left list switches which
one is visible):

| Page | Contents (today's sections) |
| ---- | --------------------------- |
| General | General |
| Sidebar | Sidebar (edge, Escape behaviour, Hot Side, drag reveal, Open Bar) |
| Appearance | Appearance: theme, note colour style, new note colour, colour chips, font, size, line height, paragraph spacing |
| Editor | the unnamed editing rows and Importing: formatting toolbar, file links, colour copy format, paste code block, checked tasks, picture and text-file drops, recycle imported files |
| Shortcuts | Shortcuts (the five global chords with their recorders, and Ctrl+Enter hides) |
| Data | Data (backup, restore, export, import, folder) and Export pictures |
| About | Help: Show tour, version, logs folder (from #385), and what LedgeNotes calls About |

There is no Licence page: Noto has no licence. The exact grouping is decision D1.

Selection model: a list with a real selected state, arrow keys move between pages, focus goes to the first control of a page
when it changes, each page has a level-2 heading, and every control keeps its UI Automation name and help text.

### 3.3 Controls

**Move the window and the navigation first; keep today's controls.** LedgeNotes also uses sliders, segmented buttons, colour
swatches and key-cap chips, and Noto's settings are combo boxes. Adopting those is a separate, optional slice (a design-system
task, see the UI foundation plan), not part of this move. This slice adds only what a left navigation needs: a nav-item style
(rest, hover, selected, focus, using the existing selection and interaction tokens), a page-title style, and the window
shell. No literals (ADR-011 rule 1).

### 3.4 Behaviour that changes, and what replaces it

| Today | In a window |
| ----- | ----------- |
| Back button and a "Settings" title row | Removed; the title bar and the page title replace them |
| Escape leaves Settings for the surface below (a level above the surface that opened it) | Escape closes the window, unless a shortcut is being recorded, where Escape cancels the recording first |
| Ctrl+, from every surface | Unchanged: opens or focuses the window. In the window it does nothing |
| Tray "Settings..." shows the drawer first, then opens it there | Opens the window only; it does not show the drawer |
| Header Settings button | Opens or focuses the window |
| Opening Settings returns focus to the control it came from | Closing returns focus to the drawer's last focus if the drawer is shown |
| Settings > Help > Show tour opens the tour over Settings and returns to it | Show tour shows the drawer, opens the tour there; the window stays open; the tour does not return to Settings |
| The drawer's hide-on-deactivation hides the drawer when another app takes the foreground | Unchanged (it is per process; see D-risk 1) |
| The editor keeps its text while Settings is open (Settings was a surface over it) | Better: the drawer and its editor are untouched |

### 3.5 What must change in the glue

1. **Open and close.** Replace `MainWindow.OpenSettings` and `CloseSettings`, the implicit "Settings surface" and the saved
   return surface and focus, with `App.OpenSettingsWindow()` (open, or focus the existing one). Remove `WorkspaceSurface.Settings`
   and `EscapeAction.LeaveSettings` or make them dead on purpose, and the cross-surface closing of Settings in Search,
   Automation, Drop, NewNoteShortcut and Welcome.
2. **Presence.** "Noto is in front" is defined today as the drawer's window being the foreground window. With the Settings
   window in front that is false, so a hotkey would bring the drawer forward instead of hiding it, and (worse) recording the
   show/hide chord could hide the drawer, the bug F17 fixed. Define Noto's presence as *the drawer or the Settings window* being
   in front, and use it for the recorder guard, the hotkey toggle and the tray's Show item.
3. **Shortcut recorder.** `RecorderKeyboard` reports only while its owner window is in front; its owner becomes the Settings
   window. `SuspendHotkey` and `ObserveRecorderKeys` are re-pointed.
4. **Pickers and dialogs.** `DataPortability` and the theme-file picker (#385) take their owner handle from a function that
   returns the drawer's handle; it must return the Settings window's handle while Settings opened them, so a picker is not
   owned by a drawer that may be hidden. `ContentDialog`s use the Settings window's own `XamlRoot` and theme.
5. **Cross-calls** that reach the page through `MainWindow`: `Refresh` (the change-side chord updates the Side box),
   `ShowHotkeyMessage` and its cache, `Imported` (refresh the drawer after an import), `WelcomeRequested`. They move to
   `App`, which holds both windows.
6. **Composition.** `SettingsContext` is built once in `App` already; hand it to the new window unchanged.
7. **Z-order.** The drawer is always-on-top while shown, so a normal Settings window placed over it would sit under it.
   Placing the window on the free part of the display (3.1) avoids it; if the display is too small, the window is raised
   above the drawer while it is active (decision D4).
8. **Hidden drawer.** With the drawer hidden and Settings open, the hidden-memory trim, Hot Side and the Open Bar read only
   the drawer's presence, so they act as if Noto were not shown. Decision D6 says whether a visible Settings window counts.
9. **Full-screen.** The exclusive full-screen guard (#287) protects the drawer only. A Settings window could take a game's
   foreground; opening Settings while an exclusive full-screen app runs is ignored, as a show is.
10. **Dock mode (#385).** The Settings window is not an app bar and is never docked; it is placed against the dock area, not
    the work area.

### 3.6 Tray and lifetime rules

The process still ends only when the main window closes. If the user disabled the tray icon (#321) and the drawer is hidden
while Settings is open, closing Settings leaves the process running exactly as it does now with only a hidden drawer.

---

## 4. Tests, validation and docs affected

**Source guards** (about 15 files) read `SettingsPage` and the bodies of `MainWindow.OpenSettings` and `CloseSettings`. They
move with the code, in the same change: `SettingsSurfaceGuardTests` (row and writer counts, the tray Settings pattern, the
open and close bodies), `HotkeyRebindGuardTests`, `CtrlEnterHideGuardTests`, `DesignSystemGuardTests`, `ThemeGuardTests`,
`TrayLifetimeGuardTests`, `WorkspaceDrawerGuardTests`, `MotionGuardTests` (surface motion for Settings), `RecycleBinGuardTests`,
`ColorSwatchGuardTests`, `LinkGuardTests`, `ImageGuardTests`. New guards: the window is created once, never frameless,
closing it does not end the app, every opener goes through `App.OpenSettingsWindow`, the recorder's owner is the Settings window.

**Validation scripts** find controls under the main window's handle and pick the main window by the exact title "Noto".
They must be edited (not run) so the Settings cases look under the Settings window by its own title ("Noto Settings", which
must not collide with the exact-match "Noto"): `Invoke-Settings.ps1` (opening by keys and by button, closing, cases 1, 2, 14,
15, 23 to 27), `Invoke-Tray.ps1` (the Settings item; "exactly one visible Noto window" must still hold while Settings is closed),
`Invoke-Welcome.ps1` (the round trip), `Invoke-Portability.ps1`, `Invoke-Editor.ps1`, `Invoke-Images.ps1`, `Invoke-Visual.ps1`,
`Invoke-NoteStack.ps1`, and `NotoValidation.psm1` (window selection, foreground and focus evidence). A `--login` start must
show no window and Settings is never visible while the workspace is hidden at start.

**Docs:** ADR-007 section 4 (the Escape table, "Settings applied as they change", the recorder lines, "one window", the
deactivation rules) gets a new subsection for the Settings window; ADR-014 (the tray "Settings..." row and note); ADR-011 ("every
surface is headed alike" no longer covers Settings); ADR-021 (Welcome is a drawer surface "like Settings", reopened from
Settings); ADR-016 and ADR-018 mentions; `workspace-management.md`; `shortcuts.md` (the Settings, Recycle Bin and Welcome key
table; Alt+P does nothing in Settings); the J rows in `sidenotes-parity.md` (notes only; no status changes);
`rc-accessibility-checklist.md` (N10, N11, H1, F2, K6); `product-slices.md`, `roadmap.md`, `release-v0.5-plan.md`, the harness
README and CHANGELOG.

**Accessibility:** a real selection model in the page list, headings per page, arrow keys, focus to the first control on
a page change, High Contrast on the window, and the focus ring on every control (ADR-011 rule 3). The Narrator harness is
recorded as invalid, so the hand check is the owner's (#161).

---

## 5. Sequencing

```
 now      #385 (Dock, header Dock toggle, tray trim)  must land first, or this work stacks on feat/dock-mode:
          it edits SettingsPage, SettingsContext, MainWindow.xaml, the tray block and OnSettingChanged
 S0       ADR-007 amendment (+ ADR-014, 011, 021 notes) and the issue                      docs only
 S1       SettingsWindow shell: chrome, size, place, theme, lifetime, one-instance, entry points
 S2       page split and the left navigation (styles: nav item, page title)
 S3       presence, recorder owner, pickers, cross-calls, Welcome round trip, Escape
 S4       remove the drawer surface code and its dead branches; update the guards
 S5       edit the validation scripts and docs
 S6       owner's desktop check: open from header, Ctrl+, and tray; recorder; theme; picker; drawer hide/show with Settings open
```

S1 to S5 are one vertical slice and one PR (the repo's fast-track rule), after the ADR amendment, because the window model
changes (the ADR rule: a change to the window model needs an ADR first). The performance gate applies: opening Settings must
not add cost while it is closed, so the window is created lazily.

---

## 6. Risks

1. **Activation (unverified).** The drawer hides when another app takes the foreground. Windows sends that notification only when
   activation crosses the process boundary, so moving focus from the drawer to the Settings window of the same process should
   not hide the drawer, and Settings losing focus to another app should hide the drawer and leave Settings open. This is from the
   docs and Noto's own measurements for popups and the IME; it has not been measured for a second full window. S6 must trace it.
2. **Recorder and hotkeys.** The F17 bug returns if presence is not widened (3.5 item 2).
3. **Theme.** A new window ignores the user's Theme setting unless `ApplyTheme` reaches it, and a Light-content window paints
   opaque white; the drawer's see-through trick must not be copied.
4. **Pickers owned by a hidden window.**
5. **Test and script breadth** (section 4), and the silent merge of the settings counts at every rebase with #385.
6. **Scope creep.** Sliders, segmented controls, swatches and a settings search are separate work. Principle 9: preferences are
   not free, so no new options and no search box here.
7. **Welcome tour** has no defined round trip until D2 is answered.

---

## 7. Out of scope

New settings or removed settings; new control types; a Licence page; a settings search; moving other surfaces (Search,
Recycle Bin, Welcome) into windows; the icon registry and design-system work in the UI foundation plan; the Dock work.

---

## 8. Decisions needed from the owner

| ID | Question | Recommendation |
| -- | -------- | -------------- |
| D1 | Seven pages as in 3.2 (General, Sidebar, Appearance, Editor, Shortcuts, Data, About), or LedgeNotes' split (Edge Handle and Panel apart, Licence)? | Seven pages as proposed |
| D2 | Settings > Help > Show tour: show the drawer and open the tour there, with Settings staying open? | Yes |
| D3 | Close destroys the window, or hides it and keeps it alive like LedgeNotes? | **Changed after the first build (2026-12-15, the owner):** hide on close and keep the one window, created lazily on the first open. Recommended destroy-on-close, which rebuilt it on every open |
| D4 | If the Settings window would sit under the topmost drawer on a small display: raise it while active, or always place it clear of the drawer? | Place it clear of the drawer, and raise it while active as the fallback |
| D5 | Fixed size, or resizable with a remembered size? | Resizable, with a default and a minimum, remembered per session only |
| D6 | Does an open Settings window count as "Noto shown" for the memory trim, Hot Side and the Open Bar? | Yes for the trim and the Open Bar; Hot Side unchanged |
| D7 | Native title bar, or a custom title bar with Mica? | Native title bar and a solid token background: least risk with High Contrast and the harness |
| D8 | Does the window stay open when Noto hides the drawer (Escape, the hotkey)? | Yes, it is independent of the drawer |

---

## 9. Acceptance, for the slice

- [ ] Settings opens in its own window from the header button, Ctrl+, and the tray; a second open focuses the existing window
- [ ] the drawer is untouched while Settings is open, including its editor text
- [ ] every setting is on one of the pages, with its name and help text, and applies live as before
- [ ] the window follows Theme and High Contrast
- [ ] Escape closes the window, or cancels a recording first
- [ ] recording the show/hide chord with Settings in front does not hide the drawer
- [ ] a file or folder picker opened from Settings is owned by the Settings window
- [ ] Show tour opens the tour in the drawer
- [ ] closing Settings never ends the app, and shutdown closes it
- [ ] no Settings surface code is left in `MainWindow`; the guards and validation scripts describe the new structure
- [ ] ADR-007, ADR-014, ADR-011 and ADR-021 amended; the owner's desktop check recorded

---

## 10. As built: where it differs from this plan

- **Tray Show item.** Not widened (3.5 item 2): with Settings in front and the drawer behind, Show still does something, so it stays
  enabled unless the drawer itself is in front. "Noto in front" (the drawer or the Settings window) guards the recorder and decides the
  hotkey toggle (`ActivationContext.CompanionInFront`, `WorkspaceToggle.NotoInFront`).
- **Focus on a page change.** By the arrow keys focus stays in the page list (moving it would end the arrowing); by the pointer it goes to
  the page's first control; opening the window focuses the list's selected entry.
- **Picker owner.** The Settings window while it is the foreground window, else the drawer (the window cannot say which asked).
- **Page list styles.** No new nav-item or page-title style: the list is `FolderRowStyle` rows and the titles `SurfaceTitleStyle`; the
  only new token is `SettingsNavWidth`.
- **Escape.** In the Settings window it closes the window in every Escape mode, so `EscapeAction.LeaveSettings` and
  `WorkspaceSurface.Settings` were removed, not left dead.
- **D3 changed after the first build.** Close hides the one window instead of destroying it (ADR-007, "The Settings window"); Section 3.1 and
  the D3 row say so. The accepted cost is the window kept in memory after the first open; `Invoke-Performance` is to be run with Settings opened once.
