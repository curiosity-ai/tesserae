using System;
using System.Collections.Generic;
using System.Text;
using Transpose;
using static Transpose.Core.dom;
using static Tesserae.UI;
using static TNT.T;

namespace Tesserae
{
    /// <summary>
    /// A component that renders Markdown text as sanitized HTML.
    /// Uses the bundled <c>marked</c> and <c>DOMPurify</c> libraries via <see cref="Markdown"/>.
    /// A <c>```mermaid</c> fence is drawn as a diagram (see <see cref="Markdown"/>), and once <see cref="Flint(bool)"/>
    /// is on, a <c>```flint</c> fence is drawn as a chart.
    /// </summary>
    [Transpose.Name("tss.mdb")]
    public class MarkdownBlock : ComponentBase<MarkdownBlock, HTMLElement>, ICanWrap
    {
        private string                 _text;
        private Action<HTMLElement>    _onAfterRender;
        private MarkdownSanitization   _sanitization;
        private MarkdownContentSources _sources;
        private bool                   _tableCopyButtons = true;
        private bool                   _codeCopyButtons  = true;
        private MarkdownChartOptions   _charts;

        private          Action<MarkdownFenceFailure> _onFenceFailed;
        private readonly List<MarkdownFenceFailure>   _fenceFailures = new List<MarkdownFenceFailure>();
        private          int                          _renderGeneration;

        private MarkdownStream _stream; //only while the source is streaming in
        private bool           _isAnimated;

        /// <summary>
        /// Initializes a new instance of the <see cref="MarkdownBlock"/> class.
        /// </summary>
        /// <param name="text">The Markdown source text to render.</param>
        /// <param name="sanitization">
        /// How strictly to sanitize the rendered HTML. Pass
        /// <see cref="MarkdownSanitization.NoLinksOrEmbeddedContent"/> for Markdown from a source you
        /// don't trust to link or to load a remote URL.
        /// </param>
        /// <param name="sources">
        /// Where the Markdown may load content from, from its first render on. See <see cref="ContentSources"/>.
        /// <c>null</c> is <see cref="MarkdownContentSources.Any"/>.
        /// </param>
        public MarkdownBlock(string text = "", MarkdownSanitization sanitization = MarkdownSanitization.Default, MarkdownContentSources sources = null)
        {
            InnerElement                  = Div(Att("tss-markdown"));
            InnerElement.style.whiteSpace = "break-spaces";
            _sanitization                 = sanitization;
            _sources                      = sources;
            Text                          = text ?? string.Empty;
        }

        /// <summary>
        /// Gets or sets the Markdown source text. Setting this re-renders the sanitized HTML; while the block is
        /// <see cref="Streaming(bool)"/>, only the part of it that changed.
        /// </summary>
        public string Text
        {
            get => _text;
            set
            {
                _text = value ?? string.Empty;

                if (_stream is object)
                {
                    _stream.Update(Tesserae.Markdown.NormalizeLineBreaks(_text), _isAnimated);
                }
                else
                {
                    Render(Tesserae.Markdown.ConvertMarkdownSanitized(_text, _sources, _sanitization));
                }
            }
        }

        private void Render(string html)
        {
            Release(InnerElement);
            var onFenceFailed = StartRender();
            InnerElement.innerHTML = Tesserae.Markdown.WithoutTrailingLineBreak(html);
            Decorate(InnerElement, drawFences: true, onFenceFailed);
        }

        private Action<MarkdownFenceFailure> StartRender()
        {
            _fenceFailures.Clear();
            return FenceFailedHandlerFor(++_renderGeneration);
        }

        private void Decorate(HTMLElement root, bool drawFences, Action<MarkdownFenceFailure> onFenceFailed)
        {
            if (_tableCopyButtons) AddTableCopyButtons(root);
            if (_codeCopyButtons)  AddCodeCopyButtons(root);

            if (drawFences)
            {
                MarkdownDiagrams.Render(root, _sanitization, _sources, onFenceFailed);
                MarkdownCharts.Render(root, _sanitization, _sources, _charts, onFenceFailed);
            }

            _onAfterRender?.Invoke(root);
        }

        private static void Release(HTMLElement root)
        {
            DestroyTableActionTooltips(root);
            MarkdownDiagrams.Dispose(root);
            MarkdownCharts.Dispose(root);
        }

        /// <summary>Gets whether the source is still being written. See <see cref="Streaming(bool)"/>.</summary>
        public bool IsStreaming => _stream is object;

        /// <summary>
        /// Says that the source is still being written, by a model for one: call it before the first chunk, give the
        /// block the text so far as it grows (<see cref="Text"/>) or each new piece of it (<see cref="Append"/>), and
        /// call <c>Streaming(false)</c> when it is complete.
        /// <para>
        /// While it is on, a chunk costs the paragraph, list, table or code block it lands in rather than the whole
        /// text: every top-level block above that one stays on the page untouched, with its selection, its scroll
        /// position and its drawn charts and diagrams. The unfinished end is completed rather than shown as raw syntax
        /// (<c>**bo</c> is bold, half a link is its text, half a table row waits), and a <c>```mermaid</c> or
        /// <c>```flint</c> fence is a code block until it is whole, then drawn once.
        /// </para>
        /// <para>
        /// Turning it off renders the end as it was written, and leaves the same content on the page as a block that
        /// was given the whole text at once.
        /// </para>
        /// </summary>
        /// <remarks>
        /// While it is on, <see cref="OnAfterRender"/> is called with an element that holds only the blocks that were
        /// just rendered, before they reach the page.
        /// </remarks>
        public MarkdownBlock Streaming(bool streaming = true)
        {
            if (streaming == IsStreaming) return this;

            if (streaming)
            {
                StartStream();
                Text = _text;
                return this;
            }

            var html   = Tesserae.Markdown.ConvertMarkdownSanitized(_text, _sources, _sanitization);
            var isSame = _stream.Finish(Tesserae.Markdown.NormalizeLineBreaks(_text), html, _isAnimated);

            _stream = null;

            if (!isSame) Render(html);

            return this;
        }

        private void StartStream()
        {
            Release(InnerElement);

            var onFenceFailed = StartRender();

            _stream = new MarkdownStream(
                InnerElement,
                tokens => Tesserae.Markdown.ConvertTokensSanitized(tokens, _sources, _sanitization),
                (root, isOpenFence) => Decorate(root, drawFences: !isOpenFence, onFenceFailed),
                Release);
        }

        //An option changed, so what is drawn was drawn with another.
        private MarkdownBlock RenderAgain()
        {
            if (_stream is object) StartStream();

            Text = _text;
            return this;
        }

        /// <summary>Adds <paramref name="chunk"/> to the end of the source. Meant for a <see cref="Streaming(bool)"/> block; any other renders the whole text again.</summary>
        public MarkdownBlock Append(string chunk)
        {
            if (!string.IsNullOrEmpty(chunk)) Text = _text + chunk;
            return this;
        }

        /// <summary>Fades in what a <see cref="Streaming(bool)"/> block adds. Off by default.</summary>
        public MarkdownBlock Animated(bool animated = true)
        {
            _isAnimated = animated;
            return this;
        }

        /// <summary>Replaces the Markdown source and renders it again.</summary>
        public MarkdownBlock SetText(string text)
        {
            Text = text;
            return this;
        }

        /// <summary>
        /// Sets how strictly the rendered HTML is sanitized and re-renders the current source with it.
        /// </summary>
        public MarkdownBlock Sanitization(MarkdownSanitization sanitization)
        {
            _sanitization = sanitization;
            return RenderAgain();
        }

        /// <summary>
        /// Sets where the Markdown may load content from and re-renders the current source with it: the images and
        /// other URLs of the prose that the browser fetches without a click, the pictures of a <c>```mermaid</c>
        /// diagram, and the data and map outlines of a <c>```flint</c> chart (one that would load from somewhere
        /// else stays a code block, with the reason as its tooltip). Links stay clickable. Every later render -
        /// <see cref="Text"/>, <see cref="Sanitization"/>, <see cref="Flint(bool)"/> - keeps the policy.
        /// </summary>
        /// <remarks>
        /// The block renders in its constructor, so for Markdown that must never load from elsewhere pass the policy
        /// there (<see cref="MarkdownBlock(string, MarkdownSanitization, MarkdownContentSources)"/>) or set it before
        /// the text.
        /// </remarks>
        /// <param name="sources">The policy. <c>null</c> is <see cref="MarkdownContentSources.Any"/>.</param>
        public MarkdownBlock ContentSources(MarkdownContentSources sources)
        {
            _sources = sources;
            return RenderAgain();
        }

        /// <summary>
        /// Sets whether every table in the rendered Markdown gets a "Copy Table" button (copies it as HTML, so
        /// it pastes as a table into a document, a spreadsheet or an email) and a "Copy as CSV" button beside
        /// it. On by default; re-renders the current source.
        /// </summary>
        public MarkdownBlock TableCopyButtons(bool show = true)
        {
            _tableCopyButtons = show;
            return RenderAgain();
        }

        /// <summary>
        /// Sets whether every code block in the rendered Markdown gets a button that copies its source, shown over
        /// its corner while it is hovered or focused. On by default; re-renders the current source. A block drawn as
        /// a diagram or a chart gets none.
        /// </summary>
        public MarkdownBlock CodeCopyButtons(bool show = true)
        {
            _codeCopyButtons = show;
            return RenderAgain();
        }

        /// <summary>
        /// Sets whether a <c>```flint</c> fence (or <c>```flint-chart</c>) is drawn as a chart, with
        /// <see href="https://github.com/microsoft/flint-chart">Flint</see>, in <see cref="FlintThemes.Tesserae"/>. Off by
        /// default; re-renders the current source. The fence body is a Flint chart spec in JSON (<c>data</c>,
        /// <c>semantic_types</c>, <c>chart_spec</c>, optionally <c>theme_spec</c> and <c>interaction_spec</c>).
        /// </summary>
        /// <remarks>
        /// Flint and the Vega-Lite renderer it draws with are fetched the first time a chart appears; until then, and
        /// for good when a chart cannot be drawn, the fence is shown as its code block.
        /// </remarks>
        public MarkdownBlock Flint(bool enabled = true)
            => SetCharts(enabled ? new MarkdownChartOptions(null, overrideFenceTheme: false) : null);

        /// <summary>
        /// Draws <c>```flint</c> fences as charts (see <see cref="Flint(bool)"/>) in <paramref name="theme"/> - one of
        /// <see cref="FlintThemes"/>, or your own <see cref="IFlintTheme"/>. Re-renders the current source.
        /// </summary>
        /// <param name="theme">The theme for a chart whose fence names none. <c>null</c> is <see cref="FlintThemes.Tesserae"/>.</param>
        /// <param name="overrideFenceTheme">
        /// Whether <paramref name="theme"/> also replaces a <c>theme_spec</c> the fence states, so every chart in the
        /// Markdown looks alike whatever its author (or a model) asked for.
        /// </param>
        public MarkdownBlock Flint(IFlintTheme theme, bool overrideFenceTheme = false)
            => SetCharts(new MarkdownChartOptions(theme, overrideFenceTheme));

        private MarkdownBlock SetCharts(MarkdownChartOptions charts)
        {
            _charts = charts;
            return RenderAgain();
        }

        /// <summary>Gets the rendered sanitized HTML (derived from <see cref="Text"/>).</summary>
        public string HTML => InnerElement.innerHTML;

        /// <summary>Gets or sets whether the rendered Markdown can wrap.</summary>
        public bool CanWrap
        {
            get => !InnerElement.classList.contains("tss-text-nowrap");
            set => InnerElement.UpdateClassIfNot(value, "tss-text-nowrap");
        }

        /// <summary>
        /// Registers a callback invoked every time the Markdown source is re-parsed into the
        /// inner HTML element. The callback receives the inner element so that callers can
        /// post-process the rendered tree (e.g. wrap <c>&lt;code&gt;</c> blocks with custom
        /// controls, rewrite links, attach copy buttons, ...).
        ///
        /// The callback is fired immediately with the current rendered content so the first
        /// pass does not require the caller to also trigger an explicit render. Re-registering
        /// replaces any previously-attached callback.
        /// </summary>
        public MarkdownBlock OnAfterRender(Action<HTMLElement> callback)
        {
            _onAfterRender = callback;
            callback?.Invoke(InnerElement);
            return this;
        }

        /// <summary>
        /// Registers a callback told about every <c>```mermaid</c> or <c>```flint</c> fence that could not be drawn and
        /// is shown as its code block instead: its source, the reason, and a way to draw a corrected source in its
        /// place (<see cref="MarkdownFenceFailure.RedrawAsync"/>).
        ///
        /// A failure can be reported while the block is being rendered or later (the libraries load on demand, and a
        /// chart is drawn once it is on the page), so the callback is also fired straight away for the fences of the
        /// current render that have already failed. A failure of a render that <see cref="Text"/> has since replaced is
        /// never reported. Re-registering replaces any previously-attached callback.
        /// </summary>
        /// <remarks>
        /// A fence still being streamed fails as well, being incomplete, unless the block is <see cref="Streaming(bool)"/>;
        /// act on a failure only once the Markdown is final.
        /// </remarks>
        public MarkdownBlock OnFenceFailed(Action<MarkdownFenceFailure> callback)
        {
            _onFenceFailed = callback;

            if (callback is object)
            {
                foreach (var failure in _fenceFailures.ToArray()) callback(failure);
            }

            return this;
        }

        private Action<MarkdownFenceFailure> FenceFailedHandlerFor(int generation) => failure =>
        {
            if (generation != _renderGeneration) return;

            _fenceFailures.Add(failure);
            _onFenceFailed?.Invoke(failure);
        };

        //The buttons are added after DOMPurify has run, so the sanitization profile - which forbids buttons
        //under NoLinksOrEmbeddedContent - only ever sees the Markdown's own HTML, never these.
        private static void AddTableCopyButtons(HTMLElement root)
        {
            foreach (var found in root.querySelectorAll("table"))
            {
                var table   = found.As<HTMLElement>();
                var wrapper = Div(Att("tss-markdown-table"));
                table.parentElement.insertBefore(wrapper, table);
                wrapper.appendChild(table);

                var copyTable = Button().Compact().SetIcon(UIcons.Copy).Tooltip("Copy Table".t())
                   .OnClick((b, _) => CopyFeedback.AnswerAsync(b.Render(), Clipboard.TryCopyHtmlAsync(TableToHtml(table), TableToDelimited(table, '\t'))).FireAndForget());

                var copyCsv = Button().Compact().SetIcon(UIcons.FileCsv).Tooltip("Copy as CSV".t())
                   .OnClick((b, _) => CopyFeedback.CopyAsync(b.Render(), TableToDelimited(table, ',')).FireAndForget());

                wrapper.appendChild(Div(Att("tss-markdown-table-actions"), copyTable.Render(), copyCsv.Render()));
            }
        }

        private void AddCodeCopyButtons(HTMLElement root)
        {
            foreach (var found in root.querySelectorAll("pre > code"))
            {
                var code = found.As<HTMLElement>();

                //These are about to be replaced by what they describe
                if (code.classList.contains("language-mermaid")) continue;
                if (_charts is object && (code.classList.contains("language-flint") || code.classList.contains("language-flint-chart"))) continue;

                var pre     = code.parentElement;
                var wrapper = Div(Att("tss-markdown-code"));
                pre.parentElement.insertBefore(wrapper, pre);
                wrapper.appendChild(pre);

                var copy = Button().Compact().SetIcon(UIcons.Copy).Tooltip("Copy code".t())
                   .OnClick((b, _) => CopyFeedback.CopyAsync(b.Render(), code.textContent).FireAndForget());

                wrapper.appendChild(Div(Att("tss-markdown-code-actions"), copy.Render()));
            }
        }

        //A tooltip that is showing lives on document.body, so it would outlive the button innerHTML is about to drop.
        private static void DestroyTableActionTooltips(HTMLElement root)
        {
            foreach (var button in root.querySelectorAll(".tss-markdown-table-actions .tss-btn, .tss-markdown-code-actions .tss-btn"))
            {
                Script.Write("if ({0}._tippy) {0}._tippy.destroy();", button);
            }
        }

        //A bare copy of the table with its borders inline: the stylesheet that draws them here does not travel
        //to wherever the HTML is pasted, and a word processor would otherwise paste a table with no grid at all.
        private static string TableToHtml(HTMLElement table)
        {
            var copy = table.cloneNode(true).As<HTMLElement>();
            copy.removeAttribute("class");
            copy.setAttribute("border", "1");
            copy.style.borderCollapse = "collapse";

            foreach (var cell in copy.querySelectorAll("th, td"))
            {
                var c = cell.As<HTMLElement>();
                c.style.border  = "1px solid #999";
                c.style.padding = "4px 8px";
            }

            return copy.outerHTML;
        }

        //CSV (RFC 4180) for ',' and tab-separated text for '\t' - the plain-text flavour a spreadsheet reads into
        //cells when it is pasted somewhere that ignores the HTML. A tab or a line break inside a cell would split
        //it in TSV, which has no quoting, so there they become spaces.
        private static string TableToDelimited(HTMLElement table, char separator)
        {
            var sb = new StringBuilder();

            foreach (var row in table.querySelectorAll("tr"))
            {
                var first = true;

                foreach (var cell in row.As<HTMLElement>().querySelectorAll(":scope > th, :scope > td"))
                {
                    if (!first) sb.Append(separator);
                    first = false;

                    string content = cell.textContent ?? string.Empty;
                    string text    = content.Trim();

                    if (separator == '\t')
                    {
                        sb.Append(text.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' '));
                    }
                    else if (text.IndexOfAny(new[] { separator, '"', '\r', '\n' }) >= 0)
                    {
                        sb.Append('"').Append(text.Replace("\"", "\"\"")).Append('"');
                    }
                    else
                    {
                        sb.Append(text);
                    }
                }

                sb.Append("\r\n");
            }

            return sb.ToString();
        }

        /// <summary>
        /// Renders the component.
        /// </summary>
        public override HTMLElement Render() => InnerElement;
    }
}
