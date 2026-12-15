# LedgeNotes-Derived Candidates

**Status:** Candidate pool — recorded, not committed, nothing scheduled
**Last updated:** 2026-12-15

---

## What this is

LedgeNotes (Workbench Apps, version 1.3.0, a $15 one-time Windows notes app with an edge handle and slide-out
panel) is the closest finished product to Noto found so far. It was studied by hand on 2026-12-14 and 2026-12-15:
every Settings page, the tray menu, the panel, the main window, the code-note editor, the command palette, the
templates, the update check and the registry changes its switches make. The full observations are kept outside the
repository; this document keeps only what Noto might act on.

This is the same kind of document as [competitor-enhancements.md](competitor-enhancements.md), and the same rule
applies: **nothing here is scheduled**. Each candidate has a GitHub issue so it can be planned one at a time, and
each must pass the five-question acceptance test in that document before it is accepted. Candidates are not
SideNotes parity rows, so they do not change the parity count ([sidenotes-parity.md](sidenotes-parity.md)).

```
                   LedgeNotes (observed)
                           │
             ┌─────────────┴─────────────┐
             │                           │
     Noto already has it          Noto does not (or only partly)
     (not listed here)                   │
                                ┌────────┴────────┐
                                │                 │
                          this document      "Not copying"
                          (23 candidates)    (below)
```

All status words about Noto come from [progress.md](../project/progress.md) and `CHANGELOG.md` as of 2026-12-01.
Where Noto's current behaviour was not confirmed, the issue says "verify" and the first planning step is to check.

---

## Candidates

Value is H, M or L for a user. Cost is S (days), M (one to two weeks), L (needs an ADR first). Both are estimates
for planning, not commitments.

| ID | Candidate | Value | Cost | Noto today | Issue |
| -- | --------- | ----- | ---- | ---------- | ----- |
| LN-01 | Handle appearance: position along the edge, length, thickness, opacity, colour | M | S | The Open Bar has Off / Always / Hide when idle only | [#351](https://github.com/mdsaif45/Noto/issues/351) |
| LN-02 | Panel behaviour settings: hover delay, what opens first (list or last note), close on outside click | M | S | Hover switch and Escape modes exist; no delay or open-to choice | [#352](https://github.com/mdsaif45/Noto/issues/352) |
| LN-03 | Choose the display Noto opens on: under the pointer, primary, or a numbered display | H | M | Multi-monitor not validated (#30) | [#353](https://github.com/mdsaif45/Noto/issues/353) |
| LN-04 | A normal window beside the drawer, with sidebar, tabs and a status bar | H | L | Drawer only | [#354](https://github.com/mdsaif45/Noto/issues/354) |
| LN-05 | Open a file where it is, and Save a Copy As | M | L | Dropped files are imported; export to Markdown exists | [#355](https://github.com/mdsaif45/Noto/issues/355) |
| LN-06 | Status bar: line and column, word count | M | S | None | [#356](https://github.com/mdsaif45/Noto/issues/356) |
| LN-07 | Search with regular expression, match case and whole word options | M | M | FTS5 search, no options | [#357](https://github.com/mdsaif45/Noto/issues/357) |
| LN-08 | Command palette in a note | H | M | None; Ctrl+Shift+P is Insert picture | [#358](https://github.com/mdsaif45/Noto/issues/358) |
| LN-09 | Find and replace inside a note, with a match counter and options | H | M | Verify; Ctrl+F is Search | [#359](https://github.com/mdsaif45/Noto/issues/359) |
| LN-10 | More line commands: duplicate, delete, join, sort, trim trailing space, change case, insert date and time | M | S | Move line up and down only | [#360](https://github.com/mdsaif45/Noto/issues/360) |
| LN-11 | Pasting a web page or document keeps headings, bold, italic, links and lists as Markdown | H | M | Verify | [#361](https://github.com/mdsaif45/Noto/issues/361) |
| LN-12 | Code blocks in a note: language colours and a copy button | M | M | None | [#362](https://github.com/mdsaif45/Noto/issues/362) |
| LN-13 | Code notes: a language picker, colours, line numbers, wrapping, tab width | M | M | Code mode is monospace and no spell check only (#195) | [#363](https://github.com/mdsaif45/Noto/issues/363) |
| LN-14 | Template gallery with categories and a preview, and template chips in an empty note | H | M | None (B24 is a parity non-goal) | [#364](https://github.com/mdsaif45/Noto/issues/364) |
| LN-15 | Small note-menu actions: an Undo toast after delete, Copy as plain text | M | S | Recycle Bin exists; verify the toast | [#365](https://github.com/mdsaif45/Noto/issues/365) |
| LN-16 | A new note left empty is thrown away | M | S | Verify | [#366](https://github.com/mdsaif45/Noto/issues/366) |
| LN-17 | Mirror notes to a folder of plain `.md` files | M | L | SQLite store (ADR-002); export and backup exist | [#367](https://github.com/mdsaif45/Noto/issues/367) |
| LN-18 | Appearance: accent colours, interface text size, reduce transparency | M | S | Theme files in review (#282); opacity open (#293) | [#368](https://github.com/mdsaif45/Noto/issues/368) |
| LN-19 | Settings polish: live font preview, sliders for size and spacing, a read-only shortcuts reference | L | S | Settings sections exist; shortcut rebinding deferred (#266) | [#369](https://github.com/mdsaif45/Noto/issues/369) |
| LN-20 | A longer first-run tour and a Welcome note that demonstrates the features | M | S | Four-step tour | [#370](https://github.com/mdsaif45/Noto/issues/370) |
| LN-21 | Update check flow with explicit wording and a tray item | H | M | Velopack chosen (ADR-008) | [#371](https://github.com/mdsaif45/Noto/issues/371) |
| LN-22 | A "Show in Open with" switch for text and code files | L | S | Verify | [#372](https://github.com/mdsaif45/Noto/issues/372) |
| LN-23 | Keyboard navigation in the panel: next and previous note, back, jump to Search | M | S | Verify | [#373](https://github.com/mdsaif45/Noto/issues/373) |

**Already tracked, so no new issue:** *Reserve screen space*, a header icon and Ctrl+Shift+R that shrink the Windows
work area by the panel width while the panel is open (checked on LedgeNotes: 1920 to 1540 wide for a 380 panel, back
to 1920 when turned off). That is Noto's dock mode, [#203](https://github.com/mdsaif45/Noto/issues/203), with
research in [#153](https://github.com/mdsaif45/Noto/issues/153). Window opacity is #293.

---

## Not copying

| Not copying | Reason |
| ----------- | ------ |
| Notes stored only as loose `.md` files | Contradicts ADR-002; LN-17 is the optional, read-only version |
| A recents list that never checks the disk and cannot be cleared | A deleted file stayed listed across a restart. If Noto adds recents, validate them and allow clearing |
| Open tabs lost on restart | If LN-04 is accepted, keep tabs |
| Trial counter, licence key and payment activation | A business model, not a feature |
| Image paste that does nothing | Noto's pictures are ahead; keep them |
| A shortcut recorder that says only "That key can't be used" | Say which chord is taken and by what |

---

## How to use this

1. Pick one candidate and open its issue.
2. Answer the five acceptance questions in [competitor-enhancements.md](competitor-enhancements.md) in the issue.
3. If accepted, write the acceptance criteria, check the ADRs it touches, and slot it into a release.
4. If rejected, move it to the table above with a reason, as that document does.

Candidates marked Cost L start with an RFC, not code.
