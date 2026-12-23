namespace Tesserae
{
    /// <summary>
    /// Where a piece of work stands - a task, a run, a stage, a tool call - in the one set of words every component that
    /// draws work understands. Each status has a shape of its own as well as a colour (<see cref="WorkStatusMark"/>).
    /// <see cref="WorkStatusExtensions"/> maps it to and from the statuses single components had before it.
    /// </summary>
    [Transpose.Name("tss.WorkStatus")]
    public enum WorkStatus
    {
        /// <summary>Nothing is happening and nothing is planned yet.</summary>
        Idle,

        /// <summary>It will run, and waits for its turn.</summary>
        Queued,

        /// <summary>It runs right now.</summary>
        Running,

        /// <summary>It cannot go on until someone does something: an approval, an answer, a missing file.</summary>
        Blocked,

        /// <summary>It ended badly.</summary>
        Failed,

        /// <summary>It ended well.</summary>
        Done,

        /// <summary>Someone stopped it.</summary>
        Canceled
    }
}
