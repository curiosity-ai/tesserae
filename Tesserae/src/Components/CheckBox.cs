using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// A two-state form control (checked / unchecked) used for boolean values.
    /// </summary>
    [Transpose.Name("tss.ChecBox")]
    public class CheckBox : ComponentBase<CheckBox, HTMLInputElement>, IBindableComponent<bool>, ICanValidate<CheckBox>, IRoundedStyle, ITextFormating
    {
        private readonly HTMLSpanElement          _checkSpan;
        private readonly HTMLSpanElement          _textSpan;
        private readonly HTMLLabelElement         _label;
        private readonly SettableObservable<bool> _observable;

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public CheckBox(string text = string.Empty)
        {
            InnerElement = CheckBox(Att("tss-checkbox"));
            _checkSpan   = Span(Att("tss-checkbox-mark"));
            _textSpan    = Span(Att("tss-checkbox-text", text: text));
            _label       = UI.Label(Att("tss-checkbox-container tss-default-component-margin tss-fontcolor-default tss-fontsize-small tss-fontweight-regular"), InnerElement, _checkSpan, _textSpan);

            AttachClick();
            AttachChange();
            AttachFocus();
            AttachBlur();

            _observable = new SettableObservable<bool>(InnerElement.@checked);

            InnerElement.addEventListener("change", _ =>
            {
                _observable.Value = InnerElement.@checked;
                _field?.RaiseChanged();
            });
        }

        private FieldValidation _field;

        private FieldValidation Field => _field ?? (_field = new FieldValidation(_label, new HTMLElement[] { InnerElement }));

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
        public void Attach(ComponentEventHandler<CheckBox> handler) => Field.Attach(() => handler(this));

        /// <summary>
        /// Gets or sets button text
        /// </summary>
        public string Text
        {
            get => _textSpan.innerText;
            set => _textSpan.innerText = value;
        }

        /// <summary>
        /// Gets or sets whenever CheckBox is enabled
        /// </summary>
        public bool IsEnabled
        {
            get => !_label.classList.contains("tss-disabled");
            set
            {
                if (value)
                {
                    _label.classList.remove("tss-disabled");
                }
                else
                {
                    _label.classList.add("tss-disabled");
                }

                // The class only draws it: without the attribute Tab and Space still changed a disabled check box.
                InnerElement.disabled = !value;
            }
        }

        /// <summary>
        /// Gets or sets whenever CheckBox is checked
        /// </summary>
        public bool IsChecked
        {
            get => InnerElement.@checked;
            set
            {
                var changed = InnerElement.@checked != value;

                SetBoundValue(value);
                if (changed) _field?.RaiseChanged();
            }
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
        public CheckBox Disabled(bool value = true)
        {
            IsEnabled = !value;
            return this;
        }

        /// <summary>
        /// Marks the component as checked.
        /// </summary>
        public CheckBox Checked(bool value = true)
        {
            IsChecked = value;
            return this;
        }

        /// <summary>
        /// Sets the text of the component.
        /// </summary>
        public CheckBox SetText(string text)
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

        /// <summary>
        /// Returns the component's state as a(n) observable.
        /// </summary>
        public IObservable<bool> AsObservable()
        {
            return _observable;
        }

        /// <summary>
        /// Programmatically updates the checkbox as part of a two-way binding (no DOM change-event echo).
        /// </summary>
        public void SetBoundValue(bool value)
        {
            InnerElement.@checked = value;
            _observable.Value     = value;
            _field?.RaiseBound();
        }
    }
}