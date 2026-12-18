using System;

namespace AC.Logic
{
    /// <summary>Math for AC.Speed (spec 002). Ticks are .NET ticks (100 ns), as the game's TimerService uses.</summary>
    public static class SpeedMath
    {
        /// <summary>Raised from 1000 (Eren, 2026-12-19): at the angel wall, speed is the lever.</summary>
        public const int MaxMultiplier = 1_000_000;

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
        /// The speed a business really gets, never above <see cref="MaxMultiplier"/> and never below 1. A business on
        /// the timer pays out at most once per frame, so at most fps × cycle length times real speed. Managed
        /// businesses with a cycle under 0.1 s are paid on a real-time interval instead and sped up through
        /// <see cref="ProductionScale"/>, with no frame cap.
        /// </summary>
        public static double EffectiveMultiplier(double multiplier, double fps, double cycleSeconds, bool managed)
        {
            if (managed && cycleSeconds < RealTimeCycleLimit)
                return Clamp(multiplier);
            double effective = Math.Min(Math.Min(multiplier, MaxMultiplier), fps * cycleSeconds);
            return double.IsNaN(effective) ? 1 : Math.Max(1, effective);
        }

        /// <summary>
        /// Factor for GeneratorService.GetGeneratorProduction's cyclesCompleted. Only managed businesses with a cycle
        /// under 0.1 s, which GeneratorService.SetUpTimerSubscriptions pays every 0.1 s of real time instead of
        /// through the timer; everything else is already sped up by the timer and gets 1. The interval pays
        /// 0.1 / Duration (more than 1) cycles; a call with exactly 1 cycle is the timer path (right after a manager
        /// is bought or an upgrade drops the cycle under 0.1 s), already sped up, so it gets 1 too.
        /// </summary>
        public static double ProductionScale(double multiplier, double cycleSeconds, bool managed, double cyclesCompleted)
        {
            if (!managed || !(cycleSeconds < RealTimeCycleLimit) || !(cyclesCompleted > 1))
                return 1;
            return Clamp(multiplier);
        }

        /// <summary>
        /// A multiplier typed in the Speed tab: "250", "x250", "1e5", "2,5" or "2.5". Null when it is not a number of
        /// at least 1; above <see cref="MaxMultiplier"/> it is clamped.
        /// </summary>
        public static double? ParseMultiplier(string? text)
        {
            if (text == null)
                return null;
            string t = text.Trim().TrimStart('x', 'X').Replace(',', '.');
            if (!double.TryParse(t, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double value)
                || !(value >= 1))
                return null;
            return Math.Min(value, MaxMultiplier);
        }

        private static double Clamp(double multiplier) =>
            double.IsNaN(multiplier) ? 1 : Math.Max(1, Math.Min(multiplier, MaxMultiplier));

        /// <summary>The game's own threshold (GeneratorService.SetUpTimerSubscriptions: Timer.Duration &lt; 0.1).</summary>
        public const double RealTimeCycleLimit = 0.1;
    }
}
