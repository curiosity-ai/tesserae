using System;
using System.Linq;
using static Transpose.Core.dom;
using static Tesserae.UI;
using Tesserae.Signals;
using Transpose.Signals;
using static Tesserae.Tests.Samples.SamplesHelper;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.AI, Order = 20, Icon = UIcons.CommentAlt, Description = "A chat transcript with messages and a composer")]
    public class ChatSample : IComponent, ISample
    {
        private readonly IComponent _content;

        private sealed class Turn
        {
            public Turn(int id, Func<ChatMessage> build) { Id = id; Build = build; }
            public int               Id    { get; }
            public Func<ChatMessage> Build { get; }
        }

        public ChatSample()
        {
            // The transcript is a list of turns. A turn is added to the list, and the chat area shows the list:
            // a turn at the end is added as Add adds it, so the area follows the reply.
            var turns    = new StateList<Turn>(name: "turns");
            var chatArea = ChatArea().ForEach(turns, t => t.Id, t => t.Build());
            var nextTurn = 0;
            void AddTurn(Func<ChatMessage> build) => turns.Add(new Turn(nextTurn++, build));

            var predefinedAnswers = new[]
            {
                "That's a very interesting question. Let me think about it for a second...",
                "I completely agree with you on that point. Here's some more context.",
                "Here are a few ways we could tackle this problem. First, we could...',",
                "I am not entirely sure, but based on the available data...",
                "Excellent! Let's proceed with the proposed plan."
            };

            var random = new SampleRandom(1_337);

            // Shared cancellation flag — set to true to abort the current typing animation
            var cancelled = false;

            OmniBox input = null;

            // A message typed while the reply is still arriving is parked here instead of interrupting it,
            // and sent as soon as the reply finishes. Only the latest one is kept.
            var queued = new State<string>(null, name: "queued");

            // The (x) drops the queued message; clicking the bubble takes it back into the composer.
            var queuedStack = Switch(() => queued.Value, text => string.IsNullOrEmpty(text) ? null : VStack().WS().NoDefaultMargin().Style(s => s.opacity = "0.6").Children(
                ChatMessage(TextBlock("Queued: " + text), Avatar(null, "U"))
                   .RightAligned()
                   .MaxWidth()
                   .OnRemove(() => queued.Value = null)
                   .OnTapped(() =>
                    {
                        input.ChatText = text;
                        queued.Value   = null;
                    }))).WS();

            void SendUserMessage(string text)
            {
                // Anchor the user's turn: it settles near the top and the reply grows into the screen below it.
                AddTurn(() => ChatMessage(TextBlock(text), Avatar(null, "U")).RightAligned().MaxWidth().ScrollAnchor());

                input.IsGenerating = true;
                AddAIAnswer();
            }

            void FlushQueue()
            {
                var next = queued.Value;
                if (string.IsNullOrEmpty(next)) return;

                queued.Value = null;
                SendUserMessage(next);
            }

            void AddAIAnswer()
            {
                cancelled = false;

                var answer = predefinedAnswers[random.Next(predefinedAnswers.Length)];
                var words = answer.Split(' ');

                var copyButton = Button(UIcons.Copy).NoBorder().NoBackground().Tooltip("Copy");
                copyButton.Render().classList.remove("tss-btn-default");
                copyButton.Render().classList.add("tss-btn-icon-only");

                // Built once: the pill and the text are bound to one State, so each token writes the text
                // and nothing is rebuilt. The pill stays clickable while the reply is still arriving.
                var reply     = new State<string>("", name: "reply");
                var toolsPill = ToolsUsed(
                    ToolCall(UIcons.Terminal, "Bash ls -la && git status", () => TextBlock("On branch main\nnothing to commit").BreakSpaces()),
                    ToolCall(UIcons.Eye,      "Read /home/user/project/README.md", () => TextBlock("# Project\n\nA sample app.").BreakSpaces()),
                    ToolCall(UIcons.Search,   "Grep \"TODO\" src/", () => TextBlock("src/App.tsx:14: // TODO: add routing").BreakSpaces()));
                // The pill appears with the first token. Show rebuilds only when the condition changes.
                var msgComponent = ChatMessage(VStack().WS().Children(Show(() => reply.Value.Length > 0, () => toolsPill), TextBlock(() => reply.Value)), Avatar(null, "AI"), copyButton).Animated().MaxWidth();
                AddTurn(() => msgComponent);
                chatArea.Busy(true);

                int index = 0;

                void TypeNextWord()
                {
                    if (cancelled)
                    {
                        input.IsGenerating  = false;
                        input.GeneratingText = "Generating";
                        chatArea.Busy(false);
                        return;
                    }

                    if (index >= words.Length)
                    {
                        input.IsGenerating = false;
                        chatArea.Busy(false);
                        // The reply is done, so whatever was typed while it streamed goes out now.
                        FlushQueue();
                        return;
                    }

                    reply.Value += (index > 0 ? " " : "") + words[index];
                    msgComponent.KeepVisible();

                    index++;

                    // Random 0-1000ms gap between tokens so the stream pauses long enough to click mid-reply.
                    window.setTimeout(_ => TypeNextWord(), random.Next(0, 1001));
                }

                window.setTimeout(_ => TypeNextWord(), 500);
            }

            // Preload some messages
            AddTurn(() => ChatMessage(TextBlock("Hello there!"), Avatar(null, "U")).RightAligned().MaxWidth());
            AddTurn(() => ChatMessage(TextBlock("Hi! How can I help you today?"), Avatar(null, "AI")).MaxWidth());

            // Demonstrate an AI message that uses a single tool inline via ToolCall.
            AddTurn(() => ChatMessage(VStack().WS().Children(
                ToolCall(UIcons.Eye, "Read /home/user/project/src/App.tsx", () => TextBlock("import React from 'react';\n\nexport default function App() {\n    return <div>Hello</div>;\n}").BreakSpaces()),
                TextBlock("I just read App.tsx — it's a minimal React component. Want me to add routing?")
            ), Avatar(null, "AI")).MaxWidth());

            // Demonstrate an AI message that used many tools, summarized via ToolsUsed.
            AddTurn(() => ChatMessage(VStack().WS().Children(
                ToolsUsed(
                    ToolCall(UIcons.Terminal, "Bash ls -la && git status",                       () => TextBlock("On branch main\nnothing to commit, working tree clean").BreakSpaces()),
                    ToolCall(UIcons.Eye,      "Read /home/user/project/README.md",              () => TextBlock("# Project\n\nA sample app.").BreakSpaces()),
                    ToolCall(UIcons.Search,   "Grep \"TODO\" src/",                              () => TextBlock("src/App.tsx:14: // TODO: add routing").BreakSpaces()),
                    ToolCall(UIcons.Terminal, "Bash dotnet build",                                () => TextBlock("Build succeeded.\n    0 Warning(s)\n    0 Error(s)").BreakSpaces()),
                    ToolCall(UIcons.Eye,      "Read /home/user/project/src/index.tsx",          () => TextBlock("import { createRoot } from 'react-dom/client';\n...").BreakSpaces()),
                    ToolCall(UIcons.Tools,    "ToolSearch routing",                              () => TextBlock("Found: react-router-dom v6")),
                    ToolCall(UIcons.ListCheck, "Update todos").NotExpandable()
                ).SetSummary("Ran 4 commands, read 2 files, used a tool"),
                TextBlock("I scanned the project, ran the build, and looked at routing options. Here's what I found:")
            ), Avatar(null, "AI")).MaxWidth());

            // An edit shows up between the tool call that made it and the reply, as an InlineDiff.
            AddTurn(() => ChatMessage(VStack().WS().Children(
                ToolCall(UIcons.FileEdit, "Edit src/Greeter.cs", () => TextBlock("The file was updated.").BreakSpaces()),
                InlineDiff(
                    "public static string Greet(string name)\n{\n    return \"Hello, \" + name;\n}\n",
                    "public static string Greet(string name, string greeting = \"Hello\")\n{\n    return greeting + \", \" + name + \"!\";\n}\n",
                    "src/Greeter.cs").WS(),
                TextBlock("Greet now takes an optional greeting.")
            ), Avatar(null, "AI")).MaxWidth());

            input = OmniBox(new OmniBox.Config(OmniBox.Mode.Chat)
            {
                PlaceholderChat = "Ask anything...",
                IconStop = UIcons.Stop,
                IconChat = UIcons.ArrowRight,
                // With this on, sending while a reply is arriving no longer stops it — the trigger keeps
                // offering "send" as long as there is text, and this sample queues what it hands over.
                AllowSendWhileGenerating = true
            })
            // Up in the empty box brings back earlier messages. The box records what is sent from it; the
            // messages already in the conversation when it opens are handed over here, oldest first.
            .WithChatHistory(new[] { "Hello there!" })
            .OnChat((sender, msg) =>
            {
                var text = msg.Text;
                if (string.IsNullOrWhiteSpace(text)) return;

                if (sender.IsGenerating)
                {
                    queued.Value = text;
                    return;
                }

                SendUserMessage(text);
            })
            .OnStop((sender) =>
            {
                // A real reply takes a moment to stop - the stream and its tool calls have to unwind - so the
                // box is told the stop is under way and the reply ends a little later, as the server's would.
                sender.IsStopping    = true;
                sender.GeneratingText = "Stopping";

                window.setTimeout(_ => cancelled = true, 2000);
            });

            var chatContainer = VStack().WS().H(10).Grow().Children(
                chatArea.WS().H(10).Grow(),
                queuedStack,
                input.WS().H(150)
            );

            _content = SectionStack().Secondary()
                .SampleTitle(typeof(ChatSample), UIcons.Comments, "A component to display a chat")
                .FlatSection(Card(VStack().S().Children(
                    TextBlock("ChatArea and ChatMessage components allow building modern chat experiences with dynamic, animatable messages."),
                    chatContainer.MT(16)
                )).SetTitle("Overview").S(), grow: true)
                .SeeAlso(typeof(OmniBoxSample), typeof(ToolCallSample), typeof(PlanSample), typeof(ContextCardSample), typeof(MarkdownBlockSample), typeof(AvatarSample), typeof(PixelAvatarSample));
        }

        public HTMLElement Render() => _content.Render();
    }
}
