using LS.Domain.Features.ControlPlane.Tenants.Contracts;
using LS.Domain.Features.IAM.Users.Entities;
using LS.Domain.Shared.Contracts.Common;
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
/// On PostgreSQL, account admission takes a per-workspace advisory lock, so concurrent requests cannot both take the
/// last seat, and the per-workspace unique indexes back up the store's duplicate check.
/// </summary>
public sealed class AccountAdmissionTests_PostgreSql(PostgreSqlDbFixture fixture) : IClassFixture<PostgreSqlDbFixture>, IAsyncLifetime
{
    private readonly Guid _tenantId = Guid.CreateVersion7();
    private readonly string _databaseName = "admission_" + Guid.CreateVersion7().ToString("N");
    private readonly ITenantAccountLimits _limits = Substitute.For<ITenantAccountLimits>();
    private ServiceProvider? _provider;

    public async Task InitializeAsync()
    {
        var services = new ServiceCollection().AddLogging();
        services.AddScoped(_ => new IamDBContext(Options(), new FixedTenantProvider(_tenantId), new FixedActorProvider("test-actor")));
        services.AddSingleton(_limits);
        services.AddDataProtection().UseEphemeralDataProtectionProvider();
        services.AddIdentityCore<AppUser>()
            .AddRoles<AppRole>()
            .AddEntityFrameworkStores<IamDBContext>()
            .AddUserStore<TenantUserStore>();

        _provider = services.BuildServiceProvider();

        await using var scope = _provider.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IamDBContext>().Database.EnsureCreatedAsync();
    }

    [Fact]
    public async Task ConcurrentRequestsCannotBothTakeTheLastSeat()
    {
        _limits.GetLimitAsync(_tenantId, Arg.Any<CancellationToken>()).Returns(1);

        var results = await Task.WhenAll(Enumerable.Range(0, 4).Select(index => CreateAsync($"racer-{index}")));

        Assert.Single(results, result => result.Succeeded);
        Assert.All(
            results.Where(result => !result.Succeeded),
            result => Assert.Equal(TenantUserStore.TenantAccountLimitReached, Assert.Single(result.Errors).Code));

        await using var scope = _provider!.CreateAsyncScope();
        Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<IamDBContext>().Users.CountAsync());
    }

    [Fact]
    public async Task TheDatabaseRefusesADuplicateEmailInTheSameWorkspace()
    {
        _limits.GetLimitAsync(_tenantId, Arg.Any<CancellationToken>()).Returns(0);
        Assert.True((await CreateAsync("first", "shared@example.test")).Succeeded);

        // Bypass the store to prove the index itself holds.
        await using var scope = _provider!.CreateAsyncScope();
        var iam = scope.ServiceProvider.GetRequiredService<IamDBContext>();
        var bypass = AppUser.Create(_tenantId, null, "second", "Second", "User", "shared@example.test", "+254700000000", "test-actor");
        bypass.NormalizedUserName = "SECOND";
        bypass.NormalizedEmail = "SHARED@EXAMPLE.TEST";
        iam.Users.Add(bypass);

        var exception = await Assert.ThrowsAsync<DbUpdateException>(() => iam.SaveChangesAsync());
        Assert.Equal("23505", (exception.InnerException as Npgsql.PostgresException)?.SqlState);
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

    private async Task<IdentityResult> CreateAsync(string name, string? email = null)
    {
        await using var scope = _provider!.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = AppUser.Create(_tenantId, null, name, "Test", "User", email ?? $"{name}@example.test", "+254700000000", "test-actor");
        return await users.CreateAsync(user);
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
