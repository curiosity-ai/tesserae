using Transpose;
using Tesserae;

namespace Tesserae.Bench
{
    internal static class ReactiveCombinedScenarios
    {
        [Ready]
        public static void Register()
        {
            ReactiveScenarios.Register("combined", Combined);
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
    }
}
