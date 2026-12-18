using System;
using System.Collections.Generic;

namespace AC.Logic
{
    /// <summary>Something AC.Auto could buy (spec 003). Cost in the planet's cash, converted from BigDouble.</summary>
    public readonly struct Candidate
    {
        public Candidate(string id, double cost)
        {
            Id = id;
            Cost = cost;
        }

        public string Id { get; }
        public double Cost { get; }
    }

    /// <summary>Decision rules for AC.Auto (spec 003).</summary>
    public static class AutoRules
    {
        /// <summary>The most one purchase may cost: <paramref name="percent"/> of cash, percent clamped to 1..100.</summary>
        public static double SpendLimit(double cash, double percent)
        {
            double p = double.IsNaN(percent) ? 100 : Math.Max(1, Math.Min(100, percent));
            return double.IsNaN(cash) ? 0 : Math.Max(0, cash) * p / 100;
        }

        /// <summary>The cheapest candidate, affordable or not (for "next planned"); first one on a tie.</summary>
        public static Candidate? Cheapest(IReadOnlyList<Candidate> candidates)
        {
            Candidate? best = null;
            foreach (Candidate c in candidates)
            {
                if (!(c.Cost >= 0))
                    continue;
                if (best == null || c.Cost < best.Value.Cost)
                    best = c;
            }
            return best;
        }

        /// <summary>The cheapest candidate that costs at most the spend limit, or none.</summary>
        public static Candidate? PickCheapest(IReadOnlyList<Candidate> candidates, double cash, double spendPercent)
        {
            Candidate? best = Cheapest(candidates);
            return best != null && best.Value.Cost <= SpendLimit(cash, spendPercent) ? best : null;
        }
    }

    /// <summary>The last N actions, newest first.</summary>
    public sealed class ActionLog
    {
        private readonly int capacity;
        private readonly List<string> entries = new List<string>();

        public ActionLog(int capacity)
        {
            this.capacity = Math.Max(1, capacity);
        }

        public IReadOnlyList<string> Entries => entries;

        public void Add(string entry)
        {
            entries.Insert(0, entry);
            if (entries.Count > capacity)
                entries.RemoveAt(entries.Count - 1);
        }
    }
}
