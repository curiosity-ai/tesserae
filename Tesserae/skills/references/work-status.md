---
name: work-status
description: One set of states for a piece of work (idle, queued, running, blocked, failed, done, canceled), its icon mark, and TextDirectionMarks. Use when showing where work stands in a Tesserae (C#/Transpose) app.
---

# WorkStatus

`WorkStatus` is what `GanttChart`, `Diagram`, `Pipeline`, `RunTape` and `AttentionCard` take, so one state looks the same
everywhere. Every state has a shape of its own as well as a colour. `Blocked` means it waits on someone.

## Create

- `UI.WorkStatusMark(WorkStatus status)` — the icon in its colour. `Running` is the toolkit's spinner.
- `.ShowLabel(string text = null)` / `.HideLabel()` — with the word beside it, or one of your own. Without it the word is the accessible name.
- `.SetStatus(WorkStatus)` / `.Status`.

## Conversions

- `.ToText()`, `.ToIcon()`, `.ToTone()`, `.ToCssClass()` — the class sets `--tss-workstatus-color`, for an element of your own.
- `.ToWorkStatus()` on `PlanStatus`, `ToolCallStatus`, `ConversationStateTone` and `CommitCheckState`; back with `.ToPlanStatus()`,
  `.ToToolCallStatus()`, `.ToConversationStateTone()`, `.ToCommitCheckState()`.

## Hidden text direction

`TextDirectionMarks.Reveal(text)` writes out the characters that make text read in another order than it runs
(`<U+202E>`). `ToolCall`, `Questionnaire`, `AttentionCard` and `SchemaForm` do it themselves; use it wherever else a person
approves text someone else wrote. `TextDirectionMarks.IsIn(text)` tells whether there are any.

## Example

```csharp
using static Tesserae.UI;

var mark = WorkStatusMark(WorkStatus.Running).ShowLabel();
mark.SetStatus(WorkStatus.Done);
```

## Related

- `pipeline.md`
- `gantt-chart.md`
- `diagram.md`
- `attention-card.md`
- `run-tape.md`
