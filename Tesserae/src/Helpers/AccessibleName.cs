using System.Collections.Generic;
using static Transpose.Core.dom;

namespace Tesserae
{
    /// <summary>
    /// Ties the parts of a form field together for assistive technology and browser automation: the control and the
    /// label it was put in, the control and its error message. A component never has to declare anything: the
    /// controls are found in the DOM it rendered, so a component written in an application is named the same way.
    /// </summary>
    internal static class AccessibleName
    {
        // Holds the name the toolkit fell back to (a placeholder, a generic "Text editor"), which a Label may replace.
        // The name itself rather than a flag, so an .AriaLabel(...) set over it is seen to be somebody's own.
        internal const string DEFAULT_NAME_ATTRIBUTE = "data-tss-default-name";

        // Marks a <label> inside the control's own component (a Toggle's On/Off text), which only names it until a Label does.
        internal const string OWN_LABEL_ATTRIBUTE = "data-tss-own-label";

        private const string CONTROLS = "input:not([type=hidden]):not([type=file]), textarea, select, [role=combobox], [role=textbox]";

        private static int _nextId;

        /// <summary>The element's id, giving it one if it has none.</summary>
        internal static string IdOf(HTMLElement element)
        {
            if (string.IsNullOrEmpty(element.id))
            {
                element.id = $"tss-id-{_nextId}";
                _nextId++;
            }

            return element.id;
        }

        /// <summary>Names a control that nobody has named, with a name a Label or the consumer's own replaces.</summary>
        internal static void SetDefault(HTMLElement control, string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return;
            if (control.hasAttribute("aria-label") && !HasDefaultName(control)) return;

            control.setAttribute("aria-label", name);
            control.setAttribute(DEFAULT_NAME_ATTRIBUTE, name);
        }

        private static bool HasDefaultName(HTMLElement control)
        {
            return control.hasAttribute(DEFAULT_NAME_ATTRIBUTE) && control.getAttribute(DEFAULT_NAME_ATTRIBUTE) == control.getAttribute("aria-label");
        }

        /// <summary>
        /// The one form control inside an element that is not a control itself, or null when there is none or more
        /// than one: what a name given to a component's root (its container, for an input) is meant for.
        /// </summary>
        internal static HTMLElement OnlyControlIn(HTMLElement element)
        {
            var controls = element.querySelectorAll(CONTROLS);

            return controls.length == 1 ? (HTMLElement)controls[0] : null;
        }

        /// <summary>
        /// Makes <paramref name="label"/> the name of the controls in <paramref name="content"/>. One native control
        /// gets the label's <c>for</c>, so clicking the label also focuses or toggles it; one that is not native is
        /// referenced by id; several become a group with the label's name.
        /// </summary>
        internal static void Label(HTMLLabelElement label, HTMLElement content)
        {
            label.htmlFor = string.Empty;
            label.onclick = null;
            content.removeAttribute("role");
            content.removeAttribute("aria-labelledby");

            var found    = content.querySelectorAll(CONTROLS);
            var controls = new List<HTMLElement>();

            for (uint i = 0; i < found.length; i++)
            {
                controls.Add((HTMLElement)found[i]);
            }

            if (controls.Count == 0) return;

            if (controls.Count > 1)
            {
                content.setAttribute("role",            "group");
                content.setAttribute("aria-labelledby", IdOf(label));

                foreach (var one in controls)
                {
                    if (!HasOwnName(one)) one.setAttribute("aria-labelledby", IdOf(label));
                }

                return;
            }

            var control = controls[0];

            DropDefaultName(control, content);

            if (control.tagName == "INPUT" || control.tagName == "TEXTAREA" || control.tagName == "SELECT")
            {
                label.htmlFor = IdOf(control);
            }
            else
            {
                if (!control.hasAttribute("aria-label")) control.setAttribute("aria-labelledby", IdOf(label));

                // What a native control's label does by itself.
                label.onclick = _ => control.focus();
            }
        }

        private static void DropDefaultName(HTMLElement control, HTMLElement content)
        {
            if (HasDefaultName(control) || control.hasAttribute("data-tss-tooltip-name"))
            {
                control.removeAttribute("aria-label");
                control.removeAttribute(DEFAULT_NAME_ATTRIBUTE);
                control.removeAttribute("data-tss-tooltip-name");
            }

            var own = content.querySelectorAll($"label[{OWN_LABEL_ATTRIBUTE}]");

            for (uint i = 0; i < own.length; i++)
            {
                ((HTMLLabelElement)own[i]).htmlFor = string.Empty;
            }
        }

        private static bool HasOwnName(HTMLElement control)
        {
            if (HasDefaultName(control)) return false;
            if (control.hasAttribute("aria-label") || control.hasAttribute("aria-labelledby")) return true;

            if (!string.IsNullOrEmpty(control.id) && document.querySelector($"label[for=\"{control.id}\"]") is object) return true;

            // Wrapped in a label with text in it: a checkbox and its caption, a radio button and its option.
            var wrapping = control.closest("label");

            return wrapping != null && !string.IsNullOrWhiteSpace(wrapping.textContent);
        }

        /// <summary>
        /// Says on the control what the red border says to the eye: that its value is invalid, and which text explains why.
        /// </summary>
        internal static void SetInvalid(HTMLElement control, HTMLElement message, bool isInvalid)
        {
            var id = IdOf(message);

            if (isInvalid)
            {
                control.setAttribute("aria-invalid", "true");
                if (!control.hasAttribute("aria-describedby")) control.setAttribute("aria-describedby", id);
            }
            else
            {
                control.removeAttribute("aria-invalid");
                if (control.getAttribute("aria-describedby") == id) control.removeAttribute("aria-describedby");
            }
        }

        /// <summary>Sets or removes <c>aria-required</c>.</summary>
        internal static void SetRequired(HTMLElement control, bool isRequired)
        {
            if (isRequired) control.setAttribute("aria-required", "true");
            else control.removeAttribute("aria-required");
        }
    }
}
