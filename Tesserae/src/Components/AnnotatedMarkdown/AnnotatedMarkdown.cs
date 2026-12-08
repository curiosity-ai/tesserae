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
    /// Shows the Markdown a model generates (streamed in with <see cref="SetText"/>) and, after a second pass over it,
    /// the annotations that pass found: citations to sources, notes, verdicts on claims and entities.
    /// <para>
    /// The component calls no model. The host streams the text, calls <see cref="Complete"/>, and gives the second
    /// pass's findings either as <see cref="Annotation"/>s (anchored by quote, by offsets into <see cref="PlainText"/>,
    /// by sentence number from <see cref="NumberedSentences"/>, or not at all) or as a rewrite of the whole text with
    /// <c>&lt;cite&gt;</c> tags and <c>[n]</c> markers (<see cref="SetAnnotatedRewrite"/>). Push them, or let the
    /// component ask for them with <see cref="Annotator"/> / <see cref="RewriteAnnotator"/>.
    /// </para>
    /// <para>
    /// A range is underlined by kind and opens a popover on hover, focus or tap; a citation also gets a numbered chip.
    /// Ranges can overlap. A range stays in one block and never reaches into a code block, a diagram or a chart.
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

        private string                  _text          = "";
        private string                  _renderSource  = "";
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
        private readonly Dictionary<int, int>  _markStarts = new Dictionary<int, int>();
        private readonly Dictionary<int, int>  _markEnds   = new Dictionary<int, int>();
        private readonly Dictionary<int, int>  _markPoints = new Dictionary<int, int>();

        private Func<string, Task<IEnumerable<Annotation>>> _annotator;
        private Func<string, Task<AnnotatedRewrite>>        _rewriteAnnotator;
        private Func<Annotation[], IComponent>              _popoverContent;
        private Action<Annotation[], MouseEvent>            _onAnnotationClick;
        private Action<AnnotationSource, MouseEvent>        _onSourceClick;
        private Action<Annotation[]>                        _onUnmatched;
        private int                                         _generation;
        private bool                                        _rewriteWasIdentical;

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

        /// <summary>The Markdown shown, without any marks a rewrite added.</summary>
        public string Text => _text;

        /// <summary>
        /// The text as the reader sees it, with the Markdown syntax gone: the blocks joined by a line break, code blocks,
        /// diagrams and charts left out. <see cref="AnnotationAnchor.Offsets"/> and <see cref="AnnotationAnchor.Point"/> count in it.
        /// </summary>
        public string PlainText => _plainText;

        /// <summary>The sentences of <see cref="PlainText"/>, in order. <see cref="AnnotationAnchor.Sentence"/> numbers them from 1.</summary>
        public IReadOnlyList<string> Sentences => _sentences.Select(s => _plainText.Substring(s[0], s[1] - s[0])).ToList();

        /// <summary>The sentences as one line each, <c>[1] First sentence.</c>, to give a second pass that anchors by sentence number.</summary>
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

        /// <summary>Whether the last <see cref="SetAnnotatedRewrite"/> kept the text it rewrote word for word, so the rewrite is what is shown.</summary>
        public bool RewriteWasIdentical => _rewriteWasIdentical;

        /// <summary>Whether the status line of the second pass shows.</summary>
        public bool IsAnnotating => _status.style.display != "none";

        /// <summary>
        /// Sets the text: call it with the whole text so far as it streams in. Annotations anchored by quote, offsets,
        /// sentence or point stay and are placed again; the ones a rewrite added are dropped, since they belonged to the
        /// text that was rewritten. A second pass still running is forgotten.
        /// </summary>
        public AnnotatedMarkdown SetText(string markdown)
        {
            _generation++;
            _text                = markdown ?? "";
            _renderSource        = _text;
            _rewriteWasIdentical = false;
            _annotations.RemoveAll(a => a.Anchor != null && a.Anchor.Type == AnnotationAnchorType.Marker);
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

        /// <summary>
        /// The text is complete: runs the second pass the host gave with <see cref="Annotator"/> or
        /// <see cref="RewriteAnnotator"/>, showing the status line while it runs. Does nothing else without one.
        /// </summary>
        public AnnotatedMarkdown Complete()
        {
            CompleteAsync().FireAndForget();
            return this;
        }

        /// <summary>As <see cref="Complete"/>, for a host that waits for the second pass to end.</summary>
        public async Task CompleteAsync()
        {
            if (_annotator is null && _rewriteAnnotator is null) return;

            int generation = ++_generation;
            var text       = _text;
            Annotating(true);

            try
            {
                if (_rewriteAnnotator is object)
                {
                    var rewrite = await _rewriteAnnotator(text);
                    if (generation != _generation) return;
                    if (rewrite is object) ApplyRewrite(rewrite.Text, rewrite.Sources);
                }

                if (_annotator is object)
                {
                    var found = await _annotator(text);
                    if (generation != _generation) return;
                    if (found is object) AddAnnotations(found);
                }
            }
            catch (Exception e)
            {
                console.error("AnnotatedMarkdown: the second pass failed", e);
            }
            finally
            {
                if (generation == _generation) Annotating(false);
            }
        }

        /// <summary>The second pass <see cref="Complete"/> runs: gets the Markdown, returns annotations.</summary>
        public AnnotatedMarkdown Annotator(Func<string, Task<IEnumerable<Annotation>>> annotator)
        {
            _annotator = annotator;
            return this;
        }

        /// <summary>The second pass <see cref="Complete"/> runs: gets the Markdown, returns it rewritten with <c>&lt;cite&gt;</c> tags and <c>[n]</c> markers (see <see cref="SetAnnotatedRewrite"/>).</summary>
        public AnnotatedMarkdown RewriteAnnotator(Func<string, Task<AnnotatedRewrite>> rewriteAnnotator)
        {
            _rewriteAnnotator = rewriteAnnotator;
            return this;
        }

        /// <summary>Shows or hides the status line of the second pass, for a host that runs the pass itself.</summary>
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

        /// <summary>Adds one annotation, for a second pass that streams them.</summary>
        public AnnotatedMarkdown AddAnnotation(Annotation annotation)
        {
            if (annotation is object)
            {
                _annotations.Add(annotation);
                Redraw();
            }
            return this;
        }

        /// <summary>Adds annotations.</summary>
        public AnnotatedMarkdown AddAnnotations(IEnumerable<Annotation> annotations)
        {
            if (annotations is object)
            {
                _annotations.AddRange(annotations.Where(a => a is object));
                Redraw();
            }
            return this;
        }

        /// <summary>Removes every annotation, and the marks of a rewrite.</summary>
        public AnnotatedMarkdown ClearAnnotations()
        {
            _annotations.Clear();
            _renderSource = _text;
            Redraw();
            return this;
        }

        /// <summary>
        /// Fixes the chip numbers: these sources are numbered 1, 2, 3… in this order, and any other source a
        /// citation names follows in the order it first appears in the text. Without it every source is numbered by
        /// first appearance.
        /// </summary>
        public AnnotatedMarkdown SetSources(IEnumerable<AnnotationSource> sources)
        {
            _presetSources.Clear();
            if (sources is object) _presetSources.AddRange(sources.Where(s => s is object));
            Redraw();
            return this;
        }

        /// <summary>
        /// Applies a rewrite pass: <paramref name="rewrite"/> is the whole text again, with <c>&lt;cite source="1"&gt;…&lt;/cite&gt;</c>
        /// around what a source backs and/or <c>[1]</c> / <c>[1, 2]</c> after it. A tag or marker names a source by
        /// <see cref="AnnotationSource.Id"/> or by its number in <paramref name="sources"/>. A <c>&lt;cite&gt;</c> may also carry
        /// <c>note="…"</c> and <c>verdict="supported|not-supported|contradicted"</c>.
        /// <para>
        /// When the rewrite without its tags is the same text (whitespace aside), the rewrite is shown. When the model
        /// changed words, the text shown stays as it was and each tag moves to the same words in it; a tag whose words
        /// are gone goes to <see cref="OnUnmatched"/>.
        /// </para>
        /// </summary>
        public AnnotatedMarkdown SetAnnotatedRewrite(string rewrite, IEnumerable<AnnotationSource> sources)
        {
            _generation++;
            Annotating(false);
            ApplyRewrite(rewrite, sources?.ToList());
            return this;
        }

        private void ApplyRewrite(string rewrite, List<AnnotationSource> sources)
        {
            sources = sources ?? new List<AnnotationSource>();
            _annotations.RemoveAll(a => a.Anchor != null && a.Anchor.Type == AnnotationAnchorType.Marker);

            var tags     = new List<AnnotatedMarkdownText.RewriteTag>();
            var unplaced = new List<AnnotatedMarkdownText.RewriteTag>();
            var clean    = AnnotatedMarkdownText.ParseRewrite(rewrite, sources, tags);

            _rewriteWasIdentical = AnnotatedMarkdownText.FoldWhitespace(clean) == AnnotatedMarkdownText.FoldWhitespace(_text);

            if (_rewriteWasIdentical) _text = clean;
            else AnnotatedMarkdownText.AlignTags(clean, _text, tags, unplaced);

            var ids  = new Dictionary<AnnotatedMarkdownText.RewriteTag, int>();
            var made = new Dictionary<AnnotatedMarkdownText.RewriteTag, List<Annotation>>();
            int next = 0;
            foreach (var tag in tags.Concat(unplaced))
            {
                ids[tag]  = next;
                made[tag] = ToAnnotations(tag, next).ToList();
                next++;
            }

            var inFence = new List<AnnotatedMarkdownText.RewriteTag>();
            _renderSource = AnnotatedMarkdownText.InsertMarks(_text, tags, ids, inFence);

            _presetSources.Clear();
            _presetSources.AddRange(sources.Where(s => s is object));

            foreach (var tag in tags.Concat(unplaced)) _annotations.AddRange(made[tag]);

            Redraw();
        }

        // One tag can say several things: the sources it cites, a verdict on its words, a note.
        // A tag that cites (or says it is not grounded) is one citation, carrying the verdict and tone of the tag;
        // one that does neither is a verdict or a note.
        private static IEnumerable<Annotation> ToAnnotations(AnnotatedMarkdownText.RewriteTag tag, int id)
        {
            var anchor = AnnotationAnchor.Marker(id, tag.IsPoint);

            if (tag.Sources.Count > 0 || tag.Tone.HasValue)
            {
                yield return new Annotation(AnnotationKind.Citation, anchor) { Sources = tag.Sources.ToList(), Note = tag.Note, Verdict = tag.Verdict, Tone = tag.Tone };
            }
            else if (tag.Verdict != AnnotationVerdict.None)
            {
                yield return new Annotation(AnnotationKind.Verdict, anchor) { Verdict = tag.Verdict, Note = tag.Note };
            }
            else
            {
                yield return new Annotation(AnnotationKind.Note, anchor) { Note = string.IsNullOrEmpty(tag.Note) ? null : tag.Note };
            }
        }

        /// <summary>Replaces the popover's content. Gets every annotation at the hovered place; return <c>null</c> for no popover.</summary>
        public AnnotatedMarkdown PopoverContent(Func<Annotation[], IComponent> content)
        {
            _popoverContent = content;
            DestroyPopovers();
            return this;
        }

        /// <summary>Called when a range or a chip is clicked, with every annotation at that place.</summary>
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

        /// <summary>Called after a render that could not place some annotations, with those annotations.</summary>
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
            _markdown.Text = _renderSource;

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
            _markStarts.Clear();
            _markEnds.Clear();
            _markPoints.Clear();

            var sb         = new StringBuilder();
            Node lastBlock = null;
            int blockIndex = -1;

            foreach (var node in TextNodes(Root))
            {
                var parent   = ((Node)node.parentNode).As<HTMLElement>();
                var data     = node.textContent ?? "";
                var marks    = new List<int[]>();
                var stripped = StripMarks(data, marks);
                if (marks.Count > 0) node.textContent = stripped;

                // A mark in a code block or a diagram is dropped, and its annotation is left unplaced.
                if (parent.closest(SKIP_SELECTOR) is object) continue;

                var blockElement = parent.closest(BLOCK_SELECTOR);
                var block        = (Node)blockElement ?? (Node)parent;
                bool included    = stripped.Length > 0 && (blockElement is object || stripped.Trim().Length > 0);

                if (!included)
                {
                    // Nothing to read here: its marks belong where the text has got to.
                    foreach (var m in marks) RecordMark(m[0], m[1], sb.Length);
                    continue;
                }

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

                foreach (var m in marks) RecordMark(m[0], m[1], sb.Length + m[2]);

                _segments.Add(new Segment { Node = node, Start = sb.Length, End = sb.Length + stripped.Length, Block = blockIndex });
                sb.Append(stripped);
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

        // Removes the private-use marks from one text node's text and lists them as (kind, id, place in the stripped text).
        private static string StripMarks(string data, List<int[]> marks)
        {
            if (data.IndexOfAny(new[] { AnnotatedMarkdownText.MARK_START, AnnotatedMarkdownText.MARK_CLOSE, AnnotatedMarkdownText.MARK_POINT, AnnotatedMarkdownText.MARK_END }) < 0) return data;

            var sb = new StringBuilder();
            int i  = 0;
            while (i < data.Length)
            {
                char c = data[i];
                if (c == AnnotatedMarkdownText.MARK_START || c == AnnotatedMarkdownText.MARK_CLOSE || c == AnnotatedMarkdownText.MARK_POINT)
                {
                    int end = data.IndexOf(AnnotatedMarkdownText.MARK_END, i);
                    if (end > i && int.TryParse(data.Substring(i + 1, end - i - 1), out var id))
                    {
                        marks.Add(new[] { (int)c, id, sb.Length });
                        i = end + 1;
                        continue;
                    }
                }
                if (!AnnotatedMarkdownText.IsMarkChar(c)) sb.Append(c);
                i++;
            }
            if (marks.Count == 0) marks.Add(new[] { 0, -1, 0 }); // stray mark characters only: still write the text back
            return sb.ToString();
        }

        private void RecordMark(int kind, int id, int position)
        {
            if (id < 0) return;
            var target = kind == AnnotatedMarkdownText.MARK_START ? _markStarts : kind == AnnotatedMarkdownText.MARK_CLOSE ? _markEnds : _markPoints;
            target[id] = position;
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
            public bool       HasRange;
            public bool       HasChip;
        }

        private void PlaceAnnotations()
        {
            _unmatched.Clear();
            var placed = new List<Placed>();

            for (int i = 0; i < _annotations.Count; i++)
            {
                var a = _annotations[i];
                if (TryResolve(a, out var start, out var end, out var hasRange))
                {
                    bool chip = !hasRange || a.Kind == AnnotationKind.Citation;
                    placed.Add(new Placed { Annotation = a, Index = i, Start = start, End = end, HasRange = hasRange, HasChip = chip });
                }
                else
                {
                    _unmatched.Add(a);
                }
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
            foreach (var p in placed.OrderBy(p => p.HasRange ? p.Start : p.End).ThenBy(p => p.Index))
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

        private bool TryResolve(Annotation a, out int start, out int end, out bool hasRange)
        {
            start = end = 0;
            hasRange = false;
            var anchor = a.Anchor;

            if (anchor is null)
            {
                start = end = _plainText.Length;
                return true;
            }

            switch (anchor.Type)
            {
                case AnnotationAnchorType.Point:
                    start = end = Math.Max(0, Math.Min(_plainText.Length, anchor.Start));
                    return true;

                case AnnotationAnchorType.Offsets:
                    start = anchor.Start;
                    end   = anchor.Start + anchor.Length;
                    break;

                case AnnotationAnchorType.Sentence:
                    if (anchor.SentenceId < 1 || anchor.SentenceId > _sentences.Count) return false;
                    start = _sentences[anchor.SentenceId - 1][0];
                    end   = _sentences[anchor.SentenceId - 1][1];
                    break;

                case AnnotationAnchorType.Quote:
                    if (!FindQuote(anchor, out start, out end)) return false;
                    break;

                case AnnotationAnchorType.Marker:
                    if (anchor.IsMarkerPoint)
                    {
                        if (!_markPoints.TryGetValue(anchor.MarkerId, out start)) return false;
                        end = start;
                        return true;
                    }
                    if (!_markStarts.TryGetValue(anchor.MarkerId, out start) || !_markEnds.TryGetValue(anchor.MarkerId, out end)) return false;
                    break;
            }

            return ClipToBlock(ref start, ref end, out hasRange);
        }

        // A range stays in one block, without the whitespace at its edges. When it runs over a block boundary (a model
        // quoting a heading and the paragraph under it as one claim), it keeps the block that holds most of it.
        private bool ClipToBlock(ref int start, ref int end, out bool hasRange)
        {
            hasRange = false;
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

            hasRange = end > start;
            return hasRange;
        }

        private bool FindQuote(AnnotationAnchor anchor, out int start, out int end)
        {
            start = end = 0;
            if (string.IsNullOrWhiteSpace(anchor.Text)) return false;

            // Strict first (punctuation kept), then letters and digits only: a model quoting from Markdown source
            // brings back asterisks and backticks, and one quoting from memory drops a comma.
            foreach (var lettersOnly in new[] { false, true })
            {
                var haystack = AnnotatedMarkdownText.Fold(_plainText, lettersOnly, out var map);
                var needle   = AnnotatedMarkdownText.Fold(anchor.Text, lettersOnly, out _);
                if (needle.Length == 0) continue;

                var hits = new List<int>();
                int at   = haystack.IndexOf(needle, StringComparison.Ordinal);
                while (at >= 0)
                {
                    hits.Add(at);
                    at = haystack.IndexOf(needle, at + 1, StringComparison.Ordinal);
                }
                if (hits.Count == 0) continue;

                int pick = hits[0];
                if (anchor.Occurrence > 0)
                {
                    if (anchor.Occurrence > hits.Count) return false;
                    pick = hits[anchor.Occurrence - 1];
                }
                else if (hits.Count > 1 && (!string.IsNullOrWhiteSpace(anchor.Prefix) || !string.IsNullOrWhiteSpace(anchor.Suffix)))
                {
                    var prefix = AnnotatedMarkdownText.Fold(anchor.Prefix ?? "", lettersOnly, out _);
                    var suffix = AnnotatedMarkdownText.Fold(anchor.Suffix ?? "", lettersOnly, out _);
                    int best   = -1;
                    foreach (var hit in hits)
                    {
                        int score = CommonBefore(haystack, hit, prefix) + CommonAfter(haystack, hit + needle.Length, suffix);
                        if (score > best) { best = score; pick = hit; }
                    }
                }

                start = map[pick];
                end   = map[pick + needle.Length - 1] + 1;
                return true;
            }

            return false;
        }

        private static int CommonBefore(string text, int position, string prefix)
        {
            prefix = prefix.TrimEnd();
            int n = 0, p = position - 1;
            while (p >= 0 && text[p] == ' ') p--;
            while (n < prefix.Length && p - n >= 0 && text[p - n] == prefix[prefix.Length - 1 - n]) n++;
            return n;
        }

        private static int CommonAfter(string text, int position, string suffix)
        {
            suffix = suffix.TrimStart();
            int n = 0, p = position;
            while (p < text.Length && text[p] == ' ') p++;
            while (n < suffix.Length && p + n < text.Length && text[p + n] == suffix[n]) n++;
            return n;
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
            foreach (var p in placed)
            {
                if (p.HasRange) { cuts.Add(p.Start); cuts.Add(p.End); }
                if (p.HasChip) cuts.Add(p.End);
            }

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

            // 2. Wrap each piece some range covers, with every annotation that covers it.
            var firstPieceOf = new HashSet<int>();
            foreach (var piece in pieces)
            {
                var covering = placed.Where(p => p.HasRange && p.Start <= piece.Start && p.End >= piece.End).ToList();
                if (covering.Count == 0) continue;

                var span = Span(Att("tss-anm-range"));
                foreach (var kind in covering.Select(c => c.Annotation.Kind).Distinct()) span.classList.add("tss-anm-" + KindClass(kind));
                foreach (var verdict in covering.Where(c => c.Annotation.Kind == AnnotationKind.Verdict || c.Annotation.Kind == AnnotationKind.Citation).Select(c => c.Annotation.Verdict).Distinct())
                {
                    if (verdict == AnnotationVerdict.None) continue;
                    span.classList.add("tss-anm-verdict");
                    span.classList.add("tss-anm-" + VerdictClass(verdict));
                }
                var toned = covering.Where(c => c.Annotation.Kind == AnnotationKind.Citation).Select(c => c.Annotation.EffectiveTone).FirstOrDefault(t => t.HasValue);
                if (toned.HasValue) span.classList.add("tss-anm-tone-" + toned.Value.ToString().ToLower());
                if (covering.Count > 1) span.classList.add("tss-anm-overlap");

                var styled = covering.OrderBy(c => Priority(c.Annotation.Kind)).FirstOrDefault(c => c.Annotation.Background != null || c.Annotation.Color != null || c.Annotation.Border != null);
                if (styled is object)
                {
                    if (styled.Annotation.Background != null) span.style.background = styled.Annotation.Background;
                    if (styled.Annotation.Color != null)      span.style.color      = styled.Annotation.Color;
                    if (styled.Annotation.Border != null)     span.style.setProperty("--tss-anm-line", styled.Annotation.Border);
                }

                span.setAttribute(INDEX_ATTRIBUTE, string.Join(" ", covering.Select(c => c.Index)));

                // A range without a chip of its own is reached from the keyboard at its first piece.
                foreach (var c in covering)
                {
                    if (!c.HasChip && c.Start == piece.Start && firstPieceOf.Add(c.Index))
                    {
                        span.tabIndex = 0;
                        span.setAttribute("role", "button");
                        span.setAttribute("aria-label", AccessibleName(c.Annotation));
                    }
                }

                piece.Node.parentNode.insertBefore(span, piece.Node);
                span.appendChild(piece.Node);
                piece.Wrapper = span;
            }

            // 3. Chips, after the piece that ends where they go, in the order the annotations were given.
            foreach (var group in placed.Where(p => p.HasChip).GroupBy(p => p.End))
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
            var chip = Button(Att("tss-anm-chip tss-anm-chip-" + KindClass(a.Kind), type: "button"));
            chip.setAttribute(INDEX_ATTRIBUTE, p.Index.ToString());

            var numbers = a.Sources.Select(NumberOf).Where(n => n > 0).Distinct().ToList();
            // The numbers sit in a span of their own, so CentreChipNumbers can move their ink onto the centre.
            if (a.Kind == AnnotationKind.Citation && numbers.Count > 0)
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
            if (a.ChipBackground != null) chip.style.background  = a.ChipBackground;
            if (a.ChipColor      != null) chip.style.color       = a.ChipColor;
            if (a.ChipBorder     != null) chip.style.borderColor = a.ChipBorder;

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
            switch (a.Kind)
            {
                case AnnotationKind.Citation:
                    var numbers = a.Sources.Select(NumberOf).Where(n => n > 0).Distinct().ToList();
                    var name    = numbers.Count == 1 ? "Source " + numbers[0] : numbers.Count > 1 ? "Sources " + string.Join(", ", numbers) : "No source";
                    return a.Verdict == AnnotationVerdict.None ? name : name + ", " + VerdictText(a.Verdict).ToLower();
                case AnnotationKind.Verdict: return VerdictText(a.Verdict);
                case AnnotationKind.Entity:  return string.IsNullOrEmpty(a.Label) ? "Entity" : a.Label;
                default:                     return "Note";
            }
        }

        private static int Priority(AnnotationKind kind)
        {
            switch (kind)
            {
                case AnnotationKind.Verdict:  return 0;
                case AnnotationKind.Citation: return 1;
                case AnnotationKind.Note:     return 2;
                default:                      return 3;
            }
        }

        private static string KindClass(AnnotationKind kind)
        {
            switch (kind)
            {
                case AnnotationKind.Citation: return "citation";
                case AnnotationKind.Note:     return "note";
                case AnnotationKind.Verdict:  return "verdict";
                default:                      return "entity";
            }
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

        private static UIcons IconOf(Annotation a)
        {
            switch (a.Kind)
            {
                case AnnotationKind.Citation: return a.Sources.Count > 0 ? UIcons.Link : UIcons.Interrogation;
                case AnnotationKind.Entity:   return UIcons.Tags;
                case AnnotationKind.Verdict:
                    switch (a.Verdict)
                    {
                        case AnnotationVerdict.Supported:    return UIcons.CheckCircle;
                        case AnnotationVerdict.Contradicted: return UIcons.CrossCircle;
                        default:                             return UIcons.Interrogation;
                    }
                default: return UIcons.CommentAlt;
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

            foreach (var a in annotations.OrderBy(x => Priority(x.Kind)))
            {
                var item = Div(Att("tss-anm-popover-item tss-anm-popover-" + KindClass(a.Kind)));

                if (a.Kind == AnnotationKind.Verdict || (a.Kind == AnnotationKind.Citation && a.Verdict != AnnotationVerdict.None))
                {
                    var verdictIcon = a.Verdict == AnnotationVerdict.Supported ? UIcons.CheckCircle : a.Verdict == AnnotationVerdict.Contradicted ? UIcons.CrossCircle : UIcons.Interrogation;
                    item.appendChild(Badge(VerdictText(a.Verdict)).Tone(a.EffectiveTone ?? ToneOf(a.Verdict)).SetIcon(Tesserae.Icon.Transform(verdictIcon, UIconsWeight.Regular)).Render());
                }
                if (a.Kind == AnnotationKind.Citation && a.Sources.Count == 0 && a.Verdict == AnnotationVerdict.None)
                {
                    item.appendChild(Div(Att("tss-anm-popover-head"), I(UIcons.Interrogation), Span(Att(text: "No source"))));
                }
                if (a.Kind == AnnotationKind.Entity && !string.IsNullOrEmpty(a.Label))
                {
                    item.appendChild(Badge(a.Label).SetIcon(Tesserae.Icon.Transform(UIcons.Tags, UIconsWeight.Regular)).Render());
                }
                else if (a.Kind == AnnotationKind.Note)
                {
                    item.appendChild(Div(Att("tss-anm-popover-head"), I(UIcons.CommentAlt), Span(Att(text: "Note"))));
                }

                if (!string.IsNullOrWhiteSpace(a.Note)) item.appendChild(Div(Att("tss-anm-popover-note", text: a.Note)));

                // A verdict and a citation on the same words often name the same source: list it once.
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
