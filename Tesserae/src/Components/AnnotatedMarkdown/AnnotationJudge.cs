using System;
using System.Collections.Generic;
using System.Linq;
using Transpose;

namespace Tesserae
{
    /// <summary>
    /// The contract between <see cref="AnnotatedMarkdown"/> and a judge: a second model call that reads the answer and
    /// the sources and says, claim by claim, whether the sources back it.
    /// <para>
    /// Send the judge <see cref="Instructions"/>, the sources (each with its <see cref="AnnotationSource.Id"/>) and
    /// <see cref="AnnotatedMarkdown.NumberedSentences"/>; ask for structured output with <see cref="Schema"/>; turn the
    /// reply into annotations with <see cref="Parse"/>.
    /// </para>
    /// </summary>
    public static class AnnotationJudge
    {
        /// <summary>The JSON schema of the judge's reply, for a model API's structured output.</summary>
        public const string Schema =
            "{\"type\":\"object\",\"properties\":{\"claims\":{\"type\":\"array\",\"items\":{\"type\":\"object\",\"properties\":{" +
            "\"sentence\":{\"type\":\"integer\",\"description\":\"The number of the sentence the claim is in\"}," +
            "\"quote\":{\"type\":\"string\",\"description\":\"The words of the claim, copied exactly from that sentence\"}," +
            "\"sources\":{\"type\":\"array\",\"items\":{\"type\":\"string\"},\"description\":\"Ids of the documents that back or contradict the claim; empty when none covers it\"}," +
            "\"verdict\":{\"type\":\"string\",\"enum\":[\"supported\",\"not_supported\",\"contradicted\"]}," +
            "\"note\":{\"type\":\"string\",\"description\":\"One short sentence for the reader; empty when supported\"}}," +
            "\"required\":[\"sentence\",\"quote\",\"sources\",\"verdict\",\"note\"],\"additionalProperties\":false}}}," +
            "\"required\":[\"claims\"],\"additionalProperties\":false}";

        /// <summary>A system prompt for the judge. Append the sources to it; send the numbered sentences as the message.</summary>
        public const string Instructions =
            "You check an answer against documents. The answer comes as numbered sentences, [1] to [n]. " +
            "List every factual claim in it. For each claim give the number of its sentence, its words copied exactly " +
            "from that sentence, the ids of the documents that cover it, and a verdict: supported, not_supported " +
            "(no document covers it) or contradicted (a document says otherwise). Add a short note when it is not supported.";

        /// <summary>
        /// Turns the judge's reply (<c>{"claims":[...]}</c> as <see cref="Schema"/> describes it, or the bare array) into
        /// annotations. A source is named by its <see cref="AnnotationSource.Id"/>, or by its number in
        /// <paramref name="sources"/> (from 1); a name that matches neither is dropped. Throws when the reply is not JSON.
        /// </summary>
        public static List<Annotation> Parse(string json, IEnumerable<AnnotationSource> sources)
        {
            var known  = sources?.Where(s => s is object).ToList() ?? new List<AnnotationSource>();
            var result = new List<Annotation>();
            if (string.IsNullOrWhiteSpace(json)) return result;

            // JSON.parse gives untyped objects: each claim crosses into C# as plain values.
            Script.Write(@"(() => {
                var d = JSON.parse({0}), claims = Array.isArray(d) ? d : (d && d.claims) || [];
                claims.forEach(c => {
                    if (!c) return;
                    var text = v => v == null ? '' : String(v);
                    {1}(Number(c.sentence) || 0, text(c.quote), (Array.isArray(c.sources) ? c.sources : []).map(text).join('\n'), text(c.verdict), text(c.note));
                });
            })()", json, (Action<int, string, string, string, string>)((sentence, quote, ids, verdict, note) =>
            {
                if (sentence <= 0 && string.IsNullOrWhiteSpace(quote)) return;

                var a = new Annotation(Math.Max(0, sentence), string.IsNullOrWhiteSpace(quote) ? null : quote)
                {
                    Verdict = AnnotatedMarkdownText.ParseVerdict(verdict),
                    Note    = string.IsNullOrWhiteSpace(note) ? null : note
                };
                foreach (var id in ids.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    var source = AnnotatedMarkdownText.FindSource(known, id.Trim());
                    if (source is object && !a.Sources.Contains(source)) a.Sources.Add(source);
                }
                result.Add(a);
            }));

            return result;
        }
    }
}
