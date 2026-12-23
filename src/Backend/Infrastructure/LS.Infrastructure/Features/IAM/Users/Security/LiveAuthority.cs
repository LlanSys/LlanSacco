using LS.Domain.Features.IAM.Users.Entities;
using LS.Persistence.Features.IAM.DataContext;
using LS.SharedKernel.Features.ControlPlane;
using Microsoft.EntityFrameworkCore;

namespace LS.Infrastructure.Features.IAM.Users.Security;

/// <summary>What accounts may do now, read from the database. Requests and permission checks inside features share it.</summary>
public static class LiveAuthority
{
    public const string PermissionClaim = "permission";

    /// <summary>The accounts of a workspace whose session is still good: active, confirmed and not deleted.</summary>
    public static IQueryable<AppUser> UsableAccounts(IamDBContext iam, Guid tenantId)
    {
        ArgumentNullException.ThrowIfNull(iam);
        return iam.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(user => user.TenantId == tenantId && user.IsActive && !user.IsDeleted && user.EmailConfirmed);
    }

    public static async Task<string[]> GetRoleNamesAsync(IamDBContext iam, Guid tenantId, string userId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(iam);
        return await (from membership in iam.UserRoles.AsNoTracking()
                      join role in Roles(iam, tenantId) on membership.RoleId equals role.Id
                      where membership.UserId == userId
                      select role.Name!)
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// The permissions of these accounts, from roles and direct grants. It does not check that an account is usable; see
    /// <see cref="UsableAccounts"/>.
    /// </summary>
    public static async Task<IReadOnlyDictionary<string, IReadOnlySet<string>>> GetPermissionsAsync(
        IamDBContext iam, Guid tenantId, IQueryable<string> userIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(iam);
        ArgumentNullException.ThrowIfNull(userIds);

        var fromRoles = await (from membership in iam.UserRoles.AsNoTracking()
                               join role in Roles(iam, tenantId) on membership.RoleId equals role.Id
                               join claim in iam.RoleClaims.AsNoTracking() on role.Id equals claim.RoleId
                               where userIds.Contains(membership.UserId) && claim.ClaimType == PermissionClaim && claim.ClaimValue != null
                               select new { membership.UserId, Key = claim.ClaimValue! })
            .Distinct()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var direct = await iam.UserClaims.AsNoTracking()
            .Where(claim => userIds.Contains(claim.UserId) && claim.ClaimType == PermissionClaim && claim.ClaimValue != null)
            .Select(claim => new { claim.UserId, Key = claim.ClaimValue! })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        // Platform permissions only ever come from a direct grant to a host-tenant user; a role never carries one.
        return direct
            .Concat(fromRoles.Where(grant => !PlatformPermissions.IsDefined(grant.Key)))
            .Where(grant => !string.IsNullOrWhiteSpace(grant.Key))
            .GroupBy(grant => grant.UserId, grant => grant.Key, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                user => user.Key,
                IReadOnlySet<string> (user) => user.ToHashSet(StringComparer.OrdinalIgnoreCase),
                StringComparer.OrdinalIgnoreCase);
    }

    private static IQueryable<AppRole> Roles(IamDBContext iam, Guid tenantId) =>
        iam.Roles.IgnoreQueryFilters().AsNoTracking().Where(role => role.TenantId == tenantId && !role.IsDeleted && role.Name != null);
}
