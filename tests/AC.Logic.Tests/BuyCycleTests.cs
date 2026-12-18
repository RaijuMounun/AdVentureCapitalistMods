using AC.Logic;
using Xunit;

public class BuyCycleTests
{
    private static readonly bool[] AllOpen = { true, true, true, true, true };

    [Fact] public void StepsBackOne() => Assert.Equal(1, BuyCycle.Previous(2, AllOpen, 0));
    [Fact] public void FromSecond_ReachesFirst() => Assert.Equal(0, BuyCycle.Previous(1, AllOpen, 0));
    [Fact] public void FromFirst_WrapsToLast() => Assert.Equal(4, BuyCycle.Previous(0, AllOpen, 0));
    [Fact] public void SkipsLocked() => Assert.Equal(1, BuyCycle.Previous(3, new[] { true, true, false, true, true }, 0));
    [Fact] public void SkipsLockedAcrossWrap() => Assert.Equal(2, BuyCycle.Previous(0, new[] { true, true, true, false, false }, 0));
    [Fact] public void OnlyActiveUnlocked_StaysPut() => Assert.Equal(2, BuyCycle.Previous(2, new[] { false, false, true, false }, 0));
    [Fact] public void NoneUnlocked_Fallback() => Assert.Equal(1, BuyCycle.Previous(3, new[] { false, false, false, false }, 1));
    [Fact] public void Empty_Fallback() => Assert.Equal(0, BuyCycle.Previous(0, new bool[0], 0));
    [Fact] public void ActiveOutOfRange_StillWraps() => Assert.Equal(4, BuyCycle.Previous(5, AllOpen, 0));
}
