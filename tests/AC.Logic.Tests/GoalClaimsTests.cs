using AC.Logic;
using Xunit;

public class GoalClaimsTests
{
    private static GoalClaims.Goal G(string id, bool done = true, bool chest = false) => new GoalClaims.Goal(id, done, chest);

    [Fact] public void Pick_Empty_Null() => Assert.Null(GoalClaims.Pick(new GoalClaims.Goal[0]));

    [Fact] public void Pick_NoneDone_Null() => Assert.Null(GoalClaims.Pick(new[] { G("a", done: false) }));

    [Fact] public void Pick_FirstDone() => Assert.Equal("b", GoalClaims.Pick(new[] { G("a", done: false), G("b"), G("c") }));

    [Fact] public void Pick_SkipsChest() => Assert.Equal("c", GoalClaims.Pick(new[] { G("b", chest: true), G("c") }));

    [Fact] public void Pick_OnlyChest_Null() => Assert.Null(GoalClaims.Pick(new[] { G("b", chest: true) }));

    [Fact] public void Status_Nothing() => Assert.Equal("nothing to claim (2 in progress)", GoalClaims.Status(new[] { G("a", false), G("b", false) }));

    [Fact] public void Status_Claimable() => Assert.Equal("2 to claim", GoalClaims.Status(new[] { G("a"), G("b"), G("c", false) }));

    [Fact] public void Status_ChestOnly() => Assert.Equal("nothing to claim (0 in progress), 1 with a chest waits for you", GoalClaims.Status(new[] { G("a", chest: true) }));

    [Fact] public void Status_ChestUnfinishedNotCounted() => Assert.Equal("nothing to claim (1 in progress)", GoalClaims.Status(new[] { G("a", done: false, chest: true) }));

    [Fact] public void Status_Both() => Assert.Equal("1 to claim, 2 with a chest wait for you", GoalClaims.Status(new[] { G("a"), G("b", chest: true), G("c", chest: true) }));

    // The popup's rule (GoalDetailsPopupViewModel): the button opens a chest only when the goal has an item AND a
    // gacha id. Gacha only is a plain claim (PR 20 review).
    [Theory]
    [InlineData("inventory.x", "gacha.y", true)]
    [InlineData(null, "gacha.y", false)]
    [InlineData("", "gacha.y", false)]
    [InlineData("inventory.x", null, false)]
    [InlineData("inventory.x", "", false)]
    [InlineData(null, null, false)]
    public void IsChest_FollowsThePopup(string? item, string? gacha, bool chest) => Assert.Equal(chest, GoalClaims.IsChest(item, gacha));
}
