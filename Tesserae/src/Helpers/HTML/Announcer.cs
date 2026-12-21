using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// Reads a short message out to screen reader users without showing anything or moving the focus: "3 results",
    /// "Saved", "Row moved to position 2". A <see cref="Toast"/> announces itself through this.
    /// </summary>
    [Transpose.Name("tss.Announcer")]
    public static class Announcer
    {
        private const int SettleTime = 100;    //A region the browser has just met is not listened to yet
        private const int ReadTime   = 10_000; //After which the message is cleared, so it cannot be browsed to later

        private static HTMLElement _polite;
        private static HTMLElement _assertive;

        /// <summary>
        /// Announces a message.
        /// </summary>
        /// <param name="message">The message, a few words long.</param>
        /// <param name="assertive">Whether it interrupts what is being read, for an error or a warning. Otherwise it waits
        /// for a pause.</param>
        public static void Announce(string message, bool assertive = false)
        {
            if (string.IsNullOrWhiteSpace(message)) return;

            var region = assertive ? Region(ref _assertive, "assertive") : Region(ref _polite, "polite");

            // A line per message rather than one text replaced: two at once are both read, and so is the same one again
            window.setTimeout(_ =>
            {
                var line = Div(Att(text: message));
                region.appendChild(line);
                window.setTimeout(__ => line.remove(), ReadTime);
            }, SettleTime);
        }

        private static HTMLElement Region(ref HTMLElement region, string politeness)
        {
            if (region is null)
            {
                region = Div(Att());
                region.setAttribute("aria-live", politeness);
                region.style.cssText = "position:fixed;width:1px;height:1px;margin:-1px;padding:0;border:0;overflow:hidden;clip-path:inset(50%);white-space:nowrap;";
            }

            if (!region.isConnected) document.body.appendChild(region);

            return region;
        }
    }
}
