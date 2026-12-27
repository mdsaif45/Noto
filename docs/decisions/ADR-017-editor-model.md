# ADR-017 — The editor model: hidden markup over the source

**Status:** Accepted: the architecture (§1–§4). **Provisional:** the long-note constraints (§5). **Release-candidate gates:** §6 and the list under Verification.
**Date:** 2026-11-03
**Related:**
- ADR-004 (markdown content, invisible markdown), ADR-010 (commands and events), ADR-011 (design system), ADR-016 §3 (the `NoteEditorHost` seam)
- `docs/roadmap/basic-release.md` Phase C; `docs/roadmap/implementation-plan.md` P2, §4.1, §10 (shortcut map), risk R2
- Evidence: [the hidden-markdown spike](../architecture/spikes/hidden-markdown.md)

---

## Context

ADR-004 fixes the format: markdown is stored and is the truth, and SideNotes-style invisible markdown, with markup hidden while you type, is a parity requirement. ADR-016 fixes the boundary: `NoteEditorHost` is the only thing that edits text. Outside it there are `Load`, `Markdown`, `ContentChanged`, `LeaveRequested` and `PlaceCaret`, and P2 replaces only its inside.

The implementation plan places the model in Core (a markdown model plus pure edit transforms), the save policy in UseCases, and only "applies edits and spans, no rules" in the host. It names the editor its largest risk (R2).

Before this decision, nothing showed that a WinUI 3 `RichEditBox` could do it, or how fast. The spike measured it.

## Problem

How does the editor show live-styled markdown with its markup hidden, so that:
- the markdown stays the truth;
- every edit is a pure Core transform;
- the WinUI control never owns the model;
- caret, undo, UI Automation, IME and performance all hold?

## Options considered

| Option | What the control holds | Verdict |
|---|---|---|
| **A. Same text, hidden markup** | The markdown source, character for character. Markup characters carry the `Hidden` format | **Chosen** |
| B. Visible text plus an offset map | Only the visible text; Core maps every visible offset to a source offset and back | Rejected |
| C. A custom-drawn text control | Glyphs drawn by Noto (DirectWrite / Win2D) | Rejected |
| D. A web editor in WebView2 | CodeMirror or ProseMirror | Rejected |
| E. The plain `TextBox`, permanently | The source, unstyled | Rejected as the end state (ADR-004). A plain-source fallback for long notes is only a provisional constraint (§5) |

## Decision

This ADR decides three different kinds of thing, and only the first is settled:

| Category | What | Status |
|---|---|---|
| **Accepted architecture** | Markdown source preserved character for character (§1); hidden-markup RichEdit model (§2); Core/host separation and Noto's own undo (§3); incremental formatting (§4) | **Accepted.** Changed only if later evidence shows the model is fundamentally unsuitable |
| **Provisional implementation constraints** | The 400-markup-span threshold; the long-note plain-source fallback; the exact performance behaviour of large notes (§5) | **Provisional.** Derived from the spike's synthetic, markup-dense corpus. Revalidated during the real editor implementation and the RC performance campaign. Not a product requirement |
| **Release-candidate gates** | Narrator behaviour (§6); IME and `Win+.`; spell check; High Contrast; reduced motion; realistic large-note performance | **Open.** Each is decided by testing the real user experience in the RC campaign, not by the spike |

A spike limitation does not become the product specification by being written down here.

### 1. The document is the source

The host is a `RichEditBox` inside `NoteEditorHost`; the seam does not change.

| Rule | Why (spike evidence) |
|---|---|
| The note is loaded with line breaks normalised to LF: CRLF and a lone CR each become `\n` | RichEdit stores one character per break, so the LF source and the document have the same offsets (finding 2) |
| The text is read back with `GetText(TextGetOptions.UseLf)`, never `NoHidden` | It returns exactly the source, hidden markup included (finding 1) |
| Stored markdown is LF from the first P2 save | Today's `TextBox` stores lone CRs. Both read identically (`NoteTitle` already treats `\r`, `\n` and `\r\n` as one break), and LF is what every other tool expects of a markdown file |
| Nothing may put a character into the document that is not in the source: no RichEdit link fields, no list numbering, no embedded objects | Any of them breaks the 1:1 text, so the source would no longer be the document. Links are styled text that Noto opens itself (§3). Images wait for P3.0's own ADR |

### 2. Markup is hidden by format, never removed

- Markup ranges get `CharacterFormat.Hidden = On`. The caret skips them, Backspace deletes the visible character, and a typed character inherits the visible format beside it. RichEdit does all of this itself (findings 4–6).
- **Show markup** (G40, `Ctrl+Shift+R`) restyles markup as dimmed instead of hidden. The text is the same; only the format changes.

### 3. Core owns the model; the host applies it

```
            Core (pure, dependency-free)                    Windows: NoteEditorHost (no rules)
  ┌──────────────────────────────────────────┐     ┌────────────────────────────────────────────┐
  │ MarkdownDocument.Parse(text)             │     │ Load: spans → one RTF string → one SetText │
  │   → blocks, inline spans, markup ranges  │────▶│ Restyle a block: spans → TOM (batched)     │
  │                                          │     │                                            │
  │ EditCommands.X(text, selection)          │     │ A chord (§10) → the Core command → apply   │
  │   → TextEdit? (null: not applicable)     │────▶│   its TextEdit to the document              │
  │                                          │     │                                            │
  │ TextDiff.Between(before, after)          │◀────│ TextChanging (IsContentChanging) → read    │
  │   → the TextEdit the user just made      │     │   GetText(UseLf), report the change        │
  │                                          │     │                                            │
  │ EditHistory: undo / redo of TextEdits    │◀───▶│ Ctrl+Z / Ctrl+Y / Ctrl+Shift+Z             │
  └──────────────────────────────────────────┘     └────────────────────────────────────────────┘
```

**The contract** (types are fixed here; P2.2–P2.5 implement them):

| Type | Shape | Meaning |
|---|---|---|
| `TextSelection` | `(int Anchor, int Active)` | UTF-16 offsets into the LF source; `Anchor == Active` is a caret |
| `TextEdit` | `(int Start, int Length, string Replacement, TextSelection After)` | Replace `[Start, Start + Length)` with `Replacement`, then select `After`. Every change to a note's text, typed or commanded, is one of these |
| Edit command | `static TextEdit? Command(string text, TextSelection selection)` | Pure. `null` when it does not apply, and then nothing happens. Every D-row command (bold, heading, list, task, indent, move line, …) is one |
| `MarkdownDocument` | parsed from a string | Blocks with source ranges; inline spans `(kind, range)`; markup ranges. Hand-written for SideNotes' subset (plan §4.1); Markdig stays the fallback |
| `TextDiff.Between` | `(before, after) → TextEdit` | The common prefix and suffix. 0.43 ms to read 100 KB back, so a keystroke costs nothing measurable |
| `EditHistory` | a stack of applied `TextEdit`s and their inverses | Units: one command; one run of typing (broken by whitespace, a caret move or a pause); one IME composition; one paste |

**The host's whole job**, and nothing more:
- apply a `TextEdit`;
- report a user's change as a `TextEdit`;
- turn Core's span kinds into design tokens (Noto.UI) and apply them;
- route the editor chords of §10 to Core commands.

The host decides no rule; a guard test enforces this (P2.5).

**RichEdit's undo is off.** `UndoLimit = 0`, and `Ctrl+Z`, `Ctrl+Y` and `Ctrl+Shift+Z` go to `EditHistory`. RichEdit records Noto's restyles as undo steps, so its `Ctrl+Z` would undo a restyle instead of the user's typing (finding 8). D55 wants undo grouped by command anyway, and only Core knows what a command is.

**RichEdit's formatting chords are off.** `DisabledFormattingAccelerators = All`; Noto owns the chord map (§10; finding 7).

**A format-only change is ignored.** `TextChanging.IsContentChanging` is false for Noto's own restyles, so they are never reported as edits (finding 10).

### 4. Styling: as few calls as possible

Each formatting call costs 0.2–0.4 ms, and more as the note grows; nothing in the control changes that. Typing itself costs about 1 ms or less at any size. So:

| When | What the host does | Measured (grow layout) |
|---|---|---|
| Editing starts | Parse; write the spans as one RTF string; one `SetText(FormatRtf)`. The text is unchanged (finding 1) | 6.8 ms (541 chars) · 34 ms (2.6 KB) · 79 ms (5 KB) |
| A keystroke inside a block whose span structure is unchanged, away from a span boundary | **Nothing.** The typed character already has the right format (finding 6) | 0.4–0.6 ms (RichEdit's own insert) |
| A keystroke that changes the block's spans, or lands on a span boundary | Re-parse the block; reset and restyle it through TOM, batched. A fence change restyles to the next fence | 1.7–4.7 ms median, ≤ 7.7 ms max up to 5 KB |
| A command | Apply its `TextEdit`, then the same block rule | as above |
| An IME composition | **No restyle while it is active** (`TextCompositionStarted` … `Ended`); one restyle when it ends | — |

### 5. Long notes (PROVISIONAL: an implementation constraint, not a product decision)

**What the spike measured.** On a synthetic corpus of dense markdown (about one span per 12 characters, the worst case):
- styled load: 79 ms at 5 KB, 174 ms at 10 KB, 2.8 s at 100 KB;
- restyling a 100 KB note progressively, in RTF slices, kept the text and the caret, but blocked the UI thread for 230–409 ms per 3 KB slice;
- span-by-span TOM took 35 s;
- plain source loaded 100 KB in 140–324 ms (today: 479 ms) and typed at about 1 ms.

**The working constraint until better evidence exists:**
- a note is live-styled when it holds at most **400 markup spans** (`StyledSpanLimit`), about 5 KB of that dense corpus;
- above it, the note opens as plain source with the same editor and commands;
- the mode is chosen when editing starts and does not change under the caret;
- the read view follows the same rule.

Both the number and the fallback are **provisional**. They are an engineering boundary from one synthetic corpus on one machine, not v0.1 behaviour.

**What the real editor work must establish** (the parser, P2.2, and the rich host, P2.5, each measure it; the RC performance campaign confirms it):

| Question | How |
|---|---|
| How often is the threshold actually reached? | Span counts over a corpus of realistic notes: short lists, meeting notes, long-form prose, code-heavy snippets, checklists, pasted documents. Not only the synthetic dense corpus |
| Do normal long-form notes stay fully styled? | The same corpus, loaded through the real host, on the RC reference machine |
| Is a better incremental strategy possible? | Candidates: styling only what is visible plus a margin, with off-screen text unstyled until it scrolls in; cheaper restyle units; fewer runs per span; work off the UI thread wherever the control allows. Each one measured, not assumed |
| Can the fallback be avoided for practical notes? | It must be, wherever the measurements allow |
| What is the real user-visible budget? | Set from those measurements against quality-gates.md (note switch, large-note render, responsive typing), not from this spike alone |

**What the real host measured (the editor slice, 2026-11-03).** On a frozen Release build, notes built from realistic, markup-heavy content (about 95 spans per 1,000 characters):

| Note | First frame after opening | Work per keystroke |
|---|---|---|
| 5 KB | 18 ms | 3–12 ms |
| 20 KB | 151 ms | 3.5–4 ms |
| 50 KB | 152 ms | 4–15 ms |
| 100 KB | 309 ms | 4–9 ms |

Today's plain TextBox takes 479 ms for 100 KB. **No fallback is implemented: every note is styled.** The constraint stays provisional only until the RC reference machine confirms these numbers. Scrolling a very long note is not yet measured.

> **Dated note (2026-11-30).** `StyledSpanLimit` was the spike's working name: no such constant exists in the code. The fallback is not implemented and every note is styled, as the paragraph above says. The 400-span number stays provisional; only the RC reference machine can retire it.

**The rule meanwhile:** a normal note is never silently degraded from polished rendered editing to raw markdown merely because it is long. If any fallback survives into v0.1, it is an intentional, documented UX decision, validated on representative real-world notes, with its own visible presentation, and it gets its own entry in this ADR.

### 6. Accessibility (RELEASE-CANDIDATE GATE)

**The finding (spike finding 11):** RichEdit's UI Automation `TextPattern` exposes the underlying markdown source, markup included. This is a fact about the control, not an accepted v0.1 behaviour.

**The release decision, made in the RC campaign by testing Narrator over styled notes:**
- **if** Narrator reading the source markdown is understandable and usable, the behaviour is documented and accepted;
- **if** it is noisy or confusing, it is a **v0.1 accessibility defect**. It is then investigated and fixed with whatever preserves §1's markdown-source invariant:
  - an accessible projection, an automation peer or custom text provider that reports the visible text;
  - Show markup on whenever a screen reader is active (SPI_GETSCREENREADER);
  - another architecture that keeps the invariant.

The spike classed a custom text provider as high risk. That is an implementation preference, not a reason to reject the investigation: the requirement is the user's experience.

**Also RC gates:**
- **Spell check** stays on (`IsSpellCheckEnabled`); whether hidden markup disturbs it is checked visually.
- **IME and `Win+.`:** RichEdit is TSF-native, and §4's composition rule keeps Noto out of the way. Not exercised here: no IME is installed.
- **High Contrast and reduced motion:** the styling uses theme tokens only, and is verified in the RC campaign.

**Unchanged:** `Esc`, `Tab`, `Ctrl+Alt+Up/Down` and the other leave and navigation keys are the host's, exactly as in P1 (ADR-016 §5).

### 7. Order of the remaining Phase C work (implementation plan §8, unchanged)

```
P2.1 continuous persistence ──▶ P2.2 MarkdownDocument ──▶ P2.3 formatting commands ──▶ P2.4 structural editing
  (needs only the seam)            (Core, pure)              (on the plain editor)        (indent, move line, tasks)
                                                                                                │
P2.9 quick formatting ◀── P2.8 modes, spell ◀── P2.7 paste ◀── P2.6 hidden markup ◀── P2.5 RichEditBox host,
                                                                   + toggle              rendering, EditHistory, links
```

P2.3 and P2.4 run on today's plain editor through the same `TextEdit` contract, so they are usable, and fully unit-testable, before the rich host exists.

### 8. P2.1 precisely: continuous persistence (2026-11-03)

Parity B19: notes save themselves; there is no save command. Before P2.1, text was written only when the user left a card, hid or closed the window, or the session ended. A crash or a kill lost everything typed since.

| Rule | Detail |
|---|---|
| **When** | After `Autosave.Quiet` (1 s) without a change. Never later than `Autosave.Longest` (5 s) after the text first became unsaved, however steadily the user types. `Autosave.Delay` (UseCases, pure) is the whole policy |
| **How** | The same save as leaving a card (`TrySaveCard`): one `UpdateNoteContent` dispatch. The card keeps editing |
| **Explicit saves stay** | Leaving, another card, Ctrl+N, move, fold, hide, close and session end still write at once. Any attempt takes the pending write's place |
| **Text typed back to what is stored** | Nothing is written |
| **Failure** | As every save: the text is kept, the card keeps editing, the notice says why. A failed attempt restarts the bound, so a note that cannot be saved is retried at the normal pace, not on every key. No timer overwrites a failed close's "close again to discard" notice |
| **No new UI** | No Save button, no save command, no "saved" indicator (B19) |
| **Durability** | Each write is one committed SQLite transaction (WAL, `synchronous = NORMAL`, `NotoDatabase`). It survives Noto crashing or being killed; a power loss can lose the latest transactions. A crash or kill loses at most the last 5 s of steady typing, or 1 s after a pause |
| **Cost** | One save measured 26–27 ms for short and 100 KB notes (quality-gates.md, #11). That is at most once a second after a pause, and once every 5 s while typing steadily. Each write moves `UpdatedAt`; nothing orders by it |

**Not settled here (later work, not P2.1's):**
- A write while an IME composition is open stores the composition text as the editor reports it; the next write corrects it. The rich host (P2.5) keeps §4's composition rule.
- A database held by another process blocks a write for up to `busy_timeout` (5 s), as it already does for every save. That is P10's storage-fault work.

**Verification:**
- `AutosaveTests`: the bounds, the delay at every boundary, steady typing landing on 5 s.
- The stack guards.
- Runtime, on a frozen build:
  - `Invoke-EditorSaveOnClose.ps1` cases 7 (written while editing; a kill loses none of it; the integrity check; a clean restart) and 8 (the 5 s bound under steady typing);
  - `Invoke-NoteStack.ps1` cases 8, 9, 32 and 40, which now expect the write;
  - every harness that forces a failed save bins the note before typing, so autosave cannot write first.

Parity B19 stayed `[ ]` until the RC re-score (implementation plan, decision 4). It is `[x]` since the v0.2 score (2026-11-13).

### 9. The editor slice precisely (2026-11-03)

What the first user-visible editor holds, and the decisions the code made that this ADR did not already:

| Decision | Why |
|---|---|
| A card's **read view renders** the same parse (`MarkdownReadView`): markup left out, a bullet and a box drawn for list markers and boxes (since 2026-12-26, #375, the box is an icon, with its ☐/☑ still in the text for screen readers; high contrast and paper show the character); plain text above 20,000 characters | A stack you scan should read like notes, not source. In high contrast it sets no colour of its own: on a selected row that is HighlightText, and GrayText there measured 1.37:1 |
| The editor answers **UI Automation's Value pattern** with the source (`EditorBoxAutomationPeer`) | RichEditBox exposes only Text; the TextBox it replaced had Value too, and every validation harness reads and writes the note through it |
| **Caret keys are marked handled** after RichEdit moves the caret | Measured: an unhandled Ctrl+End reached the stack's ListView, which moved its selection and edited the last card |
| A command, Enter or paste **first reads back the last keystroke** (`Flush`) | Measured: RichEdit raises TextChanged after the key, so Enter right after typing continued the list one character early |
| An editor **attaches on data-context change** as well as on load | Measured: a recycled container realised with the previous card's data loaded nothing when the editing card arrived |
| **One Format button** on the editing card's bar, a menu of every command with its key; Enter continues and ends lists; Shift+Enter is a plain line break; paste is plain text | Keyboard-first with one quiet affordance; formatted paste is P2.7's |

Still to come (editor polish, §10): Tab to indent list items and Alt+Up/Down to move lines (P2.4), a rendered checkbox inside the editor, formatted paste (P2.7). The IME, spell check and Narrator RC gates of §6 stay RC gates.

### 10. Editor polish precisely (2026-11-03)

| Decision | Why |
|---|---|
| **Tab** in a list item indents it by its marker's width; **Shift+Tab** removes one tab or up to that width of spaces. Outside a list, or a selection that is not all list items, Tab moves focus as before | Nested text lines up under its parent's text, as CommonMark reads it. The P1 contract (Tab never types a tab) holds |
| **Alt+Up/Down** move the selected lines; a selection ending at a line's start does not take that line. **Ctrl+Alt+Up/Down** still leave for another card: they are checked first | G38, G39, and ADR-016 §5 unchanged |
| A task's **checkbox is drawn in the editor**: its marker and box stay in the text, drawn in the editor's own surface colour so they keep their width, and a glyph overlay (`TaskMarks`) draws ☐/☑ over them. The overlay takes no input and is `Raw` to UI Automation. A click with no selection on the drawn box toggles the task through `ToggleTaskDone`; a click on the text or a drag never does | The source never changes shape (§1), offsets stay 1:1, and toggling is the same Core command as Ctrl+. and the menu. With Show markup on, or above 300 tasks, no overlay is drawn and the source boxes show, dimmed. Narrator still reads the source box: §6's RC gate is unchanged |
| The note's **first line is bold** when it is plain text of 120 characters or fewer (`MarkdownDocument.Title`; 2026-12-26, #375), on its card and in its editor. Not a heading, list, quote or code; not in Code and plain text notes; not on paper | Cards are scanned by their first line, which is already their name everywhere else. It is a look, never markup: the source does not change. The limit keeps a note that is one long paragraph from being all bold |
| **Ctrl+V** pastes clipboard HTML as Markdown (`HtmlToMarkdown`, Core): the §2 subset only, links kept only for http, https, mailto and file, script and style dropped, nothing fetched. With no HTML, or with **Ctrl+Shift+V**, the text is pasted plain. A clipboard held by another app makes the paste do nothing | A paste from a browser keeps its bold, links, lists and headings as Markdown, never as foreign markup. One undo step, as every edit |
| A heading that is not the note's first line has **8 pt above it** | Sections read as sections; the load and the restyle set the same space |
| **The exit "hang" was a crash in the framework's teardown; Noto now ends its own process when it is done** | Found 2026-11-03 (`Invoke-ExitCycles.ps1 -TypeChars 60`, `Invoke-Editor.ps1`): after Noto's last close work, `Microsoft.UI.Xaml.dll` 3.2.3 tearing the window down faulted (access violation `0xC0000005`), at more than one place: `+0xa0981` in 21 of 40 closes made while a card was editing, `+0x4a8b5b` on a close after leaving the editor. Windows Error Reporting then held the process about 11 s with every thread suspended: the "hang" seen twice, and why an in-process watchdog could never end it. Nothing of Noto's is left by then, so the window's `Closed` releases everything (the database's connections included) and ends the process (`ProcessEnd.Now(0)`, `TerminateProcess`, exit code 0). The framework's teardown never runs. The watchdog this row first described is removed: it could not act during a crash report |
| **Nothing is lost by ending the process** | Every write is synchronous on the UI thread and committed by the time `Closed` runs (the close saved, or the user chose to discard); the log opens and closes its file for every line; the database's pooled connections are closed (`NotoDatabase.Release`, the final WAL checkpoint) before the mutex is released and the process ends. Guards: `TrayLifetimeGuardTests` (one `ProcessEnd.Now`, only after `ReleaseResources`); `PersistenceTests` (the release frees the file with every write in it) |
| **Every save reads back the last keystroke first** (`ReadBack`) | Measured (`Invoke-Editor.ps1` case 20): a key and Escape in one input batch left the card without the key, because RichEdit reports the change after the next key. Leave, hide, autosave, session end and close all save through one path, which now reads back first |

**Measured, open (performance campaign):** in a 100 KB note, Ctrl+End takes 920–964 ms from the key to the caret, and Ctrl+Home 461–481 ms (`Invoke-Editor.ps1` case 19; one UI Automation poll is 7–10 ms of that). The build before this slice measures the same, so it is not a regression. Its cause is not yet established; §5's large-note work owns it.

## Rationale

- **Option A is the only one where the source never stops being the text.** Fidelity, offsets, caret and typing all come from RichEdit itself (spike findings 1–6). B needs a second text kept consistent through every IME composition, autocorrect, paste and UI Automation read; one mapping slip is data loss. A cannot slip, because there is nothing to map.
- **Pure transforms make the host replaceable** (R2). If `RichEditBox` ever fails a gate, only the host is rewritten; commands, history, parser and tests stay.
- **The measurements are recorded, not generalised.** Each number in §4 and §5 is in the spike's raw output. §4's cost model holds the architecture; §5's numbers are one synthetic corpus on one machine, so they stay provisional until real notes and the RC reference machine are measured.

## Consequences

**Positive:**
- markdown stays the truth in storage, in the editor and in exports;
- every editing rule is a Core unit test;
- typing stays at RichEdit's own speed at any size;
- the seam and its callers are untouched.

**Negative:**
- Noto writes and owns undo and redo;
- every restyle is deliberate, with no free "style everything" pass;
- large-note behaviour is not settled (§5): the real editor work must measure it on realistic notes before v0.1;
- screen-reader behaviour is not settled (§6): the RC Narrator pass decides it, and a noisy result is a v0.1 defect;
- stored text moves from CR to LF on each note's first P2 save. The text itself is unchanged, but it is a write.

**Guards (added with the code they protect, P2.5):**
- no file but the host references the inner `RichEditBox`;
- the host sets `UndoLimit = 0` and `DisabledFormattingAccelerators = All`, and never calls RichEdit's `Undo` or `Redo`;
- the host never uses `Link`, list numbering or embedded objects;
- the host never reads text with `NoHidden`;
- no editing rule lives in Noto.Windows.

## Alternatives rejected

| Option | Why not |
|---|---|
| **B. Visible text plus an offset map** | Two texts and a mapping to keep correct through IME, autocorrect, paste, undo and UI Automation; every caret and selection translated both ways. The spike shows A gets 1:1 offsets free |
| **C. Custom-drawn control** | Text accessibility, IME/TSF, spell check, selection and caret all hand-built: the R2 risk in full |
| **D. WebView2 editor** | ADR-004 forbids a web view for notes. It puts a browser engine, and its memory, into a background utility (principle 9) |
| **E. Plain `TextBox` forever** | ADR-004 rejects it as the end state |
| RichEdit's own undo, made to skip restyles | WinUI's `RichEditTextDocument` has no way to suspend undo recording; its only lever, `ClearUndoRedoHistory`, would erase the user's history with each restyle |
| Progressive styling of long notes **in RTF slices**, as measured | 230–409 ms of UI-thread blocking per slice (§5). Other incremental strategies are not rejected: §5 requires them to be measured |

## Verification

**Each later Phase C PR: cheap gates, plus:**

| PR | Its own gate |
|---|---|
| P2.2 | Parser round-trip and span tests over SideNotes' subset and the spike's fidelity corpus; parse of 100 KB ≤ 10 ms; **span counts over a realistic-note corpus** (§5) |
| P2.3, P2.4 | One pure test per command, including a "not applicable" case; mutation testing |
| P2.5 | A focused runtime check on a frozen build that re-measures §4's numbers and answers §5's questions on the realistic corpus, including at least one better incremental strategy; the guards above; mutation testing of `EditHistory` and `TextDiff` |

**RC campaign (release-candidate gates):**
- Narrator listening over styled notes (decides §6);
- a Japanese IME and `Win+.` in a styled note;
- spell check with markup hidden;
- High Contrast and reduced motion;
- realistic large-note performance on the reference machine (confirms or removes §5's constraints).

## Amendment: large notes (2026-11-05, the performance and stability slice)

Measured on frozen Release builds with the release baseline (`Invoke-Baseline.ps1`), on a 98,866-character note in a folder of other cards:

| Finding | Before | Now |
|---|---|---|
| A change of 2,048 characters or more (a paste over the note, its undo, a theme switch, Show markup, a fence opened over the rest of the note) | made in place and restyled span by span: 6.5–10.8 s, the UI frozen | the whole note set again, styled in one call as loading does: about 200 ms |
| Replacing all of the note twice, among 50 cards | Noto ended inside WinUI (0xC000027B), the stack's `ListView` re-anchoring on a card tens of thousands of pixels tall | the stack keeps its scroll offset (`ItemsUpdatingScrollMode="KeepScrollOffset"`): no crash in 10 cycles at 100 KB and 6 at 150 KB |
| A keystroke, key to change (user-visible) | 104 ms at 50 KB, 259 ms at 100 KB: the card grew with its text, so each keystroke laid out the whole note to report its height | 21 ms and 18 ms |
| UI Automation's SetValue (a screen reader, dictation) | replaced the whole document | makes only the change, as typing does |

So §4's "it grows with its text inside the card; the stack scrolls" changes to: **it grows with its text up to the stack's own height; a longer note scrolls inside its card while it is edited.** Short notes look and behave as before. The checkbox and picture overlays are placed from RichEdit's view as before and follow its scroll by one shift, clipped to the card. A caret placed by search or by entering a card is brought into view inside the card first, then the card into the stack's view. The decision was the owner's (2026-11-05), between this, a cap for large notes only, and keeping the design with a documented limit.

> **Amended 2026-12-02 (#326):** the cap is no longer the stack's height but **10 lines of the note's own text**, and the card
> has an expand / collapse button on its bar for the note at full length (ADR-016 §2). A note longer than 10 lines is still
> scrolled by RichEdit's own scroller inside the card, which has no bar: the host moves it to keep the caret's line in view
> and for the mouse wheel, which scrolls the note while it can scroll that way and then the page (no nested bar; touch and
> pen pans over a note move the page); the scroller takes no scrolling of its own so exactly one thing moves per wheel
> notch (`NoteEditorHost.Height.cs`). The overlays follow the scroll by one shift as before.
> The measurements above stand for the expanded view, which is as tall as the note, so it is as slow per keystroke as the
> card was before the cap; the stack's `KeepScrollOffset` is kept for the same reason.
>
> **Amended 2026-12-04 (#340):** the part of the above that took the scrolling from the user is reversed. RichEdit's own
> scroller stays vertical-scroll Enabled with its bar hidden, and a wheel over the note moves the note (`NoteText.WheelTarget`,
> three lines a notch, `ChangeView` without animation, taken on the scroller's content presenter so the scroller's own wheel
> handling does not also move it), the page when the note cannot move that way; touch and pen pan it; the caret still moves
> it. A scroller whose mode is Disabled did not scroll (ADR-016's #340 amendment says what was and was not verified). The host
> places the caret at the start (`CaretPlacement.Start`, offset 0, scroll offset 0) when a card is opened by a click, Enter or
> F2, so a long note is read from its top.

## Amendment: highlight and the quick-formatting toolbar (2026-11-11, F8, #151)

**Highlight's Markdown form is `::text::`**, SideNotes' own (parity D6, inventory S6). ADR-004 already lists it in SideNotes' subset, and the implementation plan's Q8 fixed it beside underline's `==text==`. It is not CommonMark, as `==` is not, so another Markdown tool shows the colons; the note's text stays exactly what was written.

| Decision | Why |
|---|---|
| `::` counts only as a run of exactly two, flanking as `*`, and **never opens or closes inside a word**, as `_` never does | `std::vector`, `fe80::1` and `a::b` stay text. A run of one (`10:30`, `https://`) or three is text, as for `~` and `=` |
| A highlight is a span of its own, `MarkdownSpanKind.Highlight`, toggled by `MarkdownCommands.ToggleHighlight` like every inline style | One parse decides what is highlighted; the editor, the card and the toolbar ask it |
| Drawn from the theme (`MarkBrush`, `MarkTextBrush`): a highlighter's yellow with dark text in Light, a dark olive with white text in Dark (4.5:1 or better, `DesignSystemGuardTests`), the user's Highlight and HighlightText in High Contrast | In the editor it is RichEdit's background and text colour (code keeps its own surface, a link its colour); a card's `RichTextBlock` draws it with a `TextHighlighter`, a `Run` having no background |
| **The toolbar** (`NoteEditorHost.Toolbar`): bold, italic, underline, strikethrough, link, bulleted list, highlight and code (this order since 2026-12-27, #375), in a popup above the selection's first line (below its last when there is no room above), inside the editor's width | Each button runs the same `EditorCommand` as its key and the Format menu, so there is no second formatting path, and the WinUI control is still not the model |
| It never takes focus from the text: its buttons are not tab stops and take no focus on a click | Typing continues where it was; the keyboard path is the keys, which the menu teaches |
| It shows when a selection is complete: on the pointer's release, or as the keys change it; a caret, a click in the text, the editor losing focus or leaving the card hides it | Following a drag as it is made would flicker under the pointer |
| **Off in Settings** › Appearance › *Formatting toolbar* (`editor.format-toolbar`, default on) | SideNotes has it on; a user who formats with keys may not want it |
| No key for highlight yet | No chord was planned for it (implementation plan §G); the Format menu and the toolbar offer it |

## Amendment: a note's mode (2026-11-16, #195; parity D27, D28, D45)

A note is read as **Markdown** (the default, everything above), **Code** or **Plain text**. The mode is a reading of the same text, never a conversion: §1 holds in every mode, and switching back to Markdown renders as before.

| Decision | Why |
|---|---|
| Stored per note, `Notes.Mode`, by member name; migration 5 adds it with `Markdown` for every note, behind the pre-migration safety copy. No `CHECK`: an unknown value reads as Markdown (`NoteModes.Parse`) | `ADD COLUMN` rewrites no row, so content, `rowid` and the search index are untouched; a later fourth mode needs no table rebuild |
| Code and plain text are described by `MarkdownDocument.Parse(text, mode)`: one block per line, **no spans**. The host parses only through it | Styling, hidden markup, checkboxes, pictures and links all read the one parse, so none of them can appear: the text shows exactly as typed, and the host still decides no rule |
| Code: the code font (Cascadia Mono where Windows ships it, else Consolas, since RTF names one font), spell check off; Tab types four spaces (`NoteModes.CodeIndent`), Shift+Tab and Escape still leave. Plain text: the note font, spell check on, Tab moves focus | Four spaces look the same wherever code is pasted; Shift+Tab keeps a keyboard way out of a control that now takes Tab |
| Outside Markdown: formatting commands do nothing, Enter does not continue lists, paste is the clipboard's text only, and the toolbar and the card's Format button are hidden | Each would type Markdown into a note that does not read it |
| The card's read view shows the text as typed (Code in the code family), titled by its raw first line; the help text names the mode | A card that shows `**` is never mistaken for one that lost its formatting |
| Chosen from the card's menu (Mode › Markdown, Code, Plain text, the current one checked); Settings › General › *New notes are* (`notes.new-mode`) sets the mode Ctrl+N and the new-note shortcuts create in | D28's global default; a note's own mode never changes with it |
| Export writes each note's mode in `noto-export.json` as an optional field, without a new index version; backups carry it in the database | An older index reads as Markdown, and an older Noto still reads a newer index whole |

## Amendment: the editor's surface is the card's colour (2026-12-02, #331)

§4 hides markup by drawing it in the editor's own surface colour (`EditorPalette.Surface`, read from the editor's `Background`). That colour used to be the plain card fill (`SurfaceCardBrush`, and `SurfaceInputBrush` in the control's own hover and focus states), so a coloured card being edited showed a card-coloured box inside its tint. A coloured card is its colour read and edited alike.

| Decision | Why |
|---|---|
| The surface is one pure value, `NoteSurface.Of(style, card, tint, fill)` in Core: Background lays the note colour's tint over the card's fill, Bar is the card's fill, Fill lays the note colour's fill over it; blended per channel as the compositor blends the card's overlay, rounded to the nearest step | The card's layers, the editor's background and the hidden-markup colour cannot disagree, and the rule is unit tested without a window |
| One `SolidColorBrush` (`NoteEditorHost.Surface`) is the editor's `Background` **and** its `TextControlBackground`, `…PointerOver` and `…Focused` resources, so no state of the control paints another fill over the card's colour. Its colour is set when an editor is attached to a card, when the card's colour or the colour style changes, and at the start of every `RestyleAll` (a theme switch, a font or spacing change) | `RestyleAll` already runs wherever the palette may have changed, so the hidden-markup colour is always the colour drawn behind it |
| The host reads the card colour, tint and fill from collapsed probe elements bound by `ThemeResource` to the theme's own brushes, never from literals | A probe follows the host's theme exactly as the editor's other brushes do, high contrast included (its tint and fill are fully transparent by opacity, so the surface is the user's Window colour, as before) |
| The editing card keeps its selected state's fill (the card's own in Light and Dark), so its surface is computed from `SurfaceCardColor`; high contrast's Highlight selected fill is still covered by the editor's Window background, as before | Nothing about high contrast changes |

The card template still draws its own layers (the tint or the fill over the card's fill), so hover, pressed and selected keep working; `NoteSurface` is what they add up to. A theme file's change to the card colour or a note tint reaches the editor through the same restyle, as long as the brushes it reads are the theme's own; an explicit notification when a theme is applied belongs with the theme loader (#282).

## Future reconsideration criteria

Revisit if:
- §6's Narrator gate fails. That is a defect to fix within §1's invariant, not a reason to accept the noise;
- realistic notes or a better incremental strategy remove the need for §5's fallback. It is then deleted, not kept as a precaution;
- a Windows App SDK update changes formatting-call costs. The spike reruns in minutes;
- the real host (P2.5) shows that the model itself, not only its tuning, cannot meet the v0.1 bar. That, and only that, reopens §1–§4;
- P3's images need embedded objects. That needs its own ADR (P3.0) and must keep §1's "nothing not in the source" or replace it explicitly.

Do **not** revisit to make the control the model, or to hold a second, visible-only text. Both are what this ADR exists to prevent.
