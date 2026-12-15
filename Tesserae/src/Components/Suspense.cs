using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TNT;
using static Transpose.Core.dom;
using static Tesserae.UI;
using static TNT.T;

namespace Tesserae
{
    /// <summary>
    /// A boundary around content that has to be loaded. It shows a fallback until the first content is ready, and
    /// on every later load keeps the content on screen, usable, until the new content is ready: there is no
    /// loading state between two versions of the content and no jump.
    /// </summary>
    /// <remarks>
    /// <para>The new content is built in a hidden slot inside the boundary, so it lays out at the boundary's size
    /// and its own mount callbacks run. A <see cref="Suspense"/> or <c>Defer</c> inside it joins this boundary when
    /// it is mounted, and the new content is shown only once each of them has its first result: content arrives
    /// whole, never in parts. Nothing has to be declared for that; the boundary is found through the DOM.</para>
    /// <para>The swap moves the new content into place without adding it again, and carries over what the old
    /// content held: the scroll position of every scrolled element and the focused field with its caret.</para>
    /// <para>The values a load depends on are passed explicitly. Nothing is tracked automatically.</para>
    /// </remarks>
    [Transpose.Name("tss.Suspense")]
    public sealed class Suspense : IComponent
    {
        //A Defer or Suspense inside content that never finishes must not hold the new content back for ever.
        private const int SettleLimitInMs = 10_000;

        private const string BoundaryMarker = "__tssSuspense";
        private const string SlotMarker     = "__tssSuspenseSlot";

        private readonly HTMLElement                               _container;
        private readonly Func<CancellationToken, Task<IComponent>> _load;
        private readonly List<Action>                              _startObserving = new List<Action>();
        private readonly List<Action>                              _stopObserving  = new List<Action>();
        private readonly SettableObservable<bool>                  _isPending      = new SettableObservable<bool>(false);
        private readonly List<TaskCompletionSource<bool>>          _refreshes      = new List<TaskCompletionSource<bool>>();

        private IComponent                             _fallback;
        private Func<Exception, Action, IComponent>    _errorFallback;
        private bool                                   _resetStateOnRefresh;

        private HTMLElement             _current;
        private Slot                    _staging;
        private CancellationTokenSource _cancellation;
        private int                     _version;
        private bool                    _rendered, _scheduled, _showsContent;

        //Completed the first time content (or an error) is shown: what an enclosing boundary waits for.
        private TaskCompletionSource<bool> _firstShown;

        internal Suspense(Func<CancellationToken, Task<IComponent>> load)
        {
            _load      = load ?? throw new ArgumentNullException(nameof(load));
            _container = DIV();
            _container.className = "tss-suspense";
            _container[BoundaryMarker] = this;
        }

        /// <summary>
        /// Shown until the first content is ready. Without one, the toolkit's spinner shows once a short delay
        /// has passed. Later loads keep the content on screen instead.
        /// </summary>
        public Suspense Fallback(IComponent fallback)
        {
            _fallback = fallback;
            return this;
        }

        /// <summary>
        /// Shown when a load fails, in place of the content. <c>reset</c> loads again. Without one, the boundary
        /// shows the error's message and a Retry button.
        /// </summary>
        public Suspense ErrorFallback(Func<Exception, Action, IComponent> render)
        {
            _errorFallback = render;
            return this;
        }

        /// <summary>
        /// The content of each load starts at the top, as if it were shown for the first time: no scroll position
        /// or focus is carried over from the content it replaces.
        /// </summary>
        public Suspense ResetStateOnRefresh()
        {
            _resetStateOnRefresh = true;
            return this;
        }

        /// <summary>
        /// True while a load runs and the content on screen is the previous one.
        /// </summary>
        public IObservable<bool> IsPending => _isPending;

        /// <summary>
        /// Loads again with the current values of the sources.
        /// </summary>
        public void Refresh() => Schedule();

        /// <summary>
        /// Loads again; completes when the new content is on screen (true) or the load failed (false).
        /// </summary>
        public Task<bool> RefreshAsync()
        {
            var refresh = new TaskCompletionSource<bool>();
            _refreshes.Add(refresh);
            Schedule();
            return refresh.Task;
        }

        /// <summary>
        /// Renders the boundary's element.
        /// </summary>
        public HTMLElement Render()
        {
            if (_rendered) return _container;

            _rendered = true;

            ShowNow(_fallback is object ? _fallback.Render() : DefaultFallback());

            DomObserver.WhenMounted(_container, () =>
            {
                JoinEnclosingBoundary(_container, () => FirstShown);

                foreach (var start in _startObserving) start();

                DomObserver.WhenRemoved(_container, () =>
                {
                    foreach (var stop in _stopObserving) stop();

                    if (_cancellation is object) _cancellation.Cancel();
                });

                Schedule();
            });

            return _container;
        }

        internal void Source<T>(IObservable<T> source)
        {
            ObservableEvent.ValueChanged<T> onChange = _ => Schedule();

            _startObserving.Add(() => source.ObserveFutureChanges(onChange));
            _stopObserving.Add(() => source.StopObserving(onChange));
        }

        private Task<bool> FirstShown
        {
            get
            {
                if (_firstShown is null) _firstShown = new TaskCompletionSource<bool>();
                return _firstShown.Task;
            }
        }

        //Several sources changing together start one load.
        private void Schedule()
        {
            if (_scheduled) return;

            _scheduled = true;

            setTimeout(_ =>
            {
                _scheduled = false;
                StartLoad().FireAndForget();
            }, 0);
        }

        private async Task StartLoad()
        {
            var version = ++_version;

            if (_cancellation is object) _cancellation.Cancel();

            var cancellation = new CancellationTokenSource();
            _cancellation = cancellation;

            if (_showsContent)
            {
                _isPending.Value = true;
                _container.classList.add("tss-suspense-pending");
                _container.setAttribute("aria-busy", "true");
            }

            IComponent content;

            try
            {
                content = await _load(cancellation.Token);
            }
            catch (Exception e)
            {
                if (version != _version || cancellation.IsCancellationRequested) return;

                ShowError(e);
                return;
            }

            if (version != _version || cancellation.IsCancellationRequested) return;

            await StageAsync(version, content is object ? content.Render() : DIV());
        }

        //Builds the new content out of sight and shows it once every boundary inside it has its first result.
        private async Task StageAsync(int version, HTMLElement content)
        {
            DropStaging();

            var slot = new Slot(DIV(content));
            slot.Element.className = "tss-suspense-slot tss-suspense-staging";
            slot.Element.setAttribute("aria-hidden", "true");
            slot.Element.setAttribute("inert", "");
            slot.Element[SlotMarker] = slot;

            _staging = slot;
            _container.classList.add("tss-suspense-staging-active");

            //Registered before the slot is added, so it runs after the mount callbacks the content registered
            //while it was built, those of the boundaries inside it included, which is when they join.
            var mounted = new TaskCompletionSource<bool>();
            DomObserver.WhenMounted(slot.Element, () => mounted.SetResult(true));

            _container.appendChild(slot.Element);

            await mounted.Task;

            slot.Open = false;

            if (slot.Inner.Count > 0)
            {
                await Task.WhenAny(Task.WhenAll(slot.Inner), Task.Delay(SettleLimitInMs));
            }

            if (version != _version || _staging != slot) return;

            Swap(slot);
        }

        private void Swap(Slot slot)
        {
            var state = (_showsContent && !_resetStateOnRefresh && _current is object) ? ElementState.Capture(_current) : null;

            if (_current is object) _current.remove();

            _staging = null;
            _current = slot.Element;
            _current.className = "tss-suspense-slot";
            _current.removeAttribute("aria-hidden");
            _current.removeAttribute("inert");
            _container.classList.remove("tss-suspense-staging-active");

            if (state is object) state.Restore(_current);

            Settled(true);
        }

        private void ShowError(Exception error)
        {
            //A task wraps what the load threw, and the wrapper only says "One or more errors occurred".
            var cause = error is AggregateException aggregate && aggregate.InnerExceptions.Count == 1 ? aggregate.InnerExceptions[0] : error;

            console.error("Suspense: the load failed. " + cause.ToString());

            DropStaging();

            var view = _errorFallback is object
                ? _errorFallback(cause, Refresh)
                : DefaultError(cause);

            ShowNow(view.Render());
            Settled(false);
        }

        private void ShowNow(HTMLElement content)
        {
            if (_current is object) _current.remove();

            _current = DIV(content);
            _current.className = "tss-suspense-slot";
            _container.insertBefore(_current, _container.firstChild);
        }

        private void DropStaging()
        {
            if (_staging is null) return;

            _staging.Element.remove();
            _staging = null;
            _container.classList.remove("tss-suspense-staging-active");
        }

        private void Settled(bool succeeded)
        {
            _showsContent = succeeded;

            _isPending.Value = false;
            _container.classList.remove("tss-suspense-pending");
            _container.removeAttribute("aria-busy");

            if (_firstShown is object && !_firstShown.Task.IsCompleted) _firstShown.SetResult(succeeded);

            if (_refreshes.Count > 0)
            {
                var refreshes = _refreshes.ToArray();
                _refreshes.Clear();

                foreach (var refresh in refreshes) refresh.SetResult(succeeded);
            }

            Tippy.CheckRepositionNeeded(_container);
        }

        private IComponent DefaultError(Exception error)
        {
            return VStack().Children(
                TextBlock(error.Message).Danger(),
                Button("Retry".t()).OnClick(Refresh));
        }

        private static HTMLElement DefaultFallback()
        {
            //Hidden for a moment (tss.suspense.css), so a quick load never shows it.
            return Spinner().XSmall().Class("tss-suspense-fallback-delayed").Render();
        }

        /// <summary>
        /// Called by a boundary (a <see cref="Suspense"/> or a <c>Defer</c>) once it is mounted. When it sits in the
        /// hidden slot of a Suspense that is building new content, that Suspense waits for <paramref name="firstShown"/>
        /// before it shows the content.
        /// </summary>
        internal static void JoinEnclosingBoundary(HTMLElement element, Func<Task<bool>> firstShown)
        {
            for (var parent = element.parentElement; parent != null; parent = parent.parentElement)
            {
                if (parent.HasOwnProperty(SlotMarker))
                {
                    var slot = parent[SlotMarker].As<Slot>();

                    if (slot.Open) slot.Inner.Add(firstShown());

                    return;
                }

                //The nearest boundary is not building this element: it is already on screen.
                if (parent.HasOwnProperty(BoundaryMarker)) return;
            }
        }

        private sealed class Slot
        {
            public readonly HTMLElement Element;
            public readonly List<Task>  Inner = new List<Task>();
            public          bool        Open  = true;

            public Slot(HTMLElement element) => Element = element;
        }
    }
}
