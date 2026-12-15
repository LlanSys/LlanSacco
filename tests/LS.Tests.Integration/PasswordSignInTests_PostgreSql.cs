using System.Text;
using System.Text.Json;
using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.IAM.Users.Commands;
using LS.Application.Features.IAM.Users.Contracts.Interfaces;
using LS.Domain.Features.ControlPlane.Tenants.Contracts;
using LS.Domain.Features.IAM.Contracts;
using LS.Domain.Features.IAM.Users.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.Infrastructure.Configuration;
using LS.Infrastructure.Features.IAM.AspNetCoreIdentity.CommandHandlers;
using LS.Infrastructure.Features.IAM.Users.Contracts.Implementations.Services;
using LS.Persistence.Features.IAM.DataContext;
using LS.Persistence.Features.IAM.Users.Stores;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.IAM.Users.Dtos;
using LS.Tests.Integration.TestFixtures;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;
using IdentitySignInResult = Microsoft.AspNetCore.Identity.SignInResult;

namespace LS.Tests.Integration;

/// <summary>
/// On PostgreSQL, the "Username or email" sign-in finds the account by user name or email in any case, inside the
/// workspace, and a wrong password typed with the email counts against that account. One person can hold accounts
/// in different SACCOs with the same email; each workspace signs in its own.
/// </summary>
public sealed class PasswordSignInTests_PostgreSql(PostgreSqlDbFixture fixture) : IClassFixture<PostgreSqlDbFixture>, IAsyncLifetime
{
    private const string Password = "SignInTest!234";
    private readonly Guid _tenantId = Guid.CreateVersion7();
    private readonly Guid _otherTenantId = Guid.CreateVersion7();
    private readonly string _databaseName = "signin_" + Guid.CreateVersion7().ToString("N");
    private ServiceProvider? _provider;
    private ServiceProvider? _otherProvider;

    public async Task InitializeAsync()
    {
        _provider = Build(_tenantId);
        _otherProvider = Build(_otherTenantId);

        await using var scope = _provider.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IamDBContext>().Database.EnsureCreatedAsync();
    }

    [Theory]
    [InlineData("amani.wanjiru")]
    [InlineData("AMANI.WANJIRU")]
    [InlineData("amani@jamii.example")]
    [InlineData("Amani@JAMII.Example")]
    public async Task UserNameOrEmailInAnyCaseSignsInTheWorkspaceAccount(string typed)
    {
        var account = await CreateAsync(_provider!, _tenantId, "amani.wanjiru", "amani@jamii.example");
        await CreateAsync(_otherProvider!, _otherTenantId, "amani.other", "amani@jamii.example");

        var (_, acceptedFor) = await SignInAsync(typed, Password);

        Assert.Equal(account, acceptedFor);
    }

    [Fact]
    public async Task UnknownAccountAndWrongPasswordByEmailGetTheSameAnswerAndTheFailureCounts()
    {
        var account = await CreateAsync(_provider!, _tenantId, "baraka.otieno", "baraka@jamii.example");
        var other = await CreateAsync(_otherProvider!, _otherTenantId, "baraka.other", "baraka@jamii.example");

        var (unknown, _) = await SignInAsync("nobody@jamii.example", Password);
        var (wrong, acceptedFor) = await SignInAsync("BARAKA@jamii.example", "NotThePassword42!");

        Assert.False(unknown.IsSuccess);
        Assert.False(wrong.IsSuccess);
        Assert.Equal(unknown.Message, wrong.Message);
        Assert.Null(acceptedFor);
        Assert.Equal(1, await FailedCountAsync(_provider!, account));
        Assert.Equal(0, await FailedCountAsync(_otherProvider!, other));
    }

    [Fact]
    public async Task PasskeySignInFindsTheSameWorkspaceAccountAndAUserNameWinsOverAnotherAccountsEmail()
    {
        var emailed = await CreateAsync(_provider!, _tenantId, "chebet.koech", "chebet@jamii.example");
        var other = await CreateAsync(_otherProvider!, _otherTenantId, "chebet.other", "chebet@jamii.example");
        var emailedPasskey = await AddPasskeyAsync(_provider!, _tenantId, emailed);
        var otherPasskey = await AddPasskeyAsync(_otherProvider!, _otherTenantId, other);

        foreach (var typed in new[] { "chebet.koech", "CHEBET.KOECH", "chebet@jamii.example", " Chebet@JAMII.Example " })
        {
            Assert.Equal(("chebet.koech", emailed), await PasskeySignInAsync(typed, emailedPasskey));
        }

        Assert.Equal((null, null), await PasskeySignInAsync("nobody@jamii.example", emailedPasskey));
        Assert.Equal(("chebet.koech", null), await PasskeySignInAsync("chebet@jamii.example", otherPasskey));

        // Another account in the workspace has that email as its user name: the typed text now means that account.
        var named = await CreateAsync(_provider!, _tenantId, "chebet@jamii.example", "chebet.named@jamii.example");
        var namedPasskey = await AddPasskeyAsync(_provider!, _tenantId, named);

        Assert.Equal(("chebet@jamii.example", named), await PasskeySignInAsync("chebet@jamii.example", namedPasskey));
        Assert.Equal(("chebet@jamii.example", null), await PasskeySignInAsync("chebet@jamii.example", emailedPasskey));
    }

    public async Task DisposeAsync()
    {
        if (_provider is not null)
        {
            await using var scope = _provider.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IamDBContext>().Database.EnsureDeletedAsync();
            await _provider.DisposeAsync();
        }

        if (_otherProvider is not null)
        {
            await _otherProvider.DisposeAsync();
        }
    }

    private ServiceProvider Build(Guid tenantId)
    {
        var limits = Substitute.For<ITenantAccountLimits>();
        limits.GetLimitAsync(tenantId, Arg.Any<CancellationToken>()).Returns(0);
        var services = new ServiceCollection().AddLogging();
        services.AddScoped(_ => new IamDBContext(Options(), new FixedTenantProvider(tenantId), new FixedActorProvider("test-actor")));
        services.AddSingleton(limits);
        services.AddDataProtection().UseEphemeralDataProtectionProvider();
        services.AddIdentityCore<AppUser>()
            .AddRoles<AppRole>()
            .AddEntityFrameworkStores<IamDBContext>()
            .AddUserStore<TenantUserStore>();

        return services.BuildServiceProvider();
    }

    private static async Task<string> CreateAsync(ServiceProvider provider, Guid tenantId, string name, string email)
    {
        await using var scope = provider.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = AppUser.Create(tenantId, null, name, "Test", "User", email, "+254700000000", "test-actor");
        user.EmailConfirmed = true;
        user.GrantAccess("test-actor", []);
        var created = await users.CreateAsync(user, Password);
        Assert.True(created.Succeeded, string.Join("; ", created.Errors.Select(error => error.Code)));
        return user.Id;
    }

    private async Task<(AppResponse<LoginResponse> Response, string? AcceptedFor)> SignInAsync(string typed, string password)
    {
        await using var scope = _provider!.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var signIn = new PasswordCheckOnlySignInManager(users, new HttpContextAccessor { HttpContext = new DefaultHttpContext() });
        var jwt = Substitute.For<IJwtService>();
        var login = new Login(
            users,
            signIn,
            new HttpContextAccessor { HttpContext = new DefaultHttpContext() },
            jwt,
            Substitute.For<IClaimsService>(),
            Substitute.For<IServiceManager>(),
            Substitute.For<IIamUnitOfWork>(),
            Microsoft.Extensions.Options.Options.Create(new JwtSettings()),
            Microsoft.Extensions.Options.Options.Create(new MfaSettings()),
            new SignInChallengeFactory(jwt, TimeProvider.System, NullLogger<SignInChallengeFactory>.Instance),
            NullLogger<Login>.Instance);

        var response = await login.Handle(new LoginCommand(new TestLoginRequest(typed, password)), CancellationToken.None);
        return (response, signIn.PasswordAcceptedFor?.Id);
    }

    private static async Task<byte[]> AddPasskeyAsync(ServiceProvider provider, Guid tenantId, string userId)
    {
        await using var scope = provider.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<IamDBContext>();
        var credentialId = Guid.CreateVersion7().ToByteArray();
        context.Fido2Credentials.Add(new Fido2Credential
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            TenantId = tenantId,
            CredentialId = credentialId,
            UserHandle = Encoding.UTF8.GetBytes(userId),
            PublicKey = [1, 2, 3],
            CredType = "public-key",
            RegDate = DateTimeOffset.UnixEpoch,
            CreatedBy = userId
        });

        await context.SaveChangesAsync();
        return credentialId;
    }

    /// <summary>
    /// Runs both passkey handlers and stops at the signature check. Returns the user name the options were issued for
    /// and the id of the account whose passkey reached the signature check; null when the handler refused before that.
    /// </summary>
    private async Task<(string? OptionsFor, string? CheckedFor)> PasskeySignInAsync(string typed, byte[] credentialId)
    {
        await using var scope = _provider!.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        string? optionsFor = null;
        string? checkedFor = null;
        var passkeys = Substitute.For<IPasskeyService>();
        passkeys.RequestAssertionAsync(Arg.Do<string>(userName => optionsFor = userName), Arg.Any<CancellationToken>())
            .Returns(JsonSerializer.SerializeToElement(Array.Empty<string>()));

        passkeys.MakeAssertionAsync(
            Arg.Do<AppUser>(user => checkedFor = user.Id),
            Arg.Any<JsonElement>(),
            Arg.Any<JsonElement>(),
            Arg.Any<byte[]>(),
            Arg.Any<uint>(),
            Arg.Any<CancellationToken>())
            .Returns((uint?)null);

        var unitOfWork = Substitute.For<IIamUnitOfWork>();
        unitOfWork.ExecuteInTransactionWithRetryAsync(
            Arg.Any<Func<Task<AppResponse<LoginResponse>>>>(),
            Arg.Any<int>(),
            Arg.Any<int>(),
            Arg.Any<CancellationToken>(),
            Arg.Any<Func<AppResponse<LoginResponse>, bool>?>())
            .Returns(call => call.Arg<Func<Task<AppResponse<LoginResponse>>>>()());

        var challenges = new MemoryDistributedCache(
            Microsoft.Extensions.Options.Options.Create(new MemoryDistributedCacheOptions()));

        await new RequestPasskeyLoginOptions(passkeys, users, challenges)
            .Handle(new RequestPasskeyLoginOptionsCommand(typed), CancellationToken.None);

        // Start from nothing tracked, as the second request does, so the handler must load the passkeys itself.
        scope.ServiceProvider.GetRequiredService<IamDBContext>().ChangeTracker.Clear();
        var correlationId = Guid.CreateVersion7();
        await challenges.SetStringAsync($"Fido2AssertionOptions:{correlationId}", "{}");
        var login = new LoginWithPasskey(
            users,
            new HttpContextAccessor(),
            Substitute.For<IJwtService>(),
            Substitute.For<IClaimsService>(),
            Substitute.For<IServiceManager>(),
            unitOfWork,
            passkeys,
            challenges,
            TimeProvider.System,
            Microsoft.Extensions.Options.Options.Create(new JwtSettings()),
            NullLogger<LoginWithPasskey>.Instance);

        var assertion = JsonSerializer.SerializeToElement(new
        {
            id = WebEncoders.Base64UrlEncode(credentialId)
        });

        var response = await login.Handle(new LoginWithPasskeyCommand(typed, correlationId, assertion), CancellationToken.None);
        Assert.False(response.IsSuccess);
        Assert.Equal(checkedFor is null ? "Invalid login attempt." : "Passkey assertion failed.", response.Message);
        return (optionsFor, checkedFor);
    }

    private static async Task<int> FailedCountAsync(ServiceProvider provider, string userId)
    {
        await using var scope = provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IamDBContext>().Users.AsNoTracking()
            .Where(user => user.Id == userId)
            .Select(user => user.AccessFailedCount)
            .SingleAsync();
    }

    private DbContextOptions<IamDBContext> Options()
    {
        return new DbContextOptionsBuilder<IamDBContext>()
            .UseNpgsql(new Npgsql.NpgsqlConnectionStringBuilder(fixture.GetConnectionString()) { Database = _databaseName }.ConnectionString)
            .Options;
    }

    private sealed record TestLoginRequest(string UserName, string Password)
        : LoginRequest(UserName, Password, false, null, "test-device");

    /// <summary>
    /// Runs Identity's real password check, lockout and failed-attempt count against PostgreSQL, then records the
    /// account whose password was accepted and stops the sign-in there (the rest needs sessions and tokens).
    /// </summary>
    private sealed class PasswordCheckOnlySignInManager(UserManager<AppUser> users, IHttpContextAccessor http)
        : SignInManager<AppUser>(
            users,
            http,
            Substitute.For<IUserClaimsPrincipalFactory<AppUser>>(),
            Microsoft.Extensions.Options.Options.Create(new IdentityOptions()),
            NullLogger<SignInManager<AppUser>>.Instance,
            Substitute.For<IAuthenticationSchemeProvider>(),
            Substitute.For<IUserConfirmation<AppUser>>())
    {
        public AppUser? PasswordAcceptedFor
        {
            get; private set;
        }

        public override async Task<IdentitySignInResult> CheckPasswordSignInAsync(
            AppUser user,
            string password,
            bool lockoutOnFailure)
        {
            var result = await base.CheckPasswordSignInAsync(user, password, lockoutOnFailure);

            if (!result.Succeeded)
            {
                return result;
            }

            PasswordAcceptedFor = user;
            return IdentitySignInResult.NotAllowed;
        }
    }

    private sealed class FixedTenantProvider(Guid tenantId) : ICurrentTenantProvider
    {
        public Guid TenantId { get; } = tenantId;
    }

    private sealed class FixedActorProvider(string actorId) : ICurrentActorProvider
    {
        public string ActorId { get; } = actorId;
    }
}
