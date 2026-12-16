using LS.Domain.Features.ControlPlane.Modules.Entities;
using LS.Domain.Features.IAM.Menus.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.Persistence.Features.ControlPlane.DataContext;
using LS.Persistence.Features.IAM.DataContext;
using LS.Tests.Integration.TestFixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace LS.Tests.Integration;

/// <summary>
/// The module tables are created by the real migrations, not from the model, so a missing column default or index shows up here.
/// </summary>
public sealed class ModuleDataModelTests_PostgreSql(PostgreSqlDbFixture fixture) : IClassFixture<PostgreSqlDbFixture>
{
    private const string BeforeModuleOwnership = "_SeedBranchPermissions";
    private const string ModuleOwnership = "_AddModuleOwnership";
    private readonly string _connection = new NpgsqlConnectionStringBuilder(fixture.GetConnectionString())
    {
        Database = $"module_model_{Guid.CreateVersion7():N}"
    }.ConnectionString;

    [Fact]
    public async Task Module_rows_can_be_added_and_changed()
    {
        await using (var db = CreateControlPlane())
        {
            await db.Database.MigrateAsync();
            db.ModuleDefinitions.Add(NewDefinition("Test-Loans", "Banking"));
            db.ModuleCatalogue.Add(NewCatalogueEntry("test-loans.home"));
            db.ModuleFeatureFlags.Add(NewFlag(Guid.Empty));
            await db.SaveChangesAsync();
        }

        await using (var db = CreateControlPlane())
        {
            var module = await db.ModuleDefinitions.SingleAsync(row => row.Key == "test-loans");
            Assert.Equal(["banking"], module.DependencyKeys);
            Assert.True(module.ChangeAvailability(DateTimeOffset.UtcNow, active: false, retire: true, "fixture"));
            await db.SaveChangesAsync();
        }

        await using var read = CreateControlPlane();
        Assert.True((await read.ModuleDefinitions.SingleAsync(row => row.Key == "test-loans")).IsRetired);
        var entry = await read.ModuleCatalogue.SingleAsync(row => row.Key == "test-loans.home");
        Assert.Equal(ModuleCatalogueKind.Page, entry.Kind);
        Assert.Equal(["loans.view"], entry.PermissionKeys);
        Assert.False((await read.ModuleFeatureFlags.SingleAsync(row => row.ModuleKey == "test-loans")).IsEnabled);
    }

    [Fact]
    public async Task Module_keys_are_unique_whatever_case_they_are_given_in()
    {
        await using var db = CreateControlPlane();
        await db.Database.MigrateAsync();
        db.ModuleDefinitions.Add(NewDefinition("test-hr"));
        // A workspace's flag sits beside the platform default for the same feature.
        db.ModuleFeatureFlags.AddRange(NewFlag(Guid.Empty), NewFlag(Guid.CreateVersion7()));
        await db.SaveChangesAsync();

        db.ModuleDefinitions.Add(NewDefinition(" Test-HR "));
        await AssertUniqueViolationAsync(db);

        db.ModuleFeatureFlags.Add(NewFlag(Guid.Empty));
        await AssertUniqueViolationAsync(db);
    }

    [Fact]
    public async Task Upgrade_leaves_existing_permissions_and_roles_without_a_module()
    {
        var tenantId = Guid.CreateVersion7();
        await using var db = CreateIam(tenantId);
        await MigrateToAsync(db, BeforeModuleOwnership);
        var permissionsBefore = await CountAsync(db, "SELECT COUNT(*)::int AS \"Value\" FROM \"Permissions\"");
        var roleId = Guid.CreateVersion7().ToString();
        await db.Database.ExecuteSqlAsync(
            $"""INSERT INTO "Roles" ("Id", "Name", "NormalizedName", "TenantId", "IsDeleted") VALUES ({roleId}, 'Teller', 'TELLER', {tenantId}, false)""");

        // Stop at the migration under test: a later one gives the seeded permissions their modules.
        await MigrateToAsync(db, ModuleOwnership);

        Assert.True(permissionsBefore > 0);
        Assert.Equal(permissionsBefore, await CountAsync(db, "SELECT COUNT(*)::int AS \"Value\" FROM \"Permissions\" WHERE \"ModuleKey\" IS NULL"));
        // Read only the columns this migration added: the current model has later ones this schema lacks.
        var role = await db.Roles.Where(row => row.Id == roleId)
            .Select(row => new { row.ModuleKey, row.TemplateKey, row.TemplateVersion })
            .SingleAsync();
        Assert.Null(role.ModuleKey);
        Assert.Null(role.TemplateKey);
        Assert.Equal(0, role.TemplateVersion);
    }

    [Fact]
    public async Task Navigation_overrides_belong_to_one_workspace_and_can_be_added_again_after_removal()
    {
        var first = Guid.CreateVersion7();
        var second = Guid.CreateVersion7();

        await using (var db = CreateIam(first))
        {
            await db.Database.MigrateAsync();
            db.NavigationOverrides.Add(NewOverride("Loans", "Credit"));
            await db.SaveChangesAsync();

            db.NavigationOverrides.Add(NewOverride(" LOANS ", "Duplicate"));
            await AssertUniqueViolationAsync(db);

            db.Remove(await db.NavigationOverrides.SingleAsync());
            await db.SaveChangesAsync();
            db.NavigationOverrides.Add(NewOverride("loans", "Lending"));
            await db.SaveChangesAsync();
        }

        await using (var db = CreateIam(second))
        {
            Assert.Empty(await db.NavigationOverrides.ToListAsync());
            db.NavigationOverrides.Add(NewOverride("loans", "Borrowing"));
            await db.SaveChangesAsync();
        }

        await using var read = CreateIam(first);
        Assert.Equal("Lending", (await read.NavigationOverrides.SingleAsync()).Title);
        Assert.Equal(3, await read.NavigationOverrides.IgnoreQueryFilters().CountAsync());
    }

    private static async Task AssertUniqueViolationAsync(DbContext db)
    {
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.UniqueViolation, Assert.IsType<PostgresException>(error.InnerException).SqlState);
        db.ChangeTracker.Clear();
    }

    private static Task MigrateToAsync(DbContext db, string suffix)
        => db.GetService<IMigrator>().MigrateAsync(db.Database.GetMigrations().Single(name => name.EndsWith(suffix, StringComparison.Ordinal)));

    private static async Task<int> CountAsync(DbContext db, string sql) => await db.Database.SqlQueryRaw<int>(sql).SingleAsync();

    private static ModuleDefinition NewDefinition(string key, params string[] dependencies)
        => new() { Key = key, Name = "Test module", DependencyKeys = dependencies, CreatedBy = "fixture" };

    private static ModuleCatalogueEntry NewCatalogueEntry(string key)
        => new() { ModuleKey = "test-loans", Key = key, Title = "Loans", Path = "/loans", PermissionKeys = ["Loans.View"], CreatedBy = "fixture" };

    private static ModuleFeatureFlag NewFlag(Guid scope)
        => new() { ScopeTenantId = scope, ModuleKey = "test-loans", Key = "quick-apply", Name = "Quick apply", CreatedBy = "fixture" };

    private static NavigationOverride NewOverride(string pageKey, string title)
        => new() { PageKey = pageKey, Title = title, CreatedBy = "fixture" };

    private ControlPlanePostgreSqlDBContext CreateControlPlane()
        => new(new DbContextOptionsBuilder<ControlPlanePostgreSqlDBContext>().UseNpgsql(_connection).Options);

    private IamPostgreSqlDBContext CreateIam(Guid tenantId)
        => new(new DbContextOptionsBuilder<IamPostgreSqlDBContext>().UseNpgsql(_connection).Options, new FixedTenant(tenantId));

    private sealed class FixedTenant(Guid tenantId) : ICurrentTenantProvider
    {
        public Guid TenantId { get; } = tenantId;
    }
}
