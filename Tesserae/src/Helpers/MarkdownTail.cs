using System.Collections.Generic;
using System.Text;
using Transpose;
using Transpose.Core;

namespace Tesserae
{
    /// <summary>
    /// Completes, or holds back, whatever a Markdown source that is still being written ends inside, so it draws the
    /// way it will once the rest has arrived: <c>**bo</c> is bold already, a half-typed link shows its text, and a
    /// list marker with no item yet shows nothing. Without it every one of them is on screen as raw syntax for a few
    /// frames and then jumps into its final form.
    /// </summary>
    /// <remarks>
    /// It is only ever a guess about the last paragraph, for a source that is still growing; the finished source is
    /// rendered as written. It closes what is clearly open and leaves alone what may be prose (<c>2 * 3</c>,
    /// <c>snake_case</c>, <c>*.cs</c>).
    /// </remarks>
    internal static class MarkdownTail
    {
        //A line that opens or closes a fence, in whatever quotes and list items hold it: 1 the item markers, 2 the fence, 3 the rest.
        private static readonly es5.RegExp _fence = new es5.RegExp(@"^[ \t>]*((?:(?:[-*+]|\d+[.)])[ \t]+)*)(`{3,}|~{3,})(.*)$");

        //A line that is so far only the marker of the block it will open: "-", "1.", "##", ">", "- [ ]", "--".
        private static readonly es5.RegExp _bareMarker = new es5.RegExp(@"^[ \t>]*(?:(?:[-*+]|\d{1,9}[.)])[ \t]+\[[ xX]?\]?|[-*+=_]+|#{1,6}|\d{1,9}[.)]?|`{1,2}|~{1,2}|>)?[ \t]*$");

        //The start of a line that an inline construct of the line above cannot reach into.
        private static readonly es5.RegExp _blockStart = new es5.RegExp(@"^[ \t>]*(?:[-*+][ \t]|\d{1,9}[.)][ \t]|#{1,6}[ \t])");

        private static readonly es5.RegExp _heading      = new es5.RegExp(@"^[ \t>]*#{1,6}[ \t]");
        private static readonly es5.RegExp _delimiterRow = new es5.RegExp(@"^[ \t>]*\|?[ \t]*:?-+:?[ \t]*(?:\|[ \t]*:?-+:?[ \t]*)*\|?[ \t]*$");

        //A tag that ends the line unfinished: attributes with values, and at most one that is half-typed. "a <b then c" is none.
        private static readonly es5.RegExp _partialTag = new es5.RegExp(
            @"<(?:/?(?:[a-zA-Z][\w-]*(?:\s+[^\s""'=<>`]+=(?:""[^""]*""|'[^']*'|[^\s""'=<>`]+))*(?:\s+[^\s""'=<>`]*(?:=(?:""[^""]*|'[^']*|[^\s""'=<>`]*))?)?)?|[a-zA-Z][a-zA-Z+.-]*:[^\s<>]*)$");

        private static readonly es5.RegExp _punctuation = new es5.RegExp(@"[\p{P}\p{S}]", "u");

        /// <summary>Completes the end of <paramref name="text"/>.</summary>
        /// <param name="text">The source so far, with <c>\n</c> line breaks.</param>
        /// <param name="insideFence">Whether it ends inside a fenced code block that has not been closed.</param>
        internal static string Complete(string text, out bool insideFence)
        {
            insideFence = false;

            if (string.IsNullOrEmpty(text)) return string.Empty;

            var fence = FindOpenFence(text, out var afterLastFence);

            if (fence.Length > 0)
            {
                insideFence = true;
                return HoldBackPartialFenceLine(text, fence);
            }

            return CompleteProse(text, afterLastFence);
        }

        //The fence the text ends inside ("" for none), and where the prose after the last closed one starts.
        private static string FindOpenFence(string text, out int afterLastFence)
        {
            var open       = string.Empty;
            var lineStart  = 0;
            afterLastFence = 0;

            //Only the lines around a run of fence characters are looked at; most of a reply has none.
            while (lineStart < text.Length)
            {
                var ticks  = text.IndexOf("```", lineStart);
                var tildes = text.IndexOf("~~~", lineStart);
                var next   = ticks < 0 ? tildes : (tildes < 0 ? ticks : System.Math.Min(ticks, tildes));

                if (next < 0) break;

                lineStart = StartOfLine(text, next);
                var end   = text.IndexOf('\n', next);
                if (end < 0) end = text.Length;

                var match = _fence.exec(text.Substring(lineStart, end - lineStart));

                if (match is object)
                {
                    var markers = Group(match, 1);
                    var run     = Group(match, 2);
                    var rest    = Group(match, 3);

                    if (open.Length == 0)
                    {
                        //Backticks after the opening run make it a code span on one line, not a fence.
                        if (run[0] == '~' || rest.IndexOf('`') < 0) open = run;
                    }
                    else if (markers.Length == 0 && run[0] == open[0] && run.Length >= open.Length && rest.Trim().Length == 0)
                    {
                        open           = string.Empty;
                        afterLastFence = System.Math.Min(end + 1, text.Length);
                    }
                }

                lineStart = end + 1;
            }

            return open;
        }

        //The opening line until it is whole (its language is still being typed, and "mer" is not "mermaid"), and a
        //closing run that is not one yet.
        private static string HoldBackPartialFenceLine(string text, string fence)
        {
            var start = StartOfLine(text, text.Length);
            var line  = text.Substring(start);

            if (_fence.test(line)) return text.Substring(0, start);

            var trimmed = line.Trim();

            return trimmed.Length > 0 && trimmed.Length < fence.Length && trimmed.Trim(fence[0]).Length == 0
                ? text.Substring(0, start)
                : text;
        }

        private static string CompleteProse(string text, int from)
        {
            var lastLine = StartOfLine(text, text.Length);
            var line     = text.Substring(lastLine);

            if (line.Length > 0)
            {
                if (_bareMarker.test(line)) return lastLine > from ? CompleteProse(text.Substring(0, lastLine), from) : text.Substring(0, lastLine);

                if (IsPartialTableRow(text, from, lastLine, line)) return HoldBackTableHeader(text.Substring(0, lastLine), from);
            }
            else
            {
                var held = HoldBackTableHeader(text, from);
                if (held.Length < text.Length) return held;
            }

            var start = StartOfParagraph(text, from, out var isTable);

            if (isTable) return text; //whole rows only: a marker added at the end of the text would land outside the last cell

            var paragraph = text.Substring(start);
            var trimmed   = paragraph.TrimEnd();

            if (trimmed.Length == 0) return text;

            //A heading is one line, so one that has ended has nothing left to arrive.
            if (trimmed.IndexOf('\n') < 0 && trimmed.Length < paragraph.Length && paragraph.IndexOf('\n') >= 0 && _heading.test(trimmed)) return text;

            //What is added goes before the white space the text stops at: "**" after a space closes nothing.
            var completed = CompleteInline(trimmed);

            if (completed == trimmed) return text;

            //Holding back an image or a link can leave the marker of its line behind, with nothing after it.
            var completedLine = StartOfLine(completed, completed.Length);
            if (completed.Length < trimmed.Length && completed.Length > completedLine && _bareMarker.test(completed.Substring(completedLine)))
            {
                return text.Substring(0, start) + completed.Substring(0, completedLine);
            }

            return text.Substring(0, start) + completed + paragraph.Substring(trimmed.Length);
        }

        //The header of a table is a line of pipes until the row of dashes under it is there. Only one alone on the last
        //line is waited for: whatever else follows it, it was text.
        private static string HoldBackTableHeader(string text, int from)
        {
            if (text.Length - 1 <= from) return text;

            var start = System.Math.Max(from, StartOfLine(text, text.Length - 1));
            var line  = text.Substring(start, text.Length - 1 - start);

            if (!line.TrimStart().StartsWith("|") || _delimiterRow.test(line)) return text;

            if (start > from)
            {
                var aboveStart = StartOfLine(text, start - 1);
                if (text.Substring(aboveStart, start - 1 - aboveStart).TrimStart().StartsWith("|")) return text;
            }

            return text.Substring(0, start);
        }

        //A row of a table that is still being typed, or the row of dashes under its header.
        private static bool IsPartialTableRow(string text, int from, int lastLine, string line)
        {
            var startsWithPipe = line.TrimStart().StartsWith("|");

            if (lastLine <= from) return startsWithPipe;

            var aboveStart = StartOfLine(text, lastLine - 1);
            var above      = text.Substring(aboveStart, lastLine - 1 - aboveStart);

            if (startsWithPipe) return true;

            //The dashes of a header with no outer pipes, "a | b".
            return above.IndexOf('|') >= 0 && !_delimiterRow.test(above) && _delimiterRow.test(line);
        }

        //Where the last paragraph starts: after a blank line, or at the last line that starts a list item or a heading.
        private static int StartOfParagraph(string text, int from, out bool isTable)
        {
            isTable = false;

            var end = text.Length;
            while (end > from && text[end - 1] == '\n') end--;

            var at = StartOfLine(text, end);

            while (at > from)
            {
                var lineEnd = text.IndexOf('\n', at);
                if (lineEnd < 0) lineEnd = text.Length;

                var line = text.Substring(at, lineEnd - at);

                if (line.IndexOf('|') >= 0 && line.IndexOf('-') >= 0 && _delimiterRow.test(line))
                {
                    isTable = true;
                    return at;
                }

                if (line.Trim().Length == 0) return System.Math.Min(lineEnd + 1, text.Length);
                if (_blockStart.test(line)) return at;

                at = StartOfLine(text, at - 1);
            }

            return System.Math.Max(at, from);
        }

        //An open run of emphasis: where it is, what it is made of, how much of it is still to be closed.
        private sealed class Run
        {
            public int  At;
            public char Mark;
            public int  Length;
            public bool CanClose;
            public bool Completes;
        }

        private static string CompleteInline(string text)
        {
            var open = new List<Run>();
            var i    = 0;

            while (i < text.Length)
            {
                var c = text[i];

                switch (c)
                {
                    case '\\':
                    {
                        if (i == text.Length - 1) return CompleteInline(text.Substring(0, i).TrimEnd());
                        i += 2;
                        break;
                    }
                    case '`':
                    {
                        var length = RunLength(text, i);
                        var close  = FindCodeEnd(text, i + length, length);

                        if (close < 0) return CompleteCode(text, i, length, open);

                        i = close + length;
                        break;
                    }
                    case '<':
                    {
                        if (_partialTag.test(text.Substring(i))) return CompleteInline(text.Substring(0, i).TrimEnd());

                        //A whole tag or address is stepped over: a "_" in it is no emphasis.
                        var end = i + 1 < text.Length && (char.IsLetter(text[i + 1]) || text[i + 1] == '/') ? text.IndexOf('>', i) : -1;
                        i       = end < 0 ? i + 1 : end + 1;
                        break;
                    }
                    case '[':
                    {
                        var isImage = i > 0 && text[i - 1] == '!' && !(i > 1 && text[i - 2] == '\\');
                        var close   = FindClosing(text, i, '[', ']');

                        if (close < 0)
                        {
                            if (isImage) return CompleteInline(text.Substring(0, i - 1).TrimEnd());

                            //A picture that is a link: the picture, until the link around it is there.
                            if (StartsWithAt(text, i + 1, "![")) { text = text.Remove(i, 1); break; }

                            i++;
                            break;
                        }

                        if (close == text.Length - 1 && isImage) return CompleteInline(text.Substring(0, i - 1).TrimEnd());

                        if (close + 1 < text.Length && text[close + 1] == '(')
                        {
                            var addressEnd = FindClosing(text, close + 1, '(', ')');

                            if (addressEnd < 0)
                            {
                                if (isImage) return CompleteInline(text.Substring(0, i - 1).TrimEnd());

                                //Its text now, the link when its address is whole.
                                text = text.Substring(0, i) + text.Substring(i + 1, close - i - 1);
                                break;
                            }

                            //Nothing in a link that is whole is left open by it.
                            i = addressEnd + 1;
                            break;
                        }

                        i++;
                        break;
                    }
                    case '*':
                    case '_':
                    case '~':
                    {
                        var length = RunLength(text, i);

                        if (i + length == text.Length)
                        {
                            //The end of the text: a closing run that may still be growing, or an opening one with nothing in it yet.
                            return CloseAtEnd(text, i, c, length, open);
                        }

                        Emphasis(text, i, c, length, open);
                        i += length;
                        break;
                    }
                    default:
                    {
                        i++;
                        break;
                    }
                }
            }

            return text + ClosersOf(open);
        }

        //The code span the text ends inside. What it holds is code, so nothing after its opening run is looked at.
        private static string CompleteCode(string text, int at, int length, List<Run> open)
        {
            var content = text.Substring(at + length);

            //A closing run that is still growing: "``a`" is one short.
            var trimmed = length > 1 ? content.TrimEnd('`') : content;

            if (trimmed.Trim().Length == 0) return CompleteInline(text.Substring(0, at).TrimEnd());

            return text.Substring(0, at + length) + trimmed + new string('`', length) + ClosersOf(open);
        }

        //The flanking rules of CommonMark: whether a run can open emphasis, close it, or both.
        private static void Emphasis(string text, int at, char mark, int length, List<Run> open)
        {
            var before = at == 0 ? ' ' : text[at - 1];
            var after  = text[at + length];

            var spaceBefore       = char.IsWhiteSpace(before);
            var spaceAfter        = char.IsWhiteSpace(after);
            var punctuationBefore = _punctuation.test(before.ToString());
            var punctuationAfter  = _punctuation.test(after.ToString());

            var left  = !spaceAfter  && (!punctuationAfter  || spaceBefore || punctuationBefore);
            var right = !spaceBefore && (!punctuationBefore || spaceAfter  || punctuationAfter);

            var canOpen  = mark == '_' ? left  && (!right || punctuationBefore) : left;
            var canClose = mark == '_' ? right && (!left  || punctuationAfter)  : right;

            if (mark == '~' && length != 2) return;

            if (canClose) length = Close(mark, length, canOpen, open);

            if (length > 0 && canOpen)
            {
                open.Add(new Run
                {
                    At        = at,
                    Mark      = mark,
                    Length    = length,
                    CanClose  = canClose,
                    Completes = LooksLikeEmphasis(mark, length, before, after),
                });
            }
        }

        //Closing is certain once a run closes; completing one that is only open is a guess. "*.cs", "2*3" and
        //"src/**/x" open emphasis by the rules, and are nearly always themselves.
        private static bool LooksLikeEmphasis(char mark, int length, char before, char after)
        {
            if (mark == '~') return true;
            if (length > 1) return after != '/' && before != '/';

            return !char.IsLetterOrDigit(before) && "./,:;)=<>|&%!?-+".IndexOf(after) < 0;
        }

        //Closes what it can of the open runs with length characters of mark, and answers how many are left.
        private static int Close(char mark, int length, bool canOpen, List<Run> open)
        {
            for (var k = open.Count - 1; k >= 0 && length > 0; k--)
            {
                var run = open[k];

                if (run.Mark != mark) continue;
                if ((run.CanClose || canOpen) && (run.Length + length) % 3 == 0 && !(run.Length % 3 == 0 && length % 3 == 0)) continue;

                while (length > 0 && run.Length > 0)
                {
                    var used    = length >= 2 && run.Length >= 2 ? 2 : 1;
                    length     -= used;
                    run.Length -= used;
                }

                //What was opened inside it and never closed is text.
                open.RemoveRange(run.Length == 0 ? k : k + 1, open.Count - (run.Length == 0 ? k : k + 1));
            }

            return length;
        }

        private static string CloseAtEnd(string text, int at, char mark, int length, List<Run> open)
        {
            var spaceBefore = at == 0 || char.IsWhiteSpace(text[at - 1]);

            if (!spaceBefore)
            {
                Run innermost = null;

                for (var k = open.Count - 1; k >= 0 && innermost is null; k--)
                {
                    if (open[k].Mark == mark) innermost = open[k];
                }

                //"*2*" and "**.NET**" were typed as emphasis after all, whatever they looked like when they opened.
                if (innermost is object) innermost.Completes = true;

                if (innermost is object && length >= innermost.Length)
                {
                    var left = Close(mark, length, false, open);
                    if (left < length) return text.Substring(0, text.Length - left) + ClosersOf(open);
                }
            }

            //Shorter than what it closes, so there is more of it to come; or it opens something not there yet.
            var kept = text.Substring(0, at);

            return spaceBefore ? CompleteInline(kept.TrimEnd()) : kept + ClosersOf(open);
        }

        private static string ClosersOf(List<Run> open)
        {
            var closers = new StringBuilder();

            for (var k = open.Count - 1; k >= 0; k--)
            {
                if (open[k].Completes) closers.Append(new string(open[k].Mark, open[k].Length));
            }

            return closers.ToString();
        }

        private static int RunLength(string text, int at)
        {
            var end = at;
            while (end < text.Length && text[end] == text[at]) end++;
            return end - at;
        }

        private static int FindCodeEnd(string text, int from, int length)
        {
            for (var i = text.IndexOf('`', from); i >= 0; i = text.IndexOf('`', i))
            {
                var run = RunLength(text, i);
                if (run == length) return i;
                i += run;
                if (i >= text.Length) break;
            }

            return -1;
        }

        //The bracket that closes the one at "at", over escapes, code spans and pairs of the same kind.
        private static int FindClosing(string text, int at, char opening, char closing)
        {
            var depth = 0;

            for (var i = at; i < text.Length; i++)
            {
                var c = text[i];

                if (c == '\\') { i++; continue; }

                if (c == '`' && opening == '[')
                {
                    var run = RunLength(text, i);
                    var end = FindCodeEnd(text, i + run, run);
                    if (end < 0) return -1;
                    i = end + run - 1;
                    continue;
                }

                if (c == opening) depth++;
                else if (c == closing && --depth == 0) return i;
            }

            return -1;
        }

        private static bool StartsWithAt(string text, int at, string value) => at + value.Length <= text.Length && text.Substring(at, value.Length) == value;

        //The start of the line that holds the character before "end".
        private static int StartOfLine(string text, int end) => end <= 0 ? 0 : text.LastIndexOf('\n', end - 1) + 1;

        private static string Group(es5.RegExpExecArray match, int index) => Script.Write<string>("({0}[{1}] || '')", match, index);
    }
}
