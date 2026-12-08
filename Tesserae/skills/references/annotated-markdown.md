---
name: annotated-markdown
description: Shows Markdown a model generates (streamed) and the findings of a second model pass on it - citations to sources, notes, verdicts on claims and entities - as underlines, numbered chips and popovers. Use for answers with sources, fact-checked replies or entity-tagged text in a Tesserae (C#/Transpose) app.
---

# AnnotatedMarkdown

`AnnotatedMarkdown` renders Markdown (through the same pipeline as `MarkdownBlock`) and draws
annotations on it. The component calls no model: the host streams the first pass in, then gives
the second pass's result, either as `Annotation`s or as a rewrite of the text with `<cite>` tags
and `[n]` markers.

- A **range** gets an underline by kind and opens a popover on hover, focus or tap.
- A **citation** also gets a numbered chip after its words. An annotation with no range is only a chip.
- Ranges can overlap. A range stays inside one block (paragraph, list item, heading, table cell)
  and never reaches into a code block, a diagram or a chart.

## Create

`UI.AnnotatedMarkdown(string markdown = "", MarkdownSanitization sanitization = Default, MarkdownContentSources sources = null)`.
Bring factories into scope with `using static Tesserae.UI;`.

## Lifecycle

1. **Stream**: `.SetText(fullTextSoFar)` on every chunk.
2. **Complete**: `.Complete()` (or `await .CompleteAsync()`) runs the second pass given with
   `.Annotator(...)` and/or `.RewriteAnnotator(...)`, and shows a status line while it runs.
3. **Annotated**: the result is drawn. A later `SetText` forgets a pass still running.

A host that runs the pass itself pushes instead: `.Annotating(true)`, then
`.SetAnnotations(...)` / `.AddAnnotation(...)` / `.SetAnnotatedRewrite(...)`, then `.Annotating(false)`.

## Annotations

`Annotation` has a `Kind` (`Citation`, `Note`, `Verdict`, `Entity`), an optional `Anchor`,
`Sources`, `Note`, `Verdict` (`Supported`, `NotSupported`, `Contradicted`), `Label`, `Data`, and
optional `Background` / `Color` / `Border` for the range (`.Colors(...)`).

- `Annotation.Citation(anchor, params AnnotationSource[])`
- `Annotation.NoteOn(anchor, note)`
- `Annotation.VerdictOn(anchor, verdict, note = null, params AnnotationSource[])`
- `Annotation.EntityOn(anchor, label, note = null)`
- `Annotation.Ungrounded(anchor, note = null)`: a claim no source grounds (no sources, `NotSupported`, `Danger` tone): a red `?` chip.

## Styling the chips

Each chip takes a tone, so a host can show at a glance which claims are grounded:

- `.WithTone(BadgeTone)` (`Tone`): `Danger` is a filled red chip; `Success`, `Warning`, `Primary`, `Info`, `AI`
  and `Neutral` are tinted. The tone also colours a citation's underline.
- `.WithVerdict(AnnotationVerdict)` on a citation: without an explicit tone the chip takes the verdict's
  (supported: success, not supported: warning, contradicted: danger), and the words get the verdict's line.
- `.ChipColors(background, color, border)` / `.WithChipClass("my-class")`: any CSS colour, or a class of your own.
- A citation with no sources is a `?` chip.

```csharp
answer.SetAnnotations(claims.Select(c => c.Sources.Length == 0
    ? Annotation.Ungrounded(AnnotationAnchor.Quote(c.Text), "No source backs this.")
    : Annotation.Citation(AnnotationAnchor.Quote(c.Text), c.Sources).WithVerdict(c.Verdict)));
```

A rewrite tag carries the same: `<cite source="1" tone="success">`, `<cite source="2" verdict="contradicted">`,
`<cite grounded="false">` (an ungrounded claim).

## Sources

`new AnnotationSource(id, title = null, url = null, snippet = null)`; sources with the same `Id`
are one source. A title links to `Url` only when the sanitization allows links and the
`MarkdownContentSources` allow the URL.

Anchors (`AnnotationAnchor`):

- `Quote(text, prefix = null, suffix = null, occurrence = 0)`: the words, matched with case,
  diacritics, whitespace and typographic quotes folded, then with punctuation ignored. Prefix,
  suffix or occurrence pick one of several matches. Models copy quotes well and count badly,
  so prefer this.
- `Offsets(start, length)`: into `.PlainText` (the text as read, blocks joined by `\n`, code left out).
- `Sentence(id)`: from 1, as `.NumberedSentences()` numbers them. Send that string to the second
  pass and ask it to answer with sentence numbers.
- `Point(position)`: a chip only, at a position in `.PlainText`.
- `null`: a chip at the end of the text.

## Rewrite pass

`.SetAnnotatedRewrite(string rewrite, IEnumerable<AnnotationSource> sources)` (or
`.RewriteAnnotator(text => Task<AnnotatedRewrite>)`) takes the whole text back with:

- `<cite source="1">words</cite>`: a range. `source` (or `sources`, `ref`) lists ids or numbers in
  `sources`, separated by commas or spaces. Optional `note="…"`,
  `verdict="supported|not-supported|contradicted"`, `tone="danger|warning|success|primary|info|ai|neutral"` and
  `grounded="false"`.
- `[1]`, `[1, 2]`, `[1][2]`: a point, after the words it cites.

If the rewrite without its tags is the same text (whitespace aside), it is shown
(`.RewriteWasIdentical` is true). If the model changed words, the text stays as it was and each
tag moves onto the same words in it; a tag whose words are gone goes to `.OnUnmatched`.

## Key configuration

- `.SetSources(IEnumerable<AnnotationSource>)`: fixes the chip numbers (1, 2, 3 in this order).
  Otherwise sources are numbered by first appearance. `.Sources` reads the numbering.
- `.PopoverContent(Func<Annotation[], IComponent>)`: replaces the popover; it gets every
  annotation at the hovered place.
- `.OnAnnotationClick((annotations, mouseEvent) => …)`, `.OnSourceClick((source, mouseEvent) => …)`.
- `.OnUnmatched(annotations => …)`: annotations the last render could not place (also `.Unmatched`).
- `.StatusText(string)`: the status line ("Checking sources").
- `.Sanitization(...)`, `.ContentSources(...)`, `.Flint(bool)`: as on `MarkdownBlock`.
- `.ClearAnnotations()`, `.Annotations`, `.Text`, `.PlainText`, `.Sentences`, `.IsAnnotating`.

## Example

```csharp
using static Tesserae.UI;

var answer = AnnotatedMarkdown(sanitization: MarkdownSanitization.NoLinksOrEmbeddedContent)
   .Annotator(async text =>
    {
        var found = await MyCitationModel.FindAsync(text);   // your second pass
        return found.Select(f => Annotation.Citation(AnnotationAnchor.Quote(f.Quote),
                                  new AnnotationSource(f.DocId, f.Title, f.Url, f.Snippet)));
    })
   .OnSourceClick((source, e) => OpenDocument(source.Id));

// your first pass: called with the whole text so far, then once when it ends
MyModel.Stream(prompt,
    onText: textSoFar => answer.SetText(textSoFar),
    onDone: () => answer.Complete());
```

Rewrite pass:

```csharp
answer.SetAnnotatedRewrite(
    "The Rhine <cite source=\"1\">flows for about 1,230 km</cite>. Basel is where it turns north [2].",
    new[] { atlas, gazetteer });
```

## Related

- MarkdownBlock — the renderer underneath — `markdown-block.md`
- Chat — put it in a `ChatMessage` — `chat.md`
- ContextCards — a compact row of the sources a reply cites — `context-cards.md`
- AnnotatedTextEditor — annotations on text the user types — `annotated-text-editor.md`
- Full docs & API: `/tesserae/ai-chat/annotated-markdown`
