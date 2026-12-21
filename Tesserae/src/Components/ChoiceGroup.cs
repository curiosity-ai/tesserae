using System;
using System.Collections.Generic;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// A group of radio-style choices of which exactly one may be selected at a time.
    /// </summary>
    [Transpose.Name("tss.ChoiceGroup")]
    public sealed class ChoiceGroup : ComponentBase<ChoiceGroup, HTMLDivElement>, IContainer<ChoiceGroup, ChoiceGroup.Choice>, IBindableComponent<ChoiceGroup.Choice>, ICanValidate<ChoiceGroup>
    {
        private readonly string                     _name;
        private readonly TextBlock                  _header;
        private readonly SettableObservable<Choice> _selectedOption;
        private readonly List<Choice>               _choices = new List<Choice>();
        private static   int                        _count = 0;
        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public ChoiceGroup(string label = "Pick one")
        {
            _count++;
            _name = $"choice-group-{_count}";
            var headerId = $"choice-group-header-{_count}";
            _header = (new TextBlock(label)).SemiBold().Id(headerId);
            var h = _header.Render();
            h.style.alignSelf = "baseline";
            _selectedOption   = new SettableObservable<Choice>();
            InnerElement      = Div(Att("tss-choice-group tss-default-component-margin", role: "radiogroup", ariaLabelledBy: headerId, styles: s => { s.flexDirection = "column"; }), h);
        }

        /// <summary>
        /// Gets or sets the selected option.
        /// </summary>
        public Choice SelectedOption { get => _selectedOption.Value; private set => _selectedOption.Value = value; }

        /// <summary>
        /// Gets or sets the label shown by the component.
        /// </summary>
        public string Label
        {
            get => _header.Text;
            set => _header.Text = value;
        }

        /// <summary>
        /// Changes the label above the options, which also names the group for a screen reader.
        /// </summary>
        public ChoiceGroup SetLabel(string label)
        {
            Label = label;
            return this;
        }

        /// <summary>
        /// Gets or sets the orientation.
        /// </summary>
        public ChoiceGroupOrientation Orientation
        {
            get => InnerElement.style.flexDirection == "row" ? ChoiceGroupOrientation.Horizontal : ChoiceGroupOrientation.Vertical;
            set
            {
                var isRow = value == ChoiceGroupOrientation.Horizontal;

                InnerElement.style.flexDirection = isRow ? "row" : "column";

                // In a row, options of different sizes share a centre line, and what does not fit goes on the next one.
                InnerElement.style.alignItems = isRow ? "center" : "";
                InnerElement.style.flexWrap   = isRow ? "wrap" : "";
                _header.Render().style.alignSelf = isRow ? "center" : "baseline";
            }
        }

        /// <summary>
        /// Gets or sets a value indicating whether the component is required for form submission.
        /// </summary>
        public bool IsRequired
        {
            get => _header.IsRequired;
            set => _header.IsRequired = value;
        }

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public override HTMLElement Render()
        {
            return InnerElement;
        }

        /// <summary>
        /// Adds the given item to the component.
        /// </summary>
        public void Add(Choice component)
        {
            component.Name(_name);
            component.SetGroupEnabled(IsEnabled);
            _choices.Add(component);
            InnerElement.appendChild(component.Render());

            component.OnSelected(OnChoiceSelected);
            component.WhenSet = OnChoiceSet;

            if (component.IsSelected)
                OnChoiceSelected(component);
        }

        /// <summary>
        /// Clears the component's current state.
        /// </summary>
        public void Clear()
        {
            var container = InnerElement;
            ClearChildren(container);
            foreach (var choice in _choices) choice.WhenSet = null;
            _choices.Clear();
            InnerElement.appendChild(_header.Render());
            _field?.Restore();
        }

        /// <summary>
        /// Replaces an existing item with a new one.
        /// </summary>
        public void Replace(Choice newComponent, Choice oldComponent)
        {
            newComponent.Name(_name);
            newComponent.SetGroupEnabled(IsEnabled);
            _choices.Remove(oldComponent);
            _choices.Add(newComponent);
            InnerElement.replaceChild(newComponent.Render(), oldComponent.Render());
            newComponent.OnSelected(OnChoiceSelected);
            newComponent.WhenSet = OnChoiceSet;
            oldComponent.WhenSet = null;

            if (newComponent.IsSelected) OnChoiceSelected(newComponent);
        }

        /// <summary>
        /// Appends options after the existing ones.
        /// </summary>
        public ChoiceGroup Choices(params ChoiceGroup.Choice[] children)
        {
            children.ForEach(x => Add(x));
            return this;
        }

        /// <summary>
        /// Lays the options out in a row that wraps, with the header in the same line.
        /// </summary>
        public ChoiceGroup Horizontal()
        {
            Orientation = ChoiceGroup.ChoiceGroupOrientation.Horizontal;
            return this;
        }
        /// <summary>
        /// Lays the options out one under the other, below the header.
        /// </summary>
        public ChoiceGroup Vertical()
        {
            Orientation = ChoiceGroup.ChoiceGroupOrientation.Vertical;
            return this;
        }

        /// <summary>
        /// Marks the component as required.
        /// </summary>
        public ChoiceGroup Required()
        {
            IsRequired = true;
            return this;
        }

        private void OnChoiceSelected(Choice sender)
        {
            if (!Select(sender)) return;

            RaiseOnChange(ev: null);
            _field?.RaiseChanged();
        }

        // Makes it the selected one without telling OnChange, which is for what the user picked.
        private bool Select(Choice sender)
        {
            if (SelectedOption == sender)
                return false;

            var previous = SelectedOption;

            SelectedOption = sender;

            if (previous is object) previous.IsSelected = false;

            return true;
        }

        // An option of the group was selected, or no longer is, from code. Like SetBoundValue it is not the user's doing,
        // so OnChange stays quiet.
        private void OnChoiceSet(Choice choice)
        {
            if (choice.IsSelected)
            {
                if (!Select(choice)) return;
            }
            else
            {
                if (SelectedOption != choice) return;
                SelectedOption = null;
            }

            _field?.RaiseBound();
        }

        /// <summary>
        /// Gets or sets a value indicating whether the component is interactive (enabled).
        /// </summary>
        public bool IsEnabled
        {
            get => !InnerElement.classList.contains("tss-disabled");
            set
            {
                InnerElement.UpdateClassIf(!value, "tss-disabled");

                if (value) InnerElement.removeAttribute("aria-disabled");
                else InnerElement.setAttribute("aria-disabled", "true");

                foreach (var choice in _choices) choice.SetGroupEnabled(value);
            }
        }

        /// <summary>
        /// Disables every option of the group. An option disabled on its own stays disabled when the group is enabled again.
        /// </summary>
        public ChoiceGroup Disabled(bool value = true)
        {
            IsEnabled = !value;
            return this;
        }

        private FieldValidation _field;

        private FieldValidation Field => _field ?? (_field = new FieldValidation(InnerElement, new HTMLElement[] { InnerElement }));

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
        public void Attach(ComponentEventHandler<ChoiceGroup> handler) => Field.Attach(() => handler(this));

        /// <summary>
        /// Returns the component's state as a(n) observable.
        /// </summary>
        public IObservable<Choice> AsObservable() => _selectedOption;

        /// <summary>
        /// Programmatically selects a choice as part of a two-way binding.
        /// Choices not in this group are ignored.
        /// </summary>
        public void SetBoundValue(Choice value)
        {
            if (value == null) return;
            if (SelectedOption == value) return;

            if (!_choices.Contains(value)) return;

            value.IsSelected = true; // Tells the group, see OnChoiceSet
        }

        public enum ChoiceGroupOrientation
        {
            Vertical,
            Horizontal
        }

        public sealed class Choice : ComponentBase<Choice, HTMLInputElement>, ITextFormating
        {
            private event ComponentEventHandler<Choice> SelectedItem;

            // How the group it is in hears of IsSelected being set from code, which raises no DOM event.
            internal Action<Choice> WhenSet;

            private readonly HTMLSpanElement  _radioSpan;
            private readonly HTMLSpanElement  _textSpan;
            private readonly HTMLLabelElement _label;
            /// <summary>
            /// Initializes a new instance of this class.
            /// </summary>
            public Choice(string text)
            {
                InnerElement = RadioButton(Att("tss-option"));
                _radioSpan   = Span(Att("tss-option-mark"));
                _textSpan    = Span(Att("tss-option-text", text: text));
                _label       = Label(Att("tss-option-container tss-default-component-margin tss-fontcolor-default tss-fontsize-small tss-fontweight-regular"), InnerElement, _radioSpan, _textSpan);
                AttachClick();
                AttachChange();
                AttachFocus();
                AttachBlur();

                SubscribeChanged((s, e) =>
                {
                    if (IsSelected) SelectedItem?.Invoke(this);
                });
            }

            /// <summary>
            /// Gets or sets a value indicating whether the component is interactive (enabled).
            /// </summary>
            public bool IsEnabled
            {
                get { return _isEnabled && _isGroupEnabled; }
                set
                {
                    _isEnabled = value;
                    UpdateEnabled();
                }
            }

            private bool _isEnabled      = true;
            private bool _isGroupEnabled = true;

            internal void SetGroupEnabled(bool value)
            {
                _isGroupEnabled = value;
                UpdateEnabled();
            }

            private void UpdateEnabled()
            {
                _label.UpdateClassIf(!IsEnabled, "tss-disabled");

                // The class only draws it: without the attribute the arrow keys still picked a disabled option.
                InnerElement.disabled = !IsEnabled;
            }

            /// <summary>
            /// Gets or sets a value indicating whether the component is selected.
            /// </summary>
            public bool IsSelected
            {
                get { return InnerElement.@checked; }
                set
                {
                    if (value != IsSelected)
                    {
                        InnerElement.@checked = value;
                        WhenSet?.Invoke(this);
                    }
                }
            }

            /// <summary>
            /// Gets or sets the text shown in the component.
            /// </summary>
            public string Text
            {
                get { return _textSpan.innerText; }
                set { _textSpan.innerText = value; }
            }

            /// <summary>
            /// Renders the component's root HTML element.
            /// </summary>
            public override HTMLElement Render()
            {
                return _label;
            }

            /// <summary>
            /// Disables the component.
            /// </summary>
            public Choice Disabled(bool value = true)
            {
                IsEnabled = !value;
                return this;
            }

            /// <summary>
            /// Marks the component as selected.
            /// </summary>
            public Choice Selected()
            {
                IsSelected = true;
                return this;
            }

            /// <summary>
            /// Selects the option when <paramref name="shouldSelect"/> is true. False leaves it as it is; it does not deselect.
            /// </summary>
            public Choice SelectedIf(bool shouldSelect)
            {
                if (shouldSelect)
                {
                    IsSelected = true;
                }
                return this;
            }

            /// <summary>
            /// Registers a callback invoked when the selected event fires.
            /// </summary>
            public Choice OnSelected(ComponentEventHandler<Choice> onSelected)
            {
                SelectedItem += onSelected;
                return this;
            }

            /// <summary>
            /// Runs <paramref name="onSelect"/> when this option becomes the selected one. The same as <see cref="OnSelected"/>.
            /// </summary>
            public Choice OnSelect(ComponentEventHandler<Choice> onSelect) => OnSelected(onSelect);

            /// <summary>
            /// Sets the text of the component.
            /// </summary>
            public Choice SetText(string text)
            {
                Text = text;
                return this;
            }

            /// <summary>Gets or sets the text size.</summary>
            public TextSize Size
            {
                get => ITextFormatingExtensions.FromClassList(_label, TextSize.Small);
                set
                {
                    _label.classList.remove(Size.ToString());
                    _label.classList.add(value.ToString());
                }
            }

            /// <summary>Gets or sets the text weight.</summary>
            public TextWeight Weight
            {
                get => ITextFormatingExtensions.FromClassList(_label, TextWeight.Regular);
                set
                {
                    _label.classList.remove(Weight.ToString());
                    _label.classList.add(value.ToString());
                }
            }

            /// <summary>Gets or sets the text alignment.</summary>
            public TextAlign TextAlign
            {
                get => ITextFormatingExtensions.FromClassList(_label, TextAlign.Left);
                set
                {
                    _label.classList.remove(TextAlign.ToString());
                    _label.classList.add(value.ToString());
                }
            }

            internal void Name(string name)
            {
                InnerElement.name = name;
            }
        }
    }
}