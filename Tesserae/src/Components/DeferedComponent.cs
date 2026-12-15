using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using static Transpose.Core.dom;
using static Tesserae.UI;
using TNT;
using static TNT.T;

namespace Tesserae
{
    // This class has a different name than the static method in the UI class due to a bug in the bridge compiler that ends up calling the wrong constructor.
    // It is also internal to Tesserae to hide it from the compiler, which then exposes only the IDefer interface
    /// <summary>
    /// A placeholder that asynchronously loads its real content from a Task, optionally showing a loading state
    /// while waiting.
    /// </summary>
    [Transpose.Name("tss.DC")]
    internal sealed class DeferedComponent : IDefer
    {
        private readonly IComponent             _loadMessage;
        private readonly Func<Task<IComponent>> _asyncGenerator;
        private          Spinner                _defaultLoadingMessageIfAny;
        private          bool                   _needsRefresh, _waitForComponentToBeMountedBeforeFullyInitiatingRender, _renderHasBeenCalled;
        private          DebouncerWithMaxDelay  _debouncer;
        private          int _loadingMessageDelay = 1000;
        private          TaskCompletionSource<bool> _refreshCompleted;

        //What the content on screen had scrolled to, kept from the moment it is taken away until the content that
        //replaces it is in: straight away, or after the loading message has been shown in between.
        private KeptScroll _keptScroll;
        private double     _keptHeight;
        private bool       _showsContent;
        private bool       _resetStateOnRefresh;

        //A refresh is complete when its content is in and every Defer inside that content has its first result.
        //Until then the content is shorter than it will be, so what was kept is held in place: see Settle.
        private Settling                  _collecting, _holding;
        private TaskCompletionSource<bool> _settled;

        //A Defer inside content that never finishes must not hold the page for ever.
        private const int    SettleLimitInMs = 5000;
        private const string DeferMarker     = "__tssDefer";


        private int id = 0;
        private DeferedComponent(Func<Task<IComponent>> asyncGenerator, IComponent loadMessage, Spinner defaultLoadingMessageIfAny)
        {
            if (loadMessage is null)
                throw new ArgumentNullException(nameof(loadMessage));

            _loadMessage                                            = loadMessage;
            _asyncGenerator                                         = asyncGenerator ?? throw new ArgumentNullException(nameof(asyncGenerator));
            _defaultLoadingMessageIfAny                             = defaultLoadingMessageIfAny;
            _needsRefresh                                           = true;
            _waitForComponentToBeMountedBeforeFullyInitiatingRender = true; // 2020-07-02 DWR: This has only just become configurable and the default value matches the previous behaviour - wait for DomObserver.WhenMounted in Render() before calling TriggerRefresh()
            _renderHasBeenCalled                                    = false;
            Container                                               = DIV(loadMessage.Render());

            //A property, not an attribute: it is how a Defer inside this one's content finds it, see JoinEnclosingDefer.
            Container[DeferMarker] = this;

            _debouncer = new DebouncerWithMaxDelay(() => TriggerRefresh());

        }

        internal static DeferedComponent Create(Func<Task<IComponent>> asyncGenerator, IComponent loadMessage)
        {
            if (asyncGenerator is null)
                throw new ArgumentNullException(nameof(asyncGenerator));

            Spinner defaultLoadingMessage;

            if (loadMessage is null)
            {
                // Hidden until the delay has passed (tss.common.css), so a quick load never shows it.
                defaultLoadingMessage = Spinner().XSmall().Class("tss-defer-loading-msg");
                loadMessage           = defaultLoadingMessage;
            }
            else
            {
                defaultLoadingMessage = null;
            }
            return new DeferedComponent(asyncGenerator, loadMessage, defaultLoadingMessage);
        }

        internal static DeferedComponent Create(Func<Task<IComponent>> asyncGenerator) => Create(asyncGenerator, null);

        /// <summary>
        /// Refreshes the component's rendered state.
        /// </summary>
        public void Refresh()
        {
            _needsRefresh = true;
            _debouncer.RaiseOnValueChanged();
        }

        /// <summary>
        /// Refreshes the async.
        /// </summary>
        public Task RefreshAsync()
        {
            if (_refreshCompleted is null) _refreshCompleted = new TaskCompletionSource<bool>();

            _needsRefresh = true;
            _debouncer.RaiseOnValueChanged();
            return _refreshCompleted.Task;
        }

        /// <summary>
        /// The milliseconds must be a value of at least one, trying to disable Debounce by passing a zero (or negative) value is not supported
        public IDefer Debounce(int delayInMs, int millisecondsForLoadingMessage = 1000)
        {
            _debouncer = new DebouncerWithMaxDelay(() => TriggerRefresh(), delayInMs: delayInMs);
            _loadingMessageDelay = millisecondsForLoadingMessage;
            return this;
        }

        /// <summary>
        /// Configures the component to debounce.
        /// </summary>
        public IDefer Debounce(int delayInMs, int maxDelayInMs, int millisecondsForLoadingMessage = 1000)
        {
            _debouncer = new DebouncerWithMaxDelay(() => TriggerRefresh(), delayInMs: delayInMs, maxDelayInMs: maxDelayInMs);
            _loadingMessageDelay = millisecondsForLoadingMessage;
            return this;
        }

        /// <summary>
        /// By default, the component will generate an empty container and only start to initiate the data retrieval and full rendering process when it is mounted in the DOM (so that things like height calculations may be performed accurately, which require that
        /// the component exist in its expected location in the DOM) but this can be expensive if rendering many items. If it is known that the component is immediately going to be mounted then this method may be called and the DomObserver.WhenMounted logic will
        /// be bypassed and replaced with a simple setTimeout of very short duration (to allow the immediate rendering of the element to take place).
        /// </summary>
        public IDefer DoNotWaitForComponentMountingBeforeRendering()
        {
            _waitForComponentToBeMountedBeforeFullyInitiatingRender = false;
            return this;
        }

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public HTMLElement Render()
        {
            // 2020-07-02 DWR: Don't repeat the TriggerRefresh-when-ready logic if it's already been performed once for this component - the TriggerRefresh method checks the _needsRefresh flag and so wouldn't initiate any work but we would still be causing work
            // ork for ourselves if we needlessly called it and we're registering additional callbacks that is wasteful (particuarly DomObserver.WhenMounted can be expensive if there are many components registered, so that's the primary case to improve here)
            if (!_renderHasBeenCalled)
            {
                if (_waitForComponentToBeMountedBeforeFullyInitiatingRender)
                {
                    // Wait until we know that the container has been mounted before starting to load the content and render fully - this is the ideal case because we know for sure that we're rendering directly into the DOM and that any height-based calculations,
                    // for example, will give accurate results. However, if we're rendering a lot of items then DomObserver.WhenMounted gets expensive because every time that the DOM has a new item added, the DomObserver has to check whether it affects the mounted
                    // state of any of the elements registered with it (which requires a lot of DOM-walking).
                    DomObserver.WhenMounted(Container, () =>
                    {
                        JoinEnclosingDefer();
                        Refresh();
                    });
                }
                else
                {
                    // This approach should only be used if it is expected that the element is going to be mounted immediately (to continue the example above, this may be important for things like height calculations - you want the element to be mounterd so that
                    // you get accurate results for things like that). It's technically less "safe" than using DomObserver.WhenMounted but it's also a lot cheaper if many items are being rendered. This is not the default behaviour, it has to be opted into via a
                    // call to the DoNotWaitForComponentMountingBeforeRendering method.
                    setTimeout(_ =>
                    {
                        JoinEnclosingDefer();
                        Refresh();
                    }, 1);
                }
                _renderHasBeenCalled = true;
            }
            return Container;
        }

        internal HTMLElement Container { get; }

        private void TriggerRefresh()
        {
            if (!_needsRefresh) return;

            _needsRefresh = false;

            id++;

            var currentID = id; //Save the last value so we only replace the content if the task that finished is the latest to have been triggered

            window.setTimeout(
                _ =>
                {
                    if (_defaultLoadingMessageIfAny is object)
                    {
                        _defaultLoadingMessageIfAny.Text = "Loading...".t();
                        Container.classList.add("tss-defer-with-loading-msg");
                    }

                    if (currentID == id)
                    {
                        KeepScroll();
                        Release();

                        ClearChildren(Container);
                        Container.appendChild(_loadMessage.Render());
                    }
                },
                _loadingMessageDelay
            );

            _asyncGenerator()
               .ContinueWith(r =>
                {
                    if (currentID == id)
                    {
                        id++;

                        if (_defaultLoadingMessageIfAny is object)
                        {
                            Container.classList.remove("tss-defer-with-loading-msg");
                        }

                        KeepScroll();
                        Release();

                        _collecting = null;

                        ClearChildren(Container);

                        //IsFaulted is asked first: a faulted task is also completed, and reading the Result of
                        //one throws - which left the container empty and a RefreshAsync() never completing.
                        var succeeded = false;

                        if (r.IsFaulted)
                        {
                            //A failed generator has always ended up on the console, by way of an exception
                            //thrown from this callback into FireAndForget. Now it is said outright.
                            ShowFailure(Container, r.Exception);
                        }
                        else if (!r.IsCanceled)
                        {
                            succeeded = true;

                            if (r.Result is object)
                            {
                                var content = r.Result.Render();

                                //Only when something was kept or an enclosing Defer waits: otherwise a refresh
                                //costs what it always did.
                                if (_keptScroll != null || _keptHeight > 0 || _settled != null)
                                {
                                    var settling = new Settling { Scroll = _keptScroll, Height = _keptHeight };

                                    //Registered before the content is added, so it runs after the mount callbacks
                                    //the content registered while it was built, those of its own Defers included.
                                    _collecting = settling;
                                    DomObserver.WhenMounted(content, () => Settle(settling));
                                }

                                Container.appendChild(content);
                            }
                        }

                        //Kept for content only: an error block has nothing in common with what was there.
                        _keptScroll   = null;
                        _keptHeight   = 0;
                        _showsContent = succeeded;

                        if (_collecting == null) CompleteSettled();

                        if (_refreshCompleted is object)
                        {
                            _refreshCompleted.SetResult(succeeded);
                            _refreshCompleted = null;
                        }

                        Tippy.CheckRepositionNeeded(Container);
                    }
                })
               .FireAndForget();
        }

        //Called before anything replaces what the container holds. Only content has a position worth keeping (not the
        //loading message, not an error), and only the first replacement of a refresh sees that content.
        private void KeepScroll()
        {
            if (_resetStateOnRefresh || !_showsContent) return;

            _keptScroll   = KeptScroll.Capture(Container);
            _keptHeight   = IsInScrolledArea() ? Container.offsetHeight : 0;
            _showsContent = false;
        }

        //Whether something around this Defer is scrolled, so that content shorter than before would move the page.
        private bool IsInScrolledArea()
        {
            for (var element = Container.parentElement; element != null; element = element.parentElement)
            {
                if (element.scrollTop > 0) return true;
            }

            return document.scrollingElement != null && document.scrollingElement.scrollTop > 0;
        }

        //Runs once the new content is mounted: puts back what was kept and, while Defers inside the content are
        //still loading, holds the heights the content had, so nothing moves until they are in.
        private void Settle(Settling settling)
        {
            if (_collecting != settling) return;

            _collecting = null;

            if (settling.Scroll != null) settling.Scroll.Restore(Container);

            if (settling.Inner.Count == 0)
            {
                CompleteSettled();
                return;
            }

            if (settling.Height > 0)
            {
                settling.MinHeight        = Container.style.minHeight;
                Container.style.minHeight = settling.Height + "px";
            }

            if (settling.Scroll != null) settling.Scroll.HoldHeight();

            _holding = settling;

            WaitForInnerDefersAsync(settling).FireAndForget();
        }

        private async Task WaitForInnerDefersAsync(Settling settling)
        {
            await Task.WhenAny(Task.WhenAll(settling.Inner), Task.Delay(SettleLimitInMs));

            //A newer refresh has already released it.
            if (_holding != settling) return;

            Release();
            CompleteSettled();
        }

        private void Release()
        {
            var holding = _holding;

            if (holding == null) return;

            _holding = null;

            if (holding.Height > 0) Container.style.minHeight = holding.MinHeight;
            if (holding.Scroll != null) holding.Scroll.ReleaseHeight();
        }

        //Called once this Defer is mounted, before its first load starts. When it sits inside the content of a
        //Defer that is refreshing, that Defer waits for this one's first result before it calls its refresh complete.
        private void JoinEnclosingDefer()
        {
            for (var element = Container.parentElement; element != null; element = element.parentElement)
            {
                if (!element.HasOwnProperty(DeferMarker)) continue;

                var enclosing = element[DeferMarker].As<DeferedComponent>();

                if (enclosing._collecting == null) return;

                if (_settled == null) _settled = new TaskCompletionSource<bool>();

                enclosing._collecting.Inner.Add(_settled.Task);

                return;
            }
        }

        private void CompleteSettled()
        {
            if (_settled == null) return;

            var settled = _settled;

            _settled = null;

            settled.SetResult(true);
        }

        private sealed class Settling
        {
            public KeptScroll  Scroll;
            public double      Height;
            public string      MinHeight;
            public List<Task>  Inner = new List<Task>();
        }

        /// <summary>
        /// The content of each refresh starts at the top, as if it were shown for the first time.
        /// </summary>
        internal void ResetStateOnRefresh() => _resetStateOnRefresh = true;

        /// <summary>
        /// Puts the error of a failed generator in <paramref name="container"/> and on the console.
        /// </summary>
        internal static void ShowFailure(HTMLElement container, AggregateException failure)
        {
            //A task wraps what its generator threw, and the wrapper only says "One or more errors occurred".
            var causes = new List<string>();

            foreach (var inner in failure.Flatten().InnerExceptions)
            {
                console.error("Defer: the generator failed", inner);

                causes.Add(inner.ToString());
            }

            if (causes.Count == 0)
            {
                console.error("Defer: the generator failed", failure);

                causes.Add(failure.ToString());
            }

            container.appendChild(TextBlock("Error rendering async element").Danger().Render());
            container.appendChild(TextBlock(string.Join("\n", causes)).XSmall().Render());
        }

        internal static DeferedComponent Observe<T1>(IObservable<T1> o1, Func<T1, Task<IComponent>> asyncGenerator, IComponent loadMessage = null)
        {
            var d = Create(() => asyncGenerator(o1.Value), loadMessage);

            DomObserver.WhenMounted(d.Container, () =>
            {
                o1.ObserveFutureChanges(DoRefresh);

                DomObserver.WhenRemoved(d.Container, () =>
                {
                    o1.StopObserving(DoRefresh);
                });
            });


            void DoRefresh<T>(T val)
            {
                d.Refresh();
            }

            return d;
        }

        internal static DeferedComponent Observe<T1, T2>(IObservable<T1> o1, IObservable<T2> o2, Func<T1, T2, Task<IComponent>> asyncGenerator, IComponent loadMessage = null)
        {
            var d = Create(() => asyncGenerator(o1.Value, o2.Value), loadMessage);

            DomObserver.WhenMounted(d.Container, () =>
            {
                o1.ObserveFutureChanges(DoRefresh);
                o2.ObserveFutureChanges(DoRefresh);

                DomObserver.WhenRemoved(d.Container, () =>
                {
                    o1.StopObserving(DoRefresh);
                    o2.StopObserving(DoRefresh);
                });
            });

            void DoRefresh<T>(T val)
            {
                d.Refresh();
            }

            return d;
        }

        internal static DeferedComponent Observe<T1, T2, T3>(IObservable<T1> o1, IObservable<T2> o2, IObservable<T3> o3, Func<T1, T2, T3, Task<IComponent>> asyncGenerator, IComponent loadMessage = null)
        {
            var d = Create(() => asyncGenerator(o1.Value, o2.Value, o3.Value), loadMessage);

            DomObserver.WhenMounted(d.Container, () =>
            {
                o1.ObserveFutureChanges(DoRefresh);
                o2.ObserveFutureChanges(DoRefresh);
                o3.ObserveFutureChanges(DoRefresh);

                DomObserver.WhenRemoved(d.Container, () =>
                {
                    o1.StopObserving(DoRefresh);
                    o2.StopObserving(DoRefresh);
                    o3.StopObserving(DoRefresh);
                });
            });

            void DoRefresh<T>(T val)
            {
                d.Refresh();
            }

            return d;
        }

        internal static DeferedComponent Observe<T1, T2, T3, T4>(IObservable<T1> o1, IObservable<T2> o2, IObservable<T3> o3, IObservable<T4> o4, Func<T1, T2, T3, T4, Task<IComponent>> asyncGenerator, IComponent loadMessage = null)
        {
            var d = Create(() => asyncGenerator(o1.Value, o2.Value, o3.Value, o4.Value), loadMessage);

            DomObserver.WhenMounted(d.Container, () =>
            {
                o1.ObserveFutureChanges(DoRefresh);
                o2.ObserveFutureChanges(DoRefresh);
                o3.ObserveFutureChanges(DoRefresh);
                o4.ObserveFutureChanges(DoRefresh);

                DomObserver.WhenRemoved(d.Container, () =>
                {
                    o1.StopObserving(DoRefresh);
                    o2.StopObserving(DoRefresh);
                    o3.StopObserving(DoRefresh);
                    o4.StopObserving(DoRefresh);
                });
            });

            void DoRefresh<T>(T val)
            {
                d.Refresh();
            }

            return d;
        }

        internal static DeferedComponent Observe<T1, T2, T3, T4, T5>(IObservable<T1> o1, IObservable<T2> o2, IObservable<T3> o3, IObservable<T4> o4, IObservable<T5> o5, Func<T1, T2, T3, T4, T5, Task<IComponent>> asyncGenerator, IComponent loadMessage = null)
        {
            var d = Create(() => asyncGenerator(o1.Value, o2.Value, o3.Value, o4.Value, o5.Value), loadMessage);

            DomObserver.WhenMounted(d.Container, () =>
            {
                o1.ObserveFutureChanges(DoRefresh);
                o2.ObserveFutureChanges(DoRefresh);
                o3.ObserveFutureChanges(DoRefresh);
                o4.ObserveFutureChanges(DoRefresh);
                o5.ObserveFutureChanges(DoRefresh);

                DomObserver.WhenRemoved(d.Container, () =>
                {
                    o1.StopObserving(DoRefresh);
                    o2.StopObserving(DoRefresh);
                    o3.StopObserving(DoRefresh);
                    o4.StopObserving(DoRefresh);
                    o5.StopObserving(DoRefresh);
                });
            });

            void DoRefresh<T>(T val)
            {
                d.Refresh();
            }

            return d;
        }

        internal static DeferedComponent Observe<T1, T2, T3, T4, T5, T6>(IObservable<T1> o1, IObservable<T2> o2, IObservable<T3> o3, IObservable<T4> o4, IObservable<T5> o5, IObservable<T6> o6, Func<T1, T2, T3, T4, T5, T6, Task<IComponent>> asyncGenerator, IComponent loadMessage = null)
        {
            var d = Create(() => asyncGenerator(o1.Value, o2.Value, o3.Value, o4.Value, o5.Value, o6.Value), loadMessage);

            DomObserver.WhenMounted(d.Container, () =>
            {
                o1.ObserveFutureChanges(DoRefresh);
                o2.ObserveFutureChanges(DoRefresh);
                o3.ObserveFutureChanges(DoRefresh);
                o4.ObserveFutureChanges(DoRefresh);
                o5.ObserveFutureChanges(DoRefresh);
                o6.ObserveFutureChanges(DoRefresh);

                DomObserver.WhenRemoved(d.Container, () =>
                {
                    o1.StopObserving(DoRefresh);
                    o2.StopObserving(DoRefresh);
                    o3.StopObserving(DoRefresh);
                    o4.StopObserving(DoRefresh);
                    o5.StopObserving(DoRefresh);
                    o6.StopObserving(DoRefresh);
                });
            });

            void DoRefresh<T>(T val)
            {
                d.Refresh();
            }

            return d;
        }

        internal static DeferedComponent Observe<T1, T2, T3, T4, T5, T6, T7>(IObservable<T1> o1, IObservable<T2> o2, IObservable<T3> o3, IObservable<T4> o4, IObservable<T5> o5, IObservable<T6> o6, IObservable<T7> o7, Func<T1, T2, T3, T4, T5, T6, T7, Task<IComponent>> asyncGenerator, IComponent loadMessage = null)
        {
            var d = Create(() => asyncGenerator(o1.Value, o2.Value, o3.Value, o4.Value, o5.Value, o6.Value, o7.Value), loadMessage);

            DomObserver.WhenMounted(d.Container, () =>
            {
                o1.ObserveFutureChanges(DoRefresh);
                o2.ObserveFutureChanges(DoRefresh);
                o3.ObserveFutureChanges(DoRefresh);
                o4.ObserveFutureChanges(DoRefresh);
                o5.ObserveFutureChanges(DoRefresh);
                o6.ObserveFutureChanges(DoRefresh);
                o7.ObserveFutureChanges(DoRefresh);

                DomObserver.WhenRemoved(d.Container, () =>
                {
                    o1.StopObserving(DoRefresh);
                    o2.StopObserving(DoRefresh);
                    o3.StopObserving(DoRefresh);
                    o4.StopObserving(DoRefresh);
                    o5.StopObserving(DoRefresh);
                    o6.StopObserving(DoRefresh);
                    o7.StopObserving(DoRefresh);
                });
            });

            void DoRefresh<T>(T val)
            {
                d.Refresh();
            }

            return d;
        }

        internal static DeferedComponent Observe<T1, T2, T3, T4, T5, T6, T7, T8>(IObservable<T1> o1, IObservable<T2> o2, IObservable<T3> o3, IObservable<T4> o4, IObservable<T5> o5, IObservable<T6> o6, IObservable<T7> o7, IObservable<T8> o8, Func<T1, T2, T3, T4, T5, T6, T7, T8, Task<IComponent>> asyncGenerator, IComponent loadMessage = null)
        {
            var d = Create(() => asyncGenerator(o1.Value, o2.Value, o3.Value, o4.Value, o5.Value, o6.Value, o7.Value, o8.Value), loadMessage);

            DomObserver.WhenMounted(d.Container, () =>
            {
                o1.ObserveFutureChanges(DoRefresh);
                o2.ObserveFutureChanges(DoRefresh);
                o3.ObserveFutureChanges(DoRefresh);
                o4.ObserveFutureChanges(DoRefresh);
                o5.ObserveFutureChanges(DoRefresh);
                o6.ObserveFutureChanges(DoRefresh);
                o7.ObserveFutureChanges(DoRefresh);
                o8.ObserveFutureChanges(DoRefresh);

                DomObserver.WhenRemoved(d.Container, () =>
                {
                    o1.StopObserving(DoRefresh);
                    o2.StopObserving(DoRefresh);
                    o3.StopObserving(DoRefresh);
                    o4.StopObserving(DoRefresh);
                    o5.StopObserving(DoRefresh);
                    o6.StopObserving(DoRefresh);
                    o7.StopObserving(DoRefresh);
                    o8.StopObserving(DoRefresh);
                });
            });

            void DoRefresh<T>(T val)
            {
                d.Refresh();
            }

            return d;
        }

        internal static DeferedComponent Observe<T1, T2, T3, T4, T5, T6, T7, T8, T9>(IObservable<T1> o1, IObservable<T2> o2, IObservable<T3> o3, IObservable<T4> o4, IObservable<T5> o5, IObservable<T6> o6, IObservable<T7> o7, IObservable<T8> o8, IObservable<T9> o9, Func<T1, T2, T3, T4, T5, T6, T7, T8, T9, Task<IComponent>> asyncGenerator, IComponent loadMessage = null)
        {
            var d = Create(() => asyncGenerator(o1.Value, o2.Value, o3.Value, o4.Value, o5.Value, o6.Value, o7.Value, o8.Value, o9.Value), loadMessage);

            DomObserver.WhenMounted(d.Container, () =>
            {
                o1.ObserveFutureChanges(DoRefresh);
                o2.ObserveFutureChanges(DoRefresh);
                o3.ObserveFutureChanges(DoRefresh);
                o4.ObserveFutureChanges(DoRefresh);
                o5.ObserveFutureChanges(DoRefresh);
                o6.ObserveFutureChanges(DoRefresh);
                o7.ObserveFutureChanges(DoRefresh);
                o8.ObserveFutureChanges(DoRefresh);
                o9.ObserveFutureChanges(DoRefresh);

                DomObserver.WhenRemoved(d.Container, () =>
                {
                    o1.StopObserving(DoRefresh);
                    o2.StopObserving(DoRefresh);
                    o3.StopObserving(DoRefresh);
                    o4.StopObserving(DoRefresh);
                    o5.StopObserving(DoRefresh);
                    o6.StopObserving(DoRefresh);
                    o7.StopObserving(DoRefresh);
                    o8.StopObserving(DoRefresh);
                    o9.StopObserving(DoRefresh);
                });
            });

            void DoRefresh<T>(T val)
            {
                d.Refresh();
            }

            return d;
        }

        internal static DeferedComponent Observe<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(IObservable<T1> o1, IObservable<T2> o2, IObservable<T3> o3, IObservable<T4> o4, IObservable<T5> o5, IObservable<T6> o6, IObservable<T7> o7, IObservable<T8> o8, IObservable<T9> o9, IObservable<T10> o10, Func<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, Task<IComponent>> asyncGenerator, IComponent loadMessage = null)
        {
            var d = Create(() => asyncGenerator(o1.Value, o2.Value, o3.Value, o4.Value, o5.Value, o6.Value, o7.Value, o8.Value, o9.Value, o10.Value), loadMessage);

            DomObserver.WhenMounted(d.Container, () =>
            {
                o1.ObserveFutureChanges(DoRefresh);
                o2.ObserveFutureChanges(DoRefresh);
                o3.ObserveFutureChanges(DoRefresh);
                o4.ObserveFutureChanges(DoRefresh);
                o5.ObserveFutureChanges(DoRefresh);
                o6.ObserveFutureChanges(DoRefresh);
                o7.ObserveFutureChanges(DoRefresh);
                o8.ObserveFutureChanges(DoRefresh);
                o9.ObserveFutureChanges(DoRefresh);
                o10.ObserveFutureChanges(DoRefresh);

                DomObserver.WhenRemoved(d.Container, () =>
                {
                    o1.StopObserving(DoRefresh);
                    o2.StopObserving(DoRefresh);
                    o3.StopObserving(DoRefresh);
                    o4.StopObserving(DoRefresh);
                    o5.StopObserving(DoRefresh);
                    o6.StopObserving(DoRefresh);
                    o7.StopObserving(DoRefresh);
                    o8.StopObserving(DoRefresh);
                    o9.StopObserving(DoRefresh);
                    o10.StopObserving(DoRefresh);
                });
            });

            void DoRefresh<T>(T val)
            {
                d.Refresh();
            }

            return d;
        }
    }
}