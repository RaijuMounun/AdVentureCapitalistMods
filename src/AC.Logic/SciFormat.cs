using System;
using System.Globalization;

namespace AC.Logic
{
    /// <summary>
    /// Every amount the mods show (spec 009, Eren: no "vigintilyon"). Works on BigDouble's mantissa and exponent so it
    /// goes past double's range. Under 1000 plain ("512", "12.5"); from 1000 three significant digits ("3.60e113").
    /// </summary>
    public static class SciFormat
    {
        public static string Format(double mantissa, long exponent)
        {
            if (double.IsNaN(mantissa))
                return "?";
            if (double.IsInfinity(mantissa))
                return double.IsPositiveInfinity(mantissa) ? "inf" : "-inf";
            if (mantissa == 0)
                return "0";
            // Stryker disable once Equality : equivalent, zero returned above
            string sign = mantissa < 0 ? "-" : "";
            double m = Math.Abs(mantissa);
            long e = exponent;
            // Stryker disable Equality : equivalent at the boundary, m == 10 or m == 1 round to the same text either way
            while (m >= 10) { m /= 10; e++; }
            while (m < 1) { m *= 10; e--; }
            // Stryker restore Equality
            double rounded = Math.Round(m, 2);
            if (rounded >= 10) { rounded /= 10; e++; }
            if (e >= 3)
                return sign + rounded.ToString("0.00", CultureInfo.InvariantCulture) + "e" + e.ToString(CultureInfo.InvariantCulture);
            string plain = (rounded * Math.Pow(10, e)).ToString("0.##", CultureInfo.InvariantCulture);
            return plain == "0" ? "0" : sign + plain;
        }

        public static string Format(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value) || value == 0)
                return Format(value, 0);
            long e = (long)Math.Floor(Math.Log10(Math.Abs(value)));
            return Format(value / Math.Pow(10, e), e);
        }

        /// <summary>
        /// The game's split form (spec 010): the number, and an empty name line, since "e113" already says the size.
        /// </summary>
        public static string[] Components(double mantissa, long exponent) => new[] { Format(mantissa, exponent), "" };

        /// <summary>The game's progress form "12/250 milyon" as "1.20e5/3.40e7" (spec 010).</summary>
        public static string Fraction(double currentMantissa, long currentExponent, double targetMantissa, long targetExponent) =>
            Format(currentMantissa, currentExponent) + "/" + Format(targetMantissa, targetExponent);

        /// <summary>A business's share of the total income: "25%", "&lt;1%", or "-" with no total.</summary>
        public static string Share(double part, double total)
        {
            if (!(total > 0))
                return "-";
            double percent = part / total * 100;
            if (!(percent > 0))
                return "0%";
            return percent < 1 ? "<1%" : ((long)Math.Round(percent)).ToString(CultureInfo.InvariantCulture) + "%";
        }
    }
}
