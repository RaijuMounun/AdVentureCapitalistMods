using AC.Logic;
using Xunit;

public class FpsModeTests
{
    [Fact] public void Unlimited_TurnsVSyncOffWithNoLimit() => Assert.Equal((0, -1), FpsMode.Settings(FpsMode.Unlimited));
    // Review finding on PR 5: restore the game's own vsync (InitSteamActivity sets 1), not a value read at startup.
    [Fact] public void GameDefault_IsTheGamesVSync() => Assert.Equal((1, -1), FpsMode.Settings(FpsMode.GameDefault));
    [Fact] public void Step_TurnsVSyncOffAndLimits() => Assert.Equal((0, 360), FpsMode.Settings(360));
    [Fact] public void OtherNegative_IsUnlimited() => Assert.Equal((0, -1), FpsMode.Settings(-5));
    [Fact] public void Constants() { Assert.Equal(0, FpsMode.GameDefault); Assert.Equal(-1, FpsMode.Unlimited); }
    [Fact] public void Steps_AreTheSpecRow() => Assert.Equal(new[] { 0, 240, 360, 480, -1 }, FpsMode.Steps);
}
