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
    // Later migrations add roles of their own, so these tests stop here.
    private const string UnderTest = "_ReplaceCustomerRoleWithMember";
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

        await MigrateToAsync(db, UnderTest);
        db.ChangeTracker.Clear();

        Assert.Equal(["Member", "Teller"], await RoleNamesAsync(db, workspace));
        Assert.Equal(["Member"], await RoleNamesAsync(db, other));
        Assert.Equal("Member", await RoleOfAsync(db, member));
        Assert.Equal("Member", await RoleOfAsync(db, otherMember));
        Assert.Empty(await PermissionsAsync(db, customer));
        Assert.Equal(["banking-transactions.post"], await PermissionsAsync(db, teller));
        await AssertNamesAreNormalizedAsync(db);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task The_upgrade_stops_for_a_staff_role_already_named_member_and_continues_once_it_is_renamed(bool hasCustomerRole)
    {
        await using var db = await CreateEarlierAsync();
        var workspace = Guid.CreateVersion7();
        if (hasCustomerRole)
        {
            await AddRoleAsync(db, workspace, CustomerRole);
        }

        var own = await AddRoleAsync(db, workspace, "Member", "members.view");
        var staff = await AddUserAsync(db, workspace, own);

        var refused = await Assert.ThrowsAsync<PostgresException>(() => MigrateToAsync(db, UnderTest));

        // It names the workspace, and nothing has changed.
        Assert.Contains(workspace.ToString(), refused.MessageText, StringComparison.Ordinal);
        Assert.Equal(hasCustomerRole ? [CustomerRole, "Member"] : ["Member"], await RoleNamesAsync(db, workspace));
        Assert.Equal(["members.view"], await PermissionsAsync(db, own));

        await db.Database.ExecuteSqlAsync($"""UPDATE "Roles" SET "Name" = 'Front Desk', "NormalizedName" = 'FRONT DESK' WHERE "Id" = {own}""");
        await MigrateToAsync(db, UnderTest);
        db.ChangeTracker.Clear();

        Assert.Equal(["Front Desk", "Member"], await RoleNamesAsync(db, workspace));
        Assert.Equal("Front Desk", await RoleOfAsync(db, staff));
        Assert.Equal(["members.view"], await PermissionsAsync(db, own));
    }

    [Fact]
    public async Task A_workspace_without_a_customer_role_ends_with_one_member_role_without_permissions()
    {
        await using var db = await CreateEarlierAsync();
        var renamedByAdministrator = Guid.CreateVersion7();
        var deleted = Guid.CreateVersion7();
        var adopted = await AddRoleAsync(db, renamedByAdministrator, "Member");
        var deletedRole = await AddRoleAsync(db, deleted, "Member", "members.view");
        await db.Database.ExecuteSqlAsync($"""UPDATE "Roles" SET "IsDeleted" = true WHERE "Id" = {deletedRole}""");
        var formerHolder = await AddUserAsync(db, deleted, deletedRole);
        var portalMember = await AddUserAsync(db, renamedByAdministrator, adopted);

        // A deleted Member role beside a Customer role: the Customer role takes the name.
        var both = Guid.CreateVersion7();
        var earlierMember = await AddRoleAsync(db, both, "Member", "members.view");
        await db.Database.ExecuteSqlAsync($"""UPDATE "Roles" SET "IsDeleted" = true WHERE "Id" = {earlierMember}""");
        var customerHolder = await AddUserAsync(db, both, await AddRoleAsync(db, both, CustomerRole));

        await MigrateToAsync(db, UnderTest);
        db.ChangeTracker.Clear();

        Assert.Equal(["Member"], await RoleNamesAsync(db, renamedByAdministrator));
        Assert.Equal("Member", await RoleOfAsync(db, portalMember));
        Assert.Equal(["Member"], await RoleNamesAsync(db, deleted));
        Assert.Equal(["Member"], await RoleNamesAsync(db, both));
        Assert.Equal("Member", await RoleOfAsync(db, customerHolder));
        Assert.False(await db.UserRoles.AnyAsync(membership => membership.UserId == formerHolder));
        foreach (var workspace in new[] { renamedByAdministrator, deleted, both })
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
        await MigrateToAsync(db, UnderTest);

        await MigrateToAsync(db, BeforeMemberRole);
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
        await MigrateToAsync(db, BeforeMemberRole);
        return db;
    }

    private static Task MigrateToAsync(IamDBContext db, string migration)
        => db.GetService<IMigrator>().MigrateAsync(
            db.Database.GetMigrations().Single(name => name.EndsWith(migration, StringComparison.Ordinal)));
}
