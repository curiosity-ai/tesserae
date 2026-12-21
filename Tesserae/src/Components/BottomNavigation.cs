using System;
using System.Collections.Generic;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// A phone app's bottom tab bar: a row of three to five top-level destinations, each an icon over a short label, with
    /// an optional count badge. One item is selected at a time (<c>aria-current</c>); the bar is a <c>nav</c> landmark,
    /// its items are links (when given an <c>href</c>) or buttons, and the arrow keys move between them.
    /// <para>
    /// Selection and badge counts change in place: <see cref="Select"/> moves two classes and two attributes, and
    /// <see cref="BottomNavigationItem.Badge(int)"/> rewrites one text node. Nothing is rebuilt.
    /// </para>
    /// <para>
    /// By default the bar sits where it is placed (the last child of a column <see cref="Stack"/>, say).
    /// <see cref="FixedToViewport"/> pins it to the bottom of the screen and <see cref="FixedToContainer"/> to the bottom
    /// of its nearest positioned ancestor; in both cases the content behind it needs room at its end. The bar pads itself
    /// by <c>env(safe-area-inset-bottom)</c>, which a page receives once its viewport meta says <c>viewport-fit=cover</c>.
    /// </para>
    /// </summary>
    [Transpose.Name("tss.BottomNavigation")]
    public sealed class BottomNavigation : IComponent, IBindableComponent<string>
    {
        private readonly HTMLElement                _root;
        private readonly List<BottomNavigationItem> _items      = new List<BottomNavigationItem>();
        private readonly SettableObservable<string> _observable = new SettableObservable<string>(null);
        private          Action<BottomNavigationItem> _onSelect;

        /// <summary>Creates an empty bottom navigation bar.</summary>
        public BottomNavigation()
        {
            _root = Nav(Att("tss-bottomnav"));
            _root.onkeydown = OnKeyDown;
        }

        /// <summary>The identifier of the selected item, or null when none is.</summary>
        public string SelectedId => _observable.Value;

        /// <summary>The items, in the order they are shown.</summary>
        public IReadOnlyList<BottomNavigationItem> Items => _items;

        /// <summary>Adds items at the end of the bar.</summary>
        public BottomNavigation Add(params BottomNavigationItem[] items)
        {
            foreach (var item in items)
            {
                if (item is null) continue;
                if (item.Owner is object && item.Owner != this) throw new InvalidOperationException($"The item '{item.Id}' is already in another BottomNavigation.");

                item.Owner = this;
                _items.Add(item);
                _root.appendChild(item.Render());
                item.SetSelected(item.Id == _observable.Value);
                item.UpdateTooltip(LabelsHidden);
            }

            return this;
        }

        /// <summary>Removes the item with this identifier, if there is one. Removing the selected item leaves nothing selected.</summary>
        public BottomNavigation Remove(string id)
        {
            var item = Find(id);

            if (item is object)
            {
                _items.Remove(item);
                item.Owner = null;
                _root.removeChild(item.Render());
                if (_observable.Value == id) _observable.Value = null;
            }

            return this;
        }

        /// <summary>Removes every item.</summary>
        public BottomNavigation Clear()
        {
            foreach (var item in _items) item.Owner = null;
            _items.Clear();
            ClearChildren(_root);
            _observable.Value = null;
            return this;
        }

        /// <summary>The item with this identifier, or null.</summary>
        public BottomNavigationItem Find(string id)
        {
            foreach (var item in _items)
            {
                if (item.Id == id) return item;
            }

            return null;
        }

        /// <summary>
        /// Selects the item with this identifier, or nothing when <paramref name="id"/> is null or names no item. It does
        /// not call <see cref="OnSelect"/>, which is for the user's own choice: call it from a router to mirror the page
        /// that is showing - including a page reached from somewhere else, such as a "More" item standing for every
        /// section that has no tab of its own.
        /// </summary>
        public BottomNavigation Select(string id)
        {
            var known = id is object && Find(id) is object;
            var value = known ? id : null;

            foreach (var item in _items) item.SetSelected(item.Id == value);

            _observable.Value = value;
            return this;
        }

        /// <summary>
        /// Called when the user picks an item, after it is selected - also when they tap the item that was already
        /// selected, which apps commonly read as "back to the top of this section". A link item still navigates.
        /// </summary>
        public BottomNavigation OnSelect(Action<BottomNavigationItem> onSelect)
        {
            _onSelect += onSelect;
            return this;
        }

        /// <summary>Pins the bar to the bottom of the screen (<c>position: fixed</c>).</summary>
        public BottomNavigation FixedToViewport(bool value = true)
        {
            _root.UpdateClassIf(value, "tss-bottomnav-fixed");
            if (value) _root.classList.remove("tss-bottomnav-docked");
            return this;
        }

        /// <summary>Pins the bar to the bottom of its nearest positioned ancestor (<c>position: absolute</c>).</summary>
        public BottomNavigation FixedToContainer(bool value = true)
        {
            _root.UpdateClassIf(value, "tss-bottomnav-docked");
            if (value) _root.classList.remove("tss-bottomnav-fixed");
            return this;
        }

        /// <summary>
        /// Shows the bar only while the body carries <c>tss-mobile</c> (see <c>Theme.EnableMobileDetection</c>), so one
        /// frame can hold both a sidebar for a laptop and this bar for a phone.
        /// </summary>
        public BottomNavigation MobileOnly(bool value = true)
        {
            _root.UpdateClassIf(value, "tss-bottomnav-mobile-only");
            return this;
        }

        /// <summary>
        /// Shows the icons alone. Every item keeps its label as its accessible name and as a tooltip, so the bar stays
        /// usable with a screen reader and findable by role and name.
        /// </summary>
        public BottomNavigation HideLabels(bool value = true)
        {
            _root.UpdateClassIf(value, "tss-bottomnav-no-labels");
            foreach (var item in _items) item.UpdateTooltip(value);
            return this;
        }

        internal bool LabelsHidden => _root.classList.contains("tss-bottomnav-no-labels");

        /// <inheritdoc />
        public IObservable<string> AsObservable() => _observable;

        /// <inheritdoc />
        public void SetBoundValue(string value) => Select(value);

        /// <inheritdoc />
        public HTMLElement Render() => _root;

        internal void Picked(BottomNavigationItem item)
        {
            Select(item.Id);
            _onSelect?.Invoke(item);
        }

        private void OnKeyDown(KeyboardEvent e)
        {
            var count = _items.Count;
            if (count == 0) return;

            var current = -1;

            for (var i = 0; i < count; i++)
            {
                if (_items[i].Render() == document.activeElement) current = i;
            }

            if (current < 0) return;

            int next;

            switch (e.key)
            {
                case "ArrowRight": next = (current + 1) % count; break;
                case "ArrowLeft":  next = (current - 1 + count) % count; break;
                case "Home":       next = 0; break;
                case "End":        next = count - 1; break;
                default: return;
            }

            e.preventDefault();
            _items[next].Render().focus();
        }
    }

    /// <summary>
    /// One destination of a <see cref="BottomNavigation"/>: an icon over a short label, a link when it has an
    /// <c>href</c> and a button otherwise, with an optional count badge or dot.
    /// </summary>
    [Transpose.Name("tss.BottomNavigationItem")]
    public sealed class BottomNavigationItem : IComponent
    {
        private readonly HTMLElement _root;
        private readonly HTMLElement _icon;
        private readonly HTMLElement _badge;
        private readonly HTMLElement _label;
        private readonly bool        _isLink;
        private          string      _text;
        private          int         _count;
        private          bool        _dot;
        private          bool        _tooltipAdded;
        private          Action      _onClick;
        private          Action      _stopFollowing;

        /// <summary>Creates an item that is a button.</summary>
        public BottomNavigationItem(string id, UIcons icon, string text) : this(id, icon, text, null) { }

        /// <summary>Creates an item that is a link to <paramref name="href"/> (a button when it is null or empty).</summary>
        public BottomNavigationItem(string id, UIcons icon, string text, string href, UIconsWeight weight = UIconsWeight.Regular)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentNullException(nameof(id));

            Id      = id;
            _text   = text ?? string.Empty;
            _isLink = !string.IsNullOrEmpty(href);

            _icon  = I(icon, weight, "tss-bottomnav-icon");
            _badge = Span(Att("tss-bottomnav-badge tss-bottomnav-badge-hidden"));
            _badge.setAttribute("aria-hidden", "true");
            _label = Span(Att("tss-bottomnav-label", text: _text));

            // Under the icon on screen, before it in the DOM: the name reads "Inbox, 3" and so does the item
            var glyph = Span(Att("tss-bottomnav-glyph"), _icon, _badge);

            if (_isLink)
            {
                _root = A(Att("tss-bottomnav-item tss-link-no-underline", href: href), _label, glyph);
            }
            else
            {
                _root = Button(Att("tss-bottomnav-item", type: "button"), _label, glyph);
            }

            _root.insertBefore(Text(" "), glyph); // apart as words, not only on screen

            _root.setAttribute("data-id", id);
            _root.onclick = e =>
            {
                // A link keeps its default, so the browser navigates (and opens it in a new tab when asked to).
                if (!_isLink) e.preventDefault();

                _onClick?.Invoke();
                Owner?.Picked(this);
            };

            UpdateName();
        }

        /// <summary>The identifier the bar selects this item by.</summary>
        public string Id { get; }

        /// <summary>The label.</summary>
        public string Text => _text;

        /// <summary>The badge count; 0 when no count is shown.</summary>
        public int Count => _count;

        /// <summary>Whether the item is the bar's selected one.</summary>
        public bool IsSelected { get; private set; }

        internal BottomNavigation Owner { get; set; }

        /// <summary>Changes the label in place.</summary>
        public BottomNavigationItem SetText(string text)
        {
            _text = text ?? string.Empty;
            _label.textContent = _text;
            UpdateName();
            return this;
        }

        /// <summary>Changes the icon in place.</summary>
        public BottomNavigationItem SetIcon(UIcons icon, UIconsWeight weight = UIconsWeight.Regular)
        {
            _icon.className = $"{Tesserae.Icon.Transform(icon, weight)} tss-bottomnav-icon";
            return this;
        }

        /// <summary>
        /// Shows a count over the icon: hidden at 0, "99+" above 99. The count is also read as part of the item's
        /// accessible name ("Inbox, 3"). Writing a new count rewrites the badge's text and nothing else.
        /// </summary>
        public BottomNavigationItem Badge(int count)
        {
            StopFollowing();
            SetCount(count);
            return this;
        }

        /// <summary>
        /// Follows <paramref name="count"/> while the item is on the page: the current value is shown straight away,
        /// each change rewrites the badge, and the subscription is dropped when the item leaves the page (and taken
        /// again if it comes back), so a long-lived observable does not keep a discarded bar alive.
        /// </summary>
        public BottomNavigationItem Badge(IObservable<int> count)
        {
            if (count is null) throw new ArgumentNullException(nameof(count));

            StopFollowing();

            var bound     = true;
            var observing = false;

            ObservableEvent.ValueChanged<int> write = SetCount;

            void Mounted()
            {
                if (!bound || observing) return;
                observing = true;
                count.Observe(write);
                DomObserver.WhenRemoved(_root, Removed);
            }

            void Removed()
            {
                if (!observing) return;
                observing = false;
                count.StopObserving(write);
                if (bound) DomObserver.WhenMounted(_root, Mounted);
            }

            SetCount(count.Value);

            if (_root.IsMounted()) Mounted();
            else DomObserver.WhenMounted(_root, Mounted);

            _stopFollowing = () =>
            {
                bound = false;

                if (observing)
                {
                    observing = false;
                    count.StopObserving(write);
                }
            };

            return this;
        }

        /// <summary>Shows a dot over the icon, for "something new" without a number. A count, when there is one, wins.</summary>
        public BottomNavigationItem Dot(bool value = true)
        {
            _dot = value;
            UpdateBadge();
            return this;
        }

        /// <summary>Draws the badge in the warning colour instead of the danger colour.</summary>
        public BottomNavigationItem BadgeWarning(bool value = true)
        {
            _badge.UpdateClassIf(value, "tss-bottomnav-badge-warning");
            return this;
        }

        /// <summary>Draws the badge in the primary colour instead of the danger colour.</summary>
        public BottomNavigationItem BadgePrimary(bool value = true)
        {
            _badge.UpdateClassIf(value, "tss-bottomnav-badge-primary");
            return this;
        }

        /// <summary>Called when the user picks this item, before the bar's own <see cref="BottomNavigation.OnSelect"/>.</summary>
        public BottomNavigationItem OnClick(Action onClick)
        {
            _onClick += onClick;
            return this;
        }

        /// <inheritdoc />
        public HTMLElement Render() => _root;

        internal void SetSelected(bool selected)
        {
            IsSelected = selected;
            _root.UpdateClassIf(selected, "tss-bottomnav-selected");

            if (selected) _root.setAttribute("aria-current", _isLink ? "page" : "true");
            else _root.removeAttribute("aria-current");
        }

        internal void UpdateTooltip(bool labelsHidden)
        {
            // Only once, and only when the label is not on screen: a tooltip repeating a visible label is noise.
            if (labelsHidden && !_tooltipAdded)
            {
                _tooltipAdded = true;
                this.Tooltip(_text);
            }
        }

        private void SetCount(int count)
        {
            _count = count < 0 ? 0 : count;
            UpdateBadge();
            UpdateName();
        }

        private void UpdateBadge()
        {
            var text = _count > 99 ? "99+" : _count > 0 ? _count.ToString() : string.Empty;

            if (_badge.textContent != text) _badge.textContent = text;

            _badge.UpdateClassIf(_count == 0 && !_dot, "tss-bottomnav-badge-hidden");
            _badge.UpdateClassIf(_count == 0 && _dot,  "tss-bottomnav-badge-dot");
        }

        private void UpdateName()
        {
            _root.setAttribute("aria-label", _count > 0 ? _text + ", " + _count : _text);
        }

        private void StopFollowing()
        {
            _stopFollowing?.Invoke();
            _stopFollowing = null;
        }
    }
}
