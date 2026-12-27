# ADR-011 — A token-based design system, defined before the screens

**Status:** Accepted
**Date:** 2026-09-14

---

## Context

SideNotes parity means building many surfaces: sidebar, note list, editor,
folder tree, search, preferences panes, floating notes, dialogs, toasts,
context menus.

If each is built with values chosen in the moment, the result is the familiar
failure:

```
  sidebar      padding 12, radius 8,  #2B2B2B
  note card    padding 13, radius 11, #2C2C2C
  editor       padding 16, radius 8,  #2B2C2B
  dialog       padding 20, radius 12, #2A2A2A
```

Nothing is *wrong*, but nothing is consistent, and the first serious visual
change becomes a sweep through every file. For a product whose stated goal is a
"clean, minimal, modern, distinctly Noto" interface, that is the difference
between a design that can evolve and one that is frozen by its own sprawl.

There is no UI yet. Tokens are nearly free to define now and expensive to
retrofit.

---

## Problem

How is Noto's visual language defined so that it is consistent across many
surfaces, can change without editing every screen, and is distinctly Noto
rather than a SideNotes clone?

---

## Decision

**A token-based design system, defined in `Noto.UI` as XAML resources before
the first production screen is built.**

### Layers

```
  PRIMITIVES     raw values          #1F1F1F, 8px, 14px, 200ms
       │         never used directly by a view
       ▼
  SEMANTIC       role-named tokens   SurfaceSidebar, TextSecondary,
       │                             SpaceM, RadiusCard, MotionFast
       ▼
  COMPONENTS     composed controls   NoteCard, FolderRow, SearchBox,
                                     Toolbar, Toggle, Dialog, Toast
```

**Views consume semantic tokens and components. Never primitives.**

That indirection is the whole point: changing dark-mode surface colour means
editing one primitive, not sixty views. A view that hardcodes `#1F1F1F` has
opted out of that, so the rule is absolute.

#### Each dictionary merges what it consumes

Splitting the layers across files makes the dependency between them real, and
WinUI does not resolve it the way the file list suggests. A resource reference
inside a merged `ResourceDictionary` resolves against **that dictionary and its
own merge tree**, not against a sibling merged alongside it in the parent. So
this does *not* work, however carefully ordered:

```xml
<!-- WRONG: FolderRow cannot see Tokens, they are siblings -->
<ResourceDictionary.MergedDictionaries>
  <ResourceDictionary Source=".../Tokens.xaml" />
  <ResourceDictionary Source=".../FolderRow.xaml" />
</ResourceDictionary.MergedDictionaries>
```

So what a dictionary uses must come by what it merges itself. **Amended 2026-12-27 (#375): the dictionaries are one chain.**
Each merges the one before it and nothing else, and `Generic.xaml` merges the last, so each sees every one before it. Until
then each merged everything it used, and WinUI reads and keeps a dictionary again for every place it is merged: `Colors.xaml`
was read 13 times at each start before the redesign and 24 times after it, and `ThemeColors` went through every copy. As a
chain each is read once. A new dictionary goes after what it uses, and the next one merges it. `DesignSystemGuardTests`
holds the chain, and every dictionary to this: each reference must resolve in its own merge
tree, a `StaticResource` must be defined before it is used, and a reference
inside a theme dictionary must resolve in that theme.

**`StaticResource` and `ThemeResource` fail differently, and that is the trap.**
`StaticResource` is resolved as the dictionary is parsed, so a sibling reference
fails while `Application.Resources` is still being constructed — before any
handler exists. The process is terminated with `0xC0000C04`: no exception, no
XAML parse error, and a build reporting zero warnings. `ThemeResource` defers to
runtime, so the same mistake *starts up perfectly* and only misresolves later,
when something actually renders. Both were observed while building this system:
the `StaticResource` form crashed on launch, the `ThemeResource` form did not.

So a design system that starts cleanly is not evidence that its dictionaries are
wired correctly — only that no deferred reference has been rendered yet.

### Token groups

| Group | Contents |
| ----- | -------- |
| **Spacing** | A single scale: 2, 4, 8, 12, 16, 24, 32, 48. No value outside it. |
| **Radius** | Small, Medium, Large, Pill — named by role, not number. |
| **Typography** | Display, Heading, Subheading, Body, BodyStrong, Caption, Code. Each fixes family, size, weight, line height. |
| **Color — surfaces** | Window, Sidebar, Card, Floating, Overlay, Dialog, Input |
| **Color — text** | Primary, Secondary, Tertiary, Disabled, OnAccent, Link |
| **Color — accent** | Accent, AccentHover, AccentPressed, AccentMuted |
| **Color — semantic** | Success, Warning, Danger, Info |
| **Color — note palette** | `note1`…`note6` — the six user-selectable note colours, defined **as palette keys** so they adapt to theme. The data model stores the key, never a hex value. Enumerated below. |
| **Borders** | Subtle, Default, Strong, Focus |
| **Elevation** | Flat, Raised, Floating, Overlay |
| **Motion** | WinUI's own: Faster 83 ms, Fast 167 ms, Normal 250 ms, curve `0,0,0,1` (amended 2026-10-19; see *Amendments*) |
| **Interaction states** | Rest, Hover, Pressed, Selected, Disabled, **Focused** |

> **As built, 2026-11-30.** The table above is the design, and rule 4 below keeps the set
> small: tokens are added when a surface needs one. What `Noto.UI` holds is a subset.
> Spacing is 4, 8, 12, 16 and 24 (`SpaceXS` to `SpaceXL`); radius is Small, Medium and
> Pill; typography is Body, Caption and Heading (three sizes) with Code and Symbol
> families; there is no Elevation group. Surfaces are Window, Sidebar, Card (with hover
> and selected), Input, Code and Scrim; there is no Floating, Overlay or Dialog surface,
> and no Success, Warning or Info colour (Danger is a text colour). The component styles
> are `ListRow`, `FolderRow`, `NoteRow`, `FolderPane`, buttons, the scroll bar and the
> Settings controls;
> the note card is built in `Noto.Windows`, and the rest of the component list is not
> built. Each theme (Light, Dark, HighContrast) has the same keys.

### The note palette

Parity B15 requires **six note colours plus none** ("Six, not 'some'"), G23/G24
bind them to `Ctrl+1`–`Ctrl+6` and `Ctrl+0`, and F4 requires a theme to cover
all six. The keys are therefore fixed:

| Key | Shortcut |
| --- | -------- |
| `note1` | `Ctrl+1` |
| `note2` | `Ctrl+2` |
| `note3` | `Ctrl+3` |
| `note4` | `Ctrl+4` |
| `note5` | `Ctrl+5` |
| `note6` | `Ctrl+6` |
| *(null)* | `Ctrl+0` — no colour |

Rules that make these safe to persist:

- **They are stored, so they are durable.** A note written today must mean the
  same thing after any future release (ADR-002: the storage format outlives the
  application). These keys therefore never change meaning and are never renumbered.
- **The rendered colour is theme-defined**, per position. Swapping a theme
  repaints every note and rewrites none of them — which is the entire reason the
  column holds a key rather than a hex value.
- **The shortcut mapping is part of the identity.** `Ctrl+3` is `note3` in every
  theme; it does not select "the third entry of whatever palette is loaded".
- **No colour is `null`**, not a seventh key. `Ctrl+0` clears.
- **Any other value is invalid** and is rejected rather than stored.

The names are deliberately ordinal rather than hues. Every accepted source
already names these colours by position — parity G23 *"Set note color 1–6"*,
F4 *"the six note colors"*, J24 *"one of six"* — and none assigns a hue or a
meaning to any position. A key called `yellow` would contradict the rule
directly above it, because a theme is free to render that position as something
that is not yellow; `note3` stays true whatever the theme paints.

They are also not roles. `Success`/`Warning`/`Danger` above are semantic because
the product gives them meaning. The note palette has none: it is a user's own
visual shorthand, and inventing roles for it would manufacture semantics parity
does not have.

### Theming

Every colour token is defined for **light and dark**, and follows the system
theme by default. No token may exist in only one theme — a missing dark value
is a bug, not a fallback.

High contrast is a first-class theme, not an afterthought, because parity
includes accessibility and retrofitting it is expensive.

**Brushes are declared per theme** (amended 2026-10-19). Each theme dictionary
holds its colours *and* the brushes views bind to, each brush naming a colour
from the same dictionary, as WinUI declares its own. A brush declared outside
the theme dictionaries is one object shared by every theme, so it cannot follow
a theme set on the window's content at run time, which is how Noto's own
Light/Dark choice is applied (the application's theme can only be set at
start-up).

### Focus is mandatory

Principle 7 makes Noto keyboard-first. That requires a **visible focus state on
every interactive component**, defined as a token and applied uniformly.

The ring is **two-tone**, as Windows 11 draws it (amended 2026-10-19): a 2px
outer stroke (`BorderFocus`) and a 1px inner stroke of the opposite tone
(`BorderFocusInner`), so it is visible on every fill, the accent included. It
shows for keyboard focus only: a click leaves no ring behind.

A keyboard-first product where the user cannot see what has focus is not
keyboard-first. This is called out explicitly because it is the most commonly
skipped state.

### Component library before screens

Shared components are built and reviewed in isolation before being assembled
into surfaces:

```
  NoteCard   FolderRow   TagChip    SearchBox    Toolbar
  IconButton Button      Toggle     ContextMenu  Dialog
  Toast      EmptyState  Separator  ScrollHost
```

A screen should be composition, not invention.

### Not a SideNotes clone

Parity is **functional**, not visual. Noto reproduces interaction concepts —
the edge drawer, folders, the note list — in its own visual language, and
replaces macOS mechanisms with Windows ones:

```
  SideNotes (macOS)          Noto (Windows)
  ───────────────────        ──────────────────────────
  menu bar item              system tray
  macOS vibrancy             Mica (decided 2026-10-19: solid surfaces for now;
                             Mica only after a measured run shows it within
                             the memory and CPU budgets)
  macOS system font          Windows system font
  iCloud                     local-first (ADR-002)
  AppleScript                URI protocol, CLI, PowerShell
```

Noto should look like a well-made Windows application, and like itself.

---

## Rationale

**Cheap now, expensive later.** Tokens before screens cost a day. Tokens after
twenty screens cost a rewrite of twenty screens.

**It is the concrete answer to "easy to change in future."** A design system is
what makes that true for the UI, exactly as ADR-009 makes it true for the
domain.

**It serves parity directly.** SideNotes has themes, font size controls and
note colours. Those are parity features, and each is trivial with tokens and
painful without.

**It keeps the palette honest.** Storing a palette *key* rather than a hex
value (already in the data model) only works if a palette exists to resolve
against. This ADR is what makes that decision coherent.

---

## Consequences

### Positive

- consistent surfaces by construction
- theme changes edit one file
- new screens compose rather than invent
- accessibility and focus handled once, uniformly
- the visual identity can evolve without touching layout code

### Negative

- upfront work before any visible feature
- contributors must look up a token instead of typing a value
- some genuine one-offs will feel constrained by the scale
- an over-elaborate system would itself become overhead — so it stays small
  and grows only when a real surface needs it

### Rules, binding

1. **No hardcoded colour, spacing, radius, font size or duration in any view.**
2. Every colour token is defined for light **and** dark.
3. Every interactive component has a visible focus state.
4. New tokens are added when a surface needs one — not speculatively.
5. A component is built once and reused; a second copy is a bug.
6. The dictionaries are one chain: each merges the one before it, and none relies
   on its consumer (see *Each dictionary merges what it consumes*).

### Testing requirements

- [x] A check that flags hardcoded colour and spacing literals in XAML
      (`DesignSystemGuardTests`, 2026-10-19)
- [ ] Every semantic token resolves in light, dark and high contrast. The static
      half is held by the build: every theme has the same keys, and every
      reference resolves in its own merge tree (`DesignSystemGuardTests`). The
      rendered half needs the running application
- [ ] Component gallery page rendering every component in every state, in each
      theme — the cheapest possible visual regression surface
- [ ] Keyboard focus is visible on every interactive component
- [ ] Every component style is exercised on a **realised container** — a style
      that merely resolves has not been tested. A `ControlTemplate`'s resource
      references are evaluated only when a control actually materialises, so a
      list with no items proves nothing.

### Amendments

**2026-10-19 — Slice 1, interaction foundation.**

- **Brushes per theme.** `Brushes.xaml` is folded into `Colors.xaml`, so the
  workspace's theme can be set on its content at run time (*Theming*).
- **Two-tone focus**, keyboard only (*Focus is mandatory*).
- **Accent.** The selection indicator is the user's system accent:
  `SystemAccentColorDark1` on light, `SystemAccentColorLight2` on dark, as
  Windows' own lists draw it. In high contrast it is HighlightText. No Noto
  accent colour exists.
- **High contrast.** Hover, press and selection fill with Highlight, as WinUI's
  own list does. The text on that fill is always HighlightText
  (`InteractionText`), and selection is told apart by the pill and the weight.
- **Text inputs** take their hover, focus and disabled colours from WinUI's
  `TextControl*` keys, mapped to Noto's roles in each theme. This is
  lightweight styling, so there is no copied template. A focused input keeps
  Windows' accent underline.
- **Motion** uses WinUI's durations, not the approximate values first written
  here. The tokens arrive with the first surface that animates (Slice 1, motion
  step), by rule 4.
- **One list-row template** (`ListRow.xaml`), shared by FolderRow and NoteRow:
  two copies of the same template were a second copy of a component (rule 5).

**2026-10-19 — Slice 1, motion.**

- **The content moves, never the window.** The drawer's window stays at its
  docked rectangle; its content, over the root's unmoving sidebar colour, slides
  and fades. No frame of the drawer can appear outside its rectangle.
- **The roles.** Show: the content starts 24 DIP toward the docked edge and
  slides in, fading in, over Normal. Hide: after the save, it slides 16 DIP
  toward the edge, fading out, over Fast, and the window is hidden when it has.
  A surface entering: 16 DIP, from the right going forward and from the left
  going back, over Fast. One curve, `0,0,0,1`.
- **Values by key.** The motion tokens name WinUI's own resources
  (`ControlNormalAnimationDuration`, `ControlFastAnimationDuration`,
  `ControlFastOutSlowInKeySpline`); Noto never copies their numbers. The
  distances are Noto's tokens. A missing resource turns motion off, never
  guesses a value.
- **Reduced motion.** Windows' animation effects setting is read at each
  transition: off, the final state is applied at once and a hide happens at
  once. No subscription, timer or polling.
- **On the compositor, never holding input.** Each transition is two keyframe
  animations; the hide waits on their completion. Focus, hit testing and tab
  order are never touched, so typing and clicking work throughout.
- **One state owner.** The hide in motion is `HideTransition`, beside
  `WorkspaceToggle`, which turns a show during a hide into a reversal; ADR-007
  records the request rules (*Motion*).

**2026-11-04 — the visual refresh (v0.1).**

Informed by the qualities of a SideNotes review video (separated cards, a
compact header, quiet chrome, neutral selection), not by its macOS look. Every
value is a token; nothing here adds a literal.

- **Notes are cards; lists stay rows.**
  - The stack's notes use `NoteCardStyle`: `SurfaceCard` fill, a `BorderSubtle`
    edge, `RadiusMedium`, `CardPadding` (16,12) and an 8 DIP `CardSpacing` gap.
  - Search results and the Recycle Bin keep `NoteRowStyle`: they are lists to
    scan.
  - Settings groups take the same `SurfaceCard` fill, so every raised
    container is one surface.
- **Selection is neutral.**
  - Rows: a neutral fill (Light `#E1E1E1`, Dark `#383838`), the primary text,
    and the accent pill. The pill is now inset 4 DIP
    (`SelectionIndicatorMargin`): measured, at the row's edge the focus ring
    covered it.
  - Cards: a selected card keeps its fill and takes the accent on its whole
    edge, with no pill.
  - Weight no longer changes on selection: it reflowed the row. Selection is
    still never colour alone (pill or edge, and the fill).
  - This supersedes Slice 1's accent-tinted selection fill. In high contrast,
    hover and selection are still Highlight under HighlightText, now for cards
    too (`SurfaceCardHover`, `SurfaceCardSelected`); a card at rest is Window.
- **The editor is the card.**
  - `NoteEditorStyle` has the card's fill, and no border or padding of its own,
    so text does not move when editing starts.
  - The card fill is the input surface in Light and Dark, so the RichEdit's
    focused fill adds no box.
- **Every surface is headed alike.**
  - The stack, Settings and the Recycle Bin each have a Back icon button and
    one `SurfaceTitleStyle` title (Heading size, SemiBold, ellipsis). The
    stack's "‹ Folder" text button became that pair.
  - **Amended 2026-12-15 (#386):** this no longer covers Settings. It is its
    own window (ADR-007, "The Settings window"): the title bar names it
    ("Noto Settings"), there is no Back button, and each page has one level-2
    title in `SurfaceTitleStyle`. Its page list is a `ListView` of
    `FolderRowStyle` rows, so rest, hover, pressed, selected (the accent pill
    and the fill) and the focus ring are the shared list-row template's, from
    the existing selection and interaction tokens; the only new token is the
    list's width, `SettingsNavWidth`. Rules 1 and 3 hold for it unchanged: no
    literals, and a visible focus on every interactive element.
  - The header shows the application's name in `AppTitleStyle` (caption,
    secondary), read once as the window title, not again by a screen reader.
- **Dark is deeper.** The sidebar is `#202020` (was `#272727`), so a `#2D2D2D`
  card reads as raised.
- **Decoration follows the theme.**
  - The folder, pin and fold markers are icon-font glyphs in the row's own
    colour.
  - A card's checkboxes use `FontFamilySymbol`: in the body font, ☑ fell back
    to colour emoji and drew purple.
  - Pictures have `RadiusSmall` corners.
- **Verification.** `VisualRefreshGuardTests` holds these decisions. Contrast
  pairs for the card fills are in the design-system guard.
  `Invoke-Visual.ps1` measures, in Light and Dark:
  - the top edge;
  - folder row heights, the pill and the selected fill;
  - card gaps and alignment;
  - the title and body sizes;
  - the edited card's accent edge;
  - the Settings controls' right edge.

  It also captures every surface for review.

**2026-11-24 — theme files (ADR-023, #265).**

- A theme file may set only the colour properties ADR-023 lists, each mapped to
  tokens here; never high contrast, focus or the search-match pair. Two tokens
  join the text group, `TextQuote` and `TaskMark` (Light and Dark: the
  `TextSecondary` values; high contrast: GrayText). **Decided, not built:** neither
  token is in `Noto.UI` yet; they arrive with the theme loader (#269).
- A theme is applied by setting the colour of the Light and Dark brushes Noto
  already has, so *brushes per theme* and the Light/Dark switch are unchanged.
  An alias of a token a theme can change names the brush, never the colour.
- The contrast pairs move to one table in Core, used by the theme loader and by
  `DesignSystemGuardTests`.

**2026-12-02 — the Fill note style (#331).**

- **A third note colour style, `Fill`**, beside Background (the tint and marker) and
  Bar (the marker only): the note colour is the whole card. Six fills,
  `Note1FillColor` to `Note6FillColor` with their brushes, and one translucent
  veil, `NoteFillHoverColor`, which a filled card shows under the pointer, since
  the fill hides the card's own hover fill. Light fills are pastels of each tint's
  hue; Dark fills are the same hues dark. Each is chosen so the primary,
  secondary and link text keep 4.5:1 on it, and on it under the veil
  (`DesignSystemGuardTests`); there are no per-colour text tokens.
- **High contrast** gets the same keys and no fill: transparent by opacity, as the
  tints are, so the user's palette is what is drawn. Neither the marker nor the
  tint shows in Fill.
- **A coloured card is that colour read and edited alike.** The editor's surface is
  `NoteSurface` (Core): the tint, the card's own colour or the fill, laid over the
  card's colour (ADR-017's 2026-12-02 amendment). Theme files (ADR-023) set tints
  and markers as before; Fill colours are Noto's own and a theme cannot set them
  (the schema is unchanged).

**2026-12-02 — hover and pressed that suit any surface (#324).**

A note can be coloured, so the card's bar sits on any of seven fills. The
flat greys `InteractionHover` and `InteractionPressed` are right for a control
that *replaces* its fill (a list row, the filled button, the fold pill, the
ToggleSwitch aliases) and wrong for one that has none: on a Blue card a hovered
icon button was a grey box. Two roles are added, in all three dictionaries:

| Role | Light | Dark | High contrast | Used by |
| ---- | ----- | ---- | ------------- | ------- |
| `InteractionOverlayHover` | `#1A1A1A` at 8 % (`#141A1A1A`) | `#F2F2F2` at 8 % (`#14F2F2F2`) | Highlight | the subtle button and what is based on it (header button, Settings' subtle button, the card bar's, the format toolbar's), the header toggle |
| `InteractionOverlayPressed` | `#1A1A1A` at 14 % (`#241A1A1A`) | `#F2F2F2` at 14 % (`#24F2F2F2`) | Highlight | the same |

- **The shade is the text colour, translucent**, laid over whatever is behind
  the control. The box is therefore always a shade of its surface, on the
  sidebar, the card and every note colour, and it moves toward the glyph's own
  colour, so the hovered glyph keeps its contrast. A guard test holds the RGB to
  `TextPrimary` and the alphas to about 8 % and 14 %.
- **Contrast.** The glyph (`InteractionText`) over each overlay over the window,
  the sidebar, the input surface, the card in its three fills, and each of the
  six note tints over those card fills, is held to 3:1 (WCAG 1.4.11, non-text)
  in Light and Dark (`DesignSystemGuardTests`). Computed when these were chosen,
  the lowest is about 4.7:1 (Dark, pressed, on a tinted card), so the glyph also
  keeps text-level contrast and the 8 % and 14 % are chosen for how the box
  reads, not squeezed against the limit.
- **High contrast** keeps the user's palette: both roles are `Highlight` with
  `HighlightText` on it, exactly what `InteractionHover` and
  `InteractionPressed` are there. No colour is Noto's.
- **Unchanged:** `InteractionHover` and `InteractionPressed` (list rows,
  `ToggleSwitch*` aliases, the filled button, the fold pill) and the card's own
  `SurfaceCardHover` (the tint is laid over it, so a coloured card under the
  pointer is its tint over the lighter fill, the same as before). The pill keeps
  the flat fill: its opaque rest fill is replaced, as a filled button's is.
  A checked toggle keeps the selected fill under the pointer and the flat
  pressed fill while pressed; an overlay over its transparent rest would show it
  as off for the length of a click.
- **Themes (ADR-023).** The overlays are not theme properties. A theme's `text`
  and `background` are held to the mode (*the mode is honest*: dark text on a
  lighter background in `light`, the reverse in `dark`), so Noto's own overlay,
  which darkens in Light and lightens in Dark, always moves toward the text.
  When the theme loader's contrast table (ADR-023 §4) is built, it should also
  measure `text` over each overlay on the resolved surfaces, as the guard does for
  the built-ins; Noto's own colours pass it, so the fallback still ends.
- **Verification.** `Invoke-Visual.ps1` case 23 hovers the card bar's Colour
  button on a Blue card, in Light and Dark, and reads the pixel at the button's
  corner against the tint beside it: a small shade, not the flat grey.
- **With design system v2 (slice V3).** The subtle and icon buttons share a
  template of their own, `SubtleButtonTemplate`, whose states are the overlays;
  `ButtonTemplate` stays the Secondary button's, with the `ButtonHover` and
  `ButtonPressed` step. The header toggle takes the overlays while it is off and
  V3's selected ladder while it is on.

**2026-11-25 — theme files, as built (#269).**

- **An on switch takes the accent through `SelectionIndicator`**
  (`ToggleSwitchFillOn*`), as WinUI draws it otherwise; in high contrast,
  WinUI's own Highlight and ButtonFace. A focused input's underline stays the
  Windows accent (ADR-023's amendment).
- The six switch keys WinUI animates as colours stay colour aliases; a theme
  writes their values instead (ADR-023's amendment).

**2026-12-02 — popups take Noto's theme (#327).**

- **Why a popup can be in the wrong theme.** The window's content is pinned Dark
  (ADR-007, F2) and the chosen theme is set one level down, on the drawer. A menu
  or flyout the framework shows at an element is drawn in that element's theme,
  so Noto's own menus follow the drawer. The editor's right-click and selection
  menus are the framework's text command bar, built by the controls layer, and
  were drawn in the window content's theme: dark grey over a light card.
- **One place.** `PopupTheme.Themed()` is called on every flyout Noto builds in
  code (menus, `Flyout`s, the editor's context and selection flyouts), and from
  the `Opening` handler of a flyout declared in XAML. When the flyout has opened,
  the open popup holding its presenter (`FlyoutPresenter`, `MenuFlyoutPresenter`
  or `CommandBar`) is set to the theme of the element it was shown at. A new
  flyout that skips it fails `PopupThemeGuardTests`.
- **The theme, not the note's colour.** A menu is neutral over a coloured card.
  Only flyout presenters are set: a popup declared in XAML (the format toolbar)
  follows its tree, and an explicit theme would stop it following a theme change
  while open. High contrast is unchanged: its brushes are the system colours
  whatever theme is requested.
- **Tooltips and ComboBox lists** are not built by Noto. A ComboBox list is in
  the control's own tree and was measured in the chosen theme (Invoke-Visual case
  14); a tooltip is the framework's and is not measured yet.
- **Verification.** `PopupThemeGuardTests` holds the source facts;
  `Invoke-Visual.ps1` case 24 samples the editor's right-click menu in Light and
  Dark.

**2026-12-15 — design system v2, slice V2: Noto's own blue is the accent (D9).**

- **Supersedes the 2026-10-19 accent amendment** (*the selection indicator is the user's system accent … No Noto accent colour
  exists*) and the 2026-11-25 line that an on switch takes the accent through `SelectionIndicator`. Noto's own blue is the default
  accent in Light and Dark: `AccentFill` (#0F6CBD Light, #2D6EF5 Dark) behind `TextOnAccent`, `AccentForeground` and
  `SelectionIndicator` as ink (#0F6CBD, #60A5FA). No brush in Light or Dark names a `SystemAccentColor*` shade any more. On the
  owner's PC the Windows accent is grey, so a switch that was on and a selected row read grey; a fixed accent is measured.
  A theme file that sets `accent` still wins (ADR-023). Windows' accent as an opt-in setting is later work (#368). In high contrast
  the accent is Highlight (fill) and Hotlight (ink): the system's colours.
- **A colour and state ladder.** The control ladder (`SurfaceControl`, `…Hover`, `…Pressed`, `…Disabled`) a button or
  drop-down is filled with, so hover and pressed are a step from rest in Dark as in Light; `SurfaceFloating`; the border ladder
  (Subtle, Control 3:1, Strong, Elevated, Edge, Focus); text on a fill (`TextOnAccent`, `TextOnDanger`) and the selection fill
  (`TextSelection`); a fixed red `DangerFill`. `TextDisabled` and Dark's `BorderSubtle` change value. The Borders row of the
  token table is Subtle, Control, Strong, Elevated, Edge, Focus; the accent row is the `AccentFill*` and `AccentForeground`
  family, not four tokens.
- **A text field's focused border** is `AccentForeground`, and its selection `TextSelection`, through `TextControlBorderBrushFocused`
  and `TextControlSelectionHighlightColor`; the focus ring on a button stays the neutral two-tone (D-D). The field's accent
  *underline* in WinUI's own template is unchanged (a gradient brush).
- The spec is `docs/architecture/design-system-v2/colour.md`; `DesignContrastGuardTests` holds every ratio it states.

**2026-12-16 — design system v2, slice V3: button roles.**

- **Supersedes "one button role by decision"** (rule 4 was read to mean no primary, secondary or danger button; a surface had no
  need for one). Noto has five roles, each a style in `Buttons.xaml`: `PrimaryButtonStyle` (the accent fill, the one action a
  surface is for), `SecondaryButtonStyle` (the control fill and a hairline), `SubtleButtonStyle` (no fill, no border),
  `DestructiveButtonStyle` (the danger fill; the verb stays in the label, so it never rests on the red alone) and
  `IconButtonStyle` (the subtle button as a 32px square), plus `HeaderToggleButtonStyle` for the icon that stays on. A surface
  uses the role its action is, not a new style; a view's button names one (`DesignReuseGuardTests`). The old names
  (`FolderPaneButtonStyle`, `HeaderButtonStyle`, the Settings wrappers) are aliases until the Settings page moves.
- Buttons are 32 tall (`ControlHeightCompact`; 28 is `ControlHeightSmall`) with 12px of room each side, in the radius of the
  scale (`RadiusControl`, 8; an icon button's `RadiusInner`, 4). Every state is a token and a disabled button keeps its shape. A
  state change is an 83 ms colour fade (`MotionStateDuration`), not movement, so it is not gated on reduced motion.

**2026-12-02 — the scroll bar (#328).**

- **One `ScrollBar` style and template**, keyed `NotoScrollBarStyle` and also declared as
  the implicit style (an unkeyed style based on it), in `Styles/ScrollBar.xaml`, merged by
  `Generic.xaml` after WinUI's. The implicit style was meant to reach every `ScrollViewer`,
  `ListView`, `RichEditBox` and menu, framework templates included, because an implicit
  style in a later dictionary replaces the framework's; but the owner still saw the
  framework's bar on the note stack and Settings, and whether a bar made inside a framework
  template resolves it, against the framework's own unkeyed `ScrollBar` style, is not
  something the code can prove. So **nothing relies on it** (amended 2026-12-02): the
  `ScrollBars` behaviour (`Noto.Windows/ScrollBars.cs`) sets `NotoScrollBarStyle` as a local
  value on every `ScrollBar` it finds under a surface's root (`local:ScrollBars.Themed="True"`
  on the note stack, the folder list, Settings, Search, the Recycle Bin, Welcome and the
  editor host), idempotently, on load and on the root's layout passes until a bar exists,
  because a scroller's bars come from its template. Menus and combo boxes pop up outside
  those roots and are handed the same walk when they open. A guard test scans every view's
  `ScrollViewer` and list and fails if one is not under such a root. No view declares a bar
  or a style for one. The style is not based on the framework's; it keeps the framework's part names, state groups
  and state names (`CommonStates`, `ScrollingIndicatorStates`, `ConsciousStates`), which
  the framework's `ScrollBar` looks up and drives by name, and
  `DesignSystemGuardTests` reads them from the restored Windows App SDK package, so none
  is guessed. The bar is not a tab stop and its peers are the framework's: UI Automation's
  Scroll and RangeValue patterns and the keyboard are unchanged.
- **The look**, modelled on Microsoft Sticky Notes (thinned 2026-12-02, #335). A rounded
  thumb `ScrollBarThumbWidth` (4) across at rest; faded to `ScrollBarThumbIdleOpacity` while
  the viewer is not being read (the framework's `NoIndicator`), a faint indicator; widened to
  `ScrollBarThumbWidthExpanded` (6) in a stronger colour when the pointer is on the bar or it
  is dragged. The track is transparent, there are no arrow buttons (the step buttons stay as
  collapsed parts), and a thumb is never shorter than `ScrollBarThumbMinLength` (30). The
  strip it sits in is `ScrollBarThickness` (7), the widened thumb and its 1 px inset.
- **New colour roles**, in all three themes: `ScrollBarThumb` and `ScrollBarThumbHover`
  (each a Colour and a Brush), and `ScrollBarThumbIdleOpacity`. In Light and Dark they are
  the primary text colour at 50% and 70% alpha, so one pair reads on the sidebar, a card
  and a coloured card alike; `DesignSystemGuardTests` holds 3:1 against every surface a
  bar is drawn over (WCAG 1.4.11). The idle indicator is fainter by design and is not
  measured. In high contrast they map to system colours (`WindowText`, `Highlight` under
  the pointer, fully opaque), no colour is Noto's, and the shape is the same.
- **The page's margins and the bar (amended 2026-12-02, #335).** The bar is never drawn over
  a card, a row or a control. A page (the folder list, the note stack, Search, the Recycle
  Bin, Settings, Welcome) has one margin, equal on its left and its right: `PanePadding`
  (8), the widened thumb (6) and 1 on each side of it. Its viewer reaches into the
  right margin by that much (`ScrollBleed`, margin 0,0,-8,0) and pads its content back by the
  same (`ScrollInset`, padding 0,0,8,0), so the content ends where the page's content area
  ends and the bar, drawn at the viewer's right edge, is in the margin: 1 px of page between
  it and the content, 1 between it and the window's edge. **`ScrollBarGutter` is removed:**
  it was one-sided (16 on the right of Settings alone), so every other page's bar was over
  its content and no page had equal sides. `ScrollBarGapToContent` (1) is the token the
  guard holds the margin against. The three thickness tokens are one number written three
  times (a `Thickness` cannot reference a `Double`); `DesignSystemGuardTests` holds that they
  agree and that the margin holds the widened bar and a gap each side. A first
  version had a margin of 16; 8 is kept because a wider margin read as wasted space.
- **Auto-hide with the window (#335).** Like Sticky Notes' bar, every bar is fully hidden
  (opacity 0) while the Noto window is not the active window and comes back to the faint idle
  indicator, with the usual widening on the pointer, when it is active again. `MainWindow`'s
  `Activated` event (any state but `Deactivated` is active) calls
  `ScrollBars.SetWindowActive(bool)` once, and so does the Settings window's, so the bars show while
  either window is in front; the behaviour tracks every bar it styles by weak
  reference and fades the bar's visual opacity with a composition animation of
  `MotionSurfaceDuration` (the Fast motion role, 167 ms, read as `ContentMotion` reads it: no
  second number is kept; with Windows' "Animation effects" off the state is applied at once).
  The template's own state animations drive the thumb's opacity, a child, so the two do not
  meet.
  It is idempotent, a bar made later takes the current state when first styled, and it is for
  the UI thread only. In high contrast the bars are never hidden. The XAML `Window.Activated`
  event is used, the signal `MainWindow` already observes for deactivation, rather than the
  coordinator's process-wide `WM_ACTIVATEAPP`; that it fires while Noto is shown behind another
  window is for `Invoke-Visual.ps1` case 22 to show.
- **Decided, not built:** no scroll bar inside a note (#326); this style is the page's.
- **The editing card.** The editing card is 10 lines tall and nothing draws a bar inside
  a note (#326); the page (the stack, Settings, every scrolled surface) has the one thin bar.
  The editor host takes the behaviour too, so a bar that is ever shown inside a card is the
  same style.
- **Verification.** Guard tests hold the source facts (the tokens, the symmetric margins on
  each page, the `Activated` wiring); `Invoke-Visual.ps1` case 22 holds the pixels, on the
  note stack and on Settings: the thumb at rest is the design system's colour over what is
  behind it, is at most 8 px wide and is not the framework's, lies right of every card or
  row pixel, the left and right margins are equal within 1 px, and with another window in
  front it is gone (sampled before and after). A failure prints the sampled pixels.

**2026-12-26 — The redesign, phase 1: the look** ([plan](../architecture/responsive-ui-plan.md), decision C).

Paint and corners only. No control changes size and nothing moves.

- **The accent is the sunrise orange of the app icon**, not Noto's blue (replaces D9 of design system v2):
  `AccentFill` #E5482A Light, #FF7A52 Dark. It means one thing: the New button (phase 3) and a setting
  that is on. It carries a mark (a switch's knob, a plus), never text, so its bar is 3:1, not 4.5:1.
- **A primary button is filled with the text colour** (`ActionFill`, its hover and pressed, and
  `TextOnAction`): dark on Light, light on Dark. In high contrast it is Highlight, as the accent was.
- **Selection is quiet.** A selected row's pill and an icon toggle that is on take the text colour; the
  selected or edited card's edge is `BorderCardSelected`, the control border's grey; a focused field's
  edge is the text colour. High contrast is unchanged, except that no accent is involved.
- **The neutrals are a warm violet white and a violet black**: the page #F5F3F7 / #17131D, a card
  #FFFFFF / #241F2D, the text #1C1723 / #F4F1F7. A neutral button and a drop-down have a fill of their
  own, so they show on a card without a border. Links are the text colour, underlined.
- **The note colours** are redrawn as softer fills, with their markers at 3:1 or more on a card.
- **Corners:** the drawer 20, a card 18 (`RadiusCard`), a group and its controls 12 (`RadiusMedium`),
  a row and an icon button 10 (`RadiusRow`). `RadiusSmall` stays for a part of a text or a picture.
- **Every bar still holds**: `DesignContrastGuardTests` measures the new values in Light and Dark.

**2026-12-26 — The redesign, phase 2: the parts** ([plan](../architecture/responsive-ui-plan.md), sections 2 and 3).

- **`Noto.UI` may hold controls, presentation only.** Until now it was XAML resources. A control there knows its size,
  its slots and its states, never what is in them, and uses only .NET, WinUI and `Noto.UI` itself. The first are
  `AdaptiveHost`, `SurfaceHeader`, `ActionBar`, `Notice`, `EmptyState`, `SettingRow` and `SettingsGroup`. Their looks
  are implicit styles in the application's resources, never default styles: a default style is loaded from a second copy
  of the dictionaries, whose brushes a theme file (ADR-023) does not reach.
- **One place turns a width into a layout**, `AdaptiveHost`, by `LayoutRules` (Compact, Regular, Wide, and Short). It
  sets the visual states of the surface it holds. State triggers were tried first and do not work here: the framework
  does not make those declared below a surface's root.
- **One icon list**, `Tokens/Icons.xaml` with `Controls/Icons.cs` for code. No other file holds a glyph.
- **One type ramp**, `Styles/Typography.xaml`: 28/38, 26/34, 20/26, 15/21, 14/20, 13/18 and 12/16. Every named text
  style is based on a step of it and adds a colour or a margin, not a size.
- **Control sizes**: a button 40, an icon button in a header and a control in a settings row 36, an icon button in a
  card or a toolbar 32 (replaces the one height of 32 of design system v2).
- **A destructive button is a red tint with red text**, not a solid red. High contrast is unchanged.
- **The New button** (`NewButtonStyle`): the dark button with a plus on a sunrise disc. It is a surface's one main
  action, so it and Primary count together. It is on the empty folder list now, and on the drawer in phase 3.
- `tools/Noto.Gallery` shows every part at four widths in both themes and checks itself. It is built with the solution
  and never shipped.

These are held by `ComponentGuardTests`, `LayoutRulesTests` and `tools/validation/Invoke-Sizes.ps1`.

**2026-12-26 — The redesign, phase 3: the drawer** ([plan](../architecture/responsive-ui-plan.md)).

- **A card is lifted by a soft shadow, not outlined.** `SoftShadow` draws a small near-black picture stretched from its nine
  parts (`Assets/CardShadow.png`, `ButtonShadow.png`), so a list of cards costs no blur. It is a composition visual and not
  an `Image`, or each card would report itself to Narrator as big as its shadow (measured: 14 past every edge). Its strength
  is `ShadowOpacity`: 0.8 in Light, 1 in Dark, and 0 in high contrast, where the card has a line instead (`BorderCard`, clear
  in Light and Dark).
- **New parts:** `Card` (one white surface that holds rows: the folders, the bin), `ColorSwatch` (a note's own colour on its
  button, a spectrum for no colour) and the empty state's picture. The folder and bin lists are one card of rows with a line
  between them; a folder's icon stands on a tile (`SurfaceTile`).
- **The scroll room is on both sides:** `ScrollBleed` is -8,0,-8,0 and `ScrollInset` 8,0,8,0, so a card's shadow is not cut at
  its left edge. The page's margins are still equal.
- **An icon toggle that is on has the accent's colour**, on the selected fill. This reverses phase 2's grey glyph for this one
  part: the eye that says Noto is kept open is the only toggle in the header, and it has to be seen.
- **The New button is on every drawer surface**, one at a time: New folder with no folders, else New note at the bottom right,
  or in the middle of an empty folder.
- **What acts on a selection is there only with one.** The Recycle Bin opens with nothing selected and no Restore or Delete;
  after either, nothing is selected again.
- **A coloured note is its colour.** `Fill` is the note colour style for who has not chosen one; it was Background, the tint and
  the bar at the edge. All three stay in Settings, and a stored choice is kept.
- **A note's first line is its title**, in bold, on its card and in its editor (ADR-017, amended).
- **A checkbox is as dark as the text** (`TaskMark` is `TextPrimary`; it was `TextSecondary`) and filled when done. A colour
  code's square stands before the code and has a corner of its own, `RadiusColorChip` (2): `RadiusSmall` made it a dot.
- **An action with nothing to act on is not shown:** no Search in an empty folder, no + over an empty folder list, where New
  folder is the button under the message.

**2026-12-27 — The redesign, phase 5: menus and dialogs** ([plan](../architecture/responsive-ui-plan.md)).

- **One builder each:** `NotoMenu` and `NotoDialog`. Every menu row has an icon and its key, a choice of several has a tick, and
  only what deletes is red (`MenuItemDangerStyle`).
- **A menu is given a placement only when it needs one.** `FlyoutPlacementMode.Auto` is refused when the menu is shown
  (measured, WinUI 2.7.2: E_INVALIDARG, which ended Noto), though it is the enumeration's own value.

**2026-12-27 — The redesign, phase 6: the Settings window** ([plan](../architecture/responsive-ui-plan.md)).

- **A group is one card**, with a hairline between its settings (`SettingsGroup`, `SettingRow`). This reverses D16, a card for
  every setting: a page read as a column of boxes and not as a few subjects.
- **A switch has no words beside it.** This reverses D15. Where the thumb is and the accent fill say it, and a screen reader
  hears On or Off from the control.
- **A drop-down has no edge** in Light and Dark, as the button beside it has none: it is a fill, and its chevron (3:1 on that
  fill) says what it is. A text field and an off switch keep the 3:1 edge, and high contrast keeps the drop-down's.
- **New parts:** `PaneRow` (a row of a pane of places: the chosen one is a card with its icon in the accent's colour),
  `SegmentedChoice` (a choice of two or three shown whole: Mode) and `SurfacePane` (the pane's fill, a veil over whatever the
  window is, so it follows a theme file and is not one of its colours).
- **`SettingRow.Notes`** is what else a setting says under its name (a path, a result, a button about it). The row places it
  itself: a `ContentPresenter` bound to nothing takes the control's own Content, and one element in two places throws.
- **`AdaptiveHost.WideFrom`** lets a window say from what width it is Wide: 640 for Settings, 560 for the drawer.
- **`CenteredColumn`** puts a surface's one column in the middle by the room alone. A `MaxWidth` on what a `ScrollViewer`
  scrolls is centred by the width its words wish for, so in a Settings window wider than about 860 each page started somewhere
  else. What scrolls and has a widest size goes in this.
- **A shortcut is one row**: its name, its keys, its switch. The keys are the button that changes them (`SettingRow.Beside`,
  `SettingKeysButtonStyle`), so they are said once, and they can be changed while the shortcut is off. `KeyCaps` draws them:
  *Active* with an edge, *Idle* as an outline, *Fixed* as a fill with no edge, which is never something to press.

---

## Amendment: the last parts of the redesign (2026-12-27, #375, phase 8)

- **`Toast`** says what just happened over the foot of the surface it is about, with one button that takes it back. It is the action
  fill, dark on Light and light on Dark, so it is the one surface that stands out from the notes; its button is a primary button on
  the same fill. It goes after 8 seconds, never while the pointer is on it or focus is in it, and never takes focus. What it offers
  must be possible another way, since it goes: a deleted note is in the Recycle Bin.
- **The formatting toolbar** floats as a menu does: the floating surface and the soft shadow, its buttons in the order of the Format
  menu's first group. It still wraps to two rows in a narrow note, instead of moving buttons to a menu: a menu would take focus from
  the text, and the toolbar goes when the text has no focus.
- **`TextSelection` is solid.** Windows' editor ignores its alpha and writes the selected text in white, so 35 % of the accent was
  drawn as the whole accent: 3.9:1 in Light and 2.6:1 in Dark. It is now the accent darkened as little as white text needs
  (4.5:1), for a theme file's accent too.
- **The welcome** has Noto's one picture, in the sunrise (ADR-021). With the app's icon and the disc on New, that is everywhere the
  gradient is used as a surface.

---

## Alternatives rejected

| Option | Why |
| ------ | --- |
| **Style as you go** | The failure this ADR exists to prevent. |
| **A third-party control library** | A large dependency, a foreign visual identity, and Noto's surfaces are unusual enough that it would be fought as often as used. |
| **WinUI defaults only** | A reasonable starting point, but insufficient: note colours, the drawer, floating notes and density have no default. |
| **A full design-system package with docs site and versioning** | Disproportionate for one desktop application. |

---

## Future reconsideration criteria

Revisit if:

- the token set grows unwieldy and needs restructuring rather than extension
- Noto ships a second surface (a settings app, an installer UI) that should
  share tokens, justifying extraction into its own project
- the ADR-001 gate fails and Noto moves to WPF — tokens survive as a concept,
  but the resource mechanism is rewritten

Do **not** abandon tokens for expedience while building a screen. That is the
moment the system is worth the most.
