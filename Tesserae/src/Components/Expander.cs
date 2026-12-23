using System;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// A single expand / collapse section, with a clickable header that reveals its body content.
    /// </summary>
    [Transpose.Name("tss.Expander")]
    public sealed class Expander : ComponentBase<Expander, HTMLElement>, IBindableComponent<bool>
    {
        private readonly HTMLElement              _header;
        private readonly HTMLElement              _headerContent;
        private readonly HTMLSpanElement          _title;
        private readonly HTMLElement              _iconContainer;
        private readonly HTMLElement              _chevron;
        private readonly HTMLElement              _content;
        private readonly SettableObservable<bool> _observable;
        private          bool                     _isExpanded;
        private          bool                     _customHeader;
        private          Action<Expander>         _onToggle;
        private          Action<Expander>         _onExpand;
        private          Action<Expander>         _onCollapse;

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public Expander(string title = null, IComponent content = null)
        {
            var contentId = "tss-expander-content-" + Guid.NewGuid().ToString("N").Substring(0, 8);

            _title = Span(Att("tss-expander-title", text: title ?? string.Empty));
            _iconContainer               = Div(Att("tss-expander-icon"));
            _iconContainer.style.display = "none";
            _headerContent               = Div(Att("tss-expander-header-content"), _iconContainer, _title);
            _chevron                     = I(UIcons.AngleDown, cssClass: "tss-expander-chevron");
            _header = Div(Att("tss-expander-header", role: "button"), _chevron, _headerContent);
            _header.setAttribute("aria-controls", contentId);
            _content    = Div(Att("tss-expander-content"));
            _content.id = contentId;
            _content.setAttribute("role", "region");

            // Named by its own title, which is also what names the button, so two sections on a page are told apart
            _headerContent.id = contentId + "-title";
            _content.setAttribute("aria-labelledby", _headerContent.id);
            _header.tabIndex = 0;

            InnerElement = Div(Att("tss-expander"), _header, _content);

            _observable = new SettableObservable<bool>();

            SetContent(content);
            UpdateExpandedState();

            DelegatedEvents.On(_header, "click", _ => Toggle());

            // Only the header's own keystrokes: a button or a field in a custom header keeps Enter and Space for itself
            _header.addEventListener("keydown", e =>
            {
                var ev = e.As<KeyboardEvent>();

                if (ev.target == _header && (ev.key == "Enter" || ev.key == " "))
                {
                    StopEvent(ev);
                    if (!ev.repeat) Toggle();
                }
            });
        }

        /// <summary>
        /// Gets or sets whether the expander is expanded.
        /// </summary>
        public bool IsExpanded
        {
            get => _isExpanded;
            set
            {
                if (_isExpanded == value)
                {
                    return;
                }

                _isExpanded       = value;
                _observable.Value = value;
                UpdateExpandedState();

                _onToggle?.Invoke(this);

                if (_isExpanded)
                {
                    _onExpand?.Invoke(this);
                }
                else
                {
                    _onCollapse?.Invoke(this);
                }
            }
        }

        /// <summary>
        /// Gets or sets the title text when no custom header is provided.
        /// </summary>
        public string Title
        {
            get => _title.innerText;
            set => SetTitle(value);
        }

        /// <summary>
        /// Sets the title of the component.
        /// </summary>
        public Expander SetTitle(string title)
        {
            _title.innerText = title ?? string.Empty;

            if (!_customHeader && _headerContent.lastChild != _title)
            {
                ClearChildren(_headerContent);
                _headerContent.appendChild(_iconContainer);
                _headerContent.appendChild(_title);
            }

            return this;
        }

        /// <summary>
        /// Sets the header of the component.
        /// </summary>
        public Expander SetHeader(IComponent header)
        {
            ClearChildren(_headerContent);

            if (header == null)
            {
                _customHeader = false;
                _headerContent.appendChild(_iconContainer);
                _headerContent.appendChild(_title);
            }
            else
            {
                _customHeader = true;
                _headerContent.appendChild(header.Render());
            }

            return this;
        }

        /// <summary>
        /// Sets the content of the component.
        /// </summary>
        public Expander SetContent(IComponent content)
        {
            ClearChildren(_content);

            if (content is object)
            {
                _content.appendChild(content.Render());
            }

            return this;
        }

        /// <summary>
        /// Shows an icon in a 32px box before the title. The colours are CSS values; empty keeps the theme's.
        /// </summary>
        public Expander OptionIcon(UIcons icon, string color = "", string background = "")
        {
            ClearChildren(_iconContainer);
            _iconContainer.style.display = "flex";

            if (!string.IsNullOrEmpty(color))
            {
                _iconContainer.style.color = color;
            }

            if (!string.IsNullOrEmpty(background))
            {
                _iconContainer.style.background = background;
            }
            _iconContainer.appendChild(I(icon));
            return this;
        }

        /// <summary>
        /// Moves the chevron from the start of the header to its end.
        /// </summary>
        public Expander ChevronRight()
        {
            _header.appendChild(_chevron);
            return this;
        }

        /// <summary>
        /// Opens the section, or closes it with false.
        /// </summary>
        public Expander Expanded(bool value = true)
        {
            IsExpanded = value;
            return this;
        }

        /// <summary>
        /// Collapses the component.
        /// </summary>
        public Expander Collapse()
        {
            IsExpanded = false;
            return this;
        }

        /// <summary>
        /// Expands the component.
        /// </summary>
        public Expander Expand()
        {
            IsExpanded = true;
            return this;
        }

        /// <summary>
        /// Toggles the component's state.
        /// </summary>
        public Expander Toggle()
        {
            IsExpanded = !IsExpanded;
            return this;
        }

        /// <summary>
        /// Registers a callback invoked when the toggle event fires.
        /// </summary>
        public Expander OnToggle(Action<Expander> onToggle)
        {
            _onToggle += onToggle;
            return this;
        }

        /// <summary>
        /// Registers a callback invoked when the expand event fires.
        /// </summary>
        public Expander OnExpand(Action<Expander> onExpand)
        {
            _onExpand += onExpand;
            return this;
        }

        /// <summary>
        /// Registers a callback invoked when the collapse event fires.
        /// </summary>
        public Expander OnCollapse(Action<Expander> onCollapse)
        {
            _onCollapse += onCollapse;
            return this;
        }

        /// <summary>
        /// Returns an observable that tracks the expanded state of the component.
        /// </summary>
        public IObservable<bool> AsObservable() => _observable;

        /// <summary>
        /// Programmatically updates the expanded state as part of a two-way binding.
        /// </summary>
        public void SetBoundValue(bool value) => IsExpanded = value;

        private void UpdateExpandedState()
        {
            InnerElement.UpdateClassIf(_isExpanded, "tss-expanded");
            _content.style.display = _isExpanded ? "block" : "none";
            _header.setAttribute("aria-expanded", _isExpanded ? "true" : "false");
        }

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public override HTMLElement Render()
        {
            return InnerElement;
        }
    }
}