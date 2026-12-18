using System;
using AC.Logic;
using Xunit;

public class AngelMathTests
{
    [Fact] public void Multiplier_NoAngels_IsOne() => Assert.Equal(1.0, AngelMath.Multiplier(0, 0.02));
    [Fact] public void Multiplier_AddsTwoPercentEach() => Assert.Equal(161.26, AngelMath.Multiplier(8013, 0.02), 6);

    // Earth, rate 1: floor(sqrt(9 c / 1e11) / 2) (BasePrestigeService.CalculateAngelInvestors).
    [Fact] public void Lifetime_MatchesGame() => Assert.Equal(8077, AngelMath.LifetimeAngels(2.9e18, 1));
    [Fact] public void Lifetime_Floors() => Assert.Equal(3, AngelMath.LifetimeAngels(4.5e11, 1)); // sqrt(40.5) / 2 = 3.18
    [Fact] public void Lifetime_RateScales() => Assert.Equal(16154, AngelMath.LifetimeAngels(2.9e18, 2));
    [Fact] public void Lifetime_ZeroCash() => Assert.Equal(0, AngelMath.LifetimeAngels(0, 1));
    [Fact] public void Lifetime_NegativeCash_Zero() => Assert.Equal(0, AngelMath.LifetimeAngels(-5, 1));
    // PR 13 review: the game subtracts spent angels and never goes below 0.
    [Fact] public void Lifetime_MinusSpent() => Assert.Equal(8000, AngelMath.LifetimeAngels(2.9e18, 1, spent: 77));
    [Fact] public void Lifetime_SpentPastTotal_Zero() => Assert.Equal(0, AngelMath.LifetimeAngels(2.9e18, 1, spent: 9000));

    [Fact]
    public void GrowthRate_IsLogGainPerSecond()
    {
        double expected = Math.Log((1 + (100 + 100) * 0.02) / (1 + 100 * 0.02)) / 60;
        Assert.Equal(expected, AngelMath.ResetGrowthRate(100, 100, 0.02, 60), 12);
    }
    [Fact] public void GrowthRate_FirstReset() => Assert.Equal(Math.Log(1 + 50 * 0.02) / 10, AngelMath.ResetGrowthRate(0, 50, 0.02, 10), 12);
    [Fact] public void GrowthRate_NoPending_Zero() => Assert.Equal(0, AngelMath.ResetGrowthRate(100, 0, 0.02, 60));
    [Fact] public void GrowthRate_NoTime_NaN() => Assert.True(double.IsNaN(AngelMath.ResetGrowthRate(100, 50, 0.02, 0)));
    [Fact] public void GrowthRate_NegativeTime_NaN() => Assert.True(double.IsNaN(AngelMath.ResetGrowthRate(100, 50, 0.02, -1)));
    [Fact] public void GrowthRate_LongerRun_Lower() =>
        Assert.True(AngelMath.ResetGrowthRate(100, 50, 0.02, 120) < AngelMath.ResetGrowthRate(100, 50, 0.02, 60));
}

public class RunClockTests
{
    [Fact] public void Unknown_UntilAResetIsSeen()
    {
        var c = new RunClock();
        c.Update("earth", 3, 10);
        Assert.Null(c.RunSeconds("earth", 20));
    }

    [Fact] public void StartsAtTheReset()
    {
        var c = new RunClock();
        c.Update("earth", 0, 10);
        Assert.True(c.Update("earth", 1, 25));
        Assert.Equal(15, c.RunSeconds("earth", 40));
    }

    [Fact] public void SameCount_NoNewRun()
    {
        var c = new RunClock();
        c.Update("earth", 0, 10);
        c.Update("earth", 1, 25);
        Assert.False(c.Update("earth", 1, 30));
        Assert.Equal(15, c.RunSeconds("earth", 40));
    }

    [Fact] public void FirstUpdate_IsNotAReset() => Assert.False(new RunClock().Update("earth", 5, 1));

    // PR 13 review: each planet has its own reset counter; a switch is not a reset.
    [Fact] public void PlanetSwitch_IsNotAReset()
    {
        var c = new RunClock();
        c.Update("earth", 5, 0);
        Assert.False(c.Update("mars", 2, 10));
        Assert.Equal(0, c.ResetsSeen);
        Assert.Null(c.RunSeconds("mars", 20));
    }

    [Fact] public void PlanetSwitch_KeepsEachRunClock()
    {
        var c = new RunClock();
        c.Update("earth", 5, 0);
        c.Update("earth", 6, 10);
        c.Update("mars", 6, 20);
        Assert.Null(c.RunSeconds("mars", 30));
        c.Update("earth", 6, 40);
        Assert.Equal(40, c.RunSeconds("earth", 50));
    }

    [Fact] public void Resets_CountsThem()
    {
        var c = new RunClock();
        c.Update("earth", 0, 0);
        c.Update("earth", 1, 5);
        c.Update("earth", 2, 9);
        Assert.Equal(2, c.ResetsSeen);
        Assert.Equal(1, c.RunSeconds("earth", 10));
    }
}

public class RateTrackerTests
{
    [Fact] public void FirstSample_NaN() => Assert.True(double.IsNaN(new RateTracker().Sample("earth:1", 100, 0)));

    [Fact] public void PerSecond()
    {
        var r = new RateTracker();
        r.Sample("earth:1", 100, 0);
        Assert.Equal(50, r.Sample("earth:1", 200, 2));
    }

    // PR 13 review: a switch to a planet that earned more must not look like a huge rate.
    [Fact] public void KeyChange_NaN()
    {
        var r = new RateTracker();
        r.Sample("earth:1", 1e12, 0);
        Assert.True(double.IsNaN(r.Sample("mars:1", 5e15, 1)));
        Assert.Equal(1e15, r.Sample("mars:1", 6e15, 2));
    }

    [Fact] public void Drop_NaN()
    {
        var r = new RateTracker();
        r.Sample("earth:1", 100, 0);
        Assert.True(double.IsNaN(r.Sample("earth:1", 50, 1)));
    }

    [Fact] public void Flat_Zero()
    {
        var r = new RateTracker();
        r.Sample("earth:1", 100, 0);
        Assert.Equal(0, r.Sample("earth:1", 100, 1));
    }

    [Fact] public void NoTimePassed_NaN()
    {
        var r = new RateTracker();
        r.Sample("earth:1", 100, 5);
        Assert.True(double.IsNaN(r.Sample("earth:1", 200, 5)));
    }

    [Fact] public void Infinite_NaN()
    {
        var r = new RateTracker();
        r.Sample("earth:1", 100, 0);
        Assert.True(double.IsNaN(r.Sample("earth:1", double.PositiveInfinity, 1)));
    }
}

public class ProbeRowTests
{
    [Fact]
    public void Header_MatchesColumns() =>
        Assert.Equal(ProbeRow.Header.Split(',').Length, ProbeRow.Format(new double[ProbeRow.Columns.Length], "earth").Split(',').Length);

    // The CSV header is a file format the analysis scripts read: pinned on purpose.
    [Fact] public void Header_IsTheFileFormat() => Assert.Equal(
        "planet,realSeconds,runSeconds,cash,earnedThisRun,earnPerSecond,lifetimeCash,angels,pending,bonusPerAngel," +
        "multiplier,growthRate,timesPrestiged,businessesOwned,upgradesOwned,managersOwned,autoActions", ProbeRow.Header);

    [Fact]
    public void Format_InvariantAndRoundTrip()
    {
        var culture = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("tr-TR");
            var values = new double[ProbeRow.Columns.Length];
            values[0] = 1.5e18;
            values[1] = 0.1;
            string row = ProbeRow.Format(values, "earth");
            Assert.StartsWith("earth,1.5E+18,0.1,", row);
        }
        finally { System.Globalization.CultureInfo.CurrentCulture = culture; }
    }

    [Fact] public void Format_NaN_IsEmpty() =>
        Assert.Equal("earth,," + string.Join(",", new string('0', ProbeRow.Columns.Length - 1).ToCharArray()),
            ProbeRow.Format(Fill(double.NaN), "earth"));

    // PR 13 review: late game cash passes 1e308 and ToDouble() gives Infinity.
    [Fact] public void Format_Infinity_IsEmpty()
    {
        var v = new double[ProbeRow.Columns.Length];
        v[0] = double.PositiveInfinity;
        v[1] = double.NegativeInfinity;
        Assert.StartsWith("earth,,,0", ProbeRow.Format(v, "earth"));
    }

    [Fact] public void Format_WrongLength_Throws() =>
        Assert.Contains("expected 16 values, got 1", Assert.Throws<ArgumentException>(() => ProbeRow.Format(new double[1], "earth")).Message);
    [Fact] public void Format_NaN_InTheMiddle_IsEmpty()
    {
        var v = new double[ProbeRow.Columns.Length];
        v[3] = double.NaN;
        Assert.StartsWith("mars,0,0,0,,0", ProbeRow.Format(v, "mars"));
    }

    private static double[] Fill(double first)
    {
        var v = new double[ProbeRow.Columns.Length];
        v[0] = first;
        return v;
    }
}
