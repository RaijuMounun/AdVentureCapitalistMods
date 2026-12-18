using System.Collections.Generic;
using System.Linq;
using AC.Logic;
using Xunit;

public class AngelSpendTests
{
    private static AngelSpend.Candidate Out(string id, double cost, double g) => new AngelSpend.Candidate(id, cost, g, 0);
    private static AngelSpend.Candidate Eff(string id, double cost, double db) => new AngelSpend.Candidate(id, cost, 1, db);

    // Run state: A on hand, lifetime cash before the run T, expected pending P = ratio * A, bonus per angel b.
    private static AngelSpend.Run State(double a, double t = 0, double ratio = 1, double b = 0, double rate = 1, double maxFraction = 1)
        => new AngelSpend.Run(a, t, ratio, b, rate, maxFraction);

    [Fact]
    public void Lifetime_AndInverse()
    {
        // 9 * 1e11 / 1e11 = 9, sqrt = 3, /2 = 1.5, x rate 2 = 3
        Assert.Equal(3, AngelSpend.Lifetime(1e11, 2), 9);
        Assert.Equal(1e11, AngelSpend.CashFor(3, 2), 0);
        Assert.Equal(0, AngelSpend.Lifetime(-5, 1));
    }

    [Fact]
    public void Baseline_EndsWithAPlusP()
    {
        var run = State(1000, t: 1e20, ratio: 1.5, b: 0.05);
        Assert.Equal(2500, run.EndAngels(0, 1, 0), 3);
    }

    [Fact]
    public void NothingToBuy_EmptyPlan() => Assert.Empty(AngelSpend.Plan(new List<AngelSpend.Candidate>(), State(1000)));

    [Fact]
    public void TimesFive_AtThirtyPercent_NoBonus_Bought()
    {
        // T = 0, b = 0: ends with 0.7A + sqrt(5)A = 2.936A against 2A.
        var plan = AngelSpend.Plan(new[] { Out("x5", 300, 5) }, State(1000));
        var step = Assert.Single(plan);
        Assert.Equal("x5", step.Id);
        Assert.Equal(300, step.Cost);
        Assert.Equal(700 + 1000 * System.Math.Sqrt(5) - 2000, step.Gain, 6);
    }

    [Fact]
    public void AngelLossCutsIncome_BreakEvenNearHalf()
    {
        // b huge: income scales with angels on hand, so k = 5 (1 - x).
        // x = 0.5: 0.5 + sqrt(2.5) = 2.08 > 2, buy. x = 0.55: 0.45 + 1.5 = 1.95 < 2, skip.
        Assert.Single(AngelSpend.Plan(new[] { Out("x5", 500, 5) }, State(1000, b: 1e6)));
        Assert.Empty(AngelSpend.Plan(new[] { Out("x5", 550, 5) }, State(1000, b: 1e6)));
    }

    [Fact]
    public void LongLifetime_GainIsLinear_SoMoreIsWorthIt()
    {
        // x2 at 60% of A, b = 0. T = 0: 0.4 + sqrt(2) = 1.81 < 2, skip. T >> E: 0.4 + 2 = 2.4 > 2, buy.
        Assert.Empty(AngelSpend.Plan(new[] { Out("x2", 600, 2) }, State(1000)));
        var step = Assert.Single(AngelSpend.Plan(new[] { Out("x2", 600, 2) }, State(1000, t: 1e40)));
        Assert.InRange(step.Gain, 399, 401);
    }

    [Fact]
    public void Effectiveness_RaisesIncome()
    {
        // A = 1000, b = 1 (income ~ A), +1 doubles income: k = (1 + 999*2) / 1001 ~ 1.998, cost 1.
        var step = Assert.Single(AngelSpend.Plan(new[] { Eff("eff", 1, 1) }, State(1000, b: 1)));
        Assert.Equal(999 + 1000 * System.Math.Sqrt(1999.0 / 1001) - 2000, step.Gain, 6);
    }

    [Fact]
    public void Guard_MaxFractionOfStartingAngels()
    {
        Assert.Empty(AngelSpend.Plan(new[] { Out("x5", 300, 5) }, State(1000, maxFraction: 0.29)));
        Assert.Single(AngelSpend.Plan(new[] { Out("x5", 300, 5) }, State(1000, maxFraction: 0.3)));
    }

    [Fact]
    public void Guard_CountsWhatIsAlreadySpent()
    {
        // Each alone fits in 50%, both do not.
        var plan = AngelSpend.Plan(new[] { Out("a", 300, 5), Out("b", 300, 5) }, State(1000, maxFraction: 0.5));
        Assert.Single(plan);
    }

    [Fact]
    public void CannotSpendMoreThanOnHand()
    {
        Assert.Empty(AngelSpend.Plan(new[] { Out("x99", 1001, 1e9) }, State(1000, maxFraction: 2)));
    }

    [Fact]
    public void Greedy_BestFirst_ThenRecomputes()
    {
        // b = 0, T = 0: x9 alone ends with 0.9A + 3A, x5 alone with 0.9A + 2.24A, so x9 first; x5 still pays after.
        var plan = AngelSpend.Plan(new[] { Out("x5", 100, 5), Out("x9", 100, 9) }, State(1000));
        Assert.Equal(new[] { "x9", "x5" }, plan.Select(s => s.Id).ToArray());
        Assert.Equal(900 + 3000 - 2000, plan[0].Gain, 6);
        Assert.Equal(800 + 1000 * System.Math.Sqrt(45) - 3900, plan[1].Gain, 6);
    }

    [Fact]
    public void Greedy_StopsWhenTheNextNoLongerPays()
    {
        // b huge, k = g (1 - x). x5 at 40%: 0.6 + sqrt(3) = 2.33 > 2. Then x1.2 at 10% more:
        // from 0.6 + sqrt(5*0.6) to 0.5 + sqrt(6*0.5): 2.332 -> 2.232, worse: stop.
        var plan = AngelSpend.Plan(new[] { Out("x5", 400, 5), Out("x1.2", 100, 1.2) }, State(1000, b: 1e9));
        Assert.Equal(new[] { "x5" }, plan.Select(s => s.Id).ToArray());
    }

    [Fact]
    public void ZeroGain_NotBought() => Assert.Empty(AngelSpend.Plan(new[] { Out("x1", 0, 1) }, State(1000)));

    [Fact]
    public void ExpectedRatio_Scales()
    {
        // b = 0, T = 0, x4 for 500: 0.5A + 2P vs A + P. P = 0.4A: 1.3 vs 1.4 skip. P = A: 2.5 vs 2 buy.
        Assert.Empty(AngelSpend.Plan(new[] { Out("x4", 500, 4) }, State(1000, ratio: 0.4)));
        Assert.Single(AngelSpend.Plan(new[] { Out("x4", 500, 4) }, State(1000, ratio: 1)));
    }

    [Fact]
    public void AllAngels_IsAffordable()
        => Assert.Single(AngelSpend.Plan(new[] { Out("x9", 1000, 9) }, State(1000, maxFraction: 2)));

    [Fact]
    public void Effectiveness_Adds()
    {
        // Second +1 counts the first: k2 = (1 + 998 * 3) / 1001.
        var plan = AngelSpend.Plan(new[] { Eff("e1", 1, 1), Eff("e2", 1, 1) }, State(1000, b: 1));
        Assert.Equal(2, plan.Count);
        double end1 = 999 + 1000 * System.Math.Sqrt(1999.0 / 1001);
        double end2 = 998 + 1000 * System.Math.Sqrt(2995.0 / 1001);
        Assert.Equal(end2 - end1, plan[1].Gain, 6);
    }


    // Mid-run: the earnings already made are not multiplied, only the rest of the run (Eren, 2026-12-19: runs are so
    // fast that "decide only in the first 10%" never let it decide).
    private static AngelSpend.Run Mid(double earnedShare)
    {
        double total = AngelSpend.CashFor(1000, 1); // T = 0, P = A = 1000
        return new AngelSpend.Run(1000, 0, 1, 0, 1, 1, earnedShare * total);
    }

    [Fact] public void Mid_Baseline_StillAPlusP() => Assert.Equal(2000, Mid(0.5).EndAngels(0, 1, 0), 6);

    [Fact]
    public void Mid_OnlyTheRestIsMultiplied()
        // Half earned, x4 on the other half: L(0.5E + 2E) = 1000 * sqrt(2.5).
        => Assert.Equal(1000 + 1000 * System.Math.Sqrt(2.5), Mid(0.5).EndAngels(0, 4, 0), 6);

    [Fact]
    public void Mid_AllEarned_NothingPays()
        => Assert.Empty(AngelSpend.Plan(new[] { Out("x9", 1, 9) }, Mid(1)));

    [Fact]
    public void Mid_MoreThanExpected_NothingLeftToMultiply()
        => Assert.Equal(1000 + 1000 * System.Math.Sqrt(1.5) - 5, Mid(1.5).EndAngels(5, 9, 0), 6);
}
