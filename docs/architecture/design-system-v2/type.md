# Typography spec (Noto design system) - corrected

Scope: type ramp as composed TextBlock styles, families, weights, line heights, tracking, measure, numerals, selection, and how each text role maps to the ramp. Covers audit S7, S9, S13, DS-07, D3, D11, M1, M2 and plan G5.

## Verified base (code)
- Tokens.xaml TYPOGRAPHY block: FontFamilyBody, FontSizeBody 14 / LineHeightBody 20, FontSizeCaption 12 / LineHeightCaption 16, FontSizeHeading 20 / LineHeightHeading 28, FontSizeHeading2 17, FontSizeHeading3 15, FontFamilyCode, FontFamilySymbol, FontWeightRegular, FontWeightEmphasis. Keep ALL: NoteEditorHost.xaml.cs:1121-1123 and MarkdownReadView.cs:201 read Heading/Heading2/Heading3 by key.
- Five-setter text blocks repeat in FolderPane.xaml (lines 30-124: Notice, SurfaceTitle, AppTitle, Guidance, FolderRowCount), Settings.xaml, Buttons.xaml, FolderRow.xaml. Styles dir also has ListRow.xaml and NoteRow.xaml.
- Raw `FontSize=` on TextBlocks: MainWindow.xaml:79-80, RecycleBinPage.xaml:69 (and 68 unstyled), SearchPage.xaml (note rows). MainWindow.xaml:353, 464, 603, 609 are FontIcon, not TextBlock: not governed.
- Heading levels guarded (SettingsSurfaceGuardTests:560-566, 893): 7 Level2 page titles, Level3 only "Importing", "Export pictures", no Level1. Untouched.
- DesignSystemGuardTests:596-625 already forbids literal visual values (FontSize, FontFamily, FontWeight, LineHeight...) in Styles and Views; StaticResource values pass. Generic.xaml merges Tokens, Colors, FolderRow, NoteRow, FolderPane, Buttons, Settings (lines 18-24).

## 1. Decisions
1. One ramp, one root (TypeBaseStyle). Every style = family + size + line height + weight (+ tracking) from tokens. Views set no type value.
2. Two colour families, because row text must follow row state (secondary on Highlight measured 1.37:1 in HC, FolderPane.xaml:118): INHERITING styles set no Foreground (rows, buttons); STATIC styles set a Text brush (titles, labels, descriptions, guidance).
3. Weights: Regular 400, Label 500, Emphasis 600. No Bold/Light/italic in chrome.
4. Line heights multiples of 4 except Caption 16 (ok, multiple of 4), Code 18 (listed exception). At least 1.2x size.
5. Segoe UI Variable Display for 24+; Text for the rest; same fallback list.
6. Sentence case; no uppercase overline (no text-transform in WinUI 3; literal capitals are spelled by Narrator). Overline = tracked semibold secondary caption.
7. Text scaling stays on (IsTextScaleFactorEnabled never False); no fixed Height on text.
8. TextBase does NOT wrap (WinUI default NoWrap). Multi-line text opts in. (Fix: TextTrimming only works on non-wrapping or MaxLines text.)

## 2. Tokens (Tokens.xaml; typography has no per-theme value)
```xml
<FontFamily x:Key="FontFamilyDisplay">Segoe UI Variable Display, Segoe UI Variable Text, Segoe UI</FontFamily>
<x:Double x:Key="FontSizeDisplay">28</x:Double>  <x:Double x:Key="LineHeightDisplay">36</x:Double>
<x:Double x:Key="FontSizeTitle">24</x:Double>    <x:Double x:Key="LineHeightTitle">32</x:Double>
<x:Double x:Key="FontSizeCode">13</x:Double>     <x:Double x:Key="LineHeightCode">18</x:Double>
<FontWeight x:Key="FontWeightLabel">Medium</FontWeight>
<x:Int32 x:Key="FontTrackingOverline">20</x:Int32>
```
- No Subtitle alias keys: TypeSubtitleStyle uses FontSizeHeading/LineHeightHeading directly. No LineHeightHeading2/3 (no consumer).
- Measure: Descriptions reuse ReadingWidth 440 (no new key); 12px gives about 70-78 characters. Available width in the 770 card: 554.
- Update the stale type comment (audit S13) and Settings.xaml:6-9 comment.
- Native-control font bridge (`ContentControlThemeFontFamily` -> FontFamilyBody, `ControlContentThemeFontSize` -> FontSizeBody) lives in Styles/Typography.xaml, not Tokens.xaml, so Tokens stays Noto-named. Controls domain confirms it takes effect in the unpackaged app.

## 3. Styles/Typography.xaml (new, merged in Generic.xaml before FolderPane/Settings/NoteRow; merges Tokens and Colors itself, FolderRow.xaml:20-30 rule)
| Key | Based on | Size/line | Weight | Foreground | Other | Role |
|---|---|---|---|---|---|---|
| TypeBaseStyle | - | - | - | - | FontFamily Body | root, no wrap |
| TypeDisplayStyle | Base | 28/36 Display | Emphasis | TextPrimary | Wrap | Welcome title |
| TypeTitleStyle | Base | 24/32 Display | Emphasis | TextPrimary | Ellipsis | Settings page title |
| TypeSubtitleStyle | Base | 20/28 | Emphasis | TextPrimary | Ellipsis, VCenter | drawer surface title |
| TypeBodyStyle | Base | 14/20 | Regular | inherits | Ellipsis | folder row, menu, button |
| TypeBodyStrongStyle | Body | 14/20 | Emphasis | inherits | | group header, note row title |
| TypeBodyWrapStyle | Body | - | - | inherits | Wrap, no trim | multi-line body |
| TypeLabelStyle | Body | 14/20 | Label | TextPrimary | | setting name |
| TypeBodySecondaryStyle | BodyWrap | - | - | TextSecondary | | guidance, empty sentence |
| TypeCaptionStyle | Base | 12/16 | Regular | inherits | Ellipsis | row preview |
| TypeCaptionSecondaryStyle | Caption | - | - | TextSecondary | Wrap, no trim | setting description, hints |
| TypeCaptionStrongStyle | Caption | - | Emphasis | inherits | | AppTitle, chip, count pill |
| TypeOverlineStyle | CaptionStrong | - | - | TextSecondary | CharacterSpacing FontTrackingOverline | group caption (DS-07) |
| TypeCaptionNumericStyle | Caption | - | - | inherits | Typography.NumeralAlignment Tabular | counts, dates, version, "2 of 4" |
| TypeCodeStyle | Base | 13/18 Code | Regular | inherits | Ellipsis | path, chord, id |
| TypeCodeSelectableStyle | Code | - | - | inherits | IsTextSelectionEnabled True | only the two named copy targets |

## 4. Existing keys re-based (keep names; delete setters equal to base)
SurfaceTitleStyle -> Subtitle (MainWindow:469, RecycleBinPage:37); Settings page titles (SettingsPage.xaml 81, 240, 387, 683, 870, 1241, 1548) -> TypeTitleStyle; Welcome title -> TypeDisplayStyle; AppTitleStyle -> CaptionStrong + TextSecondary + VCenter; FolderPaneGuidanceStyle -> BodySecondary; FolderPaneNoticeStyle -> TypeCaption + Wrap + TextDanger (words carry the meaning, NoticeWordingGuardTests); FolderRowCountStyle -> CaptionNumeric + VCenter; SettingsSectionHeaderStyle -> BodyStrong + TextPrimary; SettingLabelStyle -> TypeLabel; SettingDescriptionStyle -> CaptionSecondary + `MaxWidth={StaticResource ReadingWidth}` + HorizontalAlignment Left; new SettingsGroupCaptionStyle -> Overline + token margin (layout owned by Settings domain). Buttons.xaml/FolderRow.xaml keep FontFamily/FontSize setters on Button (not TextBlock) reading the same tokens.
Row text: folder row name TypeBody, count CaptionNumeric; note rows (drawer, Recycle Bin, Search) title BodyStrong (constant weight), preview TypeCaption, date/folder CaptionNumeric. Replace unstyled TextBlocks at RecycleBinPage.xaml:68-69, SearchPage rows, MainWindow note row, MainWindow.xaml:79-80. Search highlights keep TextHighlighters.

## 5. Surface map
Drawer app label AppTitle; drawer surface title SurfaceTitle (D3; trims; AutomationProperties.Name = full text); Settings title Title (Level2); group caption GroupCaption (no heading level; must stay readable by UIA); section header Level3; label / description as above; setting values: path/chord/id Code, version/counts CaptionNumeric; empty state title BodyStrong + sentence CaptionSecondary centred; notice FolderPaneNotice; toast BodyStrong + CaptionSecondary; menu item font from the native bridge (controls domain owns the template); tooltip native; editor/read view unchanged.

## 6. Selection and focus
- WinUI text controls read selection fill from `TextControlSelectionHighlightColor`. Define it only (Light #B3D4F5, Dark #2F5F9E, HC SystemColorHighlightColor) in all three dictionaries (parity guard keeps them equal), ADR-023 themes recolour it in place. A Noto-named `TextSelectionColor` alias only if colour domain asks.
- Contrast (recomputed): TextPrimary on selection 11.32 Light, 5.77 Dark. Secondary text is not selectable (4.22 / 2.72). Selection fill vs card 1.54 / 2.13: transient, text itself highlighted.
- Focus: text controls use the existing two-tone ring; ramp text is not focusable except TypeCodeSelectable (system focus visual).

## 7. Contrast (recomputed with node, WCAG 2.x)
| Pair | Light | Dark |
|---|---|---|
| TextPrimary on Card | 17.40 | 14.55 (on sidebar) |
| TextSecondary on Card | 6.48 | 5.79 |
| TextSecondary on Sidebar | 5.84 | 6.85 |
| TextSecondary on Window | 6.21 | 7.17 |
| TextDanger on Sidebar | 5.92 | 8.03 |
| TextDanger on Card | 6.57 | 6.78 |
| TextDisabled (exempt) | 2.81 on Card | 3.59 on Sidebar |
HC: unchanged. TextSecondary stays SystemColorGrayText (DesignSystemGuardTests:495). Type avoids the Highlight problem by the inheriting rule; no Secondary/Overline style inside a row template.

## 8. Accessibility
UIA names unchanged; IsTextScaleFactorEnabled never False; no fixed Height on text; harness screenshots at 150 and 225 percent text size; no size under 12, weight under Regular; no motion added; no ramp style sets a non-theme colour.

## 9. Not done
No uppercase overline; no Bold/Light/italic; no bundled font; no BlockLineHeight/TextLineBounds; no 16px or 11px step; no tooltip or editor restyle; no HC TextSecondary change (colour domain); no new measure token; no editor heading line-height tokens; Windows 10 Medium-weight fallback accepted.

## 10. Guards (new TypographyGuardTests.cs; extract Load/Closure/Views to shared internal DesignSystemSource)
1. Every ramp style resolves family, size, line height, weight through its BasedOn chain to StaticResource tokens (TypeBase excluded); chain root is TypeBaseStyle.
2. Sizes descend Display 28 > Title 24 > Heading 20 > Body 14 > Caption 12; line heights on the 4px grid (Code 18 listed) and at least 1.2x.
3. Views (8 xaml): no TextBlock sets FontSize, FontFamily, FontWeight, LineHeight, CharacterSpacing or Foreground, even by StaticResource. Allow-list empty. Add CharacterSpacing to DesignSystemGuardTests visual list.
4. Every TextBlock in views has a Style reaching TypeBaseStyle.
5. SettingDescriptionStyle: MaxWidth ReadingWidth, HorizontalAlignment Left, Wrap, caption size.
6. Inheriting styles (Body, BodyStrong, BodyWrap, Caption, CaptionStrong, CaptionNumeric, Code) have no Foreground; static styles use a ThemeResource Text brush; no TextBlock inside a ListRow-based template uses a Secondary or Overline style.
7. CaptionNumeric sets Typography.NumeralAlignment Tabular; FolderRowCountStyle, note-row date, Welcome step use it (replaces FolderPane.xaml:118 text check).
8. No IsTextScaleFactorEnabled="False" in XAML or C#; no Height/MaxHeight/MaxLines on any view TextBlock.
9. Typography.xaml defines ContentControlThemeFontFamily -> FontFamilyBody and ControlContentThemeFontSize -> FontSizeBody.
10. TextControlSelectionHighlightColor defined in all three themes; TextPrimary on it at least 4.5 in Light and Dark.
11. Extend the WCAG test with the section 7 table; HC case: TextSecondary stays GrayText.
12. Stay green: resource-resolution guard, SettingsSurfaceGuardTests headings, NoticeWordingGuardTests, ThemeGuardTests.

## Assumptions across domains
- Colour: keeps TextPrimary/Secondary/Danger/Disabled brush names and the HC GrayText mapping; owns selection colours.
- Controls: owns menu/dialog/keycap templates and the native-font bridge verification; type only supplies styles.
- Components/Settings layout: own group placement and empty-state/toast composition.
- Delivery: slice order Tokens + Typography.xaml + guards 1,2,9,10; re-base; swap call sites; harness Light/Dark/HC at 100/150/225; mark G5 done in ui-foundation-plan.md.

## Self-score if built as corrected: 9.5 (rises to 9.7 with harness proof of the bridge, selection and 150/225 percent)