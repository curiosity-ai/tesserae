using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Transpose.Core;
using static Transpose.Core.dom;
using static Tesserae.UI;
using static TNT.T;

namespace Tesserae
{
    /// <summary>
    /// A searchable, scrollable list whose items are filtered live as the user types into a built-in search box.
    /// </summary>
    [Transpose.Name("tss.SearchableList")]
    public class SearchableList<T> : IComponent, ISpecialCaseStyling where T : ISearchableItem
    {
        private readonly IDefer           _defered;
        private readonly Stack            _searchBoxContainer;
        private readonly List<IComponent> _searchBoxContainerComponents;
        private readonly Stack            _stack;
        private readonly SearchBox        _searchBox;
        private readonly ItemsList        _list;

        private int               _minimumItemsToShowBox = 0;
        private Func<string, Task<T[]>> _backgroundSearcher;
        private Pagination        _pagination;
        private string            _lastSearchTerm = "";

        private UnitSize          _virtualizedItemHeight;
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
        /// The items shown. Adding to or removing from this collection updates the list.
        /// </summary>
        public  ObservableList<T> Items                      { get; }

        /// <summary>
        /// Whether items that do not match the search stay in the list, dimmed, instead of being left out. Off by default.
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
            object marker = null;
            _defered =
                DeferSync(
                        Items,
                        item =>
                        {
                            var searchTerms = (_searchBox.Text ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

                            var includeItems = new List<IComponent>();
                            var includeItemsBackground = new List<IComponent>();
                            var excludeItems = new List<IComponent>();

                            _virtualItems.Clear();

                            foreach (var i in Items)
                            {
                                if (searchTerms.Length == 0 || searchTerms.All(st => i.IsMatch(st)))
                                {
                                    if (_virtualizedItemHeight is object)
                                    {
                                        var lazy = new LazyVirtualItem(i.Render().RemoveClass("tss-searchable-list-no-match"), _virtualizedItemHeight);
                                        _virtualItems.Add(lazy);
                                        includeItems.Add(lazy);
                                    }
                                    else
                                    {
                                        includeItems.Add(i.Render().RemoveClass("tss-searchable-list-no-match"));
                                    }
                                }
                                else if (ShowNotMatchingItems)
                                {
                                    if (_virtualizedItemHeight is object)
                                    {
                                        var lazy = new LazyVirtualItem(i.Render().Class("tss-searchable-list-no-match"), _virtualizedItemHeight);
                                        _virtualItems.Add(lazy);
                                        excludeItems.Add(lazy);
                                    }
                                    else
                                    {
                                        excludeItems.Add(i.Render().Class("tss-searchable-list-no-match"));
                                    }
                                }
                            }

                            // Taken for every run, also one without a search: an answer to an earlier text must not end up under this one.
                            var markerLocal = new object();
                            marker = markerLocal;

                            if (_backgroundSearcher is object && !string.IsNullOrEmpty(_searchBox.Text))
                            {
                                var backgroundSearch = SearchInBackgroundAsync(_searchBox.Text);
                                _searchBox.ShowProgressWhile(backgroundSearch);
                                backgroundSearch.ContinueWith(t =>
                                {
                                    if (markerLocal != marker) return;

                                    if (t.Result is null)
                                    {
                                        // Below what the list found by itself, or in place of "no results": nobody knows whether there are any.
                                        _list.Items.Add(LoadFailedRow.Create("Search failed".t(), () =>
                                        {
                                            _defered.Refresh();
                                            _searchBox.Focus(); // the button that had the focus is gone
                                        }).GridColumnStretch());
                                    }
                                    else
                                    {
                                        foreach(var bi in t.Result)
                                        {
                                            includeItemsBackground.Add(bi.Render().RemoveClass("tss-searchable-list-no-match"));
                                        }

                                        var filteredItemsWithBackground = includeItems.Concat(includeItemsBackground)
                                                                                      .Concat(excludeItems).ToArray();

                                        if (_pagination is object)
                                        {
                                            _pagination.SetTotalItems(filteredItemsWithBackground.Length);
                                            filteredItemsWithBackground = filteredItemsWithBackground.Skip((_pagination.CurrentPage - 1) * _pagination.PageSize).Take(_pagination.PageSize).ToArray();
                                        }

                                        _list.Items.Clear();

                                        if (filteredItemsWithBackground.Any())
                                        {
                                            _list.Items.AddRange(filteredItemsWithBackground);
                                        }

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

                            _list.Items.Clear();

                            if (filteredItems.Any())
                            {
                                _list.Items.AddRange(filteredItems);
                            }

                            // Base the show/hide decision on the total number of items in the list, not on how many
                            // survive the current query - otherwise typing a query that narrows the results below the
                            // threshold would collapse the search box out from under the user. Keep it shown while a
                            // query is active (even if the list shrinks below the threshold via an ObservableList
                            // update) so the query isn't stranded, and always show it when a background searcher is set
                            // or the box is showing progress (the list is usually empty while its items load).
                            UpdateSearchBoxVisibility();

                            window.setTimeout((_) => RecomputeVisibleVirtualItems(), 1);

                            return _list.S();
                        }
                    )
                   .WS()
                   .Grow(1);

            _searchBox.OnSearch((_, __) => _defered.Refresh());
            _searchBoxContainer           = Stack().Horizontal().Class("tss-searchable-list-search").WS().Children(_searchBox).AlignItems(ItemAlign.Center);
            _searchBoxContainerComponents = new List<IComponent>() { _searchBox };
            _stack                        = Stack().Class("tss-searchable-list").Children(_searchBoxContainer, _defered.Scroll()).WS().MaxHeight(100.percent());
        }

        /// <summary>
        /// Lets the number of columns follow the width of the list: as many equal columns as fit without one getting narrower
        /// than <paramref name="width"/>. The columns the list was given are the most there will be; a list given one column or
        /// none has no maximum.
        /// </summary>
        public SearchableList<T> MinColumnWidth(UnitSize width)
        {
            _list.MinColumnWidth(width);
            _defered.Refresh();
            return this;
        }

        /// <summary>
        /// Returns the component configured with the given no results message.
        /// </summary>
        public SearchableList<T> WithNoResultsMessage(Func<IComponent> emptyListMessageGenerator)
        {
            _list.WithEmptyMessage(emptyListMessageGenerator ?? throw new ArgumentNullException(nameof(emptyListMessageGenerator)));
            _defered.Refresh();
            return this;
        }

        /// <summary>
        /// Hands the list's search box to <paramref name="sb"/>, for example to set its placeholder.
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
        /// Adds a search that runs beside the filtering of <see cref="Items"/>, on a server for instance: what it finds is listed
        /// after the items that match. A search that fails says so in the list, with Retry.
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
            if (Items.Count >= _minimumItemsToShowBox || _backgroundSearcher is object || !string.IsNullOrEmpty(_searchBox.Text) || _searchBox.IsShowingProgress)
            {
                _searchBox.Show();
            }
            else
            {
                _searchBox.Collapse();
            }
        }

        /// <summary>
        /// Hides the search box while the list has fewer than <paramref name="items"/> items. It stays visible while it holds a
        /// search.
        /// </summary>
        public SearchableList<T> HideSearchBoxIfLessThan(int items)
        {
            _minimumItemsToShowBox = items;
            return this;
        }

        /// <summary>
        /// Keeps items that do not match the search in the list, dimmed, instead of leaving them out.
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
        /// Renders only the rows near the visible area, for long lists. Every row has to be <paramref name="itemHeight"/> high,
        /// in pixels.
        /// </summary>
        public SearchableList<T> Virtualize(UnitSize itemHeight)
        {
            _virtualizedItemHeight = itemHeight;
            var container = _defered.Render();
            container.parentElement.addEventListener("scroll", (e) => RecomputeVisibleVirtualItems());
            // An element raises no resize event. Growing shows rows that were never drawn.
            var sizes = new ResizeObserver((entries, obs) => RecomputeVisibleVirtualItems());
            sizes.observe(container.parentElement);
            _defered.Refresh();
            RecomputeVisibleVirtualItems();
            return this;
        }

        private void RecomputeVisibleVirtualItems()
        {
            window.clearTimeout(_virtualizedTimeout);
            var container = _defered.Render();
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
            var container = _defered.Render();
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
            _pagination = new Pagination(0, pageSize, 1).AsListFooter().WS();
            _pagination.OnPageChange(p => _defered.Refresh());
            _stack.Children(_searchBoxContainer, _defered.Scroll(), _pagination);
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