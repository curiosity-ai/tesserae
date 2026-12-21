using System;
using System.Collections.Generic;

namespace Tesserae
{
    // Note.. mainly to myself [2020-07-01 DWR]: This is derived from ReadOnlyObservable and can be passed into a method that wants an observable that it will only read from but it also implements the logic for updating that value so that
    // whatever holds the reference to the instance as this type can update the value

    /// <summary>
    /// Encapsulates a variable of type T, and enables monitoring for changes as well as the ability to update that value (which will trigger a ValueChanged event)
    /// </summary>
    /// <typeparam name="T">An immutable type to be observed. Be careful with non-imutable types, as you can change them in ways that will not be visible here</typeparam>
    [Transpose.Name("tss.SettableObservableT")]
    public sealed class SettableObservable<T> : ReadOnlyObservable<T>
    {
        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public SettableObservable(T value = default, IEqualityComparer<T> comparer = null) : base(value, comparer) { }

        /// <summary>
        /// Gets or sets the current value of the component.
        /// </summary>
        public new T Value
        {
            get => base.Value;
            set => base.Value = value;
        }

        /// <summary>
        /// Changes the current value in place, such as adding to a list it holds, and then notifies observers. Assigning the same
        /// object to <see cref="Value"/> would not notify them.
        /// </summary>
        public void Update(Action<T> action)
        {
            action(Value);
            RaiseOnValueChanged(); //Must raise this here, as obj == obj is always true and wont trigger the change
        }
    }
}