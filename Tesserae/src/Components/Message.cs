using System;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// An inline informational message strip with predefined tones (info, success, warning, error) and an optional
    /// dismiss button.
    /// </summary>
    [Transpose.Name("tss.Message")]
    public class Message : ComponentBase<Message, HTMLDivElement>
    {
        private readonly HTMLDivElement _iconContainer;
        private readonly HTMLDivElement _contentContainer;
        private readonly HTMLDivElement _titleContainer;
        private readonly HTMLDivElement _textContainer;
        private readonly HTMLDivElement _noteContainer;
        private readonly HTMLDivElement _illustrationContainer;

        private IComponent  _action;
        private HTMLElement _actionContainer;

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public Message(string title = null, string message = null)
        {
            InnerElement = Div(Att("tss-message"));

            _iconContainer    = Div(Att("tss-message-icon"));
            _contentContainer = Div(Att("tss-message-content"));
            _titleContainer   = Div(Att("tss-message-title"));
            _textContainer    = Div(Att("tss-message-text"));
            _noteContainer    = Div(Att("tss-message-note"));
            _actionContainer  = Div(Att("tss-message-action"));

            _illustrationContainer = Div(Att("tss-message-illustration"));

            if (!string.IsNullOrEmpty(title)) Title(title);
            if (!string.IsNullOrEmpty(message)) Text(message);

            _contentContainer.appendChild(_titleContainer);
            _contentContainer.appendChild(_textContainer);

            InnerElement.appendChild(_iconContainer);
            InnerElement.appendChild(_contentContainer);
            InnerElement.appendChild(_actionContainer);
        }

        /// <summary>
        /// Shows an icon beside the title and text, replacing any earlier one. Without a <paramref name="color"/> it follows the
        /// variant.
        /// </summary>
        public Message Icon(UIcons icon, string color = null, TextSize size = TextSize.Large)
        {
            _iconContainer.innerHTML = "";
            var i = Tesserae.UI.Icon(icon, size: size).Foreground(color ?? "");
            _iconContainer.appendChild(i.Render());
            return this;
        }

        /// <summary>
        /// Shows an image in the icon's place, replacing any earlier one.
        /// </summary>
        public Message Icon(Image image)
        {
            _iconContainer.innerHTML = "";
            _iconContainer.appendChild(image.Render());
            return this;
        }

        /// <summary>Sets the icon. The same as <see cref="Icon(UIcons, string, TextSize)"/>, under the name most components use.</summary>
        public Message SetIcon(UIcons icon, string color = null, TextSize size = TextSize.Large) => Icon(icon, color, size);

        /// <summary>
        /// Sets the heading.
        /// </summary>
        public Message Title(string title)
        {
            _titleContainer.textContent = title;
            return this;
        }

        /// <summary>
        /// Uses a component as the heading.
        /// </summary>
        public Message Title(IComponent title)
        {
            _titleContainer.innerHTML = "";
            _titleContainer.appendChild(title.Render());
            return this;
        }

        /// <summary>
        /// Gets or sets the text shown in the component.
        /// </summary>
        public Message Text(string text)
        {
            _textContainer.textContent = text;
            return this;
        }

        /// <summary>
        /// Gets or sets the text shown in the component.
        /// </summary>
        public Message Text(IComponent text)
        {
            _textContainer.innerHTML = "";
            _textContainer.appendChild(text.Render());
            return this;
        }

        /// <summary>Sets the title. The same as <see cref="Title(string)"/>, under the name <see cref="Banner"/> and most components use.</summary>
        public Message SetTitle(string title) => Title(title);

        /// <summary>Sets the title as a component. The same as <see cref="Title(IComponent)"/>.</summary>
        public Message SetTitle(IComponent title) => Title(title);

        /// <summary>Sets the text under the title. The same as <see cref="Text(string)"/>, under the name <see cref="Banner"/> and most components use.</summary>
        public Message SetText(string text) => Text(text);

        /// <summary>Sets what stands under the title as a component. The same as <see cref="Text(IComponent)"/>.</summary>
        public Message SetText(IComponent text) => Text(text);

        /// <summary>
        /// Adds a secondary line below the text, or replaces the one already there.
        /// </summary>
        public Message Note(string note)
        {
            _noteContainer.innerHTML = "";
            _noteContainer.appendChild(TextBlock(note).Render());
            if(!_contentContainer.contains(_noteContainer)) _contentContainer.appendChild(_noteContainer);
            return this;
        }

        /// <summary>
        /// Adds a component below the text as a note, or replaces the one already there.
        /// </summary>
        public Message Note(IComponent note)
        {
            _noteContainer.innerHTML = "";
            _noteContainer.appendChild(note.Render());
            if(!_contentContainer.contains(_noteContainer)) _contentContainer.appendChild(_noteContainer);
            return this;
        }

        /// <summary>
        /// Adds an illustration below the message content, for empty states that want a picture
        /// (a drawing, a mascot, an animation) instead of - or on top of - the leading icon.
        /// </summary>
        public Message Illustration(IComponent illustration)
        {
            ClearChildren(_illustrationContainer);
            _illustrationContainer.appendChild(illustration.Render());

            if (!InnerElement.contains(_illustrationContainer)) InnerElement.insertBefore(_illustrationContainer, _actionContainer);

            return this;
        }

        /// <summary>
        /// Colours the message by meaning: info, success, warning or error. The default is neutral.
        /// </summary>
        public Message Variant(MessageVariant variant)
        {
            InnerElement.classList.remove("tss-message-default", "tss-message-info", "tss-message-success", "tss-message-warning", "tss-message-error");
            InnerElement.classList.add($"tss-message-{variant.ToString().ToLower()}");
            return this;
        }

        /// <summary>
        /// Lays the message out horizontally, with the icon beside the text instead of stacked above it.
        /// </summary>
        public Message Horizontal(bool horizontal = true)
        {
            if (horizontal) InnerElement.classList.add("tss-message-horizontal");
            else            InnerElement.classList.remove("tss-message-horizontal");
            return this;
        }

        /// <summary>
        /// Adds an action component to the message. On the default (vertical) layout it is rendered below the
        /// message content; on a horizontal message it is rendered on the right side, beside the content.
        /// </summary>
        public Message Action(IComponent action)
        {
            _action       = action;
            ClearChildren(_actionContainer);
            _actionContainer.appendChild(action.Render());
            return this;
        }

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public override HTMLElement Render() => InnerElement;
    }

    [Transpose.Name("tss.MessageVariant")]
    public enum MessageVariant
    {
        Default,
        Info,
        Success,
        Warning,
        Error
    }
}
