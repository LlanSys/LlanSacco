using System.Reflection;
using LS.Api.Common.Authorization;
using LS.Domain.Features.ControlPlane.Tenants.Entities;
using LS.Domain.Features.ControlPlane.Tenants.Enums;
using LS.Domain.Features.IAM.Users.Entities;
using LS.Persistence.Features.ControlPlane.DataContext;
using LS.Persistence.Features.IAM.DataContext;
using LS.SharedKernel.Features.ControlPlane;
using LS.SharedKernel.Features.ControlPlane.Modules;
using LS.Tests.Integration.TestFixtures;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace LS.Tests.Integration;

/// <summary>
/// The upgrade that prepares module enforcement: existing workspaces get every module, and their System Administrators
/// become Tenant Administrators who hold every permission themselves. Nobody may lose or gain access.
/// </summary>
public sealed class AdministratorMoveMigrationTests_PostgreSql(PostgreSqlDbFixture fixture) : IClassFixture<PostgreSqlDbFixture>
{
    private const string BeforeModules = "_ApplicationRowVersions";
    private const string SystemAdministrator = "System Administrator";
    private const string TenantAdministrator = "Tenant Administrator";
    private static readonly Guid Host = Tenant.PlatformTenantId;

    // Every workspace permission the API asks for.
    private static readonly string[] RequiredPermissions =
    [
        .. typeof(RequirePermissionAttribute).Assembly.GetTypes()
            .SelectMany(type => type.GetMethods().Cast<MemberInfo>().Append(type))
            .SelectMany(member => member.GetCustomAttributes<RequirePermissionAttribute>())
            .SelectMany(attribute => attribute.Permissions)
            .Where(permission => !PlatformPermissions.IsDefined(permission))
            .Distinct(StringComparer.Ordinal)
    ];

    private readonly string _connection = new NpgsqlConnectionStringBuilder(fixture.GetConnectionString())
    {
        Database = $"administrator_move_{Guid.CreateVersion7():N}"
    }.ConnectionString;

    [Fact]
    public async Task Moved_administrators_pass_every_permission_check_under_enforcement_and_staff_keep_exactly_what_they_had()
    {
        await using var plane = await ControlPlaneBeforeAsync();
        await using var iam = await IamBeforeAsync();
        var umoja = await AddWorkspaceAsync(plane, "banking", "hr");
        var removed = await AddWorkspaceAsync(plane);

        // The first workspace, as the local demo has it: an administrator who also works as Treasurer, one whose account is
        // switched off, and staff.
        var hostAdmins = await AddRoleAsync(iam, Host, SystemAdministrator);
        var treasurer = await AddRoleAsync(iam, Host, "Treasurer", "transactions.view", "dividends.view");
        var teller = await AddRoleAsync(iam, Host, "Teller", "members.view", "banking-transactions.post");
        var grace = await AddUserAsync(iam, Host, hostAdmins, treasurer);
        var switchedOff = await AddUserAsync(iam, Host, hostAdmins);
        var tellerUser = await AddUserAsync(iam, Host, teller);
        iam.UserClaims.Add(new IdentityUserClaim<string> { UserId = grace, ClaimType = "permission", ClaimValue = PlatformPermissions.ViewTenants });

        // A second workspace, which has made a permission of its own and once had a role of that name.
        var umojaAdmins = await AddRoleAsync(iam, umoja, SystemAdministrator);
        var deletedRole = await AddRoleAsync(iam, umoja, TenantAdministrator, "members.view");
        var baraka = await AddUserAsync(iam, umoja, umojaAdmins);
        var formerHolder = await AddUserAsync(iam, umoja, deletedRole);
        await iam.Database.ExecuteSqlAsync($"""UPDATE "Roles" SET "IsDeleted" = true WHERE "Id" = {deletedRole}""");
        await AddPermissionAsync(iam, umoja, "library.view");
        await AddRoleAsync(iam, removed, "Employee (General)");
        await iam.SaveChangesAsync();

        await plane.Database.MigrateAsync();
        await iam.Database.MigrateAsync();
        iam.ChangeTracker.Clear();

        Assert.True(RequiredPermissions.Length > 60, "The API's permissions were not found.");

        foreach (var (administrator, workspace) in new[] { (grace, Host), (switchedOff, Host), (baraka, umoja) })
        {
            var access = await ModulePolicies.ReadAsync(_connection, workspace);
            var held = await PermissionsOfAsync(iam, administrator);
            Assert.Equal(DeployedModuleManifest.Modules.Order(StringComparer.Ordinal), access.Modules.Order(StringComparer.Ordinal));
            Assert.Empty(RequiredPermissions.Where(permission => !access.PermissionAvailable(permission) || !held.Contains(permission)));
            Assert.Equal(held.Count, held.Distinct(StringComparer.Ordinal).Count() + (administrator == grace ? 2 : 0));
        }

        Assert.Equal([TenantAdministrator, "Treasurer"], await RolesOfAsync(iam, grace));
        Assert.Equal([TenantAdministrator], await RolesOfAsync(iam, switchedOff));
        Assert.Equal([TenantAdministrator], await RolesOfAsync(iam, baraka));
        Assert.Contains("library.view", await PermissionsOfAsync(iam, baraka));
        Assert.DoesNotContain("library.view", await PermissionsOfAsync(iam, grace));

        // Platform access stays a direct grant and never reaches the role.
        Assert.True(await iam.UserClaims.AnyAsync(claim => claim.UserId == grace && claim.ClaimValue == PlatformPermissions.ViewTenants));
        Assert.False(await iam.RoleClaims.AnyAsync(claim => claim.ClaimValue!.StartsWith("control_plane.")));

        // Nobody else gained anything.
        Assert.Equal(["banking-transactions.post", "members.view"], await PermissionsOfAsync(iam, tellerUser));
        Assert.Empty(await RolesOfAsync(iam, formerHolder));
        Assert.Equal(1, await iam.Roles.IgnoreQueryFilters().CountAsync(role => role.TenantId == umoja && role.Name!.StartsWith(TenantAdministrator)));
        await AssertNamesAreNormalizedAsync(iam);
    }

    /// <summary>From the last release before modules to the newest, through the app's own policy.</summary>
    [Fact]
    public async Task Everyone_can_use_after_the_whole_upgrade_exactly_what_they_could_before()
    {
        string[] retired = ["payroll.view", "payroll.manage"]; // Nothing asked for them any more.
        await using var plane = new ControlPlanePostgreSqlDBContext(new DbContextOptionsBuilder<ControlPlanePostgreSqlDBContext>().UseNpgsql(_connection).Options);
        await MigrateToAsync(plane, "_NumberTenantCustomerReferences");
        await using var iam = new IamPostgreSqlDBContext(new DbContextOptionsBuilder<IamPostgreSqlDBContext>().UseNpgsql(_connection).Options);
        await MigrateToAsync(iam, "_SeedBranchPermissions");

        // One role and person for each area of work, someone with two roles and a permission of their own, and an administrator.
        var areas = (await iam.Database.SqlQuery<string>($"""SELECT "Context" || '|' || "Key" AS "Value" FROM "Permissions" WHERE "Key" NOT LIKE 'control_plane.%'""").ToListAsync())
            .Select(row => row.Split('|'))
            .GroupBy(row => row[0], row => row[1], StringComparer.Ordinal)
            .ToArray();

        Assert.True(areas.Length > 5);
        var before = new Dictionary<string, string[]>(StringComparer.Ordinal);
        var roles = new List<string>();

        foreach (var area in areas)
        {
            roles.Add(await AddOldRoleAsync(iam, $"{area.Key} Clerk", [.. area]));
            before[await AddOldUserAsync(iam, roles[^1])] = [.. area];
        }

        var several = await AddOldUserAsync(iam, roles[0], roles[1]);
        await iam.Database.ExecuteSqlAsync($"""INSERT INTO "UserClaims" ("UserId", "ClaimType", "ClaimValue") VALUES ({several}, 'permission', {areas[2].First()})""");
        before[several] = [.. areas[0], .. areas[1], areas[2].First()];
        var administrator = await AddOldUserAsync(iam, await AddOldRoleAsync(iam, SystemAdministrator));

        await plane.Database.MigrateAsync();
        await iam.Database.MigrateAsync();

        var access = await ModulePolicies.ReadAsync(_connection, Host);

        foreach (var (user, could) in before)
        {
            var can = await UsableAsync(user);
            Assert.Equal(could.Except(retired, StringComparer.Ordinal).Order(StringComparer.Ordinal), can);
        }

        Assert.Empty(RequiredPermissions.Except(await UsableAsync(administrator), StringComparer.Ordinal));

        async Task<string[]> UsableAsync(string user)
        {
            var own = await iam.UserClaims.Where(claim => claim.UserId == user && claim.ClaimType == "permission").Select(claim => claim.ClaimValue!).ToListAsync();
            return [.. (await PermissionsOfAsync(iam, user)).Concat(own).Where(access.PermissionAvailable).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
        }
    }

    [Fact]
    public async Task The_upgrade_stops_for_a_workspaces_own_tenant_administrator_role_and_continues_once_it_is_renamed()
    {
        await using var iam = await IamBeforeAsync();
        var administrator = await AddUserAsync(iam, Host, await AddRoleAsync(iam, Host, SystemAdministrator));
        var own = await AddRoleAsync(iam, Host, TenantAdministrator, "members.view");
        var holder = await AddUserAsync(iam, Host, own);

        var refused = await Assert.ThrowsAsync<PostgresException>(() => iam.Database.MigrateAsync());

        // It names the workspace, and nothing has changed.
        Assert.Contains(Host.ToString(), refused.MessageText, StringComparison.Ordinal);
        Assert.Equal([SystemAdministrator], await RolesOfAsync(iam, administrator));
        Assert.Equal(["members.view"], await PermissionsOfAsync(iam, holder));

        await iam.Database.ExecuteSqlAsync($"""UPDATE "Roles" SET "Name" = 'Front Desk', "NormalizedName" = 'FRONT DESK' WHERE "Id" = {own}""");
        await iam.Database.MigrateAsync();

        Assert.Equal([TenantAdministrator], await RolesOfAsync(iam, administrator));
        Assert.Equal(["Front Desk"], await RolesOfAsync(iam, holder));
        Assert.Equal(["members.view"], await PermissionsOfAsync(iam, holder));
    }

    [Fact]
    public async Task Every_existing_workspace_gets_every_module_and_keeps_an_end_date_still_to_come()
    {
        await using var plane = await ControlPlaneBeforeAsync();
        var workspace = await AddWorkspaceAsync(plane, "core", "hr", "loans", "banking");
        var inAYear = DateTimeOffset.UtcNow.AddYears(1);
        await plane.Database.ExecuteSqlAsync($"""UPDATE "TenantModules" SET "IsActive" = false WHERE "TenantId" = {workspace} AND "ModuleKey" = 'hr'""");
        await plane.Database.ExecuteSqlAsync($"""UPDATE "TenantModules" SET "ExpiresAt" = {DateTimeOffset.UtcNow.AddDays(-1)} WHERE "TenantId" = {workspace} AND "ModuleKey" = 'loans'""");
        await plane.Database.ExecuteSqlAsync($"""UPDATE "TenantModules" SET "ExpiresAt" = {inAYear} WHERE "TenantId" = {workspace} AND "ModuleKey" = 'banking'""");

        await plane.Database.MigrateAsync();
        plane.ChangeTracker.Clear();

        foreach (var tenant in new[] { Host, workspace })
        {
            var modules = await plane.TenantModules.Where(module => module.TenantId == tenant).ToListAsync();
            Assert.Equal(DeployedModuleManifest.Modules.Order(StringComparer.Ordinal), modules.Select(module => module.ModuleKey).Order(StringComparer.Ordinal));
            Assert.All(modules, module => Assert.True(module.IsActive));
            Assert.Equal(tenant == workspace ? ["banking"] : [], modules.Where(module => module.ExpiresAt is not null).Select(module => module.ModuleKey));
        }

        // Later changes to a migrated row go through the concurrency check.
        var hr = await plane.TenantModules.SingleAsync(module => module.TenantId == workspace && module.ModuleKey == "hr");
        Assert.NotEmpty(hr.RowVersion);
        hr.IsActive = false;
        Assert.Equal(1, await plane.SaveChangesAsync());
    }

    [Fact]
    public async Task Existing_roles_are_linked_to_their_template_without_changing_their_permissions()
    {
        await using var iam = await IamBeforeAsync();
        var teller = await AddRoleAsync(iam, Host, "Teller", "members.view");
        var own = await AddRoleAsync(iam, Host, "Night Guard", "branches.view");

        await iam.Database.MigrateAsync();
        iam.ChangeTracker.Clear();

        var linked = await iam.Roles.IgnoreQueryFilters().SingleAsync(role => role.Id == teller);
        Assert.Equal(("teller", "banking", 0), (linked.TemplateKey, linked.ModuleKey, linked.TemplateVersion));
        Assert.Equal(["members.view"], await iam.RoleClaims.Where(claim => claim.RoleId == teller).Select(claim => claim.ClaimValue).ToListAsync());
        Assert.Null((await iam.Roles.IgnoreQueryFilters().SingleAsync(role => role.Id == own)).TemplateKey);
    }

    [Fact]
    public async Task The_links_match_the_seeded_templates()
    {
        await using var plane = await ControlPlaneBeforeAsync();
        await using var iam = await IamBeforeAsync();
        var templates = await plane.ModuleCatalogue.AsNoTracking()
            .Where(entry => entry.Kind == LS.Domain.Features.ControlPlane.Modules.Entities.ModuleCatalogueKind.RoleTemplate && entry.Key != "iam-administrator")
            .Select(entry => new { entry.Title, entry.Key, entry.ModuleKey }) // This database is at an older migration, without newer columns.
            .ToListAsync();

        foreach (var template in templates)
        {
            await AddRoleAsync(iam, Host, template.Title);
        }

        await iam.Database.MigrateAsync();

        var linked = await iam.Roles.IgnoreQueryFilters().AsNoTracking().Where(role => role.Name != TenantAdministrator).ToListAsync();
        Assert.Equal(
            templates.Select(template => $"{template.Title}|{template.Key}|{template.ModuleKey}").Order(StringComparer.Ordinal),
            linked.Where(role => role.TemplateKey is not null).Select(role => $"{role.Name}|{role.TemplateKey}|{role.ModuleKey}").Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Menus_follow_their_module_unless_an_administrator_changed_it()
    {
        await using var iam = await IamBeforeAsync();
        await iam.Database.ExecuteSqlAsync($"""UPDATE "MenuItems" SET "RequiredModule" = 'showcase' WHERE "Key" = 'loans-products'""");

        await iam.Database.MigrateAsync();

        var menus = await iam.MenuItems.IgnoreQueryFilters().AsNoTracking().ToListAsync();
        Assert.Equal("showcase", menus.Single(menu => menu.Key == "loans-products").RequiredModule);
        Assert.All(
            menus.Where(menu => menu.Key != "loans-products" && !menu.Url.StartsWith("/control-panel", StringComparison.Ordinal)),
            menu => Assert.Equal(DeployedModuleManifest.Pages[menu.Url], menu.RequiredModule));
    }

    [Fact]
    public async Task Rolling_back_gives_administrators_their_earlier_role()
    {
        await using var iam = await IamBeforeAsync();
        var administrator = await AddUserAsync(iam, Host, await AddRoleAsync(iam, Host, SystemAdministrator));
        await iam.Database.MigrateAsync();

        await MigrateToAsync(iam, BeforeModules);

        Assert.Equal([SystemAdministrator], await RolesOfAsync(iam, administrator));
        Assert.Empty(await PermissionsOfAsync(iam, administrator));
    }

    private static async Task<List<string>> RolesOfAsync(IamDBContext iam, string userId)
        => await iam.UserRoles.Where(membership => membership.UserId == userId)
            .Join(iam.Roles.IgnoreQueryFilters(), membership => membership.RoleId, role => role.Id, (_, role) => role.Name!)
            .OrderBy(name => name)
            .ToListAsync();

    private static async Task<List<string>> PermissionsOfAsync(IamDBContext iam, string userId)
        => await iam.UserRoles.Where(membership => membership.UserId == userId)
            .Join(iam.RoleClaims, membership => membership.RoleId, claim => claim.RoleId, (_, claim) => claim.ClaimValue!)
            .OrderBy(key => key)
            .ToListAsync();

    private static async Task AssertNamesAreNormalizedAsync(IamDBContext iam)
    {
        var normalizer = new UpperInvariantLookupNormalizer();
        var roles = await iam.Roles.IgnoreQueryFilters().Select(role => new { role.Name, role.NormalizedName }).ToListAsync();
        Assert.All(roles, role => Assert.Equal(normalizer.NormalizeName(role.Name), role.NormalizedName));
    }

    private static async Task<string> AddRoleAsync(IamDBContext iam, Guid workspace, string name, params string[] permissions)
    {
        var role = new AppRole { Name = name, NormalizedName = new UpperInvariantLookupNormalizer().NormalizeName(name), TenantId = workspace };
        iam.Roles.Add(role);
        iam.RoleClaims.AddRange(permissions.Select(permission =>
            new IdentityRoleClaim<string> { RoleId = role.Id, ClaimType = "permission", ClaimValue = permission }));

        await iam.SaveChangesAsync();
        return role.Id;
    }

    private static async Task<string> AddUserAsync(IamDBContext iam, Guid workspace, params string[] roleIds)
    {
        var id = Guid.CreateVersion7().ToString();
        iam.Users.Add(new AppUser { Id = id, UserName = id, NormalizedUserName = id.ToUpperInvariant(), TenantId = workspace });
        iam.UserRoles.AddRange(roleIds.Select(roleId => new IdentityUserRole<string> { UserId = id, RoleId = roleId }));
        await iam.SaveChangesAsync();
        return id;
    }

    // This database is older than the columns the model knows, so these write the rows themselves.
    private static async Task<string> AddOldRoleAsync(IamDBContext iam, string name, params string[] permissions)
    {
        var id = Guid.CreateVersion7().ToString();
        await iam.Database.ExecuteSqlAsync($"""
            INSERT INTO "Roles" ("Id", "Name", "NormalizedName", "TenantId", "IsDeleted", "ConcurrencyStamp")
            VALUES ({id}, {name}, {new UpperInvariantLookupNormalizer().NormalizeName(name)}, {Host}, false, {id})
            """);

        foreach (var permission in permissions)
        {
            await iam.Database.ExecuteSqlAsync($"""INSERT INTO "RoleClaims" ("RoleId", "ClaimType", "ClaimValue") VALUES ({id}, 'permission', {permission})""");
        }

        return id;
    }

    private static async Task<string> AddOldUserAsync(IamDBContext iam, params string[] roleIds)
    {
        var id = await AddUserAsync(iam, Host);

        foreach (var role in roleIds)
        {
            await iam.Database.ExecuteSqlAsync($"""INSERT INTO "UserRoles" ("UserId", "RoleId") VALUES ({id}, {role})""");
        }

        return id;
    }

    private static async Task AddPermissionAsync(IamDBContext iam, Guid workspace, string key)
        => await iam.Database.ExecuteSqlAsync($"""
            INSERT INTO "Permissions" ("Id", "Key", "Context", "Resource", "Action", "Description", "IsActive", "IsDeleted", "TenantId", "CreatedAt", "CreatedBy")
            VALUES ({Guid.CreateVersion7()}, {key}, 'Library', 'library', 'view', 'Added by hand.', true, false, {workspace}, now(), 'fixture')
            """);

    private static async Task<Guid> AddWorkspaceAsync(ControlPlaneDBContext plane, params string[] modules)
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
        plane.TenantModules.AddRange(modules.Select(module => new TenantModule { TenantId = tenant.Id, ModuleKey = module, CreatedBy = "fixture" }));
        await plane.SaveChangesAsync();
        return tenant.Id;
    }

    private async Task<ControlPlanePostgreSqlDBContext> ControlPlaneBeforeAsync()
    {
        var db = new ControlPlanePostgreSqlDBContext(new DbContextOptionsBuilder<ControlPlanePostgreSqlDBContext>().UseNpgsql(_connection).Options);
        await MigrateToAsync(db, BeforeModules);
        return db;
    }

    private async Task<IamPostgreSqlDBContext> IamBeforeAsync()
    {
        var db = new IamPostgreSqlDBContext(new DbContextOptionsBuilder<IamPostgreSqlDBContext>().UseNpgsql(_connection).Options);
        await MigrateToAsync(db, BeforeModules);
        return db;
    }

    private static Task MigrateToAsync(DbContext db, string suffix)
        => db.GetService<IMigrator>().MigrateAsync(db.Database.GetMigrations().Single(name => name.EndsWith(suffix, StringComparison.Ordinal)));
}
