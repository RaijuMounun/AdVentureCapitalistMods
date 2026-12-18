using AC.Logic;
using Xunit;

public class ResetTimerTests
{
    // Guards: at least 10 s of run, pending at least 0.5 x angels, R 2% under its peak for 5 s.
    private static ResetTimer Timer() => new ResetTimer(minRunSeconds: 10, minPendingRatio: 0.5, drop: 0.02, windowSeconds: 5);

    private static bool Feed(ResetTimer t, string run, double sec, double r, double pending = 100, double angels = 100)
        => t.Observe(run, sec, r, pending, angels);

    [Fact]
    public void Rising_NoReset()
    {
        var t = Timer();
        for (int s = 10; s <= 30; s++)
            Assert.False(Feed(t, "e:1", s, s));
    }

    [Fact]
    public void Peak_ThenSustainedDrop_Resets()
    {
        var t = Timer();
        Assert.False(Feed(t, "e:1", 20, 100));
        Assert.False(Feed(t, "e:1", 21, 97));
        Assert.False(Feed(t, "e:1", 24.9, 97));
        Assert.True(Feed(t, "e:1", 25, 97));
        Assert.Equal(100, t.PeakRate);
        Assert.Equal(20, t.PeakSecond);
    }

    [Fact]
    public void SmallDip_UnderTwoPercent_NoReset()
    {
        var t = Timer();
        Feed(t, "e:1", 20, 100);
        Assert.False(Feed(t, "e:1", 30, 98.1));
    }

    [Fact]
    public void ExactlyTwoPercent_Counts()
    {
        var t = Timer();
        Feed(t, "e:1", 20, 100);
        Assert.True(Feed(t, "e:1", 25, 98));
    }

    [Fact]
    public void DropThatRecovers_RestartsTheWindow()
    {
        var t = Timer();
        Feed(t, "e:1", 20, 100);
        Feed(t, "e:1", 22, 97);
        Assert.False(Feed(t, "e:1", 23, 101)); // new peak
        Assert.False(Feed(t, "e:1", 27, 97));
        Assert.True(Feed(t, "e:1", 28, 97));
    }

    [Fact]
    public void TooEarly_NoReset()
    {
        var t = Timer();
        Feed(t, "e:1", 1, 100);
        Assert.False(Feed(t, "e:1", 9.9, 50));
        Assert.True(Feed(t, "e:1", 10, 50));
    }

    [Fact]
    public void TooFewPending_NoReset()
    {
        var t = Timer();
        Feed(t, "e:1", 20, 100);
        Assert.False(Feed(t, "e:1", 30, 50, pending: 49.9, angels: 100));
        Assert.True(Feed(t, "e:1", 31, 50, pending: 50, angels: 100));
    }

    [Fact]
    public void NoAngelsYet_PendingGuardStillNeedsSomething()
    {
        var t = Timer();
        Feed(t, "e:1", 20, 100, pending: 0, angels: 0);
        Assert.False(Feed(t, "e:1", 30, 50, pending: 0, angels: 0));
        Assert.True(Feed(t, "e:1", 31, 50, pending: 1, angels: 0));
    }

    [Fact]
    public void NaNRate_Ignored()
    {
        var t = Timer();
        Feed(t, "e:1", 20, 100);
        Assert.False(Feed(t, "e:1", 30, double.NaN));
        Assert.Equal(100, t.PeakRate);
        Assert.True(Feed(t, "e:1", 31, 90));
    }

    [Fact]
    public void NewRun_ForgetsThePeak()
    {
        var t = Timer();
        Feed(t, "e:1", 20, 100);
        Assert.False(Feed(t, "e:2", 30, 50));
        Assert.Equal(50, t.PeakRate);
        Assert.Equal(30, t.PeakSecond);
    }

    [Fact]
    public void Fresh_HasNoPeak() => Assert.True(double.IsNaN(Timer().PeakRate));

    [Fact]
    public void EqualRate_KeepsTheFirstPeak()
    {
        var t = Timer();
        Feed(t, "e:1", 20, 100);
        Feed(t, "e:1", 22, 100);
        Assert.Equal(20, t.PeakSecond);
        Assert.True(Feed(t, "e:1", 25, 97));
    }

    // Run start unknown (after a launch or a planet switch): R is meaningless, so the doubling rule decides
    // (PR 17 review: a launch mid-run read a falling R and reset blindly).
    [Fact]
    public void UnknownStart_FallingRate_DoesNotReset()
    {
        var t = Timer();
        Assert.False(t.Observe("e:1", 0.25, 1000, 60, 100, startKnown: false));
        Assert.False(t.Observe("e:1", 12, 10, 60, 100, startKnown: false));
    }

    [Fact]
    public void UnknownStart_Doubled_Resets()
    {
        var t = Timer();
        Assert.False(t.Observe("e:1", 9.9, double.NaN, 100, 100, startKnown: false));
        Assert.True(t.Observe("e:1", 10, double.NaN, 100, 100, startKnown: false));
    }

    [Fact]
    public void UnknownStart_JustUnderDouble_No()
        => Assert.False(Timer().Observe("e:1", 20, 1, 99.9, 100, startKnown: false));

    [Fact]
    public void UnknownStart_NoAngels_NeedsSomePending()
    {
        Assert.False(Timer().Observe("e:1", 20, 1, 0, 0, startKnown: false));
        Assert.True(Timer().Observe("e:1", 20, 1, 1, 0, startKnown: false));
    }
}
