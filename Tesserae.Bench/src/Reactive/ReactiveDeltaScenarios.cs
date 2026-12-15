using Transpose;
using Tesserae;
using static Tesserae.UI;

namespace Tesserae.Bench
{
    internal static class ReactiveDeltaScenarios
    {
        private static DeltaComponent _delta;

        [Ready]
        public static void Register()
        {
            ReactiveScenarios.Register("delta-setup", Setup);
            ReactiveScenarios.Register("delta-patch", () => _delta.ReplaceContent(TextBlock("streamed text, and more")));
            ReactiveScenarios.Register("delta-swap",  () => _delta.ReplaceContent(Button("Now a button")));
        }

        private static void Setup()
        {
            _delta = new DeltaComponent(TextBlock("streamed text"));

            ReactiveScenarios.Host().appendChild(_delta.Render());
        }
    }
}
