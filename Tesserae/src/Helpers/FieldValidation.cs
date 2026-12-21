using System;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// The validation half of an input that is not a text box (a check box, a slider, a tag list): its message line, its
    /// invalid state and the handlers a <see cref="Validator"/> attaches. Everything is made on first use, so an input that is
    /// never validated pays nothing for it. The look, the line's reserved space included, is in tss.field.css.
    /// </summary>
    internal sealed class FieldValidation
    {
        private readonly HTMLElement   _root;
        private readonly HTMLElement[] _controls;
        private readonly bool          _inside;

        private HTMLElement _message;
        private Action      _changed;

        /// <param name="root">What the component renders. The message goes into it, and it carries the state classes.</param>
        /// <param name="controls">The elements that hold the value, which say that they are invalid and why.</param>
        /// <param name="inside">The message has a line inside the root instead of below it: for a root that clips its content or fills its parent's height.</param>
        public FieldValidation(HTMLElement root, HTMLElement[] controls, bool inside = false)
        {
            _root     = root;
            _controls = controls;
            _inside   = inside;
        }

        public string Error
        {
            get => _message is null ? "" : _message.innerText;
            set
            {
                if (_message is null && string.IsNullOrEmpty(value)) return;

                Reserve();
                _message.innerText = value ?? "";
                _message.title     = value ?? ""; // The line is one line and ellipsizes, so the full text stays reachable
            }
        }

        public bool IsInvalid
        {
            get => _root.classList.contains("tss-invalid");
            set
            {
                if (value == IsInvalid) return;

                Reserve();
                _root.UpdateClassIf(value, "tss-invalid");

                foreach (var control in _controls) AccessibleName.SetInvalid(control, _message, value);
            }
        }

        /// <summary>Adds a handler for the value changing. Validation always attaches one, so this is also where the message gets its line.</summary>
        public void Attach(Action handler)
        {
            Reserve();
            _changed += handler;
        }

        /// <summary>The user, or the application through a setter, changed the value. A binding writing it does not count, as for a text box.</summary>
        public void RaiseChanged() => _changed?.Invoke();

        /// <summary>A binding wrote the value. That does not start a validation, but a message that is showing is about the value before it.</summary>
        public void RaiseBound()
        {
            if (IsInvalid) _changed?.Invoke();
        }

        /// <summary>Puts the message back after the component emptied its root.</summary>
        public void Restore()
        {
            if (_message is object) _root.appendChild(_message);
        }

        private void Reserve()
        {
            if (_message is object) return;

            // Hidden from the tree on its own: a check box's root is its label, and the message is not part of the name.
            // The control still reads it, because a description may point at a hidden element.
            _message = Span(Att("tss-textbox-error tss-field-message"));
            _message.setAttribute("aria-hidden", "true");

            _root.classList.add("tss-field");
            if (!_inside) _root.classList.add("tss-field-below");
            _root.appendChild(_message);
        }
    }
}
