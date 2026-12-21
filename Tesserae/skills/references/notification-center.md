---
name: notification-center
description: A bell button with an unread-count badge that opens a panel of recent notifications grouped by date. Use when adding an in-app notification inbox to a Tesserae (C#/Transpose) app.
---

# NotificationCenter

A bell icon with an unread badge; clicking it opens a side `Panel` listing notifications grouped by Today / Yesterday / Earlier, with tone-coded dots, read/unread state, a "Mark all read" action, and a "Clear all" action when `.OnClearAll` is registered. Items load asynchronously each time the panel opens.

## Create

`UI.NotificationCenter()` — returns a `NotificationCenter`. Bring factories into scope with `using static Tesserae.UI;`.

## Key configuration

- `.LoadItems(Func<Task<NotificationItem[]>>)` — async loader called when the panel opens. When it throws, the panel says so with a Retry button that calls it again.
- `.BadgeCount(IObservable<int>)` — bind the unread badge to an observable.
- `.SetBadgeCount(int)` — set the badge directly.
- `.OnMarkRead(Action<string>)` — fires with an item `Id` when marked read.
- `.OnClearAll(Action)` — fires when the user clicks "Clear all"; the panel then shows its empty state. The button only appears once a handler is registered, so the handler is where the store gets emptied (otherwise the items return on the next open).

`NotificationCenter.NotificationItem`: `Id`, `Title`, `Message`, `Timestamp` (`DateTime`), `Tone` (`NotificationTone.Info`/`Success`/`Warning`/`Danger`), `IsRead`. `item.SetTone(ComponentTone)` sets the tone from the shared enum.

The times in the panel stay current while it is open, and their tooltips have the full date.

## Example

```csharp
using static Tesserae.UI;

var unread = new SettableObservable<int>(3);

var center = NotificationCenter()
    .LoadItems(async () =>
    {
        await Task.Delay(300);
        return new[]
        {
            new NotificationCenter.NotificationItem
            {
                Id = "1", Title = "Deployed", Message = "v2.4.1 is live.",
                Timestamp = DateTime.Now.AddMinutes(-5),
                Tone = Tesserae.NotificationCenter.NotificationTone.Success, IsRead = false
            }
        };
    })
    .BadgeCount(unread)
    .OnMarkRead(id => { if (unread.Value > 0) unread.Value--; })
    .OnClearAll(() => unread.Value = 0);
```

## Related

- Toast (transient notifications) — `toast.md`
- Panel — `/tesserae/overlays/panel`
- Full docs & API: `/tesserae/feedback/notification-center`
