using System;
using System.Collections.Generic;
using System.Linq;
using Transpose;
using Transpose.Core;
using static Transpose.Core.dom;
using static Tesserae.UI;
using TNT;
using static TNT.T;
using static Tesserae.ArrayExtensions;

namespace Tesserae
{
    /// <summary>
    /// A hierarchical navigation component for use within a Sidebar,
    /// allowing for nested ISidebarItem elements.
    /// </summary>
    public class SidebarNav : ISearchableSidebarItem, IItemsHost<ISidebarItem>
    {
        /// <summary>Event fired when sorting changes within the navigation.</summary>
        public event Action<Dictionary<string, string[]>> _onSortingChanged;
        public event Action<ParentChangedEvent> _onParentChanged;

        private          string                                          _text;
        private readonly Button                                          _closedHeader;
        private readonly HTMLElement                                     _openHeader;
        private readonly Button                                          _arrow;
        private readonly Button                                          _openHeaderButton;
        private readonly SettableObservable<IReadOnlyList<ISidebarItem>> _items;
        private readonly SettableObservable<bool>                        _collapsed;
        private readonly SettableObservable<bool>                        _selected;
        private          SidebarCommand[]                                _commands;
        private          bool                                            _isHidden;
        private          bool                                            _isSortable    = false;
        private          string                                          _sortableGroup = null;
        private          string                                          _extraClass;

        private List<string> _itemOrder = new List<string>();

        private readonly Dictionary<string, IDisposable> _childSelectionHooks = new Dictionary<string, IDisposable>();
        private          bool                            _revealSelection     = true;

        private event Action<HTMLElement> _onRendered;
        private event Action              _onDescendantSelected;

        /// <summary>Gets or sets whether the navigation is collapsed.</summary>
        public bool IsCollapsed { get { return _collapsed.Value; } set { _collapsed.Value = value; } }
        /// <summary>Gets or sets whether the navigation is currently selected.</summary>
        public bool IsSelected
        {
            get { return _selected.Value; }
            set
            {
                _selected.Value = value;

                if (value)
                {
                    SidebarItemScroll.IntoView(this, () => IsSelected);
                }
            }
        }

        /// <summary>Gets an observable for the collapsed status.</summary>
        public IObservable<bool> CollapsedStatus => _collapsed;

        /// <summary>Gets an observable for the selected status.</summary>
        public IObservable<bool> SelectedStatus => _selected;

        private IComponent _lastClosed;
        private IComponent _lastOpen;

        /// <summary>Gets the component that is currently rendered.</summary>
        public IComponent CurrentRendered => (_lastClosed is object && _lastClosed.IsMounted()) ? _lastClosed : _lastOpen;

        public SidebarNav(string identifier, Emoji  icon, string       text,   bool   initiallyCollapsed, params SidebarCommand[] commands) : this(identifier, text, initiallyCollapsed, b => b.SetIcon(icon), commands) { }
        public SidebarNav(string identifier, UIcons icon, string       text,   bool   initiallyCollapsed, params SidebarCommand[] commands) : this(identifier, text, initiallyCollapsed, b => b.SetIcon(icon), commands) { }
        public SidebarNav(string identifier, UIcons icon, UIconsWeight weight, string text,               bool                    initiallyCollapsed, params SidebarCommand[] commands) : this(identifier, text, initiallyCollapsed, b => b.SetIcon(icon, weight: weight), commands) { }

        public const string collapse_local_storage_save_key = "tss_sidebar_nav_collapse_state_";

        public static void WithCollapseStatePersist(Func<string, string> get, Action<string, string> set)
        {
            _getCollapseState = get;
            _setCollapseState = set;
        }

        private static Func<string, string>   _getCollapseState = null;
        private static Action<string, string> _setCollapseState = null;
        private        bool                   _notSortable;

        private SidebarNav(string identifier, string text, bool initiallyCollapsed, Action<Button> setButtonIcon, params SidebarCommand[] commands)
        {
            Identifier    = identifier;
            _text         = text;
            _closedHeader = Button().Class("tss-sidebar-nav-header").Class("tss-sidebar-btn").Id(identifier + "-closed");
            setButtonIcon(_closedHeader);
            _openHeader = Div(Att("tss-sidebar-nav-header tss-sidebar-btn-open tss-sidebar-nav-header-empty", id: identifier + "-open"));

            _arrow = Button().Class("tss-sidebar-nav-arrow");

            _openHeaderButton = Button().SetText(text).Class("tss-sidebar-nav-button");
            setButtonIcon(_openHeaderButton);

            _openHeader.appendChild(_openHeaderButton.Render());
            _openHeader.appendChild(_arrow.Render());

            _commands = commands;

            if (commands.Length > 0)
            {
                var divCmd = Div(Att("tss-sidebar-commands"));
                _openHeader.appendChild(divCmd);

                foreach (var c in commands)
                {
                    divCmd.appendChild(c.Render());
                }

                var hookContextMenu = _commands.FirstOrDefault(c => c.ShouldHookToContextMenu);

                if (hookContextMenu is object)
                {
                    OnContextMenu((b, e) => hookContextMenu.RaiseOnClick(e));
                }
            }

            _items = new SettableObservable<IReadOnlyList<ISidebarItem>>(new ISidebarItem[] { });

            _collapsed = new SettableObservable<bool>(initiallyCollapsed);

            if (!string.IsNullOrWhiteSpace(identifier))
            {
                var collapseState = _getCollapseState is object
                    ? _getCollapseState(collapse_local_storage_save_key + identifier)
                    : localStorage.getItem(collapse_local_storage_save_key + identifier);

                if (bool.TryParse(collapseState, out var cs))
                {
                    _collapsed.Value = cs;
                }

                _collapsed.ObserveFutureChanges(c =>
                {
                    if (_setCollapseState is object)
                    {
                        _setCollapseState(collapse_local_storage_save_key + identifier, c.ToString());
                    }
                    else
                    {
                        localStorage.setItem(collapse_local_storage_save_key + identifier, c.ToString());
                    }
                });
            }

            _selected = new SettableObservable<bool>(false);

            //Subscribed once, for the life of the group: both forms are kept, so there is nothing to subscribe per render
            _items.ObserveFutureChanges(_ => ItemsChanged());
            _collapsed.ObserveFutureChanges(CollapsedChanged);
            _selected.ObserveFutureChanges(SelectedChanged);
            CollapsedChanged(_collapsed.Value);

            _arrow.OnClick(() =>
            {
                _collapsed.Toggle();
            });

            //A header that is not a destination opens and closes its group, in both rail states - the collapsed
            //rail has no arrow, so this is the only way to open a group there. An OnClick from the application
            //replaces this (ComponentBase.OnClick clears the previous handler), and a page-mode sidebar takes the
            //click before it reaches the button (Sidebar.TryOpenNavOverlay).
            Action toggleWhenNotEmpty = () => { if (_items.Value.Count > 0) _collapsed.Toggle(); };

            _closedHeader.OnClick(toggleWhenNotEmpty);
            _openHeaderButton.OnClick(toggleWhenNotEmpty);
        }

        /// <summary>Shows the navigation component.</summary>
        public void Show()
        {
            //The forms are built once and kept, so only undo what Collapse wrote: Show() would leave its fade
            //classes on the kept element, where a form built anew used to start without them.
            _lastOpen?.Render().UpdateClassIf(false, "tss-collapse");
            _lastClosed?.Render().UpdateClassIf(false, "tss-collapse");
            _isHidden = false;
        }

        /// <summary>Collapses the navigation component.</summary>
        public void Collapse()
        {
            _lastOpen?.Collapse();
            _lastClosed?.Collapse();
            _isHidden = true;
        }

        public SidebarNav Class(string className)
        {
            _lastOpen?.Class(className);
            _lastClosed?.Class(className);
            _extraClass = className;
            return this;
        }


        /// <summary>
        /// Marks the navigation component as not sortable.
        /// </summary>
        /// <returns>The current instance of the type.</returns>
        public SidebarNav NotSortable()
        {
            _lastOpen?.Class("tss-sortable-disable");
            _lastClosed?.Class("tss-sortable-disable");
            _notSortable = true;
            return this;
        }

        /// <summary>
        /// Sets the header text of the navigation.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <returns>The current instance of the type.</returns>
        public SidebarNav SetText(string text)
        {
            _openHeaderButton.SetText(text);
            _text = text;
            SetClosedHeaderTooltip();
            CollapsedChanged(_collapsed.Value);
            return this;
        }

        /// <summary>
        /// Sets whether the navigation is collapsed.
        /// </summary>
        /// <param name="isCollapsed">Whether it is collapsed.</param>
        /// <returns>The current instance of the type.</returns>
        public SidebarNav Collapsed(bool isCollapsed = true)
        {
            _collapsed.Value = isCollapsed;
            return this;
        }

        /// <summary>
        /// Sets whether the navigation is selected.
        /// </summary>
        /// <param name="isSelected">Whether it is selected.</param>
        /// <returns>The current instance of the type.</returns>
        public SidebarNav Selected(bool isSelected = true)
        {
            _selected.Value = isSelected;
            return this;
        }

        /// <summary>
        /// Toggles the collapsed state.
        /// </summary>
        /// <returns>The current instance of the type.</returns>
        public SidebarNav Toggle()
        {
            _collapsed.Toggle();
            return this;
        }

        /// <summary>
        /// Keeps the navigation collapsed when one of its items becomes selected. By default a collapsed
        /// navigation expands itself when a child (or a nested descendant) becomes selected, so the current
        /// selection is never hidden from the user.
        /// </summary>
        /// <param name="keepCollapsed">Whether to suppress the automatic expansion on selection.</param>
        /// <returns>The current instance of the type.</returns>
        public SidebarNav KeepCollapsedOnSelection(bool keepCollapsed = true)
        {
            _revealSelection = !keepCollapsed;
            UpdateKeepCollapsedClass(_lastOpen);
            UpdateKeepCollapsedClass(_lastClosed);
            return this;
        }

        /// <summary>
        /// A group that keeps its selection hidden says the selection is not the page the user is on (a theme picker,
        /// a mode switch), so a stylesheet that marks the group holding the current page can leave it out.
        /// </summary>
        private const string KeepCollapsedClass = "tss-sidebar-nav-keep-collapsed";

        private void UpdateKeepCollapsedClass(IComponent rendered) => rendered?.Render().UpdateClassIf(!_revealSelection, KeepCollapsedClass);

        private void HookSelectionReveal(ISidebarItem item)
        {
            IDisposable hook = null;

            if (item is SidebarButton button)
            {
                hook = button.SelectedStatus.Subscribe(isSelected => { if (isSelected) RevealSelectedChild(item); });
            }
            else if (item is SidebarNav nav)
            {
                var    selectedHook         = nav.SelectedStatus.Subscribe(isSelected => { if (isSelected) RevealSelectedChild(item); });
                Action descendantSelected   = () => RevealSelectedChild(item);
                nav._onDescendantSelected  += descendantSelected;

                hook = new Subscription(() =>
                {
                    selectedHook.Dispose();
                    nav._onDescendantSelected -= descendantSelected;
                });
            }

            if (hook is object)
            {
                _childSelectionHooks[item.Identifier] = hook;
            }
        }

        private void UnhookSelectionReveal(string itemIdentifier)
        {
            if (_childSelectionHooks.TryGetValue(itemIdentifier, out var hook))
            {
                hook.Dispose();
                _childSelectionHooks.Remove(itemIdentifier);
            }
        }

        // A selected item must be visible: expand this nav (and, through the bubbled event, its ancestors)
        // when a descendant becomes selected. Only selection *changes* are observed, so the user can still
        // collapse the nav manually while the same item stays selected.
        private void RevealSelectedChild(ISidebarItem item)
        {
            if (!_revealSelection) return;

            if (IsCollapsed)
            {
                Collapsed(false);

                //The expansion class lands through a debounced observable, so scroll once it is visible
                window.setTimeout(_ => item.CurrentRendered?.ScrollIntoView(), 100);
            }

            _onDescendantSelected?.Invoke();
        }

        /// <summary>
        /// Adds a click event handler to the open header icon.
        /// </summary>
        /// <param name="action">The event handler action.</param>
        /// <returns>The current instance of the type.</returns>
        public SidebarNav OnOpenIconClick(Action<HTMLElement, MouseEvent> action)
        {
            _openHeaderButton.OnIconClick(action);
            _openHeaderButton.Class("tss-sidebar-btn-has-icon-click");
            return this;
        }

        /// <summary>
        /// Adds a click event handler to the open header icon.
        /// </summary>
        /// <param name="action">The event handler action.</param>
        /// <returns>The current instance of the type.</returns>
        public SidebarNav OnOpenIconClick(Action action)
        {
            _openHeaderButton.OnIconClick((_, __) => action());
            _openHeaderButton.Class("tss-sidebar-btn-has-icon-click");
            return this;
        }

        private Action WrapAction(Action action)
        {
            return () =>
            {
                if (IsSelected && _items.Value.Count > 0)
                {
                    Toggle();
                }
                else
                {
                    action();
                }
            };
        }

        private Action<Button, MouseEvent> WrapAction(Action<Button, MouseEvent> action)
        {
            return (b, e) =>
            {
                if (IsSelected && _items.Value.Count > 0)
                {
                    Toggle();
                }
                else
                {
                    action(b, e);
                }
            };
        }

        /// <summary>Whether the header does something when pressed, beyond expanding the group.</summary>
        internal bool HasClickAction { get; private set; }

        /// <summary>The group's name, for a surface that shows the group apart from its header.</summary>
        internal string Text => _text;

        /// <summary>Presses the header, as a click on it would - what the group's own row does.</summary>
        internal void PressHeader() => _openHeaderButton.Render().click();

        /// <summary>
        /// Adds a click event handler to the navigation header.
        /// </summary>
        /// <param name="action">The event handler action.</param>
        /// <returns>The current instance of the type.</returns>
        public SidebarNav OnClick(Action action)
        {
            HasClickAction = true;
            var wrapped = WrapAction(action);
            _closedHeader.OnClick(wrapped);
            _openHeaderButton.OnClick(wrapped);
            return this;
        }

        /// <summary>
        /// Adds a click event handler with SidebarNav argument.
        /// </summary>
        /// <param name="action">The event handler action.</param>
        /// <returns>The current instance of the type.</returns>
        public SidebarNav OnClick(Action<SidebarNav> action)
        {
            HasClickAction = true;
            var wrapped = WrapAction(() => action(this));
            _closedHeader.OnClick(wrapped);
            _openHeaderButton.OnClick(wrapped);
            return this;
        }
        /// <summary>
        /// Adds a click event handler with button and mouse event arguments.
        /// </summary>
        /// <param name="action">The event handler action.</param>
        /// <returns>The current instance of the type.</returns>
        public SidebarNav OnClick(Action<Button, MouseEvent> action)
        {
            HasClickAction = true;
            var wrapped = WrapAction(action);
            _closedHeader.OnClick((b,     e) => wrapped(b, e));
            _openHeaderButton.OnClick((b, e) => wrapped(b, e));
            return this;
        }

        /// <summary>
        /// Adds a context menu event handler.
        /// </summary>
        /// <param name="action">The event handler action.</param>
        /// <returns>The current instance of the type.</returns>
        public SidebarNav OnContextMenu(Action action)
        {
            _closedHeader.OnContextMenu(action);
            _openHeaderButton.OnContextMenu(action);
            return this;
        }

        /// <summary>
        /// Adds a context menu event handler with button and mouse event arguments.
        /// </summary>
        /// <param name="action">The event handler action.</param>
        /// <returns>The current instance of the type.</returns>
        public SidebarNav OnContextMenu(Action<Button, MouseEvent> action)
        {
            _closedHeader.OnContextMenu((b,     e) => action(b, e));
            _openHeaderButton.OnContextMenu((b, e) => action(b, e));
            return this;
        }

        // The group is drawn twice, once for the open rail and once for the closed one, and each form is built the
        // first time it is asked for and then kept: opening and closing the rail swaps two standing elements, and a
        // change of the items or of the state writes only what differs in them. A form is kept in step with the
        // items while it is on the page or was the last one asked for; the other one catches up when it is asked
        // for again (SidebarPivot shows both at once, the Sidebar one at a time). Each form sits in a plain block
        // (tss-sidebar-nav-item), which is the stack item: the group's own margins collapse inside it, which they
        // would not on a flex item.
        private HTMLElement _openNav;
        private HTMLElement _closedNav;
        private IComponent  _openItem;
        private IComponent  _closedItem;
        private Stack       _openChildren;
        private Stack       _closedChildren;
        private Sortable    _openSortable;
        private bool        _lastAskedOpen;
        private TextBlock   _arrowTooltip;

        private IComponent RenderOpenForm()
        {
            if (_openNav is null)
            {
                _openNav = Div(Att("tss-sidebar-nav", id: Identifier));
                _openNav["tssOwner"] = this;
                _openNav.appendChild(_openHeader);
                _openChildren = VStack().Class("tss-sidebar-nav-children");
                _openNav.appendChild(_openChildren.Render());
                _lastOpen = BuildForm(_openNav);
                _openItem = Raw(Div(Att("tss-sidebar-nav-item"), _openNav));
            }

            _lastAskedOpen = true;

            foreach (var c in _commands) c.RefreshTooltip();

            SyncSortable();
            SyncOpenChildren();
            _onRendered?.Invoke(_openHeader);
            return _openItem;
        }

        private IComponent RenderClosedForm()
        {
            if (_closedNav is null)
            {
                _closedNav = Div(Att("tss-sidebar-nav", id: Identifier));
                _closedNav["tssOwner"] = this;
                _closedNav.appendChild(_closedHeader.Render());
                _closedChildren = VStack().Class("tss-sidebar-nav-children");
                _closedNav.appendChild(_closedChildren.Render());
                _lastClosed = BuildForm(_closedNav);
                _closedItem = Raw(Div(Att("tss-sidebar-nav-item"), _closedNav));
            }

            _lastAskedOpen = false;

            SetClosedHeaderTooltip();
            SyncClosedChildren();
            _onRendered?.Invoke(_closedHeader.Render());
            return _closedItem;
        }

        private IComponent BuildForm(HTMLElement nav)
        {
            var comp = Raw(nav).Class(_extraClass);

            nav.UpdateClassIf(!_collapsed.Value, "tss-sidebar-nav-open");
            nav.UpdateClassIf(_selected.Value, "tss-sidebar-selected");
            UpdateKeepCollapsedClass(comp);

            if (_isHidden) comp.Collapse();
            if (_notSortable) comp.Class("tss-sortable-disable");

            return comp;
        }

        private void SyncOpenChildren()
        {
            var items = _items.Value;
            _openHeader.UpdateClassIf(items.Count == 0, "tss-sidebar-nav-header-empty");
            Sidebar.UpdateChildrenInPlace(_openChildren.Render(), items.Select(i => i.RenderOpen()).ToArray());
        }

        private void SyncClosedChildren()
        {
            var items = _items.Value;
            //The same class the open header carries, so a stylesheet draws the group's mark on neither header of
            //a group with nothing in it.
            _closedHeader.Render().UpdateClassIf(items.Count == 0, "tss-sidebar-nav-header-empty");
            Sidebar.UpdateChildrenInPlace(_closedChildren.Render(), items.Select(i => i.RenderClosed()).ToArray());
        }

        // The items changed: bring the forms that are showing (or were asked for last) up to date in place.
        private void ItemsChanged()
        {
            if (_openNav is object && (_lastAskedOpen || _openNav.isConnected)) SyncOpenChildren();
            if (_closedNav is object && (!_lastAskedOpen || _closedNav.isConnected)) SyncClosedChildren();
        }

        private void SetClosedHeaderTooltip()
        {
            var header = _closedHeader.Render();
            if (header["tooltipMarker"] is object && IComponentExtensions.TooltipTextOf(header) == _text) return;
            _closedHeader.Tooltip(_text, placement: TooltipPlacement.Top);
        }

        // Sortable.js is bound to the open children's element, which is kept, so it is bound once and then only
        // switched on and off. The group it joins is the one given when it was first switched on.
        private void SyncSortable()
        {
            if (_openSortable is null)
            {
                if (!_isSortable) return;

                _openSortable = new Sortable(_openChildren.Render(), new SortableOptions()
                {
                    animation     = 150,
                    ghostClass    = "tss-sortable-ghost",
                    swapThreshold = 0.65,
                    filter        = ".tss-sortable-disable",
                    group         = _sortableGroup,
                    onEnd = e =>
                    {
                        if (e.from != e.to)
                        {
                            _onParentChanged?.Invoke(ConvertEvent(e));
                        }
                        else if (e.oldIndex != e.newIndex)
                        {
                            var old = _itemOrder[e.oldIndex];
                            _itemOrder.RemoveAt(e.oldIndex);
                            _itemOrder.Insert(e.newIndex, old);
                            _onSortingChanged?.Invoke(GetCurrentSorting());
                        }
                    }
                });
                return;
            }

            if (_openSortable.Disabled == _isSortable) _openSortable.Disabled = !_isSortable;
        }

        private void CollapsedChanged(bool isCollapsed)
        {
            //The arrow says which group it opens and whether it is open: "Expand" alone is the name of every
            //group's arrow at once.
            var arrow = _arrow.Render();
            UI.SetAttribute(arrow, "aria-expanded", isCollapsed ? "false" : "true");
            UI.SetAttribute(arrow, "aria-label", (isCollapsed ? "Expand".t() : "Collapse".t()) + " " + _text);

            _openNav?.UpdateClassIf(!isCollapsed, "tss-sidebar-nav-open");
            _closedNav?.UpdateClassIf(!isCollapsed, "tss-sidebar-nav-open");

            //One tooltip, set once: a toggle changes its text in place. Setting a new one per toggle built a new
            //TextBlock and a new hover handler each time. The arrow's name is the aria-label above.
            var tooltip = isCollapsed ? "Expand".t() : "Collapse".t();

            if (_arrowTooltip is null)
            {
                _arrowTooltip = TextBlock(tooltip);
                _arrow.Tooltip(_arrowTooltip, placement: TooltipPlacement.Top);
            }
            else if (_arrowTooltip.Render().textContent != tooltip)
            {
                _arrowTooltip.Text = tooltip;
            }
        }

        private void SelectedChanged(bool isSelected)
        {
            _openNav?.UpdateClassIf(isSelected, "tss-sidebar-selected");
            _closedNav?.UpdateClassIf(isSelected, "tss-sidebar-selected");
        }

        private ParentChangedEvent ConvertEvent(SortableEvent e)
        {
            SidebarNav GetParent(HTMLElement el)
            {
                if (el.classList.contains("tss-sidebar-nav-children"))
                {
                    return el.parentElement["tssOwner"].As<SidebarNav>();
                }
                return el["tssOwner"].As<SidebarNav>();
            }

            SidebarNav GetChild(HTMLElement el)
            {
                return el.querySelector(".tss-sidebar-nav")["tssOwner"].As<SidebarNav>();
            }

            return new ParentChangedEvent()
            {
                From   = GetParent(e.from),
                To     = GetParent(e.to),
                Item   = GetChild(e.item),
                Cancel = () => e.from.insertBefore(e.item, e.from.children[(uint)e.oldIndex])
            };
        }

        /// <summary>
        /// Clears all items from the navigation.
        /// </summary>
        public void Clear()
        {
            foreach (var hook in _childSelectionHooks.Values)
            {
                hook.Dispose();
            }

            _childSelectionHooks.Clear();

            _items.Value = new ISidebarItem[] { };
        }

        /// <summary>
        /// Adds an item to the navigation.
        /// </summary>
        /// <param name="item">The item to add.</param>
        public void Add(ISidebarItem item)
        {
            item.AddGroupIdentifier(Identifier);

            var items    = _items.Value.As<ISidebarItem[]>();
            var standing = IndexOfIdentifier(items, item.Identifier);

            if (standing >= 0)
            {
                //The identifier says which row this is, so a newly built item takes the standing one's place
                //rather than being dropped - see Sidebar.AddContent, which answers the same question.
                if (ReferenceEquals(items[standing], item)) return; //nothing to do...

                UnhookSelectionReveal(item.Identifier);
                HookSelectionReveal(item);

                items[standing] = item;
                _items.Value    = items.ToArray();
                return;
            }

            HookSelectionReveal(item);

            items.Push(item);
            _items.Value = items.ToArray();
            _itemOrder.Add(item.Identifier);
        }

        private static int IndexOfIdentifier(ISidebarItem[] items, string identifier)
        {
            for (var i = 0; i < items.Length; i++)
            {
                if (items[i].Identifier == identifier) return i;
            }

            return -1;
        }

        /// <summary>
        /// Removes an item from the navigation.
        /// </summary>
        /// <param name="item">The item to remove.</param>
        public void Remove(ISidebarItem item)
        {
            //Normalised, so that an item already carrying this nav's group is matched as readily as a freshly
            //built one that does not carry it yet.
            var identifierWithGroupIdentifier = Sidebar.WithGroupIdentifier(item.Identifier, Identifier);

            UnhookSelectionReveal(identifierWithGroupIdentifier);

            var newItems = _items.Value.As<ISidebarItem[]>();
            newItems     = newItems.Where(i => i.Identifier != identifierWithGroupIdentifier).ToArray();
            _items.Value = newItems;
            _itemOrder.Remove(identifierWithGroupIdentifier);
        }

        /// <summary>
        /// Makes the group's items exactly <paramref name="items"/>, in that order. Items are matched by
        /// identifier, as <see cref="Add"/> matches them. <c>nav.ForEach(list, key, render)</c> calls it on every
        /// change of a list. A drag-sorted order is replaced by the list order.
        /// </summary>
        public void ReplaceItems(IReadOnlyList<ISidebarItem> items)
        {
            var standing = new Dictionary<string, ISidebarItem>();
            foreach (var item in _items.Value) standing[item.Identifier] = item;

            var next  = new List<ISidebarItem>();
            var order = new List<string>();

            foreach (var item in items ?? Array.Empty<ISidebarItem>())
            {
                if (item is null) continue;
                item.AddGroupIdentifier(Identifier);
                if (order.Contains(item.Identifier)) continue;

                if (!standing.TryGetValue(item.Identifier, out var previous) || !ReferenceEquals(previous, item))
                {
                    UnhookSelectionReveal(item.Identifier);
                    HookSelectionReveal(item);
                }

                next.Add(item);
                order.Add(item.Identifier);
            }

            foreach (var identifier in standing.Keys)
            {
                if (!order.Contains(identifier)) UnhookSelectionReveal(identifier);
            }

            _itemOrder   = order;
            _items.Value = next.ToArray();
        }

        /// <summary>
        /// Adds a range of items to the navigation.
        /// </summary>
        /// <param name="items">The items to add.</param>
        /// <returns>The current instance of the type.</returns>
        public SidebarNav AddRange(IEnumerable<ISidebarItem> items)
        {
            var newItems = _items.Value.As<ISidebarItem[]>();

            var itemsToAdd = items as ISidebarItem[] ?? items.ToArray();

            foreach (var item in itemsToAdd)
            {
                item.AddGroupIdentifier(Identifier);

                var standing = IndexOfIdentifier(newItems, item.Identifier);

                if (standing >= 0)
                {
                    if (ReferenceEquals(newItems[standing], item)) continue; //already there...

                    UnhookSelectionReveal(item.Identifier);
                    HookSelectionReveal(item);

                    newItems[standing] = item;
                    continue;
                }

                HookSelectionReveal(item);

                newItems.Push(item);
                _itemOrder.Add(item.Identifier);
            }

            _items.Value = newItems.ToArray();
            return this;
        }

        /// <summary>Renders the navigation for the closed state of the sidebar.</summary>
        public IComponent RenderClosed() => RenderClosedForm();

        /// <summary>Renders the navigation for the open state of the sidebar.</summary>
        public IComponent RenderOpen() => RenderOpenForm();

        /// <summary>
        /// Adds a rendered event handler.
        /// </summary>
        /// <param name="onRendered">The rendered event handler.</param>
        /// <returns>The current instance of the type.</returns>
        public ISidebarItem OnRendered(Action<HTMLElement> onRendered)
        {
            _onRendered += onRendered;
            return this;
        }

        /// <summary>Gets the full identifier of the navigation component.</summary>
        public string Identifier { get; private set; }

        /// <summary>Gets the own identifier of the navigation component.</summary>
        public string OwnIdentifier => Sidebar.GetOwnIdentifier(Identifier);

        /// <summary>Adds a group identifier prefix to the navigation component's identifier.</summary>
        public void AddGroupIdentifier(string groupIdentifier)
        {
            Identifier = Sidebar.WithGroupIdentifier(Identifier, groupIdentifier);
        }

        /// <summary>
        /// Loads the sorting order for navigation items.
        /// </summary>
        /// <param name="itemOrder">A dictionary mapping group identifiers to ordered item identifiers.</param>
        public void LoadSorting(Dictionary<string, string[]> itemOrder)
        {
            if (itemOrder.TryGetValue(Identifier, out var childrenOrder) && childrenOrder is object)
            {
                var dict = new object();

                for (var i = 0; i < childrenOrder.Length; i++)
                {
                    dict[childrenOrder[i]] = i;
                }

                var itemOrderSorted = _itemOrder.OrderBy(i => dict.HasOwnProperty(i) ? dict[i] : int.MaxValue).Distinct().ToList();

                if (!_itemOrder.SequenceEqual(itemOrderSorted))
                {
                    _items.Value = _items.Value.OrderBy(i => dict.HasOwnProperty(i.Identifier) ? dict[i.Identifier] : int.MaxValue).ToArray();
                    _itemOrder   = itemOrderSorted;
                }
            }

            foreach (var item in _items.Value)
            {
                if (item is SidebarNav nav)
                {
                    nav.LoadSorting(itemOrder);
                }
            }
        }

        /// <summary>
        /// Gets the current sorting order of all items within this navigation.
        /// </summary>
        /// <returns>A dictionary mapping group identifiers to ordered item identifiers.</returns>
        public Dictionary<string, string[]> GetCurrentSorting()
        {
            var dict = new Dictionary<string, string[]>();

            dict[Identifier] = _itemOrder.Distinct().ToArray();

            foreach (var sidebarItem in _items.Value)
            {
                if (sidebarItem is SidebarNav sidebarNav)
                {
                    foreach (var sorting in sidebarNav.GetCurrentSorting())
                    {
                        dict[sorting.Key] = sorting.Value;
                    }
                }
            }

            return dict;
        }

        /// <summary>
        /// Sets whether items within this navigation are sortable.
        /// </summary>
        /// <param name="sortable">Whether items are sortable.</param>
        /// <param name="sortableGroup">An optional group name for cross-nav sorting.</param>
        /// <returns>The current instance of the type.</returns>
        public SidebarNav Sortable(bool sortable = true, string sortableGroup = null)
        {
            _isSortable    = sortable;
            _sortableGroup = sortable ? sortableGroup : null;

            foreach (var sidebarItem in _items.Value)
            {
                if (sidebarItem is SidebarNav sidebarNav)
                {
                    sidebarNav.Sortable(sortable);

                    if (sortable)
                    {
                        sidebarNav.OnSortingChanged(newItemOrder =>
                        {
                            var itemOrder = GetCurrentSorting();

                            foreach (var newItem in newItemOrder)
                            {
                                itemOrder[newItem.Key] = newItem.Value;
                            }

                            _onSortingChanged?.Invoke(itemOrder);
                        });
                    }
                }
            }

            return this;
        }

        /// <summary>
        /// Adds a sorting change event handler.
        /// </summary>
        /// <param name="onSortingChanged">The event handler action.</param>
        /// <returns>The current instance of the type.</returns>
        public SidebarNav OnSortingChanged(Action<Dictionary<string, string[]>> onSortingChanged)
        {
            _onSortingChanged += onSortingChanged;
            return this;
        }

        /// <summary>
        /// Adds a parent changed event handler, for cross-nav sorting.
        /// </summary>
        /// <param name="onParentChanged">The event handler action.</param>
        /// <returns>The current instance of the type.</returns>
        public SidebarNav OnParentChanged(Action<ParentChangedEvent> onParentChanged)
        {
            _onParentChanged += onParentChanged;
            return this;
        }

        public class ParentChangedEvent
        {
            public SidebarNav Item     { get; set; }
            public SidebarNav To       { get; set; }
            public SidebarNav From     { get; set; }
            public int        OldIndex { get; set; }
            public int        NewIndex { get; set; }
            public Action     Cancel   { get; set; }
        }

        public bool Search(string searchTerm)
        {
            if (string.IsNullOrWhiteSpace(searchTerm))
            {
                Show();

                foreach (var i in _items.Value)
                {
                    if (i is ISearchableSidebarItem s) s.Search(searchTerm);
                    else i.Show();
                }
                return true;
            }

            bool anyChildMatch = false;

            foreach (var i in _items.Value)
            {
                if (i is ISearchableSidebarItem s)
                {
                    if (s.Search(searchTerm)) anyChildMatch = true;
                }
                else
                {
                    i.Collapse();
                }
            }

            bool selfMatch = _text.ToLower().Contains(searchTerm.ToLower());

            if (selfMatch || anyChildMatch)
            {
                Show();

                if (anyChildMatch && IsCollapsed)
                {
                    Collapsed(false);
                }
                return true;
            }

            Collapse();
            return false;
        }
    }
}