using System.Collections.Generic;
using AC.Logic;
using Xunit;

public class ItemGoalsTests
{
    private static ItemOption Warp(string id, double hours, double owned = 1) =>
        new ItemOption("inv." + id, id, hours, hours * 3600, owned);

    private static ItemOption Juicer(string id, double power, double seconds, double owned = 1) =>
        new ItemOption("inv." + id, id, power, seconds, owned);

    private static bool Any(ItemOption _) => true;

    [Theory]
    [InlineData("time.warp.1h", ItemGoalKind.TimeWarp)]
    [InlineData("time.warp.free", ItemGoalKind.TimeWarp)]
    [InlineData("profit.juicer.x3.4h", ItemGoalKind.ProfitJuicer)]
    public void KindOf_Families(string id, ItemGoalKind kind) => Assert.Equal(kind, ItemGoals.KindOf(id));

    [Theory]
    [InlineData("multiplier.x3")]
    [InlineData("angel.claim")]
    [InlineData("profit.juicer")]
    public void KindOf_Other_Null(string id) => Assert.Null(ItemGoals.KindOf(id));

    [Theory]
    [InlineData("time.warp.free", true)]
    [InlineData("time.warp.ad.watch", true)]
    [InlineData("time.warp.express.4h", true)]
    [InlineData("time.warp.1h", false)]
    public void IsExcluded(string id, bool excluded) => Assert.Equal(excluded, ItemGoals.IsExcluded(id));

    [Theory]
    [InlineData("time.warp.any", ItemGoalKind.TimeWarp, "time.warp.1h", true)]
    [InlineData("time.warp.4h", ItemGoalKind.TimeWarp, "time.warp.4h", true)]
    [InlineData("time.warp.4h", ItemGoalKind.TimeWarp, "time.warp.1h", false)]
    [InlineData("profit.juicer.any", ItemGoalKind.ProfitJuicer, "profit.juicer.x2.1h", true)]
    [InlineData("profit.juicer.any", ItemGoalKind.TimeWarp, "time.warp.1h", false)]
    [InlineData("time.warp.any", ItemGoalKind.TimeWarp, "profit.juicer.x2.1h", false)]
    [InlineData("time.warp.any", ItemGoalKind.ProfitJuicer, "profit.juicer.x2.1h", false)]
    public void Counts(string target, ItemGoalKind kind, string id, bool counts) =>
        Assert.Equal(counts, ItemGoals.Counts(target, kind, id));

    [Fact]
    public void Pick_TimeWarp_Shortest()
    {
        var items = new List<ItemOption> { Warp("time.warp.4h", 4), Warp("time.warp.1h", 1), Warp("time.warp.24h", 24) };
        Assert.Equal("time.warp.1h", ItemGoals.Pick(ItemGoalKind.TimeWarp, "time.warp.any", items, Any)!.ConsumableId);
    }

    [Fact]
    public void Pick_TimeWarp_BySecondsNotPower()
    {
        // 30 minutes has the larger Power number but the shorter time.
        var items = new List<ItemOption>
        {
            new ItemOption("i1", "time.warp.1h", 1, 3600, 1), new ItemOption("i30", "time.warp.30m", 30, 1800, 1),
        };
        Assert.Equal("time.warp.30m", ItemGoals.Pick(ItemGoalKind.TimeWarp, "time.warp.any", items, Any)!.ConsumableId);
    }

    [Fact]
    public void Pick_SkipsNotOwned()
    {
        var items = new List<ItemOption> { Warp("time.warp.1h", 1, owned: 0.5), Warp("time.warp.4h", 4) };
        Assert.Equal("time.warp.4h", ItemGoals.Pick(ItemGoalKind.TimeWarp, "time.warp.any", items, Any)!.ConsumableId);
    }

    [Fact]
    public void Pick_OwnedExactlyOne_Usable()
    {
        var items = new List<ItemOption> { Warp("time.warp.1h", 1, owned: 1) };
        Assert.NotNull(ItemGoals.Pick(ItemGoalKind.TimeWarp, "time.warp.any", items, Any));
    }

    [Fact]
    public void Pick_SkipsFreeAndExpress()
    {
        var items = new List<ItemOption>
        {
            Warp("time.warp.free", 0.5), Warp("time.warp.express.1h", 0.1), Warp("time.warp.24h", 24),
        };
        Assert.Equal("time.warp.24h", ItemGoals.Pick(ItemGoalKind.TimeWarp, "time.warp.any", items, Any)!.ConsumableId);
    }

    [Fact]
    public void Pick_UnknownTime_NeverChosen()
    {
        var items = new List<ItemOption>
        {
            new ItemOption("i?", "time.warp.odd", 1, double.NaN, 1), Warp("time.warp.4h", 4),
        };
        Assert.Equal("time.warp.4h", ItemGoals.Pick(ItemGoalKind.TimeWarp, "time.warp.any", items, Any)!.ConsumableId);
        Assert.Null(ItemGoals.Pick(ItemGoalKind.TimeWarp, "time.warp.any", new List<ItemOption> { items[0] }, Any));
    }

    [Fact]
    public void Pick_SkipsAdWatch()
    {
        var items = new List<ItemOption> { Warp("time.warp.ad.watch", 0.5), Warp("time.warp.4h", 4) };
        Assert.Equal("time.warp.4h", ItemGoals.Pick(ItemGoalKind.TimeWarp, "time.warp.any", items, Any)!.ConsumableId);
    }

    [Fact]
    public void Pick_FreeTarget_UsesNothing()
    {
        // The free time warp is a button; a goal that names it is left alone.
        var items = new List<ItemOption> { Warp("time.warp.1h", 1) };
        Assert.Null(ItemGoals.Pick(ItemGoalKind.TimeWarp, "time.warp.free", items, Any));
    }

    [Fact]
    public void Pick_OnlyWhatCounts()
    {
        var items = new List<ItemOption> { Warp("time.warp.1h", 1), Warp("time.warp.4h", 4) };
        Assert.Equal("time.warp.4h", ItemGoals.Pick(ItemGoalKind.TimeWarp, "time.warp.4h", items, Any)!.ConsumableId);
    }

    [Fact]
    public void Pick_RespectsAllowed()
    {
        var items = new List<ItemOption> { Juicer("profit.juicer.x2.1h", 2, 3600), Juicer("profit.juicer.x3.1h", 3, 3600) };
        var pick = ItemGoals.Pick(ItemGoalKind.ProfitJuicer, "profit.juicer.any", items, o => o.Power == 3);
        Assert.Equal("profit.juicer.x3.1h", pick!.ConsumableId);
    }

    [Fact]
    public void Pick_Juicer_LowestPowerThenShortest()
    {
        var items = new List<ItemOption>
        {
            Juicer("profit.juicer.x3.1h", 3, 3600), Juicer("profit.juicer.x2.4h", 2, 14400),
            Juicer("profit.juicer.x2.1h", 2, 3600),
        };
        Assert.Equal("profit.juicer.x2.1h", ItemGoals.Pick(ItemGoalKind.ProfitJuicer, "profit.juicer.any", items, Any)!.ConsumableId);
    }

    [Fact]
    public void Pick_Juicer_PowerBeforeTime()
    {
        var items = new List<ItemOption> { Juicer("profit.juicer.x3.1h", 3, 60), Juicer("profit.juicer.x2.4h", 2, 14400) };
        Assert.Equal("profit.juicer.x2.4h", ItemGoals.Pick(ItemGoalKind.ProfitJuicer, "profit.juicer.any", items, Any)!.ConsumableId);
    }

    [Fact]
    public void Pick_TieBrokenById()
    {
        var items = new List<ItemOption> { Warp("time.warp.b", 1), Warp("time.warp.a", 1) };
        Assert.Equal("time.warp.a", ItemGoals.Pick(ItemGoalKind.TimeWarp, "time.warp.any", items, Any)!.ConsumableId);
    }

    [Fact]
    public void Pick_Nothing_Null()
    {
        Assert.Null(ItemGoals.Pick(ItemGoalKind.TimeWarp, "time.warp.any", new List<ItemOption>(), Any));
        var items = new List<ItemOption> { Warp("time.warp.1h", 1) };
        Assert.Null(ItemGoals.Pick(ItemGoalKind.TimeWarp, "time.warp.any", items, _ => false));
    }

    [Theory]
    [InlineData(30, "Minutes", 1800)]
    [InlineData(4, "Hours", 14400)]
    [InlineData(2, "Days", 172800)]
    public void Seconds_Units(double power, string unit, double seconds) => Assert.Equal(seconds, ItemGoals.Seconds(power, unit));

    [Fact]
    public void Seconds_Unknown_NaN() => Assert.True(double.IsNaN(ItemGoals.Seconds(1, "Weeks")));

    [Fact]
    public void Option_ToString_IsId() => Assert.Equal("time.warp.1h", Warp("time.warp.1h", 1).ToString());
}
