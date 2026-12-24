# Control family spec, corrected (audit: BTN-1,2,4,6,7,9,10,11, D4,D5,D6,D9,D13, S5,S8,S10, DS-11,DS-14)

[FIX] marks a change from the first draft. Unmarked text is as drafted and verified against the worktree.

Facts that shape everything:

- BTN-1 is ALREADY FIXED (`Buttons.xaml:105-108`, Disabled sets only `Content.Foreground`). It stays and gets a guard (9.9).
- `InteractionHover` = `SurfaceInput` = `SurfaceCard` = #2D2D2D in Dark (`Colors.xaml:284,289`), so a hover on `Interaction*` is invisible on an input, card or flyout (root of BTN-3, D9). Fix: a surface-adaptive alpha ladder for CONTROLS. `Interaction*` stays for list rows; its values are pinned (#E1E1E1, #383838), do not change.
- `ControlHeightCompact` (32) is pinned (`MainWindow.xaml.cs:1407`, NoteStackGuardTests). Do not rename; fix its comment.
- `MenuItem(text, keys, action, enabled)` call text is pinned (NoteStackGuardTests, AutomationGuardTests, NotePictureGuardTests). No new call-site parameters.
- Guards to amend for new templates: two-tone `FocusRing` + empty `PointerFocused` on every template; hover/press demands `InteractionHoverBrush`/`InteractionTextBrush` in every template; `Duration` literal banned (`DesignSystemGuardTests.cs:598`); ToggleSwitch key set is an exact list; HC `Color` entries must be `StaticResource` aliases; every Light/Dark brush needs a literal Color twin (except accent list and aliases).
- `ThemeColors` (ADR-023) recolours existing brush OBJECTS by palette key (`ThemeColors.cs:58`). A new brush follows a theme only as a `StaticResource` alias of a brush already in `BrushTargets`, or by being added there. Everything else is NOT themeable (1.6).
- Elevation: WinUI's popup shadow kept; no elevation token here.
- [FIX] Cross-domain assumptions: (a) SurfaceSidebar/Card/Window/Input brushes are opaque even when the window is see-through (colour); (b) colour domain adds theme validation for BorderControl 3:1 and danger margin (1.6); (c) type owns `FontWeightEmphasis`, Caption, Body; (d) shape owns `RadiusSmall/Medium` values, controls only alias; (e) components owns Settings row layout, sheets, empty states, title bar.

---

## 0. Philosophy

```
 ROLE            LOOK                                       WHEN
 Primary         accent fill, TextOnAccent, SemiBold        the ONE commit action of a surface/sheet; max 1; IsDefault in a sheet
 Secondary       ControlFill + 1px BorderSubtle             every other action
 Subtle          transparent, hover fill                    navigation / low emphasis
 Icon            Subtle at 32x32, 16px glyph                toolbar; ALWAYS Name + ToolTip
 Toggle icon     Icon; ON = fill step + accent glyph + ControlSelectedBorder     pin, keep-open, live/source, search-open
 Destructive     solid danger fill, TextOnDanger, SemiBold  ONLY the committing button of a confirm sheet
 DestructiveQuiet Secondary shape, TextDanger label         the trigger that opens a confirm; inline irreversible row action
```

- One state ladder: rest < hover < pressed, alpha overlays so it adapts to sidebar, card, input, flyout. [FIX] Consecutive composited steps differ >= 1.05:1 (measured: Light rest-hover 1.055, Dark 1.078, Dark rest-pressed 1.27).
- [FIX] Selected/on is never fill alone (Light hover vs selected fills differ by about 1.02): fill step + (accent glyph, pill, or `ControlSelectedBorder`). HC: Highlight/HighlightText plus outline.
- Destructive meaning = the verb label + SemiBold, never hue alone (WCAG 1.4.1). HC: filled roles look like the OS (Highlight/HighlightText at rest, ButtonFace/ButtonText hovered/pressed).
- Fields have a boundary perceivable alone: `BorderControl` >= 3:1. Buttons keep the 1px `BorderSubtle` hairline (deliberate exemption).
- One radius `RadiusControl` (8); inner parts `RadiusInner` (4). One height `ControlHeightCompact` (32); `ControlHeightSmall` (24) only key caps and search clear.
- Colour cross-fade 83 ms. A colour fade is not movement; no reduced-motion switch. Moving parts (switch knob, slider thumb, scroll thumb, indeterminate progress) are stock WinUI and follow Windows "Animation effects".
- [FIX] Nothing important depends on accent hue: text on accent adapts (1.3); focus ring is the two-tone black/white ring everywhere including fields; accent is for fill/glyph/selection only, always with a second cue.

---

## 1. Tokens

### 1.1 `Tokens.xaml` (theme-invariant)

```xml
<StaticResource x:Key="RadiusControl" ResourceKey="RadiusMedium" />
<StaticResource x:Key="RadiusInner"   ResourceKey="RadiusSmall" />
<Thickness x:Key="ButtonPadding">12,0,12,0</Thickness>
<Thickness x:Key="FieldPadding">12,0,12,0</Thickness>          <!-- not InputPadding 12,8 (36-38px) -->
<x:Double  x:Key="ControlHeightSmall">24</x:Double>
<Thickness x:Key="KeyCapPadding">6,0,6,0</Thickness>
<Thickness x:Key="KeyCapBorderThickness">1,1,1,2</Thickness>
<Thickness x:Key="SegmentedPadding">2</Thickness>
<Thickness x:Key="TooltipPadding">8,4,8,4</Thickness>
<Thickness x:Key="MenuPresenterPadding">4</Thickness>
<Thickness x:Key="MenuItemPadding">8,6,8,6</Thickness>
<x:Double  x:Key="SettingActionMinWidth">96</x:Double>
<x:Double  x:Key="SettingSliderWidth">160</x:Double>
<x:Double  x:Key="SettingValueMinWidth">48</x:Double>
<x:Double  x:Key="ShortcutRecorderMinWidth">120</x:Double>    <!-- [FIX] token, was a literal in the template -->
```
Fix the comment above `ControlHeightCompact`: "the one standard control height; the name predates the system and is pinned by NoteStackGuardTests".

Right-edge table (S5), held by `ControlFamilyGuardTests.Settings_controls_follow_the_right_edge_widths`:

```
 ToggleSwitch     SettingSwitchWidth 44
 ComboBox         >= SettingChoiceMinWidth 180, 32
 Button (action)  >= SettingActionMinWidth 96, 32
 Segmented        auto (2-3 short choices), 32
 Slider + value   SettingSliderWidth 160 + SettingValueMinWidth 48 (right-aligned, tabular), 32
 Recorder         >= ShortcutRecorderMinWidth, 32
 all: HorizontalAlignment=Right, VerticalAlignment=Center
```

### 1.2 `Colors.xaml` (all three dictionaries, same keys)

Light/Dark: `Color` + `SolidColorBrush`, brush literal = colour. HC: `Color` = `StaticResource` alias of a system colour; brush `Color="{ThemeResource ...}"`.

```
 key                       Light       Dark        HighContrast
 ControlFill               #0A000000   #0DFFFFFF   SystemColorWindowColor
 ControlFillHover          #10000000   #13FFFFFF   SystemColorHighlightColor
 ControlFillPressed        #1E000000   #20FFFFFF   SystemColorHighlightColor
 ControlFillSelected       #15000000   #18FFFFFF   SystemColorHighlightColor
 ControlFillSelectedHover  #1A000000   #1CFFFFFF   SystemColorHighlightColor
 ControlSelectedBorder     #00000000   #00FFFFFF   SystemColorWindowTextColor      [FIX new: HC selected != hover]
 BorderControl             #868686     #898989     SystemColorWindowTextColor
 BorderElevated            #D4D4D4     #4A4A4A     SystemColorWindowTextColor
 TextOnAccent              #FFFFFF     #000000     SystemColorHighlightTextColor
 TextOnAccentActive        alias TextOnAccent       SystemColorButtonTextColor      [FIX alias in Light/Dark]
 DangerFill                #B42318     #E5484D     SystemColorHighlightColor
 DangerFillHover           #9E1F15     #EC6064     SystemColorButtonFaceColor
 DangerFillPressed         #8A1B12     #DC3E43     SystemColorButtonFaceColor
 TextOnDanger              #FFFFFF     #000000     SystemColorHighlightTextColor
 TextOnDangerActive        #FFFFFF     #000000     SystemColorButtonTextColor
 TextDangerActive          alias TextDanger         SystemColorHighlightTextColor
```
Brush-only keys:

```
 AccentFillBrush         Light/Dark: <StaticResource ResourceKey="SelectionIndicatorBrush"/> (follows theme accent)   HC: Highlight
 AccentFillHoverBrush    Light SystemAccentColorDark1 / Dark SystemAccentColorLight2, Opacity 0.9   HC: ButtonFace   [FIX: fallback only; the hook (1.3) writes an opaque Color, Opacity 1]
 AccentFillPressedBrush  same, Opacity 0.8                                                           HC: ButtonFace   [FIX same]
 SurfaceFloatingBrush    alias of SurfaceCardBrush, all three
```
[FIX] The two accent hover/pressed brushes are NOT added to `ThemeColors.BrushTargets` (the "accent" target would overwrite the computed hover with the plain accent); the hook owns them (guard 14).

Measured (WCAG, alpha composited; re-verified):

```
 TextPrimary on ladder, worst of sidebar/card/window: Light 14.34 13.69 13.06 12.45 11.97 | Dark 10.47 9.70 9.12 8.70 8.30
 TextSecondary rest/hover: Light 5.34/5.10 | Dark 4.93/4.59
 TextDanger rest..pressed: Light 5.42..4.54 | Dark 5.78..4.55  (margin 0.04-0.05, see 1.6)
 BorderControl: Light #868686 card 3.64, window 3.49, sidebar 3.28, ControlFill-on-card 3.34 | Dark #898989 card 3.94, window 4.87, sidebar 4.66, ControlFill-on-card 3.37
 BorderSubtle hairline (deliberately not 3:1): Light 1.32, Dark 1.17
 DangerFill labels: Light 6.57/7.89/9.35 | Dark 5.37/6.42/4.81;  DangerFill vs card Dark 3.52, sidebar 4.16
 Default accent: Light #005A9E white 7.10 (0.8 over sidebar 4.71) | Dark #60CDFF black 11.67 (0.8 over card 8.33)
```

### 1.3 TextOnAccent adapts to the accent [FIX rewritten]

The first draft's "at least 4.58 for ANY accent" is false (accent #585858: best candidate 4.33). Replace with:

- Core, new `src/Noto.Core/Themes/AccentText.cs`: `AccentFills For(ThemeColor accent)` returns `(Text, Hover, Pressed)`.
  1. Text = black or white, whichever contrasts more with the OPAQUE accent (>= 4.58 for every accent: the black/white crossover, true for one colour).
  2. Hover = accent mixed 8% toward the colour opposite Text; Pressed = 16%. Moving away from the text colour only raises contrast, so all three fills keep >= 4.58.
- `ThemeColors` (Windows): at start, after every theme apply and Windows accent change, set `TextOnAccentBrush.Color = Text`, and `AccentFillHoverBrush`/`AccentFillPressedBrush` Color to Hover/Pressed with Opacity 1, in Light and Dark. HC untouched. XAML literals are the fallback the guards measure for the default accent.
- Not done: the same for danger (literal pair, statically measured). Accent as a NON-TEXT colour on a surface (switch fill, slider fill, progress) is not guaranteed 3:1 for arbitrary accents (yellow #FFB900 on white is 1.72); those controls carry a second cue (position, label, UIA state).

### 1.4 Native lightweight keys (end of each theme dictionary)

WinUI templates read these. Guard 7 checks each key exists in the restored `generic.xaml`; a missing key is not added.

```
 TextBox / SearchBox (Noto template draws its own ring; keys keep unstyled TextBox consistent)
   TextControlBorderBrush            -> BorderControlBrush      HC BorderSubtleBrush (WindowText)
   TextControlBorderBrushPointerOver -> TextSecondaryBrush      HC BorderFocusBrush
   TextControlBorderBrushFocused     -> BorderControlBrush      [FIX: the two-tone ring does the focus; HC same]
   TextControlBorderBrushDisabled    -> BorderSubtleBrush       HC TextDisabledBrush
   TextControlSelectionHighlightColor-> Light/Dark StaticResource SystemAccentColor; HC SystemColorHighlightColor
   placeholder stays TextSecondary (WCAG 1.4.3)
 ComboBox
   ComboBoxBorderBrush -> BorderControlBrush
   ComboBoxBackgroundPointerOver -> ControlFillHoverBrush; Pressed -> ControlFillPressedBrush (HC unchanged)
   ComboBoxDropDownBackground -> SurfaceFloatingBrush; ComboBoxDropDownBorderBrush -> BorderElevatedBrush
   ComboBoxItemBackgroundPointerOver -> ControlFillHoverBrush; Pressed -> ControlFillPressedBrush
   ComboBoxItemBackgroundSelected / SelectedPointerOver / SelectedPressed / SelectedUnfocused -> ControlFillSelected / SelectedHover / Pressed / Selected
 ToggleSwitch (stock template)
   KnobFillOn -> TextOnAccentBrush (HC HighlightText); KnobFillOnPointerOver / Pressed -> TextOnAccentBrush (HC ButtonText, Colors.xaml:564-565 on track is ButtonFace)
   KnobFillOnDisabled -> TextDisabledBrush; FillOnDisabled -> ControlFillSelectedBrush (Color alias if guard 7 says it animates as a colour)
   [FIX] Dark OFF-switch hover: FillOff = SurfaceInput = FillOffPointerOver = #2D2D2D (Colors.xaml:189-190). Deliberately unchanged: hover shows through knob and stroke (TextPrimary, :194,:198); Interaction values are pinned. Guard 15.
 Slider
   SliderTrackFill -> BorderControlBrush (HC WindowText); SliderTrackValueFill -> AccentFillBrush
   SliderThumbBackground (+PointerOver/Pressed) -> AccentFillBrush / AccentFillHoverBrush / AccentFillPressedBrush; SliderOuterThumbBackground -> SurfaceInputBrush
   Disabled: value fill and thumb -> TextDisabledBrush; track -> BorderSubtleBrush
 MenuFlyout
   Presenter background -> SurfaceFloatingBrush; border -> BorderElevatedBrush; MenuFlyoutPresenterThemePadding -> MenuPresenterPadding; MenuFlyoutItemThemePadding -> MenuItemPadding (aliases in Tokens.xaml)
   Item background PointerOver -> ControlFillHoverBrush; Pressed -> ControlFillPressedBrush
   Item foreground TextPrimary; PointerOver/Pressed InteractionText; Disabled TextDisabled; same three for KeyboardAcceleratorText with TextSecondary at rest
   MenuFlyoutSeparatorBackground -> BorderSubtleBrush
   (item radius stays WinUI's 4 inside the 8 presenter; do not override global radius keys)
 Tooltip
   ToolTipBackground -> SurfaceFloatingBrush; Foreground -> TextPrimaryBrush; Border -> BorderElevatedBrush; ToolTipContentThemePadding -> TooltipPadding
 ScrollBar (if #335's custom template merged keep it, repoint colours only)
   Thumb -> BorderControlBrush; PointerOver -> TextSecondaryBrush; Pressed -> TextPrimaryBrush; Disabled -> TextDisabledBrush; track -> ControlFillBrush; track stroke -> BorderSubtleBrush
 ProgressBar / ProgressRing
   Foreground -> AccentFillBrush; Background -> Light/Dark ControlFillSelectedBrush, HC BorderControlBrush; Border -> BorderSubtleBrush; NotoProgressRingStyle Foreground AccentFillBrush; sizes IconSize inline, ControlHeightCompact standalone
```

### 1.5 `Generic.xaml`
Merge `Styles/Fields.xaml` and `Styles/Controls.xaml` (the resolution guards read the closure from `Generic.xaml`).

### 1.6 Deliberately NOT themeable [FIX adds validation]
`ControlFill*`, `ControlSelectedBorder`, `BorderControl`, `BorderElevated`, `DangerFill*`, `TextOnDanger*`, and hook-computed `TextOnAccent*`/`AccentFillHover/Pressed`. Listed in a `NotThemeable` array in `ThemeGuardTests`. Themeable by alias: `AccentFill`, `SurfaceFloating`, `TextDangerActive`.
They sit on themeable surfaces, so the colour domain must add ThemePalette validation: BorderControl vs card and background >= 3:1; danger vs card >= 4.6. Until then ControlFamily contrast guards cover built-in Light/Dark only; ADR-023 says so.

---

## 2. Buttons (`Styles/Buttons.xaml`)

### 2.1 Styles
```
 PrimaryButtonStyle            PrimaryButtonTemplate           FontWeightEmphasis
 SecondaryButtonStyle          ButtonTemplate  Bg ControlFill, Border BorderSubtle
 SubtleButtonStyle             ButtonTemplate  Bg Transparent, Border Transparent
 IconButtonStyle               BasedOn Subtle, W=H=ControlHeightCompact, Padding 0, RadiusInner
 ToggleIconButtonStyle         ToggleButton, ToggleButtonTemplate, as Icon
 DestructiveButtonStyle        DestructiveButtonTemplate       FontWeightEmphasis
 DestructiveQuietButtonStyle   DestructiveQuietButtonTemplate, Foreground TextDanger, Bg ControlFill, Border BorderSubtle
 SettingActionButtonStyle      BasedOn Secondary, MinWidth SettingActionMinWidth, HorizontalAlignment Right
 FoldPillButtonStyle           BasedOn Secondary, Caption, PillPadding, RadiusPill (kept)
```
Common: `MinHeight=ControlHeightCompact` (replaces `MinHeight=0` + InputPadding, Buttons.xaml:41-44; was about 38), `MinWidth=0`, `Padding=ButtonPadding`, `CornerRadius=RadiusControl`, `BorderThickness=BorderThicknessSubtle`, Body font, `UseSystemFocusVisuals=False`, centred.

Aliases kept one release, placed AFTER the new style (define-before-use): `FolderPaneButtonStyle`->Secondary, `HeaderButtonStyle`->Icon, `HeaderToggleButtonStyle`->ToggleIcon, `SettingButtonStyle`->SettingAction, `SettingSubtleButtonStyle`->Subtle.
[FIX] Pinning guards edited in the same PR: `AboutGuardTests.cs:89`, `DockModeGuardTests.cs:160`, `ColorSwatchGuardTests.cs:35` (unchanged), `SettingsSurfaceGuardTests.cs:801` and `:809` (allow-list), `WelcomeGuardTests.cs:140`. Aliases keep XAML strings valid; views migrate in the Settings PR; aliases then deleted.

### 2.2 States
```
 state        Secondary/Subtle/Icon                    Primary                                  Destructive                              DestructiveQuiet
 Normal       Bg ControlFill (Subtle transparent)      Bg AccentFill, fg TextOnAccent           Bg DangerFill, fg TextOnDanger           Bg ControlFill, fg TextDanger
              border BorderSubtle (Subtle transparent) border AccentFill                        border DangerFill                        border BorderSubtle
 PointerOver  ControlFillHover, InteractionText        AccentFillHover, TextOnAccentActive      DangerFillHover, TextOnDangerActive      ControlFillHover, TextDangerActive
 Pressed      ControlFillPressed, InteractionText      AccentFillPressed, TextOnAccentActive    DangerFillPressed, TextOnDangerActive    ControlFillPressed, TextDangerActive
 Disabled     fg TextDisabled only (shape kept, BTN-1); Primary/Destructive: Bg ControlFill, border BorderSubtle, fg TextDisabled
 Focused      two-tone FocusRing opacity 1 (keyboard); PointerFocused empty in every button template
```
HC: Secondary hover Highlight/HighlightText; Primary rest Highlight/HighlightText, hover ButtonFace/ButtonText; Destructive same plus verb and SemiBold.

### 2.3 Template skeleton
Four templates (`ButtonTemplate`, `PrimaryButtonTemplate`, `DestructiveButtonTemplate`, `DestructiveQuietButtonTemplate`) share one skeleton:
```xml
<ControlTemplate x:Key="PrimaryButtonTemplate" TargetType="Button">
  <Grid x:Name="Root" Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}"
        BorderThickness="{TemplateBinding BorderThickness}" CornerRadius="{TemplateBinding CornerRadius}">
    <Grid.BackgroundTransition><BrushTransition Duration="0:0:0.083" /></Grid.BackgroundTransition>
    <ContentPresenter x:Name="Content" Padding="{TemplateBinding Padding}" Content="{TemplateBinding Content}"
        ContentTemplate="{TemplateBinding ContentTemplate}" Foreground="{TemplateBinding Foreground}"
        HorizontalAlignment="{TemplateBinding HorizontalContentAlignment}" VerticalAlignment="{TemplateBinding VerticalContentAlignment}" />
    <Border x:Name="FocusRing" BorderBrush="{ThemeResource BorderFocusBrush}" BorderThickness="{StaticResource BorderThicknessFocus}"
            CornerRadius="{TemplateBinding CornerRadius}" Opacity="0">
      <Border BorderBrush="{ThemeResource BorderFocusInnerBrush}" BorderThickness="{StaticResource BorderThicknessFocusInner}"
              CornerRadius="{TemplateBinding CornerRadius}" />
    </Border>
    <!-- CommonStates + FocusStates as today, values from 2.2 -->
  </Grid>
</ControlTemplate>
```
Style sets Background and BorderBrush `AccentFill`, Foreground `TextOnAccent`.

### 2.4 Toggle icon (BTN-9, D13)
```
 Normal             transparent, TextPrimary
 PointerOver        ControlFillHover, InteractionText
 Pressed            ControlFillPressed, InteractionText
 Checked            ControlFillSelected, Content.Foreground SelectionIndicatorBrush, Root.BorderBrush ControlSelectedBorder   [FIX border]
 CheckedPointerOver ControlFillSelectedHover, same glyph, same border
 CheckedPressed     ControlFillPressed, same glyph, same border
 CheckedDisabled    ControlFillSelected, TextDisabled, same border
```
[FIX] In HC, Checked = Highlight + WindowText outline; hover = Highlight only, so on and hover differ. Search header button becomes a `ToggleButton` bound to "search surface open" (D-M3). With a grey accent, fill step and UIA Toggle state still carry "on".

### 2.5 Sizes, a11y
32 high; icon 32x32 with 16px glyph. Every icon-only button has `AutomationProperties.Name` AND `ToolTip` (guard 8); chord tooltip also `AcceleratorKey`. Primary in a sheet: `IsDefault`; Escape = Cancel.

---

## 3. Fields (`Styles/Fields.xaml`, new) [FIX focus]

`FieldTextBoxStyle` (replaces `FolderNameInputStyle`, old key aliased): `MinHeight=ControlHeightCompact`, `Padding=FieldPadding`, `CornerRadius=RadiusControl`, `Background=SurfaceInput`, `BorderBrush=BorderControl`, `BorderThickness=BorderThicknessSubtle`.

States: Rest border BorderControl 1px. Hover border TextSecondary. Focused: the two-tone `FocusRing` overlay (outer BorderFocus 2px + inner BorderFocusInner 1px, no layout shift); the ring covers the 1px border so weight goes 1 to 2px as the non-colour cue; fill unchanged. Disabled: fill SurfaceSidebar, border BorderSubtle, text TextDisabled. HC: BorderFocus maps, border WindowText. Why not an accent ring: an arbitrary accent fails 3:1 (yellow 1.72 on white).

```xml
<ControlTemplate x:Key="FieldTextBoxTemplate" TargetType="TextBox">
  <Grid x:Name="Root" MinHeight="{TemplateBinding MinHeight}">
    <Border x:Name="Field" Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}"
            BorderThickness="{TemplateBinding BorderThickness}" CornerRadius="{TemplateBinding CornerRadius}">
      <Grid ColumnSpacing="{StaticResource SpaceS}" Padding="{TemplateBinding Padding}">
        <Grid.ColumnDefinitions><ColumnDefinition Width="*"/><ColumnDefinition Width="Auto"/></Grid.ColumnDefinitions>
        <ScrollViewer x:Name="ContentElement" HorizontalScrollMode="Disabled" VerticalScrollMode="Disabled"
                      HorizontalScrollBarVisibility="Hidden" VerticalScrollBarVisibility="Hidden" IsTabStop="False"
                      VerticalAlignment="Center" AutomationProperties.AccessibilityView="Raw" />
        <TextBlock x:Name="PlaceholderTextContentPresenter" Text="{TemplateBinding PlaceholderText}"
                   Foreground="{ThemeResource TextControlPlaceholderForeground}" IsHitTestVisible="False" VerticalAlignment="Center" TextWrapping="NoWrap" />
        <Button x:Name="DeleteButton" Grid.Column="1" Style="{StaticResource FieldClearButtonStyle}" Visibility="Collapsed" IsTabStop="False" AutomationProperties.Name="Clear" />
      </Grid>
    </Border>
    <Border x:Name="FocusRing" BorderBrush="{ThemeResource BorderFocusBrush}" BorderThickness="{StaticResource BorderThicknessFocus}"
            CornerRadius="{TemplateBinding CornerRadius}" IsHitTestVisible="False" Opacity="0">
      <Border BorderBrush="{ThemeResource BorderFocusInnerBrush}" BorderThickness="{StaticResource BorderThicknessFocusInner}" CornerRadius="{TemplateBinding CornerRadius}" />
    </Border>
    <!-- CommonStates: Normal, PointerOver (Field.BorderBrush=TextControlBorderBrushPointerOver), Disabled (Field.Background, border, ContentElement.Foreground), Focused (FocusRing.Opacity=1). ButtonStates: ButtonVisible/ButtonCollapsed. Take exact part and state names from the stock template in the restored generic.xaml. -->
  </Grid>
</ControlTemplate>
```
`SearchBoxStyle` (BasedOn FieldTextBoxStyle, `SearchBoxTemplate`): plus leading magnifier `FontIcon` (`IconSize`, TextSecondary, `AccessibilityView=Raw`) and `FieldClearButtonStyle` (Subtle role, `ControlHeightSmall` square, `RadiusInner`, 12px glyph) when text exists. UIA: box "Search", clear "Clear search". Escape clears, second press closes (SearchPage.xaml.cs). D4 overline and result typography belong to the type domain.

## 4. ComboBox (no template)
`SettingComboBoxStyle`: `MinHeight=ControlHeightCompact`, `CornerRadius=RadiusControl`, `MinWidth=SettingChoiceMinWidth`. Border, hover and drop-down come from 1.4. Keyboard focus = system focus visual, already mapped to the two-tone ring (`Colors.xaml:154-155`). Moving 2-3-choice ComboBoxes to Segmented is a Settings-page edit.

## 5. SegmentedControl (`Styles/Controls.xaml`, new) [FIX mechanism]
`RadioButtons` (one-of-N, arrow keys, UIA radio group). Only for 2-3 short choices.
```xml
<Border Style="{StaticResource SegmentedTrackStyle}">  <!-- ControlFill, BorderControl 1px, RadiusControl, SegmentedPadding, Height ControlHeightCompact -->
  <RadioButtons Style="{StaticResource SegmentedStyle}" MaxColumns="3" AutomationProperties.Name="{setting name}">
    <RadioButtons.Resources>
      <!-- generated RadioButtons take an IMPLICIT style; RadioButtons has no ItemContainerStyle -->
      <Style TargetType="RadioButton" BasedOn="{StaticResource SegmentRadioButtonStyle}" />
    </RadioButtons.Resources>
  </RadioButtons>
</Border>
```
`SegmentRadioButtonStyle` template parts: `Root` (Transparent, `RadiusInner`, MinWidth `ControlHeightCompact`, BackgroundTransition 83 ms), `Thumb` (Border, Opacity 0), `Content` (Padding `ButtonPadding`, centred), `FocusRing` (two-tone, `RadiusInner`).
States: PointerOver Root=ControlFillHover + InteractionText; Pressed Root=ControlFillPressed; Disabled TextDisabled; Checked `Thumb.Opacity=1`, `Thumb.Background=ControlFillSelected`, `Thumb.BorderBrush=ControlSelectedBorder`, Content=InteractionSelectedText; Focused ring on, PointerFocused empty. HC: Highlight/HighlightText with WindowText edge. Weight never changes on selection. Code-behind keeps `SelectedIndex`/`SelectionChanged`; `x:Name` ids stay.

## 6. Key cap and shortcut recorder (S10, BTN-7)
`KeyCapStyle` (Border): ControlFill, BorderSubtle, `KeyCapBorderThickness`, `RadiusInner`, MinWidth/Height `ControlHeightSmall`, `KeyCapPadding`. `KeyCapTextStyle`: Caption, `FontWeightEmphasis`, TextPrimary, centred (14.34 Light / 10.47 Dark). Static: `StackPanel` Spacing `SpaceXS`, chips `AccessibilityView=Raw`, parent named "Show and hide shortcut, Ctrl+Alt+N. Select to change it." (`HotkeyRebindGuardTests.cs:191`; keep).

`ShortcutRecorderStyle` (ToggleButton; `IsChecked` = recording; the click handler assigns it explicitly): Bg ControlFill, border BorderControl, MinHeight `ControlHeightCompact`, MinWidth `ShortcutRecorderMinWidth`, `RadiusControl`.
```
 Normal    field rest; PointerOver border TextSecondary, Bg ControlFillHover
 Checked   Bg SurfaceInput, border ControlSelectedBorder, two-tone ring ON while recording; content TextBlock "Press the new shortcut..." (Caption, TextSecondary)
 Focused   two-tone FocusRing (keyboard); PointerFocused empty
 Disabled  TextDisabled, chips TextDisabled
```
C#: `SettingsPage.xaml.cs` ~556-591 `$"{shown}   Change"` becomes `KeyCaps.For(chord)`; ~627 "Press the new shortcut..." becomes the recording TextBlock plus `IsChecked = true`. Names, `SetName`, `HelpText`, status text, ids unchanged. Row merge rides with S2/S3.

## 7. List row and nav item (S8)
`ListRowTemplate` keeps states and pill; adds only `Grid.BackgroundTransition` 83 ms. Rows keep `Interaction*` (sidebar only, pinned). Pill + fill + HC Highlight stay the selection contract (`A_list_row_has_every_state_and_only_selection_shows_the_pill`).
`SettingsNavRowStyle` BasedOn `FolderRowStyle`: StackPanel Spacing `IconLabelSpacing`, `FontIcon` (`IconSize`, no foreground set so row text colour applies) + Body TextBlock; height 20 + `FolderRowPadding` 16 = 36. Glyphs General E713, Sidebar E700, Appearance E790, Editor E70F, Shortcuts E765, Data E8B7, About E946 (literals until P3 #378). Rail Bg `SurfaceWindowBrush` + 1px `BorderSubtle` right edge. Icon `AccessibilityView=Raw`; item named by page name.
Not done: coloured icon tiles and solid-accent selected row (hue-dependent, lose the HC pill, bypass the themeable selected key).

## 8. Menus, tooltip, scroll bar, progress
- Menu look = 1.4 keys; hover is visible in Dark.
- Icons/danger without touching call sites: `MenuItem()` (MainWindow.xaml.cs:2505) consults `src/Noto.Windows/MenuGlyphs.cs` (`Glyph(text)`, `IsDanger(text)`). Give every item in a menu its glyph or none. Danger ("Move to the Recycle Bin", "Delete", folder equivalent): rest `TextDangerBrush`, hover/pressed `TextDangerActiveBrush`, set via `item.Resources` keys `MenuFlyoutItemForeground`, `...PointerOver`, `...Pressed`, brushes read from the active theme dictionary by `NotoTheme.Brush(ElementTheme, key)` (never `Application.Resources`, the #269 trap). Disabled uses TextDisabled. [FIX] Guard: every registry text appears in a `MenuItem(` call.
- Danger rows last after a separator. Group captions and swatch row are another domain.
- Tooltips: keys only; one sentence; chord in parentheses; never the only carrier of a name.
- Scroll bar/progress: keys only; confirm once in the harness with "Animation effects" off.

---

## 9. Guards

In `DesignSystemGuardTests.cs` (amend) or new `ControlFamilyGuardTests.cs`. Helper `Over(top ARGB, under)`; reuse `ThemeColor.Contrast` (`Noto.Core/Themes/ThemeColor.cs:64`).

1. `Every_theme_defines_exactly_the_same_keys` (existing): every new key exists in Light, Dark, HC.
2. AMEND `Hover_and_press_set_the_text_that_belongs_on_their_fill_in_every_template`: table by template. Button/Toggle/Segment: `ControlFillHover/Pressed` + `InteractionTextBrush`; Primary: `AccentFillHover/Pressed` + `TextOnAccentActiveBrush`; Destructive: `DangerFillHover/Pressed` + `TextOnDangerActiveBrush`; DestructiveQuiet: `ControlFill*` + `TextDangerActiveBrush`. Unlisted template fails.
3. AMEND `Every_control_template_draws_the_two_tone_focus_ring_for_keyboard_focus_only`: every template needs the two-tone `FocusRing`, `Focused` -> opacity 1. `PointerFocused` empty for all except `TextBox` templates, which need the ring on in `Focused` (pointer focus included). [FIX: no accent-ring exemption]
4. AMEND `Text_and_the_focus_ring_meet_WCAG...`: `TextOnDanger` on three `DangerFill*` at 4.5; `DangerFill` vs sidebar/card 3; `BorderControl` vs sidebar, window, card, input and vs ControlFill over card 3; `TextPrimary` on five `ControlFill*` over sidebar/card/window 4.5; `TextSecondary` on rest/hover 4.5; `TextDanger` on five at 4.5 (if Dark fails, `ControlFillPressed` 0x20 -> 0x1F); `BorderFocus` on composited `ControlFill` 3; [FIX] consecutive ladder steps >= 1.05.
5. NEW `Every_field_template_has_the_parts_the_framework_needs_and_a_control_border`: border `BorderControlBrush`; parts `ContentElement`, `PlaceholderTextContentPresenter`, `DeleteButton`, `ButtonStates`; ring per guard 3. [FIX]
6. AMEND `No_view_or_component_style_carries_a_literal_visual_value` (`:598`): allow `Duration` only on `BrushTransition`, only `0:0:0.083`.
7. AMEND `Every_key_a_native_template_animates_as_a_colour...`: add the 1.4 ToggleSwitch keys to `restyled`. NEW `Native_control_keys_set_by_Noto_exist_in_the_framework_template`: every 1.4 key appears in the restored `generic.xaml`.
8. NEW `Icon_only_buttons_have_a_name_and_a_tooltip`; AMEND the accessible-name guard to include `Slider`, `RadioButtons`, `RadioButton`.
9. NEW `Disabled_buttons_keep_their_shape`: no Disabled state sets a border to a text brush; Primary/Destructive Disabled set `ControlFillBrush`, `BorderSubtleBrush`, `TextDisabledBrush`.
10. NEW `High_contrast_maps_the_new_roles_to_the_system_palette`: `AccentFill`=Highlight, `AccentFillHover/Pressed`=ButtonFace, `TextOnAccent`=HighlightText, `TextOnAccentActive`=ButtonText, `DangerFill*` likewise, `ControlFillHover/Pressed/Selected/SelectedHover`=Highlight, [FIX] `ControlSelectedBorder`=WindowText, `TextDangerActive`=HighlightText, `BorderControl`=WindowText; no literal `Color` in HC.
11. AMEND `A_light_or_dark_brush_carries_its_colour_as_a_literal...`: accent array gains `AccentFillHoverBrush`, `AccentFillPressedBrush`; `ControlSelectedBorder` is a literal pair.
12. NEW `Segmented_and_recorder_use_the_styles`: Mode/Side are `RadioButtons` with `SegmentedStyle` and the implicit RadioButton style; recorders use `ShortcutRecorderStyle` with Name/HelpText; ComboBoxes use `SettingComboBoxStyle`; settings action Buttons use `SettingActionButtonStyle`/`DestructiveQuietButtonStyle`/`SubtleButtonStyle` (old aliases accepted until removed); `Settings_controls_follow_the_right_edge_widths`.
13. NEW `One_primary_per_surface_and_destructive_only_in_a_confirm`.
14. Core `AccentTextTests` [FIX]: for the grey ramp 0x00-0xFF step 8 plus saturated blue, yellow, orange, graphite, near-white, near-black (include #585858), Text/Hover/Pressed give >= 4.5 against each fill. `ThemeGuardTests`: `AccentFillHoverBrush`/`AccentFillPressedBrush` NOT in `BrushTargets`; `NotThemeable` list matches 1.6.
15. NEW `Dark_off_switch_hover_is_carried_by_knob_and_stroke` [FIX]: `ToggleSwitchKnobFillOffPointerOver` and `ToggleSwitchStrokeOffPointerOver` resolve to TextPrimary in Light and Dark.
16. Harness once per theme: focus visible on each role and field; Dark hover visibly differs from rest on sidebar, card, input, flyout; HC screenshots of five roles, field focus, segmented selected vs hovered, toggle checked vs hovered, menu with danger item; accent set to #585858 and yellow, Primary label readable.

## 10. Order of work
1. Tokens + Colors + AccentText + hook (no visible change): 1.1-1.6; guards 1, 4, 10, 11, 14, 15.
2. Buttons: 2.1-2.5, aliases, guard edits in 2.1; guards 2, 3, 6, 8, 9, 13.
3. Fields, ComboBox, Tooltip, Scroll, Progress: sections 3, 4, 8 keys; guards 5, 7.
4. Segmented, key caps, recorder, nav rail: sections 5-7; guard 12.
5. Menu icons + danger (C#): section 8.

## 11. Audit coverage
BTN-1 (guarded), BTN-2/DS-11/D9 (roles, ladder), BTN-4 (two-tone ring everywhere; ADR text updated), BTN-6 (field ring, selection key, placeholder), BTN-7/S10 (key caps, recorder), BTN-9/D13 (accent glyph, distinct selected-hover/pressed, outline), BTN-10 (DestructiveQuiet vs Destructive), BTN-11 (right-edge widths; Theme row = ComboBox + `Theme files` row with Install (Secondary), Show in Explorer (Subtle), Remove (DestructiveQuiet), Spacing `SpaceS`), D4, D5, D6, S5, S8, DS-14.

## 12. Deliberately NOT done
- A fixed brand accent (2026-10-19 amendment; #368 is the candidate). Accent as non-text fill is not guaranteed 3:1 for arbitrary accents; every accent-only cue has a second cue.
- Accent-coloured focus ring (fails 1.4.11 for light accents); two-tone ring everywhere.
- Dimmer placeholder (needs 4.5). Raising Dark TextDisabled (exempt; 2:1 theme rule).
- 3:1 borders on buttons (label + fill identify them).
- Custom elevation tokens (DS-05 is the surface domain).
- Changing `Interaction*` values or the Dark off-switch hover fill (pinned; knob/stroke carry it).
- Replacing every 2-3 item ComboBox: only listed ones.
- ThemeSwitch/CheckBox restyle (CheckBox at SearchPage.xaml:50 gets `TextControl`-style keys when its domain lands), empty states, toast, confirm sheet layout, type ramp, title bar: other domains.
- Coloured nav icon tiles and solid-accent selected row (section 7).

## 13. ADR edits in the same PRs
ADR-011: rule 4 "ONE button role" replaced by the section 0 table; Focus section: "every control, fields included, shows the two-tone ring; fields also change border weight"; token table gains control ladder, `ControlSelectedBorder`, `BorderControl`, Accent/Danger fills. ADR-023: not-themeable list (1.6), validation requirement, AccentFills hook. Update header comments of Buttons.xaml, Tokens.xaml ("absent groups" list), Settings.xaml.