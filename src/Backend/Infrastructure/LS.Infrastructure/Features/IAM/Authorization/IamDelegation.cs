using System.Security.Claims;
using LS.Domain.Features.IAM.Users.Entities;
using LS.Domain.Features.IAM.Users.Enums;
using LS.Persistence.Features.IAM.DataContext;
using LS.SharedKernel.Extensions;
using LS.SharedKernel.Features.ControlPlane;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace LS.Infrastructure.Features.IAM.Authorization;

/// <summary>
/// Decides whether the signed-in actor may hand out access. An actor can only delegate tenant permissions they hold
/// themselves (System Administrator holds every tenant permission), never platform permissions, and nobody changes
/// who holds the System Administrator role through ordinary role edits: that role comes only from the control plane's
/// administrator invitation. Ported from StarterTemplate and fitted to LlanSacco's tenant-scoped roles.
/// </summary>
internal sealed class IamDelegation(
    IamDBContext iam,
    IHttpContextAccessor http,
    RoleManager<AppRole> roleManager)
{
    internal const string ManageRolesPermission = "users.manage_roles";

    /// <summary>The role with implicit full tenant access. It is never granted or removed by delegation.</summary>
    internal static string ProtectedRole => Roles.SysAdmin.ToDisplayString();

    /// <summary>
    /// The role portal access gives to members. Members own their records; they are not staff. The role therefore never
    /// carries permissions: self-service actions check the signed-in member instead (<c>ICurrentMemberResolver</c>).
    /// </summary>
    internal static string MemberRole => Roles.Member.ToDisplayString();

    internal static bool IsMemberRole(string? name)
    {
        return string.Equals(name?.Trim(), MemberRole, StringComparison.OrdinalIgnoreCase);
    }

    internal static bool IsProtectedRole(string? name)
    {
        return string.Equals(name?.Trim(), ProtectedRole, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// True when the actor holds every listed permission and none of them is a platform permission.
    /// </summary>
    public bool CanDelegate(IEnumerable<string> permissions)
    {
        ArgumentNullException.ThrowIfNull(permissions);
        var actor = http.HttpContext?.User;

        return actor?.Identity?.IsAuthenticated == true
            && permissions.All(key => !IsPlatformPermission(key) && Holds(actor, key));
    }

    /// <summary>
    /// True when the actor may move a user from <paramref name="previous"/> to <paramref name="requested"/> roles:
    /// they hold <c>users.manage_roles</c>, the System Administrator role is not among the changes, every changed role
    /// exists in this workspace, and the actor holds every permission those roles carry.
    /// </summary>
    public async Task<bool> CanChangeRolesAsync(
        IEnumerable<string> previous,
        IEnumerable<string> requested,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(previous);
        ArgumentNullException.ThrowIfNull(requested);

        var oldRoles = previous.Select(static name => name.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var newRoles = requested.Select(static name => name.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var changed = oldRoles.Except(newRoles, StringComparer.OrdinalIgnoreCase)
            .Concat(newRoles.Except(oldRoles, StringComparer.OrdinalIgnoreCase))
            .ToArray();

        if (changed.Length == 0)
        {
            return true;
        }

        if (!CanDelegate([ManageRolesPermission]) || changed.Any(IsProtectedRole))
        {
            return false;
        }

        // Roles are tenant-scoped; the query filter limits this to the current workspace.
        var names = changed.Select(roleManager.NormalizeKey).ToArray();
        var roleIds = await iam.Roles.AsNoTracking()
            .Where(role => names.Contains(role.NormalizedName))
            .Select(role => role.Id)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        if (roleIds.Count != changed.Length)
        {
            return false;
        }

        var keys = await iam.RoleClaims.AsNoTracking()
            .Where(claim => roleIds.Contains(claim.RoleId) && claim.ClaimType == "permission" && claim.ClaimValue != null)
            .Select(claim => claim.ClaimValue!)
            .Distinct()
            .ToArrayAsync(cancellationToken).ConfigureAwait(false);

        return CanDelegate(keys);
    }

    private static bool Holds(ClaimsPrincipal actor, string permission)
    {
        return actor.IsInRole(ProtectedRole)
            || actor.HasClaim(claim => string.Equals(claim.Type, "permission", StringComparison.OrdinalIgnoreCase)
                && string.Equals(claim.Value, permission, StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsPlatformPermission(string key)
    {
        return PlatformPermissions.IsDefined(key)
            || key.StartsWith("control_plane.", StringComparison.OrdinalIgnoreCase);
    }
}
