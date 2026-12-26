using Api.Modules.Discovery;

namespace Api.Tests;

public class HostVersionMatcherTests
{
    [Theory]
    [InlineData("1.0.0", "1.x", true)]
    [InlineData("1.0.0", "1.X", true)]
    [InlineData("1.0.0", "1.*", true)]
    [InlineData("1.0.0", "*", true)]
    [InlineData("1.0.0", "1", true)]
    [InlineData("1.0.0", "1.0.x", true)]
    [InlineData("1.2.3", "1.2.x", true)]
    [InlineData("1.2.3", "1.x", true)]
    [InlineData("1.0.0.0", "1.x", true)]
    [InlineData("1.0.0", "1.3.x", false)]
    [InlineData("1.0.0", "2.x", false)]
    [InlineData("1.2.3", "1.3", false)]
    [InlineData("1.0.0", "1.x.", false)]
    [InlineData("1.0.0", "", false)]
    [InlineData("1.0.0", "a.x", false)]
    [InlineData("1.0.0", null, false)]
    [InlineData(null, "1.x", false)]
    public void IsCompatible(string? hostVersion, string? range, bool expected) =>
        Assert.Equal(expected, HostVersionMatcher.IsCompatible(hostVersion, range));
}
