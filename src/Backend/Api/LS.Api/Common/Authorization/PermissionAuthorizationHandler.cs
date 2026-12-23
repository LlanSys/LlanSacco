using LS.Application.Features.ControlPlane.Modules;
using LS.Infrastructure.Configuration;
using LS.SharedKernel.Features.ControlPlane;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace LS.Api.Common.Authorization;

/// <summary>
/// Allows a workspace permission (any one of those named) only when the user holds it and the workspace can use its module now. No role passes
/// without the permission: administrators hold theirs through the Tenant Administrator role.
/// </summary>
internal sealed class PermissionAuthorizationHandler(
    IOptions<OrgSettings> orgSettings,
    IEffectiveModulePolicy policy) : AuthorizationHandler<PermissionRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        PermissionRequirement requirement)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(requirement);

        foreach (var permission in requirement.Permissions)
        {
            if (await IsAllowedAsync(context, permission).ConfigureAwait(false))
            {
                context.Succeed(requirement);
                return;
            }
        }
    }

    private async Task<bool> IsAllowedAsync(AuthorizationHandlerContext context, string permission)
    {
        // Platform permissions are never implied by a tenant role: they must be granted explicitly, to staff of
        // the host (platform) tenant, on an MFA-enrolled session.
        if (PlatformPermissions.IsDefined(permission))
        {
            return PlatformAccess.Can(context.User, permission)
                && PlatformAccess.IsHostTenant(context.User, orgSettings.Value.DefaultTenantId);
        }

        if (!context.User.HasClaim(claim =>
            string.Equals(claim.Type, PermissionAuthorizationConstants.ClaimType, StringComparison.OrdinalIgnoreCase)
            && string.Equals(claim.Value, permission, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        var cancellationToken = (context.Resource as HttpContext)?.RequestAborted ?? CancellationToken.None;
        var access = await policy.GetAsync(cancellationToken).ConfigureAwait(false);
        return access.PermissionAvailable(permission);
    }
}
