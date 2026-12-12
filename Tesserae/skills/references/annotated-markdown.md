---
name: annotated-markdown
description: Shows Markdown a model generates (streamed) and the claims a judge - a second model call - finds in it, each with its sources and a verdict (supported, not supported, contradicted), as underlines, numbered chips and popovers. Use for answers with sources or fact-checked replies in a Tesserae (C#/Transpose) app.
---

# AnnotatedMarkdown

`AnnotatedMarkdown` renders Markdown (through the same pipeline as `MarkdownBlock`) and draws
claims on it. The component calls no model. The host streams the answer in, then a **judge** (a
second model call) reads it as numbered sentences and returns the claims it finds.

- A claim is underlined (dotted for a plain citation, a verdict's line for a judged claim) and gets
  a chip after its words: the numbers of its sources, or the verdict's icon when it has none.
- Hover, focus or tap opens a popover with the verdict, the note and the sources.
- Claims can overlap. A claim stays inside one block and never reaches into a code block, a
  diagram or a chart.

## Create

`UI.AnnotatedMarkdown(string markdown = "", MarkdownSanitization sanitization = Default, MarkdownContentSources sources = null)`.
Bring factories into scope with `using static Tesserae.UI;`.

## Lifecycle

1. **Stream**: `.SetText(fullTextSoFar)` on every chunk.
2. **Complete**: `.Complete()` (or `await .CompleteAsync()`) runs the judge given with `.Judge(...)`
   and shows a status line while it runs.
3. **Judged**: the claims replace the annotations. A later `SetText` forgets a judge still running.

A host that runs the judge itself: `.Annotating(true)`, then `.SetAnnotations(...)`, then `.Annotating(false)`.

## The judge

`AnnotationJudge` is the contract, so every app's judge speaks one format:

- `AnnotationJudge.Instructions`: a system prompt. Append the sources, each with its id.
- `.NumberedSentences()`: the message to send, `[1] First sentence.` one per line.
- `AnnotationJudge.Schema`: the JSON schema of the reply, for the model API's structured output:
  `{ "claims": [ { "sentence": 3, "quote": "words", "sources": ["2"], "verdict": "supported|not_supported|contradicted", "note": "" } ] }`.
- `AnnotationJudge.Parse(json, sources)`: the reply as `Annotation`s. A source is named by its id,
  or by its number in `sources` (from 1).

```csharp
var answer = AnnotatedMarkdown()
   .SetSources(documents)
   .Judge(async numberedSentences =>
    {
        var json = await MyModel.CompleteJsonAsync(
            system: AnnotationJudge.Instructions + "\n\n" + FormatDocuments(documents),
            user:   numberedSentences,
            schema: AnnotationJudge.Schema);
        return AnnotationJudge.Parse(json, documents);
    })
   .OnSourceClick((source, e) => OpenDocument(source.Id));

// the answer: called with the whole text so far, then once when it ends
MyModel.Stream(prompt,
    onText: textSoFar => answer.SetText(textSoFar),
    onDone: () => answer.Complete());
```

## Annotations

`new Annotation(int sentence, string quote = null)` or `new Annotation(string quote)`, then
`.Cites(params AnnotationSource[])`, `.WithVerdict(verdict, note = null)`, `.WithNote(note)`,
`.WithTone(BadgeTone)`, `.WithChipClass(class)`. Properties: `Sentence`, `Quote`, `Sources`,
`Verdict` (`None`, `Supported`, `NotSupported`, `Contradicted`), `Note`, `Tone`, `ChipClass`, `Data`.

Where a claim goes:

1. The quote inside its sentence (sentences numbered from 1, as `.NumberedSentences()` numbers them).
2. Else the quote anywhere in the text (the judge gave a wrong number).
3. Else the whole sentence (the judge paraphrased).
4. With no sentence, the quote anywhere or nowhere. A sentence number out of range, or a quote
   not in the text, goes to `.OnUnmatched`.

Quotes match with case, diacritics, whitespace, quote marks and dashes folded, then with
punctuation ignored.

Without a judge, a claim with sources and no verdict is a plain citation:

```csharp
answer.SetAnnotations(new[]
{
    new Annotation("flows for about 1,230 km").Cites(atlas),
    new Annotation(4).Cites(gazetteer),
});
```

## Tones

The chip and the line take the verdict's tone: supported is success, contradicted is danger, not
supported is warning, or danger (a filled red `?` chip) when no source covers it. A plain citation
has none. `.WithTone(BadgeTone)` sets one (`Danger`, `Success`, `Warning`, `Primary`, `Info`, `AI`,
`Neutral`); `.WithChipClass("my-class")` adds a class for anything else.

## Sources

`new AnnotationSource(id, title = null, url = null, snippet = null)`; sources with the same `Id`
are one source. A title links to `Url` only when the sanitization allows links and the
`MarkdownContentSources` allow the URL. `.SetSources(...)` fixes the chip numbers (1, 2, 3 in this
order); otherwise sources are numbered by first appearance. `.Sources` reads the numbering.

## Key configuration

- `.PopoverContent(Func<Annotation[], IComponent>)`: replaces the popover; it gets every
  annotation at the hovered place.
- `.OnAnnotationClick((annotations, mouseEvent) => …)`, `.OnSourceClick((source, mouseEvent) => …)`.
- `.OnUnmatched(annotations => …)`: annotations the last render could not place (also `.Unmatched`).
- `.StatusText(string)`: the status line ("Checking sources").
- `.Sanitization(...)`, `.ContentSources(...)`, `.Flint(bool)`: as on `MarkdownBlock`.
- `.AddAnnotations(...)`, `.ClearAnnotations()`, `.Annotations`, `.Text`, `.PlainText`, `.Sentences`, `.IsAnnotating`.

## Related

- MarkdownBlock — the renderer underneath — `markdown-block.md`
- Chat — put it in a `ChatMessage` — `chat.md`
- ContextCards — a compact row of the sources a reply cites — `context-cards.md`
- AnnotatedTextEditor — annotations on text the user types — `annotated-text-editor.md`
- Full docs & API: `/tesserae/ai-chat/annotated-markdown`
