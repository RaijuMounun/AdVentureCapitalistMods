namespace AC.Logic
{
    /// <summary>Spec 007 part B: the lemonade stand bot's rules.</summary>
    public static class FruitRules
    {
        /// <summary>The game's id for the bomb (a beet), which spoils the order.</summary>
        public const string Bomb = "bomb";

        /// <summary>
        /// Slice a fruit that is not a bomb, not sliced yet, still live (KillFruit turns its collider off when the
        /// order ends) and on screen. Extra fruit costs nothing: the order ignores a fruit it does not need.
        /// </summary>
        public static bool ShouldSlice(string? fruitId, bool sliced, bool colliderOn, bool onScreen) =>
            !string.IsNullOrEmpty(fruitId) && fruitId != Bomb && !sliced && colliderOn && onScreen;

        /// <summary>A camera viewport point (0..1 on both axes, in front of the camera) is on screen.</summary>
        public static bool OnScreen(double x, double y, double z) =>
            z > 0 && x >= 0 && x <= 1 && y >= 0 && y <= 1;

        /// <summary>
        /// Press the free token claim only when it is ready and the tokens stay within the maximum
        /// (above it the game opens a "too many tokens" popup instead).
        /// </summary>
        public static bool ShouldClaimFreeTokens(bool ready, double tokens, double amount, double max) =>
            ready && tokens + amount <= max;
    }
}
