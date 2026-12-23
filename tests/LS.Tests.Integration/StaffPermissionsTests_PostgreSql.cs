using LS.Domain.Features.IAM.Users.Entities;
using LS.Domain.Shared.Contracts.Common;
using LS.Infrastructure.Features.IAM.Users.Contracts.Implementations;
using LS.Persistence.Features.IAM.DataContext;
using LS.Tests.Integration.TestFixtures;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace LS.Tests.Integration;

/// <summary>Other contexts learn what staff may do from their live roles and direct grants, in their own workspace only.</summary>
public sealed class StaffPermissionsTests_PostgreSql(PostgreSqlDbFixture fixture) : IClassFixture<PostgreSqlDbFixture>, IAsyncLifetime
{
    private const string Key = "transactions.approve.senior";

    private readonly Guid _tenantId = Guid.CreateVersion7();
    private readonly string _databaseName = "staff_permissions_" + Guid.CreateVersion7().ToString("N");
    private readonly Dictionary<string, string> _ids = new(StringComparer.Ordinal);

    public async Task InitializeAsync()
    {
        await using var db = Context(_tenantId);
        await db.Database.EnsureCreatedAsync();

        var role = Role("Approver");
        var deletedRole = Role("Former");
        deletedRole.IsDeleted = true;
        db.Roles.AddRange(role, deletedRole);
        db.RoleClaims.AddRange(Grant(role), Grant(deletedRole));

        Add("by-role", role: role);
        Add("direct", direct: true);
        Add("deleted-role", role: deletedRole);
        Add("neither");
        Add("inactive", role: role, change: user => user.IsActive = false);
        Add("unconfirmed", role: role, change: user => user.EmailConfirmed = false);
        Add("deleted", role: role, change: user => user.MarkAsDeleted("test-actor"));
        Add("member", role: role, change: user => user.MemberId = Guid.CreateVersion7());
        await db.SaveChangesAsync();

        void Add(string name, AppRole? role = null, bool direct = false, Action<AppUser>? change = null)
        {
            var user = AppUser.Create(_tenantId, null, name, name, "Demo", $"{name}@example.test", "+254700000000", "test-actor");
            user.IsActive = true;
            user.EmailConfirmed = true;
            change?.Invoke(user);
            _ids[name] = user.Id;
            db.Users.Add(user);

            if (role is not null)
            {
                db.UserRoles.Add(new IdentityUserRole<string> { UserId = user.Id, RoleId = role.Id });
            }

            if (direct)
            {
                db.UserClaims.Add(new IdentityUserClaim<string> { UserId = user.Id, ClaimType = "permission", ClaimValue = Key });
            }
        }
    }

    [Theory]
    [InlineData("by-role", true)]
    [InlineData("direct", true)]
    [InlineData("deleted-role", false)]
    [InlineData("neither", false)]
    [InlineData("inactive", false)]
    [InlineData("unconfirmed", false)]
    [InlineData("deleted", false)]
    [InlineData("member", false)]
    public async Task Only_usable_staff_accounts_hold_what_their_roles_and_grants_give(string account, bool holds)
    {
        await using var db = Context(_tenantId);
        var permissions = new StaffPermissions(db, new FixedTenant(_tenantId));

        Assert.Equal(holds, await permissions.HasPermissionAsync(_ids[account], Key, CancellationToken.None));
        Assert.False(await permissions.HasPermissionAsync(_ids[account], "transactions.create", CancellationToken.None));
    }

    [Fact]
    public async Task Holders_are_listed_for_the_current_workspace_only()
    {
        await using var db = Context(_tenantId);
        var holders = await new StaffPermissions(db, new FixedTenant(_tenantId)).GetHoldersAsync([Key, "transactions.approve"], CancellationToken.None);
        Assert.Equal(new[] { _ids["by-role"], _ids["direct"] }.Order(StringComparer.Ordinal), holders.Keys.Order(StringComparer.Ordinal));
        Assert.All(holders.Values, held => Assert.Equal([Key], held));

        var other = Guid.CreateVersion7();
        await using var elsewhere = Context(other);
        var outside = new StaffPermissions(elsewhere, new FixedTenant(other));
        Assert.Empty(await outside.GetHoldersAsync([Key], CancellationToken.None));
        Assert.False(await outside.HasPermissionAsync(_ids["direct"], Key, CancellationToken.None));
    }

    public async Task DisposeAsync()
    {
        await using var db = Context(_tenantId);
        await db.Database.EnsureDeletedAsync();
    }

    private AppRole Role(string name) =>
        new() { Id = Guid.CreateVersion7().ToString(), Name = name, NormalizedName = name.ToUpperInvariant(), TenantId = _tenantId };

    private static IdentityRoleClaim<string> Grant(AppRole role) =>
        new() { RoleId = role.Id, ClaimType = "permission", ClaimValue = Key };

    private IamDBContext Context(Guid tenantId)
    {
        var connection = new NpgsqlConnectionStringBuilder(fixture.GetConnectionString()) { Database = _databaseName };
        return new IamDBContext(
            new DbContextOptionsBuilder<IamDBContext>().UseNpgsql(connection.ConnectionString).Options, new FixedTenant(tenantId), new FixedActor());
    }

    private sealed class FixedTenant(Guid tenantId) : ICurrentTenantProvider
    {
        public Guid TenantId => tenantId;
    }

    private sealed class FixedActor : ICurrentActorProvider
    {
        public string ActorId => "test-actor";
    }
}
