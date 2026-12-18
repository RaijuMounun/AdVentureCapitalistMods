using System;

namespace AC.Logic
{
    /// <summary>
    /// Spec 005 phase 3: how much AC.Auto may buy in one frame. It keeps buying until nothing is affordable, but
    /// never more than a cap of purchases or milliseconds per frame, so a frame never stalls.
    /// </summary>
    public sealed class FrameBudget
    {
        private readonly int maxPurchases;
        private readonly double maxMilliseconds;

        public FrameBudget(int maxPurchases, double maxMilliseconds)
        {
            this.maxPurchases = maxPurchases;
            this.maxMilliseconds = maxMilliseconds;
        }

        public bool Allows(int purchases, double elapsedMilliseconds) =>
            purchases < maxPurchases && elapsedMilliseconds < maxMilliseconds;

        /// <summary>One frame's budget, shared by every category that drains in that frame.</summary>
        public Frame StartFrame() => new Frame(this);

        /// <summary>A single drain with a fresh frame.</summary>
        public int Drain(Func<bool> tryBuyOne, Func<double> elapsedMilliseconds) =>
            StartFrame().Drain(tryBuyOne, elapsedMilliseconds);

        public sealed class Frame
        {
            private readonly FrameBudget budget;
            private int purchases;

            internal Frame(FrameBudget budget)
            {
                this.budget = budget;
            }

            /// <summary>
            /// Calls <paramref name="tryBuyOne"/> until it returns false (nothing more to buy) or the frame's budget
            /// or <paramref name="maxThisCall"/> runs out; the first call ignores the time cap. Returns how many
            /// purchases it made.
            /// </summary>
            public int Drain(Func<bool> tryBuyOne, Func<double> elapsedMilliseconds, int maxThisCall = int.MaxValue)
            {
                int bought = 0;
                // The first call ignores the time cap, so a category late in the frame is never starved by the scans
                // before it; the purchase cap still holds.
                while (bought < maxThisCall
                       && (bought == 0 ? budget.Allows(purchases, 0) : budget.Allows(purchases, elapsedMilliseconds()))
                       && tryBuyOne())
                {
                    bought++;
                    purchases++;
                }
                return bought;
            }
        }
    }
}
