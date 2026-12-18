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

    [Fact] public void LongCycle_GetsFullMultiplier() => Assert.Equal(10, SpeedMath.EffectiveMultiplier(10, 180, 3, false));
    [Fact] public void ShortCycle_CappedByFrames() => Assert.Equal(90, SpeedMath.EffectiveMultiplier(100, 180, 0.5, false), 9);
    [Fact] public void ExactlyAtCap_IsMultiplier() => Assert.Equal(90, SpeedMath.EffectiveMultiplier(90, 180, 0.5, false), 9);
    [Fact] public void CapBelowOne_IsOne() => Assert.Equal(1, SpeedMath.EffectiveMultiplier(10, 1, 0.1, false));
    [Fact] public void MultiplierBelowOne_IsOne() => Assert.Equal(1, SpeedMath.EffectiveMultiplier(0.5, 180, 3, false));
    [Fact] public void ZeroFps_IsOne() => Assert.Equal(1, SpeedMath.EffectiveMultiplier(10, 0, 3, false));
    [Fact] public void NaN_IsOne() => Assert.Equal(1, SpeedMath.EffectiveMultiplier(double.NaN, 180, 3, false));

    // Review findings on PR 5.
    [Fact] public void Effective_IsClampedToMax() => Assert.Equal(SpeedMath.MaxMultiplier, SpeedMath.EffectiveMultiplier(5000, 180, 60, false));
    // v0.2: short managed cycles are sped up through ProductionScale, without the frame cap.
    [Fact] public void ManagedUnderTenthSecond_GetsFullMultiplier() => Assert.Equal(10, SpeedMath.EffectiveMultiplier(10, 180, 0.05, true));
    [Fact] public void ManagedUnderTenthSecond_IsClamped() => Assert.Equal(SpeedMath.MaxMultiplier, SpeedMath.EffectiveMultiplier(5000, 180, 0.05, true));
    [Fact] public void ManagedUnderTenthSecond_SpeedOffIsOne() => Assert.Equal(1, SpeedMath.EffectiveMultiplier(1, 180, 0.05, true));
    [Fact] public void ManagedAtTenthSecond_IsSpedUp() => Assert.Equal(10, SpeedMath.EffectiveMultiplier(10, 180, 0.1, true), 9);
    [Fact] public void UnmanagedUnderTenthSecond_IsSpedUp() => Assert.Equal(9, SpeedMath.EffectiveMultiplier(10, 180, 0.05, false), 9);

    [Fact] public void Production_ManagedShortCycle_IsMultiplied() => Assert.Equal(10, SpeedMath.ProductionScale(10, 0.05, true, 2.0));
    [Fact] public void Production_ManagedAtTenthSecond_IsOne() => Assert.Equal(1, SpeedMath.ProductionScale(10, 0.1, true, 2.0));
    [Fact] public void Production_UnmanagedShortCycle_IsOne() => Assert.Equal(1, SpeedMath.ProductionScale(10, 0.05, false, 2.0));
    [Fact] public void Production_IsClamped() => Assert.Equal(SpeedMath.MaxMultiplier, SpeedMath.ProductionScale(1e9, 0.05, true, 2.0));
    [Fact] public void Production_BelowOne_IsOne() => Assert.Equal(1, SpeedMath.ProductionScale(0.5, 0.05, true, 2.0));
    [Fact] public void Production_NaN_IsOne() => Assert.Equal(1, SpeedMath.ProductionScale(double.NaN, 0.05, true, 2.0));
    // Review finding on PR 6: the timer path pays exactly 1 cycle (already sped up by the timer); only the
    // real-time interval path (0.1 / Duration > 1 cycles) is scaled.
    [Fact] public void Production_TimerPathPayout_IsOne() => Assert.Equal(1, SpeedMath.ProductionScale(10, 0.05, true, 1.0));
    [Fact] public void Production_JustOverOneCycle_IsMultiplied() => Assert.Equal(10, SpeedMath.ProductionScale(10, 0.05, true, 1.0001));
    [Fact] public void ManagedAtTenthSecond_StaysOnTheFrameCap() => Assert.Equal(3, SpeedMath.EffectiveMultiplier(10, 30, 0.1, true), 9);
}
