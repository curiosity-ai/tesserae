using System;
using System.Threading.Tasks;
using Tesserae;
using static Transpose.Core.dom;

namespace Tesserae
{
    /// <summary>
    /// JavaScript-interop literal describing the current state of a Tippy popover instance.
    /// </summary>
    [Transpose.ObjectLiteral]
    public class TippyInstanceState
    {
        /// <summary>
        /// True when the Tippy instance is enabled and can be shown.
        /// </summary>
        public bool isEnabled;
        /// <summary>
        /// True when the Tippy popover is currently visible.
        /// </summary>
        public bool isVisible;
        /// <summary>
        /// True after the Tippy instance has been destroyed.
        /// </summary>
        public bool isDestroyed;
        /// <summary>
        /// True when the Tippy popper element is mounted in the DOM.
        /// </summary>
        public bool isMounted;
        /// <summary>
        /// True once the Tippy has finished its show animation.
        /// </summary>
        public bool isShown;
    }

    [Transpose.ObjectLiteral]
    public class TippyInstance
    {
        /// <summary>
        /// Clears any pending show/hide delay timeouts on this instance.
        /// </summary>
        public void clearDelayTimeouts() { }
        /// <summary>
        /// Permanently destroys this Tippy instance, releasing its DOM and listeners.
        /// </summary>
        public void destroy() { }
        /// <summary>
        /// Disables this Tippy instance so it can no longer be shown.
        /// </summary>
        public void disable() { }
        /// <summary>
        /// Enables this Tippy instance so it can be shown again.
        /// </summary>
        public void enable() { }
        /// <summary>
        /// Hides the popover immediately.
        /// </summary>
        public void hide() { }
        /// <summary>
        /// Shows the popover.
        /// </summary>
        public void show() { }
        /// <summary>
        /// Hides the popover with an interactive grace period that gives the user time to move the cursor into it before it disappears.
        /// </summary>
        public void hideWithInteractivity() { }
        /// <summary>
        /// Gets the unique numeric identifier assigned to this Tippy instance.
        /// </summary>
        public int id { get; }
        /// <summary>
        /// Removes the popper element from the DOM without destroying the instance.
        /// </summary>
        public void unmount() { }
        /// <summary>
        /// Gets the anchor element the popover is positioned against.
        /// </summary>
        public HTMLElement reference { get; }
        /// <summary>
        /// Replaces the content of the popover with the given element.
        /// </summary>
        public void setContent(HTMLElement content) { }

        /// <summary>
        /// Gets a snapshot of the current state (enabled / visible / mounted / shown / destroyed).
        /// </summary>
        public TippyInstanceState state { get; }
    }

    [Transpose.Name("tss.tippy")]
    public static class Tippy
    {
        /// <summary>
        /// Vertical pixel offset reserved at the top of the viewport. Tooltips anchored to elements above this offset are flipped to avoid being hidden behind a sticky header.
        /// </summary>
        public static int DeadZoneTop = 0;
        private static HTMLElement GetAppendToTarget(HTMLElement hostElement)
        {
            var child  = hostElement;
            var parent = child.parentElement;

            while (parent is object && !parent.classList.contains("tippy-content"))
            {
                child  = parent;
                parent = parent.parentElement;
            }

            if (parent is object && parent.classList.contains("tippy-content"))
            {
                return child;
            }

            return document.body;
        }

        private static Action<TippyInstance, MouseEvent> _doNothing = (_,__) => { };
        /// <summary>
        /// Shows a Tippy popover anchored to the given host element/component with the supplied content and configuration. Returns a delegate that can be invoked to hide the popover programmatically.
        /// </summary>
        /// <returns>
        /// <c>false</c> when the host has nothing to anchor to (it is not in the document, or it or an ancestor is
        /// <c>display: none</c>): nothing is shown, <paramref name="hide"/> does nothing and
        /// <paramref name="onHiddenCallback"/> has already run. A popover that is showing closes the same way when its
        /// host is removed or hidden.
        /// </returns>
        public static bool ShowFor(IComponent hostComponent, IComponent tooltip, out Action hide, TooltipAnimation animation = TooltipAnimation.None, TooltipPlacement placement = TooltipPlacement.Top, int delayShow = 0, int delayHide = 0, int maxWidth = 350, bool arrow = false, string theme = null, bool hideOnClick = true, Action onHiddenCallback = null, Func<bool> onHide = null, Action<TippyInstance, MouseEvent> onClickOutside = null, bool manualTrigger = false, int interactiveBorder = 8)
        {
            var rendered = hostComponent.Render();

            var (element, _) = Stack.GetCorrectItemToApplyStyle(hostComponent);

            if (!CanAnchor(rendered) || !CanAnchor(element))
            {
                hide = () => { };
                onHiddenCallback?.Invoke();
                return false;
            }

            var appendTo = GetAppendToTarget(rendered);

            var renderedTooltip = UI.DIV(tooltip.Render());
            renderedTooltip.style.display      = "block";
            renderedTooltip.style.overflow     = "hidden";
            renderedTooltip.style.textOverflow = "ellipsis";
            document.body.appendChild(renderedTooltip);

            ResizeObserver anchorWatch = null;

            Action onHiddenInternal = () =>
            {
                anchorWatch?.disconnect();
                anchorWatch = null;

                if (element.HasOwnProperty("_tippy"))
                {
                    Transpose.Script.Write("{0}._tippy.destroy();", element);
                }
                onHiddenCallback?.Invoke();
            };

            if (onHide is null) onHide = () => true;

            hide = onHiddenInternal;

            //Remove previous tooltips
            if (element.HasOwnProperty("_tippy"))
            {
                Transpose.Script.Write("{0}._tippy.destroy();", element);
            }

            placement = CheckDeadZone(placement, appendTo);

            //A finger does not stay over what it tapped: the browser's stand-in mouse events would close the popover
            //again right after the tap that opened it. There it closes on a tap outside, like a menu.
            var onTouch = !manualTrigger && IsTouch;
            var trigger = manualTrigger || onTouch ? "manual" : "mouseenter focus";
            // Stack the Tippy popper into the application z-index lane so it always sits above any
            // currently-visible Layer (and so any Layer opened from inside it ends up above the
            // popper in turn — Layers.CurrentZIndex() now reads [data-tippy-root] back). Fall back
            // to Tippy's hard-coded default of 9999 if Layers.AboveCurrent() can't be parsed.
            if (!int.TryParse(Layers.AboveCurrent(), out var zIndex)) zIndex = 9999;

            if (animation == TooltipAnimation.None)
            {
                Transpose.Script.Write("tippy({0}, { content: {1}, interactive: true, interactiveBorder: {13}, trigger: {14}, zIndex: {15}, placement: {2}, appendTo: {3}, maxWidth: {4}, onHidden: {5}, delay: [{6},{7}], arrow: {8}, theme: {9}, hideOnClick: {10}, onHide: {11}, onClickOutside: {12} });",
                                        element, renderedTooltip, placement.ToString(), appendTo.As<object>(), maxWidth, onHiddenInternal, delayShow, delayHide, arrow, theme, hideOnClick, onHide, onClickOutside ?? _doNothing, interactiveBorder, trigger, zIndex);
            }
            else
            {
                Transpose.Script.Write("tippy({0}, { content: {1}, interactive: true, interactiveBorder: {14}, trigger: {15}, zIndex: {16}, placement: {2}, animation: {3},  appendTo: {4}, maxWidth: {5}, onHidden: {6}, delay: [{7},{8}], arrow: {9}, theme: {10}, hideOnClick : {11}, onHide: {12}, onClickOutside: {13} });",
                                        element, renderedTooltip, placement.ToString(), animation.ToString(), appendTo.As<object>(), maxWidth, onHiddenInternal, delayShow, delayHide, arrow, theme, hideOnClick, onHide, onClickOutside ?? _doNothing, interactiveBorder, trigger, zIndex);
            }

            if (onTouch) Transpose.Script.Write("{0}._tippy._tssClosesWithOthers = true;", element);

            Transpose.Script.Write("{0}._tippy.show();", element);

            // 2020-10-05 DWR: Sometimes a tooltip will be attached to an element that is removed from the DOM and then the tooltip is left hanging, orphaned. 
            hostComponent.WhenRemoved(() =>
            {
                onHiddenInternal();
            });

            anchorWatch = CloseWhenHidden(element, onHiddenInternal);

            return true;
        }

        /// <summary>Whether a finger is what the user points with: the last input was a touch, or the device has nothing that can hover.</summary>
        internal static bool IsTouch => Transpose.Script.Write<bool>("!!(tippy.currentInput && tippy.currentInput.isTouch) || window.matchMedia('(hover: none)').matches");

        // A connected element can still have no box: display:none on it or on an ancestor (a parked DockPanel
        // pane, a collapsed section). Its rect is then 0,0,0,0, and Popper places the popover in the page's
        // top-left corner, over whatever is drawn there.
        private static bool CanAnchor(HTMLElement element)
        {
            return element.isConnected && element.getClientRects().As<DOMRectList>().length > 0;
        }

        // The host losing its box while the popover shows is the same as the host being removed: close it.
        // A ResizeObserver fires when an element goes to display:none, wherever it is scrolled to; an
        // IntersectionObserver does not when the host was already out of view.
        private static ResizeObserver CloseWhenHidden(HTMLElement anchor, Action close)
        {
            var watch = new ResizeObserver((entries, obs) =>
            {
                if (!CanAnchor(anchor)) close();
            });

            watch.observe(anchor);

            return watch;
        }

        private static TooltipPlacement CheckDeadZone(TooltipPlacement placement, HTMLElement appendTo)
        {
            var rect = appendTo.getBoundingClientRect().As<DOMRect>();

            if (rect.top <= DeadZoneTop)
            {
                switch (placement)
                {
                    case TooltipPlacement.Top:
                        placement = TooltipPlacement.Bottom;
                        break;
                    case TooltipPlacement.TopStart:
                        placement = TooltipPlacement.BottomStart;
                        break;
                    case TooltipPlacement.TopEnd:
                        placement = TooltipPlacement.BottomEnd;
                        break;
                }
            }

            return placement;
        }

        /// <summary>
        /// Shows a Tippy popover anchored to the given host element/component with the supplied content and configuration. Returns a delegate that can be invoked to hide the popover programmatically.
        /// </summary>
        /// <param name="manualTrigger">
        /// When <c>true</c>, the popover uses a manual trigger and Tippy installs no automatic show/hide listeners.
        /// In particular this disables the default mouseleave-hide on the anchor, which is the correct behaviour for
        /// imperatively-shown popovers (menus, comboboxes, etc.) where the user needs to be able to traverse the gap
        /// between the anchor and the popover surface without it closing under them.
        /// </param>
        /// <returns>
        /// <c>false</c> when <paramref name="hostElement"/> has nothing to anchor to (it is not in the document, or it
        /// or an ancestor is <c>display: none</c>): nothing is shown, <paramref name="hide"/> does nothing and
        /// <paramref name="onHiddenCallback"/> has already run. A popover that is showing closes the same way when its
        /// host is removed or hidden.
        /// </returns>
        public static bool ShowFor(HTMLElement hostElement, HTMLElement tooltip, out Action hide, TooltipAnimation animation = TooltipAnimation.None, TooltipPlacement placement = TooltipPlacement.Top, int delayShow = 0, int delayHide = 0, int maxWidth = 350, bool arrow = false, string theme = null, bool hideOnClick = true, Action onHiddenCallback = null, Func<bool> onHide = null, Action<TippyInstance, MouseEvent> onClickOutside = null, bool manualTrigger = false, int interactiveBorder = 8)
        {
            if (!CanAnchor(hostElement))
            {
                hide = () => { };
                onHiddenCallback?.Invoke();
                return false;
            }

            var appendTo = GetAppendToTarget(hostElement);

            document.body.appendChild(tooltip);

            ResizeObserver anchorWatch = null;

            Action onHiddenInternal = () =>
            {
                anchorWatch?.disconnect();
                anchorWatch = null;

                if (hostElement.HasOwnProperty("_tippy"))
                {
                    Transpose.Script.Write("{0}._tippy.destroy();", hostElement);
                }
                onHiddenCallback?.Invoke();
            };

            if (onHide is null) onHide = () => true;

            hide = onHiddenInternal;

            //Remove previous tooltips
            if (hostElement.HasOwnProperty("_tippy"))
            {
                Transpose.Script.Write("{0}._tippy.destroy();", hostElement);
            }

            placement = CheckDeadZone(placement, hostElement);

            //A finger does not stay over what it tapped: the browser's stand-in mouse events would close the popover
            //again right after the tap that opened it. There it closes on a tap outside, like a menu.
            var onTouch = !manualTrigger && IsTouch;
            var trigger = manualTrigger || onTouch ? "manual" : "mouseenter focus";
            // Stack the Tippy popper into the application z-index lane so it always sits above any
            // currently-visible Layer (and so any Layer opened from inside it ends up above the
            // popper in turn — Layers.CurrentZIndex() now reads [data-tippy-root] back). Fall back
            // to Tippy's hard-coded default of 9999 if Layers.AboveCurrent() can't be parsed.
            if (!int.TryParse(Layers.AboveCurrent(), out var zIndex)) zIndex = 9999;

            if (animation == TooltipAnimation.None)
            {
                Transpose.Script.Write("tippy({0}, { content: {1}, interactive: true, interactiveBorder: {13}, trigger: {14}, zIndex: {15}, placement: {2}, appendTo: {3}, maxWidth: {4}, onHidden: {5}, delay: [{6},{7}], arrow: {8}, theme: {9}, hideOnClick: {10}, onHide: {11}, onClickOutside: {12} });",
                                hostElement, tooltip, placement.ToString(), appendTo.As<object>(), maxWidth, onHiddenInternal, delayShow, delayHide, arrow, theme, hideOnClick, onHide, onClickOutside ?? _doNothing, interactiveBorder, trigger, zIndex);
            }
            else
            {
                Transpose.Script.Write("tippy({0}, { content: {1}, interactive: true, interactiveBorder: {14}, trigger: {15}, zIndex: {16}, placement: {2}, animation: {3},  appendTo: {4}, maxWidth: {5}, onHidden: {6}, delay: [{7},{8}], arrow: {9}, theme: {10}, hideOnClick : {11}, onHide: {12}, onClickOutside: {13} });",
                                hostElement, tooltip, placement.ToString(), animation.ToString(), appendTo.As<object>(), maxWidth, onHiddenInternal, delayShow, delayHide, arrow, theme, hideOnClick, onHide, onClickOutside ?? _doNothing, interactiveBorder, trigger, zIndex);
            }

            if (onTouch) Transpose.Script.Write("{0}._tippy._tssClosesWithOthers = true;", hostElement);

            Transpose.Script.Write("{0}._tippy.show();", hostElement);

            // 2020-10-05 DWR: Sometimes a tooltip will be attached to an element that is removed from the DOM and then the tooltip is left hanging, orphaned. 
            DomObserver.WhenRemoved(hostElement, () =>
            {
                onHiddenInternal();
            });

            anchorWatch = CloseWhenHidden(hostElement, onHiddenInternal);

            return true;
        }

        /// <summary>
        /// Hides every currently visible Tippy instance in the document <strong>except</strong>
        /// those configured with <c>trigger: 'manual'</c>.
        /// </summary>
        /// <remarks>
        /// Manual-trigger Tippy instances are imperatively-managed popovers — the new
        /// <see cref="Popover"/> / <see cref="Menu"/> surfaces, plus the existing TreeCommand /
        /// SidebarCommand / Teaching menus that call <see cref="ShowFor(HTMLElement, HTMLElement, out Action, TooltipAnimation, TooltipPlacement, int, int, int, bool, string, bool, Action, Func{bool}, Action{TippyInstance, MouseEvent}, bool, int)"/>
        /// with <c>manualTrigger: true</c>. Those should stay open when an unrelated layer opens
        /// (otherwise nesting a layer-based control like <see cref="Dropdown"/> inside a popover would
        /// instantly destroy the popover). Hover-shown tooltips, by contrast, are exactly what this
        /// method is meant to clean up.
        /// </remarks>
        public static void HideAll()
        {
            // Find every visible popper (each Tippy popper is rendered as a root element bearing
            // data-tippy-root, with the instance attached via the _tippy property), and hide it
            // unless the instance was created with trigger: 'manual'.
            Transpose.Script.Write(@"
                document.querySelectorAll('[data-tippy-root]').forEach(function(root) {
                    var inst = root._tippy;
                    if (!inst || !inst.props) return;
                    if (inst.props.trigger === 'manual' && !inst._tssClosesWithOthers) return;
                    inst.hide();
                });
            ");
        }

        internal static void CheckRepositionNeeded(HTMLElement container)
        {
            if (!container.isConnected) return;
            var parent = container.parentElement;

            while (parent is object)
            {
                // popperInstance only exists while the tippy is mounted: skip a hidden one (e.g. the
                // reference element of a tooltip that isn't showing) and keep looking for an open one.
                if (parent.HasOwnProperty("_tippy") && Transpose.Script.Write<bool>("!!{0}._tippy.popperInstance", parent))
                {
                    Transpose.Script.Write("{0}._tippy.popperInstance.update()", parent);
                    break;
                }
                parent = parent.parentElement;
            }
        }
    }
}