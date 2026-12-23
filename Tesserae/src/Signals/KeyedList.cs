using System;
using System.Collections.Generic;
using Transpose.Signals;
using static Transpose.Core.dom;
using Sig = Transpose.Signals.Signals;

namespace Tesserae.Signals
{
    /// <summary>
    /// The engine of <see cref="UI.ForEach{T, TKey}(Func{IReadOnlyList{T}}, Func{T, TKey}, Func{T, IComponent})"/>:
    /// one component per key, built once and kept while the key stays in the list, and a reconcile that moves
    /// as few elements as it can.
    /// </summary>
    internal static class KeyedList
    {
        internal static Stack Fill<T, TKey>(Stack stack, Func<IReadOnlyList<T>> items, Func<T, TKey> key, Func<T, IComponent> render, string name)
        {
            if (render is null) throw new ArgumentNullException(nameof(render));
            Mount(stack, () => stack.InnerElement, items, key, item => Stack.GetItem(render(item), forceAdd: true), name);
            return stack;
        }

        /// <summary>
        /// Keeps the children of <paramref name="container"/> equal to the rendered items, in order, for the lifetime of
        /// <paramref name="owner"/>. <paramref name="render"/> runs once per key, in a scope of its own that is disposed
        /// when the key leaves the list; an element whose key stays is kept and, where it has to, moved.
        /// </summary>
        internal static void Mount<T, TKey>(IComponent owner, Func<HTMLElement> container, Func<IReadOnlyList<T>> items, Func<T, TKey> key,
            Func<T, HTMLElement> render, string name)
        {
            if (items is null) throw new ArgumentNullException(nameof(items));
            if (key is null) throw new ArgumentNullException(nameof(key));
            if (render is null) throw new ArgumentNullException(nameof(render));

            owner.Scoped(_ =>
            {
                var rows = Sig.MapKeyed(items, key, render, name);
                new Watch(() =>
                {
                    var elements = rows.Value;
                    Sig.Untrack(() => Reconcile(container(), elements));
                }, name + ".Reconcile");
            });
        }

        internal static Stack FillIndexed<T>(Stack stack, Func<IReadOnlyList<T>> items, Func<IReadable<T>, int, IComponent> render, string name)
        {
            if (items is null) throw new ArgumentNullException(nameof(items));
            if (render is null) throw new ArgumentNullException(nameof(render));

            stack.Scoped(s =>
            {
                var rows = Sig.MapIndexed<T, HTMLElement>(items, (item, index) => Stack.GetItem(render(item, index), forceAdd: true), name: name);
                new Watch(() =>
                {
                    var elements = rows.Value;
                    Sig.Untrack(() => Reconcile(s.InnerElement, elements));
                }, name + ".Reconcile");
            });

            return stack;
        }

        /// <summary>
        /// Makes the children of <paramref name="container"/> exactly <paramref name="desired"/>, in that order.
        /// The elements that already are in the right relative order (the longest increasing run of their
        /// current positions) are not touched; the others are moved before their next neighbour. Moving fewer
        /// elements matters beyond speed: a moved element loses focus and scroll position in browsers without
        /// <c>moveBefore</c>, so a list that reorders around a focused row would take the caret away.
        /// </summary>
        internal static void Reconcile(HTMLElement container, IReadOnlyList<HTMLElement> desired)
        {
            var keep = new HashSet<HTMLElement>(desired);

            // Remove what is not in the list any more (including anything else put in the container).
            var children = container.children;
            for (var i = (int)children.length - 1; i >= 0; i--)
            {
                var child = children[(uint)i].As<HTMLElement>();
                if (!keep.Contains(child)) container.removeChild(child);
            }

            // Current position of every element that is already a child.
            var position = new Dictionary<HTMLElement, int>();
            children = container.children;
            for (uint i = 0; i < children.length; i++) position[children[i].As<HTMLElement>()] = (int)i;

            var count   = desired.Count;
            var current = new int[count];
            for (var i = 0; i < count; i++) current[i] = position.TryGetValue(desired[i], out var p) ? p : -1;

            var stable = LongestIncreasingRun(current);

            var moves = 0;
            for (var i = 0; i < count; i++) if (!stable[i] && current[i] >= 0) moves++;

            // A browser re-styles the siblings of every node it moves, so many single moves cost the square of
            // the list. A large reorder sets all children in one call and puts back what that call loses.
            if (moves > MaxSingleMoves)
            {
                ReplaceAll(container, desired);
                return;
            }

            // moveBefore keeps focus, selection, scroll and running animations of what it moves, but costs more
            // than an insertBefore. A small reorder uses it for every row; a larger one only for the row that
            // holds the focus, which is what a user would lose.
            var preserveAll = moves <= MaxStatePreservingMoves;
            var focused     = preserveAll ? null : document.activeElement.As<HTMLElement>();

            HTMLElement next = null;
            for (var i = count - 1; i >= 0; i--)
            {
                var element = desired[i];
                if (stable[i])
                {
                    next = element;
                    continue;
                }
                var isChild  = current[i] >= 0;
                var preserve = isChild && (preserveAll || (focused != null && element.contains(focused)));
                Move(container, element, next, preserve);
                next = element;
            }
        }

        /// <summary>Beyond this many moved rows, the children are set in one call (<see cref="ReplaceAll"/>).</summary>
        private const int MaxSingleMoves = 128;

        /// <summary>
        /// Sets the children in a few batch calls instead of one move per row. The row that holds the focus does
        /// not move: the rows before it and after it are taken out and put back around it, so the focused field
        /// keeps its focus and selection and fires no blur. The container's scroll position is put back.
        /// </summary>
        private static void ReplaceAll(HTMLElement container, IReadOnlyList<HTMLElement> desired)
        {
            var nodes = new HTMLElement[desired.Count];
            for (var i = 0; i < nodes.Length; i++) nodes[i] = desired[i];

            Transpose.Script.Write(@"(function(c, nodes) {
                var top = c.scrollTop, left = c.scrollLeft;
                var f = document.activeElement, keep = null;
                if (f && f !== c && c.contains(f)) { keep = f; while (keep.parentNode !== c) keep = keep.parentNode; }
                var at = keep ? nodes.indexOf(keep) : -1;
                if (at < 0) {
                    c.replaceChildren.apply(c, nodes);
                } else {
                    var r = document.createRange();
                    r.setStart(c, 0); r.setEndBefore(keep); r.extractContents();
                    r.setStartAfter(keep); r.setEnd(c, c.childNodes.length); r.extractContents();
                    var before = document.createDocumentFragment(), after = document.createDocumentFragment();
                    for (var i = 0; i < at; i++) before.appendChild(nodes[i]);
                    for (var j = at + 1; j < nodes.length; j++) after.appendChild(nodes[j]);
                    c.insertBefore(before, keep);
                    c.appendChild(after);
                }
                if (top || left) { c.scrollTop = top; c.scrollLeft = left; }
            })({0}, {1})", container, nodes);
        }

        /// <summary>Up to this many moved rows, every move keeps the row's state (<c>moveBefore</c>).</summary>
        private const int MaxStatePreservingMoves = 64;

        private static void Move(HTMLElement container, HTMLElement element, HTMLElement before, bool preserveState)
        {
            if (preserveState && Transpose.Script.Write<bool>("typeof {0}.moveBefore === 'function' && {0}.isConnected", container))
            {
                try
                {
                    Transpose.Script.Write("{0}.moveBefore({1}, {2})", container, element, before);
                    return;
                }
                catch
                {
                    // Not movable this way (another document, a shadow boundary): insert as usual.
                }
            }
            container.insertBefore(element, before);
        }

        /// <summary>Marks the entries of the longest strictly increasing subsequence of the non-negative
        /// values (patience sorting, O(n log n)). Negative values (new elements) are never stable.</summary>
        internal static bool[] LongestIncreasingRun(int[] values)
        {
            var n       = values.Length;
            var stable  = new bool[n];
            var tails   = new List<int>(); // index into values of the smallest tail of each length
            var parent  = new int[n];

            for (var i = 0; i < n; i++)
            {
                var v = values[i];
                parent[i] = -1;
                if (v < 0) continue;

                int lo = 0, hi = tails.Count;
                while (lo < hi)
                {
                    var mid = (lo + hi) / 2;
                    if (values[tails[mid]] < v) lo = mid + 1;
                    else hi = mid;
                }

                if (lo > 0) parent[i] = tails[lo - 1];
                if (lo == tails.Count) tails.Add(i);
                else tails[lo] = i;
            }

            var k = tails.Count > 0 ? tails[tails.Count - 1] : -1;
            while (k >= 0)
            {
                stable[k] = true;
                k = parent[k];
            }

            return stable;
        }
    }
}
