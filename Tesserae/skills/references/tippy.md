---
name: tippy
description: Tooltip support for any IComponent (wraps Tippy.js), accepting text or component content. Use when attaching hover tooltips/popovers in a Tesserae (C#/Transpose) app.
---

# Tippy

Tooltips for components, via the `.Tooltip()` extension on `IComponent`. Content can be plain text or any Tesserae component; tooltips can be made interactive (clickable content).

## Methods

`.Tooltip(...)` (extension on `IComponent`), two overloads:

- `.Tooltip(string text, TooltipAnimation animation = None, TooltipPlacement placement = Top, int delayShow = 250, int delayHide = 0, bool followCursor = false, int maxWidth = 350, bool arrow = false, string theme = null, IComponent parent = null)`
- `.Tooltip(IComponent tooltip, bool interactive = false, …the same options…)` — for component-based tooltips.

The string overload shows `text` as text, never as HTML (a `\n` in it starts a new line). A tooltip that needs
markup is built from components and passed to the second overload.

Set `interactive: true` (component overload only) to let users select/click inside the tooltip.
`.RemoveTooltip()` takes one away again.

On a touch screen a tooltip only opens when it is `interactive`: a finger cannot hover, and a tap would leave the hint
over what the control opened. Never put something a user needs only in a plain tooltip.

`Tippy.ShowFor(IComponent component, IComponent tooltipContent, out Action hide, …)` — show a tooltip programmatically; `hide` is an out-action to dismiss it.
It returns `false` and shows nothing when the host is not in the page or is hidden (`display: none` on it or an
ancestor, such as a closed dock pane); `onHiddenCallback` has then already run. A shown popover closes, and runs
`onHiddenCallback`, when its host is removed or hidden. Under a mouse it closes `delayHide` ms after the pointer leaves
(unless `manualTrigger: true`); on touch it stays until a tap outside it.

## Example

```csharp
using static Tesserae.UI;

Stack().Children(
    Button("Simple").Tooltip("Just text"),

    Button("Rich").Tooltip(
        Stack().Children(
            TextBlock("Header").SemiBold(),
            TextBlock("A stack of components."))),

    Button("Interactive").Tooltip(
        Button("Click me").OnClick(() => Toast().Success("Clicked!")),
        interactive: true));
```

## Related

- Toast — `toast.md`
- Full docs & API: `/tesserae/feedback/tippy`
