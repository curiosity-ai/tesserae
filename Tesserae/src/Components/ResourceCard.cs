using System;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// A card variant tailored to displaying a single resource (file, item, link) with icon, title, subtitle and
    /// actions.
    /// </summary>
    [Transpose.Name("tss.ResourceCard")]
    public sealed class ResourceCard : ComponentBase<ResourceCard, HTMLElement>, IHasBackgroundColor, IRoundedStyle
    {
        private readonly Card _card;

        private readonly HTMLElement _iconContainer;
        private readonly HTMLElement _titleContainer;
        private readonly HTMLElement _subtitleContainer;
        private readonly HTMLElement _tagsContainer;
        private readonly HTMLElement _descriptionContainer;
        private readonly HTMLElement _dateContainer;

        private readonly Stack _footerContainer;
        private readonly HTMLElement _footerLeft;
        private readonly HTMLElement _footerRight;

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public ResourceCard()
        {
            _iconContainer = Div(Att("tss-default-component-no-margin tss-resourcecard-icon"));
            _titleContainer = Div(Att("tss-default-component-no-margin tss-resourcecard-title"));
            var titleRow = HStack().Class("tss-resourcecard-title-row").AlignItems(ItemAlign.Center).NoWrap().Children(
                Raw(_iconContainer),
                Raw(_titleContainer).WS().PL(8)
            );

            _subtitleContainer = Div(Att("tss-default-component-no-margin tss-resourcecard-subtitle"));
            _tagsContainer = Div(Att("tss-default-component-no-margin tss-resourcecard-tags"));

            var subtitleRow = HStack().Class("tss-resourcecard-subtitle-row").AlignItems(ItemAlign.Center).NoWrap().PT(8).WS().Children(
                Raw(_subtitleContainer),
                Raw(_tagsContainer).Grow().MinWidth(0.px()).PL(8)
            );

            var headerContainer = VStack().Class("tss-resourcecard-header").WS().Children(titleRow, subtitleRow);

            _descriptionContainer = Div(Att("tss-default-component-no-margin tss-resourcecard-description"));
            _dateContainer = Div(Att("tss-default-component-no-margin tss-resourcecard-date"));

            // Takes the leftover height, so the footers of cards in one row of a grid sit on one line
            var bodyContainer = VStack().Class("tss-resourcecard-body").PT(16).PB(16).WS().Grow().Children(
                Raw(_descriptionContainer),
                Raw(_dateContainer).WS().PT(16)
            );

            _footerLeft = Div(Att("tss-default-component-no-margin tss-resourcecard-footer-content"));
            _footerRight = Div(Att("tss-default-component-no-margin tss-resourcecard-footer-commands"));

            _footerContainer = HStack().Class("tss-resourcecard-footer").WS().AlignItems(ItemAlign.Center).JustifyContent(ItemJustify.Between)
                .PT(12)
                .Children(Raw(_footerLeft), Raw(_footerRight));

            _footerContainer.Render().style.borderTop = "1px solid var(--tss-default-border-color, var(--tss-card-border-color, #e1dfdd))";

            var mainStack = VStack().Class("tss-resourcecard-content").S().P(16).Children(headerContainer, bodyContainer, _footerContainer);

            _card = Card(mainStack).NoPadding();

            InnerElement = _card.Render();
            InnerElement.classList.add("tss-resourcecard");

            // Hide empty containers by default
            _iconContainer.style.display = "none";
            _titleContainer.style.display = "none";
            _subtitleContainer.style.display = "none";
            _tagsContainer.style.display = "none";
            _descriptionContainer.style.display = "none";
            _dateContainer.style.display = "none";
            _footerContainer.Collapse();

            AttachClick();
            AttachContextMenu();
        }

        /// <summary>
        /// Registers a callback invoked when the card is clicked, or pressed with Enter or Space: a clickable card is a Tab
        /// stop named by its title. The buttons in its footer keep their own keys.
        /// </summary>
        public override ResourceCard OnClick(ComponentEventHandler<ResourceCard, MouseEvent> onClick, bool clearPrevious = true)
        {
            InnerElement.classList.add("tss-resourcecard-clickable");
            _card.EnsureAction();
            NameAction();

            return base.OnClick(onClick, clearPrevious);
        }

        private void NameAction()
        {
            if (!string.IsNullOrWhiteSpace(_titleContainer.textContent)) _card.NameActionAfter(_titleContainer);
        }

        /// <summary>
        /// Shows an icon at the start of the card. Null hides its place.
        /// </summary>
        public ResourceCard SetIcon(IComponent icon)
        {
            ClearChildren(_iconContainer);
            if (icon != null)
            {
                _iconContainer.appendChild(icon.Render());
                _iconContainer.style.display = "";
            }
            else
            {
                _iconContainer.style.display = "none";
            }
            return this;
        }

        /// <summary>
        /// Sets the title of the component.
        /// </summary>
        public ResourceCard SetTitle(IComponent title)
        {
            ClearChildren(_titleContainer);
            if (title != null)
            {
                _titleContainer.appendChild(title.Render());
                _titleContainer.style.display = "";
            }
            else
            {
                _titleContainer.style.display = "none";
            }
            NameAction();
            return this;
        }

        /// <summary>
        /// Sets the title of the component.
        /// </summary>
        public ResourceCard SetTitle(string title) => SetTitle(TextBlock(title).SemiBold().MediumPlus());

        /// <summary>
        /// Sets the subtitle of the component.
        /// </summary>
        public ResourceCard SetSubtitle(IComponent subtitle)
        {
            ClearChildren(_subtitleContainer);
            if (subtitle != null)
            {
                _subtitleContainer.appendChild(subtitle.Render());
                _subtitleContainer.style.display = "";
            }
            else
            {
                _subtitleContainer.style.display = "none";
            }
            return this;
        }

        /// <summary>
        /// Sets the subtitle of the component.
        /// </summary>
        public ResourceCard SetSubtitle(string subtitle) => SetSubtitle(TextBlock(subtitle).SemiBold().Small());

        /// <summary>
        /// Replaces the tags, shown in a row that wraps. Without any their place is hidden.
        /// </summary>
        public ResourceCard SetTags(params IComponent[] tags)
        {
            ClearChildren(_tagsContainer);
            if (tags != null && tags.Length > 0)
            {
                var hstack = HStack().AlignItems(ItemAlign.Center).Gap(4.px()).Wrap();
                foreach (var tag in tags)
                {
                    hstack.Add(tag);
                }
                _tagsContainer.appendChild(hstack.Render());
                _tagsContainer.style.display = "";
            }
            else
            {
                _tagsContainer.style.display = "none";
            }
            return this;
        }

        /// <summary>
        /// Sets the description of the component.
        /// </summary>
        public ResourceCard SetDescription(IComponent description)
        {
            ClearChildren(_descriptionContainer);
            if (description != null)
            {
                _descriptionContainer.appendChild(description.Render());
                _descriptionContainer.style.display = "";
            }
            else
            {
                _descriptionContainer.style.display = "none";
            }
            return this;
        }

        /// <summary>
        /// Sets the description of the component.
        /// </summary>
        public ResourceCard SetDescription(string description) => SetDescription(TextBlock(description).Small().Foreground(Theme.Secondary.Foreground));

        /// <summary>
        /// Sets the date of the component.
        /// </summary>
        public ResourceCard SetDate(IComponent date)
        {
            ClearChildren(_dateContainer);
            if (date != null)
            {
                _dateContainer.appendChild(date.Render());
                _dateContainer.style.display = "";
            }
            else
            {
                _dateContainer.style.display = "none";
            }
            return this;
        }

        /// <summary>
        /// Sets the date of the component.
        /// </summary>
        public ResourceCard SetDate(string date) => SetDate(TextBlock(date).Small().Foreground(Theme.Secondary.Foreground));

        /// <summary>
        /// Shows a component at the left of the footer. Null removes it, and hides the footer if it holds no commands either.
        /// </summary>
        public ResourceCard SetFooter(IComponent footer)
        {
            ClearChildren(_footerLeft);
            if (footer != null)
            {
                _footerLeft.appendChild(footer.Render());
                _footerContainer.Show();
            }
            else if (_footerRight.childElementCount == 0)
            {
                _footerContainer.Collapse();
            }
            return this;
        }

        /// <summary>
        /// Sets the footer commands of the component.
        /// </summary>
        public ResourceCard SetFooterCommands(params IComponent[] commands)
        {
            ClearChildren(_footerRight);
            if (commands != null && commands.Length > 0)
            {
                var hstack = HStack().AlignItems(ItemAlign.Center).Gap(4.px());
                foreach (var command in commands)
                {
                    hstack.Add(command);
                }
                _footerRight.appendChild(hstack.Render());
                _footerContainer.Show();
            }
            else if (_footerLeft.childElementCount == 0)
            {
                _footerContainer.Collapse();
            }
            return this;
        }

        /// <summary>
        /// Gets or sets the CSS background of the component.
        /// </summary>
        public string Background
        {
            get => _card.Background;
            set => _card.Background = value;
        }

        /// <summary>
        /// Sets the background colour of the card.
        /// </summary>
        public ResourceCard BackgroundColor(string color)
        {
            _card.BackgroundColor(color);
            return this;
        }

        /// <summary>
        /// Draws a border in any CSS colour, 1px wide unless <paramref name="size"/> says otherwise.
        /// </summary>
        public ResourceCard Border(string color, UnitSize size = null)
        {
            _card.Border(color, size);
            return this;
        }

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public override HTMLElement Render()
        {
            return _card.Render();
        }
    }
}
