using Microsoft.AspNetCore.Authorization;

namespace LS.Api.Common.Authorization;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true, Inherited = true)]
public sealed class RequirePermissionAttribute : AuthorizeAttribute
{
    /// <param name="permissions">The user needs any one of these.</param>
    public RequirePermissionAttribute(params string[] permissions)
    {
        ArgumentNullException.ThrowIfNull(permissions);
        Permissions = permissions;
        Policy = PermissionAuthorizationConstants.BuildPolicyName(permissions);
    }

    public IReadOnlyList<string> Permissions { get; }
}
