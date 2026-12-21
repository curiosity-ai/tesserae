using static Transpose.Core.dom;

namespace Tesserae
{
    /// <summary>
    /// Names an element that has no role from its tooltip. <c>aria-label</c> is ignored on a plain <c>div</c> or
    /// <c>span</c>, so one that only draws something (an avatar, a status dot) becomes an image with that name. An image
    /// hides everything in it from a screen reader, so the element is watched for as long as it is one: the moment text or a
    /// control arrives in it, or it is given a role of its own, it stops being an image.
    /// </summary>
    internal static class GenericName
    {
        private const string IMAGE_ATTRIBUTE = "data-tss-tooltip-image";

        // What an image would take away from a screen reader.
        private const string CONTENT = "a[href], button, input, select, textarea, iframe, video, audio, object, summary, [contenteditable], [tabindex], [role], [aria-label], [aria-labelledby], img[alt]:not([alt='']), title";

        internal static bool Applies(HTMLElement element)
        {
            if (element.hasAttribute(IMAGE_ATTRIBUTE)) return true;
            if (element.hasAttribute("role")) return false;

            switch (element.tagName)
            {
                case "DIV":
                case "SPAN":
                case "P":    return true;
                case "A":    return !element.hasAttribute("href");
                default:     return false;
            }
        }

        internal static void Set(HTMLElement element, string name)
        {
            var isWatched = element.hasAttribute(IMAGE_ATTRIBUTE);

            Settle(element, name);

            if (isWatched || HasText(element)) return;

            // Runs before the browser paints or tells assistive technology anything, and goes away with the element.
            new MutationObserver((_, observer) =>
            {
                var tooltip = IComponentExtensions.TooltipTextOf(element);

                if (!Settle(element, string.IsNullOrWhiteSpace(tooltip) ? name : tooltip.Trim())) observer.disconnect();
            }).observe(element, new MutationObserverInit { childList = true, subtree = true, characterData = true, attributes = true, attributeFilter = new[] { "role", "tabindex", "aria-label", "alt", "href", "contenteditable" } });
        }

        // Answers whether what the element is may still change.
        private static bool Settle(HTMLElement element, string name)
        {
            var isImage = element.hasAttribute(IMAGE_ATTRIBUTE);
            var hasText = HasText(element);
            var hasRole = isImage ? element.getAttribute("role") != "img" : element.hasAttribute("role") || (element.tagName == "A" && element.hasAttribute("href"));

            if (hasRole)
            {
                element.removeAttribute(IMAGE_ATTRIBUTE);

                if (hasText) RemoveName(element);
                else SetName(element, name);

                return false;
            }

            if (!hasText && element.querySelector(CONTENT) is null)
            {
                if (!isImage)
                {
                    element.setAttribute("role",          "img");
                    element.setAttribute(IMAGE_ATTRIBUTE, "");
                }

                SetName(element, name);
                return true;
            }

            if (isImage)
            {
                element.removeAttribute("role");
                element.removeAttribute(IMAGE_ATTRIBUTE);
            }

            RemoveName(element);
            return !hasText;
        }

        private static bool HasText(HTMLElement element) => !string.IsNullOrWhiteSpace(element.textContent);

        private static void SetName(HTMLElement element, string name)
        {
            if (element.hasAttribute("aria-labelledby")) return;
            if (element.hasAttribute("aria-label") && !HasOurName(element)) return;
            if (element.getAttribute("aria-label") == name) return;

            element.setAttribute("aria-label", name);
            element.setAttribute(IComponentExtensions.TOOLTIP_NAME_ATTRIBUTE, name);
        }

        // The mark holds the name it was put there with, so a label somebody set over it since is seen to be theirs.
        private static bool HasOurName(HTMLElement element)
        {
            var given = element.getAttribute(IComponentExtensions.TOOLTIP_NAME_ATTRIBUTE);

            return given != null && (given == "" || given == element.getAttribute("aria-label"));
        }

        private static void RemoveName(HTMLElement element)
        {
            if (!HasOurName(element)) return;

            element.removeAttribute("aria-label");
            element.removeAttribute(IComponentExtensions.TOOLTIP_NAME_ATTRIBUTE);
        }
    }
}
