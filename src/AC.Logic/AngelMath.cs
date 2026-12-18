using System;
using System.Globalization;
using System.Linq;

namespace AC.Logic
{
    /// <summary>The game's angel formulas and the spec 005 reset growth rate.</summary>
    public static class AngelMath
    {
        /// <summary>Profit multiplier from angels: 1 + angels × bonus per angel.</summary>
        public static double Multiplier(double angels, double bonusPerAngel) => 1 + angels * bonusPerAngel;

        /// <summary>Lifetime angels for lifetime cash, before spending (BasePrestigeService.CalculateAngelInvestors).</summary>
        public static double LifetimeAngels(double lifetimeCash, double rate) =>
            Math.Floor(Math.Sqrt(9 * (Math.Max(lifetimeCash, 0) / 1e11)) / 2) * rate;

        /// <summary>
        /// R(t) = ln(M after a reset / M now) / run seconds: how fast a reset now would grow the multiplier per
        /// second of run. NaN while the run time is not positive.
        /// </summary>
        public static double ResetGrowthRate(double angels, double pending, double bonusPerAngel, double runSeconds) =>
            runSeconds > 0
                ? Math.Log(Multiplier(angels + pending, bonusPerAngel) / Multiplier(angels, bonusPerAngel)) / runSeconds
                : double.NaN;
    }

    /// <summary>Run start, from the game's reset counter. Unknown until a reset is seen while the mod runs.</summary>
    public sealed class RunClock
    {
        private int? lastCount;
        private double? runStart;

        public int ResetsSeen { get; private set; }

        /// <summary>True when the counter moved since the last call, i.e. a reset just happened.</summary>
        public bool Update(int timesPrestiged, double now)
        {
            bool reset = lastCount.HasValue && timesPrestiged != lastCount.Value;
            lastCount = timesPrestiged;
            if (reset)
            {
                runStart = now;
                ResetsSeen++;
            }
            return reset;
        }

        public double? RunSeconds(double now) => now - runStart;
    }

    /// <summary>One CSV row of the spec 005 probe.</summary>
    public static class ProbeRow
    {
        public static readonly string[] Columns =
        {
            "realSeconds", "runSeconds", "cash", "earnedThisRun", "earnPerSecond", "lifetimeCash", "angels", "pending",
            "bonusPerAngel", "multiplier", "growthRate", "timesPrestiged", "businessesOwned", "upgradesOwned",
            "managersOwned", "autoActions",
        };

        public static readonly string Header = "planet," + string.Join(",", Columns);

        /// <summary>Invariant culture, round-trip numbers; NaN becomes an empty cell.</summary>
        public static string Format(double[] values, string planet)
        {
            if (values.Length != Columns.Length)
                throw new ArgumentException($"expected {Columns.Length} values, got {values.Length}", nameof(values));
            // "R": the game runs on Mono, where plain ToString() rounds to 15 digits; on .NET 10 (the tests) the two
            // print the same, so the mutant that drops "R" cannot be killed here.
            // Stryker disable once String
            return planet + "," + string.Join(",", values.Select(v => double.IsNaN(v) ? "" : v.ToString("R", CultureInfo.InvariantCulture)));
        }
    }
}
