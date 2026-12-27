# v0.5 plan

> **Superseded on 2026-12-27, before it was accepted.** The next version is 0.3.0 and the one after it 0.4.0; there is no v0.5 plan. Its
> checks on real hardware are in the v0.3.0 and v1.0.0 milestones, and its product work is in *Backlog* ([roadmap.md](roadmap.md)). Kept as a record.

**Status:** Proposed, for the owner to accept or change. **Written:** 2026-12-01, before that night's harness run, from `main` @ `030f344`.
**GitHub:** no v0.5 milestone exists yet; one is created only after the owner accepts this scope. Today: [v0.3](https://github.com/mdsaif45/Noto/milestone/12) (4 open, 38 closed) and [v0.4](https://github.com/mdsaif45/Noto/milestone/13) (11 open, 64 closed, counting its 5 open PRs).
**Related:** [release-v0.3.md](release-v0.3.md) (batches 1–9, which hold the v0.4 work too), [release-v0.2-checklist.md](release-v0.2-checklist.md) (the last release path), [roadmap.md](roadmap.md), [sidenotes-parity.md](../product/sidenotes-parity.md), [progress.md](../project/progress.md), [quality-gates.md](../architecture/quality-gates.md) (the M4 gate), [code-signing.md](../research/code-signing.md), [window-transparency.md](../product/window-transparency.md)

This is a plan, not a record. Nothing in it is built by this change, and nothing in it overrides an ADR, the parity table or an issue's acceptance criteria. Where a number is an estimate it says so. Where a fact comes from a file or an issue, the source is named. Two sources are not in the repository: the maintainer's session notes (memory) and the night-run plan of 2026-12-01 (a scratch file). Both are named where used.

---

## 1. Where the project stands

| Fact | Source |
|---|---|
| v0.1 was declared released 2026-11-06; its GitHub release is still an unpublished **draft**. v0.2.0 (2026-11-15) is the only published release and the only tag | `gh release list`; [release-v0.1.md](release-v0.1.md) step 5 |
| `CHANGELOG.md` has one `[Unreleased]` section above `[0.2.0]`. It holds the v0.3 items (for example *Where new notes go*, #188) and the v0.4 items (for example Alt+P, #274). Nothing is dated v0.3 or v0.4 | `CHANGELOG.md` |
| The release workflow is a manual dispatch. It refuses a version with no `## [x.y.z]` CHANGELOG section, builds the installer from `main`, and creates a **draft** release | `.github/workflows/release.yml`; the v0.2 checklist, step 5 |
| Parity: 264 rows, 215 `[x]`, 7 `[~]`, 19 `[ ]`, 23 DROP. MUST 145 of 147; the two open MUSTs are A8 and A18, both `[~]` and both waiting on hardware | [sidenotes-parity.md](../product/sidenotes-parity.md), *Current status*, recounted 2026-12-01 |
| Open on GitHub: 20 issues and 5 pull requests | `gh issue list`, `gh pr list`, 2026-12-01 |
| No desktop-side evidence exists for more than one display, Windows 10, a non-US layout, a real logoff or sign-in, or a real exclusive full-screen game | [progress.md](../project/progress.md) §9 |
| M4, Hardening, is a **gate**: expansion (M5 and later) does not begin until it is done. Its checklist is all unticked | [quality-gates.md](../architecture/quality-gates.md), *The M4 gate*; [roadmap.md](roadmap.md) |

```
v0.2.0 (published 2026-11-15)
   |
   +-- main today: v0.3 work + v0.4 work, one [Unreleased] CHANGELOG section
          |
          +-- queue    #282 #305 #307 #308 #310   five PRs, each waits for a harness run   (section 3)
          +-- gates    #161 #30 #32 #11           the owner's checks, carried since v0.2    (section 4)
          |
          v
     the next tag  (name and gates: decision 1)
          |
          v
     v0.5 = hardening and the last parity rows within reach   (section 5)
```

---

## 2. What v0.5 is for

The Basic Release strategy still holds: finish what exists to the product's bar before new ideas (memory, *Basic Release strategy*, since 2026-11-02; [roadmap.md](roadmap.md)). Measured against the parity table, the product is nearly complete: of the 26 non-DROP rows still not `[x]`, 2 are MUST and both need hardware, 7 are one open PR (#282), 3 are decided differences, 2 are the toolbar rows (D25, J6), F11 and G52 are one each, J2 is one, and 9 are ADAPT rows for Apple mechanisms (section 5, batch 13).

So v0.5 is proposed as **the release that checks Noto on real hardware and closes the last rows that are within reach**, not a release of new features. It starts the M4 gate. Four things follow from that:

1. The largest block of work is evidence: #30, #32, #161, #186 row 3, #153 and #11. Most of it is the owner's hands or the owner's consent, and writing the plan does not change that.
2. New product work is small: a window opacity setting if the owner decides yes (#293), a toolbar position setting (D25 and J6), and the follow-ups of theme files.
3. Release machinery has its own debt: no checksum file, no signing, a draft v0.1 nobody published.
4. M5 (#163) and M6 (#164, #18, #12, #4) are **not** in v0.5. The roadmap makes them wait for the M4 gate, and they are in the owner-decisions list (decision 6).

---

## 3. What is left of v0.4

### 3.1 The open pull requests

All five have green CI. Four are behind `main`, and #307 conflicts with it. None may merge before its runtime check passes: each PR body says so ("Not to be merged until ..."), and the standing rule is rebase, run the harness, merge, one PR at a time ([release-v0.3.md](release-v0.3.md), batch 8; memory, *v0.3 plan*).

| PR | Issue | What it is | Merge state (2026-12-01) | What it waits for |
|---|---|---|---|---|
| #282 | #269 | Theme files: install, choose, manage (parity F2–F7, J22) | behind `main` | `Invoke-Visual.ps1` cases 14, 20 and 21, and `Invoke-Settings.ps1` (case 2's Tab order includes the Theme row). It failed Visual 14 before: a Light drop-down drawn `#2D2D2D`. The new fix uses literal colours in the theme dictionaries. A residual is recorded in the PR: the three accent brushes still read a Windows accent shade assumed equal in both themes |
| #305 | #302 | An empty note's "Empty note" label stays on the card; paper and picture are blank | behind `main` | `Invoke-Images.ps1` case 21. Its seed and the card name are unproven until it runs. The print preview of an empty note has no harness check |
| #307 | #306 | Night automation: Save as picture dialog, print dialog probe and Print to PDF, Narrator evidence. No product code | **conflicts with `main`** | `Invoke-Images.ps1` case 20 and `Invoke-Portability.ps1` (the dialog helper moved). The print and Narrator runs gather evidence and do not block the merge |
| #308 | #304 | A show dropped over an exclusive full-screen app runs no follow-up work (new note, Search, `noto://`, tray items, Open Bar drop) | behind `main` | `Invoke-ShowHide.ps1 -ExclusiveApp <spike exe>` cases 22 and 23 |
| #310 | #309 | `Invoke-Campaign.ps1`, an unattended runner with timeout, resume, rerun of an INVALID run and a summary; two small hardenings of the shared module | behind `main` | A real run: `-Only selftest,CtrlNEmptyFolder` first, then the same command again to see both skipped. Never seen yet: a real kill of a hung harness, the desktop restore after a kill, and `Enter-TempDesktop`'s retry |

Two things to know before merging:

- **#305 and #307 both edit `Invoke-Images.ps1` and `NotePictureGuardTests.cs`.** Whichever merges second needs a rebase and a renumber check. #307 is already conflicting.
- **#307 and #310 both edit `NotoValidation.psm1`.** Same warning.

**Proposed order** (a proposal; any order works if each is rebased and re-run): #282, #305, #307, #308, #310, by PR number, as v0.4's earlier batches were. #282 goes first because it is the largest and the only one that scores parity rows; if it fails again it must not hold the other four. #310 goes last because it only helps later runs; if the owner wants unattended nights, move it first.

### 3.2 The v0.4 issue without a PR

| Issue | State | What blocks it |
|---|---|---|
| #293 window opacity (F11, Q13) | designed in [window-transparency.md](../product/window-transparency.md); not built | The owner's decision on the built-in colour change (decision 4). Not implemented by this plan |

### 3.3 Documents that lag `main`

Not blocking, but a reader will be misled (checked 2026-12-01 against `gh`):

| Document | What lags |
|---|---|
| [progress.md](../project/progress.md) | says "Two open PRs" (#282 and #300; #300 merged, five are open now); says v0.4 is "4 / 60" (GitHub: 11 open, 64 closed, 5 of them PRs); its evidence baseline is `71e4384` |
| [sidenotes-parity.md](../product/sidenotes-parity.md) | the counts are current; J2 is `[ ]` although ADR-007 §10 describes the Open Bar's three modes (Off, Always shown, Hide when idle) and the parity text says J2's third option is unconditional (§12). Whether that scores `[x]` has to be read against the code, not assumed |
| [release-v0.3.md](release-v0.3.md) | batch 9 "Open" lists #282 only: correct. Its "Next" list says F11 first; this plan makes that depend on decision 4 |

One docs-only PR after the queue lands brings these three up to date (batch 13, item 52).

---

## 4. The v0.3 tag blockers

The v0.3 milestone has four open issues. Together with #5 they are the owner's checks, carried unchanged from v0.1 and v0.2 ([release-v0.2-checklist.md](release-v0.2-checklist.md), *After the release*).

| Issue | Label | What is left | Who and what it needs | What can be automated (proposal) |
|---|---|---|---|---|
| #161 assistive-technology check | p0 | [rc-accessibility-checklist.md](rc-accessibility-checklist.md): 51 rows (counted: N1–N19, H1–H6, D1–D6, M1–M7, K1–K7, F1–F6) and a sign-off on a second Windows 11 machine at another scale. Narrator §1 was run through `Invoke-Narrator.ps1` on 2026-11-13 and is INVALID since 2026-11-17 (the folder list is not found) | The owner, by hand. Rows N16–N19 (Alt+P, Move up and Move down, the picture preview) were added after the last run and were never spoken by Narrator | Part of §2, §3, §5, §6 through settings changes, only with the owner's consent (batch 10). Hearing Narrator, judging the four contrast themes, IMEs and the second machine stay manual |
| #30 mixed-DPI, two monitors | p0 | Acceptance criteria in the issue: two scales, docking on every edge, scale change at run time, disconnect, frame inset at 100/125/150/200 %, taskbar edges, portrait | The owner, with a second monitor. The 2026-12-01 night plan notes that two displays were attached that day, at 100 % each | Scale and topology changes through the display API, if the owner agrees (batch 10, item 43). A physical unplug, portrait and a taskbar on another edge stay manual |
| #32 Windows 10 22H2 | p1 | Every spike capability, the frame inset (7/0/7/7 on Windows 11), capture exclusion, Mica fallback | A Windows 10 22H2 machine or a VM. No Windows VM or ISO exists on the development machine (night plan, 2026-12-01) | Harness runs inside a VM, after the owner permits a download. Timings in a VM are invalid |
| #11 performance baseline | p1 | One criterion: the procedure followed by someone other than its author. Two agent runs reproduced the verdicts, and the issue's comment of 2026-11-16 says quality-gates.md does not count an agent run | The owner: either a person's run, or a decision that agent runs count (decision 2). A same-session control of `main` against v0.2.0 is merged (#300) | The pair run on a quiet machine |
| #5 code signing | p1 (M0) | Research merged (#290). The publisher identity is the owner's (decision 5). Not a v0.3 gate; v0.1 and v0.2 shipped unsigned by the owner's decision of 2026-11-06 | The owner | None |

**The precedent.** v0.1 and v0.2 both shipped with these checks open, and the v0.2 checklist records the owner's yes to doing that "as decided for v0.1 on 2026-11-06" and listing them as known limitations. The labels on #161 and #30 say p0, which sits uneasily with that. This is decision 1.

### Release shape (decision 1, spelled out)

`main` already carries the v0.4 work, and the workflow builds from `main`. A tag named v0.3 would ship v0.4 features under a v0.3 label, and a historic commit would need a split CHANGELOG and a workflow change. Three ways out:

| Option | What it means | Cost |
|---|---|---|
| **A. One tag after the queue lands** (proposed), named v0.4. The v0.3 gates become CHANGELOG *known limitations*, as in v0.2; #161, #30, #32 and #11 move to the v0.5 milestone; the v0.3 milestone is closed | Smallest change; follows the v0.1 and v0.2 precedent | A third release goes out without the hand checks. The README and the release notes must say so |
| B. Tag v0.3 now, v0.4 later | Matches the milestone names | Needs `[Unreleased]` split by hand into two sections (an estimate: S, but easy to get wrong) and a build from an older commit, which the workflow does not do today |
| C. Hold the tag until #161, #30 and #32 pass | Honours the p0 labels | The release depends on hardware time that has not been available for three releases |

Whatever the choice, the CHANGELOG needs a dated section before the workflow will run, and the owner publishes the draft ([release-v0.2-checklist.md](release-v0.2-checklist.md), steps 4 to 6).

---

## 5. Proposed scope of v0.5

Items continue the numbering of [release-v0.3.md](release-v0.3.md) (batch 8 ended at 40). Sizes are S, M, L as in the earlier plans, and are estimates. "Without a desktop" means what can be written and checked by `dotnet build`, unit tests, `dotnet format` and a PowerShell parse; it never means accepted. Every item that touches the product or a script still needs a runtime check, named in the last column. Harness case numbers are taken when an item is built: after the open PRs' cases (Images 20 and 21, Editor 28b, ShowHide 23, Visual 20 and 21), from the next free number in each script.

### Batch 10: evidence tooling (written without a desktop, run on one)

The aim is to cut the owner's hand time, not to replace it. Items 43 to 47 are proposals from the night-run plan's gap list (G7 to G10) and are not filed; they need the owner's consent for what they change on the machine (decision 2).

| # | Item | Issue | Depends on | Size (est.) | Owner decision | Without a desktop | Runtime check |
|---|---|---|---|---|---|---|---|
| 41 | Save as picture dialog, print dialog probe and Print to PDF, Narrator evidence | #306, PR #307 | rebase on `main` | built | none | done (parse-checked) | `Invoke-Images.ps1` case 20; `Invoke-Editor.ps1 -ProbePrintUi` then `-PrintPdf`; `Invoke-Narrator.ps1` (a pass, or the evidence of why not) |
| 42 | The campaign runner | #309, PR #310 | none | built | none | done | `Invoke-Campaign.ps1 -Only selftest,CtrlNEmptyFolder`, then again to see both skipped |
| 43 | Mixed-DPI automation: set per-monitor scale, dock on each edge, check width equals DIP width times scale, record the frame inset at 100/125/150/200 %, simulate a disconnect, restore in `finally` | to file; advances #30 | a second display attached; consent | M–L; the scale-setting call is undocumented, so a probe comes first | consent to change scale and topology | the script and its restore, parse-checked | a new `Invoke-Displays.ps1` run; a pass reads back the DPI before and after, and every dock is exact |
| 44 | A8 row 3: the exclusive full-screen test application with fullscreen optimizations off (an AppCompat flag on the spike exe only, restored), plus a discriminator that tells optimized borderless from true exclusive | to file; advances #186 | #297 and #308 merged | S–M | consent to the registry flag | the switch on `Invoke-ShowHide -ExclusiveApp` | ShowHide with the switch: shell state `RUNNING_D3D_FULL_SCREEN`, action `None`, no mode change. A real game stays the owner's |
| 45 | The second-monitor half of the dock spike | #153 | second display | S | none | the `-Monitor Secondary` switch of `appbar-spike.ps1` | `Invoke-DockSpike.ps1` on two displays; it unblocks #203's first criterion |
| 46 | `-Only` for the long harnesses (NoteStack, Editor, Images, Visual, Drawer, ShowHide), per-case timing in Settings | to file | none | S | none | yes, parse-checked | one rerun of one case on each |
| 47 | #161 §2, §3, §5 by script: High Contrast (assert no Noto palette colour in a drawer capture), text size, German, French and Polish layouts typing `@ { } [ ] \ €` | to file; advances #161 | consent; item 43 for scale | M | consent to toggle High Contrast and layouts | partly | per row of the checklist |

### Batch 11: the owner's checks (no build work)

One session, on the owner's machines. The table says what each check needs and what it closes.

| Check | Closes | Needs | Notes |
|---|---|---|---|
| #161 §1–§7 | #161; the M4 line on accessibility | Windows 11 with Narrator; a second Windows 11 machine at another scale for §7 | N16–N19 are new since the last Narrator run. The automated half is item 41's Narrator evidence and item 47 |
| #30 and #153's two monitors | #30; A18 `[~]` toward `[x]`; #203's first criterion | a second monitor at another scale | |
| #32 | #32; the Windows 10 claim | Windows 10 22H2, a real machine for anything about timing | |
| #186 row 3 and one real game | A8 `[~]` toward `[x]` | a game with exclusive full-screen | |
| Print to PDF layout, Save as picture by eye | #248 and #254 manual halves | any Windows 11 | Item 41 covers the file, not how it looks |
| A drag from the desktop with its icons shown (#31's open piece); A18, B4, H14 and D1 confirmations | confirms scored rows | any | listed in [progress.md](../project/progress.md) §5 and §9 |
| #11 | #11 | a person's run, or decision 2 | |

The checklist has 51 rows for #161 alone; no time estimate is made here, because none of the earlier runs recorded hand time.

### Batch 12: window opacity (#293), only if decision 4 is yes

| # | Item | Issue | Depends on | Size (est.) | Owner decision | Without a desktop | Runtime check |
|---|---|---|---|---|---|---|---|
| 48 | Measure the design's five unknowns first: a root fade really shows the desktop; the cost of group opacity; popups; greyscale text; Windows 10 | #293 | decision 4; batch 10 for Windows 10 | S | decision 4 | no: it is a measurement | a spike result; if group opacity or greyscale text fails badly, the design falls back to "no setting" |
| 49 | Settings › Appearance › Window opacity (100, 95, 90 %), the pure contrast function in Core, the raised built-in secondary-text and link colours, ADR-007 §2 and ADR-023 §5 corrected | #293 | item 48 | M (estimate) | the colour change | all of it except the pixels: unit tests, guard tests, the settings recount | the design's 11 harness cases ([window-transparency.md](../product/window-transparency.md) §6), `Invoke-Performance` at 90 % against 100 %, screenshots in the PR |

If decision 4 is no: #293 is closed with the reason, F11 stays met by the Open Bar and ADR-023 §5 as the design says, and batch 12 is empty.

### Batch 13: the last parity rows within reach

Of the 12 SHOULD rows still `[ ]`: 7 are #282's, 3 are decided differences, 1 is F11 (#293), 1 is G52 (decided "not now", reopens only on the criteria in [shortcuts.md](../product/shortcuts.md)).

| # | Item | Issue | Depends on | Size (est.) | Owner decision | Without a desktop | Runtime check |
|---|---|---|---|---|---|---|---|
| 50 | The quick-formatting toolbar's position: Above, Below or Off (D25, J6). Today it is above the selection, or below with no room, and on or off | to file | none | S | none | yes: setting, guard counts, unit tests | an Editor case for each position; the Settings Tab-order case |
| 51 | Follow-ups to #282 once it lands: what its Visual case 19 did not cover (a context menu and the editor in a theme, mode switches, High Contrast on and off, a corrupt theme at start, removing the active theme) and the accent-brush residual | to file after #282 | #282 merged; decision 3 | M | decision 3 | the code and tests | Visual and Settings cases; the High Contrast part needs batch 10's item 47 |
| 52 | A docs-only recount: J2, D38 and H2 read against the code (J2 above; D38 asks for clipboard capture and a URI protocol, and `noto://new?text=` shipped in v0.3 under ADR-022), D41, D42 and J19 marked as decided differences, the three lagging documents of section 3.3 | to file | the queue merged | S | none | yes: documentation only | none |
| 53 | CLI as the automation surface (E7, H4, F9, I5). Today ADR-022 has five verbs that create or show; its non-goals exclude reading from Noto, and a verb that changes data may not be reachable from a web page. `--search` shows Search with a query; it does not return results | to file only if decision 7 is yes | decision 7; an ADR-022 amendment | M | decision 7 | the parser and tests | the Automation harness |

Not in this batch, with the reason: A21 (touchpad gesture, provisional, "if available"), G43 and H2's share sheet (no Windows analogue), A5 (a measured platform limit: opening the tray overflow takes activation before the click arrives, [sidenotes-parity.md](../product/sidenotes-parity.md) A5), G52 (decided).

### Batch 14: release machinery

| # | Item | Issue | Depends on | Size (est.) | Owner decision | Without a desktop | Runtime check |
|---|---|---|---|---|---|---|---|
| 54 | `SHA256SUMS.txt` in the release job and the unsigned-release text in the release notes ([code-signing.md](../research/code-signing.md) §10 says "do this now"; neither exists) | to file | none | S | none | the workflow edit; CI builds the package on every change | a dispatch of the Release workflow produces the draft with the file |
| 55 | A dated CHANGELOG section and the known limitations of decision 1 | to file | decision 1 | S | decision 1 | yes | the workflow's own CHANGELOG check |
| 56 | Install, upgrade over v0.2 and uninstall: the owner installs from the draft, as for v0.2. `Invoke-Install.ps1` needs `vpk`, which the development machine lacks (night plan) | none | the draft | S | none | no | the owner's install; notes untouched |
| 57 | The v0.1 draft: publish or delete | none | decision 5 | S | decision 5 | no | none |
| 58 | Signing, after the publisher identity: the OIDC set-up, the signing arguments in `build.yml`, a verify step, the sparse package later | #5 | decision 5 | M–L | decision 5 | the workflow edits | a signed draft release, `signtool verify` on `Noto.exe` and the installer |

### What is not v0.5

| Item | Issue | Why not, and what would change that |
|---|---|---|
| Dock mode | #203 | Built in v0.4 as an opt-in (ADR-007 §4 amended 2026-12-15) and not runtime-validated: #153's two-monitor half is still not run, and batch 10's item 45 is the run |
| Search by tag | #227 | Blocked by a tag interface that does not exist; parity says tags in the interface are not planned. A decision on tags is decision 6 |
| Screenshot with its source | #163 | M5; waits for the M4 gate |
| Notes that return with a site or document, app binding, the hands-on checks | #164, #18, #12, #4 | M6; ADR-005 and ADR-006 must be re-validated first ([roadmap.md](roadmap.md) M6) |
| Floating notes | none | In the roadmap's M3 list, with no parity row, "not built" ([first-release.md](../product/first-release.md)). Decision 6 |
| Per-note lock | none | Undecided; no parity row ([competitor-enhancements.md](../product/competitor-enhancements.md)) |
| In-app shortcut rebinding | G52 | Decided "not now" (#266) |
| Sync, accounts, AI, plugins | none | ADR-002; post-v1 |
| New network access of any kind | none | Principle 4; link titles are never fetched (v0.3) |

---

## 6. Decisions the owner must make, in the order that unblocks most work

The first five are the ones that matter most. For each: what it unblocks, and what the plan does without an answer.

| # | Decision | Unblocks | Plan's default if unanswered |
|---|---|---|---|
| 1 | **Release shape and the v0.3 gates.** One tag after the queue (A, proposed), two tags (B), or hold for the hand checks (C), section 4 | The CHANGELOG date, the milestone clean-up, whether the v0.4 queue waits for #282 and #293, item 55; every later milestone label | Nothing is tagged; the queue is merged as harness runs allow |
| 2 | **How the hardware evidence is gathered.** (a) Who runs #161, #30, #32 and #186 row 3, and when; (b) whether the agent may change display scale and topology, the AppCompat flag, High Contrast, text size and keyboard layouts during a run, each restored afterwards; (c) whether the VM downloads for #32 (a Windows 10 22H2 ISO, pwsh, the .NET 9 runtime) are allowed; (d) whether agent runs count toward #11 | Batches 10 and 11, #11, #30, #32, #161, the M4 gate. Without (b) and (c) items 43, 44, 47 and #32 stay manual | None of (b) to (d) is done; the checks stay the owner's |
| 3 | **#282: accept the accent-brush limit** (the three accent brushes read a Windows accent shade assumed equal in both themes) or ask for the ADR-023 §6 rework (a probe-element tree) | Seven parity rows (F2–F7, J22), item 51, and #293's custom-theme criterion | #282 merges only if its harness passes; the residual is written into ADR-023 §6 as a known limit |
| 4 | **#293 window opacity: build it with 100/95/90 % and raise the built-in secondary-text and link colours, or decline** ([window-transparency.md](../product/window-transparency.md) §4) | Batch 12; F11; Q13 | Not built. Not implemented by this plan in either case |
| 5 | **Publisher identity for signing** (#5): an individual or an organisation, the country, whether a publisher named SignPath Foundation is acceptable ([code-signing.md](../research/code-signing.md) §9, items 1 to 3), and what to do with the v0.1 draft | Items 57 and 58; whether the first tagged installer after v0.2 is signed | Still unsigned; the SmartScreen text goes in the release notes |
| 6 | **Scope after parity:** floating notes (no row), tags in the interface (#227), and whether M5 starts after the M4 gate or after v0.5 | Whether anything beyond batches 10–14 is planned | None of them is in v0.5 |
| 7 | **CLI as the automation surface:** score E7 and H4 as met by `--search` and `--new-note`, or add verbs (a read verb, a theme verb, an export verb), which needs an ADR-022 amendment because a link may only create or show | Item 53; four ADAPT rows | The rows stay `[ ]` |
| 8 | **Dock mode (#203):** build it after #153's second monitor, or park it | Whether #153 and #203 stay in M2 | Parked |
| 9 | **Small ones:** the ADR wording items from the 2026-11-30 audit (ADR-002 per-note locking, ADR-011 component gallery, ADR-017 gates, the "v0.6" wording; session notes), the campaign's timeouts and whether Narrator joins the sweep (#310) | Document accuracy; the first unattended night | Left as they are |

**The order, and why.** Decision 1 first: it decides whether the queue and #293 are on the path to a tag at all. Decision 2 next: it is the longest lead time, because the owner's own hours are the scarce resource. Decisions 3 and 4 follow because each gates a PR or a design that is already written. Decision 5 gates the only batch that costs money. Decisions 6 to 9 gate nothing in v0.5.

---

## 7. Validation debt

The standing rule: no desktop-visible change merges without its harness, on a frozen Release build, through the preflight (no ChatGPT, Codex or CUA process, the Codex sandbox service stopped; memory, *Desktop preflight rule*, and [tools/validation/README.md](../../tools/validation/README.md)).

### 7.1 What the open PRs add

| PR | Script and case | A pass looks like |
|---|---|---|
| #282 | `Invoke-Visual.ps1` 14, 20, 21; `Invoke-Settings.ps1` | Light drop-down `#F3F3F3`-family, not `#2D2D2D`; trace `applied=Harbour warnings=0 fallbacks=0 shared=True`, surface `#EEF2F5`, Default restores `#F3F3F3`; case 21's start-up trace equals `Colors.xaml` whatever Windows' app mode is |
| #305 | `Invoke-Images.ps1` 21 | The clipboard picture of an empty note is larger than 0 by 0 and no sampled pixel differs from the corner by more than 24 in summed RGB |
| #307 | `Invoke-Images.ps1` 20, `-ProbePrintUi`, `-PrintPdf`, `Invoke-Portability.ps1`, `Invoke-Narrator.ps1` | Case 20: PNG signature, same size as case 19, red pixels, no `.partial`; the print tree written to the run folder; Portability 14 of 14 as before |
| #308 | `Invoke-ShowHide.ps1 -ExclusiveApp` 22 and 23 | Noto hidden and not in front, the note count unchanged, trace `Noto.Hotkey pressed action=NewNote dropped=` |
| #310 | `Invoke-Campaign.ps1` | Both rows PASS, `campaign-<stamp>.md` and `campaign-state.json` written, a second run skips both |

### 7.2 What each batch adds

| Batch | Adds to the harness |
|---|---|
| 10 | `Invoke-Displays.ps1` (new), a switch on `Invoke-ShowHide` for item 44, `-Monitor Secondary` for the dock spike, `-Only` on six scripts, High Contrast and layout cases for #161 |
| 12 | The design's 11 cases (a new script or cases in `Invoke-Settings`), `Invoke-Performance` at 90 % |
| 13 | An Editor case per toolbar position; Visual and Settings cases for #282's follow-ups |
| 14 | None in `tools/validation`; the Release workflow's own run |

Every new setting also changes the settings guard counts (the Write count and `rows.Count` in `SettingsSurfaceGuardTests`, the key list in `SettingsStoreTests`, and `Invoke-Settings.ps1`'s declared lists and its per-page Tab order, now one list for each of the seven pages of the Settings window, #386; its page table and the guard's table of controls per page, `SettingsSurfaceGuardTests`, must both name a new control). They must be recounted at every rebase; the history of earlier batches shows they merge silently to a wrong number (memory, *v0.3 plan*, rebase lessons).

### 7.3 The pre-tag campaign

The release path of [release-v0.2-checklist.md](release-v0.2-checklist.md) applies again: freeze the candidate, run every harness on it, run `Invoke-Performance.ps1 -Runs 5 -IdleSeconds 60 -NoteCount 1000` against [quality-gates.md](../architecture/quality-gates.md), date the CHANGELOG, dispatch the workflow, and the owner installs from the draft and publishes. v0.2's campaign was 29 harnesses, Performance included, with Narrator's known limitations; `Invoke-Campaign.ps1` (#310) is meant to run it. Harnesses that the 2026-12-01 night plan lists as not re-run since before #287, or since v0.2.0 (Baseline, Stability, ExitCycles), belong in it. How long it takes this time is not known; v0.2's campaign was run on 2026-11-14.

### 7.4 Not validated anywhere

From [progress.md](../project/progress.md) §9, with the batch that would close each:

| Gap | Closed by |
|---|---|
| Windows 10 (#32) | batch 11, batch 10 (VM) |
| More than one display (#30) | batch 10 item 43, batch 11 |
| A non-US keyboard layout | batch 10 item 47; K3 to K7 (IMEs, emoji, clipboard history, dictation) by hand |
| A real logoff, shutdown or sign-in | no item; needs a decision on how |
| A drag from the desktop with its icons shown | batch 11 |

---

## 8. Risks

| Risk | Where it bites | Mitigation (or why there is none) |
|---|---|---|
| **The owner's hours are the critical path.** #161, #30 and #32 have been carried through three releases | The M4 gate; any claim of "hardened" | Decision 1 stops them from blocking tags; decision 2 moves the automatable parts to the night |
| **One machine, Windows build 26300, mostly one display** | Every desktop claim | Batch 10 and 11; until then the CHANGELOG says what is unchecked, as in v0.2 |
| **The desktop preflight is easy to fail.** `cua-driver` blocked it on 2026-11-22 and again on 2026-12-01 (memory; PR #310) | Every runtime check | The preflight refuses and names the process; nothing stops the owner's tools for them |
| **The Narrator harness has been INVALID since 2026-11-17** and N16–N19 were never scripted | #161 §1 | #307 writes the evidence first; the fix waits for what it shows |
| **Harness flake: a negative control can be granted** ([README, Known limitations](../../tools/validation/README.md)) | A run reads INVALID | Repeat once; never average it in (README policy; #310 does this) |
| **Rebase collisions**: harness case numbers, settings guard counts, XAML inserts in the wrong section (memory) | #305 and #307 (same files), anything adding a setting | One PR at a time, recount at every rebase |
| **#282's colour handling depends on Windows' app theme** and a start-up read cached the wrong brush once (Visual 14) | Theme files; later #293 | Decision 3; item 51 |
| **#293 changes built-in colours**, which touches `VisualRefreshGuardTests`, the theme dictionaries and ADR-023 §4's contrast table, and a group fade removes ClearType | Contrast, the editor's hidden markup | The design's guard test decides; five unknowns are measured first (item 48); the fallback is no setting |
| **Unsigned installer**: SmartScreen warns, for weeks after the first signed release too ([code-signing.md](../research/code-signing.md) §5, §6) | First impressions | Release-notes text (item 54); decision 5 |
| **Packaging path unverified here**: no `vpk` on the development machine, so `Invoke-Install.ps1` cannot run; the sparse package is not built, so notifications, `StartupTask` and protocol activation through identity do not exist (ADR-008) | Release day | The owner installs from the draft; the sparse package is not v0.5 |
| **This plan predates the 2026-12-01 night run.** PRs may have merged or failed since | Section 3 | Re-read `gh pr list` before acting on it |
| **Estimates are guesses.** No earlier plan recorded actual hours per size | Batch sizes | Sizes are S, M, L only; the first batch's real times replace them |
| **Docs drift** (section 3.3) | Anyone reading the status | Item 52 |

---

## 9. What was not checked

- The code was not re-read for this plan. Statements about code come from the documents and PR descriptions named beside them.
- J2, D38 and H2 may already meet their requirements; item 52 reads the code to decide. This plan does not score them.
- PR merge states, CI results and issue labels are as `gh` reported them on 2026-12-01 and change as the night run lands.
- The night-run plan of 2026-12-01 is a scratch file, not a repository document. Its figures (the two attached displays, the missing `vpk`, the missing Windows VM, harnesses not re-run) are as of 11:00 that day.
- No desktop test was run, and none is proposed by this change.
