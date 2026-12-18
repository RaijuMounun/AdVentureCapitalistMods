using AC.Logic;
using Xunit;

public class CostsTests
{
    [Fact] public void NoneOwned_IsInitialCost() => Assert.Equal(4, Costs.NextUnitCost(4, 1.07, 0));
    [Fact] public void OneOwned_MultipliesOnce() => Assert.Equal(4.28, Costs.NextUnitCost(4, 1.07, 1), 10);
    [Fact] public void TenOwned_Compounds() => Assert.Equal(60 * System.Math.Pow(1.15, 10), Costs.NextUnitCost(60, 1.15, 10), 6);
    [Fact] public void NegativeOwned_TreatedAsZero() => Assert.Equal(4, Costs.NextUnitCost(4, 1.07, -3));
    [Fact] public void Overflow_IsInfinity() => Assert.True(double.IsPositiveInfinity(Costs.NextUnitCost(1e300, 10, 100)));
}
