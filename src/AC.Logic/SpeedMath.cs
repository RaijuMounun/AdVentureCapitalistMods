using System;

namespace AC.Logic
{
    /// <summary>Math for AC.Speed (spec 002). Ticks are .NET ticks (100 ns), as the game's TimerService uses.</summary>
    public static class SpeedMath
    {
        public const int MaxMultiplier = 1000;

        /// <summary>
        /// Ticks to add to the business timer channel this frame so it runs <paramref name="multiplier"/> times as
        /// fast as real time. 0 when there is nothing to speed up.
        /// </summary>
        public static long ExtraTicks(long deltaTicks, double multiplier)
        {
            // Stryker disable once Conditional : equivalent under the .NET 10 test runner, where (long)NaN saturates
            // to 0; the game's Mono x86 runtime turns NaN into long.MinValue, so the guard must stay.
            double extra = double.IsNaN(multiplier) ? 0 : Math.Max(0, Math.Min(multiplier, MaxMultiplier) - 1);
            return (long)(Math.Max(0, deltaTicks) * extra);
        }

        /// <summary>
        /// The speed a business really gets: it pays out at most once per frame, so at most fps × cycle length
        /// times real speed, and never above <see cref="MaxMultiplier"/>. Managed businesses with a cycle under
        /// 0.1 s run on a real-time interval instead of the timer (GeneratorService.SetUpTimerSubscriptions), so
        /// they are not sped up. Never below 1.
        /// </summary>
        public static double EffectiveMultiplier(double multiplier, double fps, double cycleSeconds, bool managed)
        {
            if (managed && cycleSeconds < 0.1)
                return 1;
            double effective = Math.Min(Math.Min(multiplier, MaxMultiplier), fps * cycleSeconds);
            return double.IsNaN(effective) ? 1 : Math.Max(1, effective);
        }
    }
}
