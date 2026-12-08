using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Tesserae
{
    /// <summary>
    /// The text side of <see cref="AnnotatedMarkdown"/>, with no DOM in it: reading a rewrite's tags and markers,
    /// aligning a rewrite to the text it rewrote, folding text for quote matching, and splitting sentences.
    /// </summary>
    internal static class AnnotatedMarkdownText
    {
        // Private-use characters survive marked and DOMPurify as plain text, so a place marked in the Markdown source
        // with them can be found in the rendered DOM: START id END opens a range, CLOSE id END closes it, POINT id END
        // is a point. The id is decimal digits.
        internal const char MARK_START = '';
        internal const char MARK_CLOSE = '';
        internal const char MARK_POINT = '';
        internal const char MARK_END   = '';

        internal static bool IsMarkChar(char c) => c >= MARK_START && c <= MARK_END;

        internal static string Mark(char kind, int id) => kind.ToString() + id.ToString() + MARK_END.ToString();

        /// <summary>A tag or marker read out of a rewrite: a range (<c>&lt;cite&gt;</c>) or a point (<c>[n]</c>), in clean-text positions.</summary>
        internal sealed class RewriteTag
        {
            public int                    Start;
            public int                    End;
            public bool                   IsPoint;
            public List<AnnotationSource> Sources = new List<AnnotationSource>();
            public string                 Note;
            public AnnotationVerdict      Verdict;
            public BadgeTone?             Tone;
        }

        /// <summary>
        /// Strips the <c>&lt;cite …&gt;…&lt;/cite&gt;</c> tags and <c>[n]</c> markers out of <paramref name="text"/> and returns
        /// where they were, in positions of the stripped text. Nothing inside a fenced code block is read as a tag.
        /// </summary>
        internal static string ParseRewrite(string text, IReadOnlyList<AnnotationSource> sources, List<RewriteTag> tags)
        {
            text = text ?? "";
            var clean    = new StringBuilder();
            var open     = new List<RewriteTag>();
            var fences   = FenceRanges(text);
            int lastMark = -1; // the position in `text` right after the last [n] marker, so [1][2] reads as two markers

            int i = 0;
            while (i < text.Length)
            {
                var fence = fences.FirstOrDefault(f => i >= f.Item1 && i < f.Item2);
                if (fence != null)
                {
                    clean.Append(text.Substring(i, fence.Item2 - i));
                    i = fence.Item2;
                    continue;
                }

                char c = text[i];

                if (c == '<' && StartsWithIgnoreCase(text, i, "<cite"))
                {
                    int close = text.IndexOf('>', i);
                    if (close > 0 && (i + 5 == close || char.IsWhiteSpace(text[i + 5]) || text[i + 5] == '/'))
                    {
                        var tag = new RewriteTag { Start = clean.Length };
                        ReadCiteAttributes(text.Substring(i + 5, close - i - 5), sources, tag);
                        open.Add(tag);
                        i = close + 1;
                        continue;
                    }
                }

                if (c == '<' && StartsWithIgnoreCase(text, i, "</cite>"))
                {
                    if (open.Count > 0)
                    {
                        var tag = open[open.Count - 1];
                        open.RemoveAt(open.Count - 1);
                        tag.End = clean.Length;
                        if (tag.End > tag.Start) tags.Add(tag);
                    }
                    i += 7;
                    continue;
                }

                if (c == '[' && (i == 0 || text[i - 1] != ']' || lastMark == i) && TryReadMarker(text, i, out var numbers, out var markerEnd))
                {
                    // A marker sits after the words it cites: the space an author often leaves before it belongs to the prose.
                    var tag = new RewriteTag { Start = clean.Length, End = clean.Length, IsPoint = true };
                    foreach (var n in numbers)
                    {
                        var source = FindSource(sources, n);
                        if (source != null && !tag.Sources.Contains(source)) tag.Sources.Add(source);
                    }
                    if (tag.Sources.Count > 0)
                    {
                        // " [1]" → the chip goes right after the last word, without the space.
                        while (tag.Start > 0 && clean[tag.Start - 1] == ' ' && (markerEnd >= text.Length || char.IsWhiteSpace(text[markerEnd]) || char.IsPunctuation(text[markerEnd])))
                        {
                            clean.Remove(clean.Length - 1, 1);
                            tag.Start    = tag.End = clean.Length;
                        }
                        tags.Add(tag);
                        i        = markerEnd;
                        lastMark = markerEnd;
                        continue;
                    }
                }

                clean.Append(c);
                i++;
            }

            return clean.ToString();
        }

        private static bool StartsWithIgnoreCase(string text, int index, string value)
            => index + value.Length <= text.Length && string.Equals(text.Substring(index, value.Length), value, StringComparison.OrdinalIgnoreCase);

        // [1], [1, 2], [1,2,3] - digits only, and not a link ([1](…)) or a reference definition ([1]: …).
        private static bool TryReadMarker(string text, int index, out List<string> numbers, out int end)
        {
            numbers = new List<string>();
            end     = index;
            int close = text.IndexOf(']', index);
            if (close < 0 || close - index > 40) return false;

            var inner = text.Substring(index + 1, close - index - 1);
            if (inner.Length == 0) return false;

            foreach (var part in inner.Split(','))
            {
                var p = part.Trim();
                if (p.Length == 0 || !p.All(char.IsDigit)) return false;
                numbers.Add(p);
            }

            if (close + 1 < text.Length && (text[close + 1] == '(' || text[close + 1] == ':')) return false;

            end = close + 1;
            return true;
        }

        private static void ReadCiteAttributes(string attributes, IReadOnlyList<AnnotationSource> sources, RewriteTag tag)
        {
            foreach (var (name, value) in ReadAttributes(attributes))
            {
                switch (name)
                {
                    case "source":
                    case "sources":
                    case "ref":
                    case "refs":
                    case "data-source":
                    case "data-sources":
                    case "id":
                        foreach (var part in value.Split(new[] { ',', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries))
                        {
                            var source = FindSource(sources, part.Trim().TrimStart('[').TrimEnd(']'));
                            if (source != null && !tag.Sources.Contains(source)) tag.Sources.Add(source);
                        }
                        break;
                    case "note":
                    case "title":
                        tag.Note = value;
                        break;
                    case "verdict":
                        tag.Verdict = ParseVerdict(value);
                        break;
                    case "tone":
                        tag.Tone = ParseTone(value);
                        break;
                    case "grounded":
                        if (value.Trim().ToLowerInvariant() == "false" || value.Trim() == "0" || value.Trim().ToLowerInvariant() == "no")
                        {
                            tag.Verdict = AnnotationVerdict.NotSupported;
                            tag.Tone    = BadgeTone.Danger;
                        }
                        break;
                }
            }
        }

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

        internal static BadgeTone? ParseTone(string value)
        {
            switch ((value ?? "").Trim().ToLowerInvariant())
            {
                case "neutral": return BadgeTone.Neutral;
                case "primary": return BadgeTone.Primary;
                case "success": return BadgeTone.Success;
                case "warning": return BadgeTone.Warning;
                case "danger":  return BadgeTone.Danger;
                case "info":    return BadgeTone.Info;
                case "ai":      return BadgeTone.AI;
                default:        return null;
            }
        }

        private static IEnumerable<(string, string)> ReadAttributes(string attributes)
        {
            int i = 0;
            while (i < attributes.Length)
            {
                while (i < attributes.Length && (char.IsWhiteSpace(attributes[i]) || attributes[i] == '/')) i++;
                int nameStart = i;
                while (i < attributes.Length && !char.IsWhiteSpace(attributes[i]) && attributes[i] != '=' && attributes[i] != '/') i++;
                if (i == nameStart) { i++; continue; }
                var name = attributes.Substring(nameStart, i - nameStart).ToLowerInvariant();
                while (i < attributes.Length && char.IsWhiteSpace(attributes[i])) i++;
                string value = "";
                if (i < attributes.Length && attributes[i] == '=')
                {
                    i++;
                    while (i < attributes.Length && char.IsWhiteSpace(attributes[i])) i++;
                    if (i < attributes.Length && (attributes[i] == '"' || attributes[i] == '\''))
                    {
                        char quote = attributes[i];
                        int close  = attributes.IndexOf(quote, i + 1);
                        if (close < 0) close = attributes.Length;
                        value = attributes.Substring(i + 1, close - i - 1);
                        i     = close + 1;
                    }
                    else
                    {
                        int start = i;
                        while (i < attributes.Length && !char.IsWhiteSpace(attributes[i])) i++;
                        value = attributes.Substring(start, i - start);
                    }
                }
                yield return (name, value);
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

        /// <summary>The <c>[start, end)</c> ranges of the fenced code blocks (``` or ~~~) in Markdown, fences included.</summary>
        internal static List<Tuple<int, int>> FenceRanges(string text)
        {
            var ranges    = new List<Tuple<int, int>>();
            int lineStart = 0;
            int openAt    = -1;
            string fence  = null;

            while (lineStart <= text.Length)
            {
                int lineEnd = text.IndexOf('\n', lineStart);
                if (lineEnd < 0) lineEnd = text.Length;
                var line    = text.Substring(lineStart, lineEnd - lineStart).TrimStart(' ');
                var trimmed = line.TrimStart('>', ' ');

                if (fence == null)
                {
                    if (trimmed.StartsWith("```") || trimmed.StartsWith("~~~"))
                    {
                        fence  = trimmed.Substring(0, 3);
                        openAt = lineStart;
                    }
                }
                else if (trimmed.StartsWith(fence) && trimmed.Trim().Trim(fence[0]).Length == 0)
                {
                    ranges.Add(Tuple.Create(openAt, Math.Min(text.Length, lineEnd + 1)));
                    fence = null;
                }

                if (lineEnd >= text.Length) break;
                lineStart = lineEnd + 1;
            }

            if (fence != null) ranges.Add(Tuple.Create(openAt, text.Length));
            return ranges;
        }

        /// <summary>Whitespace runs as one space, trimmed: the comparison that decides whether a rewrite kept the text.</summary>
        internal static string FoldWhitespace(string text)
        {
            var sb      = new StringBuilder();
            bool space  = false;
            foreach (var c in text ?? "")
            {
                if (char.IsWhiteSpace(c)) { space = sb.Length > 0; continue; }
                if (space) { sb.Append(' '); space = false; }
                sb.Append(c);
            }
            return sb.ToString();
        }

        private struct Token
        {
            public int    Start;
            public int    End;
            public string Folded;
        }

        private static List<Token> Tokenize(string text)
        {
            var tokens = new List<Token>();
            int i = 0;
            while (i < text.Length)
            {
                while (i < text.Length && char.IsWhiteSpace(text[i])) i++;
                int start = i;
                while (i < text.Length && !char.IsWhiteSpace(text[i])) i++;
                if (i > start) tokens.Add(new Token { Start = start, End = i, Folded = FoldToken(text.Substring(start, i - start)) });
            }
            return tokens;
        }

        // A word compares by its letters and digits, so "Europe." in a rewrite still matches "Europe," in the text:
        // a model rewriting a sentence often changes its punctuation and its Markdown emphasis, not its words.
        private static string FoldToken(string word)
        {
            var sb = new StringBuilder();
            foreach (var c in word) if (char.IsLetterOrDigit(c)) sb.Append(char.ToLower(c));
            return sb.Length > 0 ? sb.ToString() : word;
        }

        // Past this many differing words on each side the middle is not compared word by word (the table would be
        // MAX x MAX cells): it is left unmatched, and the tags in it anchor to the matched words around it or drop.
        private const int MAX_ALIGNED_TOKENS = 1200;

        /// <summary>
        /// For each word of <paramref name="from"/>, the index of the same word in <paramref name="to"/>, or -1: the
        /// longest common subsequence of the two word lists, after the common start and end are taken off.
        /// </summary>
        private static int[] AlignTokens(List<Token> from, List<Token> to)
        {
            var map = new int[from.Count];
            for (int k = 0; k < map.Length; k++) map[k] = -1;

            int head = 0;
            while (head < from.Count && head < to.Count && from[head].Folded == to[head].Folded) { map[head] = head; head++; }

            int tailFrom = from.Count - 1, tailTo = to.Count - 1;
            while (tailFrom >= head && tailTo >= head && from[tailFrom].Folded == to[tailTo].Folded) { map[tailFrom] = tailTo; tailFrom--; tailTo--; }

            int n = tailFrom - head + 1, m = tailTo - head + 1;
            if (n <= 0 || m <= 0 || n > MAX_ALIGNED_TOKENS || m > MAX_ALIGNED_TOKENS) return map;

            // lengths[i, j] = LCS of from[head+i..] and to[head+j..], in one flat array.
            int width   = m + 1;
            var lengths = new int[(n + 1) * width];
            for (int a = n - 1; a >= 0; a--)
            {
                for (int b = m - 1; b >= 0; b--)
                {
                    lengths[a * width + b] = from[head + a].Folded == to[head + b].Folded
                        ? lengths[(a + 1) * width + b + 1] + 1
                        : Math.Max(lengths[(a + 1) * width + b], lengths[a * width + b + 1]);
                }
            }

            int x = 0, y = 0;
            while (x < n && y < m)
            {
                if (from[head + x].Folded == to[head + y].Folded) { map[head + x] = head + y; x++; y++; }
                else if (lengths[(x + 1) * width + y] >= lengths[x * width + y + 1]) x++;
                else y++;
            }

            return map;
        }

        /// <summary>
        /// Moves each tag of a rewrite onto the original text: a position inside or at the edge of a word that both
        /// texts have maps onto that word; one in a changed region moves to the nearest kept word (forwards for the
        /// start of a range, backwards for its end and for a point). A range that collapses, or that kept fewer than
        /// half of its words, cannot be placed and is returned in <paramref name="unplaced"/>.
        /// </summary>
        internal static void AlignTags(string rewriteClean, string original, List<RewriteTag> tags, List<RewriteTag> unplaced)
        {
            var from = Tokenize(rewriteClean);
            var to   = Tokenize(original);
            var map  = AlignTokens(from, to);

            foreach (var tag in tags.ToArray())
            {
                int start, end;
                if (tag.IsPoint)
                {
                    start = end = MapBackward(tag.Start, from, to, map);
                }
                else
                {
                    start = MapForward(tag.Start, from, to, map);
                    end   = MapBackward(tag.End, from, to, map);

                    int inside = 0, kept = 0;
                    for (int k = 0; k < from.Count; k++)
                    {
                        if (from[k].End <= tag.Start || from[k].Start >= tag.End) continue;
                        inside++;
                        if (map[k] >= 0) kept++;
                    }
                    if (inside > 0 && kept * 2 < inside) start = end = -1;
                }

                if (start < 0 || end < 0 || (!tag.IsPoint && end <= start))
                {
                    tags.Remove(tag);
                    unplaced.Add(tag);
                    continue;
                }

                tag.Start = start;
                tag.End   = end;
            }
        }

        // Where a range starts: in or before word k → the matched word at or after k.
        private static int MapForward(int position, List<Token> from, List<Token> to, int[] map)
        {
            for (int k = 0; k < from.Count; k++)
            {
                if (from[k].End <= position) continue;
                if (map[k] >= 0)
                {
                    int offset = Math.Max(0, position - from[k].Start);
                    return Math.Min(to[map[k]].End, to[map[k]].Start + offset);
                }
                for (int j = k + 1; j < from.Count; j++) if (map[j] >= 0) return to[map[j]].Start;
                return -1;
            }
            return -1;
        }

        // Where a range ends or a point sits: in or after word k → the matched word at or before k.
        private static int MapBackward(int position, List<Token> from, List<Token> to, int[] map)
        {
            for (int k = from.Count - 1; k >= 0; k--)
            {
                if (from[k].Start >= position) continue;
                if (map[k] >= 0)
                {
                    int offset = Math.Max(0, from[k].End - position);
                    return Math.Max(to[map[k]].Start, to[map[k]].End - offset);
                }
                for (int j = k - 1; j >= 0; j--) if (map[j] >= 0) return to[map[j]].End;
                return -1;
            }
            return -1;
        }

        /// <summary>
        /// Puts the private-use marks for <paramref name="tags"/> into <paramref name="source"/>. A mark that would land
        /// at the start of a line moves past the line's block syntax (a heading's #, a list bullet, a quote's &gt;),
        /// which it would otherwise break. A tag that falls inside a fenced code block is returned in <paramref name="unplaced"/>.
        /// </summary>
        internal static string InsertMarks(string source, List<RewriteTag> tags, Dictionary<RewriteTag, int> ids, List<RewriteTag> unplaced)
        {
            var fences  = FenceRanges(source);
            var inserts = new List<Tuple<int, int, string>>(); // position, order, text

            int order = 0;
            foreach (var tag in tags)
            {
                bool inFence = fences.Any(f => (tag.Start >= f.Item1 && tag.Start < f.Item2) || (tag.End > f.Item1 && tag.End <= f.Item2));
                if (inFence)
                {
                    unplaced.Add(tag);
                    continue;
                }

                int id = ids[tag];
                if (tag.IsPoint)
                {
                    inserts.Add(Tuple.Create(SkipBlockSyntax(source, tag.Start), order++, Mark(MARK_POINT, id)));
                }
                else
                {
                    // An end mark sorts before a start mark at the same position, so touching ranges do not overlap.
                    inserts.Add(Tuple.Create(SkipBlockSyntax(source, tag.Start), 1000000 + order++, Mark(MARK_START, id)));
                    inserts.Add(Tuple.Create(tag.End, order++, Mark(MARK_CLOSE, id)));
                }
            }

            var sb   = new StringBuilder();
            int last = 0;
            foreach (var insert in inserts.OrderBy(t => t.Item1).ThenBy(t => t.Item2))
            {
                int at = Math.Max(last, Math.Min(source.Length, insert.Item1));
                sb.Append(source.Substring(last, at - last));
                sb.Append(insert.Item3);
                last = at;
            }
            sb.Append(source.Substring(last));
            return sb.ToString();
        }

        private static int SkipBlockSyntax(string source, int position)
        {
            if (position > 0 && source[position - 1] != '\n') return position;

            int i = position;
            bool moved = true;
            while (moved && i < source.Length)
            {
                moved = false;
                while (i < source.Length && (source[i] == ' ' || source[i] == '\t')) i++;

                if (i < source.Length && source[i] == '#')
                {
                    int h = i;
                    while (h < source.Length && source[h] == '#') h++;
                    if (h - i <= 6 && h < source.Length && source[h] == ' ') { i = h + 1; moved = true; continue; }
                }
                if (i < source.Length && source[i] == '>') { i++; if (i < source.Length && source[i] == ' ') i++; moved = true; continue; }
                if (i + 1 < source.Length && (source[i] == '-' || source[i] == '*' || source[i] == '+') && source[i + 1] == ' ') { i += 2; moved = true; continue; }
                if (i < source.Length && char.IsDigit(source[i]))
                {
                    int d = i;
                    while (d < source.Length && char.IsDigit(source[d])) d++;
                    if (d + 1 < source.Length && (source[d] == '.' || source[d] == ')') && source[d + 1] == ' ') { i = d + 2; moved = true; continue; }
                }
                if (i < source.Length && source[i] == '|') { i++; moved = true; continue; }
            }
            return i;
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
