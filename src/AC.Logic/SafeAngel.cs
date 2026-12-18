using System.Collections.Generic;

namespace AC.Logic
{
    /// <summary>Spec 005 phase 4a: the game's "buy safe angel upgrades" rule, for the Auto tab's preview.</summary>
    public static class SafeAngel
    {
        public const double Fraction = 0.01;

        /// <summary>
        /// How many of the unowned angel upgrades (in the game's list order) the safe button buys, and their total
        /// cost: the longest prefix whose summed cost is at most 1% of the angels on hand
        /// (QuickBuyUpgradeService.GetQuickPurchaseableUpgradeDefinitions).
        /// </summary>
        public static (int count, double cost) Plan(IReadOnlyList<double> costsInListOrder, double angels)
        {
            double budget = angels * Fraction;
            int count = 0;
            double cost = 0;
            foreach (double c in costsInListOrder)
            {
                if (!(cost + c <= budget))
                    break;
                count++;
                cost += c;
            }
            return (count, cost);
        }
    }

    /// <summary>True once per run key (planet and reset count), so an action happens once after every reset.</summary>
    public sealed class OncePerRun
    {
        private readonly HashSet<string> done = new HashSet<string>();

        public bool Take(string runKey) => done.Add(runKey);
    }
}

namespace AC.Logic
{
    /// <summary>
    /// Spec 005 phase 4a fallback: the safe angel upgrades of one run, bought one at a time when the game's buy-all is
    /// locked. Each item must stay within 1% of the angels at that moment, the same threshold above which the game
    /// asks to confirm an angel spend.
    /// </summary>
    public sealed class SafeAngelQueue
    {
        private readonly Queue<string> ids = new Queue<string>();

        public int Count => ids.Count;

        public void Start(IEnumerable<string> planned)
        {
            ids.Clear();
            foreach (string id in planned)
                ids.Enqueue(id);
        }

        /// <summary>
        /// The next upgrade to buy, or null. Dry run buys nothing and keeps the queue. costOf gives null for an
        /// upgrade already owned (skipped). An item above 1% of the angels ends the run's queue.
        /// </summary>
        public string? Next(bool dryRun, System.Func<string, double?> costOf, double angels)
        {
            if (dryRun)
                return null;
            while (ids.Count > 0)
            {
                string id = ids.Dequeue();
                double? cost = costOf(id);
                if (cost == null)
                    continue;
                if (!(cost <= angels * SafeAngel.Fraction))
                {
                    ids.Clear();
                    return null;
                }
                return id;
            }
            return null;
        }
    }
}
