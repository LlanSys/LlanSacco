using System.Text;
using System.Text.Json;
using Fido2NetLib;
using Fido2NetLib.Objects;
using LS.Domain.Features.IAM.Contracts;
using LS.Domain.Features.IAM.Users.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared.Contracts.Settings;
using LS.Infrastructure.Features.IAM.Users.Contracts.Implementations.Services;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace LS.Tests.Unit.Infrastructure;

public sealed class PasskeyServiceTests
{
    [Fact]
    public async Task RegistrationOptionsExcludeExistingPasskeysAndRequireADiscoverableOne()
    {
        var user = new AppUser { Id = "test-user", UserName = "test@example.test", FirstName = "Test", LastName = "User" };
        byte[] credentialId = [1, 2, 3];

        var json = await CreateService().RequestNewCredentialAsync(
            user,
            [new Fido2Credential { CredentialId = credentialId, CreatedBy = user.Id }]);

        var options = json.Deserialize<CredentialCreateOptions>();
        Assert.NotNull(options);
        Assert.Equal(Encoding.UTF8.GetBytes(user.Id), options.User.Id);
        Assert.Equal(credentialId, Assert.Single(options.ExcludeCredentials).Id);

        // Sign-in options list no passkeys, so a passkey the browser cannot discover could never be used.
        Assert.Equal("required", json.GetProperty("authenticatorSelection").GetProperty("residentKey").GetString());
        Assert.Equal(UserVerificationRequirement.Required, options.AuthenticatorSelection?.UserVerification);
    }

    [Fact]
    public async Task SignInOptionsListNoPasskeys()
    {
        var options = (await CreateService().RequestAssertionAsync()).Deserialize<AssertionOptions>();

        Assert.NotNull(options);
        Assert.Empty(options.AllowCredentials);
        Assert.NotEmpty(options.Challenge);
        Assert.Equal(UserVerificationRequirement.Required, options.UserVerification);
    }

    private static PasskeyService CreateService()
    {
        var fido2 = new Fido2(new Fido2Configuration
        {
            RPID = "localhost",
            RPName = "Test",
            Origins = new HashSet<string>(["https://localhost"], StringComparer.OrdinalIgnoreCase)
        });

        return new PasskeyService(
            fido2,
            Substitute.For<IIamUnitOfWork>(),
            Substitute.For<ICurrentTenantProvider>(),
            Options.Create(new PasskeySettings { ServerDomain = "localhost" }));
    }
}
