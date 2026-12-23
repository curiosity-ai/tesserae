using System.Threading.Tasks;
using System;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    [Transpose.Name("tss.Clipboard")]
    public static class Clipboard
    {
        public static void Copy(string valueToCopy, bool showMessage = true, string customMessage = null)
        {
            if (navigator.clipboard is object)
            {
                navigator.clipboard.writeText(valueToCopy).ToTask().ContinueWith(t =>
                {
                    if (t.IsFaulted)
                    {
                        console.log($"Error copying: {t.Exception}");

                        if (showMessage) Toast().Error("", "Could not copy");
                    }
                    else if (showMessage)
                    {
                        Toast().Success("", customMessage ?? $"📋 Copied\n{valueToCopy}");
                    }
                });
            }
            else
            {
                var ta = TextBox(Att());
                ta.style.opacity  = "0";
                ta.style.position = "absolute";
                document.body.appendChild(ta);

                try
                {
                    var curEl = (HTMLElement)document.activeElement;
                    ta.value = valueToCopy;
                    ta.@select();
                    document.execCommand("copy");

                    if (curEl != null)
                    {
                        curEl.focus();
                    }
                }
                finally
                {
                    document.body.removeChild(ta);
                }

                if (showMessage)
                {
                    Toast().Success("", customMessage ?? $"📋 Copied\n{valueToCopy}");
                }
            }
        }

        /// <summary>
        /// Copies <paramref name="valueToCopy"/> and says whether it worked, without showing anything, for a control that draws
        /// the outcome itself (see <see cref="CopyButton"/>). Must run inside a user gesture (a click handler).
        /// </summary>
        /// <returns>Whether the text reached the clipboard.</returns>
        public static async Task<bool> TryCopyAsync(string valueToCopy)
        {
            if (navigator.clipboard is object)
            {
                try
                {
                    await navigator.clipboard.writeText(valueToCopy).ToTask();
                    return true;
                }
                catch
                {
                    // Refused (no permission, the document has no focus): the older way below may still be allowed.
                }
            }

            var active = document.activeElement.As<HTMLElement>();
            var area   = new HTMLTextAreaElement();
            area.value          = valueToCopy;
            area.style.position = "fixed";
            area.style.opacity  = "0";
            document.body.appendChild(area);

            try
            {
                area.select();
                return document.execCommand("copy");
            }
            catch
            {
                return false;
            }
            finally
            {
                document.body.removeChild(area);
                active?.focus();
            }
        }

        /// <summary>
        /// Copies <paramref name="html"/> as rich content, with <paramref name="plainText"/> beside it for
        /// whatever the paste target can't read HTML into (a terminal, a plain text field). A rich target -
        /// a word processor, a spreadsheet, an email - takes the HTML, so a table pastes as a table.
        /// Must run inside a user gesture (a click handler), as browsers only allow a copy from one.
        /// </summary>
        public static void CopyHtml(string html, string plainText, bool showMessage = true, string customMessage = null)
        {
            if (!CopyHtmlNow(html, plainText))
            {
                Copy(plainText, showMessage, customMessage);
            }
            else if (showMessage)
            {
                Toast().Success("", customMessage ?? "📋 Copied");
            }
        }

        /// <summary><see cref="CopyHtml"/> for a control that shows the outcome itself, as <see cref="TryCopyAsync"/> is for text.</summary>
        internal static Task<bool> TryCopyHtmlAsync(string html, string plainText) => CopyHtmlNow(html, plainText) ? Task.FromResult(true) : TryCopyAsync(plainText);

        private static bool CopyHtmlNow(string html, string plainText)
        {
            //A copy event is the one way to put two flavours on the clipboard that every browser supports and
            //that needs no permission: execCommand raises it synchronously and the handler fills clipboardData.
            //navigator.clipboard.write with a ClipboardItem does the same, but not in every browser still in use.
            var copied = false;

            Action<Event> onCopy = e =>
            {
                var data = e.As<ClipboardEvent>().clipboardData;
                if (data is null) return;
                data.setData("text/html",  html);
                data.setData("text/plain", plainText);
                e.preventDefault();
                copied = true;
            };

            document.addEventListener("copy", onCopy);

            try
            {
                document.execCommand("copy");
            }
            finally
            {
                document.removeEventListener("copy", onCopy);
            }

            return copied;
        }
    }
}