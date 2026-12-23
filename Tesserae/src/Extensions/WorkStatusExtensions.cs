using static TNT.T;
using TNT;

namespace Tesserae
{
    /// <summary>
    /// What a <see cref="WorkStatus"/> is called, looks like, and corresponds to in the components that have a status of their own.
    /// </summary>
    [Transpose.Name("tss.WorkStatusX")]
    public static class WorkStatusExtensions
    {
        /// <summary>The status in a word, translated.</summary>
        public static string ToText(this WorkStatus status)
        {
            switch (status)
            {
                case WorkStatus.Queued:   return "Queued".t();
                case WorkStatus.Running:  return "Running".t();
                case WorkStatus.Blocked:  return "Blocked".t();
                case WorkStatus.Failed:   return "Failed".t();
                case WorkStatus.Done:     return "Done".t();
                case WorkStatus.Canceled: return "Canceled".t();
                default:                  return "Idle".t();
            }
        }

        /// <summary>The icon of the status. A running one is drawn by the toolkit's spinner instead (<see cref="WorkStatusMark"/>).</summary>
        public static UIcons ToIcon(this WorkStatus status)
        {
            switch (status)
            {
                case WorkStatus.Queued:   return UIcons.Clock;
                case WorkStatus.Running:  return UIcons.Spinner;
                case WorkStatus.Blocked:  return UIcons.HandPaper;
                case WorkStatus.Failed:   return UIcons.CrossCircle;
                case WorkStatus.Done:     return UIcons.CheckCircle;
                case WorkStatus.Canceled: return UIcons.Ban;
                default:                  return UIcons.Circle;
            }
        }

        /// <summary>The tone of the status, for a component that takes a <see cref="ComponentTone"/>.</summary>
        public static ComponentTone ToTone(this WorkStatus status)
        {
            switch (status)
            {
                case WorkStatus.Running: return ComponentTone.Primary;
                case WorkStatus.Blocked: return ComponentTone.Warning;
                case WorkStatus.Failed:  return ComponentTone.Danger;
                case WorkStatus.Done:    return ComponentTone.Success;
                default:                 return ComponentTone.Neutral;
            }
        }

        /// <summary>
        /// The class that gives an element <c>--tss-workstatus-color</c>, the colour of the status in the active theme.
        /// </summary>
        public static string ToCssClass(this WorkStatus status) => "tss-workstatus-" + status.ToString().ToLower();

        /// <summary>The status of a <see cref="Plan"/> step as a work status.</summary>
        public static WorkStatus ToWorkStatus(this PlanStatus status)
        {
            switch (status)
            {
                case PlanStatus.Running:   return WorkStatus.Running;
                case PlanStatus.Completed: return WorkStatus.Done;
                case PlanStatus.Failed:    return WorkStatus.Failed;
                case PlanStatus.Canceled:  return WorkStatus.Canceled;
                default:                   return WorkStatus.Queued;
            }
        }

        /// <summary>The status of a <see cref="ToolCall"/> as a work status.</summary>
        public static WorkStatus ToWorkStatus(this ToolCallStatus status)
        {
            switch (status)
            {
                case ToolCallStatus.Running:   return WorkStatus.Running;
                case ToolCallStatus.Succeeded: return WorkStatus.Done;
                case ToolCallStatus.Failed:    return WorkStatus.Failed;
                default:                       return WorkStatus.Idle;
            }
        }

        /// <summary>The state of a <see cref="ConversationList"/> row as a work status.</summary>
        public static WorkStatus ToWorkStatus(this ConversationStateTone tone)
        {
            switch (tone)
            {
                case ConversationStateTone.Running:   return WorkStatus.Running;
                case ConversationStateTone.Attention: return WorkStatus.Blocked;
                case ConversationStateTone.Success:   return WorkStatus.Done;
                case ConversationStateTone.Danger:    return WorkStatus.Failed;
                default:                              return WorkStatus.Idle;
            }
        }

        /// <summary>The checks of a <see cref="CommitList"/> entry as a work status.</summary>
        public static WorkStatus ToWorkStatus(this CommitCheckState state)
        {
            switch (state)
            {
                case CommitCheckState.Pending: return WorkStatus.Running;
                case CommitCheckState.Success: return WorkStatus.Done;
                case CommitCheckState.Failure: return WorkStatus.Failed;
                default:                       return WorkStatus.Idle;
            }
        }

        /// <summary>The nearest status of a <see cref="Plan"/> step. A step has no word for blocked: it is pending.</summary>
        public static PlanStatus ToPlanStatus(this WorkStatus status)
        {
            switch (status)
            {
                case WorkStatus.Running:  return PlanStatus.Running;
                case WorkStatus.Done:     return PlanStatus.Completed;
                case WorkStatus.Failed:   return PlanStatus.Failed;
                case WorkStatus.Canceled: return PlanStatus.Canceled;
                default:                  return PlanStatus.Pending;
            }
        }

        /// <summary>The nearest status of a <see cref="ToolCall"/>, which only tells running, succeeded and failed apart.</summary>
        public static ToolCallStatus ToToolCallStatus(this WorkStatus status)
        {
            switch (status)
            {
                case WorkStatus.Running: return ToolCallStatus.Running;
                case WorkStatus.Done:    return ToolCallStatus.Succeeded;
                case WorkStatus.Failed:  return ToolCallStatus.Failed;
                default:                 return ToolCallStatus.None;
            }
        }

        /// <summary>The nearest state of a <see cref="ConversationList"/> row.</summary>
        public static ConversationStateTone ToConversationStateTone(this WorkStatus status)
        {
            switch (status)
            {
                case WorkStatus.Running:  return ConversationStateTone.Running;
                case WorkStatus.Blocked:  return ConversationStateTone.Attention;
                case WorkStatus.Done:     return ConversationStateTone.Success;
                case WorkStatus.Failed:   return ConversationStateTone.Danger;
                case WorkStatus.Canceled: return ConversationStateTone.Muted;
                default:                  return ConversationStateTone.Idle;
            }
        }

        /// <summary>The nearest state of the checks of a <see cref="CommitList"/> entry.</summary>
        public static CommitCheckState ToCommitCheckState(this WorkStatus status)
        {
            switch (status)
            {
                case WorkStatus.Queued:
                case WorkStatus.Running:
                case WorkStatus.Blocked: return CommitCheckState.Pending;
                case WorkStatus.Done:    return CommitCheckState.Success;
                case WorkStatus.Failed:  return CommitCheckState.Failure;
                default:                 return CommitCheckState.None;
            }
        }
    }
}
