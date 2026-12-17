using System;
using Transpose.Signals;
using static Tesserae.UI;
using static Transpose.Core.dom;

namespace Tesserae.Signals
{
    /// <summary>
    /// The element behind <see cref="UI.Dynamic(Func{IComponent})"/>: content that is built again when a value it
    /// read while it was built changes. Each build runs in its own scope, so the bindings of the previous content
    /// stop when it is replaced. A build that gives back the component already shown changes nothing on the page.
    /// </summary>
    /// <remarks>
    /// Use it only where the <em>shape</em> of the content depends on a value. Where only a text, a class or a
    /// property changes, a binding (<c>TextBlock(() =&gt; ...)</c>, <c>.Bind(...)</c>) updates the element in place
    /// and keeps it, which is cheaper and keeps focus and scroll.
    /// </remarks>
    [Transpose.Name("tss.SigDynamic")]
    public sealed class Dynamic : ComponentBase<Dynamic, HTMLElement>
    {
        private readonly State<int> _version = new State<int>(0, name: "Dynamic.Refresh");
        private          HTMLElement _shown;

        internal Dynamic(Func<IComponent> build, string name)
        {
            if (build is null) throw new ArgumentNullException(nameof(build));
            InnerElement = Div(Att("tss-dynamic"));
            this.Scoped(_ => new Watch(() =>
            {
                var _ = _version.Value;
                Show(build());
            }, name: name));
        }

        /// <summary>Builds the content again, even if no value it read has changed.</summary>
        public Dynamic Refresh()
        {
            _version.Value = _version.Peek() + 1;
            return this;
        }

        private void Show(IComponent content)
        {
            var element = content?.Render();
            if (element == _shown) return;
            _shown = element;
            if (element is null) Transpose.Script.Write("{0}.replaceChildren()", InnerElement);
            else Transpose.Script.Write("{0}.replaceChildren({1})", InnerElement, element);
        }

        /// <inheritdoc />
        public override HTMLElement Render() => InnerElement;
    }
}
