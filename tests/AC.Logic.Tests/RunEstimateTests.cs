using AC.Logic;
using Xunit;

public class RunEstimateTests
{
    // Earned 1000 before we started watching; 10 s of watching added 100 (10/s): the run had been going 100 s.
    [Fact] public void BackDatesByEarnedOverRate() => Assert.Equal(100.0, RunEstimate.SecondsBefore(1000, 1100, 10));
    [Fact] public void WatchingFromTheStart_Zero() => Assert.Equal(0.0, RunEstimate.SecondsBefore(0, 50, 10));
    [Fact] public void AtMinimumWatch_Estimates() => Assert.Equal(20.0, RunEstimate.SecondsBefore(200, 300, RunEstimate.MinWatchSeconds));
    [Fact] public void MinWatchIs10() => Assert.Equal(10.0, RunEstimate.MinWatchSeconds);
    [Fact] public void TooShortWatch_NaN() => Assert.True(double.IsNaN(RunEstimate.SecondsBefore(1000, 1100, 9.9)));
    [Fact] public void NoGain_NaN() => Assert.True(double.IsNaN(RunEstimate.SecondsBefore(1000, 1000, 30)));
    [Fact] public void Drop_NaN() => Assert.True(double.IsNaN(RunEstimate.SecondsBefore(1000, 900, 30)));
    [Fact] public void InfiniteNow_NaN() => Assert.True(double.IsNaN(RunEstimate.SecondsBefore(1000, double.PositiveInfinity, 30)));
    [Fact] public void InfiniteStart_NaN() => Assert.True(double.IsNaN(RunEstimate.SecondsBefore(double.PositiveInfinity, double.PositiveInfinity, 30)));
    [Fact] public void NaNInput_NaN() => Assert.True(double.IsNaN(RunEstimate.SecondsBefore(double.NaN, 1100, 30)));
    [Fact] public void NegativeStart_NaN() => Assert.True(double.IsNaN(RunEstimate.SecondsBefore(-5, 1100, 30)));
    [Fact] public void HugeNumbers_Work() => Assert.Equal(1000.0, RunEstimate.SecondsBefore(1e236, 1e236 + 1e234, 10), 6);
}
