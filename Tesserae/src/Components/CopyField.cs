using System;
using static Transpose.Core.dom;
using static Tesserae.UI;
using static TNT.T;

namespace Tesserae
{
    /// <summary>
    /// A value to take away, not to edit: an id, a URL, an API key. A read-only field with a <see cref="CopyButton"/> inside its
    /// end, and with <see cref="Secret"/> the value is masked until it is revealed (copying never needs that).
    /// </summary>
    [Transpose.Name("tss.CopyField")]
    public sealed class CopyField : ComponentBase<CopyField, HTMLElement>
    {
        private readonly HTMLInputElement _input;
        private readonly HTMLElement      _commands;
        private readonly CopyButton       _copy;
        private          Button           _reveal;

        /// <summary>Initializes a field holding <paramref name="value"/>.</summary>
        public CopyField(string value = null)
        {
            _input          = TextBox(Att("tss-textbox tss-copyfield-input", type: "text"));
            _input.readOnly = true;
            _input.value    = value ?? "";
            _input.setAttribute("spellcheck", "false");

            _copy        = new CopyButton(() => _input.value);
            _commands    = Div(Att("tss-copyfield-commands"), _copy.Render());
            InnerElement = Div(Att("tss-copyfield"), _input, _commands);

            // Focus takes the whole value, so Ctrl+C works as well as the button does.
            _input.addEventListener("focus", _ => _input.select());
        }

        /// <summary>Gets or sets the value.</summary>
        public string Value
        {
            get => _input.value;
            set => _input.value = value ?? "";
        }

        /// <summary>Gets whether the value is masked right now.</summary>
        public bool IsMasked => _input.type == "password";

        /// <summary>Sets the value.</summary>
        public CopyField SetValue(string value)
        {
            Value = value;
            return this;
        }

        /// <summary>Names the value for the copy button's tooltip and for assistive technology: <c>SetLabel("API key")</c>.</summary>
        public CopyField SetLabel(string what)
        {
            _input.setAttribute("aria-label", what ?? "");
            _copy.SetLabel(what);
            return this;
        }

        /// <summary>
        /// Masks the value and adds a button that shows and hides it. The value is still in the page: this keeps it off a shared
        /// screen, it does not protect it.
        /// </summary>
        public CopyField Secret(bool value = true)
        {
            if (value && _reveal is null)
            {
                _reveal = Button().NoBorder().NoBackground().Class("tss-copybutton");
                _reveal.OnClick(() => SetMasked(!IsMasked));
                _reveal.Render().setAttribute("aria-label", "Show value".t());
                _commands.insertBefore(_reveal.Render(), _commands.firstChild);
                InnerElement.classList.add("tss-copyfield-secret");
            }
            else if (!value && _reveal is object)
            {
                _commands.removeChild(_reveal.Render());
                _reveal = null;
                InnerElement.classList.remove("tss-copyfield-secret");
            }

            SetMasked(value);

            return this;
        }

        /// <summary>Registers a callback invoked after the value reached the clipboard.</summary>
        public CopyField OnCopied(Action onCopied)
        {
            _copy.OnCopied(onCopied);
            return this;
        }

        private void SetMasked(bool masked)
        {
            _input.type = masked ? "password" : "text";
            _input.setAttribute("autocomplete", "off");

            if (_reveal is null) return;

            // aria-pressed carries the state, so the name stays the same in both.
            _reveal.SetIcon(masked ? UIcons.Eye : UIcons.EyeCrossed);
            _reveal.Render().setAttribute("aria-pressed", masked ? "false" : "true");
            _reveal.RemoveTooltip();
            _reveal.Tooltip(masked ? "Show".t() : "Hide".t());
        }

        /// <summary>Renders the component's root HTML element.</summary>
        public override HTMLElement Render() => InnerElement;
    }
}
