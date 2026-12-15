using System;
using System.Threading.Tasks;
using Transpose;
using Tesserae;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae.Bench
{
    internal static class ReactiveDeferScenarios
    {
        private static SettableObservable<int> _source;
        private static SettableObservable<int> _staleSource;

        [Ready]
        public static void Register()
        {
            ReactiveScenarios.Register("defer-setup",       Setup);
            ReactiveScenarios.Register("defer-write",       () => _source.Value = _source.Value + 1);
            ReactiveScenarios.Register("defer-stale-setup", StaleSetup);
            ReactiveScenarios.Register("defer-stale-write", StaleWrite);
            ReactiveScenarios.Register("defer-error",       Error);
            ReactiveScenarios.Register("defer-loader",      Loader);
            ReactiveScenarios.Register("defer-progress",    Progress);
        }

        // A Defer whose content is a stack of three text blocks: four elements to throw away on the next change.
        private static void Setup()
        {
            _source = new SettableObservable<int>(0);

            ReactiveScenarios.Mount(DeferSync(_source, v => VStack().Children(TextBlock("one " + v), TextBlock("two"), TextBlock("three"))), "bench-reactive-defer");
        }

        private static void StaleSetup()
        {
            _staleSource = new SettableObservable<int>(0);

            ReactiveScenarios.Mount(Defer(_staleSource, async v =>
            {
                // The first change is slow and the second is fast, so the first answers after the second.
                await Task.Delay(v == 1 ? 400 : 10);

                return (IComponent)TextBlock("value " + v);
            }), "bench-reactive-defer-stale");
        }

        private static void StaleWrite()
        {
            _staleSource.Value = 1;

            window.setTimeout(_ => _staleSource.Value = 2, 100);
        }

        private static void Error()
        {
            ReactiveScenarios.Mount(Defer(async () =>
            {
                await Task.Delay(10);

                throw new InvalidOperationException("The reactive-stats test expects this error.");

#pragma warning disable CS0162 // the lambda needs a return type
                return (IComponent)TextBlock("never");
#pragma warning restore CS0162
            }), "bench-reactive-defer-error");
        }

        // The loading message waits 50 ms and the content takes 300 ms, so the message is shown once.
        private static void Loader()
        {
            var defer = Defer(async () =>
            {
                await Task.Delay(300);

                return (IComponent)TextBlock("loaded");
            }, TextBlock("loading")).Debounce(1, millisecondsForLoadingMessage: 50);

            ReactiveScenarios.Mount(defer, "bench-reactive-defer-loader");
        }

        private static void Progress()
        {
            ReactiveScenarios.Mount(DeferWithProgress(async report =>
            {
                report(0.5f, "half");

                await Task.Delay(30);

                return (IComponent)TextBlock("done");
            }), "bench-reactive-defer-progress");
        }
    }
}
