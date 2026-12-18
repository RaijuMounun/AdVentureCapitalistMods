using AC.Logic;
using Xunit;

public class TaskClaimsTests
{
    private static TaskClaims.Task T(string id, bool done = true, bool failed = false) => new TaskClaims.Task(id, done, failed);

    [Fact] public void Pick_Empty_Null() => Assert.Null(TaskClaims.Pick(new TaskClaims.Task[0]));

    [Fact] public void Pick_NotDone_Null() => Assert.Null(TaskClaims.Pick(new[] { T("a", done: false) }));

    [Fact] public void Pick_FirstDone() => Assert.Equal("b", TaskClaims.Pick(new[] { T("a", done: false), T("b"), T("c") }));

    // A failed golden task gives no points (TaskMilestoneService.OnTaskComplete); the game cleans it up itself.
    [Fact] public void Pick_SkipsFailed() => Assert.Equal("c", TaskClaims.Pick(new[] { T("b", failed: true), T("c") }));

    [Fact] public void Pick_OnlyFailed_Null() => Assert.Null(TaskClaims.Pick(new[] { T("b", failed: true) }));

    [Fact] public void Status_Nothing() => Assert.Equal("event tasks: nothing to claim (2 in progress)", TaskClaims.Status(new[] { T("a", false), T("b", false, true) }));

    [Fact] public void Status_Claimable() => Assert.Equal("event tasks: 2 to claim", TaskClaims.Status(new[] { T("a"), T("b"), T("c", false), T("d", failed: true) }));

    // PR 21 review: the captured service belongs to the planet active when it was created. After a switch to
    // another event, until that event's service is created, the old one must not be used.
    [Theory]
    [InlineData("eventA", "eventA", true)]
    [InlineData("eventA", "eventB", false)]
    [InlineData(null, "eventA", false)]
    [InlineData("eventA", null, false)]
    [InlineData(null, null, false)]
    public void ServiceIsCurrent(string? capturedFor, string? active, bool current)
        => Assert.Equal(current, TaskClaims.ServiceIsCurrent(capturedFor, active));
}
