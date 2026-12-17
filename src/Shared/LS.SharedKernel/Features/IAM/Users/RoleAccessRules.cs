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
}
