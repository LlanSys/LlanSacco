using System.Security.Claims;
using LS.Api.Features.IAM.Users.Controllers;
using LS.Application.Features.IAM.Users.Commands;
using LS.Domain.Features.IAM.Contracts;
using LS.Domain.Features.IAM.Users.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.Infrastructure.Configuration;
using LS.Infrastructure.Extensions;
using LS.Infrastructure.Features.IAM.AspNetCoreIdentity.CommandHandlers;
using LS.Infrastructure.Features.IAM.Users.Contracts.Implementations.Services;
using LS.Infrastructure.Features.IAM.Users.Security;
using LS.Persistence.Features.IAM.DataContext;
using LS.SharedKernel.Dtos.Common;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace LS.Tests.Unit.Features.IAM;

/// <summary>
/// External sign-in reaches an account only by its linked provider key, never by email. An activation link can be
/// accepted with a provider only when the provider proves the invited email. Ported from StarterTemplate.
/// </summary>
public sealed class ExternalSignInTests : IAsyncDisposable
{
    private const string Provider = "Google";
    private static readonly Guid TenantId = Guid.CreateVersion7();
    private readonly IIamUnitOfWork _uow = Substitute.For<IIamUnitOfWork>();
    private readonly ServiceProvider _provider;
    private readonly AsyncServiceScope _scope;

    public ExternalSignInTests()
    {
        var databaseName = Guid.CreateVersion7().ToString();
        var services = new ServiceCollection().AddLogging();
        services.AddScoped(_ => new IamDBContext(
            new DbContextOptionsBuilder<IamDBContext>().UseInMemoryDatabase(databaseName).Options,
            new FixedTenantProvider(TenantId),
            new FixedActorProvider("test-actor")));

        services.AddSingleton<ICurrentTenantProvider>(new FixedTenantProvider(TenantId));
        services.AddSingleton(TimeProvider.System);
        services.AddDataProtection().UseEphemeralDataProtectionProvider();
        services.AddIdentityCore<AppUser>(DependencyInjection.ConfigureIdentityOptions)
            .AddRoles<AppRole>()
            .AddEntityFrameworkStores<IamDBContext>()
            .AddDefaultTokenProviders()
            .AddTokenProvider<AccountActivationTokenProvider>(AccountActivationTokenProvider.ProviderName);

        services.AddScoped<SsoCodeStore>();
        _provider = services.BuildServiceProvider();
        _scope = _provider.CreateAsyncScope();

        // The InMemory provider has no transactions: run each transactional callback once.
        _uow.ExecuteInTransactionWithRetryAsync(
            Arg.Any<Func<Task<AppResponse<AppUser>>>>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<CancellationToken>(),
            Arg.Any<Func<AppResponse<AppUser>, bool>?>())
            .Returns(call => call.Arg<Func<Task<AppResponse<AppUser>>>>()());
    }

    private UserManager<AppUser> Users => _scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();

    [Fact]
    public async Task ALinkedProviderKeySignsInAndAMatchingEmailAloneNeverDoes()
    {
        var linked = await AddActiveUserAsync("linked@example.test");
        Assert.True((await Users.AddLoginAsync(linked, new UserLoginInfo(Provider, "key-linked", Provider))).Succeeded);
        await AddActiveUserAsync("victim@example.test");

        var signedIn = await Handler().Handle(new ProcessSsoLoginCommand(Provider, "key-linked"), CancellationToken.None);
        Assert.True(signedIn.IsSuccess, signedIn.Message);
        Assert.Equal(SingleUseCredential.Length, signedIn.Data!.Length);

        // A provider account claiming the victim's email, verified or not, gets nothing and links nothing.
        var refused = await Handler().Handle(
            new ProcessSsoLoginCommand(Provider, "attacker-key", VerifiedEmail: "victim@example.test"), CancellationToken.None);

        Assert.False(refused.IsSuccess);
        Assert.Equal(ProcessSsoLogin.UseEstablishedMethod, refused.Error?.Message);
        Assert.Null(await Users.FindByLoginAsync(Provider, "attacker-key"));
    }

    [Fact]
    public async Task AnInactiveOrLockedLinkedAccountCannotSignIn()
    {
        var user = await AddActiveUserAsync("inactive@example.test");
        Assert.True((await Users.AddLoginAsync(user, new UserLoginInfo(Provider, "key-inactive", Provider))).Succeeded);
        user.RevokeAccess("test-actor", "Left");
        Assert.True((await Users.UpdateAsync(user)).Succeeded);

        Assert.False((await Handler().Handle(new ProcessSsoLoginCommand(Provider, "key-inactive"), CancellationToken.None)).IsSuccess);
    }

    [Fact]
    public async Task AnActivationLinkIsAcceptedOnlyWithAProvenMatchingEmail()
    {
        var invited = await AddInvitedUserAsync("ada@sacco.example.test");
        var token = await ActivationTokenAsync(invited);

        var unproven = await Handler().Handle(
            new ProcessSsoLoginCommand(Provider, "ada-key", invited.Email, token, VerifiedEmail: null), CancellationToken.None);

        Assert.Equal(ProcessSsoLogin.EmailNotProven, unproven.Error?.Message);

        var otherEmail = await Handler().Handle(
            new ProcessSsoLoginCommand(Provider, "ada-key", invited.Email, token, "someone.else@example.test"), CancellationToken.None);

        Assert.Equal(ProcessSsoLogin.EmailNotProven, otherEmail.Error?.Message);

        var wrongToken = await Handler().Handle(
            new ProcessSsoLoginCommand(Provider, "ada-key", invited.Email, "not-the-token", invited.Email), CancellationToken.None);

        Assert.Equal(ProcessSsoLogin.InvitationUnavailable, wrongToken.Error?.Message);
        Assert.Null(await Users.FindByLoginAsync(Provider, "ada-key"));

        var accepted = await Handler().Handle(
            new ProcessSsoLoginCommand(Provider, "ada-key", invited.Email, token, "ADA@sacco.example.test"), CancellationToken.None);

        Assert.True(accepted.IsSuccess, accepted.Message);

        var stored = (await Users.FindByLoginAsync(Provider, "ada-key"))!;
        Assert.Equal(invited.Id, stored.Id);
        Assert.False(stored.RequirePasswordChange);

        // The activation link is spent: it can't be used again, with a provider or to set a password.
        Assert.False(await PasswordResetLink.IsActivationTokenAsync(Users, stored, token));
        var again = await Handler().Handle(
            new ProcessSsoLoginCommand(Provider, "ada-key", invited.Email, token, invited.Email), CancellationToken.None);

        Assert.False(again.IsSuccess);
    }

    [Fact]
    public async Task AnExternalAccountConnectedToSomeoneElseCannotAcceptAnInvitation()
    {
        var owner = await AddActiveUserAsync("owner@example.test");
        Assert.True((await Users.AddLoginAsync(owner, new UserLoginInfo(Provider, "shared-key", Provider))).Succeeded);
        var invited = await AddInvitedUserAsync("invited@example.test");
        var token = await ActivationTokenAsync(invited);

        var refused = await Handler().Handle(
            new ProcessSsoLoginCommand(Provider, "shared-key", invited.Email, token, invited.Email), CancellationToken.None);

        Assert.False(refused.IsSuccess);
        Assert.Equal(owner.Id, (await Users.FindByLoginAsync(Provider, "shared-key"))!.Id);
    }

    [Fact]
    public void AMicrosoftEmailCountsOnlyWithXmsEdovAndAGoogleEmailOnlyWhenVerified()
    {
        Assert.Null(ExternalEmailProof.VerifiedEmail("EntraId", Principal(("email", "a@example.test"))));
        Assert.Null(ExternalEmailProof.VerifiedEmail("EntraId", Principal(("email", "a@example.test"), ("xms_edov", "false"))));
        Assert.Equal("a@example.test", ExternalEmailProof.VerifiedEmail("EntraId", Principal(("email", "a@example.test"), ("xms_edov", "true"))));
        Assert.Equal("a@example.test", ExternalEmailProof.VerifiedEmail("EntraId", Principal(("email", "a@example.test"), ("xms_edov", "1"))));

        Assert.Null(ExternalEmailProof.VerifiedEmail("Google", Principal(("email", "g@example.test"))));
        Assert.Null(ExternalEmailProof.VerifiedEmail("Google", Principal(("email", "g@example.test"), ("email_verified", "false"))));
        Assert.Equal("g@example.test", ExternalEmailProof.VerifiedEmail("Google", Principal(("email", "g@example.test"), ("email_verified", "true"))));
        Assert.Null(ExternalEmailProof.VerifiedEmail("Google", Principal(("email_verified", "true"))));
    }

    [Fact]
    public void TheProviderKeyNeedsTheValidatedIssuerAndSubjectAndIsStable()
    {
        var principal = Principal((ExternalSignInClaims.ValidatedIssuer, "https://accounts.google.com"), ("sub", "1234"));

        var key = ExternalSignInController.ProviderKey(principal);

        Assert.Equal(64, key!.Length);
        Assert.Equal(key, ExternalSignInController.ProviderKey(principal));
        Assert.NotEqual(
            key,
            ExternalSignInController.ProviderKey(
                Principal((ExternalSignInClaims.ValidatedIssuer, "https://login.microsoftonline.com/x/v2.0"), ("sub", "1234"))));

        Assert.Null(ExternalSignInController.ProviderKey(Principal(("sub", "1234"))));
        Assert.Null(ExternalSignInController.ProviderKey(Principal((ExternalSignInClaims.ValidatedIssuer, "https://accounts.google.com"))));
    }

    [Fact]
    public void TheDirectoryComesFromTheSignedTokenAndConsumerGmailHasNone()
    {
        var tenant = Guid.CreateVersion7();
        var microsoft = ExternalDirectory.Read("EntraId", Principal(("tid", tenant.ToString("D").ToUpperInvariant()), ("preferred_username", "ada@Alder.Example")));
        Assert.Equal(tenant.ToString("D"), microsoft!.Value.Key);
        Assert.Equal("alder.example", microsoft.Value.Label);
        Assert.Null(ExternalDirectory.Read("EntraId", Principal(("tid", "not-a-guid"))));
        Assert.Null(ExternalDirectory.Read("EntraId", Principal(("tid", Guid.Empty.ToString()))));

        Assert.Equal("alder.example", ExternalDirectory.Read("Google", Principal(("hd", "Alder.Example"), ("email_verified", "true")))!.Value.Key);
        Assert.Null(ExternalDirectory.Read("Google", Principal(("email", "someone@gmail.com"), ("email_verified", "true"))));
        Assert.Null(ExternalDirectory.Read("Google", Principal(("hd", "alder.example"), ("email_verified", "false"))));
        Assert.Null(ExternalDirectory.Read("Other", Principal(("hd", "alder.example"))));
    }

    [Fact]
    public void EnabledExternalSignInNeedsApprovedOrigins()
    {
        Assert.False(DependencyInjection.IsValidExternalSignIn(new ExternalSignInSettings()));
        Assert.False(DependencyInjection.IsValidExternalSignIn(new ExternalSignInSettings { PublicApiOrigin = "http://api.example.com", ClientOrigins = ["https://sacco.example.com"] }));
        Assert.False(DependencyInjection.IsValidExternalSignIn(new ExternalSignInSettings { PublicApiOrigin = "https://api.example.com" }));
        Assert.True(DependencyInjection.IsValidExternalSignIn(new ExternalSignInSettings { PublicApiOrigin = "https://api.example.com", ClientOrigins = ["https://sacco.example.com"] }));
        Assert.True(DependencyInjection.IsValidExternalSignIn(new ExternalSignInSettings { PublicApiOrigin = "http://localhost:8090", ClientOrigins = ["http://llansacco.localhost:8091"] }));
    }

    public async ValueTask DisposeAsync()
    {
        await _scope.DisposeAsync();
        await _provider.DisposeAsync();
    }

    private ProcessSsoLogin Handler()
    {
        return new ProcessSsoLogin(
            Users,
            new FixedTenantProvider(TenantId),
            _uow,
            _scope.ServiceProvider.GetRequiredService<SsoCodeStore>(),
            NullLogger<ProcessSsoLogin>.Instance);
    }

    private async Task<AppUser> AddActiveUserAsync(string email)
    {
        var user = AppUser.Create(TenantId, null, email, "Test", "User", email, "+254700000000", "test-actor");
        user.IsActive = true;
        user.EmailConfirmed = true;
        Assert.True((await Users.CreateAsync(user, "Known-Password1!")).Succeeded);
        return user;
    }

    // An invited account as InviteTenantAdministrator leaves it: active, email confirmed, password still to be set.
    private async Task<AppUser> AddInvitedUserAsync(string email)
    {
        var user = await AddActiveUserAsync(email);
        user.RequirePasswordChange = true;
        Assert.True((await Users.UpdateAsync(user)).Succeeded);
        return user;
    }

    private Task<string> ActivationTokenAsync(AppUser user) => Users.GenerateUserTokenAsync(user, AccountActivationTokenProvider.ProviderName, UserManager<AppUser>.ResetPasswordTokenPurpose);

    private static ClaimsPrincipal Principal(params (string Type, string Value)[] claims) => new ClaimsPrincipal(new ClaimsIdentity(claims.Select(static claim => new Claim(claim.Type, claim.Value)), "test"));

    private sealed class FixedTenantProvider(Guid tenantId) : ICurrentTenantProvider
    {
        public Guid TenantId { get; } = tenantId;
    }

    private sealed class FixedActorProvider(string actorId) : ICurrentActorProvider
    {
        public string ActorId { get; } = actorId;
    }
}
