using System;
using TNT;
using System.Collections.Generic;
using System.Linq;
using static Transpose.Core.dom;
using static Tesserae.UI;
using static TNT.T;

namespace Tesserae
{
    /// <summary>
    /// Inline questionnaire that shows a question and a list of choice
    /// buttons. Once the user picks an answer (or it is set programmatically
    /// via <see cref="SetAnswer"/>) the component switches to a
    /// "response selected" mode that shows the question with the chosen
    /// answer highlighted and disables further input.
    /// </summary>
    [Transpose.Name("tss.Questionnaire")]
    public sealed class Questionnaire : ComponentBase<Questionnaire, HTMLElement>
    {
        private readonly HTMLElement                _questionContainer;
        private readonly HTMLElement                _optionsContainer;
        private readonly HTMLElement                _answeredBadge;
        private readonly List<(string Value, HTMLButtonElement Button)> _optionButtons;
        private          string                     _question;
        private          string                     _answer;
        private          bool                       _isAnswered;
        private          Action<Questionnaire>      _onAnswered;
        private readonly HTMLElement                _ownContainer;
        private readonly List<string>               _picked = new List<string>();
        private          HTMLInputElement           _ownInput;
        private          HTMLButtonElement          _submit;
        private          string                     _submitText = "Answer".t();
        private          string                     _recommended;
        private          bool                       _multiple;

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public Questionnaire(string question, IEnumerable<string> options)
        {
            _question          = question ?? string.Empty;
            _optionButtons     = new List<(string, HTMLButtonElement)>();

            _questionContainer = Div(Att("tss-questionnaire-question", text: TextDirectionMarks.Reveal(_question)));
            _optionsContainer  = Div(Att("tss-questionnaire-options"));
            _answeredBadge     = Div(Att("tss-questionnaire-answered-badge"));
            _answeredBadge.style.display = "none";
            _ownContainer      = Div(Att("tss-questionnaire-own"));
            _ownContainer.style.display = "none";

            InnerElement = Div(Att("tss-questionnaire"),
                               _questionContainer,
                               _optionsContainer,
                               _ownContainer,
                               _answeredBadge);

            DomObserver.WhenMounted(InnerElement, Touch);

            if (options != null)
            {
                foreach (var option in options)
                {
                    AddOption(option);
                }
            }
        }

        /// <summary>
        /// Gets the question shown by the component.
        /// </summary>
        public string Question   => _question;
        /// <summary>
        /// Gets the answer currently selected, or <c>null</c> when no answer has been set. With several options picked, or
        /// an answer of the person's own beside them, they are joined with ", "; <see cref="Picked"/> and
        /// <see cref="OwnAnswer"/> have them apart.
        /// </summary>
        public string Answer     => _answer;
        /// <summary>
        /// Gets the options that were picked, none when the answer is the person's own words alone.
        /// </summary>
        public IReadOnlyList<string> Picked => _picked;
        /// <summary>
        /// Gets what the person wrote instead of, or beside, the options (<see cref="AllowOwnAnswer"/>); null when nothing.
        /// </summary>
        public string OwnAnswer  { get; private set; }
        /// <summary>
        /// Returns a value indicating whether the component is in the "response selected" mode.
        /// </summary>
        public bool   IsAnswered => _isAnswered;

        /// <summary>
        /// Sets the question of the component.
        /// </summary>
        public Questionnaire SetQuestion(string question)
        {
            _question = question ?? string.Empty;
            _questionContainer.innerText = TextDirectionMarks.Reveal(_question);
            Touch();
            return this;
        }

        /// <summary>
        /// Adds the given option to the component.
        /// </summary>
        public Questionnaire AddOption(string option) => AddOption(option, null);

        /// <summary>
        /// Adds the given option with a line under it saying what picking it means. Once one option has such a line the
        /// options are drawn as a list, one per row, rather than as chips.
        /// </summary>
        public Questionnaire AddOption(string option, string detail)
        {
            if (option is null) return this;

            var btn = UI.Button(Att("tss-questionnaire-option", type: "button"), Span(Att("tss-questionnaire-option-text", text: TextDirectionMarks.Reveal(option))));

            if (!string.IsNullOrEmpty(detail))
            {
                btn.appendChild(Span(Att("tss-questionnaire-option-detail", text: TextDirectionMarks.Reveal(detail))));
                InnerElement.classList.add("tss-questionnaire-detailed");
            }

            var capturedValue = option;
            btn.addEventListener("click", ev =>
            {
                if (_isAnswered || IsAccident(ev)) return;

                if (_multiple)
                {
                    TogglePicked(capturedValue, btn);
                    return;
                }

                _picked.Clear();
                _picked.Add(capturedValue);
                SetAnswer(capturedValue);
                _onAnswered?.Invoke(this);
            });

            DropHeldKeys(btn);

            _optionButtons.Add((capturedValue, btn));
            _optionsContainer.appendChild(btn);
            if (_multiple) btn.setAttribute("aria-pressed", "false");
            if (string.Equals(option, _recommended, StringComparison.Ordinal)) MarkRecommended();
            return this;
        }

        /// <summary>
        /// Lets several options be picked: a click ticks one, and a button sends what is ticked (and the person's own
        /// words with it, see <see cref="AllowOwnAnswer"/>).
        /// </summary>
        public Questionnaire Multiple(bool value = true)
        {
            _multiple = value;

            foreach (var (_, btn) in _optionButtons)
            {
                if (value) btn.setAttribute("aria-pressed", "false");
                else btn.removeAttribute("aria-pressed");
            }

            BuildOwnRow();
            return this;
        }

        /// <summary>
        /// Adds a field for an answer in the person's own words, sent with Enter or the button beside it. With no options
        /// at all the question is a plain one.
        /// </summary>
        public Questionnaire AllowOwnAnswer(string placeholder = "Your own answer")
        {
            if (_ownInput is null)
            {
                _ownInput = TextBoxInput();
                _ownInput.addEventListener("input", _ => UpdateSubmit());
                _ownInput.addEventListener("keydown", ev =>
                {
                    if (ev.As<KeyboardEvent>().key != "Enter") return;
                    StopEvent(ev);
                    if (!ev.As<KeyboardEvent>().repeat && !IsAccident(null)) Submit();
                });
            }

            _ownInput.placeholder = placeholder ?? string.Empty;
            _ownInput.setAttribute("aria-label", placeholder ?? _question);
            BuildOwnRow();
            return this;
        }

        /// <summary>Marks the option whoever asks would pick: it carries the word "Recommended", so it is seen, read and heard.</summary>
        public Questionnaire Recommended(string option)
        {
            _recommended = option;
            MarkRecommended();
            return this;
        }

        /// <summary>Sets the text of the button that sends several picked options or an answer of one's own.</summary>
        public Questionnaire SubmitText(string text)
        {
            _submitText = text ?? string.Empty;
            if (_submit is object) _submit.innerText = _submitText;
            return this;
        }

        // An answer cannot be taken back, so a press nobody meant is dropped: the second click of a double click (whose first
        // may have been on whatever was here before), a held key, and anything right after the question appeared or changed.
        private const double ACCIDENT_MS = 400;

        private double _touchedAt;

        private void Touch() => _touchedAt = Transpose.Script.Write<double>("Date.now()");

        private bool IsAccident(Event e)
        {
            if (e is object && e.As<MouseEvent>().detail > 1) return true;

            return Transpose.Script.Write<double>("Date.now()") - _touchedAt < ACCIDENT_MS;
        }

        private static void DropHeldKeys(HTMLElement button) => button.addEventListener("keydown", ev =>
        {
            var ke = ev.As<KeyboardEvent>();
            if (ke.repeat && (ke.key == "Enter" || ke.key == " ")) StopEvent(ev);
        });

        private static HTMLInputElement TextBoxInput() => TextBox(Att("tss-questionnaire-input", type: "text"));

        private void MarkRecommended()
        {
            foreach (var (value, btn) in _optionButtons)
            {
                var recommended = string.Equals(value, _recommended, StringComparison.Ordinal);
                ((HTMLElement)btn).UpdateClassIf(recommended, "tss-questionnaire-option-recommended");

                var tag = btn.querySelector(".tss-questionnaire-recommended-tag").As<HTMLElement>();

                if (recommended && tag is null) btn.insertBefore(Span(Att("tss-questionnaire-recommended-tag", text: "Recommended".t())), btn.firstElementChild.nextElementSibling);
                else if (!recommended && tag is object) tag.parentElement.removeChild(tag);
            }
        }

        private void BuildOwnRow()
        {
            var needed = _multiple || _ownInput is object;

            ClearChildren(_ownContainer);
            _ownContainer.style.display = needed && !_isAnswered ? "" : "none";
            if (!needed) return;

            if (_submit is null)
            {
                _submit = UI.Button(Att("tss-questionnaire-submit", type: "button"));
                _submit.innerText = _submitText;
                _submit.addEventListener("click", ev => { if (!IsAccident(ev)) Submit(); });
                DropHeldKeys(_submit);
            }

            if (_ownInput is object) _ownContainer.appendChild(_ownInput);
            _ownContainer.appendChild(_submit);
            UpdateSubmit();
        }

        private void TogglePicked(string value, HTMLButtonElement button)
        {
            var picked = !_picked.Contains(value);

            if (picked) _picked.Add(value);
            else _picked.Remove(value);

            button.setAttribute("aria-pressed", picked ? "true" : "false");
            ((HTMLElement)button).UpdateClassIf(picked, "tss-questionnaire-option-picked");
            UpdateSubmit();
        }

        private string Own => _ownInput?.value?.Trim() ?? string.Empty;

        private void UpdateSubmit()
        {
            if (_submit is object) _submit.disabled = Own.Length == 0 && (!_multiple || _picked.Count == 0);
        }

        private void Submit()
        {
            if (_isAnswered) return;

            var own = Own;
            if (own.Length == 0 && (!_multiple || _picked.Count == 0)) return;

            // In the order they are shown, whatever order they were ticked in.
            var picked = _optionButtons.Select(o => o.Value).Where(v => _multiple && _picked.Contains(v)).ToList();

            _picked.Clear();
            _picked.AddRange(picked);
            OwnAnswer = own.Length > 0 ? own : null;

            ShowAnswered(string.Join(", ", own.Length > 0 ? picked.Concat(new[] { own }) : picked), _picked, OwnAnswer);
            _onAnswered?.Invoke(this);
        }

        /// <summary>
        /// Adds the given range of options to the component.
        /// </summary>
        public Questionnaire AddOptions(IEnumerable<string> options)
        {
            if (options == null) return this;
            foreach (var o in options) AddOption(o);
            return this;
        }

        /// <summary>
        /// Sets the selected answer and switches the component into the
        /// "response selected" mode. Calling this does not invoke the
        /// <see cref="OnAnswered"/> callback — use this to reflect an
        /// already-known answer (e.g. one fetched from the server).
        /// </summary>
        public Questionnaire SetAnswer(string answer)
        {
            var isOption = _optionButtons.Any(o => string.Equals(o.Value, answer, StringComparison.Ordinal));

            _picked.Clear();
            if (isOption) _picked.Add(answer);
            OwnAnswer = isOption || string.IsNullOrEmpty(answer) ? null : answer;

            ShowAnswered(answer, _picked, OwnAnswer);
            return this;
        }

        /// <summary>
        /// Sets several picked options, and what the person wrote beside them, as <see cref="SetAnswer(string)"/> does one.
        /// </summary>
        public Questionnaire SetAnswer(IEnumerable<string> picked, string ownAnswer = null)
        {
            var options = (picked ?? Enumerable.Empty<string>()).ToList();

            _picked.Clear();
            _picked.AddRange(options);
            OwnAnswer = string.IsNullOrEmpty(ownAnswer) ? null : ownAnswer;

            ShowAnswered(string.Join(", ", OwnAnswer is null ? options : options.Concat(new[] { OwnAnswer })), _picked, OwnAnswer);
            return this;
        }

        private void ShowAnswered(string answer, List<string> picked, string own)
        {
            _answer     = answer;
            _isAnswered = true;
            InnerElement.classList.add("tss-questionnaire-answered");
            _ownContainer.style.display = "none";

            foreach (var (value, btn) in _optionButtons)
            {
                btn.disabled = true;
                ((HTMLElement)btn).UpdateClassIf(picked.Contains(value), "tss-questionnaire-option-selected");
            }

            _answeredBadge.innerText     = own ?? string.Empty;
            _answeredBadge.style.display = own is null ? "none" : "block";
        }

        /// <summary>
        /// Clears the selected answer and re-enables the option buttons.
        /// </summary>
        public Questionnaire ClearAnswer()
        {
            _answer     = null;
            _isAnswered = false;
            _picked.Clear();
            OwnAnswer   = null;
            InnerElement.classList.remove("tss-questionnaire-answered");
            _answeredBadge.style.display = "none";

            foreach (var (_, btn) in _optionButtons)
            {
                btn.disabled = false;
                btn.classList.remove("tss-questionnaire-option-selected", "tss-questionnaire-option-picked");
                if (_multiple) btn.setAttribute("aria-pressed", "false");
            }

            if (_ownInput is object) _ownInput.value = string.Empty;
            BuildOwnRow();
            Touch();

            return this;
        }

        /// <summary>
        /// Registers a callback invoked when the user answers: picks an option, or sends several or their own words.
        /// The callback is not invoked when the answer is set
        /// programmatically via <see cref="SetAnswer"/>.
        /// </summary>
        public Questionnaire OnAnswered(Action<Questionnaire> onAnswered)
        {
            _onAnswered += onAnswered;
            return this;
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
