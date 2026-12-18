namespace AC.Logic
{
    /// <summary>Frame settings for AC.Speed's FPS unlock (spec 002).</summary>
    public static class FpsMode
    {
        /// <summary>
        /// Unlocked: vsync off, no frame limit. Locked: the game's own setting (InitSteamActivity sets
        /// vSyncCount = 1; with vsync on, targetFrameRate is ignored, -1 is Unity's default).
        /// </summary>
        public static (int VSyncCount, int TargetFrameRate) Settings(bool unlocked) => unlocked ? (0, -1) : (1, -1);
    }
}
