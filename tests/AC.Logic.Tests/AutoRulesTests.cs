using System.Collections.Generic;
using AC.Logic;
using Xunit;

public class AutoRulesTests
{
    private static List<Candidate> List(params (string id, double cost)[] items)
    {
        var list = new List<Candidate>();
        foreach (var (id, cost) in items)
            list.Add(new Candidate(id, cost));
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

    [Fact] public void Pick_Cheapest() => Assert.Equal("b", AutoRules.PickCheapest(List(("a", 30), ("b", 10), ("c", 20)), 100, 100)?.Id);
    [Fact] public void Pick_TieTakesFirst() => Assert.Equal("a", AutoRules.PickCheapest(List(("a", 10), ("b", 10)), 100, 100)?.Id);
    [Fact] public void Pick_CheapestTooExpensive_IsNone() => Assert.Null(AutoRules.PickCheapest(List(("a", 300), ("b", 200)), 100, 100));
    [Fact] public void Pick_ExactlyAffordable() => Assert.Equal("a", AutoRules.PickCheapest(List(("a", 100)), 100, 100)?.Id);
    [Fact] public void Pick_RespectsSpendPercent() => Assert.Null(AutoRules.PickCheapest(List(("a", 60)), 100, 50));
    [Fact] public void Pick_AtSpendPercent() => Assert.Equal("a", AutoRules.PickCheapest(List(("a", 50)), 100, 50)?.Id);
    [Fact] public void Pick_Empty_IsNone() => Assert.Null(AutoRules.PickCheapest(List(), 100, 100));
    [Fact] public void Pick_SkipsNaNCost() => Assert.Equal("b", AutoRules.PickCheapest(List(("a", double.NaN), ("b", 50)), 100, 100)?.Id);
    [Fact] public void Pick_SkipsNegativeCost() => Assert.Equal("b", AutoRules.PickCheapest(List(("a", -1), ("b", 50)), 100, 100)?.Id);
    [Fact] public void Pick_ZeroCostAllowed() => Assert.Equal("a", AutoRules.PickCheapest(List(("a", 0), ("b", 50)), 100, 100)?.Id);
    [Fact] public void Pick_KeepsCost() => Assert.Equal(10, AutoRules.PickCheapest(List(("a", 10)), 100, 100)!.Value.Cost);
    [Fact] public void Cheapest_IgnoresCash() => Assert.Equal("b", AutoRules.Cheapest(List(("a", 300), ("b", 200)))?.Id);
    [Fact] public void Cheapest_Empty_IsNone() => Assert.Null(AutoRules.Cheapest(List()));
    [Fact] public void Cheapest_SkipsNaN() => Assert.Equal("b", AutoRules.Cheapest(List(("a", double.NaN), ("b", 200)))?.Id);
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
