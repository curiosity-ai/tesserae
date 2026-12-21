using Transpose;
using System;
using static Transpose.Core.dom;
using static Tesserae.UI;
using static TNT.T;

namespace Tesserae
{
    /// <summary>
    /// A horizontal progress bar with optional label and either determinate or indeterminate state.
    /// </summary>
    [Transpose.Name("tss.ProgressIndicator")]
    public class ProgressIndicator : IComponent, IHasForegroundColor
    {
        private readonly HTMLElement InnerElement;
        private readonly HTMLElement BarElement;

        /// <summary>
        /// Gets or sets the CSS color (foreground) of the component.
        /// </summary>
        public string Foreground
        {
            get => BarElement.style.background;
            set
            {
                if (BarElement.classList.contains("tss-progressindicator-bar-indeterminate"))
                {
                    BarElement.style.background = $"linear-gradient(to right, var(--tss-progress-background-color) 0%, {value} 50%, var(--tss-progress-background-color) 100%)";
                }
                else
                {
                    BarElement.style.background = value;
                }
            }
        }

        /// <summary>
        /// Initializes a new instance of this class.
        /// </summary>
        public ProgressIndicator()
        {
            BarElement   = Div(Att("tss-progressindicator-bar"));
            InnerElement = Div(Att("tss-progressindicator", role: "progressbar", ariaLabel: "Progress".t()), BarElement);
            InnerElement.setAttribute("aria-valuemin", "0");
            InnerElement.setAttribute("aria-valuemax", "100");
            InnerElement.setAttribute("aria-valuenow", "0");
        }

        /// <summary>
        /// Fills the bar to <paramref name="position"/> out of <paramref name="total"/>. The total has to be more than 0.
        /// </summary>
        public ProgressIndicator Progress(int position, int total) => Progress(total > 0 ? 100f * position / total : 0f);

        /// <summary>
        /// Fills the bar to a percentage from 0 to 100, not a fraction. Values outside that range are clamped.
        /// </summary>
        public ProgressIndicator Progress(float percent)
        {
            if (!BarElement.classList.contains("tss-progressindicator-bar"))
            {
                BarElement.classList.add("tss-progressindicator-bar");
                BarElement.classList.remove("tss-progressindicator-bar-indeterminate");
            }
            percent                = Math.Max(0f, Math.Min(100f, percent));
            BarElement.style.width = $"{percent}%";
            InnerElement.setAttribute("aria-valuenow", Math.Round(percent).ToString());
            return this;
        }

        /// <summary>
        /// Runs a moving band across the bar, for work whose length is not known. <c>Progress</c> goes back to a filled bar.
        /// </summary>
        public ProgressIndicator Indeterminated()
        {
            if (!BarElement.classList.contains("tss-progressindicator-bar-indeterminate"))
            {
                BarElement.classList.remove("tss-progressindicator-bar");
                BarElement.classList.add("tss-progressindicator-bar-indeterminate");
            }
            BarElement.style.width = "100%";
            InnerElement.removeAttribute("aria-valuenow"); //How far along is not known, which is what its absence says
            return this;
        }

        /// <summary>
        /// Paints the bar with the AI gradient - a model working through something, determinate or not.
        /// </summary>
        /// <param name="strongEffect">Asks for the louder form of the AI styling. A custom theme that tones the AI
        /// look down (e.g. Tesserae.Themes.Curiosity) brings more of it back for this element; the default theme
        /// draws both forms the same today. Sets the <c>tss-ai-strong</c> class.</param>
        public ProgressIndicator AI(bool value = true, bool strongEffect = false)
        {
            InnerElement.UpdateClassIf(value, "tss-ai");
            InnerElement.UpdateClassIf(value && strongEffect, "tss-ai-strong");
            return this;
        }

        /// <summary>
        /// Renders the component's root HTML element.
        /// </summary>
        public HTMLElement Render()
        {
            return InnerElement;
        }
    }
}