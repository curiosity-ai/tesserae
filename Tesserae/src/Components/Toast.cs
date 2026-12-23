using Transpose;
using System;
using System.Collections.Generic;
using System.Linq;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// A Toast component for displaying non-blocking notifications to the user.
    /// </summary>
    [Name("tss.Toast")]
    public class Toast : Layer<Toast>
    {
        /// <summary>
        /// Gets or sets the default position for toasts.
        /// </summary>
        public static Position DefaultPosition { get; set; } = Position.TopRight;

        /// <summary>
        /// Gets or sets how many toasts one corner of the page shows at a time: 5 unless set. The ones past that wait and
        /// come up as the others leave, errors first; none is dropped. A toast that stays until it is told to go (<see cref="NoDismiss"/>, or a
        /// <see cref="Duration"/> over a minute) neither waits nor counts, so it never holds the others up. Zero shows all of them.
        /// </summary>
        public static int MaxVisible { get; set; } = 5;

        private Type     _type = Type.Information;
        private Position _pos { get; set; } = DefaultPosition;
        private bool     _banner = false;
        private bool     _showHideButton;
        private bool     _dismissClickDelegated;

        private bool _dismissOnClick = true;
        private bool _overwrite      = false;

        private string   _timeText;
        private DateTime? _timeMoment;

        private Position _simPos
        {
            get
            {
                if (_banner) return Position.TopCenter; //All banners count towards the same "equivalent position"

                switch (_pos)
                {
                    case Position.TopRight:     return Position.TopRight;
                    case Position.TopLeft:      return Position.TopLeft;
                    case Position.BottomRight:  return Position.BottomRight;
                    case Position.BottomLeft:   return Position.BottomLeft;
                    case Position.BottomFull:   return Position.BottomCenter;
                    case Position.BottomCenter: return Position.BottomCenter;
                    case Position.TopFull:      return Position.TopCenter;
                    case Position.TopCenter:    return Position.TopCenter;
                }
                return _pos;
            }
        }

        private                 Banner                            _content;
        private                 Banner                            _hookedContent;
        private                 Action                            _hookedCallerHandler;
        private                 double                            _height    = 0;
        private static readonly Dictionary<Position, List<Toast>> OpenToasts = new Dictionary<Position, List<Toast>>();
        private static readonly Dictionary<Position, List<Toast>> WaitingToasts = new Dictionary<Position, List<Toast>>();

        private const int SLOT_DURATION = 60000; //Past this a toast is there to stay, and holding a place for it would hold up the others for good

        private bool        _isWaiting;
        private string      _plainText; //What it says when that is nothing but text, which is when it can be counted as a repeat
        private Toast       _repeatOf;
        private List<Toast> _repeats;


        private          int            _timeoutDuration = 5000;
        private          double         _timeoutHandle   = 0;
        private readonly HTMLDivElement _toastContainer  = Div(Att("tss-toast-container"));

        /// <summary>
        /// Adds a CSS class to the toast container.
        /// </summary>
        /// <param name="className">The class name.</param>
        /// <returns>The current instance of the type.</returns>
        public Toast Class(string className)
        {
            _toastContainer.classList.add(className);
            return this;
        }

        /// <summary>
        /// Removes a CSS class from the toast container.
        /// </summary>
        /// <param name="className">The class name.</param>
        /// <returns>The current instance of the type.</returns>
        public Toast RemoveClass(string className)
        {
            _toastContainer.classList.remove(className);
            return this;
        }

        /// <summary>
        /// Sets the toast position to top-right.
        /// </summary>
        /// <returns>The current instance of the type.</returns>
        public Toast TopRight()
        {
            _pos = Position.TopRight;
            return this;
        }

        /// <summary>
        /// Sets the toast position to top-center.
        /// </summary>
        /// <returns>The current instance of the type.</returns>
        public Toast TopCenter()
        {
            _pos = Position.TopCenter;
            return this;
        }

        /// <summary>
        /// Sets the toast position to top-left.
        /// </summary>
        /// <returns>The current instance of the type.</returns>
        public Toast TopLeft()
        {
            _pos = Position.TopLeft;
            return this;
        }

        /// <summary>
        /// Sets the toast position to bottom-right.
        /// </summary>
        /// <returns>The current instance of the type.</returns>
        public Toast BottomRight()
        {
            _pos = Position.BottomRight;
            return this;
        }

        /// <summary>
        /// Sets the toast position to bottom-center.
        /// </summary>
        /// <returns>The current instance of the type.</returns>
        public Toast BottomCenter()
        {
            _pos = Position.BottomCenter;
            return this;
        }

        /// <summary>
        /// Sets the toast position to bottom-left.
        /// </summary>
        /// <returns>The current instance of the type.</returns>
        public Toast BottomLeft()
        {
            _pos = Position.BottomLeft;
            return this;
        }

        /// <summary>
        /// Sets the toast position to top-full width.
        /// </summary>
        /// <returns>The current instance of the type.</returns>
        public Toast TopFull()
        {
            _pos = Position.TopFull;
            return this;
        }

        /// <summary>
        /// Sets the toast position to bottom-full width.
        /// </summary>
        /// <returns>The current instance of the type.</returns>
        public Toast BottomFull()
        {
            _pos = Position.BottomFull;
            return this;
        }

        /// <summary>
        /// Displays the toast as a banner at the top or bottom of the page.
        /// </summary>
        /// <param name="showHideButton">Whether to show a button to hide the banner.</param>
        /// <returns>The current instance of the type.</returns>
        public Toast Banner(bool showHideButton = true)
        {
            _banner         = true;
            _showHideButton = showHideButton;

            if (_pos != Position.TopFull && _pos != Position.BottomFull)
            {
                _pos = Position.TopFull;
            }

            return this;
        }

        /// <summary>
        /// Shows a short piece of text - "just now", "09:41" - at the top right of the toast, level with the
        /// title. It is put on the banner the toast shows, however that banner was made, and again each time
        /// the toast is re-fired. A toast shows no time unless asked.
        /// </summary>
        /// <param name="text">What to show. Null or empty takes the time away again.</param>
        /// <returns>The current instance of the type.</returns>
        public Toast Time(string text)
        {
            _timeText   = text;
            _timeMoment = null;
            return this;
        }

        /// <summary>
        /// Shows the given moment at the top right of the toast, as a <c>&lt;time&gt;</c> element.
        /// </summary>
        /// <param name="moment">The moment the notice is about.</param>
        /// <param name="text">What the reader sees; <c>HH:mm</c> of the moment when omitted.</param>
        /// <returns>The current instance of the type.</returns>
        public Toast Time(DateTime moment, string text = null)
        {
            _timeText   = text;
            _timeMoment = moment;
            return this;
        }

        /// <summary>
        /// Sets the duration for which the toast is visible.
        /// </summary>
        /// <param name="timeSpan">The duration.</param>
        /// <returns>The current instance of the type.</returns>
        public Toast Duration(TimeSpan timeSpan)
        {
            _timeoutDuration = (int)timeSpan.TotalMilliseconds;
            ResetTimeout();
            return this;
        }

        /// <summary>
        /// Displays a success toast.
        /// </summary>
        /// <param name="title">The title of the toast.</param>
        /// <param name="message">The message content of the toast.</param>
        /// <returns>The current instance of the type.</returns>
        public Toast Success(IComponent title, IComponent message) => ShowAs(Type.Success, title, message);

        /// <summary>
        /// Displays an information toast.
        /// </summary>
        /// <param name="title">The title of the toast.</param>
        /// <param name="message">The message content of the toast.</param>
        /// <returns>The current instance of the type.</returns>
        public Toast Information(IComponent title, IComponent message) => ShowAs(Type.Information, title, message);

        /// <summary>
        /// Displays a warning toast.
        /// </summary>
        /// <param name="title">The title of the toast.</param>
        /// <param name="message">The message content of the toast.</param>
        /// <returns>The current instance of the type.</returns>
        public Toast Warning(IComponent title, IComponent message) => ShowAs(Type.Warning, title, message);

        /// <summary>
        /// Displays an error toast.
        /// </summary>
        /// <param name="title">The title of the toast.</param>
        /// <param name="message">The message content of the toast.</param>
        /// <returns>The current instance of the type.</returns>
        public Toast Error(IComponent title, IComponent message) => ShowAs(Type.Error, title, message);

        /// <summary>
        /// Displays a success toast with only a message.
        /// </summary>
        /// <param name="message">The message content of the toast.</param>
        /// <returns>The current instance of the type.</returns>
        public Toast Success(IComponent     message) => Success(null, message);

        /// <summary>
        /// Displays an information toast with only a message.
        /// </summary>
        /// <param name="message">The message content of the toast.</param>
        /// <returns>The current instance of the type.</returns>
        public Toast Information(IComponent message) => Information(null, message);

        /// <summary>
        /// Displays a warning toast with only a message.
        /// </summary>
        /// <param name="message">The message content of the toast.</param>
        /// <returns>The current instance of the type.</returns>
        public Toast Warning(IComponent     message) => Warning(null, message);

        /// <summary>
        /// Displays an error toast with only a message.
        /// </summary>
        /// <param name="message">The message content of the toast.</param>
        /// <returns>The current instance of the type.</returns>
        public Toast Error(IComponent       message) => Error(null, message);

        /// <summary>
        /// Displays a success toast with string content.
        /// </summary>
        /// <param name="title">The title of the toast.</param>
        /// <param name="message">The message content of the toast.</param>
        /// <returns>The current instance of the type.</returns>
        public Toast Success(string title, string message) => ShowAs(Type.Success, title, message);

        /// <summary>
        /// Displays an information toast with string content.
        /// </summary>
        /// <param name="title">The title of the toast.</param>
        /// <param name="message">The message content of the toast.</param>
        /// <returns>The current instance of the type.</returns>
        public Toast Information(string title, string message) => ShowAs(Type.Information, title, message);

        /// <summary>
        /// Displays a warning toast with string content.
        /// </summary>
        /// <param name="title">The title of the toast.</param>
        /// <param name="message">The message content of the toast.</param>
        /// <returns>The current instance of the type.</returns>
        public Toast Warning(string title, string message) => ShowAs(Type.Warning, title, message);

        /// <summary>
        /// Displays an error toast with string content.
        /// </summary>
        /// <param name="title">The title of the toast.</param>
        /// <param name="message">The message content of the toast.</param>
        /// <returns>The current instance of the type.</returns>
        public Toast Error(string title, string message) => ShowAs(Type.Error, title, message);

        /// <summary>
        /// Displays a success toast with string message.
        /// </summary>
        /// <param name="message">The message content of the toast.</param>
        /// <returns>The current instance of the type.</returns>
        public Toast Success(string     message) => Success(null, message);

        /// <summary>
        /// Displays an information toast with string message.
        /// </summary>
        /// <param name="message">The message content of the toast.</param>
        /// <returns>The current instance of the type.</returns>
        public Toast Information(string message) => Information(null, message);

        /// <summary>
        /// Displays a warning toast with string message.
        /// </summary>
        /// <param name="message">The message content of the toast.</param>
        /// <returns>The current instance of the type.</returns>
        public Toast Warning(string     message) => Warning(null, message);

        /// <summary>
        /// Displays an error toast with string message.
        /// </summary>
        /// <param name="message">The message content of the toast.</param>
        /// <returns>The current instance of the type.</returns>
        public Toast Error(string       message) => Error(null, message);

        /// <summary>
        /// Floats the given <see cref="Tesserae.Banner"/> over the page as a toast: the same strip that
        /// renders inline, positioned and timed out by the toast instead. Everything the banner carries -
        /// its tone, its icon tile, its badge, its action - comes along.
        /// <para>
        /// The banner's dismiss button is hooked to this toast's own hiding, chained after whatever handler
        /// the caller already set. A toast asked not to dismiss (<see cref="NoDismiss"/>), or a banner shown
        /// as an edge-to-edge banner with its hide button turned off, gets no dismiss button at all.
        /// </para>
        /// </summary>
        /// <param name="banner">The banner to show.</param>
        /// <returns>The current instance of the type.</returns>
        public Toast Show(Banner banner)
        {
            if (banner is null) return this;

            _type      = TypeFor(banner.CurrentStyle);
            _plainText = null;
            _content   = banner;

            Fire();

            return this;
        }

        /// <summary>
        /// Gets the <see cref="Tesserae.Banner"/> this toast is showing, so a caller that used one of the
        /// string helpers can still reach the strip it built - to add an action to it, say.
        /// </summary>
        public Banner Content
        {
            get
            {
                // The caller is about to make this one its own (an Undo of its own, say), so it cannot stand for another
                _plainText = null;

                if (_repeatOf is object)
                {
                    StopRepeating();
                    Present();
                }
                else
                {
                    ReleaseRepeats();
                }

                return _content;
            }
        }

        private Toast ShowAs(Type type, string title, string message)
        {
            _type      = type;
            _plainText = $"{title}\n{message}";
            _content   = BuildBanner(type).SetTitle(title).SetText(message);

            Fire();

            return this;
        }

        private Toast ShowAs(Type type, IComponent title, IComponent message)
        {
            _type      = type;
            _plainText = null;
            _content   = BuildBanner(type).SetTitle(title).SetText(message);

            Fire();

            return this;
        }

        private static Banner BuildBanner(Type type) => new Banner().Style(StyleFor(type));

        private static BannerStyle StyleFor(Type type)
        {
            switch (type)
            {
                case Type.Success: return BannerStyle.Success;
                case Type.Warning: return BannerStyle.Warning;
                case Type.Error:   return BannerStyle.Danger;
                default:           return BannerStyle.Primary;
            }
        }

        private static Type TypeFor(BannerStyle style)
        {
            switch (style)
            {
                case BannerStyle.Success: return Type.Success;
                case BannerStyle.Warning: return Type.Warning;
                case BannerStyle.Danger:  return Type.Error;
                default:                  return Type.Information;
            }
        }

        /// <summary>
        /// Sets the width of the toast.
        /// </summary>
        /// <param name="width">The width.</param>
        /// <returns>The current instance of the type.</returns>
        public Toast Width(UnitSize width)
        {
            _toastContainer.style.width = width.ToString();
            return this;
        }

        /// <summary>
        /// Sets the height of the toast.
        /// </summary>
        /// <param name="height">The height.</param>
        /// <returns>The current instance of the type.</returns>
        public Toast Height(UnitSize height)
        {
            _toastContainer.style.height = height.ToString();
            return this;
        }

        /// <summary>
        /// Prevents the toast from being dismissed when clicked.
        /// </summary>
        /// <param name="value">Whether to prevent dismissal on click.</param>
        /// <returns>The current instance of the type.</returns>
        public Toast NoDismiss(bool value = true)
        {
            _dismissOnClick = !value;
            return this;
        }

        /// <summary>
        /// Prevents the toast from being overwritten by a new toast with the same content.
        /// </summary>
        /// <param name="value">Whether to prevent overwriting.</param>
        /// <returns>The current instance of the type.</returns>
        public Toast Overwrite(bool value = true)
        {
            _overwrite = value;
            return this;
        }

        private void UpdateContainer()
        {
            _contentHtml.className = "tss-toast tss-toast-" + _type + " tss-toast-" + _pos;

            ReleaseRepeats(); //It says something else now, and they still say what they said

            RenderContent();

            HoldWhileInUse();

            DelegateDismissClick();

            foreach (var kv in OpenToasts)
            {
                kv.Value.Remove(this);
            }

            var list = ToastsAt(OpenToasts, _simPos);

            if (!list.Contains(this))
            {
                list.Add(this);
            }

            RefreshPositioning();
            ResetTimeout();
            ShowWaiting(); //It may have moved to another corner, or be there to stay now
        }

        // Delegated, so a button inside the toast that stops its click still keeps the toast open: a direct
        // listener here would run before the button's delegated handler.
        private void DelegateDismissClick()
        {
            if (_dismissClickDelegated) return;
            _dismissClickDelegated = true;
            DelegatedEvents.On(_toastContainer, "click", _ =>
            {
                if (!_dismissOnClick) return;
                ClearTimeout();
                RemoveAndHide();
            });
        }

        private void Fire()
        {
            if (_contentHtml is object && _contentHtml.IsMounted())
            {
                UpdateContainer();
            }
            else
            {
                StopRepeating();
                ReleaseRepeats();

                _contentHtml = Div(Att("tss-toast tss-toast-" + _type + " tss-toast-" + _pos), _toastContainer);

                RenderContent();

                HoldWhileInUse();

                DelegateDismissClick();

                var textContent = _toastContainer.textContent;

                foreach (var otherToast in ToastsAt(OpenToasts, _simPos).Concat(ToastsAt(WaitingToasts, _simPos)).ToArray())
                {
                    if (otherToast == this) continue;

                    if (otherToast._toastContainer.textContent == textContent)
                    {
                        if (_overwrite)
                        {
                            otherToast.RemoveAndHide();
                        }
                        else if (_banner && otherToast._banner)
                        {
                            otherToast.RemoveAndHide();
                        }
                    }
                }

                if (!RepeatsAnother()) Present();
            }
        }

        // Puts it on the page, or in the queue when its corner is full
        private void Present()
        {
            var open    = ToastsAt(OpenToasts, _simPos);
            var waiting = ToastsAt(WaitingToasts, _simPos);

            if (TakesASlot && MaxVisible > 0 && open.Count(t => t.TakesASlot) >= MaxVisible)
            {
                // Fired again while it waits, it keeps its place
                if (!waiting.Contains(this)) waiting.Add(this);

                _isWaiting = true;
                ClearTimeout(); //Its time starts when it is seen
                return;
            }

            StopWaiting();
            open.Add(this);

            RefreshPositioning();

            if (_banner)
            {
                ShowAsBanner();
            }
            else
            {
                Show();
            }

            ResetTimeout();
        }

        private bool TakesASlot => !_banner && _dismissOnClick && _timeoutDuration <= SLOT_DURATION;

        private static List<Toast> ToastsAt(Dictionary<Position, List<Toast>> toasts, Position position)
        {
            if (!toasts.TryGetValue(position, out var list))
            {
                list             = new List<Toast>();
                toasts[position] = list;
            }

            return list;
        }

        private void StopWaiting()
        {
            _isWaiting = false;

            foreach (var kv in WaitingToasts)
            {
                kv.Value.Remove(this);
            }
        }

        // Fills the places that came free
        private static void ShowWaiting()
        {
            foreach (var position in WaitingToasts.Keys.ToArray())
            {
                var waiting = WaitingToasts[position];

                while (waiting.Count > 0)
                {
                    var next = waiting.FirstOrDefault(t => t._type == Type.Error) ?? waiting[0];

                    next.Present();

                    if (next._isWaiting) break; //Still full
                }
            }
        }

        // The same words as a toast that is still up, or still waiting: that one counts it, rather than the page saying it
        // twice. Only for a toast that is nothing but its text, so no action, icon or progress of either is lost.
        private bool RepeatsAnother()
        {
            if (!CanBeCounted) return false;

            var original = ToastsAt(OpenToasts, _simPos).Concat(ToastsAt(WaitingToasts, _simPos))
               .FirstOrDefault(t => t != this && t.CanBeCounted && t._type == _type && t._plainText == _plainText && t._toastContainer.className == _toastContainer.className);

            if (original is null) return false;

            StopWaiting();
            ClearTimeout();

            _repeatOf         = original;
            original._repeats = original._repeats ?? new List<Toast>();
            original._repeats.Add(this);
            original._timeoutDuration = Math.Max(original._timeoutDuration, _timeoutDuration);

            original.ShowRepeats();

            // It has just been said again, so it starts its time again, unless somebody is holding it
            if (!original._toastContainer.matches(":hover") && !original._toastContainer.contains(document.activeElement)) original.ResetTimeout();

            return true;
        }

        private bool CanBeCounted => TakesASlot && !_overwrite && _plainText is object && _timeText is null && !_timeMoment.HasValue;

        private void ShowRepeats()
        {
            _content.SetRepeats(_repeats is null ? 1 : _repeats.Count + 1);
            RefreshPositioning();
        }

        private void StopRepeating()
        {
            var original = _repeatOf;

            if (original is null) return;

            _repeatOf = null;
            original._repeats.Remove(this);
            original.ShowRepeats();
        }

        // The toast that stood for them is gone or says something else: the first of them stands for the rest
        private void ReleaseRepeats()
        {
            var repeats = _repeats;
            _repeats = null;

            if (repeats is null || repeats.Count == 0) return;

            _content?.SetRepeats(1);

            var first = repeats[0];
            repeats.RemoveAt(0);

            foreach (var repeat in repeats) repeat._repeatOf = first;

            first._repeatOf = null;
            first._repeats  = repeats;
            first.ShowRepeats();
            first.Present();
        }

        /// <summary>
        /// Puts the banner - the one the caller passed, or the one a string helper built - into the toast's
        /// container, and hooks its dismiss button to this toast's own hiding.
        /// </summary>
        private void RenderContent()
        {
            Script.Write("{0}.replaceChildren()", _toastContainer); // clear all children

            if (_content is null) return;

            if (_timeMoment.HasValue)                 _content.SetTime(_timeMoment.Value, _timeText);
            else if (!string.IsNullOrEmpty(_timeText)) _content.SetTime(_timeText);

            HookDismiss();

            _toastContainer.appendChild(_content.Render());

            Announce();
        }

        private string _announced;
        private bool   _holdsOnFocus;

        // Floated at the end of the page, a toast is never come across by reading on: what it says is announced, once per
        // text, since a toast that is fired again to change its look has nothing new to say.
        private void Announce()
        {
            var rendered = _content.Render();
            var texts    = new[] { ".tss-banner-title", ".tss-banner-badge", ".tss-banner-text" }
               .Select(part => rendered.querySelector(part).As<HTMLElement>())
               .Where(part => part is object && !string.IsNullOrWhiteSpace(part.textContent))
               .Select(part => part.textContent.Trim());

            var message = string.Join(". ", texts);

            if (message == _announced) return;
            _announced = message;

            Announcer.Announce(message, assertive: _type == Type.Error || _type == Type.Warning);
        }

        // Nothing is dismissed from under whoever is reading it: the clock stops while the pointer or the focus is on it
        private void HoldWhileInUse()
        {
            _toastContainer.onmouseenter = (e) => ClearTimeout();

            _toastContainer.onmouseleave = (e) =>
            {
                if (!_toastContainer.contains(document.activeElement)) ResetTimeout();
            };

            if (_holdsOnFocus) return;
            _holdsOnFocus = true;

            _toastContainer.addEventListener("focusin",  _ => ClearTimeout());
            _toastContainer.addEventListener("focusout", _ => { if (_contentHtml.IsMounted()) ResetTimeout(); });
        }

        /// <summary>
        /// A toast is dismissed by the toast, not by the strip inside it, so the banner's dismiss button
        /// hides the whole layer - after whatever the caller's own handler does. Whether there is a button
        /// at all follows the toast's settings: an edge-to-edge banner asked to show one, or an ordinary
        /// toast that can be dismissed at all.
        /// </summary>
        private void HookDismiss()
        {
            // The caller's own handler is read once per banner: re-firing a toast (a SavingToast stepping
            // from "saving" to "saved") runs this again, and wrapping the wrapper would hide twice.
            if (!ReferenceEquals(_hookedContent, _content))
            {
                _hookedContent       = _content;
                _hookedCallerHandler = _content.DismissHandler;
            }

            var wanted = _banner ? _showHideButton : _dismissOnClick;

            if (!wanted && _hookedCallerHandler is null)
            {
                _content.OnDismiss(null, hide: false);
                return;
            }

            var callerHandler = _hookedCallerHandler;

            _content.OnDismiss(() =>
            {
                callerHandler?.Invoke();
                ClearTimeout();
                RemoveAndHide();
            }, hide: false);
        }

        private void ShowAsBanner()
        {
            _renderedContent = BuildRenderedContent();
            var captured = _renderedContent;

            _renderedContent.classList.add("tss-toast-fullwidth");

            if (_pos == Position.BottomFull)
            {
                _renderedContent.classList.add("tss-toast-fullwidth-bottom");
            }

            // A banner goes to the body on its own rather than through Layer.Show, so it takes its own place
            // in the z-index stack - pinned above the layers, because it reserves its strip by shrinking the
            // body and a modal opened later would otherwise cover it.
            _renderedContent.style.zIndex = Layers.PushAlwaysOnTop(_renderedContent);

            document.body.appendChild(_renderedContent);
            var rect = _renderedContent.querySelector(".tss-toast-container").As<HTMLElement>().getBoundingClientRect().As<DOMRect>();
            var h    = rect.height + "px";
            document.body.style.setProperty("height", $"calc(100vh - {h})", "important");

            if (_pos == Position.BottomFull)
            {
                document.body.style.setProperty("margin-top", "0", "important");
            }
            else
            {
                document.body.style.setProperty("margin-top", h, "important");
            }
            document.body["tssBannerActive"] = captured;

            DomObserver.WhenRemoved(_renderedContent, () =>
            {
                if (document.body["tssBannerActive"] == captured)
                {
                    document.body.style.height       = "";
                    document.body.style.marginTop    = "";
                    document.body["tssBannerActive"] = null;
                }
            });
        }

        private static double _positioningTimeout;

        private static void RefreshPositioning()
        {
            window.clearTimeout(_positioningTimeout);
            _positioningTimeout = window.setTimeout(_ =>
            {
                foreach (var kv in OpenToasts)
                {
                    double sum = BannerHeight(top: kv.Key != Position.BottomRight && kv.Key != Position.BottomCenter && kv.Key != Position.BottomLeft && kv.Key != Position.BottomFull);

                    foreach (var t in kv.Value)
                    {
                        t.Measure();

                        if (t._banner) continue;

                        switch (kv.Key)
                        {
                            case Position.TopRight:
                            case Position.TopCenter:
                            case Position.TopLeft:
                            case Position.TopFull:
                                t._toastContainer.style.marginTop = $"{sum + 16}px";
                                t._toastContainer.style.marginBottom = null;
                                break;
                            case Position.BottomRight:
                            case Position.BottomCenter:
                            case Position.BottomLeft:
                            case Position.BottomFull:
                                t._toastContainer.style.marginTop = null;
                                t._toastContainer.style.marginBottom = $"{sum + 16}px";
                                break;
                        }

                        sum += t._height + 16;
                    }
                }
            },15);
        }

        // A full-width banner has taken a strip off that edge of the page, and the toasts start below it
        private static double BannerHeight(bool top)
        {
            double height = 0;

            foreach (var kv in OpenToasts)
            {
                foreach (var toast in kv.Value)
                {
                    if (!toast._banner || (toast._pos == Position.BottomFull) == top) continue;

                    toast.Measure();
                    height = Math.Max(height, toast._height);
                }
            }

            return height;
        }

        private void Measure()
        {
            // Every time: a toast fired again with a longer message is taller than it was
            var rect = (DOMRect)_toastContainer.getBoundingClientRect();
            _height = rect.height;
        }

        private void ClearTimeout()
        {
            if (_timeoutHandle != 0)
            {
                window.clearTimeout(_timeoutHandle);
                _timeoutHandle = 0;
            }
        }

        private void ResetTimeout()
        {
            ClearTimeout();

            if (_isWaiting || _repeatOf is object) return; //Not on the page

            _timeoutHandle = window.setTimeout((_) => RemoveAndHide(), _timeoutDuration);
        }

        /// <summary>
        /// Hides the toast.
        /// </summary>
        /// <param name="onHidden">An optional action to perform when the toast is hidden.</param>
        public override void Hide(Action onHidden = null)
        {
            ClearTimeout();

            if (_isWaiting || _repeatOf is object)
            {
                StopWaiting();
                StopRepeating();
                ReleaseRepeats();
                onHidden?.Invoke();
                return;
            }

            // Whoever fired this one takes it back, and that says nothing about the ones it was standing for
            var repeats = _repeats;
            _repeats = null;

            RemoveAndHide(onHidden);

            _repeats = repeats;
            ReleaseRepeats();
        }

        /// <summary>
        /// Removes the toast.
        /// </summary>
        public void Remove()
        {
            Hide();
        }

        private void RemoveAndHide(Action onHidden = null)
        {
            // Dismissed or timed out: seen, and so were the ones it was standing for
            if (_repeats is object)
            {
                foreach (var repeat in _repeats) repeat._repeatOf = null;
                _repeats = null;
            }

            StopWaiting();
            StopRepeating();

            // Every list rather than the one its position names now: it can be hidden before it was ever shown, or moved since
            foreach (var kv in OpenToasts)
            {
                kv.Value.Remove(this);
            }

            switch (_simPos)
            {
                case Position.TopRight:
                case Position.TopCenter:
                case Position.TopLeft:
                case Position.TopFull:
                    _toastContainer.style.marginTop = "0px";
                    break;
                case Position.BottomRight:
                case Position.BottomCenter:
                case Position.BottomLeft:
                case Position.BottomFull:
                    _toastContainer.style.marginBottom = "0px";
                    break;
            }
            base.Hide(onHidden);
            RefreshPositioning();
            ShowWaiting();
        }

        /// <summary>
        /// The type of toast.
        /// </summary>
        [Enum(Emit.StringName)] //Don't change the emit type
        [Name("tss.Toast.Type")]
        public enum Type
        {
            /// <summary>A success toast.</summary>
            [Name("success")]     Success,
            /// <summary>An information toast.</summary>
            [Name("information")] Information,
            /// <summary>A warning toast.</summary>
            [Name("warning")]     Warning,
            /// <summary>An error toast.</summary>
            [Name("error")]       Error
        }

        /// <summary>
        /// The position of the toast on the screen.
        /// </summary>
        [Enum(Emit.StringName)] //Don't change the emit type 
        [Transpose.Name("tss.Toast.Position")]
        public enum Position
        {
            /// <summary>Top-right position.</summary>
            [Name("topright")]     TopRight,
            /// <summary>Top-center position.</summary>
            [Name("topcenter")]    TopCenter,
            /// <summary>Top-left position.</summary>
            [Name("topleft")]      TopLeft,
            /// <summary>Bottom-right position.</summary>
            [Name("bottomright")]  BottomRight,
            /// <summary>Bottom-center position.</summary>
            [Name("bottomcenter")] BottomCenter,
            /// <summary>Bottom-left position.</summary>
            [Name("bottomleft")]   BottomLeft,
            /// <summary>Top-full width position.</summary>
            [Name("topfull")]      TopFull,
            /// <summary>Bottom-full width position.</summary>
            [Name("bottomfull")]   BottomFull
        }
    }
}