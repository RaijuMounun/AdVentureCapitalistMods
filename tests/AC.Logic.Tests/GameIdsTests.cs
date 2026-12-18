using AC.Logic;
using Xunit;

public class GameIdsTests
{
    [Fact] public void PrimaryCurrency_Earth() => Assert.Equal("currency.earth.primary", GameIds.PrimaryCurrency("earth"));

    [Theory]
    [InlineData("generator.earth.lemon", "lemon")]
    [InlineData("lemon", "lemon")]
    [InlineData("a.", "")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void ShortName(string? id, string expected) => Assert.Equal(expected, GameIds.ShortName(id));
}
