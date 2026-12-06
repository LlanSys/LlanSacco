using LS.Application.Contracts.Interfaces.Common;
using LS.Application.Features.IAM.Users.Contracts.Interfaces;
using LS.Application.Features.Shared.Notifications.Contracts.Interfaces;
using LS.SharedKernel.Extensions;
using LS.Application.Features.IAM.Users.Commands;
using LS.Application.Features.HR.Employees.Mappings;
using LS.Application.Features.IAM.Users.Mappings;
using LS.Application.Features.Shared.EmailTemplates.Mappings;
using LS.Application.Utilities;
using LS.Domain.Features.HR.Contracts;
using LS.Domain.Features.IAM.Contracts;
using LS.Domain.Shared.Contracts;
using LS.Domain.Shared.Contracts.Common;
using LS.Domain.Features.IAM.Users.Entities;
using LS.Infrastructure.Configuration;
using LS.Infrastructure.Features.IAM.Users.Contracts.Implementations.Services;
using LS.Infrastructure.Logging;
using LS.SharedKernel.Features.IAM.Users.Dtos;
using LS.SharedKernel.Dtos.Common;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OtpNet;
using System.Security.Claims;
using System.Security.Cryptography;

namespace LS.Infrastructure.Features.IAM.AspNetCoreIdentity.CommandHandlers;

/// <summary>
/// Completes an authenticator check. A sign-in must carry the challenge token that the password or external sign-in
/// step issued for this user; finishing authenticator setup needs the caller's own signed-in session instead.
/// </summary>
internal sealed class VerifyTotpCode(
    UserManager<AppUser> userManager,
    SignInManager<AppUser> signInManager,
    IClaimsService claimsService,
    IJwtService jwtService,
    IDistributedCache cache,
    IEncryptionService encryptionService,
    IIamUnitOfWork iamUnitOfWork,
    ISessionService sessionService,
    IHttpContextAccessor httpContextAccessor,
    IOptions<JwtSettings> jwtSettings,
    SignInChallengeFactory challengeFactory,
    ILogger<VerifyTotpCode> logger) : IRequestHandler<VerifyOtpCommand, AppResponse<VerifyOtpResponse>>
{
    private readonly JwtSettings _jwtSettings = jwtSettings.Value;

    public async Task<AppResponse<VerifyOtpResponse>> Handle(VerifyOtpCommand command, CancellationToken cancellationToken)
    {
        var request = command.Request;

        try
        {
            var attemptKey = CacheKeys.TotpAttempts(request.UserId);
            var attemptsStr = await cache.GetStringAsync(attemptKey, cancellationToken).ConfigureAwait(false);
            var attempts = int.TryParse(attemptsStr, out var count) ? count : 0;
            var recordFailedAttempt = false;
            AppUser? user = null;

            var result = await iamUnitOfWork.ExecuteInTransactionWithRetryAsync(
                async () =>
                {
                    recordFailedAttempt = false;
                    user = await userManager.FindByIdAsync(request.UserId).ConfigureAwait(false);

                    if (user is null || !user.IsActive || user.IsDeleted)
                    {
                        ServiceLogDefinitions.Log2FAVerificationAttemptNonExistentUser(logger, request.UserId);
                        return AppResponses.Failure<VerifyOtpResponse>("User not found");
                    }

                    var firstFactor = challengeFactory.Validate(user, request.ChallengeToken);
                    TotpVerificationResult verification;

                    var tempSecret = await iamUnitOfWork.TempTotpSecretRepository
                        .GetValidTempSecretByUserIdAsync(user.Id)
                        .ConfigureAwait(false);

                    if (tempSecret != null && !firstFactor)
                    {
                        if (!IsSignedInAs(user))
                        {
                            return AppResponses.Failure<VerifyOtpResponse>(AppError.Unauthorized("Sign in before verifying authenticator setup."));
                        }

                        ServiceLogDefinitions.LogUsingTempSecret(logger, user.Id);
                        var tempSecretDecryption = TryDecryptTotpSecret(user, tempSecret.EncryptedSecret);

                        if (tempSecretDecryption.IsUnavailable)
                        {
                            return AppResponses.Failure<VerifyOtpResponse>(tempSecretDecryption.Message!);
                        }

                        verification = VerifyTotp(tempSecretDecryption.Secret!, request.Code)
                            ? TotpVerificationResult.Valid()
                            : TotpVerificationResult.Invalid();

                        if (verification.IsValid)
                        {
                            await iamUnitOfWork.AppUserTotpSecretRepository.DeactivateUserSecretsAsync(user.Id).ConfigureAwait(false);

                            var newSecret = AppUserTotpSecret.Create(
                                user.Id,
                                tempSecret.EncryptedSecret,
                                user.Id);

                            await iamUnitOfWork.AppUserTotpSecretRepository.CreateAsync(newSecret, cancellationToken).ConfigureAwait(false);
                            await iamUnitOfWork.TempTotpSecretRepository.DeleteAsync(tempSecret.Id, cancellationToken).ConfigureAwait(false);

                            var enableResult = await userManager.SetTwoFactorEnabledAsync(user, true).ConfigureAwait(false);

                            if (!enableResult.Succeeded)
                            {
                                var errors = string.Join("; ", enableResult.Errors.Select(static error => error.Description));
                                return AppResponses.Failure<VerifyOtpResponse>($"Could not enable two-factor authentication: {errors}");
                            }

                            ServiceLogDefinitions.LogOtpEnabled(logger, user.Id);
                        }
                    }
                    else
                    {
                        if (!firstFactor)
                        {
                            ServiceLogDefinitions.LogTwoFactorChallengeRejected(logger, user.Id);
                            return AppResponses.Failure<VerifyOtpResponse>(AppError.Unauthorized("Sign in again before verifying your authenticator."));
                        }

                        verification = await VerifyUserTotpAsync(user, request.Code, attempts, cancellationToken).ConfigureAwait(false);
                        recordFailedAttempt = !verification.IsValid && !verification.IsUnavailable && attempts < 3;

                        if (verification.IsUnavailable)
                        {
                            return AppResponses.Failure<VerifyOtpResponse>(verification.Message!);
                        }
                    }

                    if (!verification.IsValid)
                    {
                        ServiceLogDefinitions.LogInvalidOtpCode(logger, request.UserId);
                        return AppResponses.Failure<VerifyOtpResponse>("Invalid verification code. Please try again.");
                    }

                    var requestedSessionId = Guid.CreateVersion7();
                    var sessionCreation = await sessionService.StageSessionAsync(
                        user.Id,
                        requestedSessionId,
                        httpContextAccessor.HttpContext?.Connection?.RemoteIpAddress?.ToString() ?? "unknown",
                        httpContextAccessor.HttpContext?.Request.Headers["User-Agent"].ToString() ?? "unknown",
                        request.DeviceFingerprint ?? "unknown",
                        cancellationToken)
                        .ConfigureAwait(false);

                    if (!sessionCreation.IsSuccess || sessionCreation.Data == Guid.Empty)
                    {
                        ServiceLogDefinitions.LogFailedToCreateUserSession(logger, user.Id);
                        return AppResponses.Failure<VerifyOtpResponse>("Could not establish a user session.");
                    }

                    var activeSessionId = sessionCreation.Data;
                    var userClaims = await claimsService.GetUserClaimsAsync(user, activeSessionId).ConfigureAwait(false);

                    if (!userClaims.Any())
                    {
                        return AppResponses.Failure<VerifyOtpResponse>("Could not retrieve user claims");
                    }

                    var tokenResponse = await jwtService.CreateTokenAsync(userClaims).ConfigureAwait(false);
                    var tokenExpiry = jwtService.GetTokenExpiry(tokenResponse);
                    var refreshToken = jwtService.CreateRefreshToken();
                    var refreshTokenEntity = LS.Domain.Features.IAM.Users.Entities.RefreshToken.Create(
                        user.Id,
                        refreshToken,
                        DateTimeOffset.UtcNow.AddHours(_jwtSettings.RefreshTokenExpiryHours),
                        user.Id,
                        httpContextAccessor.HttpContext?.Connection?.RemoteIpAddress?.ToString());

                    user.RecordSuccessfulLogin();

                    if (!(await userManager.UpdateAsync(user).ConfigureAwait(false)).Succeeded)
                    {
                        return AppResponses.Failure<VerifyOtpResponse>("Could not complete login.");
                    }

                    await iamUnitOfWork.TokenRepository.CreateAsync(refreshTokenEntity, cancellationToken).ConfigureAwait(false);
                    await iamUnitOfWork.TokenRepository.CleanupExpiredTokensAsync(user.Id, cancellationToken).ConfigureAwait(false);

                    var roles = await userManager.GetRolesAsync(user).ConfigureAwait(false);
                    var twoFactorEnabled = await userManager.GetTwoFactorEnabledAsync(user).ConfigureAwait(false);

                    var appUserResponse = new AppUserResponse(
                        user.Id,
                        user.UserName ?? string.Empty,
                        user.FirstName,
                        user.LastName,
                        $"{user.FirstName} {user.LastName}".Trim(),
                        user.PhoneNumber,
                        user.NationalId,
                        user.Email ?? string.Empty,
                        user.Gender.ToDisplayString(),
                        ProfilePictureUrlMapping.ToCurrentUserRoute(user.ProfilePictureUrl),
                        user.IsActive,
                        twoFactorEnabled,
                        user.RequirePasswordChange,
                        user.CreatedAt,
                        user.LastLoginAt,
                        [.. roles],
                        user.TenantId,
                        user.EmployeeId,
                        user.MemberId
                    );

                    var claimsResponse = userClaims.Select(c => new UserClaimsResponse
                    {
                        Type = c.Type,
                        Value = c.Value,
                        ValueType = c.ValueType,
                        Issuer = c.Issuer,
                        OriginalIssuer = c.OriginalIssuer,
                        Properties = c.Properties.ToDictionary(kvp => kvp.Key, kvp => kvp.Value)
                    })
                        .ToList();

                    return AppResponses.Success(
                    "OTP verification successful",
                        new VerifyOtpResponse(
                            tokenResponse,
                            refreshToken ?? string.Empty,
                            user.Id,
                            activeSessionId.ToString(),
                            true,
                            tokenExpiry,
                            appUserResponse,
                            claimsResponse));
                },
                cancellationToken: cancellationToken,
                shouldCommit: response => response.IsSuccess)
                .ConfigureAwait(false);

            if (result.IsSuccess)
            {
                await cache.RemoveAsync(attemptKey, cancellationToken).ConfigureAwait(false);

                if (request.RememberDevice)
                {
                    await signInManager.RememberTwoFactorClientAsync(user!).ConfigureAwait(false);
                }

                await signInManager.SignInAsync(user!, request.RememberMe).ConfigureAwait(false);
            }
            else if (recordFailedAttempt)
            {
                await cache.SetStringAsync(
                    attemptKey,
                    (attempts + 1).ToString(System.Globalization.CultureInfo.InvariantCulture),
                    new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10) },
                    cancellationToken)
                    .ConfigureAwait(false);
            }

            return result;
        }
        catch (Exception ex)
        {
            ServiceLogDefinitions.LogErrorVerifyingPassword(logger, ex);
            throw;
        }
    }

    /// <summary>Authenticator setup is finished from the user's own signed-in session, never anonymously.</summary>
    private bool IsSignedInAs(AppUser user)
    {
        var caller = httpContextAccessor.HttpContext?.User;

        return caller?.Identity?.IsAuthenticated == true
            && !string.IsNullOrEmpty(caller.FindFirstValue("session_id"))
            && caller.FindFirstValue(ClaimTypes.NameIdentifier) == user.Id
            && caller.FindFirstValue("tenant_id") == user.TenantId.ToString();
    }

    private async Task<TotpVerificationResult> VerifyUserTotpAsync(AppUser user, string code, int attempts, CancellationToken ct)
    {
        var userId = user.Id;

        if (attempts >= 3)
        {
            return TotpVerificationResult.Invalid();
        }

        var secretEntity = await iamUnitOfWork.AppUserTotpSecretRepository.GetActiveSecretByUserIdAsync(userId).ConfigureAwait(false);

        if (secretEntity == null)
        {
            return TotpVerificationResult.Invalid();
        }

        var secretDecryption = TryDecryptTotpSecret(user, secretEntity.EncryptedSecret);

        if (secretDecryption.IsUnavailable)
        {
            return TotpVerificationResult.Unavailable(secretDecryption.Message!);
        }

        if (!VerifyTotp(secretDecryption.Secret!, code))
        {
            return TotpVerificationResult.Invalid();
        }

        secretEntity.MarkAsUsed();

        await iamUnitOfWork.AppUserTotpSecretRepository.UpdateAsync(secretEntity, ct).ConfigureAwait(false);

        return TotpVerificationResult.Valid();
    }

    private TotpSecretDecryptionResult TryDecryptTotpSecret(AppUser user, string encryptedSecret)
    {
        try
        {
            return TotpSecretDecryptionResult.Decrypted(encryptionService.Decrypt(encryptedSecret));
        }
        catch (CryptographicException ex)
        {
            ServiceLogDefinitions.LogTotpSecretDecryptionFailure(logger, user.Id, ex);
            return TotpSecretDecryptionResult.Unavailable(
                "Authenticator verification is temporarily unavailable. Please try again or contact support.");
        }
    }

    private bool VerifyTotp(string secret, string code, int windowSize = 2)
    {
        if (string.IsNullOrWhiteSpace(secret) || string.IsNullOrWhiteSpace(code) || code.Length != 6)
        {
            return false;
        }

        try
        {
            var secretBytes = Base32Encoding.ToBytes(secret);
            var totp = new Totp(secretBytes, step: 30, mode: OtpHashMode.Sha1, totpSize: 6);
            var window = new VerificationWindow(windowSize, windowSize);
            return totp.VerifyTotp(code.Trim(), out _, window);
        }
        catch (Exception ex)
        {
            ServiceLogDefinitions.LogTotpPlainTextCodeVerificationError(logger, ex);
            return false;
        }
    }

    private readonly record struct TotpVerificationResult(bool IsValid, bool IsUnavailable, string? Message)
    {
        public static TotpVerificationResult Valid() => new(true, false, null);

        public static TotpVerificationResult Invalid() => new(false, false, null);

        public static TotpVerificationResult Unavailable(string message) => new(false, true, message);
    }

    private readonly record struct TotpSecretDecryptionResult(string? Secret, bool IsUnavailable, string? Message)
    {
        public static TotpSecretDecryptionResult Decrypted(string secret) => new(secret, false, null);

        public static TotpSecretDecryptionResult Unavailable(string message) => new(null, true, message);
    }
}
