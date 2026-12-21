using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static Transpose.Core.dom;
using static Tesserae.UI;
using static TNT.T;

namespace Tesserae
{
    /// <summary>One value of a <see cref="Facet"/>, with the number of results it stands for.</summary>
    [Transpose.Name("tss.FacetValue")]
    public sealed class FacetValue
    {
        /// <summary>Initializes a value.</summary>
        /// <param name="value">What the application filters by.</param>
        /// <param name="count">How many results have it. Null draws no number.</param>
        /// <param name="label">What the user reads, when that is not the value itself.</param>
        public FacetValue(string value, int? count = null, string label = null)
        {
            Value = value;
            Count = count;
            Label = string.IsNullOrEmpty(label) ? value : label;
        }

        /// <summary>What the application filters by.</summary>
        public string Value { get; }

        /// <summary>How many results have it, or null when that is not known.</summary>
        public int? Count { get; }

        /// <summary>What the user reads.</summary>
        public string Label { get; }
    }

    /// <summary>
    /// One group of a <see cref="FacetPanel"/>: a field of the results ("Type") and the values it can be narrowed to, each with
    /// its count. Set it up with the fluent methods and hand it to the panel.
    /// </summary>
    [Transpose.Name("tss.Facet")]
    public sealed class Facet
    {
        private const int DEFAULT_FIRST = 5;
        private const int SEARCH_DELAY  = 200;

        private static int _nextId;

        private readonly HTMLElement _root;
        private readonly HTMLElement _header;
        private readonly HTMLElement _selectedCount;
        private readonly HTMLElement _content;
        private readonly HTMLElement _body;
        private readonly HTMLElement _list;
        private readonly HTMLElement _message;
        private readonly Button      _more;

        private readonly Dictionary<string, Row> _rows     = new Dictionary<string, Row>();
        private readonly List<string>            _selected = new List<string>();
        private readonly List<string>            _pinned   = new List<string>(); // ticked past the first few: shown until the group is folded again

        private FacetPanel                       _panel;
        private SearchBox                        _search;
        private Func<string, Task<FacetValue[]>> _loader;
        private List<FacetValue>                 _known = new List<FacetValue>();
        private FacetValue[]                     _found;
        private string                           _query = "";
        private int                              _first = DEFAULT_FIRST;
        private int                              _load;
        private double                           _searchTimer;
        private bool                             _isExpanded;
        private bool                             _isLoaded;

        /// <summary>Initializes a facet.</summary>
        /// <param name="id">Identifies the field, also in the ids of the filters it adds to a <see cref="FilterBar"/>.</param>
        /// <param name="name">The field as the user reads it ("Type").</param>
        public Facet(string id, string name)
        {
            Id   = id;
            Name = name;

            var number = ++_nextId;

            _selectedCount = Span(Att("tss-facet-selected"));
            _header        = UI.Button(Att("tss-facet-header", type: "button"), Span(Att("tss-facet-name", text: name)), _selectedCount, I(UIcons.AngleDown, cssClass: "tss-facet-chevron"));
            _list          = Ul(Att("tss-facet-list"));
            _message       = Div(Att("tss-facet-message"));
            _more          = UI.Button().Link().Compact().Class("tss-facet-more").OnClick(() => ToggleMore());
            _body          = Div(Att("tss-facet-body"), _list, _message, _more.Render());
            _content       = Div(Att("tss-facet-content"), _body);

            _header.id  = "tss-facet-" + number;
            _content.id = "tss-facet-content-" + number;
            _header.setAttribute("aria-controls", _content.id);
            _header.addEventListener("click", _ => Collapsed(!IsCollapsed));

            var heading = Div(Att("tss-facet-heading", role: "heading"), _header);
            heading.setAttribute("aria-level", "3");

            _root = Div(Att("tss-facet", role: "group"), heading, _content);
            _root.setAttribute("aria-labelledby", _header.id);

            Collapsed(false);
            Draw();

            DomObserver.WhenMounted(_root, () => LoadIfNeeded());
        }

        /// <summary>Identifies the field.</summary>
        public string Id { get; }

        /// <summary>The field as the user reads it.</summary>
        public string Name { get; }

        /// <summary>Whether ticking a value takes the place of the one ticked before.</summary>
        public bool IsSingle { get; private set; }

        /// <summary>Whether only the name of the group is shown.</summary>
        public bool IsCollapsed { get; private set; }

        /// <summary>The values that are ticked, in the order they were.</summary>
        public IReadOnlyList<string> SelectedValues => _selected.ToArray();

        /// <summary>
        /// Sets the values and their counts. Called again (the counts change with every filter) it updates the numbers where they
        /// stand: a value already shown keeps its place, new ones come after, and one that is ticked stays even without results.
        /// </summary>
        public Facet Values(params FacetValue[] values)
        {
            _known    = Merge(_known, values ?? new FacetValue[0]);
            _isLoaded = true;
            Draw();
            return this;
        }

        /// <summary>Sets the values and their counts, as pairs.</summary>
        public Facet Values(params (string value, int count)[] values) => Values(values.Select(v => new FacetValue(v.value, v.count)).ToArray());

        /// <summary>
        /// Fetches the values: with an empty text when the group is first seen, and with what the user typed when it is
        /// <see cref="Searchable"/>. A fetch that fails says so in the group, with Retry.
        /// </summary>
        public Facet ValuesAsync(Func<string, Task<FacetValue[]>> loader)
        {
            _loader   = loader;
            _isLoaded = false;
            Draw();
            if (_root.IsMounted()) LoadIfNeeded();
            return this;
        }

        /// <summary>Fetches the values again, after the filters changed. Only for <see cref="ValuesAsync"/>.</summary>
        public Facet Refresh()
        {
            if (_loader is object && _isLoaded) Load(_query);
            return this;
        }

        /// <summary>How many values are shown before "Show more" (5 unless set).</summary>
        public Facet ShowFirst(int count)
        {
            _first = Math.Max(1, count);
            Draw();
            return this;
        }

        /// <summary>Puts a search box over the values, for a group with too many to read through.</summary>
        public Facet Searchable(bool value = true)
        {
            if (value && _search is null)
            {
                _search = new SearchBox(t($"Search {Name}")).SearchAsYouType();
                _search.AriaLabel(t($"Search {Name}"));
                _search.OnSearch((_, text) => SearchFor(text));
                _content.insertBefore(_search.Render(), _body);
            }
            else if (!value && _search is object)
            {
                _content.removeChild(_search.Render());
                _search = null;
                SearchFor("");
            }

            return this;
        }

        /// <summary>One value at a time: ticking another takes its place. Without this the ticked values add up.</summary>
        public Facet Single(bool value = true)
        {
            IsSingle = value;
            return this;
        }

        /// <summary>Shows only the name of the group, with the number of values ticked in it.</summary>
        public Facet Collapsed(bool value = true)
        {
            IsCollapsed            = value;
            _content.style.display = value ? "none" : "";
            _header.setAttribute("aria-expanded", value ? "false" : "true");
            _root.UpdateClassIf(value, "tss-facet-collapsed");

            if (!value && _root.IsMounted()) LoadIfNeeded();
            return this;
        }

        internal HTMLElement Root => _root;

        internal void Attach(FacetPanel panel) => _panel = panel;

        internal FacetValue Find(string value) => _known.FirstOrDefault(v => v.Value == value) ?? _found?.FirstOrDefault(v => v.Value == value) ?? new FacetValue(value);

        /// <summary>The value a chip stands for: its text is what the user reads, which may be a label.</summary>
        internal string ValueOfLabel(string label) => (_known.FirstOrDefault(v => v.Value == label) ?? _known.FirstOrDefault(v => v.Label == label))?.Value ?? label;

        /// <summary>Ticks exactly these values. Returns whether that changed anything.</summary>
        internal bool SetSelected(IReadOnlyList<string> values)
        {
            if (values.Count == _selected.Count && values.All(v => _selected.Contains(v))) return false;

            _selected.Clear();
            _selected.AddRange(values.Distinct());

            foreach (var value in _selected)
            {
                if (!_pinned.Contains(value)) _pinned.Add(value);

                // Restored from a saved search, before its value was loaded or though it has no results: it must be there to untick.
                if (_isLoaded && _known.All(k => k.Value != value)) _known.Add(Find(value));
            }

            Draw();
            return true;
        }

        private List<FacetValue> Merge(List<FacetValue> current, FacetValue[] values)
        {
            var merged = new List<FacetValue>();

            foreach (var old in current)
            {
                var updated = values.FirstOrDefault(v => v.Value == old.Value);

                if (updated is object) merged.Add(updated);
                else if (_selected.Contains(old.Value)) merged.Add(new FacetValue(old.Value, 0, old.Label));
            }

            merged.AddRange(values.Where(v => merged.All(m => m.Value != v.Value)));
            merged.AddRange(_selected.Where(s => merged.All(m => m.Value != s)).ToArray().Select(s => new FacetValue(s, 0)));

            return merged;
        }

        private void SearchFor(string text)
        {
            text = (text ?? "").Trim();

            if (text == _query) return;

            // The groups below stay where they are while the list gets shorter and longer again.
            if (_query.Length == 0) _body.style.minHeight = _body.offsetHeight + "px";
            if (text.Length == 0)   _body.style.minHeight = "";

            _query = text;
            window.clearTimeout(_searchTimer);

            if (_loader is null || text.Length == 0)
            {
                _load++; // an answer still on its way is to a question nobody asks any more
                _search?.Busy(false);
                _found = null;
                Draw();

                if (_loader is object && !_isLoaded) Load("");
            }
            else
            {
                _searchTimer = window.setTimeout(_ => Load(text), SEARCH_DELAY);
            }
        }

        private void LoadIfNeeded()
        {
            if (_loader is null || _isLoaded || IsCollapsed || _load > 0) return;

            Load("");
        }

        private void Load(string query)
        {
            var load = ++_load;

            _search?.Busy();

            RunAsync().FireAndForget();

            async Task RunAsync()
            {
                FacetValue[] values = null;

                try
                {
                    values = await _loader(query) ?? new FacetValue[0];
                }
                catch (Exception e)
                {
                    console.error($"Facet {Id}: the values could not be loaded: " + e.Message);
                }

                if (load != _load) return;

                _search?.Busy(false);

                if (values is null)
                {
                    ShowMessage(LoadFailedRow.Create("Could not load".t(), () =>
                    {
                        if (!_isLoaded) DrawLoading();
                        Load(query);
                    }).Render());
                    return;
                }

                if (query.Length == 0)
                {
                    _known    = Merge(_known, values);
                    _isLoaded = true;
                }
                else
                {
                    _found = values;
                }

                Draw();
            }
        }

        private void ToggleMore()
        {
            _isExpanded = !_isExpanded;

            if (!_isExpanded)
            {
                _pinned.Clear();
                _pinned.AddRange(_selected);
                Draw();
                return;
            }

            var shown = _list.children.length;

            Draw();

            // What was asked for: the first of the rows that came
            if (_list.children.length > shown) _list.children[shown].querySelector("input")?.As<HTMLElement>().focus();
        }

        private void DrawLoading()
        {
            _message.style.display = "none";
            ClearChildren(_list);

            for (var i = 0; i < _first; i++)
            {
                _list.appendChild(Li(Att("tss-facet-row tss-facet-loading"), Div(Att("tss-skeleton tss-skeleton-line tss-skeleton-animated"))));
            }
        }

        private void ShowMessage(HTMLElement message)
        {
            ClearChildren(_list);
            ClearChildren(_message);
            _message.appendChild(message);
            _message.style.display       = "";
            _more.Render().style.display = "none";
        }

        private void Draw()
        {
            _selectedCount.textContent = _selected.Count > 0 ? _selected.Count.ToString() : "";
            _more.Render().style.display = "none";

            if (!_isLoaded && _query.Length == 0)
            {
                if (_loader is object) DrawLoading();
                return;
            }

            IEnumerable<FacetValue> values = _known;

            if (_query.Length > 0)
            {
                values = _found ?? _known.Where(v => v.Label.ToLower().Contains(_query.ToLower())).ToArray();
            }
            else if (_known.Count > _first + 1) // the button would take the room of the one row it hides
            {
                var shown  = _isExpanded ? _known : _known.Where((v, i) => i < _first || _pinned.Contains(v.Value)).ToList();
                var hidden = _known.Count - shown.Count;

                if (hidden > 0 || _isExpanded)
                {
                    _more.SetText(_isExpanded ? "Show fewer".t() : t($"Show {hidden} more"));
                    _more.Render().style.display = "";
                }

                values = shown;
            }

            var rows = values.Select(v => RowOf(v)).ToArray();

            if (rows.Length == 0)
            {
                ShowMessage(Span(Att("tss-facet-none", text: _query.Length > 0 ? "No matches".t() : "None".t())));
                return;
            }

            _message.style.display = "none";

            // Only what changed is touched: the row the user just ticked keeps its element and its focus.
            for (var i = _list.children.length; i > 0; i--)
            {
                var child = _list.children[i - 1];
                if (rows.All(r => r.Element != child)) _list.removeChild(child);
            }

            for (var i = 0; i < rows.Length; i++)
            {
                var at = (uint)i < _list.children.length ? _list.children[(uint)i] : null;
                if (at != rows[i].Element) _list.insertBefore(rows[i].Element, at);
            }
        }

        private Row RowOf(FacetValue value)
        {
            if (!_rows.TryGetValue(value.Value, out var row))
            {
                row = new Row(value.Label, isOn => _panel?.Tick(this, value.Value, isOn));
                _rows[value.Value] = row;
            }

            row.Update(value, _selected.Contains(value.Value));
            return row;
        }

        private sealed class Row
        {
            private readonly CheckBox    _box;
            private readonly HTMLElement _count;

            public Row(string label, Action<bool> onTick)
            {
                _box   = CheckBox(label);
                _count = Span(Att("tss-facet-count"));

                var line = _box.Render();
                line.title = label; // a long value is cut with an ellipsis
                line.appendChild(_count);

                _box.OnChange((_, __) => onTick(_box.IsChecked));

                Element = Li(Att("tss-facet-row"), line);
            }

            public HTMLElement Element { get; }

            public void Update(FacetValue value, bool isTicked)
            {
                if (_box.IsChecked != isTicked) _box.IsChecked = isTicked;

                _count.textContent = value.Count.HasValue ? value.Count.Value.ToString("n0") : "";
                Element.UpdateClassIf(value.Count == 0, "tss-facet-row-empty");
            }
        }
    }
}
