using System;
using System.Collections.Generic;
using System.Linq;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// A group of icon buttons of which exactly one is selected at a time, like a segmented control.
    /// </summary>
    [Transpose.Name("tss.IconToggle")]
    public class IconToggle<T> : IComponent, IBindableComponent<T>, IRoundedStyle, ICanValidate<IconToggle<T>>
    {
        private readonly Stack                    _stack;
        private readonly Dictionary<Item, Button> _items;
        private readonly SettableObservable<T>    _itemsObservable;

        // Counts the selection changes made through Select. The observable notifies on a later tick, so a
        // Select (or binding) made just before OnChange would otherwise reach the new handler as a change.
        // OnChange compares against this count to skip a notification that was already pending.
        private int _changeCount;

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public IconToggle(Item[] items)
        {
            if (items == null || items.Length == 0)
            {
                throw new ArgumentException("An IconToggle needs at least one item.", nameof(items));
            }

            _stack = HStack().NoDefaultMargin().Class("tss-icon-toggle").NoWrap();
            _items = new Dictionary<Item, Button>();

            // A disabled item can't be clicked, so it can't be the one the control starts on either.
            var initial = items.FirstOrDefault(i => !i.IsDisabled) ?? items[0];

            _itemsObservable = new SettableObservable<T>(initial.Data);

            foreach (var item in items)
            {
                var b = Button().InField().Class("tss-icon-toggle-item").SetIcon(item.Icon).OnClick(() => Select(item.Data));

                // The text before the tooltip: a tooltip names a button that has no text, and one added first would
                // name an item "Align left" whose visible label says "Left".
                if (!string.IsNullOrEmpty(item.Text))
                {
                    b.SetText(item.Text);
                }

                b.Tooltip(item.Tooltip);
                b.Render().setAttribute("role", "radio");

                if (item.IsDisabled)
                {
                    b.Disabled();
                }

                if (item.IsHidden)
                {
                    b.Render().classList.add("tss-collapse");
                }

                _items[item] = b;
                _stack.Add(b);
            }

            // One choice among a few is a radio group: one Tab stop, the arrow keys move the selection.
            _stack.Render().setAttribute("role", "radiogroup");
            KeyboardNavigation.AttachRoving(_stack.Render(), "radio", bothAxes: true);

            // The initial value is already in the observable, so paint it too — otherwise the control
            // renders with no visible selection until something calls Select.
            MarkSelected(initial.Data);
        }

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public HTMLElement Render() => _stack.Render();

        /// <summary>
        /// Selects the item carrying the given data. Values that don't match any item are ignored.
        /// </summary>
        public IconToggle<T> Select(T item)
        {
            if (TrySelect(item)) _field?.RaiseChanged();

            return this;
        }

        private bool TrySelect(T item)
        {
            if (!_items.Keys.Any(k => EqualityComparer<T>.Default.Equals(k.Data, item)))
            {
                return false;
            }

            MarkSelected(item);

            if (EqualityComparer<T>.Default.Equals(_itemsObservable.Value, item)) return false;

            _changeCount++;
            _itemsObservable.Value = item;

            return true;
        }

        private FieldValidation _field;

        private FieldValidation Field => _field ?? (_field = new FieldValidation(_stack.Render(), new HTMLElement[] { _stack.Render() }));

        /// <summary>
        /// Gets or sets the validation error message displayed beneath the component.
        /// </summary>
        public string Error
        {
            get => Field.Error;
            set => Field.Error = value;
        }

        /// <summary>
        /// Gets or sets a value indicating whether the component is currently in an invalid state.
        /// </summary>
        public bool IsInvalid
        {
            get => Field.IsInvalid;
            set => Field.IsInvalid = value;
        }

        /// <summary>
        /// Attaches a handler to the component's value-changed event. This is what validation listens to.
        /// </summary>
        public void Attach(ComponentEventHandler<IconToggle<T>> handler) => Field.Attach(() => handler(this));

        /// <summary>
        /// Gets or sets a value indicating whether the component is interactive (enabled).
        /// </summary>
        public bool IsEnabled
        {
            get => !_stack.Render().classList.contains("tss-icon-toggle-disabled");
            set => Disabled(!value);
        }

        /// <summary>
        /// Gets the currently selected data.
        /// </summary>
        public T Selected => _itemsObservable.Value;

        /// <summary>
        /// Returns the component's state as a(n) observable.
        /// </summary>
        public IObservable<T> AsObservable() => _itemsObservable;

        /// <summary>
        /// Programmatically selects an item as part of a two-way binding.
        /// Values that don't match any item are ignored.
        /// </summary>
        public void SetBoundValue(T value)
        {
            TrySelect(value);
            _field?.RaiseBound();
        }

        /// <summary>
        /// Calls the handler whenever the selection changes, but not for the initial selection,
        /// nor for a <see cref="Select"/> or binding made before this call.
        /// </summary>
        public IconToggle<T> OnChange(Action<IconToggle<T>, T> onChange)
        {
            var reportedChanges = _changeCount;

            _itemsObservable.ObserveFutureChanges(value =>
            {
                // No Select since the last call: this is the notification of a change made before
                // OnChange was registered (the initial selection), so it is not a change for this handler.
                if (_changeCount == reportedChanges) return;

                reportedChanges = _changeCount;
                onChange(this, value);
            });

            return this;
        }

        /// <summary>
        /// Renders a denser control, for toolbars and other tight spots.
        /// </summary>
        public IconToggle<T> Compact()
        {
            var element = _stack.Render();
            element.classList.remove("tss-icon-toggle-large");
            element.classList.add("tss-icon-toggle-compact");

            return this;
        }

        /// <summary>
        /// Renders a roomier control, for use as a primary, page-level switch.
        /// </summary>
        public IconToggle<T> Large()
        {
            var element = _stack.Render();
            element.classList.remove("tss-icon-toggle-compact");
            element.classList.add("tss-icon-toggle-large");

            return this;
        }

        /// <summary>
        /// Stacks the items top to bottom instead of left to right.
        /// </summary>
        public IconToggle<T> Vertical()
        {
            _stack.Vertical();
            _stack.Render().classList.add("tss-icon-toggle-vertical");

            return this;
        }

        /// <summary>
        /// Stacks the items left to right, the default.
        /// </summary>
        public IconToggle<T> Horizontal()
        {
            _stack.Horizontal();
            _stack.Render().classList.remove("tss-icon-toggle-vertical");

            return this;
        }

        /// <summary>
        /// Stretches the control to the width of its container, with every item taking an equal share.
        /// </summary>
        public IconToggle<T> FullWidth()
        {
            _stack.Render().classList.add("tss-icon-toggle-full-width");

            return this;
        }

        /// <summary>
        /// Marks the control as an AI one - picking which way a model should work, or which of its answers
        /// to look at. The track takes the purple-to-blue tint, the unselected items the accent, and the
        /// selected pill is filled with the gradient: the selected segment is the one filled action on the
        /// control, which is the same thing <see cref="Button"/>'s AI variant says.
        /// </summary>
        /// <param name="strongEffect">Asks for the louder form of the AI styling. A custom theme that tones the AI
        /// look down (e.g. Tesserae.Themes.Curiosity) brings more of it back for this element; the default theme
        /// draws both forms the same today. Sets the <c>tss-ai-strong</c> class.</param>
        public IconToggle<T> AI(bool value = true, bool strongEffect = false)
        {
            _stack.Render().UpdateClassIf(value, "tss-ai");
            _stack.Render().UpdateClassIf(value && strongEffect, "tss-ai-strong");

            return this;
        }

        /// <summary>
        /// Configures whether the whole control is disabled.
        /// </summary>
        public IconToggle<T> Disabled(bool value = true)
        {
            foreach (var kv in _items)
            {
                // An item disabled on its own stays disabled when the control is re-enabled.
                kv.Value.Disabled(value || kv.Key.IsDisabled);
            }

            _stack.Render().UpdateClassIf(value, "tss-icon-toggle-disabled");

            if (value) _stack.Render().setAttribute("aria-disabled", "true");
            else _stack.Render().removeAttribute("aria-disabled");

            return this;
        }

        /// <summary>
        /// Configures whether the whole control is hidden. A hidden control takes no space.
        /// </summary>
        public IconToggle<T> Hidden(bool value = true)
        {
            _stack.Render().UpdateClassIf(value, "tss-collapse");

            return this;
        }

        /// <summary>
        /// Shows or hides the item carrying the given data, at any time. Values that don't match any item are ignored.
        /// Hiding the selected item doesn't change the selection.
        /// </summary>
        public IconToggle<T> SetItemHidden(T item, bool hidden = true)
        {
            foreach (var kv in _items)
            {
                if (EqualityComparer<T>.Default.Equals(kv.Key.Data, item))
                {
                    kv.Value.Render().UpdateClassIf(hidden, "tss-collapse");
                }
            }

            return this;
        }

        private void MarkSelected(T item)
        {
            foreach (var kv in _items)
            {
                KeyboardNavigation.MarkSelected(kv.Value.Render(), EqualityComparer<T>.Default.Equals(kv.Key.Data, item), "aria-checked");

                if (EqualityComparer<T>.Default.Equals(kv.Key.Data, item))
                {
                    kv.Value.Class("tss-icon-toggle-item-selected");
                }
                else
                {
                    kv.Value.RemoveClass("tss-icon-toggle-item-selected");
                }
            }
        }

        public class Item
        {
            /// <summary>
            /// Initializes a new instance of this class.
            /// </summary>
            public Item(UIcons icon, string tooltip, T data, string text = null)
            {
                Icon    = icon;
                Tooltip = tooltip;
                Data    = data;
                Text    = text;
            }

            /// <summary>
            /// Gets or sets the icon shown by the component.
            /// </summary>
            public UIcons Icon { get; }
            /// <summary>
            /// Sets the tooltip shown when the user hovers over the component.
            /// </summary>
            public string Tooltip { get; }
            /// <summary>
            /// Gets or sets the data.
            /// </summary>
            public T Data { get; }
            /// <summary>
            /// Gets the label shown next to the icon, if any.
            /// </summary>
            public string Text { get; private set; }
            /// <summary>
            /// Gets whether this item can be selected.
            /// </summary>
            public bool IsDisabled { get; private set; }

            /// <summary>
            /// Gets whether this item starts hidden.
            /// </summary>
            public bool IsHidden { get; private set; }

            /// <summary>
            /// Configures whether this item starts hidden. To change it later, use <see cref="IconToggle{T}.SetItemHidden"/>.
            /// </summary>
            public Item Hidden(bool value = true)
            {
                IsHidden = value;

                return this;
            }

            /// <summary>
            /// Sets a label to show next to the icon.
            /// </summary>
            public Item SetText(string text)
            {
                Text = text;

                return this;
            }

            /// <summary>
            /// Configures whether this item is disabled.
            /// </summary>
            public Item Disabled(bool value = true)
            {
                IsDisabled = value;

                return this;
            }
        }
    }
}
