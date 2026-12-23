using Transpose;
using static Transpose.Core.dom;
using static Tesserae.UI;
using System;
using System.Threading.Tasks;

namespace Tesserae
{
    /// <summary>
    /// A button variant that shows a "saving…" spinner while an async save operation is in progress, closing into a
    /// check when it is saved or an x on error.
    /// </summary>
    [Name("tss.SaveButton")]
    public class SaveButton : IComponent
    {
        private Button _button;
        private string _textSave = "Save";
        private string _textSaveHover = null;
        private string _textVerifying = "Verifying...";
        private string _textSaving = "Saving...";
        private string _textSaved = "Saved";
        private string _textError = "Error";
        private UIcons _iconSave = UIcons.Disk;
        private UIcons _iconSaveHover = UIcons.Disk;
        private State _state;
        private string _message; // Of the current state, which hovering draws again
        private int _stateVersion;
        private bool _hovering;
        private bool _pendingPrimary = true;

        // The visible face (icon or spinner, then the label) shares a grid cell with a hidden sizer that always
        // shows the Verifying label. Only the sizer counts towards the width (see tss.button.css), so the button
        // keeps one width across every state and any label wider than "Verifying..." is ellipsized.
        private readonly HTMLElement _icon       = I(Att());
        private readonly HTMLElement _spinnerBox = Tesserae.Button.CreateSpinRing("tss-btn-spin-ring-live");
        private readonly HTMLElement _label      = Span(Att());
        private readonly HTMLElement _sizerLabel = Span(Att());

        public enum State
        {
            NothingToSave,
            PendingSave,
            Verifying,
            Saving,
            Saved,
            Error,
        }

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public SaveButton()
        {
            _button = Button().MinWidth(100.px());
            var element = _button.Render();
            element.classList.add("tss-savebtn");
            var sizer   = Span(Att("tss-savebtn-face tss-savebtn-sizer"), Tesserae.Button.CreateSpinRing("tss-btn-spin-ring-live"), _sizerLabel);
            sizer.setAttribute("aria-hidden", "true");
            element.appendChild(Span(Att("tss-savebtn-faces"), sizer, Span(Att("tss-savebtn-face"), _icon, _spinnerBox, _label)));
            element.addEventListener("mouseenter", (e) =>
            {
                if (_state == State.PendingSave && !string.IsNullOrEmpty(_textSaveHover))
                {
                    _hovering = true;
                    SetState(_state, _message);
                }
            });

            element.addEventListener("mouseleave", (e) =>
            {
                if (_state == State.PendingSave)
                {
                    _hovering = false;
                    SetState(_state, _message);
                }
            });

            // The outcome's last stroke is drawn: stop the ring (tss.button.css), or its orbit would turn unseen for as
            // long as the outcome shows, and the outcome would draw again whenever the button is hidden and shown.
            _spinnerBox.addEventListener("animationend", (e) =>
            {
                var mark = e.target.As<HTMLElement>().classList;
                if (mark.contains("tss-btn-spin-check") || mark.contains("tss-btn-spin-x2")) _spinnerBox.classList.add("tss-btn-spin-ring-done");
            });
            SetState(State.NothingToSave);
        }

        /// <summary>
        /// Changes the label of each state and the icons shown while there is something to save. A null text keeps the current
        /// label, but the icons and <paramref name="pendingPrimary"/> are always set.
        /// </summary>
        public SaveButton Configure(string save = null, string verifying = null, string saving = null, string saved = null, string error = null, string saveHover = null, UIcons saveIcon = UIcons.Disk, UIcons saveHoverIcon = UIcons.Disk, bool pendingPrimary = true)
        {
            if (save != null) _textSave = save;
            if (verifying != null) _textVerifying = verifying;
            if (saving != null) _textSaving = saving;
            if (saved != null) _textSaved = saved;
            if (error != null) _textError = error;
            if (saveHover != null) _textSaveHover = saveHover;

            if(string.IsNullOrEmpty(_textSaveHover))  _textSaveHover = save;
            
            _pendingPrimary = pendingPrimary;
            _iconSave = saveIcon;
            _iconSaveHover = saveHoverIcon;

            SetState(_state, _message);

            return this;
        }

        /// <summary>
        /// Sets the state of the component.
        /// </summary>
        public SaveButton SetState(State state, string message = null)
        {
            if (_state != state) _spinnerBox.classList.remove("tss-btn-spin-ring-done");
            _state   = state;
            _message = message;
            _stateVersion++;
            _sizerLabel.innerText = _textVerifying ?? "";

            // Reset base styles
            _button.IsPrimary = false;
            _button.IsSuccess = false;
            _button.IsDanger = false;
            _button.IsEnabled = state != State.NothingToSave; // Default to enabled
            _button.RemoveTooltip();

            UIcons? icon = null;
            string  text;

            switch (state)
            {
                case State.NothingToSave:
                case State.PendingSave:
                    _button.IsPrimary = _pendingPrimary;
                    icon = _hovering ? _iconSaveHover : _iconSave;
                    text = message ?? (_hovering ? _textSaveHover : _textSave);
                    break;
                case State.Verifying:
                    _button.IsPrimary = true;
                    _button.IsEnabled = false;
                    text = message ?? _textVerifying;
                    break;
                case State.Saving:
                    _button.IsSuccess = true;
                    _button.IsEnabled = false;
                    text = message ?? _textSaving;
                    break;
                case State.Saved:
                    _button.IsSuccess = true;
                    text = message ?? _textSaved;
                    break;
                default:
                    _button.IsDanger = true;
                    text = _textError;
                    if (!string.IsNullOrEmpty(message))
                    {
                        _button.Tooltip(message);
                    }
                    break;
            }

            if (icon.HasValue)
            {
                _icon.className = $"{Tesserae.Icon.Transform(icon.Value, UIconsWeight.Regular)} {TextSize.Small}";
            }

            _icon.style.display       = icon.HasValue ? "" : "none";
            _spinnerBox.style.display = icon.HasValue ? "none" : "";
            // Saved and Error keep the ring: it closes into a full circle around a check or an x, as Button's outcome does.
            _spinnerBox.UpdateClassIf(state == State.Saving, "tss-btn-spin-ring-success");
            _spinnerBox.UpdateClassIf(state == State.Saved || state == State.Error, "tss-btn-spin-ring-resolved");
            _spinnerBox.UpdateClassIf(state == State.Saved, "tss-btn-spin-ring-check");
            _spinnerBox.UpdateClassIf(state == State.Error, "tss-btn-spin-ring-x");
            _label.innerText          = text ?? "";

            return this;
        }

        
        /// <summary>
        /// Disables the button: there are no changes to save. This is the state it starts in. <paramref name="message"/> replaces
        /// the label.
        /// </summary>
        public SaveButton NothingToSave(string message = null) => SetState(State.NothingToSave, message);
        /// <summary>
        /// Enables the button: there are changes to save. Only in this state does a click run the <c>OnClick</c> callback.
        /// <paramref name="message"/> replaces the label.
        /// </summary>
        public SaveButton Pending(string message = null) => SetState(State.PendingSave, message);
        /// <summary>
        /// Disables the button and shows a spinner while the changes are checked. <paramref name="message"/> replaces the label.
        /// </summary>
        public SaveButton Verifying(string message = null) => SetState(State.Verifying, message);
        /// <summary>
        /// Disables the button and shows a spinner in the success colour while saving. <paramref name="message"/> replaces the
        /// label.
        /// </summary>
        public SaveButton Saving(string message = null) => SetState(State.Saving, message);
        /// <summary>
        /// Shows a check mark in the success colour until the next state is set. <paramref name="message"/> replaces the label.
        /// </summary>
        public SaveButton Saved(string message = null) => SetState(State.Saved, message);
        /// <summary>
        /// Shows an x in the danger colour, with <paramref name="message"/> as a tooltip.
        /// </summary>
        public SaveButton Error(string message = null) => SetState(State.Error, message);


        /// <summary>
        /// Registers a callback invoked when the click event fires.
        /// </summary>
        public SaveButton OnClick(Action action)
        {
            _button.OnClick(() =>
            {
                if (_state != State.PendingSave) return;
                action();
            });
            return this;
        }

        /// <summary>
        /// Registers a callback invoked when the click spin while event fires.
        /// </summary>
        public SaveButton OnClickSpinWhile(Func<Task> actionAsync) => OnClickSpinWhile(actionAsync, null, null);

        /// <summary>
        /// Shows the verifying state while <paramref name="action"/> runs, then the state it returns. On an exception it calls
        /// <paramref name="onError"/> or, without one, shows the error state and a toast.
        /// </summary>
        public async Task<State> VerifyingWhile(Func<Task<State>> action, string text = null, Action<SaveButton, Exception> onError = null)
        {
            SetState(State.Verifying, text);
            try
            {
                var result = await action();
                SetState(result);
                return result;
            }
            catch (Exception e)
            {
                if (onError != null)
                {
                    onError(this, e);
                }
                else
                {
                    SetState(State.Error);
                    Toast().Error(e.Message);
                }
                return State.Error;
            }
        }

        /// <summary>
        /// Registers a callback invoked when the click spin while event fires.
        /// </summary>
        public SaveButton OnClickSpinWhile(Func<Task> action, string text = null, Action<SaveButton, Exception> onError = null)
        {
            // Not Button.OnClickSpinWhile: the saving state is this button's own face (ring and label), not the
            // button's overlay spinner, and the action decides the state it ends in.
            _button.OnClick((_, e) =>
            {
                StopEvent(e);

                if (_state != State.PendingSave) return;

                Task.Run(async () =>
                {
                    SetState(State.Saving, text);
                    var version = _stateVersion;

                    try
                    {
                        await action();
                    }
                    catch (Exception ex)
                    {
                        if (onError is object)
                        {
                            onError(this, ex);
                        }
                        else
                        {
                            SetState(State.Error);
                            Toast().Error(ex.Message);
                        }
                        throw;
                    }

                    // The action set no state of its own: return to PendingSave, as UndoSpinner used to.
                    if (_stateVersion == version)
                    {
                        SetState(State.PendingSave);
                    }
                }).FireAndForget();
            });
            return this;
        }

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public HTMLElement Render() => _button.Render();
    }
}
