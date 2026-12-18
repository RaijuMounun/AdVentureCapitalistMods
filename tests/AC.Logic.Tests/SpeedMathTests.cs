using AC.Logic;
using Xunit;

public class SpeedMathTests
{
    [Fact] public void Times10_AddsNineDeltas() => Assert.Equal(900L, SpeedMath.ExtraTicks(100, 10));
    [Fact] public void Times2_AddsOneDelta() => Assert.Equal(100L, SpeedMath.ExtraTicks(100, 2));
    [Fact] public void Fractional_RoundsDown() => Assert.Equal(50L, SpeedMath.ExtraTicks(100, 1.5));
    [Fact] public void One_AddsNothing() => Assert.Equal(0L, SpeedMath.ExtraTicks(100, 1));
    [Fact] public void BelowOne_AddsNothing() => Assert.Equal(0L, SpeedMath.ExtraTicks(100, 0.5));
    [Fact] public void NaN_AddsNothing() => Assert.Equal(0L, SpeedMath.ExtraTicks(100, double.NaN));
    [Fact] public void NegativeDelta_AddsNothing() => Assert.Equal(0L, SpeedMath.ExtraTicks(-100, 10));
    [Fact] public void ZeroDelta_AddsNothing() => Assert.Equal(0L, SpeedMath.ExtraTicks(0, 10));
    [Fact] public void Huge_IsClampedToMax() => Assert.Equal(100L * (SpeedMath.MaxMultiplier - 1), SpeedMath.ExtraTicks(100, 1e9));
    [Fact] public void AtMax_NotClamped() => Assert.Equal(100L * (SpeedMath.MaxMultiplier - 1), SpeedMath.ExtraTicks(100, SpeedMath.MaxMultiplier));
    [Fact] public void Infinity_IsClampedToMax() => Assert.Equal(100L * (SpeedMath.MaxMultiplier - 1), SpeedMath.ExtraTicks(100, double.PositiveInfinity));
    [Fact] public void MaxIs1000() => Assert.Equal(1000, SpeedMath.MaxMultiplier);

    [Fact] public void LongCycle_GetsFullMultiplier() => Assert.Equal(10, SpeedMath.EffectiveMultiplier(10, 180, 3));
    [Fact] public void ShortCycle_CappedByFrames() => Assert.Equal(90, SpeedMath.EffectiveMultiplier(100, 180, 0.5), 9);
    [Fact] public void ExactlyAtCap_IsMultiplier() => Assert.Equal(90, SpeedMath.EffectiveMultiplier(90, 180, 0.5), 9);
    [Fact] public void CapBelowOne_IsOne() => Assert.Equal(1, SpeedMath.EffectiveMultiplier(10, 1, 0.1));
    [Fact] public void MultiplierBelowOne_IsOne() => Assert.Equal(1, SpeedMath.EffectiveMultiplier(0.5, 180, 3));
    [Fact] public void ZeroFps_IsOne() => Assert.Equal(1, SpeedMath.EffectiveMultiplier(10, 0, 3));
    [Fact] public void NaN_IsOne() => Assert.Equal(1, SpeedMath.EffectiveMultiplier(double.NaN, 180, 3));
}
