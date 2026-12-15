
using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.IAM.Users.Commands;
using LS.Application.Features.IAM.Users.Contracts.Interfaces;
using LS.Application.Features.IAM.Users.Mappings;
using LS.Domain.Features.IAM.Contracts;
using LS.Domain.Features.IAM.Users.Entities;
using LS.Infrastructure.Configuration;
using LS.Infrastructure.Logging;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.IAM.Users.Dtos;
using LS.SharedKernel.Extensions;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Text.Json;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.ObjectModel;
using System.IdentityModel.Tokens.Jwt;

namespace LS.Infrastructure.Features.IAM.AspNetCoreIdentity.CommandHandlers;

internal sealed class LoginWithPasskey(
    UserManager<AppUser> userManager,
    IHttpContextAccessor httpContextAccessor,
    IJwtService jwtService,
    IClaimsService claimsService,
    IServiceManager serviceManager,
    IIamUnitOfWork iamUnitOfWork,
    IPasskeyService passkeyService,
    TimeProvider timeProvider,
    IOptions<JwtSettings> jwtSettings,
    ILogger<LoginWithPasskey> logger) : IRequestHandler<LoginWithPasskeyCommand, AppResponse<LoginResponse>>
{
    // One answer for an unknown, unavailable or mismatched account and for a passkey that fails its check, so the
    // response does not tell which one it was.
    private const string Refused = "Invalid login attempt.";

    private const string UnreadableAssertion = "Invalid assertion response. Request new login options.";
    private const int MaxCredentialIdLength = 2048;

    private readonly JwtSettings _jwtSettings = jwtSettings.Value;

    public async Task<AppResponse<LoginResponse>> Handle(LoginWithPasskeyCommand command, CancellationToken cancellationToken)
    {
        var originalOptionsStr = await iamUnitOfWork.PasskeyChallengeRepository
            .ConsumeAsync(PasskeyChallengeKeys.Assertion(command.CorrelationId), timeProvider.GetUtcNow().UtcDateTime, cancellationToken)
            .ConfigureAwait(false);

        if (originalOptionsStr is null)
        {
            return AppResponses.Failure<LoginResponse>("Login options have expired or do not exist.");
        }

        JsonElement originalOptions;
        byte[] credentialIdBytes;

        try
        {
            originalOptions = JsonSerializer.Deserialize<JsonElement>(originalOptionsStr);
            credentialIdBytes = ReadCredentialId(command.AssertionResponse);
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException or FormatException or InvalidOperationException)
        {
            ServiceLogDefinitions.LogPasskeyAssertionUnreadable(logger, ex);
            return AppResponses.Failure<LoginResponse>(UnreadableAssertion);
        }

        if (credentialIdBytes.Length == 0)
        {
            return AppResponses.Failure<LoginResponse>(UnreadableAssertion);
        }

        var result = await iamUnitOfWork.ExecuteInTransactionWithRetryAsync(async () =>
        {
            // Find the passkey before looking at the typed name. Without a registered passkey the same work is done and
            // the same answer given whatever was typed, so neither the response nor its timing tells whether an
            // account exists.
            var registered = await iamUnitOfWork.Fido2CredentialRepository
                .FindByCondition(c => c.CredentialId == credentialIdBytes)
                .FirstOrDefaultAsync(cancellationToken)
                .ConfigureAwait(false);

            if (registered is null)
            {
                return AppResponses.Failure<LoginResponse>(Refused);
            }

            var user = string.IsNullOrWhiteSpace(command.Username)
                ? await userManager.Users
                    .Include(u => u.Fido2Credentials)
                    .FirstOrDefaultAsync(u => u.Id == registered.UserId, cancellationToken)
                    .ConfigureAwait(false)
                : await userManager
                    .FindAccountAsync(command.Username, cancellationToken, includePasskeys: true)
                    .ConfigureAwait(false);

            // Use the tracked credential so EF can detect changes to SignatureCounter. It is missing when the typed
            // name belongs to a different account than the passkey.
            var credential = user?.Fido2Credentials.FirstOrDefault(c => c.CredentialId.SequenceEqual(credentialIdBytes));

            if (user is null || !user.IsActive || user.IsDeleted || !user.EmailConfirmed || credential is null)
            {
                return AppResponses.Failure<LoginResponse>(Refused);
            }

            try
            {
                var newSignCount = await passkeyService.MakeAssertionAsync(user, command.AssertionResponse, originalOptions, credential.PublicKey, credential.SignatureCounter, cancellationToken).ConfigureAwait(false);
                if (newSignCount == null)
                {
                    return AppResponses.Failure<LoginResponse>(Refused);
                }

                // Update the signature counter
                credential.SignatureCounter = newSignCount.Value;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                ServiceLogDefinitions.LogPasskeyAssertionException(logger, user.Id, ex);
                return AppResponses.Failure<LoginResponse>(Refused);
            }

            // Generate session, claims, tokens
            var sessionId = Guid.CreateVersion7();
            var sessionCreationResult = await serviceManager.SessionService.StageSessionAsync(
                user.Id,
                sessionId,
                httpContextAccessor.HttpContext?.Connection?.RemoteIpAddress?.ToString() ?? "unknown",
                httpContextAccessor.HttpContext?.Request.Headers["User-Agent"].ToString() ?? "unknown",
                "Passkey",
                cancellationToken).ConfigureAwait(false);

            if (!sessionCreationResult.IsSuccess)
            {
                return AppResponses.Failure<LoginResponse>("Could not establish a user session.");
            }

            var activeSessionId = sessionCreationResult.Data;
            var userClaims = await claimsService.GetUserClaimsAsync(user, activeSessionId).ConfigureAwait(false);
            var tokenResponse = await jwtService.CreateTokenAsync(userClaims).ConfigureAwait(false);
            var refreshToken = jwtService.CreateRefreshToken();

            var refreshTokenEntity = LS.Domain.Features.IAM.Users.Entities.RefreshToken.Create(
                user.Id,
                refreshToken,
                timeProvider.GetUtcNow().AddHours(_jwtSettings.RefreshTokenExpiryHours),
                user.Id,
                httpContextAccessor.HttpContext?.Connection?.RemoteIpAddress?.ToString());

            user.RecordSuccessfulLogin();
            if (!(await userManager.UpdateAsync(user).ConfigureAwait(false)).Succeeded)
                return AppResponses.Failure<LoginResponse>("Could not complete login.");

            await iamUnitOfWork.TokenRepository.CreateAsync(refreshTokenEntity, cancellationToken).ConfigureAwait(false);
            await iamUnitOfWork.TokenRepository.CleanupExpiredTokensAsync(user.Id, cancellationToken).ConfigureAwait(false);

            var rolesResponse = await userManager.GetRolesAsync(user).ConfigureAwait(false);

            var appUserResponse = new AppUserResponse(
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
                    false, // twoFactorEnabled = false for now since Passkey can be MFA itself
                    user.RequirePasswordChange,
                    user.CreatedAt,
                    user.LastLoginAt,
                    [..rolesResponse],
                    user.TenantId,
                    user.EmployeeId,
                    user.MemberId);

            var tokenExpiry = timeProvider.GetUtcNow().AddMinutes(_jwtSettings.AccessTokenExpiryMinutes);

            var loginResponse = new LoginResponse(
                    user.Id,
                    user.FirstName ?? string.Empty,
                    user.LastName ?? string.Empty,
                    user.Email ?? string.Empty,
                    false,
                    false,
                    true,
                    tokenResponse,
                    refreshToken,
                    activeSessionId.ToString(),
                    tokenExpiry,
                    appUserResponse,
                    userClaims.ToClaimResponses(),
                    false);

            return AppResponses.Success("Passkey Login successful", loginResponse);
        }, cancellationToken: cancellationToken, shouldCommit: response => response.IsSuccess).ConfigureAwait(false);

        return result;
    }

    /// <summary>Reads the passkey's id from the browser's answer; empty when there is none of a sensible length.</summary>
    private static byte[] ReadCredentialId(JsonElement assertion)
    {
        if (assertion.ValueKind != JsonValueKind.Object
            || !assertion.TryGetProperty("id", out var id)
            || id.ValueKind != JsonValueKind.String
            || id.GetString() is not { Length: > 0 and <= MaxCredentialIdLength } encoded)
        {
            return [];
        }

        return WebEncoders.Base64UrlDecode(encoded);
    }
}
