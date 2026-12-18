using AC.Logic;
using Xunit;

public class SafeAngelTests
{
    // QuickBuyUpgradeService.GetQuickPurchaseableUpgradeDefinitions: list order, cumulative cost <= 1% of angels,
    // stops at the first that does not fit.
    [Fact] public void TakesThePrefixThatFits() => Assert.Equal((2, 90.0), SafeAngel.Plan(new double[] { 40, 50, 20 }, 10_000));
    [Fact] public void ExactlyOnePercent_Fits() => Assert.Equal((1, 100.0), SafeAngel.Plan(new double[] { 100 }, 10_000));
    [Fact] public void StopsAtFirstMisfit_EvenIfLaterFits() => Assert.Equal((0, 0.0), SafeAngel.Plan(new double[] { 101, 1 }, 10_000));
    [Fact] public void NoAngels_Nothing() => Assert.Equal((0, 0.0), SafeAngel.Plan(new double[] { 1 }, 0));
    [Fact] public void Empty_Nothing() => Assert.Equal((0, 0.0), SafeAngel.Plan(new double[0], 10_000));
    [Fact] public void AllFit() => Assert.Equal((3, 6.0), SafeAngel.Plan(new double[] { 1, 2, 3 }, 10_000));
}

public class OncePerRunTests
{
    [Fact] public void FirstTime_True() => Assert.True(new OncePerRun().Take("earth:1"));

    [Fact]
    public void SameRun_OnlyOnce()
    {
        var once = new OncePerRun();
        once.Take("earth:1");
        Assert.False(once.Take("earth:1"));
    }

    [Fact]
    public void NewRunOrPlanet_AgainOnce()
    {
        var once = new OncePerRun();
        once.Take("earth:1");
        Assert.True(once.Take("earth:2"));
        Assert.True(once.Take("moon:2"));
        Assert.False(once.Take("earth:2"));
    }
}

public class SafeAngelQueueTests
{
    private static SafeAngelQueue Queue(params string[] ids)
    {
        var q = new SafeAngelQueue();
        q.Start(ids);
        return q;
    }

    [Fact]
    public void DryRun_BuysNothing_AndKeepsTheQueue()
    {
        var q = Queue("a");
        Assert.Null(q.Next(dryRun: true, id => 10, angels: 10_000));
        Assert.Equal(1, q.Count);
        Assert.Equal("a", q.Next(dryRun: false, id => 10, angels: 10_000));
    }

    [Fact]
    public void GivesInOrder_AndCounts()
    {
        var q = Queue("a", "b");
        Assert.Equal("a", q.Next(false, id => 10, 10_000));
        Assert.Equal(1, q.Count);
        Assert.Equal("b", q.Next(false, id => 10, 10_000));
        Assert.Null(q.Next(false, id => 10, 10_000));
        Assert.Equal(0, q.Count);
    }

    [Fact]
    public void SkipsOwned()
    {
        var q = Queue("a", "b");
        Assert.Equal("b", q.Next(false, id => id == "a" ? (double?)null : 10, 10_000));
    }

    [Fact]
    public void AboveOnePercent_StopsTheRun()
    {
        var q = Queue("a", "b");
        Assert.Null(q.Next(false, id => id == "a" ? 101 : 1, 10_000));
        Assert.Equal(0, q.Count);
    }

    [Fact]
    public void ExactlyOnePercent_Buys() => Assert.Equal("a", Queue("a").Next(false, id => 100, 10_000));

    [Fact]
    public void Start_ReplacesTheOldQueue()
    {
        var q = Queue("a");
        q.Start(new[] { "b" });
        Assert.Equal("b", q.Next(false, id => 1, 10_000));
    }
}
