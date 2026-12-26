using Api.Modules;

namespace Api.Tests;

public class AdminAccessTests
{
    [Theory]
    [InlineData(true, true, true)]    // Development + flag on — the only allowed combination
    [InlineData(true, false, false)]  // flag explicitly off (Modules__AdminPanelEnabled=false)
    [InlineData(false, true, false)]  // non-Development host with the flag on (e.g. Production)
    [InlineData(false, false, false)]
    public void IsAllowed_RequiresDevelopmentAndFlag(bool isDevelopment, bool adminPanelEnabled, bool expected)
    {
        Assert.Equal(expected, AdminAccess.IsAllowed(isDevelopment, adminPanelEnabled));
    }
}