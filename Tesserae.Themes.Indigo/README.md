# Tesserae.Themes.Indigo

A utility-first web application look as a [Tesserae](https://github.com/curiosity-ai/tesserae) custom theme,
named after its one accent colour: Inter on a cool gray ramp, one indigo accent, fields edged with an inset
1px ring that becomes a 2px indigo ring on focus, rounded-md corners, soft two-layer shadows, white cards with a
hairline ring, and soft tinted badges. Light and dark (`UI.Theme.Dark()`) are both covered.

The colours, type scale, radii and shadows follow the default scales of Tailwind CSS (MIT-licensed),
re-expressed as Tesserae stylesheets. The package ships none of that project's code and is not affiliated with it.

```csharp
using Tesserae;
using Tesserae.Themes.Indigo;

await UI.Theme.SetCustomTheme(IndigoTheme.Instance);   // activate
await UI.Theme.ClearCustomTheme();                           // back to the default look
```

The theme adds `tss-theme-indigo` to `document.body` while it is active, and every rule in its stylesheet
is scoped under that class. The stylesheet (`assets/css/tss-theme-indigo.css`) and the font
(`assets/fonts/indigo/`) are copied into your app's output on build, but the stylesheet is not linked from
`index.html`: it is fetched the first time the theme is activated.

Inter is bundled as a variable font (SIL Open Font License 1.1, license text beside it) under its own family name,
so the theme makes no request to a third-party font host and never collides with another theme's Inter.

## The language

| | Light | Dark |
|---|---|---|
| Page / text | white / gray-900 `#111827` | gray-900 `#111827` / white |
| Secondary text | gray-500 `#6b7280` | gray-400 `#9ca3af` |
| Accent (primary, selection, focus) | indigo-600 `#4f46e5` | indigo-500 `#6366f1`, text indigo-400 |
| Rules and control rings | gray-200 / gray-300 | white/10 |
| Success / warning / danger | green-600 / yellow-500 / red-600 | green-600 / yellow-400 / red-500 |

The rules every stylesheet in the package follows:

1. **One gray, one accent.** Indigo marks the primary action, what is selected and what has focus. Red, green and
   yellow only ever mean danger, success and warning.
2. **Inter at text-sm.** 14px on a 20px line, 12px/16px small print; weight 600 labels (buttons, headings, table
   heads), 500 for badges, tabs, form labels and checkbox / radio labels.
3. **Corners**: rounded-md (6px) on controls, rounded-lg (8px) on cards, menus and dialogs, full on toggles and pills.
4. **Edges are rings.** Fields carry an inset 1px gray-300 ring plus shadow-sm (selects the ring alone); cards and floating
   panels carry a gray-900/5 ring under their shadow. An edge never changes a control's size.
5. **Focus**: a field turns its ring into 2px indigo inside its own edge; buttons and tabs draw the toolkit's inset
   ring in indigo; anything else gets a 2px indigo outline 2px off the control.
6. **Depth** is the five-step shadow scale (sm, base, md, lg, xl), the same 5-10% black in both modes; in dark
   mode the white/10 rings carry the edges, and rules and hover washes are translucent white (white/10, white/5)
   so they read on a card as well as on the page.
7. **Buttons** have no minimum width, a 50% disabled state that keeps their colour, a 28px small size with 4px
   corners, and a link button that is bare indigo text. The default button stays a ghost (toolbars are built from it);
   the framework's white "secondary" button has no Tesserae counterpart.
8. **Badges are soft**: 24px, a 50 tint, 700 text and an inset ring of the 600/700 at 10-20%, in every tone.
9. **A Banner is the alert** (rounded-md, p-4, 50 tint, no border, bare 400 icon, 800 title, 700 text); in a toast
   it is the white notification. **A titled Card is one surface**: white, shadow and ring, the title row split from
   the body by one gray-200 rule.
10. **Scrollbars**: a slim rounded thumb on a clear track: a ghost at rest, gray while the pointer is over the
   scroller, darker under the pointer, indigo while dragged. CSS only.
11. **Chart series** follow indigo, cyan, amber, pink, emerald, violet, orange and slate (`--tss-chart-series-N`).

Tokens are `--tss-ig-*`, declared once in `tss.common.css`, light and dark; the component stylesheets read those
rather than hex values.
