using System;
using System.Threading.Tasks;
using static Transpose.Core.dom;
using static Tesserae.UI;
using static TNT.T;

namespace Tesserae
{
    /// <summary>
    /// Copies a text to the clipboard and says whether it worked, in place: the copy glyph turns into a check (or a cross when
    /// the browser refused), and a screen reader is told. Nothing around it moves and no toast is raised.
    /// </summary>
    [Transpose.Name("tss.CopyButton")]
    public sealed class CopyButton : ComponentBase<CopyButton, HTMLElement>
    {
        private const int HOLD_MS = 1500;

        private readonly Button       _button;
        private          Func<string> _value;
        private          string       _what;
        private          Action       _onCopied;
        private          int          _generation;

        /// <summary>Initializes a button that copies <paramref name="value"/>.</summary>
        public CopyButton(string value) : this(() => value) { }

        /// <summary>Initializes a button that copies what <paramref name="value"/> returns at the moment of the click.</summary>
        public CopyButton(Func<string> value)
        {
            _value  = value ?? throw new ArgumentNullException(nameof(value));
            _button = Button().SetIcon(UIcons.Copy).NoBorder().NoBackground().NoWrap().Class("tss-copybutton");

            // A row or a card that opens on click must not open because something in it was copied.
            _button.OnClick((_, e) =>
            {
                if (e is object) StopEvent(e);
                CopyAsync().FireAndForget();
            });

            InnerElement = _button.Render();
            Describe();
        }

        /// <summary>Gets or sets whether the button can be clicked.</summary>
        public bool IsEnabled
        {
            get => _button.IsEnabled;
            set => _button.IsEnabled = value;
        }

        /// <summary>Changes the text the button copies.</summary>
        public CopyButton SetValue(string value) => SetValue(() => value);

        /// <summary>Changes the text the button copies to what <paramref name="value"/> returns at the moment of the click.</summary>
        public CopyButton SetValue(Func<string> value)
        {
            _value = value ?? throw new ArgumentNullException(nameof(value));
            return this;
        }

        /// <summary>
        /// Says what is copied, in the tooltip and to assistive technology: <c>SetLabel("API key")</c> reads "Copy API key".
        /// Give one whenever a page has several copy buttons.
        /// </summary>
        public CopyButton SetLabel(string what)
        {
            _what = what;
            Describe();
            return this;
        }

        /// <summary>Shows a text beside the glyph ("Copy link").</summary>
        public CopyButton SetText(string text)
        {
            _button.SetText(text);
            Describe();
            return this;
        }

        /// <summary>Draws the button as a regular bordered button instead of a bare glyph.</summary>
        public CopyButton Bordered()
        {
            InnerElement.classList.remove("tss-btn-noborder", "tss-btn-nobg");
            return this;
        }

        /// <summary>Disables (or, given <c>false</c>, enables) the button.</summary>
        public CopyButton Disabled(bool value = true)
        {
            IsEnabled = !value;
            return this;
        }

        /// <summary>Registers a callback invoked after the text reached the clipboard. It is not called when the browser refused.</summary>
        public CopyButton OnCopied(Action onCopied)
        {
            _onCopied += onCopied;
            return this;
        }

        /// <summary>Copies the text now, with the same feedback as a click. Browsers only allow it from a user gesture.</summary>
        /// <returns>Whether the text reached the clipboard.</returns>
        public async Task<bool> CopyAsync()
        {
            var copied = await Clipboard.TryCopyAsync(_value() ?? "");

            ShowOutcome(copied);
            LiveAnnouncer.Say(copied ? "Copied".t() : "Could not copy".t());

            if (copied) _onCopied?.Invoke();

            return copied;
        }

        private void ShowOutcome(bool copied)
        {
            var generation = ++_generation;

            _button.SetIcon(copied ? UIcons.Check : UIcons.Cross);
            InnerElement.classList.remove("tss-copybutton-copied", "tss-copybutton-failed");
            InnerElement.classList.add(copied ? "tss-copybutton-copied" : "tss-copybutton-failed");

            window.setTimeout(_ =>
            {
                if (generation != _generation) return; // clicked again: the later click holds it for its own period
                _button.SetIcon(UIcons.Copy);
                InnerElement.classList.remove("tss-copybutton-copied", "tss-copybutton-failed");
            }, HOLD_MS);
        }

        private void Describe()
        {
            var label = string.IsNullOrEmpty(_what) ? "Copy".t() : t($"Copy {_what}");

            _button.RemoveTooltip();

            if (string.IsNullOrEmpty(_button.Text) || !string.IsNullOrEmpty(_what))
            {
                InnerElement.setAttribute("aria-label", label);
                _button.Tooltip(label);
            }
            else
            {
                InnerElement.removeAttribute("aria-label");
            }
        }

        /// <summary>Renders the component's root HTML element.</summary>
        public override HTMLElement Render() => InnerElement;
    }
}
