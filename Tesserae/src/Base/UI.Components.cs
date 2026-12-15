using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Tesserae;
using static Transpose.Core.dom;

namespace Tesserae
{
    /// <summary>
    /// Static class containing factory methods for all Tesserae components and various UI helpers.
    /// </summary>
    [Transpose.Name("tss.UI")]
    [Transpose.SkipTypeClustering]
    public static partial class UI
    {
        static UI()
        {
        }
        /// <summary>
        /// Helper method to capture the current component inline on it's definition, as an out variable
        /// </summary>
        /// <typeparam name="T">Any component implementing <see cref="IComponent"/></typeparam>
        /// <param name="component"></param>
        /// <param name="var">Capture variable</param>
        /// <returns>itself</returns>
        public static T Var<T>(this T component, out T var) where T : IComponent
        {
            var = component;
            return component;
        }

        /// <summary>
        /// Executes an action on the component and returns it.
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="component"></param>
        /// <param name="action"></param>
        /// <returns></returns>
        public static T Do<T>(this T component, Action<T> action) where T : IComponent
        {
            action(component);
            return component;
        }

        /// <summary>
        /// Conditionally returns a component.
        /// </summary>
        public static IComponent If(bool condition, IComponent ifTrue, IComponent ifFalse = null) => condition ? (ifTrue ?? Raw()) : (ifFalse ?? Raw());

        /// <summary>
        /// Conditionally returns a component created by the provided function.
        /// </summary>
        public static IComponent If(bool condition, Func<IComponent> ifTrue, IComponent ifFalse = null) => condition ? (ifTrue?.Invoke() ?? Raw()) : (ifFalse ?? Raw());

        /// <summary>
        /// Conditionally returns one of two components created by the provided functions.
        /// </summary>
        public static IComponent If(bool condition, Func<IComponent> ifTrue, Func<IComponent> ifFalse) => condition ? (ifTrue?.Invoke() ?? Raw()) : (ifFalse?.Invoke() ?? Raw());

        /// <summary>
        /// Adds an ID to the element representing the component.
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="component"></param>
        /// <param name="id"></param>
        /// <returns></returns>
        public static T Id<T>(this T component, string id) where T : IComponent
        {
            if (component is DeferedComponent deferedComponent)
            {
                deferedComponent.Container.id = id;
                return component;
            }

            var el = component.Render();
            el.id = id;

            if (Remembers(el, component)) Remember(component, () => component.Id(id));

            return component;
        }

        /// <summary>
        /// Adds a CSS class to the element representing the component.
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="component"></param>
        /// <param name="id"></param>
        /// <returns></returns>
        public static T Class<T>(this T component, string className) where T : IComponent
        {
            if (className is null) return component;

            var el = component is DeferedComponent deferedComponent
                ? deferedComponent.Container
                : component.Render();

            try
            {
                el.classList.add(className);
            }
            catch
            {
                if (className != null && className.IndexOf(' ') >= 0)
                {
                    foreach (var part in className.Split(' '))
                    {
                        if (!string.IsNullOrEmpty(part))
                        {
                            el.classList.add(part);
                        }
                    }
                }
                else
                {
                    throw;
                }
            }

            if (Remembers(el, component)) Remember(component, () => component.Class(className));

            return component;
        }

        /// <summary>
        /// Remove a CSS class to the element representing the component.
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="component"></param>
        /// <param name="id"></param>
        /// <returns></returns>
        public static T RemoveClass<T>(this T component, string className) where T : IComponent
        {
            if (className is null) return component;

            var el = component is DeferedComponent deferedComponent
                ? deferedComponent.Container
                : component.Render();

            try
            {
                el.classList.remove(className);
            }
            catch
            {
                if (className != null && className.IndexOf(' ') >= 0)
                {
                    foreach (var part in className.Split(' '))
                    {
                        if (!string.IsNullOrEmpty(part))
                        {
                            el.classList.remove(part);
                        }
                    }
                }
                else
                {
                    throw;
                }
            }

            if (Remembers(el, component)) Remember(component, () => component.RemoveClass(className));

            return component;
        }

        /// <summary>
        /// Records on <paramref name="element"/> which component rendered it, so that
        /// <see cref="DeltaComponent"/> reconciles it only with an element of the same component.
        /// </summary>
        /// <remarks>
        /// Called from <see cref="Stack.GetItem"/> and <see cref="Grid.GetItem"/>, which every child
        /// of a container passes through holding the child as an <see cref="IComponent"/>. That is
        /// what makes this work for a component in an application Tesserae cannot see: its type is
        /// known at the point it is added, so nothing has to be declared on the component itself.
        ///
        /// <para>What is recorded is the component's JavaScript constructor, not its
        /// <see cref="Type"/>. Both are one stable object per class, so either compares by
        /// reference, but <c>GetType()</c> builds a type descriptor and that showed up: on a page
        /// that adds 15,000 children it cost 7ms, about 6% of the build. Reading <c>constructor</c>
        /// is a property load, and the same measurement then came back inside the noise. This is the
        /// one place the untyped form is worth it, which is why it is boxed into these two methods
        /// instead of being read at the call sites.</para>
        ///
        /// <para>The marker is a property on the element rather than an attribute, because an
        /// attribute on every child of every container would be serialized into the document.</para>
        /// </remarks>
        internal static void MarkComponent(HTMLElement element, IComponent component)
        {
            if (element is null || component is null) return;

            element[ComponentMarker] = component["constructor"];
        }

        /// <summary>
        /// Gets the marker recorded by <see cref="MarkComponent"/>, or null when the element was
        /// never added through a container - built by hand into a parent, say, rather than with
        /// <see cref="Stack.Add"/>. The value is only ever compared with another of its kind, so it
        /// is returned as an opaque object.
        /// </summary>
        internal static object ComponentOf(HTMLElement element)
        {
            return element.HasOwnProperty(ComponentMarker) ? element[ComponentMarker] : null;
        }

        private const string ComponentMarker = "__tssComponent";

        /// <summary>
        /// Tells a component that swaps out the element it renders what was just applied to it, so
        /// it can apply the same thing to the element that replaces it. Does nothing for every other
        /// component, which is all of them but <see cref="DeltaComponent"/>.
        /// </summary>
        /// <remarks>
        /// The test is a property read on the element the caller already has, not a test of the
        /// component's type. That matters because this sits on the ordinary path of building a page:
        /// <c>.Class()</c> alone is called thousands of times and virtually never on a
        /// DeltaComponent, and a second <c>is</c> in it measured at 22% of the call, against 3% for
        /// the read. A missing property is cheap; deciding whether an object implements an interface
        /// is not.
        /// </remarks>
        /// <summary>
        /// Whether what is being applied to <paramref name="element"/> has to be remembered, which
        /// is only so for a component that may replace the element it renders. Ask before building
        /// the closure to pass <see cref="Remember"/>.
        /// </summary>
        /// <remarks>
        /// One property read and a comparison, and nothing else on the path where the answer is no.
        /// An element nobody marked reads back undefined, which is not the component, so the
        /// missing-property case falls out of the comparison and needs no test of its own. Every
        /// caller passes an element it has just rendered, so there is no null to check either.
        ///
        /// <para>It also settles which component the call belongs to: a DeltaComponent's content
        /// renders that same element, and a class put on the content is not remembered, because it
        /// should go out with the content when that is replaced.</para>
        /// </remarks>
        internal static bool Remembers(HTMLElement element, IComponent component) => element[ReappliesMarker] == component;

        internal static void Remember(IComponent component, Action reapply, bool replayAfterPatch = true)
        {
            component.As<DeltaComponent>().RememberStyling(reapply, replayAfterPatch);
        }

        /// <summary>Written by a component onto the element it renders, when it may later replace it.</summary>
        internal const string ReappliesMarker = "__tssReapplies";


        /// <summary>
        /// Creates a <see cref="Raw"/> component from an HTML element.
        /// </summary>
        /// <param name="element">HTML element to be wrapped</param>
        /// <returns>A new <see cref="Raw"/> component wrapping the provided element.</returns>
        public static Raw Raw(HTMLElement element) => new Raw(element);

        /// <summary>
        /// Creates an empty <see cref="Raw"/> component.
        /// </summary>
        public static Raw Raw() => new Raw();

        /// <summary>
        /// Creates a <see cref="Raw"/> component from another component.
        /// </summary>
        public static Raw Raw(IComponent component) => new Raw(component);

        /// <summary>
        /// Creates an empty component.
        /// </summary>
        public static IComponent Empty() => new Raw();

        /// <summary>
        /// Creates an <see cref="Tesserae.Image"/> component.
        /// </summary>
        public static Image Image(string source, string fallback = null) => new Image(source, fallback);

        /// <summary>
        /// Creates a <see cref="Tesserae.VideoPlayer"/>: the browser's video player with its native controls, whose playback can be read and driven from C#.
        /// </summary>
        /// <param name="source">The URL of the video.</param>
        /// <param name="contentType">Its media type, such as <c>video/mp4</c>.</param>
        public static VideoPlayer VideoPlayer(string source, string contentType = null) => new VideoPlayer(source, contentType);

        /// <summary>
        /// Creates an <see cref="Tesserae.AudioPlayer"/>: a play button, the position and a waveform that is also the seek bar.
        /// </summary>
        /// <param name="source">The URL of the audio.</param>
        /// <param name="contentType">Its media type, such as <c>audio/mpeg</c>.</param>
        public static AudioPlayer AudioPlayer(string source, string contentType = null) => new AudioPlayer(source, contentType);

        /// <summary>
        /// Creates a fully-sandboxed <see cref="Tesserae.Sandbox"/> frame for rendering untrusted HTML / apps,
        /// optionally seeded with HTML content (loaded through <c>srcdoc</c> under a strict Content-Security-Policy).
        /// </summary>
        public static Sandbox Sandbox(string html = null) => new Sandbox(html);

        /// <summary>
        /// Creates a <see cref="Tesserae.Sandbox"/> frame that loads an external URL.
        /// </summary>
        public static Sandbox SandboxUrl(string url) => new Sandbox().FromUrl(url);

        /// <summary>
        /// Creates a <see cref="Tesserae.Card"/> component.
        /// </summary>
        public static Card Card(IComponent content, bool noAnimation = false) => new Card(content, noAnimation);
        /// <summary>
        /// Creates a new, empty <see cref="ResourceCard"/>.
        /// </summary>
        public static ResourceCard ResourceCard() => new ResourceCard();

        /// <summary>
        /// Creates a new <see cref="Plan"/> timeline with the given title.
        /// </summary>
        public static Plan Plan(string title) => new Plan(title);

        /// <summary>
        /// Creates a <see cref="Tesserae.Accordion"/> component.
        /// </summary>
        public static Accordion Accordion(params Expander[] items) => new Accordion(items);

        /// <summary>
        /// Creates a <see cref="Tesserae.Expander"/> component.
        /// </summary>
        public static Expander Expander(string title = null, IComponent content = null) => new Expander(title, content);

        /// <summary>
        /// Creates a <see cref="Tesserae.Badge"/> component.
        /// </summary>
        public static Badge Badge(string text = null) => new Badge(text);

        /// <summary>
        /// Creates a <see cref="Tesserae.Tag"/> component.
        /// </summary>
        public static Tag Tag(string text = null) => new Tag(text);

        /// <summary>
        /// Creates a <see cref="Tesserae.Chip"/> component.
        /// </summary>
        public static Chip Chip(string text = null) => new Chip(text);

        /// <summary>
        /// Creates a <see cref="Tesserae.Avatar"/> component.
        /// </summary>
        public static Avatar Avatar(string image = null, string initials = null) => new Avatar(image, initials);

        /// <summary>
        /// Creates a <see cref="Tesserae.Persona"/> component.
        /// </summary>
        public static Persona Persona(string name = null, string secondaryText = null, string tertiaryText = null, Avatar avatar = null) => new Persona(name, secondaryText, tertiaryText, avatar);

        /// <summary>
        /// Creates a <see cref="Tesserae.PixelAvatar"/> component.
        /// </summary>
        public static PixelAvatar PixelAvatar(byte key, PixelAvatarDesign design = PixelAvatarDesign.Black, PixelAvatarAnimation animation = PixelAvatarAnimation.Idle) => new PixelAvatar(key, design, animation);

        /// <summary>
        /// Creates a <see cref="Tesserae.PixelAvatarBadge"/> component.
        /// </summary>
        public static PixelAvatarBadge PixelAvatarBadge(byte key, PixelAvatarDesign design = PixelAvatarDesign.Black, AvatarSize size = AvatarSize.Medium) => new PixelAvatarBadge(key, design, size);

        /// <summary>
        /// Creates a <see cref="Tesserae.PixelAvatarBadge"/> component wrapping an existing avatar.
        /// </summary>
        public static PixelAvatarBadge PixelAvatarBadge(PixelAvatar avatar, AvatarSize size = AvatarSize.Medium) => new PixelAvatarBadge(avatar, size);

        /// <summary>
        /// Creates a <see cref="Tesserae.Pagination"/> component.
        /// </summary>
        public static Pagination Pagination(int totalItems = 0, int pageSize = 10, int currentPage = 1) => new Pagination(totalItems, pageSize, currentPage);

        /// <summary>
        /// Creates a <see cref="Tesserae.InlinePagination"/>: the compact "3 of 7" pill with a chevron
        /// either side, for stepping through a set one at a time from a toolbar or a modal's header.
        /// </summary>
        public static InlinePagination InlinePagination(int position = 0, int count = 0) => new InlinePagination(position, count);

        /// <summary>
        /// Creates a <see cref="Tesserae.InlineLabel"/>: one small piece of metadata - an optional mark (a
        /// glyph, an image, a square of colour) followed by optional text - of the kind an
        /// <see cref="Tesserae.OmniResult{T}"/> footer is a line of.
        /// </summary>
        public static InlineLabel InlineLabel(string text = null) => new InlineLabel(text);

        /// <summary>
        /// Creates a <see cref="Tesserae.InlineLabel"/> that looks up what it says: it draws as a skeleton
        /// rectangle while the task runs, and takes itself - and the slot it stands in - out of the document
        /// if the task ends without setting any text or mark on it.
        /// </summary>
        public static InlineLabel InlineLabel(System.Func<InlineLabel, System.Threading.Tasks.Task> load) => new InlineLabel(load);

        /// <summary>
        /// Creates a <see cref="Tesserae.CommandBar"/> component.
        /// </summary>
        public static CommandBar CommandBar(params IComponent[] items) => new CommandBar(items);

        /// <summary>
        /// Creates a <see cref="Tesserae.CommandPalette"/> component bound to the
        /// lifetime of <paramref name="host"/> (its global keyboard listener is
        /// attached when <paramref name="host"/> mounts and removed when it is
        /// unmounted).
        /// </summary>
        public static CommandPalette CommandPalette(IComponent host, params CommandPaletteAction[] actions) => new CommandPalette(host, actions);

        /// <summary>
        /// Creates a <see cref="Tesserae.CommandPaletteAction"/> definition.
        /// </summary>
        public static CommandPaletteAction CommandPaletteAction(string id, string name, Action perform = null)
        {
            return new CommandPaletteAction(id, name) { Perform = perform };
        }

        /// <summary>
        /// Creates a <see cref="Tesserae.CommandBarItem"/> component.
        /// </summary>
        public static CommandBarItem CommandBarItem(string text = null, UIcons? icon = null) => new CommandBarItem(text, icon);

        /// <summary>
        /// Creates a <see cref="Tesserae.Skeleton"/> component.
        /// </summary>
        public static Skeleton Skeleton(SkeletonType type = SkeletonType.Line) => new Skeleton(type);

        /// <summary>
        /// Creates a <see cref="Tesserae.Stepper"/> component.
        /// </summary>
        public static Stepper Stepper(params StepperStep[] steps) => new Stepper(steps);

        /// <summary>
        /// Creates a <see cref="Tesserae.StepperStep"/> definition.
        /// </summary>
        public static StepperStep Step(string title, IComponent content, string description = null) => new StepperStep(title, content, description);

        /// <summary>
        /// Creates a <see cref="Tesserae.Carousel"/> component.
        /// </summary>
        public static Carousel Carousel(params IComponent[] slides) => new Carousel(slides);

        /// <summary>
        /// Creates a <see cref="Tesserae.BackgroundArea"/> component.
        /// </summary>
        public static BackgroundArea BackgroundArea(IComponent content) => new BackgroundArea(content);

        /// <summary>
        /// A boundary around content that has to be loaded: shows a fallback until the first content is ready, and on
        /// every later load keeps the content on screen until the new content, with every Suspense or Defer inside it,
        /// is ready. <paramref name="load"/> gets a token that is cancelled when a newer load starts.
        /// </summary>
        public static Suspense Suspense(Func<CancellationToken, Task<IComponent>> load) => new Suspense(load);

        /// <summary>
        /// A <see cref="Tesserae.Suspense"/> that loads again whenever one of the sources changes, with their current values.
        /// </summary>
        public static Suspense Suspense<T1>(IObservable<T1> source1, Func<T1, CancellationToken, Task<IComponent>> load)
        {
            var suspense = new Suspense(ct => load(source1.Value, ct));
            suspense.Source(source1);
            return suspense;
        }

        /// <summary>
        /// A <see cref="Tesserae.Suspense"/> that renders again whenever one of the sources changes. The content is shown once
        /// every Suspense or Defer inside it has its first result.
        /// </summary>
        public static Suspense Suspense<T1>(IObservable<T1> source1, Func<T1, IComponent> render)
        {
            var suspense = new Suspense(ct => Task.FromResult(render(source1.Value)));
            suspense.Source(source1);
            return suspense;
        }

        /// <summary>
        /// A <see cref="Tesserae.Suspense"/> that loads again whenever one of the sources changes, with their current values.
        /// </summary>
        public static Suspense Suspense<T1, T2>(IObservable<T1> source1, IObservable<T2> source2, Func<T1, T2, CancellationToken, Task<IComponent>> load)
        {
            var suspense = new Suspense(ct => load(source1.Value, source2.Value, ct));
            suspense.Source(source1); suspense.Source(source2);
            return suspense;
        }

        /// <summary>
        /// A <see cref="Tesserae.Suspense"/> that renders again whenever one of the sources changes. The content is shown once
        /// every Suspense or Defer inside it has its first result.
        /// </summary>
        public static Suspense Suspense<T1, T2>(IObservable<T1> source1, IObservable<T2> source2, Func<T1, T2, IComponent> render)
        {
            var suspense = new Suspense(ct => Task.FromResult(render(source1.Value, source2.Value)));
            suspense.Source(source1); suspense.Source(source2);
            return suspense;
        }

        /// <summary>
        /// A <see cref="Tesserae.Suspense"/> that loads again whenever one of the sources changes, with their current values.
        /// </summary>
        public static Suspense Suspense<T1, T2, T3>(IObservable<T1> source1, IObservable<T2> source2, IObservable<T3> source3, Func<T1, T2, T3, CancellationToken, Task<IComponent>> load)
        {
            var suspense = new Suspense(ct => load(source1.Value, source2.Value, source3.Value, ct));
            suspense.Source(source1); suspense.Source(source2); suspense.Source(source3);
            return suspense;
        }

        /// <summary>
        /// A <see cref="Tesserae.Suspense"/> that renders again whenever one of the sources changes. The content is shown once
        /// every Suspense or Defer inside it has its first result.
        /// </summary>
        public static Suspense Suspense<T1, T2, T3>(IObservable<T1> source1, IObservable<T2> source2, IObservable<T3> source3, Func<T1, T2, T3, IComponent> render)
        {
            var suspense = new Suspense(ct => Task.FromResult(render(source1.Value, source2.Value, source3.Value)));
            suspense.Source(source1); suspense.Source(source2); suspense.Source(source3);
            return suspense;
        }

        /// <summary>
        /// A <see cref="Tesserae.Suspense"/> that loads again whenever one of the sources changes, with their current values.
        /// </summary>
        public static Suspense Suspense<T1, T2, T3, T4>(IObservable<T1> source1, IObservable<T2> source2, IObservable<T3> source3, IObservable<T4> source4, Func<T1, T2, T3, T4, CancellationToken, Task<IComponent>> load)
        {
            var suspense = new Suspense(ct => load(source1.Value, source2.Value, source3.Value, source4.Value, ct));
            suspense.Source(source1); suspense.Source(source2); suspense.Source(source3); suspense.Source(source4);
            return suspense;
        }

        /// <summary>
        /// A <see cref="Tesserae.Suspense"/> that renders again whenever one of the sources changes. The content is shown once
        /// every Suspense or Defer inside it has its first result.
        /// </summary>
        public static Suspense Suspense<T1, T2, T3, T4>(IObservable<T1> source1, IObservable<T2> source2, IObservable<T3> source3, IObservable<T4> source4, Func<T1, T2, T3, T4, IComponent> render)
        {
            var suspense = new Suspense(ct => Task.FromResult(render(source1.Value, source2.Value, source3.Value, source4.Value)));
            suspense.Source(source1); suspense.Source(source2); suspense.Source(source3); suspense.Source(source4);
            return suspense;
        }

        //Note: the Defer method with optional loadMessage caused a bridge compiler issue when resolving the method, so we provide here both with and without the loadMessage method


        /// <summary>
        /// Creates a deferred component that asynchronously renders its content, optionally re-rendering whenever the supplied observables emit new values.
        /// </summary>
        [Obsolete("Use UI.Suspense: it keeps the content on screen until the new content is ready, and carries scroll and focus over.")]
        public static IDefer Defer(Func<Task<IComponent>>                                   asyncGenerator)                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                         => DeferedComponent.Create(asyncGenerator);
        /// <summary>
        /// Creates a deferred component that asynchronously renders its content, optionally re-rendering whenever the supplied observables emit new values.
        /// </summary>
        [Obsolete("Use UI.Suspense: it keeps the content on screen until the new content is ready, and carries scroll and focus over.")]
        public static IDefer Defer<TComponent>(IObservable<TComponent>                      observableComponent) where TComponent : IComponent                                                                                                                                                                                                                                                                                                                                                                                                                                                                                      => DeferedComponent.Observe(observableComponent, c => c.AsTask());
        /// <summary>
        /// Creates a deferred component that asynchronously renders its content, optionally re-rendering whenever the supplied observables emit new values.
        /// </summary>
        [Obsolete("Use UI.Suspense: it keeps the content on screen until the new content is ready, and carries scroll and focus over.")]
        public static IDefer Defer<T1>(IObservable<T1>                                      o1,             Func<T1, Task<IComponent>> asyncGenerator)                                                                                                                                                                                                                                                                                                                                                                                                                                                                              => DeferedComponent.Observe(o1,                  asyncGenerator);
        /// <summary>
        /// Creates a deferred component that asynchronously renders its content, optionally re-rendering whenever the supplied observables emit new values.
        /// </summary>
        [Obsolete("Use UI.Suspense: it keeps the content on screen until the new content is ready, and carries scroll and focus over.")]
        public static IDefer Defer<T1, T2>(IObservable<T1>                                  o1,             IObservable<T2>            o2, Func<T1, T2, Task<IComponent>> asyncGenerator)                                                                                                                                                                                                                                                                                                                                                                                                                                           => DeferedComponent.Observe(o1,                  o2, asyncGenerator);
        /// <summary>
        /// Creates a deferred component that asynchronously renders its content, optionally re-rendering whenever the supplied observables emit new values.
        /// </summary>
        [Obsolete("Use UI.Suspense: it keeps the content on screen until the new content is ready, and carries scroll and focus over.")]
        public static IDefer Defer<T1, T2, T3>(IObservable<T1>                              o1,             IObservable<T2>            o2, IObservable<T3>                o3, Func<T1, T2, T3, Task<IComponent>> asyncGenerator)                                                                                                                                                                                                                                                                                                                                                                                                    => DeferedComponent.Observe(o1,                  o2, o3, asyncGenerator);
        /// <summary>
        /// Creates a deferred component that asynchronously renders its content, optionally re-rendering whenever the supplied observables emit new values.
        /// </summary>
        [Obsolete("Use UI.Suspense: it keeps the content on screen until the new content is ready, and carries scroll and focus over.")]
        public static IDefer Defer<T1, T2, T3, T4>(IObservable<T1>                          o1,             IObservable<T2>            o2, IObservable<T3>                o3, IObservable<T4>                    o4, Func<T1, T2, T3, T4, Task<IComponent>> asyncGenerator)                                                                                                                                                                                                                                                                                                                                                         => DeferedComponent.Observe(o1,                  o2, o3, o4, asyncGenerator);
        /// <summary>
        /// Creates a deferred component that asynchronously renders its content, optionally re-rendering whenever the supplied observables emit new values.
        /// </summary>
        [Obsolete("Use UI.Suspense: it keeps the content on screen until the new content is ready, and carries scroll and focus over.")]
        public static IDefer Defer<T1, T2, T3, T4, T5>(IObservable<T1>                      o1,             IObservable<T2>            o2, IObservable<T3>                o3, IObservable<T4>                    o4, IObservable<T5>                        o5, Func<T1, T2, T3, T4, T5, Task<IComponent>> asyncGenerator)                                                                                                                                                                                                                                                                                                          => DeferedComponent.Observe(o1,                  o2, o3, o4, o5, asyncGenerator);
        /// <summary>
        /// Creates a deferred component that asynchronously renders its content, optionally re-rendering whenever the supplied observables emit new values.
        /// </summary>
        [Obsolete("Use UI.Suspense: it keeps the content on screen until the new content is ready, and carries scroll and focus over.")]
        public static IDefer Defer<T1, T2, T3, T4, T5, T6>(IObservable<T1>                  o1,             IObservable<T2>            o2, IObservable<T3>                o3, IObservable<T4>                    o4, IObservable<T5>                        o5, IObservable<T6>                            o6, Func<T1, T2, T3, T4, T5, T6, Task<IComponent>> asyncGenerator)                                                                                                                                                                                                                                                       => DeferedComponent.Observe(o1,                  o2, o3, o4, o5, o6, asyncGenerator);
        /// <summary>
        /// Creates a deferred component that asynchronously renders its content, optionally re-rendering whenever the supplied observables emit new values.
        /// </summary>
        [Obsolete("Use UI.Suspense: it keeps the content on screen until the new content is ready, and carries scroll and focus over.")]
        public static IDefer Defer<T1, T2, T3, T4, T5, T6, T7>(IObservable<T1>              o1,             IObservable<T2>            o2, IObservable<T3>                o3, IObservable<T4>                    o4, IObservable<T5>                        o5, IObservable<T6>                            o6, IObservable<T7>                                o7, Func<T1, T2, T3, T4, T5, T6, T7, Task<IComponent>> asyncGenerator)                                                                                                                                                                                                => DeferedComponent.Observe(o1,                  o2, o3, o4, o5, o6, o7, asyncGenerator);
        /// <summary>
        /// Creates a deferred component that asynchronously renders its content, optionally re-rendering whenever the supplied observables emit new values.
        /// </summary>
        [Obsolete("Use UI.Suspense: it keeps the content on screen until the new content is ready, and carries scroll and focus over.")]
        public static IDefer Defer<T1, T2, T3, T4, T5, T6, T7, T8>(IObservable<T1>          o1,             IObservable<T2>            o2, IObservable<T3>                o3, IObservable<T4>                    o4, IObservable<T5>                        o5, IObservable<T6>                            o6, IObservable<T7>                                o7, IObservable<T8>                                    o8, Func<T1, T2, T3, T4, T5, T6, T7, T8, Task<IComponent>> asyncGenerator)                                                                                                                                     => DeferedComponent.Observe(o1,                  o2, o3, o4, o5, o6, o7, o8, asyncGenerator);
        /// <summary>
        /// Creates a deferred component that asynchronously renders its content, optionally re-rendering whenever the supplied observables emit new values.
        /// </summary>
        [Obsolete("Use UI.Suspense: it keeps the content on screen until the new content is ready, and carries scroll and focus over.")]
        public static IDefer Defer<T1, T2, T3, T4, T5, T6, T7, T8, T9>(IObservable<T1>      o1,             IObservable<T2>            o2, IObservable<T3>                o3, IObservable<T4>                    o4, IObservable<T5>                        o5, IObservable<T6>                            o6, IObservable<T7>                                o7, IObservable<T8>                                    o8, IObservable<T9>                                        o9, Func<T1, T2, T3, T4, T5, T6, T7, T8, T9, Task<IComponent>> asyncGenerator)                                                                      => DeferedComponent.Observe(o1,                  o2, o3, o4, o5, o6, o7, o8, o9, asyncGenerator);
        /// <summary>
        /// Creates a deferred component that asynchronously renders its content, optionally re-rendering whenever the supplied observables emit new values.
        /// </summary>
        [Obsolete("Use UI.Suspense: it keeps the content on screen until the new content is ready, and carries scroll and focus over.")]
        public static IDefer Defer<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(IObservable<T1> o1,             IObservable<T2>            o2, IObservable<T3>                o3, IObservable<T4>                    o4, IObservable<T5>                        o5, IObservable<T6>                            o6, IObservable<T7>                                o7, IObservable<T8>                                    o8, IObservable<T9>                                        o9, IObservable<T10>                                           o10, Func<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, Task<IComponent>> asyncGenerator) => DeferedComponent.Observe(o1,                  o2, o3, o4, o5, o6, o7, o8, o9, o10, asyncGenerator);
        /// <summary>
        /// Creates a deferred component that asynchronously renders its content, optionally re-rendering whenever the supplied observables emit new values.
        /// </summary>
        [Obsolete("Use UI.Suspense: it keeps the content on screen until the new content is ready, and carries scroll and focus over.")]
        public static IDefer Defer(Func<Task<IComponent>>                                   asyncGenerator, IComponent                 loadMessage)                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                    => DeferedComponent.Create(asyncGenerator, loadMessage);
        /// <summary>
        /// Creates a deferred component that asynchronously renders its content, optionally re-rendering whenever the supplied observables emit new values.
        /// </summary>
        [Obsolete("Use UI.Suspense: it keeps the content on screen until the new content is ready, and carries scroll and focus over.")]
        public static IDefer Defer<T1>(IObservable<T1>                                      o1,             Func<T1, Task<IComponent>> asyncGenerator, IComponent                     loadMessage)                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                     => DeferedComponent.Observe(o1, asyncGenerator, loadMessage);
        /// <summary>
        /// Creates a deferred component that asynchronously renders its content, optionally re-rendering whenever the supplied observables emit new values.
        /// </summary>
        [Obsolete("Use UI.Suspense: it keeps the content on screen until the new content is ready, and carries scroll and focus over.")]
        public static IDefer Defer<T1, T2>(IObservable<T1>                                  o1,             IObservable<T2>            o2,             Func<T1, T2, Task<IComponent>> asyncGenerator, IComponent                         loadMessage)                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                  => DeferedComponent.Observe(o1, o2,             asyncGenerator, loadMessage);
        /// <summary>
        /// Creates a deferred component that asynchronously renders its content, optionally re-rendering whenever the supplied observables emit new values.
        /// </summary>
        [Obsolete("Use UI.Suspense: it keeps the content on screen until the new content is ready, and carries scroll and focus over.")]
        public static IDefer Defer<T1, T2, T3>(IObservable<T1>                              o1,             IObservable<T2>            o2,             IObservable<T3>                o3,             Func<T1, T2, T3, Task<IComponent>> asyncGenerator, IComponent                             loadMessage)                                                                                                                                                                                                                                                                                                                                                                                                                                                           => DeferedComponent.Observe(o1, o2,             o3,             asyncGenerator, loadMessage);
        /// <summary>
        /// Creates a deferred component that asynchronously renders its content, optionally re-rendering whenever the supplied observables emit new values.
        /// </summary>
        [Obsolete("Use UI.Suspense: it keeps the content on screen until the new content is ready, and carries scroll and focus over.")]
        public static IDefer Defer<T1, T2, T3, T4>(IObservable<T1>                          o1,             IObservable<T2>            o2,             IObservable<T3>                o3,             IObservable<T4>                    o4,             Func<T1, T2, T3, T4, Task<IComponent>> asyncGenerator, IComponent                                 loadMessage)                                                                                                                                                                                                                                                                                                                                                                                                => DeferedComponent.Observe(o1, o2,             o3,             o4,             asyncGenerator, loadMessage);
        /// <summary>
        /// Creates a deferred component that asynchronously renders its content, optionally re-rendering whenever the supplied observables emit new values.
        /// </summary>
        [Obsolete("Use UI.Suspense: it keeps the content on screen until the new content is ready, and carries scroll and focus over.")]
        public static IDefer Defer<T1, T2, T3, T4, T5>(IObservable<T1>                      o1,             IObservable<T2>            o2,             IObservable<T3>                o3,             IObservable<T4>                    o4,             IObservable<T5>                        o5,             Func<T1, T2, T3, T4, T5, Task<IComponent>> asyncGenerator, IComponent                                     loadMessage)                                                                                                                                                                                                                                                                                                                                 => DeferedComponent.Observe(o1, o2,             o3,             o4,             o5,             asyncGenerator, loadMessage);
        /// <summary>
        /// Creates a deferred component that asynchronously renders its content, optionally re-rendering whenever the supplied observables emit new values.
        /// </summary>
        [Obsolete("Use UI.Suspense: it keeps the content on screen until the new content is ready, and carries scroll and focus over.")]
        public static IDefer Defer<T1, T2, T3, T4, T5, T6>(IObservable<T1>                  o1,             IObservable<T2>            o2,             IObservable<T3>                o3,             IObservable<T4>                    o4,             IObservable<T5>                        o5,             IObservable<T6>                            o6,             Func<T1, T2, T3, T4, T5, T6, Task<IComponent>> asyncGenerator, IComponent                                         loadMessage)                                                                                                                                                                                                                                                              => DeferedComponent.Observe(o1, o2,             o3,             o4,             o5,             o6,             asyncGenerator, loadMessage);
        /// <summary>
        /// Creates a deferred component that asynchronously renders its content, optionally re-rendering whenever the supplied observables emit new values.
        /// </summary>
        [Obsolete("Use UI.Suspense: it keeps the content on screen until the new content is ready, and carries scroll and focus over.")]
        public static IDefer Defer<T1, T2, T3, T4, T5, T6, T7>(IObservable<T1>              o1,             IObservable<T2>            o2,             IObservable<T3>                o3,             IObservable<T4>                    o4,             IObservable<T5>                        o5,             IObservable<T6>                            o6,             IObservable<T7>                                o7,             Func<T1, T2, T3, T4, T5, T6, T7, Task<IComponent>> asyncGenerator, IComponent                                             loadMessage)                                                                                                                                                                                       => DeferedComponent.Observe(o1, o2,             o3,             o4,             o5,             o6,             o7,             asyncGenerator, loadMessage);
        /// <summary>
        /// Creates a deferred component that asynchronously renders its content, optionally re-rendering whenever the supplied observables emit new values.
        /// </summary>
        [Obsolete("Use UI.Suspense: it keeps the content on screen until the new content is ready, and carries scroll and focus over.")]
        public static IDefer Defer<T1, T2, T3, T4, T5, T6, T7, T8>(IObservable<T1>          o1,             IObservable<T2>            o2,             IObservable<T3>                o3,             IObservable<T4>                    o4,             IObservable<T5>                        o5,             IObservable<T6>                            o6,             IObservable<T7>                                o7,             IObservable<T8>                                    o8,             Func<T1, T2, T3, T4, T5, T6, T7, T8, Task<IComponent>> asyncGenerator, IComponent                                                 loadMessage)                                                                                                            => DeferedComponent.Observe(o1, o2,             o3,             o4,             o5,             o6,             o7,             o8,             asyncGenerator, loadMessage);
        /// <summary>
        /// Creates a deferred component that asynchronously renders its content, optionally re-rendering whenever the supplied observables emit new values.
        /// </summary>
        [Obsolete("Use UI.Suspense: it keeps the content on screen until the new content is ready, and carries scroll and focus over.")]
        public static IDefer Defer<T1, T2, T3, T4, T5, T6, T7, T8, T9>(IObservable<T1>      o1,             IObservable<T2>            o2,             IObservable<T3>                o3,             IObservable<T4>                    o4,             IObservable<T5>                        o5,             IObservable<T6>                            o6,             IObservable<T7>                                o7,             IObservable<T8>                                    o8,             IObservable<T9>                                        o9,             Func<T1, T2, T3, T4, T5, T6, T7, T8, T9, Task<IComponent>> asyncGenerator, IComponent                                                      loadMessage)                            => DeferedComponent.Observe(o1, o2,             o3,             o4,             o5,             o6,             o7,             o8,             o9,             asyncGenerator, loadMessage);
        /// <summary>
        /// Creates a deferred component that asynchronously renders its content, optionally re-rendering whenever the supplied observables emit new values.
        /// </summary>
        [Obsolete("Use UI.Suspense: it keeps the content on screen until the new content is ready, and carries scroll and focus over.")]
        public static IDefer Defer<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(IObservable<T1> o1,             IObservable<T2>            o2,             IObservable<T3>                o3,             IObservable<T4>                    o4,             IObservable<T5>                        o5,             IObservable<T6>                            o6,             IObservable<T7>                                o7,             IObservable<T8>                                    o8,             IObservable<T9>                                        o9,             IObservable<T10>                                           o10,            Func<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, Task<IComponent>> asyncGenerator, IComponent loadMessage) => DeferedComponent.Observe(o1, o2,             o3,             o4,             o5,             o6,             o7,             o8,             o9,             o10,            asyncGenerator, loadMessage);

        /// <summary>
        /// Creates a new <see cref="IDefer"/>.
        /// </summary>
        [Obsolete("Use UI.Suspense: it keeps the content on screen until the new content is ready, and carries scroll and focus over.")]
        public static IDefer DeferSync(Func<IComponent>                                         syncGenerator)                                                                                                                                                                                                                                                                                                                                                                                                                                                            => DeferedComponent.Create(() => syncGenerator().AsTask());
        /// <summary>
        /// Creates a new <see cref="IDefer"/>.
        /// </summary>
        [Obsolete("Use UI.Suspense: it keeps the content on screen until the new content is ready, and carries scroll and focus over.")]
        public static IDefer DeferSync<TComponent>(IObservable<TComponent>                      observableComponent) where TComponent : IComponent                                                                                                                                                                                                                                                                                                                                                                                                                        => DeferedComponent.Observe(observableComponent, c => c.AsTask());
        /// <summary>
        /// Creates a new <see cref="IDefer"/>.
        /// </summary>
        [Obsolete("Use UI.Suspense: it keeps the content on screen until the new content is ready, and carries scroll and focus over.")]
        public static IDefer DeferSync<T1>(IObservable<T1>                                      o1,            Func<T1, IComponent> syncGenerator)                                                                                                                                                                                                                                                                                                                                                                                                                        => DeferedComponent.Observe(o1,                  (oc1) => syncGenerator(oc1).AsTask());
        /// <summary>
        /// Creates a new <see cref="IDefer"/>.
        /// </summary>
        [Obsolete("Use UI.Suspense: it keeps the content on screen until the new content is ready, and carries scroll and focus over.")]
        public static IDefer DeferSync<T1, T2>(IObservable<T1>                                  o1,            IObservable<T2>      o2, Func<T1, T2, IComponent> syncGenerator)                                                                                                                                                                                                                                                                                                                                                                                           => DeferedComponent.Observe(o1,                  o2, (oc1,                                  oc2) => syncGenerator(oc1,                                          oc2).AsTask());
        /// <summary>
        /// Creates a new <see cref="IDefer"/>.
        /// </summary>
        [Obsolete("Use UI.Suspense: it keeps the content on screen until the new content is ready, and carries scroll and focus over.")]
        public static IDefer DeferSync<T1, T2, T3>(IObservable<T1>                              o1,            IObservable<T2>      o2, IObservable<T3>          o3, Func<T1, T2, T3, IComponent> syncGenerator)                                                                                                                                                                                                                                                                                                                                                          => DeferedComponent.Observe(o1,                  o2, o3, (oc1,                              oc2, oc3) => syncGenerator(oc1,                                     oc2, oc3).AsTask());
        /// <summary>
        /// Creates a new <see cref="IDefer"/>.
        /// </summary>
        [Obsolete("Use UI.Suspense: it keeps the content on screen until the new content is ready, and carries scroll and focus over.")]
        public static IDefer DeferSync<T1, T2, T3, T4>(IObservable<T1>                          o1,            IObservable<T2>      o2, IObservable<T3>          o3, IObservable<T4>              o4, Func<T1, T2, T3, T4, IComponent> syncGenerator)                                                                                                                                                                                                                                                                                                                     => DeferedComponent.Observe(o1,                  o2, o3, o4, (oc1,                          oc2, oc3, oc4) => syncGenerator(oc1,                                oc2, oc3, oc4).AsTask());
        /// <summary>
        /// Creates a new <see cref="IDefer"/>.
        /// </summary>
        [Obsolete("Use UI.Suspense: it keeps the content on screen until the new content is ready, and carries scroll and focus over.")]
        public static IDefer DeferSync<T1, T2, T3, T4, T5>(IObservable<T1>                      o1,            IObservable<T2>      o2, IObservable<T3>          o3, IObservable<T4>              o4, IObservable<T5>                  o5, Func<T1, T2, T3, T4, T5, IComponent> syncGenerator)                                                                                                                                                                                                                                                                            => DeferedComponent.Observe(o1,                  o2, o3, o4, o5, (oc1,                      oc2, oc3, oc4, oc5) => syncGenerator(oc1,                           oc2, oc3, oc4, oc5).AsTask());
        /// <summary>
        /// Creates a new <see cref="IDefer"/>.
        /// </summary>
        [Obsolete("Use UI.Suspense: it keeps the content on screen until the new content is ready, and carries scroll and focus over.")]
        public static IDefer DeferSync<T1, T2, T3, T4, T5, T6>(IObservable<T1>                  o1,            IObservable<T2>      o2, IObservable<T3>          o3, IObservable<T4>              o4, IObservable<T5>                  o5, IObservable<T6>                      o6, Func<T1, T2, T3, T4, T5, T6, IComponent> syncGenerator)                                                                                                                                                                                                                               => DeferedComponent.Observe(o1,                  o2, o3, o4, o5, o6, (oc1,                  oc2, oc3, oc4, oc5, oc6) => syncGenerator(oc1,                      oc2, oc3, oc4, oc5, oc6).AsTask());
        /// <summary>
        /// Creates a new <see cref="IDefer"/>.
        /// </summary>
        [Obsolete("Use UI.Suspense: it keeps the content on screen until the new content is ready, and carries scroll and focus over.")]
        public static IDefer DeferSync<T1, T2, T3, T4, T5, T6, T7>(IObservable<T1>              o1,            IObservable<T2>      o2, IObservable<T3>          o3, IObservable<T4>              o4, IObservable<T5>                  o5, IObservable<T6>                      o6, IObservable<T7>                          o7, Func<T1, T2, T3, T4, T5, T6, T7, IComponent> syncGenerator)                                                                                                                                                                              => DeferedComponent.Observe(o1,                  o2, o3, o4, o5, o6, o7, (oc1,              oc2, oc3, oc4, oc5, oc6, oc7) => syncGenerator(oc1,                 oc2, oc3, oc4, oc5, oc6, oc7).AsTask());
        /// <summary>
        /// Creates a new <see cref="IDefer"/>.
        /// </summary>
        [Obsolete("Use UI.Suspense: it keeps the content on screen until the new content is ready, and carries scroll and focus over.")]
        public static IDefer DeferSync<T1, T2, T3, T4, T5, T6, T7, T8>(IObservable<T1>          o1,            IObservable<T2>      o2, IObservable<T3>          o3, IObservable<T4>              o4, IObservable<T5>                  o5, IObservable<T6>                      o6, IObservable<T7>                          o7, IObservable<T8>                              o8, Func<T1, T2, T3, T4, T5, T6, T7, T8, IComponent> syncGenerator)                                                                                                                         => DeferedComponent.Observe(o1,                  o2, o3, o4, o5, o6, o7, o8, (oc1,          oc2, oc3, oc4, oc5, oc6, oc7, oc8) => syncGenerator(oc1,            oc2, oc3, oc4, oc5, oc6, oc7, oc8).AsTask());
        /// <summary>
        /// Creates a new <see cref="IDefer"/>.
        /// </summary>
        [Obsolete("Use UI.Suspense: it keeps the content on screen until the new content is ready, and carries scroll and focus over.")]
        public static IDefer DeferSync<T1, T2, T3, T4, T5, T6, T7, T8, T9>(IObservable<T1>      o1,            IObservable<T2>      o2, IObservable<T3>          o3, IObservable<T4>              o4, IObservable<T5>                  o5, IObservable<T6>                      o6, IObservable<T7>                          o7, IObservable<T8>                              o8, IObservable<T9>                                  o9, Func<T1, T2, T3, T4, T5, T6, T7, T8, T9, IComponent> syncGenerator)                                                                => DeferedComponent.Observe(o1,                  o2, o3, o4, o5, o6, o7, o8, o9, (oc1,      oc2, oc3, oc4, oc5, oc6, oc7, oc8, oc9) => syncGenerator(oc1,       oc2, oc3, oc4, oc5, oc6, oc7, oc8, oc9).AsTask());
        /// <summary>
        /// Creates a new <see cref="IDefer"/>.
        /// </summary>
        [Obsolete("Use UI.Suspense: it keeps the content on screen until the new content is ready, and carries scroll and focus over.")]
        public static IDefer DeferSync<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(IObservable<T1> o1,            IObservable<T2>      o2, IObservable<T3>          o3, IObservable<T4>              o4, IObservable<T5>                  o5, IObservable<T6>                      o6, IObservable<T7>                          o7, IObservable<T8>                              o8, IObservable<T9>                                  o9, IObservable<T10>                                     o10, Func<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, IComponent> syncGenerator) => DeferedComponent.Observe(o1,                  o2, o3, o4, o5, o6, o7, o8, o9, o10, (oc1, oc2, oc3, oc4, oc5, oc6, oc7, oc8, oc9, oc10) => syncGenerator(oc1, oc2, oc3, oc4, oc5, oc6, oc7, oc8, oc9, oc10).AsTask());
        /// <summary>
        /// Creates a new <see cref="IDefer"/>.
        /// </summary>
        [Obsolete("Use UI.Suspense: it keeps the content on screen until the new content is ready, and carries scroll and focus over.")]
        public static IDefer DeferSync(Func<IComponent>                                         syncGenerator, IComponent           loadMessage)                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                    => DeferedComponent.Create(() => syncGenerator().AsTask(), loadMessage);
        /// <summary>
        /// Creates a new <see cref="IDefer"/>.
        /// </summary>
        [Obsolete("Use UI.Suspense: it keeps the content on screen until the new content is ready, and carries scroll and focus over.")]
        public static IDefer DeferSync<T1>(IObservable<T1>                                      o1,            Func<T1, IComponent> syncGenerator, IComponent               loadMessage)                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                            => DeferedComponent.Observe(o1, (oc1) => syncGenerator(oc1).AsTask(), loadMessage);
        /// <summary>
        /// Creates a new <see cref="IDefer"/>.
        /// </summary>
        [Obsolete("Use UI.Suspense: it keeps the content on screen until the new content is ready, and carries scroll and focus over.")]
        public static IDefer DeferSync<T1, T2>(IObservable<T1>                                  o1,            IObservable<T2>      o2,            Func<T1, T2, IComponent> syncGenerator, IComponent                   loadMessage)                                                                                                                                                                                                                                                                                                                                                                                                                                                                => DeferedComponent.Observe(o1, o2,                                   (oc1,                                  oc2) => syncGenerator(oc1,                                          oc2).AsTask(),                                          loadMessage);
        /// <summary>
        /// Creates a new <see cref="IDefer"/>.
        /// </summary>
        [Obsolete("Use UI.Suspense: it keeps the content on screen until the new content is ready, and carries scroll and focus over.")]
        public static IDefer DeferSync<T1, T2, T3>(IObservable<T1>                              o1,            IObservable<T2>      o2,            IObservable<T3>          o3,            Func<T1, T2, T3, IComponent> syncGenerator, IComponent                       loadMessage)                                                                                                                                                                                                                                                                                                                                                                                                                => DeferedComponent.Observe(o1, o2,                                   o3, (oc1,                              oc2, oc3) => syncGenerator(oc1,                                     oc2, oc3).AsTask(),                                     loadMessage);
        /// <summary>
        /// Creates a new <see cref="IDefer"/>.
        /// </summary>
        [Obsolete("Use UI.Suspense: it keeps the content on screen until the new content is ready, and carries scroll and focus over.")]
        public static IDefer DeferSync<T1, T2, T3, T4>(IObservable<T1>                          o1,            IObservable<T2>      o2,            IObservable<T3>          o3,            IObservable<T4>              o4,            Func<T1, T2, T3, T4, IComponent> syncGenerator, IComponent                           loadMessage)                                                                                                                                                                                                                                                                                                                                                            => DeferedComponent.Observe(o1, o2,                                   o3, o4, (oc1,                          oc2, oc3, oc4) => syncGenerator(oc1,                                oc2, oc3, oc4).AsTask(),                                loadMessage);
        /// <summary>
        /// Creates a new <see cref="IDefer"/>.
        /// </summary>
        [Obsolete("Use UI.Suspense: it keeps the content on screen until the new content is ready, and carries scroll and focus over.")]
        public static IDefer DeferSync<T1, T2, T3, T4, T5>(IObservable<T1>                      o1,            IObservable<T2>      o2,            IObservable<T3>          o3,            IObservable<T4>              o4,            IObservable<T5>                  o5,            Func<T1, T2, T3, T4, T5, IComponent> syncGenerator, IComponent                               loadMessage)                                                                                                                                                                                                                                                                                                    => DeferedComponent.Observe(o1, o2,                                   o3, o4, o5, (oc1,                      oc2, oc3, oc4, oc5) => syncGenerator(oc1,                           oc2, oc3, oc4, oc5).AsTask(),                           loadMessage);
        /// <summary>
        /// Creates a new <see cref="IDefer"/>.
        /// </summary>
        [Obsolete("Use UI.Suspense: it keeps the content on screen until the new content is ready, and carries scroll and focus over.")]
        public static IDefer DeferSync<T1, T2, T3, T4, T5, T6>(IObservable<T1>                  o1,            IObservable<T2>      o2,            IObservable<T3>          o3,            IObservable<T4>              o4,            IObservable<T5>                  o5,            IObservable<T6>                      o6,            Func<T1, T2, T3, T4, T5, T6, IComponent> syncGenerator, IComponent                                   loadMessage)                                                                                                                                                                                                                                        => DeferedComponent.Observe(o1, o2,                                   o3, o4, o5, o6, (oc1,                  oc2, oc3, oc4, oc5, oc6) => syncGenerator(oc1,                      oc2, oc3, oc4, oc5, oc6).AsTask(),                      loadMessage);
        /// <summary>
        /// Creates a new <see cref="IDefer"/>.
        /// </summary>
        [Obsolete("Use UI.Suspense: it keeps the content on screen until the new content is ready, and carries scroll and focus over.")]
        public static IDefer DeferSync<T1, T2, T3, T4, T5, T6, T7>(IObservable<T1>              o1,            IObservable<T2>      o2,            IObservable<T3>          o3,            IObservable<T4>              o4,            IObservable<T5>                  o5,            IObservable<T6>                      o6,            IObservable<T7>                          o7,            Func<T1, T2, T3, T4, T5, T6, T7, IComponent> syncGenerator, IComponent                                       loadMessage)                                                                                                                                                                        => DeferedComponent.Observe(o1, o2,                                   o3, o4, o5, o6, o7, (oc1,              oc2, oc3, oc4, oc5, oc6, oc7) => syncGenerator(oc1,                 oc2, oc3, oc4, oc5, oc6, oc7).AsTask(),                 loadMessage);
        /// <summary>
        /// Creates a new <see cref="IDefer"/>.
        /// </summary>
        [Obsolete("Use UI.Suspense: it keeps the content on screen until the new content is ready, and carries scroll and focus over.")]
        public static IDefer DeferSync<T1, T2, T3, T4, T5, T6, T7, T8>(IObservable<T1>          o1,            IObservable<T2>      o2,            IObservable<T3>          o3,            IObservable<T4>              o4,            IObservable<T5>                  o5,            IObservable<T6>                      o6,            IObservable<T7>                          o7,            IObservable<T8>                              o8,            Func<T1, T2, T3, T4, T5, T6, T7, T8, IComponent> syncGenerator, IComponent                                           loadMessage)                                                                                                    => DeferedComponent.Observe(o1, o2,                                   o3, o4, o5, o6, o7, o8, (oc1,          oc2, oc3, oc4, oc5, oc6, oc7, oc8) => syncGenerator(oc1,            oc2, oc3, oc4, oc5, oc6, oc7, oc8).AsTask(),            loadMessage);
        /// <summary>
        /// Creates a new <see cref="IDefer"/>.
        /// </summary>
        [Obsolete("Use UI.Suspense: it keeps the content on screen until the new content is ready, and carries scroll and focus over.")]
        public static IDefer DeferSync<T1, T2, T3, T4, T5, T6, T7, T8, T9>(IObservable<T1>      o1,            IObservable<T2>      o2,            IObservable<T3>          o3,            IObservable<T4>              o4,            IObservable<T5>                  o5,            IObservable<T6>                      o6,            IObservable<T7>                          o7,            IObservable<T8>                              o8,            IObservable<T9>                                  o9,            Func<T1, T2, T3, T4, T5, T6, T7, T8, T9, IComponent> syncGenerator, IComponent                                                loadMessage)                           => DeferedComponent.Observe(o1, o2,                                   o3, o4, o5, o6, o7, o8, o9, (oc1,      oc2, oc3, oc4, oc5, oc6, oc7, oc8, oc9) => syncGenerator(oc1,       oc2, oc3, oc4, oc5, oc6, oc7, oc8, oc9).AsTask(),       loadMessage);
        /// <summary>
        /// Creates a new <see cref="IDefer"/>.
        /// </summary>
        [Obsolete("Use UI.Suspense: it keeps the content on screen until the new content is ready, and carries scroll and focus over.")]
        public static IDefer DeferSync<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(IObservable<T1> o1,            IObservable<T2>      o2,            IObservable<T3>          o3,            IObservable<T4>              o4,            IObservable<T5>                  o5,            IObservable<T6>                      o6,            IObservable<T7>                          o7,            IObservable<T8>                              o8,            IObservable<T9>                                  o9,            IObservable<T10>                                     o10,           Func<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, IComponent> syncGenerator, IComponent loadMessage) => DeferedComponent.Observe(o1, o2,                                   o3, o4, o5, o6, o7, o8, o9, o10, (oc1, oc2, oc3, oc4, oc5, oc6, oc7, oc8, oc9, oc10) => syncGenerator(oc1, oc2, oc3, oc4, oc5, oc6, oc7, oc8, oc9, oc10).AsTask(), loadMessage);

        /// <summary>
        /// Creates a deferred component that supports progress reporting.
        /// </summary>
        /// <param name="asyncGenerator">The async task generator that accepts a progress reporting action.</param>
        /// <param name="loadMessage">The function to generate the loading message based on progress.</param>
        /// <returns>An IDefer component.</returns>
        public static IDefer DeferWithProgress(Func<Action<float, string>, Task<IComponent>> asyncGenerator, Func<float, string, IComponent> loadMessage = null) => DeferedComponentWithProgress.Create(asyncGenerator, loadMessage);
        /// <summary>
        /// Creates a new <see cref="IDefer"/>.
        /// </summary>
        public static IDefer DeferWithProgress<T1>(IObservable<T1> o1, Func<T1, Action<float, string>, Task<IComponent>> asyncGenerator, Func<float, string, IComponent> loadMessage = null) => DeferedComponentWithProgress.Observe(o1, asyncGenerator, loadMessage);
        /// <summary>
        /// Creates a new <see cref="IDefer"/>.
        /// </summary>
        public static IDefer DeferWithProgress<T1, T2>(IObservable<T1> o1, IObservable<T2> o2, Func<T1, T2, Action<float, string>, Task<IComponent>> asyncGenerator, Func<float, string, IComponent> loadMessage = null) => DeferedComponentWithProgress.Observe(o1, o2, asyncGenerator, loadMessage);
        /// <summary>
        /// Creates a new <see cref="IDefer"/>.
        /// </summary>
        public static IDefer DeferWithProgress<T1, T2, T3>(IObservable<T1> o1, IObservable<T2> o2, IObservable<T3> o3, Func<T1, T2, T3, Action<float, string>, Task<IComponent>> asyncGenerator, Func<float, string, IComponent> loadMessage = null) => DeferedComponentWithProgress.Observe(o1, o2, o3, asyncGenerator, loadMessage);
        /// <summary>
        /// Creates a new <see cref="IDefer"/>.
        /// </summary>
        public static IDefer DeferWithProgress<T1, T2, T3, T4>(IObservable<T1> o1, IObservable<T2> o2, IObservable<T3> o3, IObservable<T4> o4, Func<T1, T2, T3, T4, Action<float, string>, Task<IComponent>> asyncGenerator, Func<float, string, IComponent> loadMessage = null) => DeferedComponentWithProgress.Observe(o1, o2, o3, o4, asyncGenerator, loadMessage);
        /// <summary>
        /// Creates a new <see cref="IDefer"/>.
        /// </summary>
        public static IDefer DeferWithProgress<T1, T2, T3, T4, T5>(IObservable<T1> o1, IObservable<T2> o2, IObservable<T3> o3, IObservable<T4> o4, IObservable<T5> o5, Func<T1, T2, T3, T4, T5, Action<float, string>, Task<IComponent>> asyncGenerator, Func<float, string, IComponent> loadMessage = null) => DeferedComponentWithProgress.Observe(o1, o2, o3, o4, o5, asyncGenerator, loadMessage);
        /// <summary>
        /// Creates a new <see cref="IDefer"/>.
        /// </summary>
        public static IDefer DeferWithProgress<T1, T2, T3, T4, T5, T6>(IObservable<T1> o1, IObservable<T2> o2, IObservable<T3> o3, IObservable<T4> o4, IObservable<T5> o5, IObservable<T6> o6, Func<T1, T2, T3, T4, T5, T6, Action<float, string>, Task<IComponent>> asyncGenerator, Func<float, string, IComponent> loadMessage = null) => DeferedComponentWithProgress.Observe(o1, o2, o3, o4, o5, o6, asyncGenerator, loadMessage);
        /// <summary>
        /// Creates a new <see cref="IDefer"/>.
        /// </summary>
        public static IDefer DeferWithProgress<T1, T2, T3, T4, T5, T6, T7>(IObservable<T1> o1, IObservable<T2> o2, IObservable<T3> o3, IObservable<T4> o4, IObservable<T5> o5, IObservable<T6> o6, IObservable<T7> o7, Func<T1, T2, T3, T4, T5, T6, T7, Action<float, string>, Task<IComponent>> asyncGenerator, Func<float, string, IComponent> loadMessage = null) => DeferedComponentWithProgress.Observe(o1, o2, o3, o4, o5, o6, o7, asyncGenerator, loadMessage);
        /// <summary>
        /// Creates a new <see cref="IDefer"/>.
        /// </summary>
        public static IDefer DeferWithProgress<T1, T2, T3, T4, T5, T6, T7, T8>(IObservable<T1> o1, IObservable<T2> o2, IObservable<T3> o3, IObservable<T4> o4, IObservable<T5> o5, IObservable<T6> o6, IObservable<T7> o7, IObservable<T8> o8, Func<T1, T2, T3, T4, T5, T6, T7, T8, Action<float, string>, Task<IComponent>> asyncGenerator, Func<float, string, IComponent> loadMessage = null) => DeferedComponentWithProgress.Observe(o1, o2, o3, o4, o5, o6, o7, o8, asyncGenerator, loadMessage);
        /// <summary>
        /// Creates a new <see cref="IDefer"/>.
        /// </summary>
        public static IDefer DeferWithProgress<T1, T2, T3, T4, T5, T6, T7, T8, T9>(IObservable<T1> o1, IObservable<T2> o2, IObservable<T3> o3, IObservable<T4> o4, IObservable<T5> o5, IObservable<T6> o6, IObservable<T7> o7, IObservable<T8> o8, IObservable<T9> o9, Func<T1, T2, T3, T4, T5, T6, T7, T8, T9, Action<float, string>, Task<IComponent>> asyncGenerator, Func<float, string, IComponent> loadMessage = null) => DeferedComponentWithProgress.Observe(o1, o2, o3, o4, o5, o6, o7, o8, o9, asyncGenerator, loadMessage);
        /// <summary>
        /// Creates a new <see cref="IDefer"/>.
        /// </summary>
        public static IDefer DeferWithProgress<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(IObservable<T1> o1, IObservable<T2> o2, IObservable<T3> o3, IObservable<T4> o4, IObservable<T5> o5, IObservable<T6> o6, IObservable<T7> o7, IObservable<T8> o8, IObservable<T9> o9, IObservable<T10> o10, Func<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, Action<float, string>, Task<IComponent>> asyncGenerator, Func<float, string, IComponent> loadMessage = null) => DeferedComponentWithProgress.Observe(o1, o2, o3, o4, o5, o6, o7, o8, o9, o10, asyncGenerator, loadMessage);

        /// <summary>
        /// A component that renders efficiently diffs of the existing HTML content
        /// </summary>
        /// <param name="initial">Initial content to render</param>
        /// <param name="useShadowDom">Enable Shadow DOM mode</param>
        /// <returns></returns>
        public static DeltaComponent DeltaComponent(IComponent initial, bool useShadowDom = false) => new DeltaComponent(initial, useShadowDom);
        /// <summary>
        /// A Stack is a container-type component that abstracts the implementation of a flexbox in order to define the layout of its children components.
        /// </summary>
        public static Stack Stack(Stack.Orientation orientation = Tesserae.Stack.Orientation.Vertical) => new Stack(orientation);

        /// <summary>
        /// Creates a <see cref="Tesserae.Masonry"/> component.
        /// </summary>
        public static Masonry Masonry(int columns, int gutter = 10) => new Masonry(columns: columns, gutter: gutter);

        /// <summary>
        /// Creates a horizontal <see cref="Tesserae.Stack"/> component.
        /// </summary>
        /// <returns></returns>
        public static Stack HStack() => new Stack(Tesserae.Stack.Orientation.Horizontal);

        /// <summary>
        /// Creates a vertical <see cref="Tesserae.Stack"/> component.
        /// </summary>
        /// <returns></returns>
        public static Stack VStack() => new Stack(Tesserae.Stack.Orientation.Vertical);

        /// <summary>
        /// Creates a <see cref="Tesserae.Form"/> component that renders as a real
        /// <c>&lt;form&gt;</c> element so password managers can detect the submission and scope
        /// credentials to the current origin.
        /// </summary>
        public static Form Form() => new Form();


        /// <summary>
        /// Creates a <see cref="Tesserae.SortableStack"/> component.
        /// </summary>
        public static SortableStack SortableStack(Stack.Orientation orientation = Tesserae.Stack.Orientation.Vertical) => new SortableStack(orientation);
        /// <summary>
        /// Creates a vertical <see cref="Tesserae.SortableStack"/> component.
        /// </summary>
        public static SortableStack VSortableStack() => new SortableStack(Tesserae.Stack.Orientation.Vertical);
        /// <summary>
        /// Creates a horizontal <see cref="Tesserae.SortableStack"/> component.
        /// </summary>
        public static SortableStack HSortableStack() => new SortableStack(Tesserae.Stack.Orientation.Horizontal);

        /// <summary>
        /// Creates a <see cref="Tesserae.Grid"/> component with the specified columns.
        /// </summary>
        public static Grid Grid(params UnitSize[] columns)                  => new Grid(columns);
        /// <summary>
        /// Creates a <see cref="Tesserae.Grid"/> component with the specified columns and rows.
        /// </summary>
        public static Grid Grid(UnitSize[]        columns, UnitSize[] rows) => new Grid(columns, rows);

        /// <summary>
        /// Creates a <see cref="Tesserae.SectionStack"/> component.
        /// </summary>
        public static SectionStack SectionStack() => new SectionStack();

        /// <summary>
        /// Creates a <see cref="Tesserae.Hub"/>: a top-level page with a breadcrumb header (the hub's name first, linking to
        /// <paramref name="href"/> when one is given) and commands, above its sections.
        /// </summary>
        public static Hub Hub(string title, string href = null) => new Hub(title, href);

        /// <summary>
        /// Creates a <see cref="Tesserae.Hub"/> whose name follows <paramref name="title"/>.
        /// </summary>
        public static Hub Hub(IObservable<string> title, string href = null) => new Hub(title, href);

        /// <summary>
        /// Creates a <see cref="Tesserae.Hub"/> whose name runs <paramref name="onClick"/> when clicked.
        /// </summary>
        public static Hub Hub(string title, Action onClick) => new Hub(new HubHeader(title, onClick));

        /// <summary>
        /// Creates a <see cref="Tesserae.Hub"/> with a header you built.
        /// </summary>
        public static Hub Hub(HubHeader header) => new Hub(header);

        /// <summary>
        /// Creates a <see cref="Tesserae.HubHeader"/> on its own: the breadcrumb trail and commands row a <see cref="Tesserae.Hub"/>
        /// puts above its sections, for a <see cref="Tesserae.SectionStack"/> you manage yourself.
        /// </summary>
        public static HubHeader HubHeader(string title, string href = null) => new HubHeader(title, href);

        /// <summary>
        /// Creates a <see cref="Tesserae.HubHeader"/> whose first crumb runs <paramref name="onClick"/>.
        /// </summary>
        public static HubHeader HubHeader(string title, Action onClick) => new HubHeader(title, onClick);

        /// <summary>
        /// Creates a <see cref="Tesserae.HubHeader"/> whose first crumb follows <paramref name="title"/>.
        /// </summary>
        public static HubHeader HubHeader(IObservable<string> title, string href = null) => new HubHeader(title, href);
        /// <summary>
        /// Creates a new <see cref="SectionTitle"/>.
        /// </summary>
        public static SectionTitle SectionTitle(UIcons icon, string title, string subtitle, params IComponent[] commands) => new SectionTitle(icon, title, subtitle, commands);

        /// <summary>
        /// Creates a <see cref="Tesserae.Float"/> component.
        /// </summary>
        public static Float Float(IComponent child, Float.Position position) => new Float(child, position);

        /// <summary>
        /// Creates a <see cref="Tesserae.Button"/> component. Give it an <paramref name="href"/> and it is a
        /// real link - an anchor rather than a button element - that still looks like a button.
        /// </summary>
        public static Button Button(string text = string.Empty, string href = null) => new Button(text, href);
        /// <summary>
        /// Creates a new <see cref="Button"/>.
        /// </summary>
        public static Button Button(UIcons icon) => new Button().SetIcon(icon);
        /// <summary>
        /// Creates a new <see cref="ButtonAndIcon"/>.
        /// </summary>
        public static ButtonAndIcon ButtonAndIcon(string text, ButtonAndIcon.IconClickHandler onIconClick, UIcons mainIcon = UIcons.Circle, UIcons secondaryIcon = UIcons.AngleDown) => new ButtonAndIcon(text, onIconClick, mainIcon, secondaryIcon);
        /// <summary>
        /// Creates a new <see cref="ActionButton"/>.
        /// </summary>
        public static ActionButton ActionButton(string     textContent, UIcons displayIcon,                         UIconsWeight displayIconWeight = UIconsWeight.Regular, string   displayColor   = null, TextSize displayIconSize = TextSize.Small, UIconsWeight actionIconWeight = UIconsWeight.Regular, UIcons actionIcon = UIcons.AngleCircleDown, string actionColor = null, TextSize actionIconSize = TextSize.Small) => new ActionButton(textContent, displayIcon, displayIconWeight, displayColor, displayIconSize, actionIconWeight, actionIcon, actionColor, actionIconSize);
        /// <summary>
        /// Creates a new <see cref="ActionButton"/>.
        /// </summary>
        public static ActionButton ActionButton(string     textContent, UIcons actionIcon = UIcons.AngleCircleDown, UIconsWeight actionIconWeight  = UIconsWeight.Regular, string   actionColor    = null, TextSize actionIconSize  = TextSize.Small) => new ActionButton(textContent, actionIcon: actionIcon, actionIconWeight: actionIconWeight, actionColor: actionColor, actionIconSize: actionIconSize);
        /// <summary>
        /// Creates a new <see cref="ActionButton"/>.
        /// </summary>
        public static ActionButton ActionButton(IComponent content,    string actionIcon = null,                   string       actionColor       = null,                 TextSize actionIconSize = TextSize.Small) => new ActionButton(content, actionIcon, actionColor, actionIconSize);

        /// <summary>
        /// Creates a <see cref="Tesserae.CheckBox"/> component.
        /// </summary>
        public static CheckBox CheckBox(string text = string.Empty) => new CheckBox(text);

        /// <summary>
        /// Creates a <see cref="Tesserae.Toggle"/> component.
        /// </summary>
        public static Toggle Toggle(IComponent onText, IComponent offText) => new Toggle(onText: onText, offText: offText);

        /// <summary>
        /// Creates a <see cref="Tesserae.Toggle"/> component.
        /// </summary>
        public static Toggle Toggle(string onText, string offText) => new Toggle(onText: TextBlock(onText), offText: TextBlock(offText));

        /// <summary>
        /// Creates a <see cref="Tesserae.Toggle"/> component.
        /// </summary>
        public static Toggle Toggle(string text) => new Toggle(onText: TextBlock(text), offText: TextBlock(text).Secondary());

        /// <summary>
        /// Creates a <see cref="Tesserae.Toggle"/> component.
        /// </summary>
        public static Toggle Toggle() => new Toggle(null, null);

        /// <summary>
        /// Creates an <see cref="Tesserae.UptimeBars"/> component
        /// </summary>
        public static UptimeBars UptimeBars() => new UptimeBars();

        /// <summary>
        /// Creates an <see cref="Tesserae.UptimeCalendar"/> component
        /// </summary>
        public static UptimeCalendar UptimeCalendar(string title, string subtitle) => new UptimeCalendar(title, subtitle);

        /// <summary>
        /// Creates a <see cref="Tesserae.IconToggle"/> component.
        /// </summary>
        public static IconToggle<T> IconToggle<T>(params IconToggle<T>.Item[] items) => new IconToggle<T>(items);

        /// <summary>
        /// Creates a <see cref="Tesserae.IconToggle.Item"/> component.
        /// </summary>
        public static IconToggle<T>.Item IconToggleItem<T>(UIcons icon, string tooltip, T data, string text = null) => new IconToggle<T>.Item(icon, tooltip, data, text);

        /// <summary>
        /// Creates a <see cref="Tesserae.ToolApprovalToggle"/> component.
        /// </summary>
        public static ToolApprovalToggle ToolApprovalToggle(ToolApprovalMode selected = ToolApprovalMode.NeedsApproval, string alwaysAllowLabel = null, string needsApprovalLabel = null, string blockedLabel = null) => new ToolApprovalToggle(selected, alwaysAllowLabel, needsApprovalLabel, blockedLabel);

        /// <summary>
        /// Creates a <see cref="Tesserae.ChoiceGroup.Choice"/> component.
        /// </summary>
        public static ChoiceGroup.Choice Choice(string label = string.Empty) => new ChoiceGroup.Choice(label);

        /// <summary>
        /// Creates a <see cref="Tesserae.ChoiceGroup"/> component.
        /// </summary>
        public static ChoiceGroup ChoiceGroup(string label = string.Empty) => new ChoiceGroup(label);

        /// <summary>
        /// Creates a <see cref="Tesserae.TextBlock"/> component.
        /// </summary>
        public static TextBlock TextBlock(string text)                                                                                                                                                                            => new TextBlock(text);
        /// <summary>
        /// Creates a <see cref="Tesserae.TextBlock"/> component.
        /// </summary>
        public static TextBlock TextBlock(string text = string.Empty, bool treatAsHTML = false, bool selectable = false, TextSize textSize = TextSize.Small, TextWeight textWeight = TextWeight.Regular, string afterText = null) => new TextBlock(text, treatAsHTML, selectable, textSize, textWeight, afterText: afterText);
        /// <summary>
        /// Creates a <see cref="Tesserae.TextBlock"/> whose text follows <paramref name="text"/>. Each change is written into
        /// the same element (see <see cref="TextBlockExtensions.Text{T}(T, IObservable{string})"/>), so prefer this over
        /// <c>DeferSync(obs, v => TextBlock(v))</c>, which rebuilds the block on every change and flickers.
        /// </summary>
        public static TextBlock TextBlock(IObservable<string> text, bool selectable = false, TextSize textSize = TextSize.Small, TextWeight textWeight = TextWeight.Regular) => new TextBlock(string.Empty, false, selectable, textSize, textWeight).Text(text);
        /// <summary>
        /// Creates a <see cref="Tesserae.TextBlock"/> whose text is <paramref name="format"/> applied to each value of
        /// <paramref name="source"/>, written into the same element on every change.
        /// </summary>
        public static TextBlock TextBlock<T>(IObservable<T> source, Func<T, string> format, bool selectable = false, TextSize textSize = TextSize.Small, TextWeight textWeight = TextWeight.Regular) => new TextBlock(string.Empty, false, selectable, textSize, textWeight).Text(source, format);

        /// <summary>
        /// Creates a <see cref="Tesserae.ListItemText"/> component showing a title with an optional subtitle.
        /// </summary>
        public static ListItemText ListItemText(string title, string subtitle = null) => new ListItemText(title, subtitle);

        /// <summary>
        /// Creates a <see cref="Tesserae.StatefulItemRow"/> component: a full-width list row with a leading visual,
        /// a title and subtitle, and trailing content pinned to the far end.
        /// </summary>
        public static StatefulItemRow StatefulItemRow(IComponent leading = null) => new StatefulItemRow(leading);

        /// <summary>
        /// Creates a <see cref="Tesserae.MarkdownBlock"/> component that renders Markdown source as sanitized HTML.
        /// </summary>
        /// <param name="text">The Markdown source text to render.</param>
        /// <param name="sanitization">How strictly to sanitize the rendered HTML.</param>
        /// <param name="sources">Where the Markdown may load embedded content from (images, a diagram's pictures, a chart's data). <c>null</c> is <see cref="MarkdownContentSources.Any"/>.</param>
        public static MarkdownBlock MarkdownBlock(string text = "", MarkdownSanitization sanitization = MarkdownSanitization.Default, MarkdownContentSources sources = null) => new MarkdownBlock(text, sanitization, sources);

        /// <summary>
        /// Creates a <see cref="Tesserae.Mermaid"/> component that draws Mermaid diagram source as themed SVG, with Pele.
        /// </summary>
        /// <param name="source">The Mermaid source.</param>
        /// <param name="sanitize">Whether the SVG is run through DOMPurify before it is inserted. On by default.</param>
        public static Mermaid Mermaid(string source = "", bool sanitize = true) => new Mermaid(source, sanitize);

        /// <summary>
        /// Creates a rich text (WYSIWYG) editor with a formatting toolbar, built on Squire. It reads and writes HTML and
        /// Markdown, and binds to a shared <see cref="Y.Text"/> of Markdown for collaborative editing
        /// (<see cref="SquireYjsBindingExtensions.BindYjs"/>).
        /// </summary>
        public static SquireEditor SquireEditor() => new SquireEditor();

        /// <summary>
        /// Creates a <see cref="Tesserae.JsonViewer"/>: a JSON document as a collapsible, syntax-coloured tree whose
        /// containers build their children when opened and show them a batch at a time.
        /// </summary>
        /// <param name="json">The JSON text; text that does not parse is shown as the parser's error. Null for an empty viewer.</param>
        public static JsonViewer JsonViewer(string json = null) => new JsonViewer(json);

        /// <summary>
        /// Creates a chart drawn by Microsoft's Flint, of <paramref name="type"/>, to be given its data and encodings
        /// with the fluent methods (<c>.Columns(...)</c>, <c>.AddRow(...)</c>, <c>.X(...)</c>, <c>.Y(...)</c>, ...).
        /// </summary>
        public static FlintChart FlintChart(FlintChartType type) => new FlintChart(type);

        /// <summary>
        /// Creates a chart drawn by Microsoft's Flint from a Flint chart spec as JSON (<c>data</c>, <c>semantic_types</c>,
        /// <c>chart_spec</c>, and optionally <c>theme_spec</c>, <c>interaction_spec</c>, <c>options</c>), the same JSON a
        /// <c>```flint</c> fence in Markdown holds.
        /// </summary>
        public static FlintChart FlintChart(string specJson) => new FlintChart(specJson);

        /// <summary>
        /// Creates a <see cref="Tesserae.CodeDiff"/> component that renders a unified diff using diff2html.
        /// </summary>
        public static CodeDiff CodeDiff(string diff = "", Tesserae.CodeDiff.Format format = Tesserae.CodeDiff.Format.LineByLine) => new CodeDiff(diff, format);

        /// <summary>
        /// Creates a <see cref="Tesserae.InlineDiff"/>: a compact diff for the middle of a conversation,
        /// drawn from a unified diff with no script loaded.
        /// </summary>
        public static InlineDiff InlineDiff(string diff = "") => new InlineDiff(diff);

        /// <summary>
        /// Creates a <see cref="Tesserae.InlineDiff"/> that compares two versions of a text.
        /// </summary>
        public static InlineDiff InlineDiff(string before, string after, string fileName = null) => new InlineDiff(before, after, fileName);

        /// <summary>
        /// Creates a <see cref="Tesserae.FileSelector"/> component.
        /// </summary>
        public static FileSelector FileSelector() => new FileSelector();

        /// <summary>
        /// Creates a <see cref="Tesserae.FileDropArea"/> component.
        /// </summary>
        public static FileDropArea FileDropArea() => new FileDropArea();

        /// <summary>
        /// Creates a <see cref="Tesserae.FileDropArea"/> component wrapping the given component.
        /// </summary>
        public static FileDropArea FileDropArea(IComponent component) => new FileDropArea(component);

        /// <summary>
        /// Creates a <see cref="Tesserae.Validator"/> component.
        /// </summary>
        public static Validator Validator() => new Validator();

        /// <summary>
        /// Creates a <see cref="Tesserae.Icon"/> component.
        /// </summary>
        public static Icon Icon(UIcons  icon, string       color)                                                                              => new Icon(icon).Foreground(color               ?? "");
        /// <summary>
        /// Creates a <see cref="Tesserae.Icon"/> component.
        /// </summary>
        public static Icon Icon(UIcons  icon, UIconsWeight weight = UIconsWeight.Regular, TextSize size = TextSize.Small, string color = null) => new Icon(icon, weight, size).Foreground(color ?? "");
        /// <summary>
        /// Creates a <see cref="Tesserae.Icon"/> component.
        /// </summary>
        public static Icon Icon(Emoji   icon, TextSize     size   = TextSize.Medium) => new Icon(icon, size);

        /// <summary>
        /// The AI mark: a glyph filled with the purple-to-blue gradient, Sparkles unless another one is
        /// asked for. Shorthand for <c>Icon(...).AI()</c>, which is the thing you want often enough that
        /// spelling it out every time is noise.
        /// </summary>
        public static Icon AIIcon(UIcons icon = UIcons.Sparkles, UIconsWeight weight = UIconsWeight.Regular, TextSize size = TextSize.Small, bool strongEffect = false) => new Icon(icon, weight, size).AI(strongEffect: strongEffect);

        /// <summary>
        /// The AI badge: a small gradient pill led by the Sparkles glyph, for labelling a value, a row or a
        /// section as something a model produced.
        /// </summary>
        /// <param name="text">The badge's label.</param>
        /// <param name="strongEffect">The louder form of the AI styling; see <see cref="TokenBase{T}.AI(bool)"/>.</param>
        public static Badge AIBadge(string text = "AI", bool strongEffect = false) => new Badge(text).AI(strongEffect).Pill().SetIcon(Tesserae.Icon.Transform(UIcons.Sparkles, UIconsWeight.Regular));

        /// <summary>
        /// Creates a <see cref="Tesserae.HorizontalSeparator"/> component.
        /// </summary>
        public static HorizontalSeparator HorizontalSeparator(string text) => new HorizontalSeparator(text);

        /// <summary>
        /// Creates a <see cref="Tesserae.HorizontalSeparator"/> component.
        /// </summary>
        public static HorizontalSeparator HorizontalSeparator(IComponent component) => new HorizontalSeparator(component);

        /// <summary>
        /// Creates a <see cref="Tesserae.VerticalSeparator"/>: a thin vertical rule that divides the items of a horizontal row, optionally with a label.
        /// </summary>
        /// <param name="text">The label in the middle of the line.</param>
        public static VerticalSeparator VerticalSeparator(string text = "") => new VerticalSeparator(text);

        /// <summary>
        /// Creates a <see cref="Tesserae.VerticalSeparator"/> carrying a component in the middle of the line.
        /// </summary>
        public static VerticalSeparator VerticalSeparator(IComponent component) => new VerticalSeparator(component);

        /// <summary>
        /// Creates a <see cref="Tesserae.Label"/> component.
        /// </summary>
        public static Label Label(string text = string.Empty) => new Label(text);

        /// <summary>
        /// Creates a <see cref="Tesserae.Label"/> component.
        /// </summary>
        public static Label Label(IComponent component) => new Label(component);

        /// <summary>
        /// Creates an <see cref="Tesserae.EditableLabel"/> component.
        /// </summary>
        public static EditableLabel EditableLabel(string text = string.Empty) => new EditableLabel(text);

        /// <summary>
        /// Creates an <see cref="Tesserae.EditableArea"/> component.
        /// </summary>
        public static EditableArea EditableArea(string text = string.Empty) => new EditableArea(text);

        /// <summary>
        /// Creates a <see cref="Tesserae.Breadcrumb"/> component.
        /// </summary>
        public static Breadcrumb Breadcrumb() => new Breadcrumb();

        /// <summary>
        /// Creates a <see cref="Tesserae.TextBreadcrumbs"/> component.
        /// </summary>
        public static TextBreadcrumbs TextBreadcrumbs() => new TextBreadcrumbs();

        /// <summary>
        /// Creates a <see cref="Tesserae.TextBreadcrumb"/> component.
        /// </summary>
        public static TextBreadcrumb TextBreadcrumb(string text = string.Empty) => new TextBreadcrumb(text);

        /// <summary>
        /// Creates a crumb for breadcrumbs.
        /// </summary>
        public static Button Crumb(string text = string.Empty) => new Button(text).NoBorder().NoBackground();

        /// <summary>
        /// Creates a <see cref="Tesserae.OverflowSet"/> component.
        /// </summary>
        public static OverflowSet OverflowSet() => new OverflowSet();

        /// <summary>
        /// Creates a <see cref="Tesserae.TextBox"/> component.
        /// </summary>
        public static TextBox TextBox(string text = string.Empty) => new TextBox(text);

        /// <summary>
        /// Creates a <see cref="Tesserae.AutoCompleteBox"/>: a free-text box that suggests values as the user
        /// types and can check the typed value asynchronously.
        /// </summary>
        public static AutoCompleteBox AutoCompleteBox(string text = string.Empty) => new AutoCompleteBox(text);

        /// <summary>
        /// Creates a <see cref="Tesserae.TextArea"/> component.
        /// </summary>
        public static TextArea TextArea(string text = string.Empty) => new TextArea(text);

        /// <summary>
        /// Creates a <see cref="Tesserae.ColorPicker"/> component.
        /// </summary>
        public static ColorPicker ColorPicker(Color color = null) => new ColorPicker(color);

        /// <summary>
        /// Creates a <see cref="Tesserae.DateTimePicker"/> component.
        /// </summary>
        public static DateTimePicker DateTimePicker(DateTime? dateTime = null) => new DateTimePicker(dateTime);

        /// <summary>
        /// Creates a <see cref="Tesserae.DatePicker"/> component.
        /// </summary>
        public static DatePicker DatePicker(DateTime? dateTime = null) => new DatePicker(dateTime);

        /// <summary>
        /// Creates a <see cref="Tesserae.NumberPicker"/> component.
        /// </summary>
        public static NumberPicker NumberPicker(int defaultValue = 0) => new NumberPicker(defaultValue);

        /// <summary>
        /// Creates a <see cref="Tesserae.CronEditor"/> component.
        /// </summary>
        public static CronEditor CronEditor(string initialCron = "0 12 * * *", bool initialEnabled = true) => new CronEditor(initialCron, initialEnabled);

        /// <summary>
        /// Creates a <see cref="Tesserae.GridPicker"/> component.
        /// </summary>
        public static GridPicker GridPicker(string[] columnNames, string[] rowNames, int states, int[][] initialStates, Action<Button, int, int> formatState, UnitSize[] columns = null, UnitSize rowHeight = null) => new GridPicker(columnNames, rowNames, states, initialStates, formatState, columns, rowHeight);

        /// <summary>
        /// Creates a <see cref="Tesserae.SearchBox"/> component.
        /// </summary>
        public static SearchBox SearchBox(string placeholder = string.Empty) => new SearchBox(placeholder);

        /// <summary>
        /// Creates a <see cref="Tesserae.SearchAskBox"/>: a text field with a Search and an Ask door at its edge.
        /// </summary>
        public static SearchAskBox SearchAskBox(string placeholder = null) => new SearchAskBox(placeholder);

        /// <summary>
        /// Creates a <see cref="Tesserae.OmniBox"/> component.
        /// </summary>
        public static OmniBox OmniBox(OmniBox.Config config) => new OmniBox(config);

        /// <summary>
        /// Creates a <see cref="Tesserae.AnnotatedTextEditor"/> component that renders annotated text with NLP entities.
        /// The provided async <paramref name="annotator"/> is invoked after the user stops typing (debounced).
        /// </summary>
        public static AnnotatedTextEditor AnnotatedTextEditor(Func<string, Task<AnnotatedTextEditor.Entity[]>> annotator, string initialText = null, int debounceMs = 500, string placeholder = null)
            => new AnnotatedTextEditor(annotator, initialText, debounceMs, placeholder);

        /// <summary>
        /// Creates a <see cref="Tesserae.Slider"/> component.
        /// </summary>
        public static Slider Slider(int val = 0, int min = 0, int max = 100, int step = 10) => new Slider(val, min, max, step);

        /// <summary>
        /// Creates a <see cref="Tesserae.TimeHistogramPicker"/> component.
        /// </summary>
        public static TimeHistogramPicker TimeHistogramPicker(DateTime[] values, int maxBuckets = 80) => new TimeHistogramPicker(values, maxBuckets);

        /// <summary>
        /// Creates a <see cref="Tesserae.TimeHistogramPicker"/> component from precomputed buckets.
        /// </summary>
        public static TimeHistogramPicker TimeHistogramPicker(TimeHistogramBucket[] buckets) => new TimeHistogramPicker(buckets);

        /// <summary>
        /// A Layer is a technical component that does not have specific Design guidance.
        ///
        /// Layers are used to render content outside of a DOM tree, at the end of the document. This allows content to escape traditional boundaries caused by "overflow: hidden" css rules and keeps it on the top without using z-index rules. This is useful for example in
        /// ContextualMenu and Tooltip scenarios, where the content should always overlay everything else.
        /// </summary>
        public static Layer Layer() => new Layer();

        /// <summary>
        /// Creates a <see cref="Tesserae.LayerHost"/> component.
        /// </summary>
        public static LayerHost LayerHost() => new LayerHost();

        /// <summary>
        /// Creates a <see cref="Tesserae.Nav"/> component.
        /// </summary>
        public static Nav Nav() => new Nav();

        /// <summary>
        /// Creates a <see cref="Tesserae.Nav.NavLink"/> component.
        /// </summary>
        public static Nav.NavLink NavLink(string text = null) => new Nav.NavLink(text);

        /// <summary>
        /// Creates a <see cref="Tesserae.Nav.NavLink"/> component.
        /// </summary>
        public static Nav.NavLink NavLink(IComponent content) => new Nav.NavLink(content);

        /// <summary>
        /// Creates a <see cref="Tesserae.Panel"/> component.
        /// </summary>
        public static Panel Panel(string     title = null) => new Panel(title);
        /// <summary>
        /// Creates a <see cref="Tesserae.Panel"/> component.
        /// </summary>
        public static Panel Panel(IComponent title)        => new Panel(title);
        /// <summary>
        /// Creates a <see cref="Tesserae.Drawer"/>: a sheet that slides up from the bottom of the screen.
        /// </summary>
        public static Drawer Drawer(string     title = null) => new Drawer(title);
        /// <summary>
        /// Creates a <see cref="Tesserae.Drawer"/>: a sheet that slides up from the bottom of the screen.
        /// </summary>
        public static Drawer Drawer(IComponent title)        => new Drawer(title);

        /// <summary>
        /// Creates a <see cref="Tesserae.Modal"/> component.
        /// </summary>
        public static Modal Modal(IComponent header = null) => new Modal(header);

        /// <summary>
        /// Creates a <see cref="Tesserae.Modal"/> component.
        /// </summary>
        public static Modal Modal(string header) => new Modal(string.IsNullOrWhiteSpace(header) ? null : TextBlock(header).SemiBold());

        /// <summary>
        /// Creates a <see cref="Tesserae.TutorialModal"/> component.
        /// </summary>
        public static TutorialModal TutorialModal()                              => new TutorialModal("",    "");
        /// <summary>
        /// Creates a <see cref="Tesserae.TutorialModal"/> component.
        /// </summary>
        public static TutorialModal TutorialModal(string title, string helpText) => new TutorialModal(title, helpText);

        /// <summary>
        /// Creates a <see cref="Tesserae.ProgressModal"/> component.
        /// </summary>
        public static ProgressModal ProgressModal() => new ProgressModal();

        /// <summary>
        /// Creates a <see cref="Tesserae.Dialog"/> component.
        /// </summary>
        public static Dialog Dialog(IComponent content = null, IComponent title = null, bool centerContent = true) => new Dialog(content, title, centerContent);

        /// <summary>
        /// Creates a <see cref="Tesserae.Dialog"/> component.
        /// </summary>
        public static Dialog Dialog(string text, bool centerContent = true) => new Dialog(content: string.IsNullOrWhiteSpace(text) ? null : TextBlock(text).MaxWidth(50.vw()), centerContent: centerContent);
        /// <summary>
        /// Creates a <see cref="Tesserae.Dialog"/> component.
        /// </summary>
        public static Dialog Dialog(string title, string content, bool centerContent = true) => new Dialog(title: string.IsNullOrWhiteSpace(title) ? null : TextBlock(title).MaxWidth(50.vw()), content: string.IsNullOrWhiteSpace(content) ? null : TextBlock(content).MaxWidth(50.vw()), centerContent: centerContent);

        /// <summary>
        /// Creates a <see cref="Tesserae.Pivot"/> component.
        /// </summary>
        public static Pivot Pivot() => new Pivot();
        /// <summary>
        /// Creates a new <see cref="CardPivot"/>.
        /// </summary>
        public static CardPivot CardPivot() => new CardPivot();
        /// <summary>
        /// Creates a new <see cref="SegmentedPivot"/>.
        /// </summary>
        public static SegmentedPivot SegmentedPivot() => new SegmentedPivot();
        /// <summary>
        /// Creates a new <see cref="Metric"/>.
        /// </summary>
        public static Metric Metric(string title, string value) => new Metric(title, value);
        /// <summary>
        /// Creates a new <see cref="Metric"/>.
        /// </summary>
        public static Metric Metric(IComponent title, IComponent value) => new Metric(title, value);

        /// <summary>
        /// Creates a new <see cref="Tesserae.IconTile"/> showing the given icon: the rounded, tinted square
        /// that leads a result row, a banner or a metric.
        /// </summary>
        public static IconTile IconTile(UIcons icon, string color = null, UIconsWeight weight = UIconsWeight.Regular) => new IconTile(icon, color, weight);

        /// <summary>
        /// Creates a new <see cref="Tesserae.IconTile"/> spelling the given short text out ("PPTX", "CSV")
        /// in place of a glyph.
        /// </summary>
        public static IconTile IconTile(string text, string color = null, TextSize? size = null) => new IconTile(text, color, size);

        /// <summary>
        /// Creates a new <see cref="Tesserae.IconTile"/> holding the given component - an
        /// <see cref="Tesserae.Image"/> thumbnail, an <see cref="Tesserae.Avatar"/>, an emoji.
        /// </summary>
        public static IconTile IconTile(IComponent iconOrImage, string color = null) => new IconTile(iconOrImage, color);

        /// <summary>
        /// Creates a new <see cref="Tesserae.ContributionBar"/>.
        /// </summary>
        public static ContributionBar ContributionBar() => new ContributionBar();

        /// <summary>
        /// Creates a new <see cref="Tesserae.BarList"/>: a ranked list of horizontal bars, each with a label and a value.
        /// </summary>
        public static BarList BarList() => new BarList();

        /// <summary>
        /// Creates a new <see cref="Tesserae.GanttChart"/>: labelled rows of bars on a shared timeline.
        /// </summary>
        public static GanttChart GanttChart() => new GanttChart();

        /// <summary>
        /// Creates a new <see cref="Tesserae.GanttRow"/> for a <see cref="Tesserae.GanttChart"/>, labelled with <paramref name="label"/>.
        /// </summary>
        public static GanttRow GanttRow(string label, params GanttBar[] bars) => new GanttRow(label, bars);

        /// <summary>
        /// Creates a new <see cref="Tesserae.GanttRow"/> for a <see cref="Tesserae.GanttChart"/>, labelled with a component.
        /// </summary>
        public static GanttRow GanttRow(IComponent label, params GanttBar[] bars) => new GanttRow(label, bars);

        /// <summary>
        /// Creates a new <see cref="Tesserae.GanttBar"/> spanning <paramref name="start"/> to <paramref name="end"/> on the chart's axis.
        /// </summary>
        public static GanttBar GanttBar(double start, double end) => new GanttBar(start, end);

        /// <summary>
        /// Creates a new <see cref="Tesserae.GanttBand"/> named <paramref name="label"/>, spanning <paramref name="start"/> to <paramref name="end"/> on the chart's axis.
        /// </summary>
        public static GanttBand GanttBand(double start, double end, string label) => new GanttBand(start, end, label);

        /// <summary>
        /// Creates a <see cref="Tesserae.PivotSelector"/> component.
        /// </summary>
        public static PivotSelector PivotSelector() => new PivotSelector();

        /// <summary>
        /// Creates a function that returns a component to be used as a pivot title.
        /// </summary>
        public static Func<IComponent> PivotTitle(string text) => () => Button(text).NoBackground().Regular();

        /// <summary>
        /// Creates a function that returns a component to be used as a pivot title.
        /// </summary>
        public static Func<IComponent> PivotTitle(string text, UIcons icon) => () => Button(text).NoBackground().Regular().SetIcon(icon);

        /// <summary>
        /// Creates a function that returns a component to be used as a segment pivot title.
        /// </summary>
        public static Func<IComponent> SegmentTitle(string text) => () => TextBlock(text).SemiBold();

        /// <summary>
        /// Creates a function that returns a component to be used as a segment pivot title.
        /// </summary>
        public static Func<IComponent> SegmentTitle(string text, UIcons icon) => () => HStack().NoWrap().AlignItemsCenter().Children(Icon(icon).PR(4), TextBlock(text).SemiBold());


        /// <summary>
        /// Creates a <see cref="Tesserae.Sidebar"/> component.
        /// </summary>
        public static Sidebar Sidebar(bool sortable = false) => new Sidebar(sortable);

        /// <summary>
        /// Creates a <see cref="Tesserae.SidebarPageBar"/>: the bar at the top of the content, with a back button
        /// to the sidebar, shown only while that sidebar renders as a page (<see cref="Tesserae.Sidebar.AsPage"/>).
        /// </summary>
        public static SidebarPageBar SidebarPageBar(Sidebar sidebar) => new SidebarPageBar(sidebar);

        /// <summary>
        /// Creates a <see cref="Tesserae.Sidenav"/> component (a vertical icon-only navigation rail).
        /// </summary>
        public static Sidenav Sidenav() => new Sidenav();

        /// <summary>
        /// Creates a <see cref="Tesserae.BottomNavigation"/>: a phone app's bottom tab bar, holding the given items.
        /// </summary>
        public static BottomNavigation BottomNavigation(params BottomNavigationItem[] items) => new BottomNavigation().Add(items);

        /// <summary>
        /// Creates a <see cref="Tesserae.BottomNavigationItem"/>: a link to <paramref name="href"/>, or a button when it is null.
        /// </summary>
        public static BottomNavigationItem BottomNavigationItem(string id, UIcons icon, string text, string href = null) => new BottomNavigationItem(id, icon, text, href);

        /// <summary>
        /// Creates a <see cref="Tesserae.FileExplorerList"/>: one folder of a repository, a row per folder and file with the
        /// last commit that changed it, folders first.
        /// </summary>
        public static FileExplorerList FileExplorerList(params FileExplorerEntry[] entries) => new FileExplorerList().Entries(entries);

        /// <summary>
        /// Creates a <see cref="Tesserae.FileExplorerEntry"/>: a folder when <paramref name="isFolder"/> is true, a file otherwise.
        /// </summary>
        public static FileExplorerEntry FileExplorerEntry(string name, bool isFolder = false) => new FileExplorerEntry(name, isFolder);

        /// <summary>
        /// Creates a <see cref="Tesserae.CommitList"/>: a repository's history, commits grouped by day, newest first.
        /// </summary>
        public static CommitList CommitList(params CommitListEntry[] entries) => new CommitList().Add(entries);

        /// <summary>
        /// Creates a <see cref="Tesserae.CommitListEntry"/> for commit <paramref name="sha"/>.
        /// </summary>
        public static CommitListEntry CommitListEntry(string sha, string message, string author, DateTime time) => new CommitListEntry(sha, message, author, time);

        /// <summary>
        /// Creates a <see cref="Tesserae.LogViewer"/>: a console that output lines are appended to, with ANSI colours, find,
        /// follow-the-tail and only the visible lines in the page.
        /// </summary>
        public static LogViewer LogViewer(params string[] lines) => new LogViewer().Append(lines);
      
        /// Creates a <see cref="Tesserae.BoxMap"/>: an architecture map of boxes that open in place, with the links between them.
        /// </summary>
        public static BoxMap BoxMap(BoxMapNode root = null, IEnumerable<BoxMapLink> links = null)
        {
            var map = new BoxMap();
            if (root is object) map.Data(root, links);
            return map;
        }

        /// <summary>
        /// Creates a <see cref="Tesserae.BoxMapNode"/>: one box of a <see cref="Tesserae.BoxMap"/>.
        /// </summary>
        public static BoxMapNode BoxMapNode(string id, string name, string summary = null, BoxMapKind kind = BoxMapKind.Group) => new BoxMapNode(id, name, summary, kind);

        /// <summary>
        /// Creates a <see cref="Tesserae.BoxMapLink"/> from box <paramref name="from"/> to box <paramref name="to"/>.
        /// </summary>
        public static BoxMapLink BoxMapLink(string from, string to, double weight = 1, string label = null) => new BoxMapLink(from, to, weight, label);

        /// <summary>
        /// Creates a <see cref="Tesserae.TaskBoard"/> component.
        /// </summary>
        public static TaskBoard TaskBoard() => new TaskBoard();

        /// <summary>
        /// Creates a <see cref="Tesserae.TaskBoardColumn"/> component.
        /// </summary>
        public static TaskBoardColumn TaskBoardColumn(string title, string sortableGroup = "taskboard") => new TaskBoardColumn(title, sortableGroup);

        /// <summary>
        /// Creates a <see cref="Tesserae.TaskBoardCard"/> component.
        /// </summary>
        public static TaskBoardCard TaskBoardCard(IComponent content) => new TaskBoardCard(content);

        //public static Sidebar.Item SidebarItem(string text, string icon, string href = null) => new Sidebar.Item(text, icon, href);

        //public static Sidebar.Item SidebarItem(string     text, IComponent icon, string href = null) => new Sidebar.Item(text, icon, href);
        //public static Sidebar.Item SidebarItem(IComponent text, string     icon, string href = null) => new Sidebar.Item(text, icon, href);
        //public static Sidebar.Item SidebarItem(IComponent text, string     href              = null) => new Sidebar.Item(text, href);
        //public static Sidebar.Item SidebarItem(IComponent text, IComponent icon, string href = null) => new Sidebar.Item(text, icon, href);

        /// <summary>
        /// Creates a <see cref="Tesserae.Message"/> component.
        /// </summary>
        public static Message Message(string title = null, string message = null) => new Message(title, message);

        /// <summary>
        /// Creates a <see cref="Tesserae.Banner"/>: a notice strip with an icon tile, a title and message, an
        /// action and a dismiss button. It renders inline anywhere, and is also what a
        /// <see cref="Tesserae.Toast"/> floats over the page.
        /// </summary>
        public static Banner Banner(string title = null, string message = null) => new Banner(title, message);

        /// <summary>
        /// Creates a <see cref="Tesserae.ChatArea"/> component.
        /// </summary>
        public static ChatArea ChatArea() => new ChatArea();

        /// <summary>
        /// Creates a <see cref="Tesserae.ChatMessage"/> component.
        /// </summary>
        public static ChatMessage ChatMessage(IComponent content, IComponent avatar = null, IComponent commands = null) => new ChatMessage(content, avatar, commands);

        /// <summary>
        /// Creates a <see cref="Tesserae.ChatMessage"/> component whose avatar is a pixel-art cat,
        /// wrapped in a <see cref="Tesserae.PixelAvatarBadge"/> so it reads like any other avatar.
        /// </summary>
        public static ChatMessage ChatMessage(IComponent content, PixelAvatar avatar, IComponent commands = null) => new ChatMessage(content, avatar, commands);

        /// <summary>
        /// Creates a <see cref="Tesserae.ChatMessage"/> component whose avatar is a pixel-art cat of
        /// the given design.
        /// </summary>
        public static ChatMessage ChatMessage(IComponent content, byte key, PixelAvatarDesign design, IComponent commands = null) => new ChatMessage(content, key, design, commands);

        /// <summary>
        /// Creates a <see cref="Tesserae.ToolCall"/> component that renders an
        /// inline tool-call indicator. The provided <paramref name="contentFactory"/>
        /// is invoked lazily the first time the user expands the tool call.
        /// </summary>
        public static ToolCall ToolCall(UIcons icon, string text, Func<IComponent> contentFactory = null) => new ToolCall(icon, text, contentFactory);

        /// <summary>
        /// Creates a <see cref="Tesserae.ToolCall"/> component with an already
        /// materialized content component.
        /// </summary>
        public static ToolCall ToolCall(UIcons icon, string text, IComponent content) => new ToolCall(icon, text, content);

        /// <summary>
        /// Creates a <see cref="Tesserae.ToolsUsed"/> summary that opens a
        /// list/detail popup when clicked.
        /// </summary>
        public static ToolsUsed ToolsUsed(params ToolCall[] tools) => new ToolsUsed(tools);

        /// <summary>
        /// Creates a <see cref="Tesserae.ToolCallInspect"/> body for a tool call: the arguments it
        /// was called with above the response it returned. Meant as the content of a
        /// <see cref="Tesserae.ToolCall"/>.
        /// </summary>
        public static ToolCallInspect ToolCallInspect(string arguments = null, string response = null) => new ToolCallInspect(arguments, response);

        /// <summary>
        /// Creates a <see cref="Tesserae.LiveProgress"/> line: one quiet, ellipsized line of progress
        /// text that is rewritten in place as updates stream in, never rebuilt or re-animated.
        /// </summary>
        public static LiveProgress LiveProgress(string text = null) => new LiveProgress(text);

        /// <summary>
        /// Creates a <see cref="Tesserae.ContextCard"/>: a compact card describing one piece of context
        /// attached to a conversation (a file, a page, a dataset), showing the given icon on a colored
        /// tile beside the label.
        /// </summary>
        public static ContextCard ContextCard(string label, UIcons icon = UIcons.File, UIconsWeight weight = UIconsWeight.Regular) => new ContextCard(label, icon, weight);

        /// <summary>
        /// Creates a <see cref="Tesserae.ContextCard"/> whose tile shows the given icon or image
        /// component instead of a <see cref="UIcons"/> glyph.
        /// </summary>
        public static ContextCard ContextCard(string label, IComponent iconOrImage) => new ContextCard(label, iconOrImage);

        /// <summary>
        /// Creates a <see cref="Tesserae.ContextCard"/> standing for a person: a compact <see cref="Tesserae.Avatar"/>
        /// built from <paramref name="imageUrl"/>, or from <paramref name="initials"/> (derived from
        /// <paramref name="name"/> when not given, see <see cref="Tesserae.Avatar.InitialsFor"/>), with the name as
        /// the label. Add <c>.Compact()</c> for a one-line chip, <c>.SetSubLabel(...)</c> for a role or an e-mail.
        /// </summary>
        public static ContextCard AvatarContextCard(string name, string imageUrl = null, string initials = null, AvatarPresence presence = AvatarPresence.None)
            => new ContextCard(name, new Avatar(imageUrl, string.IsNullOrWhiteSpace(initials) ? Tesserae.Avatar.InitialsFor(name) : initials).Compact().Presence(presence));

        /// <summary>
        /// Creates a <see cref="Tesserae.ActionCard{TData}"/>: a card offering actions about one
        /// object, its identity on the left and the actions on the right. Each action carries a
        /// <typeparamref name="TData"/> the handler reads back.
        /// </summary>
        public static ActionCard<TData> ActionCard<TData>(string label, UIcons icon = UIcons.Cube, UIconsWeight weight = UIconsWeight.Regular) => new ActionCard<TData>(label, icon, weight);

        /// <summary>
        /// Creates a <see cref="Tesserae.ActionCard{TData}"/> whose tile shows the given icon or image
        /// component instead of a <see cref="UIcons"/> glyph.
        /// </summary>
        public static ActionCard<TData> ActionCard<TData>(string label, IComponent iconOrImage) => new ActionCard<TData>(label, iconOrImage);

        /// <summary>
        /// Creates a <see cref="Tesserae.ActionCardGroup{TData}"/> drawing several
        /// <see cref="Tesserae.ActionCard{TData}"/> cards as one, a row per object.
        /// </summary>
        public static ActionCardGroup<TData> ActionCardGroup<TData>(params ActionCard<TData>[] cards) => new ActionCardGroup<TData>(cards);

        /// <summary>
        /// Creates a <see cref="Tesserae.OmniResult{T}"/> search-result row for the given result: an icon
        /// tile, a title with an optional badge, an optional highlighted excerpt, an optional footer naming
        /// the source, and an optional <see cref="Tesserae.PagesStack"/> preview.
        /// </summary>
        public static OmniResult<T> OmniResult<T>(T result, string title = null) => new OmniResult<T>(result, title);

        /// <summary>
        /// Creates a <see cref="Tesserae.DetailsGrid"/>: a bordered table of label/value rows - the
        /// "Owner / Size / Modified" block of metadata a preview shows beside what it is previewing.
        /// </summary>
        /// <param name="columns">How many label/value columns to lay the rows out in. One by default.</param>
        public static DetailsGrid DetailsGrid(int columns = 1) => new DetailsGrid(columns);

        /// <summary>
        /// Creates a <see cref="Tesserae.PagesStack"/> showing the given page thumbnails: a stack of
        /// overlapping pages that fans out when hovered, inside a rail wide enough for the fan.
        /// </summary>
        public static PagesStack PagesStack(params string[] imageUrls) => new PagesStack(imageUrls);

        /// <summary>
        /// Creates a <see cref="Tesserae.PagesStack"/> showing the given number of blank ruled pages, for a
        /// document with no thumbnails to show.
        /// </summary>
        public static PagesStack PagesStack(int pages) => new PagesStack(pages);

        /// <summary>
        /// Creates a <see cref="Tesserae.ContextCards"/> group: the given <see cref="Tesserae.ContextCard"/>s
        /// behind one summary pill that expands to list them, or - with <see cref="Tesserae.ContextCards.Compact()"/>
        /// - a compact row of pills that collapses everything past the fifth into a "+N more" pill.
        /// </summary>
        public static ContextCards ContextCards(params ContextCard[] cards) => new ContextCards(cards);

        /// <summary>
        /// Creates a <see cref="Tesserae.ContextCards"/> group holding the given cards.
        /// </summary>
        public static ContextCards ContextCards(IEnumerable<ContextCard> cards) => new ContextCards(cards);

        /// <summary>
        /// Creates a <see cref="Tesserae.Questionnaire"/> component that
        /// shows the given question and answer options. When the user
        /// picks an option (or one is set programmatically) the component
        /// switches to a "response selected" mode.
        /// </summary>
        public static Questionnaire Questionnaire(string question, IEnumerable<string> options = null) => new Questionnaire(question, options);

        /// <summary>
        /// Creates a <see cref="Tesserae.Questionnaire"/> component that
        /// shows the given question and answer options.
        /// </summary>
        public static Questionnaire Questionnaire(string question, params string[] options) => new Questionnaire(question, options);

        /// <summary>
        /// Creates a <see cref="Tesserae.Toast"/> component.
        /// </summary>
        public static Toast Toast() => new Toast();

        /// <summary>
        /// Creates a <see cref="Tesserae.SavingToast"/> component.
        /// </summary>
        public static SavingToast SavingToast(string initialMessage = null) => new SavingToast(initialMessage);

        /// <summary>
        /// Creates a <see cref="Tesserae.SaveButton"/> component.
        /// </summary>
        public static SaveButton SaveButton() => new SaveButton();

        /// <summary>
        /// Creates a <see cref="Tesserae.ProgressIndicator"/> component.
        /// </summary>
        public static ProgressIndicator ProgressIndicator() => new ProgressIndicator();

        /// <summary>
        /// Creates a <see cref="Tesserae.NodeView"/> component.
        /// </summary>
        public static NodeView NodeView(Action<NodeView.IViewSettings> settings = null)                            => new NodeView(settings);

        /// <summary>
        /// Creates a <see cref="Tesserae.Diagram"/> component (a zoomable diagram surface of nodes and cards, with automatic layout, arrows and nested child diagrams).
        /// </summary>
        public static Diagram Diagram() => new Diagram();

        /// <summary>
        /// Creates a <see cref="Tesserae.Diagram.Node"/> component to be added to a <see cref="Tesserae.Diagram"/>.
        /// </summary>
        public static Diagram.Node DiagramNode(string text = "") => new Diagram.Node(text);

        /// <summary>
        /// Creates a <see cref="Tesserae.Diagram.Card"/>: a box with a header and rows, each row with ports edges can attach to.
        /// </summary>
        public static Diagram.Card DiagramCard(string title, DiagramCardKind kind = DiagramCardKind.Default) => new Diagram.Card(title, kind);
        /// <summary>
        /// Creates a <see cref="Tesserae.Dropdown"/> component.
        /// </summary>
        public static Dropdown Dropdown()                            => new Dropdown();
        /// <summary>
        /// Creates a <see cref="Tesserae.Dropdown"/> component.
        /// </summary>
        public static Dropdown Dropdown(string          noItemsText) => new Dropdown(noItemsSpan: string.IsNullOrWhiteSpace(noItemsText) ? null : Span(Att(text: noItemsText)));
        /// <summary>
        /// Creates a <see cref="Tesserae.Dropdown"/> component.
        /// </summary>
        public static Dropdown Dropdown(HTMLSpanElement noItemsSpan) => new Dropdown(noItemsSpan);

        /// <summary>
        /// Creates a <see cref="Tesserae.Dropdown.Item"/> component.
        /// </summary>
        public static Dropdown.Item DropdownItem() => new Dropdown.Item("");

        /// <summary>
        /// Creates a <see cref="Tesserae.Dropdown.Item"/> component.
        /// </summary>
        public static Dropdown.Item DropdownItem(string text, string selectedText = string.Empty, UIcons? icon = null) => new Dropdown.Item(text, selectedText, icon);

        /// <summary>
        /// Creates a <see cref="Tesserae.Dropdown.Item"/> component from a single component, which is drawn in
        /// the list and copied into the closed box. Obsolete - the copy has no event listeners and never loads
        /// a <see cref="Defer(Func{Task{IComponent}})"/>; pass a <see cref="Func{IComponent}"/> instead and the
        /// list and the box each get their own live component from the same recipe.
        /// </summary>
        [Obsolete("The box gets a copy of the row, which has no listeners and never loads a Defer. Pass a Func<IComponent> instead, so the box builds its own live component from the same recipe.")]
        public static Dropdown.Item DropdownItem(IComponent content) => new Dropdown.Item(content);

        /// <summary>
        /// Creates a <see cref="Tesserae.Dropdown.Item"/> component.
        /// </summary>
        public static Dropdown.Item DropdownItem(IComponent content, IComponent selectedContent) => new Dropdown.Item(content, selectedContent);

        /// <summary>
        /// Creates a <see cref="Tesserae.Dropdown.Item"/> component from a component for the row and a recipe
        /// for the box, so the box's is built only if the option is selected.
        /// </summary>
        public static Dropdown.Item DropdownItem(IComponent content, Func<IComponent> selectedContent) => new Dropdown.Item(content, selectedContent);

        /// <summary>
        /// Creates a <see cref="Tesserae.Dropdown.Item"/> component from one recipe, used for the row in the
        /// list and again for the closed box - so the two are separate, live components, and the box's is built
        /// only if the option is selected.
        /// </summary>
        public static Dropdown.Item DropdownItem(Func<IComponent> content) => new Dropdown.Item(content);

        /// <summary>
        /// Creates a <see cref="Tesserae.ContextMenu"/> component.
        /// </summary>
        public static ContextMenu ContextMenu() => new ContextMenu();

        /// <summary>
        /// Creates a <see cref="Tesserae.ContextMenu.Item"/> component.
        /// </summary>
        public static ContextMenu.Item ContextMenuItem(string text = string.Empty) => new ContextMenu.Item(text);

        /// <summary>
        /// Creates a <see cref="Tesserae.ContextMenu.Item"/> component.
        /// </summary>
        public static ContextMenu.Item ContextMenuItem(IComponent component) => new ContextMenu.Item(component);

        /// <summary>
        /// Creates an empty <see cref="Tesserae.Popover"/>. Configure it with <c>.Content(...)</c> and the
        /// other fluent setters, then call <c>ShowFor(anchor)</c> to display it anchored to a component.
        /// </summary>
        public static Popover Popover() => new Popover();

        /// <summary>
        /// Creates a <see cref="Tesserae.Popover"/> already populated with the given content.
        /// </summary>
        /// <param name="content">The component to show inside the popover surface.</param>
        public static Popover Popover(IComponent content) => new Popover(content);

        /// <summary>
        /// Creates an empty <see cref="Tesserae.Menu"/>. Add items with <c>.Items(...)</c> or
        /// <c>.Item(...)</c> and show it with <c>ShowFor(anchor)</c>. Unlike <see cref="ContextMenu"/>
        /// (which is mouse-tracking and oriented toward right-click flows), <see cref="Menu"/> uses the
        /// shared <see cref="Tesserae.Popover"/> primitive and supports arbitrarily nested submenus.
        /// </summary>
        public static Menu Menu() => new Menu();

        /// <summary>
        /// Creates a leaf <see cref="Menu.Item"/> with the given label.
        /// </summary>
        public static Menu.Item MenuItem(string text) => new Menu.Item(text);

        /// <summary>
        /// Creates a leaf <see cref="Menu.Item"/> with the given label and leading icon.
        /// </summary>
        public static Menu.Item MenuItem(string text, UIcons icon) => new Menu.Item(text, icon);

        /// <summary>
        /// Creates a non-interactive header <see cref="Menu.Item"/> used to group nearby items.
        /// </summary>
        public static Menu.Item MenuHeader(string text) => new Menu.Item(text).Header();

        /// <summary>
        /// Creates a thin divider <see cref="Menu.Item"/> used to visually separate groups of items.
        /// </summary>
        public static Menu.Item MenuDivider() => new Menu.Item(string.Empty).Divider();

        /// <summary>
        /// Creates a <see cref="Tesserae.DateRangePicker"/> bound to the given (optional) initial range.
        /// </summary>
        /// <param name="from">Optional initial "from" date.</param>
        /// <param name="to">Optional initial "to" date.</param>
        public static DateRangePicker DateRangePicker(DateTime? from = null, DateTime? to = null) => new DateRangePicker(from, to);

        /// <summary>
        /// Creates an empty <see cref="Tesserae.TagsInput"/>. Configure it with fluent setters and read
        /// values via <c>Tags</c> or <c>AsObservable()</c>.
        /// </summary>
        public static TagsInput TagsInput() => new TagsInput();

        /// <summary>
        /// Creates a <see cref="Tesserae.TagsInput"/> pre-populated with the given tags.
        /// </summary>
        public static TagsInput TagsInput(params string[] initialTags) => new TagsInput(initialTags);

        /// <summary>
        /// Creates a <see cref="Tesserae.Spinner"/> component.
        /// </summary>
        public static Spinner Spinner(string text = string.Empty) => new Spinner(text);




        /// <summary>
        /// Creates a <see cref="Tesserae.SplitView"/> component.
        /// </summary>
        public static SplitView           SplitView()           => new SplitView();
        /// <summary>
        /// Creates a <see cref="Tesserae.HorizontalSplitView"/> component.
        /// </summary>
        public static HorizontalSplitView HorizontalSplitView() => new HorizontalSplitView();

        /// <summary>
        /// Creates a <see cref="Tesserae.DockPanel"/>: an IDE-style layout of a document with <see cref="Tesserae.DockPane"/>s
        /// docked around it, which the user can resize, tab together, unpin to a rail, close and drag to another edge.
        /// </summary>
        public static DockPanel DockPanel() => new DockPanel();

        /// <summary>
        /// Creates a <see cref="Tesserae.DockPane"/> for a <see cref="Tesserae.DockPanel"/>. The id is the pane's stable
        /// identity in a saved layout; dock it with <c>.Left()</c>, <c>.Right()</c>, <c>.Top()</c> or <c>.Bottom()</c>.
        /// </summary>
        public static DockPane DockPane(string id, string title, IComponent content) => new DockPane(id, title, content);

        /// <summary>
        /// Creates a <see cref="Tesserae.VirtualizedList"/> component.
        /// </summary>
        public static VirtualizedList VirtualizedList(int rowsPerPage = 4, int columnsPerRow = 4) => new VirtualizedList(rowsPerPage, columnsPerRow);

        /// <summary>
        /// Creates a <see cref="Tesserae.SearchableList{T}"/> component.
        /// </summary>
        public static SearchableList<T> SearchableList<T>(T[] components, params UnitSize[] columns) where T : ISearchableItem => new SearchableList<T>(components, columns);

        /// <summary>
        /// Creates a <see cref="Tesserae.SearchableList{T}"/> component.
        /// </summary>
        public static SearchableList<T> SearchableList<T>(ObservableList<T> components, params UnitSize[] columns) where T : ISearchableItem => new SearchableList<T>(components, columns);

        /// <summary>
        /// Creates a <see cref="Tesserae.SearchableGroupedList{T}"/> component.
        /// </summary>
        public static SearchableGroupedList<T> SearchableGroupedList<T>(T[] components, Func<string, IComponent> groupedItemHeaderGenerator, params UnitSize[] columns) where T : ISearchableGroupedItem => new SearchableGroupedList<T>(components, groupedItemHeaderGenerator, columns);

        /// <summary>
        /// Creates a <see cref="Tesserae.SearchableGroupedList{T}"/> component.
        /// </summary>
        public static SearchableGroupedList<T> SearchableGroupedList<T>(ObservableList<T> components, Func<string, IComponent> groupedItemHeaderGenerator, params UnitSize[] columns) where T : ISearchableGroupedItem => new SearchableGroupedList<T>(components, groupedItemHeaderGenerator, columns);

        /// <summary>
        /// Creates a <see cref="Tesserae.ItemsList"/> component.
        /// </summary>
        public static ItemsList ItemsList(IComponent[] components, params UnitSize[] columns) => new ItemsList(components, columns);

        /// <summary>
        /// Creates a <see cref="Tesserae.ItemsList"/> component.
        /// </summary>
        public static ItemsList ItemsList(ObservableList<IComponent> components, params UnitSize[] columns) => new ItemsList(components, columns);

        /// <summary>
        /// Creates a <see cref="Tesserae.InfiniteScrollingList"/> component.
        /// </summary>
        public static InfiniteScrollingList InfiniteScrollingList(Func<IComponent[]>       getNextItemPage, params UnitSize[]        columns)                                    => new InfiniteScrollingList(getNextItemPage, columns);
        /// <summary>
        /// Creates a <see cref="Tesserae.InfiniteScrollingList"/> component.
        /// </summary>
        public static InfiniteScrollingList InfiniteScrollingList(Func<Task<IComponent[]>> getNextItemPage, params UnitSize[]        columns)                                    => new InfiniteScrollingList(getNextItemPage, columns);
        /// <summary>
        /// Creates a <see cref="Tesserae.InfiniteScrollingList"/> component.
        /// </summary>
        public static InfiniteScrollingList InfiniteScrollingList(IComponent[]             initComponents,  Func<Task<IComponent[]>> getNextItemPage, params UnitSize[] columns) => new InfiniteScrollingList(initComponents,  getNextItemPage, columns);
        /// <summary>
        /// Creates a <see cref="Tesserae.InfiniteScrollingList"/> component.
        /// </summary>
        public static InfiniteScrollingList InfiniteScrollingList(IComponent[]             initComponents,  Func<IComponent[]>       getNextItemPage, params UnitSize[] columns) => new InfiniteScrollingList(initComponents,  getNextItemPage, columns);

        /// <summary>
        /// Creates a <see cref="Tesserae.DetailsList{TDetailsListItem}"/> component.
        /// </summary>
        public static DetailsList<TDetailsListItem> DetailsList<TDetailsListItem>(params IDetailsListColumn[] columns) where TDetailsListItem : class, IDetailsListItem<TDetailsListItem> => new DetailsList<TDetailsListItem>(columns);

        /// <summary>
        /// Creates a <see cref="Tesserae.DetailsListIconColumn"/> component.
        /// </summary>
        public static DetailsListIconColumn IconColumn(Icon icon, UnitSize width, bool     enableColumnSorting = false, string sortingKey          = null,  Action onColumnClick = null)                              => new DetailsListIconColumn(icon, width, null,     enableColumnSorting, sortingKey, onColumnClick);
        /// <summary>
        /// Creates a <see cref="Tesserae.DetailsListIconColumn"/> component.
        /// </summary>
        public static DetailsListIconColumn IconColumn(Icon icon, UnitSize width, UnitSize maxWidth,                    bool   enableColumnSorting = false, string sortingKey    = null, Action onColumnClick = null) => new DetailsListIconColumn(icon, width, maxWidth, enableColumnSorting, sortingKey, onColumnClick);

        /// <summary>
        /// Creates a <see cref="Tesserae.DetailsListColumn"/> component.
        /// </summary>
        public static DetailsListColumn DetailsListColumn(string title, UnitSize width, bool     isRowHeader = false, bool enableColumnSorting = false, string sortingKey          = null,  Action onColumnClick = null)                              => new DetailsListColumn(title, width, null,     isRowHeader, enableColumnSorting, sortingKey, onColumnClick);
        /// <summary>
        /// Creates a <see cref="Tesserae.DetailsListColumn"/> component.
        /// </summary>
        public static DetailsListColumn DetailsListColumn(string title, UnitSize width, UnitSize maxWidth,            bool isRowHeader         = false, bool   enableColumnSorting = false, string sortingKey    = null, Action onColumnClick = null) => new DetailsListColumn(title, width, maxWidth, isRowHeader, enableColumnSorting, sortingKey, onColumnClick);

        /// <summary>
        /// Creates a <see cref="Tesserae.Picker{TPickerItem}"/> component.
        /// </summary>
        public static Picker<TPickerItem> Picker<TPickerItem>(int maximumAllowedSelections = int.MaxValue, bool duplicateSelectionsAllowed = false, int suggestionsTolerance = 0, bool renderSelectionsInline = true, string suggestionsTitleText = null) where TPickerItem : class, IPickerItem => new Picker<TPickerItem>(maximumAllowedSelections, duplicateSelectionsAllowed, suggestionsTolerance, renderSelectionsInline, suggestionsTitleText);

        /// <summary>
        /// Creates a <see cref="Tesserae.VisibilitySensor"/> component.
        /// </summary>
        public static VisibilitySensor VisibilitySensor(Action<VisibilitySensor> onVisible, bool singleCall = true, IComponent message = null) => new VisibilitySensor(onVisible, singleCall, message);

        /// <summary>
        /// Creates a <see cref="Tesserae.CombinedObservable{T1, T2}"/> helper.
        /// </summary>
        public static CombinedObservable<T1, T2> Combine<T1, T2>(IObservable<T1> o1, IObservable<T2> o2) => new CombinedObservable<T1, T2>(o1, o2);

        /// <summary>
        /// Creates a <see cref="Tesserae.ChatTimeDivider"/>: a wavy divider with the time, for where a chat transcript picks up
        /// again after a pause (see <see cref="Tesserae.ChatTimeDivider.IsGap"/>).
        /// </summary>
        /// <param name="time">When the messages below the divider start.</param>
        /// <param name="label">The text to show instead of the formatted time. None formats <paramref name="time"/>.</param>
        public static ChatTimeDivider ChatTimeDivider(DateTimeOffset time, string label = null) => new ChatTimeDivider(time, label);

        /// <summary>
        /// Creates a <see cref="Tesserae.ConversationList"/>: a chat history with a pinned section, a search, a filter by
        /// state and by time, and a flyout for a collapsed sidebar.
        /// </summary>
        /// <param name="title">The header's title. None leaves the header with only its buttons.</param>
        public static ConversationList ConversationList(string title = null) => new ConversationList(title);

        /// <summary>
        /// Creates a <see cref="Tesserae.WorkerCard"/>: the card an assistant leaves in a chat when it hands work to other
        /// agents - a header ("Started 3 workers") and a row per worker with who does it and a live status.
        /// </summary>
        /// <param name="title">The header, e.g. "Started 3 workers".</param>
        public static WorkerCard WorkerCard(string title = null) => new WorkerCard(title);

        /// <summary>
        /// Creates a <see cref="Tesserae.Conversation"/>: an issue-style discussion thread of comments and events on a rail.
        /// </summary>
        public static Conversation Conversation() => new Conversation();

        /// <summary>
        /// Creates a <see cref="Tesserae.ConversationComment"/>: one comment card with a Markdown body, for a <see cref="Tesserae.Conversation"/>.
        /// </summary>
        public static ConversationComment ConversationComment(string author, string markdown = null, string timestamp = null, Avatar avatar = null) => new ConversationComment(author, markdown, timestamp, avatar);

        /// <summary>
        /// Creates a <see cref="Tesserae.ConversationEvent"/>: a one-line event on a <see cref="Tesserae.Conversation"/>'s rail.
        /// </summary>
        public static ConversationEvent ConversationEvent(UIcons icon, string actor, string text, string timestamp = null) => new ConversationEvent(icon, actor, text, timestamp);

        /// <summary>
        /// Creates a <see cref="Tesserae.ConversationComposer"/>: the Markdown reply box at the foot of a <see cref="Tesserae.Conversation"/>.
        /// </summary>
        public static ConversationComposer ConversationComposer(Avatar avatar = null, string placeholder = "Add your comment here...", string submitText = "Comment") => new ConversationComposer(avatar, placeholder, submitText);

        /// <summary>
        /// Creates a <see cref="Tesserae.MetadataPanel"/>: the column of assignees, labels, milestone and participants beside a conversation.
        /// </summary>
        public static MetadataPanel MetadataPanel() => new MetadataPanel();

        /// <summary>
        /// Creates a <see cref="Tesserae.MetadataSection"/> for a <see cref="Tesserae.MetadataPanel"/>.
        /// </summary>
        public static MetadataSection MetadataSection(string title, string emptyText = null) => new MetadataSection(title, emptyText);

        /// <summary>
        /// Creates a <see cref="Tesserae.Timeline"/> component.
        /// </summary>
        public static Timeline     Timeline()                   => new Timeline();
        /// <summary>
        /// Creates a <see cref="Tesserae.Teaching"/> component.
        /// </summary>
        public static Teaching     Teaching()                   => new Teaching();
        /// <summary>
        /// Creates a new <see cref="Sparkline"/>.
        /// </summary>
        public static Sparkline Sparkline(double[] data, double width = 100, double height = 30, string color = "") => new Sparkline(data, width, height, color);

        /// <summary>
        /// Creates a new <see cref="Tesserae.TrendBadge"/>: an arrow and the size of a change, colored by whether the movement is good news.
        /// </summary>
        public static TrendBadge TrendBadge(string text, TrendDirection direction = TrendDirection.Flat, TrendSentiment sentiment = TrendSentiment.Neutral) => new TrendBadge(text, direction, sentiment);

        /// <summary>
        /// Creates a new <see cref="Tesserae.TargetBar"/>: a thin bar that measures a value against a target.
        /// </summary>
        public static TargetBar TargetBar(double value, double target = 100, double max = 150) => new TargetBar(value, target, max);

        /// <summary>
        /// Creates a new <see cref="Tesserae.DataTable"/>: a header band over rows of components, each row optionally flagged with a colored edge.
        /// </summary>
        public static DataTable DataTable() => new DataTable();

        /// <summary>
        /// Creates a metadata-driven <see cref="Tesserae.PropertyGrid{T}"/> that auto-generates a two-way-bound
        /// editing form for the supplied object.
        /// </summary>
        public static PropertyGrid<T> PropertyGrid<T>(T instance) => new PropertyGrid<T>(instance);

        /// <summary>
        /// Creates a new responsive SVG <see cref="Tesserae.LineChart"/>. Add data with <c>.Series(...)</c> / <c>.Data(...)</c>.
        /// </summary>
        public static LineChart LineChart() => new LineChart();

        /// <summary>
        /// Creates a new responsive SVG <see cref="Tesserae.LineChart"/> seeded with a single series of values.
        /// </summary>
        public static LineChart LineChart(double[] data) => new LineChart().Data(data);

        /// <summary>
        /// Creates a new responsive SVG <see cref="Tesserae.BarChart"/>. Add data with <c>.Series(...)</c> / <c>.Data(...)</c>.
        /// </summary>
        public static BarChart BarChart() => new BarChart();

        /// <summary>
        /// Creates a new responsive SVG <see cref="Tesserae.BarChart"/> seeded with a single series of values.
        /// </summary>
        public static BarChart BarChart(double[] data) => new BarChart().Data(data);

        /// <summary>
        /// Creates a new responsive SVG <see cref="Tesserae.AreaChart"/>. Add data with <c>.Series(...)</c> / <c>.Data(...)</c>.
        /// </summary>
        public static AreaChart AreaChart() => new AreaChart();

        /// <summary>
        /// Creates a new responsive SVG <see cref="Tesserae.AreaChart"/> seeded with a single series of values.
        /// </summary>
        public static AreaChart AreaChart(double[] data) => new AreaChart().Data(data);

        /// <summary>
        /// Creates a new responsive SVG <see cref="Tesserae.PieChart"/>. Add data with <c>.Data(...)</c> and labels with <c>.Labels(...)</c>.
        /// </summary>
        public static PieChart PieChart() => new PieChart();

        /// <summary>
        /// Creates a new responsive SVG <see cref="Tesserae.PieChart"/> seeded with slice values.
        /// </summary>
        public static PieChart PieChart(double[] data) => new PieChart().Data(data);

        /// <summary>
        /// Creates a new responsive SVG <see cref="Tesserae.HeatMap"/>. Add a matrix with <c>.Data(...)</c> or a row
        /// per <c>.Series(...)</c>, and label the axes with <c>.XAxis(...)</c> / <c>.YAxis(...)</c>.
        /// </summary>
        public static HeatMap HeatMap() => new HeatMap();

        /// <summary>
        /// Creates a new responsive SVG <see cref="Tesserae.HeatMap"/> seeded with a matrix of values, one array per row.
        /// </summary>
        public static HeatMap HeatMap(double[][] data) => new HeatMap().Data(data);

        /// <summary>
        /// Creates a zoomable, canvas-drawn <see cref="Tesserae.TreeMap"/>: nested rectangles sized by value, leaves
        /// coloured by category, with a legend of each category's share. Build the tree from <see cref="TreeMapNode"/>s.
        /// </summary>
        public static TreeMap TreeMap(TreeMapNode root = null) => new TreeMap(root);

        /// <summary>
        /// Creates an <see cref="Tesserae.ActivityCalendar"/>: a calendar heat map of daily activity, one square per
        /// day from a month up to a year. Hand it the days with <c>.Data(...)</c> and pick the range with
        /// <c>.LastDays(365)</c>, <c>.Year(...)</c>, <c>.Month(...)</c> or <c>.Range(...)</c>.
        /// </summary>
        public static ActivityCalendar ActivityCalendar() => new ActivityCalendar();

        /// <summary>
        /// Creates a <see cref="Tesserae.Scheduler"/>: a calendar of appointments with Day, Week, Month, Agenda and
        /// multi-resource Timeline views. Hand it the data with <c>.Appointments(...)</c> and <c>.Resources(...)</c>, and
        /// apply what the user asks for in <c>.OnMove</c>, <c>.OnResize</c> and <c>.OnCreate</c>: it never changes the
        /// appointments itself.
        /// </summary>
        public static Scheduler Scheduler() => new Scheduler();

        /// <summary>
        /// Creates a <see cref="Tesserae.StepsSlider{T}"/> component.
        /// </summary>
        public static StepsSlider<T> StepsSlider<T>(params T[] steps) where T : IEquatable<T> => new StepsSlider<T>(steps);

        /// <summary>
        /// Creates a <see cref="Tesserae.Rating"/> component.
        /// </summary>
        public static Rating Rating(int maxStars = 5) => new Rating(maxStars);

        /// <summary>
        /// Creates a <see cref="Tesserae.ProgressRing"/> component.
        /// </summary>
        public static ProgressRing ProgressRing(int size = 48, int thickness = 4) => new ProgressRing(size, thickness);

        /// <summary>
        /// Creates a <see cref="Tesserae.ColorPalette"/> component.
        /// </summary>
        public static ColorPalette ColorPalette() => new ColorPalette();

        /// <summary>
        /// Creates a <see cref="Tesserae.KeyboardShortcut"/> component.
        /// </summary>
        public static KeyboardShortcut KeyboardShortcut(params string[] keys) => new KeyboardShortcut(keys);

        /// <summary>
        /// Creates a <see cref="Tesserae.ShortcutGuide"/> component.
        /// </summary>
        public static ShortcutGuide ShortcutGuide(string title = "Keyboard shortcuts") => new ShortcutGuide(title);

        /// <summary>
        /// Creates a <see cref="Tesserae.NotificationCenter"/> component.
        /// </summary>
        public static NotificationCenter NotificationCenter() => new NotificationCenter();

        /// <summary>
        /// Creates a <see cref="Tesserae.ToolAgentSelector"/> component.
        /// </summary>
        public static ToolAgentSelector ToolAgentSelector(string label = "Tools", UIcons icon = UIcons.Tools) => new ToolAgentSelector(label, icon);

        /// <summary>
        /// Creates a <see cref="Tesserae.ToolAgentSelector.Item"/> component.
        /// </summary>
        public static ToolAgentSelector.Item ToolAgentSelectorItem(string id, string title, string description = null, UIcons? icon = null) => new ToolAgentSelector.Item(id, title, description, icon);

        /// <summary>
        /// Converts a <see cref="Tesserae.Button"/> to a <see cref="Tesserae.ToggleButton"/>.
        /// </summary>
        public static ToggleButton ToToggle(this Button button) => new ToggleButton(button);

        /// <summary>
        /// Tries to remove a child element from a parent element.
        /// </summary>
        public static void TryRemoveChild(HTMLElement parentElement, HTMLElement childToRemove)
        {
            if(parentElement.contains(childToRemove))
            {
                parentElement.removeChild(childToRemove);
            }
        }

        /// <summary>
        /// Creates a new <see cref="BackgroundArea"/>.
        /// </summary>
        public static BackgroundArea CenteredCardWithBackground(IComponent content)
        {
            var card = Card(content, noAnimation: true).Padding(32.px());
            card.Render().style.maxHeight = "calc(100% - 32px)";
            return BackgroundArea(card).S();
        }
        /// <summary>
        /// Creates a new <see cref="BackgroundArea"/>.
        /// </summary>
        public static BackgroundArea CenteredWithBackground(IComponent content) => BackgroundArea(Stack().Children(content).P(32)).S();
        /// <summary>
        /// Creates a new <see cref="BackgroundArea"/>.
        /// </summary>
        public static BackgroundArea ZeroPaddingCenteredCardWithBackground(IComponent content, int outerPadding = 32) => BackgroundArea(Card(content, noAnimation: true).NoPadding().Padding(outerPadding.px())).S();
    }
}
