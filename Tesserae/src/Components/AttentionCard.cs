using System;
using TNT;
using static TNT.T;
using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// Something that waits on a person: an approval, a question, a run that is stuck. The status and the title say what, the
    /// buttons beside them settle it without opening anything, and what it takes to decide can be folded out below. Several
    /// of them go in an <see cref="AttentionQueue"/>, which gives the view's one primary button to the first that waits.
    /// </summary>
    [Transpose.Name("tss.AttentionCard")]
    public sealed class AttentionCard : ComponentBase<AttentionCard, HTMLElement>
    {
        private readonly WorkStatusMark _mark;
        private readonly HTMLElement    _title;
        private readonly HTMLElement    _detail;
        private readonly HTMLElement    _badges;
        private readonly HTMLElement    _actions;
        private readonly HTMLElement    _body;
        private          Button         _lead;
        private          Button         _toggle;
        private          Func<IComponent> _content;
        private          bool           _isPrimary;

        internal AttentionQueue Queue;

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public AttentionCard(string title, WorkStatus status = WorkStatus.Blocked)
        {
            _mark    = new WorkStatusMark(status);
            _title   = Div(Att("tss-attentioncard-title", text: TextDirectionMarks.Reveal(title ?? "")));
            _detail  = Div(Att("tss-attentioncard-detail"));
            _badges  = Div(Att("tss-attentioncard-badges"));
            _actions = Div(Att("tss-attentioncard-actions"));
            _body    = Div(Att("tss-attentioncard-body"));

            _body.style.display = "none";

            InnerElement = Div(Att("tss-attentioncard " + status.ToCssClass(), role: "listitem"),
                               Div(Att("tss-attentioncard-header"), _mark.Render(), Div(Att("tss-attentioncard-text"), _title, _detail, _badges), _actions),
                               _body);
        }

        /// <summary>Where the thing stands.</summary>
        public WorkStatus Status => _mark.Status;

        /// <summary>Whether what is folded away is shown.</summary>
        public bool IsExpanded { get; private set; }

        /// <summary>Whether the card's first button is drawn as the primary one.</summary>
        public bool IsPrimary => _isPrimary;

        /// <summary>Changes where the thing stands. In a queue the primary button moves on with it.</summary>
        public AttentionCard SetStatus(WorkStatus status)
        {
            InnerElement.classList.remove(Status.ToCssClass());
            InnerElement.classList.add(status.ToCssClass());
            _mark.SetStatus(status);
            Queue?.ChoosePrimary();
            return this;
        }

        /// <summary>Changes the title.</summary>
        public AttentionCard SetTitle(string title)
        {
            _title.textContent = TextDirectionMarks.Reveal(title ?? "");
            return this;
        }

        /// <summary>Writes a line or two of context under the title.</summary>
        public AttentionCard Detail(string detail)
        {
            _detail.textContent = TextDirectionMarks.Reveal(detail ?? "");
            return this;
        }

        /// <summary>Shows small facts under the detail - the model, the branch, a count - whether the card is open or not.</summary>
        public AttentionCard Badges(params IComponent[] badges)
        {
            ClearChildren(_badges);
            foreach (var badge in badges) _badges.appendChild(badge.Render());
            return this;
        }

        /// <summary>
        /// Adds a button beside the title. The first one added is the card's leading action, which is drawn as the primary
        /// button when the card is the one to settle next.
        /// </summary>
        public AttentionCard Action(string text, Action<AttentionCard> onClick)
        {
            var button = Button(text).NoMargin().OnClick(() => onClick?.Invoke(this));

            if (_lead is null)
            {
                _lead = button;
                _lead.IsPrimary = _isPrimary;
            }

            _actions.insertBefore(button.Render(), _toggle?.Render());
            return this;
        }

        /// <summary>Adds a button beside the title.</summary>
        public AttentionCard Action(string text, Action onClick) => Action(text, _ => onClick?.Invoke());

        /// <summary>Folds what it takes to decide - a diff, a log, a form - under the card. It is built the first time it is opened.</summary>
        public AttentionCard Content(Func<IComponent> content)
        {
            _content = content;
            ClearChildren(_body);

            if (_toggle is null)
            {
                _toggle = Button().SetIcon(UIcons.AngleDown).NoBorder().NoBackground().NoMargin().Class("tss-attentioncard-toggle").Tooltip("Show details".t()).OnClick(() => Expand(!IsExpanded));
                _toggle.Render().setAttribute("aria-expanded", "false");
                _actions.appendChild(_toggle.Render());
            }

            if (IsExpanded) Expand();
            return this;
        }

        /// <summary>Folds the given component under the card.</summary>
        public AttentionCard Content(IComponent content) => Content(() => content);

        /// <summary>Opens or closes what is folded under the card.</summary>
        public AttentionCard Expand(bool value = true)
        {
            if (_content is null) return this;

            if (value && _body.childElementCount == 0) _body.appendChild(_content().Render());

            IsExpanded          = value;
            _body.style.display = value ? "" : "none";
            InnerElement.UpdateClassIf(value, "tss-attentioncard-expanded");
            _toggle.Tooltip(value ? "Hide details".t() : "Show details".t());
            _toggle.Render().setAttribute("aria-expanded", value ? "true" : "false");
            return this;
        }

        /// <summary>
        /// Draws the card's first button as the primary one. For a card on its own; in an <see cref="AttentionQueue"/> the queue decides.
        /// </summary>
        public AttentionCard Primary(bool value = true)
        {
            _isPrimary = value;
            if (_lead is object) _lead.IsPrimary = value;
            return this;
        }

        /// <summary>Takes the card off the page, and out of its queue, once it is settled.</summary>
        public void Remove()
        {
            if (Queue is object) Queue.Remove(this);
            else InnerElement.remove();
        }

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public override HTMLElement Render() => InnerElement;
    }
}
