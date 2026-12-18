using AC.Logic;
using Xunit;

public class SensitiveKeysTests
{
    [Theory]
    [InlineData("sessionTicket")]
    [InlineData("AccessToken")]
    [InlineData("refresh_token")]
    [InlineData("password")]
    [InlineData("clientSecret")]
    [InlineData("Email")]
    [InlineData("PlayFabId")]
    [InlineData("AuthKey")]
    [InlineData("customId")]
    [InlineData("DEVICEID")]
    public void Sensitive(string name) => Assert.True(SensitiveKeys.IsSensitive(name));

    [Theory]
    [InlineData("cash")]
    [InlineData("generators")]
    [InlineData("owned")]
    [InlineData("")]
    [InlineData(null)]
    public void NotSensitive(string? name) => Assert.False(SensitiveKeys.IsSensitive(name));
}
