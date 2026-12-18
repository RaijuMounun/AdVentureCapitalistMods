using System.Collections.Generic;
using AC.Logic;
using Xunit;

public class AutoRulesTests
{
    private const string Cash = "currency.earth.primary";
    private static readonly HashSet<string> None = new HashSet<string>();

    private static List<Candidate> List(params (string id, double cost)[] items)
    {
        var list = new List<Candidate>();
        foreach (var (id, cost) in items)
            list.Add(new Candidate(id, cost, Cash, 1));
        return list;
    }

    [Fact] public void SpendLimit_Full() => Assert.Equal(1000, AutoRules.SpendLimit(1000, 100));
    [Fact] public void SpendLimit_Half() => Assert.Equal(500, AutoRules.SpendLimit(1000, 50));
    [Fact] public void SpendLimit_Over100_Clamped() => Assert.Equal(1000, AutoRules.SpendLimit(1000, 250));
    [Fact] public void SpendLimit_Below1_Clamped() => Assert.Equal(10, AutoRules.SpendLimit(1000, 0));
    [Fact] public void SpendLimit_AtOne() => Assert.Equal(10, AutoRules.SpendLimit(1000, 1));
    [Fact] public void SpendLimit_NaNPercent_IsDefault100() => Assert.Equal(1000, AutoRules.SpendLimit(1000, double.NaN));
    [Fact] public void SpendLimit_NegativeCash_IsZero() => Assert.Equal(0, AutoRules.SpendLimit(-5, 100));
    [Fact] public void SpendLimit_NaNCash_IsZero() => Assert.Equal(0, AutoRules.SpendLimit(double.NaN, 100));

    [Fact] public void Pick_Cheapest() => Assert.Equal("b", AutoRules.PickCheapest(Cash, None, List(("a", 30), ("b", 10), ("c", 20)), 100, 100)?.Id);
    [Fact] public void Pick_TieTakesFirst() => Assert.Equal("a", AutoRules.PickCheapest(Cash, None, List(("a", 10), ("b", 10)), 100, 100)?.Id);
    [Fact] public void Pick_CheapestTooExpensive_IsNone() => Assert.Null(AutoRules.PickCheapest(Cash, None, List(("a", 300), ("b", 200)), 100, 100));
    [Fact] public void Pick_ExactlyAffordable() => Assert.Equal("a", AutoRules.PickCheapest(Cash, None, List(("a", 100)), 100, 100)?.Id);
    [Fact] public void Pick_RespectsSpendPercent() => Assert.Null(AutoRules.PickCheapest(Cash, None, List(("a", 60)), 100, 50));
    [Fact] public void Pick_AtSpendPercent() => Assert.Equal("a", AutoRules.PickCheapest(Cash, None, List(("a", 50)), 100, 50)?.Id);
    [Fact] public void Pick_Empty_IsNone() => Assert.Null(AutoRules.PickCheapest(Cash, None, List(), 100, 100));
    [Fact] public void Pick_SkipsNaNCost() => Assert.Equal("b", AutoRules.PickCheapest(Cash, None, List(("a", double.NaN), ("b", 50)), 100, 100)?.Id);
    [Fact] public void Pick_SkipsNegativeCost() => Assert.Equal("b", AutoRules.PickCheapest(Cash, None, List(("a", -1), ("b", 50)), 100, 100)?.Id);
    [Fact] public void Pick_ZeroCostAllowed() => Assert.Equal("a", AutoRules.PickCheapest(Cash, None, List(("a", 0), ("b", 50)), 100, 100)?.Id);
    [Fact] public void Pick_KeepsCost() => Assert.Equal(10, AutoRules.PickCheapest(Cash, None, List(("a", 10)), 100, 100)!.Value.Cost);
    [Fact] public void Cheapest_IgnoresCash() => Assert.Equal("b", AutoRules.Cheapest(Cash, None, List(("a", 300), ("b", 200)))?.Id);
    [Fact] public void Cheapest_Empty_IsNone() => Assert.Null(AutoRules.Cheapest(Cash, None, List()));
    [Fact] public void Cheapest_SkipsNaN() => Assert.Equal("b", AutoRules.Cheapest(Cash, None, List(("a", double.NaN), ("b", 200)))?.Id);

    // Review findings on PR 8.
    [Fact] public void OtherCurrency_IsDropped() =>
        Assert.Equal("b", AutoRules.Cheapest(Cash, None, new List<Candidate> { new Candidate("a", 1, "currency.event.primary", 1), new Candidate("b", 5, Cash, 1) })?.Id);
    [Fact] public void ZeroAmount_IsDropped() =>
        Assert.Equal("b", AutoRules.Cheapest(Cash, None, new List<Candidate> { new Candidate("a", 0, Cash, 0), new Candidate("b", 5, Cash, 1) })?.Id);
    [Fact] public void NegativeAmount_IsDropped() =>
        Assert.Null(AutoRules.Cheapest(Cash, None, new List<Candidate> { new Candidate("a", 0, Cash, -2) }));
    [Fact] public void TinyPositiveAmount_IsKept() =>
        Assert.Equal("a", AutoRules.Cheapest(Cash, None, new List<Candidate> { new Candidate("a", 0, Cash, 0.5) })?.Id);
    [Fact] public void Skipped_IsDropped() =>
        Assert.Equal("b", AutoRules.Cheapest(Cash, new HashSet<string> { "a" }, List(("a", 1), ("b", 5)))?.Id);
    [Fact] public void Candidate_KeepsFields()
    {
        var c = new Candidate("a", 2, Cash, 3);
        Assert.Equal(("a", 2.0, Cash, 3.0), (c.Id, c.Cost, c.Currency, c.Amount));
    }
}

public class FailureCooldownTests
{
    [Fact] public void FailedId_IsBlockedUntilCooldownEnds()
    {
        var f = new FailureCooldown(10);
        f.Fail("a", 100);
        Assert.Contains("a", f.Blocked(109.9));
        Assert.DoesNotContain("a", f.Blocked(110));
    }

    [Fact] public void OtherIds_NotBlocked()
    {
        var f = new FailureCooldown(10);
        f.Fail("a", 100);
        Assert.Single(f.Blocked(105));
    }

    [Fact] public void Empty() => Assert.Empty(new FailureCooldown(10).Blocked(0));
}

public class ErrorStreakTests
{
    [Fact] public void TripsAtLimit()
    {
        var s = new ErrorStreak(3);
        Assert.False(s.Record(false));
        Assert.False(s.Record(false));
        Assert.True(s.Record(false));
    }

    [Fact] public void SuccessResets()
    {
        var s = new ErrorStreak(2);
        s.Record(false);
        s.Record(true);
        Assert.False(s.Record(false));
    }

    [Fact] public void SuccessNeverTrips() => Assert.False(new ErrorStreak(1).Record(true));

    [Fact] public void LimitBelowOne_IsOne() => Assert.True(new ErrorStreak(0).Record(false));
}

public class ActionLogTests
{
    [Fact] public void NewestFirst()
    {
        var log = new ActionLog(3);
        log.Add("a"); log.Add("b");
        Assert.Equal(new[] { "b", "a" }, log.Entries);
    }

    [Fact] public void DropsOldestPastCapacity()
    {
        var log = new ActionLog(2);
        log.Add("a"); log.Add("b"); log.Add("c");
        Assert.Equal(new[] { "c", "b" }, log.Entries);
    }

    [Fact] public void ExactlyAtCapacity_KeepsAll()
    {
        var log = new ActionLog(2);
        log.Add("a"); log.Add("b");
        Assert.Equal(2, log.Entries.Count);
    }

    [Fact] public void CapacityBelowOne_IsOne()
    {
        var log = new ActionLog(0);
        log.Add("a"); log.Add("b");
        Assert.Equal(new[] { "b" }, log.Entries);
    }

    [Fact] public void Empty() => Assert.Empty(new ActionLog(5).Entries);
}

public class EventGateTests
{
    [Fact] public void Planet_Runs() => Assert.True(AutoRules.AllowedHere(isEvent: false, runOnEvents: false));
    [Fact] public void Event_PausedByDefault() => Assert.False(AutoRules.AllowedHere(isEvent: true, runOnEvents: false));
    [Fact] public void Planet_RunsWithSettingOn() => Assert.True(AutoRules.AllowedHere(isEvent: false, runOnEvents: true));
    [Fact] public void Event_RunsWhenAllowed() => Assert.True(AutoRules.AllowedHere(isEvent: true, runOnEvents: true));
}

public class ActionLogTotalTests
{
    [Fact]
    public void Total_CountsPastCapacity()
    {
        var log = new ActionLog(2);
        log.Add("a");
        log.Add("b");
        log.Add("c");
        Assert.Equal(3, log.Total);
        Assert.Equal(2, log.Entries.Count);
    }

    [Fact] public void Total_StartsAtZero() => Assert.Equal(0, new ActionLog(5).Total);
}
