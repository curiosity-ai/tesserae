using System;
using Transpose;
using static Transpose.Core.dom;

namespace Tesserae
{
    /// <summary>
    /// A surface that traps keyboard focus inside its content while open, used by modals, dialogs and panels.
    /// </summary>
    [Transpose.Name("tss.FocusTrap")]
    public sealed class FocusTrap : IComponent
    {
        private readonly HTMLElement _root;
        private Action _onEscape;
        private Func<bool> _canEscape;
        private Action _onEnter;

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public FocusTrap(IComponent child)
        {
            _root = child.Render();
            AttachFocusTrap();
        }

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public FocusTrap(HTMLElement element)
        {
            _root = element;
            AttachFocusTrap();
        }

        /// <summary>
        /// Runs the callback when Escape is pressed inside, unless a menu or another layer is open on top. Usually closes the
        /// surface.
        /// </summary>
        public FocusTrap TrapEscape(Action onEscape) => TrapEscape(onEscape, null);

        /// <summary>
        /// Runs the callback when Escape is pressed inside, but only while a condition holds: otherwise the key is left for
        /// whatever else listens for it.
        /// </summary>
        /// <param name="onEscape">What Escape does.</param>
        /// <param name="when">Asked on every press; null is always.</param>
        public FocusTrap TrapEscape(Action onEscape, Func<bool> when)
        {
            _onEscape  = onEscape;
            _canEscape = when;
            return this;
        }

        /// <summary>
        /// Runs the callback when Enter is pressed anywhere inside, instead of what Enter would do there: a focused button is not
        /// clicked.
        /// </summary>
        public FocusTrap TrapEnter(Action onEnter)
        {
            _onEnter = onEnter;
            return this;
        }

        private void AttachFocusTrap()
        {
            _root.addEventListener("keydown", ev =>
            {
                var ke = ev as KeyboardEvent;
                if (ke == null) return;

                if (ke.key == "Escape" && _onEscape != null && (_canEscape is null || _canEscape()))
                {
                    // A menu or popover opened over this surface answers Escape first, as ModalStack lets it. One
                    // opened with the mouse leaves the focus in here, so the key reaches this listener before
                    // the menu's own (on document), and closing the surface would close both.
                    if (Layers.IsCovered(_root.closest(".tss-layer").As<HTMLElement>())) return;

                    _onEscape();
                    ke.preventDefault();
                    return;
                }

                if (ke.key == "Enter" && _onEnter != null)
                {
                    _onEnter();
                    ke.preventDefault();
                    return;
                }

                if (ke.key == "Tab")
                {
                    var tabbable = Tabbable(_root);

                    // Nothing to tab to inside is not a way out: the focus stays on the surface
                    if (tabbable.Count == 0)
                    {
                        ke.preventDefault();
                        return;
                    }

                    var firstElement = tabbable[0];
                    var lastElement  = tabbable[tabbable.Count - 1];
                    var active       = document.activeElement as HTMLElement;

                    // The focus is on the surface itself (focused programmatically as it opened, tabindex -1)
                    // or on something the browser can tab to but this list leaves out: the browser's own next
                    // stop could be outside the trap, so the trap picks one inside.
                    var outsideList = active is null || !tabbable.Contains(active);

                    if (ke.shiftKey)
                    {
                        if (SameTabStop(active, firstElement) || outsideList)
                        {
                            lastElement.focus();
                            ke.preventDefault();
                        }
                    }
                    else
                    {
                        if (SameTabStop(active, lastElement) || outsideList)
                        {
                            firstElement.focus();
                            ke.preventDefault();
                        }
                    }
                }
            });
        }

        // What Tab can actually reach inside the trap: no tabindex -1 (an inert copy, a roving row that is not
        // the current one), nothing disabled, nothing without a box (display: none) or hidden from sight.
        internal static System.Collections.Generic.List<HTMLElement> Tabbable(HTMLElement root)
        {
            var candidates = root.querySelectorAll("a[href], button, textarea, input, select, iframe, summary, [contenteditable], [tabindex]");
            var result     = new System.Collections.Generic.List<HTMLElement>();

            for (uint i = 0; i < candidates.length; i++)
            {
                var element = (HTMLElement)candidates[i];

                if (element.tabIndex < 0) continue;
                if (element.hasAttribute("disabled")) continue;
                if (element.closest("[inert]") is object) continue;
                if (element.getClientRects().As<DOMRectList>().length == 0) continue;
                if (window.getComputedStyle(element).visibility == "hidden") continue;

                result.Add(element);
            }

            return result;
        }

        // The radios of one group are a single tab stop, whichever of them has the focus
        private static bool SameTabStop(HTMLElement one, HTMLElement other)
        {
            if (one == other) return true;
            if (one is null || other is null || one.tagName != "INPUT" || other.tagName != "INPUT") return false;

            var a = one.As<HTMLInputElement>();
            var b = other.As<HTMLInputElement>();

            return a.type == "radio" && b.type == "radio" && !string.IsNullOrEmpty(a.name) && a.name == b.name;
        }

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public HTMLElement Render()
        {
            return _root;
        }
    }
}
