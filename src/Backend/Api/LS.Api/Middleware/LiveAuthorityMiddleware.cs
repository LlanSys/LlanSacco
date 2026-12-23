using System.Security.Claims;
using LS.Infrastructure.Features.IAM.Users.Security;
using LS.Persistence.Features.IAM.DataContext;
using LS.SharedKernel.Features.ControlPlane;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;

namespace LS.Api.Middleware;

/// <summary>
/// Re-reads the signed-in account on every request and rebuilds its authority claims, so a deactivated account,
/// a revoked role or permission, or a cleared password-change flag takes effect immediately instead of when the
/// access token expires. Ported from StarterTemplate;
/// <c>PermissionAuthorizationHandler</c> checks the module policy.
/// </summary>
internal sealed class LiveAuthorityMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, IamDBContext iam)
    {
        var ticket = context.Features.Get<IAuthenticateResultFeature>()?.AuthenticateResult?.Ticket;

        if (ticket?.AuthenticationScheme != JwtBearerDefaults.AuthenticationScheme)
        {
            await next(context).ConfigureAwait(false);
            return;
        }

        var principal = context.User;
        var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrWhiteSpace(userId) || !Guid.TryParse(principal.FindFirstValue("tenant_id"), out var tenantId))
        {
            await Unavailable(context).ConfigureAwait(false);
            return;
        }

        var cancellationToken = context.RequestAborted;
        var account = await LiveAuthority.UsableAccounts(iam, tenantId)
            .Where(user => user.Id == userId)
            .Select(user => new { user.TwoFactorEnabled, user.RequirePasswordChange })
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (account is null)
        {
            await Unavailable(context).ConfigureAwait(false);
            return;
        }

        var roleNames = await LiveAuthority.GetRoleNamesAsync(iam, tenantId, userId, cancellationToken).ConfigureAwait(false);
        var self = iam.Users.IgnoreQueryFilters().Where(user => user.Id == userId).Select(user => user.Id);
        var permissions = await LiveAuthority.GetPermissionsAsync(iam, tenantId, self, cancellationToken).ConfigureAwait(false);

        var claims = principal.Claims.Where(claim => !IsAuthorityClaim(claim.Type)).ToList();
        claims.Add(new Claim(PlatformAccess.MfaEnrolledClaim, account.TwoFactorEnabled ? "true" : "false"));

        if (account.RequirePasswordChange)
        {
            claims.Add(new Claim(IamCustomClaimTypes.PasswordChangeRequired, "true"));
        }

        claims.AddRange(roleNames.Select(name => new Claim(ClaimTypes.Role, name)));
        claims.AddRange(permissions.GetValueOrDefault(userId, new HashSet<string>()).Select(key => new Claim(LiveAuthority.PermissionClaim, key)));

        context.User = new ClaimsPrincipal(new ClaimsIdentity(
            claims,
            principal.Identity!.AuthenticationType,
            ClaimTypes.Name,
            ClaimTypes.Role));

        await next(context).ConfigureAwait(false);
    }

    private static Task Unavailable(HttpContext context)
    {
        return Results.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "This account session is unavailable.")
            .ExecuteAsync(context);
    }

    private static bool IsAuthorityClaim(string claimType)
    {
        return string.Equals(claimType, ClaimTypes.Role, StringComparison.OrdinalIgnoreCase)
            || string.Equals(claimType, "role", StringComparison.OrdinalIgnoreCase)
            || string.Equals(claimType, "roles", StringComparison.OrdinalIgnoreCase)
            || string.Equals(claimType, LiveAuthority.PermissionClaim, StringComparison.OrdinalIgnoreCase)
            || string.Equals(claimType, PlatformAccess.MfaEnrolledClaim, StringComparison.OrdinalIgnoreCase)
            || string.Equals(claimType, IamCustomClaimTypes.PasswordChangeRequired, StringComparison.OrdinalIgnoreCase);
    }
}
