using System;
using System.Collections.Generic;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// A grid of named colour swatches for letting users pick from a predefined palette.
    /// </summary>
    [Transpose.Name("tss.ColorPalette")]
    public sealed class ColorPalette : ComponentBase<ColorPalette, HTMLElement>
    {
        /// <summary>
        /// Configures the component to define.
        /// </summary>
        public static ColorAndLabel Define(string label, string color) => new ColorAndLabel() { Color = color, Label = label };
        public class ColorAndLabel
        {
            /// <summary>
            /// Gets or sets the label shown by the component.
            /// </summary>
            public string Label{ get; set; }
            /// <summary>
            /// Gets or sets the color of the component.
            /// </summary>
            public string Color { get; set; }
        }
        private readonly List<SwatchEntry>     _swatches      = new List<SwatchEntry>();
        private          HTMLElement           _selectedSwatch;
        private          string               _value;
        private          bool                 _withCustom;
        private readonly HTMLInputElement     _customInput;
        private          Action<string>       _valueChanged;

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public ColorPalette()
        {
            _customInput = document.createElement("input") as HTMLInputElement;
            _customInput.type      = "color";
            _customInput.className = "tss-colorpalette-custom-input";
            _customInput.setAttribute("aria-label", "Custom color");
            _customInput.addEventListener("input",  _ => SelectColor(_customInput.value, null));
            _customInput.addEventListener("change", _ => SelectColor(_customInput.value, null));

            InnerElement = Div(Att("tss-colorpalette", role: "radiogroup", ariaLabel: "Color palette"));
        }

        /// <summary>Gets the currently selected hex color string.</summary>
        public string Value => _value;

        /// <summary>Adds a swatch with a label and hex color.</summary>
        public ColorPalette AddSwatch(string label, string hexColor)
        {
            var swatch = new SwatchEntry(label, hexColor);
            _swatches.Add(swatch);
            var el = CreateSwatchElement(swatch);
            InnerElement.appendChild(el);
            return this;
        }

        /// <summary>Adds multiple swatches from an array of (label, hexColor) tuples.</summary>
        public ColorPalette Swatches(params ColorAndLabel[] entries)
        {
            foreach (var lc in entries)
                AddSwatch(lc.Label, lc.Color);
            return this;
        }

        /// <summary>Selects a color by hex value programmatically.</summary>
        public ColorPalette SetValue(string hexColor)
        {
            SelectColor(hexColor, null);
            return this;
        }

        /// <summary>Adds a "custom…" swatch that opens the browser color picker.</summary>
        public ColorPalette WithCustomColor(bool value = true)
        {
            _withCustom = value;

            if (_withCustom && !InnerElement.contains(_customInput))
            {
                var wrapper = Span(Att("tss-colorpalette-swatch tss-colorpalette-custom"));
                wrapper.setAttribute("role",       "radio");
                wrapper.setAttribute("aria-label", "Custom color");
                wrapper.setAttribute("tabindex",   "0");
                wrapper.style.background = "conic-gradient(red, yellow, lime, cyan, blue, magenta, red)";
                wrapper.style.backgroundSize = "125% 125%";
                wrapper.style.backgroundPosition ="center";

                Raw(wrapper).Tooltip("Custom color");
                wrapper.addEventListener("click",   _ => _customInput.click());
                wrapper.addEventListener("keydown", e =>
                {
                    var kb = e.As<KeyboardEvent>();
                    if (kb.key == "Enter" || kb.key == " ") { _customInput.click(); e.preventDefault(); }
                });
                InnerElement.appendChild(wrapper);
                InnerElement.appendChild(_customInput);
            }
            else if (!_withCustom && InnerElement.contains(_customInput))
            {
                InnerElement.removeChild(_customInput);
            }

            return this;
        }

        /// <summary>Registers a callback for when the selected color changes.</summary>
        public ColorPalette OnChange(Action<string> onChange)
        {
            _valueChanged += onChange;
            return this;
        }

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public override HTMLElement Render() => InnerElement;

        private HTMLElement CreateSwatchElement(SwatchEntry entry)
        {
            var el = Span(Att("tss-colorpalette-swatch"));
            el.setAttribute("role",       "radio");
            el.setAttribute("aria-label", entry.Label);
            el.setAttribute("tabindex",   "0");
            el.style.background = entry.Color;
            Raw(el).Tooltip(entry.Label);

            DelegatedEvents.On(el, "click",   _ => SelectColor(entry.Color, el));
            DelegatedEvents.On(el, "keydown", e =>
            {
                var kb = e.As<KeyboardEvent>();
                if (kb.key == "Enter" || kb.key == " ") { SelectColor(entry.Color, el); e.preventDefault(); }
            });

            entry.Element = el;
            return el;
        }

        private void SelectColor(string color, HTMLElement sourceEl)
        {
            _value = color;

            //Only the swatch that loses the selection and the one that gains it are written.
            if (_selectedSwatch != null && _selectedSwatch != sourceEl) MarkSelected(_selectedSwatch, false);

            _selectedSwatch = sourceEl;

            if (sourceEl != null) MarkSelected(sourceEl, true);

            _valueChanged?.Invoke(_value);
        }

        private static void MarkSelected(HTMLElement swatch, bool selected)
        {
            swatch.UpdateClassIf(selected, "tss-selected");

            if (selected)
            {
                if (swatch.getAttribute("aria-checked") != "true") swatch.setAttribute("aria-checked", "true");
            }
            else if (swatch.hasAttribute("aria-checked"))
            {
                swatch.removeAttribute("aria-checked");
            }
        }

        private class SwatchEntry
        {
            /// <summary>
            /// Gets or sets the label shown by the component.
            /// </summary>
            public string       Label   { get; }
            /// <summary>
            /// Gets or sets the color of the component.
            /// </summary>
            public string       Color   { get; }
            /// <summary>
            /// Gets or sets the element.
            /// </summary>
            public HTMLElement  Element { get; set; }

            /// <summary>
            /// Initializes a new instance of this class.
            /// </summary>
            public SwatchEntry(string label, string color)
            {
                Label = label;
                Color = color;
            }
        }
    }
}
