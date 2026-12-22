using System;
using System.Linq;
using System.Threading.Tasks;
using static Transpose.Core.dom;
using static Tesserae.UI;
using static TNT.T;

namespace Tesserae
{
    /// <summary>
    /// A modal dialog with a title, body and configurable action buttons (OK / Cancel / custom).
    /// </summary>
    [Transpose.Name("tss.Dialog")]
    public sealed class Dialog : IRoutableLayer
    {
        private static readonly Random RNG = new Random();

        private readonly Modal _modal;
        private readonly string _scope;
        private readonly bool _centerContent;

        // The answers the current showing takes: from the keyboard, and when it is dismissed without one of its buttons
        private Action _onEnter;
        private Button _enterButton;
        private bool   _submitOnEnter;
        private Action _onEscape;
        private Action _onDismissed;
        private string _scopeBeforeShow;
        private double _listenTimeout;

        private readonly Action<Event> _onKeyDown;

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public Dialog(IComponent content = null, IComponent title = null, bool centerContent = true)
        {
            _modal = Modal().HideCloseButton().NoLightDismiss().Blocking();

            if (centerContent)
            {
                _modal.CenterContent();

                if (title is TextBlock tb)
                    tb.TextCenter();
            }

            _centerContent = centerContent;

            _modal.SetHeader(title);
            _modal.Content = content;
            _modal.StylingContainer.classList.add("tss-dialog");

            _scope = $"dialog-{RNG.Next()}";

            _onKeyDown = OnKeyDown;

            _modal.OnShow(_ => OnShown());
            _modal.OnHide(_ => OnHidden());
        }

        /// <summary>
        /// Gets or sets a value indicating whether the component can be dragged by the user.
        /// </summary>
        public bool IsDraggable
        {
            get => _modal.IsDraggable;
            set => _modal.IsDraggable = value;
        }

        /// <summary>
        /// Gets or sets a value indicating whether the component uses the dark colour theme.
        /// </summary>
        public bool IsDark
        {
            get => _modal.IsDark;
            set => _modal.IsDark = value;
        }

        /// <summary>
        /// Uses a component as the dialog's title.
        /// </summary>
        public Dialog Title(IComponent title)
        {
            _modal.SetHeader(title);
            return this;
        }

        /// <summary>
        /// Sets the content rendered inside the surface.
        /// </summary>
        public Dialog Content(IComponent content)
        {
            _modal.Content(content);
            return this;
        }

        /// <summary>
        /// Adds the given components to the dialog's command row.
        /// </summary>
        public Dialog Commands(params IComponent[] content)
        {
            // First given is the one at the right end. The order is turned around here rather than by a reversed row, so
            // Tab walks the buttons the way they read.
            _modal.SetFooter(ButtonRow(content.Reverse().ToArray()));
            return this;
        }

        /// <summary>
        /// Applies the dark colour scheme to the component.
        /// </summary>
        public Dialog Dark()
        {
            IsDark = true;
            return this;
        }

        /// <summary>
        /// Dims the page with the light veil, whatever the theme's default is.
        /// </summary>
        public Dialog Light()
        {
            _modal.Light();
            return this;
        }

        /// <summary>
        /// Gets or sets the CSS min-height of the component.
        /// </summary>
        public Dialog MinHeight(UnitSize unitSize)
        {
            _modal.MinHeight(unitSize);
            return this;
        }

        /// <summary>
        /// Gets or sets the CSS height of the component.
        /// </summary>
        public Dialog Height(UnitSize unitSize)
        {
            _modal.Height(unitSize);
            return this;
        }

        /// <summary>
        /// Lets Enter in a single-line field press the dialog's primary button, for a dialog that is one short form. Off
        /// by default, where Enter stays with the field. A text area keeps Enter for its new line, a list or suggestion
        /// that is open takes it for its choice, and a disabled primary button is never pressed. The dialog opens with the
        /// focus in its first field.
        /// </summary>
        public Dialog SubmitOnEnter(bool value = true)
        {
            _submitOnEnter = value;
            return this;
        }

        // The one row every dialog has: its buttons at the right end, in the DOM as on screen
        private static Stack ButtonRow(IComponent[] buttons)
        {
            return HStack().AlignItemsCenter().WS().JustifyContent(ItemJustify.End).Children(buttons);
        }

        /// <summary>
        /// Shows OK button actions on the dialog and wires up the callback.
        /// </summary>
        public void Ok(Action onOk, Func<Button, Button> btnOk = null)
        {
            _modal.LightDismiss();
            ShowWithButtons(enter: onOk, escape: onOk, CreateButton("Ok".t(), onOk, btnOk, isPrimary: true));
        }

        /// <summary>
        /// Shows OK / Cancel button actions on the dialog and wires up the callbacks.
        /// </summary>
        public void OkCancel(Action onOk = null, Action onCancel = null, Func<Button, Button> btnOk = null, Func<Button, Button> btnCancel = null)
        {
            ShowWithButtons(enter: onOk, escape: onCancel,
                CreateButton("Ok".t(),     onOk,     btnOk,     isPrimary: true),
                CreateButton("Cancel".t(), onCancel, btnCancel, isPrimary: false));
        }

        /// <summary>
        /// Shows Yes / No button actions on the dialog and wires up the callbacks.
        /// </summary>
        public void YesNo(Action onYes = null, Action onNo = null, Func<Button, Button> btnYes = null, Func<Button, Button> btnNo = null)
        {
            ShowWithButtons(enter: onYes, escape: onNo,
                CreateButton("Yes".t(), onYes, btnYes, isPrimary: true),
                CreateButton("No".t(),  onNo,  btnNo,  isPrimary: false));
        }

        /// <summary>
        /// Shows Yes / No / Cancel button actions on the dialog and wires up the callbacks.
        /// </summary>
        public void YesNoCancel(Action onYes = null, Action onNo = null, Action onCancel = null, Func<Button, Button> btnYes = null, Func<Button, Button> btnNo = null, Func<Button, Button> btnCancel = null)
        {
            ShowWithButtons(enter: onYes, escape: onCancel,
                CreateButton("Yes".t(),    onYes,    btnYes,    isPrimary: true),
                CreateButton("No".t(),     onNo,     btnNo,     isPrimary: false),
                CreateButton("Cancel".t(), onCancel, btnCancel, isPrimary: false));
        }

        /// <summary>
        /// Shows Retry / Cancel button actions on the dialog and wires up the callbacks.
        /// </summary>
        public void RetryCancel(Action onRetry = null, Action onCancel = null, Func<Button, Button> btnRetry = null, Func<Button, Button> btnCancel = null)
        {
            ShowWithButtons(enter: onRetry, escape: onCancel,
                CreateButton("Retry".t(),  onRetry,  btnRetry,  isPrimary: true),
                CreateButton("Cancel".t(), onCancel, btnCancel, isPrimary: false));
        }

        // Every showing starts from the answers it was given: a dialog can be shown again, and the previous showing's
        // callbacks must not run for this one.
        private void ShowWithButtons(Action enter, Action escape, params Button[] buttons)
        {
            _onEnter     = () => Answer(enter);
            _onEscape    = () => Answer(escape);
            _onDismissed = escape;

            _enterButton = buttons[0]; //The primary one

            _modal.SetFooter(ButtonRow(buttons)).Show();
        }

        private void Answer(Action onClick)
        {
            _onDismissed = null; //Answered, so hiding is not a dismissal
            _modal.Hide();
            onClick?.Invoke();
        }

        /// <summary>
        /// Shows the component.
        /// </summary>
        public void Show() => _modal.Show();

        /// <summary>
        /// Hides the component.
        /// </summary>
        public void Hide(Action onHidden = null) => _modal.Hide(onHidden);

        /// <summary>
        /// Names this dialog in the URL - see <see cref="Layer{T}.RouteAs"/>.
        /// </summary>
        public Dialog RouteAs(string key)
        {
            _modal.RouteAs(key);
            return this;
        }

        bool IRoutableLayer.IsShown                               => ((IRoutableLayer)_modal).IsShown;
        void IRoutableLayer.AssignRoute(string key, string value) => ((IRoutableLayer)_modal).AssignRoute(key, value);
        void IRoutableLayer.OpenFromRoute()                       => ((IRoutableLayer)_modal).OpenFromRoute();
        void IRoutableLayer.CloseFromRoute()                      => ((IRoutableLayer)_modal).CloseFromRoute();

        /// <summary>
        /// Makes the surface draggable.
        /// </summary>
        public Dialog Draggable()
        {
            IsDraggable = true;
            return this;
        }

        /// <summary>
        /// Awaitable variant of <see cref="Ok"/> that resolves with the user's response.
        /// </summary>
        public Task<Response> OkAsync(Func<Button, Button> btnOk = null)
        {
            var tcs = new TaskCompletionSource<Response>();
            Ok(() => tcs.SetResult(Response.Ok), btnOk);
            return tcs.Task;
        }

        /// <summary>
        /// Awaitable variant of <see cref="OkCancel"/> that resolves with the user's response.
        /// </summary>
        public Task<Response> OkCancelAsync(Func<Button, Button> btnOk = null, Func<Button, Button> btnCancel = null)
        {
            var tcs = new TaskCompletionSource<Response>();
            OkCancel(() => tcs.SetResult(Response.Ok), () => tcs.SetResult(Response.Cancel), btnOk, btnCancel);
            return tcs.Task;
        }

        /// <summary>
        /// Awaitable variant of <see cref="YesNo"/> that resolves with the user's response.
        /// </summary>
        public Task<Response> YesNoAsync(Func<Button, Button> btnYes = null, Func<Button, Button> btnNo = null)
        {
            var tcs = new TaskCompletionSource<Response>();
            YesNo(() => tcs.SetResult(Response.Yes), () => tcs.SetResult(Response.No), btnYes, btnNo);
            return tcs.Task;
        }

        /// <summary>
        /// Awaitable variant of <see cref="YesNoCancel"/> that resolves with the user's response.
        /// </summary>
        public Task<Response> YesNoCancelAsync(Func<Button, Button> btnYes = null, Func<Button, Button> btnNo = null, Func<Button, Button> btnCancel = null)
        {
            var tcs = new TaskCompletionSource<Response>();
            YesNoCancel(() => tcs.SetResult(Response.Yes), () => tcs.SetResult(Response.No), () => tcs.SetResult(Response.Cancel), btnYes, btnNo, btnCancel);
            return tcs.Task;
        }

        /// <summary>
        /// Awaitable variant of <see cref="RetryCancel"/> that resolves with the user's response.
        /// </summary>
        public Task<Response> RetryCancelAsync(Func<Button, Button> btnRetry = null, Func<Button, Button> btnCancel = null)
        {
            var tcs = new TaskCompletionSource<Response>();
            RetryCancel(() => tcs.SetResult(Response.Retry), () => tcs.SetResult(Response.Cancel), btnRetry, btnCancel);
            return tcs.Task;
        }

        public enum Response
        {
            Yes,
            No,
            Cancel,
            Ok,
            Retry
        }

        private Button CreateButton(string text, Action onClick, Func<Button, Button> modifier, bool isPrimary)
        {
            var button = Button(text).AlignEnd().OnClick((_, __) => Answer(onClick));

            if (isPrimary)
                button.Primary();

            if (modifier is object)
                button = modifier(button);

            return button;
        }

        private void OnShown()
        {
            _scopeBeforeShow = Hotkeys.GetScope();
            Hotkeys.SetScope(_scope);

            if (_submitOnEnter) FocusFirstField();

            // After the event that opened the dialog is done with: a dialog shown from a keydown handler would
            // otherwise be answered by that same Enter once it bubbles up to the document.
            window.clearTimeout(_listenTimeout);
            _listenTimeout = window.setTimeout(_ => document.addEventListener("keydown", _onKeyDown), 0);
        }

        // A dialog that is one short form is opened to be typed into
        private void FocusFirstField()
        {
            foreach (var input in _modal.StylingContainer.querySelectorAll("input:not([disabled]):not([readonly])"))
            {
                if (!IsSingleLineField(input.As<HTMLElement>())) continue;

                input.As<HTMLElement>().focus();
                return;
            }
        }

        private void OnHidden()
        {
            window.clearTimeout(_listenTimeout);
            document.removeEventListener("keydown", _onKeyDown);

            Hotkeys.DeleteScope(_scope);
            // Back to the scope of whatever is underneath - another dialog, or the application's own
            if (!string.IsNullOrEmpty(_scopeBeforeShow)) Hotkeys.SetScope(_scopeBeforeShow);

            _onEnter     = null;
            _onEscape    = null;
            _enterButton = null;

            var dismissed = _onDismissed;
            _onDismissed = null;
            dismissed?.Invoke();
        }

        private void OnKeyDown(Event ev)
        {
            var e = ev.As<KeyboardEvent>();

            // Nor is a key held down since before the dialog opened an answer to it, or one an input method is using (229)
            if (e.defaultPrevented || e.repeat || e.keyCode == 229) return;

            // Something opened over the dialog (a menu, a dropdown, another dialog) has the keyboard
            if (Layers.IsCovered(_modal.StylingContainer.closest(".tss-layer").As<HTMLElement>())) return;

            var target = e.target.As<HTMLElement>();

            if (e.key == "Enter" && _submitOnEnter && IsSingleLineField(target))
            {
                SubmitFrom(target, e);
                return;
            }

            var answer = e.key == "Escape" ? _onEscape
                : e.key == "Enter" && !KeepsEnter(target) && (_enterButton is null || _enterButton.IsEnabled) ? _onEnter : null;

            if (answer is null) return;

            StopEvent(e);
            answer();
        }

        private void SubmitFrom(HTMLElement field, KeyboardEvent e)
        {
            // Commands(...) are the caller's own buttons, so the primary one is looked up where it is drawn
            var submit = _modal.StylingContainer.querySelector(".tss-modal-footer .tss-btn-primary:not(.tss-disabled):not([disabled])").As<HTMLElement>();

            if (submit is null) return;

            StopEvent(e);

            field.blur(); //A field reports its change as it is left, and the form has to see it before it is submitted
            submit.click();

            // Kept open, because something in it is not right yet: the user goes on typing where they were
            if (_modal.IsVisible && field.isConnected && (document.activeElement is null || document.activeElement == document.body)) field.focus();
        }

        private bool IsSingleLineField(HTMLElement target)
        {
            if (target is null || !_modal.StylingContainer.contains(target) || target.tagName != "INPUT") return false;

            // A field with its list open answers Enter with the list's choice
            if (target.closest("[aria-expanded='true']") is object) return false;

            switch (target.As<HTMLInputElement>().type)
            {
                case "checkbox":
                case "radio":
                case "range":
                case "file":
                case "color":
                case "button":
                case "submit":
                case "reset":
                case "image":
                    return false;
                default:
                    return true;
            }
        }

        // What Enter already means something on: pressing it with Cancel focused is Cancel, never the primary button.
        private bool KeepsEnter(HTMLElement target)
        {
            if (target is null || target == _modal.StylingContainer || !_modal.StylingContainer.contains(target)) return false;

            return target.isContentEditable || target.closest("button, a[href], input, select, textarea, summary, [role='button'], [role='combobox'], [role='listbox'], [role='menuitem'], [role='option']") is object;
        }
    }
}
