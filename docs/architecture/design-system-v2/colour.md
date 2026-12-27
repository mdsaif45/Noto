# Colour and state layers: spec (critic-corrected)

Scope: `src/Noto.UI/Themes/Colors.xaml` (Light, Dark, HighContrast), the native-control alias block, the ThemePalette derivation in Noto.Core, ThemeColors targets, ADR-023 and ADR-011 text, guards. Closes BTN-3, BTN-4, BTN-6, BTN-8, DS-04, DS-10, S12, M2 (edge colour), BTN-1/BTN-M1 and BTN-M3 as side effects. DS-03 is closed for fields and combos; for text-labelled buttons it is accepted (D-C). Boundaries: shadow, margin, radius of the drawer belong to the shape/elevation domain; control geometry and templates belong to the controls domain; title bar and `DrawerEdge` placement to the components domain; type tokens (`FontWeightEmphasis`) to the type domain.

All ratios: WCAG 2.x relative luminance, sRGB, straight alpha composite; re-verified by the critic with node.

## Cross-domain assumptions (state in the merged plan)

- Colour needs from other domains: `BorderThicknessFocus`, `BorderThicknessSubtle`, `RadiusMedium`, `FontWeightEmphasis` (all exist in Tokens.xaml). A motion duration token does NOT exist (`MotionStateDuration`, `BrushTransition`: no hits in src/docs/tests); the controls or shape domain must add it. This spec only says state colours are plain brush swaps and does not depend on the token.
- Controls domain owns the TextBox, Button, ComboBox templates; this spec only fixes which colour keys they use (section 2) and gives the FieldFocus skeleton because a colour key forces it.
- Components domain owns title bar mapping and `DrawerEdge` z-order (EDGE-1/2); this spec owns only `BorderEdgeBrush`.
- Destructive button glyph and `FontWeightEmphasis` cue: controls domain.

## 0. Decisions (the owner must confirm D-A)

| # | Decision | Why |
|---|---|---|
| D-A | Noto's own blue is the default accent in Light and Dark. Windows accent becomes an opt-in setting (phase 4 = #368). Supersedes the ADR-011 2026-10-19 amendment and ui-foundation-plan.md lines 195-199 ("Accent stays the Windows accent"); both texts are edited in the same PR. | A grey Windows accent makes a toggle that is on read grey (S12, BTN-8). A fixed accent is measurable. ADR-023 `accent` still wins when a theme sets it. |
| D-B | Hover, pressed, disabled are ladders chosen by the surface the control sits on (section 2). | Dark rest equals hover today (`SurfaceInput`, `SurfaceCard`, `InteractionHover` all #2D2D2D). |
| D-C | Fields (TextBox, ComboBox) are outlined at 3:1 (`BorderControl`). Text-labelled buttons keep the subtle outline and are filled. | WCAG 1.4.11: a labelled button needs no 3:1 boundary. Accepted gap: a Light secondary button on a card is #FFFFFF on #FFFFFF with a 1.32:1 outline. |
| D-D | Two-tone keyboard focus ring stays neutral and fixed (ADR-023 section 3). Accent appears as the focused text field's 2px border. | Ring must be visible on an accent-filled button: 3.67 Light, 4.51 Dark. |
| D-E | `SurfaceFloating` equals the card value (own key for menus, toasts, sheet, drop-downs; gives HC a home). No `SurfaceOverlay` or `SurfaceDialog`. | Rule 4. Dark floating lighter than #2E2E2E drops AccentFill under 3:1 (2.93 at #303030). |

## 1. New and changed keys

Each key is a `Color` and a `SolidColorBrush` in all three dictionaries of `Colors.xaml`. Light and Dark brushes carry a literal equal to the Color entry (guard `A_light_or_dark_brush_carries_its_colour_as_a_literal_equal_to_its_colour_entry`, DesignSystemGuardTests.cs:417). HC has no literal colour; the Color is a `StaticResource` to a system colour and the brush a `ThemeResource` of it.

### 1.1 Surface ladder

| Key | Light | Dark | High Contrast | Replaces |
|---|---|---|---|---|
| SurfaceControl | #FFFFFF | #373737 | SystemColorWindowColor | `SurfaceInput` as button/combo fill |
| SurfaceControlHover | #F1F1F1 | #424242 | SystemColorHighlightColor | `InteractionHover` on a control |
| SurfaceControlPressed | #E6E6E6 | #4C4C4C | SystemColorHighlightColor | `InteractionPressed` on a control |
| SurfaceControlDisabled | #F9F9F9 | #272727 | SystemColorWindowColor | `SurfaceSidebar` as disabled fill |
| SurfaceFloating | #FFFFFF | #2D2D2D | SystemColorWindowColor | new |
| SurfaceInput | unchanged | unchanged | unchanged | field well |

Steps (computed): Dark control vs card 1.16, vs sidebar 1.37; hover step 1.18, pressed step 1.17; Light rest to hover 1.13, hover to pressed 1.10. Disabled vs rest: Light 1.05, Dark 1.25 (so in Light the cue is text and glyph, not fill).

### 1.2 Text ladder (changed or added)

| Key | Light | Dark | HC | Note |
|---|---|---|---|---|
| TextDisabled | #8A8A8A (was #9A9A9A) | #7C7C7C (was #767676) | GrayText | 3.11 sidebar, 3.45 card, 3.28 on ctrlDisabled (Light); 3.90, 3.30, 3.58 (Dark). Exempt from 4.5; ADR-023 floor stays 2:1. |
| TextOnAccent | #FFFFFF | #FFFFFF | HighlightText | |
| TextOnAccentHover | #FFFFFF | #FFFFFF | Highlight | HC inverted hover on AccentFillHover (HighlightText) |
| TextOnDanger | #FFFFFF | #FFFFFF | Window | |
| TextOnDangerHover | #FFFFFF | #FFFFFF | HighlightText | |
| TextSelection | #590F6CBD | #592D6EF5 | SystemColorHighlightColor | accent 35% alpha |

Not added: TextTertiary, TextPlaceholder (placeholder = `TextSecondary`, 6.48 Light / 5.79 Dark on the well).

### 1.3 Border ladder

| Key | Light | Dark | HC | Role | Replaces |
|---|---|---|---|---|---|
| BorderSubtle | #E0E0E0 | #424242 (was #383838) | WindowText | dividers, card edges, button outline, disabled outline. Decoration. Dark on sidebar/card 1.62/1.37 (was 1.39/1.17). | |
| BorderControl | #8A8A8A | #828282 | WindowText | TextBox, ComboBox, checkbox, segmented outline. 3:1 | `TextControlBorderBrush`, `ComboBoxBorderBrush` |
| BorderStrong | #5E5E5E | #A8A8A8 | SystemColorHighlightColor | outlined control under pointer or pressed. Equals TextSecondary by value in Light/Dark. HC change: today `TextControlBorderBrushPointerOver` is BorderFocus (WindowText, Colors.xaml:513); it becomes Highlight. | `*BorderBrushPointerOver`, `ComboBoxBorderBrushPressed` |
| BorderElevated | #DADADA | #4D4D4D | WindowText | floating hairline. 1.40 / 1.63 on floating. | `ComboBoxDropDownBorderBrush` |
| BorderEdge | #A5A5A5 | #575757 | WindowText | drawer edge. 2.22/2.36 (Light sidebar/window), 2.25/2.36 (Dark). Measured only against Noto's own surfaces; the desktop side is a harness frame check on a light and a dark wallpaper. | `BorderSubtle` on `DrawerEdge` (1.19 / 1.39) |
| BorderFocus, BorderFocusInner | unchanged | | | two-tone ring, fixed | |

`MainWindow.xaml:838-842` `DrawerEdge`: `BorderBrush="{ThemeResource BorderEdgeBrush}"`.

### 1.4 Accent family

| Key | Light | Dark | HC | Use |
|---|---|---|---|---|
| AccentFill | #0F6CBD | #2D6EF5 | SystemColorHighlightColor | fill behind TextOnAccent |
| AccentFillHover | #0E63AE | #2965E1 | SystemColorHighlightTextColor | 8% toward black (verified) |
| AccentFillPressed | #0D5B9F | #265CCE | SystemColorHighlightTextColor | 16% toward black (verified) |
| AccentForeground | #0F6CBD | #60A5FA | SystemColorHotlightColor | accent ink on a neutral surface |
| SelectionIndicator | #0F6CBD | #60A5FA | SystemColorHighlightTextColor | pill and checked glyph on a selected fill (HC keeps today's value, Colors.xaml:490) |

`SelectionIndicatorBrush` loses its `ThemeResource SystemAccentColor*` (Colors.xaml:129, 311) and becomes a literal. Dark AccentFill sits on the edge: white 4.51, card 3.06. If Core rounds differently, nudge green by 1 and re-run; never loosen the guard.

Danger (fixed, not themeable): DangerFill #C42B1C / #D13438 / WindowText; Hover #B4281A / #C03034 / Highlight; Pressed #A52418 / #B02C2F / Highlight. HC danger is not colour alone (controls domain: `FontWeightEmphasis` plus leading glyph).

### 1.5 Interaction additions

InteractionSelectedHover #D9D9D9 / #404040 / Highlight; InteractionSelectedPressed #D5D5D5 / #484848 / Highlight. Icon toggles only; rows keep `InteractionSelected` (a Dark row above #3D3D3D takes TextSecondary under 4.5: 4.36 at #404040).

## 2. State-layer ladder

Pick by surface. Transparent-at-rest on window/sidebar: Interaction. On card, field, floating or filled control: SurfaceControl.

| Element | Rest | Hover | Pressed | Selected/on | Disabled | Focus |
|---|---|---|---|---|---|---|
| Row, nav row | transparent | InteractionHover | InteractionPressed | InteractionSelected + pill | TextDisabled | two-tone ring |
| Note card | SurfaceCard | SurfaceCardHover | InteractionPressed | SurfaceCardSelected + accent edge | n/a | ring |
| Secondary button, combo face | SurfaceControl, BorderSubtle (button) / BorderControl (combo) | SurfaceControlHover (+ BorderStrong on combo) | SurfaceControlPressed | n/a | SurfaceControlDisabled, border unchanged, TextDisabled | ring |
| Subtle/icon button on sidebar | transparent | InteractionHover | InteractionPressed | InteractionSelected + SelectionIndicator | glyph TextDisabled, no border | ring |
| Subtle/icon button on raised surface | transparent | SurfaceControlHover | SurfaceControlPressed | InteractionSelected | glyph TextDisabled | ring |
| Icon toggle, checked | InteractionSelected | InteractionSelectedHover | InteractionSelectedPressed | | glyph TextDisabled | ring |
| Primary | AccentFill / TextOnAccent | AccentFillHover / TextOnAccentHover | AccentFillPressed / TextOnAccentHover | n/a | SurfaceControlDisabled, TextDisabled | ring |
| Destructive | DangerFill / TextOnDanger | DangerFillHover / TextOnDangerHover | DangerFillPressed / TextOnDangerHover | n/a | as primary | ring |
| Text field | SurfaceInput, BorderControl | BorderStrong | n/a | n/a | SurfaceControlDisabled, BorderSubtle | 2px AccentForeground overlay (no ring) |
| Menu / drop-down item | transparent | SurfaceControlHover | SurfaceControlPressed | InteractionSelected | TextDisabled | ring |
| Switch | off: SurfaceInput, outline TextSecondary | outline TextPrimary | | on: AccentFill, knob TextOnAccent | track TextDisabled, knob SurfaceControlDisabled | ring |

Disabled buttons set no `BorderBrush` (BTN-1, BTN-M1). Text on any Highlight-in-HC fill is `InteractionTextBrush` (see 4: combo foreground aliases). Motion: colours are brush swaps; duration comes from a motion token the controls/shape domain must add (none exists today).

## 3. Focus, selection, caret

- Ring unchanged. Measured on AccentFill: 3.67 Light (E4000000 composited), 4.51 Dark. On control/ctrlP/floating: 17.40/13.94/17.40 Light, 11.90/8.59/13.20 Dark.
- Field focus: overlay `FieldFocus` (2px `BorderThicknessFocus`, `AccentForegroundBrush`, Opacity 0), Opacity 1 in both `Focused` and `PointerFocused`. AccentForeground on SurfaceInput 5.38 / 5.42; HC Hotlight on Window.
- Selection fill `TextSelection`, solid since phase 8 of the redesign (ADR-011, 2026-12-27): white on it 4.51 Light, 4.58 Dark, as the editor draws it. The figures here for a 35 % fill were never what was drawn. Inactive selection `InteractionSelected`.
- Caret: `CaretBrush="{ThemeResource TextPrimaryBrush}"` setter; no token.

The FieldFocus skeleton of the original spec stands (Root Grid, Field Border with BorderControlBrush, FieldFocus overlay, PointerOver -> BorderStrongBrush, Disabled -> SurfaceControlDisabledBrush + BorderSubtleBrush, Focused/PointerFocused -> FieldFocus.Opacity 1).

## 4. Colors.xaml layout and aliases

Order inside each dictionary after the Interaction block: Surface control and floating, Border ladder, Accent family, Danger, Text on fill and selection. Colours before brushes. All aliases name a BRUSH (ADR-023 rule 6) except where WinUI animates a Colour (see guard `Every_key_a_native_template_animates_as_a_colour...`).

Alias changes (Light and Dark; HC notes below):

| Key | Now | New |
|---|---|---|
| TextControlBackgroundDisabled | SurfaceSidebarBrush | SurfaceControlDisabledBrush |
| TextControlBorderBrush | BorderSubtleBrush | BorderControlBrush |
| TextControlBorderBrushPointerOver | TextSecondaryBrush | BorderStrongBrush |
| TextControlBorderBrushFocused | (none) | AccentForegroundBrush, ONLY if a native TextBox-derived control (AutoSuggestBox, PasswordBox, NumberBox) is used; else omit |
| TextControlSelectionHighlightColor | WinUI default | check type in WinUI's dictionary (same package read `WinUiColourAnimatedKeys` uses): Brush -> TextSelectionBrush; Color -> TextSelectionColor and extend the rule-6 exception list |
| ComboBoxBackground / PointerOver / Pressed / Disabled | SurfaceInput / InteractionHover / InteractionPressed / SurfaceSidebar | SurfaceControl / SurfaceControlHover / SurfaceControlPressed / SurfaceControlDisabled |
| ComboBoxForegroundPointerOver, ComboBoxForegroundPressed (NEW, all three) | none | InteractionTextBrush (TextPrimary in Light/Dark, HighlightText in HC) |
| ComboBoxDropDownGlyphForegroundPointerOver / Pressed (NEW) | none | InteractionTextBrush |
| ComboBoxBorderBrush / PointerOver / Pressed / Disabled | BorderSubtle / TextSecondary / TextSecondary / BorderSubtle | BorderControl / BorderStrong / BorderStrong / BorderSubtle |
| ComboBoxDropDownBackground, ...BorderBrush | SurfaceInput, BorderSubtle | SurfaceFloating, BorderElevated |
| ComboBoxItemBackgroundPointerOver / Pressed | InteractionHover / InteractionPressed | SurfaceControlHover / SurfaceControlPressed |
| ToggleSwitchFillOn / PointerOver / Pressed | SelectionIndicator, accent at 0.9, 0.8 | AccentFillBrush, AccentFillHoverBrush, AccentFillPressedBrush |
| ToggleSwitchFillOnDisabled, StrokeOn, StrokeOnPointerOver, StrokeOnPressed, StrokeOnDisabled (NEW) | WinUI | TextDisabledBrush, AccentFillBrush, AccentFillHoverBrush, AccentFillPressedBrush, TextDisabledBrush |
| ToggleSwitchKnobFillOn, PointerOver, Pressed, Disabled (NEW) | WinUI | TextOnAccentBrush x3, SurfaceControlDisabledBrush |

HC, explicit per key (a switch track is a shape, not a text fill, so no inversion): FillOn, FillOnPointerOver, FillOnPressed = Highlight (replaces today's ButtonFace on hover/pressed, Colors.xaml:564-565); StrokeOn* = Highlight; KnobFillOn* = HighlightText; FillOnDisabled, StrokeOnDisabled = GrayText; KnobFillOnDisabled = Window. HC combo hover/pressed background = Highlight with the new foreground aliases = HighlightText.

If WinUI animates any new `...On...` key as a `ColorKeyFrame`, it must be a Color alias and the six-key exception list in `The_quote_and_task_mark_tokens...` grows. `restyled` in that guard grows by the 12 new keys.

Title bar (components domain consumes; no new key): caption background `SurfaceSidebar`, foreground `TextPrimary`, inactive `TextDisabled`, button hover `InteractionHover`, pressed `InteractionPressed`, close hover `DangerFill`/`TextOnDanger`, close pressed `DangerFillPressed`. Read from resolved brush `.Color` in `ApplyTheme`. HC: set nothing (`DWMWA_COLOR_DEFAULT`).

## 5. Accent policy (order of precedence)

1. Installed theme sets `accent`: that colour (fill and ink), measured.
2. Appearance > Accent = Windows (phase 4 = #368): UISettings accent, measured; too light or dark -> Noto blue plus one notice. Light uses `SystemAccentColorDark1`, Dark `Light2`.
3. Noto blue.
4. High Contrast: system colours only.

On-accent text is derived: white or black, whichever has more contrast; the maximum is at least 4.58:1 for every colour (sqrt 21).

## 6. ADR-023 and Noto.Core

No new theme property; `ThemeFile.ColourKeys`, the schema and the parser are untouched.

### 6.1 ThemePalette (`Keys` already holds derived keys, ThemePalette.cs:36)

New derived keys, fill in `Resolve`: selectedHover, selectedPressed, control, controlHover, controlPressed, controlDisabled, borderControl, borderElevated, edge, accentFill, accentHover, accentPressed, onAccent, selection (derivations as in the original: selectedHover bg toward text 12%/15%; selectedPressed 14%/19%; control = card (lighter) or card toward text 5% (darker); controlHover +6%; controlPressed +11%; controlDisabled bg toward card 50%; borderControl least mix reaching 3.05:1 against card, background, control; borderElevated card toward text 16%; edge least mix reaching 2.2:1 on background; accentFill = accent when set; accentHover 8% / accentPressed 16% toward the colour opposite onAccent; onAccent white/black by contrast, white on tie; selection accentFill at alpha 0.35).

REQUIRED ADDITION: extend `DependsOn` (ThemePalette.cs ~148): neutral derived keys -> text, background, card; accentFill, accentHover, accentPressed, onAccent, selection -> accent. Without it a failing derived pair drops the wrong (or no) property.

`Table()` additions: text 4.5 on control, controlHover, controlPressed; textSecondary on control; danger on control; onAccent on accentFill, accentHover, accentPressed; text on selection over card. Non-text 3: accent on card; accentFill on card and background; borderControl on card, background, control. Focus 3 on accentFill, control, controlPressed. Edge 2 on background. Disabled 2: textDisabled on controlDisabled.

`Notos_own_light_and_dark_pass_the_full_theme_readability_table` (DesignSystemGuardTests.cs:401-414): `accent: true`; update its comment. `OwnPaletteKeys` (:526) maps `accent` to AccentForegroundColor and gains the 14 keys.

### 6.2 ThemeColors `BrushTargets` (ThemeColors.cs:58-70)

```
("accent",     [AccentForegroundBrush, SelectionIndicatorBrush])   // was SelectionIndicator + ToggleSwitchFillOnPointerOver/Pressed
("accentFill", [AccentFillBrush])        // OWN palette key, read from its own brush; Resolve sets it = accent when the theme sets accent
(AccentHover,  [AccentFillHoverBrush]); (AccentPressed, [AccentFillPressedBrush])
("onAccent",   [TextOnAccentBrush, TextOnAccentHoverBrush]); (Selection, [TextSelectionBrush])
("card",       + SurfaceFloatingBrush); ("textSecondary", + BorderStrongBrush)
(Control, ControlHover, ControlPressed, ControlDisabled -> SurfaceControl*Brush)
(SelectedHover, SelectedPressed -> InteractionSelectedHover/PressedBrush)
(BorderControl, BorderElevated, Edge -> BorderControlBrush, BorderElevatedBrush, BorderEdgeBrush)
```

`touched` (ThemeColors.cs:196) unions the neutral derived keys when background, card or text is set, and accent keys when accent is set. Never themeable by design: `DangerFill*`, `TextOnDanger*`, `BorderFocus*`, `SearchMatch*`.

### 6.3 ADR and fixtures

ADR-023 section 2 `accent` row; section 3 fixed list adds DangerFill*, TextOnDanger*; rule 3 and the amendment on measuring accent replaced; the focused-underline amendment superseded; ADR-011 "As built" and the 2026-10-19 accent amendment updated; ui-foundation-plan.md lines 195-199 amended; Borders row = Subtle, Control, Strong, Elevated, Edge, Focus. `docs/themes/example.nototheme` re-run (fix the example, not the rule). `ThemePaletteTests` Noto-own fixture updated (Dark textDisabled #7c7c7c, border #424242, accent #60a5fa; Light textDisabled #8a8a8a, accent #0f6cbd; plus 14 keys).

## 7. Contrast results (Light, Dark; computed, spot-verified)

| Pair | Light | Dark | Min |
|---|---|---|---|
| TextPrimary on window / sidebar / card | 16.67 / 15.68 / 17.40 | 15.22 / 14.55 / 12.30 | 4.5 |
| TextPrimary on ctrl / ctrlH / ctrlP | 17.40 / 15.41 / 13.94 | 10.63 / 8.98 / 7.67 | 4.5 |
| TextSecondary on sidebar / card / ctrl | 5.84 / 6.48 / 6.48 | 6.85 / 5.79 / 5.01 | 4.5 |
| TextSecondary on hover row / selected row | 5.39 / 4.96 | 5.79 / 4.93 | 4.5 |
| TextSecondary glyph on ctrlH / ctrlP | 5.74 / 5.20 | 4.23 / 3.61 | 3 |
| TextDisabled on sidebar / card / ctrlD | 3.11 / 3.45 / 3.28 | 3.90 / 3.30 / 3.58 | 2 |
| TextDanger on ctrl (Dark) | | 5.86 | 4.5 |
| TextLink on card | 6.67 | 7.39 | 4.5 |
| TextOnAccent on Fill / Hover / Pressed | 5.38 / 6.15 / 6.97 | 4.51 / 5.19 / 5.99 | 4.5 |
| TextOnDanger on Fill / Hover | 5.66 / 6.44 | 4.93 / 5.65 | 4.5 |
| TextPrimary on TextSelection over card | 10.37 | 8.61 | 4.5 |
| AccentFill on card / sidebar | 5.38 / 4.85 | 3.06 / 3.62 | 3 |
| AccentForeground on card / ctrl / selected | 5.38 / 5.38 / 4.12 | 5.42 / 4.68 / 4.61 | 3 |
| AccentForeground on selectedHover / selectedPressed | 3.81 / 3.67 | 4.08 / 3.60 | 3 |
| BorderControl on sidebar / card / ctrl | 3.11 / 3.45 / 3.45 | 4.24 / 3.58 / 3.10 | 3 |
| BorderEdge on sidebar / window | 2.22 / 2.36 | 2.25 / 2.36 | 2 (own 2.2) |
| BorderElevated on floating | 1.40 | 1.63 | decoration |
| Focus ring on AccentFill / ctrl / ctrlP | 3.67 / 17.40 / 13.94 | 4.51 / 11.90 / 8.59 | 3 |

Documented, not failing: Dark AccentFill hover/pressed under 3:1 on the card (2.65 hover); identity boundary asserted at rest, text only in transient states. HC: no values measured; the guard asserts mappings and no literals.

## 8. Guards

| Rule | Guard |
|---|---|
| Same keys in three dictionaries | `Every_theme_defines_exactly_the_same_keys` (existing) |
| Light/Dark brush literal equals Color; no Windows accent | `A_light_or_dark_brush_carries_its_colour_as_a_literal_equal_to_its_colour_entry`: empty `accent` list; plus assert that no Color attribute or ResourceKey VALUE in the Light and Dark dictionaries contains `SystemAccentColor` (attribute values, not raw text: the file header comments at Colors.xaml:57-59 name it) |
| Section 7 pairs | `Text_and_the_focus_ring_meet_WCAG_contrast_in_light_and_dark`: extend `pairs` (including InteractionText on SurfaceControlHover/Pressed, TextOnAccent*, TextOnDanger*, BorderControl, BorderEdge, AccentForeground rows); fix its comment (:71) |
| Own palette incl. accent | `Notos_own_light_and_dark_pass_the_full_theme_readability_table` (`accent: true`) |
| Derived own colours = Core derivation | new `Notos_own_derived_colours_equal_what_ThemePalette_derives_from_its_inputs` |
| State ladders visible | new `Each_state_ladder_steps_by_at_least_1_08_and_hover_differs_from_rest_in_light_and_dark` (rest/hover/pressed steps only; disabled asserted differs from hover, not by a step floor) |
| HC mapping | extend `High_contrast_pairs_every_highlight_with_highlight_text...`: one `Assert.Equal` per new key; no HC literal; in HC every alias with a Highlight background has a HighlightText foreground; HC switch knob != track |
| Templates use right ladder | amend `Hover_and_press_set_the_text_that_belongs_on_their_fill_in_every_template` (:699): fill must be one of the section 2 ladders with matching text; a Disabled state setting `BorderBrush` fails |
| Field focus | amend `Every_control_template_draws_the_two_tone_focus_ring...` for `FieldFocus` accepted only when Focused and PointerFocused both set Opacity 1 |
| Border ladder in aliases | new `Native_control_aliases_use_the_border_ladder` |
| Switch on-state | extend `Every_key_a_native_template_animates_as_a_colour...` (`restyled` +12 keys) |
| ThemeColors targets | new `ThemeColors_targets_the_accent_family_and_derived_ladders_and_never_the_fixed_pairs` (source text) |
| Drawer edge | `MotionGuardTests` ~line 95: `BorderBrush == "{ThemeResource BorderEdgeBrush}"` |
| Theme fixtures | `ThemePaletteTests`: accent-only theme yields onAccent >= 4.58 and hover/pressed text >= 4.5; background-only theme re-derives control and edge and passes; a failing controlHover pair names text, background or card |
| Destructive not colour alone | controls domain guard `Destructive_button_style_is_not_colour_alone` |
| No literals in views | `No_view_or_component_style_carries_a_literal_visual_value` (existing) |

## 9. Deliberately not done

No acrylic/Mica; no accent-coloured focus ring; no TextTertiary, TextPlaceholder, SurfaceOverlay, SurfaceDialog, Success, Warning, Info; no accent picker; no 3:1 boundary on labelled buttons (so a Light secondary button on a card is identified by label and 1.32:1 outline; DS-03 stays partly open there); no card-hover step change; no row selected-hover/pressed change; no shadow, margin or radius; no theme-file schema change; no gradients or per-control colours.

## 10. Build order and risk

1. Core keys, Resolve, DependsOn, Table, tests. 2. Colors.xaml keys, literals, TextDisabled/BorderSubtle, alias block (incl. combo foreground aliases, HC switch lines), colour guards. 3. ThemeColors targets and harness (Invoke-Visual cases 14, 21; primary-button frame in Light and Dark). 4. Templates adopt ladders (controls), DrawerEdge and title bar (components). 5. Phase 4 (#368) after D-A.

Risks: Dark AccentFill slack 0.01 and 0.06; `TextControlSelectionHighlightColor` type (brush alias on a Color key crashes at start-up 0xC0000C04); a native `...On...` key animated as a colour; Dark BorderSubtle change touches every divider (review one Dark screenshot per surface); BorderEdge adjacency to the desktop is unmeasured; values computed, not seen (gallery frame G8 is the visual check).