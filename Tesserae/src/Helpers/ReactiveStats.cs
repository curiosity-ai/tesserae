using System;
using System.Collections.Generic;
using Transpose;
using static Transpose.Core.dom;

namespace Tesserae
{
    /// <summary>
    /// Counts what the reactive layer does while an application runs: how often each observable is written to, how
    /// often it tells its subscribers, how many subscriber callbacks that runs and how late they run, and how often a
    /// <c>Defer</c> or a <see cref="DeltaComponent"/> replaces elements. Off by default, and then it costs one
    /// boolean test at each of those points.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Turn it on in code with <see cref="Enable"/>, or without touching the application: set
    /// <c>localStorage["tss-reactive-stats"] = "1"</c> and reload, which also counts start-up. The page gets
    /// <c>window.__tssReactiveStats</c> (<c>enable()</c>, <c>disable()</c>, <c>reset()</c>, <c>snapshot()</c>) so a
    /// browser console or an automation script can read the numbers of any Tesserae application.
    /// </para>
    /// <para>
    /// Every counted object also records where it was created (a stack trace), which is what turns "something is
    /// written to four hundred times a second" into a line of the application. That is kept for as long as counting
    /// is on, so leave it off in production.
    /// </para>
    /// </remarks>
    [Transpose.Name("tss.ReactiveStats")]
    public static class ReactiveStats
    {
        /// <summary>The <c>localStorage</c> key that turns counting on when the page loads.</summary>
        public const string StorageKey = "tss-reactive-stats";

        internal const string KindValue      = "value";
        internal const string KindList       = "list";
        internal const string KindDictionary = "dictionary";
        internal const string KindSet        = "set";
        internal const string KindCombined   = "combined";
        internal const string KindDefer      = "defer";

        private const int StackFrames = 10;

        // Read at every counted point, so it is a field rather than a property.
        internal static bool On;

        private static List<Source> _sources = new List<Source>();

        private static int _deferLoadersShown, _deferStaleResults, _deferErrors;
        private static int _deltaPatches, _deltaNodesSwapped;

        static ReactiveStats()
        {
            Script.Write("window.__tssReactiveStats = { enable: {0}, disable: {1}, reset: {2}, snapshot: {3} }",
                (Action)Enable, (Action)Disable, (Action)Reset, (Func<int, ReactiveStatsSnapshot>)(top => Snapshot(top)));

            if (StorageSaysOn()) On = true;
        }

        /// <summary>Whether counting is on.</summary>
        public static bool Enabled => On;

        /// <summary>Starts counting. What was counted before stays; call <see cref="Reset"/> for a clean start.</summary>
        public static void Enable() => On = true;

        /// <summary>Stops counting. The numbers stay readable through <see cref="Snapshot"/>.</summary>
        public static void Disable() => On = false;

        /// <summary>Sets every counter back to zero. The observables and Defers already known stay known.</summary>
        public static void Reset()
        {
            for (int i = 0; i < _sources.Count; i++) _sources[i].Clear();

            _deferLoadersShown = 0;
            _deferStaleResults = 0;
            _deferErrors       = 0;
            _deltaPatches      = 0;
            _deltaNodesSwapped = 0;
        }

        /// <summary>
        /// The numbers so far: totals by kind, and the <paramref name="top"/> busiest places in the application.
        /// Objects of one kind created by the same code are one entry: sixty rows that each build a Defer are one
        /// line of the application, not sixty.
        /// </summary>
        public static ReactiveStatsSnapshot Snapshot(int top = 25)
        {
            var kinds   = new Dictionary<string, ReactiveStatsKind>();
            var order   = new List<ReactiveStatsKind>();
            var places  = new Dictionary<string, ReactiveStatsSource>();
            var active  = new List<ReactiveStatsSource>();

            for (int i = 0; i < _sources.Count; i++)
            {
                var s = _sources[i];

                if (!kinds.TryGetValue(s.Kind, out var k))
                {
                    // An object literal has no field it was not given, and adding to a missing one gives NaN.
                    k = new ReactiveStatsKind
                    {
                        Kind           = s.Kind,
                        Count          = 0,
                        Writes         = 0,
                        Notifications  = 0,
                        SubscriberRuns = 0,
                        NodesDiscarded = 0,
                        LatencyTotalMs = 0,
                        LatencyMaxMs   = 0,
                    };
                    kinds.Add(s.Kind, k);
                    order.Add(k);
                }

                k.Count++;
                k.Writes          += s.Writes;
                k.Notifications   += s.Notifications;
                k.SubscriberRuns  += s.SubscriberRuns;
                k.NodesDiscarded  += s.NodesDiscarded;
                k.LatencyTotalMs  += s.LatencyTotalMs;
                if (s.LatencyMaxMs > k.LatencyMaxMs) k.LatencyMaxMs = s.LatencyMaxMs;

                if (s.Writes == 0 && s.Notifications == 0) continue;

                var key = s.Kind + "\n" + s.WhereIs + "\n" + s.Where;

                if (!places.TryGetValue(key, out var place))
                {
                    place = new ReactiveStatsSource
                    {
                        Kind           = s.Kind,
                        Where          = s.Where,
                        WhereIs        = s.WhereIs,
                        Objects        = 0,
                        Writes         = 0,
                        Notifications  = 0,
                        SubscriberRuns = 0,
                        NodesDiscarded = 0,
                        LatencyTotalMs = 0,
                        LatencyMaxMs   = 0,
                    };

                    places.Add(key, place);
                    active.Add(place);
                }

                place.Objects++;
                place.Writes         += s.Writes;
                place.Notifications  += s.Notifications;
                place.SubscriberRuns += s.SubscriberRuns;
                place.NodesDiscarded += s.NodesDiscarded;
                place.LatencyTotalMs += s.LatencyTotalMs;
                if (s.LatencyMaxMs > place.LatencyMaxMs) place.LatencyMaxMs = s.LatencyMaxMs;
            }

            // The busiest first: by what it made run, then by how often it was written to.
            active.Sort((a, b) =>
            {
                var byRuns = Weight(b).CompareTo(Weight(a));
                return byRuns != 0 ? byRuns : b.Writes.CompareTo(a.Writes);
            });

            var count   = Math.Min(Math.Max(top, 0), active.Count);
            var sources = new ReactiveStatsSource[count];

            for (int i = 0; i < count; i++) sources[i] = active[i];

            return new ReactiveStatsSnapshot
            {
                Enabled           = On,
                Kinds             = order.ToArray(),
                Sources           = sources,
                ActivePlaces      = active.Count,
                DeferLoadersShown = _deferLoadersShown,
                DeferStaleResults = _deferStaleResults,
                DeferErrors       = _deferErrors,
                DeltaPatches      = _deltaPatches,
                DeltaNodesSwapped = _deltaNodesSwapped,
            };
        }

        private static int Weight(ReactiveStatsSource s) => s.Kind == KindDefer ? s.NodesDiscarded : s.SubscriberRuns;

        // Reading localStorage throws in a frame that is sandboxed without allow-same-origin, and this runs the
        // first time any observable is touched: an application embedded that way must still start.
        private static bool StorageSaysOn()
        {
            try
            {
                return localStorage.getItem(StorageKey) == "1";
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// The counters of one observable or one Defer, created where that object is constructed while counting is on.
        /// </summary>
        internal static Source NewSource(string kind) => Register(kind, "created");

        /// <summary>
        /// Counts a write on <paramref name="source"/>, creating it first for an object that was constructed before
        /// counting was turned on - whose trace then shows the first write rather than the construction.
        /// </summary>
        internal static Source Write(Source source, string kind)
        {
            if (source == null) source = Register(kind, "first write");

            source.Writes++;

            if (source.PendingSince < 0) source.PendingSince = Now();

            return source;
        }

        private static Source Register(string kind, string whereIs)
        {
            var source = new Source { Kind = kind, WhereIs = whereIs, Where = Trace(), PendingSince = -1 };

            _sources.Add(source);

            return source;
        }

        internal static void DeferLoaderShown() => _deferLoadersShown++;
        internal static void DeferStaleResult() => _deferStaleResults++;
        internal static void DeferError()       => _deferErrors++;
        internal static void DeltaPatch()       => _deltaPatches++;
        internal static void DeltaNodeSwapped() => _deltaNodesSwapped++;

        internal static double Now() => Script.Write<double>("performance.now()");

        // The frames of this class say nothing about the application, so the trace starts below the call that
        // asked for it. That call is found by name, which a build that renames members would hide; the fixed
        // count is what is left then.
        private static string Trace()
        {
            var stack = Script.Write<string>("(new Error().stack || '')");
            var lines = stack.Split('\n');
            var first = Math.Min(4, lines.Length);

            for (int i = 0; i < lines.Length && i < 8; i++)
            {
                if (lines[i].Contains(".NewSource ") || lines[i].Contains(".Write "))
                {
                    first = i + 1;
                    break;
                }
            }

            var kept = new List<string>();

            for (int i = first; i < lines.Length && kept.Count < StackFrames; i++)
            {
                var line = lines[i].Trim();

                if (line.Length > 0) kept.Add(line);
            }

            return string.Join("\n", kept);
        }

        internal sealed class Source
        {
            public string Kind, Where, WhereIs;
            public int    Writes, Notifications, SubscriberRuns, NodesDiscarded;
            public double LatencyTotalMs, LatencyMaxMs;
            public double PendingSince;

            /// <summary>The subscribers of an observable are about to be called.</summary>
            public void Notified(Delegate handlers)
            {
                Notifications++;

                if (handlers != null) SubscriberRuns += handlers.GetInvocationList().Length;

                Settle();
            }

            /// <summary>A Defer is about to throw away what it shows and put new content in its place.</summary>
            public void Replaced(HTMLElement container)
            {
                Notifications++;
                NodesDiscarded += (int)container.querySelectorAll("*").length;

                Settle();
            }

            private void Settle()
            {
                if (PendingSince < 0) return;

                var waited = Now() - PendingSince;

                LatencyTotalMs += waited;
                if (waited > LatencyMaxMs) LatencyMaxMs = waited;

                PendingSince = -1;
            }

            public void Clear()
            {
                Writes         = 0;
                Notifications  = 0;
                SubscriberRuns = 0;
                NodesDiscarded = 0;
                LatencyTotalMs = 0;
                LatencyMaxMs   = 0;
                PendingSince   = -1;
            }
        }
    }

    /// <summary>What <see cref="ReactiveStats.Snapshot"/> returns. A plain object, so a script can read it as JSON.</summary>
    [ObjectLiteral]
    public sealed class ReactiveStatsSnapshot
    {
        /// <summary>Whether counting was on when the snapshot was taken.</summary>
        public bool Enabled;

        /// <summary>Totals for each kind: <c>value</c>, <c>list</c>, <c>dictionary</c>, <c>set</c>, <c>combined</c>, <c>defer</c>.</summary>
        public ReactiveStatsKind[] Kinds;

        /// <summary>The busiest places in the application, busiest first.</summary>
        public ReactiveStatsSource[] Sources;

        /// <summary>How many places did anything, which can be more than <see cref="Sources"/> lists.</summary>
        public int ActivePlaces;

        /// <summary>Times a Defer swapped its content for its loading message.</summary>
        public int DeferLoadersShown;

        /// <summary>Results a Defer dropped because a newer refresh had started.</summary>
        public int DeferStaleResults;

        /// <summary>Times a Defer's generator failed.</summary>
        public int DeferErrors;

        /// <summary>Calls to <see cref="DeltaComponent.ReplaceContent"/>.</summary>
        public int DeltaPatches;

        /// <summary>Nodes a <see cref="DeltaComponent"/> swapped rather than patched.</summary>
        public int DeltaNodesSwapped;
    }

    /// <summary>The totals of one kind of counted object.</summary>
    [ObjectLiteral]
    public sealed class ReactiveStatsKind
    {
        /// <summary><c>value</c>, <c>list</c>, <c>dictionary</c>, <c>set</c>, <c>combined</c> or <c>defer</c>.</summary>
        public string Kind;

        /// <summary>How many objects of this kind were counted.</summary>
        public int Count;

        /// <summary>Writes to an observable, or refresh requests to a Defer.</summary>
        public int Writes;

        /// <summary>Times an observable told its subscribers, or a Defer replaced its content.</summary>
        public int Notifications;

        /// <summary>Subscriber callbacks run. Zero for a Defer.</summary>
        public int SubscriberRuns;

        /// <summary>Elements a Defer threw away when it replaced its content. Zero for an observable.</summary>
        public int NodesDiscarded;

        /// <summary>Milliseconds between the first write of a burst and the notification it ended in, summed.</summary>
        public double LatencyTotalMs;

        /// <summary>The longest such wait.</summary>
        public double LatencyMaxMs;
    }

    /// <summary>The counters of the observables or the Defers that one place in the application created.</summary>
    [ObjectLiteral]
    public sealed class ReactiveStatsSource
    {
        /// <summary><c>value</c>, <c>list</c>, <c>dictionary</c>, <c>set</c>, <c>combined</c> or <c>defer</c>.</summary>
        public string Kind;

        /// <summary>A stack trace, innermost frame first.</summary>
        public string Where;

        /// <summary>
        /// What <see cref="Where"/> is a trace of: <c>created</c>, or <c>first write</c> for an object constructed
        /// before counting was turned on.
        /// </summary>
        public string WhereIs;

        /// <summary>How many objects that place created and something happened to.</summary>
        public int Objects;

        /// <summary>Writes to the observable, or refresh requests to the Defer.</summary>
        public int Writes;

        /// <summary>Times the observable told its subscribers, or the Defer replaced its content.</summary>
        public int Notifications;

        /// <summary>Subscriber callbacks run.</summary>
        public int SubscriberRuns;

        /// <summary>Elements the Defer threw away.</summary>
        public int NodesDiscarded;

        /// <summary>Milliseconds between the first write of a burst and the notification it ended in, summed.</summary>
        public double LatencyTotalMs;

        /// <summary>The longest such wait.</summary>
        public double LatencyMaxMs;
    }
}
