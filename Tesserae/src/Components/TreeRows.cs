using System.Collections.Generic;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// The rows one level of a <see cref="Tree"/> has in the page: the tree's roots, or the items hanging from one folder.
    /// Nothing is put in the page until the level is first shown, and then a page of rows at a time: a folder with ten
    /// thousand files draws <see cref="PAGE_SIZE"/> of them, and the next ones when the reader scrolls near the end of
    /// what is drawn. The items themselves all exist from the start - filtering, selection and the keyboard work on them,
    /// not on the page - so a row is put in the page on demand wherever one of those needs it there.
    /// </summary>
    internal sealed class TreeRows
    {
        /// <summary>How many visible rows are drawn at once.</summary>
        internal const int PAGE_SIZE = 200;

        private readonly HTMLElement     _container;
        private readonly List<Tree.Item> _items;
        private readonly HTMLElement     _more;

        private IntersectionObserver _observer;
        private bool                 _shown;
        private int                  _drawn;
        private int                  _budget;

        public TreeRows(HTMLElement container, List<Tree.Item> items)
        {
            _container = container;
            _items     = items;

            // Drawn after the last row while some are not drawn yet. It sits a few rows above where it is laid out, so the
            // next page arrives before the reader reaches the end of the current one.
            _more = Li(Att("tss-tree-more"));
            _more.setAttribute("aria-hidden", "true");
        }

        /// <summary>Whether the rows have been put in the page at all - a folder that was never opened has none.</summary>
        public bool IsShown => _shown;

        /// <summary>Draws the first page, the first time the level is shown. Later calls do nothing.</summary>
        public void Show()
        {
            if (_shown) return;

            _shown  = true;
            _budget = PAGE_SIZE;

            Sync();
        }

        /// <summary>An item was appended to the list.</summary>
        public void Added() => Sync();

        /// <summary>The item at <paramref name="index"/> was swapped for <paramref name="replacement"/>.</summary>
        public void Replaced(int index, Tree.Item replacement, Tree.Item original)
        {
            if (index < _drawn) _container.replaceChild(replacement.Render(), original.Render());
        }

        /// <summary>Every item was removed from the list.</summary>
        public void Cleared()
        {
            ClearChildren(_container);

            _drawn  = 0;
            _budget = _shown ? PAGE_SIZE : 0;
        }

        /// <summary>Puts the given item's row in the page, and every row before it.</summary>
        public void Draw(Tree.Item item)
        {
            if (!_shown) return;

            var index = _items.IndexOf(item);

            if (index < _drawn) return;

            var batch = document.createDocumentFragment();

            while (_drawn <= index)
            {
                DrawNext(batch);
            }

            Insert(batch);
        }

        private void Sync()
        {
            if (!_shown) return;

            // A row the filter hides costs nothing to lay out, so only the rows on screen count against the page.
            var batch = document.createDocumentFragment();

            while (_drawn < _items.Count && _budget > 0)
            {
                if (!_items[_drawn].IsFilteredOut) _budget--;

                DrawNext(batch);
            }

            Insert(batch);
        }

        private void DrawNext(DocumentFragment batch)
        {
            batch.appendChild(_items[_drawn].Render());
            _drawn++;
        }

        // One insertion for the whole batch: inserting thousands of rows one by one into a list on the page costs
        // seconds where a fragment costs milliseconds.
        private void Insert(DocumentFragment batch)
        {
            if (batch.hasChildNodes())
            {
                if (_more.parentElement == _container) _container.insertBefore(batch, _more);
                else _container.appendChild(batch);
            }

            UpdateMore();
        }

        private void UpdateMore()
        {
            if (_drawn >= _items.Count)
            {
                if (_more.parentElement == _container)
                {
                    _observer?.unobserve(_more);
                    _container.removeChild(_more);
                }

                return;
            }

            if (_more.parentElement != _container) _container.appendChild(_more);

            if (_observer is null)
            {
                _observer = new IntersectionObserver((entries, _) =>
                {
                    var near = false;

                    foreach (var entry in entries)
                    {
                        if (entry.isIntersecting) near = true;
                    }

                    if (!near) return;

                    _budget += PAGE_SIZE;
                    Sync();

                    // An observer only reports a change, and the marker may still be on screen after a page of rows the
                    // filter hides: observing it afresh asks again, once the new rows are laid out.
                    if (_more.parentElement == _container)
                    {
                        _observer.unobserve(_more);
                        _observer.observe(_more);
                    }
                });
            }

            _observer.observe(_more);
        }
    }
}
