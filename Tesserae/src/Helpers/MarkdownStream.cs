using System;
using System.Collections.Generic;
using System.Text;
using Transpose;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// Renders a Markdown source that grows into an element, a top-level block at a time: a new chunk is parsed,
    /// sanitized and laid out for the block it lands in, and everything above that block is left alone. The cost of a
    /// chunk is the cost of the block being written, however long the reply already is.
    /// </summary>
    /// <remarks>
    /// The blocks are drawn straight into the element, with nothing around them, so the result is the DOM one render of
    /// the whole source makes. <see cref="Finish"/> checks that it really is.
    /// </remarks>
    internal sealed class MarkdownStream
    {
        /// <summary>One top-level block: its source, the HTML it became, and how many children of the element it is.</summary>
        private sealed class Block
        {
            public string   Source;
            public int      At;
            public object[] Tokens;
            public string   Html;
            public int      Nodes;
            public bool     IsOpenFence;
        }

        private readonly HTMLElement                  _root;
        private readonly Func<object[], string>       _convert;
        private readonly Action<HTMLElement, bool>    _decorate;
        private readonly Action<HTMLElement>          _release;

        private List<Block> _blocks         = new List<Block>();
        private string      _settledText    = string.Empty; //the source of the blocks nothing that is still to come can change
        private int         _settledBlocks;
        private string      _links          = string.Empty; //the link definitions the blocks were drawn with

        /// <param name="root">The element to draw into. It is emptied.</param>
        /// <param name="convert">The sanitized HTML of some tokens.</param>
        /// <param name="decorate">
        /// Completes the freshly rendered blocks before they reach the page: buttons, diagrams, charts, the caller's own
        /// pass. Told whether the last of them is a fence that is still being written, which is not to be drawn yet.
        /// </param>
        /// <param name="release">Lets go of what <paramref name="decorate"/> left in an element that is about to be dropped.</param>
        public MarkdownStream(HTMLElement root, Func<object[], string> convert, Action<HTMLElement, bool> decorate, Action<HTMLElement> release)
        {
            _root     = root;
            _convert  = convert;
            _decorate = decorate;
            _release  = release;

            Clear();
        }

        /// <summary>Draws <paramref name="text"/>, the whole source so far, over what is drawn of the source before it.</summary>
        /// <param name="text">The source, with <c>\n</c> line breaks.</param>
        /// <param name="animated">Whether what is new fades in.</param>
        /// <param name="isFinal">Whether the source is complete, so its end is rendered as written.</param>
        public void Update(string text, bool animated, bool isFinal = false)
        {
            //Something else changed the element's children: what is known of it no longer holds.
            if (_root.childNodes.length != CountNodes(_blocks.Count)) Clear();

            if (text.Length < _settledText.Length || text.Substring(0, _settledText.Length) != _settledText) Unsettle();

            var next = Read(text, isFinal, out var links);

            //A definition applies to what is above it too, so the blocks that are settled are read again with it.
            if (links != _links && _settledBlocks > 0)
            {
                Unsettle();
                next = Read(text, isFinal, out links);
            }

            var linksChanged = links != _links;
            _links           = links;

            Draw(next, linksChanged, animated);

            //A document that defines links is read whole every time: any block may refer to one.
            if (links.Length == 0 && !isFinal) Settle(text);
        }

        /// <summary>
        /// Draws the finished source. When what was drawn block by block is not what one render of the whole gives
        /// (<paramref name="html"/>), answers false: the element has to be rendered from that instead.
        /// </summary>
        public bool Finish(string text, string html, bool animated)
        {
            Update(text, animated, isFinal: true);

            var drawn = new StringBuilder();
            foreach (var block in _blocks) drawn.Append(block.Html);

            return drawn.ToString() == html.TrimEnd('\n');
        }

        /// <summary>Forgets and removes everything drawn, so the next update draws all of it anew.</summary>
        public void Clear()
        {
            _release(_root);
            _root.innerHTML = string.Empty;
            _blocks         = new List<Block>();
            _links          = string.Empty;
            Unsettle();
        }

        private void Unsettle()
        {
            _settledText   = string.Empty;
            _settledBlocks = 0;
        }

        //The blocks of the source after the settled part. Their positions are in the whole of it.
        private List<Block> Read(string text, bool isFinal, out string links)
        {
            var from        = _settledText.Length;
            var tail        = text.Substring(from);
            var insideFence = false;

            if (!isFinal) tail = MarkdownTail.Complete(tail, out insideFence);

            var lexed  = Markdown.Lex(tail);
            var tokens = lexed.As<object[]>();
            var blocks = new List<Block>();
            var at     = from;
            var depth  = 0;     //HTML elements the block has opened and not closed
            var isText = false;

            Block block = null;

            foreach (var token in tokens)
            {
                var type = Script.Write<string>("{0}.type", token);
                var raw  = Script.Write<string>("{0}.raw", token);

                if (type == "space")
                {
                    if (block is object && depth > 0) Extend(block, token, raw);
                }
                else
                {
                    //<details> and what is in it are separate tokens, but one element. So is a run of loose text one paragraph.
                    if (block is object && (depth > 0 || (isText && type == "text")))
                    {
                        Extend(block, token, raw);
                    }
                    else
                    {
                        block = new Block { At = at, Source = raw, Tokens = new[] { token } };
                        blocks.Add(block);
                    }

                    if (type == "html") depth = Math.Max(0, depth + OpenElements(raw));

                    isText = type == "text";
                }

                at += raw.Length;
            }

            if (insideFence && blocks.Count > 0) blocks[blocks.Count - 1].IsOpenFence = true;

            links = Script.Write<string>("(Object.keys({0}.links).length ? JSON.stringify({0}.links) : '')", lexed);

            return blocks;
        }

        private static void Extend(Block block, object token, string raw)
        {
            block.Source += raw;
            Script.Write("{0}.push({1})", block.Tokens, token);
        }

        //How many more elements an HTML block opens than it closes.
        private static int OpenElements(string html) => Script.Write<int>(
            "(function (s) { var n = 0, m, r = /<!--[^]*?(?:-->|$)|<(\\/?)([a-zA-Z][\\w-]*)(?:\"[^\"]*\"|'[^']*'|[^'\">])*>/g, v = /^(?:area|base|br|col|embed|hr|img|input|link|meta|param|source|track|wbr)$/i;"
          + " while ((m = r.exec(s))) { if (m[2] && !v.test(m[2]) && !/\\/>$/.test(m[0])) n += m[1] ? -1 : 1; } return n; })({0})", html);

        private void Draw(List<Block> next, bool linksChanged, bool animated)
        {
            var blocks = _blocks.GetRange(0, _settledBlocks);
            var node   = CountNodes(_settledBlocks);

            for (var i = 0; i < next.Count; i++)
            {
                var block = next[i];
                var drawn = _settledBlocks + i < _blocks.Count ? _blocks[_settledBlocks + i] : null;

                blocks.Add(block);

                //A line break more at its end is no change.
                var isSame = drawn is object && drawn.IsOpenFence == block.IsOpenFence && drawn.Source.TrimEnd('\n') == block.Source.TrimEnd('\n');

                if (isSame && !(linksChanged && block.Source.IndexOf('[') >= 0))
                {
                    block.Html = drawn.Html;
                }
                else
                {
                    block.Html = _convert(block.Tokens).TrimEnd('\n');
                    isSame     = drawn is object && drawn.IsOpenFence == block.IsOpenFence && drawn.Html == block.Html;
                }

                block.Tokens = null;
                block.Nodes  = isSame ? drawn.Nodes : Put(block, node, drawn?.Nodes ?? 0, animated);
                node        += block.Nodes;
            }

            while (_root.childNodes.length > node)
            {
                Remove(node);
            }

            _blocks = blocks;
        }

        //Draws a block over the nodes of the one that was there, and answers how many nodes it is.
        private int Put(Block block, int at, int count, bool animated)
        {
            var fresh = Div(Att("tss-markdown"));
            fresh.style.whiteSpace = "break-spaces";
            fresh.innerHTML        = block.Html;

            _decorate(fresh, block.IsOpenFence);

            //A drawing is not patched into another: it is told to stop, and the new one takes its place. Nor is a code
            //block a diagram will take the place of once its library has loaded: that very element is what it looks for.
            if (HasDrawing(at, count) || fresh.querySelector(".tss-mermaid") is object || (!block.IsOpenFence && fresh.querySelector(MarkdownDiagrams.Fences) is object))
            {
                for (; count > 0; count--) Remove(at);
            }

            var others = (int)_root.childNodes.length - count;

            DeltaComponent.PatchChildren(_root, at, count, fresh, animated);

            return (int)_root.childNodes.length - others;
        }

        private bool HasDrawing(int at, int count)
        {
            for (var i = at; i < at + count; i++)
            {
                if (_root.childNodes[(uint)i].As<Node>() is HTMLElement element && (element.matches(".tss-mermaid") || element.querySelector(".tss-mermaid") is object)) return true;
            }

            return false;
        }

        private void Remove(int at)
        {
            var node = _root.childNodes[(uint)at].As<Node>();

            _root.removeChild(node);

            //Off the page and inside something, since what is let go of is looked for below an element
            if (node is HTMLElement) _release(Div(Att(), node.As<HTMLElement>()));
        }

        private int CountNodes(int blocks)
        {
            var count = 0;
            for (var i = 0; i < blocks; i++) count += _blocks[i].Nodes;
            return count;
        }

        //Everything above the last block is final once the first line of that block is whole. Before that the line can
        //still turn out to belong to the block above ("2" into "2. next item", "--" into the underline of a heading).
        private void Settle(string text)
        {
            var last = _blocks.Count - 1;

            if (last > _settledBlocks && text.IndexOf('\n', _blocks[last].At) < 0) last--;
            if (last <= _settledBlocks) return;

            //The lexer changes a source only in ways the blocks above cannot contain once they are whole, but a
            //position that does not hold would cut the text in the wrong place, so it is checked.
            var at = _blocks[last].At;
            if (text.Substring(at, Math.Min(8, text.Length - at)) != _blocks[last].Source.Substring(0, Math.Min(8, Math.Min(text.Length - at, _blocks[last].Source.Length)))) return;

            _settledText   = text.Substring(0, at);
            _settledBlocks = last;
        }
    }
}
