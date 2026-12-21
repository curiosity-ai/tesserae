namespace Tesserae
{
    /// <summary>
    /// What a component says with its colour, in the one set of words every component understands: <c>.Tone(ComponentTone.Danger)</c>
    /// works on a badge, a message, a banner, a row and a button alike. Use it where the tone comes from data and is
    /// handed to more than one kind of component. A component without a colour of its own for a tone draws the nearest one it has.
    /// </summary>
    [Transpose.Name("tss.ComponentTone")]
    public enum ComponentTone
    {
        /// <summary>No statement: the component's plain look.</summary>
        Neutral,

        /// <summary>The accent colour: the thing to look at.</summary>
        Primary,

        /// <summary>Something to know. Drawn as <see cref="Primary"/> where a component has no colour for it.</summary>
        Info,

        /// <summary>Something that went right.</summary>
        Success,

        /// <summary>Something that needs care but has not failed.</summary>
        Warning,

        /// <summary>Something that failed, or that destroys.</summary>
        Danger
    }
}
