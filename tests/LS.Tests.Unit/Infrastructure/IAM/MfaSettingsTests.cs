using LS.Infrastructure.Configuration;

namespace LS.Tests.Unit.Infrastructure.IAM;

public sealed class MfaSettingsTests
{
    [Theory]
    [InlineData("System Administrator", true)]
    [InlineData("Tenant Administrator", true)]
    [InlineData("tenant administrator", true)]
    [InlineData("Teller", false)]
    public void Administrators_need_mfa_whichever_administrator_role_they_hold(string role, bool expected)
    {
        Assert.Equal(expected, new MfaSettings().AppliesTo(["Accountant", role]));
        Assert.False(new MfaSettings { EnforceEnrollment = false }.AppliesTo([role]));
        Assert.False(new MfaSettings { Enabled = false }.AppliesTo([role]));
    }

    [Fact]
    public void Configured_roles_add_to_the_administrators()
    {
        var settings = new MfaSettings { RequiredRoles = ["Treasurer"] };

        Assert.True(settings.AppliesTo(["Treasurer"]));
        Assert.True(settings.AppliesTo(["Tenant Administrator"]));
    }
}
