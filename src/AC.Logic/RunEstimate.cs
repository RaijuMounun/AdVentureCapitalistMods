using System;

namespace AC.Logic
{
    /// <summary>
    /// After a launch or a planet switch AC.Auto did not see the run start, so the R(t) reset rule had no run time
    /// and fell back to "pending >= angels", which at a late wall takes days (Eren, 2026-12-19: angels stalled).
    /// The game knows what this run has earned so far; watching it for a few seconds gives the income, and
    /// earned / income is how long the run has been going at that income. Income grows during a run, so this is a
    /// lower bound, which only makes the reset rule wait a little longer.
    /// </summary>
    public static class RunEstimate
    {
        public const double MinWatchSeconds = 10;

        /// <summary>
        /// Seconds the run had been going when watching began: earned at that moment over the income seen since.
        /// NaN until <see cref="MinWatchSeconds"/> have passed, or when the numbers are not usable.
        /// </summary>
        public static double SecondsBefore(double earnedAtWatchStart, double earnedNow, double watchedSeconds)
        {
            double gain = earnedNow - earnedAtWatchStart;
            if (!(watchedSeconds >= MinWatchSeconds) || !(earnedAtWatchStart >= 0) || double.IsInfinity(earnedNow)
                || !(gain > 0) || double.IsInfinity(gain))
                return double.NaN;
            return earnedAtWatchStart / (gain / watchedSeconds);
        }
    }
}
