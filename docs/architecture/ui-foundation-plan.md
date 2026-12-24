# UI Foundation Plan: one standard for icons, type, spacing, colour and components

**Status:** Proposed — design only, no code. Needs the owner's answers in section 9 before any ADR amendment or build.
**Date:** 2026-12-15
**Extends:** [ADR-011](../decisions/ADR-011-design-system.md) (a token-based design system). It does not replace it.
**Method:** a read-only audit of `src/Noto.UI`, `src/Noto.Windows` and `DesignSystemGuardTests`, plus research into
WinUI 3 and Fluent 2 practice, then a skeptical re-check of the audit's ten most consequential claims (eight held,
one was overstated and is corrected below, one is partly verified). Items marked *unverified* were not confirmed.

---

## 1. Why this plan exists

The owner asked for a proper UI framework: standard icons, fonts (custom and system), spacing and margins, weights and
italics, backgrounds, colour palettes, all components, and one central place that holds them, so the UI is standard,
reusable and uniform.

Most of this is already decided. ADR-011 defines the layers and six binding rules, and `Noto.UI` is the central
repository. What is missing is the half of the system that was designed but not built, and the enforcement that would
keep the built half honest. This plan says what to build, in what order, and what must be decided first.

```
 ADR-011 said                          Today
 ─────────────────────────────         ──────────────────────────────────────
 tokens in Noto.UI, three layers  ──>  built (a subset); XAML is clean
 rule 1: no literals in any view  ──>  enforced for XAML only; C# is not scanned
 rule 5: build once, reuse        ──>  broken for icons, dialogs, menus, states
 component library before screens ──>  7 of 15 components built; no gallery
```

---

## 2. Where Noto stands

### 2.1 What is already good (keep it)

- Three layers (primitives, semantic, components) with every dictionary merging what it consumes, and a guard that
  holds that.
- Light, Dark and High Contrast dictionaries with the same keys.
- XAML has no literal colours, spacing or font sizes, and the guard enforces it there.
- Motion reads tokens; duration literals are clean.
- A two-tone focus ring, defined once.
- Theme switching is clean: `RequestedTheme` on the drawer plus per-theme brushes.

### 2.2 Gaps, with evidence

| # | Gap | Evidence | Severity |
| - | --- | -------- | -------- |
| G1 | The guard does not see C#. About 40 literal visual values live in code-built UI: 5 literal colours in 3 files (the print and picture "paper" view and one data-driven swatch), about 11 size and gap constants (`ImageGap` 6, `ShortcutGap` 6, `StandardIcon` 32, `MinWidth` 260 and others), 3 font scale factors | `DesignSystemGuardTests.cs` reads `*.cs` only for two unrelated checks; `MarkdownReadView.cs:159-161`, `NoteEditorHost.Shortcuts.cs:30-39`, `MainWindow.AskFolder.cs:72,81` | high |
| G2 | The XAML guard is non-recursive, allows any value that starts with `{`, and checks a short property list | `DesignSystemGuardTests.cs:23, 461-465, 496-497` | medium |
| G3 | No icon system. Every icon is a `FontIcon` with the glyph written as a literal at each use; no family token; the same glyph is typed many times (back x4, pin x4, delete x2, add x2); three different forms in C# (raw private-use character, `(char)` cast, `SymbolIcon`) | `MainWindow.xaml:120-732`, `RecycleBinPage.xaml:33`, `SearchPage.xaml:35`, `SettingsPage.xaml:45`; the only mention of the glyph font is a comment in `Tokens.xaml:182-186` | high |
| G4 | The font choice is a closed list of 7 (Segoe UI, Calibri, Cambria, Georgia, Verdana, Consolas, default) kept in `Noto.Core` and retyped as ComboBox items; the editor takes one family only, so an uninstalled choice has no fallback there; two code-font mechanisms (the token in the read view, a file probe in the editor) | `NoteText.cs:27-36`, `SettingsPage.xaml:467-474`, `NoteEditorHost.xaml.cs:1108,1135-1143` | medium |
| G5 | Type is separate scalars, not composed styles. No Display, Subheading, BodyStrong or Code style; Heading2 and Heading3 have no line-height token; the same four or five setters repeat in about ten styles | `Tokens.xaml:121-150`, `Settings.xaml:35-125` | medium |
| G6 | Hover, pressed, disabled and focus states are re-authored per template (Button, ToggleButton, ListRow, NoteCard) instead of centrally; stock controls (ComboBox, ToggleSwitch, TextBox, CheckBox, ContextMenu, ContentDialog) get only theme-key overrides | `Buttons.xaml:49-126, 190-284`, `ListRow.xaml:78-146` | high |
| G7 | Components missing from the ADR list: TagChip, SearchBox, ContextMenu, Dialog, Toast, EmptyState, Separator, ScrollHost. Rebuilt by hand instead: 3 confirmation dialogs with no shared helper (only one sets the theme), about 9 `MenuFlyout` builders with a duplicated item helper, empty-state and notice text as bare `TextBlock`s on many surfaces | `MainWindow.Links.cs:76-85`, `RecycleBinPage.xaml.cs:365`, `MainWindow.xaml.cs:2173-2890` | high |
| G8 | No component gallery, so the ADR's own unchecked test requirements (every component in every state and theme; focus visible; realised container) cannot be met | `ADR-011` testing list; no gallery anywhere | high |
| G9 | Token gaps against the ADR table: no Elevation, no Floating, Overlay or Dialog surfaces, no Success, Warning or Info, no TextTertiary or OnAccent, no BorderDefault or BorderStrong, no Large radius, spacing lacks 2, 32 and 48 | the ADR's own "As built, 2026-11-30" note | medium |
| G10 | Token values are literals, not built from the scale; three tokens carry the same 12,8 padding by convention; some values sit outside the scale | `Tokens.xaml:29-33, 48, 50, 68, 74, 108` | low |
| G11 | Chrome (header, rows, settings) does not scale with the user's note size; only note cards get the user's font and size. The Windows text-size setting is a second scaling that is not accounted for | token audit; research (see 4.3) | medium |
| G12 | The existing guard tests pin the current literals (a pin glyph, the back glyph, an exact `_noteFont` line). A registry refactor has to update them in the same change, so the cost is larger than it looks | `DesignSystemGuardTests.cs:250-251`, `VisualRefreshGuardTests.cs:79,115` | medium |

One audit claim was corrected on re-check: a "high" severity on a ToggleSwitch Color-versus-Brush mismatch was
overstated and is dropped.

### 2.3 Work already in flight (do not collide)

Open PRs #332 (hover and pressed fills that adapt to any surface), #334 (a coloured card, Fill note colour style) and
#335 (a custom scroll bar, stacked on the hover work) touch the same files: `Buttons.xaml`, `Colors.xaml`, the ADR and
the guard. This plan starts after them, and treats the hover and pressed overlay roles from #332 as the interaction
state tokens it would otherwise have invented.

---

## 3. Target architecture

### 3.1 One central repository: `Noto.UI`

```
 src/Noto.UI/
 ├─ Tokens/
 │   ├─ Primitives.xaml     raw values only; never referenced by a view
 │   ├─ Spacing.xaml        scale + derived tokens
 │   ├─ Radius.xaml
 │   ├─ Typography.xaml     families, sizes, line heights, weights
 │   ├─ Elevation.xaml
 │   ├─ Motion.xaml
 │   └─ Icons.xaml          NEW: semantic name -> glyph, family, sizes
 ├─ Themes/
 │   ├─ Colors.xaml         semantic colours x Light / Dark / HighContrast
 │   └─ Generic.xaml        the one entry point
 ├─ Styles/                 type styles, controls, states (one place each)
 └─ Components/             NEW: the shared components (section 6)
```

Rules that already exist stay (ADR-011 rules 1 to 6). This plan adds:

- **Naming.** `Group.Role[.State]` in prose and `GroupRole[State]` in keys, for example `SpaceM`, `SurfaceCard`,
  `TextSecondary`, `IconSearch`, `TypeBody`. Role names, never values or "colour2". Rename `FolderPane*Style` to role
  names when touched.
- **Theme-dictionary rule** (from the XAML theme-resource guidance): inside a theme dictionary use `StaticResource`
  for theme-specific references and `ThemeResource` only for system colour and accent references; use `ThemeResource`
  in styles, setters and templates. The ADR already records the crash trap this prevents.
- **Derive, do not repeat.** A token that equals another is an alias of it, not a second literal.
- **One mechanism per job.** One way to draw an icon, one way to build a dialog, one way to build a menu.

### 3.2 Three tiers, enforced

```
 PRIMITIVES  ->  SEMANTIC  ->  COMPONENTS
 (values)        (roles)       (controls)
    ^               ^              ^
 only semantic   views use      views use
 refer to them   these          these
```

Views and components consume semantic tokens and components only. A view that reaches a primitive, or a C# file that
constructs a literal, opts out of the system; section 7 makes that fail the build.

---

## 4. Standards by area

### 4.1 Icons

- **One registry** (`Tokens/Icons.xaml`): semantic name to glyph, for example `IconSearch`, `IconSettings`,
  `IconPin`, `IconFolder`, `IconDelete`, `IconAdd`, `IconBack`, `IconMore`, `IconFold`, `IconChevron`, `IconColour`,
  `IconFormat`, `IconCheckOn`, `IconCheckOff`, `IconPage`, plus the eight formatting toolbar icons.
- **One family token**, `FontFamilyIcon`, with a fallback list. Segoe Fluent Icons ships with Windows 11 only; Windows
  10 has Segoe MDL2 Assets, and a missing glyph renders as a box. The system resource `SymbolThemeFontFamily`
  already resolves to the right one, so prefer it as the base and restrict the registry to codepoints present in both
  fonts (the overlap list is *unverified* and is part of the first task).
- **Two access paths from one source:** a `StaticResource` string for XAML and a generated or hand-kept constants class
  for C#, replacing the three current C# forms. A guard test checks they agree.
- **Sizes** come from tokens (16 default, 12 caption), with one helper for the editor's computed `0.8 x line` size.
- **Accessibility:** a decorative icon stays hidden from automation; an icon-only button always has a name and a tooltip
  defined once with the icon, not at each use. Keep today's High Contrast rule: icons are font glyphs in the text
  colour, never colour emoji or bitmaps.
- **Decision needed** (D2): rely on the system font with the fallback list, or bundle an icon font or draw `PathIcon`
  geometry so Windows 10 is guaranteed. The default recommendation is the system font first, and a Windows 10 spike
  before deciding to bundle.

### 4.2 Typography, weights and italics

- **Composed type styles**, not scalars: Display, Heading, Subheading, Body, BodyStrong, Caption, Code, each fixing
  family, size, weight and line height, built from the existing family, size and line-height tokens. Heading2 and
  Heading3 get line-height tokens. A shared base style removes the repeated setters.
- **Families:** Body `Segoe UI Variable Text, Segoe UI`; Code `Cascadia Mono, Consolas`; Symbol and Icon as above. Segoe
  UI Variable is the Windows 11 system font and is not guaranteed on Windows 10 (*unverified*, to be checked in the
  spike); the fallback keeps Windows 10 readable.
- **Weights:** Regular and Emphasis (semibold) only, named by role. Non-variable fonts have no semibold, so a chosen
  font may need synthetic or fallback weight; the font spike records what happens.
- **Italics:** a role, not a setting. Italic is used only for Markdown emphasis in notes (and quotes if decided), never
  for chrome. Add a token only when a surface needs one (rule 4).
- **One code-font resolver**, shared by the editor and the read view, replacing the token-versus-file-probe split. The
  editor (RichEdit) takes one family, so the resolver must pick the first installed family itself.

### 4.3 Custom and system fonts, and text size

- **System fonts:** the families above, from tokens only.
- **User-chosen note font:** keep the setting, but generate the Settings list from the single list in `Noto.Core`
  instead of retyping it; decide whether the list opens to installed fonts (needs enumeration, which the code avoided
  for testability) (D5). Validate that the chosen family exists, and fall back to Body if not.
- **Custom or bundled fonts:** loading a font from a file in an unpackaged WinUI 3 app is not confirmed by any
  Microsoft source (*unverified*; packaged apps use an `ms-appx` URI, unpackaged guidance is thin). It needs a spike on
  Windows 10 and 11 before any promise, including how RichEdit receives a private font. Until then, custom means
  "any installed font", not "a font Noto ships".
- **Text scaling.** WinUI text honours the Windows "Text size" setting by default, in a non-linear range. Noto's own
  size setting multiplies on top of it. Decide how they combine (D4): apply the in-app size to a base-size token,
  keep Windows scaling on, and test at 225 percent. Decide whether chrome follows the note size (today it does not).

### 4.4 Spacing, margins and radius

- **Scale:** a 4 px grid: 2, 4, 8, 12, 16, 24, 32, 48 as `SpaceXXS` to `Space3XL`, extending today's 4 to 24. Add the
  missing steps when a surface needs them (rule 4), not all at once.
- **Derived layout tokens** (`CardPadding`, `RowPadding`, `GroupPadding`, `IconLabelSpacing`, `InputPadding`) are
  defined from the scale, so one retune moves all of them. Merge the three identical 12,8 paddings into one token.
- **The 11 code-built constants** are either snapped to the scale or promoted to named tokens (`ImageGap`,
  `ToolbarGap`, `IconStandard`, `IconCompact`, and so on).
- **Radius:** 4 for in-page controls, 8 for overlays, cards and dialogs, plus a true pill. Large is added only if a
  surface needs it. Fluent's own convention (4 and 8) matches Noto's Small and Medium.
- **Margins** between surfaces come from the same scale; no margin value outside it.

### 4.5 Backgrounds, surfaces, elevation

- **Surface set:** Window, Sidebar, Card, Input, Code, Scrim exist. Add Floating, Overlay and Dialog when the first
  dialog and menu components land, so each has one defined background and border.
- **Aliases made explicit:** `SurfaceCard` is currently the same value as `SurfaceInput` in Light and Dark. Decide
  whether they are one role or two (D6); if two, give them distinct values.
- **Elevation:** a small set (Flat, Raised, Floating, Overlay) mapped to WinUI's shadow with a z translation, and a one
  pixel stroke. High Contrast removes shadows and keeps strokes. Fluent's reference depths are 2 (control), 8 (card),
  16 (tooltip), 32 (flyout) and 128 (dialog, window).

### 4.6 Colour palettes

- **Semantic roles** are the public vocabulary: surfaces, text (add Tertiary and OnAccent), borders (add Default and
  Strong), interaction overlays (from #332), status (Success, Warning, Danger, Info as text, surface and border), and
  the six-colour note palette.
- **Accent is Noto's own blue** (owner decision 2026-12-15, design system v2 D9; it supersedes the 2026-10-19 amendment
  that kept the Windows accent): one fixed accent in Light and Dark, measured for contrast. A theme file that sets
  `accent` still wins (ADR-023). Following the Windows accent as an option is a separate candidate (#368).
- **Note palette:** keep six keys; align the ADR's `note1` to `note6` wording with the real `NoteNTintBrush` and
  `NoteNMarkerBrush` pair; replace the six near-identical card visual states with one parametrised template if it can
  be done safely.
- **Every colour token exists in Light, Dark and High Contrast**, checked statically today and rendered once the
  gallery exists. In High Contrast, danger must not rely on colour alone (it is currently the same as primary text
  there; add a non-colour cue).
- **Paper palette:** the print and picture view forces a light paper theme with fixed colours. Name them
  (`PaperSurface`, `PaperText`, `PaperMarkup`, `PaperLink`) as one documented exemption instead of leaving anonymous
  literals (D3).

---

## 5. Interaction states, centrally

- One state model: Rest, Hover, Pressed, Selected, Disabled, Focused, defined as tokens (the overlay roles from #332
  are the start) and consumed by every component.
- One shared Button template whose fills come from state tokens; Subtle, Header, FoldPill and the icon Toggle vary
  only the fills. This removes the second and third copies of the state block (G6).
- Stock controls Noto uses (ComboBox, ToggleSwitch, TextBox, CheckBox, ProgressBar, ContextMenu, ContentDialog) get
  Noto's focus ring and state fills through the same keys, or are explicitly left stock and listed as such.

---

## 6. Components

Target set, from ADR-011, with status and what to do:

| Component | Today | Plan |
| --------- | ----- | ---- |
| Button, IconButton | Shared styles; each icon button repeats 4 to 6 attributes by hand (8 times in the formatting toolbar) | One `IconButton` taking icon name, tooltip and automation name |
| Toggle | Shared (copy of the button states) | Rebuild on the shared state model |
| NoteCard | A ListViewItem template, not a control | Keep; share its state blocks; consider the six note states as one |
| FolderRow, ListRow, NoteRow | Shared | Keep |
| Toolbar | A border plus buttons | One component with the layout rules |
| SearchBox | A TextBox with a folder-name style | A real component |
| ContextMenu | About 9 hand-built `MenuFlyout`s, two copies of one item helper | One builder and a Noto flyout style |
| Dialog | 3 hand-built `ContentDialog`s; only one sets the theme | One helper (sets XamlRoot and theme once) plus a Noto style |
| Toast / Notice | Bare TextBlocks with live-region attributes repeated | One Notice component with the announce behaviour built in |
| EmptyState | The same guidance TextBlock on 8 surfaces | One component |
| Separator, ScrollHost, TagChip | Not built | Decide each: build, restyle stock, or drop (TagChip waits for tags, #227) |

Rule 5 applies: a component is built once, reused, and a second copy is a bug.

---

## 7. Enforcement

Enforcement is what makes this a standard rather than a convention. All of it runs in CI as source-text guard tests,
which need no WinUI runtime (the existing guard style), plus a gallery for the rendered half.

| Guard | Closes |
| ----- | ------ |
| Scan `src/Noto.Windows/*.cs` for colour literals, `new Thickness(<non-zero>)`, `FontSize =`, `MinWidth`, `MaxHeight` and similar, with a short named allow-list (the paper palette, unit maths) | G1 |
| Make the XAML guard recursive; extend its property list (Offset, Translation, StrokeThickness, BlurRadius); stop allowing arbitrary `{...}` values | G2 |
| No raw glyph codepoint outside the icon registry; every registry glyph is in the allowed set and in both icon fonts | G3 |
| Every semantic key exists in Light, Dark and High Contrast (kept); every token referenced by a component resolves in its own merge tree (kept) | G9 |
| Every component style has a realised instance in the gallery | G8 |
| A token that equals another token must be an alias | G10 |
| Update tests that pin literals in the same change as the refactor | G12 |

### 7.1 Component gallery

A debug-only window (or a switch such as a `--gallery` argument) that hosts every component in every forced state
(`VisualStateManager.GoToState`) with a Light, Dark and High Contrast switch and a text-size switch. It is built last,
after the components exist, and is kept out of the drawer window because of the dark pin on the drawer content (F2).
One harness case captures it with the existing window-capture tooling, which closes the ADR's three unchecked testing
requirements (gallery, focus visible on every component, realised container). Four pages already have parameterless
constructors, so a second host window is feasible with moderate effort.

---

## 8. Phasing

Each phase is a plan of its own, to be agreed before code. Earlier phases do not depend on later ones.

```
 P0  Decide      owner answers (section 9); ADR-011 amendment merged
 P1  Guard       C# scan + recursive XAML guard, with an allow-list of today's known literals
                 (lands first, so nothing new slips in while the rest is built)
 P2  Tokens      spacing scale and derived tokens, type styles, elevation, status colours,
                 token cleanup; no visual change
 P3  Icons       registry, family fallback, replace 17+ literal sites, update pinned tests
 P4  Fonts       font list from one source, one code-font resolver, fallback, spike on bundling
 P5  States      one shared Button/Toggle/ListRow state model (after #332, #335 merge)
 P6  Components  IconButton, Dialog, ContextMenu, Notice, EmptyState, SearchBox
 P7  Gallery     debug window + harness case + realised-container guard
 P8  Sweep       move the ~40 code-built literals to tokens; remove the allow-list
```

Order constraints: P1 first; P5 after #332 and #335; P7 after P6; P8 last, so the allow-list shrinks to zero.

The LedgeNotes candidate issues that are UI-heavy (#364 templates, #358 command palette, #354 main window, #370 tour,
#368 accent colours, #369 settings polish) should start after P2 and P6, or they will add new copies.

### Issues

| Phase | Issue |
| ----- | ----- |
| P0 decisions and ADR-011 amendment | [#375](https://github.com/mdsaif45/Noto/issues/375) |
| P1 guard C# and recursive XAML | [#376](https://github.com/mdsaif45/Noto/issues/376) |
| P2 token completion | [#377](https://github.com/mdsaif45/Noto/issues/377) |
| P3 icon registry | [#378](https://github.com/mdsaif45/Noto/issues/378) |
| P4 fonts | [#379](https://github.com/mdsaif45/Noto/issues/379) |
| P5 shared state model | [#380](https://github.com/mdsaif45/Noto/issues/380) |
| P6 shared components | [#381](https://github.com/mdsaif45/Noto/issues/381) |
| P7 component gallery | [#382](https://github.com/mdsaif45/Noto/issues/382) |
| P8 code-built literals sweep | [#383](https://github.com/mdsaif45/Noto/issues/383) |

---

## 9. Decisions needed from the owner

| ID | Question | Recommendation |
| -- | -------- | -------------- |
| D1 | Amend ADR-011, or write a new ADR for the foundation? | Amend ADR-011 (it already has an Amendments section); new ADR only for icons if the owner prefers |
| D2 | Icons: system font with a fallback list, or bundle an icon font or `PathIcon`? | System first; spike Windows 10; bundle only if the spike fails |
| D3 | Is print and picture "paper" an exempt palette (named tokens), or must it use theme tokens? | Exempt, named, documented |
| D4 | Does chrome follow the note size setting, and how does it combine with Windows text scaling? | Keep chrome on Windows scaling only; in-app size applies to note text; test at 225 percent |
| D5 | May the note font list open to any installed font? | Yes if enumeration can be made testable; otherwise keep the closed list, generated from one source |
| D6 | Are `SurfaceCard` and `SurfaceInput` one role or two? | Two roles, distinct values, so a retune of one does not move the other |
| D7 | Is the gallery debug-only or also shipped? | Debug-only |
| D8 | Minimum Windows version for this work: is Windows 10 22H2 supported (#32)? | Treat Windows 10 as supported for icons and fonts until #32 says otherwise |

---

## 10. Risks

- **Guard tests pin literals** (G12): refactors must update them in the same change, or CI fails for the wrong reason.
- **The drawer content is pinned Dark** (F2): a gallery or any shared dialog inside it can show the wrong theme; one
  dialog helper sets the theme once.
- **`StaticResource` and `ThemeResource` fail differently** (ADR-011): a design system that starts is not proof that
  it is wired. Every new dictionary needs the realised-container check.
- **RichEdit takes one font family**, so any font fallback logic must resolve the family in code.
- **Open PRs** (#332, #334, #335) touch the same files; sequencing in section 8 avoids rebases of design work.
- **Scope creep:** this plan builds the foundation, not a redesign. No visual change is intended until a phase says so.

---

## 11. Out of scope

User-made themes (theme files, ADR-023 and #282), a user accent colour (#368), the LedgeNotes-derived features
themselves, tags (#227), and any new product behaviour. They consume this foundation; they are not part of it.
