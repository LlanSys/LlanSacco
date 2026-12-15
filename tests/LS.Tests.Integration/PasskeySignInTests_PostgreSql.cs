using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Fido2NetLib;
using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.IAM.Users.Commands;
using LS.Application.Features.IAM.Users.Contracts.Dtos;
using LS.Application.Features.IAM.Users.Contracts.Interfaces;
using LS.Domain.Features.ControlPlane.Tenants.Contracts;
using LS.Domain.Features.IAM.Contracts;
using LS.Domain.Features.IAM.Users.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Shared.Contracts.Settings;
using LS.Infrastructure.Configuration;
using LS.Infrastructure.Features.IAM.AspNetCoreIdentity.CommandHandlers;
using LS.Infrastructure.Features.IAM.Users.Contracts.Implementations.Services;
using LS.Persistence.Features.IAM;
using LS.Persistence.Features.IAM.DataContext;
using LS.Persistence.Features.IAM.Users.Stores;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.IAM.Users.Dtos;
using LS.Tests.Integration.TestFixtures;
using MediatR;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Xunit;

namespace LS.Tests.Integration;

/// <summary>
/// Passkey registration and sign-in on PostgreSQL with real signatures: a passkey belongs to one account, signs in only
/// that account, and each challenge is good for one attempt. Sessions and tokens are stand-ins.
/// </summary>
public sealed class PasskeySignInTests_PostgreSql(PostgreSqlDbFixture fixture) : IClassFixture<PostgreSqlDbFixture>, IAsyncLifetime
{
    private const string Domain = "llansacco.localhost";
    private const string Origin = "https://llansacco.localhost";
    private const string Refused = "Invalid login attempt.";
    private const string Spent = "Login options have expired or do not exist.";
    private const string Unreadable = "Invalid assertion response. Request new login options.";

    private readonly Guid _tenantId = Guid.CreateVersion7();
    private readonly Guid _otherTenantId = Guid.CreateVersion7();
    private readonly string _databaseName = "passkey_" + Guid.CreateVersion7().ToString("N");
    private ServiceProvider? _provider;
    private ServiceProvider? _otherProvider;

    private ServiceProvider Workspace => _provider!;

    private ServiceProvider OtherWorkspace => _otherProvider!;

    public async Task InitializeAsync()
    {
        _provider = Build(_tenantId);
        _otherProvider = Build(_otherTenantId);
        await using var scope = _provider.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IamDBContext>().Database.EnsureCreatedAsync();
    }

    [Fact]
    public async Task ARegisteredPasskeySignsInItsAccountByUserNameEmailOrNothingTyped()
    {
        var emailed = await CreateAsync(Workspace, _tenantId, "chebet.koech", "chebet@jamii.example");
        var other = await CreateAsync(OtherWorkspace, _otherTenantId, "chebet.other", "chebet@jamii.example");
        using var passkey = new SoftwarePasskey();
        using var otherPasskey = new SoftwarePasskey();
        Assert.True((await RegisterAsync(Workspace, emailed, passkey)).IsSuccess);
        Assert.True((await RegisterAsync(OtherWorkspace, other, otherPasskey)).IsSuccess);
        uint counter = 0;

        foreach (var typed in new[] { null, "chebet.koech", "CHEBET.KOECH", "chebet@jamii.example", " Chebet@JAMII.Example " })
        {
            Assert.Equal(emailed, await SignInAsync(typed, emailed, passkey, ++counter));
        }

        Assert.Equal(counter, (await StoredAsync(passkey)).SignatureCounter);

        // The same email in another workspace is another account, whose passkey means nothing here.
        Assert.Equal(Refused, await SignInAsync("chebet@jamii.example", other, otherPasskey, 1));
        Assert.Equal(Refused, await SignInAsync(null, other, otherPasskey, 2));

        // Another account in the workspace has that email as its user name: the typed text now means that account.
        var named = await CreateAsync(Workspace, _tenantId, "chebet@jamii.example", "chebet.named@jamii.example");
        using var namedPasskey = new SoftwarePasskey();
        Assert.True((await RegisterAsync(Workspace, named, namedPasskey)).IsSuccess);

        Assert.Equal(named, await SignInAsync("chebet@jamii.example", named, namedPasskey, 1));
        Assert.Equal(Refused, await SignInAsync("chebet@jamii.example", emailed, passkey, ++counter));
    }

    [Fact]
    public async Task EveryRefusalGivesTheSameAnswer()
    {
        var owner = await CreateAsync(Workspace, _tenantId, "owner", "owner@jamii.example");
        var other = await CreateAsync(Workspace, _tenantId, "other", "other@jamii.example");
        var inactive = await CreateAsync(Workspace, _tenantId, "inactive", "inactive@jamii.example");
        var unconfirmed = await CreateAsync(Workspace, _tenantId, "unconfirmed", "unconfirmed@jamii.example");
        using var passkey = new SoftwarePasskey();
        using var inactivePasskey = new SoftwarePasskey();
        using var unconfirmedPasskey = new SoftwarePasskey();
        using var unregistered = new SoftwarePasskey();
        Assert.True((await RegisterAsync(Workspace, owner, passkey)).IsSuccess);
        Assert.True((await RegisterAsync(Workspace, inactive, inactivePasskey)).IsSuccess);
        Assert.True((await RegisterAsync(Workspace, unconfirmed, unconfirmedPasskey)).IsSuccess);
        await ChangeAsync(inactive, user => user.IsActive = false);
        await ChangeAsync(unconfirmed, user => user.EmailConfirmed = false);

        // A passkey the server has never seen, whoever's name is typed.
        foreach (var typed in new[] { null, "nobody@jamii.example", "owner", "other@jamii.example", "inactive", "unconfirmed" })
        {
            Assert.Equal(Refused, await SignInAsync(typed, owner, unregistered, 1));
        }

        // A registered passkey with a name that is unknown or belongs to someone else, or answering for someone else.
        Assert.Equal(Refused, await SignInAsync("nobody@jamii.example", owner, passkey, 1));
        Assert.Equal(Refused, await SignInAsync("other", owner, passkey, 1));
        Assert.Equal(Refused, await SignInAsync("owner", other, passkey, 1));
        Assert.Equal(Refused, await SignInAsync(null, other, passkey, 1));

        foreach (var typed in new[] { null, "inactive" })
        {
            Assert.Equal(Refused, await SignInAsync(typed, inactive, inactivePasskey, 1));
        }

        foreach (var typed in new[] { null, "unconfirmed" })
        {
            Assert.Equal(Refused, await SignInAsync(typed, unconfirmed, unconfirmedPasskey, 1));
        }

        Assert.Equal(0u, (await StoredAsync(passkey)).SignatureCounter);
        Assert.Equal(owner, await SignInAsync("owner", owner, passkey, 1));
    }

    [Fact]
    public async Task AFailedSignInSpendsItsChallenge()
    {
        var owner = await CreateAsync(Workspace, _tenantId, "owner", "owner@jamii.example");
        using var passkey = new SoftwarePasskey();
        Assert.True((await RegisterAsync(Workspace, owner, passkey)).IsSuccess);

        var options = await RequestOptionsAsync();
        var valid = passkey.Sign(options.Options, Origin, owner, 1);
        Assert.Equal(Refused, await SendAsync("nobody@jamii.example", options.CorrelationId, valid));
        Assert.Equal(Spent, await SendAsync("owner", options.CorrelationId, valid));

        foreach (var unreadable in new object[] { new { }, new { id = 7 }, new { id = "" }, new { id = "not base64!" }, "text" })
        {
            options = await RequestOptionsAsync();
            Assert.Equal(Unreadable, await SendAsync("owner", options.CorrelationId, JsonSerializer.SerializeToElement(unreadable)));
            valid = passkey.Sign(options.Options, Origin, owner, 1);
            Assert.Equal(Spent, await SendAsync("owner", options.CorrelationId, valid));
        }

        // The id is readable but the rest of the answer is missing.
        options = await RequestOptionsAsync();
        Assert.Equal(
            Refused,
            await SendAsync(
                "owner",
                options.CorrelationId,
                JsonSerializer.SerializeToElement(new
                {
                    id = valid.GetProperty("id").GetString()
                })));

        options = await RequestOptionsAsync();
        valid = passkey.Sign(options.Options, Origin, owner, 1);
        Assert.Equal(owner, await SendAsync("owner", options.CorrelationId, valid));
        Assert.Equal(Spent, await SendAsync("owner", options.CorrelationId, valid));
    }

    [Fact]
    public async Task OfTwoSimultaneousSignInsWithOneChallengeOnlyOneSucceeds()
    {
        var owner = await CreateAsync(Workspace, _tenantId, "owner", "owner@jamii.example");
        using var passkey = new SoftwarePasskey();
        Assert.True((await RegisterAsync(Workspace, owner, passkey)).IsSuccess);
        var options = await RequestOptionsAsync();
        var valid = passkey.Sign(options.Options, Origin, owner, 1);

        var answers = await Task.WhenAll(Enumerable.Range(0, 5)
            .Select(_ => Task.Run(() => SendAsync("owner", options.CorrelationId, valid))));

        Assert.Equal(owner, Assert.Single(answers, answer => answer != Spent));
    }

    [Fact]
    public async Task AnExpiredOrOtherWorkspacesChallengeIsNotAccepted()
    {
        var owner = await CreateAsync(Workspace, _tenantId, "owner", "owner@jamii.example");
        using var passkey = new SoftwarePasskey();
        Assert.True((await RegisterAsync(Workspace, owner, passkey)).IsSuccess);

        var foreign = await RequestOptionsAsync(OtherWorkspace);
        Assert.Equal(Spent, await SendAsync("owner", foreign.CorrelationId, passkey.Sign(foreign.Options, Origin, owner, 1)));

        var options = await RequestOptionsAsync();
        await using var scope = Workspace.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<IamDBContext>();
        await context.PasskeyChallenges.ExecuteUpdateAsync(
            setters => setters.SetProperty(challenge => challenge.ExpiresAtUtc, DateTime.UtcNow.AddSeconds(-1)));

        Assert.Equal(Spent, await SendAsync("owner", options.CorrelationId, passkey.Sign(options.Options, Origin, owner, 1)));

    }

    [Fact]
    public async Task LongExpiredChallengesArePurgedFromTheWorkspaceThatAsksForNewOnes()
    {
        var abandoned = await RequestOptionsAsync();
        var foreign = await RequestOptionsAsync(OtherWorkspace);
        await using var scope = Workspace.CreateAsyncScope();
        var all = scope.ServiceProvider.GetRequiredService<IamDBContext>().PasskeyChallenges.IgnoreQueryFilters();
        await all.ExecuteUpdateAsync(
            setters => setters.SetProperty(challenge => challenge.ExpiresAtUtc, DateTime.UtcNow.AddDays(-2)));

        var recent = await RequestOptionsAsync();
        Assert.Equal(Unreadable, await SendAsync(null, recent.CorrelationId, JsonSerializer.SerializeToElement(new { })));
        var current = await RequestOptionsAsync();

        var left = await all.AsNoTracking().ToDictionaryAsync(item => item.Key, item => item.IsDeleted);
        Assert.Equal(3, left.Count);
        Assert.DoesNotContain($"PasskeyAssertion:{abandoned.CorrelationId:D}", left.Keys);
        Assert.False(left[$"PasskeyAssertion:{foreign.CorrelationId:D}"]);
        Assert.True(left[$"PasskeyAssertion:{recent.CorrelationId:D}"]);
        Assert.False(left[$"PasskeyAssertion:{current.CorrelationId:D}"]);
    }

    [Fact]
    public async Task ATouchWithoutAPinOrBiometricsIsNotEnough()
    {
        var owner = await CreateAsync(Workspace, _tenantId, "owner", "owner@jamii.example");
        using var passkey = new SoftwarePasskey { VerifiesUser = false };
        Assert.False((await RegisterAsync(Workspace, owner, passkey)).IsSuccess);

        passkey.VerifiesUser = true;
        Assert.True((await RegisterAsync(Workspace, owner, passkey)).IsSuccess);

        passkey.VerifiesUser = false;
        Assert.Equal(Refused, await SignInAsync("owner", owner, passkey, 1));

        passkey.VerifiesUser = true;
        Assert.Equal(owner, await SignInAsync("owner", owner, passkey, 2));
    }

    [Fact]
    public async Task APasskeyCannotBeRegisteredToASecondAccountEvenAfterItIsRemoved()
    {
        var owner = await CreateAsync(Workspace, _tenantId, "owner", "owner@jamii.example");
        var other = await CreateAsync(Workspace, _tenantId, "other", "other@jamii.example");
        var elsewhere = await CreateAsync(OtherWorkspace, _otherTenantId, "elsewhere", "elsewhere@jamii.example");
        using var passkey = new SoftwarePasskey();
        Assert.True((await RegisterAsync(Workspace, owner, passkey)).IsSuccess);

        Assert.False((await RegisterAsync(Workspace, other, passkey)).IsSuccess);
        Assert.False((await RegisterAsync(OtherWorkspace, elsewhere, passkey)).IsSuccess);

        await using (var scope = Workspace.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<IamDBContext>();
            (await context.Fido2Credentials.SingleAsync()).MarkAsDeleted(owner);
            await context.SaveChangesAsync();
        }

        Assert.False((await RegisterAsync(Workspace, other, passkey)).IsSuccess);
        Assert.Equal(owner, (await StoredAsync(passkey)).UserId);
    }

    [Fact]
    public async Task AFailedRegistrationSpendsItsChallenge()
    {
        var owner = await CreateAsync(Workspace, _tenantId, "owner", "owner@jamii.example");
        using var passkey = new SoftwarePasskey();
        await using var scope = Workspace.CreateAsyncScope();
        var options = await RequestRegistrationAsync(scope.ServiceProvider, owner);
        var wrongOrigin = passkey.Register(options, "https://elsewhere.example");
        var valid = passkey.Register(options, Origin);

        var rejected = await SendRegistrationAsync(scope.ServiceProvider, owner, wrongOrigin);
        var replayed = await SendRegistrationAsync(scope.ServiceProvider, owner, valid);

        Assert.False(rejected.IsSuccess);
        Assert.False(replayed.IsSuccess);
        Assert.Contains("expired", replayed.Error?.Message ?? replayed.Message, StringComparison.Ordinal);
        Assert.True((await RegisterAsync(Workspace, owner, passkey)).IsSuccess);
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
        services.AddSingleton<ICurrentTenantProvider>(new FixedTenantProvider(tenantId));
        services.AddScoped(provider => new IamDBContext(
            Options(),
            provider.GetRequiredService<ICurrentTenantProvider>(),
            new FixedActorProvider("test-actor")));

        services.AddSingleton(limits);
        services.AddDataProtection().UseEphemeralDataProtectionProvider();
        services.AddIdentityCore<AppUser>()
            .AddRoles<AppRole>()
            .AddEntityFrameworkStores<IamDBContext>()
            .AddUserStore<TenantUserStore>();

        var persistence = typeof(IamUnitOfWork).Assembly.GetTypes();

        foreach (var contract in typeof(IIamUnitOfWork).GetProperties().Select(property => property.PropertyType).Where(type => !type.IsGenericType))
        {
            services.AddScoped(contract, persistence.Single(type => type.IsClass && !type.IsAbstract && contract.IsAssignableFrom(type)));
        }

        services.AddScoped<IIamUnitOfWork, IamUnitOfWork>();
        services.AddSingleton(Substitute.For<IPublisher>());
        services.AddHttpContextAccessor();
        services.AddSingleton(TimeProvider.System);
        services.Configure<JwtSettings>(_ => { });
        services.Configure<PasskeySettings>(settings => settings.ServerDomain = Domain);
        services.AddSingleton<IFido2>(new Fido2(new Fido2Configuration
        {
            RPID = Domain,
            RPName = "LlanSacco",
            Origins = new HashSet<string>([Origin], StringComparer.OrdinalIgnoreCase)
        }));

        services.AddScoped<IPasskeyService, PasskeyService>();
        services.AddSingleton(SessionStandIn());
        var claims = Substitute.For<IClaimsService>();
        claims.GetUserClaimsAsync(Arg.Any<AppUser>(), Arg.Any<Guid?>()).Returns(_ => new List<Claim>());
        services.AddSingleton(claims);
        var jwt = Substitute.For<IJwtService>();
        jwt.CreateTokenAsync(Arg.Any<List<Claim>>()).Returns("access-token");
        jwt.CreateRefreshToken().Returns(_ => Guid.CreateVersion7().ToString());
        services.AddSingleton(jwt);
        return services.BuildServiceProvider();
    }

    private static IServiceManager SessionStandIn()
    {
        var sessions = Substitute.For<ISessionService>();
        sessions.StageSessionAsync(
            Arg.Any<string>(),
            Arg.Any<Guid>(),
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>())
            .Returns(call => AppResponses.Success("Session staged.", call.Arg<Guid>()));

        var manager = Substitute.For<IServiceManager>();
        manager.SessionService.Returns(sessions);
        return manager;
    }

    private static async Task<string> CreateAsync(ServiceProvider provider, Guid tenantId, string name, string email)
    {
        await using var scope = provider.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = AppUser.Create(tenantId, null, name, "Test", "User", email, "+254700000000", "test-actor");
        user.EmailConfirmed = true;
        user.GrantAccess("test-actor", []);
        var created = await users.CreateAsync(user);
        Assert.True(created.Succeeded, string.Join("; ", created.Errors.Select(error => error.Code)));
        return user.Id;
    }

    private async Task ChangeAsync(string userId, Action<AppUser> change)
    {
        await using var scope = Workspace.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<IamDBContext>();
        change(await context.Users.SingleAsync(user => user.Id == userId));
        await context.SaveChangesAsync();
    }

    private async Task<Fido2Credential> StoredAsync(SoftwarePasskey passkey)
    {
        await using var scope = Workspace.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IamDBContext>().Fido2Credentials.IgnoreQueryFilters()
            .AsNoTracking()
            .SingleAsync(credential => credential.CredentialId == passkey.CredentialId);
    }

    private static async Task<AppResponse<bool>> RegisterAsync(ServiceProvider provider, string userId, SoftwarePasskey passkey)
    {
        await using var scope = provider.CreateAsyncScope();
        var options = await RequestRegistrationAsync(scope.ServiceProvider, userId);
        return await SendRegistrationAsync(scope.ServiceProvider, userId, passkey.Register(options, Origin));
    }

    private static async Task<JsonElement> RequestRegistrationAsync(IServiceProvider services, string userId)
    {
        var options = await ActivatorUtilities.CreateInstance<RequestPasskeyRegistrationOptions>(services, SignedInAs(userId))
            .Handle(new RequestPasskeyRegistrationOptionsCommand(), CancellationToken.None);

        Assert.True(options.IsSuccess, options.Message);
        services.GetRequiredService<IamDBContext>().ChangeTracker.Clear();
        return options.Data;
    }

    private static Task<AppResponse<bool>> SendRegistrationAsync(IServiceProvider services, string userId, JsonElement answer)
    {
        return ActivatorUtilities.CreateInstance<RegisterPasskey>(services, SignedInAs(userId))
            .Handle(new RegisterPasskeyCommand(answer), CancellationToken.None);
    }

    private async Task<PasskeyLoginOptionsResponse> RequestOptionsAsync(ServiceProvider? workspace = null)
    {
        await using var scope = (workspace ?? Workspace).CreateAsyncScope();
        var options = await ActivatorUtilities.CreateInstance<RequestPasskeyLoginOptions>(scope.ServiceProvider)
            .Handle(new RequestPasskeyLoginOptionsCommand(), CancellationToken.None);

        Assert.True(options.IsSuccess, options.Message);
        return options.Data!;
    }

    /// <summary>Signs in with fresh options; returns the signed-in account's id, or the message when refused.</summary>
    private async Task<string?> SignInAsync(string? typed, string handle, SoftwarePasskey passkey, uint counter)
    {
        var options = await RequestOptionsAsync();
        return await SendAsync(typed, options.CorrelationId, passkey.Sign(options.Options, Origin, handle, counter));
    }

    private async Task<string?> SendAsync(string? typed, Guid correlationId, JsonElement assertion)
    {
        await using var scope = Workspace.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = new DefaultHttpContext();
        var response = await ActivatorUtilities.CreateInstance<LoginWithPasskey>(scope.ServiceProvider)
            .Handle(new LoginWithPasskeyCommand(typed, correlationId, assertion), CancellationToken.None);

        return response.IsSuccess ? response.Data!.UserId : response.Message;
    }

    private static IUserContextService SignedInAs(string userId)
    {
        var current = Substitute.For<IUserContextService>();
        current.GetCurrentContext().Returns(new UserIdentityContext { AppUserId = userId });
        return current;
    }

    private DbContextOptions<IamDBContext> Options()
    {
        return new DbContextOptionsBuilder<IamDBContext>()
            .UseNpgsql(new Npgsql.NpgsqlConnectionStringBuilder(fixture.GetConnectionString()) { Database = _databaseName }.ConnectionString)
            .Options;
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
