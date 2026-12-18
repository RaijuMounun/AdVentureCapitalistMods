using System;

namespace AC.Logic
{
    /// <summary>Time until a purchase becomes affordable at the current income.</summary>
    public static class Affordability
    {
        /// <summary>
        /// Seconds until <paramref name="cash"/> reaches <paramref name="cost"/> at <paramref name="cashPerSecond"/>.
        /// 0 when already affordable; null when it never becomes affordable (no income, or invalid input).
        /// </summary>
        public static double? SecondsToAfford(double cost, double cash, double cashPerSecond)
        {
            if (double.IsNaN(cost) || double.IsNaN(cash) || double.IsNaN(cashPerSecond))
                return null;
            if (cash >= cost)
                return 0;
            if (cashPerSecond <= 0 || double.IsInfinity(cost))
                return null;
            return (cost - cash) / cashPerSecond;
        }
    }
}
