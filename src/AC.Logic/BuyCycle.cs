using System.Collections.Generic;

namespace AC.Logic
{
    /// <summary>The buy-amount button's cycle (spec 004).</summary>
    public static class BuyCycle
    {
        /// <summary>
        /// The reverse of the game's BuyMultiplierService.AdvanceSelected: step back over the states, wrapping to the
        /// end and skipping locked ones; <paramref name="fallback"/> (the game's x1 state) when none is unlocked.
        /// </summary>
        public static int Previous(int active, IReadOnlyList<bool> unlocked, int fallback)
        {
            int count = unlocked.Count;
            if (count == 0)
                return fallback;
            for (int step = 1; step <= count; step++)
            {
                int index = ((active - step) % count + count) % count;
                if (unlocked[index])
                    return index;
            }
            return fallback;
        }
    }
}
