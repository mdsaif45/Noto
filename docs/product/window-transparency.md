# Noto — Window Transparency

**Status:** Proposed (v0.4, #293)
**Last updated:** 2026-11-30
**Parity rows:** [F11](sidenotes-parity.md#6-f--appearance--themes) (transparency), [Q13](sidenotes-parity.md) (does SideNotes have a window opacity setting)
**Related:** [ADR-007](../decisions/ADR-007-window-presentation.md) §2 and §10, [ADR-011](../decisions/ADR-011-design-system.md), [ADR-023](../decisions/ADR-023-theme-files.md) §4–§5

---

## What this document is

A design, with no code: whether Noto gets a window opacity setting, how it would be applied, and what it must not break. The feature request is #293.

## Problem

F11 asks for two things: the Open Bar is semi-transparent, and themes support alpha. Both are already decided or built:

| F11 half | Where it is met |
| -------- | --------------- |
| Edge handle translucent | The Open Bar draws at 60 % (`ShownAlpha = 0x99`, `OpenBarWindow.Draw`; #185, ADR-007 §10) |
| Alpha in themes | ADR-023 §5: kept on note tints and borders, flattened or made opaque elsewhere (built in #269) |

So F11 needs no window opacity setting. The remaining question is Q13: **should Noto let the user see through the drawer?** SideNotes has no confirmed such setting (the inventory marks it UNKNOWN); WindowTop and Noticky do, as a free feature. It would be a Noto extra, SHOULD at best, and priority p3.

The reason to write a design before the issue is that the obvious build is not as safe as ADR-007 and ADR-023 say. ADR-023 §5 states that `Opacity` on the root "fades text and background together and keeps their contrast". It keeps their *ratio of fade*, not their contrast. Section 3 shows the arithmetic.

## 1. How the window is made today

Read from `src/Noto.Windows` and `src/Noto.Platform.Windows`:

```
 Window (HWND)
   SystemBackdrop = TransparentBackdrop          MainWindow.xaml.cs:165
     DwmEnableBlurBehindWindow, empty region     WindowTransparency.Enable
       -> DWM honours per-pixel alpha everywhere
     SystemBackdrop = clear colour brush         WindowTransparency.ClearBrush
       -> the window's own fill is transparent
   WorkspaceRoot (Grid, no background, pinned Dark)
     WorkspaceContent (Grid, SurfaceSidebarBrush)  <- the drawer; ContentMotion slides it
       header, folder list / note stack / settings
 Open Bar: a separate GDI window, WS_EX_LAYERED, LWA_ALPHA 0x99
```

Consequences:

- **No Mica, acrylic or blur is used.** ADR-011 decided solid surfaces (2026-10-19) until a measured run shows Mica within the memory and CPU budgets. The window is *already* per-pixel see-through, only so the drawer can slide in over the desktop (F2).
- **Everything the user sees is opaque XAML on a transparent window.** A root `Opacity` below 1 therefore shows the desktop through every pixel of the drawer, text included.
- `WorkspaceContent`'s visual carries the slide (`Translation.X`) and its rounded clip (`ContentMotion`). The drawer's own animation never animates opacity (`fade: false`); a surface's own fade (`fade: true`) ends at 1 on that element's visual, so it composes with a root opacity by multiplication.
- Popups (menus, combo-box drops, tooltips) live in the XAML popup layer, not under `WorkspaceRoot`. Whether they fade is **not measured** (section 6).

ADR-007 §2's "XAML, not layered windows" came from research on comparable apps, not from a Noto run. It stands: `WS_EX_LAYERED` on a composition window is the documented trouble, and the Open Bar's `SetLayeredWindowAttributes` works only because that window is GDI-painted (ADR-007 §10).

## 2. Options

| # | Option | Contrast | Complexity | Fits Noto's rules | Verdict |
| - | ------ | -------- | ---------- | ----------------- | ------- |
| A | No setting | Unchanged | None | Yes; F11 already met by A3 and ADR-023 §5 | The fallback |
| B | Root `Opacity`, presets 100 / 90 / 80 / 70 | Fails AA from 85 % down (section 3) | Low | Yes (ADR-007 §2) | Rejected as drawn |
| C | Root `Opacity`, presets 100 / 95 / 90, with a little more contrast in the built-in secondary text and link | Holds every pair down to 90 % | Low, plus one token change | Yes | **Chosen** |
| D | `WS_EX_LAYERED` + `SetLayeredWindowAttributes` on the workspace | Same fade, same loss | High: fights DirectComposition (ADR-007 §2); untested here | No | Rejected |
| E | Translucent backgrounds, opaque text | Better for light text on dark only | High | No: the editor hides markup by drawing it in the surface colour through RTF, which has no alpha (ADR-023 §5), so a translucent card shows the hidden markers | Rejected |
| F | Acrylic or blur behind the drawer | Lowers variance, not the worst case (a white desktop) | High; per-frame GPU cost against ADR-011's budgets | No: replaces the see-through slide-in (F2) | Out of scope |
| G | Opaque while focused, translucent when idle | Best at the keyboard | Medium | Noto hides on losing focus unless pinned (A9), so the setting would show only while pinned | Rejected |

## 3. Evidence: what a root fade does to contrast

A pixel of the drawer shows `α·colour + (1 − α)·desktop`, per channel, in sRGB (the compositor's normal blend). For text `T` on a surface `B`, the displayed pair is `αT + (1−α)D` against `αB + (1−α)D`: the difference between them is multiplied by α, so contrast falls as α falls, and falls furthest where the desktop is close to the surface colour (a white page behind the Light theme, a black one behind Dark).

Computed with WCAG 2.2's relative luminance, on the built-in colours in `Colors.xaml` (Light card `#FFFFFF`, sidebar `#F3F3F3`, text `#1A1A1A`, secondary `#5E5E5E`, link `#0B5CAD`; Dark card `#2D2D2D`, sidebar `#202020`, text `#F2F2F2`, secondary `#A8A8A8`, link `#8CC2FF`), the **lowest ratio over desktops of grey 0, 64, 128, 192 and 255**:

| Pair (4.5:1 needed) | Theme | 100 % | 95 % | 90 % | 85 % | 80 % | 70 % |
| ------------------- | ----- | -----: | ----: | ----: | ----: | ----: | ----: |
| Text on card | Light | 17.4 | 15.2 | 13.0 | 11.0 | 9.2 | 6.4 |
| | Dark | 12.3 | 10.6 | 9.1 | 7.7 | 6.6 | 4.9 |
| Secondary on card | Light | 6.48 | 5.74 | 5.09 | 4.53 | **4.05** | **3.26** |
| | Dark | 5.79 | 5.23 | 4.67 | **4.16** | **3.70** | **2.95** |
| Secondary on sidebar | Light | 5.84 | 5.20 | 4.64 | **4.15** | **3.73** | **3.04** |
| | Dark | 6.85 | 6.25 | 5.59 | 4.95 | **4.35** | **3.38** |
| Link on card | Light | 6.67 | 6.00 | 5.39 | 4.83 | **4.34** | **3.50** |
| | Dark | 7.39 | 6.56 | 5.76 | 5.05 | **4.42** | **3.43** |
| Secondary on a note tint over the card (worst of six) | Light | 4.95 | **4.44** | **3.99** | **3.61** | | |
| | Dark | 4.83 | **4.36** | **3.92** | **3.52** | | |
| Link on a note tint over the card | Light | 5.09 | 4.64 | **4.22** | **3.84** | | |
| | Dark | 6.17 | 5.47 | 4.84 | **4.28** | | |

Bold is below 4.5:1. Non-text pairs (3:1) hold longer: the note markers on the card are 3.4:1 (Light) and 3.4:1 (Dark) at 90 %, falling to 3.1:1 at 85 %.

What this says:

1. **Primary text is safe to a long way down** (4.9:1 at 70 % in Dark). It is not the limit.
2. **Secondary text, links and tinted cards are the limit.** They have almost no margin at 100 % (secondary on a tint is 4.95 and 4.83), so the 100 / 90 / 80 / 70 ladder breaks AA by 85 %, and the tinted pair breaks it at 95 % on the extreme desktops (4.44, 4.36).
3. **The binding desktop is the extreme one** (pure white or pure black). On mid-grey, secondary on a tint at 95 % is 4.60 (Light) and 4.47 (Dark).
4. **The theme's own contrast margin decides the floor.** ADR-023 §4 measures every theme at 100 %. A theme that scrapes 4.5:1 loses AA at 99 %.

### What buys the room

Darkening the Light secondary text and lightening the Dark one gives the margin back. The smallest grey that passes every desktop above, on the card and on every tint, found by search:

| Opacity | Light secondary (now `#5E5E5E`) | Dark secondary (now `#A8A8A8`) | Light link (now `#0B5CAD`) | Dark link |
| ------- | ------------------------------- | ------------------------------ | -------------------------- | --------- |
| 95 % | `#5C5C5C` | `#ACACAC` | unchanged | unchanged |
| 90 % | `#545454` (4.57), `#505050` leaves margin (4.82) | `#B6B6B6` (4.50), `#BABABA` leaves margin (4.68) | `#0956A7` (4.54), `#0853A0` leaves margin (4.75) | unchanged |
| 80 % | `#424242` | `#D4D4D4` | not computed | not computed |

At 90 % the hierarchy narrows but survives: primary against secondary goes from 2.68:1 to 2.16:1 in Light (`#1A1A1A` against `#5E5E5E`, then `#505050`) and from 2.12:1 to 1.73:1 in Dark (`#F2F2F2` against `#A8A8A8`, then `#BABABA`). At 80 % Dark secondary would be `#D4D4D4` against primary `#F2F2F2`, 1.32:1: the two levels merge. That, not the arithmetic alone, is why the floor is 90 %.

These are search results on the built-in colours, with the caveat that anti-aliasing and ClearType (which a group opacity turns to greyscale) are not in the arithmetic. They are the starting values for the slice, confirmed by its guard test; the guard test decides.

## 4. Decision

**Option C.** Noto gets a window opacity setting with three presets and a floor of 90 %.

| Aspect | Decision |
| ------ | -------- |
| Where | Settings › Appearance › Window opacity (a combo box, like Line height) |
| Values | **100 %** (default, as today), **95 %**, **90 %**. Nothing lower |
| Stored | `appearance.window-opacity`, an integer percent; a value that is not one of the three is refused when written and reads as 100 % (the `SettingKey` pattern of `AppearanceNoteSize`) |
| Applied | `Opacity` on `WorkspaceRoot`, the one element the whole drawer sits under. Not on `WorkspaceContent`, whose visual `ContentMotion` owns. No layered window, no new backdrop, no new native call |
| When | Live, on change and on start, in the same place `ApplyNoteColorStyle` is applied |
| Default | 100 %: pixel-identical to today, so nothing is at risk for anyone who never opens the setting |
| Prerequisite | The built-in secondary-text and link colours are raised enough (section 3) that every ADR-023 §4 pair holds at 90 %. If the owner does not want built-in colours changed, the answer is **option A: no setting** |

### Interactions

| With | Rule |
| ---- | ---- |
| **Themes (ADR-023 §5)** | Unchanged. A theme still cannot make its background or card translucent; window translucency is not a theme colour. The setting multiplies on top of whatever the theme resolves to. ADR-023 §4 measures a theme at 100 %; for a custom theme (after #269) the effective opacity falls back to 100 % when any pair fails at the chosen preset, with a line in Settings saying why. That is a clamp, not a new rule for what a theme may contain |
| **Open Bar (A3)** | Not affected. It is its own window with its own alpha (60 %, opaque in high contrast). The setting does not touch it, and it does not scale with the setting |
| **High contrast** | **Never.** While Windows high contrast is on the window is drawn at 100 % whatever is stored (ADR-011: high contrast is the user's own palette, first-class). The Settings row stays, says why, and the stored value returns when high contrast ends |
| **Windows "Transparency effects" off** | Also drawn at 100 %: the user asked Windows for solid surfaces (`UISettings.AdvancedEffectsEnabled`, already read elsewhere through `UISettings`). Same live return |
| **Text legibility** | Section 3. The floor is the lowest preset at which every pair holds on the stress desktops (black, mid-grey, white). Primary text is never the limit |
| **Hover, selection, focus ring** | They fade with the card; the focus ring is a fixed two-tone pair measured at 3:1 on every state (ADR-023 §4), included in the guard test |
| **Editor** | The hidden markup is drawn in the surface colour (ADR-023, Context); under a fade it stays hidden because the surface fades with it. Checked, not assumed (acceptance criteria) |
| **Slide in and out (F2)** | Unaffected: the slide is a translation and a clip on `WorkspaceContent`; opacity is one level above |
| **Popups** | Measured in the slice. If they fade, they must pass the same ratios; if they are solid, nothing to do. See section 6 |

## 5. Acceptance criteria

The issue (#293) carries the same list. In short:

- [ ] A Window opacity row with 100 % (default), 95 % and 90 %, stored as `appearance.window-opacity`, applied live, remembered
- [ ] Root `Opacity` on `WorkspaceRoot` only; default pixel-identical to today
- [ ] Always 100 % under high contrast or with Transparency effects off, with the reason in the row
- [ ] Open Bar unchanged
- [ ] Every ADR-023 §4 pair holds at every offered preset, built-in Light and Dark, over black, mid-grey and white, tints and hover included; one Core function, one guard test; built-in secondary and link colours raised as needed; presets cut to what passes, or no setting if none
- [ ] Menus, combo-box drops, tooltips and dialogs measured at 90 %
- [ ] Custom theme with a failing pair: 100 % with a reason (after #269)
- [ ] The editor shows no hidden markup; caret and selection stay visible
- [ ] `Invoke-Performance` at 90 % within budget, or the finding recorded
- [ ] Harness cases below pass; parity table, ADR-007 §2 and ADR-023 §5 updated

## 6. Test plan

### Unit tests (CI, no desktop)

| Test | What it pins |
| ---- | ------------ |
| `WindowOpacity` values | Exactly 100, 95, 90; anything else refused and reads as 100 |
| Fade arithmetic | `αC + (1−α)D` per channel, against hand-computed values; α = 1 is the identity |
| Contrast at preset | For the built-in Light and Dark, every ADR-023 §4 pair at each preset over desktops 0, 128 and 255 (and 64, 192): text 4.5, non-text 3, secondary on every tint over the card and card hover. The pairs are the single table in Core (#269); until it lands, the guard test's subset |
| Floor is honest | A pair deliberately failing at 90 % removes 90 % from the list the code offers |
| Forced solid | High contrast on, or Transparency effects off, gives 100 % for any stored value |
| Guard | No `WS_EX_LAYERED` or `SetLayeredWindowAttributes` is applied to the workspace window |
| Dictionaries | The raised secondary and link colours are the same in `Colors.xaml` and in the guard test |

### Harness cases (the runtime run; not run by this design)

Add one case to `Invoke-Settings` (or a new `Invoke-Transparency`) using the harness's existing pixel sampling (`CopyFromScreen`, as `Invoke-Visual` does). To control the "desktop", the harness opens its own borderless window, solid **black**, then **white**, then **mid-grey** (128), behind the drawer's rectangle, with Noto docked over it. Each check samples **inside the drawer, away from text**, and compares to `round(α·surface + (1−α)·desktop)` per channel, tolerance ±3.

| # | Check | Sample | Expected |
| - | ----- | ------ | -------- |
| 1 | Default is solid | Empty sidebar surface, 100 %, over black and over white | Exactly the surface colour, as today |
| 2 | Each preset, Light and Dark | Same pixel, 95 % and 90 %, over black, white, mid-grey | The formula, within tolerance |
| 3 | Live, no restart | Change the combo, wait for settle, sample again; then restart Noto and sample | New value at once; same after restart |
| 4 | Text still legible | The extreme pixel (darkest in Light, lightest in Dark) of a bold text row against the card pixel, at 90 % over white | Ratio computed from the two samples at least 4.5:1 for primary text. This bounds the true ratio from below: anti-aliasing only softens a stroke. Secondary text is covered by the unit tests |
| 5 | High contrast | Turn high contrast on (the harness's own setting), then sample | Solid, the user's palette; the Settings row says why; off again, the preset returns |
| 6 | Transparency effects off | Set the Windows personalization toggle for the run, restore it after | Solid; restored on |
| 7 | Open Bar untouched | Sample the bar at each preset | Same accent-at-60 % pixel every time (the bar of `Invoke-Settings` case 24) |
| 8 | Popups | Open the combo-box drop and a context menu at 90 %, over black and white | Recorded: solid, or the same ratios as the cards. Whichever it is, it passes |
| 9 | Hidden markup | A note with `**bold**` markers hidden, at 90 % over white | No marker pixels; selection and caret visible |
| 10 | Slide | Show and hide at 90 % | The existing motion case still passes; no flash of a solid frame |
| 11 | Budget | `Invoke-Performance` baseline at 90 % against 100 % | Within the memory and CPU budgets, or the delta recorded |

The harness rules apply as for every run (desktop preflight, own virtual desktop, isolated data root). Screenshots of 100 %, 95 % and 90 % over a dark and a light backdrop go in the PR.

### Unknowns to measure first (step 1 of the slice, before any setting UI)

These are guesses today, and each could change the decision:

1. **A root `Opacity` really shows the desktop** through a window that is per-pixel transparent by `DwmEnableBlurBehind`: expected, since the slide-in already does, but not measured with a fade.
2. **Group opacity costs a render target for the whole drawer.** ADR-011 held Mica back on the budgets; this must be measured, not assumed to be free.
3. **Popups.** Whether menus and combo-box drops fade, and whether the Settings page's own controls stay reachable at 90 %.
4. **Greyscale text.** A group fade removes ClearType from the text under it; the rendering of the editor's RichEdit is checked by eye at 100, 95 and 90.
5. **Windows 10 22H2.** The slide-in trick and the fade are checked on both supported releases (ADR-007's test matrix).

If 2 or 4 fails badly, the answer falls back to option A.

## 7. Out of scope

- Click-through or ghost mode (ADR-007 §3; a different feature)
- Per-note, per-folder or per-monitor opacity
- A hotkey, slider or finer steps; any value below 90 %
- Fading when idle or unfocused (option G)
- Acrylic, Mica, blur or any system backdrop (ADR-011; option F)
- Translucent theme backgrounds or cards; alpha in the editor (ADR-023 §5 stays)
- Changes to the Open Bar's look or modes (A3, #185)
- Opacity of floating notes (M4)
- A new native call, layered window or compositor code
- Deciding Q13 for SideNotes: no behaviour of SideNotes is assumed here

## 8. Corrections this design needs elsewhere

Not made in this change (it edits no other document):

- **ADR-023 §5**, "fades text and background together and keeps their contrast", and **ADR-007** where it treats root `Opacity` as the safe route: the fade keeps the colours' proportions, not their contrast. The slice's PR corrects the sentence and points here.
- **The parity table:** F11's provisional note and Q13; a J row (Appearance › Window opacity) as a Noto extra. Done by the owner's scoring pass, as the parity document is theirs.
- **ADR-011**, the design-system note on the secondary and link tokens, if the owner accepts option C.
