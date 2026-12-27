# UI redesign plan: shared components, one layout framework, responsive at every size

**Status:** Approved 2026-12-26 and in development, on one branch, `feat/issue-375-ui-redesign` (section 5). The design is drawn in Figma: file "Shinobi", Page 1, section "Noto: premium design".
**Date:** 2026-12-26, against `main` @ fd68f18.
**Extends:** [design system v2](design-system-v2/README.md), [the UI foundation plan](ui-foundation-plan.md) and [ADR-011](../decisions/ADR-011-design-system.md). It replaces none of them: it finishes what they leave open and adds the part they never covered, responsive layout.
**Method:** a read of the UI code and the design docs, then a Release build of `main` captured on throwaway data at drawer widths 240, 360, 600 and 900 and at Settings sizes 640 x 480 and 1500 x 900 (one 1920 x 1080 display, 100% scale). Rows marked *computed* come from the tokens, not from a capture.

## 1. Where the UI stands

Built already, and kept: the colour and state ladder (with new values, phase 1), button roles, scroll bar, floating drawer card, Settings cards, contrast and state guards.

Not built from v2: gallery (V0), inputs (V4), type styles (V5), icon registry (V6), overlays (V8), and the shared components of #381.

Never specified anywhere: **what the UI does when its size changes.** The drawer can be 240 to 900 DIP wide, yet there is one fixed layout and no size-dependent rule in any view.

### 1.1 What breaks today

| # | Problem | Where | Evidence |
|---|---------|-------|----------|
| 1 | "Delete permanently" is cut off and **"Empty" cannot be seen or clicked** | Recycle Bin at 240 | captured |
| 2 | The formatting toolbar is 262 wide; the editor has about 174 at 240 and the toolbar runs out of the window | Editor, drawer below about 328 | computed |
| 3 | The card bar needs 176 and has 174 | Editing card at 240 | computed |
| 4 | One column stretched across the drawer: long text lines, folder counts far from their names | Every surface at 600 to 900 | captured |
| 5 | Setting cards grow without limit; the control ends up about 800 away from its label | Settings at 1500 | captured |
| 6 | Switches stop about 80 short of the right edge the other controls share | Settings, every size | captured |
| 7 | Two rows of chrome (icons, then title), the first mostly empty: 48 of height on every surface | Drawer, every size | captured |
| 8 | The welcome's progress bar takes the Windows accent, not Noto blue; "Next" is not a Primary button | Welcome | captured |
| 9 | A colour chip sits above its text line | Note card | captured |

### 1.2 Why changes are slow

| Repeated by hand | Count |
|------------------|-------|
| Setting rows, each with its own grid, columns and text stack | 63 |
| Icon glyph literals in XAML | 28 |
| Live-region attributes on notices and statuses | 23 |
| Icon buttons, each repeating icon, tooltip and name | 21 |
| Surface headers (Back + title), notices, empty states | one copy per surface |
| `ContentDialog`s and `MenuFlyout`s built in code | 4 and 7 |

`MainWindow` is 6,511 lines over its partial files and declares the folder list and the note stack inline, so neither can be placed beside the other or shown in a gallery.

## 2. The layout framework

One rule decides the layout, in one place. Views never compare widths themselves.

```
 surface size, text scale ──> LayoutClass (pure function, unit tested)
                                   │
                                   v
                              AdaptiveHost (Noto.UI control)
                                   │  one visual state per class
                                   v
             surfaces and components change columns, density, visibility
```

### 2.1 Width classes

Measured on the **surface's own width**, not the display's: a 900 drawer and a 240 drawer can be on the same screen. The width is divided by the Windows text scale, so 360 at 225% text is laid out as Compact.

| Class | Effective width | Drawer it means (floating, 16 less inside) | Layout |
|-------|-----------------|---------------------------------------------|--------|
| Compact | under 320 | 240 to 335 | One column, fewer header actions, actions wrap or move to More |
| Regular | 320 to 559 | 336 to 575, **the 360 default** | One column, full header |
| Wide | 560 and up | 576 to 900 | Folders beside notes |

560 is chosen so the notes column in Wide (about 344) is never narrower than the default drawer gives today (328).

A height under 480 adds **Short**: the welcome aligns to the top and optional spacing drops one step.

A class changes only 16 past its boundary, so dragging the edge does not flicker.

### 2.2 What each display can reach

The existing limit stays: half the work area, at most 900.

| Display | Work area (DIP) | Widest drawer | Classes available |
|---------|-----------------|---------------|-------------------|
| 1366 x 768, 100% | 1366 | 683 | all |
| 1920 x 1080, 100% | 1920 | 900 | all |
| 1920 x 1080, 150% | 1280 | 640 | all |
| 1920 x 1080, 200% | 960 | 480 | Compact, Regular |
| 1080 portrait, 100% | 1080 | 540 | Compact, Regular |
| 2560 or 3840 wide | 1920 to 2560 | 900 | all |

### 2.3 Rules every surface follows

1. No fixed width on anything that holds text. Limits are `MaxWidth` tokens.
2. Every action stays reachable at 240 wide and at 225% text. What does not fit goes to More; it is never clipped.
3. Reading text stops at `ReadingWidth` (440); Settings content stops at 640 (already in the v2 spec).
4. A class change never recreates the note stack. It changes columns only, so an open editor keeps its caret, undo and unsaved text.

## 3. Shared components

All in `Noto.UI/Controls`, presentation only, with no reference to the rest of Noto. This needs the ADR-011 amendment already drafted in [components-icons.md](design-system-v2/components-icons.md), which also holds the detailed specs for most of these.

| Component | Replaces | Responsive behaviour |
|-----------|----------|----------------------|
| `AdaptiveHost` | nothing, new | Owns the class |
| `SurfaceHeader` | Icon row + four title rows | Actions move into More by priority |
| `ActionBar` | Bin footer, card bar, formatting toolbar | Overflow into More |
| `SettingRow`, `SettingsGroup` | 62 rows | Compact: control goes under its label |
| `IconButton` + icon registry | 21 buttons, 28 glyphs | |
| `Notice`, `EmptyState` | Hand-placed text and live regions | Wrap; centre in the pane |
| `SearchField` | The landing's button and the search page's box | Fills the pane |
| `NotoDialog`, `NotoMenu` | 4 dialogs, 7 menus | Never wider than the window |
| `Toast` | Inline Undo buttons | Bottom of the current pane |

## 4. The redesigned surfaces

```
 COMPACT 240            REGULAR 360                   WIDE 576 to 900
┌──────────────────┐  ┌───────────────────────────┐  ┌───────────────┬──────────────────────────────┐
│ ← Work ▾    ⌕ ⋯  │  │ ← Work ▾            ⌕ ⋯   │  │ Folders     + │ Work                   ⌕ ⋯   │
├──────────────────┤  ├───────────────────────────┤  │ ⌕ Search      ├──────────────────────────────┤
│ ┌──────────────┐ │  │ ┌───────────────────────┐ │  │ Work        5 │ ┌──────────────────────────┐ │
│ │ Weekly sync  │ │  │ │ Weekly sync        📌 │ │  │ Home        0 │ │ Weekly sync           📌 │ │
│ └──────────────┘ │  │ └───────────────────────┘ │  │ Reading     0 │ └──────────────────────────┘ │
│ ┌──────────────┐ │  │ ┌───────────────────────┐ │  │               │ ┌──────────────────────────┐ │
│ │ Project plan │ │  │ │ Project plan          │ │  │               │ │ Project plan             │ │
│ └──────────────┘ │  │ └───────────────────────┘ │  │               │ └──────────────────────────┘ │
│        (● New)   │  │             (● New note)  │  │ 🗑 Recycle Bin │                (● New note)  │
└──────────────────┘  └───────────────────────────┘  └───────────────┴──────────────────────────────┘
```

(The pictures above stand for icon-font glyphs; the UI never uses emoji.)

| Surface | Change |
|---------|--------|
| Header | One row instead of two: Back, title with the folder menu, then Search and More. Keep Noto open, Dock and Settings move to More. While Keep Noto open is on, its own icon shows in the header, except in Compact, where only the menu's tick shows it. The pin icon means a pinned note or folder and nothing else. |
| Folders | Compact and Regular: New folder is a + in the header, and every folder has the same icon. Wide: a pane that stays visible, 184 (224 in a drawer of 900). |
| New note | The main button of the folder list and of a folder. On the folder list it writes in the selected folder and opens it. On an empty screen the button sits under the message (New folder when there are no folders), and search is hidden when there are no folders. |
| Notes | Same cards and editing rules (ADR-016). In Wide, no Back button; Escape moves focus to the folders pane. |
| Card bar, formatting toolbar | `ActionBar`: in Compact the least used actions go to More. |
| Search | One field that never moves; there is no Search page. The list stays until something is typed, then results replace it under the field. Clear or Escape brings the list back. In a folder the search icon opens the field at the top of that screen. Wide: results take the notes pane, folders stay. Matches are marked in soft yellow. This changes the separate surface in [ADR-018](../decisions/ADR-018-search.md) section 3, which has to be amended first. |
| Recycle Bin | Nothing is selected at first. Restore and Delete permanently appear once an item is selected. "Empty" is named "Empty bin", and goes to More in Compact. |
| Welcome | Primary "Next", progress in the sunrise gradient, top-aligned when Short. |
| Settings | Content stops at 640. Page list with icons at 640 and wider; below that it becomes a drop-down and controls go under their labels. Minimum width drops from 640 to 400. |
| Dialogs, menus, toast | One look, one builder each, icons, red only for destructive actions. |

## 5. Delivery: one branch, eight phases

All of the redesign is built on `feat/issue-375-ui-redesign`, cut from `main` @ fd68f18, and merged once when it is finished. This is the owner's choice (2026-12-26) in place of one pull request per slice. What keeps a long branch safe:

- Each phase is a few focused commits, and the app builds, passes its tests and can be used after every one.
- `main` is merged into the branch at the start of each phase, so the final merge is small.
- A phase ends with a look at the running app, in Light and Dark, by the owner. The next phase starts after that.
- A decision that is reversed (an ADR) is amended in the same phase, before its code.

| Phase | What it builds | You see | Size | Issues |
|-------|----------------|---------|------|--------|
| **1. Look** | New colours in every theme, corner sizes, the dark main button, the quiet edge on the edited note, note colours. ADR-011 and ADR-023 amendments. Paint only: nothing moves or changes size. | The new palette on today's layout | M | #375, #377 |
| **2. Parts** | `LayoutClass` and `AdaptiveHost`; icon registry; type styles; control sizes (36 icon buttons, 40 buttons); shared components (`SurfaceHeader`, `ActionBar`, `Notice`, `EmptyState`, `SettingRow`, the New button); gallery and size-matrix capture. | New type and buttons | L | #375, #377, #378, #381, #382 |
| **3. Drawer** | Folder list and note stack move out of `MainWindow`; one-row header with More; folder list as a card; New note at the bottom right; card shadows and colour swatch; empty screens; Recycle Bin actions on selection. Fixes rows 1, 2, 3, 7 and 9 of section 1.1. | The redesigned drawer at 240 and 360 | L | new |
| **4. Search** | One field that never moves, results in place, in the folder list and in a folder. ADR-018 amendment. | No second search page | M | new |
| **5. Menus and dialogs** | One look and one builder for every menu and every dialog; an icon on each command; red only for what deletes. | The menus and questions match the drawer | M | #375 |
| **6. Settings** | Every row on `SettingRow`, grouped cards, page icons, drop-down under 640, content stops at 640. Fixes rows 5 and 6. | Settings at any size | L | #381 |
| **7. Wide** | Folders beside notes from 576 up. ADR-016 amendment. | Two panes | L | new |
| **8. Finish** | Toast, inputs, formatting toolbar, Welcome (row 8); the remaining literals; High Contrast, Narrator, 225% text, memory and start-up checks. | The last old-looking parts go | M | #380, #383 |

**Order changed (2026-12-27).** After phase 4 the owner chose menus and dialogs, then Settings, before Wide: they are what still looked
like the old app. They were the first half of Finish and phase 6. Wide is now phase 7 and Finish phase 8.

**Progress:** all eight phases are built (2026-12-27). What is left is by hand, by the owner (section 6).

What phase 2 left for later phases:

- `AdaptiveHost` holds the drawer and the Recycle Bin since phase 3. It sets the visual states itself, because state triggers below a surface's root are never made.
- `SettingRow` and `SettingsGroup` are in the gallery only: phase 6 moves the Settings pages to them.
- `Invoke-Sizes.ps1` covers the drawer, not the Settings window: phase 6 added that.

What phase 3 left for later phases:

- The folder list and the note stack are still in `MainWindow`; only the header has its own file (`MainWindow.Header.cs`). The
  move changes nothing to see, and phase 7 is what needs it (two surfaces side by side), so it is phase 7's first step.
- A narrow header (under 320) shows Keep Noto open only as a tick in More.
- The Settings window, the same before this phase, for phase 6: its controls do not all end at the same right edge (`Invoke-Visual`
  6 and 12), and `Invoke-BugRepro` reproduces notes-ui-4, WIN-5, WIN-6 and WIN-7 (the title bar's colour after a theme file, its
  size after being maximised, the drawer over it, the Open Bar while it is minimised).
- Selected text in a note is hard to read: the editor draws `TextSelection` solid, with white text on it (about 3.9 to 1 in Light and
  2.6 to 1 in Dark), while the token is 35% see-through and its contrast test measures that. Older than this phase; phase 8, with the inputs.

What phase 4 left for later phases:

- Wide still shows results in the one surface it has. "Results take the notes pane, folders stay" comes with the two panes, in phase 7:
  `MainWindow.BeginSearch` chooses the field and the list whose place is taken, and is the one place to change.
- The field is 40 high, as every control is; it was drawn at 44.
- "This folder only", under the field in a folder, was not in the drawings. It is kept because narrowing a search to the open folder is a
  feature Noto has (E9).

What phase 5 left for later phases, and where it differs from the drawings:

- A note's four moves (up, down, to top, to bottom) were not drawn. They are under **Reorder**, one row in the note's and the folder's
  menu, so both menus stay short. The shortcuts are the same.
- *Copy link* was drawn on a note's menu. Only a folder has a link in Noto, so it is on the folder's.
- The heading "Recent folders" over that list is not there.
- The editor's right-click menu (Cut, Copy, Paste) and drop-down lists are the framework's own, in Noto's colours: phase 8, with the inputs.

What phase 6 left for later phases, and where it differs from the drawings:

- The preview note at the top of Appearance and the choice of Mode shown whole were drawn for the narrow window only. Both are there at
  every width.
- A page's settings stop at 640 and stay in the middle of a wider window, at the same place on every page. The size checks had stopped
  at 760, so pages that started at different places in a wider window were found by a person; they now go to 1500.
- Shortcuts has two groups, *From any app* and *Inside Noto*, and one row for each shortcut. About shows a release's number alone, and a
  test build's with a short commit; *Copy version* copies all of it.

What phase 7 decided on the way, and where it differs from the drawings:

- The folder list and the note stack did not have to leave `MainWindow`. They were already siblings, so they are placed in two columns
  (`MainWindow.Panes.cs`) instead of being moved, and the editor is untouched by a resize.
- The folders pane is not created only when Wide is reached: it is the folder list there always was. Wide adds no list to a start.
- The Recycle Bin keeps its Back button beside the folders: it is the one place there with something to go back to.
- Dragging a note onto a folder in the pane does nothing yet. It is worth having, as a feature of its own.

What phase 8 decided on the way, and where it differs from the drawings:

- *Undo* in the toast is the toast's own text colour, bold, not orange: the accent carries marks, never words.
- The formatting toolbar has every button it had, in two rows where a note is narrow. It was drawn with five and a More button.
- The editor's right-click menu (Cut, Copy, Paste) is still Windows' own, in Noto's colours and corners: it has the spelling
  suggestions, which Noto cannot make itself.
- The welcome's picture is the same on all four steps.

Order: 2 needs 1; 3 needs 2; 4, 5 and 7 need 3. 6 needs only 2.

## 6. How each phase is proven

- `dotnet build` with no warnings, `dotnet test`, `dotnet format`.
- Unit tests for `LayoutClass`: both sides of each boundary, the 16 margin, and text scale 100% to 225%.
- The size-matrix capture, with one automatic check: every enabled control lies fully inside its window or is in More. That check would have caught row 1. (Phase 2.)
- New guard: no view reads a width to choose a layout; only `AdaptiveHost` does.
- For phase 7: resize across the boundary while editing; the caret, undo and text must survive.
- Cold start and idle memory stay inside the budgets in [quality-gates.md](quality-gates.md), measured for phases 3 and 7.
  Measured on 2026-12-27, one run after the other, Release builds, medians (`Invoke-Performance.ps1`):

  | Measure | main (fd68f18) | this branch (b641e7b) |
  | ------- | -------------- | --------------------- |
  | Start: window / folder list | 1,140 / 1,532 ms | 1,124 / 1,593 ms |
  | First start, files uncached: window | 3,267 ms | 2,692 ms |
  | Login start: first chord served | 901 ms | 820 ms |
  | Hotkey: chord to window in front | 29 ms | 29 ms |
  | Idle 60 s hidden: CPU, working set | 0.026%, 7.3 MB | 0%, 7.3 MB |
  | Idle 60 s shown: CPU, working set | 0%, 84.0 MB | 0%, 81.1 MB |
  | Open a short / 100 KB note, loaded | 67 / 239 ms | 57 / 237 ms |
  | Save on hide, short / large | 0.66 / 1.53 ms | 0.45 / 1.56 ms |

  The differences are inside what two runs of one build differ by. Before the style files were one chain (ADR-011 rule 6) the branch's
  folder list came 50 to 300 ms later than `main`'s.
- By hand, by the owner: real 225% text, High Contrast, Narrator, and a second display at another scale (#30).

## 7. Risks

| Risk | Handling |
|------|----------|
| Tests read the source text: 39 test files mention `MainWindow.xaml`, 20 mention `SettingsPage.xaml` | Phases 3 and 6 first move code without changing behaviour, and update those tests in the same commit |
| The validation scripts find controls by about 77 automation ids | Every id is kept; a test compares the list before and after |
| Visual states may not work directly under a WinUI `Window` (`x:Load` already does not, by a note in `MainWindow.xaml`) | `AdaptiveHost` is a control, not the window; phase 2 starts with a spike to prove it |
| Two panes change ADR-016's "one surface at a time" and what Back and Escape mean | Decision A, then an ADR amendment before phase 7 |
| Two lists on screen cost memory and start-up time | The folders pane is the folder list there always was, so Wide makes nothing new; measured in phase 7 |

## 8. Decisions

| # | Decided 2026-12-26 | What it changes |
|---|--------------------|-----------------|
| A | In a wide drawer, folders sit beside the notes | ADR-016, amended in phase 7 |
| B | Keep Noto open, Dock and Settings move into More, so the header is one row | ADR-007's header order, amended in phase 3 |
| C | The accent is the sunrise of the app icon, not Noto blue, and New is a button at the bottom right | Design system v2's accent, neutrals and corners, amended in phase 1 |

Also decided, after a review of the drawn design: search in place, New note as the main button, one meaning for the pin, the accent only on the New button and on settings that are on, quiet folder icons, Recycle Bin actions on selection, a softer outline and a colour swatch on the note being edited, the button under the message on empty screens, and visible button fills and wider drop-downs in Settings.

## 9. Not in this plan

A separate main window with tabs (#354), choosing the display (#353), theme files, user accent colours (#368), tags, and any new note feature.
