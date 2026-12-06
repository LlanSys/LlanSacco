using LS.Domain.Shared.Contracts.Settings;
using LS.Infrastructure.Extensions;
using LS.Infrastructure.Features.IAM.Users.Contracts.Implementations.Services;

namespace LS.Tests.Unit.Infrastructure;

/// <summary>
/// Passkeys used to be hard-coded to localhost and Visual Studio ports, so registration failed from the Docker web
/// app and could never work on a real host. They now come from configuration, which must be complete, and each
/// passkey records the domain it was registered for. Ported from StarterTemplate #46 and #48.
/// </summary>
public sealed class PasskeySettingsTests
{
    [Fact]
    public void EnabledPasskeysNeedADomainAndValidOrigins()
    {
        Assert.False(DependencyInjection.IsValidPasskeySettings(new PasskeySettings { Enabled = true }));
        Assert.False(DependencyInjection.IsValidPasskeySettings(new PasskeySettings { Enabled = true, ServerDomain = "sacco.example.com" }));
        Assert.False(DependencyInjection.IsValidPasskeySettings(new PasskeySettings
        {
            Enabled = true,
            ServerDomain = "sacco.example.com",
            Origins = ["http://sacco.example.com"]
        }));

        Assert.True(DependencyInjection.IsValidPasskeySettings(new PasskeySettings
        {
            Enabled = true,
            ServerDomain = "sacco.example.com",
            Origins = ["https://sacco.example.com"]
        }));

        Assert.True(DependencyInjection.IsValidPasskeySettings(new PasskeySettings
        {
            Enabled = true,
            ServerDomain = "llansacco.localhost",
            Origins = ["http://llansacco.localhost:8091"]
        }));

        Assert.True(DependencyInjection.IsValidPasskeySettings(new PasskeySettings { Enabled = false }));
    }

    [Theory]
    [InlineData("llansacco.localhost", "llansacco.localhost", true)]
    [InlineData("LlanSacco.localhost", "llansacco.localhost ", true)]
    [InlineData("localhost", "llansacco.localhost", false)]
    [InlineData(null, "llansacco.localhost", false)]
    [InlineData("", "llansacco.localhost", false)]
    [InlineData("llansacco.localhost", "", false)]
    public void PasskeyIsUsableOnlyOnTheDomainItRecorded(string? recorded, string configured, bool usable) => Assert.Equal(usable, PasskeyRelyingParty.IsUsableAt(recorded, configured));

    [Fact]
    public void RecordedPasskeyDomainIsNormalized()
    {
        Assert.Equal("llansacco.localhost", PasskeyRelyingParty.Normalize(" LlanSacco.Localhost "));
        Assert.Null(PasskeyRelyingParty.Normalize("  "));
    }
}
