using AC.Logic;
using HyperDrive.BigMath;

namespace AC.Core
{
    /// <summary>The one way the mods show a game amount: scientific notation, never the game's named numbers (spec 009).</summary>
    public static class Num
    {
        public static string Of(BigDouble value) => SciFormat.Format(value.Mantissa, value.Exponent);
    }
}
