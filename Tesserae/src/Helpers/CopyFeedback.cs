using System;
using System.Threading.Tasks;
using static Transpose.Core.dom;
using static TNT.T;

namespace Tesserae
{
    /// <summary>
    /// How every copy button in the toolkit answers a click, whatever the button looks like: its glyph turns into a check, or a
    /// cross when the browser refused, for a moment, and a screen reader is told. <see cref="CopyButton"/> is the component;
    /// LogViewer, CommitList, JsonViewer and MarkdownBlock draw a button of their own shape and answer through this.
    /// </summary>
    internal static class CopyFeedback
    {
        internal const string CopiedClass = "tss-copy-copied";
        internal const string FailedClass = "tss-copy-failed";

        private const int    HOLD_MS      = 1500;
        private const string ICON_PROPERTY  = "__tssCopyIcon";
        private const string TIMER_PROPERTY = "__tssCopyTimer";

        /// <summary>Copies <paramref name="text"/> and answers on <paramref name="button"/>.</summary>
        internal static Task<bool> CopyAsync(HTMLElement button, string text) => AnswerAsync(button, Clipboard.TryCopyAsync(text ?? ""));

        /// <summary>Waits for <paramref name="copying"/> and answers on <paramref name="button"/> with what it says.</summary>
        internal static async Task<bool> AnswerAsync(HTMLElement button, Task<bool> copying)
        {
            var copied = await copying;

            Show(button, copied);
            LiveAnnouncer.Say(copied ? "Copied".t() : "Could not copy".t());

            return copied;
        }

        private static void Show(HTMLElement button, bool copied)
        {
            var icon = button?.querySelector("i").As<HTMLElement>();
            if (icon is null) return;

            // A second click while the answer shows: keep the glyph the button really has, and hold the answer for a full period.
            var pending = button[TIMER_PROPERTY].As<double?>();
            if (pending is object) window.clearTimeout(pending.Value);
            else button[ICON_PROPERTY] = icon.className;

            var was = button[ICON_PROPERTY].As<string>();

            // Only the glyph changes; the classes that size and colour the icon stay.
            icon.className = Tesserae.Icon.Transform(copied ? UIcons.Check : UIcons.Cross, UIconsWeight.Regular) + " " + WithoutGlyph(was);

            button.classList.remove(CopiedClass, FailedClass);
            button.classList.add(copied ? CopiedClass : FailedClass);

            button[TIMER_PROPERTY] = window.setTimeout(_ =>
            {
                button[TIMER_PROPERTY] = null;
                icon.className         = was;
                button.classList.remove(CopiedClass, FailedClass);
            }, HOLD_MS);
        }

        private static string WithoutGlyph(string className)
        {
            var kept = "";

            foreach (var name in (className ?? "").Split(' '))
            {
                if (name.Length > 0 && name != "fi" && !name.StartsWith("fi-")) kept += (kept.Length > 0 ? " " : "") + name;
            }

            return kept;
        }
    }
}
