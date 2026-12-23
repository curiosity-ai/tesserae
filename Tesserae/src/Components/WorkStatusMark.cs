using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// The mark of a <see cref="WorkStatus"/>: an icon with a shape of its own per status, in the status's colour, with an
    /// optional word beside it. Without the word the status is still said to a screen reader. A running one is the
    /// toolkit's spinner.
    /// </summary>
    [Transpose.Name("tss.WorkStatusMark")]
    public sealed class WorkStatusMark : ComponentBase<WorkStatusMark, HTMLElement>
    {
        private readonly HTMLElement _icon;
        private readonly HTMLElement _label;
        private          bool        _showLabel;
        private          string      _text;
        private          bool        _drawn;

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public WorkStatusMark(WorkStatus status)
        {
            _icon        = Span(Att("tss-workstatus-icon"));
            _label       = Span(Att("tss-workstatus-label"));
            InnerElement = Span(Att("tss-workstatus"), _icon, _label);
            SetStatus(status);
        }

        /// <summary>Gets the status the mark shows.</summary>
        public WorkStatus Status { get; private set; }

        /// <summary>Changes the status in place.</summary>
        public WorkStatusMark SetStatus(WorkStatus status)
        {
            // The same status again must not restart the spinner
            if (_drawn && status == Status) return this;

            if (_drawn) InnerElement.classList.remove(Status.ToCssClass());

            Status = status;
            _drawn = true;
            InnerElement.classList.add(status.ToCssClass());

            ClearChildren(_icon);
            _icon.appendChild(status == WorkStatus.Running ? Tesserae.Spinner.Ring() : I(status.ToIcon()));
            Describe();
            return this;
        }

        /// <summary>
        /// Writes the status beside the icon: <paramref name="text"/> when given ("Waiting for review"), its own word otherwise.
        /// </summary>
        public WorkStatusMark ShowLabel(string text = null)
        {
            _showLabel = true;
            _text      = text;
            Describe();
            return this;
        }

        /// <summary>Goes back to the icon alone.</summary>
        public WorkStatusMark HideLabel()
        {
            _showLabel = false;
            Describe();
            return this;
        }

        private void Describe()
        {
            _label.textContent   = _showLabel ? _text ?? Status.ToText() : "";
            _label.style.display = _showLabel ? "" : "none";

            if (_showLabel)
            {
                InnerElement.removeAttribute("role");
                InnerElement.removeAttribute("aria-label");
            }
            else
            {
                InnerElement.setAttribute("role",       "img");
                InnerElement.setAttribute("aria-label", Status.ToText());
            }
        }

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public override HTMLElement Render() => InnerElement;
    }
}
