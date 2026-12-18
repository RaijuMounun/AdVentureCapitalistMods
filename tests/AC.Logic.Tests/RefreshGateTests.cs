using AC.Logic;
using Xunit;

public class RefreshGateTests
{
    [Fact]
    public void FirstCall_Runs() => Assert.True(new RefreshGate(0.25).ShouldRun(10));

    [Fact]
    public void WithinInterval_DoesNotRun()
    {
        var gate = new RefreshGate(0.25);
        gate.ShouldRun(10);
        Assert.False(gate.ShouldRun(10.2));
    }

    [Fact]
    public void ExactlyInterval_Runs()
    {
        var gate = new RefreshGate(0.25);
        gate.ShouldRun(10);
        Assert.True(gate.ShouldRun(10.25));
    }

    [Fact]
    public void SkippedCall_DoesNotMoveTheWindow()
    {
        var gate = new RefreshGate(0.25);
        gate.ShouldRun(10);
        gate.ShouldRun(10.2);
        Assert.True(gate.ShouldRun(10.25));
    }
}
