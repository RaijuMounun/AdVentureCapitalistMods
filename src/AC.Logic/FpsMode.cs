namespace AC.Logic
{
    /// <summary>Frame settings for AC.Speed's FPS limit (spec 002).</summary>
    public static class FpsMode
    {
        public const int GameDefault = 0;
        public const int Unlimited = -1;

        /// <summary>The Speed tab's row: game default (vsync), 240, 360, 480, unlimited.</summary>
        public static readonly int[] Steps = { GameDefault, 240, 360, 480, Unlimited };

        /// <summary>
        /// Game default: the game's own setting (InitSteamActivity sets vSyncCount = 1; with vsync on,
        /// targetFrameRate is ignored, -1 is Unity's default). Otherwise vsync off and the given limit, -1 for none.
        /// </summary>
        public static (int VSyncCount, int TargetFrameRate) Settings(int limit) =>
            limit == GameDefault ? (1, -1) : (0, System.Math.Max(limit, Unlimited));
    }
}
