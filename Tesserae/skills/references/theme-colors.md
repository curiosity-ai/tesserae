---
name: theme-colors
description: The static `Theme` class for switching light/dark mode and overriding primary/background colors at runtime. Use when toggling themes or recoloring a Tesserae (C#/Transpose) app.
---

# Theme Colors

`Theme` manages the app theme via CSS variables: switch between light and dark mode and override the primary/background palette at runtime. (For the raw named palette and the `Color` helper, see the colors skill.)

## Methods

- `Theme.Light()` — switch to light mode.
- `Theme.Dark()` — switch to dark mode (toggles the `tss-dark-mode` body class).
- `Theme.SetPrimary(Color light, Color dark)` — set primary color for both modes. It also drives the
  colors derived from it: `--tss-link-color` (links, `Badge().Info()`) and `--tss-highlight-color`
  (marked search terms, see `omni-result.md`). In dark mode the link color is the primary lightened, where it has to be,
  until it reads as text (4.5:1); `ThemeBuilder.Primary` does the same.
- `Theme.SetBackground(Color light, Color dark)` — set background for both modes.
- `Theme.SetHighlight(Color light, Color dark)` — set the highlight color (`--tss-highlight-color`)
  for both modes, so marked text stops following the primary color. What is set here wins over
  `SetPrimary` whatever order the two are called in.
- `Theme.ResetHighlight()` — drop an explicit highlight color and go back to following the primary.

## Properties

- `Theme.IsLight` / `Theme.IsDark` — current mode (bool).
- `Theme.IsDarkSignal` — the mode as an `IReadable<bool>` (Transpose.Signals). It changes in the same call as `Dark()` / `Light()`, so a binding follows it with no event to unsubscribe: `TextBlock(() => Theme.IsDarkSignal.Value ? "Dark" : "Light")`. See `signals.md`.
- `Theme.Default`, `Theme.Primary`, `Theme.Secondary`, `Theme.Danger`, `Theme.Warning`, `Theme.Success` — color accessors exposing `.Background`, `.Foreground`, `.Border`, etc.
- `Theme.Warning` — the warning tone, `.Background` and `.Foreground` only (no border or hover tokens exist for it).
- `Theme.Default.Highlight` — the highlight color as a CSS variable reference, for drawing your own marked text with it. It is an accent, picked for marks and fills (3:1): Curiosity's is 4.08:1 on its page. Draw small text in `var(--tss-link-color)` instead.
- `Theme.Fonts.SansSerif` / `Theme.Fonts.Monospace` — the two font stacks the toolkit draws with, as CSS variable references. See `styling.md`.
- `Theme.OnThemeChanged` — raised on the light/dark switch, on `ThemeBuilder.Apply()` /
  `Theme.ResetBuild()`, and on `SetCustomTheme` / `ClearCustomTheme`. `SetPrimary`,
  `SetBackground` and `SetHighlight` rewrite their CSS variables without raising it.
  It is a **static** event, so a component that subscribes must unsubscribe when it is
  removed, or it keeps itself and its DOM alive for the life of the page. Anything that
  reads a theme value into a non-CSS form (a hex string for a canvas or a JS library) has
  to recompute here — see `colors.md` and `wrap-a-javascript-library.md`.

## Example

```csharp
using static Tesserae.UI;

Stack().Children(
    TextBlock(() => Theme.IsDarkSignal.Value ? "Dark theme" : "Light theme").Medium(),
    HStack().Children(
        Button("Dark").OnClick(() => Theme.Dark()),
        Button("Light").OnClick(() => Theme.Light())));

// Runtime recolor
Theme.SetPrimary(Color.FromString("blue"), Color.FromString("lightblue"));
Theme.SetBackground(Color.FromString("white"), Color.FromString("#333"));

// The highlight follows the primary color unless you say otherwise
Theme.SetHighlight(Color.FromString("#b45309"), Color.FromString("#fbbf24"));
```

## Related

- ThemeBuilder — the whole palette in one fluent call — `theme-builder.md`
- Custom themes — a whole packaged look, switched at run time (`ICustomTheme`); these values still apply on top of one — `custom-themes.md`
- Colors (palette constants + Color helper) — `colors.md`
- Gradients — `gradients.md`
- Full docs & API: `/tesserae/theming/theme-colors`
