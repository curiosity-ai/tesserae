using System;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// This generic version of Layer should only be used to create derived classes from (such as the ContextMenu, for example). If you require no additional functionality on top of a standard layer then use the non-generic Layer class. The reason for the two classes
    /// is to avoid confusion as this can NOT be derived from and the generic version MUST be derived from. The generic version exists to maintain the type of component in chained calls made on the ComponentBase class that they both are derived from (when the OnClick
    /// method is called on a ContextMenu then you expect a ContextMenu to be returned and not simply a Layer instance).
    /// </summary>
    [Transpose.Name("tss.LayerT")]
    public abstract class Layer<T> : ComponentBase<T, HTMLDivElement>, IRoutableLayer where T : Layer<T>
    {
        protected IComponent     _content;
        protected HTMLDivElement _contentHtml;
        protected HTMLElement    _renderedContent;
        private   LayerHost      _host;
        private   bool           _isVisible;
        private   bool           _isTransparent;

        /// <summary>
        /// Initializes a new instance of the <see cref="Layer{T}"/> class.
        /// </summary>
        protected Layer() => InnerElement = Div(Att("tss-layer-base"));

        private Action<MouseEvent> _onLayerClick;

        /// <summary>
        /// Gets or sets the host that will contain this layer. If null, the layer will be hosted in the document body.
        /// </summary>
        public LayerHost Host
        {
            get => _host;
            set
            {
                bool wasVisible = IsVisible;
                if (wasVisible) Hide();
                _host = value;
                if (wasVisible) Show();
            }
        }

        /// <summary>
        /// Gets or sets the content to be displayed in the layer.
        /// </summary>
        public virtual IComponent Content
        {
            get => _content;
            set
            {
                _content = value;

                if (IsVisible)
                {
                    Hide();
                    Show();
                }
            }
        }

        /// <summary>
        /// Gets a value indicating whether this layer is currently the topmost layer.
        /// </summary>
        public bool IsTopmost => int.Parse(_renderedContent.style.zIndex) == Layers.CurrentZIndex();

        /// <summary>
        /// Gets or sets a value indicating whether the layer is visible.
        /// </summary>
        public bool IsVisible
        {
            get => _isVisible;
            set
            {
                if (value) Show();
                else Hide();
            }
        }

        /// <summary>
        /// Gets or sets a value indicating whether the layer background should be transparent.
        /// </summary>
        public bool IsTransparent
        {
            get => _isTransparent;
            set
            {
                _isTransparent = value;

                if (IsVisible)
                {
                    Hide();
                    Show();
                }
            }
        }

        /// <summary>
        /// Gets or sets a value indicating whether the layer should animate when it is shown.
        /// </summary>
        public bool AnimateOnShow { get; set; } = true;

        /// <summary>
        /// Whether the page behind this layer must not scroll while it is shown. <c>false</c> by default,
        /// because most layers are not blocking: a dropdown, a context menu, a toast or a picker's
        /// suggestions must leave the page scrollable. A blocking overlay - <see cref="Modal"/>,
        /// <see cref="Panel"/> - overrides it, conditionally where it can be made non-blocking while open.
        ///
        /// The lock itself is <see cref="Layers"/>' to own: it remembers what the application had on the
        /// body and puts that back once the last locking layer has gone, so an app shell that declares "the
        /// body never scrolls" keeps it instead of having it cleared.
        /// </summary>
        protected virtual bool LocksPageScroll => false;

        /// <summary>
        /// Re-applies <see cref="LocksPageScroll"/> for a layer that is already shown - for a property that
        /// changes whether it blocks while it is open. A no-op while hidden.
        /// </summary>
        protected void UpdatePageScrollLock()
        {
            if (!_isVisible || _renderedContent is null) return;

            if (LocksPageScroll)
            {
                Layers.LockPageScroll(_renderedContent);
            }
            else
            {
                Layers.ReleasePageScroll(_renderedContent);
            }
        }

        private string _routeKey;
        private string _routeValue;

        /// <summary>
        /// Names this layer in the URL, so it behaves like a page: showing it adds
        /// <paramref name="key"/> to the hash's query segment, the browser's Back button closes it and leaves
        /// the page under it alone, Forward or a refresh opens it again, and a link carrying the parameter opens
        /// the page with it. It also closes when the user navigates to another page.
        /// </summary>
        /// <remarks>
        /// For a layer the page builds once. One that shows a different thing each time (a preview, a record) is
        /// registered with <see cref="Router.RegisterLayer(string, Func{string, IRoutableLayer})"/> instead,
        /// which is given the value to build it for. A name is one per application: registering it again replaces
        /// the layer it opens.
        /// </remarks>
        public T RouteAs(string key)
        {
            Router.RegisterLayer(key, _ => this);
            ((IRoutableLayer)this).AssignRoute(key, "");
            return (T)this;
        }

        /// <summary>
        /// Whether the layer is on screen, for one that can be shown some other way than by the base class.
        /// </summary>
        protected virtual bool IsOnScreen => _isVisible;

        /// <summary>
        /// Tells the router the layer is on screen. The base class does; a layer that shows itself some other way calls it.
        /// </summary>
        protected void NotifyShown()
        {
            if (_routeKey is null) return;

            LayerRoutes.Shown(this, _routeKey, _routeValue);
        }

        /// <summary>
        /// Tells the router the layer has gone - see <see cref="NotifyShown"/>.
        /// </summary>
        protected void NotifyHidden() => LayerRoutes.Hidden(this);

        /// <summary>Whether this layer is in the URL while it is shown - see <see cref="RouteAs"/>.</summary>
        protected bool IsRouted => _routeKey is object;

        bool IRoutableLayer.IsShown => IsOnScreen;

        void IRoutableLayer.AssignRoute(string key, string value)
        {
            _routeKey   = key;
            _routeValue = value;
        }

        void IRoutableLayer.OpenFromRoute()
        {
            if (!IsOnScreen) Show();
        }

        void IRoutableLayer.CloseFromRoute() => Hide();


        /// <summary>Whether <see cref="KeepOnNavigation"/> was asked for.</summary>
        protected bool KeepsOnNavigation { get; private set; }

        /// <summary>
        /// Keeps this layer open when the user goes Back or to another page, in an application that turned on
        /// <see cref="Layers.CloseOnNavigation"/>.
        /// </summary>
        public T KeepOnNavigation(bool value = true)
        {
            KeepsOnNavigation = value;
            return (T)this;
        }

        /// <summary>
        /// Whether the user could close this layer: one they cannot dismiss is not closed by going Back either.
        /// </summary>
        protected virtual bool IsDismissible => true;

        // A layer in the URL goes when the URL stops naming it
        internal bool StaysOnNavigation => IsRouted || KeepsOnNavigation;

        // Whether it may is asked at the time: a dialog is made dismissible after it was shown as easily as before.
        private bool CloseForNavigation(bool close)
        {
            if (StaysOnNavigation || !IsDismissible) return false;

            if (close) Hide();
            return true;
        }

        private HTMLElement _focusBeforeShow;

        /// <summary>
        /// Remembers the element that has the focus as the layer opens, so <see cref="RestoreFocus"/> can hand
        /// it back when the layer closes. Call it before the layer moves the focus into itself; an element
        /// inside <paramref name="layerRoot"/> (a layer shown again while still open) is not remembered.
        /// </summary>
        protected void RememberFocus(HTMLElement layerRoot)
        {
            var active = document.activeElement as HTMLElement;

            if (active is null || active == document.body || (layerRoot is object && layerRoot.contains(active))) return;

            _focusBeforeShow = active;
        }

        /// <summary>
        /// Puts the focus back on the element <see cref="RememberFocus"/> saw, if it is still in the document
        /// and the focus is still inside the closing layer (or nowhere): a layer whose close handler moved the
        /// focus on purpose - another dialog, the next field - keeps that. Call it before the layer leaves the
        /// document, while <paramref name="layerRoot"/> still contains the focus; otherwise the browser has
        /// already dropped it on the body, which is where a keyboard user is lost.
        /// </summary>
        protected void RestoreFocus(HTMLElement layerRoot)
        {
            var target = _focusBeforeShow;
            _focusBeforeShow = null;

            if (target is null || !target.isConnected) return;

            var active = document.activeElement as HTMLElement;

            if (active is null || active == document.body || (layerRoot is object && layerRoot.contains(active)))
            {
                target.focus();
            }
        }

        /// <summary>
        /// Renders the component.
        /// </summary>
        /// <returns>The rendered HTML element.</returns>
        /// <summary>
        /// Names a dialog surface for assistive technology, as it is shown: from its title when it has one, otherwise
        /// from its content when that is short enough to be a name. A name the application gave it stays.
        /// </summary>
        /// <param name="dialog">The element with the dialog role.</param>
        /// <param name="title">The element holding the title.</param>
        /// <param name="content">The element holding the content.</param>
        /// <param name="describe">Whether the content also describes the dialog, read out after its title - for a surface
        /// whose content is a message rather than a form or a page.</param>
        protected static void NameDialog(HTMLElement dialog, HTMLElement title, HTMLElement content, bool describe = false)
        {
            var labelledBy = dialog.getAttribute("aria-labelledby");

            if (dialog.hasAttribute("aria-label") || (!string.IsNullOrEmpty(labelledBy) && !labelledBy.StartsWith(NameIdPrefix))) return;

            dialog.removeAttribute("aria-labelledby");
            if (describe) dialog.removeAttribute("aria-describedby");

            var text = content.textContent.Trim();

            if (!string.IsNullOrWhiteSpace(title.textContent))
            {
                dialog.setAttribute("aria-labelledby", NameId(title));
                if (describe && text.Length > 0) dialog.setAttribute("aria-describedby", NameId(content));
            }
            else if (text.Length > 0 && text.Length <= MaxNameLength)
            {
                dialog.setAttribute("aria-labelledby", NameId(content));
            }
        }

        private const string NameIdPrefix  = "tss-dialog-name-";
        private const int    MaxNameLength = 200;

        private static string NameId(HTMLElement element)
        {
            if (string.IsNullOrEmpty(element.id)) element.id = NameIdPrefix + Guid.NewGuid().ToString("N").Substring(0, 8);
            return element.id;
        }

        /// <summary>
        /// Keeps a press on the dimmed page behind a surface from taking the focus out of it. The browser would drop it
        /// on the body, where Escape no longer reaches the surface and Tab walks the page underneath.
        /// </summary>
        /// <param name="overlay">The element that dims the page.</param>
        protected static void KeepFocusOnPress(HTMLElement overlay) => overlay.addEventListener("mousedown", e => e.preventDefault());

        public override HTMLElement Render() => InnerElement;

        /// <summary>
        /// Shows the layer.
        /// </summary>
        /// <returns>The component itself, for chaining.</returns>
        public virtual T Show()
        {
            if (_content is object || _contentHtml is object)
            {
                if (_host is null)
                {
                    if (_renderedContent is object && _renderedContent.IsMounted())
                    {
                        _renderedContent.style.zIndex = Layers.PushLayer(_renderedContent);
                        window.requestAnimationFrame((_) => _renderedContent?.classList.add("tss-show"));
                    }
                    else
                    {
                        var oldLayer = _renderedContent; //Remove any previous host

                        _renderedContent              = Div(Att("tss-layer tss-fade"), BuildRenderedContent());
                        if (!AnimateOnShow)
                        {
                            _renderedContent.classList.add("tss-fade-instant");
                        }
                        _renderedContent.style.zIndex = Layers.PushLayer(_renderedContent);
                        document.body.appendChild(_renderedContent);
                        window.requestAnimationFrame((_) => _renderedContent?.classList.add("tss-show"));

                        oldLayer?.remove();
                    }
                }
                else
                {
                    _renderedContent = BuildRenderedContent();
                    _host.InnerElement.appendChild(_renderedContent);
                }

                _isVisible = true;

                if (LocksPageScroll) Layers.LockPageScroll(_renderedContent);

                NotifyShown();
                Layers.SetClose(_renderedContent, CloseForNavigation);

                // _contentHtml is only set for a layer built from an element (a toast is one); a layer built from a
                // component (Layer().Content(...)) has none, and is never a toast.
                if (_contentHtml is null || !_contentHtml.classList.contains("tss-toast"))
                {
                    Tippy.HideAll();
                }
            }
            return (T)this;
        }

        /// <summary>
        /// Hides the layer.
        /// </summary>
        /// <param name="onHidden">An optional action to execute when the layer has been hidden.</param>
        public virtual void Hide(Action onHidden = null)
        {
            if (_renderedContent is object)
            {
                // Before the removal, which is deferred by the fade below: releasing here keeps the answer
                // to "is anything still locking?" independent of the animation.
                Layers.ReleasePageScroll(_renderedContent);

                if (_host == null)
                {
                    _renderedContent.classList.remove("tss-show");
                    var tr = _renderedContent;

                    window.setTimeout((_) =>
                    {
                        tr.remove(); //Not removeChild, which throws when the page was cleared in the meantime
                        onHidden?.Invoke();
                    }, 150);
                }
                else
                {
                    _host.InnerElement.removeChild(_renderedContent);
                }
                _renderedContent = null;
                _isVisible       = false;

                NotifyHidden();
            }
        }

        /// <summary>
        /// Sets the action to be executed when the layer background is clicked.
        /// </summary>
        /// <param name="action">The action to execute.</param>
        public void OnBackgroundClick(Action<MouseEvent> action)
        {
            _onLayerClick = action;
        }

        /// <summary>
        /// Builds the HTML element that represents the content of the layer.
        /// </summary>
        /// <returns>The rendered content element.</returns>
        protected virtual HTMLElement BuildRenderedContent()
        {
            if (_contentHtml is object) return _contentHtml;

            var div = Div(Att("tss-layer-content"), _content.Render());

            if (_isTransparent)
            {
                div.classList.add("tss-layer-content-transparent");
            }

            if (_onLayerClick is object)
            {
                div.onclick += (e) =>
                {
                    _onLayerClick(e);
                };
            }
            return div;
        }
    }
}