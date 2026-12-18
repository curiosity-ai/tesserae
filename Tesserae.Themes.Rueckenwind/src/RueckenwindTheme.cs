namespace Tesserae.Themes.Rueckenwind
{
    /// <summary>
    /// A Tesserae custom theme in the look of a utility-first CSS web application (Rückenwind is German for
    /// "tailwind"): Inter, a cool gray ramp, one indigo accent, inputs drawn with an inset 1px ring that turns into a
    /// 2px indigo ring on focus, rounded-md corners, soft two-layer shadows, white cards on a gray-50 page edge and
    /// pill badges tinted with a ring of their own colour. Dark mode is the gray-900 canvas with white/5 surfaces and
    /// white/10 rings.
    ///
    /// <para>
    /// Activate it through <see cref="UI.Theme.SetCustomTheme(ICustomTheme)"/>:
    /// </para>
    /// <code>
    /// await UI.Theme.SetCustomTheme(RueckenwindTheme.Instance);
    /// </code>
    /// <para>
    /// Every rule is scoped under <see cref="RootClass"/> on <c>document.body</c>, light and dark.
    /// </para>
    /// </summary>
    public sealed class RueckenwindTheme : CustomTheme
    {
        /// <summary>The class this theme puts on <c>document.body</c> while it is active.</summary>
        public const string RootClass = "tss-theme-rueckenwind";

        /// <summary>
        /// Where the combined stylesheet lands in the application's output: the resource group
        /// <c>tss-theme-rueckenwind.css</c> in this package's <c>tps.json</c>, written to <c>assets/css</c>
        /// and not linked from <c>index.html</c> (<c>"load": false</c>).
        /// </summary>
        public const string StylesheetUrl = "assets/css/tss-theme-rueckenwind.css";

        private static RueckenwindTheme _instance;

        /// <summary>The one instance: a theme is a switch on the body, so there is nothing to have two of.</summary>
        public static RueckenwindTheme Instance => _instance ?? (_instance = new RueckenwindTheme());

        private RueckenwindTheme() : base("Rückenwind", RootClass, StylesheetUrl) { }
    }
}
