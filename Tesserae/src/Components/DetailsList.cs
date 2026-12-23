using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static Tesserae.UI;
using static TNT.T;
using static Transpose.Core.dom;
using static Transpose.Core.dom.Node;

namespace Tesserae
{
    /// <summary>
    /// A virtualised, sortable, multi-column table for displaying large lists of typed items, similar to Fluent UI's
    /// DetailsList.
    /// </summary>
    [Transpose.Name("tss.DetailsList")]
    public class DetailsList<TDetailsListItem> : IComponent, ISpecialCaseStyling where TDetailsListItem : class, IDetailsListItem<TDetailsListItem>
    {
        private readonly List<IDetailsListColumn>         _columns;
        private readonly ComponentCache<TDetailsListItem> _componentCache;
        private readonly HTMLElement                      _container;
        private readonly HTMLDivElement                   _listContainer;

        private bool _listAlreadyCreated;

        private HTMLDivElement _listItemsContainer;

        private string           _previousColumnSortingKey;
        private UIcons           _currentSortingIcon;
        private Func<IComponent> _emptyListMessageGenerator;

        private Func<Task<TDetailsListItem[]>> _getNextItemPage = null;

        // The sortable column headers, by sorting key: each carries its own arrow, which the stylesheet shows
        // from the header's aria-sort, so sorting never changes a header's width.
        private readonly Dictionary<string, HTMLElement> _sortableHeaders = new Dictionary<string, HTMLElement>();

        private RowKeys _rowKeys;

        // Loads the next page when it scrolls into view. One for as long as the rows are the same list: a sort moves
        // it to the end again, and a page that arrives after the rows were replaced finds it is no longer this one.
        private VisibilitySensor _pageSensor;
        private HTMLElement      _pageSensorRow;
        private bool             _pageLoading;
        private bool             _pagesExhausted;

        private const int CheckColumnWidth = 40;

        private RowSelection                                      _selection;
        private Func<TDetailsListItem, string>                    _rowKey;
        private Action<IReadOnlyList<TDetailsListItem>>           _selectionChanged;
        private Func<IReadOnlyList<TDetailsListItem>, IComponent[]> _selectionActions;
        private SelectionStrip                                    _selectionStrip;

        private HTMLElement                          _header;
        private bool                                 _resizable;
        private ColumnShares                         _columnShares;
        private Action<IDetailsListColumn, int>      _columnResized;
        private Dictionary<IDetailsListColumn, HTMLElement> _columnHeaders = new Dictionary<IDetailsListColumn, HTMLElement>();
        private bool                                 _columnsFrozen;

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public DetailsList(params IDetailsListColumn[] columns)
        {
            if (columns == null)
            {
                throw new ArgumentNullException(nameof(columns));
            }

            if (!columns.Any())
            {
                throw new ArgumentException(nameof(columns));
            }

            _columns        = columns.ToList();
            _componentCache = new ComponentCache<TDetailsListItem>(CreateListItem);
            _listContainer  = Div(Att("tss-detailslist").WithRole("grid"));

            _container                = Div(Att("tss-detailslist-container"), _listContainer);
            _previousColumnSortingKey = string.Empty;
            _currentSortingIcon       = UIcons.ArrowUp;
        }

        /// <summary>
        /// Gets or sets the styling container.
        /// </summary>
        public HTMLElement StylingContainer => _container;

        /// <summary>
        /// Gets whether a sizing helper applied to this component should tag it so a wrapper-building container hoists the style onto the wrapper.
        /// </summary>
        public bool PropagateStylesToWrapper => false;

        /// <summary>
        /// Gets or sets a value indicating whether the component is rendered in compact form.
        /// </summary>
        public bool IsCompact
        {
            get => _listContainer.classList.contains("tss-small");
            set => _listContainer.UpdateClassIf(value, "tss-small");
        }

        /// <summary>
        /// Renders the component in a compact form.
        /// </summary>
        public DetailsList<TDetailsListItem> Compact()
        {
            IsCompact = true;
            return this;
        }

        /// <summary>
        /// Lets the user select rows. <see cref="RowSelectionMode.Multiple"/> adds a checkbox column with a select-all in
        /// the header; Shift takes a range and Ctrl or Cmd adds one row, by click or from the keyboard (Space, Shift and
        /// the arrow keys, Ctrl+A, Escape). Call it before the list renders.
        /// </summary>
        /// <param name="mode">How many rows can be selected.</param>
        /// <param name="rowKey">
        /// What identifies a row. A selection belongs to the items, not to their positions, so it survives sorting and
        /// loading more pages on its own. Without a key, two items are the same row when they are equal, which for a class
        /// is being the same object: give a key (an id) when <see cref="WithListItems"/> is called with newly fetched
        /// objects for the same rows and those should stay selected.
        /// </param>
        public DetailsList<TDetailsListItem> Selectable(RowSelectionMode mode = RowSelectionMode.Multiple, Func<TDetailsListItem, string> rowKey = null)
        {
            ThrowIfCreated();

            _rowKey    = rowKey;
            _selection = mode == RowSelectionMode.None ? null : new RowSelection(mode, () => _componentCache.Components.Select(KeyOf), OnSelectionChange);

            return this;
        }

        /// <summary>
        /// Registers a callback for every change of the selection, whether the user or the application made it. It is
        /// given the selected items in the order the list shows them.
        /// </summary>
        public DetailsList<TDetailsListItem> OnSelectionChanged(Action<IReadOnlyList<TDetailsListItem>> onSelectionChanged)
        {
            _selectionChanged += onSelectionChanged;
            return this;
        }

        /// <summary>
        /// Adds a strip above the list that shows, while rows are selected, how many there are, a button to clear them and
        /// the actions to run on them. It takes the place of <paramref name="toolbar"/>, so nothing moves when it appears.
        /// Call it before the list renders.
        /// </summary>
        /// <param name="actions">The actions for the selected items, asked for again on every change of the selection.</param>
        /// <param name="toolbar">What the strip shows while nothing is selected: the list's own search box, filters or buttons.</param>
        public DetailsList<TDetailsListItem> SelectionBar(Func<IReadOnlyList<TDetailsListItem>, IComponent[]> actions, IComponent toolbar = null)
        {
            ThrowIfCreated();

            if (_selection is null) Selectable();

            _selectionStrip?.Element.remove();

            _selectionActions = actions ?? throw new ArgumentNullException(nameof(actions));
            _selectionStrip   = new SelectionStrip(toolbar, () => _selection?.Clear(), () => _rowKeys.Focus());

            _container.insertBefore(_selectionStrip.Element, _listContainer);

            return this;
        }

        /// <summary>
        /// Gets the selected items, in the order the list shows them.
        /// </summary>
        public IReadOnlyList<TDetailsListItem> SelectedItems =>
            _selection is null ? new List<TDetailsListItem>() : _componentCache.Components.Where(item => _selection.IsSelected(KeyOf(item))).ToList();

        /// <summary>
        /// Makes the given items the selection. Items the list does not have are left out.
        /// </summary>
        public DetailsList<TDetailsListItem> SelectItems(params TDetailsListItem[] items)
        {
            _selection?.Replace(items.Select(KeyOf));
            return this;
        }

        /// <summary>
        /// Selects every item loaded so far. Pages that load later are not selected.
        /// </summary>
        public DetailsList<TDetailsListItem> SelectAll()
        {
            _selection?.SelectAll();
            return this;
        }

        /// <summary>
        /// Clears the selection.
        /// </summary>
        public DetailsList<TDetailsListItem> ClearSelection()
        {
            _selection?.Clear();
            return this;
        }

        /// <summary>
        /// Lets the user change the width of the columns: by dragging the edge of a header, with the arrow keys while that
        /// edge has the focus (Shift for bigger steps, Home for the narrowest), and with a double click or Enter to fit the
        /// column to what it holds. Call it before the list renders.
        /// </summary>
        /// <param name="onResized">
        /// Called with the column and its new width in pixels once the user lets go. Store it and pass it as the column's
        /// width the next time to keep it.
        /// </param>
        public DetailsList<TDetailsListItem> ResizableColumns(Action<IDetailsListColumn, int> onResized = null)
        {
            ThrowIfCreated();

            _resizable     = true;
            _columnResized = onResized;
            _listContainer.classList.add("tss-detailslist-resizable");

            return this;
        }

        private void ThrowIfCreated()
        {
            if (_listAlreadyCreated) throw new InvalidOperationException("Call this before the list renders");
        }

        private object KeyOf(TDetailsListItem item) => _rowKey is object ? (object)_rowKey(item) : item;

        private bool HasCheckColumn => _selection is object && _selection.IsMultiple;

        private void OnSelectionChange()
        {
            ShowSelection();
            _selectionChanged?.Invoke(SelectedItems);
        }

        private void ShowSelection()
        {
            if (_selectionStrip is null) return;

            var items = SelectedItems;

            _selectionStrip.Show(items.Count, items.Count > 0 ? _selectionActions(items) : null);
        }

        private IComponent CreateGridCell(IDetailsListColumn column, Func<IComponent> gridCellInnerHtmlExpression)
        {
            var role = column.IsRowHeader ? "rowheader" : "gridcell";

            var gridCellHtmlElement = Div(Att("tss-detailslist-list-item tss-text-ellipsis").WithRole(role));

            SizeToColumn(gridCellHtmlElement, column);

            gridCellHtmlElement.appendChild(gridCellInnerHtmlExpression().Render());

            return Raw(gridCellHtmlElement);
        }

        // Sizes a header or a cell. A resizable column is sized through variables on the list, so changing its width is
        // one write whatever the number of rows, and rows drawn later get it too.
        private void SizeToColumn(HTMLElement element, IDetailsListColumn column)
        {
            var width    = column.Width.ToString();
            var grow     = "0";
            var maxWidth = column.MaxWidth is object ? column.MaxWidth.ToString() : null;

            if (column.Width.Unit == Unit.FR)
            {
                width = "10px";
                grow  = column.Width.Size.ToString();
            }
            else if (column.Width.Unit == Unit.Percent)
            {
                width = _columnShares.WidthOf(column.Width.Size);
            }

            var index = _resizable ? _columns.IndexOf(column) : -1;

            if (index >= 0)
            {
                width    = "var(" + ColumnVariable(index, "width") + ", " + width + ")";
                grow     = "var(" + ColumnVariable(index, "grow") + ", " + grow + ")";
                maxWidth = "var(" + ColumnVariable(index, "max") + ", " + (maxWidth ?? "none") + ")";
            }

            element.style.width      = width;
            element.style.flexGrow   = grow;
            element.style.flexShrink = "0";

            if (maxWidth is object) element.style.maxWidth = maxWidth;
        }

        private static string ColumnVariable(int index, string what) => "--tss-detailslist-column-" + index + "-" + what;

        /// <summary>
        /// Returns the component configured with the given empty message.
        /// </summary>
        public DetailsList<TDetailsListItem> WithEmptyMessage(Func<IComponent> emptyListMessageGenerator)
        {
            _emptyListMessageGenerator = emptyListMessageGenerator ?? throw new ArgumentNullException(nameof(emptyListMessageGenerator));

            return this;
        }
        /// <summary>
        /// Returns the component configured with the given paginated items.
        /// </summary>
        public DetailsList<TDetailsListItem> WithPaginatedItems(Func<Task<TDetailsListItem[]>> getNextItemPage)
        {
            _getNextItemPage = getNextItemPage;
            _pageSensor      = null;
            _pagesExhausted  = false;

            if (_listAlreadyCreated)
            {
                RefreshListItems();
            }

            return this;
        }

        /// <summary>
        /// Replaces the list's rows with the given items, keeping the column sort the list currently shows.
        /// An empty (or null) array clears the list.
        /// </summary>
        public DetailsList<TDetailsListItem> WithListItems(params TDetailsListItem[] listItems)
        {
            _componentCache.Clear();
            _selection?.DetachAll();

            _pageSensor     = null;
            _pagesExhausted = false;

            if (listItems is object && listItems.Any())
            {
                _componentCache.AddComponents(listItems);
                ReapplyCurrentSort();
            }

            var selectionChanged = _selection is object && _selection.Prune();

            if (_listAlreadyCreated)
            {
                RefreshListItems();
            }

            // The actions are built again even for the same rows: they were given the items that have been replaced.
            if (selectionChanged)                                   OnSelectionChange();
            else if (_selection is object && _selection.Count > 0) ShowSelection();

            return this;
        }

        /// <summary>
        /// Sorts the items by a column's sorting key before the list is first shown. Call it before rendering: it throws once the
        /// headers exist.
        /// </summary>
        public DetailsList<TDetailsListItem> SortedBy(string columnSortingKey)
        {
            if (string.IsNullOrWhiteSpace(columnSortingKey))
            {
                throw new ArgumentException(nameof(columnSortingKey));
            }

            if (_listAlreadyCreated)
            {
                throw new InvalidOperationException("Can not pre-sort list items after column headers have been created");
            }

            SortListItems(columnSortingKey);

            // The list is sorted on this column already, so the first click on its header reverses it.
            _previousColumnSortingKey = columnSortingKey;

            return this;
        }

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public HTMLElement Render()
        {
            if (!_listAlreadyCreated)
            {
                CreateList();
            }

            return _container;
        }

        private void CreateList()
        {
            _columnShares = new ColumnShares(_columns, HasCheckColumn ? CheckColumnWidth : 0);

            var detailsListHeader = Div(Att("tss-detailslist-header").WithRole("row"));
            _listContainer.appendChild(detailsListHeader);
            _header = detailsListHeader;

            if (_selection is object)
            {
                _listContainer.classList.add("tss-detailslist-selectable");
                if (_selection.IsMultiple) _listContainer.setAttribute("aria-multiselectable", "true");
            }

            if (HasCheckColumn)
            {
                detailsListHeader.appendChild(_selection.AttachSelectAll(CreateCheckCell("tss-detailslist-column-header", "columnheader")));
            }

            foreach (var column in _columns)
            {
                CreateColumnHeader(column, detailsListHeader);
            }

            _listItemsContainer = Div(Att("tss-detailslist-list-items-container").WithRole("rowgroup"));
            _listContainer.appendChild(_listItemsContainer);

            _rowKeys = new RowKeys(_listItemsContainer, "tss-detailslist-list-item-container", () => _selection);

            if (_columns.All(detailsListColumn => detailsListColumn.Width.Unit == Unit.Pixels))
            {
                var totalWidth = _columns.Sum(detailsListColumn => detailsListColumn.Width.Size + 4) + (HasCheckColumn ? CheckColumnWidth : 0);
                _listContainer.style.width = $"min(100%, {(totalWidth + 32).px()})";
                SetRowsWidth((totalWidth).px().ToString());
            }
            else
            {
                _listContainer.style.width = "100%";
                SetRowsWidth(_columnShares.RowsWidth);
            }

            DomObserver.WhenMounted(detailsListHeader, () =>
            {
                var rect = (DOMRect)detailsListHeader.getBoundingClientRect();
                _listItemsContainer.style.minHeight = "calc(100% - " + rect.height + "px)";
            });

            RefreshListItems();

            _listAlreadyCreated = true;
        }

        private void RefreshListItems()
        {
            if (_componentCache.HasComponents)
            {
                _listItemsContainer.RemoveChildElements();
                _listItemsContainer.AppendChildren(_componentCache.GetAllRenderedComponentsFromCache().ToArray());

                if (_getNextItemPage is object && !_pagesExhausted)
                {
                    // A page on its way keeps its sensor, which has fired already; one still waiting watches again.
                    if (_pageSensor is null)       CreatePageSensor();
                    else if (!_pageLoading)        _pageSensor.Reset();

                    _listItemsContainer.appendChild(_pageSensorRow);
                }

                _rowKeys.Refresh();
            }
            else
            {
                _listItemsContainer.RemoveChildElements();

                if (_emptyListMessageGenerator is null) return;

                //We render the message so that it fits the whole area from the _listItemsContainer, if it has a pre-defined height, otherwise, we set a min height of 64 px
                var emptyMessage = _emptyListMessageGenerator().Render();

                DomObserver.WhenMounted(emptyMessage, () =>
                {
                    var rect = (DOMRect)_listItemsContainer.getBoundingClientRect();
                    emptyMessage.style.height = Math.Max(64, rect.height) + "px";
                    emptyMessage.style.width  = "100%";
                });

                // A grid's body holds rows, so the message is one row with one cell rather than a stray child.
                _listItemsContainer.appendChild(Div(Att("tss-detailslist-empty").WithRole("row"), Div(Att().WithRole("gridcell"), emptyMessage)));
            }
        }

        private void CreatePageSensor()
        {
            VisibilitySensor sensor = null;

            sensor = VisibilitySensor(v =>
            {
                Task.Run<Task>(async () =>
                {
                    _pageLoading = true;

                    TDetailsListItem[] nextPageItems;

                    try
                    {
                        nextPageItems = await _getNextItemPage();
                    }
                    finally
                    {
                        if (_pageSensor == sensor) _pageLoading = false;
                    }

                    // The rows were replaced while this page was loading: it belongs to the list that is gone.
                    if (_pageSensor != sensor) return;

                    _pageSensorRow.remove();

                    if (nextPageItems is object && nextPageItems.Any())
                    {
                        _componentCache.AddComponents(nextPageItems);
                        //this works since a node on the DOM can only exist at one place at a time
                        _listItemsContainer.AppendChildren(_componentCache.GetAllRenderedComponentsFromCache().ToArray());

                        v.Reset();
                        _listItemsContainer.appendChild(_pageSensorRow);
                        _rowKeys.Refresh();
                        _selection?.Refresh(); // Select-all is no longer all
                    }
                    else
                    {
                        // Nothing more is coming: without the sensor, a sort does not ask again either
                        _pagesExhausted = true;
                    }
                }).FireAndForget();
            }, message: Spinner("Loading...".t()));

            _pageSensor    = sensor;
            _pageLoading   = false;
            _pageSensorRow = Div(Att("tss-detailslist-loading").WithRole("row"), Div(Att().WithRole("gridcell"), sensor.Render()));
        }

        private static HTMLElement CreateCheckCell(string cssClass, string role)
        {
            var cell = Div(Att(cssClass + " tss-selection-cell").WithRole(role));

            cell.style.width = CheckColumnWidth + "px";

            return cell;
        }

        private void CreateColumnHeader(IDetailsListColumn column, Interface detailsListHeader)
        {
            var columnHeader = Div(Att("tss-detailslist-column-header").WithRole("columnheader"));

            // TODO: Add role of "button" to this element.
            var columnHtmlElement = column.Render();

            SizeToColumn(columnHeader, column);
            _columnHeaders[column] = columnHeader;

            if (column.EnableOnColumnClickEvent || column.EnableColumnSorting)
            {
                columnHeader.classList.add("tss-cursor-pointer");
            }

            if (column.EnableColumnSorting)
            {
                columnHeader.addEventListener("click", () => SortList(column.SortingKey));

                if (!string.IsNullOrWhiteSpace(column.SortingKey))
                {
                    _sortableHeaders[column.SortingKey] = columnHeader;
                    columnHeader.setAttribute("aria-sort", column.SortingKey == _previousColumnSortingKey ? "ascending" : "none");
                }
            }

            if (column.EnableOnColumnClickEvent)
            {
                columnHeader.addEventListener("click", column.OnColumnClick);
            }

            // A header that does something on click is reached with Tab and pressed with Enter or Space, the way
            // a button is; the click it raises runs exactly what the pointer's click does.
            if (column.EnableOnColumnClickEvent || column.EnableColumnSorting)
            {
                columnHeader.tabIndex = 0;
                columnHeader.classList.add("tss-detailslist-column-header-interactive");

                columnHeader.addEventListener("keydown", e =>
                {
                    var ke = e.As<KeyboardEvent>();

                    if (ke.target != columnHeader || (ke.key != "Enter" && ke.key != " ")) return;

                    ke.preventDefault();
                    columnHeader.click();
                });
            }

            columnHeader.appendChild(columnHtmlElement);

            if (column.EnableColumnSorting)
            {
                columnHeader.appendChild(CreateSortingIcon(UIcons.ArrowUp));
            }

            if (_resizable) columnHeader.appendChild(CreateResizeHandle(column, columnHeader));

            detailsListHeader.appendChild(columnHeader);
        }

        private HTMLElement CreateResizeHandle(IDetailsListColumn column, HTMLElement columnHeader)
        {
            var name = columnHeader.textContent?.Trim();

            var handle = Div(Att("tss-detailslist-resize-handle", role: "separator", ariaLabel: string.IsNullOrEmpty(name) ? "Resize column".t() : string.Format("Resize {0}".t(), name)));

            ColumnResizer.Hook(handle,
                getWidth: () => (int)Math.Round(WidthOf(columnHeader)),
                setWidth: width => SetColumnWidth(column, width),
                fit:      () => FitColumn(column),
                onEnd:    width => _columnResized?.Invoke(column, width));

            return handle;
        }

        private static double WidthOf(HTMLElement element) => element.getBoundingClientRect().As<DOMRect>().width;

        private void SetColumnWidth(IDetailsListColumn column, int width)
        {
            // The first change turns every column into the pixels it has now: one that shared the space left would
            // otherwise move away from under the edge being dragged.
            if (!_columnsFrozen)
            {
                _columnsFrozen = true;

                var widths = _columns.Select(c => WidthOf(_columnHeaders[c])).ToArray();

                for (var i = 0; i < widths.Length; i++) WriteColumnWidth(i, widths[i] + "px");
            }

            WriteColumnWidth(_columns.IndexOf(column), width + "px");

            var total = _columns.Sum(c => WidthOf(_columnHeaders[c])) + (HasCheckColumn ? CheckColumnWidth : 0);
            var rows  = "max(100%, " + total + "px)";

            // Columns all given in pixels make a list as wide as they are; any other list fills its container.
            if (_columns.All(c => c.Width.Unit == Unit.Pixels))
            {
                total += _columns.Count * 4;
                rows   = total + "px";
                _listContainer.style.width = $"min(100%, {total + 32}px)";
            }

            SetRowsWidth(rows);
        }

        // The header and the rows are as wide as their columns, past the list's own edge if need be. What holds the rows
        // stays as wide as the list, so that the empty message and the loading spinner are centred in what can be seen.
        private void SetRowsWidth(string width)
        {
            _header.style.width             = width;
            _listItemsContainer.style.width = "min(100%, " + width + ")";
            _listContainer.style.setProperty("--tss-detailslist-rows-width", width);
        }

        private void WriteColumnWidth(int index, string width)
        {
            _listContainer.style.setProperty(ColumnVariable(index, "width"), width);
            _listContainer.style.setProperty(ColumnVariable(index, "grow"),  "0");
            _listContainer.style.setProperty(ColumnVariable(index, "max"),   "none");
        }

        // As wide as the widest thing the column holds in the rows loaded so far, and no wider than the list.
        private void FitColumn(IDetailsListColumn column)
        {
            SetColumnWidth(column, (int)WidthOf(_columnHeaders[column]));

            var index = _columns.IndexOf(column);

            _listContainer.classList.add("tss-detailslist-measuring");
            WriteColumnWidth(index, "max-content");

            var widest   = WidthOf(_columnHeaders[column]);
            var position = index + (HasCheckColumn ? 2 : 1);
            var cells    = _listItemsContainer.querySelectorAll(".tss-detailslist-list-item-container > :nth-child(" + position + ")");

            for (uint i = 0; i < cells.length; i++) widest = Math.Max(widest, WidthOf(cells[i].As<HTMLElement>()));

            _listContainer.classList.remove("tss-detailslist-measuring");

            SetColumnWidth(column, (int)Math.Ceiling(Math.Max(ColumnResizer.Narrowest, Math.Min(widest, _listContainer.clientWidth))));
        }

        private static HTMLElement CreateSortingIcon(UIcons icon) => I(icon, cssClass: "tss-detailslist-column-header-sorting-icon");

        private HTMLElement CreateListItem((int Key, TDetailsListItem DetailsListItem) detailsListItemAndKey)
        {
            var (detailsListItemNumber, detailsListItem) = detailsListItemAndKey;

            var detailsListItemContainer = Div(Att("tss-detailslist-list-item-container").WithRole("row"));
            detailsListItemContainer.tabIndex = -1; //Roving: RowKeys gives one row 0
            var gridCellHtmlElements     = detailsListItem.Render(_columns, CreateGridCell).ToArray();

            var clickable = detailsListItem.EnableOnListItemClickEvent;
            var checkCell = HasCheckColumn ? CreateCheckCell("tss-detailslist-list-item", "gridcell") : null;

            if (checkCell is object) detailsListItemContainer.appendChild(checkCell);

            detailsListItemContainer.AppendChildren(gridCellHtmlElements.Select(c => c.Render()).ToArray());

            if (clickable) detailsListItemContainer.classList.add("tss-cursor-pointer");

            var selectable = _selection?.Attach(detailsListItemContainer, KeyOf(detailsListItem), checkCell, detailsListItemContainer.querySelector("[role='rowheader']").As<HTMLElement>()?.textContent);

            if (clickable || selectable is object)
            {
                // Delegated like the cells' components, so a button in a cell that stops its click does not select the row.
                DelegatedEvents.On(detailsListItemContainer, "click", e =>
                {
                    // A button or a field in a cell is pressed for itself, not to open the row.
                    if (RowKeys.StartedOnControl(e, detailsListItemContainer)) return;

                    if (selectable is object && _selection.OnRowClick(e.As<MouseEvent>(), selectable, clickable)) return;

                    if (clickable) detailsListItem.OnListItemClick(detailsListItemNumber);
                });
            }

            return detailsListItemContainer;
        }

        private void SortList(string columnSortingKey)
        {
            _listItemsContainer.classList.add("tss-fade");

            window.setTimeout(_ =>
            {
                if (_previousColumnSortingKey.Equals(columnSortingKey))
                {
                    _componentCache.ReverseComponentOrder();
                    _currentSortingIcon = _currentSortingIcon == UIcons.ArrowUp ? UIcons.ArrowDown : UIcons.ArrowUp;
                }
                else
                {
                    SortListItems(columnSortingKey);
                    _currentSortingIcon = UIcons.ArrowUp;
                }

                RefreshListItems();

                _listItemsContainer.classList.remove("tss-fade");
                _previousColumnSortingKey = columnSortingKey;

                UpdateSortedHeader(columnSortingKey);
            }, 0100);

            /* The above magic number is the length of the fade out transition added to the _detailsListItemContainer
             * minus a completely arbitrary amount. Can we access this programmatically? Loop over the item opacity?
             * Could possibly do with adding a fade in transition as well to make the appearance of the newly ordered
             * list items smoother. - MB 16/02/2020 */
        }

        private void UpdateSortedHeader(string columnSortingKey)
        {
            foreach (var header in _sortableHeaders)
            {
                var isSorted  = header.Key == columnSortingKey;
                var direction = isSorted ? (_currentSortingIcon == UIcons.ArrowUp ? "ascending" : "descending") : "none";
                header.Value.setAttribute("aria-sort", direction);

                header.Value.querySelector(".tss-detailslist-column-header-sorting-icon")?.As<HTMLElement>().remove();
                header.Value.appendChild(CreateSortingIcon(isSorted ? _currentSortingIcon : UIcons.ArrowUp));
            }
        }

        private void SortListItems(string columnSortingKey) => _componentCache.SortComponents((detailsListItem, detailsListItemOther) => detailsListItem.CompareTo(detailsListItemOther, columnSortingKey));

        private void ReapplyCurrentSort()
        {
            if (!string.IsNullOrWhiteSpace(_previousColumnSortingKey))
            {
                SortListItems(_previousColumnSortingKey);

                if (_currentSortingIcon == UIcons.ArrowDown) _componentCache.ReverseComponentOrder();
            }
        }
    }
}
