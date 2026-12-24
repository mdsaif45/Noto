# Roadmap

**Status:** Proposed — milestone status reconciled with the code on 2026-12-01
**Last updated:** 2026-12-01: the v0.4 row, the status block and the M2 and M3 lines, after the merges of 2026-11-30 and 2026-12-01
**Strategy:** [strategy-audit-2026-09.md](../product/strategy-audit-2026-09.md)

Milestones are **capability targets, not dates.** Noto has no external deadline,
and inventing one would only distort scope decisions.

---

## The strategy in one line

> **Build an excellent Windows SideNotes first. Everything else comes after.**

```
  FOUNDATION ──> PARITY ──> HARDENING ──> v0.9 ──> EXPANSION ──> v1.0
```

Contextual notes, competitor features and Noto differentiators are real and
planned — they are simply **not the first product**. The architecture is
prepared for them (ADR-009); the schedule does not chase them.

---

## Releases

Releases ship slices of the capability milestones below. On GitHub, a release is a milestone of its own (`v0.2`), and each issue's body names the capability milestone it advances.

| Release | State | Plan | What it is |
|---|---|---|---|
| **v0.1** | released 2026-11-06 (the owner's decision); its GitHub release is still a draft, so v0.2 is the first published one | [basic-release.md](basic-release.md), [release-v0.1.md](release-v0.1.md) | The Basic Release: M0, M1 and M2, and the core of M3 |
| **v0.2** | released 2026-11-15 | [release-v0.2.md](release-v0.2.md), [milestone](https://github.com/mdsaif45/Noto/milestone/11) | The v0.1 scope that was not built, the owner's feedback and the gaps found with it; mostly M3, with M0, M1, M2 and M4 items |
| **v0.3** | built, tag gates open | [release-v0.3.md](release-v0.3.md), [milestone](https://github.com/mdsaif45/Noto/milestone/12) | The 20 MUST rows v0.2 left open, the edge surfaces included; every MUST row but A8 and A18 is `[x]` |
| **v0.4** | in progress | [sidenotes-parity.md](../product/sidenotes-parity.md), [milestone](https://github.com/mdsaif45/Noto/milestone/13) | SHOULD and ADAPT rows: printing, themes, shortcuts, and window opacity (F11, #293) first. Merged so far: duplicate, the backup folder, line height and paragraph spacing, clear formatting, folder sort, ask which folder, checked tasks to the bottom, imported files to the Recycle Bin, the picture preview, a default colour for new notes and a switch for colour chips, printing, a note as a picture, an optional Ctrl+Enter to hide, an empty-note placeholder, colour copy, Alt+P to pin, Move up and Move down in the menus, the refusal of in-window chords as global shortcuts, no activation over exclusive full-screen (#287), and the theme-file and shortcut decisions. Open: theme files (#269, PR #282) and the window opacity setting (#293, designed in [window-transparency.md](../product/window-transparency.md), not built) ([release-v0.3.md](release-v0.3.md), batch 9) |

```
  v0.2 by capability milestone
  M0  F16 crash-loop detection (#10)
  M1  F15 automatic backups (#15)
  M2  F2 slide-in from the edge (#145) · F12 dock spike (#153) · V2 mixed DPI (#30)
  M3  F3 pin shortcut · F4 folder counts · F5 + and search buttons · F6 fold pill
      F7 note colours · F8 format toolbar · F9 drop to import · F13 fonts · F14 chips
      F17 new-note hotkey · F18 note from clipboard · F19 clear tasks · F21 search hotkey
      V4 parity score (#146-#159, #162)
  M4  F1 Settings fix (#144) · F22 idle memory (#160) · V1 accessibility (#161) · V3 Windows 10 (#32)
```

The owner's feedback also named two items that belong to later milestones: F10, a screenshot that keeps its source (M5, #163), and F11, notes that come back with their site or document (M6, #164).

---

## Where it stands (2026-12-01)

> Reconciled with `main` on 2026-12-01. The block it replaces, dated 2026-10-13, predated v0.1. How each piece was
> delivered is in [history.md](../project/history.md); the evidence is in [progress.md](../project/progress.md).

Every item below carries one status, from this vocabulary only:

| Status | Means |
| ------ | ----- |
| **implemented** | Built and merged on `main`, with tests |
| **validated** | Implemented, and runtime-validated on a frozen Release build |
| **in review** | Built, tested and validated on a branch; its PR is open |
| **partially implemented** | Some of the item is built; what is missing is named |
| **designed, not implemented** | An ADR or contract exists; no code |
| **not started** | Nothing exists |
| **deferred** | Moved to a later milestone, with the reason |
| **dropped** | Deliberately not done, with the reason |

```
M0  Foundation          implemented, except the code-signing RFC (#5): its research is
                        merged, the publisher's identity is the owner's input        NOT CLOSED
M1  Core Note Engine    implemented: notes, folders, tags, markdown, search, pictures,
                        export, backup, restore and import (schema v6)               DONE
M2  Workspace           implemented and validated on one display; exclusive
                        full-screen is a documented limit (#186, code in #287, run
                        against a test application only); open: multi-monitor and
                        mixed DPI (#30), a dock that reserves space (#203, built, not run)  MOSTLY DONE
M3  Parity              215 of 264 rows [x]; 145 of 147 MUSTs (A8 and A18 partial)   IN PROGRESS
M4  Hardening           the v0.1 performance and stability campaign is run; open: the
                        hand accessibility check (#161), Windows 10 22H2 (#32), the
                        #11 baseline                                                 NOT STARTED as a gate
M5+                                                                                  NOT STARTED
```

The detail, with evidence, is [docs/project/progress.md](../project/progress.md).
The parity counts above are copied from
[sidenotes-parity.md](../product/sidenotes-parity.md), *Current status*, as of
the date in the heading.

---

## Shape

> **The first release is the Basic Release (v0.1), defined in [basic-release.md](basic-release.md)** (2026-11-02):
> the core product, polished, before any new idea. The milestones below remain the capability map; their version
> labels are superseded by it.

```
  ┌─ FOUNDATION ────────────────────────────────────────────┐
  │ M0  Foundation & Architecture   ████████████   v0.1     │
  │ M1  Core Note Engine            ████████████   v0.2     │
  └─────────────────────────────────────────────────────────┘
  ┌─ SIDENOTES ─────────────────────────────────────────────┐
  │ M2  SideNotes Workspace         ████████████   v0.3  ◄ dogfood
  │ M3  SideNotes Parity            ████████████████████ v0.5-0.8
  │ M4  Hardening                   ████████████   v0.9     │
  └─────────────────────────────────────────────────────────┘
                        ▲
         ═══════════ SIDENOTES PARITY COMPLETE ═══════════
                        ▼
  ┌─ EXPANSION ─────────────────────────────────────────────┐
  │ M5  Windows Enhancements        ████████                │
  │ M6  Contextual Notes            ████████████████        │
  │ M7  Competitor Features         ████████                │
  │ M8  Noto Differentiators        ████████                │
  └─────────────────────────────────────────────────────────┘
  │ M9  v1.0                        ████████                │
```

Two milestones matter more than the rest:

- **M2** is the first build usable daily. Everything after it is informed by
  living with the product rather than reasoning about it.
- **M4** is the quality gate. Nothing in the expansion phase begins until
  parity is production-quality.

### What v1.0 means

**v1.0 is Noto's polished Windows interpretation of SideNotes** — not
"everything researched." Competitor features and differentiators are v1.1+.

This is what makes "done" knowable. Without it, v1.0 recedes forever.

---

## M0 — Foundation & Architecture

*Exit: the framework is decided on evidence, the solution builds in CI, and the
architectural boundaries are enforced by tests rather than intentions.*

| Item | Status | Evidence |
| ---- | ------ | -------- |
| Repository governance, research, ADRs | implemented | `docs/`, ADR-001–023 |
| **Window behaviour spike** — framework gate | validated on Windows 11 | ADR-001. Windows 10 22H2 is not verified (#32, M4) |
| Solution and project structure per ADR-009 | implemented | 6 source and 4 test projects |
| **Architecture tests** — `Noto.Core` has no platform or presentation dependency | implemented | Core boundary guards, the layer graph, ADR-010 handler rules and `Noto.UI` isolation over the built output (#20) |
| CI builds and tests the real solution | implemented | build and test, C# analysis, CodeQL, docs governance |
| Command infrastructure (ADR-010) | implemented | Every mutation is a UseCases handler returning `CommandResult`, dispatched through the registry; #20 enforces it (#21) |
| Domain event infrastructure (ADR-010) | implemented | #21: `EventHub`, events only after success |
| Design token foundation (ADR-011) | implemented | #22, PR #56: `Noto.UI` |
| SQLite, connection management, migration runner (ADR-003) | implemented | schema v6, with a safety copy before each migration |
| Structured logging that never records note content | implemented | #7 |
| Global error handling | implemented | #10: one failure boundary, and crash-loop detection since v0.2 |
| Settings persistence | implemented | #9, PR #65 |
| Test infrastructure | implemented | pool isolation (#47, #85); runtime validation harness (`tools/validation`); 3,901 tests on 2026-11-30 |
| Performance measurement harness and baseline | implemented; **#11 open** | `Invoke-Performance.ps1`, `Invoke-Baseline.ps1`; budgets and verdicts in `quality-gates.md` |
| Project board | decided: optional | #19, option B: GitHub Issues are the source of truth (PR #105) |
| Code-signing RFC | **#5 open** | [code-signing.md](../research/code-signing.md) and ADR-008: options, prices, lead times and the unsigned fallback; v0.1 and v0.2 shipped unsigned. The roadmap requires this to be confirmed **during M0**; the publisher's identity is the owner's input |

### The framework gate

ADR-001 accepts WinUI 3 **provisionally**. Noto's window requirements are
unusual, and research found WinUI 3 weak at three of them.

The spike must cover the **full** matrix, not merely "can it show a window":

```
  borderless / custom chrome      always-on-top
  edge positioning                transparency & opacity
  resize & move                   whole-window click-through
  global hotkey                   multi-monitor
  DPI at 100/125/150/200%         mixed-DPI across monitors
  move & resize tracking          minimize / maximize / restore
  screen-capture exclusion        Explorer drag & drop
```

Verified on **Windows 10 22H2 and Windows 11 24H2**.

**If it fails, Noto moves to WPF before application code is written.** This is
first in M0 for exactly that reason: a framework switch costs days here and
months later.

---

## M1 — Core Note Engine

*Exit: the domain works, is fully tested, and has never heard of a window.*

| Item | Status | Evidence |
| ---- | ------ | -------- |
| `Note`, `Folder`, `Tag` domain types, no platform dependency (ADR-009) | implemented | frozen engine contract; #13 |
| Pictures and tasks | implemented | pictures are kept beside the notes (ADR-019, `AttachmentStore`); a task is a markdown line, not a type (ADR-017) |
| Repositories and migrations | implemented | three repositories; schema v6 |
| Commands and handlers for every mutation (ADR-010) | implemented | dispatched through the registry (#21) |
| Domain events | implemented | #21 |
| Note content as markdown source (ADR-004) | implemented | content is stored as markdown source |
| Markdown parsing and rendering (#14) | implemented | ADR-017: a rendered editor with hidden markup |
| Soft delete and restore | implemented | with the Recycle Bin surface (B7, B23) |
| **Backup and export to markdown** (#15) | implemented | ADR-020: backup, restore, export, import and automatic backups |
| Search indexing (FTS5) | implemented | ADR-018, #17 |

**Engine foundation is not product capability.** On 2026-10-13 a user could
reach eight commands; since v0.2 the card stack, the menus and the keyboard
reach every note and folder command; tags still have no UI ([progress.md](../project/progress.md), section 3).

> The domain must be exercisable entirely from tests, with no UI. If it cannot
> be, the boundary is wrong and it is cheaper to fix here than anywhere later.

---

## M2 — SideNotes Workspace ◄ v0.3, first dogfoodable

*Exit: Noto is usable daily as an edge-drawer notes app.*

| Item | Status | Evidence |
| ---- | ------ | -------- |
| Edge-docked sidebar, topmost drawer (ADR-007) | validated | #16 slices 1–3, 6; over a borderless full-screen window too |
| Left / right edge | validated | Settings › Side, and a global change-side shortcut, off by default (parity A2, #198) |
| Auto-hide (put away on deactivation) | validated | #16 slice 6 |
| Slide-in | validated | #145 (`Invoke-Motion`); none when Windows' animation effects are off |
| Adjustable width | validated | inner-edge resize, remembered per display (#16 slice 3) |
| Global shortcut | validated | `Ctrl+Alt+Win+Space`, shows and hides (#16 slices 4–5); five more, off by default, rebindable |
| **Every activation surface independently disableable** (principle 7) | implemented | the shortcuts, the Open Bar, Hot Side and drag to reveal each have a switch in Settings (#185), and now the tray icon (TR1: off removes the icon only; the run, `Invoke-Tray.ps1` case 20, is pending) |
| Note list, folder navigation, selection | validated | M2-1, M2-2 |
| Note editor | validated | a rendered markdown editor with hidden markup (ADR-017); autosave after a second without a change, and on leave, hide and close |
| Create, edit, delete | implemented | notes and folders, with the Recycle Bin |
| Reorder, drag & drop, folder delete, pin, colour, fold, move | validated | the card stack (ADR-016); `Invoke-NoteStack` |
| System tray | validated | #16 slice 7 |
| Run at login | validated | #94, PR #96 |
| Single instance | validated | A17, PRs #90, #91 |
| The design system applied to real surfaces (ADR-011) | implemented | every surface uses `Noto.UI` tokens; theme files (ADR-023) are decided, not built |
| Per-monitor DPI and multi-monitor correctness | partially implemented | the drawer picks its monitor deterministically; mixed-DPI and two-monitor layouts are not validated (#30) |
| Settings surface | validated | v0.1 (`Invoke-Settings`), as a surface of the drawer |
| Settings window (#386) | implemented, not runtime-validated | its own window with seven pages; `Invoke-Settings` and the other harnesses are edited for it and not yet run |
| Open Bar, Hot Side, drag to reveal | implemented | #185; `Invoke-Settings` cases 23 and 24 |
| Topmost over an exclusive full-screen app | implemented | ADR-007 decides to do nothing there; #287 drops the show request while the shell reports exclusive full-screen. Run against a test application (`Invoke-ShowHide` case 22); a real game is the owner's check (#186) |

**What M2 does not yet provide:** exclusive full-screen (a documented limit),
multi-monitor placement checked on real hardware, and a dock that reserves
screen space (#203, after the spike #153). The shell and the product on top of
it are in daily use.

> From here on, Noto is used daily by its author. Every subsequent milestone
> should be re-examined against what that reveals.

---

## M3 — SideNotes Parity ◄ the first product

*Exit: every item in the parity specification is implemented, tested and
checked off.*

**The authoritative definition is
[docs/product/sidenotes-parity.md](../product/sidenotes-parity.md).** This
milestone is complete when that document is complete — not when it feels done.

Broad areas (the specification is the detail):

```
  notes         pin, fold, colors, ordering, duplication
  folders       flat (C3), moving notes between them, ordering, collapse
  content       markdown, formatting, checklists, code,
                images, attachments, file & folder shortcuts
  search        full-text, incremental, keyboard-first (no filters: E8)
  appearance    themes, light/dark, fonts, text size
  keyboard      the full documented shortcut set
  data          import, export, backup
  integration   URI protocol, clipboard, drag & drop
  floating      notes as independent desktop windows
```

Two rules for this milestone:

1. **Parity is functional, not visual.** Noto reproduces interaction concepts
   in its own visual language and replaces macOS mechanisms with Windows ones —
   menu bar becomes tray, iCloud becomes local-first, AppleScript becomes URI
   protocol and CLI. Do not clone SideNotes pixel-for-pixel.
2. **Every parity item is a tested requirement**, with acceptance criteria, not
   a checkbox someone ticks.

Floating notes live here because SideNotes has them — they are a parity
feature, and under ADR-009 they are a presentation kind rather than a new
milestone's worth of architecture. They have no parity row yet (see the parity
document's coverage summary).

**M3 is delivered as product slices**, each a user-visible capability with its
parity rows, acceptance criteria and runtime validation:
[product-slices.md](product-slices.md).

---

## M4 — Hardening ◄ v0.9, parity complete

*Exit: the application feels production quality, not like a capable demo.*

- performance: every budget in principle 3, measured under a realistic note
  count
- cold and warm startup, idle CPU, memory
- storage reliability, corruption recovery, migration from every prior version
- backup and restore verified
- crash handling and recovery
- **accessibility**: screen reader, high contrast, focus order, full keyboard
- DPI and multi-monitor hardening, including mixed DPI
- window positioning edge cases — monitor disconnect, scaling change
- editor and drag & drop reliability
- search performance at scale
- automated regression tests covering the parity specification
- packaging, install, upgrade behavior

> **This is a gate, not a phase.** Nothing in the expansion phase begins until
> this is done. Shipping parity at 90% and starting context work is exactly the
> fragile-demo outcome the strategy exists to prevent.

```
  ═══════════════ v0.9 — SIDENOTES PARITY, HARDENED ═══════════════
```

---

## M5 — Windows Enhancements

*The first things Noto does that SideNotes cannot, because it is native.*

- app notifications (requires the sparse package, ADR-008)
- Jump Lists
- File Explorer integration
- Windows Search
- clipboard capture beyond parity B3 / D38 (which are M3)
- screenshot capture via `Windows.Graphics.Capture`, keeping the picture's source: the app and the page or document it came from (#163)
- Windows Hello for locked notes
- **screen-capture exclusion** — one API call, high perceived value (ADR-007)

Not all of these ship. Each is evaluated on merit when reached. `noto://`
protocol activation was listed here; it is parity H5, a MUST, so it moved to M3.

---

## M6 — Contextual Notes

*Now, and not before.*

- foreground application detection, event-driven, never polling
- AUMID resolution for packaged apps
- bind a note to an application
- show and hide on focus, **without stealing focus** — focus theft is
  disqualifying for this feature
- window-level binding and durable identity
- `detached` as a first-class, non-alarming state
- beyond applications: notes that come back when you return to a web page or a document, as the new Sticky Notes does (#164)

**Before this milestone begins:**

1. re-validate [ADR-005](../decisions/ADR-005-context-engine.md) and
   [ADR-006](../decisions/ADR-006-window-binding-identity.md), both currently
   **Proposed** — they were written two phases earlier and will have gone stale
2. the @/Anchored hands-on evaluation
3. the "Patent Pending" prior-art check

Under ADR-009 this arrives as a **new presentation kind**. The `Note` type does
not change.

---

## M7 — Competitor Features

Selectively implement genuinely useful capabilities from Noticky, @/Anchored,
Notezilla, Zhorn Stickies and others.

Every candidate answers five questions before it is accepted:

```
  1. Does it solve a real user problem?
  2. Does it fit Noto?                      (principles.md)
  3. Is it maintainable for years?          (principle 9)
  4. Does it complicate the core model?     (ADR-009)
  5. Does it differentiate meaningfully?
```

Tracked in [competitor-enhancements.md](../product/competitor-enhancements.md),
kept deliberately separate from the parity specification so that "we promised
SideNotes parity" never blurs into "we are making Noto better."

---

## M8 — Noto Differentiators

Genuinely new capabilities, explored only once the foundation is strong.

Deliberately unspecified. Specifying them now would be guessing, and the most
valuable input — a year of using the product — does not exist yet.

---

## M9 — v1.0

- security review against SECURITY.md scope
- performance validation
- documentation and screenshots
- migration and backup verification from every prior version
- signed installer — **confirm certificate cost and process during M0**
- release

---

## Explicitly post-v1

| Deferred | Note |
| -------- | ---- |
| Document- and URL-level context | The deepest differentiator. Needs its own research and ADR. |
| BYO-folder sync | ADR-002. Requires solving the WAL-under-file-sync hazard first. |
| AI / MCP surface | Explicitly **not** the answer to context resolution (ADR-005). |
| Plugin system | Internal extension boundaries only. Expose later if ever justified. |
| Mobile, web, collaboration, cross-platform | Rejected by the vision. |

---

## Sequencing risks

| Risk | Where it bites | Mitigation |
| ---- | -------------- | ---------- |
| Framework decision reverses | M0 → everything | The window spike is the first work in M0 |
| Parity scope is underestimated | M3 | The parity spec is derived from Apptorium's own documentation, not from memory |
| Expansion starts before hardening finishes | M4 → M5 | M4 is a gate, stated as one |
| ADR-005/006 go stale before M6 | M6 | Both marked Proposed with explicit re-validation required |
| Mixed-DPI defects surface late | M2, M3 | In the test matrix from M2 |
| Signing cost discovered at release | M9 | Confirm during M0 |
