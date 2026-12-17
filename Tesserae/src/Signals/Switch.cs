using System;
using System.Collections.Generic;
using Transpose.Signals;
using static Tesserae.UI;
using static Transpose.Core.dom;
using Sig = Transpose.Signals.Signals;

namespace Tesserae.Signals
{
    /// <summary>
    /// The element behind <see cref="UI.Switch{TKey}(Func{TKey}, Func{TKey, IComponent}, IEqualityComparer{TKey})"/>
    /// and <see cref="UI.Show(Func{bool}, Func{IComponent}, Func{IComponent})"/>: content chosen by a key. Only the
    /// key is tracked. The content is built without tracking, so a value read while building it never builds it
    /// again; it is built again only when the key changes. Each build is owned by the switch, so the previous
    /// content's bindings stop when it is replaced.
    /// </summary>
    [Transpose.Name("tss.SigSwitch")]
    public sealed class Switch<TKey> : ComponentBase<Switch<TKey>, HTMLElement>
    {
        private HTMLElement _shown;

        internal Switch(Func<TKey> key, Func<TKey, IComponent> build, IEqualityComparer<TKey> comparer, string name)
        {
            if (key is null)   throw new ArgumentNullException(nameof(key));
            if (build is null) throw new ArgumentNullException(nameof(build));
            InnerElement = Div(Att("tss-switch"));
            this.Scoped(_ =>
            {
                // The computed holds the key and notifies only when it changes by the comparer.
                var current = new Computed<TKey>(key, comparer, name: name + " key");
                new Watch(() =>
                {
                    var k = current.Value;
                    // The watch owns what the build creates and disposes it before it runs again.
                    Display(Sig.Untrack(() => build(k)));
                }, name: name);
            });
        }

        private void Display(IComponent content)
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
