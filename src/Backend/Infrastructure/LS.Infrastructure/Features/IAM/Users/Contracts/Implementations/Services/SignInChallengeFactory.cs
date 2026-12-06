using System.Security.Claims;
using LS.Application.Features.IAM.Users.Contracts.Interfaces;
using LS.Application.Features.IAM.Users.Mappings;
using LS.Domain.Features.IAM.Users.Entities;
using LS.Infrastructure.Features.IAM.Users.Security;
using LS.Infrastructure.Logging;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.IAM.Users.Dtos;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;

namespace LS.Infrastructure.Features.IAM.Users.Contracts.Implementations.Services;

/// <summary>
/// Issues and checks the short-lived token that proves the first sign-in factor (a password or an external provider)
/// when the account still owes a second factor. The token is bound to the user, the workspace and a hash of the
/// security stamp, so it stops working after five minutes or as soon as the stamp changes (password reset, sign-out
/// everywhere, two-factor changes). Ported from StarterTemplate.
/// </summary>
internal sealed class SignInChallengeFactory(IJwtService jwt, TimeProvider timeProvider, ILogger<SignInChallengeFactory> logger)
{
    public const string TempAuthClaim = "temp_auth";
    public const string CredentialStampClaim = "credential_stamp";
    public const int MaxTokenLength = 4096;
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);

    /// <summary>The two-factor challenge response: the temporary token only, never a session or refresh token.</summary>
    public async Task<AppResponse<LoginResponse>> CreateAsync(AppUser user, AppUserResponse userInfo)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(userInfo);

        List<Claim> claims =
        [
            new(ClaimTypes.NameIdentifier, user.Id),
            new(ClaimTypes.Name, user.UserName ?? string.Empty),
            new("tenant_id", user.TenantId.ToString()),
            new(TempAuthClaim, "true"),
            new(CredentialStampClaim, StampHash(user))
        ];

        var token = await jwt.CreateTempTokenAsync(claims, Lifetime).ConfigureAwait(false);

        if (string.IsNullOrWhiteSpace(token))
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
                token,
                string.Empty,
                null,
                timeProvider.GetUtcNow().Add(Lifetime),
                userInfo,
                claims.ToClaimResponses()));
    }

    /// <summary>
    /// True when <paramref name="token"/> is an unexpired challenge issued by <see cref="CreateAsync"/> for this user
    /// in this workspace, and the user's security stamp has not changed since.
    /// </summary>
    public bool Validate(AppUser user, string? token)
    {
        ArgumentNullException.ThrowIfNull(user);

        if (string.IsNullOrWhiteSpace(token) || token.Length > MaxTokenLength)
        {
            return false;
        }

        ClaimsPrincipal? principal;

        try
        {
            principal = jwt.GetPrincipalFromToken(token, validateLifetime: true);
        }
        catch (Exception ex) when (ex is SecurityTokenException or ArgumentException)
        {
            return false;
        }

        return principal?.Identity?.IsAuthenticated == true
            && principal.FindFirstValue(ClaimTypes.NameIdentifier) == user.Id
            && principal.FindFirstValue("tenant_id") == user.TenantId.ToString()
            && principal.HasClaim(TempAuthClaim, "true")
            && principal.HasClaim(CredentialStampClaim, StampHash(user));
    }

    private static string StampHash(AppUser user) => SingleUseCredential.Hash(user.SecurityStamp ?? string.Empty);
}
