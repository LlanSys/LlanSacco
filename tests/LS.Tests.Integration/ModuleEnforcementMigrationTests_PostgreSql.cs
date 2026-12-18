using LS.Domain.Features.ControlPlane.Tenants.Entities;
using LS.Domain.Features.ControlPlane.Tenants.Enums;
using LS.Domain.Features.IAM.Users.Entities;
using LS.Persistence.Features.ControlPlane.DataContext;
using LS.Persistence.Features.IAM.DataContext;
using LS.SharedKernel.Features.IAM.Users;
using LS.Tests.Integration.TestFixtures;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace LS.Tests.Integration;

/// <summary>The upgrade to enforced modules: no workspace or administrator may be locked out by it.</summary>
public sealed class ModuleEnforcementMigrationTests_PostgreSql(PostgreSqlDbFixture fixture) : IClassFixture<PostgreSqlDbFixture>
{
    private readonly string _connection = new NpgsqlConnectionStringBuilder(fixture.GetConnectionString())
    {
        Database = $"module_enforcement_{Guid.CreateVersion7():N}"
    }.ConnectionString;

    [Fact]
    public async Task Every_workspace_gets_the_essential_modules_for_good_and_no_others()
    {
        await using var plane = new ControlPlanePostgreSqlDBContext(
            new DbContextOptionsBuilder<ControlPlanePostgreSqlDBContext>().UseNpgsql(_connection).Options);
        await MigrateToAsync(plane, "_FollowBankingMenuInModuleCatalogue");
        var fresh = await AddWorkspaceAsync(plane);
        var lapsed = await AddWorkspaceAsync(
            plane,
            new TenantModule { ModuleKey = "core", CreatedBy = "fixture", IsActive = false },
            new TenantModule { ModuleKey = "iam", CreatedBy = "fixture", ExpiresAt = DateTimeOffset.UtcNow.AddDays(30) },
            new TenantModule { ModuleKey = "hr", CreatedBy = "fixture", IsActive = false });

        await plane.Database.MigrateAsync();
        plane.ChangeTracker.Clear();

        foreach (var workspace in new[] { fresh, lapsed })
        {
            var usable = await plane.TenantModules
                .Where(module => module.TenantId == workspace && module.IsActive && module.ExpiresAt == null)
                .Select(module => module.ModuleKey).OrderBy(key => key).ToListAsync();
            Assert.Equal(["core", "iam"], usable);
        }
    }

    [Fact]
    public async Task Job_roles_made_since_the_first_link_are_linked_without_gaining_anything()
    {
        await using var iam = new IamPostgreSqlDBContext(new DbContextOptionsBuilder<IamPostgreSqlDBContext>().UseNpgsql(_connection).Options);
        await MigrateToAsync(iam, "_ScopeIamKeysToWorkspaces");
        var workspace = Guid.CreateVersion7();
        var officer = new AppRole { Name = "HR Officer", NormalizedName = "HR OFFICER", TenantId = workspace };
        var own = new AppRole { Name = "Librarian", NormalizedName = "LIBRARIAN", TenantId = workspace };
        iam.Roles.AddRange(officer, own);
        await iam.SaveChangesAsync();

        await iam.Database.MigrateAsync();
        iam.ChangeTracker.Clear();

        var linked = await iam.Roles.IgnoreQueryFilters().SingleAsync(role => role.Id == officer.Id);
        Assert.Equal(("hr-officer", "hr", 0), (linked.TemplateKey, linked.ModuleKey, linked.TemplateVersion));
        Assert.Null((await iam.Roles.IgnoreQueryFilters().SingleAsync(role => role.Id == own.Id)).TemplateKey);
        Assert.False(await iam.RoleClaims.AnyAsync(claim => claim.RoleId == officer.Id));
    }

    [Fact]
    public async Task Administrators_get_permissions_added_since_their_role_was_made()
    {
        await using var iam = await IamBeforeAsync();
        var workspace = Guid.CreateVersion7();
        var administrator = new AppRole
        {
            Name = RoleAccessRules.TenantAdministratorRole,
            NormalizedName = "TENANT ADMINISTRATOR",
            TenantId = workspace,
            TemplateKey = RoleAccessRules.TenantAdministratorTemplateKey
        };
        var teller = new AppRole { Name = "Teller", NormalizedName = "TELLER", TenantId = workspace, TemplateKey = "teller" };
        iam.Roles.AddRange(administrator, teller);
        iam.RoleClaims.Add(new IdentityRoleClaim<string> { RoleId = administrator.Id, ClaimType = "permission", ClaimValue = "members.view" });
        await iam.SaveChangesAsync();
        await AddPermissionAsync(iam, workspace, "library.view");
        await AddPermissionAsync(iam, Guid.CreateVersion7(), "archive.view");

        await iam.Database.MigrateAsync();

        var held = await iam.RoleClaims.Where(claim => claim.RoleId == administrator.Id).Select(claim => claim.ClaimValue!).ToListAsync();
        var builtIn = await iam.Permissions.IgnoreQueryFilters().Where(permission => permission.ModuleKey != null).Select(permission => permission.Key).ToListAsync();
        Assert.Equal(builtIn.Append("library.view").Order(StringComparer.Ordinal), held.Order(StringComparer.Ordinal));
        Assert.False(await iam.RoleClaims.AnyAsync(claim => claim.RoleId == teller.Id));
    }

    [Theory]
    [InlineData("Hr", "Sidebar")]
    [InlineData("AdminCenter", "AdminCenter")]
    public async Task Checkoff_moves_to_the_sidebar_unless_an_administrator_placed_it(string before, string after)
    {
        await using var iam = await IamBeforeAsync();
        await iam.Database.ExecuteSqlAsync($"""UPDATE "MenuItems" SET "Placement" = {before} WHERE "Key" = 'hr-checkoff'""");

        await iam.Database.MigrateAsync();

        var menu = await iam.MenuItems.IgnoreQueryFilters().AsNoTracking().SingleAsync(item => item.Key == "hr-checkoff");
        Assert.Equal(after, menu.Placement);
        Assert.Equal(after == "Sidebar", menu.ParentId is null);
    }

    private static async Task<Guid> AddWorkspaceAsync(ControlPlaneDBContext plane, params TenantModule[] modules)
    {
        var key = $"t{Guid.CreateVersion7():N}";
        var tenant = new Tenant
        {
            Identifier = key,
            DisplayName = "Demo SACCO",
            HostName = key + ".invalid",
            DeploymentStampId = Tenant.PlatformTenantId,
            Status = TenantStatus.Active,
            CreatedBy = "fixture"
        };
        plane.Tenants.Add(tenant);
        foreach (var module in modules)
        {
            module.TenantId = tenant.Id;
            plane.TenantModules.Add(module);
        }

        await plane.SaveChangesAsync();
        return tenant.Id;
    }

    private static async Task AddPermissionAsync(IamDBContext iam, Guid workspace, string key)
        => await iam.Database.ExecuteSqlAsync($"""
            INSERT INTO "Permissions" ("Id", "Key", "Context", "Resource", "Action", "Description", "IsActive", "IsDeleted", "TenantId", "CreatedAt", "CreatedBy")
            VALUES ({Guid.CreateVersion7()}, {key}, 'Library', 'library', 'view', 'Added by hand.', true, false, {workspace}, now(), 'fixture')
            """);

    private async Task<IamPostgreSqlDBContext> IamBeforeAsync()
    {
        var db = new IamPostgreSqlDBContext(new DbContextOptionsBuilder<IamPostgreSqlDBContext>().UseNpgsql(_connection).Options);
        await MigrateToAsync(db, "_ShowBankingToItsUsers");
        return db;
    }

    private static Task MigrateToAsync(DbContext db, string suffix)
        => db.GetService<IMigrator>().MigrateAsync(db.Database.GetMigrations().Single(name => name.EndsWith(suffix, StringComparison.Ordinal)));
}
