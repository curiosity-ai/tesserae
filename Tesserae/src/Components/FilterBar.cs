using System;
using System.Collections.Generic;
using System.Linq;
using static Transpose.Core.dom;
using static Tesserae.UI;
using static TNT.T;

namespace Tesserae
{
    /// <summary>
    /// The filters that are in force, above the results they narrow: one chip per filter ("Type: PDF") that can be removed or
    /// clicked to change, and a "Clear all" once there are two. It draws the filters and reports what the user does with them; the
    /// application runs the search.
    /// </summary>
    /// <remarks>
    /// The bar keeps one line of height while it is empty, so adding the first filter does not push the results down
    /// (<see cref="CollapseWhenEmpty"/> gives that up).
    /// </remarks>
    [Transpose.Name("tss.FilterBar")]
    public sealed class FilterBar : ComponentBase<FilterBar, HTMLElement>
    {
        private readonly HTMLElement _list;
        private readonly HTMLElement _end;
        private readonly Button      _clear;

        private readonly List<FilterBarItem>                        _items      = new List<FilterBarItem>();
        private readonly SettableObservable<IReadOnlyList<FilterBarItem>> _observable = new SettableObservable<IReadOnlyList<FilterBarItem>>(new FilterBarItem[0]);

        private Action<FilterBarItem>                _onRemove;
        private Action                               _onClear;
        private Action<IReadOnlyList<FilterBarItem>> _onChange;
        private bool                                 _hasAdd;

        /// <summary>Initializes a bar showing the given filters.</summary>
        public FilterBar(params FilterBarItem[] items)
        {
            _list  = Ul(Att("tss-filterbar-list"));
            _clear = Button("Clear all".t()).Link().Compact().Class("tss-filterbar-clear").OnClick(() => ClearByUser());
            _end   = Div(Att("tss-filterbar-end"), _clear.Render());

            InnerElement = Div(Att("tss-filterbar"), _list, _end);
            InnerElement.setAttribute("role", "group");
            InnerElement.setAttribute("aria-label", "Active filters".t());

            InnerElement.addEventListener("keydown", e => OnKeyDown(e.As<KeyboardEvent>()));

            Add(items);
        }

        /// <summary>The filters shown, in order.</summary>
        public IReadOnlyList<FilterBarItem> Items => _items.ToArray();

        /// <summary>Appends filters. One whose id is already shown replaces that chip where it stands.</summary>
        public FilterBar Add(params FilterBarItem[] items)
        {
            foreach (var item in items ?? new FilterBarItem[0])
            {
                if (item is null) continue;

                item.Attach(this);

                var index = _items.FindIndex(i => i.Id == item.Id);

                if (index >= 0)
                {
                    var takesFocus = _items[index].HoldsFocus();
                    _list.replaceChild(item.Render(), _items[index].Render());
                    _items[index] = item;
                    if (takesFocus) item.Focus();
                }
                else
                {
                    _items.Add(item);
                    _list.appendChild(item.Render());
                }
            }

            Changed();
            return this;
        }

        /// <summary>Shows exactly these filters, for a page that restores them from its URL.</summary>
        public FilterBar SetItems(params FilterBarItem[] items)
        {
            _items.Clear();
            ClearChildren(_list);
            return Add(items);
        }

        /// <summary>Removes the filter with this id, if it is shown. <see cref="OnRemove"/> is not raised: that one reports the user.</summary>
        public FilterBar Remove(string id)
        {
            var item = _items.FirstOrDefault(i => i.Id == id);

            if (item is object)
            {
                _items.Remove(item);
                _list.removeChild(item.Render());
                Changed();
            }

            return this;
        }

        /// <summary>Removes every filter.</summary>
        public FilterBar Clear()
        {
            if (_items.Count == 0) return this;

            _items.Clear();
            ClearChildren(_list);
            Changed();
            return this;
        }

        /// <summary>Registers a callback invoked when the user removes one filter.</summary>
        public FilterBar OnRemove(Action<FilterBarItem> onRemove)
        {
            _onRemove += onRemove;
            return this;
        }

        /// <summary>Registers a callback invoked when the user clears every filter.</summary>
        public FilterBar OnClear(Action onClear)
        {
            _onClear += onClear;
            return this;
        }

        /// <summary>
        /// Registers a callback invoked with the remaining filters after any change, from the user or from code. This is the one to
        /// run the search from.
        /// </summary>
        public FilterBar OnChange(Action<IReadOnlyList<FilterBarItem>> onChange)
        {
            _onChange += onChange;
            return this;
        }

        /// <summary>The filters as an observable, for a <c>Defer</c> that draws the results.</summary>
        public IObservable<IReadOnlyList<FilterBarItem>> AsObservable() => _observable;

        /// <summary>Puts a control before the chips, where it does not move as they come and go: the button that adds a filter.</summary>
        public FilterBar AddFilterControl(IComponent control)
        {
            var host = Div(Att("tss-filterbar-add"), control.Render());

            InnerElement.insertBefore(host, _list);
            _hasAdd = true;
            Refresh();
            return this;
        }

        /// <summary>Takes no space while no filter is set. What is below then moves when the first one is added.</summary>
        public FilterBar CollapseWhenEmpty(bool value = true)
        {
            InnerElement.UpdateClassIf(value, "tss-filterbar-collapse");
            return this;
        }

        internal void RemoveByUser(FilterBarItem item)
        {
            var index = _items.IndexOf(item);
            if (index < 0) return;

            Remove(item.Id);
            LiveAnnouncer.Say(t($"Removed {item.Name}"));

            // The button that had focus is gone: the next chip takes it, or the last one, or the bar's own first control.
            if (_items.Count > 0)
            {
                _items[Math.Min(index, _items.Count - 1)].FocusRemove();
            }
            else
            {
                InnerElement.querySelector(".tss-filterbar-add button, .tss-filterbar-add a, .tss-filterbar-add input").As<HTMLElement>()?.focus();
            }

            _onRemove?.Invoke(item);
        }

        private void ClearByUser()
        {
            Clear();
            LiveAnnouncer.Say("Removed all filters".t());
            InnerElement.querySelector(".tss-filterbar-add button, .tss-filterbar-add a, .tss-filterbar-add input").As<HTMLElement>()?.focus();
            _onClear?.Invoke();
        }

        private void Changed()
        {
            Refresh();

            var items = Items;
            _observable.Value = items;
            _onChange?.Invoke(items);
        }

        private void Refresh()
        {
            InnerElement.UpdateClassIf(_items.Count == 0 && !_hasAdd, "tss-filterbar-empty");
            _list.style.display = _items.Count == 0 ? "none" : "";
            _end.style.display  = _items.Count > 1 ? "" : "none";
        }

        // Left and right walk the chips' buttons, on top of Tab. Delete and Backspace remove the chip that has focus.
        private void OnKeyDown(KeyboardEvent e)
        {
            var target = e.target.As<HTMLElement>();
            var item   = _items.FirstOrDefault(i => i.Render().contains(target));
            if (item is null) return;

            if (e.key == "Delete" || e.key == "Backspace")
            {
                StopEvent(e);
                RemoveByUser(item);
            }
            else if (e.key == "ArrowLeft" || e.key == "ArrowRight")
            {
                var buttons = _list.querySelectorAll("button");

                for (uint i = 0; i < buttons.length; i++)
                {
                    if (buttons[i] != target) continue;

                    var next = (int)i + (e.key == "ArrowRight" ? 1 : -1);

                    if (next >= 0 && next < buttons.length)
                    {
                        StopEvent(e);
                        buttons[(uint)next].As<HTMLElement>().focus();
                    }

                    break;
                }
            }
        }

        /// <summary>Renders the component's root HTML element.</summary>
        public override HTMLElement Render() => InnerElement;
    }

    /// <summary>One filter of a <see cref="FilterBar"/>: the field it narrows and the value it asks for.</summary>
    [Transpose.Name("tss.FilterBarItem")]
    public sealed class FilterBarItem : IComponent
    {
        private readonly HTMLElement _root;
        private readonly HTMLElement _remove;
        private          HTMLElement _body;
        private          FilterBar   _bar;
        private          bool        _opened;

        /// <summary>Initializes a filter.</summary>
        /// <param name="id">Identifies the filter in the bar; adding another with the same id replaces it.</param>
        /// <param name="field">The field, drawn before the value ("Type"). Null for a filter that is only a value.</param>
        /// <param name="value">The value ("PDF").</param>
        /// <param name="icon">An icon before the text.</param>
        public FilterBarItem(string id, string field, string value, UIcons? icon = null)
        {
            Id    = id;
            Field = field;
            Value = value;

            _body = Span(Att("tss-filterbar-item-body"));
            if (icon.HasValue) _body.appendChild(I(icon.Value));
            if (!string.IsNullOrEmpty(field)) _body.appendChild(Span(Att("tss-filterbar-item-field", text: field + ":")));
            _body.appendChild(Span(Att("tss-filterbar-item-value", text: value ?? "")));

            _remove = Button(Att("tss-filterbar-item-remove", type: "button", ariaLabel: t($"Remove {Name}")), I(UIcons.CrossSmall));
            _remove.addEventListener("click", e =>
            {
                StopEvent(e);
                _bar?.RemoveByUser(this);
            });

            // A token, so every theme's chip shape and fill reach it.
            _root = Li(Att("tss-token tss-chip tss-filterbar-item"), _body, _remove);

            // A long value is cut with an ellipsis; the whole of it is in the tooltip.
            _body.title = Name;
        }

        /// <summary>Identifies the filter in its bar.</summary>
        public string Id { get; }

        /// <summary>The field the filter narrows.</summary>
        public string Field { get; }

        /// <summary>The value it asks for.</summary>
        public string Value { get; }

        /// <summary>The application's own object behind the filter.</summary>
        public object Data { get; private set; }

        internal string Name => string.IsNullOrEmpty(Field) ? Value : $"{Field}: {Value}";

        /// <summary>Attaches the application's own object, to read back in the bar's callbacks.</summary>
        public FilterBarItem SetData(object data)
        {
            Data = data;
            return this;
        }

        /// <summary>Makes the chip's text a button, for changing the filter: open a menu or a picker on the item it is given.</summary>
        public FilterBarItem OnClick(Action<FilterBarItem> onClick)
        {
            if (_body.tagName != "BUTTON")
            {
                var button = Button(Att("tss-filterbar-item-body", type: "button"));
                button.title = _body.title;
                while (_body.firstChild is object) button.appendChild(_body.firstChild);
                _root.replaceChild(button, _body);
                _body = button;
                _root.classList.add("tss-filterbar-item-clickable");
            }

            _body.onclick = _ =>
            {
                _opened = true;
                onClick?.Invoke(this);
            };
            return this;
        }

        internal void Attach(FilterBar bar) => _bar = bar;

        internal void FocusRemove() => _remove.focus();

        internal void Focus() => (_body.tagName == "BUTTON" ? _body : _remove).focus();

        // Whether the chip that replaces this one should have the focus: it is here, or in the menu this chip opened, which
        // would hand it back to an element that is gone. Focus anywhere else stays there.
        internal bool HoldsFocus()
        {
            var active = document.activeElement as HTMLElement;

            if (active is null || active == document.body) return _opened;
            return _root.contains(active) || (_opened && active.closest(".tippy-box, .tss-layer") is object);
        }

        /// <summary>Renders the filter's root HTML element.</summary>
        public HTMLElement Render() => _root;
    }
}
