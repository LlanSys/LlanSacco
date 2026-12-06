using LS.SharedKernel.Features.IAM.Users.Dtos;
using LS.SharedKernel.Dtos.Common;
using System;
using System.Collections.Generic;
using System.Text;

namespace LS.UI.Rcl.Features.IAM.Users.Contracts.Interfaces;

public interface IAuthService
{
    Task<AppResponse<LoginResponse>> LoginAsync(LoginRequest loginRequest);
    Task<AppResponse<LoginResponse>> ExchangeSsoCodeAsync(string code);
    Task<AppResponse<RefreshTokenResponse>> RefreshTokenAsync(RefreshTokenRequest request);
    Task<AppResponse<ForgotPasswordResponse>> ForgotPasswordAsync(ForgotPasswordRequest request);
    Task<AppResponse<PasswordResetOtpVerificationResponse>> VerifyPasswordResetOtpAsync(VerifyPasswordResetOtpRequest request);
    Task<AppResponse<bool>> ResetPasswordAsync(ResetPasswordRequest request);
    Task<AppResponse<bool>> ValidatePasswordResetLinkAsync(ValidatePasswordResetLinkRequest request);
    Task<AppResponse<bool>> ChangePasswordAsync(ChangePasswordRequest request);
    Task<AppResponse<CurrentUserResponse>> GetCurrentUserAsync();
    Task<AppResponse<FileContentResponse>> GetProfilePictureAsync();
    Task<AppResponse<ProfilePictureResponse>> UpdateProfilePictureAsync(byte[] content, string fileName, string contentType);
    Task<AppResponse<TwoFactorSetupInfo>> InitiateTotpSetupAsync();
    Task<AppResponse<VerifyOtpResponse>> VerifyTotpAsync(VerifyOtpRequest request);
    Task<AppResponse<bool>> DisableTotpAsync();
    Task<AppResponse<OtpStatusResponse>> GetTotpStatusAsync(string userId);
    Task<AppResponse<System.Text.Json.JsonElement>> RequestPasskeyRegistrationOptionsAsync();
    Task<AppResponse<bool>> RegisterPasskeyAsync(RegisterPasskeyRequest request);
    Task<AppResponse<PasskeyLoginOptionsResponse>> RequestPasskeyLoginOptionsAsync(RequestPasskeyLoginOptionsRequest request);
    Task<AppResponse<LoginResponse>> LoginWithPasskeyAsync(LoginWithPasskeyRequest request);
    Task<AppResponse<IReadOnlyList<PasskeyResponse>>> GetPasskeysAsync();
    Task<AppResponse<bool>> RemovePasskeyAsync(Guid passkeyId);
    Task<AppResponse<IReadOnlyList<SsoProviderResponse>>> GetSsoProvidersAsync();
    Task<AppResponse<string>> PrepareExternalConnectionAsync(ConnectExternalIdentityRequest request);
    Task<AppResponse<bool>> LogoutAsync();
}
