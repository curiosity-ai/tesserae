using System;
using Transpose.Signals;
using static Tesserae.UI;
using static Transpose.Core.dom;
using Sig = Transpose.Signals.Signals;

namespace Tesserae.Signals
{
    /// <summary>
    /// The element behind <see cref="UI.Loading(Func{IComponent}, Func{IComponent})"/> and
    /// <see cref="UI.Errored(Func{IComponent}, Func{Exception, Action, IComponent})"/>: content built inside
    /// a <see cref="Scope"/>, and a second layer (a placeholder, an error) drawn over the same grid cell, so the
    /// boundary keeps the size of the larger of the two and nothing around it moves when one replaces the
    /// other. The hidden layer stays on the page (<c>visibility: hidden</c>, <c>inert</c>), so its bindings
    /// keep running and it shows current values the moment it is revealed.
    /// </summary>
    [Transpose.Name("tss.SigBoundary")]
    public sealed class SignalBoundary : ComponentBase<SignalBoundary, HTMLElement>
    {
        private const string HiddenClass = "tss-signal-hidden";

        internal SignalBoundary(string kind)
        {
            InnerElement = Div(Att("tss-signal-boundary tss-signal-" + kind));
        }

        /// <inheritdoc />
        public override HTMLElement Render() => InnerElement;

        internal static void SetHidden(HTMLElement element, bool hidden)
        {
            if (element is null) return;
            element.UpdateClassIf(hidden, HiddenClass);
            if (hidden)
            {
                element.setAttribute("inert", "");
                element.setAttribute("aria-hidden", "true");
            }
            else
            {
                element.removeAttribute("inert");
                element.removeAttribute("aria-hidden");
            }
        }

        internal static SignalBoundary CreateLoading(Func<IComponent> content, Func<IComponent> fallback)
        {
            if (content is null) throw new ArgumentNullException(nameof(content));

            var boundary = new SignalBoundary("loading");

            boundary.Scoped(b =>
            {
                var scope = new Scope("Loading").TrackPending();
                var contentElement = scope.Run(content)?.Render();

                var placeholder = (fallback?.Invoke() ?? DefaultPlaceholder()).Render();
                placeholder.classList.add("tss-signal-placeholder");
                placeholder.setAttribute("aria-busy", "true");

                if (contentElement != null) b.InnerElement.appendChild(contentElement);
                b.InnerElement.appendChild(placeholder);

                new Watch(() =>
                {
                    var pending = scope.IsPending;
                    SetHidden(contentElement, pending);
                    SetHidden(placeholder, !pending);
                    b.InnerElement.UpdateClassIf(pending, "tss-signal-pending");
                }, "Loading.Pending");
            });

            return boundary;
        }

        internal static SignalBoundary CreateErrored(Func<IComponent> content, Func<Exception, Action, IComponent> error)
        {
            if (content is null) throw new ArgumentNullException(nameof(content));

            var boundary = new SignalBoundary("errored");
            var render   = error ?? DefaultError;

            boundary.Scoped(b =>
            {
                // The component's own scope: what the boundary builds (again, on every retry) belongs here,
                // so it stops with the boundary even when the retry is clicked outside any owner.
                var host  = (Scope)Sig.CurrentOwner;
                var fault = new State<Exception>(null, name: "Errored.Error");

                Scope       contentScope   = null;
                HTMLElement contentElement = null;
                Scope       errorScope     = null;
                HTMLElement errorElement   = null;

                void Build()
                {
                    if (host.IsDisposed) return;

                    contentScope?.Dispose();
                    if (contentElement != null) b.InnerElement.removeChild(contentElement);
                    contentElement = null;
                    fault.Value    = null;

                    contentScope = host.Run(() => new Scope("Errored").OnError(ex => fault.Value = ex));
                    try
                    {
                        contentElement = contentScope.Run(content)?.Render();
                    }
                    catch (Exception ex)
                    {
                        fault.Value = ex;
                    }

                    if (contentElement != null) b.InnerElement.insertBefore(contentElement, b.InnerElement.firstChild);
                }

                void ShowError(Exception ex)
                {
                    errorScope?.Dispose();
                    errorScope = null;
                    if (errorElement != null) b.InnerElement.removeChild(errorElement);
                    errorElement = null;

                    if (ex != null)
                    {
                        errorScope   = host.Run(() => new Scope("Errored.View"));
                        errorElement = errorScope.Run(() => render(ex, Build)).Render();
                        errorElement.classList.add("tss-signal-error");
                        errorElement.setAttribute("role", "alert");
                        b.InnerElement.appendChild(errorElement);
                    }

                    SetHidden(contentElement, ex != null);
                    b.InnerElement.UpdateClassIf(ex != null, "tss-signal-failed");
                }

                Build();
                new Watch(() =>
                {
                    var ex = fault.Value;
                    Sig.Untrack(() => ShowError(ex));
                }, "Errored.Show");
            });

            return boundary;
        }

        private static IComponent DefaultPlaceholder() => Skeleton(SkeletonType.Rect).Class("tss-signal-default-placeholder");

        private static IComponent DefaultError(Exception ex, Action retry)
            => Message("Could not load", ex.Message)
                .Variant(MessageVariant.Error)
                .Action(Button("Retry").SetIcon(UIcons.Refresh).OnClick(retry));
    }
}
