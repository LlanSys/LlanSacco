using System.Security.Claims;
using LS.Application.Features.ControlPlane.Modules;
using LS.SharedKernel.Features.ControlPlane;
using Microsoft.AspNetCore.Authorization;

namespace LS.Api.Common.Authorization;

/// <summary>
/// Module access is not enforced yet. This logs each request that is allowed today and would be refused once it is, so the
/// gaps are found first. It never allows or refuses anything, and it is removed when <see cref="PermissionAuthorizationHandler"/>
/// enforces the policy. Register it after that handler: it looks only at requirements the handler has met.
/// </summary>
internal sealed partial class ModulePolicyObserver(
    IEffectiveModulePolicy policy,
    ILogger<ModulePolicyObserver> logger) : AuthorizationHandler<PermissionRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(requirement);

        if (PlatformPermissions.IsDefined(requirement.Permission) || context.PendingRequirements.Contains(requirement))
        {
            return;
        }

        var http = context.Resource as HttpContext;
        var endpoint = http?.GetEndpoint()?.DisplayName;

        try
        {
            var access = await policy.GetAsync(http?.RequestAborted ?? CancellationToken.None).ConfigureAwait(false);
            var reason = !access.PermissionAvailable(requirement.Permission) ? "its module is not available to the workspace"
                : !HoldsPermission(context.User, requirement.Permission) ? "the user does not hold it"
                : null;

            if (reason is not null)
            {
                LogWouldBeRefused(
                    logger,
                    endpoint,
                    requirement.Permission,
                    reason,
                    context.User.FindFirstValue("tenant_id"),
                    context.User.FindFirstValue(ClaimTypes.NameIdentifier));
            }
        }
        catch (OperationCanceledException) when (http?.RequestAborted.IsCancellationRequested == true)
        {
            // The caller has gone; there is nothing to report.
        }
        catch (Exception exception)
        {
            // Observing must never change the answer to a request.
            LogNotEvaluated(logger, endpoint, requirement.Permission, exception);
        }
    }

    private static bool HoldsPermission(ClaimsPrincipal user, string permission)
    {
        return user.HasClaim(claim =>
            string.Equals(claim.Type, PermissionAuthorizationConstants.ClaimType, StringComparison.OrdinalIgnoreCase)
            && string.Equals(claim.Value, permission, StringComparison.OrdinalIgnoreCase));
    }

    [LoggerMessage(
        EventName = "ModuleAccessWouldBeRefused",
        Level = LogLevel.Warning,
        Message = "{Endpoint} would be refused once module access is enforced: it needs {Permission}, but {Reason}. Workspace {TenantId}, user {UserId}.")]
    private static partial void LogWouldBeRefused(
        ILogger logger, string? endpoint, string permission, string reason, string? tenantId, string? userId);

    [LoggerMessage(
        EventName = "ModuleAccessNotEvaluated",
        Level = LogLevel.Warning,
        Message = "Module access for {Endpoint} ({Permission}) could not be evaluated. The request was not affected.")]
    private static partial void LogNotEvaluated(ILogger logger, string? endpoint, string permission, Exception exception);
}
