using AC.Logic;
using Xunit;

public class FruitRulesTests
{
    [Fact] public void Slice_LiveFruitOnScreen() => Assert.True(FruitRules.ShouldSlice("lemon", false, true, true));

    [Fact] public void NeverABomb() => Assert.False(FruitRules.ShouldSlice("bomb", false, true, true));

    [Fact] public void NotTwice() => Assert.False(FruitRules.ShouldSlice("lemon", true, true, true));

    // KillFruit (order over) turns the collider off: that fruit is gone.
    [Fact] public void NotWithColliderOff() => Assert.False(FruitRules.ShouldSlice("lemon", false, false, true));

    [Fact] public void NotOffScreen() => Assert.False(FruitRules.ShouldSlice("lemon", false, true, false));

    [Fact] public void NoId_No() => Assert.False(FruitRules.ShouldSlice(null, false, true, true));

    [Theory]
    [InlineData(0.5, 0.5, 10, true)]
    [InlineData(0, 0, 0.01, true)]
    [InlineData(1, 1, 1, true)]
    [InlineData(-0.01, 0.5, 1, false)]
    [InlineData(1.01, 0.5, 1, false)]
    [InlineData(0.5, -0.01, 1, false)]
    [InlineData(0.5, 1.01, 1, false)]
    [InlineData(0.5, 0.5, 0, false)]
    [InlineData(0.5, 0.5, -1, false)]
    public void OnScreen_ViewportPoint(double x, double y, double z, bool on) => Assert.Equal(on, FruitRules.OnScreen(x, y, z));

    // MinigameListAndActivationService.AreTokensOverMax: over the maximum the game opens a "too many tokens" popup.
    [Theory]
    [InlineData(true, 0, 1, 5, true)]
    [InlineData(true, 4, 1, 5, true)]
    [InlineData(true, 5, 1, 5, false)]
    [InlineData(true, 4, 2, 5, false)]
    [InlineData(false, 0, 1, 5, false)]
    public void FreeTokens(bool ready, double tokens, double amount, double max, bool claim)
        => Assert.Equal(claim, FruitRules.ShouldClaimFreeTokens(true, ready, tokens, amount, max));

    // PR 22 review: IsFreeClaimReady starts true and the saved cooldown is applied only in EndUISetup (isSetUp).
    [Fact]
    public void FreeTokens_NotBeforeTheTimerIsLoaded() => Assert.False(FruitRules.ShouldClaimFreeTokens(false, true, 0, 1, 5));
}
