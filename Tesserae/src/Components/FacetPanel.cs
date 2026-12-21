using System;
using System.Collections.Generic;
using System.Linq;
using static Transpose.Core.dom;
using static Tesserae.UI;
using static TNT.T;

namespace Tesserae
{
    /// <summary>
    /// The choices beside a list of results: a group per field, its values with their counts, and what is ticked. Bound to a
    /// <see cref="FilterBar"/> (<see cref="BindTo"/>) the two stay in step: ticking a value adds its chip, and removing the chip
    /// unticks it. The application runs the search.
    /// </summary>
    [Transpose.Name("tss.FacetPanel")]
    public sealed class FacetPanel : ComponentBase<FacetPanel, HTMLElement>
    {
        private readonly List<Facet> _facets = new List<Facet>();

        private FilterBar          _bar;
        private Action<FacetPanel> _onChange;

        /// <summary>Initializes a panel with the given groups.</summary>
        public FacetPanel(params Facet[] facets)
        {
            InnerElement = Div(Att("tss-facetpanel", role: "group"));
            InnerElement.setAttribute("aria-label", "Filters".t());

            foreach (var facet in facets ?? new Facet[0]) Add(facet);
        }

        /// <summary>The groups, in order.</summary>
        public IReadOnlyList<Facet> Facets => _facets.ToArray();

        /// <summary>Appends a group.</summary>
        public FacetPanel Add(Facet facet)
        {
            if (facet is null) return this;

            facet.Attach(this);
            _facets.Add(facet);
            InnerElement.appendChild(facet.Root);

            if (_bar is object) ReadBar();
            return this;
        }

        /// <summary>The values ticked in a group, empty when there are none or no such group.</summary>
        public IReadOnlyList<string> SelectedValues(string facetId) => Of(facetId)?.SelectedValues ?? new string[0];

        /// <summary>Ticks exactly these values in a group.</summary>
        public FacetPanel Select(string facetId, params string[] values)
        {
            var facet = Of(facetId);

            if (facet is object && Set(facet, values ?? new string[0])) _onChange?.Invoke(this);
            return this;
        }

        /// <summary>Unticks everything.</summary>
        public FacetPanel Clear()
        {
            var isChanged = false;

            foreach (var facet in _facets) isChanged |= Set(facet, new string[0]);

            if (isChanged) _onChange?.Invoke(this);
            return this;
        }

        /// <summary>
        /// Registers a callback invoked after any change of what is ticked, from the user, from code or from the bound
        /// <see cref="FilterBar"/>.
        /// </summary>
        public FacetPanel OnChange(Action<FacetPanel> onChange)
        {
            _onChange += onChange;
            return this;
        }

        /// <summary>
        /// Keeps the panel and a filter bar in step. A ticked value is a filter with the id <c>facet:value</c>, or just the id of
        /// the facet when it is <see cref="Facet.Single"/>; a filter that is already in the bar under either id ticks its value.
        /// Filters of the bar that belong to no facet (the search text) are left alone.
        /// </summary>
        public FacetPanel BindTo(FilterBar bar)
        {
            _bar = bar ?? throw new ArgumentNullException(nameof(bar));

            // What was ticked so far joins the filters already there.
            foreach (var facet in _facets)
            {
                foreach (var value in facet.SelectedValues) AddToBar(facet, value);
            }

            ReadBar();
            _bar.OnChange(_ => ReadBar());
            return this;
        }

        internal void Tick(Facet facet, string value, bool isOn)
        {
            var values = isOn && facet.IsSingle ? new List<string>() : facet.SelectedValues.Where(v => v != value).ToList();

            if (isOn) values.Add(value);

            if (Set(facet, values)) _onChange?.Invoke(this);
        }

        private Facet Of(string facetId) => _facets.FirstOrDefault(f => f.Id == facetId);

        private bool Set(Facet facet, IReadOnlyList<string> values)
        {
            var before = facet.SelectedValues;

            if (!facet.SetSelected(values)) return false;

            if (_bar is object)
            {
                var after = facet.SelectedValues;

                // The bar reports back while it changes, and finds the panel ahead of it: nobody writes over anybody.
                _isWriting = true;

                // A single value takes the chip of the one before it, where it stands.
                foreach (var item in _bar.Items.Where(i => ValueOf(facet, i) is string v && !after.Contains(v)).ToArray())
                {
                    if (!(facet.IsSingle && after.Count > 0 && item.Id == facet.Id)) _bar.Remove(item.Id);
                }

                foreach (var value in after.Where(v => !before.Contains(v))) AddToBar(facet, value);

                _isWriting = false;
            }

            return true;
        }

        private bool _isWriting;

        private void AddToBar(Facet facet, string value)
        {
            if (_bar.Items.Any(i => ValueOf(facet, i) == value)) return;

            var id = facet.IsSingle ? facet.Id : facet.Id + ":" + value;

            _bar.Add(new FilterBarItem(id, facet.Name, facet.Find(value).Label));
        }

        private void ReadBar()
        {
            if (_isWriting) return;

            var isChanged = false;
            var items     = _bar.Items;

            foreach (var facet in _facets)
            {
                isChanged |= facet.SetSelected(items.Select(i => ValueOf(facet, i)).Where(v => v is object).Distinct().ToArray());
            }

            if (isChanged) _onChange?.Invoke(this);
        }

        // Null for a filter that is not this facet's.
        private static string ValueOf(Facet facet, FilterBarItem item)
        {
            if (item.Id == facet.Id) return facet.ValueOfLabel(item.Value);

            return item.Id is object && item.Id.StartsWith(facet.Id + ":") ? item.Id.Substring(facet.Id.Length + 1) : null;
        }

        /// <summary>Renders the component's root HTML element.</summary>
        public override HTMLElement Render() => InnerElement;
    }
}
