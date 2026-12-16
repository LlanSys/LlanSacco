using System.Security.Claims;

namespace LS.SharedKernel.Features.IAM.Users;

/// <summary>The roles that workspace setup owns: they are never created, renamed, assigned or given permissions by hand.</summary>
public static class RoleAccessRules
{
    public const string BootstrapRole = "System Administrator";
    public const string TenantAdministratorRole = "Tenant Administrator";

    /// <summary>With the role name, identifies the role workspace setup owns. Copies of the template share only this key.</summary>
    public const string TenantAdministratorTemplateKey = "iam-administrator";

    public static bool IsProtectedRole(string? name)
    {
        return string.Equals(name?.Trim(), BootstrapRole, StringComparison.OrdinalIgnoreCase)
            || string.Equals(name?.Trim(), TenantAdministratorRole, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// True for a workspace's administrators, who pass every workspace permission check. Module enforcement ends this:
    /// they will then need the permissions their role holds, which <c>ModulePolicyObserver</c> already checks and logs.
    /// Platform permissions are never implied.
    /// </summary>
    public static bool HasFullWorkspaceAccess(ClaimsPrincipal user)
    {
        ArgumentNullException.ThrowIfNull(user);
        return user.IsInRole(TenantAdministratorRole) || user.IsInRole(BootstrapRole);
    }
}
