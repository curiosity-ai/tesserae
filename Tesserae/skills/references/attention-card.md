---
name: attention-card
description: Something that waits on a person (an approval, a stuck run) with the buttons that settle it, and a queue of them with one primary button. Use for approvals and human-in-the-loop inboxes in a Tesserae (C#/Transpose) app.
---

# AttentionCard / AttentionQueue

## Create

- `UI.AttentionCard(string title, WorkStatus status = Blocked)`
- `UI.AttentionQueue(params AttentionCard[] cards)`

## AttentionCard

- `.Action(string text, Action)` / `.Action(string text, Action<AttentionCard>)` — a button. The first one added leads.
- `.Detail(string)`, `.Badges(params IComponent[])`, `.SetTitle(string)`, `.SetStatus(WorkStatus)`.
- `.Content(Func<IComponent>)` / `.Content(IComponent)` — folded under the card, built when first opened. `.Expand(bool = true)`.
- `.Primary()` — draws the leading button as the primary one, for a card on its own.
- `.Remove()` — takes it off the page and out of its queue.

## AttentionQueue

The first card that is `Blocked` gets the primary button, and only that one; it moves on as cards are settled.

- `.Add(card)` (at the end), `.Remove(card)` (keyboard focus goes to the next card), `.Clear()`, `.Cards`.
- `.EmptyMessage(string)` — "Nothing waits for you" by default.

## Example

```csharp
using static Tesserae.UI;

var queue = AttentionQueue(
    AttentionCard("Delete 3 branches on origin")
       .Detail("They are merged into main")
       .Action("Approve", card => { Approve(); card.Remove(); })
       .Action("Reject",  card => card.Remove()));
```

## Related

- `work-status.md`
- `questionnaire.md`
- `notification-center.md`
- `tool-call.md`
