# Composed components and icons: build spec (corrected)

Scope: audit S2, S3, S4, S11, D3, D7, D8, D10, D12 (header and footer only), D14, DS-08, DS-14 (captions only; segmented control is not here). Read-only design. Every ratio was recomputed with node (WCAG 2.x, alpha composited where noted). Code facts were checked against `D:\my-quests\side-projects\Noto\.worktrees\v04-386`.

## 0. Decisions

| # | Decision | Why | Not chosen |
|---|---|---|---|
| 1 | Composed components are **C# templated controls in `Noto.UI`** (`src/Noto.UI/Controls/*.cs`), default styles in per-control `Styles/*.xaml` merged by `Themes/Generic.xaml` (which today merges Tokens, Colors, Buttons and the row/pane styles, not Settings.xaml). Every dictionary merges what it consumes (ADR-011 rule 6) | Built once, reused (rule 5); a gallery (P7) can use them; a plain Style cannot add Header/Description/Content slots | CommunityToolkit SettingsCard: new dependency, own focus ring and about 20 theme keys |
| 2 | ADR amendment in `docs/decisions/ADR-011-design-system.md` (new rule: Noto.UI may hold presentation-only controls; no domain, no other Noto reference) plus the `src/Noto.UI/Noto.UI.csproj:3-13` comment, which today says XAML only | csproj and ADR disagree otherwise | Fallback in section 12 |
| 3 | **One confirmation mechanism**: a restyled `ContentDialog` behind `Confirmation.AskAsync` | Settings window has no drawer for an inline sheet; modality, Esc/Enter, focus trap and announce are free | Inline sheet (two mechanisms) |
| 4 | Toast is a **true inverse**: dark pill on Light, light pill on Dark, five Inverse roles plus a chip border and an inverse focus pair | Must be readable on any drawer fill. A dark-grey Dark pill fails: #404040 is 1.33:1 on the Dark card and 1.57:1 on the sidebar, and no grey that keeps chip text 4.5:1 reaches 3:1 either | Reusing SurfaceCard |
| 5 | Settings rows have **no hover or pressed fill**; controls own their states | A row is not interactive; no fill means no corner bleed on the rounded card | Clickable row (no consumer, rule 4) |
| 6 | Icons: system font `Segoe Fluent Icons, Segoe MDL2 Assets`, one `x:String` per role | Plan D2; a spike decides bundling | Bundling now |

## 1. Icon registry (plan P3, #378)

### 1.1 Files and keys
`src/Noto.UI/Tokens/Icons.xaml` (new, no colours; merged by every consumer and by Generic.xaml). Guards that scan `Tokens/` must accept it (it holds only `FontFamily`, `x:Double`, `x:String`, `StaticResource` aliases).

```xml
<FontFamily x:Key="FontFamilyIcon">Segoe Fluent Icons, Segoe MDL2 Assets</FontFamily>
<x:Double x:Key="IconSizeSmall">12</x:Double>   <!-- recent-folders chevron, Notice icon -->
<x:Double x:Key="IconSizeDisplay">32</x:Double> <!-- EmptyState only -->
<x:String x:Key="IconSearch">&#xE721;</x:String> ...
```
`IconSize` 16 stays in Tokens.xaml (consumers exist). No `IconSizeLarge` (rule 4). Assumption: Type/Shape domains do not define another icon-size key; if one does, Icons.xaml aliases it.

| Key | Glyph | Replaces |
|---|---|---|
| IconSearch / IconSettings | E721 / E713 | MainWindow header |
| IconPin | E718 | PinToggle, folder-row marker, note pin (4 sites) |
| IconDockRight / IconDockLeft | E90D / E90C (confirmed as the pair at `MainWindow.xaml.cs:1759`) | DockToggle |
| IconFolder E8B7, IconDelete E74D, IconAdd E710, IconBack E72B | | folder row, bin button, footer +, Back x4 |
| IconChevronDown / Up / Right | E70D / E70E / E76C | recent folders, fold, row |
| IconMore E712, IconColor E790, IconFormat E8D2 | | menus, card buttons |
| IconCheckOn / IconCheckOff | E73A / E739 (confirmed `NoteEditorHost.xaml.cs:741`) | task checkbox |
| IconBold E8DD, IconItalic E8DB, IconUnderline E8DC, IconStrikethrough EDE0, IconHighlight E7E6, IconLink E71B, IconCode E943, IconList E8FD | | 8 toolbar icons |
| IconEdit E70F, IconKeyboard E765, IconSave E74E, IconInfo E946, IconError E783 (all five unverified), IconPage E7C3 | | nav, Notice, EmptyState |
| Aliases (`StaticResource`): IconNavGeneral to IconSettings, IconNavSidebar to IconDockRight, IconNavAppearance to IconColor, IconNavEditor to IconEdit, IconNavShortcuts to IconKeyboard, IconNavData to IconSave, IconNavAbout to IconInfo | | settings nav |

### 1.2 Access
- XAML: `<FontIcon Glyph="{StaticResource IconSearch}" Style="{StaticResource IconStyle}"/>`. `Styles/Icons.xaml`: `IconStyle` (FontFamily `FontFamilyIcon`, FontSize `IconSize`, `AutomationProperties.AccessibilityView="Raw"`), `IconSmallStyle`, `IconDisplayStyle` (Foreground `TextSecondaryBrush`). **No Foreground on `IconStyle`**: an icon inherits its host's text colour so hover, pressed and High Contrast pairing hold (same rule as `FolderRowCountStyle`).
- C#: `public static class Icons` in `Noto.UI/Controls/Icons.cs`, one `const string` per XAML key. Replaces raw private-use chars, `(char)0xE..` casts and `SymbolIcon`.
- An icon-only button carries its Name and ToolTip once.

### 1.3 States
Icon follows its host. Disabled: host `TextDisabledBrush` (#9A9A9A on card is 2.81:1, exempt as disabled). HC: font glyph in text colour; never emoji or bitmap.

### 1.4 Guards (new `ComponentGuardTests`)
- `Icons_registry_is_one_string_per_role...`: every `Icon*` `x:String` is one PUA char (E000-F8FF), present in `tests/.../IconCodepoints.txt` (codepoints in BOTH fonts, **generated from a font-table dump in the first PR**, which also settles the unverified rows). Duplicate glyphs across non-alias keys fail unless allow-listed by name.
- `No_glyph_literal_outside_the_registry`: scans `src/Noto.Windows/*.xaml` for `Glyph="` not starting `{StaticResource Icon`, `*.cs` for `\uE`/`\uF`, `(char)0xE/0xF`, `SymbolIcon`. Rewrites in the same change every test that pins a literal: `DesignSystemGuardTests.cs:250-251` (`"\uE718"`), `VisualRefreshGuardTests.cs:79,115`, **`ImageGuardTests.cs:180` (`new SymbolIcon(Symbol.Save)`)**.
- `Icons_cs_constants_equal_the_xaml_strings`.

## 2. New tokens

### 2.1 `Tokens.xaml` (theme-invariant)
| Key | Value | Role |
|---|---|---|
| SettingRowPadding | `16,12,16,12` | row inner padding (SpaceL, SpaceM) |
| SettingRowMinHeight | 48 | 12+20+12 = 44 lifted to 48 so a 32px ComboBox never changes row height; two-line row 12+20+4+16+12 = 64 |
| BorderThicknessDivider | `0,1,0,0` | row hairline |
| SettingsContentMaxWidth | 640 | page measure (S11) |
| SettingsCaptionMargin | `16,0,16,8` | caption inset = row text inset |
| ToastDismissSeconds | 8 | auto dismiss for a toast with an action (WCAG 2.2.1 leaves room; 5 s was too short for assistive tech) |
| SettingsNavWidth | **GridLength** 196, provisional | was 168 (`Tokens.xaml:108`, a GridLength); add IconSize+IconLabelSpacing 28; harness-measure "Appearance", update the comment |

`GroupPadding` stays while `WelcomePage.xaml:59` uses `SettingsGroupStyle`; the Card domain removes both.

### 2.2 `Colors.xaml`, all three dictionaries, Color AND Brush entries
Light and Dark brush is a literal equal to its Color entry (held by `A_light_or_dark_brush_carries_its_colour_as_a_literal...`). Role group **Inverse**, **not themeable by design** (ADR-023 recolours only the existing palette keys; a theme must not be able to make Undo unreadable).

| Key (`...Color` and `...Brush`) | Light | Dark | HighContrast |
|---|---|---|---|
| SurfaceInverse | #2B2B2B | #EBEBEB | SystemColorWindowColor |
| TextInverse | #F5F5F5 | #1A1A1A | SystemColorWindowTextColor |
| TextInverseHover | #F5F5F5 | #1A1A1A | SystemColorHighlightTextColor |
| InteractionInverse (chip rest) | #26FFFFFF | #14000000 | SystemColorWindowColor |
| InteractionInverseHover (chip hover, pressed) | #40FFFFFF | #26000000 | SystemColorHighlightColor |
| InteractionInverseBorder (chip border) | #00000000 | #00000000 | SystemColorWindowTextColor |
| BorderFocusInverse | #FFFFFF | #1A1A1A | SystemColorWindowTextColor |
| BorderFocusInnerInverse | #B3000000 | #B3FFFFFF | SystemColorWindowColor |

`RowSecondaryOpacity` (`x:Double`, 0.7, HC 1) is a **Colour-domain decision**: if non-colour keys may live in theme dictionaries it goes into each; else it is `Tokens.xaml` 0.7 and the HC value comes from a HighContrast-dictionary override. Either way the all-themes-same-keys guard covers it.

Computed contrast (recomputed):

| Pair | Light | Dark |
|---|---|---|
| TextInverse on SurfaceInverse | 12.99 | 14.60 |
| TextInverse on chip rest (composite #4B4B4B / #D9D9D9) | 8.00 | 12.33 |
| TextInverseHover on chip hover (composite #606060 / #C8C8C8) | 5.77 | 10.40 |
| BorderFocusInverse on SurfaceInverse (needs 3) | 14.16 | 14.60 |
| SurfaceInverse vs sidebar / vs Dark card | 12.76 / n.a. | 13.67 / 11.55 |
| Row secondary text at opacity 0.7: sidebar, hover, pressed, selected, card (L); sidebar, hover, pressed, selected (D) | 6.12, 5.91, 5.42, 5.61, 6.39 | 7.77, 6.87, 6.44, 6.04 |
| TextSecondary on card / sidebar | 6.48 / 5.84 | 5.79 / 6.85 |
| TextSecondary on hover, pressed, selected | 5.39, 4.64, 4.96 | 5.79, 5.31, 4.93 |
| TextDanger on sidebar / card | 5.92 / 6.57 | 8.03 / 6.78 |
| BorderSubtle on card (divider, decorative) | 1.32 | 1.17 (the Borders domain may retune) |

High Contrast: Inverse is Window/WindowText; toast has a 1px `BorderSubtleBrush` (WindowText) edge; the Undo chip has a WindowText border at rest (`InteractionInverseBorder`) and Highlight/HighlightText on hover and pressed. Ratios in HC are the user's.

**Native ContentDialog keys** (lightweight styling, per theme, `StaticResource` aliases like the existing ComboBox block in Colors.xaml): `ContentDialogBackground` to SurfaceCardBrush, `ContentDialogForeground` to TextPrimaryBrush, `ContentDialogBorderBrush` and `ContentDialogSeparatorBorderBrush` to BorderSubtleBrush, and the smoke-layer key (spike: read the exact name from the pinned WinAppSDK generic.xaml) to SurfaceScrimBrush. When the Tokens domain ships `SurfaceFloating`, `ContentDialogBackground` re-points with no component change.

### 2.3 Guards for tokens (`DesignSystemGuardTests`)
- `Every_theme_defines_exactly_the_same_keys` covers all of 2.2.
- `A_light_or_dark_brush_carries_its_colour_as_a_literal...` covers every Inverse brush (alpha literals equal their Color).
- `Text_and_the_focus_ring_meet_WCAG...` gains `TextInverse/SurfaceInverse` 4.5, `BorderFocusInverse/SurfaceInverse` 3, composited `TextInverse` on `Over(InteractionInverse, SurfaceInverse)` 4.5 and `TextInverseHover` on `Over(InteractionInverseHover, SurfaceInverse)` 4.5 (reuse the note-tint compositing helper).
- `High_contrast_pairs_every_highlight_with_highlight_text...`: `InteractionInverseHover` = Highlight with `TextInverseHover` = HighlightText.
- `Every_control_template_draws_the_two_tone_focus_ring...` (DesignSystemGuardTests.cs:637) allows exactly two pairs, the inverse pair only in `ToastActionButtonStyle`.
- `No_view_or_component_style_carries_a_literal_visual_value` (line 590) also scans `src/Noto.UI/Controls/*.cs` for numeric Width/Height/Margin/Thickness literals, empty allow-list.

## 3. SettingRow, SettingsGroup, SettingsPage (S2, S3, S4, S11, DS-14)

### 3.1 `SettingRow : Control`
| Property | Type | Meaning |
|---|---|---|
| Header | string | required, non-empty (guard) |
| Description | object | string shows in the template's named `DescriptionText`; a UIElement shows in `DescriptionElementPresenter` as is (`LaunchAtLoginNote`, `ChangeSideHotkeyChordText`, live-region messages stay elements) |
| Content | object | the one control, right-aligned, vertically centred; `ContentProperty` |
| IsFirst | bool | set by SettingsGroup; hides the top divider |

Not built: action slot, HeaderIcon, click-through (no consumer, rule 4).

Template skeleton (`Styles/Settings.xaml`):
```xml
<ControlTemplate TargetType="ui:SettingRow">
  <Grid x:Name="Root" MinHeight="{StaticResource SettingRowMinHeight}" Padding="{StaticResource SettingRowPadding}" ColumnSpacing="{StaticResource SpaceL}">
    <Grid.ColumnDefinitions><ColumnDefinition Width="*"/><ColumnDefinition Width="Auto"/></Grid.ColumnDefinitions>
    <Border x:Name="Divider" Grid.ColumnSpan="2" VerticalAlignment="Top" BorderBrush="{ThemeResource BorderSubtleBrush}" BorderThickness="{StaticResource BorderThicknessDivider}"/>
    <StackPanel VerticalAlignment="Center">
      <TextBlock x:Name="HeaderText" Text="{TemplateBinding Header}" Style="{StaticResource SettingLabelStyle}"/>
      <TextBlock x:Name="DescriptionText" Style="{StaticResource SettingDescriptionStyle}" Visibility="Collapsed"/>
      <ContentPresenter x:Name="DescriptionElementPresenter" Visibility="Collapsed"/>
    </StackPanel>
    <ContentPresenter x:Name="ControlPresenter" Grid.Column="1" Content="{TemplateBinding Content}" HorizontalAlignment="Right" VerticalAlignment="Center"/>
    <VisualStateManager.VisualStateGroups>
      <VisualStateGroup x:Name="DividerStates"><VisualState x:Name="WithDivider"/>
        <VisualState x:Name="FirstRow"><VisualState.Setters><Setter Target="Divider.Visibility" Value="Collapsed"/></VisualState.Setters></VisualState></VisualStateGroup>
      <VisualStateGroup x:Name="EnabledStates"><VisualState x:Name="Enabled"/>
        <VisualState x:Name="Disabled"><VisualState.Setters>
          <Setter Target="HeaderText.Foreground" Value="{ThemeResource TextDisabledBrush}"/>
          <Setter Target="DescriptionText.Foreground" Value="{ThemeResource TextDisabledBrush}"/>
        </VisualState.Setters></VisualState></VisualStateGroup>
    </VisualStateManager.VisualStateGroups>
  </Grid>
</ControlTemplate>
```
Correction: the original skeleton put the description in a ContentPresenter and set Foreground on it; the explicit Foreground in `SettingDescriptionStyle` defeats inheritance, so the description never dimmed. Description Margin top `SpaceXS` goes on `DescriptionText` and is absent when collapsed.

Code behind (about 50 lines): DPs; `OnApplyTemplate` shows `DescriptionText` or the element presenter by Description type and syncs states; subscribes to the content's `IsEnabledChanged` and maps to `Disabled`, so code that already toggles `IsEnabled` (hotkey recorders, How often) dims label and description. `IsTabStop=false`. Peer `SettingRowAutomationPeer`: `IsControlElementCore` and `IsContentElementCore` false, type Group, so no extra tree node.

**States**: rest no fill; hover/pressed none (deliberate); focus none on the row (the inner control draws its ring); disabled labels `TextDisabled`; selected n/a. **Accessibility**: names stay on the controls (`AutomationProperties.Name`/`HelpText`); no auto-derive from Header (names differ from headers on purpose, and `Every_interactive_control_has_an_accessible_name` reads the XAML source). **Motion**: none.

### 3.2 `SettingsGroup : ContentControl`
API `Caption` (string, optional), `Content` = one `StackPanel Spacing="0"` of rows. Template: root StackPanel (Spacing `SpaceS`): caption TextBlock (`SettingsGroupCaptionStyle`: caption size and line height, `FontWeightEmphasis`, `TextSecondaryBrush`, Margin `SettingsCaptionMargin`, `HeadingLevel="Level3"`), then a Grid of three layers: backplate Border (`SurfaceCardBrush`, `RadiusMedium`), the rows presenter, outline Border (Transparent background, `BorderSubtleBrush`, `BorderThicknessSubtle`, `RadiusMedium`, `IsHitTestVisible=False`). Group padding 0; the row owns padding, so row text inset equals caption inset (16, S11). Code: on `Loaded` and child Visibility change (`RegisterPropertyChangedCallback`) set `IsFirst` on the first Visible row only. Peer Group, Name = Caption.

### 3.3 SettingsPage structure (Settings window #386; frame, title bar and nav selection untouched)
```
SettingsPage (UserControl, AutomationId SettingsRoot)
 +- Grid [Nav 196 | *]  Background SurfaceSidebarBrush, Padding PanePadding
     +- ListView SettingsNav (col 0)  7 ListViewItem, FolderRowStyle, Tag, AutomationProperties.Name kept
     +- ui:Notice SettingsNoticeText (col 1, row 0)  Error
     +- ScrollViewer SettingsScroll (col 1, row 1) Padding ScrollBarGutter
         +- StackPanel MaxWidth SettingsContentMaxWidth, HorizontalAlignment Left
             +- page panel StackPanel Spacing SpaceXL: title (SurfaceTitleStyle, Level2), ui:SettingsGroup x N
```
- `SettingsSectionHeaderStyle` removed; "Importing" and "Export pictures" become captions. `SettingsGroupStyle` on SettingsPage removed; WelcomePage keeps it until the Card domain.
- Nav item content becomes a horizontal StackPanel of `FontIcon` (alias icon, `IconStyle`) and a TextBlock, `Spacing=IconLabelSpacing`. `Tag` and `AutomationProperties.Name` stay.
- **No coloured icon tiles** (DS-08): 7 new roles x 3 themes with no contrast rationale, ignores HC and theme files. Icons are monochrome, follow row text colour.
- Page to group map (rows never reorder, groups inserted between existing rows, so Tab order holds): General Startup / Opening notes; Sidebar Edge / Notification area; Appearance Colours / Note colour / Note text; Editor Writing / Importing; Shortcuts Show and hide / New notes / Search / Window; Data Backups / Move data / Export pictures; About one group, no caption. Row total must equal **64** (grep count of `SettingRowStyle` in SettingsPage.xaml); implementer reconciles per-page counts with a script before the spike rather than trusting the earlier per-page numbers.

### 3.4 Migration without breaking harness ids
Mechanical transform, per page after the spike (2 rows, one group) is green:
```xml
<ui:SettingRow Header="Hide when I click elsewhere" Description="Unless Keep Noto open is on.">
  <ToggleSwitch x:Name="HideOnDeactivationSetting" .../>
</ui:SettingRow>
```
Rules: drop `Grid.Column`; named or multi-child descriptions use `<ui:SettingRow.Description><StackPanel>...` unchanged (`LaunchAtLoginNote`, `OpenStartupAppsButton`, `ChangeSideHotkeyChordText`, `ChangeSideHotkeyRecorderStatus`, `ChangeSideHotkeyMessage`, `DataProgress`); `DataProgress` row keeps `Visibility="Collapsed"` on the SettingRow. Every `x:Name`, handler and `AutomationProperties.*` stays on the same element. Proof: `tests/.../SettingsNames.txt` is the pre-migration x:Name list generated from the current XAML in the same PR (count taken then, not asserted from prose); `Settings_names_are_a_superset_of_the_pre_migration_snapshot`.

Tests to rewrite in the same change: `SettingsSurfaceGuardTests.Every_setting_is_one_row_with_its_control_centred_at_the_right_edge` (line 579) becomes `Every_setting_is_one_SettingRow_in_a_SettingsGroup` (group count and row count from the snapshot; each row has non-empty Header and exactly one control child; template ControlPresenter right/centre); `AboutGuardTests` line 93; the Backup test's `toggle.Parent!.Parent!`; `VisualRefreshGuardTests` line 51 (backplate uses `SurfaceCardBrush`); `Every_element_the_validation_harness_finds_by_automation_id_still_exists` unchanged.

### 3.5 Proof
`Every_group_on_a_multi_group_page_has_a_caption` (non-empty, unique per page); no `SettingsSectionHeaderStyle` and no `Border Style=SettingsGroupStyle` left in SettingsPage.xaml; `Invoke-Settings.ps1` geometry case (control right edge = card right minus 16 +-1px, label left = caption left, dividers between rows); new guard that the SettingRow template has `HeaderText` and `DescriptionText` with Disabled Foreground setters.

## 4. SurfaceHeader (D3, D14)
`SurfaceHeader : Control` used by folder stack, Recycle Bin, Search, Welcome and the drawer root header. Properties: Title, TitleAutomationId; BackName, BackAutomationId (empty hides Back; Back is `HeaderButtonStyle` (exists, Buttons.xaml:145) 32px with `IconBack`); ChevronName, ChevronAutomationId (chevron `IconChevronDown`/`IconSmallStyle` sits right after the title, D14); Actions slot; events BackClick, ChevronClick, BackContextRequested; read-only BackButton and ChevronButton for focus and flyout anchoring. Layout: Grid `Auto | Auto | *`, ColumnSpacing `SpaceXS`, Padding `PanePadding`, row height `ControlHeightCompact` so the 28px title never shifts when Back is absent; title `MaxWidth` set in `SizeChanged`. D3: root header shows the surface title, `AppTitleStyle` (FolderPane.xaml:98) is deleted once unused (rule 4). States via `HeaderButtonStyle`; Title has none. Peer Group, Name = Title; ids applied in `OnApplyTemplate` so `BackButton`, `NoteFolderTitle`, `RecentFoldersButton`, `SearchBackButton`, `BinBackButton`, `WelcomeTitle` survive. Guards: `Every_surface_heading_is_a_SurfaceHeader`; the harness-id guard treats `BackAutomationId`, `ChevronAutomationId`, `TitleAutomationId` values as ids.

## 5. EmptyState (D10)
`EmptyState : Control`: Glyph (registry), Title, Hint, ActionContent. Template: centred StackPanel Spacing `SpaceS`, FontIcon `IconDisplayStyle`, Title (`BodyStrongStyle`, **a Type-domain style that does not exist yet; fallback `SettingsSectionHeaderStyle` renamed or an interim style in FolderPane.xaml**), Hint `FolderPaneGuidanceStyle` centred, MaxWidth `ReadingWidth`, Padding `SpaceXL`. Content: `No folders yet` + New folder; `No notes yet` + New note; `The Recycle Bin is empty`; Search no-results stays a Notice. Long sentences (`MainWindow.xaml.cs:446,958`) move to HelpText. Peer Text, Name = Title, HelpText = Hint, not a live region; action button keeps its own Name. `x:Name="BinGuidanceText"` kept (harness contract) until the script moves in the same PR. Guard: `Empty_states_are_EmptyState`.

## 6. Notice
`Notice : Control` replaces TextBlocks styled `FolderPaneNoticeStyle` or live regions (`StatusText`, `NoteStatusText`, `NoteNoticeText`, `NoticeText`, `BinNoticeText`, `SettingsNoticeText`, `SearchStatus`, `AboutStatusText`, `DataStatusText`, recorder status/message). Properties: Text (also the UIA Name), Severity `Info`|`Error` (no Success/Warning: no consumer and status colours do not exist yet), ActionContent. Template: Grid `Auto|*|Auto`, `SpaceS`, no fill/border; FontIcon `IconSmallStyle` (`IconInfo` TextSecondary, `IconError` TextDanger); message caption size. HC: Error text equals WindowText, so the **icon is the non-colour cue** and `ItemStatus="Error"`. Behaviour: Text change while visible, or becoming visible, raises `RaiseNotificationEvent` (Info `ActionCompleted`/`MostRecent`; Error `Important`/`ImportantMostRecent`) with LiveSetting Polite/Assertive. 47 `LiveSetting`/`Announces` attribute lines exist today in `src/Noto.Windows/*.xaml`; guard allow-list shrinks per phase (N1 surfaces, N2 in-row). Existing `NoticeWordingGuardTests`/`FailureWiringGuardTests` read C# text and continue.

## 7. Toast with Undo (D7)
`Toast : Control`, single `ToastHost` last in `WorkspaceContent` (so last tab stop), `Grid.RowSpan` all rows, bottom centre, Margin `SpaceL`, hit-testable only when visible. API `Show(message, actionText, onAction)`, `Dismiss()`, DP `AnimateOpacity` set from `MotionPlan.Animate(system.AnimationsEnabled)`, events `ActionInvoked`, `Dismissed`. Used for delete note, delete folder, file-drop import (replaces `UndoImportButton` MainWindow.xaml:259 and `NoteUndoImportButton` :500), restore from bin. Visual: Border `SurfaceInverseBrush`, `BorderSubtleBrush` edge, `RadiusMedium`, Padding `SpaceL,SpaceS,SpaceS,SpaceS`, MaxWidth `ReadingWidth`, message `TextInverseBrush` up to 2 lines; `ToastActionButtonStyle` (own template: rest `InteractionInverseBrush` with `InteractionInverseBorderBrush`, hover/pressed `InteractionInverseHoverBrush` + `TextInverseHoverBrush`, `RadiusSmall`, `InputPadding`, inverse two-tone ring, keyboard only; disabled n/a). No shadow (Elevation domain's); with the true-inverse Dark pill the fill alone separates it (11.55:1 on the Dark card).
Timer `ToastDismissSeconds` (8): pauses on pointer over or focus inside, Esc dismisses, a new Show replaces. Motion: opacity only, in `MotionSurfaceDuration`, out `ControlFasterAnimationDuration`; `AnimateOpacity=false` is instant. Never takes focus. **There is no drawer-level Ctrl+Z** (the only Z chord is the editor's, `NoteEditorHost.xaml.cs:1077`); do not claim one. Deletes already reach the Recycle Bin, so Undo is a convenience. Accessibility: peer Group, Name = message, `RaiseNotificationEvent`, Polite; Undo button Name "Undo" + noun. Guards: `Inverse_tokens_pass_contrast_with_composited_chips`; `Toast_is_the_only_undo_surface` (and harness ids move to `ToastUndoButton`); `Toast_auto_dismiss_reads_the_token`; `MotionGuardTests.Toast_animates_only_when_motion_is_enabled`.

## 8. Confirmation dialog (D8)
`src/Noto.Windows/Confirmation.cs`: `ConfirmSpec(Title, Message, Detail, ActionText, Destructive)` and `AskAsync(host, spec)` building one `ContentDialog` with `Style = NotoDialogStyle`, `XamlRoot = host.XamlRoot`, `RequestedTheme = host.ActualTheme`, `DefaultButton = Close`. Callers: `RecycleBinPage.xaml.cs:365`, `MainWindow.Links.cs:76`, `SettingsPage.Data.cs:49`, `SettingsPage.Themes.cs:113` (all four are `new ContentDialog` today) and the folder-delete flyout (`MainWindow.xaml.cs:3225`, a Flyout, not a dialog). Primary style `DangerButtonStyle`/`PrimaryButtonStyle` belong to the Buttons domain; until they exist, `FolderPaneButtonStyle`. `Styles/Dialog.xaml` `NotoDialogStyle`: `RadiusMedium`, spacing from `SpaceXL`/`SpaceM`, Title `FontSizeHeading` emphasis, Message Body, Detail caption `TextSecondary`; MinWidth via `ContentDialogMinWidth` alias to a token only if WinUI's default is not already 320. Order stays Primary, Secondary, Close (Windows convention); safety is Cancel as default.
**Existing guards that must be rewritten in the same change** (omitted by the original): `LinkGuardTests.cs:51-53` (regex on `var dialog = new ContentDialog`, `DefaultButton = ContentDialogButton.Close`, `ShowAsync() == Primary`) and `PortabilityGuardTests.cs:56` (`Index(restore, "var confirm = new ContentDialog")`): both become assertions on `AskAsync` call order and `ConfirmSpec` fields (`Destructive`, default Close lives in `Confirmation.cs`). New guards: `No_ContentDialog_is_built_outside_Confirmation`; `Every_confirmation_names_its_action` (ActionText non-empty and not OK/Yes/No); same-keys guard covers the dialog keys.

## 9. Two-line list row and overline headers
Styles over the existing row template. `ListRowTitleStyle` (Body, emphasis, trimming, **no Foreground**), `ListRowSecondaryStyle` (caption 12/16, trimming, `Opacity` from `RowSecondaryOpacity`, **no Foreground**): a secondary line setting `TextSecondaryBrush` would be GrayText on Highlight in HC (the 1.37:1 in `FolderRowCountStyle`'s comment); 0.7 of the inherited colour gives 5.42-6.39 L and 6.04-7.77 D on every row fill, 1 in HC. Overline `ListRowOverlineStyle` caption emphasis `TextSecondaryBrush` (5.84 L / 6.85 D on sidebar, never on a state fill), non-interactive `ListViewItem` (`IsEnabled=false`, Raw view, `HeadingLevel=Level2`). Guard: `Two_line_row_secondary_text_never_sets_a_foreground`.

## 10. D12 footer
`MainWindow.xaml:371-394`: top hairline (`BorderThicknessDivider`, `BorderSubtleBrush`); Recycle Bin text caption size plus `IconDelete`; `+` becomes `IconAdd` with accent foreground only if the Buttons domain ships an accent icon-button, else `SubtleButtonStyle`. Count badge is data work, not here.

## 11. Deliberately NOT done
Inline confirm sheet; Cancel-before-action reorder (WinUI fixes order); coloured nav tiles; Success/Warning severities; SettingRow action slot, clickable row, group footer; SegmentedControl and live preview card (Controls domain); auto-derived control names; themeable Inverse tokens (ADR-023 unchanged); shadows (Elevation domain); CommunityToolkit dependency; bundled icon font; changes to window title bar, `SurfaceTitleStyle`, the list-row template, `SettingSwitchWidth`, `SettingChoiceMinWidth`, recorder logic, `DataProgress`. Each has no consumer (rule 4) or belongs to another domain.

## 12. Order of work (one PR each)
1. ADR-011 amendment (`docs/decisions/ADR-011-design-system.md`), csproj comment, `ComponentGuardTests.Noto_UI_code_is_presentation_only` (Controls/*.cs use only `System*`, `Microsoft.UI*`, `Windows.*`, no `using Noto.*`). Fallback if the amendment is refused: put controls in a new `Noto.UI.Controls` project referencing only WinUI.
2. Icons registry, `Icons.cs`, literal replacement plus pinned-test rewrites; glyph dump spike.
3. Tokens and Inverse colours, all three themes, contrast guards.
4. Spike: SettingRow + SettingsGroup + peers, 2 rows converted; run realised-container check and `Invoke-Settings.ps1` on a frozen build; stop if default-style lookup or the UIA tree differs.
5. Remaining rows page by page; rewrite the tests in 3.4.
6. SurfaceHeader, EmptyState, Notice (N1, N2), Toast, Confirmation (with the Link and Portability guard rewrites), two-line rows.
7. Harness: geometry case, toast and header ids; Light, Dark, HC screenshots of Settings (7 pages), a toast, an empty list, a confirm dialog.
Test each step: `dotnet test tests/Noto.Windows.Tests`, then frozen-build harness cases; `dotnet format --exclude NoteEditorHost.xaml.cs` before push.

## 13. Cross-domain assumptions
- Colours: accepts a non-themeable Inverse group and (maybe) a non-colour `RowSecondaryOpacity` key in theme dictionaries; may retune `BorderSubtle` (Dark dividers 1.17:1).
- Typography: ships `BodyStrongStyle`; owns caption/heading styles reused here.
- Shape/Elevation: `SurfaceFloating`, shadows, any icon-size keys (aliased if clashing).
- Controls/Buttons: `PrimaryButtonStyle`, `DangerButtonStyle`, accent icon button, IconButton (`Glyph`, `Name`, `Tip`); until then `FolderPaneButtonStyle`/`SubtleButtonStyle` fallbacks above.
- Delivery: gallery (P7) hosts these controls; harness scripts update ids in the same PR.

## 14. Self-rating
About 9.3/10 once the named spikes (glyph dump, dialog smoke key, UIA peers, nav width) resolve. Held below 9.7 by: Dark dividers faint until Borders retunes, the five unverified glyphs, two guards (Link, Portability) that need a careful rewrite, and no gallery proving every state in three themes yet.