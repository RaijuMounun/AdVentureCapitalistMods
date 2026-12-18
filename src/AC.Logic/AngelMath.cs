using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace AC.Logic
{
    /// <summary>The game's angel formulas and the spec 005 reset growth rate.</summary>
    public static class AngelMath
    {
        /// <summary>Profit multiplier from angels: 1 + angels × bonus per angel.</summary>
        public static double Multiplier(double angels, double bonusPerAngel) => 1 + angels * bonusPerAngel;

        /// <summary>Lifetime angels for lifetime cash minus the angels spent, at least 0 (BasePrestigeService.CalculateAngelInvestors).</summary>
        public static double LifetimeAngels(double lifetimeCash, double rate, double spent = 0) =>
            Math.Max(Math.Floor(Math.Sqrt(9 * (Math.Max(lifetimeCash, 0) / 1e11)) / 2) * rate - spent, 0);

        /// <summary>
        /// R(t) = ln(M after a reset / M now) / run seconds: how fast a reset now would grow the multiplier per
        /// second of run. NaN while the run time is not positive.
        /// </summary>
        public static double ResetGrowthRate(double angels, double pending, double bonusPerAngel, double runSeconds) =>
            runSeconds > 0
                ? Math.Log(Multiplier(angels + pending, bonusPerAngel) / Multiplier(angels, bonusPerAngel)) / runSeconds
                : double.NaN;
    }

    /// <summary>
    /// Run start per planet, from that planet's reset counter. Unknown until a reset is seen while the mod runs.
    /// Each planet has its own counter, so a planet switch is never a reset (PR 13 review).
    /// </summary>
    public sealed class RunClock
    {
        private readonly Dictionary<string, int> lastCount = new Dictionary<string, int>();
        private readonly Dictionary<string, double> runStart = new Dictionary<string, double>();

        public int ResetsSeen { get; private set; }

        /// <summary>True when this planet's counter moved since its last call, i.e. a reset just happened.</summary>
        public bool Update(string planet, int timesPrestiged, double now)
        {
            bool reset = lastCount.TryGetValue(planet, out int last) && timesPrestiged != last;
            lastCount[planet] = timesPrestiged;
            if (reset)
            {
                runStart[planet] = now;
                ResetsSeen++;
            }
            return reset;
        }

        public double? RunSeconds(string planet, double now) =>
            runStart.TryGetValue(planet, out double start) ? now - start : (double?)null;
    }

    /// <summary>
    /// Growth per second of a running total. NaN on the first sample, when the key (planet and run) changes, when
    /// the total drops, or when no time passed (PR 13 review).
    /// </summary>
    public sealed class RateTracker
    {
        private string? key;
        private double value;
        private double time;

        public double Sample(string sampleKey, double total, double now)
        {
            bool comparable = sampleKey == key && !double.IsInfinity(total) && total >= value && now > time;
            double rate = comparable ? (total - value) / (now - time) : double.NaN;
            key = sampleKey;
            value = total;
            time = now;
            return rate;
        }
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

        /// <summary>Invariant culture, round-trip numbers; NaN and infinities become empty cells.</summary>
        public static string Format(double[] values, string planet)
        {
            if (values.Length != Columns.Length)
                throw new ArgumentException($"expected {Columns.Length} values, got {values.Length}", nameof(values));
            // "R": the game runs on Mono, where plain ToString() rounds to 15 digits; on .NET 10 (the tests) the two
            // print the same, so the mutant that drops "R" cannot be killed here.
            // Stryker disable once String
            return planet + "," + string.Join(",", values.Select(v => double.IsNaN(v) || double.IsInfinity(v) ? "" : v.ToString("R", CultureInfo.InvariantCulture)));
        }
    }
}
