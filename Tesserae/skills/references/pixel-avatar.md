---
name: pixel-avatar
description: An animated pixel-art cat avatar drawn as one absolutely-positioned div per pixel, with sixteen coat designs and fifteen animations - including one where it works at a laptop - and costumes for eighteen days of the year, attachable to any other component. Use when adding a small animated mascot or decorative character to a Tesserae (C#/Transpose) app.
---

# PixelAvatar

`PixelAvatar` renders an 11x8 pixel-art sprite (the cat in ten columns, plus a spare column behind him that only the tail's flick in `WorkIdle` reaches; the box is the ten columns, and the spare one draws outside it) as a grid of absolutely positioned square
divs. The artwork lives in the library as a byte grid of palette indices
(`PixelAvatarSprites`), so all sixteen designs share the same frames and differ only in
their `PixelAvatarPalette` — switching design rewrites eleven CSS variables and repaints
nothing.

It is decorative, not a user representation. For user images and initials use
`Avatar` / `Persona` instead (`avatar.md`).

## Create

`UI.PixelAvatar(byte key, PixelAvatarDesign design = PixelAvatarDesign.Black, PixelAvatarAnimation animation = PixelAvatarAnimation.Idle)`.
Bring factories into scope with `using static Tesserae.UI;`.

The **key** is the first argument because the artwork is not shipped in the clear: the sprite
sheet lives in the library run-length-encoded and scrambled, and the library does not carry the
key to unscramble it. Your application does, and passes it here — the first avatar you construct
decodes the sheet for every one after it. Keep it in one constant of your own:

```csharp
internal static class SpriteKey { internal const byte Value = 42; }

var cat = PixelAvatar(SpriteKey.Value, PixelAvatarDesign.Orange);
```

This is obfuscation, not security: a key the browser has to see is readable by anyone who looks, and
it only keeps the artwork out of casual sight in the shipped JavaScript. Every entry point that
*builds* an avatar takes the same key — `UI.PixelAvatarBadge`, the `ChatMessage` design overload,
`WithPixelAvatar(key, design, anchor)` — while the ones handed an avatar you already built do not, and
`PixelAvatarSprites.Get` throws until some avatar has supplied it.

The animation timer only runs while the avatar is mounted, so one inside a hidden tab or a removed
subtree costs nothing.

## Key configuration

- `.PixelSize(int)` — CSS pixels per sprite pixel; default `PixelAvatar.DefaultPixelSize` (4), giving a 40x32 avatar. `RenderedWidth` / `RenderedHeight` report the result.
- `.Facing(PixelAvatarFacing)` — `Right` (the artwork's own direction) or `Left` to mirror it, instantly. `FacingValue` reads it back.
- `.Turn(PixelAvatarFacing, int durationMs = PixelAvatar.DefaultTurnDurationMs)` / `.TurnAround(...)` — change direction by pivoting the sprite about its vertical axis under a perspective scaled to the avatar's own width, so it reads as the cat physically turning rather than its pixels swapping sides. Turning to the direction it already faces does nothing.
- `.Speed(double)` — playback multiplier; values above 1 play faster. It scales the resting holds below along with the frames.
- `.Play(PixelAvatarAnimation)` — restart on a new animation. `.Pause()` / `.Resume()` / `.IsPaused`, and `.GoToFrame(int)` to hold a specific frame.
- `.SetDesign(PixelAvatarDesign)` — swap the coat. See **Custom palettes** below for the ways to supply your own colors.
- `.Outline(bool = true)` — a hairline halo in the theme's contrasting color, **on by default**. Several palettes contain pure white (`White`, `SpottedGrey`, `SpottedOrange`) and several near-black (`Black`, `Tuxedo`, `Siamese`), so without it those designs disappear against one theme or the other. `.OutlineColor(string)` overrides the color, which defaults to translucent black in light mode and translucent white in dark mode.
- `.OnAnimationStarted((avatar, animation) => ...)` / `.OnAnimationFinished((avatar, animation) => ...)` — the second fires when a non-looping animation reaches its last frame, just before its follow-up takes over; calling `Play` from the handler suppresses that hand-over.
- `.ReactToClicks(bool = true)` — the built-in click reaction; see **Clicking the cat** below.
- `.PropColors(Color body, Color lit = null, Color shadow = null)` — recolor the laptop; see **Working at a laptop** below.

`PixelAvatarDesign`: `Black`, `Orange`, `White`, `Beige`, `Siamese`, `SpottedGrey`,
`SpottedOrange`, `Tuxedo` (extracted from the source sprite sheets), plus `Grey`, `Sparkle`
(violet with magenta markings), `Lynx` (tawny with dark ear tufts and spots), `Sudo`
(near-black navy with an electric blue accent on the ear tips; the admin assistant's cat), `Echo`
(Sudo's tones reversed, pale grey and paper with the same ear tips; the user-facing assistant's cat - the
two are a pair and one is never used for the other), `Cobalt` (royal blue under a
navy head, with a sky-blue chest and silver paws), `Ember` (coral red with amber ears and tail)
`Bubblegum` (hot pink with a peach chest and a mint sock), and three more coats made for Stage's
agents: `Scout` (Lynx warmed to gold, with dark ear tufts), `Schema` (Cobalt with pale ear tips) and
`Sage` (coral with amber ears, tail and chest), which are authored against the same palette indices. `PixelAvatarPalettes.All` enumerates them and
`PixelAvatarPalettes.Get(design)` returns the palette.

`PixelAvatarAnimation`: `Move`, `Idle`, `Interact`, `JumpUp`, `JumpDown`, `Startle`,
`Stretch`, `Sit`, `SitIdle`, `Crouch`, `CrouchIdle`, `Sleep`, `SleepIdle`, `Work`, `WorkIdle`,
plus `AutoIdle`. `PixelAvatarSprites.All` enumerates the fifteen that have artwork and
`PixelAvatarSprites.Get(animation)` returns the frames, frame duration, and whether it loops.

`Move`, `Idle`, `SitIdle`, `CrouchIdle`, `SleepIdle` and `WorkIdle` loop forever. The rest play
once and hand over: `Sit` settles into `SitIdle`, `Crouch` into `CrouchIdle`, `Sleep` into
`SleepIdle`, `Work` into `WorkIdle`, `Stretch` into `Sit`, `JumpUp` into `JumpDown`, and
`Interact`, `JumpDown` and `Startle` return to `Idle`.

### Resting

The three resting poses — `Idle`, `SitIdle` and `CrouchIdle` — **hold their first frame for a
random 5 to 10 seconds** before playing their cycle and settling again, rather than looping
continuously. A cat cycling three frames forever reads as fidgeting; one that holds still and
twitches every few seconds reads as resting. `PixelSpriteAnimation.Rests` / `.RestMinMs` /
`.RestMaxMs` expose it, and `.Speed()` scales the hold along with everything else.

**`AutoIdle`** is a resting *behaviour* rather than an animation: it has no artwork of its own,
starts from `Idle`, and at the end of each rest either stays put or drifts to another resting
pose, wandering between standing, sitting and crouching. Use it wherever a cat is just hanging
around; use plain `Idle` when you want exactly that pose and nothing else.

Sleeping is part of the same behaviour. Once an auto-idling cat has rested for `SleepAfter`
(60s by default) it curls up on its own — `Sleep`, then `SleepIdle` — and `Wake()` brings it
back with a `Stretch` and a `Startle` before handing it to `AutoIdle` again. Playing an
animation directly never puts a cat to sleep; only `AutoIdle` does.

While auto-idling, `CurrentAnimation` reports whichever pose is actually showing,
`IsAutoIdling` reports the behaviour, and `IsAsleep` covers `Sleep` and `SleepIdle`. Any
explicit `Play` of something else turns auto-idling off; the internal hand-overs do not.

Every delay in the flow is configurable, and every one is drawn at random inside its range or
jittered by ±20% on use, so nothing the cat does lands on a stopwatch:

- `.RestDelay(minMs, maxMs)` — overrides how long each resting pose holds its first frame. Zero for both restores the built-in 5–10s.
- `.SleepAfter(ms)` — resting time before it sleeps, jittered on use. `PixelAvatar.DefaultSleepAfterMs` is 60000; pass zero to keep it awake indefinitely.
- `.Wake()` — restarts the sleep countdown, and plays the wake-up performance if the cat was actually out.

## Working at a laptop

`Work` sits the cat down beside a closed laptop and opens the lid over four frames, then
hands over to `WorkIdle`: paws on the keyboard, holding still for a random 1.2 to 3.2 seconds and
then tapping out a short burst, with the screen changing and the tail twitching as it goes. It is
the same resting mechanism as the other `*Idle` poses — a cat typing without pause reads as a
machine.

```csharp
var cat = PixelAvatar(SpriteKey.Value, PixelAvatarDesign.Orange, PixelAvatarAnimation.Work).PixelSize(8);
```

These two are the only animations that draw something other than the cat, and the laptop is
deliberately **not** part of the coat. A `PixelAvatarPalette` describes a cat, so putting the
laptop in it would mean every one of the sixteen designs — and every custom palette — inventing a
laptop color for itself, and a ginger cat would get a ginger laptop. The artwork carries
`PixelAvatarSprites.PropSize` (3) **prop indices** above the palette's own
`1..PixelAvatarSprites.PaletteSize`, up to `PixelAvatarSprites.HighestIndex`:

| Index | Constant | What it draws |
|---|---|---|
| 12 | `PixelAvatarSprites.PropBodyIndex` | the shell and the keyboard |
| 13 | `PixelAvatarSprites.PropLitIndex` | the screen |
| 14 | `PixelAvatarSprites.PropShadowIndex` | the screen as it dims between keystrokes (the closed lid is the shell's colour) |

They are painted from three CSS variables of their own — `--tss-pxav-prop`,
`--tss-pxav-prop-lit` and `--tss-pxav-prop-shadow` — which the stylesheet defaults to the Curiosity
website's laptop: ash, ink-2 and slate (`#8A9099`, `#C5C9CE`, `#2A2F38`) on a light page, and on a
dark one (`.tss-dark-mode`) one step lighter where slate would vanish into the ground (`#6B7280`,
`#C5C9CE`, `#8A9099`). Switching design leaves the laptop alone. `SetPalette` and
`SetColor` do not touch them; `.PropColors(body, lit, shadow)` repaints them on one avatar, and
passing null for a shade leaves that one as it is.

```csharp
// A green-on-black terminal instead of the default slate.
cat.PropColors(Color.FromString("#2F3A34"), Color.FromString("#7CF29B"), Color.FromString("#16201A"));
```

`Work` is not one of the poses `AutoIdle` drifts between and not in the `PixelAvatarCompanion`
repertoire: a cat that produces a laptop out of nowhere while roaming a search box is a
distraction, so it plays only when you ask for it. On a companion, ask through
`.Working(bool)` rather than `Play(Work)` — see **As an OmniBox companion** — or the roaming will
pull the cat off the laptop a few seconds later.

`companion.IsWorkingSignal` is `IsWorking` as a signal (see `signals.md`):
`label.Bind(() => companion.IsWorkingSignal.Value, (l, w) => l.Text = w ? "Working" : "Idle")`.

## Clicking the cat

A cat that ignores you is furniture, so an avatar with no click of its own to do answers when
you click it:

- One click plays `Interact`.
- A second click within `PixelAvatar.DoubleClickWindowMs` (400ms) plays `Startle` instead. The first click's reaction starts immediately rather than waiting the window out, so the cat answers at once and the second click simply overrides it.
- Either one on a sleeping cat calls `Wake()`, which is its own `Stretch` and `Startle` performance, and any click restarts the sleep countdown.

The reaction hands the avatar back to whatever it was doing when it ends, so an auto-idling cat
goes on drifting between resting poses afterwards rather than being left standing wherever the
reaction chained into.

It is **on by default and turns itself off as soon as the click belongs to the application**:
registering an `OnClick` handler on the avatar, or wrapping the cat in a button with
`AsButton()`, hands the click over. A **paused** avatar never reacts either, which is what keeps
a `PixelAvatarBadge` still.

`.ReactToClicks(bool = true)` overrides all of that — call it after `AsButton()` to have the cat
answer as well as act, or `.ReactToClicks(false)` to have a decorative avatar ignore clicks
entirely.

```csharp
// Reacts on its own: click for Interact, double click for Startle.
var cat = PixelAvatar(SpriteKey.Value, PixelAvatarDesign.Beige, PixelAvatarAnimation.AutoIdle);

// Its own handler, so no built-in reaction - unless you ask for it back.
cat.OnClick((_, __) => OpenProfile()).ReactToClicks();
```

## Occasions

An avatar can dress up for eighteen days of the year. It is **off until the application asks for
it**, with one call at startup:

```csharp
PixelAvatarOccasions.Enable();                                  // all of them
PixelAvatarOccasions.Enable(PixelAvatarOccasion.Halloween,      // or only these
                            PixelAvatarOccasion.Christmas);
PixelAvatarOccasions.Birthday(9, 14);                           // month, day: there is none until this is called
```

From then on every avatar in the application wears the day's costume, companions, attachments and
badges included, by the clock and time zone of whoever is looking. An avatar picks a change up when
it starts its next animation. `.Disable()` turns it off again.

| `PixelAvatarOccasion` | When | Costume |
|---|---|---|
| `NewYear` | 31 Dec to 1 Jan | striped party hat |
| `LunarNewYear` | first 3 days (dates to 2030) | gold collar |
| `ValentinesDay` | 14 Feb | red bow |
| `PiDay` | 14 Mar | a π over its head |
| `StPatricksDay` | 17 Mar | buckled green hat |
| `AprilFools` | 1 Apr | none: `Move` walks backwards |
| `Easter` | Good Friday to Easter Monday | bunny ears |
| `EarthDay` | 22 Apr | a sprout that grows a stage with each animation |
| `Pride` | 28 Jun | rainbow tail |
| `MoonLanding` | 20 Jul | glass helmet |
| `CatDay` | 8 Aug | crown |
| `ProgrammersDay` | 256th day of the year | terminal prompt over its head, green laptop |
| `PirateDay` | 19 Sep | tricorne and eye patch |
| `Halloween` | 25 to 31 Oct | witch's hat |
| `Diwali` | the day and one either side (dates to 2030) | marigold garland |
| `Advent` | 1 to 23 Dec | antlers and a red nose |
| `Christmas` | 24 to 26 Dec | Santa hat |
| `Birthday` | the date you set | party hat |

Where two overlap the shorter one wins. `PixelAvatarOccasions.On(date)` returns the occasion of any
date, `.Current` the one in force (`None` while disabled), and `.All` lists them.

- `.Costume(PixelAvatarOccasion)` dresses one avatar whatever the date and whether or not occasions are enabled. `.Costume(PixelAvatarOccasion.None)` keeps one avatar out of it. `CostumeValue` reads it back.
- The coat keeps its colors, apart from the tail on `Pride`. A hat hides the `Accent` on the ear tips while it is on.
- A hat stands **above** the avatar's box and `RenderedHeight` does not include it. An attached avatar gets the room reserved; an overlapping or free-standing one needs up to 5 sprite pixels clear above it.
- A badge scales the cat down so the hat fits, and leaves out the glyphs that float over the head.
- Clicking a costumed cat that reacts to clicks also scatters a few pixels, except under reduced motion.
- Costume colors are CSS variables named `--tss-pxav-wear-<color>`, so a theme can restyle them.

### PixelAvatarScene

`UI.PixelAvatarScene(PixelAvatar avatar, PixelAvatarOccasion occasion, int pixelSize = 8)` puts the
avatar in that costume on a colored field with the day's props and weather: a pumpkin and bats, a
present and snow, a pie whose steam spells π. Use it for a splash, an empty state or an announcement.

The box is fixed at 25x17 sprite pixels, so nothing around it moves. It animates only while on
screen and stands still under reduced motion. Clicking it startles the cat; the pumpkin and the
birthday candle go out for a moment.

```csharp
PixelAvatarScene(PixelAvatar(SpriteKey.Value, PixelAvatarDesign.Black), PixelAvatarOccasion.Halloween)
```

## Custom palettes

A palette is eleven colors, one per palette index, plus the **background** an avatar-shaped
host such as `PixelAvatarBadge` sits the coat on. It covers the cat only — the prop indices above
it are the laptop's, and belong to `PropColors`; see **Working at a laptop**. The indices are ordered by shading level, so
each shade is a contiguous run — `1..PixelAvatarSprites.LastHighlightIndex` (3) is the
highlight, up to `LastBaseIndex` (9) the base, and the rest the shadow.
`PixelAvatarSprites.ShadeOf(byte)` returns a `PixelAvatarShade` (`Highlight`, `Base`,
`Shadow`) for an index. That grouping is why the single-hue built-in designs are just three
colors repeated, and why three colors are enough to describe a whole coat.

Palettes are immutable. Every built-in design carries a hand-picked background; a custom one
either supplies its own or gets one derived from `DominantColor()`.

On the avatar:

- `.SetPalette(PixelAvatarPalette)` — apply a palette object.
- `.SetShades(Color highlight, Color baseColor, Color shadow, Color background = null, string name = "Custom")` — build a coat from the three shading levels.
- `.SetColor(byte index, Color color)` — recolor a single index. This only rewrites that index's CSS variable, so it is cheap enough to drive from a color picker's input event.

On `PixelAvatarPalette`:

- `PixelAvatarPalette.FromColors(string name, Color background, params Color[] colors)` — throws `ArgumentException` unless exactly `PixelAvatarSprites.PaletteSize` colors are given, so a short or long list fails loudly instead of rendering a broken cat. Pass a null background to derive one.
- `PixelAvatarPalette.FromShades(string name, Color background, Color highlight, Color baseColor, Color shadow)` — the three-color form.
- `.Colors` / `.ColorAt(byte)` — the colors, as `Color`. `.CssAt(byte)` gives the hex the renderer writes, or an empty string for the transparent index 0.
- `.Accent` / `.WithAccent(Color)` — an optional highlight painted on the ear tips. It is **not** a palette index: it is drawn as an extra pixel at half the avatar's `PixelSize` over each ear tip, so a design can carry a spot of color the shared artwork has no cell for. `Sudo` and `Echo` are the built-ins that use it. Null means no accent, which is the default.
- `.Background` — the avatar background color. `.BackgroundGradient()` turns it into CSS through `Avatar.GradientForHue`, the very method the regular `Avatar` uses for its initials, so a pixel-art badge and an initials avatar look like they came out of the same set. Only the hue is used; saturation and lightness are fixed by that formula.
- `.WithColor(byte, Color)` / `.WithBackground(Color)` / `.WithName(string)` — return modified copies. `WithBackground` is how a custom palette picks the background its badge sits on.
- `.DominantColor()` — the color covering most of the sprite, weighted by `PixelAvatarSprites.PixelCounts`. Used to derive a background when one is not given.
- `.ToString()` — the comma-separated color list. `.ToCode()` — C# source that reconstructs the palette.

On `PixelSprite`:

- `.InkLeft` / `.InkTop` / `.InkWidth` / `.InkHeight` — the bounds of a frame's non-transparent pixels. Frames share one 11x8 box so they stay aligned while animating, which means an individual pose sits wherever it sits inside it; anything centering or measuring a single frame wants these, not the box.
- `.HasEars` / `.EarY` / `.EarLeftX` / `.EarRightX` — where the ear tips are in this frame, which is what the accent follows as the animation plays. Every frame draws exactly one pixel of `PixelAvatarSprites.RightEarIndex` and it is always the right tip, with the left one `EarSpacing` cells to its left; the generator asserts that across all 53 frames, so this is a lookup rather than a silhouette guess (the topmost row will not do — in several poses the raised tail reaches it too).

```csharp
// Three colors and a background are enough for a whole coat.
var mint = PixelAvatar(SpriteKey.Value, PixelAvatarDesign.White).SetShades(
    Color.FromString("#D6F5E3"), Color.FromString("#8FD9B6"), Color.FromString("#3F8F6E"),
    background: Color.FromString("#B5762E"), name: "Mint");

// Recolor one index, or restyle the badge background, without touching the rest.
var warmer = mint.Palette.WithBackground(Color.FromString("#CC5533"));
```

There is deliberately no palette parser in the library: what a half-parsed palette should mean
is an application's decision. The sample page shows one, reading either eleven colors or three
and reporting anything else, built on `FromColors` / `FromShades`.

## As a chat / profile avatar

`PixelAvatarBadge` dresses a cat as a round profile picture, sized with the same `AvatarSize`
presets as `Avatar` so the two can sit side by side. It holds `SitIdle` on its first frame and
never animates — a badge is an identity, not an animation — and paints the palette's own
`Background` behind it, through the same gradient formula the regular `Avatar` uses.

`UI.PixelAvatarBadge(byte key, PixelAvatarDesign design = Black, AvatarSize size = Medium)`, or
`UI.PixelAvatarBadge(PixelAvatar avatar, AvatarSize size = Medium)` to wrap one you already
have.

- `.Size(AvatarSize)` / `.Size(ComponentSize)` — `XSmall` (24px) through `XLarge` (72px). The cat is scaled and positioned from the *ink* of the pose rather than from the 11x8 frame it sits in — `SitIdle` only fills a 6x6 corner of that frame, so centering the frame would leave it visibly off-center — and sized so the diagonal of that ink fits the circle, since the corners of the pose are drawn and fitting the width alone would clip an ear against the rim.
- `.SetDesign(...)` / `.SetPalette(...)` — recolor; the background follows the palette.
- `.Background(string)` — pin a CSS background instead; pass null to go back to the palette's.
- `.Avatar` — the wrapped `PixelAvatar`.

The badge's gradient sits at a fixed mid lightness, so it also picks the contrast halo from the
coat rather than from the page theme: a dark cat gets a light halo and a light cat a dark one.

`ChatMessage` takes a cat directly and wraps it for you:

```csharp
chat.Add(ChatMessage(TextBlock("They're on the shelf."), SpriteKey.Value, PixelAvatarDesign.SpottedOrange).MaxWidth());
chat.Add(ChatMessage(TextBlock("Classic."), PixelAvatar(SpriteKey.Value, PixelAvatarDesign.Grey)).RightAligned());
```

## As an OmniBox companion

Attaching an avatar to the top of an `OmniBox` gives it a life of its own. `AttachTo` notices
the target is an `OmniBox` and the anchor is one of the `Top*` ones, and wires up a
`PixelAvatarCompanion`, reachable through `PixelAvatarAttachment.Companion`:

- Resting *and sleeping* are left to `AutoIdle`, so between activities the cat drifts between standing, sitting and crouching on its own, and curls up after a long enough silence. The companion only supplies the activity in between.
- On top of that it plays a random animation every 5–14s, picked from `Move`, `Interact`, `JumpUp`, `Startle` and `Stretch`, and waits until the cat settles back into a resting pose before scheduling the next one.
- When `Move` comes up it picks a new spot along the top edge, turns to face the way it is going, and walks there.
- Typing settles it back to `Idle` — a one-shot animation is allowed to play out first, only the looping poses are cut short.
- About 10s after your **last** keystroke the cat walks over to the text caret and watches you type; each keystroke pushes that back, and it takes priority over the spontaneous animations. Arriving, it plays `Startle` or `Interact` — picked at random, so it reads as having noticed what you are typing rather than quietly sitting down — and then the ordinary random flow resumes.
- Focusing or typing wakes a sleeping cat with `Stretch` then `Startle` rather than snapping it back to `Idle`.
- Clicking the cat works here too — see **Clicking the cat**; the reaction plays and the companion picks the roaming back up when it ends.

```csharp
var perched = PixelAvatar(SpriteKey.Value, PixelAvatarDesign.Orange).AttachTo(omniBox, PixelAvatarAnchor.TopLeft);

perched.Companion
   .IdleDelay(8000, 20000)   // gap between spontaneous animations; floors at 5s
   .RestDelay(4000, 9000)    // how long each resting pose holds; forwards to the avatar
   .CursorDelay(6000)        // quiet time before it walks to the caret; 0 to never follow it
   .SleepAfter(120000)       // resting time before it sleeps; 0 to keep it awake
   .WalkSpeed(40);           // CSS pixels per second
```

Every one of those is jittered or drawn from its range on use. `.WakeUp()`, `.Fidget()` and
`.FollowCursor()` drive it by hand, and `.IsAsleep` reads the state.

**`.Working(bool = true)`** sits the cat at its laptop for as long as the *application* is busy —
a reply being generated, a job in flight — rather than for a fixed number of frames, which is what
makes it read as work. While it is on, the companion stands down the way it does while the cat is
asleep: no spontaneous animations, no walk to the caret, and typing no longer settles it, so
nothing pulls the cat off the laptop half way through. A click still gets a look up and the cat
goes back to work when the reaction ends, and a companion unmounted and remounted mid-task comes
back still working. `.Working(false)` hands it to `AutoIdle` and picks the roaming back up;
`.IsWorking` reads the state.

```csharp
// Wherever the application learns it has started and finished:
perched.Companion.Working(isGenerating);
```

The caret position comes from `OmniBox.CaretClientX()`, which measures whichever of the two
inputs is focused and is public, so a different companion can use it too.

## On a modal

A `Modal` is the one target that is **not wrapped**. It centers itself inside its own
full-screen container and is put on screen by `Show()`, so a wrapper around it would simply be
dropped. It lends its own box to the avatar instead, and the cat perches on the **outside** of
the dialog — sitting on its roof rather than inside it.
`PixelAvatarAttachment.IsAdopted` reports it, and `Render()` returns the modal's own element
rather than a wrapper.

Because the modal stays the component you go on using, the extension returns the modal:

```csharp
Modal("Configure the endpoint")
   .Content(editor)
   .WithPixelAvatar(SpriteKey.Value, PixelAvatarDesign.Sudo, PixelAvatarAnchor.TopLeft)
   .Width(640.px())
   .Show();
```

A `Top*` anchor gets a `PixelAvatarCompanion` here too, so the cat roams the modal's top edge
the way it roams an `OmniBox`. There is nothing to type into, so it only wanders and plays the
odd animation — `CursorDelay` is ignored. Use `avatar.AttachTo(modal, anchor)` instead of the
extension when you need the attachment back to reach that companion.

An adopted modal starts in **overlap** mode, which is what puts the cat outside the box. To do
that the modal's own `overflow-y: auto` is dropped (its content area is a scroll container in
the same flex column, so that is what actually scrolls) and the rounded corners it was clipping
are handed to the header and footer directly. `Overlap(false)` puts the cat back in a reserved
band inside the dialog, above the header — which is what `ShowEmbedded()` does for you, since an
embedded modal is a box in someone else's layout and that layout usually clips.

## As a button

`.AsButton()` wraps the avatar in a `Button` with no background, border, padding or minimum
size, so the button hugs the cat exactly instead of the button's usual chrome — the avatar
becomes the button's content via `Button.ReplaceContent`, so the cat itself is the clickable
surface. The button's size tracks `RenderedWidth` / `RenderedHeight`, so it stays a perfect fit
if `PixelSize` changes later.

```csharp
var avatar = PixelAvatar(SpriteKey.Value, PixelAvatarDesign.Orange, PixelAvatarAnimation.SitIdle).PixelSize(8);
var button = avatar.AsButton().OnClick(() => avatar.Play(PixelAvatarAnimation.Stretch));
```

The button owns the click from there, so `AsButton()` turns the built-in click reaction off —
see **Clicking the cat**. `avatar.ReactToClicks()` after it puts the reaction back on top of the
button's own handler.

This claims the same pixel-size tracking slot `AttachTo` uses, so don't call both on the same
avatar — perch it on a button with `AttachTo` for a mascot next to the click target, or make the
cat itself the click target with `AsButton`, not both.

## Attaching to another component

`.AttachTo(IComponent target, PixelAvatarAnchor anchor = PixelAvatarAnchor.TopLeft)` — or
the equivalent extension `target.WithPixelAvatar(avatar, anchor)` — returns a
`PixelAvatarAttachment` that renders the target with the avatar perched on one of its
edges. An `OmniBox` or `Modal` target with a `Top*` anchor also gets a companion — see above.

- `PixelAvatarAnchor` values: `TopLeft`, `TopCenter`, `TopRight`, `BottomLeft`, `BottomCenter`, `BottomRight`, `LeftCenter`, `RightCenter`.
- `.Anchor(PixelAvatarAnchor)` — move it to a different edge later.
- `.Offset(int x, int y)` — nudge it in CSS pixels; positive values move right and down.
- `.Overlap(bool = true)` — by default the wrapper reserves room for the avatar on the anchored side, so it can never be clipped by a scrolling ancestor. Overlap mode drops that room and lets the avatar hang outside the wrapper, keeping the target's footprint identical to the bare component — but any ancestor that scrolls or hides overflow will then clip it.
- `.Avatar` / `.Target` — the two wrapped components.
- `.IsAdopted` — whether the target lent its own box instead of being wrapped, which is what a `Modal` does.

The attachment implements `ISpecialCaseStyling`, so sizing helpers such as `.WS()` apply
to the wrapper and the avatar stays anchored.

## Example

```csharp
using static Tesserae.UI;

// A cat sitting on top of a button, cycling animations when clicked.
var cat    = PixelAvatar(SpriteKey.Value, PixelAvatarDesign.Tuxedo, PixelAvatarAnimation.SitIdle).PixelSize(5);
var button = Button("Feed the cat");

cat.OnAnimationStarted((_, animation) => button.SetText($"Feed the cat ({animation})"));
button.OnClick(() => cat.Play(PixelAvatarAnimation.Interact));

var perched = cat.AttachTo(button, PixelAvatarAnchor.TopCenter);

// A larger avatar on its own, walking to the left.
var walker = PixelAvatar(SpriteKey.Value, PixelAvatarDesign.SpottedOrange, PixelAvatarAnimation.Move)
   .PixelSize(8)
   .Facing(PixelAvatarFacing.Left)
   .Speed(1.5);
```

## Related

- User avatars and personas — `avatar.md`
- Corner-anchored overlays in general — `float.md`
- Full docs & API: `/tesserae/media/pixel-avatar`
