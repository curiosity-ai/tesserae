using System;
using System.Collections.Generic;
using System.Linq;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// The keyboard and ARIA behaviour shared by the controls that are one Tab stop with several choices in it (the
    /// pivots' tab strips, <see cref="IconToggle{T}"/>), and by the elements that act as a button without being one.
    /// </summary>
    [Transpose.Name("tss.KeyboardNavigation")]
    internal static class KeyboardNavigation
    {
        private const int TYPE_AHEAD_RESET_MS = 700;

        private static int _nextId;

        /// <summary>
        /// Moves and activates with the arrow keys, Home and End among the children of <paramref name="group"/> that carry
        /// <paramref name="role"/>. Up and Down only count when <paramref name="bothAxes"/> is set: a horizontal tab strip
        /// leaves them to the page.
        /// </summary>
        internal static void AttachRoving(HTMLElement group, string role, bool bothAxes = false)
        {
            group.addEventListener("keydown", e =>
            {
                var ke = e.As<KeyboardEvent>();

                if (ke.ctrlKey || ke.altKey || ke.metaKey || ke.shiftKey) return;

                var items   = group.children.Select(c => c.As<HTMLElement>()).Where(c => c.getAttribute("role") == role && IsReachable(c)).ToList();
                var current = items.FindIndex(i => i == document.activeElement);

                // Not on a tab itself but on something inside one (a field being renamed): the keys are its own.
                if (current < 0) return;

                int next;

                switch (ke.key)
                {
                    case "ArrowRight":                next = (current + 1) % items.Count;               break;
                    case "ArrowLeft":                 next = (current - 1 + items.Count) % items.Count; break;
                    case "ArrowDown" when bothAxes:   next = (current + 1) % items.Count;               break;
                    case "ArrowUp" when bothAxes:     next = (current - 1 + items.Count) % items.Count; break;
                    case "Home":                      next = 0;                                         break;
                    case "End":                       next = items.Count - 1;                           break;
                    default:                          return;
                }

                StopEvent(e);

                if (next == current) return;

                items[next].focus();
                items[next].click();
            });
        }

        private static bool IsReachable(HTMLElement element) => element.offsetParent is object && !element.classList.contains("tss-disabled");

        /// <summary>Marks an item of a roving group: only the selected one is a Tab stop.</summary>
        internal static void MarkSelected(HTMLElement item, bool selected, string stateAttribute = "aria-selected")
        {
            item.setAttribute(stateAttribute, selected ? "true" : "false");
            item.tabIndex = selected ? 0 : -1;
        }

        /// <summary>Ties the selected tab and the panel it fills to each other, so the panel is announced by the tab's name.</summary>
        internal static void LinkPanel(HTMLElement tab, HTMLElement panel)
        {
            if (string.IsNullOrEmpty(panel.id)) panel.id = "tss-tabpanel-" + ++_nextId;
            if (string.IsNullOrEmpty(tab.id)) tab.id     = "tss-tab-"      + ++_nextId;

            tab.setAttribute("aria-controls", panel.id);
            panel.setAttribute("aria-labelledby", tab.id);
        }

        /// <summary>
        /// Turns a copy of a tab's title into plain content for the "All tabs" menu: the row is the control there, so the copy
        /// gives up its role, its Tab stop and its ids (a lookup by id has to keep finding the real tab).
        /// </summary>
        internal static void StripTabSemantics(HTMLElement clone)
        {
            foreach (var attribute in new[] { "id", "role", "tabindex", "aria-selected", "aria-controls", "aria-keyshortcuts" })
            {
                clone.removeAttribute(attribute);
            }

            // A title built from a Button is one: as part of a menu row it must not be reached on its own.
            if (clone is HTMLButtonElement) clone.tabIndex = -1;

            foreach (var x in clone.querySelectorAll("[id]").ToList()) x.As<HTMLElement>().removeAttribute("id");
        }

        /// <summary>
        /// Makes an element that is not a <c>&lt;button&gt;</c> work as one for the keyboard: a Tab stop with a role, clicked by
        /// Enter and Space.
        /// </summary>
        internal static void ActAsButton(HTMLElement element, string role = "button")
        {
            element.setAttribute("role", role);
            element.tabIndex = 0;

            element.addEventListener("keydown", e =>
            {
                var ke = e.As<KeyboardEvent>();

                if (ke.key != "Enter" && ke.key != " ") return;
                if (document.activeElement != element) return; // a control inside it has its own Enter

                StopEvent(e);

                if (!ke.repeat) element.click();
            });
        }

        /// <summary>Whether the focus is in something that takes text, which a menu open beside it must leave the letters to.</summary>
        internal static bool IsTyping()
        {
            var active = document.activeElement.As<HTMLElement>();

            return active is object && (active.isContentEditable || active is HTMLInputElement || active is HTMLTextAreaElement || active is HTMLSelectElement);
        }

        /// <summary>
        /// Finds a row by typing its name, the way every menu does. One instance keeps what was typed in the last moment.
        /// </summary>
        internal sealed class TypeAhead
        {
            private string _typed = "";
            private double _at;

            /// <summary>
            /// The index of the row <paramref name="key"/> leads to from <paramref name="current"/> (-1 for none), or -1. The same
            /// letter again walks the rows that start with it.
            /// </summary>
            internal int Find(IReadOnlyList<string> names, string key, int current)
            {
                if (key is null || key.Length != 1 || names.Count == 0) return -1;

                var now = Transpose.Core.es5.Date.now().As<double>();

                if (now - _at > TYPE_AHEAD_RESET_MS) _typed = "";

                if (key == " " && _typed.Length == 0) return -1; // Space presses the row, unless a name is being typed

                _at    =  now;
                _typed += key.ToLower();

                var walking = _typed.All(c => c == _typed[0]);
                var prefix  = walking ? _typed.Substring(0, 1) : _typed;
                var start   = walking ? current + 1 : Math.Max(current, 0);

                for (var n = 0; n < names.Count; n++)
                {
                    var i = (start + n) % names.Count;

                    if ((names[i] ?? "").Trim().ToLower().StartsWith(prefix)) return i;
                }

                return -1;
            }
        }
    }
}
