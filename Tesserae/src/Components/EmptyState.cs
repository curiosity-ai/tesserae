using System;
using static Tesserae.UI;
using static Transpose.Core.dom;

namespace Tesserae
{
    /// <summary>
    /// What a list, a table or a panel shows when there is nothing in it: an icon, one short line and, where there is
    /// something to do about it, one action. It centres itself in the place it is given.
    /// </summary>
    /// <remarks>
    /// Made for the empty message of the lists, such as <see cref="DetailsList{T}.WithEmptyMessage"/>. For a
    /// whole page with a title, a text and an illustration use <see cref="Message"/>.
    /// </remarks>
    [Transpose.Name("tss.EmptyState")]
    public sealed class EmptyState : ComponentBase<EmptyState, HTMLElement>
    {
        private readonly HTMLElement _icon;
        private readonly HTMLElement _text;
        private readonly HTMLElement _action;

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        /// <param name="text">One short line that says what is missing, such as "No files".</param>
        /// <param name="icon">An icon for what would be here.</param>
        public EmptyState(string text, UIcons? icon = null)
        {
            _icon   = Div(Att("tss-emptystate-icon"));
            _text   = Div(Att("tss-emptystate-text", text: text ?? string.Empty));
            _action = Div(Att("tss-emptystate-action"));

            InnerElement = Div(Att("tss-emptystate"), _icon, _text, _action);

            if (icon.HasValue) Icon(icon.Value);
        }

        /// <summary>
        /// Gets or sets the line of text.
        /// </summary>
        public string Text
        {
            get => _text.textContent;
            set => _text.textContent = value ?? string.Empty;
        }

        /// <summary>
        /// Changes the line of text, for a state that says something else after a search than before it.
        /// </summary>
        public EmptyState SetText(string text)
        {
            Text = text;
            return this;
        }

        /// <summary>
        /// Sets the icon.
        /// </summary>
        public EmptyState Icon(UIcons icon)
        {
            ClearChildren(_icon);
            _icon.appendChild(I(icon));
            return this;
        }

        /// <summary>
        /// Sets the icon. The same as <see cref="Icon"/>, under the name most components use.
        /// </summary>
        public EmptyState SetIcon(UIcons icon) => Icon(icon);

        /// <summary>
        /// Sets the one thing to do about it, as a primary button.
        /// </summary>
        /// <param name="text">What the button does, such as "Upload".</param>
        /// <param name="onClick">Runs when it is pressed.</param>
        /// <param name="icon">An icon for the button.</param>
        public EmptyState Action(string text, Action onClick, UIcons? icon = null)
        {
            var button = UI.Button(text).Primary().OnClick(() => onClick?.Invoke());

            if (icon.HasValue) button.SetIcon(icon.Value);

            return Action(button);
        }

        /// <summary>
        /// Sets the one thing to do about it, as a component of your own: a quieter button, or a link.
        /// </summary>
        public EmptyState Action(IComponent action)
        {
            ClearChildren(_action);
            if (action is object) _action.appendChild(action.Render());
            return this;
        }

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public override HTMLElement Render() => InnerElement;
    }
}
