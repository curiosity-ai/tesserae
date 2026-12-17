using System;
using System.Threading.Tasks;
using static Transpose.Core.dom;

namespace Tesserae
{
    /// <summary>What a fenced block that Markdown draws as a picture holds.</summary>
    public enum MarkdownFenceKind
    {
        /// <summary>A <c>```mermaid</c> fence, drawn as a diagram.</summary>
        Mermaid,

        /// <summary>A <c>```flint</c> (or <c>```flint-chart</c>) fence, drawn as a chart.</summary>
        Flint,
    }

    /// <summary>
    /// A <c>```mermaid</c> or <c>```flint</c> fence of a <see cref="MarkdownBlock"/> that could not be drawn, and so is
    /// shown as its code block. Reported by <see cref="MarkdownBlock.OnFenceFailed"/>.
    /// </summary>
    /// <remarks>
    /// A fence that is still being streamed fails too (it is not complete yet): whoever acts on a failure decides
    /// whether the Markdown is final.
    /// </remarks>
    public sealed class MarkdownFenceFailure
    {
        private readonly Func<string, Task<string>> _redraw;

        internal MarkdownFenceFailure(MarkdownFenceKind kind, string source, string error, HTMLElement element, Func<string, Task<string>> redraw)
        {
            Kind    = kind;
            Source  = source ?? string.Empty;
            Error   = error;
            Element = element;
            _redraw = redraw;
        }

        /// <summary>Whether the fence is a diagram or a chart.</summary>
        public MarkdownFenceKind Kind { get; }

        /// <summary>The fence's body as it was written, between the opening and the closing fence.</summary>
        public string Source { get; }

        /// <summary>Why it could not be drawn: the parse error or Flint's reason. The code block's tooltip.</summary>
        public string Error { get; }

        /// <summary>
        /// The element standing in for the fence: its code block for a diagram, the <c>div.tss-flint</c> holding the
        /// code block for a chart. Put anything that belongs to the fence (a status line) after it.
        /// </summary>
        public HTMLElement Element { get; }

        /// <summary>
        /// Draws <paramref name="source"/> in place of the fence. When it draws, it replaces the code block as the
        /// original would have; when it does not, the code block stays as it was.
        /// </summary>
        /// <returns><c>null</c> when it was drawn, otherwise why it was not.</returns>
        public Task<string> RedrawAsync(string source) => _redraw(source ?? string.Empty);
    }
}
