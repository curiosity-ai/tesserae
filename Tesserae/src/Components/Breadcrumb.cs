using System;
using static Tesserae.UI;
using static TNT.T;
using static Transpose.Core.dom;
using System.Collections.Generic;
using System.Linq;

namespace Tesserae
{
    /// <summary>
    /// A navigational trail showing the user's position within a hierarchy of pages or sections.
    /// </summary>
    [Transpose.Name("tss.Breadcrumb")]
    public class Breadcrumb : IComponent, IContainer<Breadcrumb, IComponent>
    {
        private readonly ItemOverflow   _overflow;
        private readonly HTMLElement    _childContainer;
        private          int            _maximumItemsToDisplay = 10;
        private          int            _overflowIndex         = 0;

        private string _chevronIcon = UIcons.AngleRight.ToCssClass();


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
        /// Zero-based index of the last item kept in front of the "more" button. The default 0 keeps the first item; -1 collapses
        /// nothing.
        /// </summary>
        public int OverflowIndex
        {
            get => _overflowIndex;
            set
            {
                _overflowIndex         = value;
                _overflow.KeepAtStart  = value < 0 ? int.MaxValue : value + 1; // -1: nothing collapses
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
        public Breadcrumb()
        {
            _childContainer = Nav(Att("tss-breadcrumb", ariaLabel: "Breadcrumb"));
            _overflow = new ItemOverflow(_childContainer, "tss-breadcrumb-collapse", "tss-breadcrumb-opencolapsed", fromEnd: false, entries: ReadEntries);
        }

        // The items as the container holds them: each one after the first is preceded by its separator.
        private List<ItemOverflow.Entry> ReadEntries()
        {
            var         entries   = new List<ItemOverflow.Entry>();
            HTMLElement separator = null;

            foreach (HTMLElement child in _childContainer.children)
            {
                if (child.classList.contains("tss-breadcrumb-chevron"))
                {
                    separator = child;
                    continue;
                }

                if (child.classList.contains("tss-overflow-more")) continue;

                entries.Add(new ItemOverflow.Entry() { Element = child, Content = child, Separator = separator });
                separator = null;
            }

            for (var i = 0; i < entries.Count; i++)
            {
                if (i == entries.Count - 1) entries[i].Element.setAttribute("aria-current", "page");
                else entries[i].Element.removeAttribute("aria-current");
            }

            return entries;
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
                _childContainer.appendChild(I(Att("tss-breadcrumb-chevron " + _chevronIcon)));
            }
            _childContainer.appendChild(component.Render());
            _overflow.Recompute();
        }

        /// <summary>
        /// Adds the given items to the component.
        /// </summary>
        public Breadcrumb Items(params IComponent[] children)
        {
            children.ForEach(x => Add(x));
            return this;
        }

        /// <summary>
        /// Disables the size cache on the component.
        /// </summary>
        public Breadcrumb DisableSizeCache()
        {
            return this;
        }

        /// <summary>
        /// Sets which items stay in front of the "more" button. See <see cref="OverflowIndex"/>.
        /// </summary>
        public Breadcrumb SetOverflowIndex(int i)
        {
            OverflowIndex = i;
            return this;
        }

        /// <summary>
        /// Sets the chevron of the component.
        /// </summary>
        public Breadcrumb SetChevron(UIcons icon)
        {
            _chevronIcon = icon.ToCssClass();
            return this;
        }

        /// <summary>
        /// Renders the component at small size.
        /// </summary>
        public Breadcrumb Small()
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