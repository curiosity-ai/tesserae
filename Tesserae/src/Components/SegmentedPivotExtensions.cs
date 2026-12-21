using System;

namespace Tesserae
{
    /// <summary>
    /// Fluent extension methods for <see cref="SegmentedPivot"/>.
    /// </summary>
    [Transpose.Name("tss.SegmentedPivotX")]
    public static class SegmentedPivotExtensions
    {
        /// <summary>
        /// Adds a tab. Its content is built when the tab is opened: every time, or once and then kept with
        /// <paramref name="cached"/>. <paramref name="id"/> is what selects it from code.
        /// </summary>
        public static SegmentedPivot SegmentedPivot(this SegmentedPivot pivot, string id, Func<IComponent> titleCreator, Func<IComponent> contentCreator, bool cached = false)
        {
            return pivot.Add(new SegmentedPivot.Tab(id, titleCreator, contentCreator, cached));
        }
    }
}
