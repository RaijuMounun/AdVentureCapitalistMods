namespace AC.Logic
{
    /// <summary>Lets an action run at most once per interval (e.g. refreshing the state tab 4 times a second).</summary>
    public sealed class RefreshGate
    {
        private readonly double intervalSeconds;
        private double? last;

        public RefreshGate(double intervalSeconds)
        {
            this.intervalSeconds = intervalSeconds;
        }

        /// <summary>True when the interval has passed since the last true result (or on the first call).</summary>
        public bool ShouldRun(double nowSeconds)
        {
            if (last.HasValue && nowSeconds - last.Value < intervalSeconds)
                return false;
            last = nowSeconds;
            return true;
        }
    }
}
