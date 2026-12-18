using System;
using System.Collections.Generic;

namespace AC.Logic
{
    /// <summary>
    /// Spec 005 phase 4b: spend angels on an upgrade only when the run then ends with more angels on hand.
    /// An angel upgrade lasts one run; the angels paid are gone for good, but spent angels do not lower what a
    /// reset pays (BasePrestigeService), so the trade is: fewer angels now against a bigger reset.
    /// </summary>
    public static class AngelSpend
    {
        /// <summary>An unowned angel upgrade: output x<paramref name="Multiplier"/> for all businesses and/or
        /// +<paramref name="DeltaBonus"/> bonus per angel.</summary>
        public sealed class Candidate
        {
            public Candidate(string id, double cost, double multiplier, double deltaBonus)
            {
                Id = id;
                Cost = cost;
                Multiplier = multiplier;
                DeltaBonus = deltaBonus;
            }

            public string Id { get; }
            public double Cost { get; }
            public double Multiplier { get; }
            public double DeltaBonus { get; }
        }

        public sealed class Step
        {
            public Step(string id, double cost, double gain)
            {
                Id = id;
                Cost = cost;
                Gain = gain;
            }

            public string Id { get; }
            public double Cost { get; }

            /// <summary>Extra angels on hand at the end of the run from this purchase (after the ones before it).</summary>
            public double Gain { get; }
        }

        /// <summary>The run at the moment of the decision.</summary>
        public sealed class Run
        {
            private readonly double runEarnings;

            /// <param name="angels">Angels on hand, A.</param>
            /// <param name="lifetimeBefore">Lifetime cash before this run, T.</param>
            /// <param name="expectedRatio">Expected pending angels at the reset, as a multiple of A.</param>
            /// <param name="bonus">Bonus per angel, b.</param>
            /// <param name="rate">The planet's angel rate.</param>
            /// <param name="maxFraction">At most this share of A is spent in one plan.</param>
            public Run(double angels, double lifetimeBefore, double expectedRatio, double bonus, double rate, double maxFraction)
            {
                Angels = angels;
                LifetimeBefore = lifetimeBefore;
                Bonus = bonus;
                Rate = rate;
                MaxSpend = angels * maxFraction;
                Pending = expectedRatio * angels;
                runEarnings = CashFor(Lifetime(lifetimeBefore, rate) + Pending, rate) - lifetimeBefore;
            }

            public double Angels { get; }
            public double LifetimeBefore { get; }
            public double Bonus { get; }
            public double Rate { get; }
            public double MaxSpend { get; }
            public double Pending { get; }

            /// <summary>
            /// Angels on hand after the reset, having spent <paramref name="spent"/> on upgrades worth output
            /// x<paramref name="multiplier"/> and +<paramref name="deltaBonus"/> bonus per angel.
            /// </summary>
            public double EndAngels(double spent, double multiplier, double deltaBonus)
            {
                double k = multiplier * (1 + (Angels - spent) * (Bonus + deltaBonus)) / (1 + Angels * Bonus);
                return Angels - spent + Lifetime(LifetimeBefore + k * runEarnings, Rate) - Lifetime(LifetimeBefore, Rate);
            }
        }

        /// <summary>
        /// The plan assumes the whole run is still ahead, so it is made only while the pending angels are at most
        /// 10% of the expected pending angels.
        /// </summary>
        public static bool EarlyEnough(double pendingNow, double expectedPending)
            => expectedPending > 0 && pendingNow <= expectedPending * 0.1;

        /// <summary>Lifetime angels for lifetime cash, without the game's floor (BasePrestigeService).</summary>
        public static double Lifetime(double cash, double rate) => rate * Math.Sqrt(9 * Math.Max(cash, 0) / 1e11) / 2;

        /// <summary>The lifetime cash that gives <paramref name="angels"/> lifetime angels.</summary>
        public static double CashFor(double angels, double rate)
        {
            double half = 2 * angels / rate;
            return half * half * 1e11 / 9;
        }

        /// <summary>
        /// Greedy: buy the candidate that ends the run with the most angels, recompute, repeat while that beats not
        /// buying, the purchase is affordable, and the total stays within the run's spend cap.
        /// </summary>
        public static List<Step> Plan(IEnumerable<Candidate> candidates, Run run)
        {
            var left = new List<Candidate>(candidates);
            var plan = new List<Step>();
            double spent = 0, multiplier = 1, deltaBonus = 0;
            double current = run.EndAngels(0, 1, 0);
            while (true)
            {
                Candidate? best = null;
                double bestEnd = current;
                foreach (var c in left)
                {
                    if (spent + c.Cost > run.MaxSpend || spent + c.Cost > run.Angels)
                        continue;
                    double end = run.EndAngels(spent + c.Cost, multiplier * c.Multiplier, deltaBonus + c.DeltaBonus);
                    if (end > bestEnd)
                    {
                        best = c;
                        bestEnd = end;
                    }
                }
                if (best == null)
                    return plan;
                plan.Add(new Step(best.Id, best.Cost, bestEnd - current));
                left.Remove(best);
                spent += best.Cost;
                multiplier *= best.Multiplier;
                deltaBonus += best.DeltaBonus;
                current = bestEnd;
            }
        }
    }
}
