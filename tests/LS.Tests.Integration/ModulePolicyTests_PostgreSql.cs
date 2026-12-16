using LS.Domain.Features.ControlPlane.Modules.Entities;
using LS.Domain.Features.ControlPlane.Tenants.Entities;
using LS.Domain.Features.ControlPlane.Tenants.Enums;
using LS.Persistence.Features.ControlPlane.DataContext;
using LS.Persistence.Features.IAM.DataContext;
using LS.Tests.Integration.TestFixtures;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace LS.Tests.Integration;

/// <summary>What a workspace can use, read from the database the migrations create.</summary>
public sealed class ModulePolicyTests_PostgreSql(PostgreSqlDbFixture fixture) : IClassFixture<PostgreSqlDbFixture>, IAsyncLifetime
{
    private readonly string _connection = new NpgsqlConnectionStringBuilder(fixture.GetConnectionString())
    {
        Database = $"module_policy_{Guid.CreateVersion7():N}"
    }.ConnectionString;

    public async Task InitializeAsync()
    {
        await using var plane = CreateControlPlane();
        await plane.Database.MigrateAsync();
        await using var iam = new IamPostgreSqlDBContext(new DbContextOptionsBuilder<IamPostgreSqlDBContext>().UseNpgsql(_connection).Options);
        await iam.Database.MigrateAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task A_module_is_usable_only_with_everything_it_depends_on()
    {
        var workspace = await AddWorkspaceAsync(TenantStatus.Active, "core", "iam", "accounting", "membership", "loans");

        var access = await ModulePolicies.ReadAsync(_connection, workspace);

        // Loans needs Banking, which is not assigned.
        Assert.Equal(["accounting", "core", "iam", "membership"], access.Modules.Order(StringComparer.Ordinal));
        Assert.True(access.PermissionAvailable("members.view"));
        Assert.False(access.PermissionAvailable("applications.view"));
        Assert.False(access.PermissionAvailable("control_plane.view_tenants"));

        var preview = await ModulePolicies.ReadAsync(_connection, workspace, preview: " Banking ");
        Assert.True(preview.PermissionAvailable("applications.view"));
    }

    [Fact]
    public async Task An_assignment_stops_counting_when_it_expires()
    {
        var expires = new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var workspace = await AddWorkspaceAsync(TenantStatus.Active, "core", "hr");
        await using (var plane = CreateControlPlane())
        {
            (await plane.TenantModules.SingleAsync(module => module.TenantId == workspace && module.ModuleKey == "hr")).ExpiresAt = expires;
            await plane.SaveChangesAsync();
        }

        Assert.Contains("hr", (await ModulePolicies.ReadAsync(_connection, workspace, new At(expires.AddSeconds(-1)))).Modules);
        Assert.DoesNotContain("hr", (await ModulePolicies.ReadAsync(_connection, workspace, new At(expires))).Modules);
    }

    [Fact]
    public async Task A_mixed_case_or_padded_module_key_still_resolves_to_its_module()
    {
        var workspace = await AddWorkspaceAsync(TenantStatus.Active, " Core ", "IAM", "Membership ");

        var access = await ModulePolicies.ReadAsync(_connection, workspace);

        Assert.Equal(["core", "iam", "membership"], access.Modules.Order(StringComparer.Ordinal));
        Assert.True(access.PermissionAvailable("Members.View"));
    }

    [Fact]
    public async Task A_workspace_flag_overrides_the_platform_default()
    {
        var off = await AddWorkspaceAsync(TenantStatus.Active, "core", "hr");
        var on = await AddWorkspaceAsync(TenantStatus.Active, "core", "hr");
        await using (var plane = CreateControlPlane())
        {
            plane.ModuleFeatureFlags.AddRange(Flag(Guid.Empty, enabled: false), Flag(on, enabled: true));
            await plane.SaveChangesAsync();
        }

        Assert.DoesNotContain("hr", (await ModulePolicies.ReadAsync(_connection, off)).Modules);
        Assert.Contains("hr", (await ModulePolicies.ReadAsync(_connection, on)).Modules);

        static ModuleFeatureFlag Flag(Guid scope, bool enabled)
            => new() { ScopeTenantId = scope, ModuleKey = " HR ", Key = "Enabled", Name = "HR availability", IsEnabled = enabled, CreatedBy = "fixture" };
    }

    [Fact]
    public async Task A_workspace_that_is_not_active_can_use_nothing()
    {
        var workspace = await AddWorkspaceAsync(TenantStatus.Suspended, "core", "iam");

        Assert.Empty((await ModulePolicies.ReadAsync(_connection, workspace)).Modules);
    }

    private async Task<Guid> AddWorkspaceAsync(TenantStatus status, params string[] modules)
    {
        await using var plane = CreateControlPlane();
        var key = $"t{Guid.CreateVersion7():N}";
        var tenant = new Tenant
        {
            Identifier = key,
            DisplayName = "Demo SACCO",
            HostName = key + ".invalid",
            DeploymentStampId = Tenant.PlatformTenantId,
            Status = status,
            CreatedBy = "fixture"
        };
        plane.Tenants.Add(tenant);
        plane.TenantModules.AddRange(modules.Select(module => new TenantModule { TenantId = tenant.Id, ModuleKey = module, CreatedBy = "fixture" }));
        await plane.SaveChangesAsync();
        return tenant.Id;
    }

    private ControlPlanePostgreSqlDBContext CreateControlPlane()
        => new(new DbContextOptionsBuilder<ControlPlanePostgreSqlDBContext>().UseNpgsql(_connection).Options);

    private sealed class At(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
