using System;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// A bordered, shadowed surface used to group related content into a self-contained block.
    /// </summary>
    [Transpose.Name("tss.Card")]
    public sealed class Card : ComponentBase<Card, HTMLElement>, IHasBackgroundColor, IRoundedStyle
    {
        private readonly HTMLElement _cardContainer;
        private HTMLElement _headerContainer;
        private HTMLElement _titleContainer;
        private HTMLElement _contentContainer;
        private HTMLElement _footerContainer;
        private bool _noPadding = false;
        private bool _headerClickAttached;
        private HTMLButtonElement _action;
        private HTMLButtonElement _headerAction;
        private ComponentEventHandler<Card, MouseEvent> _onHeaderClick;

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public Card(IComponent content, bool noAnimation = false)
        {
            InnerElement   = Div(Att("tss-card"),           content.Render());
            _cardContainer = Div(Att("tss-card-container"), InnerElement);

            if (noAnimation)
            {
                InnerElement.classList.add("tss-noanimation", "tss-ismounted");
            }
            else
            {
                DomObserver.WhenMounted(InnerElement, () => InnerElement.classList.add("tss-ismounted"));
            }

            AttachClick();
            AttachContextMenu();
        }

        /// <summary>
        /// Gets or set whenever the card is rendered in a compact form
        /// </summary>
        private void EnsureLayout()
        {
            if (_contentContainer == null)
            {
                InnerElement.classList.add("tss-has-layout");
                _contentContainer = Div(Att("tss-card-content"));

                if (_noPadding)
                {
                    _contentContainer.style.padding = "0px";
                }
                else
                {
                    _contentContainer.style.padding = InnerElement.style.padding;
                }

                InnerElement.style.padding = "0px"; // Reset inline padding on main container

                // Move existing styles
                _contentContainer.style.background = InnerElement.style.background;
                InnerElement.style.background = "transparent";

                _contentContainer.style.borderColor = InnerElement.style.borderColor;
                _contentContainer.style.borderWidth = InnerElement.style.borderWidth;
                _contentContainer.style.borderStyle = InnerElement.style.borderStyle;
                InnerElement.style.borderColor = "";
                InnerElement.style.borderWidth = "";
                InnerElement.style.borderStyle = "";

                _action?.remove(); //The card's own, which stays outside of the content

                while (InnerElement.firstChild != null)
                {
                    _contentContainer.appendChild(InnerElement.firstChild);
                }

                InnerElement.appendChild(_contentContainer);

                PlaceAction();
            }
        }

        private void EnsureHeader()
        {
            EnsureLayout();
            if (_headerContainer == null)
            {
                _titleContainer = Div(Att("tss-card-title"));
                _headerContainer = Div(Att("tss-card-header"), _titleContainer);
                InnerElement.insertBefore(_headerContainer, _contentContainer);
            }
        }

        private void EnsureFooter()
        {
            EnsureLayout();
            if (_footerContainer == null)
            {
                _footerContainer = Div(Att("tss-card-footer"));
                InnerElement.appendChild(_footerContainer);
            }
        }

        /// <summary>
        /// Gets or set whenever the card is rendered in a compact form
        /// </summary>
        public bool IsCompact
        {
            get => _cardContainer.classList.contains("tss-small");
            set => _cardContainer.UpdateClassIf(value, "tss-small");
        }

        /// <summary>
        /// Registers a callback invoked when the click event fires. A clickable card also becomes
        /// keyboard reachable and is activated with Enter or Space while the card itself has focus.
        /// </summary>
        public override Card OnClick(ComponentEventHandler<Card, MouseEvent> onClick, bool clearPrevious = true)
        {
            InnerElement.style.cursor = "pointer";

            EnsureAction();

            return base.OnClick(onClick, clearPrevious);
        }

        // A card can hold buttons and links of its own, so it cannot be a button itself: what is inside one is lost to a
        // screen reader. The keyboard's way in is a real button laid over the card, beside the content rather than around
        // it. The pointer goes through it, and its click bubbles to the card as any other does.
        internal void EnsureAction()
        {
            if (_action is object) return;

            _action = CreateAction();
            PlaceAction();
        }

        private static HTMLButtonElement CreateAction() => Button(Att("tss-card-action", type: "button"));

        private void PlaceAction()
        {
            if (_action is null) return;

            // First, so Tab reaches the card before what is in it
            InnerElement.insertBefore(_action, InnerElement.firstChild);
            NameAction();
        }

        // By its title, unless that is a button of its own; by everything it says when it has none
        private void NameAction()
        {
            _headerAction?.setAttribute("aria-labelledby", AccessibleName.IdOf(_titleContainer));

            if (_action is null || _actionName is object) return;

            var name = _titleContainer is object && _headerAction is null && !string.IsNullOrWhiteSpace(_titleContainer.textContent) ? _titleContainer
                     : _contentContainer ?? InnerElement;

            _action.setAttribute("aria-labelledby", AccessibleName.IdOf(name));
        }

        private HTMLElement _actionName;

        // For a component built on a card, whose title is not the card's
        internal void NameActionAfter(HTMLElement name)
        {
            _actionName = name;
            _action?.setAttribute("aria-labelledby", AccessibleName.IdOf(name));
        }

        /// <summary>
        /// Registers a callback invoked when the click event fires.
        /// </summary>
        public Card OnClick(Action action) => OnClick((_, __) => action.Invoke());

        /// <summary>
        /// Registers a callback invoked when the card's header (the title row) is clicked. The click does not
        /// also reach the card's own <see cref="OnClick(Action)"/>. The header becomes keyboard reachable and is
        /// activated with Enter or Space while it has focus. Creates the header if none exists yet.
        /// </summary>
        public Card OnHeaderClick(ComponentEventHandler<Card, MouseEvent> onClick, bool clearPrevious = true)
        {
            EnsureHeader();

            if (clearPrevious) _onHeaderClick = null;
            _onHeaderClick += onClick;

            if (!_headerClickAttached)
            {
                _headerClickAttached = true;
                _headerContainer.style.cursor = "pointer";

                _headerAction = CreateAction();
                _headerContainer.insertBefore(_headerAction, _headerContainer.firstChild);
                NameAction();

                // Delegated like the commands inside the header, so a command that stops its click is not a header click.
                DelegatedEvents.On(_headerContainer, "click", e =>
                {
                    var ev = e.As<MouseEvent>();
                    StopEvent(ev); // a header click is not a card click
                    _onHeaderClick?.Invoke(this, ev);
                });
            }

            return this;
        }

        /// <summary>
        /// Registers a callback invoked when the card's header is clicked.
        /// </summary>
        public Card OnHeaderClick(Action action) => OnHeaderClick((_, __) => action.Invoke());

        /// <summary>
        /// Sets the title of the component, optionally with an icon drawn just before it - what the card is
        /// about, said in a glyph as well as in words. Pass <paramref name="iconColor"/> to give the icon a
        /// color of its own; without one it takes the title's.
        /// </summary>
        public Card SetTitle(string title, UIcons? icon = null, string iconColor = null, UIconsWeight iconWeight = UIconsWeight.Regular)
        {
            EnsureHeader();

            if (!icon.HasValue) return SetTitle(TextBlock(title).SemiBold());

            // The glyph is sized from the title's own font-size in CSS rather than from this TextSize, so it
            // matches the words beside it whatever the header is set to - see tss.card.css.
            var glyph = Icon(icon.Value, iconWeight, TextSize.Small).Class("tss-card-title-icon");

            if (!string.IsNullOrEmpty(iconColor)) glyph.Foreground(iconColor);

            return SetTitle(HStack().AlignItemsCenter().Gap(6.px()).Children(glyph, TextBlock(title).SemiBold()));
        }

        /// <summary>
        /// Sets the title of the component.
        /// </summary>
        public Card SetTitle(IComponent title)
        {
            EnsureHeader();
            ClearChildren(_titleContainer);
            if (title != null) _titleContainer.appendChild(title.Render());
            NameAction();
            return this;
        }

        /// <summary>
        /// Sets the content of the component.
        /// </summary>
        public Card SetContent(IComponent content)
        {
            if (_contentContainer != null)
            {
                ClearChildren(_contentContainer);
                _contentContainer.appendChild(content.Render());
            }
            else
            {
                ClearChildren(InnerElement);
                InnerElement.appendChild(content.Render());
                PlaceAction();
            }
            return this;
        }

        /// <summary>
        /// Sets the footer of the component.
        /// </summary>
        public Card SetFooter(IComponent footer)
        {
            EnsureFooter();
            ClearChildren(_footerContainer);
            if (footer != null) _footerContainer.appendChild(footer.Render());
            return this;
        }

        /// <summary>
        /// Renders the component in a compact form.
        /// </summary>
        public Card Compact()
        {
            IsCompact = true;
            return this;
        }

        /// <summary>
        /// Gets or sets the CSS background of the component.
        /// </summary>
        public string Background
        {
            get => _contentContainer != null ? _contentContainer.style.background : InnerElement.style.background;
            set
            {
                if (_contentContainer != null) _contentContainer.style.background = value;
                else InnerElement.style.background = value;
                InnerElement.UpdateClassIf(!string.IsNullOrWhiteSpace(value), "tss-filter-effects");
            }
        }

        /// <summary>
        /// Sets the background colour of the card.
        /// </summary>
        public Card BackgroundColor(string color)
        {
            Background = color;
            return this;
        }

        /// <summary>
        /// Draws a border in any CSS colour, 1px wide unless <paramref name="size"/> says otherwise.
        /// </summary>
        public Card Border(string color, UnitSize size = null)
        {
            size                           = size ?? 1.px();
            if (_contentContainer != null)
            {
                _contentContainer.style.borderColor = color;
                _contentContainer.style.borderWidth = size.ToString();
                _contentContainer.style.borderStyle = "solid";
            }
            else
            {
                InnerElement.style.borderColor = color;
                InnerElement.style.borderWidth = size.ToString();
                InnerElement.style.borderStyle = "solid";
            }
            return this;
        }

        /// <summary>
        /// Removes / disables the padding on the component.
        /// </summary>
        public Card NoPadding()
        {
            _noPadding = true;
            if (_contentContainer != null)
            {
                _contentContainer.style.padding = "0px";
            }
            else
            {
                InnerElement.style.padding = "0px";
            }
            return this;
        }

        /// <summary>
        /// Enables or disables the hover colour overlay on the card.
        /// </summary>
        public Card HoverColor(bool enabled = true)
        {
            if (enabled)
            {
                InnerElement.classList.add("tss-card-hover");
            }
            else
            {
                InnerElement.classList.remove("tss-card-hover");
            }
            return this;
        }

        /// <summary>
        /// Marks the card as AI output: a purple-to-blue tint over whatever background it had, an accent
        /// border, and a soft shadow in the same hue. The tint is deliberately light - a card is a large
        /// surface, and the point is to say where the content came from, not to colour the page.
        /// <para>
        /// The class goes on the card's outer container, because which element paints the background
        /// depends on whether the card has a header or a footer - see tss.ai.css.
        /// </para>
        /// </summary>
        /// <param name="strongEffect">Asks for the louder form of the AI styling. A custom theme that tones the AI
        /// look down (e.g. Tesserae.Themes.Curiosity) brings more of it back for this element; the default theme
        /// draws both forms the same today. Sets the <c>tss-ai-strong</c> class.</param>
        public Card AI(bool value = true, bool strongEffect = false)
        {
            _cardContainer.UpdateClassIf(value, "tss-ai");
            _cardContainer.UpdateClassIf(value && strongEffect, "tss-ai-strong");
            return this;
        }

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public override HTMLElement Render()
        {
            return _cardContainer;
        }
    }
}