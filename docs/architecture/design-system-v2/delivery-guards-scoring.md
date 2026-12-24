# Noto design system: delivery, guards and scoring (critic-corrected)

Domain: how the perfect design system is **delivered**, **held** and **scored**. Token values, type, controls, chrome and elevation are owned by the other domain specs. This spec fixes: the slice order, the guard tests (with thresholds), the gallery and measurement harness, the edits to `ui-foundation-plan.md`, and the scoring rubric.

Hex values below are feasibility proofs (WCAG 2.x, same formula as `ThemeColor.Contrast` in `src/Noto.Core/Themes/ThemeColor.cs:64`, recomputed with node by the critic). The colour domain owns final values. Guards assert **thresholds and wiring**, not hex, so a retune never edits a test.

---

## 0. Ground truth (read from the tree on 2026-12-15)

Already built or in flight. Do not redo:

| Item | State | Where |
| --- | --- | --- |
| Settings caption follows page theme (immersive dark + caption colour, HC returns to Windows) | on `feat/settings-window` (#386), commit 43dc560 | `src/Noto.Platform.Windows/WindowChrome.cs:17` (`Apply(handle, dark, highContrast, caption)`), only caller `SettingsWindow.xaml.cs:123` (`SyncCaption`, hooked at :67, :68, :103, :113) |
| Disabled outlined button keeps its border (BTN-1/BTN-M1) | fixed in `Buttons.xaml` | `Styles/Buttons.xaml` |
| DrawerEdge above Search, Bin, Welcome, Picture stage (EDGE-1/2, DS-01) | commit c87dff2 on `fix/drawer-edge-above-surfaces` (`Canvas.ZIndex=100` + guard in `MotionGuardTests`); edge lit 52 rows before, 1028 of 1032 after | `MainWindow.xaml`, `MotionGuardTests.cs` |
| Contrast is already a computed guard | `Text_and_the_focus_ring_meet_WCAG_contrast_in_light_and_dark` (20 pairs) and `Notos_own_light_and_dark_pass_the_full_theme_readability_table` | `DesignSystemGuardTests.cs:68, 401` |
| Key parity, brush = Color literal, no colour outside a theme dictionary, no literal in view/component styles, two-tone ring in every template, list-row states | exist | `DesignSystemGuardTests.cs:40, 53, 417, 590, 637, 673` |
| Theme-file contract | `ThemePalette.Keys` = `ThemeFile.ColourKeys` + Hover, Pressed, Selected, CardHover, Focus, FocusInner; `Resolve`, `Measure`, `Fallback`, `Problems` | `src/Noto.Core/Themes/ThemePalette.cs:36, 48, 81, 118, 139` |
| PrintWindow capture, own virtual desktop, shell-launched processes, isolated `--data-root` | exist | `tools/validation/Invoke-Visual.ps1`, `README.md` |
| Motion tokens | `x:String` key NAMES of WinUI durations (`ControlFastAnimationDuration` 167 ms, `ControlFasterAnimationDuration` 83 ms), not numbers | `Tokens.xaml:206-221` |
| Window classes | only `MainWindow` (see-through, no caption) and `SettingsWindow` | `src/Noto.Windows` |

Not built (the work): border contrast, disabled-text legibility in Light, dark hover = rest, button roles, TextBox focus/selection/caret, elevation, state transitions, type styles, setting row grammar (SettingsPage.xaml has 64 `SettingRowStyle` references), icon registry, caption text/border colour, gallery.

### Today's contrast baseline (computed by critic; what V0 freezes as debt)

| Row | Light | Dark | Bar | Verdict |
| --- | --- | --- | --- | --- |
| `TextControlBorderBrush` (= BorderSubtle) on Card / Sidebar | 1.32 / 1.19 | 1.17 (on #2D2D2D) / 1.39 | 3.0 (WCAG 1.4.11, field boundary) | FAIL both |
| `TextDisabled` on Sidebar / Card | 2.54 / 2.81 | 3.59 / 3.03 | 3.0 (house bar; WCAG exempts disabled) | Light FAIL, Dark marginal |
| Hover fill vs rest fill (Input) | 1.20 | **1.00** (`#2D2D2D` = `#2D2D2D`, Colors.xaml:284, 289) | 1.08 step | Dark FAIL (BTN-3) |
| Pressed vs hover | 1.16 | 1.09 | 1.08 | pass, marginal |
| `TextSecondary` on Sidebar / Card | 5.84 / n/a | n/a / 5.79 | 4.5 | pass |
| Focus outer ring on Card | 17.22 | 13.77 | 3.0 | pass |
| Window vs Sidebar | 1.06 | 1.05 | 1.04 | pass, thin |
| BorderSubtle vs Sidebar (drawer edge, row E1) | **1.19 FAIL** | 1.39 FAIL (by 0.01) | 1.2 L / 1.4 D | FAIL both |

Feasible fixes, proving the bars are reachable (illustrative): Light border `#8A8A8A` = 3.45 on Card, 3.11 on Sidebar; Dark border `#858585` = 3.73 on #2D2D2D, **4.42** on Sidebar, 3.32 on the proof rest fill `#353535`; Light disabled `#858585` = 3.69 on Card, 3.33 on Sidebar; Dark disabled `#8A8A8A` = 3.99 on Card, 4.72 on Sidebar, 3.55 on `#353535`; Dark control ladder rest `#353535` -> hover `#3C3C3C` (1.11, secondary text `#A8A8A8` 4.64) -> pressed `#2A2A2A` (1.17 below rest). Note the proof rest fill differs from today's Input/Card `#2D2D2D`: the colour domain must move Input/Card with it or the control ladder floats above its surface. **Catch:** Dark hover at `#404040` fails (secondary text 4.36 < 4.5); hover fill must stay at or under about `#3D3D3D` (4.57).

---

## 1. Slice plan (each slice = one vertical, user-visible PR)

### 1.1 Gates every slice must pass

1. `dotnet build` 0 warnings.
2. All guard tests green, including every new row the slice owns; no row added to `Debt` after V0.
3. `dotnet format` clean, run locally with `--exclude NoteEditorHost.xaml.cs`.
4. Real-build verification on a **frozen Release build**: `Invoke-Gallery.ps1` (Light, Dark, HC-sim) plus the existing `Invoke-Visual.ps1`/`Invoke-Settings.ps1` cases the slice touches. Measured numbers pasted in the PR body (criterion, expected, measured, PASS).
5. Desktop preflight before any harness run: no ChatGPT/codex/cua process, sandbox service stopped. Harness never changes OS settings.
6. PR body from `.github/pull_request_template.md`; no "Generated with Claude Code" line. Issue per slice from `.github/ISSUE_TEMPLATE` forms, labels type/area/priority.
7. `docs/architecture/design-score.md` rows for categories the slice moves are updated with measured evidence (guard 3.8).
8. A slice that adds a style, component or token adds its **gallery cells** in the same PR (guard 3.7).
9. **Theme files (ADR-023):** the slice leaves `ThemeFile.ColourKeys`, `ThemePalette.Keys` and `ThemePalette.Measure` rules unchanged unless it adds a `ThemePaletteTests` regression proving every shipped theme file still resolves (see 3.2).

### 1.2 Slices, order and dependencies

```
 V0 evidence kit --+-> V1 chrome ----------------------------------------+
 (no visual change)|                                                       |
                   +-> V2 colour + state ladder -+-> V3 buttons -+-> V4 inputs+focus -+
                   |                             |               |                    |
                   +-> V5 type system -----------+---------------+                    +-> V7 settings -+
                   |                                                                  |                |
                   +-> V6 icons (P3) -------------------------------------------------+                +-> V9 drawer -> V10 sweep -> V11 final
                                         V3,V5,V6 -> V8 elevation + overlays ---------------------------+
```

V5 and V6 are independent of V2-V4 and may run in parallel after V0. V1 needs V0 plus the two merged PRs. V10 starts early (allow-list shrinking) but closes last.

| # | Slice | Visible result | Maps to plan | Needs |
| - | ----- | -------------- | ------------ | ----- |
| V0 | Evidence kit | Nothing on screen: gallery exe, contrast matrix with debt ratchet, scorecard with measured baseline | P1 (guards, part), P7 (MVP, moved first) | none |
| V1 | Chrome | Settings caption fully themed (bg, text, border), no first-paint flash, one `WindowChrome.Apply` for every captioned Noto window; drawer header shows surface title; drawer edge token, continuous on every surface | new **P1a** | V0, #386, edge PR merged |
| V2 | Colour and state ladder | Field boundaries visible, Light disabled legible, Dark hover visible, selected/hover/pressed distinct, accent fill + on-accent text, status colours | P2 (colour), P5 | V0 |
| V3 | Button roles | Primary / Secondary / Subtle / Destructive / Icon, fixed heights, one template, 83 ms fades | P5, P6 | V2 |
| V4 | Inputs and focus | TextBox/Search/ComboBox/Toggle/CheckBox focus, tokenised selection and caret | P5, P6 | V2, V3 |
| V5 | Type system | Composed type styles; label vs description distinct | P2 (type), G5 | V0 |
| V6 | Icon registry | Same look, one glyph source | P3 | V0 |
| V7 | Settings surface | `SettingRow`, dividers, group captions, nav icons, segmented control, keycap chips | P6 | V3, V4, V5, V6 |
| V8 | Elevation and overlays | Elevation tokens; menus, confirm sheet, toast, empty state | P6 | V2, V3, V5, V6 |
| V9 | Drawer surfaces | One surface header, search field, row hierarchy, footer; depth per D10 | P6 | V1, V5, V6, V8 |
| V10 | Literal sweep | No visual change; C# literals tokenised; allow-list empty | P8 (P1 strict) | V2-V9 |
| V11 | Final audit | Gallery complete, scorecard signed, owner HC and Narrator pass, ADR-011 Built | P7 close | all |

Product behaviour is **not** in scope: V8 builds the toast and confirm sheet; wiring Undo to delete is a product change (audit D7) with its own issue.

### 1.3 Per-slice acceptance criteria

Format: guards green | gallery cells | real-build measurements | scorecard categories moved.

**V0 Evidence kit**
- Guards: helpers extracted to `DesignSystemSource.cs` (mechanical, zero assertion change; confirm helpers are currently private to `DesignSystemGuardTests` and keep all 24 existing tests green); `DesignContrastGuardTests` with today's failing rows in a `Debt` table, each with a slice id; `DesignScorecardGuardTests` (3.8); `PackagingGuardTests` row beside the project list at `PackagingGuardTests.cs:112` (gallery not packed); `Noto.Gallery` added to `Noto.sln` and CI build/format.
- Gallery: cells for `FolderPaneButtonStyle`, `SubtleButtonStyle`, `HeaderToggleButtonStyle` x {Rest, Hover, Pressed, Disabled, Focused} x {Light, Dark, HC-sim}.
- Measured: PNG per theme; manifest read; pixel extraction within 3 levels per channel for a Rest cell. **HC-sim spike and ThemeShadow-under-PrintWindow spike results recorded.**
- Scorecard: baseline committed (5.3 estimate replaced by measured).

**V1 Chrome**
- Guards: `WindowChromeGuardTests` (3.6); `DrawerEdge` rows kept; E1 row (Light 1.19 and Dark 1.39 debt) retired.
- Gallery: chrome strip cell (caption not gallery-capturable; measured on the real Settings window).
- Measured on real Settings window, Light and Dark: caption-strip pixels = `SurfaceSidebar` token +-2/channel; caption text ink contrast >= 4.5; border pixel = token; first capture within 100 ms of show in 10 launches: 0 of 10 non-token; theme switched while open and while hidden: next capture matches within one frame; HC (owner, by hand): caption is Windows'. Drawer edge column lit on >= 99.0% of rows on Folders, Stack, Search, Recycle Bin, Welcome, Picture stage.
- Requires: widen `Apply` to a record (dark, highContrast, caption, text, border); route `SystemColors.ColorValuesChanged` (App.xaml.cs:1171) to the open Settings window's `SyncCaption`.
- Scorecard: Chrome, Consistency.

**V2 Colour and state ladder**
- Guards: V2-owned `Debt` rows removed (border, disabled text, hover step, selected steps); new keys of 3.2 `V2Keys` exist in Light, Dark, HC; `Every_colour_key_is_themeable_or_declared_not`; ThemePalette regression (gate 9).
- Gallery: colour swatch page plus surfaces-and-text matrix page.
- Measured: pixel contrast of 12 sampled pairs within +-0.15 of computed; Dark hover vs rest fill step >= 1.08 on real pixels.
- Scorecard: Colour, Theme parity, Accessibility.

**V3 Button roles**
- Guards: `Every_button_in_a_view_names_a_role_style`; state-distinct guard zero debt; transitions guard; one `ControlTemplate` per family.
- Gallery: 5 roles x 6 states x 3 themes, sizes 32 and 28 DIP.
- Measured: UIA height = token for every role; rest/hover/pressed pixel steps >= 1.08; disabled keeps outline (border pixel = rest border); hover poll sees an intermediate colour in >= 8 of 10 hovers when Windows animation effects are on (read, never changed).
- Scorecard: Controls, Motion, Consistency.

**V4 Inputs and focus**
- Guards: focus-ring row covers TextBox/ComboBox/Toggle/CheckBox keys; selection/caret rows (N4).
- Gallery: field x {Rest, Hover, Focused, Filled, Disabled, Error, Placeholder} x 3 themes; ToggleSwitch on/off x 6 states.
- Measured: ring present on 4 sides (run >= thickness, not clipped); ring vs adjacent fill >= 3.0; field boundary vs surface >= 3.0 on pixels (N1 scope in 3.1).
- Scorecard: Focus, Controls, Accessibility.

**V5 Type system**
- Guards: `Every_TextBlock_in_a_view_names_a_type_style`; no `FontSize=`/`FontWeight=` in views or style setters outside `Type.xaml`; adjacent ramp steps >= 1.14 in size or distinct weight.
- Gallery: type specimen page.
- Measured: UIA font size per role; label vs description differ on size or weight AND on ink; no clipped label at Settings default and minimum size.
- Scorecard: Type, Consistency.

**V6 Icon registry**
- Guards: no raw glyph codepoint outside `Tokens/Icons.xaml`; every registry glyph in the allowed set; C# constants agree with XAML.
- Gallery: icon sheet.
- Measured: pixel diff of Folders, Stack, Settings before/after empty except named changes.
- Scorecard: Consistency.

**V7 Settings surface**
- Guards: `SettingRow` is the only row grammar (scan count of `SettingRowStyle` grids = 0; do not hard-code today's number, it is 64 references); every page has >= 1 group caption; rows have a divider; no `ScrollBarGutter` workaround.
- Gallery: SettingRow variants, segmented control, nav row states.
- Measured on real Settings, 7 pages, Light and Dark: single-line row heights equal +-1 px, two-line rows equal each other; control right edges equal (existing case, extended); description line length <= token max; Tab walk reaches every control with a visible ring.
- Scorecard: Type, Controls, Consistency, Focus.

**V8 Elevation and overlays**
- Guards: elevation rows (3.5); menus/dialog/toast built from shared styles; HC has no shadow; confirm sheet orders Cancel before the action and focuses Cancel for destructive actions.
- Gallery: Raised/Floating/Overlay x 3 themes; menu (icon, danger, separator, disabled); confirm sheet; toast; empty state.
- Measured: Light Floating cell mean luminance 8 px outside >= 4% darker than 24 px (only if the PrintWindow shadow spike passed; else owner screenshot); Dark Floating fill vs Card >= 1.05 or a stroke; delete item ink = `TextDanger` token plus a glyph cue.
- Scorecard: Elevation, Controls, Accessibility.

**V9 Drawer surfaces**
- Guards: every surface starts with the one `SurfaceHeader`; `Noto` caption TextBlock gone; search field has glyph + named clear button; edge rows kept.
- Gallery: header variants, search field states, folder/note row variants.
- Measured: header title UIA name on every surface; clear button named, 32 DIP target; V1 edge measurement rerun >= 99%.
- Scorecard: Chrome, Type, Consistency, Elevation (if D10 accepted).

**V10 Literal sweep**
- Guards: allow-list file empty (`Assert.Empty`); recursive XAML scan strict.
- Measured: pixel diff of paper view and picture export empty.
- Scorecard: Consistency.

**V11 Final audit**
- Guards: all green, `Debt` empty, allow-list empty, scorecard guard green, coverage guard complete.
- Owner-only: real High Contrast on the four stock themes, Narrator pass over Settings and drawer, HC palette fixture capture. Signed in `design-score.md`.
- ADR-011 amended to Built; plan status "Built".

---

## 2. Merging into `ui-foundation-plan.md` without duplicating

| # | Section | Edit |
| - | ------- | ---- |
| E1 | Header | Status: "Proposed, amended 2026-12-15: delivery, guards and scoring added (slices V0-V11, scorecard)". Method note: owner scores out of 10, 9.7 is the bar, scoring in `design-score.md`. |
| E2 | 2.2 | Add G13-G20 (ids to be reconciled with the other domains' additions before merge): **G13** chrome not fully themed (audit C1-C5, M2). **G14** field boundaries and Light disabled text under 3:1 (baseline table). **G15** Dark hover equals rest (BTN-3). **G16** one button role, no destructive tier (BTN-2/10). **G17** no focus/selection/caret tokens for text fields (BTN-6). **G18** no elevation (DS-05). **G19** states snap (DS-06). **G20** Settings has no row grammar (S2-S6). |
| E3 | 2.3 | Replace "starts after #332/#334/#335" with "verify merged before V2; V0 and V1 do not touch Buttons.xaml/Colors.xaml states". Add `#386` and `fix/drawer-edge-above-surfaces` as V1 prerequisites. |
| E4 | 3.1 tree | Add `Styles/Type.xaml` and `Components/SettingRow`, `SurfaceHeader`, `EmptyState`, `Toast`, `ConfirmSheet`. Do not split `Colors.xaml` (section 6). |
| E5 | 4.5, 4.6 | **Derived-key rule:** a new colour key sitting on a themeable surface is either derived (a Core function that V2 adds with a Core unit test, plus a guard tying the XAML literal to it +-1/channel) or listed `NotThemeable` with a reason. New keys never enter `ThemeFile.ColourKeys`/`ThemePalette.Keys` in this programme (ADR-023: theme files recolour existing brushes in place). **Accent rule:** system accent stays (2026-10-19); `TextOnAccent` is the better of white/black (worst case 4.58 at luminance 0.179). |
| E6 | 5 | State contract: rest->hover and hover->pressed differ by >= 1.08 (or change ink or border); secondary text on every state fill >= 4.5; transitions 83 ms colour/opacity, 167 ms selection pill; nothing over 250 ms. |
| E7 | 7 table | Add section 3 guard rows; cite `GalleryCoverageGuardTests` for "every component style realised in the gallery". |
| E8 | 7.1 gallery | Gallery is **V0**, a separate project `tools/Noto.Gallery` (unpackaged WinUI 3 exe referencing `Noto.UI`), not a debug switch (the harness runs frozen Release builds). D7: built in CI, never packaged (`PackagingGuardTests`), never reachable from `Noto.exe`. |
| E9 | 8, 9, 10 | Replace P0-P8 ladder with 1.2 (P-ids and issues #375-#383 kept; each issue gets "delivered by V-n"). Decisions: **D9** accent (system accent + computed `TextOnAccent`, recommended). **D10** drawer depth: stay flush (owner 2026-11-10, recommended: edge token + inner-side shadow) vs inset floating card (needs `WindowCoordinator` margin). **D11** nav icons monochrome (recommended) vs coloured tiles. **D12** segmented control for 2-3 choices vs ComboBox. Risks: DWM attribute floor (Windows 11 22000+), HC-sim spike, ratchet rot, ThemePalette.Measure tightening breaking shipped theme files. |

P1 is V0/V10's `DesignLiteralGuardTests`; P3 is V6; P4 (fonts) runs beside V5; P5/P6 are re-cut into V2-V4 and V7-V9.

---

## 3. Guard tests

New files live next to `DesignSystemGuardTests.cs` and use the extracted `DesignSystemSource` helper. All are source-text or computed; none needs a WinUI runtime. **Alias-chain resolution:** a row names the *wired* key (e.g. `TextControlBorderBrush`); the helper follows `StaticResource` aliases to a `*Color`, so the guard tests what the control draws. A row whose key is absent (another domain's key not yet landed) **fails loudly**, never skips; rows for not-yet-built keys sit in `Debt` with their slice id.

### 3.1 `DesignContrastGuardTests` (computed)

`Every_contrast_row_meets_its_threshold_in_light_and_dark`: `(Id, Fore, Back, Min, Rule, Slice)` evaluated with `ThemeColor.Contrast` in Light and Dark.

| Id | Fore on Back | Min | Rule | Today | Retires in |
| -- | ------------ | --- | ---- | ----- | ---------- |
| T1 | TextPrimary on Window, Sidebar, Input, Card, Code, every Floating/Overlay/Dialog surface | 4.5 | 1.4.3 | pass | V8 |
| T2 | TextSecondary on Window, Sidebar, Input, Card and every hover, pressed, selected fill | 4.5 | 1.4.3 | pass; catches Dark hover over `#3D3D3D` | V2 |
| T3 | TextDisabled on Window, Sidebar, Input, Card | 3.0 | house bar | Light FAIL 2.54/2.81 | V2 |
| T4 | TextDanger on Window, Sidebar, Card, Input | 4.5 | 1.4.3 | pass | n/a |
| T5 | TextOnAccent on AccentFill/Hover/Pressed over the stock accent fixture; property test over 5000 random accents `max(white, black) >= 4.5` | 4.5 | 1.4.3 | key absent | V2 |
| T6 | Status text on Card and Sidebar | 4.5 | 1.4.3 | keys absent | V8 |
| N1 | Wired stroke of TextBox, ComboBox, checkbox, ToggleSwitch-off on Window, Sidebar, Input, Card. **Scope: control boundaries only** (not dividers, card borders or BorderSubtle). A control may satisfy N1 by a fill step >= 3:1 vs its surround instead of a stroke (shape/controls domain decides; WinUI's stock ~1.5:1 stroke does not pass) | 3.0 | 1.4.11 | FAIL both | V2 |
| N2 | BorderFocus, BorderFocusInner on every fill | 3.0 | 1.4.11 | pass | n/a |
| N3 | AccentFill (toggle on-track) on Card over accent fixture | 3.0 or N1 stroke passes | 1.4.11 | grey accent fails (BTN-8) | V4 |
| N4 | Caret and selection highlight over Input (alpha composited) / TextPrimary on highlight | caret 3.0, text 4.5 | 1.4.11, 1.4.3 | keys absent | V4 |
| S1 | Adjacent state fills rest->hover, hover->pressed | 1.08 | perceptibility | Dark hover 1.00 FAIL | V2 |
| S2 | Selected vs hover, SelectedHover vs Selected | 1.06 | perceptibility | n/a | V2 |
| S3 | Floating/Overlay/Dialog vs layer below: step >= 1.05 or E2 passes | 1.05 | depth | keys absent | V8 |
| E1 | Drawer edge vs SurfaceSidebar | Dark 1.4, Light 1.2 (house, tune in V1; note the drawer is see-through so this is the inner-side contrast) | house | **Light 1.19 FAIL, Dark 1.39 FAIL** | V1 |
| E2 | Elevation stroke vs layer below | 1.3 | house | key absent | V8 |
| C1 | TextPrimary on the caption colour used by `WindowChrome` (must be the SurfaceSidebar key) | 4.5 | 1.4.3 | pass (15.68 L / 14.55 D) | n/a |

`The_debt_list_only_shrinks`: `Debt` is `(RowId, Slice)`. A row in `Debt` that passes fails ("remove it"); a failing row not in `Debt` fails; a `Debt` row without slice fails. At V11 `Debt` is empty.

`Every_state_fill_keeps_secondary_text_at_4_5`: T2's state-fill subset, message "hover fill too light for secondary text; max about #3D3D3D in Dark".

`High_contrast_pairs_every_fill_role_with_its_text_role`: (a) **enforced:** each fill role in the pairing table (`ControlFillHover` -> `InteractionText`, `AccentFill` -> `TextOnAccent`, `SurfaceCardSelected` -> `InteractionSelectedText`, ...) targets in the HC dictionary one of `Window/WindowText`, `Highlight/HighlightText`, `ButtonFace/ButtonText`; keeps the existing "no `Color` literal in HC" assertion. (b) **informational, V11:** if `high-contrast-palettes.json` (owner capture from a real machine, never invented) exists, report ratios for `WindowText/Window`, `HighlightText/Highlight`, `ButtonText/ButtonFace`, `Hotlight/Window` (>= 4.5) and `GrayText/Window` (>= 3.0); Noto cannot fix OS colours, so this validates the fixture and the pairing, and does not count toward 9.7 evidence before V11.

### 3.2 `DesignSystemGuardTests` (extend)

- `Every_theme_defines_exactly_the_same_keys` stays the gate. Add `Required_keys_exist_in_all_three_themes`: per-slice const arrays (`V2Keys`, `V3Keys`, ...); failure names the slice.
- `A_light_or_dark_brush_carries_its_colour_as_a_literal_equal_to_its_colour_entry` stays; accent allow-list gains `AccentFill*`.
- `Control_alias_blocks_agree_between_light_and_dark`: for every `Control*` `StaticResource` alias the target *name* is identical in Light and Dark, with a short documented exception list (toggle `Color`-vs-`Brush` oddities). Blocks stay where they are (section 6).
- `Every_colour_key_is_themeable_or_declared_not`: Light `*Color` keys = `ThemePalette.Keys` + `DerivedKeys` + `NotThemeable`; entries in the last two carry a reason. New keys default to `NotThemeable`.
- `Shipped_theme_files_still_resolve_after_the_slice`: ThemePalette/ThemeFile rules unchanged (gate 9); any `Measure` tightening requires every shipped theme file to still pass (`ThemePaletteTests`).
- Only if a Core derivation function is added in V2: `Derived_keys_equal_the_core_derivation` (XAML literal within 1/channel of the Core function). `ThemePalette.Derive` does not exist today; do not cite it until added.

### 3.3 `DesignStateGuardTests`

- `Hover_and_pressed_differ_from_rest_by_at_least_1_08_or_change_ink_or_border`: parse each `ControlTemplate`, collect `Root.Background`, `Content.Foreground`, `Root.BorderBrush` setters per state, resolve aliases in Light and Dark; PointerOver and Pressed need fill ratio >= 1.08 vs Normal, or an ink change, or a border change. Would have caught BTN-3.
- `Every_state_template_has_the_six_states_and_one_ring`: extends the test at `DesignSystemGuardTests.cs:637`; ring only in `Focused`, never `PointerFocused`; ring brushes from `BorderFocus*`; disabled sets ink only (BTN-1 regression).
- `Disabled_changes_ink_only_and_keeps_shape`.
- `Transitions_use_motion_tokens_only_and_stay_at_or_under_167ms_colour_and_opacity_only`: every `VisualTransition`/`BrushTransition`/`ColorAnimation` in `Noto.UI/Styles` takes its Duration from a `Motion*` token naming a duration key; the test holds the whitelist `{ControlFasterAnimationDuration: 83, ControlFastAnimationDuration: 167}` (WinUI's numbers, as documented at `Tokens.xaml:206`) because the repo does not define the numbers; animated properties are brush, colour, opacity only (no layout/translate). Drawer and surface travel stay under existing `MotionPlan`.
- `One_template_per_control_family`: hash of Normal/PointerOver/Pressed/Disabled setter blocks per `TargetType`; duplicates fail (G6).

### 3.4 `DesignLiteralGuardTests` (P1, V0 then V10)

- `No_xaml_view_or_style_carries_a_literal_visual_value`: recursive over `src/Noto.Windows/**/*.xaml` and `src/Noto.UI/**/*.xaml`; properties `FontSize, FontWeight, FontFamily, Margin, Padding, Width, Height, MinWidth, MaxWidth, CornerRadius, StrokeThickness, Opacity, Offset, Translation, BlurRadius, Duration`; a `{` value must be `StaticResource`/`ThemeResource`/`Binding`/`x:Bind`. Allow-list `DesignLiteralAllowList.txt`, lines `file:line  reason  slice`.
- `No_cs_view_code_carries_a_literal_visual_value`: `src/Noto.Windows/*.cs` for `Color.FromArgb`, `new SolidColorBrush(`, `Colors.`, non-zero `new Thickness(`, `FontSize =`, `Min/Max Width/Height =`, `new CornerRadius(`, `\uE...` glyphs.
- `The_allow_list_only_shrinks_and_every_line_names_its_slice`; V10 asserts `Empty`.

### 3.5 `DesignReuseGuardTests` and elevation

- `Every_button_in_a_view_names_a_role_style` (no bare `<Button>`/`<ToggleButton>`; styles from the role set owned by the controls domain: Primary, Secondary, Subtle, Destructive, Icon, HeaderToggle and Settings wrappers).
- `Every_TextBlock_in_a_view_names_a_type_style` (audit S13), except inside a templated component that sets one.
- `No_setter_block_is_duplicated_across_styles` (>= 5 identical setters in two styles must be `BasedOn`).
- `Every_style_is_used_or_in_the_gallery`.
- `Every_element_with_Translation_Z_has_a_Shadow_and_high_contrast_removes_it`; `Elevation_values_come_from_tokens`.

### 3.6 `WindowChromeGuardTests`

- Every `Window` subclass in `src/Noto.Windows` **and** `src/Noto.Platform.Windows` with a system caption calls `WindowChrome.Apply` (scan-derived). Explicit exemption: `MainWindow` (see-through, no caption), with a reason string; any new window must either call `Apply` or be added to the exemptions with a reason.
- `Apply` sets `DWMWA_USE_IMMERSIVE_DARK_MODE`, `DWMWA_CAPTION_COLOR`, `DWMWA_BORDER_COLOR`, `DWMWA_TEXT_COLOR` from one token source (the widened record); in HC all three colour attributes receive `DWMWA_COLOR_DEFAULT` and dark 0 (pure value-table test, no HWND; `Apply` already takes `highContrast`).
- Call sites: before `Activate()`, in theme apply, `ActualThemeChanged`, `Loaded`, and `ColorValuesChanged` (App.xaml.cs:1171 must reach Settings).
- Dark/light from the resolved `ElementTheme`, never `SystemIsDark()`.
- `DrawerEdge` `Canvas.ZIndex` > every other child's (from c87dff2); brush is the `DrawerEdge` token (V1).

### 3.7 `GalleryCoverageGuardTests`

Every `x:Key` Style and every component in `Components/` appears in the gallery manifest per declared state in {Light, Dark, HC-sim}; ids `Gallery.<Style>.<State>.<Theme>`; the run-time manifest lists the same ids (checked in the harness, 4.3).

### 3.8 `DesignScorecardGuardTests`

Parses `design-score.md`: weights sum to 100; scores 0-10 in 0.1 steps; stated total = weighted sum; category >= 8 has `Evidence:` (guard, harness case or measured table) and `Run:` date; >= 9.7 also lists measured values; an owner-only item without `Owner: signed <date>` caps that category at 9.0 in the arithmetic.

---

## 4. Gallery and measurement harness (no user desktop)

### 4.1 Shape
`tools/Noto.Gallery`: separate unpackaged WinUI 3 exe (`net9.0-windows`, references `Noto.UI`), in `Noto.sln` and CI Release, outside the Velopack pack input (`PackagingGuardTests`), unreachable from `Noto.exe`. One window, columns **Light | Dark | HC-sim**; each column a `Border` with its own `RequestedTheme` (Light, Dark). Cells carry `AutomationId="Gallery.<Style>.<State>.<Theme>"`. States forced by `VisualStateManager.GoToState(control, "PointerOver"|"Pressed"|"Disabled"|"Focused", false)`; Disabled via `IsEnabled=false`.

**HC-sim (V0 spike):** `ElementTheme` has no HighContrast value, so the third column cannot use `RequestedTheme`. Spike: merge the `HighContrast` theme dictionary's entries as the panel's own `Resources` over a fixed `SystemColor*` palette so `ThemeResource` resolves there. Unverified; fallback is the owner's by-hand pass plus the HC cap in 5.4. The static HC pairing guard (3.1a) does not depend on the spike. The harness never toggles real HC.

Pages: Colours, Type, Buttons, Fields/toggles, Rows, Menu/Confirm/Toast/Empty, Icons, Elevation, Chrome strip; each slice adds its own.

### 4.2 `tools/validation/Invoke-Gallery.ps1 -GalleryExe <exe> [-Page] [-Out]`
Harness rules: shell-launched, own temp virtual desktop, isolated `%TEMP%\noto-validation\<run>`, preflight first, stops what it started. Per page and theme: wait `Gallery.Ready`; `Capture-Window` (PrintWindow `PW_RENDERFULLCONTENT`); read `manifest.json` (id -> rect at 100% DPI, token key claimed); run `helpers/measure-gallery.ps1`. pwsh is .NET 8: only PNG (System.Drawing) and JSON; no Noto assembly loaded.

### 4.3 What the measurer checks

| Measurement | Method | Pass |
| ----------- | ------ | ---- |
| Drawn = specified | sample fill, border, ink vs token computed colour | within 3 levels/channel (4 with alpha) |
| Pixel contrast | ink vs fill, border vs surround, ring vs fill | within +-0.15 of the matrix and above row minimum |
| State step | rest, hover, pressed fills | adjacent >= 1.08; disabled border = rest border |
| Ring complete | ring pixels per side | each side >= thickness, not clipped |
| Size and radius | manifest heights; corner probe | 32/28 DIP at 100%; radius +-1 px |
| Shadow | luminance 8 px vs 24 px outside Floating (Light) | 8 px >= 4% darker (needs spike 2) |
| Manifest vs source | ids | equal sets |
| Cell present | blank/missing | 0 |

Real-surface measurements reuse `Invoke-Visual.ps1`/`Invoke-Settings.ps1` and UIA; motion probe reuses `Invoke-Motion.ps1`.

### 4.4 Owner-only
Real High Contrast on four stock themes; Narrator (harness INVALID); 225% text scale; Windows 10 appearance. Each needs "Owner: signed <date>" or the category stays capped.

---

## 5. Scoring rubric

### 5.1 Weights and rules

| # | Category | Weight |
| - | -------- | ------ |
| 1 | Title bar and chrome | 10 |
| 2 | Colour and contrast | 12 |
| 3 | Type hierarchy | 10 |
| 4 | Controls and states | 14 |
| 5 | Focus and keyboard | 10 |
| 6 | Motion | 8 |
| 7 | Elevation and depth | 8 |
| 8 | Consistency and reuse | 12 |
| 9 | Theme parity incl. High Contrast | 8 |
| 10 | Accessibility | 8 |
|   | Total | 100 |

Overall = sum(weight x score) / 100.

- **9.7 gate:** overall >= 9.7 AND every category >= 9.0 AND every 9.7-category lists measured values AND `Debt` and allow-list empty.
- A criterion with no artifact scores as unmet; a category takes the lowest score of any criterion at that level.
- Owner-only items cap their category at 9.0 until signed.
- Any open blocker caps overall at 7.0.
- Reachability (recomputed): Parity and Accessibility at 9.0, others 10 -> 9.84; others at 9.7 -> 9.59. Owner pass plus several categories at 9.8+ are needed.

### 5.2 Criteria per category (5 / 8 / 9.7)

**1. Chrome (10)** 5: caption bg themed, text/border Windows defaults, header label, edge broken somewhere. 8: bg, text, border from tokens in Light/Dark, HC to Windows; before first paint and on live change; `Apply` the only route; edge continuous; one header pattern. 9.7: 8 + caption text >= 4.5; 0/10 launches non-token in first capture; theme switch while open/hidden matches by next frame; edge token with its own row; surface title everywhere; Windows 10 degrades without error. Measured: caption pixels, ink contrast, border pixel, 10-launch sampling, edge >= 99.0% on 6 surfaces, `WindowChromeGuardTests`.

**2. Colour (12)** 5 (today): borders 1.2-1.4, Light disabled 2.5, Dark hover = rest, no accent fill/status. 8: text rows 4.5; control boundaries 3.0; disabled >= 3.0; state steps >= 1.08; secondary text >= 4.5 on state fills; <= 3 Debt rows each with slice. 9.7: Debt empty; >= 60 matrix rows; surface ladder; `TextOnAccent` by construction; status 4.5 everywhere; keys themeable or declared not; 12 pixel pairs within +-0.15. Measured: `DesignContrastGuardTests`, `measure-gallery.ps1`.

**3. Type (10)** 5: scalars, label/description differ by size only. 8: composed styles, all TextBlocks styled, ramp >= 1.14 or weight change, no literals. 9.7: 8 + label/description/caption distinct on two axes measured; Settings title separate from drawer's; Windows 10 fallback fonts verified (P4 spike); no clipping. Measured: UIA size, ink, guard, specimen.

**4. Controls (14)** 5: one button role, Dark hover = rest, stock fields. 8: 5 roles + icon + toggle + field + combo + checkbox + segmented, six states from tokens, heights 32/28, radii from scale, destructive distinct without colour. 9.7: 8 + 0 missing gallery cells; pixel steps match ladder; disabled keeps shape; targets >= 32 DIP (24 min, WCAG 2.5.8); one template per family; destructive/primary identical in menus, sheets, Settings.

**5. Focus (10)** 5: ring on buttons only. 8: one ring definition on every focusable; full-perimeter field focus; selection/caret tokenised; Tab order guard; no focus loss on surface change. 9.7: 8 + ring >= 3.0 on pixels; complete on 4 sides; caret 3.0, selected text 4.5; Tab walk of every Settings page; confirm sheet focuses Cancel for destructive, Escape cancels.

**6. Motion (8)** 5: drawer motion only. 8: 83 ms fades, 167 ms pill from tokens, colour/opacity only, nothing > 250 ms, reduced-motion path tested. 9.7: 8 + >= 8/10 hovers show intermediate colour (effects on, read only); no layout motion in state animation; toast/menu share easing; nothing animates after hide.

**7. Elevation (8)** 5: flat, 1px border at 1.2-1.4. 8: Raised/Floating/Overlay tokens (step, stroke, shadow) on menus, flyouts, dialog, toast, drawer per D10; HC removes shadow, keeps stroke. 9.7: 8 + shadow falloff measured, Dark step >= 1.05 or stroke >= 1.3, z-order consistent, one recipe.

**8. Consistency (12)** 5: XAML token discipline, C# unscanned, 64 hand-written setting rows. 8: recursive guard + C# scan with short allow-list; role styles; no duplicated templates; icon registry; one SettingRow/header/dialog/menu helper. 9.7: allow-list empty; every style used or in gallery; no >= 5-setter duplicate; single components everywhere; ADR-011 and plan Built.

**9. Theme parity (8)** 5: key parity and HC maps guarded; HC never rendered. 8: new keys in 3 dictionaries; HC pairings; HC-sim column (if spike passed) with every pair >= 3.0; keys themeable or declared; alias blocks agree. 9.7: 8 + real HC signed by owner; Light/Dark structural mirrors; live Light->Dark->HC switch shows no stale brush.

**10. Accessibility (8)** 5: names guarded; text contrast rows. 8: every interactive named; correct UIA type/state; targets >= 24; contrast rows; focus order; reduced motion. 9.7: 8 + Narrator pass signed; toast/confirm sheet live-region/dialog semantics; recorder and segmented states exposed; 225% check signed; primary targets >= 32.

### 5.3 Baseline (estimate; V0 replaces with measured)
Chrome 5.5, Colour 5.5, Type 5.0, Controls 4.5, Focus 6.0, Motion 4.0, Elevation 2.0, Consistency 6.5, Parity 7.0, A11y 7.0 -> overall **5.3** (recomputed 532/100).

### 5.4 Planned score by slice
V1 ~6.0, V2 ~6.9, V3 ~7.6, V4 ~8.0, V5 ~8.4, V6 ~8.5, V7 ~9.0, V8 ~9.3, V9 ~9.5, V10 ~9.6, V11 ~9.7+ only with owner HC and Narrator sign-offs and every category >= 9.0. If the HC-sim spike fails, Parity stays 8.0 until real HC is signed (about -0.08 overall).

---

## 6. Deliberately NOT done, and why
- No split of `Colors.xaml` into a shared alias file (ADR-023 and `ThemeColors` read the dictionaries; risk of the "Light drop-down drawn Dark" bug); drift guarded by `Control_alias_blocks_agree_between_light_and_dark`.
- No generated `Colors.xaml` (extra build step, second source of truth).
- No accent picker, theme-file format changes, tags, command palette (#368, #282, #227). No tightening of `ThemePalette.Measure` that could invalidate shipped theme files.
- No Mica/acrylic (drawer see-through, Settings solid).
- No colour-only danger; nav icons monochrome by default (D11).
- No harness toggling of HC, animation effects, text scale or theme.
- No product behaviour in design slices.
- No Windows 10 pixel guarantees for DWM caption attributes.
- No second gallery framework.
- No test pins hex values.
- No `RenderTargetBitmap` capture (omits composition shadows).

## 7. Unverified until built
1. HC-sim via panel-level resource override (V0 spike).
2. PrintWindow captures `ThemeShadow` on the isolated desktop (V0 spike, V8 proves).
3. Stock accent swatch fixture (needs a real `UISettings` dump).
4. Stock HC palette fixtures (owner, V11).
5. `BrushTransition`/`VisualTransition` honour Windows animation-effects; spec avoids depending on it.
6. `DrawerEdge` thresholds E1 are house numbers to tune in V1.
7. `ThemeColor.Blend` existence and `DesignSystemSource` extraction feasibility (helpers' current visibility) must be confirmed at V0 start.

## 8. Assumptions crossing domain boundaries (for reconciliation)
- Colour domain supplies final key names for: TextOnAccent, AccentFill/Hover/Pressed, Floating/Overlay/Dialog surfaces, status text, elevation stroke, DrawerEdge, caption text/border. Guards reference them by name and fail loudly if absent.
- Controls domain owns the role style names (3.5) and whether N1 is met by stroke or fill step.
- Type domain owns `Type.xaml` style names; 3.5 TextBlock guard follows them.
- Shape/elevation domains own radius scale and shadow recipe; 3.5 elevation guards assume Translation + ThemeShadow.
- Motion tokens are name-valued (`Tokens.xaml:218`); any motion domain addition must follow the same pattern or extend the whitelist in 3.3.
- G-ids G13-G20 may collide with other domains' additions; reconcile at merge.
