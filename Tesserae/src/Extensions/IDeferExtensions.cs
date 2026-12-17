using System;

namespace Tesserae
{
    /// <summary>
    /// Implemented by the toolkit's own <see cref="IDefer"/> components, which can update in place.
    /// </summary>
    [Transpose.Name("tss.IDeferInPlace")]
    internal interface IDeferInPlace
    {
        void UpdateInPlace(bool animated);
    }

    /// <summary>
    /// Fluent configuration for <see cref="IDefer"/>.
    /// </summary>
    [Transpose.Name("tss.IDeferExtensions")]
    public static class IDeferExtensions
    {
        /// <summary>
        /// Updates the deferred content in place on every refresh after the first, the way a
        /// <see cref="DeltaComponent"/> does: the new result is reconciled into the elements already on screen,
        /// so what did not change keeps its DOM, scroll position, focus and selection, and the loading message is
        /// not shown again while the next result is on its way. The first load still shows the loading message.
        /// </summary>
        /// <param name="defer">A component created by <c>UI.Defer</c>, <c>UI.DeferSync</c> or <c>UI.DeferWithProgress</c>.</param>
        /// <param name="animated">Fade in what the update adds, as <see cref="DeltaComponent.Animated"/> does.</param>
        public static T InPlace<T>(this T defer, bool animated = false) where T : IDefer
        {
            if (defer is IDeferInPlace inPlace)
            {
                inPlace.UpdateInPlace(animated);
                return defer;
            }

            throw new NotSupportedException("InPlace() applies to the components UI.Defer, UI.DeferSync and UI.DeferWithProgress create, not to " + defer.GetType().FullName + ".");
        }
    }
}
