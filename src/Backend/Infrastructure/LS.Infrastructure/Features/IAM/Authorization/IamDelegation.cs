using System.Security.Claims;
using LS.Application.Features.ControlPlane.Modules;
using LS.Domain.Features.IAM.Users.Entities;
using LS.Domain.Features.IAM.Users.Enums;
using LS.Persistence.Features.IAM.DataContext;
using LS.SharedKernel.Extensions;
using LS.SharedKernel.Features.ControlPlane;
using LS.SharedKernel.Features.IAM.Users;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace LS.Infrastructure.Features.IAM.Authorization;

/// <summary>
/// Decides whether the signed-in actor may hand out access. An actor can only delegate tenant permissions they hold
/// themselves, and that their workspace can use now, never platform permissions, and nobody changes
/// who holds an administrator role through ordinary role edits: it comes only from the control plane's administrator
/// invitation. Ported from StarterTemplate and fitted to LlanSacco's tenant-scoped roles.
/// </summary>
internal sealed class IamDelegation(
    IamDBContext iam,
    IHttpContextAccessor http,
    IEffectiveModulePolicy modules,
    RoleManager<AppRole> roleManager)
{
    internal const string ManageRolesPermission = "users.manage_roles";

    /// <summary>The bootstrap role. Like Tenant Administrator, it is never granted or removed by delegation.</summary>
    internal static string ProtectedRole => RoleAccessRules.BootstrapRole;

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
        return RoleAccessRules.IsProtectedRole(name);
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
    /// they hold <c>users.manage_roles</c>, no administrator role is among the changes, every changed role
    /// exists in this workspace and belongs to a module it can use, and the actor holds every permission those roles carry.
    /// Permissions a template lists as optional may wait for a module the workspace does not have.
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
        var roles = await iam.Roles.AsNoTracking()
            .Where(role => names.Contains(role.NormalizedName))
            .Select(role => new { role.Id, role.Name, role.TemplateKey })
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        if (roles.Count != changed.Length)
        {
            return false;
        }

        var roleIds = roles.Select(role => role.Id).ToArray();

        var claims = await iam.RoleClaims.AsNoTracking()
            .Where(claim => roleIds.Contains(claim.RoleId) && claim.ClaimType == "permission" && claim.ClaimValue != null)
            .Select(claim => new { claim.RoleId, Key = claim.ClaimValue! })
            .ToArrayAsync(cancellationToken).ConfigureAwait(false);

        if (!CanDelegate(claims.Select(claim => claim.Key)))
        {
            return false;
        }

        // Taking a role away never needs its module. Giving one whose permissions would not work does.
        var access = await modules.GetAsync(cancellationToken).ConfigureAwait(false);
        var added = roles.Where(role => newRoles.Contains(role.Name!) && !oldRoles.Contains(role.Name!))
            .ToDictionary(role => role.Id, role => role.TemplateKey, StringComparer.Ordinal);

        return claims.Where(claim => added.ContainsKey(claim.RoleId)).All(claim =>
            CanGrant(access, claim.Key) || access.IsDormantOptional(added[claim.RoleId], claim.Key));
    }

    /// <summary>The permissions among <paramref name="keys"/> that this workspace does not have or cannot use now.</summary>
    public async Task<IReadOnlyList<string>> FindUnavailableAsync(IEnumerable<string> keys, CancellationToken cancellationToken)
    {
        var access = await modules.GetAsync(cancellationToken).ConfigureAwait(false);
        return [.. keys.Where(key => !CanGrant(access, key))];
    }

    private static bool CanGrant(EffectiveModuleAccess access, string key) => access.PermissionRegistered(key) && access.PermissionAvailable(key);

    private static bool Holds(ClaimsPrincipal actor, string permission)
    {
        return actor.HasClaim(claim => string.Equals(claim.Type, "permission", StringComparison.OrdinalIgnoreCase)
                && string.Equals(claim.Value, permission, StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsPlatformPermission(string key)
    {
        return PlatformPermissions.IsDefined(key)
            || key.StartsWith("control_plane.", StringComparison.OrdinalIgnoreCase);
    }
}
