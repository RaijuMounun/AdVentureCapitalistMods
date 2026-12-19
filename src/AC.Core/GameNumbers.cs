using System;
using AC.Logic;
using HarmonyLib;
using HyperDrive.BigMath;
using Scaffold.Utilities;

namespace AC.Core
{
    /// <summary>
    /// Spec 010 part A: the game's own big numbers in scientific notation, like the mod menu. Every large amount on
    /// screen goes through NumberFormat; above its plain-number limit these prefixes return SciFormat text instead
    /// of the named "-illion" text. Below the limit, or with the toggle off, the game's code runs unchanged.
    /// </summary>
    internal static class GameNumbers
    {
        internal static bool Enabled = true;
        private static bool failed;

        /// <summary>Runs a replacement; on an error it logs once and lets the game's code run from then on.</summary>
        internal static bool Replace<T>(Func<T> make, ref T result)
        {
            if (!Enabled || failed)
                return true;
            try
            {
                result = make();
                return false;
            }
            catch (Exception e)
            {
                failed = true;
                CorePlugin.Log.LogError($"Scientific game numbers failed, using the game's names again: {e}");
                return true;
            }
        }

        internal static string Text(BigDouble v) => SciFormat.Format(v.Mantissa, v.Exponent);

        internal static bool GameKeeps(BigDouble v, double limit, bool atLimitToo = false) =>
            SciFormat.GameKeeps(v.Mantissa, v.Exponent, limit, atLimitToo);

        /// <summary>True after an error turned the patches off until the next launch (shown next to the toggle).</summary>
        internal static bool Failed => failed;
    }

    [HarmonyPatch(typeof(NumberFormat), nameof(NumberFormat.Convert))]
    internal static class ScientificConvert
    {
        private static bool Prefix(BigDouble unformatted, double largestUnformatted, ref string __result) =>
            GameNumbers.GameKeeps(unformatted, largestUnformatted) || GameNumbers.Replace(() => GameNumbers.Text(unformatted), ref __result);
    }

    [HarmonyPatch(typeof(NumberFormat), nameof(NumberFormat.ConvertNormal))]
    internal static class ScientificConvertNormal
    {
        private static bool Prefix(BigDouble unformatted, double largestUnformatted, ref string __result) =>
            GameNumbers.GameKeeps(unformatted, largestUnformatted) || GameNumbers.Replace(() => GameNumbers.Text(unformatted), ref __result);
    }

    [HarmonyPatch(typeof(NumberFormat), nameof(NumberFormat.ConvertToComponents))]
    internal static class ScientificComponents
    {
        private static bool Prefix(BigDouble unformatted, double largestUnformatted, ref string[] __result) =>
            GameNumbers.GameKeeps(unformatted, largestUnformatted)
            || GameNumbers.Replace(() => SciFormat.Components(unformatted.Mantissa, unformatted.Exponent), ref __result);
    }

    [HarmonyPatch(typeof(NumberFormat), nameof(NumberFormat.ConvertFractionalExpression))]
    internal static class ScientificFraction
    {
        // Below the limit the game prints plain "12/250"; above it, both sides in e-notation.
        private static bool Prefix(BigDouble current, BigDouble target, double largestUnformatted, ref string __result) =>
            GameNumbers.GameKeeps(target, largestUnformatted, atLimitToo: true)
            || GameNumbers.Replace(() => SciFormat.Fraction(current.Mantissa, current.Exponent, target.Mantissa, target.Exponent), ref __result);
    }

    /// <summary>
    /// GeneratorService adds the cost's name on its own ("milyon") from this. In scientific mode the "e" already says
    /// it. The game's own calls of it happen only above the limit, which the prefixes above already replace.
    /// </summary>
    [HarmonyPatch(typeof(NumberFormat), nameof(NumberFormat.GetPostFixLocalized))]
    internal static class ScientificPostFix
    {
        private static bool Prefix(string raw, ref int preDecimal, ref int postDecimal, ref string __result)
        {
            preDecimal = 0;
            postDecimal = 0;
            return GameNumbers.Replace(() => "", ref __result);
        }
    }
}
