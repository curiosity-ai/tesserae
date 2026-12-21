using System;
using System.Linq;
using static TNT.T;
using static Tesserae.UI;
using static Transpose.Core.dom;

namespace Tesserae
{
    /// <summary>
    /// A form input for picking a color, backed by the browser's native color input.
    /// </summary>
    [Transpose.Name("tss.ColorPicker")]
    public class ColorPicker : Input<ColorPicker>
    {
        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public ColorPicker(Color color) : base("color", color?.ToHex() ?? "#000000")
        {
            Render().classList.add("tss-colorpicker");
        }

        /// <summary>
        /// Gets or sets the color of the component.
        /// </summary>
        public Color Color
        {
            get
            {
                return Color.FromString(Text);
            }
            set
            {
                SetColor(value);
            }
        }

        /// <summary>
        /// Sets the color of the component.
        /// </summary>
        public ColorPicker SetColor(Color color) => SetText(color.ToHex());

        private HTMLInputElement _hex;
        private HTMLDivElement   _swatches;
        private bool             _isComposed;

        /// <summary>
        /// Adds a field beside the color for reading, typing and pasting its hex code: <c>#0029E7</c>, <c>0029E7</c> or
        /// <c>#02E</c>. Leaving it with anything else in it puts the current color back.
        /// </summary>
        public ColorPicker WithHex()
        {
            if (_hex is object) return this;

            _hex = UI.TextBox(Att("tss-textbox tss-colorpicker-hex", type: "text", ariaLabel: "Hex color".t()));
            _hex.maxLength    = 7;
            _hex.spellcheck   = false;
            _hex.autocomplete = "off";

            _hex.addEventListener("input", e =>
            {
                e.stopPropagation();

                // Three digits are a color too, but also the first half of six: those wait until the field is left
                var hex = Normalize(_hex.value);
                if (hex is object && _hex.value.Trim().TrimStart('#').Length == 6) Pick(hex);
            });

            _hex.addEventListener("change", e =>
            {
                e.stopPropagation();

                var hex = Normalize(_hex.value);
                if (hex is object) Pick(hex);
                _hex.value = Text;
            });

            Compose();
            Render().insertBefore(_hex, InnerElement.nextSibling);
            ShowEnabled();
            ShowColor();

            return this;
        }

        /// <summary>
        /// Offers a row of ready colors to pick with one click, such as a brand's palette. Any other color can still be picked.
        /// Calling it again replaces them.
        /// </summary>
        /// <param name="colors">Colors in any form <see cref="Tesserae.Color.FromString"/> reads: <c>#0029E7</c>, <c>rgb(0, 41, 231)</c>, <c>var(--name)</c>.</param>
        public ColorPicker Swatches(params string[] colors)
        {
            _swatches?.remove();
            _swatches = null;

            if (colors is null || colors.Length == 0) return this;

            _swatches = Div(Att("tss-colorpicker-swatches", role: "radiogroup", ariaLabel: "Colors".t()));

            foreach (var hex in colors.Select(c => Color.FromString(c.Trim()).ToHex().ToLower()).Distinct())
            {
                var swatch = UI.Button(Att("tss-colorpicker-swatch", type: "button", role: "radio", ariaLabel: hex.ToUpper(), title: hex.ToUpper()));
                swatch.setAttribute("data-color", hex);
                swatch.style.setProperty("--tss-colorpicker-swatch", hex);
                swatch.onclick = _ => Pick(hex);
                _swatches.appendChild(swatch);
            }

            KeyboardNavigation.AttachRoving(_swatches, "radio", bothAxes: true);

            Compose();
            Render().insertBefore(_swatches, Render().querySelector(".tss-textbox-error").As<HTMLElement>());
            ShowEnabled();
            ShowColor();

            return this;
        }

        private void Compose()
        {
            if (_isComposed) return;
            _isComposed = true;

            Render().classList.add("tss-colorpicker-composed");
            Render().setAttribute("role", "group");
            AccessibleName.SetDefault(InnerElement, "Color".t());

            EnabledChanged = ShowEnabled;
            AsObservable().ObserveFutureChanges(_ => ShowColor());
        }

        // As if it had been picked in the browser's own dialog, so everything that listens to the input hears about it
        private void Pick(string hex)
        {
            if (string.Equals(InnerElement.value, hex, StringComparison.OrdinalIgnoreCase)) return;

            InnerElement.value = hex;
            InnerElement.dispatchEvent(new Event("input",  new EventInit { bubbles = true }));
            InnerElement.dispatchEvent(new Event("change", new EventInit { bubbles = true }));
        }

        private void ShowColor()
        {
            var hex = InnerElement.value.ToLower();

            if (_hex is object && document.activeElement != _hex) _hex.value = hex;

            if (_swatches is null) return;

            var swatches = _swatches.children.Select(c => c.As<HTMLElement>()).ToArray();
            var selected = swatches.FirstOrDefault(s => s.getAttribute("data-color") == hex);

            foreach (var swatch in swatches) KeyboardNavigation.MarkSelected(swatch, swatch == selected, "aria-checked");

            if (selected is null) swatches[0].tabIndex = 0;
        }

        private void ShowEnabled()
        {
            if (_hex is object)
            {
                _hex.disabled = !IsEnabled;
                _hex.UpdateClassIf(!IsEnabled, "tss-disabled");
            }

            if (_swatches is object)
            {
                foreach (var swatch in _swatches.children) swatch.As<HTMLButtonElement>().disabled = !IsEnabled;
            }
        }

        private static string Normalize(string text)
        {
            var digits = (text ?? "").Trim().TrimStart('#').ToLower();

            if (digits.Length != 3 && digits.Length != 6 || digits.Any(c => "0123456789abcdef".IndexOf(c) < 0)) return null;

            return "#" + (digits.Length == 3 ? string.Concat(digits.Select(c => $"{c}{c}")) : digits);
        }
    }
}