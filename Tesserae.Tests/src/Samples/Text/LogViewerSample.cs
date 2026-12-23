using System;
using System.Collections.Generic;
using Tesserae;
using static Transpose.Core.dom;
using static Tesserae.UI;
using static Tesserae.Tests.Samples.SamplesHelper;

namespace Tesserae.Tests.Samples
{
    [SampleDetails(Group = SampleGroup.Text, Order = 75, Icon = UIcons.Terminal, Description = "Output lines arriving live, with ANSI colours")]
    public class LogViewerSample : IComponent, ISample
    {
        private const string ESC = "\u001b[";

        private static readonly string[] Steps =
        {
            "Restoring packages", "Compiling Stage.Git", "Compiling Stage.Search", "Compiling Stage.Server",
            "Transpiling the front end", "Running GitProtocolTests", "Running ShardTests", "Packing artifacts"
        };

        private static readonly string[] Words =
        {
            "shard", "replica", "token", "manifest", "chunk", "index", "packfile", "commit", "branch", "lease",
            "segment", "snapshot", "worker", "sandbox", "request", "policy", "cursor", "batch", "queue", "tenant"
        };

        private readonly IComponent   _content;
        private readonly SampleRandom _random = new SampleRandom(8541);
        private          double       _timer;
        private          int          _step;
        private          int          _emitted;

        public LogViewerSample()
        {
            // A build streaming in: chunks as the server sends them, cut anywhere, with colours, line numbers and times
            var build = new LogViewer()
               .LineNumbers()
               .Timestamps()
               .Severity(LogViewer.DetectSeverity)
               .DownloadName("build-4812.log")
               .Header(HStack().AlignItemsCenter().Children(Icon(UIcons.Terminal).PR(8), TextBlock("build #4812").SemiBold()))
               .H(360.px());

            var time = SampleDate.Now;

            for (var i = 0; i < 40; i++)
            {
                build.Append(BuildLine(i), time);
                time = time.AddMilliseconds(_random.Next(5, 400));
            }

            var rate  = 200;
            var run   = Button("Stream the build").SetIcon(UIcons.Play).Primary();
            var stop  = Button("Pause").SetIcon(UIcons.Pause).Disabled();
            var speed = Dropdown().Items(
                DropdownItem("200 lines/s").SetData(200).Selected(),
                DropdownItem("2,000 lines/s").SetData(2000),
                DropdownItem("20,000 lines/s").SetData(20000)).W(160.px()).AriaLabel("Speed");

            speed.OnChange((d, _) =>
            {
                foreach (var item in d.SelectedItems) rate = item.GetDataAs<int>();
            });

            void Stop()
            {
                window.clearInterval(_timer);
                _timer = 0;
                run.Disabled(false);
                stop.Disabled();
            }

            run.OnClick(() =>
            {
                if (_timer != 0) return;
                run.Disabled();
                stop.Disabled(false);

                // Every 50ms, a chunk: whole lines plus a cut-off piece of the next, which the next chunk continues.
                var carry = "";
                _timer = window.setInterval(_ =>
                {
                    var count = Math.Max(1, rate / 20);
                    var text  = carry;

                    for (var i = 0; i < count; i++) text += BuildLine(40 + _emitted++) + "\n";

                    var cut = _random.Next(0, Math.Min(text.Length, 30));
                    carry   = text.Substring(text.Length - cut);
                    build.AppendText(text.Substring(0, text.Length - cut));
                }, 50);
            });

            stop.OnClick(Stop);

            var clear = Button("Clear").OnClick(() => build.Clear());
            var follow = TextBlock("Following").Small().Secondary();
            build.OnFollowChanged(f => follow.Text(f ? "Following" : "Scrolled up: not following"));

            // A long log: only the lines on screen are in the page, so 200,000 scroll like 5,000. The rest is added on request,
            // since making up that many lines would hold the page up for a second as it opens.
            var big    = new LogViewer().LineNumbers().Severity(LogViewer.DetectSeverity).DownloadName("worker.log").H(420.px());
            var levels = new[] { "INFO", "INFO", "INFO", "INFO", "DEBUG", "WARN", "INFO", "ERROR" };

            void AppendWorkerLines(int count)
            {
                var lines = new List<string>(count);

                for (var i = 0; i < count; i++)
                {
                    var level = levels[_random.Next(levels.Length)];
                    var color = level == "ERROR" ? "31" : level == "WARN" ? "33" : level == "DEBUG" ? "90" : "32";
                    var tail  = level == "ERROR" ? "timeout after 30s while waiting for " + _random.Pick(Words) : "processed " + _random.Next(1, 900) + " " + _random.Pick(Words) + "s in " + _random.Next(1, 250) + "ms";
                    lines.Add(ESC + color + "m" + level.PadRight(5) + ESC + "0m [w" + _random.Next(1, 9) + "] " + tail);
                }

                big.Append(lines);
            }

            AppendWorkerLines(5_000);
            big.ScrollToLine(1);

            var goTo = Button("Go to line 4,000").OnClick(() => big.HighlightLine(4_000));
            var find = Button("Find \"timeout\"").SetIcon(UIcons.Search).OnClick(() => big.Find("timeout"));
            var more = Button("Add 195,000 lines").SetIcon(UIcons.Plus);

            more.OnClick(() =>
            {
                more.Disabled();
                AppendWorkerLines(195_000);
            });

            // The last 1,000 lines kept, and a progress bar drawn with carriage returns
            var capped = new LogViewer().MaxLines(1000).Wrap(false).H(240.px());
            for (var i = 1; i <= 2400; i++) capped.Append(ESC + "2m" + "step " + i + ESC + "22m " + _random.Pick(Words) + " ok");

            var progress = 0;
            var download = Button("Download a package").SetIcon(UIcons.Download).OnClick(() =>
            {
                progress = (progress + 25) % 125;
                var bar = new string('#', progress / 5).PadRight(20, '.');
                capped.AppendText("\r" + ESC + "36mdownloading" + ESC + "0m [" + bar + "] " + progress + "%" + (progress == 100 ? "\n" : ""));
            });

            // Colours: 16, 256, true colour and the text styles
            var colors = LogViewer(
                ESC + "30mblack " + ESC + "31mred " + ESC + "32mgreen " + ESC + "33myellow " + ESC + "34mblue " + ESC + "35mmagenta " + ESC + "36mcyan " + ESC + "37mwhite" + ESC + "0m",
                ESC + "90mblack " + ESC + "91mred " + ESC + "92mgreen " + ESC + "93myellow " + ESC + "94mblue " + ESC + "95mmagenta " + ESC + "96mcyan " + ESC + "97mwhite" + ESC + "0m",
                ESC + "41m red " + ESC + "42m green " + ESC + "43m yellow " + ESC + "44m blue " + ESC + "45m magenta " + ESC + "46m cyan " + ESC + "0m",
                ESC + "1mbold" + ESC + "0m " + ESC + "2mdim" + ESC + "0m " + ESC + "3mitalic" + ESC + "0m " + ESC + "4munderline" + ESC + "0m " + ESC + "9mstrike" + ESC + "0m " + ESC + "7minverse" + ESC + "0m",
                Ramp256(),
                TrueColor(),
                "an OSC 8 link: \u001b]8;;https://example.com\u0007example.com\u001b]8;;\u0007, a cursor move\u001b[2K\u001b[1G and a bell\u0007 are removed")
               .NoToolbar().H(170.px());

            _content = SectionStack().Secondary()
               .SampleTitle(typeof(LogViewerSample), UIcons.Terminal, "Output lines arriving live, with ANSI colours")
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                        TextBlock("LogViewer is a console that output is appended to: a CI log, an agent run, a worker job. Append adds lines, AppendText adds chunks as a stream delivers them and continues a partial last line, and the page is updated once per frame however many lines arrived. Only the lines on screen are in the page, so hundreds of thousands of lines scroll like a few. It follows the newest line until you scroll up; the button that appears brings it back. ANSI colours and styles are drawn with the theme's colours; other escapes are removed.").Wrap())).SetTitle("Overview")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                        TextBlock("Hand AppendText the chunks exactly as they arrive: it splits the lines itself. Set MaxLines on a log that never ends. Use the Header slot for the run's name and status instead of a title above the box. Ctrl+F finds, a click on a line number selects the line (shift-click a range) and Ctrl+A in the log selects every line for Copy.").Wrap())).SetTitle("Best Practices")))
               .FlatSection(Stack().Children(
                    Card(VStack().WS().Children(
                        SampleSubTitle("A build, streaming"),
                        HStack().Wrap().AlignItemsCenter().Gap(8.px()).PB(8).Children(run, stop, speed, clear, follow),
                        build,
                        SampleSubTitle("A long log"),
                        HStack().Wrap().AlignItemsCenter().Gap(8.px()).PB(8).Children(find, goTo, more),
                        big,
                        SampleSubTitle("The last 1,000 lines, and a progress bar"),
                        HStack().Wrap().AlignItemsCenter().Gap(8.px()).PB(8).Children(download),
                        capped,
                        SampleSubTitle("Colours and styles"),
                        colors
                    )).SetTitle("Usage")))
               .SeeAlso(typeof(CodeDiffSample), typeof(JsonViewerSample), typeof(VirtualizedListSample));

            _content.WhenRemoved(Stop);
        }

        private string BuildLine(int i)
        {
            var step = Steps[Math.Min(Steps.Length - 1, i / 120)];

            if (i % 120 == 0) return ESC + "1;36m==> " + step + ESC + "0m";

            switch (_random.Next(14))
            {
                case 0:  return ESC + "33mwarning" + ESC + "0m CS8618: Non-nullable field '" + _random.Pick(Words) + "' must contain a non-null value";
                case 1:  return ESC + "2m  trace " + _random.Pick(Words) + "=" + _random.Next(1, 99999) + ESC + "22m";
                case 2:  return ESC + "32m  ✓" + ESC + "0m " + _random.Pick(Words) + " " + _random.Pick(Words) + " (" + _random.Next(1, 900) + " ms)";
                case 3:  return ESC + "31m  ✗ error" + ESC + "0m: expected " + _random.Pick(Words) + " but found " + _random.Pick(Words);
                default: return "  " + step.ToLower() + ": " + _random.Pick(Words) + " " + _random.Pick(Words) + " " + _random.Next(1, 4096) + "/" + 4096;
            }
        }

        private static string Ramp256()
        {
            var s = "";
            for (var i = 16; i < 232; i += 6) s += ESC + "48;5;" + i + "m ";
            return s + ESC + "0m 256 colours";
        }

        private static string TrueColor()
        {
            var s = "";

            for (var i = 0; i < 36; i++)
            {
                var r = 255 - i * 7;
                var b = i * 7;
                s += ESC + "48;2;" + r + ";90;" + b + "m ";
            }

            return s + ESC + "0m true colour";
        }

        public HTMLElement Render() => _content.Render();
    }
}
