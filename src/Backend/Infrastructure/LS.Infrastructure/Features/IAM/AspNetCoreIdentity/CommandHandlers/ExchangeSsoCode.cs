using System.Security.Claims;
using LS.Application.Features.IAM.Users.Commands;
using LS.Application.Features.IAM.Users.Contracts.Interfaces;
using LS.Application.Features.IAM.Users.Mappings;
using LS.Domain.Features.IAM.Contracts;
using LS.Domain.Features.IAM.Users.Entities;
using LS.Infrastructure.Configuration;
using LS.Infrastructure.Features.IAM.Users.Contracts.Implementations.Services;
using LS.Infrastructure.Logging;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Extensions;
using LS.SharedKernel.Features.IAM.Users.Dtos;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LS.Infrastructure.Features.IAM.AspNetCoreIdentity.CommandHandlers;

/// <summary>
/// Redeems a single-use external sign-in code. An account with two-factor authentication gets the same challenge as a
/// password sign-in, so external sign-in never skips the second factor; otherwise the session and tokens are issued
/// here, after the browser proves it holds the code, rather than at the provider callback.
/// </summary>
internal sealed class ExchangeSsoCode(
    SsoCodeStore codes,
    UserManager<AppUser> users,
    IHttpContextAccessor httpContextAccessor,
    IJwtService jwtService,
    IClaimsService claimsService,
    ISessionService sessionService,
    IIamUnitOfWork iam,
    IOptions<JwtSettings> jwtSettings,
    IOptions<MfaSettings> mfaSettings,
    ILogger<ExchangeSsoCode> logger) : IRequestHandler<ExchangeSsoCodeCommand, AppResponse<LoginResponse>>
{
    private const string InvalidCode = "Invalid or expired sign-in code.";

    public async Task<AppResponse<LoginResponse>> Handle(ExchangeSsoCodeCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var user = await codes.ConsumeAsync(command.Code, null, cancellationToken).ConfigureAwait(false);

        if (user is null || await users.IsLockedOutAsync(user).ConfigureAwait(false))
        {
            return AppResponses.Failure<LoginResponse>(AppError.Unauthorized(InvalidCode));
        }

        var roles = await users.GetRolesAsync(user).ConfigureAwait(false);
        var twoFactorEnabled = await users.GetTwoFactorEnabledAsync(user).ConfigureAwait(false);

        if (twoFactorEnabled)
        {
            return await ChallengeAsync(user, roles).ConfigureAwait(false);
        }

        var userId = user.Id;
        var stamp = user.SecurityStamp;

        return await iam.ExecuteInTransactionWithRetryAsync(
            async () =>
            {
                var current = await users.FindByIdAsync(userId).ConfigureAwait(false);

                if (current is null || !current.IsActive || current.IsDeleted
                    || !string.Equals(current.SecurityStamp, stamp, StringComparison.Ordinal))
                {
                    return AppResponses.Failure<LoginResponse>(AppError.Unauthorized(InvalidCode));
                }

                var http = httpContextAccessor.HttpContext;
                var ipAddress = http?.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                var session = await sessionService.StageSessionAsync(
                    current.Id,
                    Guid.CreateVersion7(),
                    ipAddress,
                    http?.Request.Headers.UserAgent.ToString() ?? "unknown",
                    "External sign-in",
                    cancellationToken)
                    .ConfigureAwait(false);

                if (!session.IsSuccess || session.Data == Guid.Empty)
                {
                    ServiceLogDefinitions.LogFailedToCreateUserSession(logger, current.Id);
                    return AppResponses.Failure<LoginResponse>("Could not establish a user session.");
                }

                var userClaims = await claimsService.GetUserClaimsAsync(current, session.Data).ConfigureAwait(false);
                var token = await jwtService.CreateTokenAsync(userClaims).ConfigureAwait(false);
                var refreshToken = jwtService.CreateRefreshToken();
                var now = DateTimeOffset.UtcNow;
                var refreshTokenEntity = LS.Domain.Features.IAM.Users.Entities.RefreshToken.Create(
                    current.Id, refreshToken, now.AddHours(jwtSettings.Value.RefreshTokenExpiryHours), current.Id, ipAddress);

                current.RecordSuccessfulLogin();

                if (!(await users.UpdateAsync(current).ConfigureAwait(false)).Succeeded)
                {
                    return AppResponses.Failure<LoginResponse>("Could not complete sign-in.");
                }

                await iam.TokenRepository.CreateAsync(refreshTokenEntity, cancellationToken).ConfigureAwait(false);
                await iam.TokenRepository.CleanupExpiredTokensAsync(current.Id, cancellationToken).ConfigureAwait(false);

                return AppResponses.Success(
                "Sign-in successful",
                new LoginResponse(
                    current.Id,
                    current.FirstName ?? string.Empty,
                    current.LastName ?? string.Empty,
                    current.Email ?? string.Empty,
                    false,
                    false,
                    true,
                    token,
                    refreshToken,
                    session.Data.ToString(),
                    now.AddMinutes(jwtSettings.Value.AccessTokenExpiryMinutes),
                    ToUserResponse(current, roles, twoFactorEnabled: false),
                    userClaims.ToClaimResponses(),
                    IsMfaEnrollmentRequired(roles)));
            },
            cancellationToken: cancellationToken,
            shouldCommit: response => response.IsSuccess)
            .ConfigureAwait(false);
    }

    /// <summary>The same two-factor challenge a password sign-in returns: a short-lived temporary token only.</summary>
    private async Task<AppResponse<LoginResponse>> ChallengeAsync(AppUser user, IList<string> roles)
    {
        var tempClaims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id),
            new(ClaimTypes.Name, user.UserName ?? string.Empty),
            new("temp_auth", "true")
        };

        var tempToken = await jwtService.CreateTempTokenAsync(tempClaims, TimeSpan.FromMinutes(10)).ConfigureAwait(false);

        if (string.IsNullOrWhiteSpace(tempToken))
        {
            ServiceLogDefinitions.LogFailedToGenerateAccessToken(logger, user.Id);
            return AppResponses.Failure<LoginResponse>("Could not generate temporary authentication token");
        }

        return AppResponses.Success(
            "Two-factor authentication required",
            new LoginResponse(
                user.Id,
                user.FirstName ?? string.Empty,
                user.LastName ?? string.Empty,
                user.Email ?? string.Empty,
                true,
                false,
                false,
                tempToken,
                string.Empty,
                null,
                DateTimeOffset.UtcNow.AddMinutes(10),
                ToUserResponse(user, roles, twoFactorEnabled: true),
                tempClaims.ToClaimResponses()));
    }

    private bool IsMfaEnrollmentRequired(IEnumerable<string> roles)
    {
        var settings = mfaSettings.Value;
        return settings.Enabled && settings.EnforceEnrollment
            && roles.Any(role => settings.RequiredRoles.Contains(role, StringComparer.OrdinalIgnoreCase));
    }

    private static AppUserResponse ToUserResponse(AppUser user, IEnumerable<string> roles, bool twoFactorEnabled)
    {
        return new AppUserResponse(
            user.Id,
            user.UserName ?? string.Empty,
            user.FirstName ?? string.Empty,
            user.LastName ?? string.Empty,
            $"{user.FirstName ?? string.Empty} {user.LastName ?? string.Empty}".Trim(),
            user.PhoneNumber,
            user.NationalId,
            user.Email ?? string.Empty,
            user.Gender.ToDisplayString(),
            ProfilePictureUrlMapping.ToCurrentUserRoute(user.ProfilePictureUrl),
            true,
            twoFactorEnabled,
            user.RequirePasswordChange,
            user.CreatedAt,
            user.LastLoginAt,
            [.. roles],
            user.TenantId,
            user.EmployeeId,
            user.MemberId);
    }
}
