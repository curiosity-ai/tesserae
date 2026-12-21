using System;
using System.Collections.Generic;
using static Transpose.Core.dom;
using static Tesserae.UI;
using static TNT.T;

namespace Tesserae
{
    /// <summary>
    /// A horizontal carousel that cycles through a sequence of items (slides) one at a time: by swiping, with the arrows,
    /// with the dots, or from the keyboard.
    /// </summary>
    [Transpose.Name("tss.Carousel")]
    public sealed class Carousel : ComponentBase<Carousel, HTMLElement>, IBindableComponent<int>
    {
        // Not quite 1: slides rarely land on whole pixels.
        private const double SETTLED = 0.95;

        private readonly HTMLElement             _viewport;
        private readonly HTMLElement             _track;
        private readonly HTMLElement             _controls;
        private readonly HTMLElement             _indicators;
        private readonly HTMLButtonElement       _prevButton;
        private readonly HTMLButtonElement       _nextButton;
        private readonly List<HTMLElement>       _slides;
        private readonly SettableObservable<int> _observable;
        private readonly IntersectionObserver    _slideObserver;
        private          int                     _currentIndex;
        private          int                     _shownWidth;
        private          bool                    _isScrollingToCurrent;
        private          Action<Carousel>        _onSlideChanged;

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public Carousel(params IComponent[] slides)
        {
            _slides     = new List<HTMLElement>();
            _track      = Div(Att("tss-carousel-track"));
            _viewport   = Div(Att("tss-carousel-viewport"), _track);
            _controls   = Div(Att("tss-carousel-controls"));
            _indicators = Div(Att("tss-carousel-indicators"));
            _observable = new SettableObservable<int>(0);

            _prevButton = UI.Button(Att("tss-carousel-nav", type: "button", ariaLabel: "Previous".t()), I(UIcons.AngleLeft));
            _nextButton = UI.Button(Att("tss-carousel-nav", type: "button", ariaLabel: "Next".t()), I(UIcons.AngleRight));

            _prevButton.addEventListener("click", _ => Previous());
            _nextButton.addEventListener("click", _ => Next());

            _controls.appendChild(_prevButton);
            _controls.appendChild(_nextButton);

            InnerElement = Div(Att("tss-carousel", role: "group"), _viewport, _controls, _indicators);
            InnerElement.setAttribute("aria-roledescription", "carousel");
            InnerElement.addEventListener("keydown", OnKeyDown);

            // A slide is the current one once it has come to rest in the viewport, however it got there: a swipe, a trackpad, an
            // arrow key on the viewport. The slides a longer jump passes on its way are not.
            _slideObserver = new IntersectionObserver((entries, obs) =>
            {
                foreach (var entry in entries)
                {
                    if (entry.isIntersecting && entry.intersectionRatio >= SETTLED) SlideSettled(entry.target.As<HTMLElement>());
                }
            }, new IntersectionObserverInit { root = _viewport, threshold = SETTLED, rootMargin = "10000px 0px" }); // only across: a slide may be taller than the viewport

            // Whoever takes hold of the slides ends the jump they were on.
            foreach (var type in new[] { "pointerdown", "touchstart", "wheel" })
            {
                _viewport.addEventListener(type, _ => _isScrollingToCurrent = false, new AddEventListenerOptions { passive = true });
            }

            // Being shown or getting another width leaves the scroll position between two slides.
            var sizes = new ResizeObserver((entries, obs) =>
            {
                if (_viewport.clientWidth == _shownWidth) return;

                _shownWidth = _viewport.clientWidth;
                ScrollToCurrent(isInstant: true);
            });

            sizes.observe(_viewport);

            ScrollTabStop.Watch(_viewport);

            AddSlides(slides);
            SetIndex(0, false);
        }

        /// <summary>
        /// Gets or sets the current index.
        /// </summary>
        public int CurrentIndex
        {
            get => _currentIndex;
            set => SetIndex(value);
        }

        /// <summary>
        /// Gets or sets the slide count.
        /// </summary>
        public int SlideCount => _slides.Count;

        /// <summary>
        /// Adds the given slide to the component.
        /// </summary>
        public Carousel AddSlide(IComponent content)
        {
            if (content == null)
            {
                return this;
            }

            var slide = Div(Att("tss-carousel-slide", role: "group"), content.Render());
            slide.setAttribute("aria-roledescription", "slide");
            _slides.Add(slide);
            _track.appendChild(slide);
            _slideObserver.observe(slide);
            UpdateSlides();
            UpdateIndicators();
            UpdateControls();
            return this;
        }

        /// <summary>
        /// Adds the given slides to the component.
        /// </summary>
        public Carousel AddSlides(params IComponent[] slides)
        {
            if (slides == null)
            {
                return this;
            }

            foreach (var slide in slides)
            {
                AddSlide(slide);
            }

            return this;
        }

        /// <summary>
        /// Registers a callback invoked when the slide change event fires.
        /// </summary>
        public Carousel OnSlideChange(Action<Carousel> onSlideChanged)
        {
            _onSlideChanged += onSlideChanged;
            return this;
        }

        /// <summary>
        /// Adds 32px of space at the left and right of every slide, so that content does not sit under the arrows.
        /// </summary>
        public Carousel PadSlides()
        {
            _track.classList.add("tss-carousel-track-pad-slides");
            return this;
        }
        /// <summary>
        /// Sets the index of the component.
        /// </summary>
        public Carousel SetIndex(int index, bool raiseEvent = true)
        {
            if (_slides.Count == 0)
            {
                _currentIndex = 0;
                return this;
            }

            var clamped = Math.Max(0, Math.Min(index, _slides.Count - 1));

            if (_currentIndex == clamped)
            {
                return this;
            }

            _currentIndex = clamped;
            UpdateSlides();
            ScrollToCurrent(isInstant: false);
            UpdateIndicators();
            UpdateControls();
            _observable.Value = _currentIndex;

            if (raiseEvent)
            {
                _onSlideChanged?.Invoke(this);
            }

            return this;
        }

        /// <summary>
        /// Returns an observable that tracks the active slide index.
        /// </summary>
        public IObservable<int> AsObservable() => _observable;

        /// <summary>
        /// Programmatically updates the active slide as part of a two-way binding.
        /// </summary>
        public void SetBoundValue(int value) => SetIndex(value);

        /// <summary>
        /// Moves to the next slide. Does nothing on the last one: the carousel does not wrap around.
        /// </summary>
        public Carousel Next()
        {
            return SetIndex(_currentIndex + 1);
        }

        /// <summary>
        /// Moves to the previous slide. Does nothing on the first one.
        /// </summary>
        public Carousel Previous()
        {
            return SetIndex(_currentIndex - 1);
        }

        private void SlideSettled(HTMLElement slide)
        {
            var index = _slides.IndexOf(slide);

            if (index == _currentIndex) _isScrollingToCurrent = false;
            else if (!_isScrollingToCurrent) SetIndex(index);
        }

        // How it moves is said in the stylesheet, which is where a theme or a reader who wants less motion makes it a cut.
        private void ScrollToCurrent(bool isInstant)
        {
            if (_slides.Count == 0 || _viewport.clientWidth == 0) return; // not shown yet: the resize observer comes back to it

            var left = _slides[_currentIndex].offsetLeft - _slides[0].offsetLeft;

            if (Math.Abs(_viewport.scrollLeft - left) < 1) return;

            _isScrollingToCurrent = true;
            Transpose.Script.Write("{0}.scrollTo({ left: {1}, behavior: {2} })", _viewport, left, isInstant ? "instant" : "auto");
        }

        // A slide out of view is still in the document, so without this Tab walks through controls nobody can see.
        private void UpdateSlides()
        {
            for (var i = 0; i < _slides.Count; i++)
            {
                _slides[i].setAttribute("aria-label", $"{i + 1} / {_slides.Count}");

                if (i == _currentIndex) _slides[i].removeAttribute("inert");
                else                    _slides[i].setAttribute("inert", "");
            }

            ScrollTabStop.Refresh(_viewport); // inert decides whether there is anything in it to focus
        }

        // Only from the carousel's own buttons and its viewport: an arrow key inside a slide belongs to what the slide holds.
        private void OnKeyDown(Event e)
        {
            var ev     = e.As<KeyboardEvent>();
            var target = ev.target.As<HTMLElement>();

            if (ev.altKey || ev.ctrlKey || ev.metaKey || ev.shiftKey) return;
            if (target != _viewport && !_controls.contains(target) && !_indicators.contains(target)) return;

            switch (ev.key)
            {
                case "ArrowLeft":  Previous();                  break;
                case "ArrowRight": Next();                      break;
                case "Home":       SetIndex(0);                 break;
                case "End":        SetIndex(_slides.Count - 1); break;
                default:           return;
            }

            StopEvent(ev);

            if (_indicators.contains(target)) _indicators.children[(uint)_currentIndex].As<HTMLElement>().focus();
        }

        private void UpdateControls()
        {
            var focused = document.activeElement;

            _prevButton.disabled = _currentIndex == 0;
            _nextButton.disabled = _currentIndex >= _slides.Count - 1;

            // A disabled button drops the focus to the page: the arrow that still works takes it instead
            if (focused == _prevButton && _prevButton.disabled && !_nextButton.disabled) _nextButton.focus();
            if (focused == _nextButton && _nextButton.disabled && !_prevButton.disabled) _prevButton.focus();

            _prevButton.UpdateClassIf(_prevButton.disabled, "tss-disabled");
            _nextButton.UpdateClassIf(_nextButton.disabled, "tss-disabled");
        }

        private void UpdateIndicators()
        {
            // Slides are only ever added, so the dots are too: rebuilding them would drop the focus of the one pressed
            while (_indicators.children.length < _slides.Count)
            {
                var index = (int)_indicators.children.length;
                var added = UI.Button(Att("tss-carousel-indicator", type: "button", ariaLabel: $"Go to slide {index + 1}"));
                added.addEventListener("click", _ => SetIndex(index));
                _indicators.appendChild(added);
            }

            for (var i = 0; i < _slides.Count; i++)
            {
                var dot = _indicators.children[(uint)i].As<HTMLElement>();
                dot.UpdateClassIf(i == _currentIndex, "tss-active");

                if (i == _currentIndex) dot.setAttribute("aria-current", "true");
                else                    dot.removeAttribute("aria-current");
            }
        }

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public override HTMLElement Render() => InnerElement;
    }
}