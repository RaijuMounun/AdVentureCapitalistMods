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
    // Raised from 1000 (Eren, 2026-12-19: at the angel wall, speed is the lever).
    [Fact] public void MaxIsOneMillion() => Assert.Equal(1_000_000, SpeedMath.MaxMultiplier);

    [Theory]
    [InlineData("1000", 1000.0)]
    [InlineData(" 250 ", 250.0)]
    [InlineData("x500", 500.0)]
    [InlineData("X500", 500.0)]
    [InlineData("1e5", 100000.0)]
    [InlineData("2.5", 2.5)]
    [InlineData("2,5", 2.5)]
    [InlineData("1", 1.0)]
    [InlineData("1000000", 1000000.0)]
    [InlineData("1e9", 1000000.0)]
    // PR 25 review: a separator followed by exactly three digits groups thousands ("1,000" is not x1).
    [InlineData("1,000", 1000.0)]
    [InlineData("10,000", 10000.0)]
    [InlineData("1,000,000", 1000000.0)]
    [InlineData("1.000", 1000.0)]
    [InlineData("100.000", 100000.0)]
    [InlineData("1,5", 1.5)]
    [InlineData("1.25", 1.25)]
    public void Parse_Valid(string text, double expected) => Assert.Equal(expected, SpeedMath.ParseMultiplier(text));

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("abc")]
    [InlineData("0")]
    [InlineData("0.5")]
    [InlineData("-5")]
    [InlineData("NaN")]
    [InlineData("x")]
    [InlineData(null)]
    // PR 25 review: strict parsing.
    [InlineData("xx5")]
    [InlineData("x 5")]
    [InlineData("5 0")]
    [InlineData("Infinity")]
    [InlineData("1e999")]
    [InlineData("1,000.5")]
    [InlineData("0x10")]
    public void Parse_Invalid_Null(string? text) => Assert.Null(SpeedMath.ParseMultiplier(text));

    [Fact] public void LongCycle_GetsFullMultiplier() => Assert.Equal(10, SpeedMath.EffectiveMultiplier(10, 180, 3, false));
    [Fact] public void ShortCycle_CappedByFrames() => Assert.Equal(90, SpeedMath.EffectiveMultiplier(100, 180, 0.5, false), 9);
    [Fact] public void ExactlyAtCap_IsMultiplier() => Assert.Equal(90, SpeedMath.EffectiveMultiplier(90, 180, 0.5, false), 9);
    [Fact] public void CapBelowOne_IsOne() => Assert.Equal(1, SpeedMath.EffectiveMultiplier(10, 1, 0.1, false));
    [Fact] public void MultiplierBelowOne_IsOne() => Assert.Equal(1, SpeedMath.EffectiveMultiplier(0.5, 180, 3, false));
    [Fact] public void ZeroFps_IsOne() => Assert.Equal(1, SpeedMath.EffectiveMultiplier(10, 0, 3, false));
    [Fact] public void NaN_IsOne() => Assert.Equal(1, SpeedMath.EffectiveMultiplier(double.NaN, 180, 3, false));

    // Review findings on PR 5.
    [Fact] public void Effective_IsClampedToMax() => Assert.Equal(SpeedMath.MaxMultiplier, SpeedMath.EffectiveMultiplier(5e9, 1e12, 60, false));
    // v0.2: short managed cycles are sped up through ProductionScale, without the frame cap.
    [Fact] public void ManagedUnderTenthSecond_GetsFullMultiplier() => Assert.Equal(10, SpeedMath.EffectiveMultiplier(10, 180, 0.05, true));
    [Fact] public void ManagedUnderTenthSecond_IsClamped() => Assert.Equal(SpeedMath.MaxMultiplier, SpeedMath.EffectiveMultiplier(5e9, 180, 0.05, true));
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
