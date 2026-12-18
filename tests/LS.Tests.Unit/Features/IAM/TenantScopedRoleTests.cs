using LS.Domain.Features.IAM.Users.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.Infrastructure.Contracts.Implementations.Common;
using LS.Infrastructure.Extensions;
using LS.Infrastructure.Features.IAM.Provisioning;
using LS.Persistence.Features.IAM.DataContext;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LS.Tests.Unit.Features.IAM;

/// <summary>
/// Roles belong to a tenant: each tenant gets its own standard set, sees only its own roles, and a membership
/// can never link a user to another tenant's role.
/// </summary>
public sealed class TenantScopedRoleTests : IAsyncDisposable
{
    private static readonly Guid TenantA = Guid.CreateVersion7();
    private static readonly Guid TenantB = Guid.CreateVersion7();
    private readonly ServiceProvider _provider;

    public TenantScopedRoleTests()
    {
        var databaseName = Guid.CreateVersion7().ToString();
        var services = new ServiceCollection().AddLogging();
        services.AddScoped<BackgroundExecutionContext>();
        services.AddScoped<ICurrentTenantProvider, ScopeTenantProvider>();
        services.AddScoped<ICurrentActorProvider>(_ => new FixedActorProvider("role-test"));
        services.AddScoped(provider => new IamDBContext(
            new DbContextOptionsBuilder<IamDBContext>().UseInMemoryDatabase(databaseName).Options,
            provider.GetRequiredService<ICurrentTenantProvider>(),
            provider.GetRequiredService<ICurrentActorProvider>()));
        services.AddDataProtection().UseEphemeralDataProtectionProvider();
        services.AddIdentityCore<AppUser>(DependencyInjection.ConfigureIdentityOptions)
            .AddRoles<AppRole>()
            .AddEntityFrameworkStores<IamDBContext>();
        services.AddScoped<TenantRoleProvisioner>();
        _provider = services.BuildServiceProvider();
    }

    [Fact]
    public async Task Each_tenant_gets_its_own_standard_roles()
    {
        var provisioner = _provider.GetRequiredService<TenantRoleProvisioner>();
        await provisioner.EnsureDefaultRolesAsync(TenantA, "role-test", CancellationToken.None);
        await provisioner.EnsureDefaultRolesAsync(TenantB, "role-test", CancellationToken.None);
        await provisioner.EnsureDefaultRolesAsync(TenantA, "role-test", CancellationToken.None);

        await using var scope = Scope(TenantA);
        var iam = scope.ServiceProvider.GetRequiredService<IamDBContext>();

        // Job roles come later, from the templates of the tenant's modules (ModuleRolloutTests_PostgreSql).
        Assert.Equal(["Member", "Tenant Administrator"], await iam.Roles.Select(role => role.Name!).OrderBy(name => name).ToArrayAsync());
        Assert.All(await iam.Roles.ToListAsync(), role => Assert.Equal(TenantA, role.TenantId));
        Assert.Equal("iam-administrator", (await iam.Roles.SingleAsync(role => role.Name == "Tenant Administrator")).TemplateKey);
        Assert.Empty(await iam.RoleClaims.ToListAsync());
        Assert.Equal(4, await iam.Roles.IgnoreQueryFilters().CountAsync());
    }

    [Fact]
    public async Task A_user_cannot_be_given_another_tenants_role()
    {
        var provisioner = _provider.GetRequiredService<TenantRoleProvisioner>();
        await provisioner.EnsureDefaultRolesAsync(TenantB, "role-test", CancellationToken.None);

        string foreignRoleId;
        await using (var tenantB = Scope(TenantB))
        {
            foreignRoleId = (await tenantB.ServiceProvider.GetRequiredService<IamDBContext>().Roles.FirstAsync()).Id;
        }

        await using var scope = Scope(TenantA);
        var iam = scope.ServiceProvider.GetRequiredService<IamDBContext>();
        var user = AppUser.CreateSystemUser(TenantA, "role-user", "role-user@example.test", "role-test");
        iam.Users.Add(user);
        await iam.SaveChangesAsync();

        iam.UserRoles.Add(new IdentityUserRole<string> { UserId = user.Id, RoleId = foreignRoleId });
        await Assert.ThrowsAsync<InvalidOperationException>(() => iam.SaveChangesAsync());
    }

    private AsyncServiceScope Scope(Guid tenantId)
    {
        var scope = _provider.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<BackgroundExecutionContext>().Initialize(tenantId, "role-test");
        return scope;
    }

    public async ValueTask DisposeAsync() => await _provider.DisposeAsync();

    private sealed class ScopeTenantProvider(BackgroundExecutionContext context) : ICurrentTenantProvider
    {
        public Guid TenantId => context.TenantId ?? Guid.Empty;
    }

    private sealed class FixedActorProvider(string actorId) : ICurrentActorProvider
    {
        public string ActorId { get; } = actorId;
    }
}
