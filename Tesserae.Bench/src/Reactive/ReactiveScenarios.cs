using System;
using Transpose;
using Tesserae;
using static Transpose.Core.dom;

namespace Tesserae.Bench
{
    /// <summary>
    /// The steps <c>playwright/reactive-stats-test.js</c> runs: small, fixed pieces of reactive work, each doing a
    /// known number of writes and replacements, so the test can say exactly what <see cref="ReactiveStats"/> must
    /// report. The page calls one as <c>window.__benchReactive(step)</c>. Nothing here runs unless the test asks.
    /// </summary>
    /// <remarks>
    /// Each area keeps its steps in a file of its own beside this one and registers them from a <c>[Ready]</c>
    /// method, so adding an area adds a file and edits none.
    /// </remarks>
    internal static class ReactiveScenarios
    {
        private static HTMLElement _host;

        /// <summary>Makes <paramref name="run"/> the step called <paramref name="step"/>.</summary>
        public static void Register(string step, Action run)
        {
            // The areas register in no particular order, so whichever comes first makes the table and the entry point.
            Script.Write(@"
                var steps = window.__benchReactiveSteps = window.__benchReactiveSteps || {};
                steps[{0}] = {1};
                window.__benchReactive = window.__benchReactive || function (name) {
                    if (!steps[name]) throw new Error('Unknown reactive scenario step: ' + name);
                    steps[name]();
                };", step, run);
        }

        /// <summary>Puts <paramref name="component"/> in the document, out of sight: a Defer starts when it is mounted.</summary>
        public static void Mount(IComponent component, string id)
        {
            var element = component.Render();

            element.id = id;
            Host().appendChild(element);
        }

        public static HTMLElement Host()
        {
            if (_host == null)
            {
                _host                = document.createElement("div");
                _host.id             = "bench-reactive-host";
                _host.style.position = "absolute";
                _host.style.left     = "-10000px";
                document.body.appendChild(_host);
            }

            return _host;
        }
    }
}
