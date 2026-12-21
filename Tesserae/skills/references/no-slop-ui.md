---
name: no-slop-ui
description: Design and review rules for screens built with Tesserae - reuse the component that exists instead of writing a new one, let the theme own the look, give every view its loading/empty/error states, and avoid the generic AI-made-this look (gradients, glass, hero banners, metric-card walls, fake charts). Use before building or reviewing any screen, dashboard, form, table or new component in a Tesserae (C#/Transpose) app.
---

# No-slop UI with Tesserae

Build screens for people who have work to do: functional, honest, clean. A good
Tesserae screen looks like the rest of the toolkit because it *is* the rest of the
toolkit: stock components, the theme's tokens, a clear hierarchy, every state handled.

**Scope.** Apply this when the task is a screen, a dashboard, a form, a table, a
component or a design review. It never overrides product requirements,
accessibility, localization, data correctness or an application's own design
system: when the app already does something one way, match it.

## 1. Don't reinvent the wheel

The most common failure is not an ugly screen - it is a hand-rolled copy of a
component Tesserae already ships. The copy misses the theme (fifteen of them restyle
the stock components, none restyle yours), keyboard handling, accessible names, dark
mode, mobile mode, virtualization and every bug fix the original has had. Before
writing a component, a `Raw(...)` element or a block of CSS, **look**:

1. **Search the references.** Every component has a page here, named by its
   kebab-case slug. Search by what it *does*, not by the name you would give it:

   ```bash
   ls references/
   grep -ril 'drag'     references/    # what can be reordered
   grep -ril 'empty'    references/    # how lists show "nothing here"
   grep -ril 'shortcut' references/
   ```

   The category index in `SKILL.md` groups them by intent ("Lists & Data",
   "Feedback & Status", ...); scan the category that matches what you are making.
2. **Check the extensions.** A behaviour you want on an existing component is often
   an extension every component has - `.Tooltip(...)`, `.Collapse()`, `.Skeleton()`,
   `.AriaLabel(...)`, the sizing and spacing helpers. `references/icomponent.md`
   lists them all.
3. **Check the application and the packages it imports.** Tesserae is rarely the only
   component library in a project. The app usually has its own shared components (a
   record card, a page header, a picker for its own data), and the packages it
   references often ship more: other Tesserae packages (`Tesserae.Monaco`'s code
   editor, the components in a theme package such as `Tesserae.Themes.Curiosity`), a
   product SDK built on Tesserae, or the app's own shared libraries. Look in all of
   them before writing another one:

   ```bash
   grep -rn 'PackageReference\|ProjectReference' --include=*.csproj .   # what the project imports
   ls .claude/skills/                                                   # skills those packages installed
   grep -rln ': IComponent\|ComponentBase' --include=*.cs .              # the app's own components
   ```

   A package that ships a skill (as Tesserae does) has its component list there; for
   one that does not, read its documentation or the XML docs beside its DLL. Prefer
   the most specific match: a component the app or its SDK already built for this
   exact data beats a generic Tesserae one, and both beat a new one.
4. **Compose, then configure, then extend.** Most "new components" are a `Stack` of
   existing ones with fluent configuration. Write a new `IComponent`
   (`references/creating-a-component.md`) only when composition cannot express it,
   and then build it *out of* Tesserae components and tokens.

| You are about to build | It already exists |
|---|---|
| a spinner, a rotating icon, a CSS ring | `Spinner()` / `Spinner.Ring()` - the only spinner; themes restyle it |
| a shimmer / grey placeholder block | `Skeleton()`, or `.Skeleton()` on a `Stack` - the only placeholder |
| "No items" text, an empty-state panel | `EmptyState(text, icon)` with an `.Action(...)`, handed to `.WithEmptyMessage(...)` on a list; `Message(...)` with `.Illustration(...)` for a drawing |
| an alert strip, an inline error | `Message(...).Variant(...)`, `Banner(...)` |
| a "saved!" popup, a transient notice | `Toast()` (`.Success` / `.Error` / ...), `SaveButton`, `SavingToast` |
| a table with sorting / columns | `DetailsList<T>`, `DetailsGrid`, `DataTable` |
| a list with a search box over it | `SearchableList<T>` / `SearchableGroupedList<T>` |
| a very long list | `VirtualizedList`, `InfiniteScrollingList` |
| a list of cards in a grid | `ItemsList(items, columns...)` |
| drag-to-reorder | `SortableStack` |
| a tree / folder view | `Tree()`, `FileExplorerList` |
| tabs, a segmented switch | `Pivot`, `SegmentedPivot`, `CardPivot` |
| a page header with breadcrumbs and actions | `Hub(...)` / `HubHeader(...)`, `Breadcrumb` |
| a toolbar, an overflow "..." menu | `CommandBar`, `OverflowSet`, `ContextMenu`, `Menu` |
| a modal, a side sheet, a confirm box | `Modal`, `Panel`, `Drawer`, `Dialog` |
| a popover, a hover hint | `Popover`, `.Tooltip(...)` |
| the applied filters above a list, "Clear all" | `FilterBar` |
| a copy button, a read-only link or API key | `CopyButton`, `CopyField` |
| "5 minutes ago" | `RelativeTime` |
| a status pill, a count, a tag | `Badge`, `InlineLabel`, `TagsInput` |
| a big number with a trend | `Metric`, `TrendBadge`, `Sparkline` |
| a chart | `references/charts.md`, `FlintChart`, `BarList`, `TreeMap`, `ActivityCalendar` |
| a key/value details panel | `MetadataPanel`, `PropertyGrid` |
| a multi-step form | `Stepper`, `Questionnaire` |
| inline-editable text | `EditableLabel`, `EditableArea` |
| form validation | `Validator` |
| "you have unsaved changes" | `UnsavedChangesGuard` |
| a keyboard-shortcut hint, a command palette | `KeyboardShortcut`, `ShortcutGuide`, `CommandPalette` |
| an avatar, initials in a circle | `Avatar`, `PixelAvatar` |
| a progress bar for a long job | `ProgressIndicator`, `ProgressRing`, `LiveProgress`, `DeferWithProgress` |
| a collapsible section | `Expander`, `Accordion`, `SectionStack` |
| a sidebar / app navigation | `Sidebar`, `Sidenav`, `Navbar` |
| a JS library's widget | `references/wrap-a-javascript-library.md` - wrap it once, as a component |

If the stock component is *almost* right, prefer its configuration methods, then a
theme rule, then a feature request upstream - not a fork with one change.

## 2. Let the theme own the look

Tesserae apps run under switchable themes (`references/custom-themes.md`). The theme
decides fonts, colours, radii, shadows, borders and motion; your code decides
structure, hierarchy, spacing and copy. Anything you hard-code is wrong in at least
one theme and usually in dark mode.

- **Colours are tokens.** `Theme.Default.Foreground`, `Theme.Secondary.Foreground`,
  `Theme.Primary.Background`, `Theme.Danger.Background`, `Theme.Colors.Neutral100`
  ... - never a hex literal, never an inline `var(--tss-...)` string
  (`references/theme-colors.md`). An app that needs its own brand colour sets it
  once with `Theme.SetPrimary(...)` or a `ThemeBuilder`.
- **Text sizes and weights are tokens.** `.Small()`, `.Medium()`, `.Large()`,
  `.SemiBold()`, `.Bold()` - not a pixel `font-size`. Two font families exist
  (sans and mono); don't name a third.
- **Style through fluent helpers**, not `Render().style.x = ...`. `.Style(s => ...)`
  is the one escape hatch for a property with no helper (`references/styling.md`).
- **Radius, shadow and border come with the component.** A `Card` already has the
  theme's radius and edge. Don't add `border-radius: 24px`, a drop shadow or a
  gradient to make something "pop".
- **Look at it in more than one theme.** Light and dark at least; a theme with
  strong opinions (Kontrast for focus and contrast, Graustufe for colour-only state
  and motion) finds what the default theme hides.

## 3. Hierarchy and layout

- **One primary action per view.** `.Primary()` means "the thing to do here".
  Everything else is a default button, a command in a `CommandBar`, or a menu item.
- **One alignment.** Pick a left edge and keep it. Center text only in genuinely
  centered surfaces (an empty state, a dialog with one message).
- **Spacing from a scale, between components as margin.** Use a small set of
  values (4 / 8 / 12 / 16 / 24 / 32 px) and `Stack.Gap(...)` or `.M*()` between
  siblings; `.P*()` is a component's own inner padding (see `SKILL.md`).
- **Content first.** An internal tool opens on the work: the list, the record, the
  form. No hero section, no welcome banner, no marketing headline above a table.
- **Dense where people scan, airy where they read.** Tables and lists can be
  compact; long-form text gets a readable measure (`.MaxWidth(...)`, about 70ch).
- **Responsive by construction.** `Stack.Wrap()`, `Grid` with fractional tracks,
  `.Grow()` / `.MinWidth(...)` instead of fixed pixel widths on everything.
  Check `Theme.IsMobile` only for what truly differs on a phone.

## 4. Every state, not just the happy path

A screen is unfinished until each of these is drawn:

| State | Use |
|---|---|
| loading | `Skeleton` shaped like the result, or `Defer(...)` (which shows the spinner) |
| empty | `EmptyState(...)` with one line and the action that fills it, through `.WithEmptyMessage(...)` on a list |
| error | `Message(...).Variant(MessageVariant.Error)` / `Banner` with what failed and a retry |
| partial / slow | `LiveProgress`, `ProgressIndicator`, `DeferWithProgress` |
| saving / saved | `SaveButton`, `SavingToast`, `Toast().Success(...)` |
| disabled | `.Disabled()` plus a `.Tooltip(...)` saying why |
| too much | pagination, virtualization, `OverflowTooltip`-style ellipsis - not a page that grows forever |

Update in place rather than rebuild: bind text with `TextBlock(observable, ...)`,
change one child of a `Stack`, use `ObservableStack` / `KeyedObservableStack` for
lists (`references/observables.md`). `DeferSync` over an observable rebuilds the
subtree on every change and flickers.

## 5. Copy: fewer words

People scan, they don't read. Start with no text; add one short line only where the
controls can't say it. An action is a button named after it, not a sentence with a
link. Explanations go in a `.Tooltip(...)`. Don't restate the title, the label next
to it, or what a control obviously does. Every visible string goes through the
app's translation (`.t()`) if it has one.

## 6. Hard rules - the AI-made-this look

Don't ship any of these unless the application's own design system asks for it:

- decorative gradient backgrounds, glassmorphism panels, blur behind ordinary content
- hero sections, eyebrow labels above headings, emoji in headings
- a wall of identical metric cards as the default dashboard - lead with the list or
  chart people act on, and use `Metric` for the two or three numbers that matter
- fake or placeholder charts, sparkline decorations with made-up data
- hover animations that move or scale things (`transform` on hover); motion is
  opacity or colour, short, and comes from the theme
- pill-shaped buttons everywhere, oversized radii, large dramatic shadows
- coloured status dots drawn with `::before` - use `Badge` / `InlineLabel` with text,
  since colour alone does not carry state
- decorative badges in navigation, counters that are always "New"
- a hand-picked font stack, hex colours, pixel font sizes
- icons without meaning: an icon earns its place by being scannable; build it with
  `Icon(UIcons.X)` (hidden from screen readers) and name an icon-only button with a
  tooltip or `.AriaLabel(...)` (`references/accessibility.md`)
- a new component, CSS keyframe or JS listener for something in section 1's table

## 7. Review checklist

Before calling a screen done, take a screenshot (light and dark) and check:

- [ ] Every custom piece was looked for first (Tesserae references, extensions, the
      app, and the other packages it imports).
- [ ] No hex colours, pixel font sizes, `Render().style` or ad-hoc CSS.
- [ ] One primary action; one left edge; spacing from the scale.
- [ ] Loading, empty, error and disabled states are drawn.
- [ ] Every control has an accessible name; state is never colour alone.
- [ ] Nothing in section 6.
- [ ] Every line of text answers a question someone would ask; the rest is gone.

Related: `references/styling.md`, `references/theme-colors.md`,
`references/custom-themes.md`, `references/accessibility.md`,
`references/creating-a-component.md`, `references/observables.md`.
