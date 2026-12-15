using Transpose;
using Tesserae;

namespace Tesserae.Bench
{
    internal static class ReactiveCollectionScenarios
    {
        [Ready]
        public static void Register()
        {
            ReactiveScenarios.Register("list",       List);
            ReactiveScenarios.Register("dictionary", Dictionary);
            ReactiveScenarios.Register("set",        Set);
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
    }
}
