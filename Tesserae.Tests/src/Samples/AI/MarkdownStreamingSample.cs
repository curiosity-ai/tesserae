using System;
using System.Collections.Generic;
using static Transpose.Core.dom;
using static Tesserae.UI;
using static Tesserae.Tests.Samples.SamplesHelper;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.AI, Order = 25, Icon = UIcons.Typewriter, Description = "A model's Markdown reply, drawn as it arrives")]
    public class MarkdownStreamingSample : IComponent, ISample
    {
        private const string Fence = "```";

        //Every construct that has an unfinished form: emphasis, code, links, lists, tables, fences, a diagram and a chart
        private static readonly string Reply = string.Join("\n", new[]
        {
            "## What changed in the release",
            "",
            "The importer is **much faster**, and *slightly* smaller: `ImportAsync` now reads the archive in **one pass** instead of ~~three~~ two. See the [migration guide](https://docs.curiosity.ai/) before you upgrade.",
            "",
            "- **Batching** groups writes by `partition_key`",
            "- Retries back off, up to *five* times",
            "  - `429` waits for the server's own delay",
            "  - everything else doubles from **200 ms**",
            "- [x] Covered by tests",
            "- [ ] Documented",
            "",
            "### Timings",
            "",
            "| Archive | Before | After | Change |",
            "|---------|-------:|------:|:------:|",
            "| Small   | 1.2 s  | 0.4 s | **3x** |",
            "| Medium  | 14 s   | 3.1 s | **4.5x** |",
            "| Large   | 212 s  | 38 s  | **5.6x** |",
            "",
            "Call it like this:",
            "",
            Fence + "csharp",
            "var importer = new Importer(options);",
            "",
            "await foreach (var item in importer.ImportAsync(path))",
            "{",
            "    // ** and `ticks` are only text in here",
            "    Console.WriteLine($\"{item.Name}: {item.Size}\");",
            "}",
            Fence,
            "",
            "> **Note:** the old overload still works, and is *deprecated*.",
            "",
            "1. Read the archive",
            "2. Group the entries",
            "3. Write each group",
            "",
            Fence + "mermaid",
            "flowchart LR",
            "  A[Read] --> B[Group]",
            "  B --> C[Write]",
            "  C --> D[Verify]",
            Fence,
            "",
            "<details>",
            "<summary>Files touched</summary>",
            "",
            "`Importer.cs`, `snake_case_name.cs` and all of `src/**/*.cs`.",
            "",
            "</details>",
            "",
            Fence + "flint",
            "{ \"data\": { \"values\": [ { \"Archive\": \"Small\", \"Speedup\": 3 }, { \"Archive\": \"Medium\", \"Speedup\": 4.5 }, { \"Archive\": \"Large\", \"Speedup\": 5.6 } ] },",
            "  \"semantic_types\": { \"Archive\": \"Category\", \"Speedup\": \"Quantity\" },",
            "  \"chart_spec\": { \"chartType\": \"Bar Chart\", \"encodings\": { \"x\": { \"field\": \"Archive\" }, \"y\": { \"field\": \"Speedup\" } } } }",
            Fence,
            "",
            "That is 2 * 3 fewer allocations per entry, and **nothing** else to change."
        });

        private readonly IComponent _content;

        public MarkdownStreamingSample()
        {
            var length = ChoiceGroup("Reply").Horizontal().Choices(Choice("Short").Selected(), Choice("Long"));
            var pace   = ChoiceGroup("Pace").Horizontal().Choices(Choice("Slow"), Choice("Model").Selected(), Choice("Fast"));

            var rebuilt  = new Lane("Rebuilt for every chunk", isStreaming: false);
            var streamed = new Lane("Streaming", isStreaming: true);

            var    start = Button("Stream a reply").Primary();
            var    stop  = Button("Stop").Disabled();
            double timer = 0;

            void Finish()
            {
                window.clearTimeout(timer);
                rebuilt.Finish();
                streamed.Finish();
                start.IsEnabled = true;
                stop.IsEnabled  = false;
            }

            start.OnClick(() =>
            {
                var sections = length.SelectedOption.Text == "Long" ? 6 : 1;
                var reply    = string.Join("\n\n", System.Linq.Enumerable.Repeat(Reply, sections));
                var chunks   = Split(reply, new SampleRandom(4_242));
                var delay    = pace.SelectedOption.Text == "Slow" ? 120 : pace.SelectedOption.Text == "Model" ? 30 : 0;
                var next     = 0;

                start.IsEnabled = false;
                stop.IsEnabled  = true;

                rebuilt.Start();
                streamed.Start();

                void Step()
                {
                    if (next >= chunks.Count)
                    {
                        Finish();
                        return;
                    }

                    rebuilt.Add(chunks[next]);
                    streamed.Add(chunks[next]);
                    next++;

                    timer = window.setTimeout(_ => Step(), delay);
                }

                Step();
            });

            stop.OnClick(Finish);

            _content = SectionStack().Secondary()
               .SampleTitle(typeof(MarkdownStreamingSample), UIcons.Typewriter, "Markdown that is drawn while a model is still writing it")
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                        TextBlock("MarkdownBlock().Streaming() draws only the block a chunk lands in, and completes syntax that is not finished yet. Call Streaming(false) when the reply is whole."),
                        TextBlock("Inside content that is rebuilt for every chunk, such as text between tool calls, keep one block per text and wrap it in InPlace(...)."))).SetTitle("Overview")))
               .FlatSection(Card(VStack().WS().Children(
                    HStack().WS().Wrap().AlignItems(ItemAlign.End).Gap(24.px()).Children(length, pace, HStack().Gap(8.px()).Children(start, stop)),
                    HStack().WS().Gap(16.px()).PT(16).Children(rebuilt, streamed))).SetTitle("Usage"))
               .SeeAlso(typeof(ChatSample), typeof(MarkdownBlockSample), typeof(DeltaComponentSample), typeof(ToolCallSample));
        }

        public HTMLElement Render() => _content.Render();

        //A token or three at a time, with no regard for what they cut through
        private static List<string> Split(string text, SampleRandom random)
        {
            var chunks = new List<string>();

            for (var at = 0; at < text.Length;)
            {
                var size = Math.Min(random.Next(1, 13), text.Length - at);
                chunks.Add(text.Substring(at, size));
                at += size;
            }

            return chunks;
        }

        /// <summary>One transcript, whose reply is a tool call with the streamed text under it.</summary>
        private sealed class Lane : IComponent
        {
            private readonly bool       _isStreaming;
            private readonly ChatArea   _chat;
            private readonly TextBlock  _cost;
            private readonly IComponent _content;

            private ChatMessage   _message;
            private MarkdownBlock _markdown;
            private string        _text;
            private int           _chunks;
            private double        _spent;

            public Lane(string title, bool isStreaming)
            {
                _isStreaming = isStreaming;
                _chat        = ChatArea();
                _cost        = TextBlock("").Small().Secondary();
                _content     = VStack().W(10).Grow().Children(
                    HStack().WS().JustifyContent(ItemJustify.Between).Children(TextBlock(title).SemiBold(), _cost),
                    _chat.WS().H(560).Class(isStreaming ? "sample-lane-streaming" : "sample-lane-rebuilt"));

                _chat.Add(ChatMessage(TextBlock("What changed?"), Avatar(null, "U")).RightAligned().MaxWidth());
            }

            public void Start()
            {
                _chat.Clear();
                _chat.Add(ChatMessage(TextBlock("What changed?"), Avatar(null, "U")).RightAligned().MaxWidth().ScrollAnchor());

                _text     = string.Empty;
                _chunks   = 0;
                _spent    = 0;
                _markdown = _isStreaming ? MarkdownBlock().Flint().Streaming().Animated() : null;
                _message  = ChatMessage(Content(), Avatar(null, "AI")).Animated().MaxWidth();

                _chat.Add(_message);
                _chat.Busy(true);
            }

            public void Add(string chunk)
            {
                var started = window.performance.now();

                _text += chunk;
                _chunks++;

                _markdown?.Append(chunk);
                _message.ReplaceContent(Content());

                _spent    += window.performance.now() - started;
                _cost.Text = $"{(_spent / _chunks).ToString("0.00")} ms per chunk";

                _message.KeepVisible();
            }

            public void Finish()
            {
                _markdown?.Streaming(false);
                _chat.Busy(false);
            }

            //The way a chat view with tool calls does it: the whole reply is built again from its parts.
            private IComponent Content() => VStack().WS().Children(
                ToolCall(UIcons.Search, "Read the changelog", () => TextBlock("CHANGELOG.md")),
                _isStreaming ? InPlace(_markdown) : MarkdownBlock(_text).Flint());

            public HTMLElement Render() => _content.Render();
        }
    }
}
