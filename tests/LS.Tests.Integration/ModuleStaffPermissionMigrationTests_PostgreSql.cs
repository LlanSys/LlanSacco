using LS.Domain.Features.ControlPlane.Tenants.Entities;
using LS.Domain.Features.IAM.Users.Entities;
using LS.Persistence.Features.IAM.DataContext;
using LS.SharedKernel.Features.ControlPlane;
using LS.SharedKernel.Features.ControlPlane.Staff;
using LS.Tests.Integration.TestFixtures;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace LS.Tests.Integration;

/// <summary>
/// The upgrade gives existing platform staff the module permissions of their profile. Staff can only pass on what they hold,
/// so without it nobody could ever manage modules.
/// </summary>
public sealed class ModuleStaffPermissionMigrationTests_PostgreSql(PostgreSqlDbFixture fixture) : IClassFixture<PostgreSqlDbFixture>
{
    private static readonly string[] Added = [PlatformPermissions.ManageModules, PlatformPermissions.ViewModules];

    private readonly string _connection = new NpgsqlConnectionStringBuilder(fixture.GetConnectionString())
    {
        Database = $"module_staff_{Guid.CreateVersion7():N}"
    }.ConnectionString;

    [Fact]
    public async Task Existing_staff_end_up_with_exactly_their_profile()
    {
        await using var iam = new IamPostgreSqlDBContext(new DbContextOptionsBuilder<IamPostgreSqlDBContext>().UseNpgsql(_connection).Options);
        var migrations = iam.Database.GetMigrations().ToList();
        var before = migrations[migrations.FindIndex(name => name.EndsWith("_AddModuleManagementPermissions", StringComparison.Ordinal)) - 1];
        await iam.GetService<IMigrator>().MigrateAsync(before);

        var staff = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var profile in PlatformStaffProfiles.All)
        {
            staff[profile.Key] = await AddUserAsync(iam, Tenant.PlatformTenantId, profile.Permissions.Except(Added, StringComparer.Ordinal));
        }

        var outsider = await AddUserAsync(iam, Guid.CreateVersion7(), [PlatformPermissions.ManagePlatformStaff]);

        await iam.Database.MigrateAsync();

        foreach (var profile in PlatformStaffProfiles.All)
        {
            Assert.Equal(profile.Permissions.Order(StringComparer.Ordinal), await PermissionsAsync(iam, staff[profile.Key]));
        }

        Assert.Equal([PlatformPermissions.ManagePlatformStaff], await PermissionsAsync(iam, outsider));

        await iam.GetService<IMigrator>().MigrateAsync(before);
        Assert.Empty((await PermissionsAsync(iam, staff["administrator"])).Intersect(Added, StringComparer.Ordinal));
    }

    private static async Task<string> AddUserAsync(IamDBContext iam, Guid workspace, IEnumerable<string> permissions)
    {
        var id = Guid.CreateVersion7().ToString();
        iam.Users.Add(new AppUser { Id = id, UserName = id, NormalizedUserName = new UpperInvariantLookupNormalizer().NormalizeName(id), TenantId = workspace });
        iam.UserClaims.AddRange(permissions.Select(key => new IdentityUserClaim<string> { UserId = id, ClaimType = "permission", ClaimValue = key }));
        await iam.SaveChangesAsync();
        return id;
    }

    private static async Task<string[]> PermissionsAsync(IamDBContext iam, string userId)
        => [.. (await iam.UserClaims.AsNoTracking().Where(claim => claim.UserId == userId).Select(claim => claim.ClaimValue!).ToListAsync()).Order(StringComparer.Ordinal)];
}
