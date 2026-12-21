using System;
using static Tesserae.UI;
using static TNT.T;
using static Transpose.Core.dom;
using System.Collections.Generic;
using System.Linq;

namespace Tesserae
{
    /// <summary>
    /// A horizontal set of items where any items that do not fit are automatically collapsed into an overflow menu.
    /// </summary>
    [Transpose.Name("tss.OverflowSet")]
    public class OverflowSet : IComponent, IContainer<Breadcrumb, IComponent>
    {
        private readonly ItemOverflow   _overflow;
        private readonly HTMLElement    _childContainer;
        private          int            _maximumItemsToDisplay = 10;
        private          int            _overflowIndex         = 0;


        /// <summary>
        /// The most items shown before the rest go into the "more" menu, whatever the width. 0 or less leaves it to the width
        /// alone.
        /// </summary>
        public int MaximumItemsToDisplay
        {
            get => _maximumItemsToDisplay;
            set
            {
                _maximumItemsToDisplay = value;
                _overflow.MaximumItems = value;
                _overflow.Recompute();
            }
        }

        /// <summary>
        /// Zero-based index of the last item that never goes into the "more" menu. -1 lets every item go.
        /// </summary>
        public int OverflowIndex
        {
            get => _overflowIndex;
            set
            {
                _overflowIndex         = value;
                _overflow.KeepAtStart  = value + 1;
                _overflow.Recompute();
            }
        }

        /// <summary>
        /// Returns a value indicating whether the component is small.
        /// </summary>
        public bool IsSmall
        {
            get => _childContainer.classList.contains("tss-small");
            set
            {
                if (value) { _childContainer.classList.add("tss-small"); }
                else { _childContainer.classList.remove("tss-small"); }
            }
        }


        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public OverflowSet()
        {
            _childContainer = Div(Att("tss-overflowset"));
            _overflow = new ItemOverflow(_childContainer, "tss-overflowset-collapse", "tss-overflowset-opencolapsed", fromEnd: true, entries: ReadEntries);
        }

        // The items as the container holds them: each one after the first is preceded by its separator.
        private List<ItemOverflow.Entry> ReadEntries()
        {
            var         entries   = new List<ItemOverflow.Entry>();
            HTMLElement separator = null;

            foreach (HTMLElement child in _childContainer.children)
            {
                if (child.classList.contains("tss-overflowset-separator"))
                {
                    separator = child;
                    continue;
                }

                if (child.classList.contains("tss-overflow-more")) continue;

                entries.Add(new ItemOverflow.Entry() { Element = child, Content = child, Separator = separator });
                separator = null;
            }

            return entries;
        }

        /// <summary>
        /// Sets the justify-content css property for this set
        /// </summary>
        /// <param name="justify"></param>
        /// <returns></returns>
        public OverflowSet JustifyContent(ItemJustify justify)
        {
            _childContainer.style.justifyContent = justify.ToString();
            return this;
        }

        /// <summary>
        /// Clears the component's current state.
        /// </summary>
        public void Clear()
        {
            ClearChildren(_childContainer);
            _overflow.Recompute();
        }

        /// <summary>
        /// Replaces an existing item with a new one.
        /// </summary>
        public void Replace(IComponent newComponent, IComponent oldComponent)
        {
            _childContainer.replaceChild(newComponent.Render(), oldComponent.Render());
            _overflow.Recompute();
        }

        /// <summary>
        /// Adds the given item to the component.
        /// </summary>
        public void Add(IComponent component)
        {
            if (_childContainer.childElementCount > 0)
            {
                _childContainer.appendChild(I(Att("tss-overflowset-separator")));
            }
            _childContainer.appendChild(component.Render());
            _overflow.Recompute();
        }

        /// <summary>
        /// Adds the given items to the component.
        /// </summary>
        public OverflowSet Items(params IComponent[] children)
        {
            children.ForEach(x => Add(x));
            return this;
        }

        /// <summary>
        /// Disables the size cache on the component.
        /// </summary>
        public OverflowSet DisableSizeCache()
        {
            return this;
        }

        /// <summary>
        /// Sets the overflow index of the component.
        /// </summary>
        public OverflowSet SetOverflowIndex(int i)
        {
            OverflowIndex = i;
            return this;
        }

        /// <summary>
        /// Renders the component at small size.
        /// </summary>
        public OverflowSet Small()
        {
            IsSmall = true;
            return this;
        }

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public HTMLElement Render()
        {
            return _childContainer;
        }
    }
}