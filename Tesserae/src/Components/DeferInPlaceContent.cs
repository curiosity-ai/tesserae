using static Transpose.Core.dom;
using static Tesserae.UI;

namespace Tesserae
{
    /// <summary>
    /// What a <see cref="IDefer"/> in place mode (<see cref="IDeferExtensions.InPlace{T}"/>) draws with: a
    /// <see cref="DeltaComponent"/> that the first result is put in, and every later result is reconciled into.
    /// Shared by <see cref="DeferedComponent"/> and <see cref="DeferedComponentWithProgress"/>.
    /// </summary>
    [Transpose.Name("tss.DIPC")]
    internal sealed class DeferInPlaceContent
    {
        private readonly bool           _animated;
        private          DeltaComponent _delta;

        internal DeferInPlaceContent(bool animated)
        {
            _animated = animated;
        }

        /// <summary>
        /// Whether the container is showing a result this can reconcile the next one into. While it is,
        /// a refresh leaves it on screen instead of swapping in the loading message.
        /// </summary>
        internal bool IsShowingContentIn(HTMLElement container) => _delta is object && _delta.Render().parentNode == container;

        /// <summary>
        /// Puts <paramref name="content"/> on screen: patched into what is there when it can be, otherwise
        /// (the first result, or the one after a loading message or an error) in place of the container's children.
        /// </summary>
        internal void Show(HTMLElement container, IComponent content)
        {
            if (IsShowingContentIn(container))
            {
                _delta.ReplaceContent(content);
                return;
            }

            _delta = new DeltaComponent(content);

            if (_animated) _delta.Animated();

            ClearChildren(container);
            container.appendChild(_delta.Render());
        }

        /// <summary>
        /// Forgets the content on screen, for a result that is not drawn through <see cref="Show"/> (an error or
        /// no component at all), so the next result starts over instead of patching what is no longer there.
        /// </summary>
        internal void Forget() => _delta = null;
    }
}
