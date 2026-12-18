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
        c.Update(timesPrestiged: 3, now: 10);
        Assert.Null(c.RunSeconds(20));
    }

    [Fact] public void StartsAtTheReset()
    {
        var c = new RunClock();
        c.Update(0, 10);
        Assert.True(c.Update(1, 25));
        Assert.Equal(15, c.RunSeconds(40));
    }

    [Fact] public void SameCount_NoNewRun()
    {
        var c = new RunClock();
        c.Update(0, 10);
        c.Update(1, 25);
        Assert.False(c.Update(1, 30));
        Assert.Equal(15, c.RunSeconds(40));
    }

    [Fact] public void FirstUpdate_IsNotAReset() => Assert.False(new RunClock().Update(5, 1));

    [Fact] public void Resets_CountsThem()
    {
        var c = new RunClock();
        c.Update(0, 0);
        c.Update(1, 5);
        c.Update(2, 9);
        Assert.Equal(2, c.ResetsSeen);
        Assert.Equal(1, c.RunSeconds(10));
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
