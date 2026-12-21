using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// Says a short result to a screen reader without moving focus: "Copied", "2 filters". One polite live region for the
    /// whole page, kept on the body because a region that is created together with its text, or that sits inside the button
    /// it reports on, is often not read at all.
    /// </summary>
    [Transpose.Name("tss.LiveAnnouncer")]
    internal static class LiveAnnouncer
    {
        private static HTMLElement _region;

        public static void Say(string text)
        {
            if (_region is null)
            {
                _region = Div(Att("tss-live-announcer"));
                _region.setAttribute("role", "status");
                _region.setAttribute("aria-live", "polite");
            }

            if (!_region.IsMounted()) document.body.appendChild(_region);

            // Emptied first: the same words twice in a row would otherwise be no change, and stay unsaid.
            _region.textContent = "";
            window.setTimeout(_ => _region.textContent = text ?? "", 50);
        }
    }
}
