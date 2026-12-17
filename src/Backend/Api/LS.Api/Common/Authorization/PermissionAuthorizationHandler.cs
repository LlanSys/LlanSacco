using LS.Application.Features.ControlPlane.Modules;
using LS.Infrastructure.Configuration;
using LS.SharedKernel.Features.ControlPlane;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace LS.Api.Common.Authorization;

/// <summary>
/// Allows a workspace permission only when the user holds it and the workspace can use its module now. No role passes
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

        // Platform permissions are never implied by a tenant role: they must be granted explicitly, to staff of
        // the host (platform) tenant, on an MFA-enrolled session.
        if (PlatformPermissions.IsDefined(requirement.Permission))
        {
            if (PlatformAccess.Can(context.User, requirement.Permission)
                && PlatformAccess.IsHostTenant(context.User, orgSettings.Value.DefaultTenantId))
            {
                context.Succeed(requirement);
            }

            return;
        }

        if (!context.User.HasClaim(claim =>
                string.Equals(claim.Type, PermissionAuthorizationConstants.ClaimType, StringComparison.OrdinalIgnoreCase)
                && string.Equals(claim.Value, requirement.Permission, StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        var cancellationToken = (context.Resource as HttpContext)?.RequestAborted ?? CancellationToken.None;
        var access = await policy.GetAsync(cancellationToken).ConfigureAwait(false);

        if (access.PermissionAvailable(requirement.Permission))
        {
            context.Succeed(requirement);
        }
    }
}
