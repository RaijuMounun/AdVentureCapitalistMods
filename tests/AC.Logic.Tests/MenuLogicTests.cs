using AC.Logic;
using Xunit;

public class MenuLogicTests
{
    [Theory]
    [InlineData(1.25f, 1.25f)]
    [InlineData(0.5f, 0.75f)]
    [InlineData(3f, 2f)]
    [InlineData(0.75f, 0.75f)]
    [InlineData(2f, 2f)]
    [InlineData(float.NaN, 1.25f)]
    public void ClampScale(float input, float expected) => Assert.Equal(expected, MenuScale.Clamp(input));

    [Fact] public void Defaults() { Assert.Equal(1.25f, MenuScale.Default); Assert.Equal(0.75f, MenuScale.Min); Assert.Equal(2f, MenuScale.Max); Assert.Equal(0.25f, MenuScale.StepSize); }
    [Fact] public void StepUp() => Assert.Equal(1.5f, MenuScale.Step(1.25f, +1));
    [Fact] public void StepDown() => Assert.Equal(1f, MenuScale.Step(1.25f, -1));
    [Fact] public void StepUpStopsAtMax() => Assert.Equal(2f, MenuScale.Step(2f, +1));
    [Fact] public void StepDownStopsAtMin() => Assert.Equal(0.75f, MenuScale.Step(0.75f, -1));

    // Window size in unscaled GUI units: at least 420 × 300, never wider or taller than the screen allows.
    [Fact] public void Size_KeepsValid() => Assert.Equal((600f, 500f), MenuScale.ClampSize(600, 500, 1920, 1080, 1f));
    [Fact] public void Size_Minimum() => Assert.Equal((420f, 300f), MenuScale.ClampSize(100, 100, 1920, 1080, 1f));
    [Fact] public void Size_FitsScaledScreen() => Assert.Equal((960f, 540f), MenuScale.ClampSize(5000, 5000, 1920, 1080, 2f));
    [Fact] public void Size_TinyScreen_MinimumWins() => Assert.Equal((420f, 300f), MenuScale.ClampSize(5000, 5000, 400, 200, 1f));
    [Fact] public void Size_NaN_Minimum() => Assert.Equal((420f, 300f), MenuScale.ClampSize(float.NaN, float.NaN, 1920, 1080, 1f));

    // The whole window stays on screen (in unscaled units: screen / scale).
    [Fact] public void Position_KeepsValid() => Assert.Equal((40f, 40f), MenuScale.ClampPosition(40, 40, 600, 500, 1920, 1080, 1f));
    [Fact] public void Position_PullsBackFromRightAndBottom() => Assert.Equal((1320f, 580f), MenuScale.ClampPosition(1800, 900, 600, 500, 1920, 1080, 1f));
    [Fact] public void Position_Scaled() => Assert.Equal((680f, 220f), MenuScale.ClampPosition(1800, 900, 600, 500, 1920, 1080, 1.5f));
    [Fact] public void Position_NotNegative() => Assert.Equal((0f, 0f), MenuScale.ClampPosition(-50, -10, 600, 500, 1920, 1080, 1f));
    [Fact] public void Position_WindowBiggerThanScreen_TopLeft() => Assert.Equal((0f, 0f), MenuScale.ClampPosition(100, 100, 3000, 3000, 1920, 1080, 1f));
    [Fact] public void Position_NaN_TopLeft() => Assert.Equal((0f, 0f), MenuScale.ClampPosition(float.NaN, float.NaN, 600, 500, 1920, 1080, 1f));

    [Theory]
    [InlineData(false, false, "next: 0512 for $1.88e236", Tone.Off)]
    [InlineData(true, true, "anything", Tone.Error)]
    [InlineData(true, false, "error, off until restart: x", Tone.Error)]
    [InlineData(true, false, "nothing idle", Tone.Idle)]
    [InlineData(true, false, "nothing to claim (1 in progress)", Tone.Idle)]
    [InlineData(true, false, "", Tone.Idle)]
    [InlineData(true, false, "waiting for the game", Tone.Waiting)]
    [InlineData(true, false, "run start unknown (launch or planet switch): measuring income for 10s", Tone.Waiting)]
    [InlineData(true, false, "would reset now: +3.6e113", Tone.Waiting)]
    [InlineData(true, false, "start unknown, measuring", Tone.Waiting)]
    [InlineData(true, false, "0512 for $1.88e236", Tone.Active)]
    [InlineData(true, false, "run 210s (estimated), R 0.3 ln/h", Tone.Active)]
    public void ToneOf(bool enabled, bool broken, string status, Tone expected) =>
        Assert.Equal(expected, StatusTone.Of(enabled, broken, status));

    [Fact] public void Tone_NullStatus_Idle() => Assert.Equal(Tone.Idle, StatusTone.Of(true, false, null));
}
