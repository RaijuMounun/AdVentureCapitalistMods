using AC.Logic;
using Xunit;

public class FpsModeTests
{
    [Fact] public void Unlocked_TurnsVSyncOffWithNoLimit() => Assert.Equal((0, -1), FpsMode.Settings(true));
    // Review finding on PR 5: restore the game's own vsync (InitSteamActivity sets 1), not a value read at startup.
    [Fact] public void Locked_IsTheGamesVSync() => Assert.Equal((1, -1), FpsMode.Settings(false));
}
