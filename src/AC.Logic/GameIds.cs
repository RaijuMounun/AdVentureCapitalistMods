namespace AC.Logic
{
    /// <summary>Helpers for the game's dotted ids, e.g. "generator.earth.lemon", "currency.earth.primary".</summary>
    public static class GameIds
    {
        /// <summary>The planet's cash currency id: "currency.&lt;planet&gt;.primary".</summary>
        public static string PrimaryCurrency(string planet) => "currency." + planet + ".primary";

        /// <summary>The last dotted segment ("generator.earth.lemon" -> "lemon"); the input when there is no dot.</summary>
        public static string ShortName(string? id)
        {
            if (string.IsNullOrEmpty(id))
                return "";
            // With no dot LastIndexOf is -1, so Substring(0) returns the whole id.
            return id!.Substring(id.LastIndexOf('.') + 1);
        }
    }
}
