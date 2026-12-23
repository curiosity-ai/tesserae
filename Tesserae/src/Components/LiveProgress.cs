using System;
using static Transpose.Core.dom;
using static Tesserae.UI;
using Tesserae.Signals;
using Transpose.Signals;

namespace Tesserae
{
    /// <summary>
    /// A single quiet line of live progress text ("Reading documents · Encoding 57%") meant to be
    /// updated many times a second while a long-running task streams its progress.
    /// <para>
    /// The line, and the tooltip carrying its untruncated text, are built once and never rebuilt:
    /// an update writes the new text into the elements already on screen. Nothing fades in or out,
    /// so a stream of updates reads as one line changing rather than a component being replaced.
    /// </para>
    /// <para>
    /// It also survives a host that refreshes itself by diffing a freshly built layout onto the DOM
    /// already on screen (<see cref="DeltaComponent"/>, and so <see cref="ChatMessage"/>): the line
    /// element the reader sees is then the one an earlier layout built and the diff keeps patching,
    /// so the tooltip follows the text of the element rather than the text a given instance was told
    /// to show, and the line opts its subtree out of the fade the diff puts on patched content.
    /// </para>
    /// </summary>
    [Transpose.Name("tss.LiveProgress")]
    public sealed class LiveProgress : ComponentBase<LiveProgress, HTMLElement>
    {
        private readonly HTMLElement       _tooltipContent;
        private          bool              _hasTooltip = true;
        private          bool              _tooltipAttached;
        private          bool              _cleanupRegistered;
        private          IDisposable       _subscription;
        private          int               _streamToken;
        private          MutationObserver  _textObserver;

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public LiveProgress(string text = null)
        {
            InnerElement    = Div(Att("tss-liveprogress"));
            _tooltipContent = Div(Att("tss-liveprogress-tooltip"));

            InnerElement.addEventListener("mouseenter", _ => AttachTooltipIfNeeded());

            SetText(text);
        }

        /// <summary>
        /// Gets the text currently shown by the component. Read from the element rather than
        /// remembered, so it stays true under a host that patches the line's text itself.
        /// </summary>
        public string Text    => InnerElement.textContent ?? string.Empty;

        /// <summary>
        /// Returns a value indicating whether the component currently shows any progress.
        /// </summary>
        public bool   IsEmpty => Text.Length == 0;

        /// <summary>
        /// Writes the given progress into the line already on screen. An empty text hides the line
        /// without removing it, so the next update brings back the same element.
        /// </summary>
        public LiveProgress SetText(string text)
        {
            text = text ?? string.Empty;

            // The hiding class is written even when the text already matches, and so before the
            // early return below: a line built empty is empty from its constructor on, and never
            // took the class. That is invisible on its own - an empty box - but in a diffing host
            // this freshly built element is what carries the state onto the line the reader sees,
            // and a class the diff cannot copy leaves the finished progress on screen.
            InnerElement.UpdateClassIf(text.Length == 0, "tss-liveprogress-empty");

            if (text == Text) return this;

            InnerElement.innerText    = text;
            _tooltipContent.innerText = text;

            return this;
        }

        /// <summary>
        /// Clears the progress, hiding the line until the next update.
        /// </summary>
        public LiveProgress Clear() => SetText(null);

        /// <summary>
        /// Streams the progress from the given observable: every value it publishes is written into
        /// the line. The subscription is released when the component leaves the DOM, and a second
        /// call replaces the source this component follows.
        /// </summary>
        public LiveProgress Stream(IObservable<string> source)
        {
            StopStreaming();

            if (source is null) return this;

            _subscription = source.Subscribe(v => SetText(v), fireImmediately: true);

            RegisterCleanup();

            return this;
        }

        /// <summary>
        /// Streams the progress from the given reactive value (a <c>State</c>, a <c>Computed</c>): every change is
        /// written into the line. The binding stops when the component leaves the page and starts again when it
        /// comes back, and a second call replaces the source this component follows.
        /// </summary>
        public LiveProgress Stream(IReadable<string> source)
        {
            StopStreaming();

            if (source is null) return this;

            var token = _streamToken;
            this.RestartOnMount().Bind(source, (lp, v) => { if (token == _streamToken) lp.SetText(v); });

            RegisterCleanup();

            return this;
        }

        /// <summary>
        /// Stops following the source passed to <see cref="Stream"/>, keeping the text it last wrote.
        /// </summary>
        public LiveProgress StopStreaming()
        {
            _streamToken++;
            _subscription?.Dispose();
            _subscription = null;
            return this;
        }

        /// <summary>
        /// Configures whether hovering the line shows its full text as a tooltip. On by default, as the
        /// line is ellipsized to the width it is given.
        /// </summary>
        public LiveProgress WithTooltip(bool value = true)
        {
            _hasTooltip = value;

            if (!value && _tooltipAttached) DestroyTooltip();

            return this;
        }

        /// <summary>
        /// Shows no tooltip on hover. The same as <c>WithTooltip(false)</c>.
        /// </summary>
        public LiveProgress NoTooltip() => WithTooltip(false);

        // Attached on the first hover rather than up front: an off-screen progress line in a long
        // transcript never pays for a tippy instance. Once attached it stays, and text updates reach
        // it through the content element it was given - including while the tooltip is open.
        private void AttachTooltipIfNeeded()
        {
            if (!_hasTooltip || _tooltipAttached || IsEmpty) return;

            _tooltipAttached = true;

            document.body.appendChild(_tooltipContent);

            // The tooltip reads the line's own text from here on. In a diffing host the text on
            // screen is patched into this element by someone else entirely, and following the
            // element is the only way the tooltip can stay honest about what the reader is seeing.
            SyncTooltipFromElement();

            _textObserver = new MutationObserver((_, __) => SyncTooltipFromElement());
            _textObserver.observe(InnerElement, new MutationObserverInit { childList = true, characterData = true, subtree = true });

            if (!int.TryParse(Layers.AboveCurrent(), out var zIndex)) zIndex = 9999;

            Transpose.Script.Write("tippy({0}, { content: {1}, placement: 'top', delay: [{2},{3}], appendTo: {4}, maxWidth: {5}, arrow: {6}, zIndex: {7} });",
                                   InnerElement, _tooltipContent, 250, 0, document.body, 420, false, zIndex);

            // tippy binds its own hover handlers, and the mouseenter that got us here has already been
            // dispatched - without this the first hover would attach a tooltip nobody sees.
            Transpose.Script.Write("{0}._tippy.show();", InnerElement);

            RegisterCleanup();
        }

        private void SyncTooltipFromElement() => _tooltipContent.innerText = Text;

        private void DestroyTooltip()
        {
            if (InnerElement.HasOwnProperty("_tippy"))
            {
                Transpose.Script.Write("{0}._tippy.destroy();", InnerElement);
            }

            _textObserver?.disconnect();
            _textObserver   = null;
            _tooltipAttached = false;
        }

        private void RegisterCleanup()
        {
            if (_cleanupRegistered) return;

            _cleanupRegistered = true;

            this.WhenRemoved(() =>
            {
                DestroyTooltip();
                //An observable's subscription ends here, as it always did; a reactive value's binding pauses on its own.
                _subscription?.Dispose();
                _subscription = null;
            });
        }

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public override HTMLElement Render() => InnerElement;
    }
}
