using LS.Domain.Features.ControlPlane.Tenants.Contracts;
using LS.Domain.Features.IAM.Users.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.Infrastructure.Features.IAM.Users.Contracts.Implementations.Services;
using LS.Persistence.Features.IAM.DataContext;
using LS.Persistence.Features.IAM.Users.Stores;
using LS.Tests.Integration.TestFixtures;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Xunit;

namespace LS.Tests.Integration;

/// <summary>
/// External sign-in codes are single-use, hashed, workspace- and stamp-bound and provider-scoped. Exchange codes last two
/// minutes; connection tickets survive a real provider sign-in with password and MFA, so they last ten (StarterTemplate
/// #58). Redemption is one atomic update, so a code works once even when redeemed concurrently.
/// </summary>
public sealed class SsoCodeStoreTests_PostgreSql(PostgreSqlDbFixture fixture) : IClassFixture<PostgreSqlDbFixture>, IAsyncLifetime
{
    private static readonly DateTimeOffset Start = new(2026, 12, 6, 8, 0, 0, TimeSpan.Zero);
    private readonly Guid _tenantId = Guid.CreateVersion7();
    private readonly string _databaseName = "ssocodes_" + Guid.CreateVersion7().ToString("N");
    private readonly SettableClock _clock = new(Start);
    private ServiceProvider? _provider;

    public async Task InitializeAsync()
    {
        var limits = Substitute.For<ITenantAccountLimits>();
        limits.GetLimitAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(0);
        var services = new ServiceCollection().AddLogging();
        services.AddScoped(_ => new IamDBContext(Options(), new FixedTenantProvider(_tenantId), new FixedActorProvider("test-actor")));
        services.AddSingleton<ICurrentTenantProvider>(new FixedTenantProvider(_tenantId));
        services.AddSingleton<TimeProvider>(_clock);
        services.AddSingleton(limits);
        services.AddDataProtection().UseEphemeralDataProtectionProvider();
        services.AddIdentityCore<AppUser>()
            .AddRoles<AppRole>()
            .AddEntityFrameworkStores<IamDBContext>()
            .AddUserStore<TenantUserStore>();

        services.AddScoped<SsoCodeStore>();
        _provider = services.BuildServiceProvider();

        await using var scope = _provider.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IamDBContext>().Database.EnsureCreatedAsync();
    }

    [Fact]
    public async Task ConnectionTicketsOutliveAProviderSignInWhileExchangeCodesStayShort()
    {
        var user = await CreateUserAsync("lifetimes");

        Assert.Equal(TimeSpan.FromMinutes(2), SsoCodeStore.LifetimeFor(null));
        Assert.Equal(TimeSpan.FromMinutes(10), SsoCodeStore.LifetimeFor("EntraId"));

        // A connection ticket still works after a slow provider sign-in, once, for its own provider only.
        var ticket = await IssueAsync(user, "EntraId");
        _clock.Now = Start.AddMinutes(9);
        Assert.Null(await ConsumeAsync(ticket, "Google"));
        Assert.Null(await ConsumeAsync(ticket, null));
        Assert.Equal(user.Id, (await ConsumeAsync(ticket, "EntraId"))?.Id);
        Assert.Null(await ConsumeAsync(ticket, "EntraId"));

        _clock.Now = Start;
        var stale = await IssueAsync(user, "EntraId");
        _clock.Now = Start.AddMinutes(10);
        Assert.Null(await ConsumeAsync(stale, "EntraId"));

        // Exchange codes keep their two-minute lifetime.
        _clock.Now = Start;
        var code = await IssueAsync(user, null);
        _clock.Now = Start.AddMinutes(1);
        Assert.Equal(user.Id, (await ConsumeAsync(code, null))?.Id);

        _clock.Now = Start;
        var expired = await IssueAsync(user, null);
        _clock.Now = Start.AddMinutes(3);
        Assert.Null(await ConsumeAsync(expired, null));
    }

    [Fact]
    public async Task ACodeIsRedeemedOnceEvenConcurrentlyAndOnlyWhileTheSecurityStampHolds()
    {
        var user = await CreateUserAsync("single-use");
        var code = await IssueAsync(user, null);

        var redemptions = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => ConsumeAsync(code, null)));
        Assert.Single(redemptions, redeemed => redeemed is not null);

        // Changing the security stamp (password change, revoked access) retires codes issued before it.
        var beforeStampChange = await IssueAsync(user, null);

        await using (var scope = _provider!.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            Assert.True((await users.UpdateSecurityStampAsync((await users.FindByIdAsync(user.Id))!)).Succeeded);
        }

        Assert.Null(await ConsumeAsync(beforeStampChange, null));

        // Only the hash is stored.
        await using var check = _provider!.CreateAsyncScope();
        Assert.False(await check.ServiceProvider.GetRequiredService<IamDBContext>().SsoAuthorizationCodes
            .IgnoreQueryFilters()
            .AnyAsync(item => item.Hash == code));
    }

    public async Task DisposeAsync()
    {
        if (_provider is not null)
        {
            await using var scope = _provider.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IamDBContext>().Database.EnsureDeletedAsync();
            await _provider.DisposeAsync();
        }
    }

    private async Task<AppUser> CreateUserAsync(string name)
    {
        await using var scope = _provider!.CreateAsyncScope();
        var user = AppUser.Create(_tenantId, null, name, "Test", "User", $"{name}@example.test", "+254700000000", "test-actor");
        user.IsActive = true;
        user.EmailConfirmed = true;
        Assert.True((await scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>().CreateAsync(user)).Succeeded);
        return user;
    }

    private async Task<string> IssueAsync(AppUser user, string? provider)
    {
        await using var scope = _provider!.CreateAsyncScope();
        var current = await scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>().FindByIdAsync(user.Id);
        return await scope.ServiceProvider.GetRequiredService<SsoCodeStore>().IssueAsync(current!, provider, CancellationToken.None);
    }

    private async Task<AppUser?> ConsumeAsync(string code, string? provider)
    {
        await using var scope = _provider!.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<SsoCodeStore>().ConsumeAsync(code, provider, CancellationToken.None);
    }

    private DbContextOptions<IamDBContext> Options()
    {
        return new DbContextOptionsBuilder<IamDBContext>()
            .UseNpgsql(new Npgsql.NpgsqlConnectionStringBuilder(fixture.GetConnectionString()) { Database = _databaseName }.ConnectionString)
            .Options;
    }

    private sealed class SettableClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;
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
