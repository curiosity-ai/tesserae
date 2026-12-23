namespace Tesserae
{
    /// <summary>
    /// Finds the invisible Unicode marks that reorder the letters around them (the embeddings, overrides and isolates,
    /// U+202A to U+202E and U+2066 to U+2069). With one, a name or a command can be shown as another: <c>report</c>,
    /// U+202E, <c>fdp.exe</c> reads "reportexe.pdf". <see cref="ToolCall"/>, <see cref="Questionnaire"/>,
    /// <see cref="AttentionCard"/> and <see cref="SchemaForm"/> already write them out.
    /// </summary>
    [Transpose.Name("tss.TextDirectionMarks")]
    public static class TextDirectionMarks
    {
        /// <summary>
        /// The text with each such mark written out as <c>&lt;U+202E&gt;</c> instead of obeyed. Use it for text someone else wrote
        /// (an agent, a tool, a file name) wherever the reader decides on it. Any other text comes back as it is.
        /// </summary>
        public static string Reveal(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;

            return Transpose.Script.Write<string>("{0}.replace(/[\\u202A-\\u202E\\u2066-\\u2069]/g, function (c) { return '<U+' + c.charCodeAt(0).toString(16).toUpperCase() + '>'; })", text);
        }

        /// <summary>Whether the text holds a mark that <see cref="Reveal"/> would write out.</summary>
        public static bool IsIn(string text) => !string.IsNullOrEmpty(text) && Transpose.Script.Write<bool>("/[\\u202A-\\u202E\\u2066-\\u2069]/.test({0})", text);
    }
}
