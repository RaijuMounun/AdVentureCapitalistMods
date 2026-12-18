using System;

namespace AC.Logic
{
    /// <summary>Business purchase costs.</summary>
    public static class Costs
    {
        /// <summary>
        /// Base cost of the next unit: initialCost * expenseRate^owned (the classic idle formula; ignores the game's
        /// discount modifiers). Infinity when the result overflows a double.
        /// </summary>
        public static double NextUnitCost(double initialCost, double expenseRate, double owned)
        {
            return initialCost * Math.Pow(expenseRate, Math.Max(0, owned));
        }
    }
}
