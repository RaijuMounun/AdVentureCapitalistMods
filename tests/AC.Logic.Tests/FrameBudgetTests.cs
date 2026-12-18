using System;
using AC.Logic;
using Xunit;

public class FrameBudgetTests
{
    [Fact] public void Allows_UnderBoth() => Assert.True(new FrameBudget(50, 3).Allows(49, 2.9));
    [Fact] public void Stops_AtPurchaseCap() => Assert.False(new FrameBudget(50, 3).Allows(50, 0));
    [Fact] public void Stops_AtTimeCap() => Assert.False(new FrameBudget(50, 3).Allows(0, 3));
    [Fact] public void ZeroCap_AllowsNothing() => Assert.False(new FrameBudget(0, 3).Allows(0, 0));

    [Fact]
    public void Drain_BuysUntilNothingLeft()
    {
        int left = 5;
        int bought = new FrameBudget(50, 3).Drain(() => left-- > 0, () => 0);
        Assert.Equal(5, bought);
    }

    [Fact]
    public void Drain_StopsAtCap()
    {
        int calls = 0;
        Assert.Equal(3, new FrameBudget(3, 3).Drain(() => { calls++; return true; }, () => 0));
        Assert.Equal(3, calls);
    }

    [Fact]
    public void Drain_StopsWhenTimeRunsOut()
    {
        double ms = 0;
        int bought = new FrameBudget(50, 3).Drain(() => { ms += 1; return true; }, () => ms);
        Assert.Equal(3, bought);
    }

    [Fact]
    public void Drain_SharesTheBudgetAcrossCategories()
    {
        var budget = new FrameBudget(4, 3);
        var frame = budget.StartFrame();
        Assert.Equal(3, frame.Drain(() => true, () => 0, maxThisCall: 3));
        Assert.Equal(1, frame.Drain(() => true, () => 0));
        Assert.Equal(0, frame.Drain(() => true, () => 0));
    }

    [Fact]
    public void Drain_NothingAffordable_Zero() => Assert.Equal(0, new FrameBudget(50, 3).Drain(() => false, () => 0));
}
