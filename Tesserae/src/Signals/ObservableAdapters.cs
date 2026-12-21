using System;
using System.Runtime.CompilerServices;
using Transpose.Signals;
using Sig = Transpose.Signals.Signals;

namespace Tesserae.Signals
{
    /// <summary>
    /// The two explicit bridges between Tesserae's observables (<see cref="IObservable{T}"/>,
    /// <see cref="SettableObservable{T}"/>) and Transpose.Signals. Nothing else connects the two: code that
    /// uses one keeps its exact behaviour when the other is added beside it.
    /// </summary>
    [Transpose.Name("tss.SigObs")]
    public static class ObservableAdapters
    {
        /// <summary>
        /// A reactive value that follows <paramref name="observable"/>. It changes when the observable reports
        /// a change, on the observable's own (debounced) schedule. The subscription ends when the current
        /// owner (a <see cref="Scope"/>, a watch, a component's bindings) is disposed; created outside any
        /// owner it lasts as long as the observable.
        /// </summary>
        public static IReadable<T> ToSignal<T>(this IObservable<T> observable,
            [CallerArgumentExpression("observable")] string expression = null)
        {
            if (observable is null) throw new ArgumentNullException(nameof(observable));

            var state = new State<T>(observable.Value, name: expression + ".ToSignal()");
            ObservableEvent.ValueChanged<T> follow = v => state.Value = v;
            observable.ObserveFutureChanges(follow);
            if (Sig.CurrentOwner != null) Sig.OnCleanup(() => observable.StopObserving(follow));
            return state;
        }

        /// <summary>
        /// An observable that follows <paramref name="source"/>, for a component or a method that takes an
        /// <see cref="IObservable{T}"/>. It is updated by a watch, so it changes once per flush. The watch
        /// stops when the current owner is disposed; created outside any owner it lasts as long as the
        /// values it reads.
        /// </summary>
        public static IObservable<T> ToObservable<T>(this IReadable<T> source,
            [CallerArgumentExpression("source")] string expression = null)
        {
            if (source is null) throw new ArgumentNullException(nameof(source));

            var observable = new SettableObservable<T>(source.Peek());
            new Watch(() => observable.Value = source.Value, expression + ".ToObservable()");
            return observable;
        }
    }
}
