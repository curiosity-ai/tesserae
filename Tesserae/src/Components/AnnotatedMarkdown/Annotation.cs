using System.Collections.Generic;
using System.Linq;

namespace Tesserae
{
    /// <summary>What a judge found about a claim.</summary>
    public enum AnnotationVerdict
    {
        /// <summary>No finding: the annotation only cites its sources.</summary>
        None,
        /// <summary>The sources back the claim.</summary>
        Supported,
        /// <summary>No source covers the claim.</summary>
        NotSupported,
        /// <summary>A source says the opposite.</summary>
        Contradicted
    }

    /// <summary>A document an <see cref="Annotation"/> cites.</summary>
    public sealed class AnnotationSource
    {
        /// <summary>The host's id for the source. Sources with the same id are one source. A judge names a source by it.</summary>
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

    /// <summary>
    /// One claim in the text: where it is, the sources that cover it and, from a judge, whether they back it.
    /// <para>
    /// A claim is found by <see cref="Sentence"/> (numbered from 1, as <see cref="AnnotatedMarkdown.NumberedSentences"/>
    /// numbers them) and <see cref="Quote"/> (words inside that sentence). With both, the quote is marked; when the
    /// quote is not in the sentence it is looked for in the whole text, and failing that the sentence is marked. With
    /// only a quote, the first place it occurs is marked. Each claim gets a chip after its words.
    /// </para>
    /// </summary>
    public sealed class Annotation
    {
        /// <summary>The sentence the claim is in, from 1. 0: not given, <see cref="Quote"/> finds the place.</summary>
        public int                    Sentence  { get; set; }
        /// <summary>The words of the claim, as they appear in the text. Case, accents, whitespace, quote marks and dashes are ignored, then punctuation.</summary>
        public string                 Quote     { get; set; }
        /// <summary>The sources that cover the claim.</summary>
        public List<AnnotationSource> Sources   { get; set; } = new List<AnnotationSource>();
        /// <summary>What a judge found. <see cref="AnnotationVerdict.None"/>: a plain citation.</summary>
        public AnnotationVerdict      Verdict   { get; set; }
        /// <summary>One short sentence for the reader, shown in the popover.</summary>
        public string                 Note      { get; set; }
        /// <summary>
        /// The tone of the chip and the line. <c>null</c>: from <see cref="Verdict"/> (supported: success, not supported:
        /// warning, or danger when no source covers it, contradicted: danger), none for a plain citation.
        /// </summary>
        public BadgeTone?             Tone      { get; set; }
        /// <summary>A CSS class for the chip, for a style the tones do not cover.</summary>
        public string                 ChipClass { get; set; }
        /// <summary>Anything the host wants back in the callbacks.</summary>
        public object                 Data      { get; set; }

        /// <summary>A claim in a sentence, optionally narrowed to the given words in it.</summary>
        public Annotation(int sentence, string quote = null)
        {
            Sentence = sentence;
            Quote    = quote;
        }

        /// <summary>A claim found by its words alone.</summary>
        public Annotation(string quote)
        {
            Quote = quote;
        }

        /// <summary>Adds sources the claim cites.</summary>
        public Annotation Cites(params AnnotationSource[] sources)
        {
            if (sources is object) Sources.AddRange(sources.Where(s => s is object));
            return this;
        }

        /// <summary>Sets the verdict, and optionally the note that explains it.</summary>
        public Annotation WithVerdict(AnnotationVerdict verdict, string note = null)
        {
            Verdict = verdict;
            if (note is object) Note = note;
            return this;
        }

        /// <summary>Sets the note shown in the popover.</summary>
        public Annotation WithNote(string note)
        {
            Note = note;
            return this;
        }

        /// <summary>Sets the tone of the chip and the line (see <see cref="Tone"/>).</summary>
        public Annotation WithTone(BadgeTone tone)
        {
            Tone = tone;
            return this;
        }

        /// <summary>Adds a CSS class to the chip.</summary>
        public Annotation WithChipClass(string className)
        {
            ChipClass = className;
            return this;
        }

        internal BadgeTone? EffectiveTone
        {
            get
            {
                if (Tone.HasValue) return Tone;
                switch (Verdict)
                {
                    case AnnotationVerdict.Supported:    return BadgeTone.Success;
                    case AnnotationVerdict.NotSupported: return Sources.Count == 0 ? BadgeTone.Danger : BadgeTone.Warning;
                    case AnnotationVerdict.Contradicted: return BadgeTone.Danger;
                    default:                             return null;
                }
            }
        }
    }
}
