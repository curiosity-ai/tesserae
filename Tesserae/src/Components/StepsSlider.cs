using static Transpose.Core.dom;
using static Tesserae.UI;
using System;
using System.Collections.Generic;

namespace Tesserae
{
    /// <summary>
    /// A slider component that snaps to discrete steps.
    /// </summary>
    /// <typeparam name="T">The type of the steps.</typeparam>
    [Transpose.Name("tss.StepsSlider")]
    public sealed class StepsSlider<T> : IComponent, IBindableComponent<T>, ICanValidate<StepsSlider<T>>, IAccessibility where T : IEquatable<T>
    {
        // A name set from outside goes on the slider itself, which is what gets the focus, and not on the element around it.
        string IAccessibility.AriaRole        { set => _slider.InnerElement.setAttribute("role",             value); }
        string IAccessibility.AriaLabel       { set => _slider.InnerElement.setAttribute("aria-label",       value); }
        string IAccessibility.AriaLabelledBy  { set => _slider.InnerElement.setAttribute("aria-labelledby",  value); }
        string IAccessibility.AriaDescribedBy { set => _slider.InnerElement.setAttribute("aria-describedby", value); }

        private readonly T[]                   _steps;
        private readonly Slider                _slider;
        private readonly SettableObservable<T> _observable;
        private          IEqualityComparer<T>  _equalityComparer;

        // The step's own name, since its index is all a screen reader has otherwise.
        private void SpeakStep(int index)
        {
            if (index >= 0 && index < _steps.Length && _steps[index] != null) _slider.InnerElement.setAttribute("aria-valuetext", _steps[index].ToString());
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="StepsSlider{T}"/> class.
        /// </summary>
        /// <param name="steps">The discrete steps.</param>
        public StepsSlider(params T[] steps)
        {
            _steps            = steps;
            _slider           = Slider(0, 0, _steps.Length - 1, 1);
            _slider.Render().classList.add("tss-stepsslider");
            _equalityComparer = EqualityComparer<T>.Default;
            _observable       = new SettableObservable<T>(steps.Length > 0 ? steps[0] : default);

            SpeakStep(0);

            // The wrapped Slider already publishes its int value via AsObservable(); project it
            // through _steps to surface T to subscribers / bindings.
            _slider.AsObservable().Subscribe(i =>
            {
                SpeakStep(i);
                if (i >= 0 && i < _steps.Length) _observable.Value = _steps[i];
            }, fireImmediately: false);
        }

        /// <summary>
        /// Sets the equality comparer for the steps.
        /// </summary>
        /// <param name="equalityComparer">The equality comparer.</param>
        /// <returns>The current instance.</returns>
        public StepsSlider<T> Comparer(IEqualityComparer<T> equalityComparer)
        {
            _equalityComparer = equalityComparer;
            return this;
        }

        /// <summary>
        /// Gets or sets the current value.
        /// </summary>
        public T Value
        {
            get => _steps[_slider.Value];
            set
            {
                var idx                     = Array.FindIndex(_steps, p => _equalityComparer.Equals(p, value));
                if (idx >= 0) _slider.Value = idx;
            }
        }

        /// <summary>
        /// Returns an observable that tracks the currently-selected step.
        /// </summary>
        public IObservable<T> AsObservable() => _observable;

        /// <summary>
        /// Programmatically sets the selected step as part of a two-way binding.
        /// Values not in the configured step list are ignored.
        /// </summary>
        public void SetBoundValue(T value)
        {
            var idx = Array.FindIndex(_steps, p => _equalityComparer.Equals(p, value));
            if (idx >= 0) _slider.SetBoundValue(idx);
        }

        /// <summary>
        /// Gets or sets the validation error message displayed beneath the component.
        /// </summary>
        public string Error
        {
            get => _slider.Error;
            set => _slider.Error = value;
        }

        /// <summary>
        /// Gets or sets a value indicating whether the component is currently in an invalid state.
        /// </summary>
        public bool IsInvalid
        {
            get => _slider.IsInvalid;
            set => _slider.IsInvalid = value;
        }

        /// <summary>
        /// Attaches a handler to the component's value-changed event. This is what validation listens to.
        /// </summary>
        public void Attach(ComponentEventHandler<StepsSlider<T>> handler) => _slider.Attach(_ => handler(this));


        /// <summary>
        /// Gets or sets whether the slider is enabled.
        /// </summary>
        public bool IsEnabled
        {
            get => _slider.IsEnabled;
            set => _slider.IsEnabled = value;
        }

        /// <summary>
        /// Gets or sets the orientation of the slider.
        /// </summary>
        public Slider.SliderOrientation Orientation
        {
            get => _slider.Orientation;
            set => _slider.Orientation = value;
        }


        /// <summary>
        /// Sets the value of the slider.
        /// </summary>
        /// <param name="val">The value.</param>
        /// <returns>The current instance.</returns>
        public StepsSlider<T> SetValue(T val)
        {
            Value = val;
            return this;
        }

        /// <summary>
        /// Attaches a handler to the change event.
        /// </summary>
        /// <param name="onChange">The handler.</param>
        /// <returns>The current instance.</returns>
        public StepsSlider<T> OnChange(Action<T> onChange)
        {
            _slider.OnChange((s, e) =>
            {
                onChange?.Invoke(Value);
            });

            _slider.OnInput((s, e) =>
            {
                onChange?.Invoke(Value);
            });
            return this;
        }

        /// <summary>
        /// Sets whether the slider is disabled.
        /// </summary>
        /// <param name="value">Whether it's disabled.</param>
        /// <returns>The current instance.</returns>
        public StepsSlider<T> Disabled(bool value = true)
        {
            IsEnabled = !value;
            return this;
        }

        /// <summary>Sets the orientation to horizontal.</summary>
        public StepsSlider<T> Horizontal()
        {
            Orientation = Slider.SliderOrientation.Horizontal;
            return this;
        }

        /// <summary>Sets the orientation to vertical.</summary>
        public StepsSlider<T> Vertical()
        {
            Orientation = Slider.SliderOrientation.Vertical;
            return this;
        }

        /// <summary>
        /// Renders the component.
        /// </summary>
        /// <returns>The rendered HTML element.</returns>
        public HTMLElement Render() => _slider.Render();
    }
}