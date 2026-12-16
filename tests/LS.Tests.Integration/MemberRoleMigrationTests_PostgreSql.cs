using LS.Domain.Features.IAM.Users.Entities;
using LS.Persistence.Features.IAM.DataContext;
using LS.Tests.Integration.TestFixtures;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace LS.Tests.Integration;

/// <summary>Upgrading a database turns the "Customer (Member)" role into Member without giving anyone more access.</summary>
public sealed class MemberRoleMigrationTests_PostgreSql(PostgreSqlDbFixture fixture) : IClassFixture<PostgreSqlDbFixture>
{
    private const string BeforeMemberRole = "_AddPendingOptionalRolePermissions";
    private const string CustomerRole = "Customer (Member)";
    private readonly string _connection = new NpgsqlConnectionStringBuilder(fixture.GetConnectionString())
    {
        Database = $"member_role_{Guid.CreateVersion7():N}"
    }.ConnectionString;

    [Fact]
    public async Task The_customer_role_becomes_member_and_keeps_its_people_but_not_its_permissions()
    {
        await using var db = await CreateEarlierAsync();
        var workspace = Guid.CreateVersion7();
        var other = Guid.CreateVersion7();
        var customer = await AddRoleAsync(db, workspace, CustomerRole, "applications.view", "members.view");
        var teller = await AddRoleAsync(db, workspace, "Teller", "banking-transactions.post");
        var otherCustomer = await AddRoleAsync(db, other, CustomerRole);
        var member = await AddUserAsync(db, workspace, customer);
        var otherMember = await AddUserAsync(db, other, otherCustomer);

        await db.Database.MigrateAsync();
        db.ChangeTracker.Clear();

        Assert.Equal(["Member", "Teller"], await RoleNamesAsync(db, workspace));
        Assert.Equal(["Member"], await RoleNamesAsync(db, other));
        Assert.Equal("Member", await RoleOfAsync(db, member));
        Assert.Equal("Member", await RoleOfAsync(db, otherMember));
        Assert.Empty(await PermissionsAsync(db, customer));
        Assert.Equal(["banking-transactions.post"], await PermissionsAsync(db, teller));
        await AssertNamesAreNormalizedAsync(db);
    }

    [Fact]
    public async Task A_workspace_role_already_named_member_keeps_its_people_and_permissions_under_another_name()
    {
        await using var db = await CreateEarlierAsync();
        var workspace = Guid.CreateVersion7();
        var customer = await AddRoleAsync(db, workspace, CustomerRole);
        var own = await AddRoleAsync(db, workspace, "Member", "members.view");
        await AddRoleAsync(db, workspace, "Member (custom)");
        var portalMember = await AddUserAsync(db, workspace, customer);
        var staff = await AddUserAsync(db, workspace, own);

        await db.Database.MigrateAsync();
        db.ChangeTracker.Clear();

        // "Member (custom)" was taken, so the workspace's role gets its id in the name.
        Assert.Equal("Member", await RoleOfAsync(db, portalMember));
        Assert.Equal($"Member (custom {own})", await RoleOfAsync(db, staff));
        Assert.Empty(await PermissionsAsync(db, customer));
        Assert.Equal(["members.view"], await PermissionsAsync(db, own));
        await AssertNamesAreNormalizedAsync(db);
    }

    [Fact]
    public async Task A_workspace_without_a_customer_role_ends_with_one_member_role_without_permissions()
    {
        await using var db = await CreateEarlierAsync();
        var renamedByAdministrator = Guid.CreateVersion7();
        var usedForStaff = Guid.CreateVersion7();
        var deleted = Guid.CreateVersion7();
        var adopted = await AddRoleAsync(db, renamedByAdministrator, "Member");
        var staffRole = await AddRoleAsync(db, usedForStaff, "Member", "members.view");
        var deletedRole = await AddRoleAsync(db, deleted, "Member");
        await db.Database.ExecuteSqlAsync($"""UPDATE "Roles" SET "IsDeleted" = true WHERE "Id" = {deletedRole}""");
        var portalMember = await AddUserAsync(db, renamedByAdministrator, adopted);

        await db.Database.MigrateAsync();
        db.ChangeTracker.Clear();

        Assert.Equal(["Member"], await RoleNamesAsync(db, renamedByAdministrator));
        Assert.Equal("Member", await RoleOfAsync(db, portalMember));
        Assert.Equal(["Member", "Member (custom)"], await RoleNamesAsync(db, usedForStaff));
        Assert.Equal(["Member"], await RoleNamesAsync(db, deleted));
        Assert.Equal(["members.view"], await PermissionsAsync(db, staffRole));
        foreach (var workspace in new[] { renamedByAdministrator, usedForStaff, deleted })
        {
            var member = await db.Roles.IgnoreQueryFilters()
                .SingleAsync(role => role.TenantId == workspace && role.NormalizedName == "MEMBER");
            Assert.False(member.IsDeleted);
            Assert.Empty(await PermissionsAsync(db, member.Id));
        }

        await AssertNamesAreNormalizedAsync(db);
    }

    [Fact]
    public async Task Rolling_back_restores_the_role_name_the_earlier_version_looks_for()
    {
        await using var db = await CreateEarlierAsync();
        var workspace = Guid.CreateVersion7();
        var member = await AddUserAsync(db, workspace, await AddRoleAsync(db, workspace, CustomerRole));
        await db.Database.MigrateAsync();

        await MigrateToEarlierAsync(db);
        db.ChangeTracker.Clear();

        Assert.Equal(CustomerRole, await RoleOfAsync(db, member));
        await AssertNamesAreNormalizedAsync(db);
    }

    private static async Task<List<string?>> RoleNamesAsync(IamDBContext db, Guid workspace)
        => await db.Roles.IgnoreQueryFilters().Where(role => role.TenantId == workspace && !role.IsDeleted)
            .OrderBy(role => role.Name).Select(role => role.Name).ToListAsync();

    private static async Task<string?> RoleOfAsync(IamDBContext db, string userId)
        => await db.UserRoles.Where(membership => membership.UserId == userId)
            .Join(db.Roles.IgnoreQueryFilters(), membership => membership.RoleId, role => role.Id, (_, role) => role.Name)
            .SingleAsync();

    private static async Task<List<string?>> PermissionsAsync(IamDBContext db, string roleId)
        => await db.RoleClaims.Where(claim => claim.RoleId == roleId).Select(claim => claim.ClaimValue).ToListAsync();

    // The names must be what Identity itself would store, or UserManager cannot find the role.
    private static async Task AssertNamesAreNormalizedAsync(IamDBContext db)
    {
        var normalizer = new UpperInvariantLookupNormalizer();
        var roles = await db.Roles.IgnoreQueryFilters().Select(role => new { role.Name, role.NormalizedName }).ToListAsync();
        Assert.All(roles, role => Assert.Equal(normalizer.NormalizeName(role.Name), role.NormalizedName));
    }

    private static async Task<string> AddRoleAsync(IamDBContext db, Guid workspace, string name, params string[] permissions)
    {
        var role = new AppRole { Name = name, NormalizedName = new UpperInvariantLookupNormalizer().NormalizeName(name), TenantId = workspace };
        await EarlierRoles.InsertAsync(db, role);
        db.RoleClaims.AddRange(permissions.Select(permission =>
            new IdentityRoleClaim<string> { RoleId = role.Id, ClaimType = "permission", ClaimValue = permission }));
        await db.SaveChangesAsync();
        return role.Id;
    }

    private static async Task<string> AddUserAsync(IamDBContext db, Guid workspace, string roleId)
    {
        var id = Guid.CreateVersion7().ToString();
        db.Users.Add(new AppUser { Id = id, UserName = id, NormalizedUserName = id.ToUpperInvariant(), TenantId = workspace });
        await db.SaveChangesAsync();
        await db.Database.ExecuteSqlAsync($"""INSERT INTO "UserRoles" ("UserId", "RoleId") VALUES ({id}, {roleId})""");
        return id;
    }

    private async Task<IamPostgreSqlDBContext> CreateEarlierAsync()
    {
        var db = new IamPostgreSqlDBContext(new DbContextOptionsBuilder<IamPostgreSqlDBContext>().UseNpgsql(_connection).Options);
        await MigrateToEarlierAsync(db);
        return db;
    }

    private static Task MigrateToEarlierAsync(IamDBContext db)
        => db.GetService<IMigrator>().MigrateAsync(
            db.Database.GetMigrations().Single(name => name.EndsWith(BeforeMemberRole, StringComparison.Ordinal)));
}
