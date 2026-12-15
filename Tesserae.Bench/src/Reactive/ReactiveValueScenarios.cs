using System.Collections.Generic;
using Transpose;
using Tesserae;

namespace Tesserae.Bench
{
    internal static class ReactiveValueScenarios
    {
        private static SettableObservable<int> _late;

        [Ready]
        public static void Register()
        {
            ReactiveScenarios.Register("value",        Value);
            ReactiveScenarios.Register("value-update", ValueUpdate);
            ReactiveScenarios.Register("same-place",   SamePlace);
            ReactiveScenarios.Register("late-create",  () => _late = new SettableObservable<int>(0));
            ReactiveScenarios.Register("late-write",   () => _late.Value = _late.Value + 1);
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
    }
}
