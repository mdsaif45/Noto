# Noto Development Status

```
Project:            Noto — a Windows-native notes application
Phase:              v0.2.0 released (2026-11-15); v0.3.0 built, its checklist (#411) open
Last updated:       2026-12-27 (this block and the milestone table; the rest is of 2026-12-01)
Evidence baseline:  main @ 71e4384 (#287's spike write-up, after PR #297, exclusive full-screen)
In review:          #282, theme files, waiting for its harness run (section 10)
```

> **Read this first.** v0.1, the Basic Release, was released on 2026-11-06 (its
> GitHub release is still a draft; v0.2 is the first published one): a docked,
> topmost notes drawer with a rendered markdown editor, folders, the Recycle
> Bin, search, pictures, links, export, backup and restore, settings, and a
> global shortcut, each runtime-validated on frozen Release builds. v0.2
> (2026-11-15) added note colours, folding with "+ N lines", fonts and text
> size, colour swatches, highlight and a formatting toolbar, drag and drop to
> import, three more global shortcuts, clear checked tasks, automatic backups,
> crash-loop detection and idle memory within budget. v0.3 closed the MUST
> rows v0.2 left open ([release-v0.3.md](../roadmap/release-v0.3.md)): all but
> A8 and A18. It is built, and not yet tagged. v0.4 has begun on the SHOULD
> rows: the Open Bar, duplicate, the backup folder, line height, folder sort,
> clear formatting, the picture preview, printing, a note as a picture, Alt+P to
> pin and more (the CHANGELOG's *Unreleased* list).
> **Open:** the owner's checks (#161 by hand, #30, #32, and a real game over
> exclusive full-screen, #186), the dock (#153 for two monitors; #203 is implemented, not runtime-validated), theme
> files (#282, waiting for its harness run) and the window opacity setting (#293).
> Settings is now a window of its own (#386): built, not runtime-validated; its ADR amendments are in ADR-007, 011, 014 and 021.

```
engine command exists  ≠  a user can reach it  ≠  the parity row is met
WinUI 3 validated      ≠  Noto UI designed
```

This document is the **current state only**. How each piece was delivered and
validated is in [history.md](history.md); what comes next is
[release-v0.3.md](../roadmap/release-v0.3.md) and the milestones below.

**Status vocabulary** (the only words used for status here): implemented ·
validated (implemented and runtime-validated on a frozen Release build) · in
review (built, tested, validated; PR open) · partially implemented · designed,
not implemented · not started · deferred · dropped.

---

## 1. Milestones

> **Since 2026-12-27 a milestone on GitHub is a version** ([roadmap.md](../roadmap/roadmap.md), *Releases*): v0.1.0 and v0.2.0 are closed, v0.3.0 is
> next and holds what this document calls v0.3 and v0.4, then v0.4.0, v1.0.0 and *Backlog*. M0 to M9 below are phases of the plan.

| Milestone | Status | GitHub on 2026-12-01 (open / closed) |
| --------- | ------ | ---------------------- |
| **M0** Foundation & Architecture | **Not complete on GitHub** — #5 (code-signing RFC) open: the research is merged, the publisher's identity is the owner's input | 1 / 10 |
| **M1** Core Note Engine | **Complete** — the engine (#13), markdown (#14) and export and backup (#15) closed | 0 / 2 |
| **M2** SideNotes Workspace | **Implemented** — the shell, settings, side switching, motion and the edge surfaces are built; exclusive full-screen is a documented limit (#287 built, run against a test application only); open: #186 for a real game, the dock (#153 research, #203) | 3 / 3 |
| **M3** SideNotes Parity | **Partially implemented** — 215 of 264 rows `[x]`, 145 of 147 MUSTs (§5); the open MUSTs are A8 and A18, both partial | 1 / 2 |
| **M4** Hardening | Not started as a milestone; v0.1's performance and stability campaign is recorded in quality-gates.md | 0 / 0 |
| **M5** Windows Enhancements | Not started | 1 / 0 |
| **M6** Contextual Notes | Not started; ADR-005, ADR-006 Proposed | 4 / 0 |
| **M7–M9** | Not started | — |
| **v0.2** | **Released** 2026-11-15 | 0 / 39 |
| **v0.3** | **Built**, tag gates open: #11, #30, #32 and #161 | 4 / 38 |
| **v0.4** | **In progress** — SHOULD and ADAPT rows | 4 / 60 |

---

## 2. M0 — Foundation & Architecture

| Item | Status | Evidence |
| ---- | ------ | -------- |
| Governance, research, ADRs | implemented | ADR-001–023 on `main` |
| Window spike / framework gate | validated on Windows 11 | ADR-001. Windows 10 22H2 not verified (#32, v0.3) |
| Architecture tests, commands, events | implemented | #20, #21: every mutation is a UseCases handler through the dispatcher, enforced over the built output |
| Logging, error handling | implemented | #7, #10: logs never carry note content; one failure boundary; crash-loop detection (v0.2) |
| Performance harness | implemented; **#11 open** | `Invoke-Performance.ps1`; budgets and verdicts in [quality-gates.md](../architecture/quality-gates.md#performance-budgets) |
| Code signing | **#5 open** | [code-signing.md](../research/code-signing.md), ADR-008; v0.1 and v0.2 shipped unsigned; the decision waits for the owner's publisher identity |

---

## 3. M1 — engine foundation vs product capability

| | Engine foundation | Product capability (a user can do it) |
| - | ----------------- | -------------------------------------- |
| Notes | create, update, move, reorder, pin, fold, colour, delete, restore | all of these, from keys, menus and the card bar |
| Folders | create, rename, delete, restore, pin, reorder | all of these, with note counts |
| Tags | the full set | none (and no parity row) |
| Markdown | parsed by Core (ADR-017) | a rendered editor with hidden markup, a formatting menu and toolbar |
| Export, backup, import | ADR-020 | export to Markdown, backup and restore, daily automatic backups, import of folders and dropped files |
| Search | FTS5 (ADR-018) | Ctrl+F, the header button and a global shortcut |
| Pictures, links | ADR-019 | paste, drop and draw pictures; open links and file paths, checked first |

---

## 4. M2 — what exists and what does not

**Implemented and validated**, on one display unless marked:

```
docked to the right or left edge, at a remembered width       Settings › Side
a global shortcut, rebindable                                 Settings › Shortcuts
five more global shortcuts, off by default                    new note, note from clipboard,
                                                              Search, change side, keep open
topmost; put away by Ctrl+W, Escape (four modes), deactivation
keep open (header, Ctrl+D)                                     #146
tray icon and menu                                            ADR-014
one Noto per data root; a second launch hands off             ADR-013
start at sign-in, hidden                                      #94
the drawer slides in and out                                  #145
a hidden Noto gives back its unused memory                    #160
Hot Side, drag to reveal, the Open Bar                        #185
the tray icon has its own switch (Settings › Sidebar)         TR1 #321, built; Invoke-Tray case 20 pending
```

**Not built or not validated:**

```
exclusive full-screen: Noto does nothing over it (ADR-007,     #186 decided; built in #287;
  decided 2026-11-30); borderless full-screen is validated     run against a test application
                                                               only, not a real game
multi-monitor and mixed DPI not validated                      #30
dock that pushes other windows aside                           #153 (one display run: Windows
                                                               gives the space back; two monitors
                                                               not run), #203 (the mode: implemented,
                                                               not runtime-validated)
window opacity                                                 #293
```

---

## 5. SideNotes parity

**Authoritative source: [sidenotes-parity.md](../product/sidenotes-parity.md),
*Current status*.** Recounted against `main` on 2026-12-01.

```
264 rows:  215 [x] · 7 [~] · 19 [ ] · 23 DROP      (2026-11-30: 199 · 7 · 35 · 23; 2026-11-13: 122 · 32 · 87 · 23; 2026-10-13: 15 · 16)
MUST: 145 of 147 done · 2 partial (A8, A18) · 0 not started
```

The open PR #282 is not merged, so its rows (F2–F7, J22) are not scored. Rows scored from code and harness that the owner should confirm by
hand: A18, B4, H14 (drags from apps other than Explorer) and D1 (heading levels
4–5, typed).

---

## 6. Product gaps

| Area | What a SideNotes user expects that Noto lacks | Issues |
| ---- | --------------------------------------------- | ------ |
| **Workspace** | Exclusive full-screen checked with a real game (a documented limit, built in #287); multi-monitor and mixed DPI checked on hardware; a dock that reserves space; window opacity | #186, #30, #203, #293 |
| **Appearance** | Theme files (a default colour for new notes, a switch for colour chips and copying a colour code are built: #245, #257) | #269 (open PR #282) |
| **Notes and shortcuts** | In-app shortcut rebinding (decided: not yet). Built: print, a note as a picture, a placeholder in an empty note, an optional Ctrl+Enter to hide and Alt+P to pin (#248, #254, #256, #255, #274) | #266 |
| **Search** | Search over tags, blocked by a tag interface Noto does not have | #227 |

---

## 7. UI / UX maturity

| Aspect | Maturity | Evidence |
| ------ | -------- | -------- |
| Design tokens | implemented | ADR-011; contrast checked by `DesignSystemGuardTests`, High Contrast included |
| Typography | implemented | heading steps scaled to the chosen note text size (F13) |
| Components | implemented | rows, cards, menus, flyouts, settings controls, toolbar, all from tokens |
| Themes | implemented | System, Light, Dark in Settings; High Contrast follows Windows; screenshots of Light and Dark per release (`Invoke-Visual`). Theme files are decided (ADR-023), not built: the open PR #282 |
| Surfaces | implemented | folder list, note stack, editor, search, Recycle Bin, welcome tour (surfaces of the drawer), and the Settings window (#386, its own window with seven pages: built, not runtime-validated) |
| Motion | implemented | drawer slide (F2), surface transitions; off with Windows' animation effects |
| Accessibility | implemented; **hand check open** | UI Automation names and help text throughout, Narrator's own phrases read by `Invoke-Narrator`; the hand check is #161 ([the checklist](../roadmap/rc-accessibility-checklist.md)) |

---

## 8. Performance

Measured by `tools/validation/Invoke-Performance.ps1` and `Invoke-Baseline.ps1`;
the budgets and verdicts are recorded once, in
[quality-gates.md](../architecture/quality-gates.md#performance-budgets). Idle
memory is within its budget since v0.2 (#160).

---

## 9. Quality gates

```
Tests          main @ 71e4384: 4026 (Core 1650 · UseCases 190 · Infrastructure 992 · Windows 1194), all passing in a local Release run on 2026-12-01; CI is the gate
Format         dotnet format --verify-no-changes   exit 0
CI             Build & test · Analyze C# · Package · CodeQL · Validate docs & governance
Runtime        tools/validation — every harness on a frozen Release build,
               isolated data, a temporary desktop, negative controls; see history.md
```

**Not validated anywhere:** a real logoff, shutdown or sign-in; Windows 10
(#32); more than one display (#30); a non-US keyboard layout; a drag from the
desktop with its icons shown (the rest of #31 passed in v0.2).

---

## 10. Open work on GitHub

Two open PRs. Those that waited for their runtime harness runs on 2026-11-30
(#250, #259–#264 and #284–#286), and #297, merged on 2026-11-30 and 2026-12-01;
their parity rows are scored.

| PR | Issue | What |
| -- | ----- | ---- |
| #282 | #269 | Theme files: install, choose and manage. Built and tested; waiting for its harness run, and not scored |
| #300 | #11 | Documentation: a same-session control of `main` against v0.2.0, for the baseline |

Open issues without a PR: the owner's checks (#30, #32, #161, and #186 for a
real game), the dock (#153 for two monitors; #203 implemented, not run), window opacity (#293, designed, not built),
#5, #11, #227 and the M5–M6 research (#4, #12, #18, #163, #164).

---

## 11. Decisions future work must respect

| Decision | Source |
| -------- | ------ |
| **Folders are flat** — no `ParentId`, no nesting | parity C3; design §5 |
| **Folder names are not unique** | Case G |
| **Case B / Case D** deletion and restore semantics | contract §7; deletion-semantics |
| **Title is computed, never stored** | parity B16 |
| **ULID C′** | ADR-012 |
| **Local-first SQLite** — no sync architecture until it is built | ADR-002 |
| **Every mutation goes through a UseCases handler** | ADR-010; #20 |
| **Logs never carry note content, messages or paths** — by type | #7 |
| **The markdown source is the truth**; markup hidden by format, never removed | ADR-017 |
| **New global shortcuts are rebindable and off by default** | principle 7; implementation plan §10.1 |
| **A parity row moves only when a user can do every clause** | sidenotes-parity.md |

---

## 12. Deferred and dropped

```
deferred   Purge / retention        Cases E/F — needs a policy decision
deferred   Contextual notes         ADR-005/006 Proposed, M6
deferred   Sync / cloud             ADR-002; post-v1
deferred   Dock that reserves space #153 two monitors not run; #203 (opt-in Dock mode) is implemented, not runtime-validated
dropped    Nested folders           C3: flat is the requirement
dropped    Folder colours, all-notes view, templates   C17, C18, B24
dropped    23 DROP parity rows      each with its reason in sidenotes-parity.md
not on the roadmap   AI, plugins, sharing
```

---

## 13. Next

The v0.3 tag gates: the owner's #161 and #30, #32 for the Windows claim, and
the #11 baseline. Then #282 after its harness run, and the v0.4 close-out:
window opacity (F11) first, then at most three more SHOULD rows ([release-v0.3.md](../roadmap/release-v0.3.md),
batch 9).

---

## 14. Maintaining this document

> Update this document whenever a milestone, slice, decision or feature status
> changes. **Status is derived from repository evidence — code, git history,
> issue state, test results, runtime validation — never from assumption.**

It is a **status document**. It never overrides the ADRs, the parity
specification, the frozen engine contract, deletion semantics or issue
acceptance criteria. Where they disagree, they are right and this is stale.

- **Do not confuse architecture with product.** A validated WinUI host is not a
  designed interface; a tested command handler is not a shipped feature.
- **Do not mark parity rows from the engine side.** A row is done when a user
  can do the thing.
- **Current state only.** When work merges, move its narrative to
  [history.md](history.md) and keep this document short.
