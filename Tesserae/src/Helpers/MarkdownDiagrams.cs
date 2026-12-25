using System;
using System.Threading.Tasks;
using Transpose;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// Draws the <c>```mermaid</c> fences of rendered Markdown as diagrams, with
    /// <see href="https://pele.run">Pele</see> (see <see cref="Pele"/> for how it is loaded). The library is
    /// fetched the first time a Markdown source actually contains a diagram.
    /// </summary>
    /// <remarks>
    /// The fence stays on the page as a plain code block until the library is there, and stays for good when the
    /// diagram cannot be drawn (a block still being streamed, a typo), with the reason as its tooltip.
    /// </remarks>
    internal static class MarkdownDiagrams
    {
        /// <summary>The code blocks that are to become diagrams.</summary>
        internal const string Fences = "pre > code.language-mermaid";

        /// <summary>Turns every <c>mermaid</c> code block under <paramref name="root"/> into a diagram.</summary>
        /// <param name="onFailed">Told about each fence that could not be drawn, with a way to draw a corrected source in its place.</param>
        internal static void Render(HTMLElement root, MarkdownSanitization sanitization, MarkdownContentSources sources, Action<MarkdownFenceFailure> onFailed = null)
        {
            foreach (var found in root.querySelectorAll(Fences))
            {
                var code = found.As<HTMLElement>();
                var pre  = code.parentElement;
                var text = code.textContent ?? string.Empty;

                if (Pele.IsLoaded)
                {
                    //Synchronous once loaded, so a source that is re-rendered as it streams in does not flash its code block.
                    Draw(pre, text, sanitization, sources, onFailed);
                }
                else
                {
                    DrawWhenLoaded(pre, text, sanitization, sources, onFailed).FireAndForget();
                }
            }
        }

        /// <summary>Stops the diagrams under <paramref name="root"/> watching their container. Call before it is emptied.</summary>
        internal static void Dispose(HTMLElement root)
        {
            foreach (var found in root.querySelectorAll(".tss-mermaid"))
            {
                Script.Write("if ({0}._pele) { {0}._pele.destroy(); {0}._pele = null; }", found);
            }
        }

        private static async Task DrawWhenLoaded(HTMLElement pre, string text, MarkdownSanitization sanitization, MarkdownContentSources sources, Action<MarkdownFenceFailure> onFailed)
        {
            try
            {
                await Pele.LoadAsync();
            }
            catch
            {
                return; //retried by the next Markdown that has a diagram
            }

            //The Markdown may have been re-rendered while the library was on its way.
            if (pre.parentElement is null) return;

            Draw(pre, text, sanitization, sources, onFailed);
        }

        private static void Draw(HTMLElement pre, string text, MarkdownSanitization sanitization, MarkdownContentSources sources, Action<MarkdownFenceFailure> onFailed)
        {
            var error = TryDraw(pre, text, sanitization, sources);

            if (error is null || onFailed is null) return;

            onFailed(new MarkdownFenceFailure(MarkdownFenceKind.Mermaid, text, error, pre, corrected => RedrawAsync(pre, corrected, sanitization, sources)));
        }

        //Draws a corrected source where the code block is. The code block stays, as it was, when this one does not draw either.
        private static async Task<string> RedrawAsync(HTMLElement pre, string text, MarkdownSanitization sanitization, MarkdownContentSources sources)
        {
            if (!Pele.IsLoaded) await Pele.LoadAsync();

            if (pre.parentElement is null) return "The diagram is no longer on the page.";

            var previousTitle = pre.title;
            var error         = TryDraw(pre, text, sanitization, sources);

            if (error != null) pre.title = previousTitle;

            return error;
        }

        //Replaces the code block with the diagram and answers null, or leaves it marked with the reason and answers that.
        private static string TryDraw(HTMLElement pre, string text, MarkdownSanitization sanitization, MarkdownContentSources sources)
        {
            var parent = pre.parentElement;
            if (parent is null) return null;

            var host = Div(Att("tss-mermaid"));
            parent.insertBefore(host, pre);

            //Links and images in a diagram are as much a call out to a third party as the ones in the prose, so the
            //strict mode takes them out of the diagram too. The SVG goes through DOMPurify on top of Pele's own escaping.
            var allowRemote = sanitization != MarkdownSanitization.NoLinksOrEmbeddedContent;

            //Where its pictures may come from is decided inside the sanitizer Pele is given, which Pele calls on every
            //draw: this one, which can be long after the Markdown was rendered (the library was still loading), and
            //each relayout after it.
            var mounted = Pele.Mount(host, text, Pele.Options(sanitize: true, links: allowRemote, images: allowRemote, zoom: true, sources: sources));
            var error   = Pele.ErrorOf(mounted);

            if (error != null)
            {
                Pele.Destroy(mounted);
                parent.removeChild(host);
                pre.classList.add("tss-mermaid-source");
                pre.title = error;
                return error;
            }

            Script.Write("{0}._pele = {1};", host, mounted);
            parent.removeChild(pre);
            return null;
        }
    }
}
