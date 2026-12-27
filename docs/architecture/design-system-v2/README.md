# Design System v2: the plan

**Status:** Accepted by the owner on 2026-12-15 (accent and drawer depth decided, see section 2). Slices V0 to V11 are built one pull request at a time.
**Extends:** [ADR-011](../../decisions/ADR-011-design-system.md) and [the UI foundation plan](../ui-foundation-plan.md). It does not replace them: the foundation plan's phases P0 to P8 and issues #375 to #383 stay, and each is delivered by one of the slices below.
**Method:** an audit of Noto against LedgeNotes (code and screenshots, each finding re-checked by a skeptic), then six domain designers (colour, type, shape and elevation and motion, controls, components and icons, delivery) each checked by a critic who recomputed numbers and looked for conflicts. The corrected specs are in this folder.

> **Amended 2026-12-26.** The redesign ([plan](../responsive-ui-plan.md)) replaces D9: the accent is the sunrise orange of the app icon, with new neutrals and corners. The values in this folder that differ from `Colors.xaml` and `Tokens.xaml` are superseded by ADR-011's 2026-12-26 amendment. The rules, states and contrast bars stay.

## 1. Why

The owner's words: the UI is "just ok", not premium. A dark Settings window had a white title bar, the drawer's left border half vanished in Search, buttons had one look, disabled buttons looked broken, setting titles and descriptions had no real hierarchy. These are not separate bugs; the design system lacks a colour and state ladder, a type ramp, a button and control family, elevation, motion and a row and header grammar. The audit scored Noto about 5.3 out of 10 against about 8.4 for LedgeNotes. The target is **9.7**.

Two of the visible defects were already fixed before this plan: the drawer edge z-order (PR #389) and the Settings caption (merged with #388).

## 2. Decisions

| # | Decision | Answer | Notes |
|---|----------|--------|-------|
| D9 | Accent colour | **Noto's own blue** in Light and Dark. The Windows accent becomes an optional setting later. | Supersedes the ADR-011 amendment of 2026-10-19 ("the accent stays the Windows accent"). On the owner's PC the Windows accent is grey, so the toggle that is on and the selected row read grey. The colour spec has the values and contrast. V2 amends ADR-011 and ADR-023's accent text. A theme file that sets `accent` still wins. |
| D10 | Drawer depth | **Floating inset card**, like LedgeNotes: inset from the screen edge, four rounded corners, a shadow. | Supersedes the 2026-11-10 "flush" choice. It needs a transparent margin around the drawer window and a change to Dock mode (the reserved strip must include the margin, and a docked drawer may stay flush). This is the largest single change and is built in V9 with its own ADR-007 amendment. Until then the edge is made continuous and stronger (V1). |
| D11 | Settings nav icons | Monochrome (recommended by the designers). | Coloured tiles can follow. |
| D12 | Segmented control for 2 to 3 choices | Yes, from V7. | Mode, Side, Note colour style, Line height, Paragraph spacing. |

## 3. The slices

Each slice is one vertical, user-visible pull request with the same gates: build with 0 warnings, all guard tests, `dotnet format` clean, a verification on a real build with measured numbers in the PR body, the scorecard updated, and gallery cells for what it adds.

```
 V0 evidence kit ──┬─> V1 chrome ───────────────────────────────────────────┐
 (no visual change)│                                                         │
                   ├─> V2 colour + state ladder ─┬─> V3 buttons ─┬─> V4 inputs + focus ─┐
                   │                             │               │                      │
                   ├─> V5 type system ───────────┴───────────────┘                      ├─> V7 settings ─┐
                   │                                                                    │                │
                   └─> V6 icon registry ────────────────────────────────────────────────┘                ├─> V9 drawer ─> V10 sweep ─> V11 final
                                         V3, V5, V6 ─> V8 elevation + overlays ───────────────────────────┘
```

| # | Slice | What the user sees | Delivers |
|---|-------|--------------------|----------|
| V0 | Evidence kit | Nothing. A gallery tool, a contrast matrix with a debt list that only shrinks, a measured scorecard. | P1 (part), P7 |
| V1 | Chrome | Caption fully themed (text and border too, no first-paint flash); one `WindowChrome.Apply` for every captioned window; a stronger drawer edge, continuous on every surface; a surface title in the header. | new P1a |
| V2 | Colour and state ladder | Visible field borders, legible disabled text, visible Dark hover, distinct selected, hover and pressed, Noto blue and text on it, status colours. | P2, P5 |
| V3 | Button roles | Primary, Secondary, Subtle, Destructive, Icon; fixed heights; 83 ms state fades. | P5, P6 |
| V4 | Inputs and focus | Text fields with a full-perimeter focus ring, tokenised selection and caret, toggle, checkbox, combo states. | P5, P6 |
| V5 | Type system | Composed text styles; label and description clearly different. | P2, G5 |
| V6 | Icon registry | Same look, one glyph source. | P3 |
| V7 | Settings surface | One `SettingRow`, dividers, group captions, nav icons, segmented controls, key-cap chips for shortcuts. | P6 |
| V8 | Elevation and overlays | Elevation tokens; menus with icons and a red Delete, confirm sheet, toast component, empty state. | P6 |
| V9 | Drawer surfaces | One surface header, search field with glyph and clear, row hierarchy, footer, the floating card (D10). | P6 |
| V10 | Literal sweep | No visual change; C# literals become tokens; the allow-list is empty. | P8 |
| V11 | Final audit | Gallery complete, scorecard signed, owner High Contrast and Narrator pass, ADR-011 marked Built. | P7 close |

Product behaviour is not in these slices. The toast and confirm sheet are built in V8; making delete show a toast with Undo is a product change with its own issue.

**Revised order (after the reference study, 2026-12-16):** V0, V1-lite (drawer edge and caption only), V3 buttons, V6 icons, V5 type, V4 inputs and focus, V3b drawer header and empty state, V7 Settings surface, V8 elevation and overlays, V9 floating card, V10, V11. Reason: the biggest visible gain per risk first; the floating card is the riskiest and goes last. See [reference-study.md](reference-study.md) section 4.

## 4. Scoring: how a score is given

The owner rates out of 10 and asks for 9.7. A score here is evidence, not a feeling. [delivery-guards-scoring.md](delivery-guards-scoring.md) section 5 holds the rubric: ten weighted categories (chrome 10, colour 12, type 10, controls 14, focus 10, motion 8, elevation 8, consistency 12, theme parity 8, accessibility 8), with exact criteria for 5, 8 and 9.7. The 9.7 gate needs the overall score at or above 9.7, every category at or above 9.0, measured values listed for each category at 9.7, and no debt. Items only the owner can check (real High Contrast, Narrator, 225% text) cap their category at 9.0 until signed. An open blocker caps the overall score at 7.0.

Baseline (estimate until V0 measures it): 5.3. Planned: V1 6.0, V2 6.9, V3 7.6, V4 8.0, V5 8.4, V6 8.5, V7 9.0, V8 9.3, V9 9.5, V10 9.6, V11 9.7 or more only with the owner's sign-offs. Every slice reports its own measured score in its pull request.

## 5. The specs

| Spec | Owns |
|------|------|
| [colour.md](colour.md) | Surface, text, border, accent, danger and state ladders, focus and selection colours, the drawer edge colour, High Contrast mapping, theme-file impact, every contrast ratio. |
| [type.md](type.md) | The type ramp as composed styles, weights, line heights, wrap measures, how Settings and the drawer map to it. |
| [shape-elevation-motion.md](shape-elevation-motion.md) | Spacing, control heights, radii, strokes, elevation, motion durations, z-order, window chrome. |
| [controls.md](controls.md) | Button roles, toggle, combo, segmented control, text field, search box, list and nav rows, key caps, menus, tooltip, scrollbar. |
| [components-icons.md](components-icons.md) | Icon registry, `SettingRow`, `SurfaceHeader`, `EmptyState`, `ConfirmSheet`, `Toast`, two-line list row. |
| [reference-study.md](reference-study.md) | Pixel measurements of the Windows 11 Settings and LedgeNotes reference screenshots, the amendments they cause to every spec, the pending list, the revised slice order and decisions D13 to D20. Wins over the other specs until they are edited. |
| [delivery-guards-scoring.md](delivery-guards-scoring.md) | Slice acceptance criteria, guard tests, the gallery and measurement harness, the edits this plan makes to the foundation plan, the scoring rubric. |

The specs were written in parallel; where they cross a boundary the critics listed the assumptions and the first slice that touches a boundary reconciles it (key names for colour and elevation, role names for buttons, style names for type). Counts in the specs (for example 63 or 64 setting rows) were measured on 2026-12-15 and must be re-measured when a slice starts.

## 6. Risks that are open

- The High Contrast simulation in the gallery (V0 spike) and the capture of drop shadows by `PrintWindow` (V0 and V8 spikes) are unverified.
- The caption colour attributes need Windows 11; on Windows 10 the caption keeps Windows' own colours, which is what it showed before.
- Theme files (ADR-023) recolour existing brushes in place. New colour keys are either derived or declared not themeable, and a slice may not tighten `ThemePalette.Measure` without proving every shipped theme still passes.
- The floating card (D10) interacts with Dock mode and multi-monitor placement and is the highest-risk slice step; it ships with its own runtime verification.
