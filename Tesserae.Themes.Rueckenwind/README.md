# Tesserae.Themes.Rueckenwind

A utility-first web application look as a [Tesserae](https://github.com/curiosity-ai/tesserae) custom theme
(*Rückenwind* is German for "tailwind"): Inter on a cool gray ramp, one indigo accent, fields edged with an inset
1px ring that becomes a 2px indigo ring on focus, rounded-md corners, soft two-layer shadows, white cards with a
hairline ring, and soft tinted badges. Light and dark (`UI.Theme.Dark()`) are both covered.

The colours, type scale, radii and shadows follow the default scales of the MIT-licensed utility-first CSS
framework of that name, re-expressed as Tesserae stylesheets. The package ships none of that project's code and
is not affiliated with it.

```csharp
using Tesserae;
using Tesserae.Themes.Rueckenwind;

await UI.Theme.SetCustomTheme(RueckenwindTheme.Instance);   // activate
await UI.Theme.ClearCustomTheme();                           // back to the default look
```

The theme adds `tss-theme-rueckenwind` to `document.body` while it is active, and every rule in its stylesheet
is scoped under that class. The stylesheet (`assets/css/tss-theme-rueckenwind.css`) and the font
(`assets/fonts/rueckenwind/`) are copied into your app's output on build, but the stylesheet is not linked from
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
2. **Inter at text-sm.** 14px/20px body, 12px/16px small print; weight 600 labels (buttons, headings, table heads),
   500 for badges and tabs.
3. **Corners**: rounded-md (6px) on controls, rounded-lg (8px) on cards, menus and dialogs, full on toggles and pills.
4. **Edges are rings.** Fields and selects carry an inset 1px gray-300 ring plus shadow-sm; cards and floating
   panels carry a gray-900/5 ring under their shadow. An edge never changes a control's size.
5. **Focus**: a field turns its ring into 2px indigo inside its own edge; buttons and tabs draw the toolkit's inset
   ring in indigo; anything else gets a 2px indigo outline 2px off the control.
6. **Depth** is the five-step shadow scale (sm, base, md, lg, xl). Dark mode drops card shadows and leans on
   white/10 rings.
7. **Badges are soft**: a 50 tint, 700 text and an inset ring of the 600 at 10-20%, in every tone.
8. **Scrollbars**: a slim rounded thumb on a clear track: a ghost at rest, gray while the pointer is over the
   scroller, darker under the pointer, indigo while dragged. CSS only.
9. **Chart series** follow indigo, cyan, amber, pink, emerald, violet, orange and slate (`--tss-chart-series-N`).

Tokens are `--tss-rk-*`, declared once in `tss.common.css`, light and dark; the component stylesheets read those
rather than hex values.
