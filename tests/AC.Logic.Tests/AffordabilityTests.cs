using AC.Logic;
using Xunit;

public class AffordabilityTests
{
    [Fact] public void AlreadyAffordable_IsZero() => Assert.Equal(0, Affordability.SecondsToAfford(100, 150, 10));
    [Fact] public void ExactlyAffordable_IsZero() => Assert.Equal(0, Affordability.SecondsToAfford(100, 100, 0));
    [Fact] public void ShortBy_DividesByIncome() => Assert.Equal(4, Affordability.SecondsToAfford(100, 60, 10));
    [Fact] public void NoIncome_IsNever() => Assert.Null(Affordability.SecondsToAfford(100, 60, 0));
    [Fact] public void NegativeIncome_IsNever() => Assert.Null(Affordability.SecondsToAfford(100, 60, -1));
    [Fact] public void TinyIncome_IsFinite() => Assert.Equal(4000, Affordability.SecondsToAfford(100, 60, 0.01)!.Value, 6);
    [Fact] public void InfiniteCost_IsNever() => Assert.Null(Affordability.SecondsToAfford(double.PositiveInfinity, 60, 10));
    [Fact] public void NaNCost_IsNever() => Assert.Null(Affordability.SecondsToAfford(double.NaN, 60, 10));
    [Fact] public void NaNCash_IsNever() => Assert.Null(Affordability.SecondsToAfford(100, double.NaN, 10));
    [Fact] public void NaNIncome_IsNever() => Assert.Null(Affordability.SecondsToAfford(100, 60, double.NaN));
}
