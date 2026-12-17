using LS.SharedKernel.Extensions;
using LS.Application.Features.ControlPlane.Modules;
using LS.Application.Features.IAM.Users.Commands;
using LS.Application.Features.HR.Employees.Mappings;
using LS.Application.Features.IAM.Users.Mappings;
using LS.Application.Features.Shared.EmailTemplates.Mappings;
using LS.Domain.Features.IAM.Users.Entities;
using LS.Infrastructure.Logging;
using LS.Infrastructure.Configuration;
using LS.SharedKernel.Features.ControlPlane;
using LS.SharedKernel.Features.IAM.Users.Dtos;
using LS.SharedKernel.Dtos.Common;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Security.Claims;

namespace LS.Infrastructure.Features.IAM.AspNetCoreIdentity.CommandHandlers;

internal sealed class GetCurrentUser(
    IHttpContextAccessor httpContextAccessor,
    UserManager<AppUser> userManager,
    IOptions<MfaSettings> mfaSettings,
    IEffectiveModulePolicy policy,
    ILogger<GetCurrentUser> logger) : IRequestHandler<GetCurrentUserCommand, AppResponse<CurrentUserResponse>>
{
    private readonly MfaSettings _mfaSettings = mfaSettings.Value;

    public async Task<AppResponse<CurrentUserResponse>> Handle(GetCurrentUserCommand request, CancellationToken cancellationToken)
    {
        try
        {
            var userId = httpContextAccessor.HttpContext?.User?.FindFirstValue(ClaimTypes.NameIdentifier);

            if (string.IsNullOrWhiteSpace(userId))
            {
                return AppResponses.NotFound<CurrentUserResponse>("User not found.");
            }

            var appUser = await userManager.FindByIdAsync(userId).ConfigureAwait(false);

            if (appUser == null)
            {
                return AppResponses.NotFound<CurrentUserResponse>("User not found.");
            }

            var roles = await userManager.GetRolesAsync(appUser).ConfigureAwait(false);
            var rolesList = roles.ToList();

            var twoFactorEnabled = await userManager.GetTwoFactorEnabledAsync(appUser).ConfigureAwait(false);
            var emailConfirmed = await userManager.IsEmailConfirmedAsync(appUser).ConfigureAwait(false);
            await userManager.IsPhoneNumberConfirmedAsync(appUser).ConfigureAwait(false);

            var lastLoginClaim = httpContextAccessor.HttpContext?.User?.FindFirst("LastLogin");

            DateTimeOffset? lastLoginAt = null;

            if (lastLoginClaim?.Value != null && DateTimeOffset.TryParse(lastLoginClaim.Value, out var lastLogin))
            {
                lastLoginAt = lastLogin;
            }

            bool? isAuthenticated = httpContextAccessor.HttpContext?.User.Identity?.IsAuthenticated ?? false;
            // Only what works now: the UI shows actions and pages by these, and the API refuses the rest.
            var access = await policy.GetAsync(cancellationToken).ConfigureAwait(false);
            var permissions = httpContextAccessor.HttpContext?.User.Claims
                .Where(static claim => string.Equals(claim.Type, "permission", StringComparison.OrdinalIgnoreCase))
                .Select(static claim => claim.Value)
                .Where(value => !string.IsNullOrWhiteSpace(value)
                    && (PlatformPermissions.IsDefined(value) || access.PermissionAvailable(value)))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Order(StringComparer.OrdinalIgnoreCase)
                .ToList() ?? [];

            var sessionId = httpContextAccessor.HttpContext?.User.FindFirstValue("session_id");
            var mfaEnrollmentRequired = IsMfaEnrollmentRequired(twoFactorEnabled, rolesList);

            return AppResponses.Success(
                "CurrentUser",
                new CurrentUserResponse(
                    userId,
                    appUser.EmployeeId ?? Guid.Empty,
                    appUser.MemberId ?? Guid.Empty,
                    appUser.NationalId ?? string.Empty,
                    appUser.UserName ?? string.Empty,
                    appUser.Email ?? string.Empty,
                    appUser.FirstName ?? string.Empty,
                    appUser.LastName ?? string.Empty,
                    appUser.PhoneNumber ?? string.Empty,
                    emailConfirmed,
                    twoFactorEnabled,
                    appUser.Gender.ToDisplayString(),
                    isAuthenticated,
                    lastLoginAt,
                    rolesList,
                    permissions,
                    sessionId,
                    mfaEnrollmentRequired,
                    ProfilePictureUrlMapping.ToCurrentUserRoute(appUser.ProfilePictureUrl),
                    appUser.RequirePasswordChange,
                    [.. access.Modules.Order(StringComparer.Ordinal)]));
        }
        catch (Exception ex)
        {
            ServiceLogDefinitions.LogGetCurrentUserError(logger, ex);
            throw;
        }
    }

    private bool IsMfaEnrollmentRequired(bool twoFactorEnabled, IEnumerable<string> roles)
    {
        if (!_mfaSettings.Enabled || !_mfaSettings.EnforceEnrollment || twoFactorEnabled)
        {
            return false;
        }

        return _mfaSettings.AppliesTo(roles);
    }
}
