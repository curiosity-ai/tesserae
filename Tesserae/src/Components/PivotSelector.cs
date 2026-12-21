using System;
using System.Collections.Generic;
using System.Linq;
using static Transpose.Core.dom;
using static Tesserae.UI;
using static TNT.T;

namespace Tesserae
{
    /// <summary>
    /// A standalone tab-selector strip that drives an external <see cref="Pivot"/>, used when the strip needs to be
    /// positioned independently of its panels.
    /// </summary>
    [Transpose.Name("tss.PivotSelector")]
    public class PivotSelector : IComponent, ISpecialCaseStyling, IBindableComponent<string>
    {
        public delegate void PivotEventHandler<TEventArgs>(PivotSelector sender, TEventArgs e);

        private event PivotEventHandler<PivotBeforeNavigateEvent> _beforeNavigated;
        private event PivotEventHandler<PivotNavigateEvent>       _navigated;

        private readonly SettableObservable<string> _observable = new SettableObservable<string>();

        private readonly List<Tab>   _orderedTabs = new List<Tab>();
        private readonly Dropdown    _dropdown;
        private readonly Stack       _commands;
        private readonly HTMLElement _renderedContent;

        private string _initiallySelectedID;
        private string _currentSelectedID;

        /// <summary>
        /// Gets the HTMLElement that should receive styling. Exposing the root as the
        /// styling container (via <see cref="ISpecialCaseStyling"/>) lets sizing helpers
        /// like .S() / .Grow() write directly onto the selector instead of an extra
        /// wrapper when it is placed inside a Stack or Grid, matching the pivot family.
        /// </summary>
        public HTMLElement StylingContainer { get; }

        /// <summary>
        /// Gets whether a sizing helper applied to this component should tag it so a wrapper-building container hoists the style onto the wrapper.
        /// </summary>
        public bool PropagateStylesToWrapper => true;

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public PivotSelector()
        {
            _dropdown        = Dropdown().Grow().MaxWidth(500.px()).MinWidth(new UnitSize("min(200px, 100%)"));
            _dropdown.AriaLabel("Select tab".t());
            _commands        = HStack().WS().NoShrink();
            _renderedContent = Div(Att("tss-pivotselector-content", role: "tabpanel"));

            var header = HStack().Children(_dropdown, _commands).WS().AlignItemsCenter().PaddingBottom(8.px());

            // Build the root as a flex column with the header and content pane as direct
            // children (rather than wrapping them through a Stack), so the content pane is
            // a real flex child that grows to fill and lays its active tab out like a Stack.
            StylingContainer = Div(Att("tss-pivotselector"), header.Render(), _renderedContent);

            _dropdown.OnInput((s, e) =>
            {
                var selected = _dropdown.SelectedItems.FirstOrDefault();

                if (selected != null)
                {
                    Select(selected.GetDataAs<string>());
                }
            });
        }

        /// <summary>
        /// Runs the callback before the tab changes. Cancel the event to stay on the current tab.
        /// </summary>
        public PivotSelector OnBeforeNavigate(PivotEventHandler<PivotBeforeNavigateEvent> onBeforeNavigate)
        {
            _beforeNavigated += onBeforeNavigate;
            return this;
        }

        /// <summary>
        /// Runs the callback after the tab has changed, by the user or from code.
        /// </summary>
        public PivotSelector OnNavigate(PivotEventHandler<PivotNavigateEvent> onNavigate)
        {
            _navigated += onNavigate;
            return this;
        }

        /// <summary>
        /// Sets the commands of the component.
        /// </summary>
        public PivotSelector SetCommands(params IComponent[] commands)
        {
            _commands.Children(commands);
            return this;
        }

        internal PivotSelector Add(Tab tab)
        {
            if (_initiallySelectedID is null) _initiallySelectedID = tab.Id;
            _orderedTabs.Add(tab);

            UpdateDropdownItems();

            if (_currentSelectedID is null && _initiallySelectedID == tab.Id)
            {
                Select(tab.Id);
            }

            return this;
        }

        private void UpdateDropdownItems()
        {
            _dropdown.Items(_orderedTabs.Select(t => DropdownItem(() => WithoutControls(t.CreateTitle())).SetData(t.Id).SelectedIf(t.Id == _currentSelectedID)).ToArray());
        }

        // A title is often a Button, and both places the dropdown draws it are controls already: the option in the list and
        // the box. So a title with a control in it is drawn as a picture of itself, redrawn when the title changes.
        private static IComponent WithoutControls(IComponent title)
        {
            var live = title.Render();

            if (!live.matches(CONTROLS) && live.querySelector(CONTROLS) is null) return title;

            var picture = Div(Att("tss-pivotselector-title"));

            void Draw()
            {
                ClearChildren(picture);
                picture.appendChild(PictureOf(live));
            }

            Draw();

            // The observer lives as long as the title does, so there is nothing to disconnect.
            new MutationObserver((_, __) => Draw()).observe(live, new MutationObserverInit { childList = true, subtree = true, characterData = true, attributes = true });

            return Raw(picture);
        }

        private const string CONTROLS = "button, a, input, select, textarea, [role=button], [role=link], [tabindex]";

        private static Node PictureOf(Node source)
        {
            var element = source as HTMLElement;

            if (element is null) return source.cloneNode(true);

            var copy = element.matches(CONTROLS) ? Div(Att()) : element.cloneNode(false).As<HTMLElement>();

            copy.className     = element.className;
            copy.style.cssText = element.style.cssText;
            copy.removeAttribute("id");

            for (var child = element.firstChild; child != null; child = child.nextSibling) copy.appendChild(PictureOf(child));

            return copy;
        }

        // The dropdown says which tab is open, but its own name is "Select tab", so the panel carries the tab's.
        private void NamePanelAfter(Tab tab)
        {
            var title = tab.CreateTitle().Render();
            var name  = string.IsNullOrWhiteSpace(title.textContent) ? title.getAttribute("aria-label") : title.textContent.Trim();

            if (string.IsNullOrWhiteSpace(name)) _renderedContent.removeAttribute("aria-label");
            else _renderedContent.setAttribute("aria-label", name);
        }

        /// <summary>
        /// Opens the tab with this id; an unknown id is ignored. <paramref name="refresh"/> opens it again when it is already
        /// open.
        /// </summary>
        public PivotSelector Select(string id, bool refresh = false)
        {
            if (_currentSelectedID != id || refresh)
            {
                var tab = _orderedTabs.FirstOrDefault(t => t.Id == id);

                if (tab is object)
                {
                    var pbne = new PivotBeforeNavigateEvent(_currentSelectedID, id);
                    _beforeNavigated?.Invoke(this, pbne);

                    if (pbne.Canceled)
                    {
                        UpdateDropdownItems();
                        return this;
                    }

                    var previousID = _currentSelectedID;

                    _currentSelectedID = id;

                    UpdateDropdownItems();

                    ClearChildren(_renderedContent);
                    _renderedContent.appendChild(tab.RenderContent());
                    NamePanelAfter(tab);

                    _observable.Value = _currentSelectedID;

                    var pne = new PivotNavigateEvent(_currentSelectedID, id, previousID);
                    _navigated?.Invoke(this, pne);
                }
            }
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

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public HTMLElement Render()
        {
            if (_currentSelectedID is null && _initiallySelectedID is object)
            {
                Select(_initiallySelectedID);
            }
            return StylingContainer;
        }

        internal sealed class Tab
        {
            /// <summary>
            /// Initializes a new instance of this class.
            /// </summary>
            public Tab(string id, Func<IComponent> titleCreator, Func<IComponent> contentCreator, bool cached = false)
            {
                Id               = id;
                _canCacheContent = cached;
                _contentCreator  = contentCreator;
                _titleCreator    = titleCreator;
            }

            private          Func<IComponent> _titleCreator;
            private          Func<IComponent> _contentCreator;
            private          HTMLElement      _content;
            private readonly bool             _canCacheContent;

            /// <summary>
            /// Sets the DOM id of the component.
            /// </summary>
            public string Id { get; }

            /// <summary>
            /// Builds the component shown as the tab's title.
            /// </summary>
            public IComponent CreateTitle() => _titleCreator();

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