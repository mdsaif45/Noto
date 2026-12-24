# Space, shape, elevation, motion: build spec (critic-corrected)

Covers BTN-5, BTN-M2, DS-05, DS-06, DS-09, D2, EDGE-1..4, C1-C6.
Base: worktree v04-386. Phase order: S0 spikes, S1 tokens and templates (safe), S2 floating-card drawer (owner gate).

## 0. Findings that shape the spec (verified against the code)

- Default Button and TextBox are 38 px tall: FolderPaneButtonStyle (Buttons.xaml:~35-44) has Padding `InputPadding` 12,8, `LineHeightBody` 20 (Tokens.xaml:130), border 1+1, `MinHeight=0`. There is no height system.
- Radius: Button 4 (`RadiusSmall`), Setting* controls 8 (`RadiusMedium`, Settings.xaml:44,86,91,96; owner choice #144), `RadiusPill` is 10 (Tokens.xaml:171), `RadiusIndicator` 1.5 (:229), `RadiusNoteColorMarker` 2 (:234).
- Zero `Shadow`, `Storyboard` and `Transition` in src. State changes snap.
- DrawerEdge (MainWindow.xaml:838) is the LAST XAML child of WorkspaceContent, painted after XAML content. Code-added surfaces are appended after it and paint over it (MainWindow.Search.cs:64, MainWindow.xaml.cs:3325, MainWindow.Welcome.cs:61). MainWindow.Picture.cs:205 adds an off-screen export Canvas (Left = -MaxSide, not hit-testable); it is not a visible stage. PicturePreview is XAML-declared, before the edge.
- `Canvas.ZIndex` is already used once: MainWindow.xaml:298 (rename editor, 1).
- The drawer window is see-through and `ContentMotion` clips the same visual it translates. A shadow child of it would be clipped, and `ThemeShadow` needs an opaque receiver. The drawer shadow is therefore a composition DropShadow on a sibling visual (S2). ThemeShadow is not used.
- HC dictionary may hold only aliases and `SystemColor*` brushes, never a literal `<Color>` (DesignSystemGuardTests.cs:~118-137, `Assert.Empty(hc.Elements(Xaml + "Color"))`).
- A Light or Dark `SolidColorBrush` is a literal equal to its `*Color` entry (DesignSystemGuardTests.cs:~405-425). A new brush always comes with a Color entry.
- Theme files (ADR-023): `ThemeColors.BrushTargets` (ThemeColors.cs:58-80, private static) maps a palette key to the brushes it recolours in place; `_own` takes each key's FIRST brush (ThemeColors.cs:133), so new brushes are appended, never prepended.
- `Duration` is in the literal guard's property list (DesignSystemGuardTests.cs:~597): no literal durations in styles or views.
- ADR-011 token table already lists surfaces Window, Sidebar, Card, Floating, Overlay, Dialog, Input and radii Small, Medium, Large, Pill (docs/decisions/ADR-011-design-system.md:~104-110). This spec deviates on surfaces on purpose (section 4) and amends the ADR.

## 1. Spacing (Tokens.xaml)

Scale = ADR-011's: 2, 4, 8, 12, 16, 24, 32, 48.

| Token | Value | Status |
|---|---|---|
| `SpaceXXS` | 2 | ADD (consumers: `GapText`, `ToolbarPadding`, `PillPadding` vertical) |
| `SpaceXS` 4, `SpaceS` 8, `SpaceM` 12, `SpaceL` 16, `SpaceXL` 24 | | keep |
| `SpaceXXL` 32, `Space3XL` 48 | | NOT added: no consumer (rule 4) |

Named gaps are ALIASES of the scale (`<StaticResource x:Key="GapRow" ResourceKey="SpaceM" />`, defined after the Space* keys in the same file).

| Gap | = | Role | Replaces |
|---|---|---|---|
| `GapText` | SpaceXXS 2 | setting title over its description | `Spacing=SpaceXS` text stacks in SettingsPage.xaml (63 `Spacing="{StaticResource SpaceXS}"` lines today; only those on a text StackPanel with VerticalAlignment Center move) |
| `GapControls` | SpaceS 8 | sibling buttons/inputs in one action row | `SpaceXS` in those rows |
| `GapToolbar` | SpaceXS 4 | icon buttons in a toolbar | |
| `GapColumn` | SpaceM 12 | label column to control column | `SettingRowStyle.ColumnSpacing` |
| `GapRow` | SpaceM 12 | rows inside a group | |
| `GapGroup` | SpaceS 8 | group heading to group | |
| `GapSection` | SpaceXL 24 | section to section | |
| `IconLabelSpacing` | 12 | keep | |

New style in Settings.xaml:
```xml
<Style x:Key="SettingTextStackStyle" TargetType="StackPanel">
  <Setter Property="Spacing" Value="{StaticResource GapText}" />
  <Setter Property="VerticalAlignment" Value="Center" />
</Style>
```

Padding tokens:
- `RowPadding` 12,8,12,8 (new literal). `ListRowPadding`, `FolderRowPadding` become `StaticResource` aliases of it (plan G10; deletes the "equal by convention" comment, Tokens.xaml:~35-50). List row height 8+20+8 = 36 = `ControlHeightComfortable`.
- `ControlPadding` 12,0,12,0 (buttons, combos).
- `InputPadding`: spike A decides.
- `CardPadding` 16,12,16,12, `GroupPadding` 12, `PanePadding` 8, `ToolbarPadding` 2: unchanged, guarded as on-scale.

## 2. Control heights, padding, hit target

| Token | px | Used by |
|---|---|---|
| `ControlHeightSmall` | 28 | ONLY the new `ToolbarButtonStyle` (see below), inline chips |
| `ControlHeight` | 32 | Button, Subtle, Header icon button/toggle (32x32), ComboBox, TextBox, Setting* controls, `EditingHeight` |
| `ControlHeightComfortable` | 36 | Search box, folder/note name input and the Button in the same row (`CreateRow`), list rows (via `RowPadding`) |

**Migration (corrected):** do NOT change the value of `ControlHeightCompact`. It has three consumers: HeaderButtonStyle and HeaderToggleButtonStyle (Buttons.xaml:146-147, 184-185) and `EditingHeight` in MainWindow.xaml.cs:1407. Delete the key and move all three to `ControlHeight` (32, so behaviour is unchanged), in one commit. Update NoteStackGuardTests.cs:575-580 on purpose: the token list and the full `double chrome = ...` line name `ControlHeight`.

`ToolbarButtonStyle` (new, Buttons.xaml): BasedOn `HeaderButtonStyle`, Width/Height `ControlHeightSmall`, `CornerRadius` `RadiusControlCompact`. The FormatToolbar (`FormatToolbarStyle` is a Border, Buttons.xaml:167; its buttons are in NoteEditorHost) moves to it: toolbar = 28 + 2x`ToolbarPadding` 2 = 32. If the toolbar buttons are not moved, drop `ControlHeightSmall` (no consumer, rule 4).

Rules:
- `MinHeight`, not `Height`, on text-bearing controls (Button, TextBox, ComboBox) so 200% text scaling grows them. Icon buttons keep fixed Width/Height.
- Every control in one row uses the same height token.
- Minimum pointer target 28x28 (WCAG 2.5.8 needs 24).
- FolderPaneButtonStyle:
```xml
<Setter Property="MinHeight" Value="{StaticResource ControlHeight}" />
<Setter Property="Padding" Value="{StaticResource ControlPadding}" />
<Setter Property="CornerRadius" Value="{StaticResource RadiusControl}" />
```
  `ButtonComfortableStyle` BasedOn it with `MinHeight=ControlHeightComfortable` (consumers: CreateRow, SearchPage). FoldPillButtonStyle (Buttons.xaml:~155) keeps its own padding and sets `MinHeight` back to 0 (a caption pill is not a 32 px control); the guard allows `MinHeight=0` only on FoldPillButtonStyle and row templates (FolderPane.xaml:37,53, FolderRow.xaml:40, NoteRow.xaml:41,239).
- **S0 spike A (TextBox centring):** FolderNameInputStyle/SearchBox at `MinHeight=ControlHeight`, `Padding 12,0`, `VerticalContentAlignment=Center`. If the stock template top-aligns the text, `InputPaddingOptical` = 12,5,12,5 ((32-2-20)/2) and `InputPaddingComfortableOptical` = 12,7,12,7 ((36-2-20)/2). Keys ending `Optical` are the only off-scale Thickness allowed.

## 3. Radius and strokes

| Token | Value | Use |
|---|---|---|
| `RadiusSmall` | 4 | rows, compact/icon controls, pictures, toolbar buttons |
| `RadiusMedium` | 8 | cards, groups, overlays, default controls |
| `RadiusLarge` | 12 | ADD, one consumer: floating drawer card |
| `RadiusPill` | 9999 (was 10) | FoldPillButtonStyle, MainWindow.xaml:820 status pill, selection pill (ListRow.xaml:62), colour marker (NoteRow.xaml:92) |

Role aliases (StaticResource): `RadiusControl` -> `RadiusMedium` (Button, Subtle, ComboBox, TextBox, Setting*; pane buttons go 4 -> 8, owner must approve), `RadiusControlCompact` -> `RadiusSmall`, `RadiusDrawer` -> `RadiusMedium`, `RadiusDrawerFloating` -> `RadiusLarge`. Override WinUI's `ControlCornerRadius` -> `RadiusControl` and `OverlayCornerRadius` -> `RadiusMedium` (Tokens.xaml, after their targets).

DELETE `RadiusIndicator` and `RadiusNoteColorMarker`; consumers use `RadiusPill`.

Concentric rule (Tokens.xaml comment): child radius = snap-down(parent radius - inset) to {0,4,8,12}; if inset >= parent radius the child is free.

**S0 spike B:** render 3x16 and 4x40 Borders with CornerRadius 9999, FoldPillButtonStyle, and the MainWindow.xaml:820 status pill with one line and with wrapped text; measure pixels. If a Border does not clamp to a capsule, or the 820 pill wraps badly, keep the two old keys as aliases of 1.5/2 literals, give 820 `RadiusMedium`, and restore the old guard allowances.

Strokes: two widths: 1 (`BorderThicknessSubtle`) and 2 (`BorderThicknessFocus`); `BorderThicknessFocusInner` 1. HC keeps 1. The code literal `new Thickness(1, 1, 0, 1)` in `ShapeDrawer` (MainWindow.xaml.cs:1760) is rebuilt from `BorderThicknessSubtle.Left` (plan P8). This intentionally changes MotionGuardTests.cs:~96-99, which pins that literal text; update the assert in the same PR.

## 4. Elevation

Elevation = stroke + shadow, not new fill colours. Floating, Overlay and Dialog use `SurfaceCardBrush` (themeable via the `card` key). **ADR-011 amendment:** the Floating/Overlay/Dialog surface keys listed in the ADR are aliases of Card until a measured need (a derived fill is a 1.1:1 step: Dark card vs sidebar 1.18, Light 1.11). Cross-domain: if the colour domain adds those keys, the lightweight keys below alias them and BorderElevated stays defined here.

| Level | Use | Fill | Stroke | Shadow |
|---|---|---|---|---|
| Flat | page, sidebar | `SurfaceSidebar` | none | none |
| Raised | note card, settings group, input | `SurfaceCard` | `BorderSubtle` 1 | none |
| Floating | drawer card (floating mode), format toolbar | `SurfaceCard` | `BorderElevated` 1 | drawer only: DropShadow |
| Overlay | menus, flyouts, ComboBox list, tooltips | `SurfaceCard` | `BorderElevated` | stock presenter's own |
| Dialog | ContentDialog | `SurfaceCard` | `BorderElevated` | stock + `SurfaceScrim` |

New keys in ALL THREE dictionaries of Colors.xaml (same-keys guard), each Color and Brush:

| Key | Light | Dark | HighContrast |
|---|---|---|---|
| `BorderElevatedColor`/`Brush` | #C8C8C8 | #4A4A4A | `StaticResource SystemColorWindowTextColor`; brush `{ThemeResource SystemColorWindowTextColor}` |
| `ElevationShadowColor`/`Brush` | #33000000 | #66000000 | alias of `SystemColorWindowColor` (never drawn) |

Contrast (recomputed, WCAG relative luminance). The stroke is a depth cue, not an input boundary (colour domain's `BorderControl` carries 1.4.11).

| Stroke | on card | on sidebar |
|---|---|---|
| BorderSubtle Light #E0E0E0 | 1.32 | 1.19 |
| BorderSubtle Dark #383838 | 1.17 | 1.39 |
| BorderElevated Light #C8C8C8 | 1.67 | 1.508 |
| BorderElevated Dark #4A4A4A | 1.554 | 1.84 |

Guard floor 1.5:1; the thinnest margin is 0.008 (Light on sidebar), so any sidebar retune must re-run the guard. Shadow over white: Light 0.20 black gives #CCCCCC; Dark 0.40 over #202020 gives #131313. Caption text: Light #1A1A1A on #F3F3F3 = 15.68, Dark #FFFFFF on #202020 = 16.29.

- HC: no shadow, ever. The shadow helper reads `new AccessibilitySettings().HighContrast` and builds nothing. Surfaces stay Window; stroke is WindowText 1 px.
- Themeability: append `BorderElevatedBrush` to the `("border", [...])` entry of `BrushTargets` AFTER `BorderSubtleBrush`. A theme's `border` therefore recolours Subtle and Elevated to one colour (the elevation step is lost under such a theme; accepted, documented). `ElevationShadow*` is NOT themeable.
- Lightweight keys, all three dictionaries (pattern of `ComboBoxDropDown*`, Colors.xaml:166-167): `MenuFlyoutPresenterBackground`, `MenuFlyoutPresenterBorderBrush`, `FlyoutPresenterBackground`, `FlyoutBorderThemeBrush`, `ContentDialogBackground`, `ContentDialogBorderBrush`, `ToolTipBackground`, `ToolTipBorderBrush`; re-point `ComboBoxDropDownBorderBrush` to `BorderElevatedBrush` (Light/Dark/HC lines). None of these exist in src today. **S0 spike C:** confirm each key in the pinned WinAppSDK generic.xaml; drop those that do not exist. They are StaticResource aliases of the shared brush, so ThemeColors' in-place recolour reaches them.
- Tokens.xaml (invariant): `ElevationFloatingBlur` 10, `ElevationFloatingOffsetY` 2, `DrawerFloatInset` (Thickness) 12. Invariant: inset >= blur + offset.
- EDGE-4: DrawerEdge `BorderBrush` becomes `BorderElevatedBrush` in both modes (raises Dark edge 1.39 -> 1.84 on the sidebar).

### S2: floating-card drawer (D2). Gated on the owner, because 2026-11-10 chose flush (MotionGuardTests.cs:~91-99)

Applies only when Dock reservation is off (`DockedWindow.Reserved is null`). Docked/reserved stays flush: inset 0, no shadow, `RadiusDrawer`.

Window rect unchanged (DockGeometry untouched). Card = window rect minus `DrawerFloatInset` on all sides; the visible card is 24 px narrower than the requested width (say so in Settings text). Before building, check EdgeRevealGuardTests, WorkspaceDrawerGuardTests and DockModeGuardTests for any assumption that the card touches the screen edge.

Tree:
```xml
<Grid x:Name="WorkspaceRoot" RequestedTheme="Dark">           <!-- unchanged, no fill -->
  <Grid x:Name="DrawerSlide">                                  <!-- translated, NOT clipped -->
    <Grid x:Name="ShadowHost" IsHitTestVisible="False">        <!-- Margin = inset, set in code -->
      <Rectangle x:Name="ShadowCaster" Fill="{ThemeResource SurfaceSidebarBrush}" />
    </Grid>
    <Grid x:Name="WorkspaceContent" Background="{ThemeResource SurfaceSidebarBrush}"> <!-- Margin = inset; clipped, 4 corners -->
      ... content ...
      <Border x:Name="DrawerEdge" Canvas.ZIndex="{StaticResource ZIndexDrawerEdge}" ... />
    </Grid>
  </Grid>
</Grid>
```
`DrawerShadow.cs` (Noto.Windows) builds the shadow from tokens by key; a missing token or HC builds nothing (same contract as `Motion.Read`):
```csharp
var c = ElementCompositionPreview.GetElementVisual(host).Compositor;
DropShadow s = c.CreateDropShadow();
s.BlurRadius = blur; s.Offset = new Vector3(0, offsetY, 0);
s.Color = ((SolidColorBrush)res["ElevationShadowBrush"]).Color;
s.Mask = caster.GetAlphaMask();            // recreate on SizeChanged
SpriteVisual sprite = c.CreateSpriteVisual(); sprite.Shadow = s; sprite.Size = host.ActualSize;
ElementCompositionPreview.SetElementChildVisual(host, sprite);
```
`ContentMotion` ctor becomes `(FrameworkElement slide, FrameworkElement clip)`; `ClipToInnerCorners` gets a floating variant (four corners, offset 0); ShapeDrawer's early-out key becomes `(edge, floating)`; `MotionPlan.EnterFrom` uses `DrawerSlide.ActualWidth`.

**S0 spike D (memory/CPU gate):** run the harness with the shadow on; private bytes and show/hide frame time must stay inside the published budgets (rule as for Mica in ADR-011). If not, S2 does not ship; the stroke-only EDGE-4 fix stands. Also verify the shadow follows the slide, is not clipped, and nothing draws in HC.

MotionGuardTests asserts S2 changes on purpose: `Motion = new ContentMotion(WorkspaceContent)`, "root has a single Grid child with Background SurfaceSidebarBrush" (:~46-58), the ShapeDrawer asserts (:~96-99).

## 5. Z-order (EDGE-1, 2, 3)

Tokens.xaml: `<x:Int32 x:Key="ZIndexDrawerEdge">100</x:Int32>`.

```
100   DrawerEdge (topmost inside the drawer, hit-test invisible)
  1   rename editor (MainWindow.xaml:298, existing)
  0   content, and every code-added surface page (Search, Recycle Bin, Welcome)
popups, flyouts, dialogs: their own layer, above all of this
```
Fix: `Canvas.ZIndex="{StaticResource ZIndexDrawerEdge}"` on DrawerEdge. Update the comment at MainWindow.xaml:832-836 to say "topmost; surfaces are added after it" (EDGE-3). The picture export canvas (Picture.cs:205) is off-screen and needs no layer. Rule: every other `Canvas.ZIndex` / `SetZIndex` value in MainWindow*.xaml/.cs is below `ZIndexDrawerEdge`.

## 6. Motion

Kept: `MotionDrawerEnterDuration` (Fast 167), `MotionDrawerExitDuration` (Faster 83), `MotionSurfaceDuration`, `MotionEasing`, `MotionSurfaceDistance` 16 (Tokens.xaml:218-222). `ContentMotion` reads them by key; `MotionPlan.Animate(UISettings.AnimationsEnabled)` gates movement.

New state motion (DS-06, BTN-M2). XAML cannot reference WinUI's keys across merge trees (ADR-011), so the durations are Noto's own strings, per theme, which also lets HC be instant:

| Key (x:String in each theme dictionary of Colors.xaml) | Light | Dark | HighContrast |
|---|---|---|---|
| `MotionStateDuration` | 0:0:0.083 | 0:0:0.083 | 0:0:0 |
| `MotionSelectionDuration` | 0:0:0.167 | 0:0:0.167 | 0:0:0 |

- 83/167 are WinUI's Faster/Fast; a guard holds them equal to MotionGuardTests' constant table.
- HC 0: hover sets text to HighlightText at once; a fade would flicker black-on-black for 83 ms.
- No new easing token.

Skeleton (Buttons.xaml `FolderPaneButtonStyle` Root, HeaderToggle Root; ListRow.xaml Root; NoteRow.xaml Root):
```xml
<Grid x:Name="Root" Background="{TemplateBinding Background}" ...>
  <Grid.BackgroundTransition>
    <BrushTransition Duration="{ThemeResource MotionStateDuration}" />
  </Grid.BackgroundTransition>
```
Selection pill / selected-card edge: `OpacityTransition` -> `ScalarTransition Duration="{ThemeResource MotionSelectionDuration}"`.

| State | Fill | Text | Pill / edge | Focus ring |
|---|---|---|---|---|
| Rest <-> Hover <-> Pressed | fade 83 | instant | n/a | n/a |
| Selected on/off | fade 83 | instant | opacity fade 167 | n/a |
| Disabled | instant | instant | n/a | n/a |
| Focus | n/a | n/a | n/a | INSTANT, never animated |

Reduced motion: movement stays gated by `MotionPlan`. Colour/opacity fades of at most 167 ms with no displacement are not gated (WCAG 2.3.3 concerns interaction-triggered motion). **S0 spike E:** with Animation effects off, observe whether BrushTransition runs; record in the ADR amendment; if it misbehaves in HC or with effects off, ship no transitions for that case.
**S0 spike F (blocker for 6):** confirm `Duration="{ThemeResource MotionStateDuration}"` (x:String into a TimeSpan property) works on a REALISED template, not only at load. Fallback is NO transitions (fills snap as today). Literal durations are not a fallback: `Duration` is in the literal guard's list.

## 7. Window chrome (C1-C6)

`WindowChrome.Apply` exists (WindowChrome.cs; caption colour + immersive dark mode, HC back to default), called once from SettingsWindow.xaml.cs:123 with the surface from SettingsPage.xaml.cs:599. Remaining rules:
1. Native caption stays; no `ExtendsContentIntoTitleBar` (keeps Snap Layouts, system menu, caption UIA).
2. Add `DWMWA_BORDER_COLOR = 34`, `DWMWA_TEXT_COLOR = 36` to NativeMethods.cs. Signature `Apply(WindowHandle, bool dark, bool highContrast, ChromeColors c)`, `record ChromeColors(Color Caption, Color Border, Color Text)`. Sources: `SurfaceSidebar`, `BorderSubtle`, `TextPrimary` of the page's own theme. If Border's contrast on Caption is under 1.1:1, use `DWMWA_COLOR_DEFAULT` for the border (a theme file can recolour `border`). HC: all attributes `DWMWA_COLOR_DEFAULT`, immersive dark 0.
3. Call sites: Settings constructor before first `Activate` (C4), `ApplyTheme` (C3), after `Reveal`, on high-contrast change (C2).
4. Older Windows ignores 34/36 (return value ignored, already the contract).
5. The drawer has no caption; its edge stroke is its chrome.
6. C6: no change; verify `PreferredMinimumWidth` at 150% in the next desktop run.
Mica and an extended title bar are deferred by ADR-011 (2026-10-19, solid surfaces until a measured run), not rejected; this spec does not reopen them.

## 8. Guards (what proves each line)

DesignSystemGuardTests.cs (new facts):
- `The_spacing_scale_is_the_adr_scale_and_every_thickness_token_is_on_it`: x:Double `Space*` equal {2,4,8,12,16,24}; every Thickness component in Tokens.xaml in {0,2,4,8,12,16,24,32,48} except keys ending `Optical`; every `Gap*` aliases a `Space*`; `ListRowPadding`, `FolderRowPadding` alias `RowPadding`.
- `Layout_doubles_sit_on_the_4px_grid`: `ControlHeight*`, `Gap*`, `Space*`, `Setting*Width` multiples of 4, named exceptions (`SelectionIndicatorWidth` 3, `ElevationFloatingOffsetY` 2, `SpaceXXS` 2).
- `Control_heights_are_28_32_36_and_controls_take_them`: values; Header styles use `ControlHeight`; `ControlHeightCompact` is gone and `MainWindow.xaml.cs` EditingHeight names `ControlHeight` (with the NoteStackGuardTests edit); no Button, TextBox or ComboBox style sets `MinHeight` 0 except the allowance list in section 2.
- `The_radius_scale_has_a_true_pill_and_controls_share_one_radius`: `RadiusPill` >= 1000; all four pill consumers use it; `RadiusControl` aliases `RadiusMedium`; `ControlCornerRadius` and `OverlayCornerRadius` defined; `FolderPaneButtonStyle`, `SettingButtonStyle`, `SettingComboBoxStyle` use `RadiusControl`; no `RadiusIndicator`/`RadiusNoteColorMarker` unless spike B failed.
- `Elevation_tokens_exist_in_every_theme_and_high_contrast_draws_no_shadow`: `BorderElevated*`, `ElevationShadow*` in all three; existing HC no-`<Color>` and literal-equals-Color asserts; BorderElevated vs card and sidebar >= 1.5:1 Light and Dark; `DrawerFloatInset` >= blur + offset; DrawerShadow.cs contains `AccessibilitySettings().HighContrast` before `CreateDropShadow`.
- `Every_hover_template_fades_its_fill_with_the_state_duration`: each template with a PointerOver setter on `Root.Background` has `BackgroundTransition` -> `BrushTransition` with `{ThemeResource MotionStateDuration}`; no Storyboard/TranslateTransform in Styles; `FocusRing` has no transition; `MotionStateDuration`/`MotionSelectionDuration` Light == Dark != HC, HC == `0:0:0`.
- `The_lightweight_overlay_keys_name_the_elevated_stroke`: key list (after spike C) exists in all three themes and points at `SurfaceCardBrush`/`BorderElevatedBrush`.
- `Settings_pages_use_the_text_stack_style_not_a_repeated_spacing`: ratchet, zero `Spacing="{StaticResource SpaceXS}"` + `VerticalAlignment="Center"` StackPanels in SettingsPage.xaml.

MotionGuardTests.cs:
- `The_drawer_edge_is_topmost_and_no_surface_can_cover_it`: DrawerEdge `Canvas.ZIndex` is `{StaticResource ZIndexDrawerEdge}`; token 100; every other Canvas.ZIndex/SetZIndex in MainWindow*.xaml/.cs is < 100.
- `State_motion_durations_are_WinUIs_Faster_and_Fast`: strings equal the constant table; `Motion` still read by key.
- Edit the ShapeDrawer thickness assert (S1) and the wrapper asserts (S2).
- S2 only: `The_floating_drawer_slides_one_unclipped_wrapper_and_clips_only_the_content`.

NoteStackGuardTests.cs:575-580: updated for `ControlHeight`.
SettingsSurfaceGuardTests.cs: `WindowChrome.Apply(` receives `ChromeColors` from `SurfaceSidebar`, `BorderSubtle`, `TextPrimary`; called in the constructor before `Activate`, in `ApplyTheme`, after `Reveal`; NativeMethods has 34 and 36.
ThemeGuardTests.cs (source-text scan of ThemeColors.cs, since BrushTargets is private): the `border` entry lists `BorderSubtleBrush` first and contains `BorderElevatedBrush`; no entry contains `ElevationShadowBrush`.

Depends on plan P1 (#376): extend the literal guard's property list with `Translation`, `Offset`, `BlurRadius`, `StrokeThickness`, `Canvas.ZIndex`. Until it merges, the new facts carry their own scans.

## 9. Files touched

Tokens.xaml, Colors.xaml (3 dictionaries), Styles/Buttons.xaml, ListRow.xaml, NoteRow.xaml, FolderPane.xaml, FolderRow.xaml, Settings.xaml, MainWindow.xaml (+ .xaml.cs ShapeDrawer and EditingHeight), NoteEditorHost.xaml (toolbar button style), SettingsPage.xaml, SearchPage.xaml, RecycleBinPage.xaml, ThemeColors.cs, ContentMotion.cs (S2), DrawerShadow.cs (S2, new), Noto.Platform.Windows/WindowChrome.cs, NativeMethods.cs, SettingsWindow.xaml.cs, docs/decisions/ADR-011-design-system.md (amendment: surface aliases, Large, elevation, radius and height ladders, state motion, z layers, string-duration exception), the guard files above including NoteStackGuardTests.cs.

## 10. Deliberately NOT done

- ThemeShadow (needs an opaque receiver); FormatToolbar stays stroke-edged.
- Distinct `SurfaceFloating/Overlay/Dialog` fills (1.1:1 steps, would need a ThemePalette derivation). Revisit with P6.
- `Space3XL` 48, `SpaceXXL` 32: no consumer.
- Third stroke width, thicker HC strokes.
- Extra easing curves, a Normal (250 ms) token.
- Gating colour/opacity fades on reduced motion.
- Mica and an extended title bar (deferred by ADR-011).
- Fixed `Height` on text controls.
- Floating card in Dock-reserved mode.
- `BorderControl`, BTN-M1, BTN-M3, type ramp, icons: other domains.

## 11. Assumptions and ownership (cross-domain)

- Colour domain owns the Colors.xaml key list and `BorderControl`; the BorderElevated/ElevationShadow/Motion*Duration rows here are merged into the same three-dictionary edit. If it adds SurfaceFloating/Overlay/Dialog, the lightweight keys alias them.
- Controls domain owns Button/TextBox/ComboBox templates and their state brushes; this spec edits only MinHeight, Padding, CornerRadius and `BackgroundTransition` in them.
- Type domain owns `LineHeightBody` (20); the 32/36/38 arithmetic depends on it.
- Components domain owns ListRow/NoteRow templates where transitions and `RadiusPill` land.
- Delivery: tokens and aliases first, template edits after the controls rewrite.

## 12. Risks

Spikes A-F can each change a detail; F removes section 6; D removes S2. Pane buttons 38 -> 32 px and 4 -> 8 px radius is the largest visible change and needs the owner's eyes. Unverified from here: WinUI key names in section 4, 9999 radius clamping, TextBox centring, x:String duration binding, BrushTransition under reduced animation.