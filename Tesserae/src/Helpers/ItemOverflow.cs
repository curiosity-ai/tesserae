using System;
using System.Collections.Generic;
using System.Linq;
using static Transpose.Core.dom;
using static Tesserae.UI;
using static TNT.T;

namespace Tesserae
{
    /// <summary>
    /// Collapses the items of a one-line container that do not fit into a "more" button with a menu: the part
    /// <see cref="Breadcrumb"/>, <see cref="TextBreadcrumbs"/> and <see cref="OverflowSet"/> share. The button is a button of
    /// its own, inserted where the first collapsed item was, so the separators around it stay what they are and the
    /// keyboard reaches it.
    /// </summary>
    [Transpose.Name("tss.ItemOverflow")]
    internal sealed class ItemOverflow
    {
        /// <summary>One item of the container, and the separator drawn before it when that is an element of its own.</summary>
        internal sealed class Entry
        {
            internal HTMLElement Separator;
            internal HTMLElement Element;
            /// <summary>What the menu shows, and clicks, for the item.</summary>
            internal HTMLElement Content;
        }

        private readonly HTMLElement            _container;
        private readonly string                 _collapseClass;
        private readonly bool                   _fromEnd;
        private readonly Func<List<Entry>>      _entries;
        private readonly HTMLButtonElement      _more;
        private readonly HTMLElement            _moreElement;
        private readonly ResizeObserver         _resizeObserver;
        private          List<Entry>            _hidden = new List<Entry>();

        /// <param name="container">The element holding the items on one line.</param>
        /// <param name="collapseClass">The class that takes an element out of the line.</param>
        /// <param name="moreClass">The class of the "more" button.</param>
        /// <param name="fromEnd">Whether the last items give way first (a toolbar) or the ones after the kept start (a trail).</param>
        /// <param name="entries">Reads the items off the container.</param>
        /// <param name="wrapMore">Wraps the button in the markup an item of this container has.</param>
        internal ItemOverflow(HTMLElement container, string collapseClass, string moreClass, bool fromEnd, Func<List<Entry>> entries, Func<HTMLElement, HTMLElement> wrapMore = null)
        {
            _container     = container;
            _collapseClass = collapseClass;
            _fromEnd       = fromEnd;
            _entries       = entries;

            _more = UI.Button(Att("tss-overflow-more " + moreClass, type: "button", ariaLabel: "More".t()), I(UIcons.MenuDots));
            _more.setAttribute("aria-haspopup", "menu");
            _more.onclick = e =>
            {
                StopEvent(e);
                ShowMenu();
            };

            _moreElement = wrapMore is null ? _more : wrapMore(_more);

            // The container's own width is what decides, and a container sized by its content only grows again when its
            // parent does, so both are watched.
            _resizeObserver = new ResizeObserver((entry, obs) => Recompute());

            DomObserver.WhenMounted(_container, () =>
            {
                _resizeObserver.observe(_container);
                if (_container.parentElement is object) _resizeObserver.observe(_container.parentElement);
                Recompute();
            });
        }

        /// <summary>How many items at the start never collapse.</summary>
        internal int KeepAtStart { get; set; } = 1;

        /// <summary>The most items to show, whatever the width; 0 for as many as fit.</summary>
        internal int MaximumItems { get; set; }

        /// <summary>Called once the collapsed items are settled.</summary>
        internal void Recompute()
        {
            if (!_container.IsMounted()) return;

            var hadFocus = document.activeElement == _more;

            _moreElement.remove();

            var entries = _entries();

            foreach (var entry in entries)
            {
                entry.Element.classList.remove(_collapseClass);
                entry.Separator?.classList.remove(_collapseClass);
            }

            _hidden = new List<Entry>();

            var first = Math.Max(KeepAtStart, 0);
            var last  = _fromEnd ? entries.Count - 1 : entries.Count - 2; // a trail always shows where it ends

            if (first > last) return;

            var items      = entries.Select(e => OuterWidth(e.Element)).ToArray();
            var separators = entries.Select(e => e.Separator is null ? 0 : OuterWidth(e.Separator)).ToArray();
            var available  = AvailableWidth();
            var excess     = MaximumItems > 0 ? entries.Count - MaximumItems : 0;

            if (excess <= 0 && (items.Sum() + separators.Sum() <= available + 0.5 || FitsAsDrawn(entries))) return;

            _container.insertBefore(_moreElement, entries[first].Element);

            var moreWidth = OuterWidth(_moreElement);

            // The collapsed items are one run, grown by an item at a time from the end that gives way first.
            var from = _fromEnd ? last : first;
            var to   = from;

            while (true)
            {
                double width = moreWidth + separators[from];

                for (var i = 0; i < items.Length; i++)
                {
                    if (i < from || i > to) width += items[i] + separators[i];
                }

                if (width <= available + 0.5 && to - from + 1 >= excess) break;

                if (_fromEnd && from > first) from--;
                else if (!_fromEnd && to < last) to++;
                else if (!_fromEnd && from > 1) from--; // where the trail ends is worth more than a level asked to stay
                else break;
            }

            _container.insertBefore(_moreElement, entries[from].Element);

            for (var i = from; i <= to; i++)
            {
                entries[i].Element.classList.add(_collapseClass);
                if (i > from) entries[i].Separator?.classList.add(_collapseClass);
                _hidden.Add(entries[i]);
            }

            if (hadFocus) _more.focus();
        }

        private void ShowMenu()
        {
            var items = _hidden.Select(entry =>
            {
                var clone = entry.Content.cloneNode(true).As<HTMLElement>();
                clone.classList.remove(_collapseClass);
                KeyboardNavigation.StripTabSemantics(clone);

                if (LinkOf(entry.Content) is HTMLAnchorElement link) return LinkRow(link, clone, entry.Content);

                return ContextMenuItem(Raw(clone)).OnClick((s, e) => entry.Content.click());
            }).ToArray();

            ContextMenu().Items(items).ShowFor(_more);
        }

        private static HTMLAnchorElement LinkOf(HTMLElement content)
        {
            var link = content.tagName == "A" ? content : content.querySelector("a[href]").As<HTMLElement>();

            return link != null && link.hasAttribute("href") ? link.As<HTMLAnchorElement>() : null;
        }

        // An item that is a link stays one in the menu, so it opens in a new tab and shows its address there too. A plain
        // click is still the item's own, which may be one an application answers itself.
        private static ContextMenu.Item LinkRow(HTMLAnchorElement link, HTMLElement clone, HTMLElement content)
        {
            var row = A(Att(href: link.getAttribute("href")));

            foreach (var name in new[] { "target", "rel", "download" })
            {
                if (link.hasAttribute(name)) row.setAttribute(name, link.getAttribute(name));
            }

            return new ContextMenu.Item(row, AsPicture(clone)).OnClick((s, e) =>
            {
                if (IsModifiedLinkClick(row, e)) return;

                e.preventDefault();

                if (content.contains(link)) link.click();
            });
        }

        // The clone without the link in it: a link cannot hold another.
        private static HTMLElement AsPicture(HTMLElement clone)
        {
            foreach (var inner in clone.querySelectorAll("a").ToList()) AsSpan(inner.As<HTMLElement>());

            return clone.tagName == "A" ? AsSpan(clone) : clone;
        }

        private static HTMLElement AsSpan(HTMLElement link)
        {
            var span = Span(Att(link.className));

            span.style.cssText = link.style.cssText;

            while (link.firstChild != null) span.appendChild(link.firstChild);

            link.parentElement?.replaceChild(span, link);

            return span;
        }

        // A container sized by its content is exactly as wide as its items, and widths rounded one by one add up to more than
        // that, so nothing cut and nothing squeezed settles it whatever the sum says.
        private bool FitsAsDrawn(List<Entry> entries) => _container.scrollWidth <= _container.clientWidth && entries.All(e => e.Element.scrollWidth <= e.Element.offsetWidth);

        private double AvailableWidth()
        {
            var style = window.getComputedStyle(_container);

            return _container.clientWidth - Pixels(style.paddingLeft) - Pixels(style.paddingRight);
        }

        // offsetWidth rather than getBoundingClientRect, which a dialog scaling in would shrink. An item the flex line has
        // squeezed reports what it would like to be in its scrollWidth.
        private static double OuterWidth(HTMLElement element)
        {
            var style = window.getComputedStyle(element);

            return Math.Max(element.offsetWidth, element.scrollWidth) + Pixels(style.marginLeft) + Pixels(style.marginRight);
        }

        private static double Pixels(string value) => double.TryParse((value ?? "").Replace("px", ""), out var result) ? result : 0;
    }
}
