using System;
using System.Linq;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// An inline-editable single-line text surface that toggles between a read-only label and a textbox on click.
    /// </summary>
    [Transpose.Name("tss.EditableLabel")]
    public sealed class EditableLabel : ComponentBase<EditableLabel, HTMLInputElement>, ITextFormating, IBindableComponent<string>, ICanValidate<EditableLabel>
    {
        private event SaveEditHandler Saved;
        public delegate bool          SaveEditHandler(EditableLabel sender, string newValue);

        private readonly HTMLDivElement             _container;
        private readonly HTMLSpanElement            _labelText;
        private readonly HTMLElement                _editIcon;
        private readonly HTMLElement                _cancelEditIcon;
        private readonly HTMLDivElement             _editView;
        private readonly HTMLDivElement             _labelView;
        private readonly SettableObservable<string> _observable;

        private bool _isCanceling = false;

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public EditableLabel(string text = string.Empty)
        {
            _labelText = Span(Att("tss-editablelabel-textspan", text: text, title: "Click to edit"));
            _editIcon  = I(Att($"tss-editablelabel-edit-icon {UIcons.Pencil.ToCssClass()}"));
            _labelView = Div(Att("tss-editablelabel-displaybox"), _labelText, _editIcon);

            InnerElement = UI.TextBox(Att("tss-editablelabel-textbox", type: "text"));
            _cancelEditIcon = Div(Att("tss-editablelabel-cancel-icon", title: "Cancel edit"), I(Att(UIcons.Cross.ToCssClass())));
            _editView       = Div(Att("tss-editablelabel-editbox"),                           InnerElement, _cancelEditIcon);

            _container = Div(Att("tss-editablelabel tss-fontcolor-default tss-fontsize-small tss-fontweight-regular"), _labelView, _editView);

            AttachChange();
            AttachInput();
            AttachFocus();
            AttachBlur();
            AttachKeys();

            _labelView.addEventListener("click", BeginEditing);

            // The text is what is clicked to edit it, so it is a button for the keyboard too.
            _labelView.tabIndex = 0;
            _labelView.setAttribute("role", "button");

            // On the key coming up, like a button's Space: Enter coming up in the box is what saves, so starting any
            // earlier would save at once.
            var isKeyDown = false;

            _labelView.addEventListener("keydown", e =>
            {
                var key = ((KeyboardEvent)e).key;

                if (key != "Enter" && key != " ") return;

                StopEvent(e);
                isKeyDown = true;
            });

            _labelView.addEventListener("keyup", e =>
            {
                if (!isKeyDown) return;

                isKeyDown = false;
                StopEvent(e);
                BeginEditing();
            });

            AccessibleName.SetDefault(InnerElement, "Edit text");
            _cancelEditIcon.addEventListener("click", CancelEditing);

            OnKeyUp((_, e) =>
            {
                if (e.key == "Enter")
                    BeginSaveEditing();
                else if (e.key == "Escape")
                    CancelEditing();
            });

            OnBlur((_, __) => BeginSaveEditing());
            
            _observable = new SettableObservable<string>(text); //Avoid raising the event once
        }

        /// <summary>
        /// Gets or sets the size of the component.
        /// </summary>
        public TextSize Size
        {
            get => ITextFormatingExtensions.FromClassList(InnerElement, TextSize.Small);
            set
            {
                string current = Size.ToString();
                InnerElement.classList.remove(current);
                _labelText.classList.remove(current);
                _editIcon.classList.remove(current);
                _cancelEditIcon.classList.remove(current);

                string newValue = value.ToString();
                InnerElement.classList.add(newValue);
                _labelText.classList.add(newValue);
                _editIcon.classList.add(newValue);
                _cancelEditIcon.classList.add(newValue);
            }
        }

        /// <summary>
        /// Gets or sets the font weight of the component.
        /// </summary>
        public TextWeight Weight
        {
            get => ITextFormatingExtensions.FromClassList(InnerElement, TextWeight.Regular);
            set
            {
                var current  = Weight.ToString();
                var newValue = value.ToString();

                InnerElement.classList.remove(current);
                _labelText.classList.remove(current);
                InnerElement.classList.add(newValue);
                _labelText.classList.add(newValue);
            }
        }

        /// <summary>
        /// Gets or sets the text alignment of the component.
        /// </summary>
        public TextAlign TextAlign
        {
            get
            {
                return ITextFormatingExtensions.FromClassList(InnerElement, TextAlign.Left);
            }
            set
            {
                InnerElement.classList.remove(TextAlign.ToString());
                InnerElement.classList.add(value.ToString());
            }
        }

        /// <summary>
        /// Returns a value indicating whether the component is editing mode.
        /// </summary>
        public bool IsEditingMode
        {
            get => _container.classList.contains("tss-editing");
            set
            {
                if (value)
                {
                    var labelRect = _labelText.getBoundingClientRect().As<DOMRect>();
                    var parentRect = _container.getBoundingClientRect().As<DOMRect>();
                    var targetWidth = parentRect.width > 100 ? Math.Min(labelRect.width * 1.2, parentRect.width - 48) : labelRect.width * 1.2;
                    InnerElement.style.minWidth = targetWidth + "px";
                    _container.classList.add("tss-editing");
                }
                else
                {
                    _container.classList.remove("tss-editing");
                }
            }
        }

        /// <summary>
        /// Registers a callback invoked when the save event fires.
        /// </summary>
        public EditableLabel OnSave(SaveEditHandler onSave)
        {
            Saved += onSave;
            return this;
        }

        private void BeginEditing()
        {
            if (!IsEnabled) return;

            InnerElement.value = _labelText.textContent;
            IsEditingMode      = true;
            _isCanceling       = false;
            InnerElement.focus();
        }

        private void CancelEditing()
        {
            var hadFocus = document.activeElement == InnerElement;

            _isCanceling  = true;
            IsEditingMode = false;
            InnerElement.blur();

            if (hadFocus) _labelView.focus();
        }

        private void BeginSaveEditing() => window.setTimeout(SaveEditing, 150); // We need to do this on a timeout, because clicking on the Cancel would trigger this method first, with no opportunity to cancel

        private void SaveEditing(object e)
        {
            if (_isCanceling) return;

            // Already saved: Enter saves, and the blur that follows when the box goes away asks again.
            if (!IsEditingMode) return;

            var newValue = InnerElement.value;

            var hadFocus = document.activeElement == InnerElement;

            if (newValue != _labelText.textContent)
            {
                if (Saved is null || Saved(this, newValue))
                {
                    _labelText.textContent = newValue;
                    _observable.Value      = newValue;
                    _field?.RaiseChanged();
                    IsEditingMode          = false;
                }
                else
                {
                    InnerElement.focus();
                }
            }
            else
            {
                // Nothing to save, so nothing to ask: the box used to stay open until something in it changed.
                IsEditingMode = false;
            }

            // Whoever saved with the keyboard stays where they were, rather than on the body.
            if (hadFocus && !IsEditingMode) _labelView.focus();
        }

        /// <summary>
        /// Sets the text of the component.
        /// </summary>
        public EditableLabel SetText(string text)
        {
            ShowText(text);
            _field?.RaiseChanged();

            return this;
        }

        private void ShowText(string text)
        {
            if (IsEditingMode)
                InnerElement.value = text;
            else
                _labelText.textContent = text;

            _observable.Value = text;
        }

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public override HTMLElement Render() => _container;

        /// <summary>
        /// Gets or sets the saved text. What is being typed is not in it until it is saved.
        /// </summary>
        public string Text
        {
            get => _observable.Value;
            set => SetText(value);
        }

        /// <summary>
        /// Gets or sets a value indicating whether the component is interactive (enabled).
        /// </summary>
        public bool IsEnabled
        {
            get => !_container.classList.contains("tss-disabled");
            set
            {
                if (!value && IsEditingMode) CancelEditing();

                _container.UpdateClassIf(!value, "tss-disabled");
                InnerElement.disabled = !value;
                _labelView.tabIndex   = value ? 0 : -1;

                if (value) _labelView.removeAttribute("aria-disabled");
                else _labelView.setAttribute("aria-disabled", "true");
            }
        }

        /// <summary>
        /// Disables the component.
        /// </summary>
        public EditableLabel Disabled(bool value = true)
        {
            IsEnabled = !value;
            return this;
        }

        private FieldValidation _field;

        private FieldValidation Field => _field ?? (_field = new FieldValidation(_container, new HTMLElement[] { InnerElement, _labelView }));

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
        public void Attach(ComponentEventHandler<EditableLabel> handler) => Field.Attach(() => handler(this));

        /// <summary>
        /// Returns the component's state as a(n) observable.
        /// </summary>
        public IObservable<string> AsObservable() => _observable;

        /// <summary>
        /// Programmatically updates the label text as part of a two-way binding.
        /// </summary>
        public void SetBoundValue(string value)
        {
            ShowText(value);
            _field?.RaiseBound();
        }
    }
}