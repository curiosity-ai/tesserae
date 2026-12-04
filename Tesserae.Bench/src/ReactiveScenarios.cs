using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Transpose;
using Tesserae;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae.Bench
{
    /// <summary>
    /// Small, fixed pieces of reactive work for <c>playwright/reactive-stats-test.js</c>: each step does a known
    /// number of writes and replacements, so the test can say exactly what <see cref="ReactiveStats"/> must report.
    /// Exposed as <c>window.__benchReactive(step)</c>. Nothing here runs unless the test calls it.
    /// </summary>
    internal static class ReactiveScenarios
    {
        private static HTMLElement             _host;
        private static SettableObservable<int> _late;
        private static SettableObservable<int> _deferSource;
        private static SettableObservable<int> _staleSource;
        private static DeltaComponent          _delta;

        public static void Expose()
        {
            Action<string> run = Run;

            Script.Write("window.__benchReactive = {0}", run);
        }

        // Out of sight, but in the document: a Defer starts when it is mounted.
        private static HTMLElement Host()
        {
            if (_host == null)
            {
                _host                = document.createElement("div");
                _host.id             = "bench-reactive-host";
                _host.style.position = "absolute";
                _host.style.left     = "-10000px";
                document.body.appendChild(_host);
            }

            return _host;
        }

        private static void Mount(IComponent component, string id)
        {
            var element = component.Render();

            element.id = id;
            Host().appendChild(element);
        }

        private static void Run(string step)
        {
            switch (step)
            {
                case "value":             Value();            break;
                case "value-update":      ValueUpdate();      break;
                case "list":              List();             break;
                case "dictionary":        Dictionary();       break;
                case "set":               Set();              break;
                case "combined":          Combined();         break;
                case "same-place":        SamePlace();        break;
                case "late-create":       _late = new SettableObservable<int>(0); break;
                case "late-write":        _late.Value = _late.Value + 1;         break;
                case "defer-setup":       DeferSetup();       break;
                case "defer-write":       _deferSource.Value = _deferSource.Value + 1; break;
                case "defer-stale-setup": DeferStaleSetup();  break;
                case "defer-stale-write": DeferStaleWrite();  break;
                case "defer-error":       DeferError();       break;
                case "defer-loader":      DeferLoader();      break;
                case "defer-progress":    DeferProgress();    break;
                case "delta-setup":       DeltaSetup();       break;
                case "delta-patch":       _delta.ReplaceContent(TextBlock("streamed text, and more")); break;
                case "delta-swap":        _delta.ReplaceContent(Button("Now a button"));              break;
                default: throw new ArgumentException("Unknown reactive scenario step: " + step);
            }
        }

        // Three writes in one task and one write of the value it already has: 3 writes, 1 notification, 2 subscribers.
        private static void Value()
        {
            var value = new SettableObservable<int>(0);

            value.ObserveFutureChanges(_ => { });
            value.Subscribe(_ => { }, fireImmediately: false);

            value.Value = 1;
            value.Value = 2;
            value.Value = 3;
            value.Value = 3;
        }

        // Update forces a notification although the reference is the same: 1 write, 1 notification, 1 subscriber.
        private static void ValueUpdate()
        {
            var value = new SettableObservable<List<int>>(new List<int>());

            value.ObserveFutureChanges(_ => { });
            value.Update(list => list.Add(1));
        }

        // 4 writes, 1 notification, 1 subscriber.
        private static void List()
        {
            var list = new ObservableList<int>();

            list.ObserveFutureChanges(_ => { });

            list.Add(1);
            list.Add(2);
            list.Add(3);
            list.Remove(2);
        }

        // 3 writes, 1 notification, 1 subscriber.
        private static void Dictionary()
        {
            var dictionary = new ObservableDictionary<string, int>();

            dictionary.ObserveFutureChanges(_ => { });

            dictionary.Add("a", 1);
            dictionary.Add("b", 2);
            dictionary["a"] = 3;
        }

        // Adding what the set already holds is not a write: 2 writes, 1 notification, 1 subscriber.
        private static void Set()
        {
            var set = new ObservableHashSet<int>();

            set.ObserveFutureChanges(_ => { });

            set.Add(1);
            set.Add(2);
            set.Add(2);
        }

        // Each source tells the combiner once, and the combiner tells its one subscriber once.
        private static void Combined()
        {
            var first    = new SettableObservable<int>(0);
            var second   = new SettableObservable<string>("");
            var combined = new CombinedObservable<int, string>(first, second);

            combined.ObserveFutureChanges(_ => { });

            first.Value  = 1;
            second.Value = "one";
        }

        // Five observables made by one line of code are one place.
        private static void SamePlace()
        {
            for (int i = 0; i < 5; i++)
            {
                var value = NewCounter();

                value.ObserveFutureChanges(_ => { });
                value.Value = 1;
            }
        }

        private static SettableObservable<int> NewCounter() => new SettableObservable<int>(0);

        // A Defer whose content is a stack of three text blocks: four elements to throw away on the next change.
        private static void DeferSetup()
        {
            _deferSource = new SettableObservable<int>(0);

            Mount(DeferSync(_deferSource, v => VStack().Children(TextBlock("one " + v), TextBlock("two"), TextBlock("three"))), "bench-reactive-defer");
        }

        private static void DeferStaleSetup()
        {
            _staleSource = new SettableObservable<int>(0);

            Mount(Defer(_staleSource, async v =>
            {
                // The first change is slow and the second is fast, so the first answers after the second.
                await Task.Delay(v == 1 ? 400 : 10);

                return (IComponent)TextBlock("value " + v);
            }), "bench-reactive-defer-stale");
        }

        private static void DeferStaleWrite()
        {
            _staleSource.Value = 1;

            window.setTimeout(_ => _staleSource.Value = 2, 100);
        }

        private static void DeferError()
        {
            Mount(Defer(async () =>
            {
                await Task.Delay(10);

                throw new InvalidOperationException("The reactive-stats test expects this error.");

#pragma warning disable CS0162 // the lambda needs a return type
                return (IComponent)TextBlock("never");
#pragma warning restore CS0162
            }), "bench-reactive-defer-error");
        }

        // The loading message waits 50 ms and the content takes 300 ms, so the message is shown once.
        private static void DeferLoader()
        {
            var defer = Defer(async () =>
            {
                await Task.Delay(300);

                return (IComponent)TextBlock("loaded");
            }, TextBlock("loading")).Debounce(1, millisecondsForLoadingMessage: 50);

            Mount(defer, "bench-reactive-defer-loader");
        }

        private static void DeferProgress()
        {
            Mount(DeferWithProgress(async report =>
            {
                report(0.5f, "half");

                await Task.Delay(30);

                return (IComponent)TextBlock("done");
            }), "bench-reactive-defer-progress");
        }

        private static void DeltaSetup()
        {
            _delta = new DeltaComponent(TextBlock("streamed text"));

            Host().appendChild(_delta.Render());
        }
    }
}
