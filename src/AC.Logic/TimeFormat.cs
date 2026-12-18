using System;
using System.Globalization;

namespace AC.Logic
{
    /// <summary>Short durations for the menu: "now", "45s", "3m 05s", "2h 14m", "3d 04h", "never".</summary>
    public static class TimeFormat
    {
        public static string Short(double? seconds)
        {
            if (seconds == null || double.IsNaN(seconds.Value) || double.IsInfinity(seconds.Value) || seconds.Value < 0)
                return "never";
            double s = Math.Ceiling(seconds.Value);
            if (s < 1)
                return "now";
            if (s < 60)
                return Fmt("{0}s", s);
            if (s < 3600)
                return Fmt("{0}m {1:00}s", Math.Floor(s / 60), s % 60);
            if (s < 86400)
                return Fmt("{0}h {1:00}m", Math.Floor(s / 3600), Math.Floor(s % 3600 / 60));
            return Fmt("{0}d {1:00}h", Math.Floor(s / 86400), Math.Floor(s % 86400 / 3600));
        }

        private static string Fmt(string format, params object[] args) =>
            string.Format(CultureInfo.InvariantCulture, format, args);
    }
}
