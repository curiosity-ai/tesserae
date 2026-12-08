using System;
using System.Collections.Generic;
using System.Linq;

namespace Tesserae
{
    /// <summary>What an <see cref="Annotation"/> says about the text it is on.</summary>
    public enum AnnotationKind
    {
        /// <summary>The text comes from one or more <see cref="AnnotationSource"/>s. Shown as a numbered chip.</summary>
        Citation,
        /// <summary>A free-form comment on the text.</summary>
        Note,
        /// <summary>Whether the sources back the claim (see <see cref="AnnotationVerdict"/>).</summary>
        Verdict,
        /// <summary>The text names something: a person, a place, a product.</summary>
        Entity
    }

    /// <summary>The finding of a <see cref="AnnotationKind.Verdict"/> annotation.</summary>
    public enum AnnotationVerdict
    {
        /// <summary>No finding.</summary>
        None,
        /// <summary>The sources back the claim.</summary>
        Supported,
        /// <summary>The sources neither back nor contradict the claim.</summary>
        NotSupported,
        /// <summary>The sources say the opposite.</summary>
        Contradicted
    }

    /// <summary>A document a <see cref="AnnotationKind.Citation"/> points at.</summary>
    public sealed class AnnotationSource
    {
        /// <summary>The host's id for the source. Sources with the same id are one source. Also what a <c>&lt;cite source="…"&gt;</c> tag names.</summary>
        public string Id      { get; set; }
        /// <summary>The title shown in the popover.</summary>
        public string Title   { get; set; }
        /// <summary>Where the source can be opened. Shown as a link only when the component's <see cref="MarkdownContentSources"/> allows it.</summary>
        public string Url     { get; set; }
        /// <summary>The passage of the source that backs the text.</summary>
        public string Snippet { get; set; }
        /// <summary>Anything the host wants back in <see cref="AnnotatedMarkdown.OnSourceClick"/>.</summary>
        public object Data    { get; set; }

        /// <summary>Creates a source.</summary>
        public AnnotationSource(string id, string title = null, string url = null, string snippet = null)
        {
            Id      = id;
            Title   = title;
            Url     = url;
            Snippet = snippet;
        }

        internal string Key => !string.IsNullOrEmpty(Id) ? "id:" + Id : !string.IsNullOrEmpty(Url) ? "url:" + Url : "title:" + (Title ?? "");
    }

    /// <summary>How an <see cref="AnnotationAnchor"/> finds its place in the text.</summary>
    public enum AnnotationAnchorType
    {
        /// <summary>The exact words, found with whitespace, case and diacritics folded.</summary>
        Quote,
        /// <summary>A start and a length in <see cref="AnnotatedMarkdown.PlainText"/>.</summary>
        Offsets,
        /// <summary>A sentence number from <see cref="AnnotatedMarkdown.NumberedSentences"/>.</summary>
        Sentence,
        /// <summary>A position in <see cref="AnnotatedMarkdown.PlainText"/>, with no range: the annotation is only a chip there.</summary>
        Point,
        /// <summary>A place marked in the Markdown source by <see cref="AnnotatedMarkdown.SetAnnotatedRewrite"/>. Internal.</summary>
        Marker
    }

    /// <summary>
    /// Where an <see cref="Annotation"/> sits in the text. An annotation without an anchor is shown as a chip at
    /// the end of the text. A range is kept inside one block (paragraph, list item, heading, table cell) and never
    /// reaches into a code block, a diagram or a chart.
    /// </summary>
    public sealed class AnnotationAnchor
    {
        /// <summary>How the anchor finds its place.</summary>
        public AnnotationAnchorType Type { get; private set; }
        /// <summary>For <see cref="AnnotationAnchorType.Quote"/>: the words.</summary>
        public string Text       { get; private set; }
        /// <summary>For <see cref="AnnotationAnchorType.Quote"/>: words just before the quote, to pick one of several matches.</summary>
        public string Prefix     { get; private set; }
        /// <summary>For <see cref="AnnotationAnchorType.Quote"/>: words just after the quote, to pick one of several matches.</summary>
        public string Suffix     { get; private set; }
        /// <summary>For <see cref="AnnotationAnchorType.Quote"/>: which match to take, from 1. 0 takes the first (or the best by prefix and suffix).</summary>
        public int    Occurrence { get; private set; }
        /// <summary>For <see cref="AnnotationAnchorType.Offsets"/> and <see cref="AnnotationAnchorType.Point"/>: the position in <see cref="AnnotatedMarkdown.PlainText"/>.</summary>
        public int    Start      { get; private set; }
        /// <summary>For <see cref="AnnotationAnchorType.Offsets"/>: the length.</summary>
        public int    Length     { get; private set; }
        /// <summary>For <see cref="AnnotationAnchorType.Sentence"/>: the sentence number, from 1.</summary>
        public int    SentenceId { get; private set; }

        internal int MarkerId { get; private set; }

        private AnnotationAnchor() { }

        /// <summary>Anchors to the given words. Pass <paramref name="prefix"/>, <paramref name="suffix"/> or <paramref name="occurrence"/> when the words occur more than once.</summary>
        public static AnnotationAnchor Quote(string text, string prefix = null, string suffix = null, int occurrence = 0)
            => new AnnotationAnchor { Type = AnnotationAnchorType.Quote, Text = text, Prefix = prefix, Suffix = suffix, Occurrence = occurrence };

        /// <summary>Anchors to <paramref name="length"/> characters of <see cref="AnnotatedMarkdown.PlainText"/> from <paramref name="start"/>.</summary>
        public static AnnotationAnchor Offsets(int start, int length)
            => new AnnotationAnchor { Type = AnnotationAnchorType.Offsets, Start = start, Length = length };

        /// <summary>Anchors to a sentence, numbered from 1 as <see cref="AnnotatedMarkdown.NumberedSentences"/> numbers them.</summary>
        public static AnnotationAnchor Sentence(int id)
            => new AnnotationAnchor { Type = AnnotationAnchorType.Sentence, SentenceId = id };

        /// <summary>A chip at a position in <see cref="AnnotatedMarkdown.PlainText"/>, with no range.</summary>
        public static AnnotationAnchor Point(int position)
            => new AnnotationAnchor { Type = AnnotationAnchorType.Point, Start = position };

        internal static AnnotationAnchor Marker(int id, bool isPoint)
            => new AnnotationAnchor { Type = AnnotationAnchorType.Marker, MarkerId = id, Length = isPoint ? 0 : 1 };

        internal bool IsMarkerPoint => Type == AnnotationAnchorType.Marker && Length == 0;
    }

    /// <summary>
    /// One finding of the second pass over a generated text: a citation, a note, a verdict or an entity, on a range
    /// of the text, at a point in it, or (with no <see cref="Anchor"/>) on the text as a whole.
    /// </summary>
    public sealed class Annotation
    {
        /// <summary>What the annotation says.</summary>
        public AnnotationKind         Kind       { get; set; }
        /// <summary>Where it sits. <c>null</c>: a chip at the end of the text.</summary>
        public AnnotationAnchor       Anchor     { get; set; }
        /// <summary>For a citation: the sources.</summary>
        public List<AnnotationSource> Sources    { get; set; } = new List<AnnotationSource>();
        /// <summary>A comment. The body of a note; an explanation on any other kind.</summary>
        public string                 Note       { get; set; }
        /// <summary>For a verdict: the finding. A citation can carry one too (see <see cref="WithVerdict"/>).</summary>
        public AnnotationVerdict      Verdict    { get; set; }
        /// <summary>For an entity: its type, such as "Person".</summary>
        public string                 Label      { get; set; }
        /// <summary>A CSS background for the range, in place of the kind's.</summary>
        public string                 Background { get; set; }
        /// <summary>A CSS colour for the range text, in place of the kind's.</summary>
        public string                 Color      { get; set; }
        /// <summary>A CSS colour for the range's underline, in place of the kind's.</summary>
        public string                 Border     { get; set; }
        /// <summary>Anything the host wants back in the callbacks.</summary>
        public object                 Data       { get; set; }

        /// <summary>
        /// The tone of the chip (and of a citation's underline): <see cref="BadgeTone.Danger"/> for a claim nothing
        /// grounds, <see cref="BadgeTone.Success"/> for one that checked out. <c>null</c> takes it from
        /// <see cref="Verdict"/> (supported: success, not supported: warning, contradicted: danger), else the kind's own.
        /// </summary>
        public BadgeTone?             Tone           { get; set; }
        /// <summary>A CSS class for the chip, for a style the tones do not cover.</summary>
        public string                 ChipClass      { get; set; }
        /// <summary>A CSS background for the chip, in place of the tone's.</summary>
        public string                 ChipBackground { get; set; }
        /// <summary>A CSS colour for the chip text, in place of the tone's.</summary>
        public string                 ChipColor      { get; set; }
        /// <summary>A CSS colour for the chip border, in place of the tone's.</summary>
        public string                 ChipBorder     { get; set; }

        /// <summary>Creates an annotation.</summary>
        public Annotation(AnnotationKind kind, AnnotationAnchor anchor = null)
        {
            Kind   = kind;
            Anchor = anchor;
        }

        /// <summary>A citation of one or more sources.</summary>
        public static Annotation Citation(AnnotationAnchor anchor, params AnnotationSource[] sources)
            => new Annotation(AnnotationKind.Citation, anchor) { Sources = (sources ?? new AnnotationSource[0]).Where(s => s != null).ToList() };

        /// <summary>
        /// A claim no source grounds: a citation with no sources, verdict <see cref="AnnotationVerdict.NotSupported"/>, in
        /// the <see cref="BadgeTone.Danger"/> tone, so its chip is a red question mark.
        /// </summary>
        public static Annotation Ungrounded(AnnotationAnchor anchor, string note = null)
            => new Annotation(AnnotationKind.Citation, anchor) { Verdict = AnnotationVerdict.NotSupported, Tone = BadgeTone.Danger, Note = note };

        /// <summary>A free-form note.</summary>
        public static Annotation NoteOn(AnnotationAnchor anchor, string note)
            => new Annotation(AnnotationKind.Note, anchor) { Note = note };

        /// <summary>A verdict on a claim, with an optional explanation and the sources it was checked against.</summary>
        public static Annotation VerdictOn(AnnotationAnchor anchor, AnnotationVerdict verdict, string note = null, params AnnotationSource[] sources)
            => new Annotation(AnnotationKind.Verdict, anchor) { Verdict = verdict, Note = note, Sources = (sources ?? new AnnotationSource[0]).Where(s => s != null).ToList() };

        /// <summary>An entity with its type.</summary>
        public static Annotation EntityOn(AnnotationAnchor anchor, string label, string note = null)
            => new Annotation(AnnotationKind.Entity, anchor) { Label = label, Note = note };

        /// <summary>Sets the tone of the chip (see <see cref="Tone"/>).</summary>
        public Annotation WithTone(BadgeTone tone)
        {
            Tone = tone;
            return this;
        }

        /// <summary>Sets the verdict, for a citation that was also checked: the chip takes the verdict's tone, the words its underline.</summary>
        public Annotation WithVerdict(AnnotationVerdict verdict)
        {
            Verdict = verdict;
            return this;
        }

        /// <summary>Sets the colours of the chip. Any <c>null</c> keeps the tone's own.</summary>
        public Annotation ChipColors(string background = null, string color = null, string border = null)
        {
            ChipBackground = background;
            ChipColor      = color;
            ChipBorder     = border;
            return this;
        }

        /// <summary>Adds a CSS class to the chip.</summary>
        public Annotation WithChipClass(string className)
        {
            ChipClass = className;
            return this;
        }

        /// <summary>The tone the chip is drawn in: <see cref="Tone"/>, else the verdict's, else none.</summary>
        internal BadgeTone? EffectiveTone
        {
            get
            {
                if (Tone.HasValue) return Tone;
                switch (Verdict)
                {
                    case AnnotationVerdict.Supported:    return BadgeTone.Success;
                    case AnnotationVerdict.NotSupported: return BadgeTone.Warning;
                    case AnnotationVerdict.Contradicted: return BadgeTone.Danger;
                    default:                             return null;
                }
            }
        }

        /// <summary>Sets the colours of the range. Any <c>null</c> keeps the kind's own.</summary>
        public Annotation Colors(string background = null, string color = null, string border = null)
        {
            Background = background;
            Color      = color;
            Border     = border;
            return this;
        }
    }

    /// <summary>
    /// What a rewrite pass returns: the whole text again, with <c>&lt;cite source="1"&gt;…&lt;/cite&gt;</c> tags around
    /// what a source backs and/or <c>[1]</c> markers after it, and the sources the tags and markers name.
    /// </summary>
    public sealed class AnnotatedRewrite
    {
        /// <summary>The rewritten Markdown, with its tags and markers.</summary>
        public string                 Text    { get; set; }
        /// <summary>The sources. A tag or marker names one by <see cref="AnnotationSource.Id"/>, or by its number in this list (from 1).</summary>
        public List<AnnotationSource> Sources { get; set; }

        /// <summary>Creates a rewrite result.</summary>
        public AnnotatedRewrite(string text, IEnumerable<AnnotationSource> sources)
        {
            Text    = text;
            Sources = sources?.ToList() ?? new List<AnnotationSource>();
        }
    }
}
