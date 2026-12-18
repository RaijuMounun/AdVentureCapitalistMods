namespace AC.Logic
{
    /// <summary>
    /// Spec 005 phase 5: reset when the growth rate R(t) of ln(multiplier) has passed its peak. A peak counts once R
    /// has stayed at least <c>drop</c> under it for <c>windowSeconds</c>, after a minimum run time and with enough
    /// pending angels, so noise does not trigger a reset.
    /// </summary>
    public sealed class ResetTimer
    {
        private readonly double minRunSeconds;
        private readonly double minPendingRatio;
        private readonly double drop;
        private readonly double windowSeconds;
        private string? run;
        private double belowSince = double.NaN;

        public ResetTimer(double minRunSeconds, double minPendingRatio, double drop, double windowSeconds)
        {
            this.minRunSeconds = minRunSeconds;
            this.minPendingRatio = minPendingRatio;
            this.drop = drop;
            this.windowSeconds = windowSeconds;
        }

        /// <summary>The highest R seen this run (NaN before the first sample).</summary>
        public double PeakRate { get; private set; } = double.NaN;

        /// <summary>The run second of that peak.</summary>
        public double PeakSecond { get; private set; } = double.NaN;

        /// <summary>
        /// One sample. True when the run should be reset now. When the run's start is unknown (the game was
        /// launched or the planet switched mid-run), R(t) is meaningless, so the doubling rule decides instead:
        /// pending at least the angels on hand, after the minimum time.
        /// </summary>
        public bool Observe(string runKey, double runSeconds, double rate, double pending, double angels, bool startKnown = true)
        {
            if (!startKnown)
                return runSeconds >= minRunSeconds && pending > 0 && pending >= angels;
            if (runKey != run)
            {
                run = runKey;
                PeakRate = double.NaN;
                PeakSecond = double.NaN;
                belowSince = double.NaN;
            }
            if (double.IsNaN(rate))
                return false;
            if (double.IsNaN(PeakRate) || rate > PeakRate)
            {
                PeakRate = rate;
                PeakSecond = runSeconds;
                belowSince = double.NaN;
                return false;
            }
            if (rate > PeakRate * (1 - drop))
            {
                belowSince = double.NaN;
                return false;
            }
            if (double.IsNaN(belowSince))
                belowSince = PeakSecond;
            return runSeconds - belowSince >= windowSeconds
                && runSeconds >= minRunSeconds
                && pending > 0 && pending >= angels * minPendingRatio;
        }
    }
}
