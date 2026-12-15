using System;
using static TNT.T;

namespace Tesserae
{
    /// <summary>
    /// "3 days ago" and its siblings, the way a code host labels when something happened: what <see cref="FileExplorerList"/>
    /// and <see cref="CommitList"/> print beside a commit. The clock is passed in, so a list can be drawn against a fixed
    /// "now" (a test, a sample) and every row of one draw agrees on it.
    /// </summary>
    internal static class RelativeTime
    {
        public static string Format(DateTime time, DateTime now)
        {
            var diff = now - time;

            if (diff.TotalSeconds < 45)
            {
                return diff.TotalSeconds > -45 ? "just now".t() : time.ToString("MMM d, yyyy");
            }

            if (diff.TotalMinutes < 90)
            {
                var minutes = Math.Max(1, (int)Math.Round(diff.TotalMinutes));
                return minutes == 1 ? "1 minute ago".t() : t($"{minutes} minutes ago");
            }

            if (diff.TotalHours < 22)
            {
                var hours = Math.Max(1, (int)Math.Round(diff.TotalHours));
                return hours == 1 ? "1 hour ago".t() : t($"{hours} hours ago");
            }

            if (diff.TotalDays < 1.5) return "yesterday".t();

            if (diff.TotalDays < 7)
            {
                var days = (int)Math.Round(diff.TotalDays);
                return t($"{days} days ago");
            }

            if (diff.TotalDays < 30)
            {
                var weeks = (int)Math.Round(diff.TotalDays / 7);
                return weeks <= 1 ? "last week".t() : t($"{weeks} weeks ago");
            }

            if (diff.TotalDays < 365)
            {
                var months = (int)Math.Round(diff.TotalDays / 30.44);
                return months <= 1 ? "last month".t() : t($"{months} months ago");
            }

            var years = (int)Math.Round(diff.TotalDays / 365.25);
            return years <= 1 ? "last year".t() : t($"{years} years ago");
        }

        /// <summary>The full date and time, for the tooltip of a relative one.</summary>
        public static string Absolute(DateTime time) => time.ToString("MMM d, yyyy, HH:mm");

        /// <summary>The value of a <c>&lt;time datetime&gt;</c> attribute.</summary>
        public static string Iso(DateTime time) => time.ToString("yyyy-MM-ddTHH:mm:ss");
    }
}
