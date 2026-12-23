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
        /// Pairs a CSS colour with the name shown for it, to pass to the palette.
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
        private          HTMLElement          _customSwatch;

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public ColorPalette()
        {
            _customInput = document.createElement("input") as HTMLInputElement;
            _customInput.type      = "color";
            _customInput.className = "tss-colorpalette-custom-input";
            _customInput.setAttribute("aria-label", "Custom color");
            _customInput.addEventListener("input",  _ => SelectColor(_customInput.value, _customSwatch));
            _customInput.addEventListener("change", _ => SelectColor(_customInput.value, _customSwatch));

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
            // Before the custom swatch, which closes the row whatever order the two were asked for in
            InnerElement.insertBefore(el, _customSwatch);
            MarkSelected(_selectedSwatch ?? (_value is object ? SwatchFor(_value) : null));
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
            SelectColor(hexColor, SwatchFor(hexColor));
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
                wrapper.style.background = "conic-gradient(red, yellow, lime, cyan, blue, magenta, red)";
                wrapper.style.backgroundSize = "125% 125%";
                wrapper.style.backgroundPosition ="center";

                Raw(wrapper).Tooltip("Custom color");
                wrapper.addEventListener("click",   _ => _customInput.click());
                wrapper.addEventListener("keydown", e =>
                {
                    var kb = e.As<KeyboardEvent>();
                    if (kb.key == "Enter" || kb.key == " ") { _customInput.click(); e.preventDefault(); }
                    else MoveFocus(kb, wrapper);
                });
                InnerElement.appendChild(wrapper);
                InnerElement.appendChild(_customInput);
                _customSwatch = wrapper;
                MarkSelected(_selectedSwatch);
            }
            else if (!_withCustom && InnerElement.contains(_customInput))
            {
                InnerElement.removeChild(_customInput);
                InnerElement.removeChild(_customSwatch);
                if (_selectedSwatch == _customSwatch) _selectedSwatch = null;
                _customSwatch = null;
                MarkSelected(_selectedSwatch);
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
            el.style.background = entry.Color;
            Raw(el).Tooltip(entry.Label);

            DelegatedEvents.On(el, "click",   _ => SelectColor(entry.Color, el));
            DelegatedEvents.On(el, "keydown", e =>
            {
                var kb = e.As<KeyboardEvent>();
                if (kb.key == "Enter" || kb.key == " ") { SelectColor(entry.Color, el); e.preventDefault(); }
                else MoveFocus(kb, el);
            });

            entry.Element = el;
            return el;
        }

        private void SelectColor(string color, HTMLElement sourceEl)
        {
            _value = color;
            MarkSelected(sourceEl);
            _valueChanged?.Invoke(_value);
        }

        // The swatch of a colour that was set rather than clicked, or the custom one when no swatch has it.
        private HTMLElement SwatchFor(string color)
        {
            foreach (var s in _swatches)
            {
                if (string.Equals(s.Color, color, StringComparison.OrdinalIgnoreCase)) return s.Element;
            }

            return string.IsNullOrEmpty(color) ? null : _customSwatch;
        }

        // The palette is one tab stop, on the chosen swatch or else the first, and the arrow keys move inside it.
        private void MarkSelected(HTMLElement selected)
        {
            _selectedSwatch = selected;

            var stop = selected;

            foreach (var el in SwatchElements())
            {
                if (stop is null) stop = el;

                el.classList.toggle("tss-selected", el == selected);
                UI.SetAttribute(el, "aria-checked", el == selected ? "true" : "false");
                UI.SetAttribute(el, "tabindex",     el == stop ? "0" : "-1");
            }
        }

        private List<HTMLElement> SwatchElements()
        {
            var all = new List<HTMLElement>();
            foreach (var s in _swatches) all.Add(s.Element);
            if (_customSwatch is object) all.Add(_customSwatch);
            return all;
        }

        private void MoveFocus(KeyboardEvent e, HTMLElement from)
        {
            var all = SwatchElements();
            var at  = all.IndexOf(from);

            switch (e.key)
            {
                case "ArrowRight":
                case "ArrowDown": at = (at + 1) % all.Count; break;
                case "ArrowLeft":
                case "ArrowUp":   at = (at + all.Count - 1) % all.Count; break;
                case "Home":      at = 0; break;
                case "End":       at = all.Count - 1; break;
                default:          return;
            }

            StopEvent(e);
            from.setAttribute("tabindex", "-1");
            all[at].setAttribute("tabindex", "0");
            all[at].focus();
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
