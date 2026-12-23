using System;
using Transpose;
using static Transpose.Core.dom;
using static Tesserae.UI;
using static TNT.T;

namespace Tesserae
{
    /// <summary>
    /// A component that renders a unified diff using the
    /// <see href="https://github.com/rtfpessoa/diff2html">diff2html</see> library.
    /// The slim UI bundle and its CSS are bundled with Tesserae and always available -
    /// no preload step is required.
    /// </summary>
    [Transpose.Name("tss.cd")]
    public class CodeDiff : ComponentBase<CodeDiff, HTMLElement>
    {
        /// <summary>
        /// Controls how a <see cref="CodeDiff"/> renders the diff.
        /// </summary>
        [Enum(Emit.StringName)]
        [Transpose.Name("tss.CDF")]
        public enum Format
        {
            /// <summary>Renders additions and deletions one after the other, on a single column.</summary>
            [Name("line-by-line")]  LineByLine,
            /// <summary>Renders the original file on the left and the new file on the right.</summary>
            [Name("side-by-side")]  SideBySide
        }

        /// <summary>
        /// Controls how diff2html matches lines between the two sides of a <see cref="CodeDiff"/>.
        /// </summary>
        [Enum(Emit.StringName)]
        [Transpose.Name("tss.CDM")]
        public enum Matching
        {
            /// <summary>No matching is performed between additions and deletions.</summary>
            [Name("none")]  None,
            /// <summary>Lines are matched between the two sides.</summary>
            [Name("lines")] Lines,
            /// <summary>Words are matched between the two sides.</summary>
            [Name("words")] Words
        }

        private string   _diff;
        private Format   _format;
        private bool     _drawFileList;
        private bool     _highlightCode;
        private Matching _matching;
        private double   _timeout;

        /// <summary>
        /// Initializes a new <see cref="CodeDiff"/> for the given unified diff text.
        /// </summary>
        /// <param name="diff">Diff text in unified-diff format (e.g. the output of <c>git diff</c>).</param>
        /// <param name="format">Whether to render line-by-line or side-by-side.</param>
        public CodeDiff(string diff = "", Format format = Format.LineByLine)
        {
            InnerElement = Div(Att("tss-codediff"));
            _diff        = diff ?? string.Empty;
            _format      = format;
            _matching    = Matching.Lines;
            ScheduleRedraw();
        }

        /// <summary>Gets or sets the unified diff text to render.</summary>
        public string DiffText
        {
            get => _diff;
            set { _diff = value ?? string.Empty; ScheduleRedraw(); }
        }

        /// <summary>Gets or sets the output layout (line-by-line or side-by-side).</summary>
        public Format OutputFormat
        {
            get => _format;
            set { _format = value; ScheduleRedraw(); }
        }

        /// <summary>When <c>true</c>, a summary list of files in the diff is rendered above the diff.</summary>
        public bool DrawFileList
        {
            get => _drawFileList;
            set { _drawFileList = value; ScheduleRedraw(); }
        }

        /// <summary>
        /// When <c>true</c>, asks diff2html to call <c>highlightCode()</c> after drawing. This relies on
        /// a globally-available <c>hljs</c> (highlight.js); it is a no-op if highlight.js is not loaded.
        /// </summary>
        public bool HighlightCode
        {
            get => _highlightCode;
            set { _highlightCode = value; ScheduleRedraw(); }
        }

        /// <summary>
        /// Controls how diff2html matches lines between the two sides.
        /// </summary>
        public Matching LineMatching
        {
            get => _matching;
            set { _matching = value; ScheduleRedraw(); }
        }

        /// <summary>
        /// Wraps long lines inside the pane instead of scrolling them sideways: for prose, and for narrow panes.
        /// </summary>
        public CodeDiff Wrap(bool value = true)
        {
            InnerElement.UpdateClassIf(value, "tss-codediff-wrap");
            return this;
        }

        /// <summary>Gets a value indicating whether long lines wrap. See <see cref="Wrap(bool)"/>.</summary>
        public bool IsWrapped => InnerElement.classList.contains("tss-codediff-wrap");

        private void ScheduleRedraw()
        {
            window.clearTimeout(_timeout);
            _timeout = window.setTimeout(_ => Redraw(), 16);
        }

        private void Redraw()
        {
            try
            {
                var ui = Script.Write<object>(
                    "new globalThis.Diff2HtmlUI({0}, {1}, { drawFileList: {2}, fileListToggle: false, matching: {3}, outputFormat: {4} })",
                    InnerElement, _diff, _drawFileList, _matching, _format);

                Script.Write("{0}.draw()", ui);
                MakePanesReachable();

                if (_highlightCode)
                {
                    Script.Write("if (typeof globalThis.hljs !== 'undefined') { {0}.highlightCode() }", ui);
                }
            }
            catch (Exception ex)
            {
                console.error("CodeDiff: failed to render diff", ex);
            }
        }

        // Each pane scrolls sideways on its own, and one without a tab stop scrolls for a pointer only.
        private void MakePanesReachable()
        {
            foreach (var found in InnerElement.querySelectorAll(".d2h-file-wrapper"))
            {
                var file = found.As<HTMLElement>();
                var name = file.querySelector(".d2h-file-name").As<HTMLElement>()?.textContent.Trim();

                foreach (var pane in file.querySelectorAll(".d2h-file-side-diff, .d2h-file-diff"))
                {
                    var el = pane.As<HTMLElement>();
                    el.setAttribute("tabindex", "0");
                    el.setAttribute("role",     "group");
                    el.setAttribute("aria-label", string.IsNullOrEmpty(name) ? "Changes".t() : name);
                }
            }
        }

        /// <summary>Renders the component.</summary>
        public override HTMLElement Render() => InnerElement;
    }
}
