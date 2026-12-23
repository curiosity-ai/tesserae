using System;
using System.Collections.Generic;
using System.Linq;
using Transpose;
using Transpose.Core;
using static Transpose.Core.dom;
using static Tesserae.UI;
using static TNT.T;

namespace Tesserae
{
    /// <summary>
    /// A kanban-style board with named columns and draggable cards. Where the board is narrow (a phone, a side panel) it
    /// switches to a compact layout on its own: one column per screen, snapping as the board is swiped, under a strip of
    /// tabs naming each column with its count.
    /// </summary>
    [Transpose.Name("tss.TaskBoard")]
    public class TaskBoard : IComponent, IHasMarginPadding
    {
        /// <summary>
        /// The width below which a board shows one column at a time, unless <see cref="CompactBelow"/> says otherwise.
        /// </summary>
        public const int DEFAULT_COMPACT_WIDTH = 640;

        // How long a finger has to rest on a card (or a column) before it is picked up. Shorter and a swipe that starts
        // slowly becomes a drag; a finger that moves further than the threshold first is scrolling instead.
        internal const int TOUCH_DRAG_DELAY     = 350;
        internal const int TOUCH_DRAG_THRESHOLD = 6;

        private readonly HTMLElement _container;
        private readonly HTMLElement _tabs;
        private readonly HTMLElement _scroller;
        private readonly Stack _stack;
        private readonly List<TaskBoardColumn> _columns = new List<TaskBoardColumn>();
        private bool _isRowMode = false;
        private readonly Sortable _sortable;
        private readonly TaskBoardKeyboard _keyboard;
        private bool _isReadOnly = false;
        private bool _reorderColumns = true;
        private bool _stretchColumns = false;
        private int _compactBelow = DEFAULT_COMPACT_WIDTH;
        private bool _isCompact;
        private int _activeColumn;
        private bool _scrollQueued;
        private Action<SortableEvent> _onColumnDrop;
        private Action<SortableEvent> _onColumnUpdate;
        private Action<bool> _onCompactChanged;

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public TaskBoard()
        {
            _stack = Stack().Horizontal().Width(100.percent()).Height(100.percent());
            _stack.Class("tss-taskboard");

            _tabs = Div(Att("tss-taskboard-tabs", role: "tablist"));

            _scroller = Div(Att("tss-taskboard-scroller", styles: s =>
            {
                s.position  = "relative";
                s.width     = "100%";
                s.flex      = "1 1 auto";
                s.minHeight = "0";
                s.display   = "flex";
                s.overflowX = "auto";
                s.overflowY = "hidden";
            }), _stack.Render());

            _container = Div(Att("tss-taskboard-container", styles: s =>
            {
                s.width         = "100%";
                s.height        = "100%";
                s.display       = "flex";
                s.flexDirection = "column";
                s.overflow      = "hidden";
            }), _tabs, _scroller);

            _sortable = new Sortable(_stack.Render(), new SortableOptions()
            {
                animation           = 150,
                ghostClass          = "tss-taskboard-column-ghost",
                filter              = ".tss-sortable-disable",
                direction           = "horizontal",
                delay               = TOUCH_DRAG_DELAY,
                delayOnTouchOnly    = true,
                touchStartThreshold = TOUCH_DRAG_THRESHOLD,
                onEnd = (e) =>
                {
                    _onColumnDrop?.Invoke(e);
                },
                onUpdate = (e) =>
                {
                    SyncColumnsWithElements();
                    _onColumnUpdate?.Invoke(e);
                }
            });

            _keyboard = new TaskBoardKeyboard(this, _scroller);

            ScrollTabStop.Watch(_scroller);
            _scroller.addEventListener("scroll", _ => QueueActiveColumnUpdate());

            // A tab list is one stop in the tab order; the arrows move between its tabs
            _tabs.addEventListener("keydown", e =>
            {
                var key  = ((KeyboardEvent)e).key;
                var step = key == "ArrowRight" ? 1 : key == "ArrowLeft" ? -1 : 0;

                if (step == 0 || _columns.Count == 0) return;

                e.preventDefault();

                var next = Math.Max(0, Math.Min(_columns.Count - 1, _activeColumn + step));
                ShowColumn(_columns[next]);
                ((HTMLElement)_tabs.children[(uint)next]).focus();
            });

            // The board decides its layout from its own width, not the window's: a board in a side panel on a desktop is
            // as narrow as one on a phone, and needs no setting to be told so.
            var resizeObserver = new ResizeObserver((entries, obs) => UpdateCompact());
            DomObserver.WhenMounted(_container, () =>
            {
                resizeObserver.observe(_container);
                UpdateCompact();
                DomObserver.WhenRemoved(_container, () => resizeObserver.unobserve(_container));
            });
        }

        /// <summary>
        /// Gets or sets the CSS margin of the component.
        /// </summary>
        public string Margin { get => _stack.Margin; set => _stack.Margin = value; }
        /// <summary>
        /// Gets or sets the CSS padding of the component.
        /// </summary>
        public string Padding { get => _stack.Padding; set => _stack.Padding = value; }

        /// <summary>
        /// Whether the board is showing one column at a time (see <see cref="CompactBelow"/>).
        /// </summary>
        public bool IsCompact => _isCompact;

        /// <summary>
        /// The columns, in the order they are shown.
        /// </summary>
        public IReadOnlyList<TaskBoardColumn> GetColumns() => _columns.ToArray();

        /// <summary>
        /// Adds the given column to the component.
        /// </summary>
        public TaskBoard AddColumn(TaskBoardColumn column)
        {
            _columns.Add(column);
            _stack.Add(column);
            column.Board = this;
            column.IsReadOnly = _isReadOnly;
            column.Layout(_isRowMode, _stretchColumns, _isCompact);
            RenderTabs();
            return this;
        }

        /// <summary>
        /// Defines the columns of the grid (track sizes).
        /// </summary>
        public TaskBoard Columns(params TaskBoardColumn[] columns)
        {
            _stack.Clear();
            _columns.Clear();
            foreach (var col in columns)
            {
                AddColumn(col);
            }
            RenderTabs();
            return this;
        }

        /// <summary>
        /// Stops cards and columns being moved, and drops a move in progress. Pass false to allow it again.
        /// </summary>
        public TaskBoard ReadOnly(bool isReadOnly = true)
        {
            if (isReadOnly) _keyboard.Cancel();

            _isReadOnly = isReadOnly;
            UpdateColumnSortable();
            foreach (var col in _columns)
            {
                col.IsReadOnly = isReadOnly;
            }
            return this;
        }

        /// <summary>
        /// Whether the columns themselves can be dragged into another order (on by default). Turn it off for a board whose
        /// columns are a fixed workflow; the cards still move between them.
        /// </summary>
        public TaskBoard ReorderColumns(bool reorderColumns = true)
        {
            _reorderColumns = reorderColumns;
            UpdateColumnSortable();
            return this;
        }

        /// <summary>
        /// Makes the columns share the board's width instead of each being 300px wide, down to 220px each before the board
        /// scrolls - so a board with a handful of columns shows all of them. Has no effect in <see cref="RowMode"/>.
        /// </summary>
        public TaskBoard StretchColumns(bool stretchColumns = true)
        {
            _stretchColumns = stretchColumns;
            LayoutColumns();
            return this;
        }

        /// <summary>
        /// The board's width, in pixels, below which it shows one column at a time: each column as wide as the board,
        /// snapping into place as the board is swiped, with a strip of tabs above naming the columns and their counts
        /// (tapping one goes to it). <see cref="DEFAULT_COMPACT_WIDTH"/> unless set; 0 never switches. Columns cannot be
        /// reordered while compact. Has no effect in <see cref="RowMode"/>.
        /// </summary>
        public TaskBoard CompactBelow(int widthInPixels)
        {
            _compactBelow = widthInPixels;
            UpdateCompact();
            return this;
        }

        /// <summary>
        /// Registers a callback invoked when the board switches into the compact layout (true) or out of it (false).
        /// </summary>
        public TaskBoard OnCompactChanged(Action<bool> onCompactChanged)
        {
            _onCompactChanged = onCompactChanged;
            return this;
        }

        /// <summary>
        /// Brings the given column into view: scrolls to it, and in the compact layout makes it the column on screen.
        /// </summary>
        public TaskBoard ShowColumn(TaskBoardColumn column, bool smooth = true)
        {
            var index = _columns.IndexOf(column);

            if (index < 0) return this;

            var element = column.Render();

            // The scroller is the columns' offset parent (position: relative), so offsetLeft is in its scroll coordinates
            var left = _isRowMode ? 0 : element.offsetLeft - ColumnMargin(element);
            var top  = _isRowMode ? element.offsetTop : 0;

            Script.Write("{0}.scrollTo({ left: {1}, top: {2}, behavior: {3} })", _scroller, left, top, smooth ? "smooth" : "auto");

            SetActiveColumn(index);
            return this;
        }

        /// <summary>
        /// Runs the callback when a column drag ends, even if the column is back where it was. It replaces an earlier one.
        /// </summary>
        public TaskBoard OnColumnDrop(Action<SortableEvent> onColumnDrop)
        {
            _onColumnDrop = onColumnDrop;
            return this;
        }

        /// <summary>
        /// Runs the callback when a drag has changed the order of the columns. It replaces an earlier one.
        /// </summary>
        public TaskBoard OnColumnUpdate(Action<SortableEvent> onColumnUpdate)
        {
            _onColumnUpdate = onColumnUpdate;
            return this;
        }

        /// <summary>
        /// Stacks the columns one under the other and scrolls the board up and down, instead of placing them side by side.
        /// </summary>
        public TaskBoard RowMode(bool isRowMode = true)
        {
            _isRowMode = isRowMode;
            if (isRowMode)
            {
                _stack.Vertical();
                _stack.NoWrap();
                _stack.Class("tss-taskboard-row-mode");
                _scroller.style.overflowX = "hidden";
                _scroller.style.overflowY = "auto";
            }
            else
            {
                _stack.Horizontal();
                _stack.NoWrap();
                _stack.RemoveClass("tss-taskboard-row-mode");
                _scroller.style.overflowX = "auto";
                _scroller.style.overflowY = "hidden";
            }

            UpdateCompact();
            LayoutColumns();
            return this;
        }

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public HTMLElement Render() => _container;

        internal bool IsRowMode => _isRowMode;

        internal void ShowColumnIfCompact(TaskBoardColumn column)
        {
            if (_isCompact) ShowColumn(column);
        }

        internal void ColumnCardsChanged(TaskBoardColumn column)
        {
            column.UpdateCount();

            var index = _columns.IndexOf(column);

            if (index < 0 || index >= _tabs.childElementCount) return;

            var tab = (HTMLElement)_tabs.children[(uint)index];
            UpdateTab(tab, column);
        }

        // A card being carried to another column: the snapping would drag the board back to the column it came from
        // while Sortable scrolls it towards the edge the card is held against.
        internal void CardDragStateChanged(bool isDragging) => _container.UpdateClassIf(isDragging, "tss-taskboard-dragging");

        private void LayoutColumns()
        {
            foreach (var col in _columns)
            {
                col.Layout(_isRowMode, _stretchColumns, _isCompact);
            }
        }

        private void UpdateColumnSortable()
        {
            _sortable.Disabled = _isReadOnly || !_reorderColumns || _isCompact;
        }

        private void UpdateCompact()
        {
            var width   = _container.getBoundingClientRect().As<DOMRect>().width;
            var compact = !_isRowMode && _compactBelow > 0 && width > 0 && width < _compactBelow;

            if (compact == _isCompact) return;

            var showing = _activeColumn >= 0 && _activeColumn < _columns.Count ? _columns[_activeColumn] : null;

            _isCompact = compact;
            _container.UpdateClassIf(compact, "tss-taskboard-compact");
            _tabs.setAttribute("aria-hidden", compact ? "false" : "true");

            UpdateColumnSortable();
            LayoutColumns();

            if (compact && showing is object) ShowColumn(showing, smooth: false);

            _onCompactChanged?.Invoke(compact);
        }

        private void RenderTabs()
        {
            ClearChildren(_tabs);

            foreach (var column in _columns)
            {
                var col   = column;
                var title = Span(Att("tss-taskboard-tab-title", text: col.Title));
                var count = Span(Att("tss-taskboard-tab-count"));
                var tab   = Button(Att("tss-taskboard-tab", role: "tab"), title, count);

                tab.addEventListener("click", _ => ShowColumn(col));

                UpdateTab(tab, col);
                _tabs.appendChild(tab);
            }

            if (_activeColumn >= _columns.Count) _activeColumn = Math.Max(0, _columns.Count - 1);

            SetActiveColumn(_activeColumn, force: true);
        }

        private static void UpdateTab(HTMLElement tab, TaskBoardColumn column)
        {
            var badge = (HTMLElement)tab.querySelector(".tss-taskboard-tab-count");

            badge.textContent = column.CountText;
            badge.UpdateClassIf(column.IsOverLimit, "tss-taskboard-count-over");
        }

        private void QueueActiveColumnUpdate()
        {
            if (_scrollQueued || !_isCompact) return;

            _scrollQueued = true;

            window.requestAnimationFrame(_ =>
            {
                _scrollQueued = false;
                UpdateActiveColumnFromScroll();
            });
        }

        // The column on screen is the one whose left edge is nearest the scroll position: the board snaps, so once a
        // swipe settles that is the column filling it, and during one it is the column most of the screen shows.
        private void UpdateActiveColumnFromScroll()
        {
            var scrollLeft = _scroller.scrollLeft;
            var best       = -1;
            var bestDelta  = double.MaxValue;

            for (var i = 0; i < _columns.Count; i++)
            {
                var element = _columns[i].Render();
                var delta   = Math.Abs(element.offsetLeft - ColumnMargin(element) - scrollLeft);

                if (delta < bestDelta)
                {
                    bestDelta = delta;
                    best      = i;
                }
            }

            if (best >= 0) SetActiveColumn(best);
        }

        private void SetActiveColumn(int index, bool force = false)
        {
            if (index == _activeColumn && !force) return;

            _activeColumn = index;

            for (var i = 0; i < _tabs.childElementCount; i++)
            {
                var tab    = (HTMLElement)_tabs.children[(uint)i];
                var active = i == index;

                tab.UpdateClassIf(active, "tss-taskboard-tab-active");
                tab.setAttribute("aria-selected", active ? "true" : "false");
                tab.tabIndex = active ? 0 : -1;

                if (active && _isCompact) Script.Write("{0}.scrollIntoView({ block: 'nearest', inline: 'nearest' })", tab);
            }
        }

        private static double ColumnMargin(HTMLElement element)
        {
            var margin = Script.Write<double>("parseFloat(getComputedStyle({0}).marginLeft) || 0", element);
            return margin;
        }

        // A column dragged into another place moved its element; the list follows the page.
        private void SyncColumnsWithElements()
        {
            var ordered = new List<TaskBoardColumn>();

            foreach (var child in _stack.Render().children)
            {
                var column = _columns.FirstOrDefault(c => c.Render() == child);

                if (column is object) ordered.Add(column);
            }

            _columns.Clear();
            _columns.AddRange(ordered);
            RenderTabs();
        }
    }

    /// <summary>
    /// A column of a <see cref="TaskBoard"/>: a titled list of <see cref="TaskBoardCard"/>s.
    /// </summary>
    [Transpose.Name("tss.TaskBoardColumn")]
    public class TaskBoardColumn : IComponent
    {
        private readonly HTMLElement _container;
        private readonly Stack _headerStack;
        private readonly Stack _cardsContainer;
        private readonly List<TaskBoardCard> _cards = new List<TaskBoardCard>();
        private readonly TextBlock _titleText;
        private readonly Stack _headerCommands;
        private readonly HTMLElement _count;
        private int? _limit;
        private readonly string _title;
        private string _groupName;
        private bool _acceptsDrops = true;
        private TaskBoardCard _tabStop;
        private readonly Sortable _sortable;
        private bool _isReadOnly = false;
        private Action<SortableEvent> _onCardDrop;
        private Action<SortableEvent> _onCardAdd;
        private Action<SortableEvent> _onCardRemove;
        private Action<SortableEvent> _onCardUpdate;

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public TaskBoardColumn(string title, string sortableGroup = "taskboard")
        {
            _title     = title;
            _groupName = sortableGroup;
            _titleText = TextBlock(title).SemiBold().Class("tss-taskboard-column-title");

            _headerStack = Stack().Horizontal().Class("tss-taskboard-column-header").AlignItemsCenter().JustifyContent(ItemJustify.Between).Padding("8px");
            _headerCommands = Stack().Horizontal().Class("tss-taskboard-column-commands").AlignItemsCenter().Gap(4.px());
            _count = Span(Att("tss-taskboard-column-count"));

            // The title stays the header's own first child: themes and applications style it as that
            _headerStack.Add(_titleText);
            _headerStack.Add(Raw(_count));
            _headerStack.Add(_headerCommands);

            _cardsContainer = Stack().Vertical().Padding("4px").Class("tss-taskboard-cards-container");
            _cardsContainer.Style(s =>
            {
                s.overflowY = "auto";
                s.flexGrow = "1";
                s.minHeight = "50px";
            });

            _container = Div(Att("tss-taskboard-column", styles: s =>
            {
                s.display = "flex";
                s.flexDirection = "column";
                s.background = "var(--tss-secondary-background-color)";
                s.borderRadius = "var(--tss-border-radius-sm)";
                s.margin = "8px";
                s.width = "300px";
                s.height = "calc(100% - 16px)";
                s.maxHeight = "100%";
                s.flexShrink = "0";
            }), _headerStack.Render(), _cardsContainer.Render());

            UpdateCount();

            ScrollTabStop.Watch(_cardsContainer.Render());

            _sortable = new Sortable(_cardsContainer.Render(), new SortableOptions()
            {
                animation = 150,
                group = _groupName,
                ghostClass = "tss-taskboard-card-ghost",
                //A locked card stays where it is; preventOnFilter is off so a click on it still reaches its own handlers.
                filter = "." + TaskBoardCard.LockedClass,
                preventOnFilter = false,
                //On a touch screen a card is picked up by resting a finger on it, so a swipe across the cards scrolls
                delay = TaskBoard.TOUCH_DRAG_DELAY,
                delayOnTouchOnly = true,
                touchStartThreshold = TaskBoard.TOUCH_DRAG_THRESHOLD,
                onStart = (e) =>
                {
                    Board?.CardDragStateChanged(true);
                },
                onEnd = (e) =>
                {
                    Board?.CardDragStateChanged(false);
                    _onCardDrop?.Invoke(e);
                },
                onAdd = (e) =>
                {
                    SyncCardsWithElements();
                    _onCardAdd?.Invoke(e);
                },
                onRemove = (e) =>
                {
                    SyncCardsWithElements();
                    _onCardRemove?.Invoke(e);
                },
                onUpdate = (e) =>
                {
                    SyncCardsWithElements();
                    _onCardUpdate?.Invoke(e);
                }
            });
        }

        internal TaskBoard Board { get; set; }

        internal int IndexOf(TaskBoardCard card) => _cards.IndexOf(card);

        /// <summary>Whether a card carried from <paramref name="from"/> may be put down here, as Sortable would decide it.</summary>
        internal bool Accepts(TaskBoardColumn from) => _acceptsDrops && !_isReadOnly && _groupName == from._groupName;

        /// <summary>Makes a card the one Tab reaches in this column. The arrows move from it to the others.</summary>
        internal void SetTabStop(TaskBoardCard card)
        {
            if (_tabStop is object && _tabStop != card && _tabStop.Column == this) _tabStop.SetTabIndex(-1);

            _tabStop = card;
            card.SetTabIndex(0);
        }

        // Called whenever a card came or left, with that card if it is still here. A read-only column has nothing to pick up, so
        // its cards are not stops: what is inside them still is.
        private void UpdateTabStops(TaskBoardCard changed = null)
        {
            if (Board is null || _isReadOnly)
            {
                changed?.SetTabIndex(null);
                return;
            }

            if (changed is object && changed != _tabStop) changed.SetTabIndex(-1);

            if (_cards.Count == 0) _tabStop = null;
            else if (_tabStop is null || _tabStop.Column != this) SetTabStop(_cards[0]);
        }

        internal void ResetTabStops()
        {
            _tabStop = null;

            foreach (var card in _cards) card.SetTabIndex(Board is null || _isReadOnly ? (int?)null : -1);

            UpdateTabStops();
        }

        /// <summary>Raises what Sortable raises for a card that was dragged: the callbacks an application saves the move from.</summary>
        internal static void RaiseMoved(TaskBoardCard card, TaskBoardColumn from, int oldIndex, int newIndex)
        {
            var to = card.Column;
            var e  = new SortableEvent
            {
                item              = card.Render(),
                from              = from._cardsContainer.Render(),
                to                = to._cardsContainer.Render(),
                oldIndex          = oldIndex,
                newIndex          = newIndex,
                oldDraggableIndex = oldIndex,
                newDraggableIndex = newIndex,
                pullMode          = to == from ? null : (object)true
            };

            if (to == from)
            {
                to._onCardUpdate?.Invoke(e);
            }
            else
            {
                to._onCardAdd?.Invoke(e);
                from._onCardRemove?.Invoke(e);
            }

            from._onCardDrop?.Invoke(e);
        }

        /// <summary>
        /// The column's title.
        /// </summary>
        public string Title => _title;

        /// <summary>
        /// How many cards the column holds.
        /// </summary>
        public int CardCount => _cards.Count;

        /// <summary>
        /// The most cards the column should hold, or null for no limit.
        /// </summary>
        public int? CardLimit => _limit;

        /// <summary>
        /// Whether the column holds more cards than its <see cref="Limit"/>.
        /// </summary>
        public bool IsOverLimit => _limit.HasValue && _cards.Count > _limit.Value;

        /// <summary>
        /// Sets how many cards the column should hold at most - a work-in-progress limit. The header then reads "3 / 5", and
        /// is marked once there are more. The limit does not refuse a card: that is for <see cref="AcceptDrops"/>. Zero or
        /// less removes it.
        /// </summary>
        public TaskBoardColumn Limit(int maxCards)
        {
            _limit = maxCards > 0 ? maxCards : (int?)null;

            CardsChanged();
            return this;
        }

        /// <summary>
        /// Shows or hides the number of cards beside the column's title. Shown by default; turn it off for a column that
        /// already writes a count of its own in <see cref="HeaderCommands"/>.
        /// </summary>
        public TaskBoardColumn ShowCount(bool show = true)
        {
            _count.style.display = show ? "" : "none";
            return this;
        }

        private void CardsChanged()
        {
            if (Board is object) Board.ColumnCardsChanged(this);
            else UpdateCount();
        }

        internal string CountText => _limit.HasValue ? $"{_cards.Count} / {_limit.Value}" : _cards.Count.ToString();

        internal void UpdateCount()
        {
            var over = IsOverLimit;

            _count.textContent = CountText;
            _count.UpdateClassIf(over, "tss-taskboard-count-over");
            _count.title = over ? "Over the limit".t() : "";
            _container.UpdateClassIf(over, "tss-taskboard-column-over-limit");
        }

        /// <summary>
        /// The column's cards, in the order they are shown - including where a drag left them.
        /// </summary>
        public IReadOnlyList<TaskBoardCard> GetCards() => _cards.ToArray();

        /// <summary>
        /// Returns a value indicating whether the component is read only.
        /// </summary>
        public bool IsReadOnly
        {
            get => _isReadOnly;
            internal set
            {
                _isReadOnly = value;
                _sortable.Disabled = value;

                //The cards' grab cursor is a stylesheet rule keyed off this class (tss.taskboard.css), so a
                //column whose cards can't be dragged doesn't offer a hand for it.
                _container.UpdateClassIf(value, "tss-taskboard-column-readonly");
                ResetTabStops();
            }
        }

        /// <summary>
        /// Whether a card dragged from another column of the same group may be dropped here. A column that refuses drops
        /// still lets its own cards be reordered and dragged out, unless they are <see cref="TaskBoardCard.Locked"/>.
        /// </summary>
        public TaskBoardColumn AcceptDrops(bool acceptDrops = true)
        {
            _acceptsDrops = acceptDrops;
            _sortable.SetGroup(_groupName, pull: true, put: acceptDrops);
            _container.UpdateClassIf(!acceptDrops, "tss-taskboard-column-no-drops");
            return this;
        }

        /// <summary>
        /// Places components on the right of the column's header, beside its title - a count, a badge, an add button.
        /// Replaces whatever was there.
        /// </summary>
        public TaskBoardColumn HeaderCommands(params IComponent[] commands)
        {
            _headerCommands.Clear();

            foreach (var command in commands)
            {
                _headerCommands.Add(command);
            }

            return this;
        }

        /// <summary>
        /// Runs the callback when the drag of a card from this column ends, wherever it lands. It replaces an earlier one.
        /// </summary>
        public TaskBoardColumn OnCardDrop(Action<SortableEvent> onCardDrop)
        {
            _onCardDrop = onCardDrop;
            return this;
        }

        /// <summary>
        /// Runs the callback when a card arrives from another column. It replaces an earlier one.
        /// </summary>
        public TaskBoardColumn OnCardAdd(Action<SortableEvent> onCardAdd)
        {
            _onCardAdd = onCardAdd;
            return this;
        }

        /// <summary>
        /// Runs the callback when a card leaves for another column. It replaces an earlier one.
        /// </summary>
        public TaskBoardColumn OnCardRemove(Action<SortableEvent> onCardRemove)
        {
            _onCardRemove = onCardRemove;
            return this;
        }

        /// <summary>
        /// Runs the callback when a card has changed place within this column. It replaces an earlier one.
        /// </summary>
        public TaskBoardColumn OnCardUpdate(Action<SortableEvent> onCardUpdate)
        {
            _onCardUpdate = onCardUpdate;
            return this;
        }

        /// <summary>
        /// Replaces the column's cards. A card that stays keeps its element where it can; to add, remove or move a single
        /// card use <see cref="AddCard"/>, <see cref="InsertCard"/>, <see cref="RemoveCard"/> or <see cref="MoveCard"/>.
        /// </summary>
        public TaskBoardColumn Cards(params TaskBoardCard[] cards)
        {
            foreach (var card in _cards.ToArray())
            {
                if (Array.IndexOf(cards, card) < 0) Detach(card);
            }

            for (var i = 0; i < cards.Length; i++)
            {
                Place(cards[i], i, notify: false);
            }

            CardsChanged();
            return this;
        }

        /// <summary>
        /// Adds the given card at the end of the column. A card that is in another column is moved out of it.
        /// </summary>
        public TaskBoardColumn AddCard(TaskBoardCard card)
        {
            return InsertCard(ReferenceEquals(card.Column, this) ? _cards.Count - 1 : _cards.Count, card);
        }

        /// <summary>
        /// Inserts the given card at <paramref name="index"/> (clamped to the column), without touching the other cards'
        /// elements. A card that is in another column is moved out of it; one already in this column is moved.
        /// </summary>
        public TaskBoardColumn InsertCard(int index, TaskBoardCard card)
        {
            Place(card, index, notify: true);
            return this;
        }

        /// <summary>
        /// Moves a card of this column to <paramref name="newIndex"/> - its index once moved, clamped to the column. Only
        /// the card's own element moves. A card from another column is taken out of it, as <see cref="InsertCard"/> does.
        /// </summary>
        public TaskBoardColumn MoveCard(TaskBoardCard card, int newIndex)
        {
            Place(card, newIndex, notify: true);
            return this;
        }

        /// <summary>
        /// Removes the given card from the column, leaving the other cards as they are. Does nothing for a card that is
        /// not in it.
        /// </summary>
        public TaskBoardColumn RemoveCard(TaskBoardCard card)
        {
            if (!_cards.Contains(card)) return this;

            Detach(card);
            CardsChanged();
            return this;
        }

        private void Place(TaskBoardCard card, int index, bool notify)
        {
            var from = card.Column;

            if (from is object && !ReferenceEquals(from, this)) from.RemoveCard(card);

            _cards.Remove(card);

            index = Math.Max(0, Math.Min(index, _cards.Count));
            _cards.Insert(index, card);
            card.Column = this;

            var element   = Stack.GetItem(card, true);
            var container = _cardsContainer.Render();
            var next      = index + 1 < _cards.Count ? _cards[index + 1].Render() : null;

            //insertBefore moves an element that is already in the container, so only this card's element is touched
            if (element.parentElement != container || element.nextElementSibling != next)
            {
                if (next is object) container.insertBefore(element, next);
                else container.appendChild(element);
            }

            UpdateTabStops(card);

            if (notify) CardsChanged();
        }

        private void Detach(TaskBoardCard card)
        {
            _cards.Remove(card);

            if (ReferenceEquals(card.Column, this)) card.Column = null;

            var element = card.Render();

            if (element.parentElement == _cardsContainer.Render()) _cardsContainer.Render().removeChild(element);

            UpdateTabStops();
        }

        // A drag moved card elements between and within columns; the lists follow the page.
        private void SyncCardsWithElements()
        {
            _cards.Clear();

            foreach (var child in _cardsContainer.Render().children)
            {
                var card = TaskBoardCard.Of(child);

                if (card is object)
                {
                    _cards.Add(card);
                    card.Column = this;
                }
            }

            ResetTabStops();
            CardsChanged();
        }

        internal void Layout(bool isRowMode, bool stretch, bool compact)
        {
            _container.UpdateClassIf(compact && !isRowMode, "tss-taskboard-column-compact");

            if (isRowMode)
            {
                _container.style.width = "100%";
                _container.style.minWidth = "";
                _container.style.flex = "";
                _container.style.height = "auto";
                _container.style.maxHeight = "none";
                _container.style.flexShrink = "0";

                _cardsContainer.Horizontal();
                _cardsContainer.Wrap();
                _cardsContainer.Class("tss-taskboard-cards-container-row-mode");
            }
            else
            {
                //Compact: the column is the board's width (its margins aside), and the board snaps from one to the next
                _container.style.width = compact ? "calc(100% - 16px)" : stretch ? "auto" : "300px";
                _container.style.minWidth = compact ? "calc(100% - 16px)" : stretch ? "220px" : "";
                _container.style.flex = compact ? "0 0 auto" : stretch ? "1 1 0" : "";
                _container.style.height = "calc(100% - 16px)";
                _container.style.maxHeight = "100%";
                _container.style.flexShrink = "0";

                _cardsContainer.Vertical();
                _cardsContainer.NoWrap();
                _cardsContainer.RemoveClass("tss-taskboard-cards-container-row-mode");
            }
        }

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public HTMLElement Render() => _container;
    }

    [Transpose.Name("tss.TaskBoardCard")]
    public class TaskBoardCard : IComponent
    {
        internal const string LockedClass = "tss-taskboard-card-locked";

        private const string CARD_PROPERTY = "tssTaskBoardCard";
        private const int    MAX_NAME      = 80;

        private readonly HTMLElement _container;
        private readonly Stack _layout;
        private HTMLElement _header;
        private HTMLElement _footer;
        private string _textLabel; // the aria-label this class gave the card, from its text

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public TaskBoardCard(IComponent content)
        {
            _layout = Stack().Vertical().Class("tss-taskboard-card-content").Gap(8.px());
            _layout.Add(content);

            _container = Div(Att("tss-taskboard-card", styles: s =>
            {
                s.background = "var(--tss-default-background-color)";
                s.borderRadius = "var(--tss-border-radius-md)";
                s.boxShadow = "0 1px 3px rgba(0,0,0,0.12), 0 1px 2px rgba(0,0,0,0.24)";
                s.padding = "12px";
                s.margin = "4px";
                s.display = "flex";
                s.flexDirection = "column";
            }), _layout.Render());

            //A drag moves elements, not cards: this is how a column finds the card an element it was handed belongs to
            _container[CARD_PROPERTY] = this;
        }

        internal TaskBoardColumn Column { get; set; }

        /// <summary>What the card is called when it is focused or moved: the label the application gave it, or the text on it.</summary>
        internal string Name => HasOwnLabel ? _container.getAttribute("aria-label") : Shorten(_layout.Render().innerText).TrimEnd('.');

        private bool HasOwnLabel => _container.hasAttribute("aria-label") && _container.getAttribute("aria-label") != _textLabel;

        /// <summary>Names the card after what it shows now, unless the application named it.</summary>
        internal void UpdateName() => SetTextLabel(_layout.Render().innerText);

        private void SetTextLabel(string text)
        {
            if (HasOwnLabel) return;

            _textLabel = Shorten(text);
            _container.setAttribute("aria-label", _textLabel);
        }

        private static string Shorten(string text)
        {
            text = (text ?? "").Trim();

            return text.Length > MAX_NAME ? text.Substring(0, MAX_NAME).Trim() + "\u2026" : text;
        }

        internal void SetTabIndex(int? tabIndex)
        {
            if (tabIndex.HasValue)
            {
                if (!_container.hasAttribute("role")) _container.setAttribute("role", "group");

                _container.setAttribute("aria-roledescription", "card".t());
                _container.setAttribute("aria-keyshortcuts", "Space");
                _container.tabIndex = tabIndex.Value;

                // textContent needs no layout, and there may be hundreds of cards; the focus reads the text as it is drawn.
                if (!_container.hasAttribute("aria-label")) SetTextLabel(_layout.Render().textContent);
            }
            else
            {
                _container.removeAttribute("tabindex");
                _container.removeAttribute("aria-roledescription");
                _container.removeAttribute("aria-keyshortcuts");
            }
        }

        internal static TaskBoardCard Of(Element element)
        {
            return element.HasOwnProperty(CARD_PROPERTY) ? element[CARD_PROPERTY].As<TaskBoardCard>() : null;
        }

        /// <summary>
        /// Keeps the card where it is: it cannot be dragged to another place or column, while its own content stays
        /// clickable. The other cards of its column can still be dragged around it.
        /// </summary>
        public TaskBoardCard Locked(bool isLocked = true)
        {
            _container.UpdateClassIf(isLocked, LockedClass);
            return this;
        }

        /// <summary>
        /// Returns whether the card is <see cref="Locked"/>.
        /// </summary>
        public bool IsLocked => _container.classList.contains(LockedClass);

        /// <summary>
        /// Shows a component above the card's content, replacing any earlier header.
        /// </summary>
        public TaskBoardCard Header(IComponent headerContent)
        {
            if (_header != null)
            {
                _container.removeChild(_header);
            }

            _header = Div(Att("tss-taskboard-card-header", styles: s =>
            {
                s.marginBottom = "8px";
                s.display = "flex";
                s.alignItems = "center";
                s.justifyContent = "space-between";
            }), headerContent.Render());

            _container.insertBefore(_header, _layout.Render());
            return this;
        }

        /// <summary>
        /// Shows a component below the card's content, under a thin line, replacing any earlier footer.
        /// </summary>
        public TaskBoardCard Footer(IComponent footerContent)
        {
            if (_footer != null)
            {
                _container.removeChild(_footer);
            }

            _footer = Div(Att("tss-taskboard-card-footer", styles: s =>
            {
                s.marginTop = "12px";
                s.paddingTop = "8px";
                s.borderTop = "1px solid var(--tss-default-border-color)";
                s.display = "flex";
                s.alignItems = "center";
                s.justifyContent = "space-between";
            }), footerContent.Render());

            _container.appendChild(_footer);
            return this;
        }

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public HTMLElement Render() => _container;
    }
}
