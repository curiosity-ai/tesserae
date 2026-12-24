using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Transpose.Core;
using static Transpose.Core.dom;
using static Tesserae.UI;
using Tesserae.Signals;
using Transpose.Signals;
using static TNT.T;

namespace Tesserae
{
    /// <summary>
    /// A searchable, scrollable list whose items are filtered live as the user types into a built-in search box.
    /// </summary>
    [Transpose.Name("tss.SearchableList")]
    public class SearchableList<T> : IComponent, ISpecialCaseStyling where T : ISearchableItem
    {
        private readonly IComponent       _body;
        private readonly Stack            _searchBoxContainer;
        private readonly List<IComponent> _searchBoxContainerComponents;
        private readonly Stack            _stack;
        private readonly SearchBox        _searchBox;
        private readonly ItemsList        _list;

        private int               _minimumItemsToShowBox = 0;
        private Func<string, Task<T[]>> _backgroundSearcher;
        private string            _lastSearchTerm = "";
        private object            _searchMarker;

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
        public  HTMLElement       StylingContainer           => _stack.InnerElement;
        /// <summary>
        /// Gets whether a sizing helper applied to this component should tag it so a wrapper-building container hoists the style onto the wrapper.
        /// </summary>
        public  bool              PropagateStylesToWrapper => true;
        /// <summary>
        /// Adds the given items to the component.
        /// </summary>
        public  ObservableList<T>      Items                      { get; }

        private readonly State<Func<IReadOnlyList<T>>> _signalItems = new State<Func<IReadOnlyList<T>>>(null, name: "SearchableList.SignalItems");
        private IReadOnlyList<T> _signalSnapshot;

        internal SearchableList<T> From(Func<IReadOnlyList<T>> items)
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
        private static IComponent RenderRow(T item) => Scope.Root("SearchableList.Row").Run(() => item.Render());

        /// <summary>
        /// Shows the not matching items.
        /// </summary>
        public bool ShowNotMatchingItems { get; set; }
        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public SearchableList(T[] items, params UnitSize[] columns) : this(new ObservableList<T>(initialValues: items ?? new T[0]), columns)
        {

        }

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public SearchableList(ObservableList<T> items, params UnitSize[] columns)
        {
            Items      = items ?? new ObservableList<T>();
            _searchBox = new SearchBox().Underlined().SetPlaceholder("Type to search").SearchAsYouType().Width(100.px()).Grow();
            _list      = ItemsList(new IComponent[0], columns);
            // The filter writes into _list.Items, which updates the list in place. It runs again when one of
            // its inputs changes: the query, the page, the virtual item height, or the items.
            var body = Div(Att(), _list.S().Render());
            _body = Raw(body).WS().Grow();
            // Items.Tracked() reads the list as a signal and is a new array on every run, so any change of the list filters again.
            _body.RestartOnMount().Bind(() => (_query.Value, _page.Value, _paginationState.Value, _virtualHeight.Value, TrackSignalItems() ?? Items.Tracked()), (_, __) => Filter(columns));


            _searchBox.OnSearch((_, __) => _query.Value = _searchBox.Text ?? "");
            _searchBoxContainer           = Stack().Horizontal().Class("tss-searchable-list-search").WS().Children(_searchBox).AlignItems(ItemAlign.Center);
            _searchBoxContainerComponents = new List<IComponent>() { _searchBox };
            _stack                        = Stack().Class("tss-searchable-list").Children(_searchBoxContainer, _body.Scroll()).WS().MaxHeight(100.percent());
        }

        // Null when the search failed, whichever way it did.
        private async Task<T[]> SearchInBackgroundAsync(string text)
        {
            try
            {
                return await _backgroundSearcher(text) ?? new T[0];
            }
            catch (Exception e)
            {
                console.error("SearchableList: the background search failed: " + e.Message);
                return null;
            }
        }

        /// <summary>
        /// Lets the number of columns follow the width of the list: as many equal columns as fit without one getting narrower
        /// than <paramref name="width"/>. The columns the list was given are the most there will be; a list given one column or
        /// none has no maximum.
        /// </summary>
        public SearchableList<T> MinColumnWidth(UnitSize width)
        {
            _list.MinColumnWidth(width);
            return this;
        }

        private void Filter(UnitSize[] columns)
        {
            var searchTerms = (_searchBox.Text ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

            var includeItems = new List<IComponent>();
            var includeItemsBackground = new List<IComponent>();
            var excludeItems = new List<IComponent>();

            _virtualItems.Clear();

            foreach (var i in _signalSnapshot ?? Items.Value)
            {
                if (searchTerms.Length == 0 || searchTerms.All(st => i.IsMatch(st)))
                {
                    if (_virtualizedItemHeight is object)
                    {
                        var lazy = new LazyVirtualItem(RenderRow(i).MarkNoMatch(false), _virtualizedItemHeight);
                        _virtualItems.Add(lazy);
                        includeItems.Add(lazy);
                    }
                    else
                    {
                        includeItems.Add(RenderRow(i).MarkNoMatch(false));
                    }
                }
                else if (ShowNotMatchingItems)
                {
                    if (_virtualizedItemHeight is object)
                    {
                        var lazy = new LazyVirtualItem(RenderRow(i).MarkNoMatch(true), _virtualizedItemHeight);
                        _virtualItems.Add(lazy);
                        excludeItems.Add(lazy);
                    }
                    else
                    {
                        excludeItems.Add(RenderRow(i).MarkNoMatch(true));
                    }
                }
            }

            // Taken for every run, also one without a search: an answer to an earlier text must not end up under this one.
            var markerLocal = new object();
            _searchMarker = markerLocal;

            if (_backgroundSearcher is object && !string.IsNullOrEmpty(_searchBox.Text))
            {
                var backgroundSearch = SearchInBackgroundAsync(_searchBox.Text);
                _searchBox.ShowProgressWhile(backgroundSearch);
                backgroundSearch.ContinueWith(t =>
                {
                    if (markerLocal != _searchMarker) return;

                    if (t.Result is null)
                    {
                        // Below what the list found by itself, or in place of "no results": nobody knows whether there are any.
                        _list.Items.Add(LoadFailedRow.Create("Search failed".t(), () =>
                        {
                            Filter(columns);
                            _searchBox.Focus(); // the button that had the focus is gone
                        }).GridColumnStretch());
                    }
                    else
                    {
                        foreach(var bi in t.Result)
                        {
                            includeItemsBackground.Add(RenderRow(bi).MarkNoMatch(false));
                        }

                        var filteredItemsWithBackground = includeItems.Concat(includeItemsBackground)
                                                                      .Concat(excludeItems).ToArray();

                        if (_pagination is object)
                        {
                            _pagination.SetTotalItems(filteredItemsWithBackground.Length);
                            filteredItemsWithBackground = filteredItemsWithBackground.Skip((_pagination.CurrentPage - 1) * _pagination.PageSize).Take(_pagination.PageSize).ToArray();
                        }

                        _list.Items.ReplaceAll(filteredItemsWithBackground);

                        _searchBox.Show();
                        RecomputeVisibleVirtualItems();
                    }
                }).FireAndForget();
            }

            var filteredItems = includeItems.Concat(excludeItems).ToArray();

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

            _list.Items.ReplaceAll(filteredItems);

            // Base the show/hide decision on the total number of items in the list, not on how many
            // survive the current query - otherwise typing a query that narrows the results below the
            // threshold would collapse the search box out from under the user. Keep it shown while a
            // query is active (even if the list shrinks below the threshold via a StateList
            // update) so the query isn't stranded, and always show it when a background searcher is set
            // or the box is showing progress (the list is usually empty while its items load).
            UpdateSearchBoxVisibility();

            window.setTimeout((_) => RecomputeVisibleVirtualItems(), 1);

        }

        /// <summary>
        /// Returns the component configured with the given no results message.
        /// </summary>
        public SearchableList<T> WithNoResultsMessage(Func<IComponent> emptyListMessageGenerator)
        {
            _list.WithEmptyMessage(emptyListMessageGenerator ?? throw new ArgumentNullException(nameof(emptyListMessageGenerator)));
            return this;
        }

        /// <summary>
        /// Configures the inline search box using the supplied callback.
        /// </summary>
        public SearchableList<T> SearchBox(Action<SearchBox> sb)
        {
            sb(_searchBox);
            return this;
        }

        /// <summary>
        /// Captures the inline search box into the supplied <c>out</c> variable for later reference.
        /// </summary>
        public SearchableList<T> CaptureSearchBox(out SearchBox sb)
        {
            sb = _searchBox;
            return this;
        }

        /// <summary>
        /// Sets the keyboard shortcut of the component.
        /// </summary>
        public SearchableList<T> SetKeyboardShortcut(params string[] keys)
        {
            _searchBox.SetKeyboardShortcut(keys);
            return this;
        }

        /// <summary>
        /// Returns the component configured with the given background search.
        /// </summary>
        public SearchableList<T> WithBackgroundSearch(Func<string, Task<T[]>> searcher)
        {
            _backgroundSearcher = searcher;
            _minimumItemsToShowBox = 0;
            return this;
        }

        /// <summary>
        /// Shows a determinate progress bar along the bottom edge of the inline search box - see <see cref="Tesserae.SearchBox.Progress(float)"/>.
        /// The box is shown while it carries progress, even under <see cref="HideSearchBoxIfLessThan"/>.
        /// </summary>
        public SearchableList<T> Progress(float percent)
        {
            _searchBox.Progress(percent);
            UpdateSearchBoxVisibility();
            return this;
        }

        /// <summary>
        /// Shows a determinate progress bar at <paramref name="position"/> of <paramref name="total"/> on the inline search box.
        /// </summary>
        public SearchableList<T> Progress(int position, int total)
        {
            _searchBox.Progress(position, total);
            UpdateSearchBoxVisibility();
            return this;
        }

        /// <summary>
        /// Shows an indeterminate progress bar on the inline search box, for items still loading.
        /// </summary>
        public SearchableList<T> ProgressIndeterminate()
        {
            _searchBox.ProgressIndeterminate();
            UpdateSearchBoxVisibility();
            return this;
        }

        /// <summary>
        /// Takes down the progress set by <see cref="Progress(float)"/> or <see cref="ProgressIndeterminate"/>.
        /// </summary>
        public SearchableList<T> HideProgress()
        {
            _searchBox.HideProgress();
            UpdateSearchBoxVisibility();
            return this;
        }

        /// <summary>
        /// Shows an indeterminate progress bar on the inline search box until <paramref name="task"/> ends - typically
        /// the task that loads the items into <see cref="Items"/>, which the list renders as they arrive.
        /// </summary>
        public SearchableList<T> ShowProgressWhile(Task task)
        {
            _searchBox.ShowProgressWhile(task, UpdateSearchBoxVisibility);
            UpdateSearchBoxVisibility();
            return this;
        }

        private void UpdateSearchBoxVisibility()
        {
            if ((_signalSnapshot?.Count ?? Items.Count) >= _minimumItemsToShowBox || _backgroundSearcher is object || !string.IsNullOrEmpty(_searchBox.Text) || _searchBox.IsShowingProgress)
            {
                _searchBox.Show();
            }
            else
            {
                _searchBox.Collapse();
            }
        }

        /// <summary>
        /// Hides the search box if less than.
        /// </summary>
        public SearchableList<T> HideSearchBoxIfLessThan(int items)
        {
            _minimumItemsToShowBox = items;
            UpdateSearchBoxVisibility();
            return this;
        }

        /// <summary>
        /// Shows the not matching.
        /// </summary>
        public SearchableList<T> ShowNotMatching()
        {
            ShowNotMatchingItems = true;
            return this;
        }

        /// <summary>
        /// Adds the given components before the inline search box.
        /// </summary>
        public SearchableList<T> BeforeSearchBox(params IComponent[] beforeComponents)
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
        public SearchableList<T> AfterSearchBox(params IComponent[] afterComponents)
        {
            _searchBoxContainerComponents.AddRange(afterComponents);
            _searchBoxContainer.Children(_searchBoxContainerComponents);
            return this;
        }

        /// <summary>
        /// Configures the component to virtualize.
        /// </summary>
        public SearchableList<T> Virtualize(UnitSize itemHeight)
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
            if (itemH <= 0) itemH = 1; // Prevent division by zero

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
        public dom.HTMLElement Render() => _stack.Render();

        /// <summary>
        /// Returns the component configured with the given pagination.
        /// </summary>
        public SearchableList<T> WithPagination(int pageSize)
        {
            var pagination = new Pagination(0, pageSize, 1).AsListFooter().WS();
            pagination.OnPageChange(p => _page.Value = p.CurrentPage);
            _stack.Children(_searchBoxContainer, _body.Scroll(), pagination);
            _paginationState.Value = pagination;
            return this;
        }
    }

    [Transpose.Name("tss.ISearchableItem")]
    public interface ISearchableItem
    {
        bool       IsMatch(string searchTerm);
        IComponent Render();
    }
}
namespace Tesserae
{
    internal static class SearchableListMarks
    {
        /// <summary>Sets or clears the no-match class only when it changes: classList writes the attribute even
        /// when nothing changes, which a list re-filtered on every key press would do to every row.</summary>
        internal static IComponent MarkNoMatch(this IComponent component, bool noMatch)
        {
            const string cls = "tss-searchable-list-no-match";
            var element = component.Render();
            if (element.classList.contains(cls) != noMatch)
            {
                if (noMatch) element.classList.add(cls);
                else element.classList.remove(cls);
            }
            return component;
        }
    }
}
