using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Transpose;
using static Transpose.Core.dom;
using static Tesserae.UI;
using DomText = Transpose.Core.dom.Text;

namespace Tesserae
{
    /// <summary>
    /// Shows the Markdown a model generates (streamed in with <see cref="SetText"/>) and, once a judge has read it,
    /// the claims it found: each marked in the text, with a chip that names its sources and says whether they back it.
    /// <para>
    /// The component calls no model. The host streams the text and calls <see cref="Complete"/>, which runs the
    /// <see cref="Judge"/> the host gave: it gets <see cref="NumberedSentences"/> and returns <see cref="Annotation"/>s
    /// (<see cref="AnnotationJudge"/> has the prompt, the schema and the parser). Or the host sets the annotations itself.
    /// </para>
    /// <para>
    /// A claim opens a popover on hover, focus or tap. Claims can overlap. A claim stays in one block and never reaches
    /// into a code block, a diagram or a chart.
    /// </para>
    /// </summary>
    [Transpose.Name("tss.AnnotatedMarkdown")]
    public sealed class AnnotatedMarkdown : ComponentBase<AnnotatedMarkdown, HTMLElement>
    {
        private const string BLOCK_SELECTOR   = "p, li, h1, h2, h3, h4, h5, h6, td, th, dt, dd, blockquote, figcaption, caption";
        private const string SKIP_SELECTOR    = "pre, script, style, svg, .tss-markdown-table-actions, .tss-anm-chip, .tss-flint, .tss-mermaid";
        private const string TARGET_SELECTOR  = ".tss-anm-range, .tss-anm-chip";
        private const string INDEX_ATTRIBUTE  = "data-tss-anm";
        private const string DEFAULT_STATUS   = "Checking sources";

        private readonly MarkdownBlock  _markdown;
        private readonly HTMLElement    _status;
        private readonly Spinner        _spinner;

        private string                  _text = "";
        private MarkdownSanitization    _sanitization;
        private MarkdownContentSources  _sources;

        private readonly List<Annotation>       _annotations   = new List<Annotation>();
        private readonly List<AnnotationSource> _presetSources = new List<AnnotationSource>();
        private readonly List<AnnotationSource> _numbered      = new List<AnnotationSource>();
        private readonly List<Annotation>       _unmatched     = new List<Annotation>();

        // Rebuilt on every render of the Markdown.
        private string                 _plainText = "";
        private readonly List<Segment> _segments  = new List<Segment>();
        private readonly List<int[]>   _blocks    = new List<int[]>();   // [start, end) of each block in _plainText
        private readonly List<int[]>   _sentences = new List<int[]>();   // [start, end) of each sentence in _plainText

        private Func<string, Task<IEnumerable<Annotation>>> _judge;
        private Func<Annotation[], IComponent>              _popoverContent;
        private Action<Annotation[], MouseEvent>            _onAnnotationClick;
        private Action<AnnotationSource, MouseEvent>        _onSourceClick;
        private Action<Annotation[]>                        _onUnmatched;
        private int                                         _generation;

        private sealed class Segment
        {
            public Node Node;
            public int  Start;
            public int  End;
            public int  Block;
        }

        /// <summary>Creates the component.</summary>
        /// <param name="markdown">The text so far. Stream the rest in with <see cref="SetText"/>.</param>
        /// <param name="sanitization">How strictly the rendered HTML is sanitized. <see cref="MarkdownSanitization.NoLinksOrEmbeddedContent"/> also makes source titles plain text.</param>
        /// <param name="sources">Where the Markdown may load content from. Source links are shown only for URLs it allows.</param>
        public AnnotatedMarkdown(string markdown = "", MarkdownSanitization sanitization = MarkdownSanitization.Default, MarkdownContentSources sources = null)
        {
            _sanitization = sanitization;
            _sources      = sources;
            _markdown     = new MarkdownBlock("", sanitization, sources);
            _spinner      = new Spinner(DEFAULT_STATUS).XSmall();
            _status       = Div(Att("tss-anm-status", role: "status"), _spinner.Render());
            _status.style.display = "none";

            InnerElement = Div(Att("tss-anm"), _markdown.Render(), _status);

            InnerElement.addEventListener("mouseover", (Action<Event>)(e => OnPointerOver(e, focus: false)));
            InnerElement.addEventListener("focusin",   (Action<Event>)(e => OnPointerOver(e, focus: true)));
            InnerElement.addEventListener("click",     (Action<Event>)OnClick);

            ArmMountObserver();

            SetText(markdown);
        }

        /// <summary>The Markdown shown.</summary>
        public string Text => _text;

        /// <summary>The text as the reader sees it: the blocks joined by a line break, code blocks, diagrams and charts left out.</summary>
        public string PlainText => _plainText;

        /// <summary>The sentences of <see cref="PlainText"/>, in order. <see cref="Annotation.Sentence"/> numbers them from 1.</summary>
        public IReadOnlyList<string> Sentences => _sentences.Select(s => _plainText.Substring(s[0], s[1] - s[0])).ToList();

        /// <summary>The sentences as one line each, <c>[1] First sentence.</c>: what a judge reads (see <see cref="AnnotationJudge"/>).</summary>
        public string NumberedSentences()
        {
            var sb = new StringBuilder();
            for (int i = 0; i < _sentences.Count; i++)
            {
                sb.Append('[').Append(i + 1).Append("] ").Append(_plainText.Substring(_sentences[i][0], _sentences[i][1] - _sentences[i][0]).Replace('\n', ' ')).Append('\n');
            }
            return sb.ToString();
        }

        /// <summary>The annotations given so far, placed or not.</summary>
        public IReadOnlyList<Annotation> Annotations => _annotations;

        /// <summary>The annotations of the last render that could not be placed.</summary>
        public IReadOnlyList<Annotation> Unmatched => _unmatched;

        /// <summary>The sources, in the order of their chip numbers (from 1).</summary>
        public IReadOnlyList<AnnotationSource> Sources => _numbered;

        /// <summary>Whether the status line of the judge shows.</summary>
        public bool IsAnnotating => _status.style.display != "none";

        /// <summary>
        /// Sets the text: call it with the whole text so far as it streams in. The annotations stay and are placed
        /// again. A judge still running is forgotten.
        /// </summary>
        public AnnotatedMarkdown SetText(string markdown)
        {
            _generation++;
            _text = markdown ?? "";
            Annotating(false);
            Redraw();
            return this;
        }

        /// <summary>Sets how strictly the rendered HTML is sanitized, and renders again.</summary>
        public AnnotatedMarkdown Sanitization(MarkdownSanitization sanitization)
        {
            _sanitization = sanitization;
            _markdown.Sanitization(sanitization);
            Redraw();
            return this;
        }

        /// <summary>Sets where the Markdown may load content from, and renders again. Source links follow it too.</summary>
        public AnnotatedMarkdown ContentSources(MarkdownContentSources sources)
        {
            _sources = sources;
            _markdown.ContentSources(sources);
            Redraw();
            return this;
        }

        /// <summary>Draws <c>```flint</c> fences as charts (see <see cref="MarkdownBlock.Flint(bool)"/>).</summary>
        public AnnotatedMarkdown Flint(bool enabled = true)
        {
            _markdown.Flint(enabled);
            Redraw();
            return this;
        }

        /// <summary>The text is complete: runs the <see cref="Judge"/>, showing the status line while it runs. Does nothing without one.</summary>
        public AnnotatedMarkdown Complete()
        {
            CompleteAsync().FireAndForget();
            return this;
        }

        /// <summary>As <see cref="Complete"/>, for a host that waits for the judge to end.</summary>
        public async Task CompleteAsync()
        {
            if (_judge is null) return;

            int generation = ++_generation;
            Annotating(true);

            try
            {
                var found = await _judge(NumberedSentences());
                if (generation != _generation) return;
                if (found is object) SetAnnotations(found);
            }
            catch (Exception e)
            {
                console.error("AnnotatedMarkdown: the judge failed", e);
            }
            finally
            {
                if (generation == _generation) Annotating(false);
            }
        }

        /// <summary>
        /// The judge <see cref="Complete"/> runs: gets <see cref="NumberedSentences"/>, returns the claims it found, which
        /// replace the annotations. <see cref="AnnotationJudge"/> has a prompt, a schema and a parser for one.
        /// </summary>
        public AnnotatedMarkdown Judge(Func<string, Task<IEnumerable<Annotation>>> judge)
        {
            _judge = judge;
            return this;
        }

        /// <summary>Shows or hides the status line of the judge, for a host that runs it itself.</summary>
        public AnnotatedMarkdown Annotating(bool annotating = true)
        {
            _status.style.display = annotating ? "" : "none";
            InnerElement.UpdateClassIf(annotating, "tss-anm-annotating");
            return this;
        }

        /// <summary>The words of the status line. Default: "Checking sources".</summary>
        public AnnotatedMarkdown StatusText(string text)
        {
            _spinner.Text = string.IsNullOrWhiteSpace(text) ? DEFAULT_STATUS : text;
            return this;
        }

        /// <summary>Replaces every annotation.</summary>
        public AnnotatedMarkdown SetAnnotations(IEnumerable<Annotation> annotations)
        {
            _annotations.Clear();
            if (annotations is object) _annotations.AddRange(annotations.Where(a => a is object));
            Redraw();
            return this;
        }

        /// <summary>Adds annotations, for a judge that streams them.</summary>
        public AnnotatedMarkdown AddAnnotations(params Annotation[] annotations)
        {
            if (annotations is object)
            {
                _annotations.AddRange(annotations.Where(a => a is object));
                Redraw();
            }
            return this;
        }

        /// <summary>Removes every annotation.</summary>
        public AnnotatedMarkdown ClearAnnotations() => SetAnnotations(null);

        /// <summary>
        /// Fixes the chip numbers: these sources are numbered 1, 2, 3… in this order, and any other source a
        /// claim names follows in the order it first appears in the text. Without it every source is numbered by
        /// first appearance.
        /// </summary>
        public AnnotatedMarkdown SetSources(IEnumerable<AnnotationSource> sources)
        {
            _presetSources.Clear();
            if (sources is object) _presetSources.AddRange(sources.Where(s => s is object));
            Redraw();
            return this;
        }

        /// <summary>Replaces the popover's content. Gets every annotation at the hovered place; return <c>null</c> for no popover.</summary>
        public AnnotatedMarkdown PopoverContent(Func<Annotation[], IComponent> content)
        {
            _popoverContent = content;
            DestroyPopovers();
            return this;
        }

        /// <summary>Called when a claim or a chip is clicked, with every annotation at that place.</summary>
        public AnnotatedMarkdown OnAnnotationClick(Action<Annotation[], MouseEvent> onClick)
        {
            _onAnnotationClick = onClick;
            return this;
        }

        /// <summary>Called when a source title in the default popover is clicked. A link still opens unless the handler calls <c>preventDefault</c>.</summary>
        public AnnotatedMarkdown OnSourceClick(Action<AnnotationSource, MouseEvent> onClick)
        {
            _onSourceClick = onClick;
            return this;
        }

        /// <summary>Called after a render that could not place some annotations (a sentence number out of range, a quote not in the text), with those annotations.</summary>
        public AnnotatedMarkdown OnUnmatched(Action<Annotation[]> onUnmatched)
        {
            _onUnmatched = onUnmatched;
            return this;
        }

        /// <inheritdoc />
        public override HTMLElement Render() => InnerElement;

        // ───────────────────────────── Rendering ─────────────────────────────

        private HTMLElement Root => _markdown.Render();

        private void Redraw()
        {
            DestroyPopovers();

            // Annotations change the DOM in place, so placing them again starts from a fresh render.
            _markdown.Text = _text;

            IndexText();
            PlaceAnnotations();
            CentreChipNumbers();
        }

        // DomObserver's mount and removal callbacks fire once each, so removal re-arms the mount one: a component taken
        // out of the page and put back listens again.
        private void ArmMountObserver() => DomObserver.WhenMounted(InnerElement, OnMounted);

        private void OnMounted()
        {
            Theme.OnThemeChanged += CentreChipNumbers;
            Script.Write("document.fonts && document.fonts.addEventListener('loadingdone', {0});", (Action)OnFontsLoaded);
            DomObserver.WhenRemoved(InnerElement, OnRemoved);
            CentreChipNumbers();
        }

        private void OnRemoved()
        {
            Theme.OnThemeChanged -= CentreChipNumbers;
            Script.Write("document.fonts && document.fonts.removeEventListener('loadingdone', {0});", (Action)OnFontsLoaded);
            DestroyPopovers();
            ArmMountObserver();
        }

        private void OnFontsLoaded()
        {
            ChipShifts.Clear();   // measured against a fallback font while the web font was loading
            CentreChipNumbers();
        }

        private void IndexText()
        {
            _plainText = "";
            _segments.Clear();
            _blocks.Clear();
            _sentences.Clear();

            var sb         = new StringBuilder();
            Node lastBlock = null;
            int blockIndex = -1;

            foreach (var node in TextNodes(Root))
            {
                var parent = ((Node)node.parentNode).As<HTMLElement>();
                var data   = node.textContent ?? "";

                if (data.Length == 0 || parent.closest(SKIP_SELECTOR) is object) continue;

                var blockElement = parent.closest(BLOCK_SELECTOR);
                if (blockElement is null && data.Trim().Length == 0) continue;   // whitespace between blocks
                var block = (Node)blockElement ?? (Node)parent;

                if (block != lastBlock)
                {
                    if (blockIndex >= 0)
                    {
                        _blocks[blockIndex][1] = sb.Length;
                        sb.Append('\n');
                    }
                    blockIndex++;
                    _blocks.Add(new[] { sb.Length, sb.Length });
                    lastBlock = block;
                }

                _segments.Add(new Segment { Node = node, Start = sb.Length, End = sb.Length + data.Length, Block = blockIndex });
                sb.Append(data);
            }

            if (blockIndex >= 0) _blocks[blockIndex][1] = sb.Length;
            _plainText = sb.ToString();

            foreach (var block in _blocks)
            {
                foreach (var s in AnnotatedMarkdownText.SplitSentences(_plainText.Substring(block[0], block[1] - block[0])))
                {
                    _sentences.Add(new[] { block[0] + s.Item1, block[0] + s.Item2 });
                }
            }
        }

        private static IEnumerable<Node> TextNodes(Node root)
        {
            var result = new List<Node>();
            CollectTextNodes(root, result);
            return result;
        }

        private static void CollectTextNodes(Node node, List<Node> result)
        {
            var children = node.childNodes;
            for (int i = 0; i < (int)children.length; i++)
            {
                var child = (Node)children[(uint)i];
                if (child.nodeType == 3) result.Add(child);
                else if (child.nodeType == 1) CollectTextNodes(child, result);
            }
        }

        private sealed class Placed
        {
            public Annotation Annotation;
            public int        Index;
            public int        Start;
            public int        End;
        }

        private void PlaceAnnotations()
        {
            _unmatched.Clear();
            var placed = new List<Placed>();

            for (int i = 0; i < _annotations.Count; i++)
            {
                var a = _annotations[i];
                if (TryResolve(a, out var start, out var end)) placed.Add(new Placed { Annotation = a, Index = i, Start = start, End = end });
                else _unmatched.Add(a);
            }

            NumberSources(placed);

            if (placed.Count > 0) Draw(placed);

            InnerElement.UpdateClassIf(placed.Count > 0, "tss-anm-has-annotations");

            if (_unmatched.Count > 0) _onUnmatched?.Invoke(_unmatched.ToArray());
        }

        private void NumberSources(List<Placed> placed)
        {
            _numbered.Clear();
            var keys = new HashSet<string>();
            foreach (var s in _presetSources)
            {
                if (keys.Add(s.Key)) _numbered.Add(s);
            }
            foreach (var p in placed.OrderBy(p => p.Start).ThenBy(p => p.Index))
            {
                foreach (var s in p.Annotation.Sources)
                {
                    if (s is object && keys.Add(s.Key)) _numbered.Add(s);
                }
            }
        }

        private int NumberOf(AnnotationSource source)
        {
            for (int i = 0; i < _numbered.Count; i++) if (_numbered[i].Key == source.Key) return i + 1;
            return 0;
        }

        // The quote in its sentence; else the quote anywhere (a judge that numbered the sentence wrong); else the
        // whole sentence (a judge that paraphrased). Without a sentence, the quote anywhere or nothing.
        private bool TryResolve(Annotation a, out int start, out int end)
        {
            start = end = 0;
            bool hasSentence = a.Sentence >= 1 && a.Sentence <= _sentences.Count;
            if (a.Sentence != 0 && !hasSentence) return false;

            if (!string.IsNullOrWhiteSpace(a.Quote))
            {
                if (hasSentence && FindQuote(a.Quote, _sentences[a.Sentence - 1][0], _sentences[a.Sentence - 1][1], out start, out end)) return ClipToBlock(ref start, ref end);
                if (FindQuote(a.Quote, 0, _plainText.Length, out start, out end)) return ClipToBlock(ref start, ref end);
            }

            if (!hasSentence) return false;
            start = _sentences[a.Sentence - 1][0];
            end   = _sentences[a.Sentence - 1][1];
            return ClipToBlock(ref start, ref end);
        }

        // A range stays in one block, without the whitespace at its edges. When it runs over a block boundary (a quote
        // of a heading and the paragraph under it), it keeps the block that holds most of it.
        private bool ClipToBlock(ref int start, ref int end)
        {
            start = Math.Max(0, Math.Min(_plainText.Length, start));
            end   = Math.Max(0, Math.Min(_plainText.Length, end));
            if (end <= start) return false;

            int[] best = null;
            int bestOverlap = 0;
            foreach (var block in _blocks)
            {
                var overlap = Math.Min(end, block[1]) - Math.Max(start, block[0]);
                if (overlap > bestOverlap) { best = block; bestOverlap = overlap; }
            }
            if (best is object)
            {
                start = Math.Max(start, best[0]);
                end   = Math.Min(end, best[1]);
            }

            while (start < end && char.IsWhiteSpace(_plainText[start])) start++;
            while (end > start && char.IsWhiteSpace(_plainText[end - 1])) end--;

            return end > start;
        }

        // The first place the quote occurs in [from, to) of the plain text. Strict first (punctuation kept), then letters
        // and digits only: a judge quoting from Markdown source brings back asterisks, one quoting from memory drops a comma.
        private bool FindQuote(string quote, int from, int to, out int start, out int end)
        {
            start = end = 0;
            var text = _plainText.Substring(from, to - from);

            foreach (var lettersOnly in new[] { false, true })
            {
                var haystack = AnnotatedMarkdownText.Fold(text, lettersOnly, out var map);
                var needle   = AnnotatedMarkdownText.Fold(quote, lettersOnly, out _);
                if (needle.Length == 0) continue;

                int at = haystack.IndexOf(needle, StringComparison.Ordinal);
                if (at < 0) continue;

                start = from + map[at];
                end   = from + map[at + needle.Length - 1] + 1;
                return true;
            }

            return false;
        }

        private sealed class Piece
        {
            public Node        Node;
            public int         Start;
            public int         End;
            public int         Block;
            public HTMLElement Wrapper;
        }

        private void Draw(List<Placed> placed)
        {
            // 1. Cut the text nodes at every place a range starts or ends, or a chip goes.
            var cuts = new HashSet<int>();
            foreach (var p in placed) { cuts.Add(p.Start); cuts.Add(p.End); }

            var pieces = new List<Piece>();
            foreach (var seg in _segments)
            {
                var inside = cuts.Where(c => c > seg.Start && c < seg.End).OrderBy(c => c).ToList();
                var node   = seg.Node;
                int from   = seg.Start;
                foreach (var cut in inside)
                {
                    var rest = node.As<DomText>().splitText((uint)(cut - from));
                    pieces.Add(new Piece { Node = node, Start = from, End = cut, Block = seg.Block });
                    node = rest;
                    from = cut;
                }
                pieces.Add(new Piece { Node = node, Start = from, End = seg.End, Block = seg.Block });
            }

            // 2. Wrap each piece some range covers, with every annotation that covers it. A plain citation draws a
            //    dotted line, a verdict an underline; the tone is the first covering annotation's that has one.
            foreach (var piece in pieces)
            {
                var covering = placed.Where(p => p.Start <= piece.Start && p.End >= piece.End).ToList();
                if (covering.Count == 0) continue;

                var span = Span(Att("tss-anm-range"));
                foreach (var verdict in covering.Select(c => c.Annotation.Verdict).Distinct())
                {
                    if (verdict == AnnotationVerdict.None) span.classList.add("tss-anm-citation");
                    else { span.classList.add("tss-anm-verdict"); span.classList.add("tss-anm-" + VerdictClass(verdict)); }
                }
                var tone = covering.Select(c => c.Annotation.EffectiveTone).FirstOrDefault(t => t.HasValue);
                if (tone.HasValue) span.classList.add("tss-anm-tone-" + tone.Value.ToString().ToLower());
                if (covering.Count > 1) span.classList.add("tss-anm-overlap");

                span.setAttribute(INDEX_ATTRIBUTE, string.Join(" ", covering.Select(c => c.Index)));

                piece.Node.parentNode.insertBefore(span, piece.Node);
                span.appendChild(piece.Node);
                piece.Wrapper = span;
            }

            // 3. Chips, after the piece that ends where they go, in the order the annotations were given.
            foreach (var group in placed.GroupBy(p => p.End))
            {
                var after = pieces.LastOrDefault(pc => pc.End == group.Key && pc.End > pc.Start);
                var before = after is null ? pieces.FirstOrDefault(pc => pc.Start == group.Key) : null;

                foreach (var p in group.OrderByDescending(p => p.Index))
                {
                    var chip = MakeChip(p);
                    if (after is object)
                    {
                        var anchorNode = OutOfLink((Node)after.Wrapper ?? after.Node);
                        anchorNode.parentNode.insertBefore(chip, anchorNode.nextSibling);
                    }
                    else if (before is object)
                    {
                        var anchorNode = OutOfLink((Node)before.Wrapper ?? before.Node);
                        anchorNode.parentNode.insertBefore(chip, anchorNode);
                    }
                    else
                    {
                        Root.appendChild(chip);
                    }
                }
            }
        }

        // A chip is a button of its own: one at the edge of a link's text goes beside the link, not into it,
        // where a click on it would also follow the link.
        private Node OutOfLink(Node node)
        {
            var parent = ((Node)node.parentNode).As<HTMLElement>();
            var link   = parent.closest("a").As<HTMLElement>();
            if (link is null || !Root.contains(link)) return node;
            return link;
        }

        private HTMLElement MakeChip(Placed p)
        {
            var a    = p.Annotation;
            var chip = Button(Att("tss-anm-chip", type: "button"));
            chip.setAttribute(INDEX_ATTRIBUTE, p.Index.ToString());

            var numbers = a.Sources.Select(NumberOf).Where(n => n > 0).Distinct().ToList();
            // The numbers sit in a span of their own, so CentreChipNumbers can move their ink onto the centre.
            if (numbers.Count > 0)
            {
                chip.appendChild(Span(Att("tss-anm-chip-text", text: string.Join(", ", numbers))));
            }
            else
            {
                chip.classList.add("tss-anm-chip-icon");
                chip.appendChild(I(IconOf(a)));
            }

            var tone = a.EffectiveTone;
            if (tone.HasValue) chip.classList.add("tss-anm-tone-" + tone.Value.ToString().ToLower());
            if (!string.IsNullOrWhiteSpace(a.ChipClass)) foreach (var c in a.ChipClass.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)) chip.classList.add(c);

            chip.setAttribute("aria-label", AccessibleName(a));
            return chip;
        }

        // ───────────────────────────── Centring the chip numbers ─────────────────────────────
        //
        // A font puts its digits wherever its designer chose inside the line box, and Chromium snaps the offset of a
        // box inside the chip to a whole CSS pixel while it draws the circle and the glyphs where they fall. Centring
        // the number's box with flexbox or text-box trimming therefore leaves the digits up to half a pixel off, high
        // in one chip and low in the next. So the number's box fills the chip (no offset to snap), its line height
        // places the text (not snapped either), and a translate (never snapped) moves the ink of the digits onto the
        // centre: the ink box and the font's ascent and descent are measured with a canvas, in the chip's own font.

        private static readonly Dictionary<string, string> ChipShifts = new Dictionary<string, string>();
        private static CanvasRenderingContext2D _chipMeasurer;

        private void CentreChipNumbers()
        {
            if (!InnerElement.isConnected) return;   // detached, nothing has a font yet

            foreach (var node in Root.querySelectorAll(".tss-anm-chip-text"))
            {
                var span = node.As<HTMLElement>();
                span.style.translate = ShiftOf(span);
            }
        }

        private static string ShiftOf(HTMLElement span)
        {
            var style = window.getComputedStyle(span);
            var font  = style.fontStyle + " " + style.fontWeight + " " + style.fontSize + " " + style.fontFamily;
            var text  = span.textContent;
            if (!style.fontSize.EndsWith("px")) return "";
            span.style.translate = "";
            var key   = font + "|" + style.letterSpacing + "|" + text;

            if (ChipShifts.TryGetValue(key, out var shift)) return shift;

            if (_chipMeasurer is null) _chipMeasurer = Canvas(Att()).getContext("2d").As<CanvasRenderingContext2D>();
            if (_chipMeasurer is null) return "";

            // The browser rounds a font's metrics to whole pixels at the size it draws, so the ink box is measured a
            // hundred times larger and scaled down: [width, ink left, ink right, ink ascent], NaN where a browser lacks
            // them (TextMetrics' ink box is not in the DOM declarations, so it is read here).
            var m = Script.Write<double[]>(@"(function (c, st, w, sz, fam, t) {
                if ('letterSpacing' in c) c.letterSpacing = '0px';
                c.font = st + ' ' + w + ' ' + (sz * 100) + 'px ' + fam;
                var ink = c.measureText(t);
                return [ink.width, ink.actualBoundingBoxLeft, ink.actualBoundingBoxRight, ink.actualBoundingBoxAscent].map(function (v) { return Number(v) / 100; });
            })({0}, {1}, {2}, {3}, {4}, {5})", _chipMeasurer, style.fontStyle, style.fontWeight, double.Parse(style.fontSize.Replace("px", "")), style.fontFamily, text);

            // Where the line box puts the baseline is read from the layout rather than worked out from the font: an
            // empty inline-block stands on the baseline, so its bottom edge is it.
            var probe = Span(Att(styles: s => { s.display = "inline-block"; s.width = "0"; s.height = "0"; }));
            span.appendChild(probe);
            var box      = span.getBoundingClientRect().As<DOMRect>();
            var baseline = probe.getBoundingClientRect().As<DOMRect>().bottom - box.top;
            span.removeChild(probe);

            if (m.Any(double.IsNaN) || box.height <= 0)
            {
                shift = "";
            }
            else
            {
                var spacing = style.letterSpacing == "normal" ? 0 : ParsePx(style.letterSpacing);

                // The text is centred by its advance (and the tracking after each letter); its ink may sit to one side.
                var advance = m[0] + spacing * text.Length;
                var dx      = advance / 2 - (m[2] - m[1] + spacing * (text.Length - 1)) / 2;

                // The digits stand on the baseline, so their middle is half their ink ascent above it. A comma's tail is left out.
                var dy = box.height / 2 - (baseline - m[3] / 2);

                shift = Math.Round(dx, 2) + "px " + Math.Round(dy, 2) + "px";
            }

            ChipShifts[key] = shift;
            return shift;
        }

        private static double ParsePx(string value) => double.TryParse(value.Replace("px", ""), out var px) ? px : 0;

        private string AccessibleName(Annotation a)
        {
            var numbers = a.Sources.Select(NumberOf).Where(n => n > 0).Distinct().ToList();
            var name    = numbers.Count == 1 ? "Source " + numbers[0] : numbers.Count > 1 ? "Sources " + string.Join(", ", numbers) : "No source";
            return a.Verdict == AnnotationVerdict.None ? name : name + ", " + VerdictText(a.Verdict).ToLower();
        }

        private static string VerdictClass(AnnotationVerdict verdict)
        {
            switch (verdict)
            {
                case AnnotationVerdict.Supported:    return "supported";
                case AnnotationVerdict.NotSupported: return "not-supported";
                case AnnotationVerdict.Contradicted: return "contradicted";
                default:                             return "no-verdict";
            }
        }

        private static string VerdictText(AnnotationVerdict verdict)
        {
            switch (verdict)
            {
                case AnnotationVerdict.Supported:    return "Supported";
                case AnnotationVerdict.NotSupported: return "Not supported";
                case AnnotationVerdict.Contradicted: return "Contradicted";
                default:                             return "Checked";
            }
        }

        // A chip with no source to number: the verdict's icon.
        private static UIcons IconOf(Annotation a)
        {
            switch (a.Verdict)
            {
                case AnnotationVerdict.Supported:    return UIcons.CheckCircle;
                case AnnotationVerdict.Contradicted: return UIcons.CrossCircle;
                default:                             return UIcons.Interrogation;
            }
        }

        private static BadgeTone ToneOf(AnnotationVerdict verdict)
        {
            switch (verdict)
            {
                case AnnotationVerdict.Supported:    return BadgeTone.Success;
                case AnnotationVerdict.NotSupported: return BadgeTone.Warning;
                case AnnotationVerdict.Contradicted: return BadgeTone.Danger;
                default:                             return BadgeTone.Neutral;
            }
        }

        // ───────────────────────────── Popovers ─────────────────────────────

        private Annotation[] AnnotationsAt(HTMLElement target)
        {
            var value = target.getAttribute(INDEX_ATTRIBUTE) ?? "";
            return value.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)
                        .Select(s => int.TryParse(s, out var i) ? i : -1)
                        .Where(i => i >= 0 && i < _annotations.Count)
                        .Select(i => _annotations[i])
                        .ToArray();
        }

        private HTMLElement TargetOf(Event e)
        {
            var target = e.target.As<HTMLElement>();
            if (target is null || target.nodeType != 1) return null;
            var found = target.closest(TARGET_SELECTOR).As<HTMLElement>();
            return found is object && InnerElement.contains(found) ? found : null;
        }

        private void OnPointerOver(Event e, bool focus)
        {
            var target = TargetOf(e);
            if (target is null || target.HasOwnProperty("_tippy")) return;
            if (!EnsurePopover(target)) return;

            if (focus) Script.Write("{0}._tippy.show();", target);
            else       Script.Write("tippy.tssShowWhenHovered({0}._tippy, {0}, 250, {1});", target, (Func<bool>)(() => target.HasOwnProperty("_tippy")));
        }

        // The popover is made on first use. It opens on hover and focus; a click (a tap, on a phone, where there is
        // no hover and a tap can also focus) always opens it, so the two never toggle each other off.
        private bool EnsurePopover(HTMLElement target)
        {
            if (target.HasOwnProperty("_tippy")) return true;

            var annotations = AnnotationsAt(target);
            if (annotations.Length == 0) return false;

            var content = (_popoverContent ?? DefaultPopover)(annotations);
            if (content is null) return false;

            var holder = Div(Att("tss-popover"), content.Render());
            if (!int.TryParse(Layers.AboveCurrent(), out var zIndex)) zIndex = 9999;

            Script.Write("tippy({0}, { content: {1}, interactive: true, placement: 'top', delay: [250, 0], appendTo: document.body, maxWidth: 380, theme: 'tss-popover', zIndex: {2}, trigger: 'mouseenter focus', interactiveBorder: 8 });", target, holder, zIndex);
            return true;
        }

        private void OnClick(Event e)
        {
            var target = TargetOf(e);
            if (target is null) return;

            if (EnsurePopover(target)) Script.Write("{0}._tippy.show();", target);

            var annotations = AnnotationsAt(target);
            if (annotations.Length > 0) _onAnnotationClick?.Invoke(annotations, e.As<MouseEvent>());
        }

        private void DestroyPopovers()
        {
            foreach (var element in InnerElement.querySelectorAll(TARGET_SELECTOR))
            {
                Script.Write("if ({0}._tippy) {0}._tippy.destroy();", element);
            }
        }

        private IComponent DefaultPopover(Annotation[] annotations)
        {
            var card  = Div(Att("tss-anm-popover"));
            var shown = new HashSet<string>();

            foreach (var a in annotations.OrderByDescending(x => x.Verdict != AnnotationVerdict.None))
            {
                var item = Div(Att("tss-anm-popover-item"));

                if (a.Verdict != AnnotationVerdict.None)
                {
                    item.appendChild(Badge(VerdictText(a.Verdict)).Tone(a.EffectiveTone ?? ToneOf(a.Verdict)).SetIcon(Tesserae.Icon.Transform(IconOf(a), UIconsWeight.Regular)).Render());
                }
                else if (a.Sources.Count == 0)
                {
                    item.appendChild(Div(Att("tss-anm-popover-head"), I(UIcons.Interrogation), Span(Att(text: "No source"))));
                }

                if (!string.IsNullOrWhiteSpace(a.Note)) item.appendChild(Div(Att("tss-anm-popover-note", text: a.Note)));

                // Two claims on the same words often name the same source: list it once.
                foreach (var source in a.Sources.Where(s => s is object && shown.Add(s.Key))) item.appendChild(SourceRow(source));

                if (item.childElementCount > 0) card.appendChild(item);
            }

            return Raw(card);
        }

        private HTMLElement SourceRow(AnnotationSource source)
        {
            var row    = Div(Att("tss-anm-source"));
            int number = NumberOf(source);
            var title  = string.IsNullOrWhiteSpace(source.Title) ? source.Url ?? source.Id ?? "Source" : source.Title;

            var head = Div(Att("tss-anm-source-head"));
            if (number > 0) head.appendChild(Span(Att("tss-anm-source-number", text: number.ToString())));

            HTMLElement titleElement;
            bool linkable = !string.IsNullOrWhiteSpace(source.Url)
                         && _sanitization != MarkdownSanitization.NoLinksOrEmbeddedContent
                         && (source.Url.StartsWith("https://") || source.Url.StartsWith("http://") || source.Url.StartsWith("/"))
                         && (_sources is null || _sources.Allows(source.Url));

            if (linkable)
            {
                titleElement = A(Att("tss-anm-source-title", href: source.Url, target: "_blank", rel: "noopener noreferrer", text: title));
            }
            else
            {
                titleElement = Span(Att("tss-anm-source-title", text: title));
                if (_onSourceClick is object)
                {
                    titleElement.tabIndex = 0;
                    titleElement.setAttribute("role", "button");
                    titleElement.classList.add("tss-anm-source-clickable");
                }
            }

            titleElement.addEventListener("click", (Action<Event>)(e => _onSourceClick?.Invoke(source, e.As<MouseEvent>())));
            head.appendChild(titleElement);
            row.appendChild(head);

            if (!string.IsNullOrWhiteSpace(source.Snippet)) row.appendChild(Div(Att("tss-anm-source-snippet", text: source.Snippet)));

            return row;
        }
    }
}
