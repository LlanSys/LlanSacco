using LS.Domain.Features.ControlPlane.Tenants.Contracts;
using LS.Domain.Features.IAM.Users.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.Persistence.Features.IAM.DataContext;
using LS.Persistence.Features.IAM.Users.Stores;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace LS.Tests.Unit.Features.IAM;

/// <summary>
/// Every account goes through workspace admission: usernames and emails are unique per workspace, and staff accounts
/// are limited by the workspace's MaxUsers (0 = no limit). Members' portal accounts never take a seat. Ported from
/// StarterTemplate's TenantUserStore; the PostgreSQL lock and unique-index translation are covered by integration tests.
/// </summary>
public sealed class AccountAdmissionTests : IAsyncDisposable
{
    private static readonly Guid TenantId = Guid.CreateVersion7();
    private static readonly Guid OtherTenantId = Guid.CreateVersion7();
    private readonly ITenantAccountLimits _limits = Substitute.For<ITenantAccountLimits>();
    private readonly string _databaseName = Guid.CreateVersion7().ToString();
    private readonly List<ServiceProvider> _providers = [];

    [Fact]
    public async Task StaffAccountsStopAtTheWorkspaceLimitWhileMemberAccountsNeverCount()
    {
        SetLimit(TenantId, 2);
        var users = Users(TenantId);

        Assert.True((await users.CreateAsync(Staff("alice"))).Succeeded);
        Assert.True((await users.CreateAsync(Member("member-one"))).Succeeded);
        Assert.True((await users.CreateAsync(Staff("bob"))).Succeeded);

        var refused = await users.CreateAsync(Staff("carol"));
        Assert.False(refused.Succeeded);
        Assert.Equal(TenantUserStore.TenantAccountLimitReached, Assert.Single(refused.Errors).Code);

        // Members' portal accounts are not seats, so they can still be added.
        Assert.True((await users.CreateAsync(Member("member-two"))).Succeeded);
    }

    [Fact]
    public async Task ZeroMeansNoLimit()
    {
        SetLimit(TenantId, 0);
        var users = Users(TenantId);

        for (var index = 0; index < 5; index++)
        {
            Assert.True((await users.CreateAsync(Staff($"staff-{index}"))).Succeeded);
        }
    }

    [Fact]
    public async Task AnotherWorkspacesAccountsDoNotUseThisWorkspacesSeats()
    {
        SetLimit(TenantId, 1);
        SetLimit(OtherTenantId, 1);

        Assert.True((await Users(OtherTenantId).CreateAsync(Staff("other", OtherTenantId))).Succeeded);
        Assert.True((await Users(TenantId).CreateAsync(Staff("mine"))).Succeeded);
    }

    [Fact]
    public async Task UsernameAndEmailAreUniquePerWorkspaceOnly()
    {
        SetLimit(TenantId, 0);
        SetLimit(OtherTenantId, 0);
        var users = Users(TenantId);

        Assert.True((await users.CreateAsync(Staff("dana"))).Succeeded);

        // Identity's validator refuses a repeated username first; the store refuses a repeated email under its lock.
        var sameName = Staff("dana");
        sameName.Email = "different@example.test";
        Assert.False((await users.CreateAsync(sameName)).Succeeded);

        var sameEmail = Staff("dana-two");
        sameEmail.Email = "dana@example.test";
        var duplicate = await users.CreateAsync(sameEmail);
        Assert.Equal(TenantUserStore.DuplicateTenantIdentity, Assert.Single(duplicate.Errors).Code);

        // The same person can hold an account in another SACCO.
        Assert.True((await Users(OtherTenantId).CreateAsync(Staff("dana", OtherTenantId))).Succeeded);
    }

    [Fact]
    public async Task UnlinkingAMemberAccountNeedsAFreeSeat()
    {
        SetLimit(TenantId, 1);
        var users = Users(TenantId);
        Assert.True((await users.CreateAsync(Staff("seat-holder"))).Succeeded);
        var member = Member("member-later-staff");
        Assert.True((await users.CreateAsync(member)).Succeeded);

        member.MemberId = null;
        var unlinked = await users.UpdateAsync(member);
        Assert.Equal(TenantUserStore.TenantAccountLimitReached, Assert.Single(unlinked.Errors).Code);

        // A profile change that takes no seat is saved as usual.
        var holder = (await users.FindByNameAsync("seat-holder"))!;
        holder.FirstName = "Renamed";
        Assert.True((await users.UpdateAsync(holder)).Succeeded);
    }

    [Fact]
    public async Task AnAccountForAnotherWorkspaceOrAnUnknownWorkspaceIsRefused()
    {
        SetLimit(TenantId, 0);
        var users = Users(TenantId);

        var foreign = await users.CreateAsync(Staff("intruder", OtherTenantId));
        Assert.Equal(TenantUserStore.TenantUnavailable, Assert.Single(foreign.Errors).Code);

        _limits.GetLimitAsync(TenantId, Arg.Any<CancellationToken>()).Returns((int?)null);
        var unknown = await users.CreateAsync(Staff("orphan"));
        Assert.Equal(TenantUserStore.TenantUnavailable, Assert.Single(unknown.Errors).Code);
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var provider in _providers)
        {
            await provider.DisposeAsync();
        }
    }

    private void SetLimit(Guid tenantId, int limit) => _limits.GetLimitAsync(tenantId, Arg.Any<CancellationToken>()).Returns(limit);

    // One identity stack per workspace over a shared database, as each request runs in its own workspace scope.
    private UserManager<AppUser> Users(Guid tenantId)
    {
        var services = new ServiceCollection().AddLogging();
        services.AddScoped(_ => new IamDBContext(
            new DbContextOptionsBuilder<IamDBContext>().UseInMemoryDatabase(_databaseName).Options,
            new FixedTenantProvider(tenantId),
            new FixedActorProvider("test-actor")));

        services.AddSingleton(_limits);
        services.AddDataProtection().UseEphemeralDataProtectionProvider();
        services.AddIdentityCore<AppUser>(options => options.User.RequireUniqueEmail = false)
            .AddRoles<AppRole>()
            .AddEntityFrameworkStores<IamDBContext>()
            .AddUserStore<TenantUserStore>();

        // Root-provider resolution keeps one context per workspace for the test's lifetime; the provider is disposed
        // with the test.
        var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = false });
        _providers.Add(provider);
        return provider.GetRequiredService<UserManager<AppUser>>();
    }

    private static AppUser Staff(string name, Guid? tenantId = null) => AppUser.Create(tenantId ?? TenantId, null, name, "Staff", "User", $"{name}@example.test", "+254700000000", "test-actor");

    private static AppUser Member(string name)
    {
        return AppUser.CreateForMember(
            TenantId,
            Guid.CreateVersion7(),
            name,
            "Member",
            "User",
            $"{name}@example.test",
            "+254700000000",
            string.Empty,
            "test-actor");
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
