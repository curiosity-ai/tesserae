using System;
using System.Collections.Generic;
using System.Text;

namespace Tesserae
{
    /// <summary>The text side of <see cref="AnnotatedMarkdown"/>, with no DOM in it: folding text for quote matching, and splitting sentences.</summary>
    internal static class AnnotatedMarkdownText
    {
        internal static AnnotationVerdict ParseVerdict(string value)
        {
            var v = (value ?? "").Trim().ToLowerInvariant().Replace("-", "").Replace("_", "").Replace(" ", "");
            switch (v)
            {
                case "supported":    return AnnotationVerdict.Supported;
                case "notsupported":
                case "unsupported":  return AnnotationVerdict.NotSupported;
                case "contradicted": return AnnotationVerdict.Contradicted;
                default:             return AnnotationVerdict.None;
            }
        }

        /// <summary>A source by its id, else by its number in the list (from 1).</summary>
        internal static AnnotationSource FindSource(IReadOnlyList<AnnotationSource> sources, string reference)
        {
            if (sources == null || string.IsNullOrEmpty(reference)) return null;
            foreach (var s in sources) if (s != null && s.Id == reference) return s;
            if (int.TryParse(reference, out var n) && n >= 1 && n <= sources.Count) return sources[n - 1];
            return null;
        }

        /// <summary>
        /// Folds <paramref name="text"/> for matching (lowercase, no diacritics, one space for any whitespace run, straight
        /// quotes and plain hyphens) and returns, for each folded character, the index it came from. With
        /// <paramref name="lettersOnly"/> everything but letters, digits and spaces is dropped, for a second, looser try.
        /// </summary>
        internal static string Fold(string text, bool lettersOnly, out List<int> map)
        {
            map = new List<int>();
            var sb       = new StringBuilder();
            bool pending = false;
            int pendingAt = 0;

            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (char.IsWhiteSpace(c))
                {
                    if (!pending) pendingAt = i;
                    pending = sb.Length > 0;
                    continue;
                }

                var folded = FoldChar(c);
                if (lettersOnly && !char.IsLetterOrDigit(folded))
                {
                    if (!pending) pendingAt = i;
                    pending = sb.Length > 0;
                    continue;
                }

                if (pending)
                {
                    sb.Append(' ');
                    map.Add(pendingAt);
                    pending = false;
                }
                sb.Append(folded);
                map.Add(i);
            }

            return sb.ToString();
        }

        private static char FoldChar(char c)
        {
            switch (c)
            {
                case '‘': case '’': case '‚': case '′': return '\'';
                case '“': case '”': case '„': case '″': return '"';
                case '‐': case '‑': case '‒': case '–': case '—': case '―': case '−': return '-';
                case ' ': return ' ';
            }

            if (c < 128) return char.ToLower(c);

            // NFD splits a letter from its accents; the accents (U+0300 to U+036F) are dropped.
            var stripped = Transpose.Script.Write<string>("{0}.normalize('NFD').replace(/[\\u0300-\\u036f]/g, '').toLowerCase()", c.ToString());
            return string.IsNullOrEmpty(stripped) ? c : stripped[0];
        }

        private static readonly HashSet<string> Abbreviations = new HashSet<string>(new[]
        {
            "e.g", "i.e", "etc", "vs", "mr", "mrs", "ms", "dr", "prof", "st", "no", "fig", "approx", "cf", "al", "inc", "ltd", "jr", "sr", "u.s", "u.k"
        });

        /// <summary>The sentences of one block of plain text, as <c>[start, end)</c> ranges relative to <paramref name="text"/>.</summary>
        internal static List<Tuple<int, int>> SplitSentences(string text)
        {
            var ranges = new List<Tuple<int, int>>();
            int start  = 0;

            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c != '.' && c != '!' && c != '?' && c != '…') continue;

                int end = i + 1;
                while (end < text.Length && (text[end] == '.' || text[end] == '!' || text[end] == '?' || text[end] == '"' || text[end] == '\'' || text[end] == ')' || text[end] == ']' || text[end] == '”' || text[end] == '’')) end++;
                if (end < text.Length && !char.IsWhiteSpace(text[end])) continue;

                if (c == '.')
                {
                    int w = i;
                    while (w > start && !char.IsWhiteSpace(text[w - 1])) w--;
                    var word = text.Substring(w, i - w).ToLowerInvariant().TrimStart('(', '"', '\'');
                    if (Abbreviations.Contains(word) || (word.Length == 1 && char.IsLetter(word[0]))) continue;
                }

                AddSentence(text, start, end, ranges);
                start = end;
                i     = end - 1;
            }

            AddSentence(text, start, text.Length, ranges);
            return ranges;
        }

        private static void AddSentence(string text, int start, int end, List<Tuple<int, int>> ranges)
        {
            while (start < end && char.IsWhiteSpace(text[start])) start++;
            while (end > start && char.IsWhiteSpace(text[end - 1])) end--;
            if (end > start) ranges.Add(Tuple.Create(start, end));
        }
    }
}
