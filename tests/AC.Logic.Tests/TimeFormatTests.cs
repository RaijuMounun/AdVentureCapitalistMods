using AC.Logic;
using Xunit;

public class TimeFormatTests
{
    [Theory]
    [InlineData(0, "now")]
    [InlineData(0.4, "1s")]
    [InlineData(1, "1s")]
    [InlineData(59, "59s")]
    [InlineData(59.2, "1m 00s")]
    [InlineData(60, "1m 00s")]
    [InlineData(65, "1m 05s")]
    [InlineData(3599, "59m 59s")]
    [InlineData(3600, "1h 00m")]
    [InlineData(3661, "1h 01m")]
    [InlineData(86399, "23h 59m")]
    [InlineData(86400, "1d 00h")]
    [InlineData(90061, "1d 01h")]
    public void Formats(double seconds, string expected) => Assert.Equal(expected, TimeFormat.Short(seconds));

    [Fact] public void Null_IsNever() => Assert.Equal("never", TimeFormat.Short(null));
    [Fact] public void Negative_IsNever() => Assert.Equal("never", TimeFormat.Short(-1));
    [Fact] public void NaN_IsNever() => Assert.Equal("never", TimeFormat.Short(double.NaN));
    [Fact] public void Infinity_IsNever() => Assert.Equal("never", TimeFormat.Short(double.PositiveInfinity));
}
