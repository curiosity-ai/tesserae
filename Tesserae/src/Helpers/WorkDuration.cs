using System;

namespace Tesserae
{
    /// <summary>How the components that draw work write a number of seconds when they are given no format of their own.</summary>
    internal static class WorkDuration
    {
        /// <summary>"0.8 s", "42 s", "4 min 5 s", "1 h 20 min".</summary>
        internal static string Format(double seconds)
        {
            if (double.IsNaN(seconds)) return "";
            if (seconds < 0)           return "-" + Format(-seconds);
            if (seconds < 10)          return (Math.Round(seconds * 10) / 10).ToString("0.#") + " s";

            var whole = (long)Math.Round(seconds);
            if (whole < 60)   return whole + " s";
            if (whole < 3600) return Join(whole / 60, " min", whole % 60, " s");

            var minutes = (long)Math.Round(whole / 60.0);
            return Join(minutes / 60, " h", minutes % 60, " min");
        }

        private static string Join(long big, string bigUnit, long small, string smallUnit) => big + bigUnit + (small > 0 ? " " + small + smallUnit : "");
    }
}
