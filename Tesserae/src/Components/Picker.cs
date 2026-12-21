using System;
using System.Collections.Generic;
using System.Linq;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// A multi-select input that lets the user pick one or more typed items from a dropdown, with optional async
    /// loading and free-text entry.
    /// </summary>
    [Transpose.Name("tss.Picker")]
    public sealed class Picker<TPickerItem> : IComponent, ITabIndex, IObservableListComponent<TPickerItem>, IRoundedStyle, ICanValidate<Picker<TPickerItem>>, IAccessibility where TPickerItem : class, IPickerItem
    {
        // A name set from outside goes on the search box, which is what gets the focus, and not on the element around it.
        string IAccessibility.AriaRole        { set => _textBox.InnerElement.setAttribute("role",             value); }
        string IAccessibility.AriaLabel       { set => _textBox.InnerElement.setAttribute("aria-label",       value); }
        string IAccessibility.AriaLabelledBy  { set => _textBox.InnerElement.setAttribute("aria-labelledby",  value); }
        string IAccessibility.AriaDescribedBy { set => _textBox.InnerElement.setAttribute("aria-describedby", value); }

        private event ComponentEventHandler<Picker<TPickerItem>, ItemPickedEvent> SelectedItem;

        private readonly ObservableList<TPickerItem> _pickerItems = new ObservableList<TPickerItem>();
        private readonly HTMLElement                 _container;
        private readonly TextBox                     _textBox;
        private readonly SuggestionsLayer            _suggestionsLayer;
        private readonly bool                        _renderSelectionsInline;
        private readonly HTMLElement                 _selectionsElement;

        private          double _debounce;
        private readonly double _debounceTimeout = 50;
        private          double _hideSugestionsTimeout;

        private HTMLElement _textBoxElement;
        private int         _current = -1; // The suggestion the arrows are on

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public Picker(int maximumAllowedSelections = int.MaxValue, bool duplicateSelectionsAllowed = false, int suggestionsTolerance = 0, bool renderSelectionsInline = true, string suggestionsTitleText = null)
        {
            MaximumAllowedSelections   = maximumAllowedSelections;
            DuplicateSelectionsAllowed = duplicateSelectionsAllowed;
            SuggestionsTolerance       = suggestionsTolerance;
            _renderSelectionsInline    = renderSelectionsInline;
            _selectionsElement         = Div(Att("tss-picker-selections"));

            var pickerContainer = Div(Att("tss-picker-container"));

            if (_renderSelectionsInline)
            {
                pickerContainer.classList.add("tss-picker-container-inline-selections");
                _selectionsElement.classList.add("tss-picker-selections-inline");
            }

            _container        = Div(Att("tss-picker"));
            _textBox          = TextBox();
            _suggestionsLayer = new SuggestionsLayer(new Suggestions(suggestionsTitleText));

            CreatePicker(pickerContainer);
        }

        /// <summary>
        /// Sets the keyboard tab order of the component.
        /// </summary>
        public int TabIndex
        {
            set
            {
                _textBox.TabIndex = value;
            }
        }


        /// <summary>
        /// Returns the component's state as a(n) observable.
        /// </summary>
        public IObservable<IReadOnlyList<TPickerItem>> AsObservable()
        {
            return _pickerItems;
        }

        /// <summary>
        /// Gets or sets the picker items.
        /// </summary>
        public IEnumerable<TPickerItem> PickerItems => _pickerItems;

        /// <summary>
        /// Gets or sets the selected picker items.
        /// </summary>
        public IEnumerable<TPickerItem> SelectedPickerItems => _pickerItems.Where(pickerItem => pickerItem.IsSelected);

        /// <summary>
        /// Gets or sets the unselected picker items.
        /// </summary>
        public IEnumerable<TPickerItem> UnselectedPickerItems => _pickerItems.Where(pickerItem => !pickerItem.IsSelected);

        /// <summary>
        /// Gets or sets the maximum allowed selections.
        /// </summary>
        public int? MaximumAllowedSelections { get; }

        /// <summary>
        /// Whether an item can be picked again after it was selected. Off by default, which leaves selected items out of the
        /// suggestions.
        /// </summary>
        public bool DuplicateSelectionsAllowed { get; }

        /// <summary>
        /// How many characters the user has to type before suggestions appear. The default 0 also suggests for an empty field.
        /// </summary>
        public int SuggestionsTolerance { get; }

        /// <summary>
        /// Adds the given items to the component.
        /// </summary>
        public Picker<TPickerItem> Items(params TPickerItem[] items)
        {
            return Items(items.AsEnumerable());
        }

        /// <summary>
        /// Adds the given items to the component.
        /// </summary>
        public Picker<TPickerItem> Items(IEnumerable<TPickerItem> items)
        {
            if (items == null)
            {
                throw new ArgumentNullException(nameof(items));
            }

            items = items.ToList();

            if (!items.Any())
            {
                throw new ArgumentException(nameof(items));
            }

            if (PickerItems.Any(pickerItem => items.Any(item => pickerItem.Name.Equals(item.Name))))
            {
                throw new ArgumentException("Can not add duplicate items");
            }

            _pickerItems.AddRange(items);

            foreach (var item in items)
            {
                if (item.IsSelected)
                {
                    CreateSelection(item);
                }
            }

            return this;
        }

        /// <summary>
        /// Registers a callback invoked when the item selected event fires.
        /// </summary>
        public Picker<TPickerItem> OnItemSelected(ComponentEventHandler<Picker<TPickerItem>, ItemPickedEvent> eventHandler)
        {
            SelectedItem += eventHandler;
            return this;
        }

        /// <summary>
        /// Runs <paramref name="onSelect"/> with the item that was picked. The same as <see cref="OnItemSelected"/>.
        /// </summary>
        public Picker<TPickerItem> OnSelect(ComponentEventHandler<Picker<TPickerItem>, ItemPickedEvent> onSelect) => OnItemSelected(onSelect);

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public HTMLElement Render() => _container;

        /// <summary>
        /// Gets or sets a value indicating whether the component is interactive (enabled).
        /// </summary>
        public bool IsEnabled
        {
            get => _textBox.IsEnabled;
            set
            {
                _textBox.IsEnabled = value;
                _container.UpdateClassIf(!value, "tss-disabled");

                foreach (var button in _selectionsElement.querySelectorAll("button")) button.As<HTMLButtonElement>().disabled = !value;

                if (!value) HideSuggestions();
            }
        }

        /// <summary>
        /// Disables the component.
        /// </summary>
        public Picker<TPickerItem> Disabled(bool value = true)
        {
            IsEnabled = !value;
            return this;
        }

        private FieldValidation _field;

        private FieldValidation Field => _field ?? (_field = new FieldValidation(_container, new HTMLElement[] { _textBox.InnerElement }));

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
            set
            {
                Field.IsInvalid = value;
                _textBoxElement.UpdateClassIf(value, "tss-invalid"); // Drawn as any invalid text box is
            }
        }

        /// <summary>
        /// Attaches a handler to the component's value-changed event: an item picked or removed. This is what validation listens to.
        /// </summary>
        public void Attach(ComponentEventHandler<Picker<TPickerItem>> handler) => Field.Attach(() => handler(this));

        private void CreatePicker(HTMLElement pickerContainer)
        {
            _container.appendChild(pickerContainer);

            _textBox.OnInput((_, __) => OnTextBoxInput());
            _textBox.OnFocus((_, __) => OnTextBoxInput());
            _textBox.OnBlur((_,  __) => OnTextBoxBlur());

            _textBoxElement = _textBox.Render();

            // The text box is the combobox and keeps the focus; the arrows move a mark through the suggestions.
            var input = _textBox.InnerElement;
            input.setAttribute("role",              "combobox");
            input.setAttribute("aria-autocomplete", "list");
            input.setAttribute("aria-expanded",     "false");
            input.setAttribute("autocomplete",      "off");
            input.addEventListener("keydown", e => OnTextBoxKeyDown((KeyboardEvent)e));
            AccessibleName.SetDefault(input, "Pick an item");

            pickerContainer.appendChild(_textBoxElement);

            if (_renderSelectionsInline)
            {
                pickerContainer.insertBefore(_selectionsElement, _textBoxElement);
            }
            else
            {
                pickerContainer.appendChild(_selectionsElement);
            }
        }

        private void OnTextBoxInput()
        {
            window.clearTimeout(_hideSugestionsTimeout);
            window.clearTimeout(_debounce);
            _debounce = window.setTimeout(_ => { if (IsEnabled) ShowSuggestions(); }, _debounceTimeout);
        }

        private void OnTextBoxKeyDown(KeyboardEvent e)
        {
            if (e.ctrlKey || e.altKey || e.metaKey) return;

            if (!_suggestionsLayer.IsVisible)
            {
                if (e.key != "ArrowDown") return;

                StopEvent(e);
                ShowSuggestions();
                return;
            }

            var rows = _suggestionsLayer.SuggestionsContent.getElementsByClassName("tss-picker-suggestion");

            switch (e.key)
            {
                case "ArrowDown": SetCurrent(_current + 1 >= rows.length ? 0 : _current + 1); break;
                case "ArrowUp":   SetCurrent(_current <= 0 ? (int)rows.length - 1 : _current - 1); break;

                case "Enter":
                    if (_current < 0 || _current >= rows.length) return;
                    rows[(uint)_current].As<HTMLElement>().click();
                    break;

                case "Escape": HideSuggestions(); break;

                default: return;
            }

            StopEvent(e);
        }

        private void SetCurrent(int index)
        {
            var rows = _suggestionsLayer.SuggestionsContent.getElementsByClassName("tss-picker-suggestion");

            _current = index;
            _textBox.InnerElement.removeAttribute("aria-activedescendant");

            for (uint i = 0; i < rows.length; i++)
            {
                var row       = rows[i].As<HTMLElement>();
                var isCurrent = i == index;

                row.UpdateClassIf(isCurrent, "tss-picker-suggestion-current");
                row.setAttribute("aria-selected", isCurrent ? "true" : "false");

                if (isCurrent)
                {
                    _textBox.InnerElement.setAttribute("aria-activedescendant", AccessibleName.IdOf(row));
                    row.scrollIntoView(new ScrollIntoViewOptions { block = ScrollLogicalPosition.nearest });
                }
            }
        }

        private void HideSuggestions()
        {
            _current = -1;
            _textBox.InnerElement.setAttribute("aria-expanded", "false");
            _textBox.InnerElement.removeAttribute("aria-activedescendant");
            _suggestionsLayer.Hide();
        }

        private void ShowSuggestions()
        {
            ClearSuggestions();

            if (SuggestionsTolerance > 0 &&
                (string.IsNullOrWhiteSpace(_textBox.Text) || (_textBox.Text.Length < SuggestionsTolerance)))
            {
                HideSuggestions();
                return;
            }

            var suggestions = GetSuggestions(_textBox.Text);

            CreateSuggestions(suggestions);
        }

        private void OnTextBoxBlur()
        {
            _hideSugestionsTimeout = window.setTimeout(
                _ =>
                {
                    ClearSuggestions();
                    HideSuggestions();
                },
                150
            );
        }

        private IEnumerable<TPickerItem> GetPickerItems()
        {
            if (!MaximumAllowedSelections.HasValue || SelectedPickerItems.Count() < MaximumAllowedSelections)
            {
                return DuplicateSelectionsAllowed ? PickerItems : UnselectedPickerItems;
            }

            return Enumerable.Empty<TPickerItem>();
        }

        private IEnumerable<TPickerItem> GetSuggestions(string textBoxText)
        {
            if (string.IsNullOrWhiteSpace(textBoxText))
            {
                return GetPickerItems();
            }

            textBoxText = textBoxText.ToUpper();

            return GetPickerItems().Where(pickerItem => pickerItem.Name.ToUpper().Contains(textBoxText));
        }

        private void CreateSuggestions(IEnumerable<TPickerItem> suggestions)
        {
            suggestions = suggestions.ToList();

            if (!suggestions.Any())
            {
                HideSuggestions();
                return;
            }

            foreach (var suggestion in suggestions)
            {
                // TODO: Add to a component cache.
                var suggestionContainerElement = Div(Att("tss-picker-suggestion", role: "option"), suggestion.Render().Render());

                suggestionContainerElement.onclick += e =>
                {
                    StopEvent(e);
                    CreateSelection(suggestion);
                    _field?.RaiseChanged();
                };

                _suggestionsLayer.SuggestionsContent.appendChild(suggestionContainerElement);
            }

            if (!_suggestionsLayer.IsVisible)
            {
                _suggestionsLayer.Show();
            }

            _textBox.InnerElement.setAttribute("aria-expanded", "true");
            _textBox.InnerElement.setAttribute("aria-controls", AccessibleName.IdOf(_suggestionsLayer.SuggestionsContent.As<HTMLElement>()));

            PositionSuggestions();
        }

        private void ClearSuggestions()
        {
            _current = -1;
            var suggestions = _suggestionsLayer.SuggestionsContent.getElementsByClassName("tss-picker-suggestion");

            while (suggestions.length > 0)
            {
                suggestions[0].parentNode.removeChild(suggestions[0]);
            }
        }

        private void CreateSelection(TPickerItem selectedItem)
        {
            UpdateSelection(selectedItem, true);

            var selectionContainerElement = Div(Att("tss-picker-selection"));
            var selectionComponent        = selectedItem.Render();

            var removeButton = Button().InField()
               .Link()
               .SetIcon(UIcons.Cross, size: TextSize.Tiny, color: "var(--tss-default-foreground-color)")
               .OnClick((_, __) =>
                {
                    UpdateSelection(selectedItem, false);
                    selectionContainerElement.remove();
                    _field?.RaiseChanged();
                }).Render();

            removeButton.As<HTMLButtonElement>().disabled = !IsEnabled;

            removeButton.classList.add("tss-picker-remove");
            removeButton.setAttribute("aria-label", $"Remove {selectedItem.Name}");

            selectionContainerElement.appendChild(selectionComponent.Render());
            selectionContainerElement.appendChild(removeButton);

            _selectionsElement.appendChild(selectionContainerElement);

            SelectedItem?.Invoke(this, new ItemPickedEvent(selectedItem));
        }

        private void UpdateSelection(TPickerItem selectedItem, bool isSelected)
        {
            selectedItem.IsSelected = isSelected;
            _textBox.ClearText();
            window.clearTimeout(_hideSugestionsTimeout);

            _hideSugestionsTimeout = window.setTimeout(_ =>
            {
                ClearSuggestions();
                HideSuggestions();
            }, 150);
        }

        private void PositionSuggestions()
        {
            _suggestionsLayer.SuggestionsContainer.classList.add("tss-layer-picker-suggestions");

            var suggestionsContentClientHeight = _suggestionsLayer.SuggestionsContent.clientHeight;
            var textBoxClientRect              = (ClientRect)_textBoxElement.getBoundingClientRect();
            var bodyClientRect                 = (ClientRect)document.body.getBoundingClientRect();

            if (suggestionsContentClientHeight + textBoxClientRect.bottom + 10 >= bodyClientRect.height)
            {
                _suggestionsLayer.SuggestionsContainer.style.top = $"{(textBoxClientRect.bottom - suggestionsContentClientHeight - textBoxClientRect.height - 10).px()}";
            }
            else
            {
                _suggestionsLayer.SuggestionsContainer.style.top = $"{(textBoxClientRect.bottom + 10).px()}";
            }

            _suggestionsLayer.SuggestionsContainer.style.left  = textBoxClientRect.left.px().ToString();
            _suggestionsLayer.SuggestionsContainer.style.width = $"{(textBoxClientRect.width / 2).px()}";
        }

        public sealed class ItemPickedEvent
        {
            /// <summary>
            /// Initializes a new instance of this class.
            /// </summary>
            public ItemPickedEvent(TPickerItem item) => Item = item;
            /// <summary>
            /// The item the event is about.
            /// </summary>
            public TPickerItem Item { get; }
        }

        private class SuggestionsLayer : Layer<SuggestionsLayer>
        {
            private readonly HTMLElement _suggestions;

            /// <summary>
            /// Initializes a new instance of this class.
            /// </summary>
            public SuggestionsLayer(IComponent suggestions)
            {
                _suggestions = suggestions.Render();
                _contentHtml = Div(Att("tss-layer-content"), _suggestions);
            }

            /// <summary>
            /// Gets or sets the suggestions content.
            /// </summary>
            public Element SuggestionsContent => _suggestions;

            /// <summary>
            /// Gets or sets the suggestions container.
            /// </summary>
            public HTMLElement SuggestionsContainer => _renderedContent;
        }

        private class Suggestions : IComponent
        {
            private readonly HTMLElement _suggestions;

            /// <summary>
            /// Initializes a new instance of this class.
            /// </summary>
            public Suggestions(string suggestionsTitleText)
            {
                _suggestions = Div(Att("tss-picker-suggestions", role: "listbox", ariaLabel: "Suggestions"));

                if (!string.IsNullOrWhiteSpace(suggestionsTitleText))
                {
                    var suggestionsLabel = Div(Att("tss-picker-label tss-fontsize-medium tss-fontweight-semibold tss-fontcolor-primary", text: suggestionsTitleText));

                    _suggestions.appendChild(suggestionsLabel);
                }
            }

            /// <summary>
            /// Renders the component's root HTML element.
            /// </summary>
            public HTMLElement Render() => _suggestions;
        }
    }
}