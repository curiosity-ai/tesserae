using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static Transpose.Core.dom;
using static Tesserae.UI;
using Tesserae.Signals;
using Transpose.Signals;

namespace Tesserae
{
    /// <summary>
    /// A searchable, scrollable list whose items are organized into named groups.
    /// </summary>
    [Transpose.Name("tss.SearchableGroupedList")]
    public class SearchableGroupedList<T> : IComponent, ISpecialCaseStyling where T : ISearchableGroupedItem
    {
        private readonly Func<string, IComponent> _groupedItemHeaderGenerator;
        private readonly IComponent                  _body;
        private readonly Stack                    _searchBoxContainer;
        private readonly List<IComponent>         _searchBoxContainerComponents;
        private readonly Stack                    _stack;
        private readonly SearchBox                _searchBox;
        private readonly ItemsList                _list;
        private readonly Dictionary<string, IComponent> _headers = new Dictionary<string, IComponent>();
        private readonly State<IComparer<string>> _groupComparer = new State<IComparer<string>>(StringComparer.OrdinalIgnoreCase);
        private          string                   _lastSearchTerm = "";

        private readonly State<string>     _query           = new State<string>("");
        private readonly State<int>        _page            = new State<int>(1);
        private readonly State<Pagination> _paginationState = new State<Pagination>(null);
        private Pagination        _pagination            => _paginationState.Peek();
        private readonly State<UnitSize>   _virtualHeight   = new State<UnitSize>(null);
        private UnitSize          _virtualizedItemHeight => _virtualHeight.Peek();
        private double            _virtualizedTimeout = 0;
        private double            _virtualizedViewportMinTop = 0;
        private double            _virtualizedViewportMaxTop = 0;

        private readonly List<LazyVirtualItem> _virtualItems = new List<LazyVirtualItem>();

        /// <summary>
        /// Gets or sets the styling container.
        /// </summary>
        public HTMLElement                StylingContainer           => _stack.InnerElement;
        /// <summary>
        /// Gets whether a sizing helper applied to this component should tag it so a wrapper-building container hoists the style onto the wrapper.
        /// </summary>
        public bool                       PropagateStylesToWrapper => true;
        /// <summary>
        /// Kept for compatibility. A change to it filters the list again; the items searched are the ones the
        /// component was created with.
        /// </summary>
        public ObservableList<IComponent> Items                      { get; } = new ObservableList<IComponent>();

        private readonly State<Func<IReadOnlyList<T>>> _signalItems = new State<Func<IReadOnlyList<T>>>(null, name: "SearchableGroupedList.SignalItems");
        private IReadOnlyList<T> _signalSnapshot;

        internal SearchableGroupedList<T> From(Func<IReadOnlyList<T>> items)
        {
            _signalItems.Value = items ?? throw new ArgumentNullException(nameof(items));
            return this;
        }

        // Read by the filter's binding. A new array on every run, so any change of what it reads filters again.
        private IReadOnlyList<T> TrackSignalItems()
        {
            var items = _signalItems.Value;
            return _signalSnapshot = items is null ? null : (items() ?? new T[0]).ToArray();
        }

        // A row built while filtering must not belong to the filter's watch: the next key press would stop its bindings.
        // A root scope has no owner, so the row's bindings end with the row's own element.
        private static IComponent RenderRow(T item) => Scope.Root("SearchableGroupedList.Row").Run(() => item.Render());

        // The items being searched. Items above is kept for compatibility: a change to it filters again, as it always did.
        private readonly ObservableList<T> _source;

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public SearchableGroupedList(T[] items, Func<string, IComponent> groupedItemHeaderGenerator, params UnitSize[] columns)
            : this(new ObservableList<T>(initialValues: items ?? new T[0]), groupedItemHeaderGenerator, columns)
        {
        }

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public SearchableGroupedList(ObservableList<T> originalItems, Func<string, IComponent> groupedItemHeaderGenerator, params UnitSize[] columns)
        {
            _groupedItemHeaderGenerator = groupedItemHeaderGenerator;
            _searchBox                  = new SearchBox().Underlined().SetPlaceholder("Type to search").SearchAsYouType().Width(100.px()).Grow();
            _list                       = ItemsList(new IComponent[0], columns);

            _source = originalItems ?? new ObservableList<T>();
            _isGrid = columns is object && columns.Length > 1;

            // The filter writes into _list.Items, which updates the list in place. It runs again when one of
            // its inputs changes: the query, the page, the virtual item height, or the items.
            var body = Div(Att(), _list.S().Render());
            _body = Raw(body).WS().Grow();
            // _source.Tracked() reads the list as a signal and is a new array on every run, so any change of the list filters again.
            _body.RestartOnMount().Bind(() => (_query.Value, _page.Value, _paginationState.Value, _virtualHeight.Value, TrackSignalItems() ?? _source.Tracked(), Items.Tracked(), _groupComparer.Value), (_, __) => Filter(columns));


            _searchBox.OnSearch((_, __) => _query.Value = _searchBox.Text ?? "");

            _searchBoxContainer           = Stack().Horizontal().Class("tss-searchable-grouped-list-search").WS().Children(_searchBox).AlignItems(ItemAlign.Center);
            _searchBoxContainerComponents = new List<IComponent> { _searchBox };
            _stack                        = Stack().Class("tss-searchable-grouped-list").Children(_searchBoxContainer, _body.Scroll()).WS().MaxHeight(100.percent());
        }

        private bool _isGrid;

        /// <summary>
        /// Lets the number of columns follow the width of the list: as many equal columns as fit without one getting narrower
        /// than <paramref name="width"/>. The columns the list was given are the most there will be; a list given one column or
        /// none has no maximum.
        /// </summary>
        public SearchableGroupedList<T> MinColumnWidth(UnitSize width)
        {
            _isGrid = true;
            _list.MinColumnWidth(width);
            Filter(null);
            return this;
        }

        private void Filter(UnitSize[] columns)
        {
            var searchTerms   = (_searchBox.Text ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var filteredItems = (_signalSnapshot ?? _source.Value).Where(i => searchTerms.Length == 0 || searchTerms.All(st => i.IsMatch(st))).ToArray();

            if (_searchBox.Text != _lastSearchTerm)
            {
                _lastSearchTerm = _searchBox.Text ?? "";
                if (_pagination is object)
                {
                    _pagination.SetPage(1, false);
                }
            }

            if (_pagination is object)
            {
                _pagination.SetTotalItems(filteredItems.Length);
                filteredItems = filteredItems.Skip((_pagination.CurrentPage - 1) * _pagination.PageSize).Take(_pagination.PageSize).ToArray();
            }

            AddGroupedItems(filteredItems, _list.Items, isGrid: _isGrid);
            window.setTimeout((_) => RecomputeVisibleVirtualItems(), 1);
        }

        /// <summary>
        /// Returns the component configured with the given no results message.
        /// </summary>
        public SearchableGroupedList<T> WithNoResultsMessage(Func<IComponent> emptyListMessageGenerator)
        {
            _list.WithEmptyMessage(emptyListMessageGenerator ?? throw new ArgumentNullException(nameof(emptyListMessageGenerator)));
            return this;
        }

        /// <summary>
        /// Returns the component configured with the given group ordering.
        /// </summary>
        public SearchableGroupedList<T> WithGroupOrdering(IComparer<string> groupComparer)
        {
            _groupComparer.Value = groupComparer;
            return this;
        }

        /// <summary>
        /// Configures the inline search box using the supplied callback.
        /// </summary>
        public SearchableGroupedList<T> SearchBox(Action<SearchBox> sb)
        {
            sb(_searchBox);
            return this;
        }

        /// <summary>
        /// Captures the inline search box into the supplied <c>out</c> variable for later reference.
        /// </summary>
        public SearchableGroupedList<T> CaptureSearchBox(out SearchBox sb)
        {
            sb = _searchBox;
            return this;
        }

        /// <summary>
        /// Sets the keyboard shortcut of the component.
        /// </summary>
        public SearchableGroupedList<T> SetKeyboardShortcut(params string[] keys)
        {
            _searchBox.SetKeyboardShortcut(keys);
            return this;
        }

        /// <summary>
        /// Shows a determinate progress bar along the bottom edge of the inline search box - see <see cref="Tesserae.SearchBox.Progress(float)"/>.
        /// </summary>
        public SearchableGroupedList<T> Progress(float percent)
        {
            _searchBox.Progress(percent);
            return this;
        }

        /// <summary>
        /// Shows a determinate progress bar at <paramref name="position"/> of <paramref name="total"/> on the inline search box.
        /// </summary>
        public SearchableGroupedList<T> Progress(int position, int total)
        {
            _searchBox.Progress(position, total);
            return this;
        }

        /// <summary>
        /// Shows an indeterminate progress bar on the inline search box, for items still loading.
        /// </summary>
        public SearchableGroupedList<T> ProgressIndeterminate()
        {
            _searchBox.ProgressIndeterminate();
            return this;
        }

        /// <summary>
        /// Takes down the progress set by <see cref="Progress(float)"/> or <see cref="ProgressIndeterminate"/>.
        /// </summary>
        public SearchableGroupedList<T> HideProgress()
        {
            _searchBox.HideProgress();
            return this;
        }

        /// <summary>
        /// Shows an indeterminate progress bar on the inline search box until <paramref name="task"/> ends - typically
        /// the task that loads the items into the observable list the component was built over.
        /// </summary>
        public SearchableGroupedList<T> ShowProgressWhile(Task task)
        {
            _searchBox.ShowProgressWhile(task);
            return this;
        }

        /// <summary>
        /// Adds the given components before the inline search box.
        /// </summary>
        public SearchableGroupedList<T> BeforeSearchBox(params IComponent[] beforeComponents)
        {
            foreach (var component in beforeComponents.Reverse<IComponent>())
            {
                _searchBoxContainerComponents.Insert(0, component);
            }
            _searchBoxContainer.Children(_searchBoxContainerComponents);
            return this;
        }

        /// <summary>
        /// Adds the given components after the inline search box.
        /// </summary>
        public SearchableGroupedList<T> AfterSearchBox(params IComponent[] afterComponents)
        {
            _searchBoxContainerComponents.AddRange(afterComponents);
            _searchBoxContainer.Children(_searchBoxContainerComponents);
            return this;
        }

        /// <summary>
        /// Configures the component to virtualize.
        /// </summary>
        public SearchableGroupedList<T> Virtualize(UnitSize itemHeight)
        {
            _virtualHeight.Value = itemHeight;
            var container = _body.Render();
            container.parentElement.addEventListener("scroll", (e) => RecomputeVisibleVirtualItems());
            // An element raises no resize event. Growing shows rows that were never drawn.
            var sizes = new ResizeObserver((entries, obs) => RecomputeVisibleVirtualItems());
            sizes.observe(container.parentElement);
            RecomputeVisibleVirtualItems();
            return this;
        }

        private void RecomputeVisibleVirtualItems()
        {
            window.clearTimeout(_virtualizedTimeout);

            var container = _body.Render();
            double scrollTop = container.parentElement.scrollTop;
            if (scrollTop < _virtualizedViewportMinTop || scrollTop > _virtualizedViewportMaxTop)
            {
                RecomputeVisibleVirtualItemsInner();
            }
            else
            {
                _virtualizedTimeout = window.setTimeout((_) => RecomputeVisibleVirtualItemsInner(), 50);
            }
        }

        private void RecomputeVisibleVirtualItemsInner() 
        { 
            if (_virtualizedItemHeight is null || _virtualItems.Count == 0) return;
            var container = _body.Render();
            double scrollTop = container.parentElement.scrollTop;
            double containerHeight = container.parentElement.clientHeight;
            if (containerHeight == 0) return;

            // We use the fixed height to calculate visible indices
            double itemH = _virtualizedItemHeight.Size;
            if (itemH <= 0) itemH = 1;

            int firstVisibleIndex = (int)(scrollTop / itemH);
            int visibleCount = (int)(containerHeight / itemH) + 1;

            // Add overscan (e.g., 1x container height)
            int overscan = visibleCount;
            int startIndex = Math.Max(0, firstVisibleIndex - overscan);
            int endIndex = Math.Min(_virtualItems.Count - 1, firstVisibleIndex + visibleCount + overscan);

            for (int i = 0; i < _virtualItems.Count; i++)
            {
                bool isVisible = (i >= startIndex && i <= endIndex);
                _virtualItems[i].UpdateVisibility(isVisible);
            }
            
            _virtualizedViewportMinTop = startIndex * itemH;
            _virtualizedViewportMaxTop = endIndex   * itemH;
        }

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public HTMLElement Render() => _stack.Render();

        /// <summary>
        /// Leaves empty, scrollable space below the last item, so the last item can be scrolled clear of something
        /// laid over the bottom of the list (a floating action bar, a toast). Pass <c>0.px()</c> to take it away.
        /// </summary>
        public SearchableGroupedList<T> WithEndPadding(UnitSize size)
        {
            _list.PB(size);
            return this;
        }

        /// <summary>
        /// Returns the component configured with the given pagination.
        /// </summary>
        public SearchableGroupedList<T> WithPagination(int pageSize)
        {
            var pagination = new Pagination(0, pageSize, 1).AsListFooter().WS();
            pagination.OnPageChange(p => _page.Value = p.CurrentPage);
            _stack.Children(_searchBoxContainer, _body.Scroll(), pagination);
            _paginationState.Value = pagination;
            return this;
        }


        private void AddGroupedItems(IEnumerable<T> items, ObservableList<IComponent> target, bool isGrid)
        {
            _virtualItems.Clear();
            var observableList = new List<IComponent>();

            if (items is object)
            {
                items = items.ToList();

                if (items.Any())
                {
                    foreach (var groupedItems in items.GroupBy(item => item.Group).OrderBy(g => g.Key, _groupComparer.Peek()))
                    {
                        // One header per group, kept across filter runs: the list is keyed by element, so a new
                        // header would be a new row on every key press.
                        if (!_headers.TryGetValue(groupedItems.Key ?? "", out var header))
                        {
                            header = Scope.Root("SearchableGroupedList.Header").Run(() => new GroupedItemsHeader(groupedItems.Key, _groupedItemHeaderGenerator));
                            if (isGrid) header.GridColumn(1, -1);
                            _headers[groupedItems.Key ?? ""] = header;
                        }

                        observableList.Add(header);

                        if (_virtualizedItemHeight is object)
                        {
                            foreach (var groupedItem in groupedItems)
                            {
                                var lazy = new LazyVirtualItem(RenderRow(groupedItem), _virtualizedItemHeight);
                                _virtualItems.Add(lazy);
                                observableList.Add(lazy);
                            }
                        }
                        else
                        {
                            observableList.AddRange(groupedItems.Select(RenderRow));
                        }
                    }
                }
            }

            target.ReplaceAll(observableList);
        }

        private class GroupedItemsHeader : IComponent
        {
            private readonly IComponent _component;

            /// <summary>
            /// Initializes a new instance of this class.
            /// </summary>
            public GroupedItemsHeader(string group, Func<string, IComponent> groupedItemHeaderGenerator)
            {
                _component = groupedItemHeaderGenerator(group);
            }

            /// <summary>
            /// Renders the component's root HTML element.
            /// </summary>
            public HTMLElement Render() => _component.Render();
        }
    }

    [Transpose.Name("tss.ISearchableGroupedItem")]
    public interface ISearchableGroupedItem : ISearchableItem
    {
        string Group { get; }
    }
}