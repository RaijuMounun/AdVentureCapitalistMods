using AC.Logic;
using Xunit;

public class SciFormatTests
{
    [Theory]
    [InlineData(9.99999, 5L, 999999.0, false)]  // CareerStats passes 999999: equal is not "below"
    [InlineData(9.0, 5L, 1000000.0, true)]
    [InlineData(1.0, 6L, 1000000.0, false)]
    [InlineData(1.0, 400L, 1000000.0, false)]   // past double's range
    [InlineData(-5.0, 300L, 1000000.0, true)]
    [InlineData(-1.0, 400L, 1000000.0, true)]
    public void GameKeeps_BelowTheLimit(double m, long e, double limit, bool keeps) =>
        Assert.Equal(keeps, SciFormat.GameKeeps(m, e, limit, atLimitToo: false));

    [Fact]
    public void GameKeeps_Boundaries()
    {
        Assert.False(SciFormat.GameKeeps(1, 6, 1000000, atLimitToo: false));   // Convert: unformatted < limit
        Assert.True(SciFormat.GameKeeps(1, 6, 1000000, atLimitToo: true));     // Fraction: !(target > limit)
        Assert.True(SciFormat.GameKeeps(9.99, 5, 1000000, atLimitToo: false));
        Assert.False(SciFormat.GameKeeps(1.01, 6, 1000000, atLimitToo: true));
        Assert.False(SciFormat.GameKeeps(1, 400, 1000000, atLimitToo: true));
        Assert.True(SciFormat.GameKeeps(-1, 400, 1000000, atLimitToo: false));
    }

    [Fact]
    public void Components_NumberAndEmptyName()
    {
        Assert.Equal(new[] { "3.60e113", "" }, SciFormat.Components(3.6, 113));
    }

    [Fact]
    public void Fraction_BothSides()
    {
        Assert.Equal("1.20e5/3.40e7", SciFormat.Fraction(1.2, 5, 3.4, 7));
        Assert.Equal("0/2.50e8", SciFormat.Fraction(0, 0, 2.5, 8));
    }

    [Theory]
    [InlineData(0.0, 0L, "0")]
    [InlineData(5.12, 2L, "512")]
    [InlineData(1.25, 1L, "12.5")]
    [InlineData(9.99, 2L, "999")]
    [InlineData(1.0, 3L, "1.00e3")]
    [InlineData(3.6028, 113L, "3.60e113")]
    [InlineData(5.91284, 237L, "5.91e237")]
    [InlineData(9.996, 112L, "1.00e113")]
    [InlineData(1.234, 400L, "1.23e400")]
    [InlineData(1.5, -1L, "0.15")]
    [InlineData(-3.6, 113L, "-3.60e113")]
    [InlineData(-5.0, 0L, "-5")]
    [InlineData(12.5, 2L, "1.25e3")]
    [InlineData(0.5, 4L, "5.00e3")]
    [InlineData(-4.0, -3L, "0")]
    public void Formats(double mantissa, long exponent, string expected) => Assert.Equal(expected, SciFormat.Format(mantissa, exponent));

    [Fact] public void NaN() => Assert.Equal("?", SciFormat.Format(double.NaN, 0));
    [Fact] public void Infinity() => Assert.Equal("inf", SciFormat.Format(double.PositiveInfinity, 0));
    [Fact] public void DoubleNaN() => Assert.Equal("?", SciFormat.Format(double.NaN));
    [Fact] public void DoubleInfinity() => Assert.Equal("inf", SciFormat.Format(double.PositiveInfinity));
    [Fact] public void DoubleNegInfinity() => Assert.Equal("-inf", SciFormat.Format(double.NegativeInfinity));
    [Fact] public void NegInfinity() => Assert.Equal("-inf", SciFormat.Format(double.NegativeInfinity, 0));

    [Theory]
    [InlineData(0.0, "0")]
    [InlineData(999.4, "999")]
    [InlineData(1000.0, "1.00e3")]
    [InlineData(1.2012e232, "1.20e232")]
    [InlineData(0.004, "0")]
    [InlineData(-2.5e10, "-2.50e10")]
    // PR 27 review: subnormal values are not "inf".
    [InlineData(1e-320, "0")]
    public void FormatsDouble(double value, string expected) => Assert.Equal(expected, SciFormat.Format(value));

    [Theory]
    [InlineData(50.0, 200.0, "25%")]
    [InlineData(1.0, 3.0, "33%")]
    [InlineData(0.0, 0.0, "-")]
    [InlineData(1.0, 0.0, "-")]
    [InlineData(0.001, 100.0, "<1%")]
    [InlineData(0.0, 100.0, "0%")]
    [InlineData(100.0, 100.0, "100%")]
    [InlineData(1.0, 100.0, "1%")]
    [InlineData(0.99, 100.0, "<1%")]
    [InlineData(1.5, 100.0, "2%")]
    public void Share(double part, double total, string expected) => Assert.Equal(expected, SciFormat.Share(part, total));
}
