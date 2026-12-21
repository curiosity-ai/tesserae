using System;
using static Tesserae.UI;

namespace Tesserae
{

    /// <summary>
    /// A modal that shows a progress bar while a long-running operation completes, with optional cancel button.
    /// </summary>
    [Transpose.Name("tss.ProgressModal")]
    public class ProgressModal
    {
        private readonly Modal             _modalHost;
        private readonly Raw               _titleHost;
        private readonly Raw               _messageHost;
        private readonly Raw               _progressHost;
        private readonly Raw               _footerHost;
        private readonly ProgressIndicator _progressIndicator;
        private readonly Spinner           _spinner;
        private          bool              _isSpinner = true;

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public ProgressModal()
        {
            _titleHost    = Raw().WS();
            _messageHost  = Raw().WS();
            _footerHost   = Raw().WS();
            _progressHost = Raw();
            _spinner      = Spinner().Large().Margin(8.px());
            _progressHost.Content(_spinner);
            _progressIndicator = ProgressIndicator();
            _isSpinner         = true;

            _modalHost = Modal().Blocking().NoLightDismiss().HideCloseButton().CenterContent()
               .Content(Stack()
                   .AlignCenter()
                   .WS()
                   .Children(_titleHost, _progressHost, _messageHost, _footerHost));

            _modalHost.StylingContainer.classList.add("tss-progressmodal");

        }

        /// <summary>
        /// Shows the component.
        /// </summary>
        public ProgressModal Show()
        {
            _modalHost.Show();
            return this;
        }


        /// <summary>
        /// Returns the content for placing inside the page, instead of opening it as a modal over it.
        /// </summary>
        public IComponent ShowEmbedded()
        {
            return _modalHost.ShowEmbedded();
        }

        /// <summary>
        /// Hides the component.
        /// </summary>
        public ProgressModal Hide()
        {
            _modalHost.Hide();
            return this;
        }

        /// <summary>
        /// Sets the line under the progress. Call it again to report the current step.
        /// </summary>
        public ProgressModal Message(string message)
        {
            _messageHost.Content(TextBlock(message).Class("tss-progressmodal-message"));
            return this;
        }

        /// <summary>
        /// Shows a component under the progress, replacing the previous message.
        /// </summary>
        public ProgressModal Message(IComponent message)
        {
            _messageHost.Content(message);
            return this;
        }

        /// <summary>
        /// Sets the heading above the progress.
        /// </summary>
        public ProgressModal Title(string title)
        {
            _titleHost.Content(TextBlock(title).Class("tss-progressmodal-title").SemiBold().Primary().PaddingTop(16.px()).PaddingBottom(8.px()));
            return this;
        }

        /// <summary>
        /// Uses a component as the heading above the progress.
        /// </summary>
        public ProgressModal Title(IComponent title)
        {
            _titleHost.Content(title);
            return this;
        }

        /// <summary>
        /// Shows a progress bar filled to a percentage from 0 to 100, in place of the spinner.
        /// </summary>
        public ProgressModal Progress(float percent)
        {
            if (_isSpinner)
            {
                _progressHost.Content(_progressIndicator);
                _isSpinner = false;
            }
            _progressIndicator.Progress(percent);
            return this;
        }

        /// <summary>
        /// Shows a progress bar filled to <paramref name="position"/> out of <paramref name="total"/>, in place of the spinner.
        /// The total has to be more than 0.
        /// </summary>
        public ProgressModal Progress(int position, int total) => Progress(total > 0 ? 100f * position / total : 0f);

        /// <summary>
        /// Shows a progress bar with a moving band, in place of the spinner, for work whose length is not known.
        /// </summary>
        public ProgressModal ProgressIndeterminated()
        {
            if (_isSpinner)
            {
                _progressHost.Content(_progressIndicator);
                _isSpinner = false;
            }
            _progressIndicator.Indeterminated();
            return this;
        }

        /// <summary>
        /// Shows the spinner, which is what the modal starts with, in place of the progress bar.
        /// </summary>
        public ProgressModal ProgressSpin()
        {
            if (!_isSpinner)
            {
                _progressHost.Content(_spinner);
                _isSpinner = true;
            }
            return this;
        }

        /// <summary>
        /// Returns the component configured with the given cancel.
        /// </summary>
        public ProgressModal WithCancel(Action<Button> onCancel, Action<Button> btnCancel = null)
        {
            var button = Button().SetText("Cancel").SetIcon(UIcons.Cross).Danger();
            btnCancel?.Invoke(button);
            button.OnClick((b, __) => onCancel(b));
            _footerHost.PaddingTop(16.px()).Content(button.AlignCenter());
            return this;
        }
    }
}