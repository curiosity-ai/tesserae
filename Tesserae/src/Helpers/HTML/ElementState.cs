using System;
using System.Collections.Generic;
using Transpose;
using static Transpose.Core.dom;

namespace Tesserae
{
    /// <summary>
    /// What a piece of content holds that its elements do not carry in the markup: the scroll position of each
    /// scrolled element, and the focused field with its caret. Taken from content that is about to be replaced and
    /// put back on the content that replaces it.
    /// </summary>
    /// <remarks>
    /// The new content is made of new elements, so each one is found again by where its element sat: the chain of
    /// child indexes from the root down, and its tag. Content that changed shape gets nothing back rather than state
    /// on the wrong element.
    /// </remarks>
    [Transpose.Name("tss.ElementState")]
    internal sealed class ElementState
    {
        private readonly List<Scrolled> _scrolled = new List<Scrolled>();
        private          Focused        _focused;

        private ElementState() { }

        /// <summary>
        /// Reads what <paramref name="root"/> holds, or returns null when nothing in it is scrolled or focused.
        /// </summary>
        public static ElementState Capture(HTMLElement root)
        {
            var state = new ElementState();
            var all   = root.querySelectorAll("*");

            for (uint i = 0; i < all.length; i++)
            {
                var element = all[i].As<HTMLElement>();

                if (element.scrollTop == 0 && element.scrollLeft == 0) continue;

                state._scrolled.Add(new Scrolled
                {
                    Path = PathFrom(root, element),
                    Tag  = element.tagName,
                    Top  = element.scrollTop,
                    Left = element.scrollLeft,
                });
            }

            var active = document.activeElement.As<HTMLElement>();

            if (active != null && active != root && root.contains(active))
            {
                state._focused = new Focused
                {
                    Path = PathFrom(root, active),
                    Tag  = active.tagName,
                };

                if (HasCaret(active))
                {
                    state._focused.Start     = Script.Write<int>("{0}.selectionStart", active);
                    state._focused.End       = Script.Write<int>("{0}.selectionEnd", active);
                    state._focused.Direction = Script.Write<string>("{0}.selectionDirection", active);
                    state._focused.HasCaret  = true;
                }
            }

            return state._scrolled.Count == 0 && state._focused == null ? null : state;
        }

        /// <summary>
        /// Puts what was read back on the matching elements of <paramref name="root"/>, which must be laid out.
        /// </summary>
        public void Restore(HTMLElement root)
        {
            foreach (var scrolled in _scrolled)
            {
                var element = Find(root, scrolled.Path);

                if (element == null || element.tagName != scrolled.Tag) continue;

                element.scrollTop  = scrolled.Top;
                element.scrollLeft = scrolled.Left;
            }

            if (_focused != null)
            {
                var element = Find(root, _focused.Path);

                if (element == null || element.tagName != _focused.Tag) return;

                //Focusing must not scroll: the positions were just put back.
                Script.Write("{0}.focus({ preventScroll: true })", element);

                if (_focused.HasCaret && HasCaret(element) && document.activeElement == element)
                {
                    Script.Write("{0}.setSelectionRange({1}, {2}, {3})", element, _focused.Start, _focused.End, _focused.Direction);
                }
            }
        }

        //setSelectionRange throws on the input types that have no caret (number, email, date, ...).
        private static bool HasCaret(HTMLElement element)
        {
            if (element.tagName == "TEXTAREA") return true;
            if (element.tagName != "INPUT") return false;

            var type = (element.getAttribute("type") ?? "text").ToLower();

            return type == "text" || type == "search" || type == "url" || type == "tel" || type == "password";
        }

        // The index of the element among its parent's children, for each step from the root down.
        private static int[] PathFrom(HTMLElement root, HTMLElement element)
        {
            var path = new List<int>();

            for (var current = element; current != null && current != root; current = current.parentElement)
            {
                var index = 0;

                for (var sibling = current.previousElementSibling; sibling != null; sibling = sibling.previousElementSibling) index++;

                path.Add(index);
            }

            path.Reverse();

            return path.ToArray();
        }

        private static HTMLElement Find(HTMLElement root, int[] path)
        {
            var current = root;

            foreach (var index in path)
            {
                if (index >= current.children.length) return null;

                current = current.children[(uint)index].As<HTMLElement>();
            }

            return current;
        }

        private sealed class Scrolled
        {
            public int[]  Path;
            public string Tag;
            public double Top;
            public double Left;
        }

        private sealed class Focused
        {
            public int[]  Path;
            public string Tag;
            public bool   HasCaret;
            public int    Start;
            public int    End;
            public string Direction;
        }
    }
}
