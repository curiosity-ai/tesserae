---
name: log-viewer
description: A console that output lines are appended to as they arrive - a CI log, an agent run, a worker job, a sandbox command - with ANSI colours, follow-the-tail, find, line numbers, timestamps, severity tints and only the visible lines in the page, for a Tesserae (C#/Transpose) app. Use when streaming or showing log output, a terminal transcript or any long list of text lines.
---

# LogViewer

A console for watching output arrive. Lines are **appended, never redrawn**: the page is
updated once per animation frame however many lines arrived in it, and only the lines on
screen are in the page, so a log of hundreds of thousands of lines scrolls like a short one.

- **Follows the tail** until the reader scrolls up; a "N new lines" button brings it back
  (`End` in the log does too). No polling: it reacts to appends and scroll events.
- **ANSI SGR** colours and styles: 16 colours (theme-aware), 256 colours, true colour,
  bold, dim, italic, underline, inverse, strike-through; the style carries across lines as
  in a terminal. Every other escape (cursor moves, OSC 8 links, titles) and control
  character is removed. Text is only ever set as text.
- A **carriage return** starts the line over, so a progress bar drawn with `\r` shows its
  latest state. Tabs become spaces (8 columns).
- **Toolbar**: find (with match count, previous / next), wrap, copy, download, and a
  `Header` slot at its start. Ctrl/Cmd+F opens find, Enter / Shift+Enter move between
  matches, Escape clears.
- **Selection**: a click on a line number selects the line, shift-click a range, Ctrl+A in
  the log every line; Copy copies those (or everything). A native text selection copies
  exactly the selected text, without the gutters.
- **Wrap**: on by default when the log is narrower than 600px, off above; `Wrap(bool)`
  overrides. Under 440px the timestamps are hidden to give the text the width.
- Accessible: the scroller is `role="log"` and focusable; new lines are announced politely
  at most every 1.5s, and only while following.

## Create

```csharp
using static Tesserae.UI;

var log = LogViewer()                     // or new LogViewer()
   .LineNumbers()
   .Timestamps()
   .Severity(Tesserae.LogViewer.DetectSeverity)
   .MaxLines(50_000)
   .Header(TextBlock("build #4812").SemiBold())
   .H(400.px());                          // give it a height: it fills it and scrolls inside
```

`UI.LogViewer(params string[] lines)` / `new LogViewer()`. The component is
`height: 100%` with a 160px minimum; size it with `.H(...)` or put it in a sized container.

## Adding output

- `.Append(string line)` — one line (newlines inside it start new lines). Ends a partial line first.
- `.Append(string line, DateTime time)` — with the time shown when `Timestamps` is on.
- `.Append(IEnumerable<string> lines)` — many at once (200,000 in one call is fine).
- `.AppendText(string chunk)` — a stream chunk, cut anywhere: text up to each `\n` ends the
  current line, the rest stays a partial line that the next chunk continues. Hand chunks
  over exactly as they arrive; an escape sequence split across chunks is handled.
- `.Clear()` — removes every line and starts following again.
- `.Bind(ObservableList<string>)` / `.Unbind()` — shows the list and appends what is added
  to it (read as append-only: a shorter list clears and redraws).

## Key configuration

- `.MaxLines(int?)` — keep the last N lines; a "N earlier lines dropped" row sits on top.
  Line numbers keep counting from the first line ever appended.
- `.LineNumbers(bool = true)`, `.Timestamps(bool = true)`, `.TimestampFormat(Func<DateTime, string>)`
  (default `HH:mm:ss.fff`; keep every result the same width). A line appended without a
  time is stamped when it arrives.
- `.Severity(Func<string, LogSeverity>)` — tint per line from its text (escapes removed):
  `LogSeverity.None | Debug | Info | Warning | Error`. `LogViewer.DetectSeverity` looks for
  error / fatal / exception / failed / ERR, warn, debug / trace.
- `.Wrap(bool = true)` / `.AutoWrap()`.
- `.NoToolbar()`, `.Header(IComponent)`, `.DownloadName("build.log")`, `.EmptyText(text)`.
- `.OnLineSelected(Action<int>)` — a line number was clicked (link it, put it in the URL).
- `.OnFollowChanged(Action<bool>)`.

## Navigating

- `.ScrollToEnd()` — and follow again. `.IsFollowing`.
- `.ScrollToLine(number)` — centre a line (stops following).
- `.HighlightLine(number, toNumber = null)` — select and scroll to a line or range (a deep link); `.ClearHighlight()`.
- `.Find(query)`, `.FindNext()`, `.FindPrevious()`, `.MatchCount` — case-insensitive; new
  lines are searched as they arrive.
- `.CopyLines()`, `.Download()`, `.Text`, `.GetLine(number)`, `.LineCount`,
  `.FirstLineNumber`, `.LastLineNumber`, `.DroppedLineCount`.

## Example: a run's console over server-sent events

```csharp
var output = new LogViewer()
   .LineNumbers()
   .Severity(Tesserae.LogViewer.DetectSeverity)
   .MaxLines(100_000)
   .DownloadName($"run-{runId}.log")
   .OnLineSelected(n => RouteState.Set("line", n.ToString()))
   .H(100.percent());

var source = new EventSource($"/api/runs/stream?run={runId}");
source.onmessage = e => output.AppendText((string)e.data);   // chunks as they come
output.WhenRemoved(() => source.close());

if (RouteState.TryGet("line", out var line)) output.HighlightLine(int.Parse(line));
```

## Theming

Colours come from tokens: the ANSI 16 are `--tss-ansi-0` … `--tss-ansi-15` on
`.tss-logviewer` (from the palette, swapped under `.tss-dark-mode`), the surface is
`--tss-logviewer-background` / `--tss-logviewer-foreground`, the line box is
`--tss-logviewer-line-height` and `--tss-logviewer-font-size`. A line's height must not
depend on its content (no padding or borders on `.tss-logviewer-line`): lines are positioned
by the component. Matches read `--tss-mark-color` / `--tss-mark-focus-color`.

## Limits

- Wrapped lines are counted as `ceil(length / columns)` of a monospace font; characters
  wider than one column (CJK, emoji) can make a wrapped line taller than counted.
- A native text selection reaches only the lines in the page (about 40 either side of the
  view); for more, select by line number (shift-click) or Ctrl+A and Copy.

## Related

- CodeDiff — the diff of the change a run built — `code-diff.md`
- JsonViewer — a document rather than lines of output — `json-viewer.md`
- VirtualizedList — virtualised rows of your own components — `virtualized-list.md`
- ToolCall — a collapsed command result inside a chat — `tool-call.md`
