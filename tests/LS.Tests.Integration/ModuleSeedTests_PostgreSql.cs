using System.Reflection;
using LS.Api.Common.Authorization;
using LS.Application.Features.ControlPlane.Modules;
using LS.Application.Features.IAM.Permissions.Mappings;
using LS.Domain.Features.ControlPlane.Modules.Entities;
using LS.Domain.Features.IAM.Permissions.Entities;
using LS.Domain.Features.IAM.Users.Entities;
using LS.Persistence.Features.ControlPlane.DataContext;
using LS.Persistence.Features.IAM.DataContext;
using LS.SharedKernel.Features.ControlPlane.Modules;
using LS.Tests.Integration.TestFixtures;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace LS.Tests.Integration;

/// <summary>The module data the migrations seed must agree with the code this deployment contains.</summary>
public sealed class ModuleSeedTests_PostgreSql(PostgreSqlDbFixture fixture) : IClassFixture<PostgreSqlDbFixture>
{
    private const string BeforePermissionModules = "_AddPasskeyChallenges";
    private const string BeforePayrollRetirement = "_SeedPermissionModules";
    private static readonly string[] RetiredPayrollKeys = ["payroll.view", "payroll.manage"];

    private readonly string _connection = new NpgsqlConnectionStringBuilder(fixture.GetConnectionString())
    {
        Database = $"module_seed_{Guid.CreateVersion7():N}"
    }.ConnectionString;

    [Fact]
    public async Task Seeded_modules_are_the_deployed_ones_and_can_all_be_used_together()
    {
        await using var db = CreateControlPlane();
        await db.Database.MigrateAsync();

        var modules = await db.ModuleDefinitions.AsNoTracking().ToListAsync();

        Assert.Equal(DeployedModuleManifest.Modules.Order(StringComparer.Ordinal), modules.Select(module => module.Key).Order(StringComparer.Ordinal));
        Assert.All(modules, module => Assert.True(module.IsActive && !module.IsRetired));
        Assert.Equal(ModuleDefinition.EssentialKeys, modules.Where(module => module.IsEssential).Select(module => module.Key).Order(StringComparer.Ordinal));
        Assert.Equal(ModuleDefinition.EssentialKeys, DeployedModuleManifest.EssentialModules.Order(StringComparer.Ordinal));
        Assert.True(ModuleDependencyGraph.IsAcyclic(Dependencies(modules)));
    }

    [Fact]
    public async Task Catalogue_agrees_with_the_manifest_and_the_seeded_permissions()
    {
        await using var controlPlane = CreateControlPlane();
        await controlPlane.Database.MigrateAsync();
        await using var iam = CreateIam();
        await iam.Database.MigrateAsync();

        var catalogue = await controlPlane.ModuleCatalogue.AsNoTracking().ToListAsync();
        var pages = catalogue.Where(entry => entry.Kind == ModuleCatalogueKind.Page).ToArray();
        var permissions = await iam.Permissions.IgnoreQueryFilters().AsNoTracking().ToListAsync();

        Assert.NotEmpty(pages);
        Assert.All(pages, page => Assert.Equal(ModulePageBindings.Owner(page.Path), page.ModuleKey));
        Assert.All(
            pages.Where(page => page.ParentKey is not null),
            page => Assert.Contains(pages, parent => parent.Key == page.ParentKey));

        Assert.All(
            permissions,
            permission => Assert.Equal(
                permission.Key.StartsWith("control_plane.", StringComparison.Ordinal), permission.ModuleKey is null));

        Assert.Equal(
            permissions.Where(permission => permission.ModuleKey is not null)
                .Select(permission => $"{permission.Key}|{permission.ModuleKey}")
                .Order(StringComparer.Ordinal),
            catalogue.Where(entry => entry.Kind == ModuleCatalogueKind.Permission)
                .Select(entry => $"{entry.Key}|{entry.ModuleKey}")
                .Order(StringComparer.Ordinal));

        // Other workspaces read permissions from the catalogue, which must describe them as the stored rows do.
        Assert.Equal(
            permissions.Where(permission => permission.ModuleKey is not null).Select(PermissionMapping.ToPermissionResponse).OrderBy(permission => permission.Id),
            catalogue.Where(entry => entry.Kind == ModuleCatalogueKind.Permission).Select(PermissionMapping.ToPermissionResponse).OrderBy(permission => permission.Id));
    }

    [Fact]
    public async Task Catalogue_entries_use_only_permissions_their_module_can_rely_on()
    {
        await using var db = CreateControlPlane();
        await db.Database.MigrateAsync();

        var dependencies = Dependencies(await db.ModuleDefinitions.AsNoTracking().ToListAsync());
        var catalogue = await db.ModuleCatalogue.AsNoTracking().ToListAsync();
        var owners = catalogue.Where(entry => entry.Kind == ModuleCatalogueKind.Permission)
            .ToDictionary(entry => entry.Key, entry => entry.ModuleKey, StringComparer.Ordinal);

        foreach (var entry in catalogue.Where(entry => entry.Kind != ModuleCatalogueKind.Permission))
        {
            var available = WithDependencies(entry.ModuleKey, dependencies);
            Assert.All(entry.PermissionKeys, key => Assert.Contains(owners[key], available));
        }

        var administrator = Assert.Single(catalogue, entry => entry.Key == "iam-administrator");
        Assert.Equal(ModuleCatalogueKind.RoleTemplate, administrator.Kind);
        Assert.Equal(
            owners.Where(owner => owner.Value == "iam").Select(owner => owner.Key).Order(StringComparer.Ordinal),
            administrator.PermissionKeys.Order(StringComparer.Ordinal));
    }

    /// <summary>Otherwise an action would be refused because of a module it does not belong to.</summary>
    [Fact]
    public async Task Each_controller_asks_only_for_permissions_its_module_can_rely_on()
    {
        await using var db = CreateControlPlane();
        await db.Database.MigrateAsync();
        var dependencies = Dependencies(await db.ModuleDefinitions.AsNoTracking().ToListAsync());
        var owners = (await db.ModuleCatalogue.AsNoTracking().Where(entry => entry.Kind == ModuleCatalogueKind.Permission).ToListAsync())
            .ToDictionary(entry => entry.Key, entry => entry.ModuleKey, StringComparer.Ordinal);

        var uses = typeof(RequireModuleAttribute).Assembly.GetTypes()
            .Where(type => type.IsDefined(typeof(RequireModuleAttribute), inherit: true))
            .SelectMany(type => type.GetMethods().Cast<MemberInfo>().Append(type)
                .SelectMany(member => member.GetCustomAttributes<RequirePermissionAttribute>())
                .SelectMany(attribute => attribute.Permissions)
                .Select(permission => (type.GetCustomAttribute<RequireModuleAttribute>()!.ModuleKey, type.Name, Permission: permission)))
            .Distinct()
            .ToArray();

        Assert.NotEmpty(uses);
        Assert.Empty(uses
            .Where(use => !WithDependencies(use.ModuleKey, dependencies).Contains(owners[use.Permission]))
            .Select(use => $"{use.Name} ({use.ModuleKey}) asks for {use.Permission} ({owners[use.Permission]})"));
    }

    [Fact]
    public async Task Upgrade_keeps_reference_data_and_permissions_an_administrator_added()
    {
        await using var db = CreateIam();
        await db.GetService<IMigrator>().MigrateAsync(
            db.Database.GetMigrations().Single(name => name.EndsWith(BeforePermissionModules, StringComparison.Ordinal)));

        var contextId = Guid.CreateVersion7();
        var permissionId = Guid.CreateVersion7();
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO "PermissionContexts" ("Id", "Key", "Label", "Description", "IsActive", "IsDeleted", "TenantId", "CreatedAt", "CreatedBy")
            VALUES ({contextId}, 'Membership', 'Our members', 'Added by hand.', true, false, {Guid.CreateVersion7()}, now(), 'fixture')
            """);

        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO "Permissions" ("Id", "Key", "Context", "Resource", "Action", "Description", "IsActive", "IsDeleted", "TenantId", "CreatedAt", "CreatedBy")
            VALUES ({permissionId}, 'library.view', 'Library', 'library', 'view', 'Added by hand.', true, false, {Guid.CreateVersion7()}, now(), 'fixture')
            """);

        await db.Database.MigrateAsync();

        var context = await db.PermissionContexts.IgnoreQueryFilters().SingleAsync(row => row.Key == "Membership");
        Assert.Equal(contextId, context.Id);
        Assert.Equal("Our members", context.Label);
        Permission added = await db.Permissions.IgnoreQueryFilters().SingleAsync(row => row.Id == permissionId);
        Assert.Null(added.ModuleKey);
        Assert.Equal("membership", (await db.Permissions.IgnoreQueryFilters().SingleAsync(row => row.Key == "members.view")).ModuleKey);
    }

    [Fact]
    public async Task Retired_payroll_permissions_are_removed_without_granting_the_new_ones()
    {
        await using var db = CreateIam();
        await db.GetService<IMigrator>().MigrateAsync(
            db.Database.GetMigrations().Single(name => name.EndsWith(BeforePayrollRetirement, StringComparison.Ordinal)));

        Assert.Equal(2, await db.Permissions.IgnoreQueryFilters().CountAsync(row => RetiredPayrollKeys.Contains(row.Key)));
        var tenantId = Guid.CreateVersion7();
        var roleId = Guid.CreateVersion7().ToString();
        var userId = Guid.CreateVersion7().ToString();
        await EarlierRoles.InsertAsync(db, new AppRole { Id = roleId, Name = "Payroll", NormalizedName = "PAYROLL", TenantId = tenantId });
        db.Users.Add(new AppUser { Id = userId, UserName = "demo.user", NormalizedUserName = "DEMO.USER", TenantId = tenantId });
        db.RoleClaims.AddRange(
            new IdentityRoleClaim<string> { RoleId = roleId, ClaimType = "permission", ClaimValue = "payroll.view" },
            new IdentityRoleClaim<string> { RoleId = roleId, ClaimType = "permission", ClaimValue = "employees.view" });

        db.UserClaims.AddRange(
            new IdentityUserClaim<string> { UserId = userId, ClaimType = "permission", ClaimValue = "Payroll.Manage" },
            new IdentityUserClaim<string> { UserId = userId, ClaimType = "permission", ClaimValue = "hr.payroll.view" });

        await db.SaveChangesAsync();

        await db.Database.MigrateAsync();

        Assert.Equal(["employees.view"], await db.RoleClaims.Where(claim => claim.RoleId == roleId).Select(claim => claim.ClaimValue).ToListAsync());
        Assert.Equal(["hr.payroll.view"], await db.UserClaims.Where(claim => claim.UserId == userId).Select(claim => claim.ClaimValue).ToListAsync());
        Assert.False(await db.Permissions.IgnoreQueryFilters().AnyAsync(row => RetiredPayrollKeys.Contains(row.Key)));
    }

    private static Dictionary<string, string[]> Dependencies(IEnumerable<ModuleDefinition> modules)
        => modules.ToDictionary(module => module.Key, module => module.DependencyKeys, StringComparer.Ordinal);

    private static HashSet<string> WithDependencies(string module, Dictionary<string, string[]> dependencies)
        => [module, .. dependencies[module].SelectMany(parent => WithDependencies(parent, dependencies))];

    private ControlPlanePostgreSqlDBContext CreateControlPlane()
        => new(new DbContextOptionsBuilder<ControlPlanePostgreSqlDBContext>().UseNpgsql(_connection).Options);

    private IamPostgreSqlDBContext CreateIam()
        => new(new DbContextOptionsBuilder<IamPostgreSqlDBContext>().UseNpgsql(_connection).Options);
}
