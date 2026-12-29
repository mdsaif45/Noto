# ADR-016 — The card-stack workspace

**Status:** Accepted
**Date:** 2026-10-20
**Related:**
- ADR-004 (markdown content), ADR-007 (window presentation), ADR-009 (note / presentation separation), ADR-010 (commands and events), ADR-011 (design system)
- `docs/roadmap/implementation-plan.md` §9 decision 1, §10 (shortcut map)
- `docs/architecture/deletion-semantics.md` §13
- Parity: B1, B5, B7, B10–B18, B20, B23, B25, C5–C15, C19, G9–G26, J7, J8, J10

---

## Context

Noto's workspace today uses *replacing navigation* across three surfaces:

```
folders  ──enter──▶  note list (titles)  ──open──▶  editor (one note, raw source)
```

SideNotes, the functional benchmark, shows a folder's notes as a **stack of cards**:
- each card shows the note's content;
- a card is edited in place;
- a card can be folded to its first line;
- the active card has a bottom bar of actions.

Fold (B12, B13), the note bottom bar (B17), notes filling the panel's width (B25) and fold-all only mean something in that model.

The roadmap locks the card stack (decision 1), on the unchanged, normalised Folder → Note domain. The presentation must be fixed **before** P1 builds on it, and fixed so that the P2 editor engine replaces the editor **inside** a card, not the stack around it.

## Decision

### 1. Two surfaces, not three

```
folders  ──enter──▶  note stack (cards, edited in place)
   ▲                        │
   └────── Back / Esc ──────┘
```

- The folder surface is unchanged in kind: a list of folders, pinned first, with the Recycle Bin and Settings beside it. (Settings has been a window of its own since #386, ADR-007; the header button still reaches it.)
- The **note stack** replaces both the note list and the editor surface; `EditorRoot` is retired in P1.3, the card-stack surface (implementation plan §1.0).
- **Amended 2026-12-27 (#375, the redesign's phase 7): in a wide drawer both are shown.** From 576 up (`LayoutRules.WideFrom`, 560,
  with its margin of 16, divided by the Windows text size) the folders are a pane at the left, 184 wide (224 from 800), and the open
  folder's notes are beside them:

  ```
  ┌ folders ──┬ the open folder's notes ┐    folders ──choose──▶ its notes, in place
  │ Search    │  Work               ⋯   │       ▲                     │
  │ ▌Work   5 │  ┌ card ─────────────┐  │       └──────── Esc ────────┘   the folder stays open
  │ Reading 1 │  └───────────────────┘  │    folders ──Esc──▶ hide, as Settings › Escape says
  │ Bin       │            ( New note ) │
  └───────────┴─────────────────────────┘
  ```

  - **The folder chosen in the pane is the open one.** One click, or an arrow key, opens it, and the keyboard stays in the folders;
    Enter, a double click or Ctrl+Down goes on to its notes. (Enter opens a folder at every width now; it did nothing before.) The *One click opens a folder* setting is about the narrower drawer.
    One folder is always open while there is any: the one selected, else the one last opened, else the first. With no folder there
    are no notes, so the folders have the whole drawer.
  - **No Back.** Escape on the notes goes to the open folder in the pane. The folder's name over its notes is a title, not a button.
  - **One of each button.** *More* and *New note* are over the notes, + and *Search* over the folders, the Recycle Bin at their foot.
  - **The Recycle Bin and search results take the notes' place** (ADR-018 §3) and the folders stay. Choosing a folder, the open one
    too, leaves them. Opening the bin saves the card being edited first.
  - **Nothing is made again.** The same two surfaces are placed in one or two columns by one method (`MainWindow.ArrangePanes`), so
    dragging the drawer over the boundary keeps the editor, with its text, its caret and its undo. Going narrower shows the notes;
    going wider shows the folders beside them. A search is run again where its results now go.
  - A folder's count follows its notes as they are made, moved and deleted, since it is in sight.
- The domain does not change. A card is a *presentation* of a `Note` (ADR-009): no presentation state is stored on the note except state the domain already owns (`IsFolded`, `IsPinned`, `ColorKey`, `SortOrder`).

### 2. Card anatomy and states

```
┌─ card ─────────────────────────────────────┐
│ ▌ colour (P7)                    📌 pinned  │
│ body:  read view   (Inactive, Focused)      │
│        editor host (Editing)                │
│ ─ bottom bar (Editing only): pin · fold ·   │
│   move · delete · more ▾        (B17)       │
└─────────────────────────────────────────────┘
list bottom bar:  "12 notes"  ·  +  ·  list menu ▾   (B18, C19)
```

> **Dated note (2026-11-30).** The card's bar on `main` is colour · Format · fold · delete (ADR-017 added Format). Pin and move
> (to top, to bottom) are in the card's context menu (right-click, Shift+F10), not on the bar. Since 2026-12-02 (#326) the bar
> also has an expand / collapse button between Format and fold (the amendments below; always shown since #340).

> **Amended 2026-12-26 (#375, the redesign's phase 3).** The list's bottom bar is gone: the count is under the folder's name in
> the header, and folding all and the order are in the header's More. *New note* floats at the bottom right; the list ends in
> room for it, and while a card is edited the list ends above it. The pill reads "3 more lines" instead of "+ 3 lines", and only
> a folded card with nothing hidden shows a chevron. The card bar's Colour button shows the note's colour, and Delete stands
> alone at the bar's right end. Where this ADR says "+ N lines" or "the list's bottom bar", read these. The folder's name is a
> button (its recent folders), so a press on it is that button's; a press beside it leaves editing as before.

| State | Body | How it is entered |
|---|---|---|
| Inactive | read view, at most 5 lines (#339); the title only when folded | default; leaving a card (focus out, a press outside, Esc, another card) |
| Focused | read view + focus ring; the card is the list's focused item | Tab into the stack, Up/Down, Esc from Editing |
| Editing | the editor host, at most 10 lines (#326), caret placed | **one click**, Enter or F2 on a focused card, Ctrl+N (new card). Left by Esc, by choosing another card, by Back and the other commands that save first, and by **a press anywhere else in the drawer** (below) |
| Expanded | the editor at the note's full length (#326) | the card bar's expand button, while editing |
| Mini | the title and "+ N lines" (a folded card; B12) | the card bar's Fold button; left by the "+ N lines" pill. The card's menu and the chords (Ctrl+Alt+Left / Right, Alt+Shift+Left / Right) do the same |

- **A press outside the card being edited leaves editing (#325, 2026-12-02).** A left press (a touch or pen contact is one) on the empty stack below the cards, the header, the folder header or the list's bottom bar saves the card and shows its read view: the same save and the same leave as Esc, and a failed save keeps the card editing with its notice. A press inside the card does nothing new: its editor, its bar's buttons, the Format and Colour menus and flyouts, its context menu, the "+ N lines" pill, a drag that starts in it, and the stack's scroll bar. A press on another card is that card's click (it edits it, saving this one first). The press, not the release, decides: the click's own command (New note, Back) runs after it. The card is not placed in a sorted folder by the click (§4, #242): the next read places it, as it does after a click on another card. Settings, Search, the Recycle Bin, the welcome tour and the picture preview cover the stack, and a press on them leaves the card editing underneath. Double-click folding (B12) and drag reorder are unchanged.
- **One card is Editing at a time.** Entering Editing on another card leaves the current one, which saves first: the existing save-on-leave rule. Since P2.1, typed text is also written while the user types (ADR-017 §8).
- Editing a folded card unfolds it, and the unfold is persisted: one rule, no hidden "temporarily unfolded" state. This is provisional until SideNotes' behaviour is observed; it can change without touching the domain.
  - **Amended 2026-12-02 (#323):** the unfold is also shown the moment editing starts. `NoteStackSession.BeginEdit` unfolds the note in the store and in the session; the window then sets the card's own `IsFolded` to false in `MainWindow.SetEditing`, the one place a card starts editing (`EditCard` is the only caller of `BeginEdit`; a new note, a move, a drop and a pin rebuild the cards from the session, which already holds the unfold). The card's "+ N lines" pill, its fold chevron, its read text and its row's state (name and help text) follow that one property, so a card being edited never shows as folded, and after Escape it reads its whole text.

> **Amended 2026-12-02 (#326): the Editing state is 10 lines tall, and the page scrolls, never the note.** Microsoft Sticky
> Notes, the reference for the stack, has no scroll bar inside a note; Noto now matches it. *Superseded in part by #340 (below):
> the note scrolls inside its card by the wheel, and the button is always shown. The height, the state and the cost stand.*
>
> ```
> a note longer than 10 lines, editing          the same note, expanded
> ┌───────────────────────────────────┐         ┌───────────────────────────────────┐
> │ line 1                            │         │ line 1                            │
> │ ...  10 lines of the note's own   │         │ ...                               │
> │ line 10   font and spacing        │         │ line 40                           │
> ├───────────────────────────────────┤         ├───────────────────────────────────┤
> │ bar: colour format [expand] fold  │         │ bar: colour format [collapse] ... │
> └───────────────────────────────────┘         └───────────────────────────────────┘
> no scroll bar in the note; the wheel scrolls the note, then the page; the caret scrolls the note
> ```
>
> - **Height.** The editor is at most `NoteText.EditHeight(10, lineHeight, expanded)`: 10 lines, where a line is the note
>   text's line height plus the space after its paragraph (`NoteText.EffectiveLineHeight`: Settings › Appearance: the text size, line
>   height and paragraph spacing; the font's own line height, measured, for Normal). A cap, not a height: a shorter note is as
>   tall as its text. Nothing about the stack's own height enters (it did before: the editor was capped at the stack's height
>   less the card's chrome and scrolled inside the card).
> - **Beyond 10 lines** the text is reached by the caret (typing, arrow keys, Find, a caret placed by a search hit, Ctrl+N)
>   and by the mouse wheel. The editor's own scroller has no bar, so the page's is the only scroll bar: no nested bar.
>   **The wheel over the editing card scrolls the note** (three lines of its text a notch) while the note can scroll the way
>   the wheel turned; at the note's top or bottom, or when the note fits its 10 lines, or is expanded (the card has no
>   overflow), it scrolls the page: the standard chaining (`NoteText.WheelTarget`, decided in Core). The first version of
>   this amendment sent every wheel to the page, which the owner rejected the same day: he asked for the bar to go, not the
>   scrolling. Touch and pen pans over the card still move the page.
> - **Expand / collapse.** A button on the card's bar (Segoe Fluent FullScreen / BackToWindow; tooltip and accessible name
>   "Show full note" / "Show 10 lines") shows the note at its full length, the card growing as an editing card did before the
>   cap, and back. It is hidden, not disabled, on a note not longer than 10 lines (half a line of tolerance, because the
>   font's own line height is measured). There is no key chord for it: `docs/product/shortcuts.md` has no free natural one.
> - **State.** Per editing session, never stored: leaving editing resets it, Ctrl+N and every other way into editing starts at
>   10 lines. It lives on the card (`NoteCard.IsExpanded`) so a recycled container's new editor shows the same view, as the
>   stack keeps the text. A note that becomes shorter than 10 lines while expanded is collapsed.
> - **Cost.** Expanded, the card is as tall as the note again, so ADR-017's large-notes numbers apply to it (a keystroke laid
>   out the whole note: 259 ms at 100 KB) and the stack's `KeepScrollOffset` (below) is what keeps a card tens of thousands of
>   pixels tall from crashing WinUI. Collapsed, the editor is laid out at 10 lines.

> **Amended 2026-12-02 (#337): card transitions.** Switching the editing card changed two cards at once and nothing animated,
> so the cards below snapped. Now:
>
> ```
> click on card B while A edits
>   t0   A: save (a failed save changes nothing) -> A reads again: its read view was kept, only shown
>        cards below A: start where they were, move to their place   (Translation.Y over MotionCardMoveDuration)
>        A's content fades in                                        (Opacity over MotionCardFadeDuration)
>   next dispatcher tick (Low), if B is still the card being edited
>        B: editor and bar made (x:Load), cards below B move, B's content fades in, caret placed, focus taken
>   trace: Noto.Card switch from=<n> to=<n> save=.. unload=.. load=.. layout=.. total=..   (ms, positions, no text)
> ```
>
> - **Composition only.** A card's size is layout and changes at once, as before. What is animated is how it looks: the cards
>   below the change start at their old place (a `Translation.Y` back by the distance, measured in the stack panel's own
>   coordinates, so scrolling is not in it) and settle; the card's content fades in. No `Height`, `Width` or margin is ever
>   animated, so no frame costs a layout pass. A move longer than the stack's height, a card whose container was recycled
>   meanwhile, and a move under half a DIP are not animated. The ListView's own reposition transitions are not used: they
>   animate every container whose offset changes, scrolling and recycling included. `CardMotion` (Noto.Windows) owns it, in
>   `SetEditing`, the one place a card starts or stops editing; `MotionPlan.CardStart` is the arithmetic, tested.
> - **One table.** The durations and the curve are tokens (`MotionCardMoveDuration` = Fast, 167 ms; `MotionCardFadeDuration` =
>   Faster, 83 ms; the drawer's `MotionEasing`), named WinUI keys read once by `ContentMotion`, which the cards use; no
>   duration is written in code. Windows' "Animation effects" is read at each change: off, nothing is captured or animated.
> - **The click paints first.** On a switch the old card is saved and left at once; the new card's editor, the heaviest part,
>   is made on the next dispatcher tick. The stack already edits the new card meanwhile, the old editor is gone and nothing
>   reads it back, and a click or key in between acts on the new card; if another click moved on, the tick does nothing.
>   Opening a card when none was being edited is as it was, in one step.
> - **The old read view is not rebuilt.** It stays built while the card is edited, only collapsed (`NoteCard.ReadVisibility`;
>   before, `x:Load` removed it and leaving editing built it again). The text it shows is the stored text, which does not change
>   while the card is edited, so leaving editing with nothing typed shows it as it was; typed text replaces it once, when saved.
> - **Measured, not assumed.** One `Noto.Card switch` trace line per switch, positions in the stack and phases in ms (save;
>   unload: the old card leaving editing; load: the new card's editing state and editor made; layout: until its editor has its
>   text; total), no note content and no ids. `Invoke-NoteStack.ps1` case 61 asks for a median total of at most 120 ms with 5
>   switches; `Invoke-Motion.ps1` case 9 checks the traced durations are within the tokens' values. Not yet run: PENDING.

> **Amended 2026-12-02 (#339): the card model.** The owner's feedback on the preview build, with Microsoft Sticky Notes as the
> reference: cards have one predictable size, and a click means one thing.
>
> ```
> inactive                 one click                 editing                 expand button          expanded
> ┌─────────────┐   ─────────────────────>   ┌─────────────┐   ──────────────────────>   ┌─────────────┐
> │ 5 lines     │                            │ 10 lines    │                             │ full note   │
> │ (clipped)   │   <─────────────────────   │ + bar       │   <──────────────────────   │ + bar       │
> └─────────────┘   leaving: focus out,      └─────────────┘                             └─────────────┘
>       │           a press outside, Esc,
>       │           another card
>       │ the bar's Fold button (the menu and the chords too)
>       ▼
> ┌─────────────┐
> │ title       │   mini view: left by the "+ N lines" pill (the menu and the chords too)
> │ + N lines   │
> └─────────────┘
> ```
>
> - **Inactive is at most 5 lines.** The read view is capped at `NoteText.ReadHeight(NoteText.ReadLines, lineHeight)`, 5 lines
>   of the note text's own line (`NoteSpacing.EffectiveLine`: the size, the line height and paragraph spacing presets, and the
>   font's own height, measured, for Normal), as its `MaxHeight`, and clipped to it. The same line as the editing card's
>   10 lines (`EditHeight`), so a card is as tall inactive as half of what it is editing. A cap, not a height: a shorter note is
>   as tall as its text. The "Empty note" label, high contrast and the theme are as before; paper (#248) and a note saved as a picture (#254) are the whole note: only the card's view says `IsCard`.
> - **Amended 2026-12-27 (#375): the title's own height.** When the note's first line is a heading, the cap grows by what that line is
>   taller than a line of the text. Without it a heading cut the fifth line through its letters, and through a task's box.
> - **One cap, no special case.** The read view asks what a block is for nothing here. A note with two pictures shows the first
>   (and part of it if it is tall); the second is below the cap and clipped. The text is measured as tall as it is and cut,
>   not given the cap as its available height: a RichTextBlock given a finite height drops what does not fit by whole lines, and
>   a picture taller than what is left would vanish rather than be shown as far as it goes. The picture preview (#268) is
>   unchanged: Space on a card previews every picture of the note, the clipped ones too. (The read view's older limits on
>   a picture's own size, 160 DIPs tall and at most four drawn, are about the cost of a picture, not about the card's size, and
>   stay.)
> - **No double click on a note card.** B12's double-click fold and unfold (#190) is removed: its second-press handler, its
>   bookkeeping and Core's `DoubleClick` rule, which nothing else used. A second click is a click in the editor, and a
>   double-click there selects a word, as the editor does. Folders keep the double click to open (J7, C4). (Since 2026-12-29, #415, one click
>   opens a folder by default, and the double click is the setting's other choice.)
> - **The mini view is entered and left by buttons on the mouse's side:** the card bar's Fold button and the "+ N lines" pill.
>   The card's menu and the keyboard chords are not mouse gestures and stay; they are in `docs/product/shortcuts.md`.
> - **Motion.** The change between 5 and 10 lines is the card change of #337: the cards below move (`Translation.Y`) and the
>   card's content fades in, in `SetEditing`; no `Height` is animated.
> - **Not yet run:** `Invoke-NoteStack.ps1` case 62 (a 40-line note is about 5 lines tall inactive and about 10 editing; a
>   double click does not fold it; leaving returns it to 5; a note with two pictures shows one, at most the cap). PENDING.

> **Amended 2026-12-04 (#340): the note scrolls inside its card, the button is always there, and a card opens at its top.** The
> owner's feedback on the preview.ui3 build, three blockers that stop a long note being read at all. This reverses two
> decisions of #326 above ("the wheel scrolls the page, never the note"; the button "hidden, not disabled").
>
> ```
> editing, a note longer than 10 lines             wheel over the note
> ┌───────────────────────────────────┐            ┌ can the note move that way? ┐
> │ line 1  (opens here, caret at 0)  │            yes -> the note moves 3 lines a notch
> │ ...                               │            no  (fits, or at that end) -> the page moves
> │ line 10                           │            either way the event is handled once
> ├───────────────────────────────────┤
> │ bar: colour format EXPAND fold del│   EXPAND is always there, always enabled
> └───────────────────────────────────┘
> ```
>
> - **Wheel, touch and pen scroll the note.** The editor's own `ScrollViewer` stays vertical-scroll Enabled with its bar hidden
>   (`VerticalScrollBarVisibility` Hidden still scrolls). #326 set its mode to Disabled and moved it from the host, which is
>   the likely reason nothing scrolled: the default RichEditBox template binds the scroller's `VerticalScrollMode` to the
>   style's (`generic.xaml`, `DefaultRichEditBoxStyle`), so Disabled reached it, and a scroller that is Disabled does not take
>   `ChangeView` (not in the documentation of `ScrollMode` or `ChangeView`, which only say "scrolling is disabled"; known from
>   practice and from #326's own code turning the mode on around each move, not read in the framework's source, which is not
>   shipped). The host takes the wheel on the scroller's scroll content presenter, below the scroller in the bubbling order so
>   the scroller's own wheel handling, which a handled event does not get, cannot also move it, and moves the note by
>   `NoteText.WheelTarget` (`NoteText.WheelLines` = 3 lines of the note's own line a notch, `ChangeView` without animation).
>   When the note cannot move that way (it fits its card, or is at that end) the host moves the page instead, by the same
>   step, so the wheel never stops at a note. A horizontal wheel and Ctrl+wheel are left alone. Touch and pen pan the scroller
>   by the framework's own manipulation, now that it is Enabled; the caret still scrolls the note (`KeepCaretVisible`).
> - **What makes it scroll** is the editor's `MaxHeight` (10 lines, on the host) alone: the host, the grid in its template and
>   the card's row (Auto) give the editor no other limit and no layer clips or enlarges it, so the scroller's viewport is the
>   10 lines and its `ScrollableHeight` is greater than 0 once the note is longer.
> - **The expand / collapse button is always on the bar** while a card is edited, between Format and Fold, always enabled, its
>   glyph, tooltip and accessible name saying what a press does ("Show full note" / "Show 10 lines"). The rule that hid it on a
>   note of 10 lines or fewer, and the measure after layout it needed (`NoteText.Overflows`, `UpdateExpansion`,
>   `NoteCard.CanExpand`), are removed. On a short note a press changes only the glyph and the name (the card is as tall as its
>   text either way). The state is still the editing session's: leaving editing resets it.
> - **A card opens at its top.** One click, Enter, F2 or the menu's Edit shows the note from its first line, the caret at
>   offset 0 and the scroll offset 0 (`CaretPlacement.Start`; it was `End`, which scrolled a long note to its bottom).
>   Ctrl+Alt+Down still lands at the start of the next card and Ctrl+Alt+Up at the end of the previous one; Ctrl+N is empty; a
>   caret placed by a search hit is where the hit is. Typing keeps the caret in view as before. A click does not place the caret
>   where it landed: the card being clicked is the read view (a RichTextBlock, markup left out), the editor lays the same note
>   out differently (markup is in its text, headings and pictures differ), so a point on one is not a place in the other, and
>   `GetRangeFromPoint` on an editor that does not exist yet would need a second, guessed layout. Start of the text, always.
> - **Not yet run:** `Invoke-NoteStack.ps1` cases 60 and 62 (the expand button exists on a short note's editing card; a click
>   on a 40-line note opens at its first line with the caret at 0; the wheel over the editor moves the visible top line without
>   moving the list's offset). PENDING.

### 3. The editor-host seam (the P2 boundary)

`NoteEditorHost` (Noto.Windows) is the only thing that edits text. Everything outside it sees this surface and nothing else:

| Member | Meaning |
|---|---|
| `Load(NoteId, string content)` | show this note's markdown source |
| `string Markdown` | the current markdown source (ADR-004: markdown is the truth). Named `Markdown`, not `Content`: the host is a `UserControl`, whose `Content` is its visual child |
| `event ContentChanged` | the source changed (P2.1 continuous persistence subscribes here) |
| `event LeaveRequested(EditorLeave)` | the user asked to leave: `Escape`, `Next`, `Previous` |
| `void PlaceCaret(CaretPlacement)` | `Start`, `End`, or a point (P2: a hit-tested position) |

> **Dated note (2026-11-30).** `Load` now also takes the note's mode (`Load(NoteId, string markdown, NoteMode mode)`, ADR-017's mode amendment).
> The other members are as listed.

- In P1 the host contains a `TextBox`: the plain source, exactly as today.
- In P2 its *inside* becomes the rich editor, driven by Core's markdown model and edit transforms. Callers do not change.
- A guard test holds the seam: no file but the host's own references its inner control.

The **read view** has the same kind of seam: one method builds a card's body from its content and fold state. P1 shows the source as text; P2 renders the same Core span model, read-only.

### 4. List mechanics

- The stack is a WinUI `ListView`, reusing `ListRow`'s states from Slice 1, with variable-height containers. Its `ItemsStackPanel` keeps its scroll offset when a card changes size, and the card being edited is 10 lines tall unless the user expands it (ADR-017's 2026-11-05 amendment: the default re-anchoring crashed WinUI on a ~100 KB card replaced twice; the card was then capped at the stack's height, and since 2026-12-02, #326, at 10 lines: see §2). `ListView` is kept, not `ItemsRepeater`, because it brings:
  - virtualisation;
  - single selection;
  - keyboard focus movement;
  - reorder (P1.9);
  - UI Automation list semantics (position in set, selection);
  - theme transitions.
- Only realised cards exist. Only the Editing card holds an editor and its bar: both are `x:Load`ed from the card's `IsEditing`, and its read view stays built, hidden while the card is edited (`ReadVisibility`, #337), so unchanged text is not drawn again when it is left. Inside a `DataTemplate` the bound `x:Load` calls `FindName` on the template's own root (checked in the generated code), unlike a `Window`, which has none.
- The unsaved text is the session's, not the editor's: every change is copied to it, and a realised editor loads it. A recycled container therefore loses nothing.
- Selection = the Focused or Editing card. It is remembered per folder for the session, and across restarts from P1.11.
- **Amended 2026-11-22 (#242, parity C10):** a folder orders its cards by its own sort: Manual (O2, the default), Name (the title, culture-aware, case-insensitive), Date created or Date modified (`UpdatedAt`, the contract's stamp, so a pin or fold counts; both newest first). Pinned cards stay first in every order, and ties keep the manual order (`Noto.Core.Folders.NoteSorts.Apply`, applied by `NoteStackSession.Read` over Q2's O2 rows). It is stored on the folder, `Folders.NoteSort` (migration 6, additive, no safety copy), not a settings family: it is user-authored state about a folder, like `IsCollapsed`, it goes with the folder into a backup, and a family keyed by folder id would leave rows behind a purged folder. Chosen from the list bar's More menu (Sort by, radio items). A sort never writes a note's `SortOrder`, so Manual restores the order the user made. In any other sort, drag and the move commands are refused with "Sorted by name: choose Manual to arrange notes yourself" (the menu's moves disabled). A sorted stack places a card whose title or time changed when it is next read, and on Escape from its editor: never on a save, so a card does not move while it is typed in, and not on the other ways out of editing, so it does not move under a click or Ctrl+Alt+Up/Down on the way to another card.

### 5. Keyboard (complete map: implementation plan §10)

| Where | Key | Effect |
|---|---|---|
| stack | Tab | into the stack, onto the selected card |
| card focused | Up / Down | previous / next card |
| card focused | Enter, F2 | edit, caret at end |
| card focused | Esc | the Escape setting (leave folder or hide), as today |
| card focused | Shift+F10, Menu key | the card's context menu |
| editing | Esc | leave editing (save); the card stays focused |
| editing | Ctrl+Alt+Up / Down | edit the previous / next card (G11, G12) |
| editing | Tab | leaves the editor (no tab character in P1). Since P2 it indents a list item, and in a Code note types four spaces (ADR-017); elsewhere it still moves focus |
| anywhere in the stack | Ctrl+N | new note at the configured placement (B5), editing |
| anywhere in the stack | Ctrl+Alt+Backspace | delete the focused / editing note (soft) |

### 6. Pointer

- Clicking a card edits it, at 10 lines (#339); a press outside the card being edited, inside the drawer, leaves it (§2, #325). Single-click versus double-click (J7) applies to **folders** only: a note does not "open", it is edited in place, and a note card has no double click. The Settings description changes from "Folders and notes" to "Folders" in P1.3.
- Right-click opens the context menu.
- Drag reorders (P1.9).

### 7. Deletion, confirmation and feedback

| Action | Confirmation | Feedback |
|---|---|---|
| Delete note (soft) | none (B7 BETTER) | "Note moved to the Recycle Bin", with **Undo**, announced (live region) |
| Delete folder (soft, notes included) | flyout: "Delete *X* and its *n* notes? They go to the Recycle Bin." | as above |
| Restore | none | "Restored", announced |
| Delete permanently / Empty Recycle Bin | dialog; Cancel is the default; the wording says it cannot be undone | announced |

**Undo (2026-12-27, #375).** It is a toast at the foot of the notes, in the New note button's place, for 8 seconds (ADR-011, `Toast`).
Undo brings the note back where it was, selected and with focus. It goes sooner when something else is said or the folder is left.

The Recycle Bin is its own surface, opened from the folder surface (P1.3). Its rules are deletion-semantics §13.

### 8. Accessibility contract (every P1 PR; decision 10)

- A card's UI Automation name is its title (first line, B16), with its states in the help text: pinned, folded, colour name. The editor host is named "Note content".
  - **Amended 2026-11-17 (#201):** Narrator reads a list item's name and position, never its help text, item status or full description (measured on v0.2: "Work, 1 of 2", "Folded note, 2 of 2", no hint after 5 s). So a folder row's and a card's name is its title followed by its state, comma-separated, only when it has state: "Work, Pinned", "Weekly sync, Folded, 3 lines hidden", "Shopping, Blue", "Draft, Pinned, Folded, 2 lines hidden, Green", "Notes, Code" (a mode other than Markdown, #195). The help text, item status and full description keep the state as before (a folder's also its note count, which is on the row and stays out of its name). The words come from one place, `Noto.Core.Workspace.RowState`, for both the name and the help text. The name is the row's container's fallback, its item's `ToString`, read each time it is asked, so it follows a pin, fold, colour or mode at once; no code names the container. Search results and the Recycle Bin are unchanged. Tools that find a row by its title match the name's title part (`Get-RowTitle` in `tools/validation/NotoValidation.psm1`).
- Every action is reachable from the keyboard and from the context menu. No pointer-only path.
- Every command result is announced through a live region.
- High Contrast:
  - card colour is shown as a stripe or border in system colours, never as a fill;
  - the focus ring is Slice 1's two-tone ring;
  - no backplate.
- Theme transitions follow Windows animation effects (verified at P1.2).

### 9. Where the code goes

| Concern | Layer |
|---|---|
| Ordering, placement, pin, fold, lifecycle rules | Core / UseCases (they exist; P1 adds the missing commands) |
| The open folder's notes, the one editing card, its unsaved text; save before every way out of editing | `NoteStackSession` (UseCases/Workspace): framework-free, so the rules that keep typed text are tested against real SQLite |
| Cards, focus, notices, menus; dispatching through the session | `MainWindow` (Noto.Windows): binds the session to the `ListView`; no rules |
| Card visuals, states, bars | Noto.UI styles and templates (tokens only) |
| `NoteCard`, `NoteEditorHost` | Noto.Windows user controls |

`MainWindow` keeps window orchestration and stops growing: each P1 PR moves the code it touches into its presenter.

## Consequences

- P2 changes only the inside of `NoteEditorHost` and the read view.
- The note list's "open a note" path, `EditorRoot` and their tests are retired in P1.3, which is behaviour-preserving for create, edit, save-on-leave, delete, Escape and the drawer. One deliberate change: Ctrl+N works in the editor too (§5), saving the card first.
- Variable-height virtualised cards with an inline editor are the riskiest UI mechanics in P1. P1.3 includes a focused runtime check, `tools/validation/Invoke-NoteStack.ps1` (focus, keys, menu, save on every way out), which the roadmap allows.

## Alternatives considered

| Alternative | Why not |
|---|---|
| Keep drill-in (list → editor) | Fold, the note bottom bar and per-note width have no meaning in it; rejected by decision 1 |
| `ItemsRepeater` stack | Selection, keyboard navigation, reorder and list semantics would all be hand-built; more code, weaker accessibility |
| An editor in every card | Memory and focus cost per card; contradicts "one Editing card" |
| A single editor re-parented between containers | Fragile under virtualisation (containers are recycled) |
