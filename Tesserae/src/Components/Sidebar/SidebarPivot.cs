using System;
using System.Collections.Generic;
using System.Linq;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    [Transpose.Name("tss.SidebarSegmentedPivot")]
    public sealed class SidebarPivot : ISearchableSidebarItem
    {
        private readonly List<Tab> _orderedTabs = new List<Tab>();

        private readonly HTMLElement _renderedTabsOpen;
        private readonly HTMLElement _renderedTabsClosed;
        private readonly HTMLElement _renderedContentOpen;
        private readonly HTMLElement _renderedContentClosed;

        private readonly HTMLElement _openContainer;
        private readonly HTMLElement _closedContainer;

        private string _initiallySelectedID;
        private string _currentSelectedID;

        private readonly SettableObservable<string> _selectedObservable;
        private event Action<string> _onSelect;

        public bool IsSelected { get; set; }

        public IObservable<string> Selected => _selectedObservable;

        public IComponent CurrentRendered => _openContainer.IsMounted() ? Raw(_openContainer) : Raw(_closedContainer);

        public string Identifier { get; private set; }

        public string OwnIdentifier => Sidebar.GetOwnIdentifier(Identifier);

        public SidebarPivot OnSelect(Action<string> onSelect)
        {
            _onSelect += onSelect;
            return this;
        }

        public SidebarPivot(string identifier)
        {
            Identifier = identifier;

            _selectedObservable = new SettableObservable<string>();

            _renderedTabsOpen = Div(Att("tss-segmentedpivot-titlebar tss-sidebar-segmentedpivot-open", role: "tablist"));
            _renderedContentOpen = Div(Att("tss-segmentedpivot-content", role: "tabpanel"));

            _renderedTabsClosed = Div(Att("tss-segmentedpivot-titlebar tss-sidebar-segmentedpivot-closed", role: "tablist"));
            _renderedContentClosed = Div(Att("tss-segmentedpivot-content", role: "tabpanel"));

            KeyboardNavigation.AttachRoving(_renderedTabsOpen, "tab");
            // The closed rail stacks its tiles, so Up and Down walk them too.
            KeyboardNavigation.AttachRoving(_renderedTabsClosed, "tab", bothAxes: true);

            var wrapperOpen = Div(Att("tss-segmentedpivot-wrapper tss-sidebar-segmentedpivot-wrapper-open"), _renderedTabsOpen);
            _openContainer = Div(Att("tss-segmentedpivot tss-sidebar-segmentedpivot"), wrapperOpen, _renderedContentOpen);

            var wrapperClosed = Div(Att("tss-segmentedpivot-wrapper tss-sidebar-segmentedpivot-wrapper-closed"), _renderedTabsClosed);
            _closedContainer = Div(Att("tss-segmentedpivot tss-sidebar-segmentedpivot"), wrapperClosed, _renderedContentClosed);
        }

        public void AddGroupIdentifier(string groupIdentifier)
        {
            Identifier = Sidebar.WithGroupIdentifier(Identifier, groupIdentifier);
            foreach (var tab in _orderedTabs)
            {
                foreach(var item in tab.Items)
                {
                    item.AddGroupIdentifier(Identifier);
                }
            }
        }

        public SidebarPivot Add(string id, Func<IComponent> titleCreator, params ISidebarItem[] items)
        {
            var tab = new Tab(id, titleCreator, items);
            if (_initiallySelectedID is null) _initiallySelectedID = tab.Id;
            _orderedTabs.Add(tab);

            foreach (var item in items)
            {
                item.AddGroupIdentifier(Identifier);
            }

            // Open tab title
            var titleContainerOpen = Div(Att("tss-segmentedpivot-tab"));
            titleContainerOpen.setAttribute("role", "tab");
            KeyboardNavigation.MarkSelected(titleContainerOpen, false);
            AttachEvents(titleContainerOpen, tab.Id);
            titleContainerOpen.appendChild(tab.CreateTitle().Render());
            _renderedTabsOpen.appendChild(titleContainerOpen);

            // Closed tab title: the rail is too narrow for a title, so the tab becomes a tile showing the title's
            // icon alone, with the title's words as its tooltip. The icon is whatever the title renders first that
            // looks like one (UI.SegmentTitle(text, icon) puts an Icon first), read off the rendered title rather
            // than asked for, so a title built any other way still gets the tile. A title without an icon is shown
            // whole, clipped to the rail, as it always was.
            var titleContainerClosed = Div(Att("tss-segmentedpivot-tab"));
            titleContainerClosed.setAttribute("role", "tab");
            KeyboardNavigation.MarkSelected(titleContainerClosed, false);
            AttachEvents(titleContainerClosed, tab.Id);

            var closedTitle = tab.CreateTitle().Render();
            var closedIcon  = closedTitle.querySelector("i, img, svg, .tss-image");
            var closedText  = closedTitle.textContent?.Trim();

            if (closedIcon is object)
            {
                var icon = (HTMLElement)closedIcon;
                icon.style.paddingRight = ""; //SegmentTitle's spacing between the icon and its text

                titleContainerClosed.classList.add("tss-segmentedpivot-tab-icon");
                titleContainerClosed.appendChild(icon);

                if (!string.IsNullOrWhiteSpace(closedText))
                {
                    Raw(titleContainerClosed).Tooltip(closedText, placement: TooltipPlacement.Right);
                }
            }
            else
            {
                titleContainerClosed.appendChild(closedTitle);
            }

            _renderedTabsClosed.appendChild(titleContainerClosed);

            tab.OpenTitle = titleContainerOpen;
            tab.ClosedTitle = titleContainerClosed;

            if (_currentSelectedID is null && _initiallySelectedID == tab.Id)
            {
                Select(tab.Id);
            }

            return this;
        }

        private void AttachEvents(HTMLElement el, string id)
        {
            // Delegated: the title holds the caller's component, whose handlers must run first.
            DelegatedEvents.On(el, "keydown", e =>
            {
                if (e.As<KeyboardEvent>().key == " ") StopEvent(e);
            });
            DelegatedEvents.On(el, "keyup", e =>
            {
                var key = e.As<KeyboardEvent>().key;
                if (key == "Enter" || key == " ")
                {
                    StopEvent(e);
                    Select(id);
                }
            });
            DelegatedEvents.On(el, "click", e =>
            {
                StopEvent(e);
                Select(id);
            });
        }

        public SidebarPivot Select(string id, bool refresh = false)
        {
            if (_currentSelectedID != id || refresh)
            {
                var tab = _orderedTabs.FirstOrDefault(t => t.Id == id);
                if (tab is object)
                {
                    _currentSelectedID = id;
                    _selectedObservable.Value = id;
                    _onSelect?.Invoke(id);

                    foreach (var t in _orderedTabs)
                    {
                        KeyboardNavigation.MarkSelected(t.OpenTitle,   t.Id == id);
                        KeyboardNavigation.MarkSelected(t.ClosedTitle, t.Id == id);

                        if (t.Id == id)
                        {
                            t.OpenTitle.classList.add("tss-segmentedpivot-selected");
                            t.ClosedTitle.classList.add("tss-segmentedpivot-selected");
                        }
                        else
                        {
                            t.OpenTitle.classList.remove("tss-segmentedpivot-selected");
                            t.ClosedTitle.classList.remove("tss-segmentedpivot-selected");
                        }
                    }

                    KeyboardNavigation.LinkPanel(tab.OpenTitle,   _renderedContentOpen);
                    KeyboardNavigation.LinkPanel(tab.ClosedTitle, _renderedContentClosed);

                    ClearChildren(_renderedContentOpen);
                    ClearChildren(_renderedContentClosed);

                    foreach(var item in tab.Items)
                    {
                        _renderedContentOpen.appendChild(item.RenderOpen().Render());
                        _renderedContentClosed.appendChild(item.RenderClosed().Render());
                    }
                }
            }
            return this;
        }

        private void ClearChildren(HTMLElement element)
        {
            while(element.lastChild is object)
            {
                element.removeChild(element.lastChild);
            }
        }

        public void Collapse()
        {
            _openContainer.classList.add("tss-collapse");
            _closedContainer.classList.add("tss-collapse");
        }

        public void Show()
        {
            _openContainer.classList.remove("tss-collapse");
            _closedContainer.classList.remove("tss-collapse");
        }

        public IComponent RenderClosed()
        {
            if (_currentSelectedID is null && _initiallySelectedID is object)
            {
                Select(_initiallySelectedID);
            }
            return Raw(_closedContainer);
        }

        public IComponent RenderOpen()
        {
            if (_currentSelectedID is null && _initiallySelectedID is object)
            {
                Select(_initiallySelectedID);
            }
            return Raw(_openContainer);
        }

        public bool Search(string searchTerm)
        {
            if (string.IsNullOrWhiteSpace(searchTerm))
            {
                Show();
                var currentTab = _orderedTabs.FirstOrDefault(t => t.Id == _currentSelectedID);
                if (currentTab != null)
                {
                    foreach(var item in currentTab.Items)
                    {
                        if(item is ISearchableSidebarItem s) s.Search(searchTerm);
                        else item.Show();
                    }
                }
                return true;
            }

            var tab = _orderedTabs.FirstOrDefault(t => t.Id == _currentSelectedID);
            if (tab is null) return false;

            bool anyChildMatch = false;
            foreach (var item in tab.Items)
            {
                if (item is ISearchableSidebarItem s)
                {
                    if (s.Search(searchTerm)) anyChildMatch = true;
                }
                else
                {
                    item.Collapse();
                }
            }

            if (anyChildMatch)
            {
                Show();
                return true;
            }

            Collapse();
            return false;
        }

        internal sealed class Tab
        {
            public Tab(string id, Func<IComponent> titleCreator, ISidebarItem[] items)
            {
                Id = id;
                _titleCreator = titleCreator;
                Items = items;
            }

            private Func<IComponent> _titleCreator;
            public string Id { get; }
            public ISidebarItem[] Items { get; }
            public HTMLElement OpenTitle { get; set; }
            public HTMLElement ClosedTitle { get; set; }

            public IComponent CreateTitle() => _titleCreator();
        }
    }
}
