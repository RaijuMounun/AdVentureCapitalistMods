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
