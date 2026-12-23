using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static Transpose.Core.dom;
using static Tesserae.UI;
using static TNT.T;

namespace Tesserae
{
    /// <summary>
    /// A horizontal tabbed surface with one tab visible at a time.
    /// </summary>
    [Transpose.Name("tss.Pivot")]
    public sealed class Pivot : IComponent, ISpecialCaseStyling, IBindableComponent<string>
    {
        public delegate void PivotEventHandler<TEventArgs>(Pivot sender, TEventArgs e);

        private event PivotEventHandler<PivotBeforeNavigateEvent> _beforeNavigated;
        private event PivotEventHandler<PivotNavigateEvent>       _navigated;
        private event PivotEventHandler<PivotReorderEvent>        _reordered;

        private readonly SettableObservable<string>   _observable     = new SettableObservable<string>();
        private readonly List<Tab>                    _orderedTabs    = new List<Tab>();
        private readonly Dictionary<Tab, HTMLElement> _renderedTitles = new Dictionary<Tab, HTMLElement>();
        private readonly HTMLElement                  _renderedTabs;
        private readonly HTMLElement                  _renderedContent;
        private readonly HTMLElement                  _line;
        private readonly HTMLElement                  _scroller;
        private readonly HTMLElement                  _titlebarWrapper;
        private          string                       _initiallySelectedID;
        private          string                       _currentSelectedID;
        private          bool                         _isRendered   = false;
        private          bool                         _hideIfSingle = false;
        /// <summary>
        /// Gets or sets the selected tab.
        /// </summary>
        public string SelectedTab => _currentSelectedID ?? _initiallySelectedID;
        private          HTMLElement    _selectedNav;
        private          HTMLElement    _hoveredNav;
        private          bool           _firstRender = false;
        private          ResizeObserver _ro;
        private readonly Button         _moreBtn;
        private readonly Button         _scrollLeftBtn;
        private readonly Button         _scrollRightBtn;

        private Action<Event> _tabSwitchHandler;
        private Sortable      _sortable;

        // Fraction of the scroller's visible width to move per scroll-button click.
        private const double ScrollButtonStep = 0.7;

        // Class stamped on every rendered tab title so Sortable can tell the tabs
        // apart from the underline element that shares the titlebar.
        private const string TabClass = "tss-pivot-tab";

        // How far a press has to travel before it counts as a drag rather than as a click
        // that wobbled. A mouse moves a pixel or two between press and release, and a
        // trackpad more than that, so without a threshold an ordinary click on a
        // reorderable tab becomes a one-pixel drag - see Reorderable().
        private const int DragThresholdPx = 5;

        // On touch the drag gesture is the same one that scrolls the tab strip, so there a
        // drag waits for the press to be *held* instead of for it to travel: a swipe scrolls,
        // a long press picks the tab up.
        private const int TouchDragDelayMs = 250;

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public Pivot()
        {
            // Icon-only, so each is named. They fill the titlebar's height by align-self: stretch in tss.pivot.css
            // (height: 100% did not resolve against the content-sized titlebar and left them icon-sized), and
            // the stylesheet gives them a minimum width a pointer can hit.
            //
            // The scroll arrows are for the pointer only and never Tab stops: the keyboard moves along the tabs
            // with the arrow keys, which scrolls the strip by focusing the next tab. The overflow menu is a Tab
            // stop only while some tab is out of view (UpdateMoreVisibility).
            _scrollLeftBtn  = Button().SetIcon(UIcons.AngleLeft).NoMinSize().NoPadding().NoMargin().Class("tss-pivot-titlebar-scroll-left").AriaLabel("Scroll tabs left".t()).OnClick(() => ScrollByAmount(-_scroller.clientWidth * ScrollButtonStep));
            _scrollRightBtn = Button().SetIcon(UIcons.AngleRight).NoMinSize().NoPadding().NoMargin().Class("tss-pivot-titlebar-scroll-right").AriaLabel("Scroll tabs right".t()).OnClick(() => ScrollByAmount(_scroller.clientWidth * ScrollButtonStep));
            _moreBtn        = Button().SetIcon(UIcons.MenuDots).NoMinSize().NoPadding().NoMargin().Class("tss-pivot-titlebar-more").AriaLabel("All tabs".t()).OnClick(() => ShowAllTabs());
            _moreBtn.Render().setAttribute("aria-haspopup", "menu");
            _scrollLeftBtn.Render().tabIndex  = -1;
            _scrollRightBtn.Render().tabIndex = -1;

            // Hidden until UpdateScrollButtons measures an overflow, once the strip is mounted: shown from the
            // start, the two arrows took space on the first frames and the tabs then moved by their width.
            _scrollLeftBtn.Render().style.display  = "none";
            _scrollRightBtn.Render().style.display = "none";

            _renderedTabs = Div(Att("tss-pivot-titlebar", role: "tablist"));
            _line         = Div(Att("tss-pivot-line"));
            _renderedTabs.appendChild(_line); // line sits inside titlebar so it scrolls with tabs
            _scroller = Div(Att("tss-pivot-titlebar-scroller"), _renderedTabs);

            _titlebarWrapper = Div(Att("tss-pivot-titlebar-wrapper"),
                _scrollLeftBtn.Render(),
                _scroller,
                _scrollRightBtn.Render(),
                _moreBtn.Render());
            _renderedContent = Div(Att("tss-pivot-content", role: "tabpanel"));
            StylingContainer = Div(Att("tss-pivot"), _titlebarWrapper, _renderedContent);

            AttachScrollerEvents();
        }

        /// <summary>
        /// Gets or sets the styling container.
        /// </summary>
        public HTMLElement StylingContainer { get; }

        /// <summary>
        /// Gets whether a sizing helper applied to this component should tag it so a wrapper-building container hoists the style onto the wrapper.
        /// </summary>
        public bool PropagateStylesToWrapper => true;

        /// <summary>
        /// Spreads the tabs over the full width, with the spare room between them.
        /// </summary>
        public Pivot Justified()
        {
            _renderedTabs.style.justifyContent = "space-between";
            return this;
        }

        /// <summary>
        /// Centres the tabs on the strip. By default they start at the left.
        /// </summary>
        public Pivot Centered()
        {
            _renderedTabs.style.justifyContent = "center";
            return this;
        }


        /// <summary>
        /// Hides the tab strip while there is only one tab, and shows it again when there are more.
        /// </summary>
        public Pivot HideIfSingle()
        {
            _hideIfSingle = true;
            UpdateTitlebarVisibility();
            return this;
        }

        /// <summary>
        /// Lets the user reorder the tabs by dragging their titles along the tab
        /// strip. Pass <c>false</c> to turn dragging back off — the tabs keep the
        /// order they were dragged into. Use <see cref="OnReorder"/> to persist the
        /// new order.
        /// </summary>
        public Pivot Reorderable(bool reorderable = true)
        {
            if (_sortable is null)
            {
                if (!reorderable) return this;

                _sortable = new Sortable(_renderedTabs, new SortableOptions()
                {
                    animation = 150,
                    direction = "horizontal",
                    // Clicking a tab must never be lost to the drag machinery. Two halves to
                    // that: the press selects the tab immediately (see AttachEvents), and a
                    // drag only begins once the pointer has actually travelled, rather than
                    // on the first mousemove after the press - which is Sortable's default
                    // in fallback mode, and what made a click on a jittery press do nothing.
                    fallbackTolerance   = DragThresholdPx,
                    delay               = TouchDragDelayMs,
                    delayOnTouchOnly    = true, // a mouse press still picks the tab up at once
                    touchStartThreshold = DragThresholdPx, // a finger that moves scrolls the strip instead
                    // The underline shares the titlebar with the tabs, and the close
                    // icon has to stay a click target rather than a drag handle.
                    draggable       = "." + TabClass,
                    filter          = ".tss-pivot-tab-close",
                    preventOnFilter = false, // let the filtered click reach the close handler
                    // Titles are usually buttons, which Firefox refuses to drag with
                    // the native HTML5 API — the fallback drives it with mouse events.
                    forceFallback  = true,
                    fallbackOnBody = true,
                    ghostClass     = "tss-pivot-tab-ghost",
                    chosenClass    = "tss-pivot-tab-chosen",
                    dragClass      = "tss-pivot-tab-drag",
                    fallbackClass  = "tss-pivot-tab-fallback",
                    onStart        = e => _renderedTabs.classList.add("tss-pivot-reordering"),
                    onEnd          = e => FinishReorder(e)
                });
            }

            _sortable.Disabled = !reorderable;
            return this;
        }

        /// <summary>
        /// Registers a callback invoked after the user drags a tab into a new
        /// position. Requires <see cref="Reorderable"/>.
        /// </summary>
        public Pivot OnReorder(PivotEventHandler<PivotReorderEvent> onReorder)
        {
            _reordered += onReorder;
            return this;
        }

        /// <summary>
        /// Gets the ids of the tabs, in the order they appear on the tab strip.
        /// </summary>
        public string[] TabIds => _orderedTabs.Select(t => t.Id).ToArray();

        /// <summary>
        /// Moves the tab with the given id to <paramref name="newIndex"/> on the tab
        /// strip, clamping the index into range. Does not raise <see cref="OnReorder"/>,
        /// which reports user-driven reordering only.
        /// </summary>
        public Pivot MoveTab(string id, int newIndex)
        {
            var oldIndex = _orderedTabs.FindIndex(t => t.Id == id);
            if (oldIndex < 0) return this;

            newIndex = Math.Max(0, Math.Min(newIndex, _orderedTabs.Count - 1));
            if (newIndex == oldIndex) return this;

            var tab = _orderedTabs[oldIndex];
            _orderedTabs.RemoveAt(oldIndex);
            _orderedTabs.Insert(newIndex, tab);
            ReorderDomToMatchTabs();
            TriggerAnimation();
            UpdateScrollState();

            return this;
        }

        // Sortable has already moved the title element; mirror that into _orderedTabs
        // and put the underline back where the rest of the component expects it.
        private void FinishReorder(SortableEvent e)
        {
            _renderedTabs.appendChild(_line); // Sortable may have dropped a tab past it
            _hoveredNav = null;

            var oldIndex = e.oldDraggableIndex;
            var newIndex = e.newDraggableIndex;
            var moved    = oldIndex != newIndex && oldIndex >= 0 && oldIndex < _orderedTabs.Count && newIndex >= 0 && newIndex < _orderedTabs.Count;
            Tab tab      = null;

            if (moved)
            {
                tab = _orderedTabs[oldIndex];
                _orderedTabs.RemoveAt(oldIndex);
                _orderedTabs.Insert(newIndex, tab);
            }

            // Snap before revealing: the line was parked during the drag, so animating
            // it in from its stale position would read as a glitch.
            TriggerAnimation(instant: true);
            _renderedTabs.classList.remove("tss-pivot-reordering");

            if (!moved) return;

            UpdateScrollState();
            _reordered?.Invoke(this, new PivotReorderEvent(tab.Id, oldIndex, newIndex, TabIds));
        }

        // True when the event landed on a closeable tab's X rather than on the tab itself.
        private static bool IsCloseButton(EventTarget target)
        {
            return target?.As<HTMLElement>().closest(".tss-pivot-tab-close") is object;
        }

        private void ReorderDomToMatchTabs()
        {
            foreach (var tab in _orderedTabs)
            {
                if (_renderedTitles.TryGetValue(tab, out var title))
                {
                    _renderedTabs.insertBefore(title, _line); // moving each in turn re-sorts the strip
                }
            }
        }

        /// <summary>
        /// Enables Ctrl+Alt+Right / Ctrl+Alt+Left to cycle through tabs in order
        /// while the pivot is mounted and focus is inside its container (or no
        /// element is focused). Safe to call multiple times — the handler is
        /// only registered once.
        /// </summary>
        public Pivot EnableCtrlTabSwitching()
        {
            if (_tabSwitchHandler is object) return this;

            _tabSwitchHandler = ev =>
            {
                if (!StylingContainer.IsMounted()) return;
                if (_orderedTabs.Count <= 1) return;

                var ke = ev.As<KeyboardEvent>();
                if (!ke.ctrlKey || !ke.altKey || ke.shiftKey || ke.metaKey) return;
                if (ke.key != "ArrowRight" && ke.key != "ArrowLeft") return;

                // Scope to focus within this pivot so multiple pivots on the
                // same page don't fight, while still firing when nothing is
                // focused (i.e. the user hasn't clicked anything yet).
                var active = document.activeElement;
                if (active is object && active != document.body && !StylingContainer.contains(active)) return;

                StopEvent(ev);
                NavigateBy(ke.key == "ArrowLeft" ? -1 : 1);
            };

            //Listened for only while the pivot is on the page, so the window does not hold it after it is gone.
            new WindowListenerWhileMounted("keydown", _tabSwitchHandler, () => StylingContainer);
            return this;
        }

        private void NavigateBy(int delta)
        {
            if (_orderedTabs.Count == 0) return;

            int currentIdx                 = _orderedTabs.FindIndex(t => t.Id == _currentSelectedID);
            if (currentIdx < 0) currentIdx = 0;

            int n       = _orderedTabs.Count;
            int nextIdx = ((currentIdx + delta) % n + n) % n;
            if (nextIdx == currentIdx) return;

            Select(_orderedTabs[nextIdx].Id);
        }

        /// <summary>
        /// Measures the strip again: the scroll arrows and the line under the selected tab. Call it after the space for the tabs
        /// changed.
        /// </summary>
        public void RefreshPivotSizes()
        {
            UpdateScrollState();
            TriggerAnimation();
        }

        internal Pivot Add(Tab tab)
        {
            if (_initiallySelectedID is null) _initiallySelectedID = tab.Id;
            _orderedTabs.Add(tab);
            var title = tab.RenderTitle();
            title.classList.add(TabClass);

            if (tab.Closeable)
            {
                // For the pointer only. A control inside a tab is not reachable to a screen reader (a tab's content is just
                // its name), so the keyboard closes the focused tab with Delete, as the ARIA tab pattern has it.
                var closeIcon = I(Att("tss-pivot-tab-close tss-fontsize-tiny " + UIcons.Cross.ToCssClass()));

                closeIcon.onclick = (e) =>
                {
                    StopEvent(e);
                    RequestCloseTab(tab);
                };

                title.setAttribute("aria-keyshortcuts", "Delete");
                title.addEventListener("keydown", e =>
                {
                    if (e.As<KeyboardEvent>().key != "Delete" || document.activeElement != title) return;
                    StopEvent(e);
                    RequestCloseTab(tab);
                });

                title.appendChild(closeIcon);
                title.classList.add("tss-pivot-tab-closeable");

                // A middle click closes the tab, the gesture every browser's tab strip teaches. The press is
                // swallowed too, or platforms that bind the middle button to autoscroll start scrolling the page.
                DelegatedEvents.On(title, "mousedown", e =>
                {
                    if (e.As<MouseEvent>().button == 1) e.preventDefault();
                });

                title.addEventListener("auxclick", e =>
                {
                    if (e.As<MouseEvent>().button != 1) return;

                    StopEvent(e);
                    RequestCloseTab(tab);
                });
            }
            title.setAttribute("role",          "tab");
            title.setAttribute("aria-selected", "false");
            title.tabIndex = -1;
            _renderedTitles.Add(tab, title);
            AttachEvents(tab.Id, title);
            _renderedTabs.insertBefore(title, _line); // keep _line as last child

            if (_isRendered && _orderedTabs.Count == 1)
            {
                Select(tab.Id);
            }

            UpdateTitlebarVisibility();
            UpdateScrollState();

            return this;
        }

        private void AttachScrollerEvents()
        {
            // Convert vertical wheel motion (typical mouse) into horizontal scrolling.
            // This listener calls preventDefault() so it must be non-passive; mark it
            // explicitly so the browser doesn't have to guess.
            _scroller.addEventListener("wheel", (Action<Event>)(e =>
            {
                var we = e.As<WheelEvent>();

                if (Math.Abs(we.deltaY) > Math.Abs(we.deltaX))
                {
                    _scroller.scrollLeft += we.deltaY;
                    e.preventDefault();
                }
            }), new AddEventListenerOptions { passive = false });

            _scroller.addEventListener("scroll", e => UpdateScrollButtons());

            // ARIA tablist keyboard navigation. Arrow keys move and activate the
            // adjacent tab, Home/End jump to the first/last tab.
            _renderedTabs.addEventListener("keydown", e =>
            {
                var ke = e.As<KeyboardEvent>();

                if (ke.key == "ArrowLeft" || ke.key == "ArrowRight" || ke.key == "Home" || ke.key == "End")
                {
                    StopEvent(e);
                    NavigateWithKey(ke.key);
                }
            });
        }

        private void NavigateWithKey(string key)
        {
            if (_orderedTabs.Count == 0) return;

            int currentIdx                 = _orderedTabs.FindIndex(t => t.Id == _currentSelectedID);
            if (currentIdx < 0) currentIdx = 0;

            int nextIdx = currentIdx;

            switch (key)
            {
                case "ArrowLeft": nextIdx  = (currentIdx - 1 + _orderedTabs.Count) % _orderedTabs.Count; break;
                case "ArrowRight": nextIdx = (currentIdx + 1) % _orderedTabs.Count; break;
                case "Home": nextIdx       = 0; break;
                case "End": nextIdx        = _orderedTabs.Count - 1; break;
            }

            if (nextIdx != currentIdx)
            {
                var nextTab = _orderedTabs[nextIdx];
                Select(nextTab.Id);

                if (_renderedTitles.TryGetValue(nextTab, out var nextTitle))
                {
                    nextTitle.focus();
                }
            }
        }

        private void ScrollByAmount(double dx)
        {
            _scroller.scrollLeft += dx;
        }

        private void UpdateScrollState()
        {
            if (!StylingContainer.IsMounted()) return;
            UpdateScrollButtons();
            UpdateMoreVisibility();
        }

        private void UpdateScrollButtons()
        {
            var canScrollLeft  = _scroller.scrollLeft > 0;
            var canScrollRight = _scroller.scrollLeft + _scroller.clientWidth < _scroller.scrollWidth - 1; // -1 for sub-pixel rounding
            _scrollLeftBtn.Render().style.display  = canScrollLeft ? "" : "none";
            _scrollRightBtn.Render().style.display = canScrollRight ? "" : "none";
        }

        private void UpdateMoreVisibility()
        {
            var more = _moreBtn.Render();
            more.style.display = _orderedTabs.Count > 0 ? "" : "none";

            // With every tab in view the menu only repeats the strip: still there for the pointer, but not one
            // more Tab stop after every tab list on the page.
            var overflows = _scroller.scrollWidth - 1 > _scroller.clientWidth;
            more.tabIndex = overflows ? 0 : -1;
        }

        private void UpdateTitlebarVisibility()
        {
            var hide = _hideIfSingle && _orderedTabs.Count <= 1;
            _titlebarWrapper.style.display = hide ? "none" : "";
        }

        private void ShowAllTabs()
        {
            var items = new ContextMenu.Item[_orderedTabs.Count];

            for (int i = 0; i < _orderedTabs.Count; i++)
            {
                var tab   = _orderedTabs[i];
                var title = _renderedTitles[tab];
                var clone = title.cloneNode(true).As<HTMLElement>();
                clone.classList.remove("tss-pivot-titlebar-hidden-overflow");
                KeyboardNavigation.StripTabSemantics(clone);

                // The cloned close icon is non-functional inside the menu; strip it
                // so the user gets a clean title row.
                var removedCloseSlot = false;

                foreach (var x in clone.querySelectorAll(".tss-pivot-tab-close").ToList())
                {
                    x.As<HTMLElement>().remove();
                    removedCloseSlot = true;
                }

                // On a closeable tab the unsaved-changes marker lives in that slot, so hand
                // it back as a plain element or the menu loses the state. A tab without one
                // draws the marker on the title itself, which the clone already carries.
                if (removedCloseSlot && clone.classList.contains(TabSaveIndicator.NeedsSavingClass))
                {
                    clone.appendChild(Div(Att("tss-pivot-tab-mark")));
                }

                // The clone is a copy of the title, not the tab itself, so it must not keep
                // its ids — a lookup by id (e.g. TabSaveIndicator marking a tab dirty) has to
                // keep finding the real title while this menu is open. Classes are kept, so a
                // dirty tab still shows its marker in the menu.
                var id = tab.Id;
                items[i] = ContextMenuItem(Raw(clone)).OnClick(() => Select(id));
            }
            ContextMenu().Items(items).ShowFor(_moreBtn);
        }

        /// <summary>
        /// Invoked by the tab's close button. When the tab supplies an
        /// <see cref="Tab.OnBeforeClose"/> guard (e.g. to confirm discarding
        /// unsaved changes), it is awaited first and the tab is only removed
        /// if the guard resolves <c>true</c>. Tabs without a guard close
        /// immediately, exactly as before.
        /// </summary>
        private void RequestCloseTab(Tab tab)
        {
            if (tab.OnBeforeClose is null)
            {
                RemoveTab(tab.Id);
                return;
            }

            RequestCloseTabAsync(tab).FireAndForget();
        }

        private async Task RequestCloseTabAsync(Tab tab)
        {
            var canClose = await tab.OnBeforeClose();

            if (canClose)
            {
                RemoveTab(tab.Id);
            }
        }

        /// <summary>
        /// Removes a tab. If it was the open one, its neighbour is opened instead.
        /// </summary>
        public void RemoveTab(string id)
        {
            var tab = _orderedTabs.FirstOrDefault(t => t.Id == id);

            if (tab is object)
            {
                var index = _orderedTabs.IndexOf(tab);

                _orderedTabs.Remove(tab);

                var hadFocus = false;

                if (_renderedTitles.TryGetValue(tab, out var renderedTitle))
                {
                    hadFocus = renderedTitle.contains(document.activeElement);
                    _renderedTabs.removeChild(renderedTitle);
                    _renderedTitles.Remove(tab);
                }

                if (_currentSelectedID == id)
                {
                    if (_isRendered && _orderedTabs.Count > 0)
                    {
                        // Closing the selected tab lands on its neighbour - the one that took its place on the
                        // strip, or the last tab when it was the last - rather than jumping back to the first.
                        Select(_orderedTabs[Math.Min(index, _orderedTabs.Count - 1)].Id);
                    }
                }

                if (_initiallySelectedID == id)
                {
                    _initiallySelectedID = null;
                }

                // Closed from the keyboard: the focus stays on the strip, on the tab now selected, not on the body.
                if (hadFocus && _orderedTabs.Count > 0) _selectedNav?.focus();

                tab.OnClosed?.Invoke();

                UpdateTitlebarVisibility();
                UpdateScrollState();
            }
        }

        private void AttachEvents(string id, HTMLElement title)
        {
            // The press selects, not the release. A tab strip that can also be dragged has no
            // other option: the drag takes the pointer over as soon as it has travelled its
            // threshold, and the click that would have followed either never fires or fires on
            // whatever the tab was moved past - which is the "clicking a tab does nothing"
            // that a slightly dragged click produced. Every browser's tab strip and VS Code's
            // switch on the press for the same reason, and nothing is lost by it: selecting is
            // what the press was going to do anyway, and a drag that follows still reorders.
            //
            // mousedown rather than pointerdown deliberately. A touch that ends up scrolling
            // the strip never produces one - the browser only synthesizes the mouse events for
            // a tap that stayed put - so a swipe does not select the tab it started on.
            DelegatedEvents.On(title, "mousedown", e =>
            {
                var me = e.As<MouseEvent>();

                if (me.button != 0) return;                     // the middle button closes, the right one opens a menu
                if (me.ctrlKey || me.metaKey || me.altKey) return; // a modified press is not a plain activation
                if (IsCloseButton(me.target)) return;           // pressing the X closes the tab, it does not raise it

                Select(id);
            });

            // Still on click for the keyboard: Enter and Space on a focused tab arrive as a
            // synthesized click and nothing else. Select is a no-op when the tab is already
            // the current one, so the click that follows a mouse press costs nothing.
            // Delegated: the title is a component of the caller's, and a direct listener here would run
            // before the handlers of what it holds, and its StopEvent would keep the click from them.
            DelegatedEvents.On(title, "click", e =>
            {
                StopEvent(e);
                Select(id);
            });

            DelegatedEvents.On(title, "mouseover", e =>
            {
                _hoveredNav = title;
                TriggerAnimation();
            });

            title.onmouseleave = e =>
            {
                if (_hoveredNav == title)
                {
                    _hoveredNav = null;
                    TriggerAnimation();
                }
            };
        }

        /// <summary>
        /// Runs the callback before the tab changes. Cancel the event to stay on the current tab.
        /// </summary>
        public Pivot OnBeforeNavigate(PivotEventHandler<PivotBeforeNavigateEvent> onBeforeNavigate)
        {
            _beforeNavigated += onBeforeNavigate;
            return this;
        }

        /// <summary>
        /// Runs the callback after the tab has changed, by the user or from code.
        /// </summary>
        public Pivot OnNavigate(PivotEventHandler<PivotNavigateEvent> onNavigate)
        {
            _navigated += onNavigate;
            return this;
        }

        /// <summary>
        /// Opens the tab with this id; an unknown id is ignored. <paramref name="refresh"/> opens it again when it is already
        /// open.
        /// </summary>
        public Pivot Select(string id, bool refresh = false)
        {
            if (_currentSelectedID != id || refresh)
            {
                var tab = _orderedTabs.FirstOrDefault(t => t.Id == id);

                if (tab is object)
                {
                    Select(tab);
                }
            }
            return this;
        }

        private Pivot Select(Tab tab)
        {
            if (!_isRendered)
            {
                _initiallySelectedID = tab.Id;
                return this;
            }

            var pbne = new PivotBeforeNavigateEvent(_currentSelectedID, tab.Id);

            _beforeNavigated?.Invoke(this, pbne);

            if (pbne.Canceled) return this;

            var title = _renderedTitles[tab];

            HTMLElement content = Div(Att());
            content.style.width     = "100%";
            content.style.minHeight = "100%";

            try
            {
                content = tab.RenderContent();
            }
            catch (Exception E)
            {
                content.textContent = E.ToString();
            }

            ClearChildrenExceptCached();

            if (tab.KeepCached)
            {
                content.classList.add("tss-pivot-keep-cached");
                content.classList.remove("tss-pivot-cached-hidden");
            }

            _renderedContent.appendChild(content);

            var previousID = _currentSelectedID;

            _currentSelectedID = tab.Id;
            UpdateTitleStyles(title);
            ScrollIntoView(title);
            TriggerAnimation();

            _observable.Value = _currentSelectedID;

            var pne = new PivotNavigateEvent(_currentSelectedID, tab.Id, previousID);

            _navigated?.Invoke(this, pne);

            return this;
        }

        /// <summary>
        /// Returns an observable that tracks the id of the currently-selected tab.
        /// </summary>
        public IObservable<string> AsObservable() => _observable;

        /// <summary>
        /// Programmatically selects a tab by id as part of a two-way binding.
        /// </summary>
        public void SetBoundValue(string value)
        {
            if (string.IsNullOrEmpty(value)) return;
            Select(value);
        }

        private void ScrollIntoView(HTMLElement target)
        {
            if (!_scroller.IsMounted()) return;
            var tabLeft   = (double)target.offsetLeft;
            var tabRight  = tabLeft + target.offsetWidth;
            var viewLeft  = _scroller.scrollLeft;
            var viewRight = viewLeft + _scroller.clientWidth;

            if (tabLeft < viewLeft)
            {
                _scroller.scrollLeft = tabLeft;
            }
            else if (tabRight > viewRight)
            {
                _scroller.scrollLeft = tabRight - _scroller.clientWidth;
            }
        }

        private void ClearChildrenExceptCached()
        {
            foreach (var el in _renderedContent.children)
            {
                if (el.classList.contains("tss-pivot-keep-cached"))
                {
                    el.classList.add("tss-pivot-cached-hidden");
                }
                else
                {
                    _renderedContent.removeChild(el);
                }
            }
        }

        private void UpdateTitleStyles(HTMLElement title)
        {
            foreach (var v in _renderedTitles.Values)
            {
                if (v == title)
                {
                    v.classList.add("tss-pivot-selected-title");
                    v.setAttribute("aria-selected", "true");
                    v.tabIndex = 0;
                }
                else
                {
                    v.classList.remove("tss-pivot-selected-title");
                    v.setAttribute("aria-selected", "false");
                    v.tabIndex = -1;
                }
            }
            _selectedNav = title;
            KeyboardNavigation.LinkPanel(title, _renderedContent);
        }

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public HTMLElement Render()
        {
            if (!_isRendered)
            {
                _isRendered = true; //Sets before calling Select, so it does its thing

                if (_initiallySelectedID != _currentSelectedID)
                {
                    _firstRender = true;
                    Select(_initiallySelectedID);
                }

                _ro = new ResizeObserver((entries, obs) =>
                {
                    UpdateScrollState();
                    TriggerAnimation();
                });

                _ro.observe(StylingContainer);

                DomObserver.WhenMounted(StylingContainer, () =>
                {
                    UpdateScrollState();
                    if (_selectedNav != null) ScrollIntoView(_selectedNav);
                    TriggerAnimation();

                    //Also do on a timeout to account for animations on modals
                    window.setTimeout((_) =>
                    {
                        UpdateScrollState();
                        if (_selectedNav != null) ScrollIntoView(_selectedNav);
                        TriggerAnimation();
                    }, 1000);
                });

                DomObserver.WhenRemoved(StylingContainer, () => _ro.unobserve(StylingContainer));
            }

            return StylingContainer;
        }

        private void TriggerAnimation(bool instant = false)
        {
            var target = _hoveredNav ?? _selectedNav;
            if (target is null) return;

            // offsetLeft/offsetWidth are relative to the titlebar, which is the line's
            // offsetParent (it's position: relative). This stays correct regardless of
            // scroll position. CSS transitions on .tss-pivot-line interpolate width/left.
            if (_firstRender || instant)
            {
                // Snap to position on first render so the line doesn't animate in from 0/0.
                _line.classList.add("tss-pivot-line-instant");
                _line.style.width = target.offsetWidth + "px";
                _line.style.left  = target.offsetLeft + "px";
                // Read offsetWidth to flush the layout before re-enabling the transition.
                var _flush = _line.offsetWidth;
                _line.classList.remove("tss-pivot-line-instant");
                _firstRender = false;
                return;
            }

            _line.style.width = target.offsetWidth + "px";
            _line.style.left  = target.offsetLeft + "px";
        }

        internal sealed class Tab
        {
            /// <summary>
            /// Initializes a new instance of this class.
            /// </summary>
            public Tab(string id, Func<IComponent> titleCreator, Func<IComponent> contentCreator, bool cached = false, bool closeable = false, Action onClosed = null, Func<Task<bool>> onBeforeClose = null)
            {
                Id               = id;
                _canCacheContent = cached;
                _contentCreator  = contentCreator;
                _titleCreator    = titleCreator;
                Closeable        = closeable;
                OnClosed         = onClosed;
                OnBeforeClose    = onBeforeClose;
            }

            internal bool             KeepCached    => _canCacheContent;
            internal bool             Closeable     { get; }
            internal Action           OnClosed      { get; }
            internal Func<Task<bool>> OnBeforeClose { get; }

            private          Func<IComponent> _titleCreator;
            private          Func<IComponent> _contentCreator;
            private          HTMLElement      _content;
            private readonly bool             _canCacheContent;

            /// <summary>
            /// Renders the content.
            /// </summary>
            public HTMLElement RenderContent()
            {
                if (_canCacheContent && _content is object)
                {
                    return _content;
                }
                else
                {
                    _content = _contentCreator().Render();
                    return _content;
                }
            }

            /// <summary>
            /// Sets the DOM id of the component.
            /// </summary>
            public string Id { get; }

            /// <summary>
            /// Renders the title.
            /// </summary>
            public HTMLElement RenderTitle() => _titleCreator().Render();
        }

        public sealed class PivotNavigateEvent : PivotEvent
        {
            internal PivotNavigateEvent(string currentPivot, string targetPivot, string previousPivot) : base(currentPivot, targetPivot) => PreviousPivot = previousPivot;

            /// <summary>
            /// Gets the id of the tab that was open before this one, or null for the first tab shown. <c>CurrentPivot</c> is
            /// already the new tab when this event is raised.
            /// </summary>
            public string PreviousPivot { get; }
        }

        public sealed class PivotReorderEvent
        {
            internal PivotReorderEvent(string tabId, int oldIndex, int newIndex, string[] tabIds)
            {
                TabId    = tabId;
                OldIndex = oldIndex;
                NewIndex = newIndex;
                TabIds   = tabIds;
            }

            /// <summary>
            /// Gets the id of the tab the user dragged.
            /// </summary>
            public string TabId { get; }

            /// <summary>
            /// Gets the position the dragged tab was at before the drag.
            /// </summary>
            public int OldIndex { get; }

            /// <summary>
            /// Gets the position the dragged tab was dropped at.
            /// </summary>
            public int NewIndex { get; }

            /// <summary>
            /// Gets the ids of every tab, in the order they now appear on the tab strip.
            /// </summary>
            public string[] TabIds { get; }
        }

        public class PivotBeforeNavigateEvent : PivotEvent
        {
            internal PivotBeforeNavigateEvent(string currentPivot, string targetPivot) : base(currentPivot, targetPivot) => Canceled = false;

            internal bool Canceled { get; private set; }

            /// <summary>
            /// Cancels the component's current operation.
            /// </summary>
            public void Cancel() => Canceled = true;
        }

        public abstract class PivotEvent
        {
            internal PivotEvent(string currentPivot, string targetPivot)
            {
                CurrentPivot = currentPivot;
                TargetPivot  = targetPivot;
            }
            /// <summary>
            /// The id of the tab open when the event is raised: before navigating the one being left, after it already the new one.
            /// </summary>
            public string CurrentPivot { get; }
            /// <summary>
            /// The id of the tab being opened.
            /// </summary>
            public string TargetPivot { get; }
        }
    }
}