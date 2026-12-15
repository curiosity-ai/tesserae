namespace Tesserae
{
    /// <summary>
    /// Options of a <c>Defer</c> that are not on <see cref="IDefer"/> itself, which applications also implement.
    /// </summary>
    [Transpose.Name("tss.DeferX")]
    public static class DeferExtensions
    {
        /// <summary>
        /// Makes the content of each refresh start at the top, as if it were shown for the first time. Without it
        /// a Defer puts the scroll positions of the content it replaces back on the new content.
        /// </summary>
        /// <remarks>
        /// For content that is a different thing after a refresh (the next page of a wizard, a form that was
        /// submitted), where the old position means nothing. An <see cref="IDefer"/> that is not one of the
        /// toolkit's own keeps nothing to begin with, and is returned as it is.
        /// </remarks>
        public static IDefer ResetStateOnRefresh(this IDefer defer)
        {
            if (defer is DeferedComponent own) own.ResetStateOnRefresh();

            return defer;
        }
    }
}
