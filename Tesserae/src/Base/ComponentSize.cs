namespace Tesserae
{
    /// <summary>
    /// How large a component is drawn, in the one set of words every component with preset sizes understands. A component that
    /// lacks a step draws the nearest one it has. Text has its own, finer scale: <see cref="TextSize"/>.
    /// </summary>
    [Transpose.Name("tss.ComponentSize")]
    public enum ComponentSize
    {
        /// <summary>The smallest step, for a dense row.</summary>
        XSmall,

        /// <summary>Smaller than usual.</summary>
        Small,

        /// <summary>The middle step.</summary>
        Medium,

        /// <summary>Larger than usual.</summary>
        Large,

        /// <summary>The largest step.</summary>
        XLarge
    }
}
